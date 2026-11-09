namespace Purplex.Agent.Core.Hook;

/// <summary>후킹 설정 문서 만들기 결과. 실패하면 <see cref="Document"/>는 비어 있다.</summary>
public sealed record HookConfigResult(bool Succeeded, IReadOnlyList<string> Errors)
{
    public ReadOnlyMemory<byte> Document { get; init; }

    public ulong Hash { get; init; }

    /// <summary>문서 종류 값(PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG = 4).</summary>
    public int Kind { get; init; }
}
