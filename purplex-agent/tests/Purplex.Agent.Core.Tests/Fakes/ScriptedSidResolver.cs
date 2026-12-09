using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 이름마다 조회 결과를 바꿔 가며 쓰는 계정 조회 대역(AGT-002 BR-1). 정하지 않은 이름은 "이름 없음"이다.
/// 조회한 때를 시작부터의 초로 적고, 다음 조회 한 번을 붙잡아 둘 수 있다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class ScriptedSidResolver : ISidResolver
{
    private readonly object _gate = new();
    private readonly Dictionary<string, SidLookupResult> _results = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(long Second, RuleLookup Lookup)> _queries = [];
    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _start;
    private (LookupHold Hold, SidLookupResult Result)? _held;
    private string? _heldName;
    private Exception? _thrown;

    public ScriptedSidResolver(TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _start = _clock.GetUtcNow();
    }

    public static SidLookupResult Resolved(string sid) => new(SidLookupStatus.Resolved, sid);

    public static SidLookupResult Missing { get; } = new(SidLookupStatus.NameNotFound, null);

    public static SidLookupResult Down { get; } = new(SidLookupStatus.TransientFailure, null);

    public void Set(string name, SidLookupResult result)
    {
        lock (_gate)
        {
            _results[name] = result;
        }
    }

    public void Found(string name, string sid) => Set(name, Resolved(sid));

    public void NotFound(string name) => Set(name, Missing);

    public void Unavailable(string name) => Set(name, Down);

    /// <summary>다음 조회 한 번을 <see cref="LookupHold.Release"/>까지 붙잡고, 풀리면 <paramref name="result"/>를 돌려준다. 그 뒤의 조회는 붙잡지 않는다.</summary>
    public LookupHold HoldNext(SidLookupResult result) => Hold(null, result);

    /// <summary><see cref="HoldNext(SidLookupResult)"/>와 같되 그 이름의 다음 조회만 붙잡는다.</summary>
    public LookupHold HoldNext(string name, SidLookupResult result) => Hold(name, result);

    /// <summary>다음 조회 한 번이 <paramref name="exception"/>을 던진다. 조회 대역이 약속을 어기는 경우를 만든다.</summary>
    public void ThrowNext(Exception exception)
    {
        lock (_gate)
        {
            _thrown = exception;
        }
    }

    private LookupHold Hold(string? name, SidLookupResult result)
    {
        var hold = new LookupHold();
        lock (_gate)
        {
            _held = (hold, result);
            _heldName = name;
        }

        return hold;
    }

    /// <summary>그 이름(대소문자 무시)을 조회한 때. 같은 초에 여러 번 물은 것은 하나로 본다.</summary>
    public IReadOnlyList<long> SecondsOf(string name)
    {
        lock (_gate)
        {
            return _queries.Where(query => Same(query.Lookup, name)).Select(query => query.Second).Distinct().ToList();
        }
    }

    public int CountOf(string name)
    {
        lock (_gate)
        {
            return _queries.Count(query => Same(query.Lookup, name));
        }
    }

    public SidLookupResult Resolve(RuleLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        (LookupHold Hold, SidLookupResult Result)? held;
        SidLookupResult result;
        lock (_gate)
        {
            _queries.Add(((long)(_clock.GetUtcNow() - _start).TotalSeconds, lookup));
            result = _results.GetValueOrDefault(lookup.Value) ?? Missing;
            if (_thrown is { } thrown)
            {
                _thrown = null;
                throw thrown;
            }

            held = null;
            if (_heldName is null || Same(lookup, _heldName))
            {
                held = _held;
                _held = null;
            }
        }

        if (held is not { } waiting)
        {
            return result;
        }

        waiting.Hold.Wait();
        return waiting.Result;
    }

    private static bool Same(RuleLookup lookup, string name) => string.Equals(lookup.Value, name, StringComparison.OrdinalIgnoreCase);
}

/// <summary>붙잡힌 조회 하나. 시험이 실패해도 멈추지 않도록 30초가 지나면 스스로 풀린다.</summary>
public sealed class LookupHold
{
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>붙잡힌 조회가 시작되면 끝나는 작업.</summary>
    public Task Entered => _entered.Task;

    public bool IsEntered => _entered.Task.IsCompleted;

    public void Release() => _released.TrySetResult();

    public void Wait()
    {
        _entered.TrySetResult();
        _released.Task.Wait(TimeSpan.FromSeconds(30));
    }
}
