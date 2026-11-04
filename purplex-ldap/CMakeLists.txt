# purplex-ldap.dll: Phase 0 에서는 빈 DLL 입니다. 빌드 순서를 고정하려고 purplex-rules, purplex-hostkit 의존만 선언합니다.
add_library(purplex-ldap SHARED host/ldap_module.cpp)
target_link_libraries(purplex-ldap PRIVATE purplex-rules purplex-hostkit)
target_compile_options(purplex-ldap PRIVATE /WX)
