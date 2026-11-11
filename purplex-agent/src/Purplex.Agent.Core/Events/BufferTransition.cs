namespace Purplex.Agent.Core.Events;

/// <summary>버퍼 호출 한 번이 가득 참 표시를 바꿨는지 알린다. 잠금 안에서 정하고 로그는 밖에서 남기려는 값이다.</summary>
internal readonly record struct BufferTransition(BufferTransitionKind Kind, long DroppedWhileFull)
{
    public static BufferTransition None { get; } = new(BufferTransitionKind.None, 0);
}

internal enum BufferTransitionKind
{
    None,
    BecameFull,
    Recovered,
}
