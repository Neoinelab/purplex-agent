#include "entry_points.h"

namespace purplex_rpc {

EntrySelection select_entry_points(ExportLookup& lookup) {
    EntrySelection selection;
    for (const std::string_view name : kEntryPointNames) {
        // 운영체제 버전에 따라 없는 진입점이 있습니다. 없으면 건너뛰고 나머지만 겁니다.
        (lookup.exports(name) ? selection.hooked : selection.skipped).emplace_back(name);
    }
    return selection;
}

} // namespace purplex_rpc
