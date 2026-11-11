#pragma once
#include "windows_resources.h"
#include "purplex_rules.h"
#include "unload_policy.h"
#include <vector>

namespace purplex_ldap {

// metrics:allow-params ntdsai의 요청 함수 호출 규약은 인자 8개다.
using StandardEntry = int (*)(void*, void*, void*, void*, void**, void**, void*, void*);
// metrics:allow-params ntdsai의 삭제·이름 변경 호출 규약은 인자 9개다.
using SuffixEntry = int (*)(void*, void*, void*, void*, void**, void**, void*, void*, int);
// metrics:allow-params ntdsai의 검색 버전 1 호출 규약은 인자 13개다.
using SearchOneEntry = int (*)(void*, void*, void*, void*, void*, ULONG, void*, void**, void**, void*, void*, void*, void**);
// metrics:allow-params ntdsai의 검색 버전 2 호출 규약은 인자 14개다.
using SearchTwoEntry = int (*)(void*, void*, void*, void*, void*, ULONG, void*, void**, void**, void*, void*, void*, void*, void**);
// metrics:allow-params ntdsai의 확장 버전 4 호출 규약은 인자 9개다.
using ExtendedFourEntry = int (*)(void*, void*, void*, void*, void**, void*, void*, void*, void*);
// metrics:allow-params ntdsai의 확장 버전 5 호출 규약은 인자 10개다.
using ExtendedFiveEntry = int (*)(void*, void*, void*, void*, void**, void**, void*, void*, void*, void*);
// metrics:allow-params ntdsai의 연결 생성 호출 규약은 인자 5개다.
using ConnectionEntry = int (*)(void*, sockaddr*, DWORD, void*, void*);
using DisconnectEntry = void (*)(void*);
// metrics:allow-params ntdsai의 인증 정보 설정 호출 규약은 인자 6개다.
using BindEntry = HRESULT (*)(void*, void*, ULONG, ULONG, int, void*);
using BoundNameEntry = void (*)(void*, wchar_t**);
using CurrentSidEntry = ULONG (*)(void*, void**);
using ImpersonationEntry = void (*)();

struct FunctionBindings {
    StandardEntry add = nullptr;
    SuffixEntry erase = nullptr;
    StandardEntry modify = nullptr;
    SuffixEntry rename = nullptr;
    StandardEntry compare = nullptr;
    SearchOneEntry search_one = nullptr;
    SearchTwoEntry search_two = nullptr;
    ExtendedFourEntry extended_four = nullptr;
    ExtendedFiveEntry extended_five = nullptr;
    ConnectionEntry connect = nullptr;
    DisconnectEntry disconnect = nullptr;
    BindEntry bind = nullptr;
    BoundNameEntry bound_name = nullptr;
    CurrentSidEntry current_sid = nullptr;
    ImpersonationEntry impersonate = nullptr;
    ImpersonationEntry revert = nullptr;
};

bool bind_functions(FunctionBindings& bindings, const PurplexRulesHookOffsets& offsets);
bool supported_hook_build();
bool update_hooks(FunctionBindings& bindings, bool attach, std::vector<KernelResource>* pending = nullptr);
bool thread_left_module(HANDLE thread, HMODULE module);
// 크기를 읽지 못하면 빈 범위({0, 0})다.
ModuleRange module_range(HMODULE module);
// 작업 스레드를 뺀 모든 스레드의 명령 위치가 DLL 밖인 목록을 한 번 찍을 때까지 10ms마다 다시 찍는다(LDAP-004 BR-22 6번).
void wait_until_threads_leave(HMODULE module);

} // namespace purplex_ldap
