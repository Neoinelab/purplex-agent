using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>purplex_rules.h의 PurplexRulesNormalizeInput과 같은 배치(x64 48바이트).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PurplexRulesNormalizeInput
{
    public PurplexRulesInput Document;
    public long DefaultUpdatedAt;
    public PurplexRulesSidEntry* SidEntries;
    public nuint SidEntryCount;
}

/// <summary>purplex_rules.h의 PurplexRulesSidEntry와 같은 배치(x64 16바이트). 두 문자열은 NUL 종료 UTF-8.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PurplexRulesSidEntry
{
    public byte* Name;
    public byte* Sid;
}
