// RPC 바인딩 문자열을 프로토콜, 주소, 끝점으로 나눕니다(RPC-001 4.2절).
// 입력을 가리키는 view만 돌려주므로 후킹 스레드에서 할당이 없습니다. 결과는 입력보다 오래 쓰지 않습니다.
#pragma once

#include <string_view>

namespace purplex_rpc {

struct BindingParts {
    std::string_view protocol;
    std::string_view address;
    std::string_view endpoint;
};

// 첫 콜론이 없으면 셋 다 빈 글자입니다. 첫 콜론 앞의 "개체UUID@"는 버리고,
// 끝점은 대괄호 안에서 첫 쉼표나 닫는 대괄호 앞까지입니다(닫는 대괄호가 없으면 빈 글자).
BindingParts split_binding(std::string_view binding);

} // namespace purplex_rpc
