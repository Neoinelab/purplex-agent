# purplex-rules.dll: 규칙 해석 C ABI(docs/dev/rules-abi.md). 에이전트(P/Invoke)와 두 후킹 DLL 이 같은 DLL 을 씁니다.

# 순수 코어(Win32 비의존). DLL 이 정적으로 링크하고, 테스트 exe 도 직접 링크해 재읽기·해시·할당을 확인합니다.
# tests 보다 먼저 정의해야 tests/CMakeLists.txt 가 이 대상을 찾습니다.
add_library(purplex-rules-core STATIC
    core/utf8_text.cpp
    core/case_folding.cpp
    core/folded_text.cpp
    core/ip_address.cpp
    core/json_reader.cpp
    core/json_token.cpp
    core/json_text.cpp
    core/rule_messages.cpp
    core/ip_format.cpp
    core/value_formats.cpp
    core/time_format.cpp
    core/filter_syntax.cpp
    core/document_head.cpp
    core/read_scope.cpp
    core/rule_reader.cpp
    core/input_limit_reader.cpp
    core/ldap_conditions.cpp
    core/rpc_conditions.cpp
    core/document_policy.cpp
    core/sid_resolution.cpp
    core/canonical_writer.cpp
    core/document_hash.cpp
    core/document_check.cpp
    core/document_reread.cpp
    core/rule_bits.cpp
    core/passing_rules.cpp
    core/value_index.cpp
    core/suffix_index.cpp
    core/address_index.cpp
    core/filter_order.cpp
    core/filter_tree.cpp
    core/requester_sids.cpp
    core/axis_builders.cpp
    core/policy_compile.cpp
    core/ldap_policy_compile.cpp
    core/rpc_policy_compile.cpp
    core/axis_narrowing.cpp
    core/decision_fold.cpp
    core/ldap_decide.cpp
    core/rpc_decide.cpp
    core/policy_evaluate.cpp
    core/hook_config_format.cpp
    core/hook_config.cpp
)
target_include_directories(purplex-rules-core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_compile_options(purplex-rules-core PRIVATE /WX)

add_library(purplex-rules SHARED
    core/rules_exports.cpp
    core/result_exports.cpp
    core/policy_exports.cpp
    core/hook_config_exports.cpp
)
target_include_directories(purplex-rules PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}/core")
target_link_libraries(purplex-rules PRIVATE purplex-rules-core)
# 내보내는 쪽만 dllexport, 링크하는 쪽은 dllimport 가 됩니다.
target_compile_definitions(purplex-rules PRIVATE PURPLEX_RULES_BUILDING)
target_compile_options(purplex-rules PRIVATE /WX)
purplex_add_version_resource(purplex-rules "Purplex rule engine")

add_subdirectory(tests)
