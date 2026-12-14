// LDAP-008: 정책 문서에서 유효 상한을 읽고, 그 상한으로 요청을 읽는다.
#include <cstdint>
#include <string>

#include "contract_samples.h"
#include "limit_builders.h"
#include "native_test.h"
#include "policy_document.h"
#include "request_decode.h"

namespace {

using ldap_test::RequestArena;
using Limits = PurplexRulesLdapInputLimits;

constexpr int kAdd = 1;
constexpr int kDelete = 2;
constexpr int kModify = 3;
constexpr int kSearch = 5;
// 1MiB를 넘는 DN을 끝까지 읽을 수 있게 요청 메모리의 앞쪽에 데이터를 둔다.
constexpr std::size_t kLongData = 1u << 20;

constexpr Limits kDefaults{1048576, 32, 65536, 1048576, 65536, 4194304};

// 기본값에서 한 항목만 바꾼 유효 상한이다.
constexpr Limits with(std::uint32_t Limits::* key, std::uint32_t value) {
    Limits limits = kDefaults;
    limits.*key = value;
    return limits;
}

struct Read {
    std::string exceeded;
    std::size_t dn_bytes = 0;
    std::size_t attributes = 0;
};

Read read(RequestArena& arena, int operation, const Limits& limits) {
    const auto outcome = purplex_ldap::read_request(arena, {operation, arena.at(0)}, limits);
    return {std::string(purplex_ldap::input_limit_name(outcome.exceeded)),
            outcome.request.event.dn.size(),
            outcome.request.event.attributes.size()};
}

Read delete_with_dn_of(std::size_t length, const Limits& limits) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::set_text(arena, 16, length, kLongData);
    return read(arena, kDelete, limits);
}

std::string search_with_nested_filter(std::size_t depth, const Limits& limits) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_nested_filter(arena, depth);
    return read(arena, kSearch, limits).exceeded;
}

// 조건 항목 수는 AND 하나를 더해 leaves + 1이다.
std::string search_with_filter_items(std::size_t items, const Limits& limits) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_and_of_presence(arena, items - 1);
    return read(arena, kSearch, limits).exceeded;
}

// 같음 조건의 글자는 "(cn=" + 값 + ")" 이므로 값 길이는 글자 길이보다 5 작다.
std::string search_with_filter_text_of(std::size_t length, const Limits& limits) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_equality(arena, length - 5);
    return read(arena, kSearch, limits).exceeded;
}

Read add_with_attributes(std::size_t count, const Limits& limits) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::put_attribute_chain(arena, 32, {count, 8, 2, 0});
    return read(arena, kAdd, limits);
}

std::string modify_with_names(const ldap_test::AttributeChain& chain, const Limits& limits) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::put_attribute_chain(arena, 32, chain);
    return read(arena, kModify, limits).exceeded;
}

void check_document_limits(const std::string& document, const Limits& expected) {
    // Given 후킹 설정 문서 예시.
    const std::string text = contract_samples::read_text("hook-config/" + document);
    // When LDAP DLL의 정책 문서 읽기로 읽는다.
    const purplex_ldap::PolicyRead read_result = purplex_ldap::read_policy_document(
            {reinterpret_cast<const std::uint8_t*>(text.data()), text.size()}
    );
    // Then 읽기는 성공이고 유효 상한이 담긴다.
    check_that(read_result.document != nullptr);
    if (read_result.document == nullptr) {
        return;
    }
    const Limits& actual = read_result.document->input_limits;
    check_that(actual.max_field_bytes == expected.max_field_bytes);
    check_that(actual.max_filter_depth == expected.max_filter_depth);
    check_that(actual.max_filter_items == expected.max_filter_items);
    check_that(actual.max_filter_bytes == expected.max_filter_bytes);
    check_that(actual.max_attribute_count == expected.max_attribute_count);
    check_that(actual.max_attribute_bytes == expected.max_attribute_bytes);
}

constexpr Limits kField64K = with(&Limits::max_field_bytes, 65536);
constexpr Limits kDepth8 = with(&Limits::max_filter_depth, 8);
constexpr Limits kItems512 = with(&Limits::max_filter_items, 512);
constexpr Limits kFilter64K = with(&Limits::max_filter_bytes, 65536);
constexpr Limits kCount1024 = with(&Limits::max_attribute_count, 1024);
constexpr Limits kNames64K = with(&Limits::max_attribute_bytes, 65536);
constexpr Limits kField4M = with(&Limits::max_field_bytes, 4194304);
constexpr Limits kCount256K = with(&Limits::max_attribute_count, 262144);

} // namespace

