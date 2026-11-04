// RULE-001 3.5의 값 형식: IP와 CIDR, UUID, SID 문자열, SDDL 별칭, opnum 토큰.
// 각 리더는 정규화 문서에 쓰는 정규 표기를 돌려준다.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <string_view>

namespace purplex_rules {

enum class IpProblem : std::uint8_t {
    None,
    Format,
    LeadingZero,
    Zone,
    Mapped,
    PrefixRange,
};

struct IpReading {
    IpProblem problem = IpProblem::Format;
    std::string canonical;
};

// BR-36 ~ BR-40. CIDR의 호스트 비트는 정규 표기에서 지운다.
IpReading read_ip_or_cidr(std::string_view text);

// None이 아닌 문제에 대한 스펙 4.4.2의 사유 문구.
std::string_view ip_problem_reason(IpProblem problem);

// BR-41: 중괄호 없는 소문자.
std::optional<std::string> canonical_uuid(std::string_view text);

// BR-45: 같은 숫자에 대문자 'S'.
std::optional<std::string> canonical_sid(std::string_view text);

// BR-46과 스펙 4.6: SDDL "SID Strings" 표의 대문자 두 글자.
bool is_sddl_alias(std::string_view text);

enum class OpnumProblem : std::uint8_t {
    None,
    NotInteger,
    OutOfRange,
};

struct OpnumReading {
    OpnumProblem problem = OpnumProblem::None;
    std::uint32_t value = 0;
};

// BR-42: `token`은 쓴 그대로의 JSON 숫자 토큰이다.
OpnumReading read_opnum(std::string_view token);

} // namespace purplex_rules
