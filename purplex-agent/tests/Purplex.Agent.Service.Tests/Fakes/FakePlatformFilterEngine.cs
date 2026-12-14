using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Service.Tests.Fakes;

/// <summary>한 트랜잭션의 기록. 순번(Began·Ended)은 엔진 전체에서 하나씩 늘어 겹침과 순서를 가린다.</summary>
public sealed class FakeTransaction
{
    public long Began { get; init; }

    public long Ended { get; set; }

    public bool Committed { get; set; }

    public List<Guid> RemovedKeys { get; } = [];

    public List<Guid> AddedKeys { get; } = [];
}

/// <summary>
/// 메모리로 흉내 낸 Windows 필터 엔진(<see cref="IPlatformFilterEngine"/>). 공급자·하위 계층·필터를 기억하고, 실패하면 트랜잭션을 취소해 상태를 그대로 둔다.
/// 지정한 단계에서 지정한 오류로 한 번 실패시킬 수 있고, 커밋을 테스트가 풀어 줄 때까지 붙잡을 수 있다.
/// </summary>
public sealed class FakePlatformFilterEngine : IPlatformFilterEngine
{
    private readonly object _gate = new();
    private readonly List<(Guid Key, PlannedFilter Filter)> _own = [];
    private readonly List<(Guid Key, PlannedFilter Filter)> _foreign = [];
    private readonly Dictionary<PlatformFilterStep, int> _stepCalls = [];
    private (PlatformFilterStep Step, uint Code, int Occurrence)? _failure;
    private TaskCompletionSource? _commitRelease;
    private int _commitArmed;
    private long _sequence;
    private bool _transactionOpen;

    public bool OpnumSupported { get; set; } = true;

    /// <summary>"받지 않음"일 때 Windows가 돌려준 오류 코드(FWP_E_CONDITION_NOT_FOUND).</summary>
    public uint OpnumRejectionCode { get; set; } = 0x80320002;

    public int SessionsOpened { get; private set; }

    public int ProbeCalls { get; private set; }

    public bool ProviderExists { get; private set; }

    public bool SublayerExists { get; private set; }

    public bool OverlapDetected { get; private set; }

    public List<FakeTransaction> Transactions { get; } = [];

    public IReadOnlyList<FakeTransaction> CommittedTransactions
    {
        get { lock (_gate) { return Transactions.Where(transaction => transaction.Committed).ToList(); } }
    }

    /// <summary>우리 필터를 판정 필터(가중치 큰 순), 기록 필터(가중치 큰 순) 순서로 <see cref="PlannedFilter.Line"/> 글자로 적는다.</summary>
    public IReadOnlyList<string> OwnLines
    {
        get
        {
            lock (_gate)
            {
                return [.. Ordered(PlatformSublayer.Own).Select(item => item.Filter.Line), .. Ordered(PlatformSublayer.RpcAudit).Select(item => item.Filter.Line)];
            }
        }
    }

    public IReadOnlyList<Guid> OwnKeys
    {
        get { lock (_gate) { return _own.Select(item => item.Key).ToList(); } }
    }

    /// <summary>다른 공급자 필터의 (키, 줄) 목록. 우리가 건드리지 않았는지 비교하는 데 쓴다.</summary>
    public IReadOnlyList<(Guid Key, string Line)> ForeignFilters
    {
        get { lock (_gate) { return _foreign.Select(item => (item.Key, item.Filter.Line)).ToList(); } }
    }

    /// <summary>이전에 적용한 상태를 흉내 내어 넣는다. 트랜잭션 기록에는 남기지 않는다.</summary>
    public FakePlatformFilterEngine WithOwn(PlatformFilterPlan plan)
    {
        lock (_gate)
        {
            ProviderExists = true;
            SublayerExists = true;
            _own.AddRange(plan.Decisions.Concat(plan.Audits).Select(filter => (Guid.NewGuid(), filter)));
        }

        return this;
    }

    public FakePlatformFilterEngine WithProviderAndSublayer()
    {
        ProviderExists = true;
        SublayerExists = true;
        return this;
    }

