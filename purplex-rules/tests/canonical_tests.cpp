#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kLdapEmptyCanonical = R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[]})j";
const std::string kRpcEmptyCanonical = R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[]})j";
const std::string kB11Canonical = R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"2026.11.02-1","updatedAt":"2026-11-02T09:00:00Z","description":"본사 DC 기본 LDAP 보호 정책"},"rules":[{"name":"LAPS 비밀번호 읽기 차단","description":"LAPS 관리자 그룹만 로컬 관리자 비밀번호를 읽을 수 있다","action":"block","audit":true,"match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd","msLAPS-Password","msLAPS-EncryptedPassword"]},"except":{"groups":["S-1-5-21-1111111111-2222222222-3333333333-1105"]}},{"name":"Shadow Credentials 차단","description":"msDS-KeyCredentialLink 변경은 Entra Connect 서비스 계정만 허용","action":"block","audit":true,"match":{"operations":["modify"],"attributes":["msDS-KeyCredentialLink"]},"except":{"users":["CORP\\svc-entraconnect"]}}]})j";
const std::string kB21Canonical = R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":"2026.11.02-1","updatedAt":"2026-11-04T00:00:00Z","description":"복제 요청은 도메인 컨트롤러끼리만"},"rules":[{"name":"DRSUAPI 복제 허용 - 도메인 컨트롤러","action":"allow","audit":false,"match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2","opnum":3,"sid":"S-1-5-21-1111111111-2222222222-3333333333-516"}},{"name":"DCSync 차단","action":"block","audit":true,"match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2","opnum":3}}]})j";

struct TextPair {
    std::string input;
    std::string expected;
};

const std::string kBaseRule = R"j({"name":"속성 차단","action":"block","match":{"operations":["search"],"attributes":["unicodePwd"]}})j";
const std::string kBaseCanonical =
        R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[{"name":"속성 차단","action":"block","audit":true,"match":{"operations":["search"],"attributes":["unicodePwd"]}}]})j";

std::string with_head(const std::string& rule_members) {
    return R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[)j" + rule_members + "]}";
}

std::string pretty_document() {
    return "{\n  \"apiVersion\": \"purplex/v1\",\n  \"kind\": \"LdapRuleSet\",\n  \"rules\": [\n    {\n"
           "      \"name\": \"속성 차단\",\n      \"action\": \"block\",\n      \"match\": {\n"
           "        \"operations\": [\"search\"],\n        \"attributes\": [\"unicodePwd\"]\n      }\n    }\n  ]\n}\n";
}

std::string with_crlf(const std::string& text) {
    std::string converted;
    for (const char letter : text) {
        if (letter == '\n') {
            converted.push_back('\r');
        }
        converted.push_back(letter);
    }
    return converted;
}

std::vector<std::string> notation_variants() {
    return {
            pretty_document(),
            bytes_of({0xEF, 0xBB, 0xBF}) + with_crlf(pretty_document()),
            R"j({"rules":[{"match":{"attributes":["unicodePwd"],"operations":["search"]},"action":"block","name":"속성 차단"}],"kind":"LdapRuleSet","apiVersion":"purplex/v1"})j",
            with_head(R"j({"name":"속성 차단","action":"BLOCK","audit":"on","match":{"operations":["search"],"attributes":["unicodePwd"]}})j"),
            with_head(R"j({"name":"속성 차단","action":"block","match":{"operations":["search"],"attributes":["unicodePwd"],"users":["*"],"ips":null,"dn":"*","groups":[]},"except":{"users":["*"]}})j"),
            with_head(R"j({"name":"속성 차단","action":"block","match":{"operations":["search"],"attributes":["unicodePwd"]}})j"),
            with_head(R"j({"name":"속성 차단","action":"block","match":{"operations":["SEARCH"],"attributes":["unicodePwd"]}})j"),
            R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":false},"metadata":{"updatedAt":"2026-11-04T09:00:00+09:00"},"rules":[)j" +
                    kBaseRule + "]}",
    };
}

} // namespace

// Scenario: RULE-001/S-24 고정 예시의 정규화 바이트.
PURPLEX_TEST(fixed_examples_normalize_to_exactly_the_documented_bytes) {
    // Given 명세 4.3절이 정규화 바이트와 함께 보여 주는 fixture들.
    const std::vector<TextPair> examples = {
            {"ldap-empty.json", kLdapEmptyCanonical},
            {"rpc-empty.json", kRpcEmptyCanonical},
            {"appendix-b/b1-1.json", kB11Canonical},
            {"appendix-b/b2-1.json", kB21Canonical},
    };
    const NormalizeContext context = standard_context();
    for (const TextPair& example : examples) {
        // When 컨텍스트로 정규화하면, Then 바이트가 문서화된 예시와 한 바이트도 다르지 않다.
        const Outcome outcome = run_normalize(fixture(example.input), context);
        expect_errors(example.input, outcome, "");
        expect_equal(example.input, outcome.canonical, example.expected);
    }
}

