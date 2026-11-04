// 테스트 전용: 시스템 임시 폴더 아래에 만드는 일회용 폴더 트리.
#pragma once

#include <atomic>
#include <chrono>
#include <filesystem>
#include <fstream>
#include <string>
#include <string_view>

namespace hostkit_test {

class TempTree {
  public:
    TempTree() {
        static std::atomic<unsigned> counter{0};
        const auto stamp = std::chrono::steady_clock::now().time_since_epoch().count();
        root_ = std::filesystem::temp_directory_path() /
                ("purplex-hostkit-tests-" + std::to_string(stamp) + "-" + std::to_string(counter++));
        std::filesystem::create_directories(root_);
    }
    TempTree(const TempTree&) = delete;
    TempTree& operator=(const TempTree&) = delete;
    ~TempTree() {
        std::error_code ignored;
        std::filesystem::remove_all(root_, ignored);
    }

    const std::filesystem::path& root() const {
        return root_;
    }

    // 바이너리 모드로 써서 CR과 LF를 그대로 보존합니다.
    void write_file(const std::filesystem::path& relative, std::string_view bytes) const {
        const std::filesystem::path full = root_ / relative;
        std::filesystem::create_directories(full.parent_path());
        std::ofstream stream(full, std::ios::binary);
        stream.write(bytes.data(), static_cast<std::streamsize>(bytes.size()));
    }

    std::filesystem::path make_directory(const std::filesystem::path& relative) const {
        const std::filesystem::path full = root_ / relative;
        std::filesystem::create_directories(full);
        return full;
    }

  private:
    std::filesystem::path root_;
};

} // namespace hostkit_test
