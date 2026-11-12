#include "entry_hooks.h"

#include <atomic>
#include <string>

#include "call_context.h"
#include "call_flow.h"
#include "entry_points.h"
#include "fault_barrier.h"

namespace purplex_rpc {

namespace {

using StubCall = long(RPC_ENTRY*)(void*, void*, PRPC_MESSAGE, unsigned long*);
using ServerCall = void(RPC_ENTRY*)(PRPC_MESSAGE);
using OuterCall = purplex_hostkit::BarrierCall<int>;

// 원래 함수 자리입니다. 순서는 core의 kEntryPointNames와 같습니다.
struct Originals {
    StubCall stub_call2 = nullptr;
    ServerCall server_call_all = nullptr;
    ServerCall server_call_ndr64 = nullptr;
    ServerCall async_server_call = nullptr;
    ServerCall async_call_all64 = nullptr;
    ServerCall async_call64 = nullptr;
};

Originals originals;
// 작업 스레드가 release로 쓰고 후킹 본문이 acquire로 읽습니다. 후킹 본문에서는 잠금도 할당도 없습니다.
std::atomic<ProtectionState*> wired_state{nullptr};
std::atomic<const RuntimeCalls*> wired_calls{nullptr};
static_assert(std::atomic<ProtectionState*>::is_always_lock_free);
static_assert(std::atomic<const RuntimeCalls*>::is_always_lock_free);

ProtectionState& state_now() { return *wired_state.load(std::memory_order_acquire); }

struct EntryCall {
    std::string_view name;
    PRPC_MESSAGE message;
};

// 바깥 울타리의 원래 함수를 CallFlow에 그대로 넘깁니다. 그래야 원래 함수 안의 오류를 두 울타리 모두 통과시킵니다.
int handle_call(const EntryCall& entry, OuterCall& outer) {
    CallContext context(*wired_calls.load(std::memory_order_acquire), entry.message);
    return CallFlow(context, state_now()).run(entry.name, [&outer] { return outer.call_original(); });
}

// metrics:allow-params RPC 런타임이 정한 NdrStubCall2 시그니처입니다.
long RPC_ENTRY intercept_stub_call2(void* stub, void* channel, PRPC_MESSAGE message, unsigned long* phase) {
    return purplex_hostkit::fault_barrier(
            state_now().counters.faults(),
            [&] { return static_cast<int>(originals.stub_call2(stub, channel, message, phase)); },
            [message](OuterCall& call) { return handle_call({"NdrStubCall2", message}, call); }
    );
}

void RPC_ENTRY intercept_server_call_all(PRPC_MESSAGE message) {
    purplex_hostkit::fault_barrier(
            state_now().counters.faults(),
            [message] {
                originals.server_call_all(message);
                return 0;
            },
            [message](OuterCall& call) { return handle_call({"NdrServerCallAll", message}, call); }
    );
}

void RPC_ENTRY intercept_server_call_ndr64(PRPC_MESSAGE message) {
    purplex_hostkit::fault_barrier(
            state_now().counters.faults(),
            [message] {
                originals.server_call_ndr64(message);
                return 0;
            },
            [message](OuterCall& call) { return handle_call({"NdrServerCallNdr64", message}, call); }
    );
}

void RPC_ENTRY intercept_async_server_call(PRPC_MESSAGE message) {
    purplex_hostkit::fault_barrier(
            state_now().counters.faults(),
            [message] {
                originals.async_server_call(message);
                return 0;
            },
            [message](OuterCall& call) { return handle_call({"NdrAsyncServerCall", message}, call); }
    );
}

void RPC_ENTRY intercept_async_call_all64(PRPC_MESSAGE message) {
    purplex_hostkit::fault_barrier(
            state_now().counters.faults(),
            [message] {
                originals.async_call_all64(message);
                return 0;
            },
            [message](OuterCall& call) { return handle_call({"Ndr64AsyncServerCallAll", message}, call); }
    );
}

void RPC_ENTRY intercept_async_call64(PRPC_MESSAGE message) {
    purplex_hostkit::fault_barrier(
            state_now().counters.faults(),
            [message] {
                originals.async_call64(message);
                return 0;
            },
            [message](OuterCall& call) { return handle_call({"Ndr64AsyncServerCall64", message}, call); }
    );
}

class ExportTable final : public ExportLookup {
  public:
    explicit ExportTable(HMODULE module) : module_(module) {}
    bool exports(std::string_view name) override {
        return GetProcAddress(module_, std::string(name).c_str()) != nullptr;
    }

  private:
    HMODULE module_;
};

template <class Entry> void take_export(HMODULE module, const char* name, Entry& slot) {
    slot = reinterpret_cast<Entry>(GetProcAddress(module, name));
}

} // namespace

void wire_entry_hooks(ProtectionState& state, const RuntimeCalls& calls) {
    wired_state.store(&state, std::memory_order_release);
    wired_calls.store(&calls, std::memory_order_release);
}

std::size_t find_entry_points(HMODULE rpcrt4) {
    ExportTable table(rpcrt4);
    const EntrySelection selection = select_entry_points(table);
    for (const std::string& skipped : selection.skipped) {
        const std::wstring line =
                L"[purplex-rpc] 진입점 없음, 건너뜀: " + std::wstring(skipped.begin(), skipped.end()) + L"\n";
        OutputDebugStringW(line.c_str());
    }
    take_export(rpcrt4, "NdrStubCall2", originals.stub_call2);
    take_export(rpcrt4, "NdrServerCallAll", originals.server_call_all);
    take_export(rpcrt4, "NdrServerCallNdr64", originals.server_call_ndr64);
    take_export(rpcrt4, "NdrAsyncServerCall", originals.async_server_call);
    take_export(rpcrt4, "Ndr64AsyncServerCallAll", originals.async_call_all64);
    take_export(rpcrt4, "Ndr64AsyncServerCall64", originals.async_call64);
    return selection.hooked.size();
}

void attach_entry_points(purplex_hostkit::DetourBatch& batch, void*) {
    batch.attach(originals.stub_call2, &intercept_stub_call2);
    batch.attach(originals.server_call_all, &intercept_server_call_all);
    batch.attach(originals.server_call_ndr64, &intercept_server_call_ndr64);
    batch.attach(originals.async_server_call, &intercept_async_server_call);
    batch.attach(originals.async_call_all64, &intercept_async_call_all64);
    batch.attach(originals.async_call64, &intercept_async_call64);
}

} // namespace purplex_rpc
