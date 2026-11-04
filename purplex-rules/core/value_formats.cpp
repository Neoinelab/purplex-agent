// UUID, SID, SDDL 별칭, opnum 값(RULE-001 BR-41, BR-42, BR-45, BR-46).
#include <algorithm>
#include <array>
#include <cstddef>

#include "utf8_text.h"
#include "value_formats.h"

namespace purplex_rules {

namespace {

constexpr std::uint64_t kMaxIdentifierAuthority = (1ULL << 48) - 1;
constexpr std::uint64_t kMaxSubAuthority = 4294967295ULL;
constexpr std::size_t kMaxSubAuthorities = 15;

// 스펙 4.6이며 조회에 이진 탐색을 쓰도록 정렬되어 있다.
constexpr std::array<std::string_view, 65> kSddlAliases = {
        "AA", "AC", "AN", "AO", "AP", "AS", "AU", "BA", "BG", "BO", "BU", "CA", "CD", "CG", "CN", "CO", "CY",
        "DA", "DC", "DD", "DG", "DU", "EA", "ED", "EK", "ER", "ES", "HA", "HI", "IS", "IU", "KA", "LA", "LG",
        "LS", "LU", "LW", "ME", "MP", "MU", "NO", "NS", "NU", "OW", "PA", "PO", "PS", "PU", "RA", "RC", "RD",
        "RE", "RM", "RO", "RS", "RU", "SA", "SI", "SO", "SS", "SU", "SY", "UD", "WD", "WR",
};

bool is_hex(char letter) {
    return (letter >= '0' && letter <= '9') || (letter >= 'a' && letter <= 'f') ||
           (letter >= 'A' && letter <= 'F');
}

// 앞자리 0 없는 십진수이며 `limit` 이하다.
bool is_decimal_up_to(std::string_view digits, std::uint64_t limit) {
    if (digits.empty() || digits.size() > 20 || (digits.size() > 1 && digits[0] == '0')) {
        return false;
    }
    std::uint64_t value = 0;
    for (const char letter : digits) {
        if (letter < '0' || letter > '9') {
            return false;
        }
        const auto digit = static_cast<std::uint64_t>(letter - '0');
        if (digit > limit || value > (limit - digit) / 10) {
            return false;
        }
        value = value * 10 + digit;
    }
    return true;
}

} // namespace

std::optional<std::string> canonical_uuid(std::string_view text) {
    if (!text.empty() && text.front() == '{') {
        if (text.size() < 2 || text.back() != '}') {
            return std::nullopt;
        }
        text = text.substr(1, text.size() - 2);
    }
    if (text.size() != 36) {
        return std::nullopt;
    }
    for (std::size_t index = 0; index < text.size(); ++index) {
        const bool dash_place = index == 8 || index == 13 || index == 18 || index == 23;
        if (dash_place ? text[index] != '-' : !is_hex(text[index])) {
            return std::nullopt;
        }
    }
    return ascii_lower(text);
}

std::optional<std::string> canonical_sid(std::string_view text) {
    if (text.size() < 2 || (text[0] != 'S' && text[0] != 's') || text[1] != '-') {
        return std::nullopt;
    }
    std::size_t start = 2;
    std::size_t part = 0;
    while (true) {
        const std::size_t dash = text.find('-', start);
        const std::string_view digits =
                text.substr(start, dash == std::string_view::npos ? dash : dash - start);
        const std::uint64_t limit = part == 0 ? 1 : (part == 1 ? kMaxIdentifierAuthority : kMaxSubAuthority);
        if (!is_decimal_up_to(digits, limit) || (part == 0 && digits != "1")) {
            return std::nullopt;
        }
        ++part;
        if (dash == std::string_view::npos) {
            break;
        }
        start = dash + 1;
    }
    const std::size_t sub_authorities = part - 2;
    if (part < 3 || sub_authorities > kMaxSubAuthorities) {
        return std::nullopt;
    }
    std::string canonical(text);
    canonical[0] = 'S';
    return canonical;
}

bool is_sddl_alias(std::string_view text) {
    return std::binary_search(kSddlAliases.begin(), kSddlAliases.end(), text);
}

OpnumReading read_opnum(std::string_view token) {
    if (token.find_first_of(".eE") != std::string_view::npos) {
        return OpnumReading{OpnumProblem::NotInteger, 0};
    }
    if (token == "-0") {
        return OpnumReading{OpnumProblem::None, 0};
    }
    if (token.empty() || token[0] == '-' || token.size() > 5) {
        return OpnumReading{OpnumProblem::OutOfRange, 0};
    }
    std::uint32_t value = 0;
    for (const char letter : token) {
        value = value * 10 + static_cast<std::uint32_t>(letter - '0');
    }
    if (value > 65535) {
        return OpnumReading{OpnumProblem::OutOfRange, 0};
    }
    return OpnumReading{OpnumProblem::None, value};
}

} // namespace purplex_rules
