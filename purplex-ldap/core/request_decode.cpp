#include "request_decode.h"
#include "purplex_rules.h"
#include <array>
#include <stdexcept>
#include <string_view>
#include <utility>
#include <vector>

namespace purplex_ldap {
namespace {

constexpr std::array<std::string_view, 8> kOperations = {"", "add", "delete", "modify", "modifydn", "search", "compare", "extended"};
constexpr std::array<std::string_view, 3> kScopes = {"base", "one", "subtree"};

// 상한을 넘은 목록은 일부도 이벤트에 싣지 않으므로(BR-3) 다 읽은 뒤에만 옮긴다.
void read_attributes(const RequestMemory& memory, MemoryField field, DecodedRequest& request) {
    auto node = request_field<std::uintptr_t>(memory, field);
    const std::size_t name_offset = request.event.operation == "modify" ? 16 : 8;
    std::vector<std::string> names;
    // 속성 이름은 판정에도 필요하므로 이벤트 상한과 별도로 4MiB까지 읽는다.
    std::size_t total = 0;
    while (node != 0) {
        if (names.size() >= kMaxAttributeCount) {
            throw InputLimitExceeded(InputLimit::attribute_count);
        }
        auto name = request_text(memory, {node, name_offset});
        total += name.size();
        if (total > kMaxAttributeBytes) {
            throw InputLimitExceeded(InputLimit::attribute_bytes);
        }
        names.push_back(std::move(name));
        node = request_value<std::uintptr_t>(memory, node);
    }
    request.oversized_attributes = names.size() > 1024;
    request.event.attributes = std::move(names);
}

std::uint64_t reported_value_size(const RequestMemory& memory, MemoryField field) {
    const auto size = request_field<std::uint64_t>(memory, field);
    return size > kMaxReportedValueSize ? kMaxReportedValueSize : size;
}

void read_search(const RequestMemory& memory, std::uintptr_t message, DecodedRequest& result) {
    const auto scope = request_field<std::uint32_t>(memory, {message, 32});
    if (scope > 2) {
        throw std::runtime_error("검색 범위 오류");
    }
    result.scope = static_cast<int>(scope) + 1;
    result.event.scope = kScopes[scope];
    result.event.filter = decode_search_filter(memory, field_address(message, 48));
    read_attributes(memory, {message, 128}, result);
}

// 칸을 읽는 순서가 곧 상한 초과 이벤트에 남는 칸의 순서다(BR-3 표). 칸은 다 읽은 뒤에만 채운다.
void read_fields(const RequestMemory& memory, RequestShape shape, DecodedRequest& result) {
    const auto message = shape.message;
    if (shape.operation == PURPLEX_RULES_LDAP_MODIFYDN) {
        result.event.dn = request_text(memory, {message, 24});
        result.event.new_dn = request_text(memory, {message, 40});
    } else if (shape.operation == PURPLEX_RULES_LDAP_EXTENDED) {
        result.event.oid = request_text(memory, {message, 16});
        result.event.request_value_size = reported_value_size(memory, {message, 32});
    } else {
        result.event.dn = request_text(memory, {message, 16});
        if (shape.operation == PURPLEX_RULES_LDAP_SEARCH) {
            read_search(memory, message, result);
        } else if (shape.operation == PURPLEX_RULES_LDAP_ADD || shape.operation == PURPLEX_RULES_LDAP_MODIFY) {
            read_attributes(memory, {message, 32}, result);
        } else if (shape.operation == PURPLEX_RULES_LDAP_COMPARE) {
            result.event.attributes.push_back(request_text(memory, {message, 32}));
            result.event.request_value_size = reported_value_size(memory, {message, 48});
        }
    }
}

DecodedRequest empty_request(RequestShape shape) {
    if (shape.operation < 1 || shape.operation > 7) {
        throw std::runtime_error("알 수 없는 LDAP 작업");
    }
    DecodedRequest result;
    result.event.operation = kOperations[static_cast<std::size_t>(shape.operation)];
    return result;
}

} // namespace

ReadOutcome read_request(const RequestMemory& memory, RequestShape shape) {
    ReadOutcome outcome{empty_request(shape)};
    try {
        read_fields(memory, shape, outcome.request);
    } catch (const InputLimitExceeded& exceeded) {
        outcome.exceeded = exceeded.limit;
    }
    return outcome;
}

DecodedRequest decode_request(const RequestMemory& memory, RequestShape shape) {
    DecodedRequest result = empty_request(shape);
    read_fields(memory, shape, result);
    return result;
}

} // namespace purplex_ldap
