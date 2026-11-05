// RULE-002용 테스트 지원: SID 제공 콜백 함수로 엔진에 넘기는 요청자 SID 목록.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "purplex_rules.h"
#include "rule_text.h"

namespace rules_test {

inline constexpr std::uint32_t kGroupEnabled = 0x7;
inline constexpr std::uint32_t kGroupDenyOnly = 0x10;

// "S-1-<authority>-<sub>..."에서 이진 SID로: 리비전, 개수, 빅 엔디언 권한 6바이트, 리틀 엔디언 하위 값.
inline std::string sid_binary(const std::string& text) {
    const std::vector<std::string> parts = split_on(text, '-');
    std::string bytes;
    bytes.push_back(1);
    bytes.push_back(static_cast<char>(parts.size() - 3));
    const unsigned long long authority = std::stoull(parts[2]);
    for (int shift = 40; shift >= 0; shift -= 8) {
        bytes.push_back(static_cast<char>((authority >> shift) & 0xFF));
    }
    for (std::size_t index = 3; index < parts.size(); ++index) {
        const auto part = static_cast<std::uint32_t>(std::stoull(parts[index]));
        for (int shift = 0; shift < 32; shift += 8) {
            bytes.push_back(static_cast<char>((part >> shift) & 0xFF));
        }
    }
    return bytes;
}

inline std::string bytes_from_hex(const std::string& hex) {
    std::string bytes;
    for (std::size_t at = 0; at + 1 < hex.size(); at += 2) {
        bytes.push_back(static_cast<char>(std::stoi(hex.substr(at, 2), nullptr, 16)));
    }
    return bytes;
}

// "-512"는 도메인 RID, "S-1-..."는 글자 그대로의 SID, "raw:0105"는 임의 바이트(잘못된 SID를 만들 때).
inline std::string sid_from_notation(const std::string& token) {
    if (token.rfind("raw:", 0) == 0) {
        return bytes_from_hex(token.substr(4));
    }
    if (token.rfind("S-", 0) == 0) {
        return sid_binary(token);
    }
    return sid_binary(sid_of(std::stoi(token.substr(1))));
}

struct GroupSpec {
    std::string sid;
    std::uint32_t attributes = kGroupEnabled;
};

enum class SupplyMode {
    kProvide,
    kFail,
    kNone
};

struct IdentitySpec {
    SupplyMode mode = SupplyMode::kProvide;
    std::string user_sid = sid_binary(sid_of(1000));
    std::vector<GroupSpec> groups;
    std::size_t malformed_group_count = 0;
};

// 준비한 SID 배열을 소유하고 엔진이 그것을 몇 번 요청했는지 센다.
class Supplied {
  public:
    explicit Supplied(const IdentitySpec& spec) : spec_(spec) {
        user_ = PurplexRulesSid{as_bytes(spec_.user_sid), spec_.user_sid.size(), 0, 0};
        for (const GroupSpec& group : spec_.groups) {
            groups_.push_back(PurplexRulesSid{as_bytes(group.sid), group.sid.size(), group.attributes, 0});
        }
        groups_.insert(
                groups_.end(), spec_.malformed_group_count, PurplexRulesSid{kMalformed, 3, kGroupEnabled, 0}
        );
    }
    Supplied(const Supplied&) = delete;
    Supplied& operator=(const Supplied&) = delete;

    PurplexRulesIdentity identity() {
        return PurplexRulesIdentity{spec_.mode == SupplyMode::kNone ? nullptr : &Supplied::supply, this};
    }
    int calls() const {
        return calls_;
    }

  private:
    static constexpr std::uint8_t kMalformed[3] = {1, 5, 0};

    static const std::uint8_t* as_bytes(const std::string& bytes) {
        return bytes.empty() ? nullptr : reinterpret_cast<const std::uint8_t*>(bytes.data());
    }

    static std::int32_t PURPLEX_RULES_CALL supply(void* context, PurplexRulesSidSet* out) {
        Supplied* self = static_cast<Supplied*>(context);
        ++self->calls_;
        if (self->spec_.mode == SupplyMode::kFail) {
            return 1;
        }
        out->user = self->user_;
        out->groups = self->groups_.empty() ? nullptr : self->groups_.data();
        out->group_count = self->groups_.size();
        return 0;
    }

    IdentitySpec spec_;
    PurplexRulesSid user_{};
    std::vector<PurplexRulesSid> groups_;
    int calls_ = 0;
};

} // namespace rules_test
