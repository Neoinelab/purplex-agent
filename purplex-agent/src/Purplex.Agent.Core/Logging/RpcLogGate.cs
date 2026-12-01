using System.Globalization;

namespace Purplex.Agent.Core.Logging;

/// <summary>
/// RPC 입력에서 나오는 로그를 종류마다 60초에 한 번만 안쪽 로그로 넘긴다(RPC-001 BR-66).
/// 서비스 하나가 틀린 줄을 쏟아내 로그 파일을 채우는 일을 막으려는 것이며, 센 값과 상태는 호출한 쪽이 따로 갱신한다.
/// </summary>
public sealed class RpcLogGate
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    private readonly object _lock = new();
    private readonly TimeProvider _clock;
    private readonly IAgentLog _inner;
    private readonly Dictionary<RpcLogKind, Slot> _slots = [];

    public RpcLogGate(TimeProvider clock, IAgentLog inner)
    {
        _clock = clock;
        _inner = inner;
    }

    /// <summary>종류 하나의 제한을 받는 로그.</summary>
    public IAgentLog For(RpcLogKind kind) => new KindLog(this, kind);

    /// <summary>경고를 실제로 남겼는지 알려 준다. 제한에 걸리면 건너뛴 건으로 세어 다음 경고 끝에 붙는다.</summary>
    public bool TryWarn(RpcLogKind kind, string message)
    {
        if (Admit(kind, message) is not { } text)
        {
            return false;
        }

        _inner.Warning(text);
        return true;
    }

    private string? Admit(RpcLogKind kind, string message)
    {
        var now = _clock.GetUtcNow();
        lock (_lock)
        {
            _slots.TryGetValue(kind, out var slot);
            if (slot is not null && now - slot.LastLogged < Interval)
            {
                slot.Skipped++;
                return null;
            }

            var skipped = slot?.Skipped ?? 0;
            _slots[kind] = new Slot { LastLogged = now };
            return skipped == 0
                ? message
                : $"{message} (앞선 60초 동안 {skipped.ToString(CultureInfo.InvariantCulture)}건 더)";
        }
    }

    private sealed class Slot
    {
        public DateTimeOffset LastLogged { get; init; }

        public long Skipped { get; set; }
    }

    private sealed class KindLog(RpcLogGate gate, RpcLogKind kind) : IAgentLog
    {
        public void Information(string message) => Pass(message, gate._inner.Information);

        public void Warning(string message) => Pass(message, gate._inner.Warning);

        public void Error(string message) => Pass(message, gate._inner.Error);

        public void Critical(string message) => Pass(message, gate._inner.Critical);

        private void Pass(string message, Action<string> write)
        {
            if (gate.Admit(kind, message) is { } text)
            {
                write(text);
            }
        }
    }
}
