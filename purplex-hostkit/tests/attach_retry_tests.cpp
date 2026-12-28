// 후킹을 거는 순간 스레드가 바뀌면 정해진 횟수만 다시 건다.
#include "attach_retry.h"
#include "native_test.h"

PURPLEX_TEST(a_thread_change_is_retried_up_to_five_attempts) {
    check_that(purplex_hostkit::retry_attach(1, true));
    check_that(purplex_hostkit::retry_attach(4, true));
    check_that(!purplex_hostkit::retry_attach(5, true));
}

PURPLEX_TEST(a_failure_without_a_thread_change_is_not_retried) {
    check_that(!purplex_hostkit::retry_attach(1, false));
}
