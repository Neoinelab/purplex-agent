#include "filter_syntax.h"

#include <cstddef>

namespace purplex_rules {

namespace {

bool is_alpha(char letter) {
    return (letter >= 'a' && letter <= 'z') || (letter >= 'A' && letter <= 'Z');
}

bool is_digit(char letter) {
    return letter >= '0' && letter <= '9';
}

bool is_hex(char letter) {
    return is_digit(letter) || (letter >= 'a' && letter <= 'f') || (letter >= 'A' && letter <= 'F');
}

bool is_key_letter(char letter) {
    return is_alpha(letter) || is_digit(letter) || letter == '-';
}

// RFC 4515 문법의 재귀 하강. 재귀는 중첩 수준마다만 일어나며 내려가기 전에
// kMaxFilterDepth로 제한된다.
class FilterScanner {
  public:
    explicit FilterScanner(std::string_view text) : text_(text) {}

    bool scan_whole() {
        return filter(1) && at_ == text_.size();
    }

  private:
    bool filter(int depth) {
        if (depth > kMaxFilterDepth || !next_is('(') || ++items_ > kMaxFilterItems) {
            return false;
        }
        ++at_;
        if (!component(depth) || !next_is(')')) {
            return false;
        }
        ++at_;
        return true;
    }

    bool component(int depth) {
        if (next_is('&') || next_is('|')) {
            ++at_;
            if (!next_is('(')) {
                return false;
            }
            while (next_is('(')) {
                if (!filter(depth + 1)) {
                    return false;
                }
            }
            return true;
        }
        if (next_is('!')) {
            ++at_;
            return filter(depth + 1);
        }
        return item();
    }

    bool item() {
        if (next_is(':')) {
            return extensible(false);
        }
        if (!attribute_description()) {
            return false;
        }
        if (next_is(':')) {
            return extensible(true);
        }
        if (next_is('=')) {
            ++at_;
            return value(true);
        }
        if ((next_is('~') || next_is('>') || next_is('<')) && at_ + 1 < text_.size() &&
            text_[at_ + 1] == '=') {
            at_ += 2;
            return value(false);
        }
        return false;
    }

    // attr [":dn"] [":" rule] ":=" value 또는 [":dn"] ":" rule ":=" value. `at_`은 첫 ':'에 있다.
    bool extensible(bool has_attribute) {
        const bool dn_flag = starts_with_dn();
        if (dn_flag) {
            at_ += 3;
        }
        if (starts_with(":=")) {
            if (!has_attribute && !dn_flag) {
                return false;
            }
            at_ += 2;
            return value(false);
        }
        if (!next_is(':')) {
            return false;
        }
        ++at_;
        if (!object_identifier() || !starts_with(":=")) {
            return false;
        }
        at_ += 2;
        return value(false);
    }

    bool attribute_description() {
        if (!object_identifier()) {
            return false;
        }
        while (next_is(';')) {
            ++at_;
            const std::size_t start = at_;
            while (at_ < text_.size() && is_key_letter(text_[at_])) {
                ++at_;
            }
            if (at_ == start) {
                return false;
            }
        }
        return true;
    }

    // descr(ALPHA *keychar) 또는 numericoid(number 1*("." number)).
    bool object_identifier() {
        if (at_ < text_.size() && is_alpha(text_[at_])) {
            while (at_ < text_.size() && is_key_letter(text_[at_])) {
                ++at_;
            }
            return true;
        }
        if (!number()) {
            return false;
        }
        bool dotted = false;
        while (next_is('.')) {
            ++at_;
            if (!number()) {
                return false;
            }
            dotted = true;
        }
        return dotted;
    }

    bool number() {
        if (!(at_ < text_.size() && is_digit(text_[at_]))) {
            return false;
        }
        if (text_[at_++] == '0') {
            return true;
        }
        while (at_ < text_.size() && is_digit(text_[at_])) {
            ++at_;
        }
        return true;
    }

    // ')' 앞에서 멈추고 닫는 검사는 filter()에 맡긴다.
    bool value(bool star_allowed) {
        while (at_ < text_.size() && text_[at_] != ')') {
            const char letter = text_[at_];
            if (letter == '(' || (letter == '*' && !star_allowed)) {
                return false;
            }
            if (letter == '\\') {
                if (at_ + 2 >= text_.size() || !is_hex(text_[at_ + 1]) || !is_hex(text_[at_ + 2])) {
                    return false;
                }
                at_ += 2;
            }
            ++at_;
        }
        return true;
    }

    // ":dn" 뒤에 ':'가 온다(ABNF 리터럴은 대소문자 없이 비교).
    bool starts_with_dn() const {
        return at_ + 3 < text_.size() && text_[at_] == ':' &&
               (text_[at_ + 1] == 'd' || text_[at_ + 1] == 'D') &&
               (text_[at_ + 2] == 'n' || text_[at_ + 2] == 'N') && text_[at_ + 3] == ':';
    }

    bool starts_with(std::string_view prefix) const {
        return text_.substr(at_).starts_with(prefix);
    }

    bool next_is(char letter) const {
        return at_ < text_.size() && text_[at_] == letter;
    }

    std::string_view text_;
    std::size_t at_ = 0;
    int items_ = 0;
};

} // namespace

bool is_search_filter(std::string_view text) {
    FilterScanner scanner(text);
    return scanner.scan_whole();
}

} // namespace purplex_rules
