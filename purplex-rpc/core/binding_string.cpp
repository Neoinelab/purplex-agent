#include "binding_string.h"

namespace purplex_rpc {

BindingParts split_binding(std::string_view binding) {
    const std::size_t colon = binding.find(':');
    if (colon == std::string_view::npos) {
        return BindingParts{};
    }
    std::string_view head = binding.substr(0, colon);
    const std::size_t at = head.find('@');
    if (at != std::string_view::npos) {
        head.remove_prefix(at + 1);
    }
    BindingParts parts;
    parts.protocol = head;

    const std::string_view rest = binding.substr(colon + 1);
    const std::size_t open = rest.find('[');
    if (open == std::string_view::npos) {
        parts.address = rest;
        return parts;
    }
    parts.address = rest.substr(0, open);
    const std::string_view inside = rest.substr(open + 1);
    if (inside.find(']') == std::string_view::npos) {
        return parts;
    }
    const std::size_t end = inside.find_first_of(",]");
    parts.endpoint = inside.substr(0, end);
    return parts;
}

} // namespace purplex_rpc
