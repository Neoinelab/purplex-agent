#include <algorithm>
#include <chrono>
#include <cstdint>
#include <filesystem>
#include <fstream>
#include <iterator>
#include <string>
#include <vector>

#include "core_bridge.h"
#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

namespace {

constexpr std::uint64_t kSeed = 20261104;
constexpr int kInputCount = 50000;
constexpr int kLargeEvery = 2500;
constexpr std::size_t kMaxInputBytes = 1048700;
constexpr int kMaxReportedFailures = 5;

// SplitMix64: 어느 기계에서나 같은 입력이 나오도록 고정된 이식 가능한 생성기.
class SplitMix {
  public:
    explicit SplitMix(std::uint64_t seed) : state_(seed) {}

    std::uint64_t next() {
        state_ += 0x9E3779B97F4A7C15ULL;
        std::uint64_t value = state_;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9ULL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBULL;
        return value ^ (value >> 31);
    }

    std::size_t below(std::size_t limit) {
        return limit == 0 ? 0 : static_cast<std::size_t>(next() % limit);
    }

    char byte() {
        return static_cast<char>(next() & 0xFF);
    }

  private:
    std::uint64_t state_;
};

std::vector<std::string> read_seed_documents() {
    namespace fs = std::filesystem;
    const auto root = contract_samples::detail::locate_contracts_root(fs::current_path());
    std::vector<fs::path> paths;
    if (root.has_value()) {
        for (const fs::directory_entry& entry : fs::recursive_directory_iterator(*root / "rules")) {
            if (entry.is_regular_file() && entry.path().extension() == ".json") {
                paths.push_back(entry.path());
            }
        }
    }
    std::sort(paths.begin(), paths.end());
    std::vector<std::string> documents;
    for (const fs::path& path : paths) {
        std::ifstream stream(path, std::ios::binary);
        documents.emplace_back((std::istreambuf_iterator<char>(stream)), std::istreambuf_iterator<char>());
    }
    return documents;
}

void mutate_once(std::string& data, SplitMix& rng) {
    const std::size_t at = rng.below(data.size() + 1);
    const std::size_t span = 1 + rng.below(8);
    switch (rng.below(6)) {
    case 0:
        if (!data.empty()) {
            data[std::min(at, data.size() - 1)] = rng.byte();
        }
        break;
    case 1:
        data.erase(std::min(at, data.size()), span);
        break;
    case 2:
        data.insert(at, data.substr(std::min(at, data.size()), span));
        break;
    case 3:
        data.insert(at, std::string(span, rng.byte()));
        break;
    case 4:
        data.resize(at);
        break;
    default:
        data.insert(at, 1, "{}[]\",:\\"[rng.below(8)]);
        break;
    }
}

std::string make_input(const std::vector<std::string>& seeds, int index, SplitMix& rng) {
    std::string data;
    if (index % 50 == 49) {
        data.resize(rng.below(4096));
        for (char& letter : data) {
            letter = rng.byte();
        }
        return data;
    }
    data = seeds[rng.below(seeds.size())];
    const std::size_t rounds = 1 + rng.below(4);
    for (std::size_t round = 0; round < rounds; ++round) {
        mutate_once(data, rng);
    }
    if (index % kLargeEvery == 0) {
        data.resize(kMaxInputBytes - rng.below(700), ' ');
    }
    return data;
}

bool is_valid_utf8(const std::string& text) {
    std::size_t index = 0;
    while (index < text.size()) {
        const auto lead = static_cast<unsigned char>(text[index]);
        const std::size_t length = lead < 0x80                      ? 1
                                   : (lead >= 0xC2 && lead <= 0xDF) ? 2
                                   : (lead >= 0xE0 && lead <= 0xEF) ? 3
                                   : (lead >= 0xF0 && lead <= 0xF4) ? 4
                                                                    : 0;
        if (length == 0 || index + length > text.size()) {
            return false;
        }
        std::uint32_t point = length == 1 ? lead : lead & (0xFF >> (length + 1));
        for (std::size_t follow = 1; follow < length; ++follow) {
            const auto next = static_cast<unsigned char>(text[index + follow]);
            if ((next & 0xC0) != 0x80) {
                return false;
            }
            point = (point << 6) | (next & 0x3F);
        }
        const bool overlong = (length == 3 && point < 0x800) || (length == 4 && point < 0x10000);
        if (overlong || (point >= 0xD800 && point <= 0xDFFF) || point > 0x10FFFF) {
            return false;
        }
        index += length;
    }
    return true;
}

bool is_clean_message(const std::string& text) {
    return !text.empty() && is_valid_utf8(text) && text.find('\n') == std::string::npos &&
           text.find('\r') == std::string::npos && text.find(": ") != std::string::npos;
}

// 이 입력에서 처음으로 깨진 약속을 설명하는 글을 돌려주고, 모든 약속이 지켜지면 ""를 돌려줍니다.
std::string broken_promise(const Outcome& outcome) {
    if (outcome.status != 0 || !outcome.has_result) {
        return "status " + std::to_string(outcome.status);
    }
    if (outcome.verdict != 0 && outcome.verdict != 1) {
        return "verdict " + std::to_string(outcome.verdict);
    }
    if (outcome.verdict == 0 && outcome.errors.empty()) {
        return "rejected without an error";
    }
    for (const std::vector<std::string>* list : {&outcome.errors, &outcome.warnings}) {
        for (const std::string& message : *list) {
            if (!is_clean_message(message)) {
                return "malformed message: " + shorten(message);
            }
        }
    }
    return "";
}

std::string check_one_input(const std::string& data, const NormalizeContext& context) {
    for (std::int32_t kind = 0; kind <= 3; ++kind) {
        const std::string broken = broken_promise(run_validate(data, kind));
        if (!broken.empty()) {
            return "validate kind " + std::to_string(kind) + ": " + broken;
        }
    }
    const Outcome normalized = run_normalize(data, context);
    const std::string broken = broken_promise(normalized);
    if (!broken.empty()) {
        return "normalize: " + broken;
    }
    for (const std::int32_t kind : {1, 2}) {
        core_reread(data, kind);
    }
    if (normalized.verdict != 1) {
        return "";
    }
    const Outcome again = run_normalize(normalized.canonical, context);
    if (again.verdict != 1 || again.canonical != normalized.canonical) {
        return "normalized bytes are not a fixed point";
    }
    const bool rereadable = normalized.kind == 1 || normalized.kind == 2;
    return rereadable && !core_reread(normalized.canonical, normalized.kind).applicable
                   ? "canonical bytes are not applicable"
                   : "";
}

} // namespace

