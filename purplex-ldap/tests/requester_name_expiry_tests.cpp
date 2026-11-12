#include <cstdint>
#include <memory>
#include <string>

#include "event_stamp.h"
#include "native_test.h"
#include "requester_names.h"

namespace {

using purplex_hostkit::ActiveReaders;
using purplex_ldap::RequesterNames;

constexpr const char* kSid = "S-1-5-21-7";

// 테스트가 직접 옮기는 밀리초 시계다.
class StepClock : public purplex_hostkit::UnixClock {
  public:
    void set(std::int64_t now_ms) {
        now_ms_ = now_ms;
    }
    std::int64_t now_unix_ms() const override {
        return now_ms_;
    }

  private:
    std::int64_t now_ms_ = 0;
};

std::string sid_of(int index) {
    return "S-1-5-21-1000-" + std::to_string(index);
}
std::string name_of(int index) {
    return "CORP-user" + std::to_string(index);
}

// 요청 하나가 이 SID를 만난 것처럼 이름을 묻는다. 반환값이 곧 요청이 쓸 이름이다.
std::string ask(ActiveReaders& readers, RequesterNames& names, const std::string& sid) {
    ActiveReaders::Pin pin(readers);
    return names.name_or_sid(sid);
}

auto failing_lookup() {
    return [](const std::string&) {
        return std::string();
    };
}

// SID kSid를 0밀리초에 예약하고 조회가 실패해 실패 결과가 캐시에 들어간 상태로 만든다.
void fail_lookup_at_zero(ActiveReaders& readers, RequesterNames& names) {
    ask(readers, names, kSid);
    check_that(names.resolve_next(failing_lookup()));
    check_that(names.pending() == nullptr);
}

void check_request_after(std::int64_t elapsed_ms, bool reserved) {
    StepClock clock;
    ActiveReaders readers;
    RequesterNames names(readers, clock);
    fail_lookup_at_zero(readers, names);
    clock.set(elapsed_ms);
    // 실패 결과가 있는 동안 요청은 SID 문자열을 이름으로 쓴다.
    check_that(ask(readers, names, kSid) == kSid);
    check_that((names.pending() != nullptr) == reserved);
    if (reserved) {
        check_that(*names.pending() == kSid);
        check_that(names.resolve_next(failing_lookup()));
        // 예약은 한 번뿐이다.
        check_that(names.pending() == nullptr);
    }
}

} // namespace

// Scenario: LDAP-004/S-13 조회 실패 결과는 300초 동안만 다시 예약하지 않는다.
PURPLEX_TEST(a_failed_lookup_is_not_reserved_again_after_1_ms) {
    check_request_after(1, false);
}

// Scenario: LDAP-004/S-13 조회 실패 결과는 300초 동안만 다시 예약하지 않는다.
PURPLEX_TEST(a_failed_lookup_is_not_reserved_again_after_299999_ms) {
    check_request_after(299999, false);
}

// Scenario: LDAP-004/S-13 조회 실패 결과는 300초 동안만 다시 예약하지 않는다.
PURPLEX_TEST(a_failed_lookup_is_reserved_once_after_300000_ms) {
    check_request_after(300000, true);
}

// Scenario: LDAP-004/S-14 만료 뒤 다시 조회해 얻은 이름을 쓴다.
PURPLEX_TEST(an_expired_failure_is_replaced_by_the_name_from_the_new_lookup) {
    StepClock clock;
    ActiveReaders readers;
    RequesterNames names(readers, clock);
    fail_lookup_at_zero(readers, names);
    check_that(names.cached_count() == 1);
    clock.set(300000);
    ask(readers, names, kSid);
    check_that(names.resolve_next([](const std::string&) { return std::string("CORP-bob"); }));
    check_that(ask(readers, names, kSid) == "CORP-bob");
    check_that(names.cached_count() == 1);
}

// Scenario: LDAP-004/S-15 가득 찬 캐시에 새 이름을 넣으면 가장 먼저 넣은 항목이 빠진다.
PURPLEX_TEST(a_full_cache_drops_the_first_inserted_sid_when_a_new_name_arrives) {
    StepClock clock;
    ActiveReaders readers;
    RequesterNames names(readers, clock);
    for (int index = 0; index < 1024; ++index) {
        names.complete(sid_of(index), name_of(index));
    }
    check_that(names.cached_count() == 1024);
    // 캐시가 가득 차도 요청은 조회를 예약한다.
    const std::string fresh = sid_of(1024);
    check_that(ask(readers, names, fresh) == fresh);
    check_that(names.pending() != nullptr);
    check_that(*names.pending() == fresh);
    check_that(names.resolve_next([](const std::string&) { return std::string("CORP-new"); }));
    check_that(names.cached_count() == 1024);
    check_that(ask(readers, names, fresh) == "CORP-new");
    // 두 번째로 넣은 SID는 그대로 이름으로 찾아진다.
    check_that(ask(readers, names, sid_of(1)) == name_of(1));
    // 첫 번째로 넣은 SID는 빠져 SID 문자열이 쓰이고 다시 예약된다.
    check_that(ask(readers, names, sid_of(0)) == sid_of(0));
    check_that(names.pending() != nullptr);
    check_that(*names.pending() == sid_of(0));
}

// Scenario: LDAP-004/S-16 새 캐시를 공개하지 못하면 예약을 남기고 다음 차례에 넣는다.
PURPLEX_TEST(a_failed_publication_keeps_the_reservation_until_requests_finish) {
    StepClock clock;
    ActiveReaders readers;
    RequesterNames names(readers, clock);
    // 진행 중인 요청 하나가 이전 캐시를 계속 붙잡고 있다.
    auto request = std::make_unique<ActiveReaders::Pin>(readers);
    for (int index = 0; index < 64; ++index) {
        names.complete(sid_of(index), name_of(index));
    }
    names.name_or_sid("S-1-5-21-9");
    names.resolve_next([](const std::string&) { return std::string("CORP-carol"); });
    check_that(names.pending() != nullptr);
    check_that(*names.pending() == "S-1-5-21-9");
    // 요청이 모두 끝난 뒤 조회 스레드가 다시 처리하면 이름이 들어간다.
    request.reset();
    check_that(names.resolve_next([](const std::string&) { return std::string("CORP-carol"); }));
    check_that(names.pending() == nullptr);
    check_that(ask(readers, names, "S-1-5-21-9") == "CORP-carol");
}
