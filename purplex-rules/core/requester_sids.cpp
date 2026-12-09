#include "requester_sids.h"

#include <cstddef>
#include <cstdint>

namespace purplex_rules {

namespace {

constexpr std::uint32_t kGroupEnabled = 0x4;
constexpr std::uint32_t kGroupUseForDenyOnly = 0x10;
constexpr std::size_t kSidHeader = 8;
constexpr std::size_t kMaxSubAuthorities = 15;

std::string_view bytes_of(const PurplexRulesSid& sid) noexcept {
    return std::string_view(reinterpret_cast<const char*>(sid.bytes), sid.length);
}

void unite_sid(const PurplexRulesSid& sid, const ValueIndex& index, PassingRules& rules) noexcept {
    if (!is_well_formed_sid(sid)) {
        return;
    }
    if (const RuleSet* listed = index.find(bytes_of(sid))) {
        rules.unite(*listed);
    }
}

// SID 부분 하나의 십진 숫자. 정규 텍스트에는 부호도 앞자리 0도 없다.
std::optional<std::uint64_t> sid_part(std::string_view digits) {
    if (digits.empty() || digits.size() > 15) {
        return std::nullopt;
    }
    std::uint64_t value = 0;
    for (const char letter : digits) {
        if (letter < '0' || letter > '9') {
            return std::nullopt;
        }
        value = value * 10 + static_cast<std::uint64_t>(letter - '0');
    }
    return value;
}

} // namespace

const PurplexRulesSidSet* RequesterSids::get() {
    if (!asked_) {
        asked_ = true;
        known_ = identity_.supply != nullptr && identity_.supply(identity_.context, &set_) == 0;
        if (known_ && set_.groups == nullptr) {
            set_.group_count = 0;
        }
    }
    return known_ ? &set_ : nullptr;
}

bool is_well_formed_sid(const PurplexRulesSid& sid) noexcept {
    if (sid.bytes == nullptr || sid.length < kSidHeader || sid.bytes[0] != 1) {
        return false;
    }
    const std::size_t parts = sid.bytes[1];
    return parts <= kMaxSubAuthorities && sid.length == kSidHeader + 4 * parts;
}

void unite_enabled_groups(const PurplexRulesSidSet& set, const ValueIndex& index, PassingRules& rules) noexcept {
    for (std::size_t at = 0; at < set.group_count; ++at) {
        const PurplexRulesSid& group = set.groups[at];
        if ((group.attributes & kGroupEnabled) != 0 && (group.attributes & kGroupUseForDenyOnly) == 0) {
            unite_sid(group, index, rules);
        }
    }
}

void unite_user(const PurplexRulesSidSet& set, const ValueIndex& index, PassingRules& rules) noexcept {
    unite_sid(set.user, index, rules);
}

const RuleSet* user_listed(const PurplexRulesSidSet& set, const ValueIndex& index) noexcept {
    return is_well_formed_sid(set.user) ? index.find(bytes_of(set.user)) : nullptr;
}

std::optional<std::string> binary_sid(std::string_view text) {
    if (text.size() < 4 || text.substr(0, 4) != "S-1-") {
        return std::nullopt;
    }
    std::string binary(kSidHeader, '\0');
    binary[0] = 1;
    std::size_t start = 4;
    std::size_t parts = 0;
    while (true) {
        const std::size_t dash = text.find('-', start);
        const std::optional<std::uint64_t> value =
                sid_part(text.substr(start, dash == std::string_view::npos ? dash : dash - start));
        if (!value) {
            return std::nullopt;
        }
        if (parts == 0) {
            for (int shift = 40, at = 2; shift >= 0; shift -= 8, ++at) {
                binary[static_cast<std::size_t>(at)] = static_cast<char>((*value >> shift) & 0xFF);
            }
        } else {
            for (int shift = 0; shift < 32; shift += 8) {
                binary.push_back(static_cast<char>((*value >> shift) & 0xFF));
            }
        }
        ++parts;
        if (dash == std::string_view::npos) {
            break;
        }
        start = dash + 1;
    }
    if (parts < 2 || parts - 1 > kMaxSubAuthorities) {
        return std::nullopt;
    }
    binary[1] = static_cast<char>(parts - 1);
    return binary;
}

} // namespace purplex_rules
