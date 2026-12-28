// 후킹을 걸거나 푸는 순간 바뀌거나 지워질 자리에 스레드가 있으면 바꾸지 않는다.
#include <array>

#include "native_test.h"
#include "patch_safety.h"

using purplex_hostkit::attach_zone;
using purplex_hostkit::detach_zone;
using purplex_hostkit::in_any_zone;
using purplex_hostkit::ModuleRange;

PURPLEX_TEST(attaching_needs_the_overwritten_bytes_to_be_empty) {
    const std::array zones{attach_zone(0x5000), attach_zone(0x6000)};
    // 첫 바이트의 스레드는 새 점프를 처음부터 실행하므로 막지 않는다.
    check_that(!in_any_zone(0x5000, zones));
    check_that(in_any_zone(0x5001, zones));
    check_that(in_any_zone(0x6012, zones));
    check_that(!in_any_zone(0x5013, zones));
}

PURPLEX_TEST(detaching_needs_the_whole_trampoline_and_the_dll_to_be_empty) {
    const std::array zones{detach_zone(0x5000), ModuleRange{0x10000, 0x20000}};
    check_that(in_any_zone(0x5000, zones));
    // Detours가 놓치는 자리: 9번째 바이트부터와, 88번째 바이트의 들어오는 점프.
    check_that(in_any_zone(0x5008, zones));
    check_that(in_any_zone(0x5058, zones));
    check_that(in_any_zone(0x505F, zones));
    check_that(!in_any_zone(0x5060, zones));
    check_that(in_any_zone(0x10000, zones));
    check_that(!in_any_zone(0x20000, zones));
}

PURPLEX_TEST(no_zone_never_blocks) {
    check_that(!in_any_zone(0x5000, {}));
}
