#include "native_test.h"

// CMake 대상 purplex-rules-core가 아직 없을 때만 빌드됩니다(CMakeLists.txt 참고).
PURPLEX_TEST(cmake_target_purplex_rules_core_must_exist_for_the_core_scenarios) {
    const bool purplex_rules_core_target_exists = false;
    check_that(purplex_rules_core_target_exists);
}
