#include <cstdint>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "native_test.h"
#include "purplex_rules.h"
#include "shared_image.h"
#include "shared_rule_header.h"

namespace {

using hostkit_test::SharedImage;
using purplex_hostkit::SharedReadKind;

// 일련번호 1이면 칸 1이고 문서는 위치 1048704에 놓입니다.
constexpr std::size_t kSlotOneDocument = 1048704;

std::string b2_1_document() {
    return contract_samples::read_text("rules/appendix-b/b2-1.canonical.json");
}

} // namespace

// Scenario: RPC-001/S-05 RPC 머리말 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(rpc_sample_header_is_read_with_the_rpc_interval_and_line_limit) {
    // Given contracts/shared-rule-memory/rpc-seq1.hex와 b2-1 문서.
    const std::string document = b2_1_document();
    SharedImage image;
    image.load_header_hex(contract_samples::read_text("shared-rule-memory/rpc-seq1.hex"));
    image.put(kSlotOneDocument, document);
    // When 네이티브가 그 예시를 마지막 일련번호 0으로 읽는다.
    std::vector<std::uint8_t> buffer;
    const purplex_hostkit::SharedReadRequest request{image.window(), 0, nullptr};
    const purplex_hostkit::SharedReadResult result = purplex_hostkit::read_shared_document(request, buffer);
    // Then 일련번호 1, 문서 길이, 문서 해시 h(b2-1 문서), 확인 주기 1, 줄 상한 8192를 얻는다.
    check_that(result.kind == SharedReadKind::document);
    check_that(result.sequence == 1);
    check_that(result.document_length == document.size());
    check_that(result.document_hash == hostkit_test::reference_fnv1a(document));
    check_that(result.check_interval_sec == 1);
    check_that(result.queue_line_limit == 8192);
    check_that(std::string(buffer.begin(), buffer.end()) == document);
}

// Scenario: RPC-001/S-05 RPC 머리말 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(rpc_sample_document_compiled_as_kind_2_has_the_policy_hash_of_the_hash_file) {
    // Given b2-1 문서와 b2-1.hash의 값.
    const std::string document = b2_1_document();
    const std::uint64_t expected =
            std::stoull(contract_samples::read_text("rules/appendix-b/b2-1.hash"), nullptr, 16);
    // When 네이티브가 그 문서를 kind 2로 컴파일한다.
    const PurplexRulesInput input{
            reinterpret_cast<const std::uint8_t*>(document.data()),
            document.size(),
            PURPLEX_RULES_KIND_RPC_RULE_SET
    };
    PurplexRulesResult* result = nullptr;
    PurplexRulesPolicy* policy = nullptr;
    const std::int32_t status = purplex_rules_policy_compile(&input, &result, &policy);
    // Then 정책이 만들어지고 정책 해시는 b2-1.hash의 값과 같다.
    check_that(status == PURPLEX_RULES_OK);
    check_that(policy != nullptr);
    check_that(policy != nullptr && purplex_rules_policy_hash(policy) == expected);
    purplex_rules_policy_free(policy);
    purplex_rules_result_free(result);
}

// Scenario: LDAP-005/S-07 RPC 예시도 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다.
PURPLEX_TEST(rpc_sample_header_carries_the_default_report_interval_of_30) {
    // Given contracts/shared-rule-memory/rpc-seq1.hex와 b2-1 문서.
    const std::string document = b2_1_document();
    SharedImage image;
    image.load_header_hex(contract_samples::read_text("shared-rule-memory/rpc-seq1.hex"));
    image.put(kSlotOneDocument, document);
    // When 네이티브가 그 예시를 마지막 일련번호 0으로 읽는다.
    std::vector<std::uint8_t> buffer;
    const purplex_hostkit::SharedReadRequest request{image.window(), 0, nullptr};
    const purplex_hostkit::SharedReadResult result = purplex_hostkit::read_shared_document(request, buffer);
    // Then 읽은 결과는 문서이고 보고 주기는 30이다.
    check_that(result.kind == SharedReadKind::document);
    check_that(result.report_interval_sec == 30);
}
