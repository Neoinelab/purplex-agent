# purplex-rules.dll: 규칙 해석 C ABI(docs/dev/rules-abi.md). 에이전트(P/Invoke)와 두 후킹 DLL 이 같은 DLL 을 씁니다.
add_library(purplex-rules SHARED
    core/document_check.cpp
    core/rules_exports.cpp
)
target_include_directories(purplex-rules PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
# 내보내는 쪽만 dllexport, 링크하는 쪽은 dllimport 가 됩니다.
target_compile_definitions(purplex-rules PRIVATE PURPLEX_RULES_BUILDING)
target_compile_options(purplex-rules PRIVATE /WX)

add_subdirectory(tests)
