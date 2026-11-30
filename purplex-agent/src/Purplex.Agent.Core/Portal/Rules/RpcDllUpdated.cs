using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>RPC dllUpdated 입력(BR-34). CurrentHash가 null이면 현재 문서가 없다.</summary>
public sealed record RpcDllState(
    string? FileHash,
    string? CurrentHash,
    IReadOnlyList<RpcProcess> Applied,
    IReadOnlyList<RpcProcess> Rejected,
    IReadOnlyList<RpcProcess> Mismatched);

public static class RpcDllUpdated
{
    /// <summary>파일 해시와 현재 문서 해시가 같고, 적용 보고가 하나 이상 있고, 거부·불일치 보고가 없을 때만 참이다.</summary>
    public static bool Judge(RpcDllState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.CurrentHash is not null
            && string.Equals(state.FileHash, state.CurrentHash, StringComparison.Ordinal)
            && state.Applied.Count > 0
            && state.Rejected.Count == 0
            && state.Mismatched.Count == 0;
    }
}
