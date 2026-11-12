// RPC-003 테스트 지원: 큐에 쌓인 줄을 모두 꺼내고, 줄 안의 키 값을 글자로 읽습니다.
#pragma once

#include <cstdint>
#include <cstdio>
#include <optional>
#include <string>
#include <vector>

#include "event_queue.h"

namespace rpc_test {

// 관리 줄 차선과 일반 줄 차선에 든 줄을 모두 빼서 돌려줍니다(peek는 관리 줄이 먼저입니다).
inline std::vector<std::string> drain(purplex_hostkit::EventQueue& queue) {
    std::vector<std::string> lines;
    while (const std::optional<std::string> line = queue.peek()) {
        lines.push_back(*line);
        queue.pop();
    }
    return lines;
}

inline bool has(const std::string& line, const std::string& piece) {
    return line.find(piece) != std::string::npos;
}

// "<키>":"값" 의 값(이스케이프를 풀지 않음). 키가 없으면 "<missing>"입니다.
inline std::string text_of(const std::string& line, const std::string& key) {
    const std::string head = "\"" + key + "\":\"";
    const std::size_t from = line.find(head);
    if (from == std::string::npos) {
        return "<missing>";
    }
    std::size_t at = from + head.size();
    std::string value;
    while (at < line.size() && line[at] != '"') {
        if (line[at] == '\\' && at + 1 < line.size()) {
            value.push_back(line[at]);
            ++at;
        }
        value.push_back(line[at]);
        ++at;
    }
    return value;
}

// "<키>":숫자 의 숫자. 키가 없으면 -1입니다.
inline std::int64_t number_of(const std::string& line, const std::string& key) {
    const std::string head = "\"" + key + "\":";
    const std::size_t from = line.find(head);
    if (from == std::string::npos) {
        return -1;
    }
    return std::stoll(line.substr(from + head.size()));
}

inline std::string operation_of(const std::string& line) {
    return text_of(line, "Operation");
}

inline std::string hash_text(std::uint64_t hash) {
    char buffer[17];
    std::snprintf(buffer, sizeof(buffer), "%016llx", static_cast<unsigned long long>(hash));
    return buffer;
}

} // namespace rpc_test
