# 네이티브 C++ 모듈 빌드 진입점. VS Code(CMake Tools)와 tools/run-gates.ps1 이 CMakePresets.json 으로 부릅니다.
# 빌드 순서(PRD 4.2절): purplex-rules → purplex-hostkit → purplex-ldap · purplex-rpc. 모듈은 생기는 대로 붙습니다.
cmake_minimum_required(VERSION 3.28)
project(purplex LANGUAGES CXX)

if(NOT CMAKE_SIZEOF_VOID_P EQUAL 8)
    message(FATAL_ERROR "purplex 네이티브 모듈은 x64 전용입니다(PRD 4.1절).")
endif()

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_EXPORT_COMPILE_COMMANDS ON)

if(MSVC)
    # /utf-8: 소스를 CP949 로 읽어 한국어 주석이 다음 줄을 삼키는 문제를 원천 차단합니다(N3 게이트는 방어선으로 유지).
    add_compile_options(/utf-8 /W4 /permissive- /Zc:__cplusplus /EHsc /sdl)
    # VC++ 재배포 패키지 없는 서버에서 동작해야 하므로 CRT 를 정적으로 링크합니다(NFR-05).
    set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
endif()

# DLL 과 테스트 exe 를 build/msvc-x64/bin/<구성>/ 한 곳에 둡니다(C# 테스트·빌드 스크립트가 여기서 가져감, 스펙 AGT-001 BR-46).
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bin/$<CONFIG>")

enable_testing()

# 테스트가 contracts/ fixture 를 찾을 때 쓰는 저장소 루트.
set(PURPLEX_REPO_ROOT "${CMAKE_SOURCE_DIR}" CACHE INTERNAL "")

foreach(module IN ITEMS purplex-rules purplex-hostkit purplex-ldap purplex-rpc)
    if(EXISTS "${CMAKE_SOURCE_DIR}/${module}/CMakeLists.txt")
        add_subdirectory(${module})
    endif()
endforeach()
