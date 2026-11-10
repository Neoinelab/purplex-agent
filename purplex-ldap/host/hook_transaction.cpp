#include "request_hooks.h"
#include <detours.h>
#include <tlhelp32.h>
#include <psapi.h>
#include <malloc.h>
#include <vector>

namespace purplex_ldap {
namespace {
struct TrackedThread { KernelResource handle; bool in_module = false; };

struct ModuleRange {
    std::uintptr_t base = 0;
    DWORD size = 0;
    bool contains(DWORD64 address) const { return address >= base && address - base < size; }
};
ModuleRange module_range(HMODULE module) {
    MODULEINFO info{};
    if (!GetModuleInformation(GetCurrentProcess(), module, &info, sizeof info)) { return {}; }
    return {reinterpret_cast<std::uintptr_t>(module), info.SizeOfImage};
}

class CrtHeapGuard {
  public:
    bool acquire() {
        heap_ = reinterpret_cast<HANDLE>(_get_heap_handle());
        if (heap_ == nullptr || heap_ != GetProcessHeap()) { return false; }
        held_ = HeapLock(heap_) != FALSE;
        return held_;
    }
    ~CrtHeapGuard() { if (held_) { HeapUnlock(heap_); } }
    void release() { if (held_) { HeapUnlock(heap_); held_ = false; } }
  private:
    HANDLE heap_ = nullptr;
    bool held_ = false;
};

class HookTransaction {
  public:
    HookTransaction(bool attach, std::vector<KernelResource>* pending) : pending_(attach ? nullptr : pending) {
        if (!collect_threads()) { return; }
        if (pending_ != nullptr) { pending_->reserve(threads_.size()); }
        MEMORY_BASIC_INFORMATION memory{};
        if (VirtualQuery(reinterpret_cast<const void*>(&update_hooks), &memory, sizeof memory) == 0) { return; }
        module_ = module_range(static_cast<HMODULE>(memory.AllocationBase));
        prepared_ = module_.size != 0;
    }
    bool begin() {
        if (!prepared_ || !heap_.acquire()) { return false; }
        started_ = DetourTransactionBegin() == NO_ERROR;
        if (!started_) { DetourTransactionAbort(); }
        return started_;
    }
    ~HookTransaction() { release(); }
    void release() {
        __try { if (started_) { DetourTransactionAbort(); started_ = false; } }
        __finally { heap_.release(); }
    }
    bool enlist_threads() {
        for (auto& thread : threads_) {
            if (DetourUpdateThread(thread.handle.get()) != NO_ERROR) { return false; }
            if (pending_ != nullptr) {
                CONTEXT context{}; context.ContextFlags = CONTEXT_CONTROL;
                if (!GetThreadContext(thread.handle.get(), &context)) { return false; }
                thread.in_module = module_.contains(context.Rip);
            }
        }
        return true;
    }
    template <class Entry> void change(Entry& original, Entry hook, bool attach) {
        if (original == nullptr) { return; }
        const auto status = attach ? DetourAttach(reinterpret_cast<void**>(&original), reinterpret_cast<void*>(hook)) :
            DetourDetach(reinterpret_cast<void**>(&original), reinterpret_cast<void*>(hook));
        if (status != NO_ERROR) { failed_ = true; }
    }
    bool finish() {
        if (failed_) { return false; }
        const auto result = DetourTransactionCommit();
        started_ = false;
        if (result == NO_ERROR && pending_ != nullptr) {
            for (auto& thread : threads_) {
                if (thread.in_module) { pending_->push_back(std::move(thread.handle)); }
            }
        }
        return result == NO_ERROR;
    }
  private:
    bool collect_threads() {
        KernelResource snapshot(CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0));
        if (!snapshot) { return false; }
        THREADENTRY32 entry{}; entry.dwSize = sizeof entry;
        if (!Thread32First(snapshot.get(), &entry)) { return false; }
        do {
            if (entry.th32OwnerProcessID != GetCurrentProcessId() || entry.th32ThreadID == GetCurrentThreadId()) { continue; }
            KernelResource thread(OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_QUERY_INFORMATION, FALSE, entry.th32ThreadID));
            if (!thread) { if (GetLastError() == ERROR_INVALID_PARAMETER) { continue; } return false; }
            threads_.push_back({std::move(thread), false});
        } while (Thread32Next(snapshot.get(), &entry));
        return GetLastError() == ERROR_NO_MORE_FILES;
    }
    std::vector<TrackedThread> threads_;
    std::vector<KernelResource>* pending_;
    ModuleRange module_;
    CrtHeapGuard heap_;
    bool started_ = false;
    bool failed_ = false;
    bool prepared_ = false;
};

class ThreadPause {
  public:
    explicit ThreadPause(HANDLE thread) : thread_(thread), held_(SuspendThread(thread) != MAXDWORD) {}
    ~ThreadPause() { if (held_) { ResumeThread(thread_); } }
    bool held() const { return held_; }
  private:
    HANDLE thread_;
    bool held_;
};
} // namespace

bool thread_left_module(HANDLE thread, HMODULE module) {
    const auto range = module_range(module);
    if (range.size == 0) { return false; }
    DWORD exit_code = STILL_ACTIVE;
    if (GetExitCodeThread(thread, &exit_code) && exit_code != STILL_ACTIVE) { return true; }
    ThreadPause pause(thread);
    if (!pause.held()) { return false; }
    CONTEXT context{}; context.ContextFlags = CONTEXT_CONTROL;
    return GetThreadContext(thread, &context) && !range.contains(context.Rip);
}

static bool apply_transaction(HookTransaction& transaction, FunctionBindings& functions, bool attach) {
    if (!transaction.begin() || !transaction.enlist_threads()) { return false; }
    transaction.change(functions.add, &intercept_insert, attach);
    transaction.change(functions.erase, &intercept_erase, attach);
    transaction.change(functions.modify, &intercept_edit, attach);
    transaction.change(functions.rename, &intercept_rename, attach);
    transaction.change(functions.compare, &intercept_compare, attach);
    transaction.change(functions.search_one, &intercept_search_one, attach);
    transaction.change(functions.search_two, &intercept_search_two, attach);
    transaction.change(functions.extended_four, &intercept_extended_four, attach);
    transaction.change(functions.extended_five, &intercept_extended_five, attach);
    transaction.change(functions.connect, &intercept_connect, attach);
    transaction.change(functions.disconnect, &intercept_disconnect, attach);
    transaction.change(functions.bind, &intercept_bind, attach);
    return transaction.finish();
}

static bool protected_transaction(HookTransaction& transaction, FunctionBindings& functions, bool attach) {
    __try { return apply_transaction(transaction, functions, attach); }
    __finally { transaction.release(); }
}

bool update_hooks(FunctionBindings& functions, bool attach, std::vector<KernelResource>* pending) {
    if (!supported_hook_build()) { return false; }
    HookTransaction transaction(attach, pending);
    return protected_transaction(transaction, functions, attach);
}
} // namespace purplex_ldap
