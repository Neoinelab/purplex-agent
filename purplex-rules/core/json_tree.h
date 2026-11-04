// 문서 순서(전위)의 평평한 노드 배열 하나로 저장한 파싱된 JSON 문서. 컨테이너의
// 자식은 바로 뒤에 오고 `next`가 하위 트리 전체를 건너뛰므로 훑을 때 재귀가 필요 없고
// 값당 몇 바이트면 된다(입력은 최대 1 MiB).
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

namespace purplex_rules {

enum class JsonType : std::uint8_t {
    Null,
    Boolean,
    Number,
    String,
    Array,
    Object,
};

using NodeIndex = std::uint32_t;

struct JsonNode {
    JsonType type = JsonType::Null;
    bool truth = false;          // Boolean의 값.
    std::uint32_t offset = 0;    // 값(또는 키)의 첫 입력 바이트.
    NodeIndex next = 0;          // 이 하위 트리 다음의 첫 노드.
    std::uint32_t text_at = 0;   // String/Number: 텍스트 풀의 시작. 컨테이너: 자식 수.
    std::uint32_t text_size = 0; // String/Number: 바이트 길이. 컨테이너: 입력 바이트 길이.
};

// 객체는 멤버마다 String 키 노드 뒤에 값 하위 트리를 저장한다.
struct JsonTree {
    std::vector<JsonNode> nodes;
    std::string pool;

    const JsonNode& at(NodeIndex index) const {
        return nodes[index];
    }

    // 디코딩된 문자열, 또는 쓴 그대로의 숫자 토큰.
    std::string_view text(NodeIndex index) const {
        const JsonNode& node = nodes[index];
        return std::string_view(pool).substr(node.text_at, node.text_size);
    }

    std::size_t child_count(NodeIndex index) const {
        return nodes[index].text_at;
    }
};

// 컨테이너의 첫 자식(배열 요소 또는 첫 키)의 인덱스.
inline NodeIndex first_child(NodeIndex container) {
    return container + 1;
}

} // namespace purplex_rules
