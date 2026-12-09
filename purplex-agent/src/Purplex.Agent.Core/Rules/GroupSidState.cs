namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 그룹 이름 하나의 기억한 SID, 실패 횟수, 다음 재시도 시각(AGT-002 BR-14·BR-15·BR-17).
/// <see cref="GroupSidMemory"/>의 잠금 안에서만 쓴다.
/// </summary>
internal sealed class GroupSidState
{
    private const int TransientFailuresBeforeWarning = 3;

    private int _transientStreak;

    public GroupSidState(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public string? Sid { get; private set; }

    public bool IsFailing { get; private set; }

    public bool IsWarned { get; private set; }

    /// <summary>빠른 재시도 시각. 일시 실패 중이 아니면 null이다.</summary>
    public DateTimeOffset? RetryAt { get; private set; }

    public void Succeeded(string sid)
    {
        Sid = sid;
        IsFailing = false;
        IsWarned = false;
        _transientStreak = 0;
        RetryAt = null;
    }

    public void Failed(SidLookupStatus status, DateTimeOffset now)
    {
        IsFailing = true;
        if (status == SidLookupStatus.NameNotFound)
        {
            _transientStreak = 0;
            RetryAt = null;
            IsWarned = true;
            return;
        }

        _transientStreak++;
        RetryAt = now + RetryDelay(_transientStreak);
        IsWarned |= _transientStreak >= TransientFailuresBeforeWarning;
    }

    /// <summary>적용이 확인된 문서의 SID로 빈 기억만 채운다.</summary>
    public void Restore(string sid) => Sid ??= sid;

    private static TimeSpan RetryDelay(int failures) => TimeSpan.FromSeconds(failures switch
    {
        1 => 30,
        2 => 60,
        3 => 120,
        4 => 240,
        _ => 300,
    });
}
