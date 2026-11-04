#include "alloc_counter.h"

#include <malloc.h>

#include <atomic>
#include <cstdlib>
#include <new>

namespace {

struct Counter {
    std::atomic<bool> armed{false};
    std::atomic<std::size_t> calls{0};
};

Counter& counter() {
    static Counter instance;
    return instance;
}

void note_call() {
    if (counter().armed.load(std::memory_order_relaxed)) {
        counter().calls.fetch_add(1, std::memory_order_relaxed);
    }
}

// operator new를 대체하려면 아래에 원시 할당자가 필요하며, 테스트에서 그것을 쓰는 곳은 여기뿐입니다.
void* take(std::size_t size) {
    note_call();
    void* memory = std::malloc(size == 0 ? 1 : size);
    if (memory == nullptr) {
        throw std::bad_alloc();
    }
    return memory;
}

void* take_aligned(std::size_t size, std::align_val_t alignment) {
    note_call();
    void* memory = _aligned_malloc(size == 0 ? 1 : size, static_cast<std::size_t>(alignment));
    if (memory == nullptr) {
        throw std::bad_alloc();
    }
    return memory;
}

} // namespace

namespace alloc_probe {

void arm() {
    counter().calls.store(0);
    counter().armed.store(true);
}

std::size_t disarm() {
    counter().armed.store(false);
    return counter().calls.load();
}

} // namespace alloc_probe

void* operator new(std::size_t size) {
    return take(size);
}

void* operator new[](std::size_t size) {
    return take(size);
}

void* operator new(std::size_t size, std::align_val_t alignment) {
    return take_aligned(size, alignment);
}

void* operator new[](std::size_t size, std::align_val_t alignment) {
    return take_aligned(size, alignment);
}

void operator delete(void* memory) noexcept {
    std::free(memory);
}

void operator delete[](void* memory) noexcept {
    std::free(memory);
}

void operator delete(void* memory, std::size_t) noexcept {
    std::free(memory);
}

void operator delete[](void* memory, std::size_t) noexcept {
    std::free(memory);
}

void operator delete(void* memory, std::align_val_t) noexcept {
    _aligned_free(memory);
}

void operator delete[](void* memory, std::align_val_t) noexcept {
    _aligned_free(memory);
}

void operator delete(void* memory, std::size_t, std::align_val_t) noexcept {
    _aligned_free(memory);
}

void operator delete[](void* memory, std::size_t, std::align_val_t) noexcept {
    _aligned_free(memory);
}
