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

# 제품 버전의 원본은 version.props 하나입니다(INS-004 BR-36, BR-37).
# 결과: PURPLEX_VERSION_TEXT(적힌 글자 그대로), PURPLEX_VERSION_COMMAS(리소스의 네 자리 숫자).
function(purplex_read_product_version path)
    set(failure "  version.props의 PurplexVersion을 읽을 수 없습니다: ${path}")
    if(NOT EXISTS "${path}" OR IS_DIRECTORY "${path}")
        message(FATAL_ERROR "${failure}")
    endif()
    # 이 파일만 바꾼 뒤 빌드만 다시 해도 구성이 다시 돌아야 합니다(BR-38).
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${path}")
    file(READ "${path}" content)

    # 주석 처리한 옛 값은 읽지 않습니다. CMake 정규식에는 짧은 일치가 없어 위치로 잘라 냅니다.
    string(FIND "${content}" "<!--" opening)
    while(NOT opening EQUAL -1)
        string(SUBSTRING "${content}" 0 ${opening} head)
        string(SUBSTRING "${content}" ${opening} -1 tail)
        string(FIND "${tail}" "-->" closing)
        if(closing EQUAL -1)
            message(FATAL_ERROR "${failure}")
        endif()
        math(EXPR closing "${closing} + 3")
        string(SUBSTRING "${tail}" ${closing} -1 rest)
        set(content "${head}${rest}")
        string(FIND "${content}" "<!--" opening)
    endwhile()

    string(REGEX MATCHALL "<PurplexVersion>[^<]*</PurplexVersion>" elements "${content}")
    list(LENGTH elements element_count)
    if(NOT element_count EQUAL 1
       OR NOT elements MATCHES "^<PurplexVersion>(([0-9]+)\\.([0-9]+)\\.([0-9]+))</PurplexVersion>$")
        message(FATAL_ERROR "${failure}")
    endif()
    set(text "${CMAKE_MATCH_1}")
    set(parts "${CMAKE_MATCH_2}" "${CMAKE_MATCH_3}" "${CMAKE_MATCH_4}")

    # Windows Installer 가 제품 버전으로 다루는 범위입니다(BR-35).
    set(commas "")
    set(limits 255 255 65535)
    foreach(index RANGE 2)
        list(GET parts ${index} part)
        list(GET limits ${index} limit)
        # 앞의 0 을 남기면 리소스 컴파일러가 다른 진법으로 읽을 수 있어 떼어 냅니다.
        string(REGEX MATCH "[1-9][0-9]*$|0$" number "${part}")
        if(number GREATER limit)
            message(FATAL_ERROR "${failure}")
        endif()
        string(APPEND commas "${number},")
    endforeach()

    set(PURPLEX_VERSION_TEXT "${text}" PARENT_SCOPE)
    set(PURPLEX_VERSION_COMMAS "${commas}0" PARENT_SCOPE)
endfunction()

purplex_read_product_version("${CMAKE_SOURCE_DIR}/version.props")

# DLL 대상 하나에 버전 리소스를 붙입니다(BR-36, BR-41). 리소스 스크립트는 빌드 폴더에만 만듭니다(BR-40).
# 글자는 ASCII 만 씁니다. 리소스 컴파일러가 파일 인코딩에 따라 다르게 읽기 때문입니다(BR-39).
function(purplex_add_version_resource target description)
    set(resource_script "${CMAKE_CURRENT_BINARY_DIR}/${target}-version.rc")
    # 0x40004 는 VOS_NT_WINDOWS32, 0x2 는 VFT_DLL 입니다. SDK 헤더 없이 컴파일되도록 숫자로 씁니다.
    file(CONFIGURE OUTPUT "${resource_script}" NEWLINE_STYLE CRLF @ONLY CONTENT [==[
1 VERSIONINFO
FILEVERSION @PURPLEX_VERSION_COMMAS@
PRODUCTVERSION @PURPLEX_VERSION_COMMAS@
FILEFLAGSMASK 0x3fL
FILEFLAGS 0x0L
FILEOS 0x40004L
FILETYPE 0x2L
FILESUBTYPE 0x0L
BEGIN
    BLOCK "StringFileInfo"
    BEGIN
        BLOCK "040904B0"
        BEGIN
            VALUE "CompanyName", "Purplex"
            VALUE "FileDescription", "@description@"
            VALUE "FileVersion", "@PURPLEX_VERSION_TEXT@.0"
            VALUE "InternalName", "@target@"
            VALUE "OriginalFilename", "@target@.dll"
            VALUE "ProductName", "Purplex Agent"
            VALUE "ProductVersion", "@PURPLEX_VERSION_TEXT@"
        END
    END
    BLOCK "VarFileInfo"
    BEGIN
        VALUE "Translation", 0x0409, 1200
    END
END
]==])
    target_sources(${target} PRIVATE "${resource_script}")
endfunction()

foreach(module IN ITEMS purplex-rules purplex-hostkit purplex-ldap purplex-rpc)
    if(EXISTS "${CMAKE_SOURCE_DIR}/${module}/CMakeLists.txt")
        add_subdirectory(${module})
    endif()
endforeach()
