// LDAP·RPC DLL이 함께 쓰는 Windows 자원 래퍼입니다(RPC-003 BR-1). 새 코드는 CloseHandle을 직접 부르지 않습니다.
#pragma once

#ifndef NOMINMAX
#    define NOMINMAX
#endif
// LDAP host가 소켓 구조체를 쓰므로 winsock2.h를 windows.h보다 먼저 둡니다(빈 줄로 나눠 정렬되지 않게 함).
#include <winsock2.h>

#include <windows.h>

#include <memory>
#include <utility>

namespace purplex_hostkit {

class KernelResource {
  public:
    explicit KernelResource(HANDLE value = nullptr) :
        value_(value == INVALID_HANDLE_VALUE ? nullptr : value) {}
    KernelResource(const KernelResource&) = delete;
    KernelResource& operator=(const KernelResource&) = delete;
    KernelResource(KernelResource&& other) noexcept : value_(std::exchange(other.value_, nullptr)) {}
    KernelResource& operator=(KernelResource&& other) noexcept {
        if (this != &other) {
            reset(std::exchange(other.value_, nullptr));
        }
        return *this;
    }
    ~KernelResource() {
        reset();
    }
    HANDLE get() const {
        return value_;
    }
    explicit operator bool() const {
        return value_ != nullptr;
    }
    void reset(HANDLE next = nullptr) {
        if (value_ != nullptr) {
            CloseHandle(value_);
        }
        value_ = next == INVALID_HANDLE_VALUE ? nullptr : next;
    }

  private:
    HANDLE value_;
};

struct ViewRelease {
    void operator()(const void* address) const {
        UnmapViewOfFile(address);
    }
};
struct ModuleRelease {
    void operator()(HINSTANCE__* module) const {
        FreeLibrary(module);
    }
};
struct LocalRelease {
    void operator()(void* address) const {
        LocalFree(address);
    }
};

using MemoryView = std::unique_ptr<const void, ViewRelease>;
using LoadedModule = std::unique_ptr<HINSTANCE__, ModuleRelease>;
using LocalMemory = std::unique_ptr<void, LocalRelease>;

} // namespace purplex_hostkit
