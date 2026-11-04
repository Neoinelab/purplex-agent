// 테스트 전용: 내보낸 C ABI를 부르고 결과 객체의 소유권을 붙잡아 둡니다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "purplex_rules.h"

namespace rules_test {

// 결과 객체는 delete 가 아니라 DLL 의 해제 함수로만 풀어야 하므로 소멸자에서 그렇게 합니다.
class OwnedResult {
  public:
    OwnedResult() = default;
    OwnedResult(const OwnedResult&) = delete;
    OwnedResult& operator=(const OwnedResult&) = delete;
    ~OwnedResult() {
        purplex_rules_result_free(result_);
    }

    PurplexRulesResult* get() const {
        return result_;
    }
    PurplexRulesResult** out() {
        return &result_;
    }

  private:
    PurplexRulesResult* result_ = nullptr;
};

// 검증 호출 한 번에서 관찰되는 값 전부.
struct Validation {
    int32_t status = 0;
    bool has_result = false;
    int32_t verdict = -1;
    std::vector<std::string> errors;
};

inline Validation
validate_bytes(const uint8_t* bytes, size_t length, int32_t expected_kind = PURPLEX_RULES_KIND_ANY) {
    const PurplexRulesInput input{bytes, length, expected_kind};
    OwnedResult owned;
    Validation observed;
    observed.status = purplex_rules_validate(&input, owned.out());
    if (owned.get() == nullptr) {
        return observed;
    }
    observed.has_result = true;
    observed.verdict = purplex_rules_result_verdict(owned.get());
    const size_t count = purplex_rules_result_error_count(owned.get());
    for (size_t index = 0; index < count; ++index) {
        const char* error = purplex_rules_result_error(owned.get(), index);
        observed.errors.push_back(error != nullptr ? error : "<null>");
    }
    return observed;
}

inline Validation validate_text(const std::string& text) {
    return validate_bytes(reinterpret_cast<const uint8_t*>(text.data()), text.size());
}

// 실제 결과일 수 없는 널 아닌 포인터. 호출 쪽이 값을 덮어썼는지 알아보는 표식입니다.
inline PurplexRulesResult* untouched_marker() {
    static unsigned char marker = 0;
    return reinterpret_cast<PurplexRulesResult*>(&marker);
}

} // namespace rules_test
