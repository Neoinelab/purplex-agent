#include "json_text.h"

namespace purplex_rules {

namespace {

// RFC 8785의 두 글자 이스케이프. 다른 제어 문자는 소문자 \u00xx를 쓴다.
std::string_view short_escape(char letter) {
    switch (letter) {
    case '"':
        return "\\\"";
    case '\\':
        return "\\\\";
    case '\b':
        return "\\b";
    case '\t':
        return "\\t";
    case '\n':
        return "\\n";
    case '\f':
        return "\\f";
    case '\r':
        return "\\r";
    default:
        return {};
    }
}

} // namespace

void append_json_string(BoundedText& out, std::string_view text) {
    static constexpr char kDigits[] = "0123456789abcdef";
    out.append("\"");
    std::size_t run_start = 0;
    for (std::size_t at = 0; at < text.size(); ++at) {
        const auto byte = static_cast<unsigned char>(text[at]);
        if (byte >= 0x20 && byte != '"' && byte != '\\') {
            continue;
        }
        out.append(text.substr(run_start, at - run_start));
        const std::string_view escape = short_escape(text[at]);
        if (!escape.empty()) {
            out.append(escape);
        } else {
            const char unicode[] = {'\\', 'u', '0', '0', kDigits[byte >> 4], kDigits[byte & 0xF]};
            out.append(std::string_view(unicode, sizeof(unicode)));
        }
        run_start = at + 1;
    }
    out.append(text.substr(run_start));
    out.append("\"");
}

} // namespace purplex_rules
