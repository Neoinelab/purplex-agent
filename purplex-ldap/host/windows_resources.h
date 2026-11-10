#pragma once
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <winsock2.h>
#include <windows.h>
#include <memory>
#include <utility>

namespace purplex_ldap {

class KernelResource {
  public:
    explicit KernelResource(HANDLE value = nullptr) : value_(value == INVALID_HANDLE_VALUE ? nullptr : value) {}
    KernelResource(const KernelResource&) = delete;
    KernelResource& operator=(const KernelResource&) = delete;
    KernelResource(KernelResource&& other) noexcept : value_(std::exchange(other.value_, nullptr)) {}
    KernelResource& operator=(KernelResource&& other) noexcept {
        if (this != &other) { reset(std::exchange(other.value_, nullptr)); }
        return *this;
    }
    ~KernelResource() { reset(); }
    HANDLE get() const { return value_; }
    explicit operator bool() const { return value_ != nullptr; }
    void reset(HANDLE next = nullptr) { if (value_ != nullptr) { CloseHandle(value_); } value_ = next == INVALID_HANDLE_VALUE ? nullptr : next; }
  private:
    HANDLE value_;
};
struct ViewRelease { void operator()(const void* address) const { UnmapViewOfFile(address); } };
struct ModuleRelease { void operator()(HINSTANCE__* module) const { FreeLibrary(module); } };
struct LocalRelease { void operator()(void* address) const { LocalFree(address); } };
using MemoryView = std::unique_ptr<const void, ViewRelease>;
using LoadedModule = std::unique_ptr<HINSTANCE__, ModuleRelease>;
using LocalMemory = std::unique_ptr<void, LocalRelease>;

} // namespace purplex_ldap
