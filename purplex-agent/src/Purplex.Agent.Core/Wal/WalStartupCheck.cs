namespace Purplex.Agent.Core.Wal;

/// <summary>채널 하나의 시작 확인 상태(PIPE-001 BR-32·BR-78). NotRequested는 시작 확인을 부르지 않은 WAL이다.</summary>
internal enum WalStartupCheck
{
    NotRequested,
    Running,
    Succeeded,
    Failed,
}
