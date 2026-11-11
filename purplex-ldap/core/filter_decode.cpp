#include "request_decode.h"
#include <stdexcept>
#include <string_view>

namespace purplex_ldap {
namespace {

class FilterText {
  public:
    explicit FilterText(const RequestMemory& memory) : memory_(memory) {}
    std::string read(std::uintptr_t root) {
        linked(root, 1);
        return std::move(text_);
    }
  private:
    void append(std::string_view text) {
        if (text.size() > kMaxFilterBytes - text_.size()) { throw InputLimitExceeded(InputLimit::filter_bytes); }
        text_.append(text);
    }
    void value(std::string_view text) {
        constexpr char hex[] = "0123456789abcdef";
        for (const unsigned char letter : text) {
            if (letter == 0 || letter == '*' || letter == '(' || letter == ')' || letter == '\\') {
                const char escaped[] = {'\\', hex[letter >> 4], hex[letter & 15]};
                append(std::string_view(escaped, 3));
            } else {
                const char byte = static_cast<char>(letter);
                append(std::string_view(&byte, 1));
            }
        }
    }
    void count_item() {
        if (++nodes_ > kMaxFilterItems) { throw InputLimitExceeded(InputLimit::filter_items); }
    }
    void linked(std::uintptr_t link, unsigned depth) {
        while (link != 0) {
            single(field_address(link, 8), depth);
            link = request_value<std::uintptr_t>(memory_, link);
            if (link == 1) { return; }
        }
    }
    void single(std::uintptr_t node, unsigned depth) {
        if (depth > kMaxFilterDepth) { throw InputLimitExceeded(InputLimit::filter_depth); }
        count_item();
        const auto kind = request_value<std::uint64_t>(memory_, node);
        const auto body = field_address(node, 8);
        append("(");
        if (kind == 1 || kind == 2) {
            append(kind == 1 ? "&" : "|");
            const auto child = request_value<std::uintptr_t>(memory_, body);
            if (child == 0) { throw std::runtime_error("빈 검색 조건 묶음"); }
            linked(child, depth + 1);
        } else if (kind == 3) {
            append("!");
            single(request_value<std::uintptr_t>(memory_, body), depth + 1);
        } else {
            leaf(kind, body);
        }
        append(")");
    }
    void substring(std::uintptr_t body) {
        append(request_text(memory_, {body, 0}));
        append("=");
        auto part = request_field<std::uintptr_t>(memory_, {body, 16});
        bool first = true;
        while (part != 0) {
            count_item();
            const auto kind = request_field<std::uint64_t>(memory_, {part, 8});
            if (kind < 1 || kind > 3 || (kind == 1 && !first)) { throw std::runtime_error("부분 문자열 종류 오류"); }
            if (first && kind != 1) { append("*"); }
            value(request_text(memory_, {part, 16}));
            const auto next = request_value<std::uintptr_t>(memory_, part);
            if (kind != 3) { append("*"); }
            if (kind == 3 && next != 0) { throw std::runtime_error("마지막 부분 문자열 뒤 항목"); }
            first = false;
            part = next;
        }
        if (first) { throw std::runtime_error("빈 부분 문자열 조건"); }
    }
    void leaf(std::uint64_t kind, std::uintptr_t body) {
        if (kind == 5) { substring(body); return; }
        if (kind == 10) {
            append(request_text(memory_, {body, 24}));
            append(":");
            append(request_text(memory_, {body, 8}));
            append(":=");
            value(request_text(memory_, {body, 40}));
            return;
        }
        append(request_text(memory_, {body, 0}));
        switch (kind) {
        case 4: append("="); break;
        case 6: append(">="); break;
        case 7: append("<="); break;
        case 8: append("=*"); return;
        case 9: append("~="); break;
        default: throw std::runtime_error("검색 조건 종류 오류");
        }
        value(request_text(memory_, {body, 16}));
    }
    const RequestMemory& memory_;
    std::string text_;
    std::size_t nodes_ = 0;
};

} // namespace
std::string decode_search_filter(const RequestMemory& memory, std::uintptr_t linked_filter) {
    return FilterText(memory).read(linked_filter);
}
} // namespace purplex_ldap