    /// <summary>다른 공급자가 만든 필터 하나(다른 제품의 필터)를 넣는다.</summary>
    public FakePlatformFilterEngine WithForeignFilter(string name = "다른 제품의 필터")
    {
        lock (_gate)
        {
            var filter = PlatformFilterPlanner.Create(
                System.Text.Encoding.UTF8.GetBytes("{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"metadata\":{},\"rules\":[{\"name\":\"" + name
                    + "\",\"action\":\"block\",\"audit\":false,\"target\":\"platform\",\"match\":{\"uuid\":\"367abb81-9844-35f1-ad32-98f038001003\"}}]}"),
                windowsAcceptsOpnum: true).Decisions[0];
            _foreign.Add((Guid.NewGuid(), filter));
        }

        return this;
    }

    /// <summary>지금부터 세어 <paramref name="occurrence"/>번째로 그 단계가 불릴 때 한 번 실패한다. 실패한 연산은 상태를 바꾸지 않는다.</summary>
    public void FailAt(PlatformFilterStep step, uint code, int occurrence = 1)
    {
        lock (_gate)
        {
            _stepCalls.Clear();
            _failure = (step, code, occurrence);
        }
    }

    public void ClearFailure()
    {
        lock (_gate)
        {
            _failure = null;
        }
    }

