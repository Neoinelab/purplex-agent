# Detours 4.0.1 고정 빌드입니다. LDAP·RPC DLL이 공용 host 라이브러리(purplex-hostkit-host)를 거쳐 함께 씁니다(RPC-003 BR-63).
include(FetchContent)
FetchContent_Declare(purplex_detours_source
    URL https://codeload.github.com/microsoft/Detours/zip/refs/tags/v4.0.1
    URL_HASH SHA256=5ab84eb08fb9befeb16ffd04ca283731b1e0e1e53b1947ce7868d4b9654e43fc
    DOWNLOAD_EXTRACT_TIMESTAMP TRUE)
FetchContent_MakeAvailable(purplex_detours_source)
set(detours_source "${purplex_detours_source_SOURCE_DIR}/src")
add_library(purplex-detours STATIC
    "${detours_source}/detours.cpp" "${detours_source}/modules.cpp"
    "${detours_source}/disasm.cpp" "${detours_source}/image.cpp"
    "${detours_source}/creatwth.cpp" "${detours_source}/disolx86.cpp"
    "${detours_source}/disolx64.cpp" "${detours_source}/disolia64.cpp"
    "${detours_source}/disolarm.cpp" "${detours_source}/disolarm64.cpp")
target_include_directories(purplex-detours SYSTEM PUBLIC "${detours_source}")
target_compile_definitions(purplex-detours PRIVATE WIN32_LEAN_AND_MEAN _WIN32_WINNT=0x0601)
# 공식 4.0.1은 기존 MSVC 언어 규칙으로 작성됐다. 제품 코드의 /permissive-는 유지한다.
target_compile_options(purplex-detours PRIVATE /permissive)
