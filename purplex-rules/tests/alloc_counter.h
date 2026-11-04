// RULE-002/S-34용 테스트 지원: 켜져 있는 동안 전역 operator new 호출 수를 센다.
// 대체 연산자는 alloc_counter.cpp에 있고 이 테스트 실행 파일에만 영향을 준다(DLL은 자기 힙을 쓴다).
// 그래서 할당 시나리오는 DLL 내보내기 대신 정적 링크한 코어로 평가한다.
#pragma once

#include <cstddef>

namespace alloc_probe {

void arm();

// 세기를 멈추고 arm() 이후의 operator new 호출 수를 돌려준다.
std::size_t disarm();

} // namespace alloc_probe
