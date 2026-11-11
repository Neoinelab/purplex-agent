# 공용 코어. LDAP·RPC 가 함께 링크합니다. 테스트 지원 헤더(contract_samples.h, native_test.h)도 같은 include 폴더로 나갑니다.
add_library(purplex-hostkit STATIC
    core/shared_rule_header.cpp
    core/event_queue.cpp
    core/json_line.cpp
    core/management_line.cpp
)
target_include_directories(purplex-hostkit PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_compile_features(purplex-hostkit PUBLIC cxx_std_20)
target_compile_options(purplex-hostkit PRIVATE /WX)

add_subdirectory(tests)
