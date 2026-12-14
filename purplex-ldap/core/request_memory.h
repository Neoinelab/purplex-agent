#pragma once
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <limits>
#include <span>
#include <stdexcept>
#include <string>

#include "input_limit.h"

namespace purplex_ldap {

class RequestMemory {
  public:
    virtual ~RequestMemory() = default;
    virtual void read(std::uintptr_t address, std::span<std::byte> destination) const = 0;
};

inline std::uintptr_t field_address(std::uintptr_t address, std::size_t offset) {
    if (address == 0 || offset > UINTPTR_MAX - address) { throw std::runtime_error("요청 주소 오류"); }
    return address + offset;
}

template <class Value> Value request_value(const RequestMemory& memory, std::uintptr_t address) {
    Value value{};
    memory.read(address, std::as_writable_bytes(std::span<Value>(&value, 1)));
    return value;
}

struct MemoryField {
    std::uintptr_t object;
    std::size_t offset;
};

template <class Value> Value request_field(const RequestMemory& memory, MemoryField field) {
    return request_value<Value>(memory, field_address(field.object, field.offset));
}

// ntdsai의 길이와 포인터 쌍만 해석한다. 실제 메모리 접근은 host의 예외 울타리가 감싼다.
// max_bytes 는 정책의 maxFieldBytes 다(LDAP-008 BR-23).
inline std::string request_text(const RequestMemory& memory, MemoryField field, std::uint32_t max_bytes) {
    const auto length = request_field<std::uint64_t>(memory, field);
    const auto pointer = request_field<std::uintptr_t>(memory, {field.object, field.offset + 8});
    if (pointer == 0) { return {}; }
    if (length > max_bytes) { throw InputLimitExceeded(InputLimit::string_bytes); }
    std::string result(static_cast<std::size_t>(length), '\0');
    memory.read(pointer, std::as_writable_bytes(std::span<char>(result.data(), result.size())));
    return result;
}

} // namespace purplex_ldap
