#pragma once
#include <memory>

namespace purplex_ldap {

// 원래 함수의 SEH는 전달하되 이 요청이 소유한 메모리는 반드시 먼저 정리한다.
template <class Resource, class Body>
auto with_request_cleanup(std::unique_ptr<Resource>& resource, Body&& body) {
    __try { return body(*resource); }
    __finally { resource.reset(); }
}

} // namespace purplex_ldap
