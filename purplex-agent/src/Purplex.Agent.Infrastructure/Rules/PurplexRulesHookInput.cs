using System.Runtime.InteropServices;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>purplex_rules.h의 PurplexRulesHookConfigInput과 같은 배치(x64 32바이트). 함수 위치 16개는 uint 배열 포인터로 넘긴다.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PurplexRulesHookInput
{
    public byte* RuleSetBytes;
    public nuint RuleSetLength;
    public byte* LogPath;
    public uint* Offsets;
}
