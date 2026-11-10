#pragma once
#include "quiescent_value.h"
#include "event_queue.h"
#include <string>
#include <string_view>
#include <unordered_map>

namespace purplex_ldap {

using NameSnapshot = std::unordered_map<std::string, std::string>;

// 읽기는 요청의 Pin 안에서, 채우기는 계정 조회 스레드 하나에서 한다.
class RequesterNames {
  public:
    explicit RequesterNames(ActiveReaders& readers) : snapshots_(readers), pending_(1024, 1048576) {
        snapshots_.replace(std::make_unique<NameSnapshot>());
    }
    std::string name_or_sid(const std::string& sid) {
        const auto* names = snapshots_.get();
        const auto found = names->find(sid);
        if (found != names->end()) { return found->second.empty() ? sid : found->second; }
        if (!sid.empty() && names->size() < 1024) { pending_.push(sid); }
        return sid;
    }
    const std::string* pending() { return pending_.front(); }
    bool needs_lookup(const std::string& sid) const { return !snapshots_.get()->contains(sid) && snapshots_.get()->size() < 1024; }
    void complete(const std::string& sid, std::string name) {
        const auto* current = snapshots_.get();
        if (!current->contains(sid) && current->size() < 1024) {
            auto next = std::make_unique<NameSnapshot>(*current);
            next->emplace(sid, std::move(name));
            snapshots_.replace(std::move(next));
        }
        snapshots_.collect();
        pending_.pop_front();
    }
  private:
    QuiescentValue<NameSnapshot> snapshots_;
    purplex_hostkit::LineLane pending_;
};

} // namespace purplex_ldap
