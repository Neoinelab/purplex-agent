#include "rule_receiver.h"
#include "object_trust.h"
#include <vector>

namespace purplex_ldap {

void RuleReceiver::announce_initial() {
    state_.management(initial_);
    initial_.kind = ManagementKind::config_updated;
    state_.management(initial_);
}

void RuleReceiver::report_receive_failure() {
    if (attempted_applied_ && state_.policy.get() != nullptr) {
        const auto* policy = state_.policy.get();
        state_.management({ManagementKind::config_updated, attempted_sequence_, attempted_hash_, policy->hash, policy->rule_count});
        return;
    }
    state_.management({ManagementKind::config_rejected, attempted_sequence_, attempted_hash_, 0, 0, "규칙 문서를 읽다가 오류가 났습니다"});
}

bool RuleReceiver::open() {
    if (view_) { return true; }
    KernelResource mapping(OpenFileMappingW(FILE_MAP_READ | READ_CONTROL, FALSE, L"Global\\PurplexLdapRules"));
    KernelResource changed(OpenEventW(SYNCHRONIZE | READ_CONTROL, FALSE, L"Global\\PurplexLdapRulesChanged"));
    KernelResource unload(OpenEventW(SYNCHRONIZE | READ_CONTROL, FALSE, L"Global\\PurplexLdapUnload"));
    if (!mapping || !changed || !unload || !trusted_kernel_object(mapping.get()) ||
        !trusted_kernel_object(changed.get()) || !trusted_kernel_object(unload.get())) { return false; }
    MemoryView view(MapViewOfFile(mapping.get(), FILE_MAP_READ, 0, 0, purplex_hostkit::kSharedTotalSize));
    if (!view) { return false; }
    mapping_ = std::move(mapping);
    view_ = std::move(view);
    state_.changed = std::move(changed);
    state_.unload = std::move(unload);
    return true;
}

ReceiveStatus RuleReceiver::reject(const purplex_hostkit::SharedReadResult& read, std::string reason, bool first) {
    if (first) { state_.management({ManagementKind::protection_removed, 0, 0, 0, 0, reason}); }
    state_.management({ManagementKind::config_rejected, read.sequence, read.document_hash, 0, 0, std::move(reason)});
    return first ? ReceiveStatus::failed : ReceiveStatus::waiting;
}

ReceiveStatus RuleReceiver::poll(bool first) {
    attempted_sequence_ = 0;
    attempted_hash_ = 0;
    attempted_applied_ = false;
    if (!open()) { return ReceiveStatus::waiting; }
    std::vector<std::uint8_t> bytes;
    const auto read = purplex_hostkit::read_shared_document({
        {static_cast<const std::uint8_t*>(view_.get()), purplex_hostkit::kSharedTotalSize}, sequence_, nullptr}, bytes);
    attempted_sequence_ = read.sequence;
    attempted_hash_ = read.document_hash;
    if (read.kind == purplex_hostkit::SharedReadKind::rejected) {
        sequence_ = read.sequence;
        return reject(read, read.reason, first);
    }
    if (read.kind != purplex_hostkit::SharedReadKind::document) { return ReceiveStatus::waiting; }
    sequence_ = read.sequence;
    auto parsed = read_policy_document(bytes);
    if (parsed.document == nullptr) { return reject(read, std::move(parsed.reason), first); }
    if (first && !bind_functions(state_.functions, *purplex_rules_hook_config_offsets(parsed.document->config.get()))) {
        return reject(read, "함수 위치 없음", true);
    }
    const auto hash = parsed.document->hash;
    const auto count = parsed.document->rule_count;
    if (!state_.policy.replace(std::move(parsed.document))) { return reject(read, "진행 중인 요청의 이전 정책 보관 상한 초과", first); }
    attempted_applied_ = true;
    const auto milliseconds = static_cast<std::uint64_t>(read.check_interval_sec) * 1000;
    interval_ms_ = static_cast<DWORD>(milliseconds < MAXDWORD ? milliseconds : MAXDWORD - 1);
    state_.queue_limit.store(read.queue_line_limit, std::memory_order_relaxed);
    state_.events.set_line_limit(read.queue_line_limit);
    if (!first) { state_.management({ManagementKind::config_updated, read.sequence, read.document_hash, hash, count}); }
    else {
        // 후킹 확정 뒤에만 보고하도록 첫 문서의 번호와 해시를 저장한다.
        initial_ = {ManagementKind::protection_added, read.sequence, read.document_hash, hash, count};
    }
    return ReceiveStatus::accepted;
}
} // namespace purplex_ldap
