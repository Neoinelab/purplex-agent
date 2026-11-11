#pragma once
#include "event_line.h"
#include "input_limit.h"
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

// 상한을 넘으면 그때까지 다 읽은 칸만 채운 요청과 넘은 상한을 돌려준다(LDAP-004 BR-3).
// 해석 오류와 메모리 오류는 그대로 던져 울타리가 판정 전 오류(fail-open)로 처리하게 한다(BR-5, BR-6).
struct ReadOutcome {
    DecodedRequest request;
    InputLimit exceeded = InputLimit::none;
};

ReadOutcome read_request(const RequestMemory& memory, RequestShape shape);
// 아래 둘은 상한을 넘으면 InputLimitExceeded를 던진다.
DecodedRequest decode_request(const RequestMemory& memory, RequestShape shape);
std::string decode_search_filter(const RequestMemory& memory, std::uintptr_t linked_filter);

// 검색 메시지의 필터 영역(오프셋 48, 80바이트)에 쓸, 어떤 속성도 요구하지 않는 presence다.
struct EmptySearchSelection {
    std::uint64_t next = 0;
    std::uint64_t kind = 8;
    std::uint64_t content[8]{};
};

} // namespace purplex_ldap
