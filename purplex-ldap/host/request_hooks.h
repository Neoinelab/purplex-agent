#pragma once
#include "function_bindings.h"

namespace purplex_ldap {

// metrics:allow-params ntdsai의 추가 요청 호출 규약.
int intercept_insert(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second);
// metrics:allow-params ntdsai의 삭제 요청 호출 규약.
int intercept_erase(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second, int extra);
// metrics:allow-params ntdsai의 수정 요청 호출 규약.
int intercept_edit(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second);
// metrics:allow-params ntdsai의 이름 변경 호출 규약.
int intercept_rename(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second, int extra);
// metrics:allow-params ntdsai의 비교 요청 호출 규약.
int intercept_compare(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second);
// metrics:allow-params ntdsai의 검색 버전 1 호출 규약.
int intercept_search_one(void*, void*, void*, void*, void*, ULONG, void*, void**, void**, void*, void*, void*, void**);
// metrics:allow-params ntdsai의 검색 버전 2 호출 규약.
int intercept_search_two(void*, void*, void*, void*, void*, ULONG, void*, void**, void**, void*, void*, void*, void*, void**);
// metrics:allow-params ntdsai의 확장 버전 4 호출 규약.
int intercept_extended_four(void*, void*, void*, void*, void**, void*, void*, void*, void*);
// metrics:allow-params ntdsai의 확장 버전 5 호출 규약.
int intercept_extended_five(void*, void*, void*, void*, void**, void**, void*, void*, void*, void*);
// metrics:allow-params ntdsai의 연결 생성 호출 규약.
int intercept_connect(void*, sockaddr*, DWORD, void*, void*);
void intercept_disconnect(void*);
// metrics:allow-params ntdsai의 인증 정보 설정 호출 규약.
HRESULT intercept_bind(void*, void*, ULONG, ULONG, int, void*);

} // namespace purplex_ldap
