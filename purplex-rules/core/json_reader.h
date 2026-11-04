// RULE-001 1단계: 바이트 위치를 갖는 엄격한 RFC 8259 읽기(BR-6 ~ BR-12).
// vendored 라이브러리 대신 이 모듈용으로 작성했다(스펙 Q1): 잘못된 입력에 예외 없음,
// assert/abort 경로 없음, 재귀는 중첩 한도 32로 제한.
#pragma once

#include <cstdint>
#include <span>
#include <string>

#include "json_tree.h"

namespace purplex_rules {

struct JsonReadResult {
    bool ok = false;
    JsonTree tree;
    std::string error; // ok가 아니면 "offset <n>: <reason>".
};

JsonReadResult read_json_document(std::span<const std::uint8_t> bytes);

} // namespace purplex_rules
