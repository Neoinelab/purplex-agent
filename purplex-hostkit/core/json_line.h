// NDJSON 이벤트 줄 한 개를 만드는 공용 코드입니다(BR-25~29). LDAP·RPC 이벤트가 같은 표기를 씁니다.
// 후킹 스레드에서 돌므로 잠금과 I/O가 없고, 할당은 줄 버퍼 하나입니다. 처음에 크기를 알려 주면 커지지 않습니다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

namespace purplex_hostkit {

// 줄바꿈을 포함한 줄 하나의 상한입니다(BR-29).
inline constexpr std::size_t kMaxEventLineBytes = 4194304;

class JsonLine {
  public:
    explicit JsonLine(std::size_t expected_bytes);

    void text(std::string_view key, std::string_view value);
    void text_list(std::string_view key, const std::vector<std::string>& values);
    void unsigned_number(std::string_view key, std::uint64_t value);
    void signed_number(std::string_view key, std::int64_t value);
    void boolean(std::string_view key, bool value);

    // 해시 글자는 16자리 소문자 16진수입니다. 53비트를 넘는 정수를 잃는 JSON 도구가 있어 숫자로 쓰지 않습니다(BR-26).
    void hash(std::string_view key, std::uint64_t value);
    void no_hash(std::string_view key);

    // 끝낸 줄을 돌려줍니다. 상한을 넘었으면 빈 문자열입니다.
    std::string finish();

  private:
    void key_of(std::string_view key);
    void append(std::string_view part);
    void append_quoted(std::string_view value);

    std::string line_;
    bool first_ = true;
    bool overflowed_ = false;
};

} // namespace purplex_hostkit
