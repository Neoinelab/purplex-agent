// 정책 사용 중 표시를 켠 채 본문을 부르고, 어떤 예외로 끝나도 표시를 끄는 감싸기입니다(RPC-003 BR-2).
#pragma once

#include <type_traits>

#include "quiescent_value.h"

namespace purplex_hostkit {

// /EHsc의 C++ 소멸자는 통과시키는 SEH에서 불리지 않을 수 있으므로 해제는 __finally가 맡는다.
template <class Body> auto with_readers(ActiveReaders& readers, Body&& body) -> std::invoke_result_t<Body&> {
    const ActiveReaders::Generation entered = readers.enter();
    __try {
        return body();
    } __finally {
        readers.leave(entered);
    }
}

} // namespace purplex_hostkit
