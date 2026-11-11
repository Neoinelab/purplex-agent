// LDAP-004용 테스트 지원: 입력 상한 경계를 만드는 요청 메모리 조립 도구.
// 모든 요청은 오프셋 0의 메시지이고, 큰 데이터는 노드 영역 뒤(kBigData)에 둔다.
#pragma once

#include <cstdint>
#include <string>

#include "request_decode.h"
#include "request_memory_fixture.h"

namespace ldap_test {

inline constexpr std::size_t kBigArena = 6u << 20;
inline constexpr std::size_t kBigData = 5u << 20;
inline constexpr std::size_t kNameData = 2048;
inline constexpr std::size_t kChainStart = 8192;
inline constexpr std::size_t kNodeStride = 32;

// 문자열 칸(길이, 포인터) 하나를 만든다. 데이터는 이미 arena 안에 있어야 한다.
inline void set_text(RequestArena& arena, std::size_t slot, std::size_t length, std::size_t data) {
    arena.put<std::uint64_t>(slot, length);
    arena.put<std::uintptr_t>(slot + 8, arena.at(data));
}

struct AttributeChain {
    std::size_t count;
    std::size_t name_slot;
    std::size_t name_length;
    std::size_t last_length; // 0이면 name_length와 같다.
};

// 속성 목록: head 칸의 포인터가 첫 노드를 가리키고, 노드는 32바이트(다음 포인터 + 이름 칸)다.
inline void put_attribute_chain(RequestArena& arena, std::size_t head, const AttributeChain& chain) {
    arena.put<std::uintptr_t>(head, arena.at(kChainStart));
    for (std::size_t index = 0; index < chain.count; ++index) {
        const std::size_t node = kChainStart + index * kNodeStride;
        const bool last = index + 1 == chain.count;
        arena.put<std::uintptr_t>(node, last ? 0 : arena.at(node + kNodeStride));
        const std::size_t length = last && chain.last_length != 0 ? chain.last_length : chain.name_length;
        set_text(arena, node + chain.name_slot, length, kBigData);
    }
}

// 검색 요청의 앞부분: DN "DC=corp", 범위 subtree(2), 속성 목록 없음.
inline void begin_search(RequestArena& arena) {
    arena.slice(16, 1024, "DC=corp");
    arena.put<std::uint32_t>(32, 2);
    arena.text(kNameData, "cn");
}

// 깊이 depth인 조건: NOT을 depth-1번 겹치고 맨 안쪽에 presence를 둔다. 첫 노드는 메시지 안(오프셋 56)이다.
inline void put_nested_filter(RequestArena& arena, std::size_t depth) {
    const auto node_of = [](std::size_t level) {
        return level == 0 ? std::size_t{56} : kChainStart + (level - 1) * kNodeStride;
    };
    for (std::size_t level = 0; level < depth; ++level) {
        const std::size_t node = node_of(level);
        if (level + 1 < depth) {
            arena.put<std::uint64_t>(node, 3);
            arena.put<std::uintptr_t>(node + 8, arena.at(node_of(level + 1)));
        } else {
            arena.put<std::uint64_t>(node, 8);
            set_text(arena, node + 8, 2, kNameData);
        }
    }
}

// AND 하나와 그 아래 presence 조건 leaves개. 조건 항목 수는 leaves + 1이다.
inline void put_and_of_presence(RequestArena& arena, std::size_t leaves) {
    arena.put<std::uint64_t>(56, 1);
    arena.put<std::uintptr_t>(64, arena.at(kChainStart));
    for (std::size_t index = 0; index < leaves; ++index) {
        const std::size_t link = kChainStart + index * kNodeStride;
        arena.put<std::uintptr_t>(link, index + 1 == leaves ? 0 : arena.at(link + kNodeStride));
        arena.put<std::uint64_t>(link + 8, 8);
        set_text(arena, link + 16, 2, kNameData);
    }
}

// 같음 조건 하나(속성 "cn", 값은 'x'를 length번)를 첫 노드 자리에 둔다. 글자로 만든 길이는 length + 5다.
inline void put_equality(RequestArena& arena, std::size_t length) {
    arena.put<std::uint64_t>(56, 4);
    set_text(arena, 64, 2, kNameData);
    arena.text(kBigData, std::string(length, 'x'));
    set_text(arena, 80, length, kBigData);
}

// AND 아래 같음 조건 둘. 값은 둘 다 같은 600,000바이트 'x'다.
inline void put_and_of_two_equalities(RequestArena& arena, std::size_t length) {
    arena.put<std::uint64_t>(56, 1);
    arena.put<std::uintptr_t>(64, arena.at(kChainStart));
    arena.text(kBigData, std::string(length, 'x'));
    for (std::size_t index = 0; index < 2; ++index) {
        const std::size_t link = kChainStart + index * 48;
        arena.put<std::uintptr_t>(link, index == 0 ? arena.at(link + 48) : 0);
        arena.put<std::uint64_t>(link + 8, 4);
        set_text(arena, link + 16, 2, kNameData);
        set_text(arena, link + 32, length, kBigData);
    }
}

} // namespace ldap_test
