# 순수 코어(Win32 비의존). 후킹 DLL 과 테스트 exe 가 함께 링크합니다.
add_library(purplex-ldap-core STATIC core/event_line.cpp)
target_include_directories(purplex-ldap-core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_link_libraries(purplex-ldap-core PUBLIC purplex-hostkit)
target_compile_options(purplex-ldap-core PRIVATE /WX)

# purplex-ldap.dll: Phase 0 에서는 빈 DLL 입니다. 빌드 순서를 고정하려고 purplex-rules, purplex-hostkit 의존만 선언합니다.
add_library(purplex-ldap SHARED host/ldap_module.cpp)
target_link_libraries(purplex-ldap PRIVATE purplex-rules purplex-hostkit)
target_compile_options(purplex-ldap PRIVATE /WX)

add_subdirectory(tests)
