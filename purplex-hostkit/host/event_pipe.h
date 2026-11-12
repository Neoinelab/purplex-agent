// 이벤트 큐의 줄을 에이전트 파이프로 보내는 전송 스레드 본문입니다(RPC-003 BR-1·BR-50~BR-53, LDAP-003 BR-18·BR-33).
// 파이프 이름, 여는 권한, 서버 신뢰 프로필은 부르는 DLL이 넘깁니다(RPC-003 BR-4).
#pragma once

#include <atomic>
#include <cstdint>

#include "event_queue.h"
#include "kernel_handles.h"
#include "trust_judgement.h"

namespace purplex_hostkit {

struct EventPipe {
    const wchar_t* name;
    DWORD access;
    PipeServerProfile server;
    // 큐가 비었을 때 깨우기 신호 없이 다시 볼 때까지 기다리는 시간입니다. 들어간 프로세스 수가 DLL마다 달라 부르는 쪽이 정합니다(RPC-003 BR-78).
    DWORD idle_wait_ms;
};

// 전송 스레드가 보는 DLL 상태입니다. lost는 전송 중 예외로 이번 시도를 버린 수(OtherLost)입니다.
struct PipeFeed {
    EventQueue& queue;
    const std::atomic<bool>& stopping;
    HANDLE wake;
    std::atomic<std::uint64_t>& lost;
};

// stopping이 켜질 때까지 돈다. 큐의 줄은 쓰기에 성공한 뒤에만 뺀다.
void transmit_events(const EventPipe& pipe, const PipeFeed& feed);

} // namespace purplex_hostkit
