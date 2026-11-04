#include "address_index.h"

#include <algorithm>
#include <cstddef>
#include <string_view>

namespace purplex_rules {

namespace {

constexpr std::size_t kKeySize = 18;

// 계열, 접두 길이, 네트워크 바이트가 같은 키는 같은 네트워크다.
void write_key(const IpAddress& address, int prefix, char (&key)[kKeySize]) noexcept {
    const IpAddress network = network_part(address, prefix);
    key[0] = network.v6 ? '6' : '4';
    key[1] = static_cast<char>(prefix);
    for (std::size_t index = 0; index < network.bytes.size(); ++index) {
        key[2 + index] = static_cast<char>(network.bytes[index]);
    }
}

} // namespace

void AddressCollector::add(const IpNetwork& network, std::uint16_t rule) {
    char key[kKeySize];
    write_key(network.address, network.prefix, key);
    values_.add(std::string_view(key, kKeySize), rule);
    std::vector<std::uint8_t>& prefixes = prefixes_[network.address.v6 ? 1 : 0];
    const auto prefix = static_cast<std::uint8_t>(network.prefix);
    const auto at = std::lower_bound(prefixes.begin(), prefixes.end(), prefix);
    if (at == prefixes.end() || *at != prefix) {
        prefixes.insert(at, prefix);
    }
}

AddressIndex::AddressIndex(AddressCollector& collector, std::size_t words) :
    values_(KeyMatch::Exact, collector.values_.take(words)),
    prefixes_(collector.prefixes_) {}

void AddressIndex::unite_networks_of(const IpAddress& address, PassingRules& rules) const noexcept {
    for (const std::uint8_t prefix : prefixes_[address.v6 ? 1 : 0]) {
        char key[kKeySize];
        write_key(address, prefix, key);
        if (const RuleSet* listed = values_.find(std::string_view(key, kKeySize))) {
            rules.unite(*listed);
        }
    }
}

} // namespace purplex_rules
