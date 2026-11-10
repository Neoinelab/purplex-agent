#pragma once
#include "event_line.h"
#include "request_memory.h"
#include <cstdint>

namespace purplex_ldap {

struct RequestShape {
    int operation;
    std::uintptr_t message;
};

struct DecodedRequest {
    RequestEvent event;
    int scope = 0;
    bool oversized_attributes = false;
};

DecodedRequest decode_request(const RequestMemory& memory, RequestShape shape);
std::string decode_search_filter(const RequestMemory& memory, std::uintptr_t linked_filter);

// 검색 메시지의 필터 영역(오프셋 48, 80바이트)에 쓸, 어떤 속성도 요구하지 않는 presence다.
struct EmptySearchSelection {
    std::uint64_t next = 0;
    std::uint64_t kind = 8;
    std::uint64_t content[8]{};
};

} // namespace purplex_ldap
