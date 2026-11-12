// DLL이 스스로 내려가거나 작업 스레드를 끝내기 전에 배경 스레드를 정리하는 공용 절차입니다(RPC-003 BR-1·BR-10).
#pragma once

#include <atomic>
#include <initializer_list>
#include <thread>

#include "event_queue.h"
#include "kernel_handles.h"

namespace purplex_hostkit {

inline constexpr DWORD kManagementDrainLimitMs = 5000;

// 관리 줄이 실제로 전송되어 큐에서 빠질 때까지 기다리되, 끊긴 파이프는 limit_ms로 제한한다.
void wait_management_drained(const EventQueue& queue, DWORD limit_ms);

// 멈춤 표시를 켜고 깨운 뒤 모든 배경 스레드가 끝나기를 기다린다.
void stop_background(std::atomic<bool>& stopping, HANDLE wake, std::initializer_list<std::jthread*> workers);

} // namespace purplex_hostkit
