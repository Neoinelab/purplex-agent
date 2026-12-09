namespace Purplex.Agent.Core.Startup;

/// <summary>LSASS에 DLL이 없는 이유의 종류(PORTAL-004 BR-27의 1~6줄). None이면 DLL이 있거나 아직 정한 것이 없다.</summary>
public enum LsassInjectionPhase
{
    None,
    Skipped,
    Injecting,
    Failed,
    ReportTimedOut,
    Released,
}

/// <summary>예외로 끝난 시작 경로. 주입 단계와 따로 두어, DLL이 연결되면 원래의 줄 순서로 돌아간다.</summary>
public sealed record LsassStartFailure(string Detail, DateTimeOffset At);

/// <summary>LSASS 주입 상황의 한 순간.</summary>
public sealed record LsassInjectionSnapshot
{
    public LsassInjectionPhase Phase { get; init; }

    /// <summary>건너뛴·실패한 원인. 해제면 DLL이 보낸 이유 그대로다.</summary>
    public string Cause { get; init; } = string.Empty;

    /// <summary>이번 실행의 주입 시도 수.</summary>
    public int Attempts { get; init; }

    public long? ProcessId { get; init; }

    public LsassStartFailure? StartFailure { get; init; }

    /// <summary>지금의 상황이 시작된 시각.</summary>
    public DateTimeOffset Since { get; init; }
}
