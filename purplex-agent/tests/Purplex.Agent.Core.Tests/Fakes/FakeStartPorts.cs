using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>호출 순서를 한 목록에 모으는 기록장. 여러 Fake 포트가 같은 기록장을 쓴다.</summary>
public sealed class CallOrder
{
    private readonly object _gate = new();
    private readonly List<string> _calls = [];

    public IReadOnlyList<string> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    public void Add(string call)
    {
        lock (_gate)
        {
            _calls.Add(call);
        }
    }

    public int CountOf(string call) => Calls.Count(item => item == call);
}

/// <summary>
/// 제거 신호 포트 대역. 계약: <c>string? IUnloadSignal.PrepareCleared()</c>(Core.Startup)는 만들거나 열어 끄고, 알려진 실패는 이유 글자로 돌려준다(null이 성공).
/// 예상 못 한 예외는 던지고, 그 예외는 준비 단계 실패로 삼키지 않고 시작 경로 바깥 경계까지 올라간다(BR-58).
/// </summary>
public sealed class FakeUnloadSignal : IUnloadSignal
{
    private readonly CallOrder _order;

    public FakeUnloadSignal(CallOrder order)
    {
        _order = order;
    }

    public string? FailureText { get; set; }

    public Exception? Crash { get; set; }

    /// <summary><c>bool IUnloadSignal.IsSignaled()</c>가 돌려줄 값.</summary>
    public bool Signaled { get; set; }

    public bool IsSignaled() => Signaled;

    public string? PrepareCleared()
    {
        _order.Add("제거 신호 끄기");
        return Crash is null ? FailureText : throw Crash;
    }
}

/// <summary>첫 문서를 받는 포트 대역(<see cref="IHookDocumentSink"/>). 쓴 횟수를 기록한다.</summary>
public sealed class FakeDocumentSink : IHookDocumentSink
{
    private readonly CallOrder _order;

    public FakeDocumentSink(CallOrder order)
    {
        _order = order;
    }

    public bool Fails { get; set; }

    public SharedRuleWriteResult Publish(HookDocument document, ApplyOrigin origin)
    {
        _order.Add("첫 문서 쓰기");
        return Fails ? new SharedRuleWriteResult(false, 0, "쓰기 실패 흉내") : new SharedRuleWriteResult(true, 1, null);
    }
}

/// <summary>
/// 파이프 서버 포트 대역. 계약: <c>IPipeStarter</c>(Core.Startup)는 <c>Task&lt;bool&gt; StartAsync(CancellationToken)</c>(파이프의 첫 만들기 결과, true면 성공)와
/// <c>Task StopAsync()</c>를 가진다.
/// <see cref="Gate"/>를 쓰면 시험이 결과를 늦게 줄 수 있다.
/// </summary>
public sealed class FakePipeStarter : IPipeStarter
{
    private readonly CallOrder _order;

    public FakePipeStarter(CallOrder order)
    {
        _order = order;
    }

    public bool FirstCreateSucceeds { get; set; } = true;

    public TaskCompletionSource<bool>? Gate { get; set; }

    public async Task<bool> StartAsync(CancellationToken cancellationToken)
    {
        _order.Add("파이프 서버 시작");
        return Gate is null ? FirstCreateSucceeds : await Gate.Task.WaitAsync(cancellationToken);
    }

    public Task StopAsync()
    {
        _order.Add("파이프 서버 멈춤");
        return Task.CompletedTask;
    }
}

/// <summary>
/// 주기 처리와 consumer 포트 대역. 계약: <c>IBackgroundWork</c>(Core.Startup)는 <c>void Start()</c>와 <c>Task StopAsync()</c>를 가진다.
/// 시작 때 한 번 부르고, 멈출 때 주기 처리와 consumer를 함께 멈춘다.
/// </summary>
public sealed class FakeBackgroundWork : IBackgroundWork
{
    private readonly CallOrder _order;

    public FakeBackgroundWork(CallOrder order)
    {
        _order = order;
    }

    public void Start() => _order.Add("주기 처리와 consumer 시작");

    public Task StopAsync()
    {
        _order.Add("주기 처리와 consumer 멈춤");
        return Task.CompletedTask;
    }
}

/// <summary>규칙 파일 감시 포트 대역. 계약: <c>IRuleWatcher.Start()</c>(Core.Startup). 시작하지 못하면 IOException이다. <see cref="Failure"/>를 정하면 그 이유로 실패한다.</summary>
public sealed class FakeRuleWatcher : IRuleWatcher
{
    private readonly CallOrder _order;

    public FakeRuleWatcher(CallOrder order)
    {
        _order = order;
    }

    public string? Failure { get; set; }

    public void Start()
    {
        _order.Add("파일 감시 시작");
        if (Failure is not null)
        {
            throw new IOException(Failure);
        }
    }
}
