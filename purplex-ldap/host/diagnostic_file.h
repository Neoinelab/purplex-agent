#pragma once
#include "windows_resources.h"
#include <string_view>

namespace purplex_ldap {
KernelResource open_diagnostic_file(std::wstring_view path);
} // namespace purplex_ldap
