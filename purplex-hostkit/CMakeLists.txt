# 공용 코어. LDAP·RPC 가 함께 링크합니다. 테스트 지원 헤더(contract_samples.h, native_test.h)도 같은 include 폴더로 나갑니다.
add_library(purplex-hostkit STATIC
    core/shared_rule_header.cpp
    core/event_queue.cpp
    core/json_line.cpp
    core/management_line.cpp
    core/counter_report.cpp
    core/trust_judgement.cpp
)
target_include_directories(purplex-hostkit PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_compile_features(purplex-hostkit PUBLIC cxx_std_20)
target_compile_options(purplex-hostkit PRIVATE /WX)

# 공용 host 부품(Win32·Detours 사용). 두 후킹 DLL 만 링크하고 자동 테스트는 없습니다(RPC-003 BR-1).
include(detours.cmake)
add_library(purplex-hostkit-host STATIC
    host/object_security.cpp
    host/event_pipe.cpp
    host/detour_batch.cpp
    host/thread_hold.cpp
    host/rules_library.cpp
    host/host_clock.cpp
    host/rule_channel.cpp
    host/background_work.cpp
)
target_include_directories(purplex-hostkit-host PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/host")
target_link_libraries(purplex-hostkit-host PUBLIC purplex-hostkit purplex-detours advapi32 delayimp)
target_compile_options(purplex-hostkit-host PRIVATE /WX)

add_subdirectory(tests)
