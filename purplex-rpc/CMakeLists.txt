
# 순수 코어(Win32 비의존). 후킹 DLL 과 테스트 exe 가 함께 링크합니다.
add_library(purplex-rpc-core STATIC core/binding_string.cpp core/peer_address.cpp core/call_input.cpp
    core/call_event_line.cpp core/rpc_policy.cpp core/protection_state.cpp core/counter_change.cpp
    core/dll_startup.cpp core/rule_intake.cpp core/protection_worker.cpp core/entry_points.cpp
    core/call_decode.cpp core/caller_token.cpp core/call_flow.cpp core/call_record.cpp)
target_include_directories(purplex-rpc-core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_link_libraries(purplex-rpc-core PUBLIC purplex-hostkit purplex-rules)
target_compile_options(purplex-rpc-core PRIVATE /WX)

# purplex-rpc.dll: RPC 프로세스 안의 hook 껍데기(host/)입니다(RPC-003).
# purplex-rules.dll은 자기 폴더의 전체 경로로 불러오려고 지연 로드합니다(BR-66). rpcrt4.dll 함수는 이름으로 찾으므로 링크하지 않습니다(BR-24).
add_library(purplex-rpc SHARED host/rpc_module.cpp host/protection_session.cpp host/startup_actions.cpp
    host/entry_hooks.cpp host/call_context.cpp host/runtime_calls.cpp)
target_link_libraries(purplex-rpc PRIVATE purplex-rpc-core purplex-hostkit-host purplex-rules advapi32 delayimp)
target_link_options(purplex-rpc PRIVATE /DELAYLOAD:purplex-rules.dll /DELAY:UNLOAD)
target_compile_options(purplex-rpc PRIVATE /WX)
purplex_add_version_resource(purplex-rpc "Purplex RPC protection")

add_subdirectory(tests)
