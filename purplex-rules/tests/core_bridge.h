// 순수 코어(C ABI 없이)로 가는 테스트 다리: 문서 해시와 후킹 DLL이 쓰는 재읽기 함수.
// 빌드는 CMake 대상 purplex-rules-core가 있을 때만 PURPLEX_RULES_TESTS_HAVE_CORE를 정의한다.
// 없으면 다리는 코어 시나리오를 조용히 건너뛰는 대신 분명한 실패를 보고한다.
#pragma once

#include <cstdint>
#include <span>
#include <string>
#include <vector>

#if defined(PURPLEX_RULES_TESTS_HAVE_CORE)
#    include "document_hash.h"
#    include "document_reread.h"
#endif

namespace rules_test {

struct RereadOutcome {
    bool applicable = false;
    std::vector<std::string> reasons;
};

inline std::uint64_t core_hash(const std::string& bytes) {
#if defined(PURPLEX_RULES_TESTS_HAVE_CORE)
    return purplex_rules::document_hash(
            std::span<const std::uint8_t>(reinterpret_cast<const std::uint8_t*>(bytes.data()), bytes.size())
    );
#else
    static_cast<void>(bytes);
    return 0;
#endif
}

inline RereadOutcome core_reread(const std::string& bytes, std::int32_t expected_kind) {
#if defined(PURPLEX_RULES_TESTS_HAVE_CORE)
    const purplex_rules::RereadVerdict verdict = purplex_rules::reread_document(
            std::span<const std::uint8_t>(reinterpret_cast<const std::uint8_t*>(bytes.data()), bytes.size()),
            expected_kind
    );
    return RereadOutcome{verdict.applicable, verdict.reasons};
#else
    static_cast<void>(bytes);
    static_cast<void>(expected_kind);
    return RereadOutcome{false, {"CMake target purplex-rules-core is missing"}};
#endif
}

} // namespace rules_test
