# purplex-hostkit/CMakeLists.txt 가 add_subdirectory(tests) 로 붙입니다.
# 헤더 전용 INTERFACE 대상 purplex-hostkit(공개 include 폴더 core/)이 먼저 있어야 합니다.
add_executable(purplex-hostkit-tests
    main.cpp
    contract_samples_tests.cpp
)
target_link_libraries(purplex-hostkit-tests PRIVATE purplex-hostkit)

add_test(NAME purplex-hostkit-tests COMMAND purplex-hostkit-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")
