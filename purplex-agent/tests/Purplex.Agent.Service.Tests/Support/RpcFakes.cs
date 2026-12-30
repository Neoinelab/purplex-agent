using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 규칙 파일 감시 대역. 시작하면 호출 순서에 이름을 적고, <see cref="Block"/>이 있으면 풀릴 때까지 기다리고, <see cref="Failure"/>가 있으면 그 글자로 IOException을 던진다.
/// <see cref="Notify"/>는 변경 알림을 규칙 변경 처리기에 넘긴다(그 보호가 조립되지 않았으면 아무 일도 없다).
/// </summary>
public sealed class FakeRuleWatch : IRuleWatcher
{
    private readonly CallOrder _order;
    private readonly string _callName;
    private readonly Func<RuleChangeProcessor?> _processor;
    private int _starts;

    public FakeRuleWatch(CallOrder order, string callName, Func<RuleChangeProcessor?> processor)
    {
        _order = order;
        _callName = callName;
        _processor = processor;
    }

    public int Starts => Volatile.Read(ref _starts);

    public string? Failure { get; set; }

    public ManualResetEventSlim? Block { get; set; }

    public void Notify() => _processor()?.NotifyChanged();

    public void Start()
    {
        _order.Add(_callName);
        Interlocked.Increment(ref _starts);
        Block?.Wait(TimeSpan.FromSeconds(30));
        if (Failure is not null)
        {
            throw new IOException(Failure);
        }
    }
}

/// <summary>RPC 공유 메모리 쓰기 대역. 쓴 문서와 일련번호(첫 성공이 1)를 기록하고, <see cref="FailNext"/>로 다음 한 번을 정한 글자로 실패시킨다.</summary>
public sealed class FakeRpcWriter : ISharedRuleWriter
{
    private readonly object _gate = new();
    private readonly CallOrder _order;
    private readonly List<(ulong Sequence, byte[] Bytes)> _documents = [];
    private string? _failNext;
    private int _calls;
    private ulong _sequence;

    public FakeRpcWriter(CallOrder order)
    {
        _order = order;
    }

    /// <summary>실패한 쓰기까지 포함한 호출 수.</summary>
    public int Calls => Volatile.Read(ref _calls);

    public IReadOnlyList<(ulong Sequence, byte[] Bytes)> Documents
    {
        get
        {
            lock (_gate)
            {
                return [.. _documents];
            }
        }
    }

    public void FailNext(string error)
    {
        lock (_gate)
        {
            _failNext = error;
        }
    }

    public SharedRuleWriteResult Write(ReadOnlySpan<byte> document)
    {
        _order.Add("RPC 문서 쓰기");
        lock (_gate)
        {
            _calls++;
            if (_failNext is { } error)
            {
                _failNext = null;
                return new SharedRuleWriteResult(false, 0, error);
            }

            _sequence++;
            _documents.Add((_sequence, document.ToArray()));
            return new SharedRuleWriteResult(true, _sequence, null);
        }
    }
}

/// <summary>RPC 파이프 서버 시작 대역. 연 횟수를 세고, <see cref="Throw"/>가 있으면 열 때 그 예외를 던진다.</summary>
public sealed class FakeRpcPipe : IRpcPipeStarter
{
    private readonly CallOrder _order;
    private int _starts;

    public FakeRpcPipe(CallOrder order)
    {
        _order = order;
    }

    public Exception? Throw { get; set; }

    public bool CanCreate { get; set; } = true;

    public int Starts => Volatile.Read(ref _starts);

    public Task OpenServersAsync(CancellationToken cancellationToken)
    {
        _order.Add("RPC 파이프 시작");
        Interlocked.Increment(ref _starts);
        return Throw is null ? Task.CompletedTask : Task.FromException(Throw);
    }

    public Task CloseServersAsync()
    {
        _order.Add("RPC 파이프 멈춤");
        return Task.CompletedTask;
    }
}

/// <summary>LDAP 파이프 서버 대역. 시작은 항상 첫 만들기 성공이다.</summary>
public sealed class FakeLdapPipe : IPipeStarter
{
    private readonly CallOrder _order;

