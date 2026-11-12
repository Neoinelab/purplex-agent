#include <algorithm>
#include <set>
#include <string>
#include <string_view>
#include <vector>

#include "entry_points.h"
#include "native_test.h"

namespace {

const std::vector<std::string> kAllSix = {
        "NdrStubCall2",
        "NdrServerCallAll",
        "NdrServerCallNdr64",
        "NdrAsyncServerCall",
        "Ndr64AsyncServerCallAll",
        "Ndr64AsyncServerCall64",
};

// 내보내기 표 대신 이름 집합으로 답하는 가짜입니다.
class FakeExports : public purplex_rpc::ExportLookup {
  public:
    explicit FakeExports(const std::vector<std::string>& names) : names_(names.begin(), names.end()) {}
    bool exports(std::string_view name) override {
        return names_.count(std::string(name)) != 0;
    }

  private:
    std::set<std::string> names_;
};

std::vector<std::string> sorted(std::vector<std::string> names) {
    std::sort(names.begin(), names.end());
    return names;
}

std::vector<std::string> without(const std::string& removed) {
    std::vector<std::string> names = kAllSix;
    names.erase(std::remove(names.begin(), names.end(), removed), names.end());
    return names;
}

} // namespace

// Scenario: RPC-003/S-14 내보내기 표에 있는 진입점만 후킹 목록에 넣는다.
PURPLEX_TEST(all_six_exported_entry_points_are_hooked_and_none_is_skipped) {
    FakeExports exports(kAllSix);
    const purplex_rpc::EntrySelection selection = purplex_rpc::select_entry_points(exports);
    check_that(sorted(selection.hooked) == sorted(kAllSix));
    check_that(selection.skipped.empty());
}

// Scenario: RPC-003/S-14 내보내기 표에 있는 진입점만 후킹 목록에 넣는다.
PURPLEX_TEST(a_missing_ndr64_entry_point_is_skipped_and_the_other_five_are_hooked) {
    FakeExports exports(without("NdrServerCallNdr64"));
    const purplex_rpc::EntrySelection selection = purplex_rpc::select_entry_points(exports);
    check_that(sorted(selection.hooked) == sorted(without("NdrServerCallNdr64")));
    check_that(selection.skipped == std::vector<std::string>{"NdrServerCallNdr64"});
}

// Scenario: RPC-003/S-14 내보내기 표에 있는 진입점만 후킹 목록에 넣는다.
PURPLEX_TEST(no_exported_entry_point_means_nothing_is_hooked) {
    FakeExports exports({});
    const purplex_rpc::EntrySelection selection = purplex_rpc::select_entry_points(exports);
    check_that(selection.hooked.empty());
    check_that(sorted(selection.skipped) == sorted(kAllSix));
}
