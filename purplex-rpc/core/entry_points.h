// rpcrt4.dll에서 후킹할 서버 쪽 진입점 여섯 개 중 내보내기 표에 있는 것만 고릅니다(RPC-003 BR-23~BR-25).
#pragma once

#include <array>
#include <string>
#include <string_view>
#include <vector>

namespace purplex_rpc {

// 표 순서가 후킹 순서입니다. 호스트의 원래 함수 자리도 이 순서로 둡니다.
inline constexpr std::array<std::string_view, 6> kEntryPointNames = {
        "NdrStubCall2",
        "NdrServerCallAll",
        "NdrServerCallNdr64",
        "NdrAsyncServerCall",
        "Ndr64AsyncServerCallAll",
        "Ndr64AsyncServerCall64",
};

class ExportLookup {
  public:
    virtual ~ExportLookup() = default;
    virtual bool exports(std::string_view name) = 0;
};

struct EntrySelection {
    std::vector<std::string> hooked;
    std::vector<std::string> skipped;
};

EntrySelection select_entry_points(ExportLookup& lookup);

} // namespace purplex_rpc
