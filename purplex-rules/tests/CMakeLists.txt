# purplex-rules/CMakeLists.txt 가 add_subdirectory(tests) 로 붙입니다.
# 공유 라이브러리 purplex-rules(공개 include 폴더 core/)와 헤더 전용 purplex-hostkit 대상이 먼저 있어야 합니다.
add_executable(purplex-rules-tests
    main.cpp
    abi_version_tests.cpp
    empty_rule_fixture_tests.cpp
    empty_document_tests.cpp
    size_limit_tests.cpp
    invalid_argument_tests.cpp
    null_safety_tests.cpp
    export_fence_tests.cpp
)
target_link_libraries(purplex-rules-tests PRIVATE purplex-rules purplex-hostkit)

# 저장소 루트에서 실행해야 빌드 트리 밖에서도 표본 리더가 contracts/ 를 찾습니다.
add_test(NAME purplex-rules-tests COMMAND purplex-rules-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")
