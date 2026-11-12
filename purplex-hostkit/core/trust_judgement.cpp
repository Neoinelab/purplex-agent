#include "trust_judgement.h"

namespace purplex_hostkit {

namespace {

constexpr std::uint32_t kGenericAll = 0x10000000;
constexpr std::uint32_t kStandardRightsRequired = 0x000F0000;
constexpr unsigned long kAccessDenied = 5;

bool is_admin_or_system(Principal principal) {
    return principal == Principal::system || principal == Principal::administrators;
}

bool full_control(std::uint32_t mask) {
    return (mask & kGenericAll) != 0 || (mask & kStandardRightsRequired) == kStandardRightsRequired;
}

// 상속받지 않은 SYSTEM 전체 권한 허용 ACE 하나만 있어야 한다. 다른 ACE가 하나라도 있으면 믿지 않는다.
bool single_system_ace(const std::vector<AceFacts>& aces) {
    if (aces.size() != 1) {
        return false;
    }
    const AceFacts& ace = aces.front();
    return ace.allow && !ace.inherited && ace.principal == Principal::system && full_control(ace.access_mask);
}

// 거부 ACE는 권한을 줄이기만 하므로 보지 않는다. 허용 ACE는 세 주체만, SYSTEM 밖은 읽기 권한 안에서만.
bool readers_cannot_write(const std::vector<AceFacts>& aces, std::uint32_t reader_mask) {
    for (const AceFacts& ace : aces) {
        if (!ace.allow) {
            continue;
        }
        if (ace.principal == Principal::system) {
            continue;
        }
        const bool reader =
                ace.principal == Principal::administrators || ace.principal == Principal::all_services;
        if (!reader || (ace.access_mask & ~reader_mask) != 0) {
            return false;
        }
    }
    return true;
}

} // namespace

ObjectProfile ldap_object_profile() {
    return ObjectProfile{AceShape::single_system_owner_ace, 0};
}

ObjectProfile rpc_object_profile(std::uint32_t reader_access_mask) {
    return ObjectProfile{AceShape::readers_without_write, reader_access_mask};
}

bool is_trusted_object(const ObjectFacts& object, const ObjectProfile& profile) {
    if (!is_admin_or_system(object.owner) || !object.has_dacl || !object.dacl_protected) {
        return false;
    }
    if (profile.shape == AceShape::single_system_owner_ace) {
        return single_system_ace(object.aces);
    }
    return readers_cannot_write(object.aces, profile.reader_access_mask);
}

PipeServerProfile ldap_pipe_server_profile() {
    return PipeServerProfile{false};
}

PipeServerProfile rpc_pipe_server_profile() {
    return PipeServerProfile{true};
}

PipeServerVerdict judge_pipe_server(const PipeServerFacts& facts, const PipeServerProfile& profile) {
    if (facts.server_opened) {
        return facts.token_user == Principal::system ? PipeServerVerdict::connect
                                                     : PipeServerVerdict::disconnect_and_retry;
    }
    // 서비스 계정 프로세스는 SYSTEM 프로세스를 열지 못할 수 있다. 그때만 파이프를 만든 주체를 본다.
    const bool owner_counts = profile.owner_when_denied && facts.open_error == kAccessDenied;
    return owner_counts && is_admin_or_system(facts.pipe_owner) ? PipeServerVerdict::connect
                                                                : PipeServerVerdict::disconnect_and_retry;
}

} // namespace purplex_hostkit
