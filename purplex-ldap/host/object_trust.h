#pragma once
#include "windows_resources.h"

namespace purplex_ldap {
bool trusted_kernel_object(HANDLE handle);
bool trusted_pipe_server(HANDLE handle);
} // namespace purplex_ldap
