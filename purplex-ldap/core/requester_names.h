#pragma once
#include "event_queue.h"
#include "event_stamp.h"
#include "quiescent_value.h"
#include <chrono>
#include <cstdint>
#include <string>
#include <string_view>
#include <unordered_map>
#include <utility>
#include <vector>

namespace purplex_ldap {

inline constexpr std::size_t kRequesterNameCapacity = 1024;
inline constexpr std::int64_t kFailedNameRetryMs = 300000;

// 이름이 비어 있으면 조회 실패 결과다. 넣은 시각은 실패 결과의 만료에만 쓴다(LDAP-004 BR-14).
struct CachedName {
    std::string name;
    std::int64_t stored_ms = 0;
};

using NameSnapshot = std::unordered_map<std::string, CachedName>;

// 벽시계를 바꿔도 만료가 앞당겨지거나 미뤄지지 않게 단조 시계를 쓴다.
class SteadyMilliseconds final : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override {
        return std::chrono::duration_cast<std::chrono::milliseconds>(
                       std::chrono::steady_clock::now().time_since_epoch()
        )
                .count();
    }
};

// 읽기는 요청의 Pin 안에서, 채우기는 계정 조회 스레드 하나에서 한다. 요청 경로는 캐시에 쓰지 않는다(LDAP-003 BR-24).
class RequesterNames {
  public:
    explicit RequesterNames(purplex_hostkit::ActiveReaders& readers) :
        clock_(own_clock_),
        snapshots_(readers),
        pending_(1024, 1048576) {
        start();
    }
    RequesterNames(purplex_hostkit::ActiveReaders& readers, const purplex_hostkit::UnixClock& clock) :
        clock_(clock),
        snapshots_(readers),
        pending_(1024, 1048576) {
        start();
    }
    std::string name_or_sid(const std::string& sid) {
        const auto* names = snapshots_.get();
        const auto found = names->find(sid);
        if (found != names->end() && !found->second.name.empty()) {
            return found->second.name;
        }
        // 캐시가 가득 차도 예약한다. 자리는 조회 스레드가 넣을 때 만든다(BR-16).
        if (!sid.empty() && (found == names->end() || expired(found->second))) {
            pending_.push(sid);
        }
        return sid;
    }
    const std::string* pending() { return pending_.front(); }
    bool needs_lookup(const std::string& sid) const {
        const auto* names = snapshots_.get();
        const auto found = names->find(sid);
        return found == names->end() || expired(found->second);
    }
    std::size_t cached_count() const {
        return snapshots_.get()->size();
    }
    // 맨 앞 예약을 끝낸다. 공개하지 못하면 예약을 남기고 false를 돌려 다음 차례에 다시 처리한다(BR-17).
    bool complete(const std::string& sid, std::string name) {
        return finish_front(sid, std::move(name), needs_lookup(sid));
    }
    // 조회 스레드 하나만 부른다. 조회가 던져도 맨 앞 예약을 빼서 뒤의 예약이 막히지 않게 하고, 실패한 SID는 캐시에 넣지 않는다.
    template <class Lookup> bool resolve_next(Lookup&& lookup) {
        const auto* sid = pending_.front();
        if (sid == nullptr) {
            return false;
        }
        try {
            // 조회 전에 정한 판단을 그대로 쓴다. 조회 사이에 만료 경계를 지나도 조회 없이 실패 시각만 고치지 않게 한다.
            const bool lookup_needed = needs_lookup(*sid);
            return finish_front(
                    *sid, lookup_needed ? std::forward<Lookup>(lookup)(*sid) : std::string{}, lookup_needed
            );
        } catch (...) {
            pending_.pop_front();
            throw;
        }
    }

  private:
    bool finish_front(const std::string& sid, std::string name, bool lookup_needed) {
        if (lookup_needed && !publish(sid, std::move(name))) {
            return false;
        }
        snapshots_.collect();
        pending_.pop_front();
        return true;
    }
    void start() {
        order_.reserve(kRequesterNameCapacity + 1);
        snapshots_.replace(std::make_unique<NameSnapshot>());
    }
    bool expired(const CachedName& entry) const {
        return entry.name.empty() && clock_.now_unix_ms() - entry.stored_ms >= kFailedNameRetryMs;
    }
    // 새 표를 다 만든 뒤 공개하고, 공개에 성공한 때만 넣은 순서를 고친다. 순서 고치기는 할당하지 않는다.
    bool publish(const std::string& sid, std::string name) {
        const auto* current = snapshots_.get();
        auto next = std::make_unique<NameSnapshot>(*current);
        std::string key = sid;
        const bool refreshed = next->erase(sid) != 0;
        const bool evicting = !refreshed && next->size() >= kRequesterNameCapacity && !order_.empty();
        if (evicting) {
            next->erase(order_.front());
        }
        next->emplace(sid, CachedName{std::move(name), clock_.now_unix_ms()});
        if (!snapshots_.replace(std::move(next))) {
            return false;
        }
        if (refreshed) {
            forget_order(sid);
        }
        if (evicting) {
            order_.erase(order_.begin());
        }
        order_.push_back(std::move(key));
        return true;
    }
    void forget_order(const std::string& sid) {
        for (auto at = order_.begin(); at != order_.end(); ++at) {
            if (*at == sid) {
                order_.erase(at);
                return;
            }
        }
    }

    SteadyMilliseconds own_clock_;
    const purplex_hostkit::UnixClock& clock_;
    purplex_hostkit::QuiescentValue<NameSnapshot> snapshots_;
    purplex_hostkit::LineLane pending_;
    // 가장 먼저 넣은 SID가 앞이다. 조회 스레드만 만진다(BR-16).
    std::vector<std::string> order_;
};

} // namespace purplex_ldap
