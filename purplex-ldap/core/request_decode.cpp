#include "request_decode.h"
#include "purplex_rules.h"
#include <array>
#include <stdexcept>
#include <string_view>

namespace purplex_ldap {
namespace {

constexpr std::array<std::string_view, 8> kOperations = {"", "add", "delete", "modify", "modifydn", "search", "compare", "extended"};

void read_attributes(const RequestMemory& memory, MemoryField field, DecodedRequest& request) {
    auto node = request_field<std::uintptr_t>(memory, field);
    const std::size_t name_offset = request.event.operation == "modify" ? 16 : 8;
    // 속성 이름은 판정에도 필요하므로 이벤트 상한과 별도로 4MiB까지 읽는다.
    std::size_t total = 0;
    while (node != 0) {
        if (request.event.attributes.size() >= 65536) { throw std::runtime_error("속성 목록 상한 초과"); }
        auto name = request_text(memory, {node, name_offset});
        total += name.size();
        if (total > 4194304) { throw std::runtime_error("속성 바이트 상한 초과"); }
        request.event.attributes.push_back(std::move(name));
        node = request_value<std::uintptr_t>(memory, node);
    }
    request.oversized_attributes = request.event.attributes.size() > 1024;
}

} // namespace

DecodedRequest decode_request(const RequestMemory& memory, RequestShape shape) {
    if (shape.operation < 1 || shape.operation > 7) { throw std::runtime_error("알 수 없는 LDAP 작업"); }
    DecodedRequest result;
    result.event.operation = kOperations[static_cast<std::size_t>(shape.operation)];
    const auto message = shape.message;
    if (shape.operation == PURPLEX_RULES_LDAP_MODIFYDN) {
        result.event.dn = request_text(memory, {message, 24});
        result.event.new_dn = request_text(memory, {message, 40});
    } else if (shape.operation == PURPLEX_RULES_LDAP_EXTENDED) {
        result.event.oid = request_text(memory, {message, 16});
        result.event.request_value_size = request_field<std::uint64_t>(memory, {message, 32});
        if (result.event.request_value_size > kMaxFieldBytes) { throw std::runtime_error("확장 데이터 상한 초과"); }
    } else {
        result.event.dn = request_text(memory, {message, 16});
        if (shape.operation == PURPLEX_RULES_LDAP_SEARCH) {
            const auto scope = request_field<std::uint32_t>(memory, {message, 32});
            if (scope > 2) { throw std::runtime_error("검색 범위 오류"); }
            result.scope = static_cast<int>(scope) + 1;
            constexpr std::array<std::string_view, 3> names = {"base", "one", "subtree"};
            result.event.scope = names[scope];
            result.event.filter = decode_search_filter(memory, field_address(message, 48));
            read_attributes(memory, {message, 128}, result);
        } else if (shape.operation == PURPLEX_RULES_LDAP_ADD || shape.operation == PURPLEX_RULES_LDAP_MODIFY) {
            read_attributes(memory, {message, 32}, result);
        } else if (shape.operation == PURPLEX_RULES_LDAP_COMPARE) {
            result.event.attributes.push_back(request_text(memory, {message, 32}));
            result.event.request_value_size = request_field<std::uint64_t>(memory, {message, 48});
            if (result.event.request_value_size > kMaxFieldBytes) { throw std::runtime_error("비교 데이터 상한 초과"); }
        }
    }
    return result;
}

} // namespace purplex_ldap
