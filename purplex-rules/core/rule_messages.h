// RULE-001(BR-3, BR-4)의 오류와 경고 줄: "<position>: <reason>", 목록마다 최대 100개를 보관.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "json_tree.h"

namespace purplex_rules {

// 더한 순서의 줄이며 각각 속한 입력 오프셋을 가지므로 서로 다른 단계가 만든
// 두 목록을 문서 순서로 합칠 수 있다.
class MessageList {
  public:
    void add(std::uint32_t offset, std::string line);

    bool empty() const {
        return total_ == 0;
    }
    std::size_t total() const {
        return total_;
    }

    // 보관한 줄과 넘침 줄이며 넘침 줄의 "오류" 또는 "경고"가 어느 목록인지 나타낸다.
    std::vector<std::string> lines(std::string_view list_word) const;

    // 두 목록을 오프셋 순서로 합친다. 오프셋이 같으면 `first`가 `second`보다 앞이다.
    static MessageList merged(const MessageList& first, const MessageList& second);

  private:
    struct Entry {
        std::uint32_t offset;
        std::string line;
    };

    std::vector<Entry> kept_;
    std::size_t total_ = 0;
};

inline constexpr std::string_view kErrorWord = "오류";
inline constexpr std::string_view kWarningWord = "경고";

const char* type_name(JsonType type);

// "<parent>.<key>"이며 키는 BR-4 규칙으로 보여 준다. 최상위에는 부모가 없다.
std::string member_path(std::string_view parent, std::string_view key);

// "<parent>[<index>]".
std::string element_path(std::string_view parent, std::size_t index);

std::string at_path(std::string_view path, std::string_view reason);

// 사유 뒤에 붙는 "(<value>)"이며 값은 BR-4 규칙으로 보여 준다.
std::string with_value(std::string_view reason, std::string_view value);

std::string type_mismatch(std::string_view expected, JsonType actual);

} // namespace purplex_rules
