# purplex-hostkit/CMakeLists.txt 가 add_subdirectory(tests) 로 붙입니다.
# 정적 라이브러리 대상 purplex-hostkit(공개 include 폴더 core/)이 먼저 있어야 합니다.
add_executable(purplex-hostkit-tests
    main.cpp
    contract_samples_tests.cpp
    report_tests.cpp
    shared_memory_read_tests.cpp
    shared_memory_race_tests.cpp
    event_queue_tests.cpp
    event_stamp_retry_tests.cpp
    fault_barrier_tests.cpp
    trust_judgement_tests.cpp
    removal_report_tests.cpp
    report_interval_tests.cpp
    counter_report_interval_tests.cpp
    attach_retry_tests.cpp
    patch_safety_tests.cpp
    quiescent_value_tests.cpp
)
target_link_libraries(purplex-hostkit-tests PRIVATE purplex-hostkit)

add_test(NAME purplex-hostkit-tests COMMAND purplex-hostkit-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")