// Scenario: RULE-001/S-25 표기만 다른 입력은 같은 바이트·같은 해시.
PURPLEX_TEST(notation_variants_normalize_to_the_same_bytes_and_hash) {
    // Given 기준 문서 하나와 표기만 다른 변형 여덟 개.
    const NormalizeContext context = standard_context();
    const Outcome base = run_normalize(with_head(kBaseRule), context);
    expect_errors("base", base, "");
    expect_equal("base bytes", base.canonical, kBaseCanonical);
    int number = 0;
    for (const std::string& variant : notation_variants()) {
        // When 정규화하면, Then 바이트와 해시가 기준 문서의 것과 같다.
        const Outcome outcome = run_normalize(variant, context);
        const std::string label = "variant " + std::to_string(++number);
        expect_errors(label, outcome, "");
        expect_equal(label + " bytes", outcome.canonical, kBaseCanonical);
        expect_equal(label + " hash", hex16(outcome.hash), hex16(base.hash));
    }
}

// Scenario: RULE-001/S-26 문자열 이스케이프 정규화.
PURPLEX_TEST(string_escapes_are_written_by_the_canonical_rules) {
    // Given 서로 다른 이스케이프로 쓴 description 값(입력 토큰, 기대 출력 토큰).
    const std::vector<TextPair> tokens = {
            {R"j("a\"b")j", R"j("a\"b")j"},
            {R"j("a\\b")j", R"j("a\\b")j"},
            {R"j("a\/b")j", R"j("a/b")j"},
            {R"j("\u0009")j", R"j("\t")j"},
            {R"j("\b\f\n\r")j", R"j("\b\f\n\r")j"},
            {R"j("\u0001")j", R"j("\u0001")j"},
            {R"j("\u001F")j", R"j("\u001f")j"},
            {R"j("é")j", "\"" + bytes_of({0xC3, 0xA9}) + "\""},
            {R"j("😀")j", "\"" + bytes_of({0xF0, 0x9F, 0x98, 0x80}) + "\""},
            {R"j(" ")j", "\"" + bytes_of({0xE2, 0x80, 0xA8}) + "\""},
            {R"j("\u007f")j", "\"" + bytes_of({0x7F}) + "\""},
            {"\"" + bytes_of({0xC3, 0xA9}) + "\"", "\"" + bytes_of({0xC3, 0xA9}) + "\""},
            {"\"" + bytes_of({0xF0, 0x9F, 0x98, 0x80}) + "\"", "\"" + bytes_of({0xF0, 0x9F, 0x98, 0x80}) + "\""},
    };
    const NormalizeContext context = standard_context();
    for (const TextPair& token : tokens) {
        // When 정규화하면, Then description 토큰이 기대한 바이트와 정확히 같다.
        const std::string input = ldap(R"j({"description":)j" + token.input + R"j(,"action":"block"})j");
        const Outcome outcome = run_normalize(input, context);
        expect_errors(input, outcome, "");
        expect_equal(input, rules_of(outcome.canonical), "{\"description\":" + token.expected + R"j(,"action":"block","audit":true})j");
    }
}

// Scenario: RULE-001/S-28 정규화 결과가 1MB를 넘으면 거부된다.
PURPLEX_TEST(normalized_output_over_one_mebibyte_is_rejected_with_its_real_length) {
    // Given SID가 붙으면 정규화 문서가 1 MiB보다 길어지는 짧은 그룹 이름 30000개.
    std::string names;
    std::string sids;
    NormalizeContext context;
    for (int number = 1; number <= 30000; ++number) {
        const std::string name = "G" + std::to_string(number);
        const std::string sid = sid_of(1000000 + number);
        names += (number == 1 ? "" : ",") + ("\"" + name + "\"");
        sids += (number == 1 ? "" : ",") + ("\"" + sid + "\"");
        context.sids.push_back(SidPair{name, sid});
    }
    const std::string document = ldap(R"j({"action":"block","match":{"groups":[)j" + names + "]}}");
    const std::string canonical_head =
            R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[{"action":"block","audit":true,"match":{"groups":[)j";
    const std::size_t canonical_length = canonical_head.size() + sids.size() + std::string("]}}]}").size();
    // When 정규화하면, Then 단일 오류가 만들어졌을 출력의 길이를 담는다.
    check_that(document.size() <= 1048576);
    check_that(canonical_length > 1048576);
    const Outcome outcome = run_normalize(document, context);
    expect_errors("30000 groups", outcome,
                  "정규화 문서: 크기가 상한 1048576바이트를 넘었습니다 (" + std::to_string(canonical_length) + "바이트)");
    expect_that("no bytes of a rejected document", !outcome.has_canonical && outcome.hash == 0);
}

// Scenario: DIAG-001/S-01 옛 debug·verbose 키는 받되 정규화 문서에 남기지 않는다.
PURPLEX_TEST(old_debug_and_verbose_keys_are_accepted_and_left_out_of_the_canonical_bytes) {
    // Given settings.debug가 true인 LDAP 문서와 verbose가 true인 RPC 문서.
    const std::vector<std::string> inputs = {
            R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":true},"rules":[]})j",
            R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[{"action":"block","verbose":true,"match":{"opnum":3}}]})j",
    };
    for (const std::string& input : inputs) {
        // When 정규화한다.
        const Outcome outcome = run_normalize(input, standard_context());
        // Then 통과하고 결과에 debug와 verbose 글자가 없다.
        expect_errors(input, outcome, "");
        check_that(outcome.canonical.find("debug") == std::string::npos);
        check_that(outcome.canonical.find("verbose") == std::string::npos);
    }
}
