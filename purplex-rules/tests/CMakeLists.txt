# purplex-rules/CMakeLists.txt 가 add_subdirectory(tests) 로 붙입니다.
# 공유 라이브러리 purplex-rules(공개 include 폴더 core/)와 헤더 전용 purplex-hostkit 대상이 먼저 있어야 합니다.
# RULE-001 의 "코어로" 시나리오(S-29, S-34~S-37, S-38, S-39 의 재읽기)는 순수 코어를 직접 링크하므로,
# purplex-rules/CMakeLists.txt 가 add_subdirectory(tests) 보다 앞에서 정적 라이브러리 purplex-rules-core 를 정의해야 합니다.
add_executable(purplex-rules-tests
    main.cpp
    abi_version_tests.cpp
    empty_rule_fixture_tests.cpp
    empty_document_tests.cpp
    enforceable_rules_tests.cpp
    size_limit_tests.cpp
    invalid_argument_tests.cpp
    null_safety_tests.cpp
    export_fence_tests.cpp
    syntax_tests.cpp
    document_head_tests.cpp
    structure_tests.cpp
    action_value_tests.cpp
    no_condition_tests.cpp
    ip_value_tests.cpp
    rpc_value_tests.cpp
    metadata_tests.cpp
    policy_tests.cpp
    except_block_only_tests.cpp
    summary_lookup_tests.cpp
    canonical_tests.cpp
    hash_tests.cpp
    abi_arguments_tests.cpp
    filter_syntax_tests.cpp
    reread_tests.cpp
    fixed_point_tests.cpp
    rule_sample_files_tests.cpp
    phase0_replacement_tests.cpp
    fuzz_tests.cpp
    worst_case_tests.cpp
    policy_compile_tests.cpp
    policy_contract_tests.cpp
    policy_lookup_tests.cpp
    decision_rule_tests.cpp
    ldap_condition_tests.cpp
    ldap_group_tests.cpp
    ldap_user_sid_tests.cpp
    ldap_user_sid_contract_tests.cpp
    ldap_filter_tests.cpp
    ldap_except_tests.cpp
    rpc_condition_tests.cpp
    maintained_scope_tests.cpp
    changed_scope_tests.cpp
    appendix_b_decision_tests.cpp
    differential_tests.cpp
    reference_sanity_tests.cpp
    alloc_counter.cpp
    no_allocation_tests.cpp
    evaluate_argument_tests.cpp
    concurrency_tests.cpp
    hostile_request_tests.cpp
    supplier_exception_tests.cpp
    empty_zone_address_tests.cpp
    hook_config_build_tests.cpp
    hook_config_parse_tests.cpp
    result_updated_at_tests.cpp
    input_limit_document_tests.cpp
    input_limit_abi_tests.cpp
    rpc_target_document_tests.cpp
    rpc_target_policy_tests.cpp
    rpc_sid_list_tests.cpp
    rpc_sid_list_decide_tests.cpp
    rpc_sid_list_contract_tests.cpp
    rpc_opnum_list_tests.cpp
    rpc_opnum_list_decide_tests.cpp
    rpc_opnum_list_contract_tests.cpp
)
# ws2_32: RULE-002 차분 테스트의 기준 엔진이 플랫폼 inet_pton으로 주소를 해석합니다.
target_link_libraries(purplex-rules-tests PRIVATE purplex-rules purplex-hostkit ws2_32)

if(TARGET purplex-rules-core)
    target_link_libraries(purplex-rules-tests PRIVATE purplex-rules-core)
    target_compile_definitions(purplex-rules-tests PRIVATE PURPLEX_RULES_TESTS_HAVE_CORE)
else()
    # 대상이 아직 없으면 구성은 깨지지 않고, 테스트 하나가 이유를 밝히며 실패합니다.
    target_sources(purplex-rules-tests PRIVATE core_target_missing_tests.cpp)
endif()

# 저장소 루트에서 실행해야 빌드 트리 밖에서도 표본 리더가 contracts/ 를 찾습니다.
add_test(NAME purplex-rules-tests COMMAND purplex-rules-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")

# RULE-002/S-35: 규칙 8,192개 정책의 시간 측정. 실행 파일·테스트 이름을 따로 두고("-R purplex-rules-tests"에 안 걸림)
# 라벨 perf를 붙여 게이트와 기본 test preset(debug·release)이 빼게 합니다. Release에서 손으로 돌립니다:
#   ctest --preset perf
add_executable(purplex-rules-perf-tests
    main.cpp
    perf_tests.cpp
)
target_link_libraries(purplex-rules-perf-tests PRIVATE purplex-rules purplex-hostkit)
add_test(NAME purplex-rules-perf-tests COMMAND purplex-rules-perf-tests WORKING_DIRECTORY "${PURPLEX_REPO_ROOT}")
set_tests_properties(purplex-rules-perf-tests PROPERTIES LABELS perf)
