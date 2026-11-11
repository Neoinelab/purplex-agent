# purplex-rpc.dll: Phase 0 에서는 빈 DLL 입니다. 빌드 순서를 고정하려고 purplex-rules, purplex-hostkit 의존만 선언합니다.
add_library(purplex-rpc SHARED host/rpc_module.cpp)
target_link_libraries(purplex-rpc PRIVATE purplex-rules purplex-hostkit)
target_compile_options(purplex-rpc PRIVATE /WX)

# 순수 코어(Win32 비의존). 후킹 DLL 과 테스트 exe 가 함께 링크합니다.
add_library(purplex-rpc-core STATIC core/binding_string.cpp core/peer_address.cpp core/call_input.cpp
    core/call_event_line.cpp)
target_include_directories(purplex-rpc-core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_link_libraries(purplex-rpc-core PUBLIC purplex-hostkit purplex-rules)
target_compile_options(purplex-rpc-core PRIVATE /WX)

add_subdirectory(tests)
