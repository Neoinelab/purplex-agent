using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>purplex_rules.h의 PurplexRulesInput과 같은 배치(x64 24바이트).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PurplexRulesInput
{
    public byte* Bytes;
    public nuint Length;
    public int ExpectedKind;
}