    /// <summary>다음 커밋을 <see cref="ReleaseCommit"/>이 불릴 때까지 붙잡는다.</summary>
    public void HoldNextCommit()
    {
        _commitRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref _commitArmed, 1);
    }

    public bool WaitUntilCommitHeld(TimeSpan limit) => SpinWait.SpinUntil(() => Volatile.Read(ref _commitWaiting) == 1, limit);

    public void ReleaseCommit() => _commitRelease?.TrySetResult();

    private int _commitWaiting;

    public EngineResult<OpnumProbeResult> ProbeOpnumSupport()
    {
        lock (_gate)
        {
            ProbeCalls++;
            SessionOpened();
            var failure = Fails(PlatformFilterStep.OpenEngine) ?? Fails(PlatformFilterStep.OpnumProbe);
            return failure is { } found
                ? EngineResult<OpnumProbeResult>.Fail(found)
                : EngineResult<OpnumProbeResult>.Ok(new OpnumProbeResult(OpnumSupported, OpnumSupported ? 0u : OpnumRejectionCode));
        }
    }

    public EngineResult<EngineCounts> Apply(PlatformFilterPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Transact(
            transaction =>
            {
                if (!ProviderExists && Fails(PlatformFilterStep.CreateProvider) is { } providerFailure)
                { return providerFailure; }
                if (!SublayerExists && Fails(PlatformFilterStep.CreateSublayer) is { } sublayerFailure)
                { return sublayerFailure; }
                var removed = RemoveOwn(transaction);
                if (Fails(PlatformFilterStep.DeleteOldFilters) is { } deleteFailure)
                { return deleteFailure; }
                foreach (var filter in plan.Decisions.Concat(plan.Audits))
                {
                    if (Fails(PlatformFilterStep.AddFilter) is { } addFailure)
                    { return addFailure; }
                    var key = Guid.NewGuid();
                    transaction.AddedKeys.Add(key);
                    _own.Add((key, filter));
                }

                ProviderExists = true;
                SublayerExists = true;
                return removed;
            });
    }

    public EngineResult<EngineCounts> RemoveOwnFilters() => Transact(
        transaction => Fails(PlatformFilterStep.DeleteOldFilters) is { } failure ? failure : RemoveOwn(transaction));

    public EngineResult<EngineRemoval> RemoveAll()
    {
        var result = Transact(
            transaction =>
            {
                var counts = RemoveOwn(transaction);
                if (Fails(PlatformFilterStep.DeleteOldFilters) is { } filterFailure)
                { return filterFailure; }
                if (SublayerExists && Fails(PlatformFilterStep.DeleteSublayer) is { } sublayerFailure)
                { return sublayerFailure; }
                if (ProviderExists && Fails(PlatformFilterStep.DeleteProvider) is { } providerFailure)
                { return providerFailure; }
                _removal = new EngineRemoval(counts, SublayerExists, ProviderExists);
                SublayerExists = false;
                ProviderExists = false;
                return counts;
            });
        return result.Failure is { } failure ? EngineResult<EngineRemoval>.Fail(failure) : EngineResult<EngineRemoval>.Ok(_removal!);
    }

    private EngineRemoval? _removal;

    public EngineResult<EngineSnapshot> ReadOwn()
    {
        lock (_gate)
        {
            SessionOpened();
            if (Fails(PlatformFilterStep.OpenEngine) is { } openFailure)
            { return EngineResult<EngineSnapshot>.Fail(openFailure); }
            if (Fails(PlatformFilterStep.ReadFilters) is { } readFailure)
            { return EngineResult<EngineSnapshot>.Fail(readFailure); }
            var snapshot = new EngineSnapshot(
                ProviderExists,
                SublayerExists,
                [.. Ordered(PlatformSublayer.Own).Select(item => ToEngineFilter(item.Key, item.Filter))],
                [.. Ordered(PlatformSublayer.RpcAudit).Select(item => ToEngineFilter(item.Key, item.Filter))]);
            return EngineResult<EngineSnapshot>.Ok(snapshot);
        }
    }

    private static EngineFilter ToEngineFilter(Guid key, PlannedFilter filter) =>
        new(key, filter.Action, filter.Weight, filter.Conditions, filter.DisplayName, filter.Description, filter.RawContext);

    private IEnumerable<(Guid Key, PlannedFilter Filter)> Ordered(PlatformSublayer sublayer) =>
        _own.Where(item => item.Filter.Sublayer == sublayer).OrderByDescending(item => item.Filter.Weight);

    private int SessionOpened() => ++SessionsOpened;

    private EngineCounts RemoveOwn(FakeTransaction transaction)
    {
        var counts = new EngineCounts(
            _own.Count(item => item.Filter.Sublayer == PlatformSublayer.Own),
            _own.Count(item => item.Filter.Sublayer == PlatformSublayer.RpcAudit));
        transaction.RemovedKeys.AddRange(_own.Select(item => item.Key));
        _own.Clear();
        return counts;
    }

    /// <summary>실패하면 연산 전 상태로 되돌리고(트랜잭션 취소) 실패를 돌려준다. 단계 본문은 <see cref="EngineFailure"/>나 결과 값을 돌려준다.</summary>
    private EngineResult<EngineCounts> Transact(Func<FakeTransaction, object> body)
    {
        FakeTransaction transaction;
        List<(Guid, PlannedFilter)> ownBefore;
        (bool Provider, bool Sublayer) before;
        lock (_gate)
        {
            SessionOpened();
            if (Fails(PlatformFilterStep.OpenEngine) is { } openFailure)
            { return EngineResult<EngineCounts>.Fail(openFailure); }
            if (Fails(PlatformFilterStep.BeginTransaction) is { } beginFailure)
            { return EngineResult<EngineCounts>.Fail(beginFailure); }
            OverlapDetected |= _transactionOpen;
            _transactionOpen = true;
            transaction = new FakeTransaction { Began = ++_sequence };
            Transactions.Add(transaction);
            ownBefore = [.. _own];
            before = (ProviderExists, SublayerExists);
        }

        object outcome;
        lock (_gate)
        {
            outcome = body(transaction);
        }

        EngineFailure? failure = outcome is EngineFailure bodyFailure ? bodyFailure : null;
        failure ??= HoldAndCommit();
        lock (_gate)
        {
            _transactionOpen = false;
            transaction.Ended = ++_sequence;
            if (failure is null)
            {
                transaction.Committed = true;
                return EngineResult<EngineCounts>.Ok((EngineCounts)outcome);
            }

            _own.Clear();
            _own.AddRange(ownBefore);
            (ProviderExists, SublayerExists) = before;
            return EngineResult<EngineCounts>.Fail(failure.Value);
        }
    }

    private EngineFailure? HoldAndCommit()
    {
        if (Interlocked.Exchange(ref _commitArmed, 0) == 1)
        {
            Volatile.Write(ref _commitWaiting, 1);
            _commitRelease!.Task.Wait(TimeSpan.FromSeconds(30));
            Volatile.Write(ref _commitWaiting, 0);
        }

        lock (_gate)
        {
            return Fails(PlatformFilterStep.Commit);
        }
    }

    private EngineFailure? Fails(PlatformFilterStep step)
    {
        _stepCalls[step] = _stepCalls.GetValueOrDefault(step) + 1;
        if (_failure is { } planned && planned.Step == step && _stepCalls[step] == planned.Occurrence)
        {
            _failure = null;
            return new EngineFailure(step, planned.Code);
        }

        return null;
    }
}
