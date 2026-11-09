#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

// 결과 하나를 만들고 updated_at 글자를 돌려준다. NULL이면 has_value가 false다.
struct UpdatedAtView {
    bool has_value = false;
    std::string text;
};

UpdatedAtView view_of(const PurplexRulesResult* result) {
    UpdatedAtView view;
    const char* value = purplex_rules_result_updated_at(result);
    view.has_value = value != nullptr;
    if (value != nullptr) {
        view.text = value;
    }
    return view;
}

UpdatedAtView normalized_view(const std::string& text, std::int64_t default_updated_at) {
    const PurplexRulesInput document = as_input(text, PURPLEX_RULES_KIND_ANY);
    const PurplexRulesNormalizeInput input{document, default_updated_at, nullptr, 0};
    OwnedResult owned;
    check_that(purplex_rules_normalize(&input, owned.out()) == PURPLEX_RULES_OK);
    return view_of(owned.get());
}

UpdatedAtView validated_view(const std::string& text) {
    const PurplexRulesInput input = as_input(text, PURPLEX_RULES_KIND_ANY);
    OwnedResult owned;
    check_that(purplex_rules_validate(&input, owned.out()) == PURPLEX_RULES_OK);
    return view_of(owned.get());
}

const std::string kWithUpdatedAt =
        R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"updatedAt":"2026-11-02T09:00:00Z"},"rules":[]})j";

} // namespace

// Scenario: LDAP-001/S-91 규칙 결과는 updatedAt을 version과 같은 방식으로 돌려준다.
PURPLEX_TEST(updated_at_of_normalized_document_is_the_metadata_value) {
    // Given updatedAt이 2026-11-02T09:00:00Z인 문서. When 정규화한 결과에 updated_at을 부르면
    const UpdatedAtView view = normalized_view(kWithUpdatedAt, 1778371200);
    // Then 문서의 값이 ISO 8601 글자로 나온다.
    check_that(view.has_value);
    expect_equal("metadata value", view.text, "2026-11-02T09:00:00Z");
}

// Scenario: LDAP-001/S-91 규칙 결과는 updatedAt을 version과 같은 방식으로 돌려준다.
PURPLEX_TEST(updated_at_of_normalized_document_without_value_is_the_default_time) {
    // Given updatedAt이 없는 문서와 기본 시각 1778371200.
    const std::string document = ldap("");
    // When 정규화한 결과에 updated_at을 부르면
    const UpdatedAtView view = normalized_view(document, 1778371200);
    // Then 기본 시각의 ISO 8601 글자가 나온다.
    check_that(view.has_value);
    expect_equal("default time", view.text, "2026-05-10T00:00:00Z");
}

// Scenario: LDAP-001/S-91 규칙 결과는 updatedAt을 version과 같은 방식으로 돌려준다.
PURPLEX_TEST(updated_at_of_validation_without_value_is_null) {
    // Given updatedAt이 없는 문서를 검증만 한 결과. Then NULL이다.
    check_that(!validated_view(ldap("")).has_value);
}

// Scenario: LDAP-001/S-91 규칙 결과는 updatedAt을 version과 같은 방식으로 돌려준다.
PURPLEX_TEST(updated_at_of_rejected_document_is_null) {
    // Given 거부되는 문서(JSON이 아님)의 정규화 결과. Then NULL이다.
    const std::string broken = "{";
    const PurplexRulesInput document = as_input(broken, PURPLEX_RULES_KIND_ANY);
    const PurplexRulesNormalizeInput input{document, 1778371200, nullptr, 0};
    OwnedResult owned;
    check_that(purplex_rules_normalize(&input, owned.out()) == PURPLEX_RULES_OK);
    check_that(owned.get() != nullptr);
    check_that(purplex_rules_result_verdict(owned.get()) != PURPLEX_RULES_VERDICT_ACCEPTED);
    check_that(!view_of(owned.get()).has_value);
}

// Scenario: LDAP-001/S-91 규칙 결과는 updatedAt을 version과 같은 방식으로 돌려준다.
PURPLEX_TEST(updated_at_of_null_result_is_null) {
    // Given NULL 결과 인자. Then NULL이다.
    check_that(purplex_rules_result_updated_at(nullptr) == nullptr);
}
