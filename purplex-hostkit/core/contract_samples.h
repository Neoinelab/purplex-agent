// contracts/ 표본 파일 읽기(테스트 지원, 제품 코드는 쓰지 않음). 시작 위치에서 위로 올라가며 이름이 정확히 contracts 인 폴더를 찾습니다.
// 헤더 전용이며 표준 라이브러리 밖에 의존하지 않습니다(규칙: contracts/README.md, 스펙 AGT-001 BR-47).
#pragma once

#include <filesystem>
#include <fstream>
#include <iterator>
#include <optional>
#include <stdexcept>
#include <string>
#include <string_view>
#include <system_error>

namespace contract_samples {

struct Result {
    bool ok = false;
    std::string text;
    std::string error;
};

namespace detail {

// Windows 는 경로 비교에서 대소문자를 가리지 않아 C# 쪽 Contracts/ 소스 폴더와 섞이므로, 목록에서 실제 이름을 비교합니다.
inline bool has_contracts_folder(const std::filesystem::path& directory) {
    const std::filesystem::path::string_type wanted = std::filesystem::path("contracts").native();
    std::error_code error;
    const std::filesystem::directory_iterator end;
    for (std::filesystem::directory_iterator entry(directory, error); !error && entry != end;
         entry.increment(error)) {
        if (entry->path().filename().native() == wanted && entry->is_directory(error)) {
            return true;
        }
    }
    return false;
}

inline std::optional<std::filesystem::path> locate_contracts_root(const std::filesystem::path& start) {
    std::error_code ignored;
    std::filesystem::path current = std::filesystem::absolute(start, ignored);
    while (!current.empty()) {
        if (has_contracts_folder(current)) {
            return current / "contracts";
        }
        std::filesystem::path parent = current.parent_path();
        if (parent == current) {
            break;
        }
        current = std::move(parent);
    }
    return std::nullopt;
}

// CRLF 는 LF 로, 끝의 줄바꿈은 모두 지웁니다.
inline std::string normalize_text(const std::string& raw) {
    std::string text;
    text.reserve(raw.size());
    for (std::size_t index = 0; index < raw.size(); ++index) {
        const bool is_crlf_cr = raw[index] == '\r' && index + 1 < raw.size() && raw[index + 1] == '\n';
        if (!is_crlf_cr) {
            text.push_back(raw[index]);
        }
    }
    while (!text.empty() && text.back() == '\n') {
        text.pop_back();
    }
    return text;
}

} // namespace detail

inline Result try_read_text(const std::filesystem::path& start_directory, std::string_view relative_path) {
    Result result;
    const std::optional<std::filesystem::path> folder = detail::locate_contracts_root(start_directory);
    if (!folder.has_value()) {
        result.error = "contracts/ 폴더를 찾지 못했습니다 (시작: " + start_directory.string() + ")";
        return result;
    }
    const std::filesystem::path file = *folder / std::filesystem::path(std::string(relative_path));
    std::ifstream stream(file, std::ios::binary);
    if (!stream) {
        result.error = "fixture 파일을 읽을 수 없습니다: " + file.string();
        return result;
    }
    const std::string raw((std::istreambuf_iterator<char>(stream)), std::istreambuf_iterator<char>());
    result.text = detail::normalize_text(raw);
    result.ok = true;
    return result;
}

// 현재 폴더에서 시작합니다. 실패하면 error 를 메시지로 runtime_error 를 던집니다.
inline std::string read_text(std::string_view relative_path) {
    Result result = try_read_text(std::filesystem::current_path(), relative_path);
    if (!result.ok) {
        throw std::runtime_error(result.error);
    }
    return std::move(result.text);
}

} // namespace contract_samples
