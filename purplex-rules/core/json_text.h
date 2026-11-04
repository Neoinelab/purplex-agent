// 정규형의 출력 쪽: 크기 한도에서 자라기를 멈추되 길이는 계속 세는 텍스트 버퍼이므로
// 너무 큰 결과도 메모리에 담지 않고 실제 길이를 보고한다.
#pragma once

#include <cstddef>
#include <string>
#include <string_view>

namespace purplex_rules {

class BoundedText {
  public:
    explicit BoundedText(std::size_t limit) : limit_(limit) {}

    void append(std::string_view part) {
        length_ += part.size();
        if (length_ <= limit_) {
            text_.append(part);
        }
    }

    std::size_t length() const {
        return length_;
    }
    bool overflowed() const {
        return length_ > limit_;
    }
    std::string take() {
        return std::move(text_);
    }

  private:
    std::size_t limit_;
    std::size_t length_ = 0;
    std::string text_;
};

// RFC 8785 3.2.2.2 문자열 이스케이프: '"', '\', U+0000-U+001F만 이스케이프한다.
void append_json_string(BoundedText& out, std::string_view text);

} // namespace purplex_rules
