# purplex-ldap/CMakeLists.txt 가 add_subdirectory(tests) 로 붙입니다(LDAP-001 구현자가 더합니다).
# 정적 라이브러리 purplex-ldap-core(순수 core/ 코드, 헤더 event_line.h 를 공개 include 로 노출)와
# purplex-hostkit 대상이 먼저 있어야 합니다. 테스트 exe 는 core 를 직접 링크하므로 Win32 의존이 없습니다.
add_executable(purplex-ldap-tests
    main.cpp
    event_line_tests.cpp
    hook_policy_tests.cpp
    request_decode_tests.cpp
    requester_names_tests.cpp
    review_regression_tests.cpp
    request_fault_tests.cpp
    diagnostic_journal_tests.cpp
    management_line_tests.cpp
    connection_directory_tests.cpp
    input_limit_tests.cpp
    request_flow_tests.cpp
    requester_name_expiry_tests.cpp
    unload_policy_tests.cpp
    counter_report_tests.cpp
    unrecorded_connection_tests.cpp
    first_document_wait_tests.cpp
    release_reasons_tests.cpp
    empty_policy_tests.cpp
    input_limit_settings_tests.cpp
    input_limit_flow_tests.cpp
)
target_link_libraries(purplex-ldap-tests PRIVATE purplex-ldap-core purplex-hostkit)

# 저장소 루트에서 실행해야 빌드 트리 밖에서도 표본 리더가 contracts/ 를 찾습니다.
add_test(NAME purplex-ldap-tests COMMAND purplex-ldap-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")
