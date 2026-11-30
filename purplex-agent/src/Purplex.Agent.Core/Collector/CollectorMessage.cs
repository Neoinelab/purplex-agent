namespace Purplex.Agent.Core.Collector;

/// <summary>
/// Collector로 보낼 값: proto 필드 번호마다 정한 값(COLL-001 BR-17). Core는 NuGet을 참조하지 않으므로 생성된 메시지 대신 이 값을 만들고,
/// Communication이 같은 번호의 필드에 그대로 옮긴다. 채우지 않은 번호는 "", 0, 빈 목록, null이다.
/// </summary>
public sealed class CollectorMessage
{
    private readonly CollectorMessageDraft _values;

    internal CollectorMessage(CollectorChannel channel, string eventType, CollectorMessageDraft values)
    {
        Channel = channel;
        EventType = eventType;
        _values = values;
    }

    public CollectorChannel Channel { get; }

    /// <summary>event_type 글자. raw라 필드 5를 비워도 값이 있다. 크기 초과 경고(L407)와 보낸 이벤트 기록이 쓴다.</summary>
    public string EventType { get; }

    public string Text(int number) => _values.Texts.TryGetValue(number, out var value) ? value : string.Empty;

    public int Number(int number) => _values.Numbers.TryGetValue(number, out var value) ? value : 0;

    public IReadOnlyList<string> List(int number) => _values.Lists.TryGetValue(number, out var value) ? value : [];

    public CollectorTimestamp? Time(int number) => _values.Times.TryGetValue(number, out var value) ? value : null;
}

/// <summary>메시지를 만드는 동안만 채우는 값 묶음. 만든 뒤에는 <see cref="CollectorMessage"/>만 밖으로 나간다.</summary>
internal sealed class CollectorMessageDraft
{
    public Dictionary<int, string> Texts { get; } = [];

    public Dictionary<int, int> Numbers { get; } = [];

    public Dictionary<int, IReadOnlyList<string>> Lists { get; } = [];

    public Dictionary<int, CollectorTimestamp> Times { get; } = [];
}
