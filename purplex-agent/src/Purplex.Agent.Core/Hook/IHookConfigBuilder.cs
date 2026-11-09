namespace Purplex.Agent.Core.Hook;

/// <summary>후킹 설정 문서를 만드는 포트. 형식 판정은 네이티브 purplex-rules의 책임이라 구현은 P/Invoke 어댑터가 한다.</summary>
public interface IHookConfigBuilder
{
    HookConfigResult Build(ReadOnlySpan<byte> ruleSet, HookOffsets offsets, string logPath);
}
