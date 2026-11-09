// 후킹 설정 문서를 만들고 해석한다(LDAP-001 3.5절). 순수 함수이며 OS 호출이 없다.
// 규칙 내용의 해석은 여기서 하지 않는다. 그 일은 정책 컴파일이 규칙 묶음 구간을 받아서 한다.
#pragma once

#include <cstdint>
#include <memory>
#include <span>
#include <string>
#include <string_view>

#include "document_check.h"
#include "purplex_rules.h"

// 불투명 개체의 실제 모양이며 내보내기 소스만 안을 본다. 만든 뒤 바뀌지 않아 조회 포인터가 유효하다.
struct PurplexRulesHookConfig {
    PurplexRulesHookOffsets offsets{};
    std::string log_path;
    std::string rule_set;
};

namespace purplex_rules {

struct HookConfigRequest {
    std::span<const std::uint8_t> rule_set;
    std::string_view log_path;
    const PurplexRulesHookOffsets& offsets;
};

// 틀린 입력은 문서를 만들지 않고 오류 목록을 돌려준다(BR-21).
DocumentReport build_hook_config(const HookConfigRequest& request);

struct ParsedHookConfig {
    DocumentReport report;
    std::unique_ptr<PurplexRulesHookConfig> config; // 거부면 없다.
};

// 읽은 값으로 문서를 다시 만들어 입력과 바이트가 같을 때만 통과한다(BR-22).
ParsedHookConfig parse_hook_config(std::span<const std::uint8_t> document);

} // namespace purplex_rules
