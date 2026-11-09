// 후킹 설정 문서의 바이트 모양과 함수 위치 값의 규칙이다(LDAP-001 BR-19, BR-21, 4.3절).
// 만드는 쪽과 해석하는 쪽이 이 한 곳을 써서 두 경로의 형식이 어긋나지 않게 한다.
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <span>
#include <string>
#include <string_view>

#include "purplex_rules.h"

namespace purplex_rules {

inline constexpr std::string_view kHookConfigKind = "LdapHookConfig";
inline constexpr std::string_view kHookApiVersion = "purplex/v1";
inline constexpr std::string_view kEmptyLogPathError = "logPath: 빈 문자열은 사용할 수 없습니다";

enum class HookOffsetRule : std::uint8_t {
    Position,
    SearchVersion,
    ExtendedVersion,
};

struct HookOffsetField {
    std::string_view key;
    std::uint32_t PurplexRulesHookOffsets::* member;
    HookOffsetRule rule;
};

inline constexpr std::size_t kHookOffsetCount = 16;
extern const std::array<HookOffsetField, kHookOffsetCount> kHookOffsetFields;

bool hook_offset_allowed(const HookOffsetField& field, std::uint32_t value);

// `token`은 문서에 쓴 글자 그대로이고, 값을 만드는 쪽에서는 숫자를 글자로 바꿔 넘긴다.
std::string hook_offset_error(const HookOffsetField& field, std::string_view token);

struct HookDocumentValues {
    std::string_view log_path;
    const PurplexRulesHookOffsets& offsets;
    std::span<const std::uint8_t> rule_set;
};

struct HookDocumentText {
    std::string bytes; // 상한을 넘으면 비어 있다.
    std::size_t length = 0;
    bool overflowed = false;
};

// 규칙 묶음은 한 바이트도 바꾸지 않고 끼워 넣어, 그 구간의 해시가 정규화 해시와 같게 한다(BR-20).
HookDocumentText write_hook_document(const HookDocumentValues& values);

} // namespace purplex_rules
