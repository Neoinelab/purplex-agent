#pragma once
#include "quiescent_value.h"
#include <type_traits>

namespace purplex_ldap {
// /EHsc의 C++ 소멸자는 통과시키는 SEH에서 불리지 않으므로 해제는 __finally가 맡는다.
template <class Body> auto with_readers(ActiveReaders& readers, Body&& body) -> std::invoke_result_t<Body&> {
    readers.enter();
    __try { return body(); }
    __finally { readers.leave(); }
}
} // namespace purplex_ldap
