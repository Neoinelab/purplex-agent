// LDAP `ips`, `except.ips`와 RPC `ip`(RULE-002 BR-17, BR-28): 어떤 규칙 주소와 CIDR 범위가
// 요청 주소를 포함하는지 본다. 규칙이 쓰는 접두 길이마다 한 번씩 숫자로 비교해 찾는다.
#pragma once

#include <array>
#include <cstdint>
#include <string>
#include <vector>

#include "ip_address.h"
#include "passing_rules.h"
#include "value_index.h"

namespace purplex_rules {

class AddressCollector {
  public:
    void add(const IpNetwork& network, std::uint16_t rule);

  private:
    friend class AddressIndex;
    ValueCollector values_{KeyMatch::Exact};
    std::array<std::vector<std::uint8_t>, 2> prefixes_; // [0] IPv4, [1] IPv6, 오름차순.
};

class AddressIndex {
  public:
    AddressIndex() = default;
    AddressIndex(AddressCollector& collector, std::size_t words);

    // `address`를 포함하는 모든 규칙 네트워크의 규칙을 더한다.
    void unite_networks_of(const IpAddress& address, PassingRules& rules) const noexcept;

  private:
    ValueIndex values_;
    std::array<std::vector<std::uint8_t>, 2> prefixes_;
};

} // namespace purplex_rules