// Scenario: LDAP-008/S-12 후킹 설정 문서를 정책으로 읽으면 유효 상한이 함께 담긴다.
PURPLEX_TEST(an_empty_hook_config_gives_the_default_limits) {
    check_document_limits("ldap-empty.hook-config.json", kDefaults);
}

// Scenario: LDAP-008/S-12 후킹 설정 문서를 정책으로 읽으면 유효 상한이 함께 담긴다.
PURPLEX_TEST(a_hook_config_without_limits_gives_the_default_limits) {
    check_document_limits("b1-1.hook-config.json", kDefaults);
}

// Scenario: LDAP-008/S-12 후킹 설정 문서를 정책으로 읽으면 유효 상한이 함께 담긴다.
PURPLEX_TEST(a_hook_config_with_limits_gives_the_written_limits) {
    check_document_limits(
            "ldap-input-limits.hook-config.json", {1048576, 16, 65536, 1048576, 65536, 8388608}
    );
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_dn_of_the_lowered_field_limit_is_read) {
    const Read seen = delete_with_dn_of(65536, kField64K);
    check_that(seen.exceeded.empty());
    check_that(seen.dn_bytes == 65536);
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_dn_one_byte_over_the_lowered_field_limit_exceeds_string_bytes) {
    check_that(delete_with_dn_of(65537, kField64K).exceeded == "string_bytes");
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_filter_of_the_lowered_depth_limit_is_read) {
    check_that(search_with_nested_filter(8, kDepth8).empty());
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_filter_one_level_over_the_lowered_depth_limit_exceeds_filter_depth) {
    check_that(search_with_nested_filter(9, kDepth8) == "filter_depth");
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_filter_of_the_lowered_item_limit_is_read) {
    check_that(search_with_filter_items(512, kItems512).empty());
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_filter_one_item_over_the_lowered_item_limit_exceeds_filter_items) {
    check_that(search_with_filter_items(513, kItems512) == "filter_items");
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_filter_text_of_the_lowered_byte_limit_is_read) {
    check_that(search_with_filter_text_of(65536, kFilter64K).empty());
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(a_filter_text_one_byte_over_the_lowered_byte_limit_exceeds_filter_bytes) {
    check_that(search_with_filter_text_of(65537, kFilter64K) == "filter_bytes");
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(attributes_of_the_lowered_count_limit_are_read) {
    const Read seen = add_with_attributes(1024, kCount1024);
    check_that(seen.exceeded.empty());
    check_that(seen.attributes == 1024);
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(one_attribute_over_the_lowered_count_limit_exceeds_attribute_count) {
    check_that(add_with_attributes(1025, kCount1024).exceeded == "attribute_count");
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(attribute_names_of_the_lowered_byte_limit_are_read) {
    check_that(modify_with_names({4, 16, 16384, 0}, kNames64K).empty());
}

// Scenario: LDAP-008/S-13 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다.
PURPLEX_TEST(attribute_names_one_byte_over_the_lowered_byte_limit_exceed_attribute_bytes) {
    check_that(modify_with_names({5, 16, 16384, 1}, kNames64K) == "attribute_bytes");
}

// Scenario: LDAP-008/S-14 올린 상한에서는 지금 기본값을 넘는 요청도 읽는다.
PURPLEX_TEST(a_dn_over_the_default_is_read_under_a_raised_field_limit) {
    const Read seen = delete_with_dn_of(1048577, kField4M);
    check_that(seen.exceeded.empty());
    check_that(seen.dn_bytes == 1048577);
}

// Scenario: LDAP-008/S-14 올린 상한에서는 지금 기본값을 넘는 요청도 읽는다.
PURPLEX_TEST(a_dn_over_the_raised_field_limit_exceeds_string_bytes) {
    check_that(delete_with_dn_of(4194305, kField4M).exceeded == "string_bytes");
}

// Scenario: LDAP-008/S-14 올린 상한에서는 지금 기본값을 넘는 요청도 읽는다.
PURPLEX_TEST(attributes_over_the_default_are_read_under_a_raised_count_limit) {
    const Read seen = add_with_attributes(65537, kCount256K);
    check_that(seen.exceeded.empty());
    check_that(seen.attributes == 65537);
}
