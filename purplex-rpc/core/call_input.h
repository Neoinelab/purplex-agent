// 호출 사실(바인딩 문자열, 상대 주소, 인터페이스 UUID, opnum)을 규칙 판정 입력으로 채웁니다(RPC-001 3.4절).
// 판정 입력이 글자 포인터를 들고 있어서 글자를 소유하는 타입으로 감쌉니다. 복사하면 포인터가 깨지므로 막습니다.
#pragma once

#include <array>
#include <cstdint>
#include <string>
#include <string_view>

#include "peer_address.h"
#include "purplex_rules.h"

namespace purplex_rpc {

struct CallFacts {
    std::string_view binding;
    PeerAddress peer;
    std::array<std::uint8_t, 16> interface_uuid{};
    std::uint32_t opnum = 0;
};

class JudgeInput {
  public:
    JudgeInput(const CallFacts& facts, PurplexRulesIdentity identity);
    JudgeInput(const JudgeInput&) = delete;
    JudgeInput& operator=(const JudgeInput&) = delete;

    const PurplexRulesRpcCall& call() const {
        return call_;
    }

    // 이벤트의 SrcPort입니다. 상대 주소가 없으면 빈 글자입니다.
    std::string_view source_port() const {
        return source_port_;
    }

  private:
    std::string source_address_;
    std::string protocol_;
    std::string source_port_;
    PurplexRulesRpcCall call_{};
};

// 소문자 8-4-4-4-12 글자입니다. 입력은 GUID 메모리 배치(Data1·2·3 little-endian)입니다.
std::string format_uuid(const std::array<std::uint8_t, 16>& uuid);

} // namespace purplex_rpc
