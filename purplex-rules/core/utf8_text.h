// 규칙 리더용 UTF-8 도우미. 순수 함수이며 로캘이 없다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <optional>
#include <span>
#include <string>
#include <string_view>

namespace purplex_rules {

struct CodePoint {
    std::uint32_t value = 0;
    std::size_t length = 1;
};

// 처음 깨진 시퀀스의 첫 바이트 위치(BR-7), 모든 바이트가 유효하면 없음.
std::optional<std::size_t> first_invalid_utf8(std::span<const std::uint8_t> bytes);

// 이미 유효한 UTF-8로 알려진 텍스트의 `at`에 있는 코드 포인트를 디코딩한다.
CodePoint code_point_at(std::string_view text, std::size_t at);

void append_utf8(std::string& out, std::uint32_t value);

// 메시지 안에 나타나는 값: 코드 포인트 최대 64개와 줄임표이며 제어 문자는
// \u00xx로 써서 메시지가 항상 한 줄로 남게 한다(BR-4).
std::string shown_value(std::string_view text);

// 깨졌을 수 있는 UTF-8을 한 걸음 넘는다: 유효한 시퀀스, 또는 시퀀스를 시작하지 않는 바이트 하나.
struct Utf8Step {
    std::uint32_t value = 0; // 코드 포인트이며 유효하지 않으면 바이트 자체다.
    std::size_t length = 1;
    bool valid = false;
};

Utf8Step utf8_step(std::string_view text, std::size_t at) noexcept;

// `end` 바로 앞에서 끝나는 걸음. 유효한 시퀀스는 스스로 동기화되므로 뒤로 걸어도
// 앞으로 걸을 때와 같은 걸음이 나온다.
Utf8Step utf8_step_back(std::string_view text, std::size_t end) noexcept;

// ASCII 전용 소문자이며 대소문자 없이 비교하는 키워드에 쓴다(BR-21, BR-31, BR-32, BR-44).
std::string ascii_lower(std::string_view text);

} // namespace purplex_rules
