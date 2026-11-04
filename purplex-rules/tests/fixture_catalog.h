// RULE-001용 테스트 지원: contracts/rules에 어떤 fixture가 있고 목록이 그것들에 무엇을 약속하는지.
#pragma once

#include <cstdint>
#include <string>
#include <vector>

#include "rule_text.h"

namespace rules_test {

struct ManifestRow {
    std::string id;
    std::int32_t expected_kind = 0;
    bool accepted = false;
};

inline std::vector<ManifestRow> manifest_rows() {
    std::vector<ManifestRow> rows;
    for (const std::string& line : fixture_lines("rules/appendix-b/manifest.tsv")) {
        const std::vector<std::string> cells = split_on(line, '\t');
        if (cells.size() == 3) {
            rows.push_back(ManifestRow{cells[0], std::stoi(cells[1]), cells[2] == "accepted"});
        }
    }
    return rows;
}

// 받아야 하는 모든 fixture 문서의 상대 경로(contracts/rules 아래).
inline std::vector<std::string> accepted_fixture_paths() {
    std::vector<std::string> paths;
    for (const ManifestRow& row : manifest_rows()) {
        if (row.accepted) {
            paths.push_back("appendix-b/" + row.id + ".json");
        }
    }
    for (const char* extra :
         {"extra/ldap-variant-a.json",
          "extra/ldap-variant-b.json",
          "extra/ldap-unresolved-group.json",
          "extra/ldap-warnings.json"}) {
        paths.emplace_back(extra);
    }
    return paths;
}

// <id>.summary.txt에 적힌 "kind=LdapRuleSet", "version=...", "rules=2".
inline std::string summary_text(const Outcome& outcome) {
    return std::string("kind=") + kind_name(outcome.kind) +
           "\nversion=" + (outcome.has_version ? outcome.version : "null") +
           "\nrules=" + std::to_string(outcome.rule_count);
}

// <id>.lookups.txt에 적힌 "<kind><TAB><value>" 줄.
inline std::vector<std::string> lookup_lines(const std::vector<Lookup>& lookups) {
    std::vector<std::string> lines;
    for (const Lookup& lookup : lookups) {
        lines.push_back(std::to_string(lookup.kind) + "\t" + lookup.value);
    }
    return lines;
}

} // namespace rules_test