    public FakeLdapPipe(CallOrder order)
    {
        _order = order;
    }

    public Task<bool> StartAsync(CancellationToken cancellationToken)
    {
        _order.Add("LDAP 파이프 시작");
        return Task.FromResult(true);
    }

    public Task StopAsync()
    {
        _order.Add("LDAP 파이프 멈춤");
        return Task.CompletedTask;
    }
}

/// <summary>주기 처리 대역. 어느 보호의 것인지 이름으로 구분한다("LDAP" 또는 "RPC").</summary>
public sealed class FakePeriodic : IBackgroundWork
{
    private readonly CallOrder _order;
    private readonly string _name;

    public FakePeriodic(CallOrder order, string name)
    {
        _order = order;
        _name = name;
    }

    public void Start() => _order.Add($"{_name} 주기 처리 시작");

    public Task StopAsync()
    {
        _order.Add($"{_name} 주기 처리 멈춤");
        return Task.CompletedTask;
    }
}

/// <summary>공용 consumer 대역. 계약대로 <c>StartOnce</c>를 몇 번 불러도 시작은 첫 번째만 기록한다.</summary>
public sealed class FakeConsumer : ISharedConsumer
{
    private readonly CallOrder _order;
    private int _called;
    private int _starts;

    public FakeConsumer(CallOrder order)
    {
        _order = order;
    }

    /// <summary>실제로 시작한 수. 계약대로 몇 번 불러도 첫 호출만 센다.</summary>
    public int Starts => Volatile.Read(ref _starts);

    public void StartOnce()
    {
        if (Interlocked.Increment(ref _called) == 1)
        {
            Interlocked.Increment(ref _starts);
            _order.Add("consumer 시작");
        }
    }

    public Task StopAsync()
    {
        _order.Add("consumer 멈춤");
        return Task.CompletedTask;
    }
}

/// <summary>시작 때 규칙 파일 읽기를 기록하는 껍데기. 안쪽 실제 저장소를 그대로 부르되 스크립트에 읽기 실패가 있으면 규칙 파일을 읽을 때 그 글자로 IOException을 던진다.</summary>
public sealed class RecordingRpcFiles : IStartupRuleFiles
{
    private readonly CallOrder _order;
    private readonly IStartupRuleFiles _inner;
    private readonly RpcFilesScript _script;

    public RecordingRpcFiles(CallOrder order, IStartupRuleFiles inner, RpcFilesScript script)
    {
        _order = order;
        _inner = inner;
        _script = script;
    }

    public RuleFileContent? ReadRulesFile()
    {
        _order.Add("RPC 규칙 파일 읽기");
        return _script.ReadFailure is null ? _inner.ReadRulesFile() : throw new IOException(_script.ReadFailure);
    }

    public RuleFileContent? ReadBackup() => _inner.ReadBackup();

    public RuleFileContent? ReadLastApplied() => _inner.ReadLastApplied();
}

/// <summary>시험이 정하는 규칙 파일 읽기 실패. 호스트를 시작하기 전에 정한다.</summary>
public sealed class RpcFilesScript
{
    public string? ReadFailure { get; set; }
}

/// <summary>함수 위치 대역. 부른 것을 기록하고, 풀릴 때까지 멈추거나 정한 예외를 던진 뒤 규칙 Fake의 위치를 돌려준다.</summary>
public sealed class RigOffsets : IHookOffsetsSource
{
    private readonly CallOrder _order;
    private readonly ScriptedRules _rules;

    public RigOffsets(CallOrder order, ScriptedRules rules)
    {
        _order = order;
        _rules = rules;
    }

    public ManualResetEventSlim? Block { get; set; }

    public Exception? Failure { get; set; }

    public HookOffsets? Find()
    {
        _order.Add("함수 위치 계산");
        Block?.Wait(TimeSpan.FromSeconds(30));
        return Failure is null ? _rules.Find() : throw Failure;
    }
}
