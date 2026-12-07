# 순수 코어(Win32 비의존). 후킹 DLL 과 테스트 exe 가 함께 링크합니다.
add_library(purplex-ldap-core STATIC core/event_line.cpp core/request_decode.cpp core/filter_decode.cpp
    core/policy_document.cpp core/connection_directory.cpp core/diagnostic_journal.cpp)
target_include_directories(purplex-ldap-core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_link_libraries(purplex-ldap-core PUBLIC purplex-hostkit purplex-rules)
target_compile_options(purplex-ldap-core PRIVATE /WX)

# Detours 와 공용 Windows 부품은 purplex-hostkit-host 가 가져옵니다(RPC-003 BR-1).
add_library(purplex-ldap SHARED host/ldap_module.cpp host/module_session.cpp host/rule_receiver.cpp
    host/host_runtime.cpp host/function_bindings.cpp host/hook_transaction.cpp host/change_hooks.cpp
    host/query_hooks.cpp host/connection_hooks.cpp host/request_dispatch.cpp host/request_identity.cpp
    host/event_transmitter.cpp host/background_identity.cpp host/diagnostic_writer.cpp host/diagnostic_file.cpp
    host/thread_departure.cpp)
target_link_libraries(purplex-ldap PRIVATE purplex-ldap-core purplex-hostkit purplex-hostkit-host ws2_32 advapi32 delayimp)
target_link_options(purplex-ldap PRIVATE /DELAYLOAD:purplex-rules.dll /DELAY:UNLOAD)
target_compile_options(purplex-ldap PRIVATE /WX)
purplex_add_version_resource(purplex-ldap "Purplex LDAP protection")

add_subdirectory(tests)
