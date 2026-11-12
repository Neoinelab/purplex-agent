#pragma once
#include "host_runtime.h"
#include "reader_boundary.h"

namespace purplex_ldap {
template <class Original, class Body>
auto fault_barrier(HostRuntime& state, Original&& original, Body&& body) {
    return purplex_hostkit::with_readers(state.readers, [&] { return purplex_hostkit::fault_barrier(state.faults, original, body); });
}
} // namespace purplex_ldap
