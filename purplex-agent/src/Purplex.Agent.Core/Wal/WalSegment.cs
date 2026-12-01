namespace Purplex.Agent.Core.Wal;

/// <summary>
/// EventWal이 아는 세그먼트 하나의 상태. 수와 위치는 EventWal의 잠금 안에서만, Reader는 읽는 쪽 잠금 안에서만 바꾼다.
/// 이전 실행의 세그먼트(Previous)는 시작 확인에서 잃은 수를 이미 셌으므로 다시 읽을 때 세지 않는다.
/// </summary>
internal sealed class WalSegment
{
    public WalSegment(long number, bool previous)
    {
        Number = number;
        Previous = previous;
        Name = WalSegmentHeader.FileName(number);
    }

    public long Number { get; }

    public string Name { get; }

    public bool Previous { get; }

    /// <summary>내려 쓰기를 마친 끝. 다시 보내는 쪽은 여기까지만 읽는다(BR-24).</summary>
    public long Limit { get; set; }

    /// <summary>다음에 읽을 위치. 보냄·보낼 수 없음·읽을 수 없음에서만 앞으로 간다(BR-28).</summary>
    public long ReadOffset { get; set; }

    /// <summary>진행 위치 뒤에 남은 읽을 수 있는 이벤트 수(BR-35).</summary>
    public long EventsLeft { get; set; }

    /// <summary>쓰기 작업이 지금 덧붙이는 세그먼트. 지우지 않고, 끝을 쓰는 중으로 본다.</summary>
    public bool Active { get; set; }

    public WalEventReader? Reader { get; set; }

    public bool Consumed => !Active && ReadOffset >= Limit;

    public bool HasUnread => ReadOffset < Limit;

    public WalPosition Position => new(Number, ReadOffset);
}
