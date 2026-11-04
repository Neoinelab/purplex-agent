// json_reader.cpp와 json_token.cpp 내부용: 입력을 한 번 훑으며 JsonTree에 노드를 더하고
// 첫 구문 오류에서 멈춘다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <span>
#include <string>
#include <string_view>

#include "json_tree.h"

namespace purplex_rules {

// 스펙 4.4.1의 사유이며 계약에 나온 문구 그대로 쓴다.
namespace syntax_reason {
inline constexpr std::string_view kTruncated = "문서가 중간에 끝났습니다";
inline constexpr std::string_view kTooDeep = "중첩 깊이가 상한 32를 넘었습니다";
inline constexpr std::string_view kComment = "주석은 사용할 수 없습니다";
inline constexpr std::string_view kTrailingComma = "후행 쉼표는 사용할 수 없습니다";
inline constexpr std::string_view kSingleQuote = "문자열은 큰따옴표로 감싸야 합니다";
inline constexpr std::string_view kTrailingContent = "문서 뒤에 다른 내용이 있습니다";
inline constexpr std::string_view kControl = "문자열 안에 제어 문자를 그대로 쓸 수 없습니다";
inline constexpr std::string_view kNullEscape = "문자열 안에 U+0000을 쓸 수 없습니다";
inline constexpr std::string_view kLoneSurrogate = "짝이 없는 서로게이트 이스케이프입니다";
inline constexpr std::string_view kLeadingZero = "숫자 앞자리에 0을 쓸 수 없습니다";
inline constexpr std::string_view kNotANumber = "NaN·Infinity는 사용할 수 없습니다";
inline constexpr std::string_view kBadNumber = "잘못된 숫자 표기입니다";
inline constexpr std::string_view kBadLiteral = "잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)";
} // namespace syntax_reason

class JsonCursor {
  public:
    JsonCursor(std::span<const std::uint8_t> bytes, JsonTree& tree) : bytes_(bytes), tree_(tree) {}

    // `from`에서 시작하는 값 하나를 읽고 그 뒤에는 공백만 허용한다.
    bool read_document(std::size_t from);

    const std::string& error() const {
        return error_;
    }

  private:
    bool read_value(int depth);
    bool read_object(int depth);
    bool read_array(int depth);
    bool read_member(int depth, std::size_t comma_at);
    bool read_string();
    bool read_escape();
    bool read_unicode_escape(std::size_t escape_at);
    bool read_hex4(std::size_t from, std::uint32_t& unit);
    bool read_number();
    bool read_word();

    bool fail(std::size_t at, std::string_view reason);
    bool fail_unexpected(std::size_t at);
    bool looks_like_comment(std::size_t at) const;
    void skip_space();
    bool at_end() const {
        return at_ >= bytes_.size();
    }
    std::uint8_t peek() const {
        return bytes_[at_];
    }
    NodeIndex open_node(JsonType type, std::size_t offset);
    void close_container(NodeIndex index, std::size_t children);

    std::span<const std::uint8_t> bytes_;
    JsonTree& tree_;
    std::size_t at_ = 0;
    std::string error_;
};

} // namespace purplex_rules
