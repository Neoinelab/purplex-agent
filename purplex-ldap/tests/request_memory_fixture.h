#pragma once
#include "request_memory.h"
#include <cstring>
#include <vector>

namespace ldap_test {

class RequestArena : public purplex_ldap::RequestMemory {
  public:
    explicit RequestArena(std::size_t bytes = 262144) : bytes_(bytes) {}
    void read(std::uintptr_t address, std::span<std::byte> destination) const override {
        if (address < 0x1000 || address - 0x1000 > bytes_.size() || destination.size() > bytes_.size() - (address - 0x1000)) {
            throw std::runtime_error("시험 주소 범위 초과");
        }
        std::memcpy(destination.data(), bytes_.data() + address - 0x1000, destination.size());
    }
    template <class Value> void put(std::size_t offset, Value value) { std::memcpy(bytes_.data() + offset, &value, sizeof value); }
    void text(std::size_t offset, std::string_view text) { std::memcpy(bytes_.data() + offset, text.data(), text.size()); }
    std::uintptr_t at(std::size_t offset) const { return 0x1000 + offset; }
    void slice(std::size_t object, std::size_t data, std::string_view value) {
        put<std::uint64_t>(object, value.size());
        put<std::uintptr_t>(object + 8, at(data));
        text(data, value);
    }
  private:
    std::vector<std::byte> bytes_;
};
} // namespace ldap_test
