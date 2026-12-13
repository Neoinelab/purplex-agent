# purplex-rpc/CMakeLists.txt 가 add_subdirectory(tests) 로 붙입니다(RPC-001).
# 정적 라이브러리 purplex-rpc-core(순수 core/ 코드, 공개 include 폴더 core/)가 먼저 있어야 합니다.
# purplex-rpc-core 는 purplex-hostkit 과 purplex-rules 를 PUBLIC 으로 링크해야 합니다(관리 줄·판정 ABI 헤더).
# 테스트 exe 는 core 를 직접 링크하므로 Win32 의존이 없습니다.
add_executable(purplex-rpc-tests
    main.cpp
    binding_split_tests.cpp
    peer_text_tests.cpp
    judge_input_tests.cpp
    call_event_tests.cpp
    shared_header_tests.cpp
    dll_startup_tests.cpp
    first_document_tests.cpp
    channel_open_tests.cpp
    first_document_failure_tests.cpp
    empty_rules_tests.cpp
    rule_intake_tests.cpp
    rule_intake_edge_tests.cpp
    entry_point_tests.cpp
    call_decode_tests.cpp
    counter_report_flow_tests.cpp
    call_token_tests.cpp
    call_local_tests.cpp
    call_errors_tests.cpp
    call_policy_swap_tests.cpp
    sender_wake_tests.cpp
    report_interval_intake_tests.cpp
)
target_link_libraries(purplex-rpc-tests PRIVATE purplex-rpc-core purplex-hostkit purplex-rules)
# 공유 메모리 기준 구현(shared_image.h)을 hostkit 테스트와 함께 씁니다.
target_include_directories(purplex-rpc-tests PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/../../purplex-hostkit/tests")

# 저장소 루트에서 실행해야 빌드 트리 밖에서도 표본 리더가 contracts/ 를 찾습니다.
add_test(NAME purplex-rpc-tests COMMAND purplex-rpc-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")
