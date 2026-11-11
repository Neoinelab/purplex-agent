#include <string>

#include "input_limit.h"
#include "limit_builders.h"
#include "native_test.h"
#include "request_decode.h"

namespace {

using ldap_test::RequestArena;

constexpr int kAdd = 1;
constexpr int kDelete = 2;
constexpr int kModify = 3;
constexpr int kSearch = 5;
constexpr int kCompare = 6;
constexpr int kExtended = 7;

// 요청을 읽고 어떤 상한을 넘었는지 이름으로 돌려준다. 넘지 않았으면 빈 문자열이다.
std::string exceeded_name(RequestArena& arena, int operation) {
    const auto outcome = purplex_ldap::read_request(arena, {operation, arena.at(0)});
    return std::string(purplex_ldap::input_limit_name(outcome.exceeded));
}

std::string delete_with_dn_of(std::size_t length) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::set_text(arena, 16, length, ldap_test::kBigData);
    return exceeded_name(arena, kDelete);
}

std::string search_with_nested_filter(std::size_t depth) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_nested_filter(arena, depth);
    return exceeded_name(arena, kSearch);
}

std::string search_with_filter_items(std::size_t leaves) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_and_of_presence(arena, leaves);
    return exceeded_name(arena, kSearch);
}

std::string search_with_equality_value_of(std::size_t length) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_equality(arena, length);
    return exceeded_name(arena, kSearch);
}

std::string add_with_attributes(std::size_t count) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::put_attribute_chain(arena, 32, {count, 8, 2, 0});
    return exceeded_name(arena, kAdd);
}

std::string modify_with_names(const ldap_test::AttributeChain& chain) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::put_attribute_chain(arena, 32, chain);
    return exceeded_name(arena, kModify);
}

} // namespace

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(delete_with_a_1048576_byte_dn_is_read) {
    check_that(delete_with_dn_of(1048576).empty());
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(delete_with_a_1048577_byte_dn_exceeds_string_bytes) {
    check_that(delete_with_dn_of(1048577) == "string_bytes");
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_nested_32_deep_is_read) {
    check_that(search_with_nested_filter(32).empty());
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_nested_33_deep_exceeds_filter_depth) {
    check_that(search_with_nested_filter(33) == "filter_depth");
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_with_65536_items_is_read) {
    check_that(search_with_filter_items(65535).empty());
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_with_65537_items_exceeds_filter_items) {
    check_that(search_with_filter_items(65536) == "filter_items");
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_text_of_exactly_1048576_bytes_is_read) {
    // 같음 조건의 글자는 "(cn=" + 값 + ")" 이므로 값 1048571바이트가 정확히 1048576바이트다.
    check_that(search_with_equality_value_of(1048571).empty());
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_text_of_1048577_bytes_exceeds_filter_bytes) {
    check_that(search_with_equality_value_of(1048572) == "filter_bytes");
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(search_filter_made_of_two_600000_byte_values_exceeds_filter_bytes) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_and_of_two_equalities(arena, 600000);
    check_that(exceeded_name(arena, kSearch) == "filter_bytes");
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(add_with_65536_attributes_is_read) {
    check_that(add_with_attributes(65536).empty());
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(add_with_65537_attributes_exceeds_attribute_count) {
    check_that(add_with_attributes(65537) == "attribute_count");
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(modify_with_attribute_names_totaling_4194304_bytes_is_read) {
    check_that(modify_with_names({4, 16, 1048576, 0}).empty());
}

// Scenario: LDAP-004/S-01 상한의 값까지는 읽고 넘으면 상한 초과가 된다.
PURPLEX_TEST(modify_with_attribute_names_totaling_4194305_bytes_exceeds_attribute_bytes) {
    check_that(modify_with_names({5, 16, 1048576, 1}) == "attribute_bytes");
}

// Scenario: LDAP-004/S-03 확장·비교 값의 크기는 요청을 막지 않고 이벤트 크기만 자른다.
PURPLEX_TEST(extended_value_size_of_1048576_is_not_a_limit_and_is_reported_as_is) {
    RequestArena arena;
    arena.slice(16, 1024, "1.2.3");
    arena.put<std::uint64_t>(32, 1048576);
    const auto outcome = purplex_ldap::read_request(arena, {kExtended, arena.at(0)});
    check_that(outcome.exceeded == purplex_ldap::InputLimit::none);
    check_that(outcome.request.event.request_value_size == 1048576);
}

// Scenario: LDAP-004/S-03 확장·비교 값의 크기는 요청을 막지 않고 이벤트 크기만 자른다.
PURPLEX_TEST(extended_value_size_of_1048577_is_not_a_limit_and_is_cut_to_1048576) {
    RequestArena arena;
    arena.slice(16, 1024, "1.2.3");
    arena.put<std::uint64_t>(32, 1048577);
    const auto outcome = purplex_ldap::read_request(arena, {kExtended, arena.at(0)});
    check_that(outcome.exceeded == purplex_ldap::InputLimit::none);
    check_that(outcome.request.event.oid == "1.2.3");
    check_that(outcome.request.event.request_value_size == 1048576);
}

// Scenario: LDAP-004/S-03 확장·비교 값의 크기는 요청을 막지 않고 이벤트 크기만 자른다.
PURPLEX_TEST(compare_value_size_of_a_terabyte_is_not_a_limit_and_is_cut_to_1048576) {
    RequestArena arena;
    arena.slice(16, 1024, "CN=x");
    arena.slice(32, 2048, "cn");
    arena.put<std::uint64_t>(48, 1099511627776ULL);
    const auto outcome = purplex_ldap::read_request(arena, {kCompare, arena.at(0)});
    check_that(outcome.exceeded == purplex_ldap::InputLimit::none);
    check_that(outcome.request.event.attributes.size() == 1);
    check_that(outcome.request.event.request_value_size == 1048576);
}

// Scenario: LDAP-004/S-03 확장·비교 값의 크기는 요청을 막지 않고 이벤트 크기만 자른다.
PURPLEX_TEST(compare_value_size_of_10_stays_10) {
    RequestArena arena;
    arena.slice(16, 1024, "CN=x");
    arena.slice(32, 2048, "cn");
    arena.put<std::uint64_t>(48, 10);
    const auto outcome = purplex_ldap::read_request(arena, {kCompare, arena.at(0)});
    check_that(outcome.exceeded == purplex_ldap::InputLimit::none);
    check_that(outcome.request.event.request_value_size == 10);
}