// Scenario: RULE-001/S-38 고정 시드 퍼징.
PURPLEX_TEST(seeded_mutation_fuzzing_never_crashes_hangs_or_breaks_the_result_promises) {
    // Given contracts/rules의 모든 fixture에서 고정 시드 20261104로 만든 입력 50000개.
    const std::vector<std::string> seeds = read_seed_documents();
    check_that(seeds.size() >= 30);
    if (seeds.empty()) {
        return;
    }
    const NormalizeContext context = standard_context();
    SplitMix rng(kSeed);
    int reported = 0;
    const auto started = std::chrono::steady_clock::now();
    for (int index = 0; index < kInputCount; ++index) {
        const std::string data = make_input(seeds, index, rng);
        // When 그 입력에 validate(kind 0~3), normalize, 재읽기(kind 1~2)를 돌리면.
        const auto input_started = std::chrono::steady_clock::now();
        const std::string broken = check_one_input(data, context);
        const auto elapsed = std::chrono::steady_clock::now() - input_started;
        // Then 모든 약속이 지켜지고 어떤 입력도 1초가 걸리지 않는다.
        if (!broken.empty() && reported++ < kMaxReportedFailures) {
            fail_case(
                    "fuzz input " + std::to_string(index) + " (" + std::to_string(data.size()) + " bytes)",
                    broken,
                    "all promises hold"
            );
        }
        if (elapsed > std::chrono::seconds(1) && reported++ < kMaxReportedFailures) {
            fail_case("fuzz input " + std::to_string(index), "took longer than 1 second", "under 1 second");
        }
    }
    const auto total = std::chrono::steady_clock::now() - started;
    expect_that("whole run under 60 seconds", total < std::chrono::seconds(60));
    expect_that("no broken input", reported == 0);
}
