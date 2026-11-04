# 공용 코어(헤더 전용). Phase 0 내용: contract_samples.h, native_test.h. LDAP·RPC 가 함께 링크합니다.
add_library(purplex-hostkit INTERFACE)
target_include_directories(purplex-hostkit INTERFACE "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_compile_features(purplex-hostkit INTERFACE cxx_std_20)

add_subdirectory(tests)
