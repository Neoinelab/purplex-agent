using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 프로세스 정보 포트 대역(RPC-002 BR-1). 계약(Core.Probing): <c>IProcessInfoPort</c>는
/// <c>ProcessListing ListProcesses(CancellationToken)</c>와 <c>ProcessDetail ReadDetail(int processId, CancellationToken)</c>를 가진다.
/// <c>ProcessListing(IReadOnlyList&lt;ProcessEntry&gt;? Entries, int ErrorCode)</c>는 ErrorCode 0이 성공이고, <c>ProcessEntry(int ProcessId, string ImageName)</c>이다.
/// 프로세스 목록을 읽은 횟수, 시작 시각, 동시에 진행된 최대 수를 센다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class FakeProcessInfoPort : IProcessInfoPort
{
    private static readonly TimeSpan CancelWaitLimit = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private readonly List<ProcessEntry> _entries = [];
    private readonly Dictionary<int, ProcessDetail> _details = [];
    private readonly List<ProcessEntry> _system = [];
    private readonly List<DateTimeOffset> _startTimes = [];
    private readonly TimeProvider _clock;
    private Exception? _faultOnce;
    private int _started;
    private int _completed;
    private int _judgeStarted;
    private int _judgeCompleted;
    private int _inFlight;
    private int _maxInFlight;
    private int _detailReads;
    private int? _blockFrom;

    public FakeProcessInfoPort(TimeProvider clock) => _clock = clock;

    /// <summary>프로세스 목록 읽기를 시작한 횟수.</summary>
    public int StartedLists => Volatile.Read(ref _started);

    /// <summary>프로세스 목록 읽기가 끝난 횟수(오류·예외·취소로 끝난 것도 센다).</summary>
    public int CompletedLists => Volatile.Read(ref _completed);

    /// <summary>판정(HealthServiceChecks)의 LSASS 검사가 목록 읽기를 시작한 횟수(HEALTH-001 BR-8).</summary>
    public int JudgementStartedLists => Volatile.Read(ref _judgeStarted);

    /// <summary>주입·조사 경로만의 시작 횟수. 판정의 LSASS 검사 호출은 뺀다(RPC-002가 확인하는 호출 수).</summary>
    public int InjectionStartedLists => StartedLists - JudgementStartedLists;

    /// <summary>주입·조사 경로만의 완료 횟수. 판정의 LSASS 검사 호출은 뺀다.</summary>
    public int InjectionCompletedLists => CompletedLists - Volatile.Read(ref _judgeCompleted);

    /// <summary>프로세스 하나의 정보를 읽은 횟수.</summary>
    public int DetailReads => Volatile.Read(ref _detailReads);

    /// <summary>동시에 진행된 프로세스 목록 읽기의 최대 수.</summary>
    public int MaxConcurrentLists => Volatile.Read(ref _maxInFlight);

    /// <summary>0이 아니면 프로세스 목록 읽기가 이 오류 코드로 실패한다.</summary>
    public int ListErrorCode { get; set; }

    /// <summary>목록을 읽는 동안 실행할 일. 시험이 조사에 걸리는 시간을 흉내 낼 때 쓴다.</summary>
    public Action? DuringList { get; set; }

    public IReadOnlyList<DateTimeOffset> ListStartTimes
    {
        get
        {
            lock (_gate)
            {
                return [.. _startTimes];
            }
        }
    }

    public void Add(int processId, string imageName, ProcessDetail detail)
    {
        lock (_gate)
        {
            _entries.Add(new ProcessEntry(processId, imageName));
            _details[processId] = detail;
        }
    }

    /// <summary>목록에는 있지만 정보를 읽을 때는 "프로세스가 없음"으로 나오는 프로세스.</summary>
    public void AddGone(int processId, string imageName) => Add(processId, imageName, ProcessDetail.Gone);

    /// <summary>목록에는 늘 나오지만 <see cref="Clear"/>로 지워지지 않고 정보 읽기 횟수(<see cref="DetailReads"/>)에 세지 않는 시스템 프로세스(예: lsass.exe, HEALTH-001 BR-8).</summary>
    public void AddSystem(int processId, string imageName, ProcessDetail detail)
    {
        lock (_gate)
        {
            _system.Add(new ProcessEntry(processId, imageName));
            _details[processId] = detail;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            foreach (var pid in _details.Keys.Where(pid => _system.All(entry => entry.ProcessId != pid)).ToList())
            {
                _details.Remove(pid);
            }
        }
    }

    /// <summary>다음 목록 읽기 한 번이 이 예외를 던진다.</summary>
    public void FailNextListWith(Exception fault)
    {
        lock (_gate)
        {
            _faultOnce = fault;
        }
    }

    /// <summary>번호(1부터)가 이 값 이상인 목록 읽기는 취소될 때까지 기다린다.</summary>
    public void BlockUntilCancelledFrom(int listNumber) => _blockFrom = listNumber;

    public ProcessListing ListProcesses(CancellationToken cancellationToken)
    {
        var judgement = CalledByJudgement();
        if (judgement)
        {
            Interlocked.Increment(ref _judgeStarted);
        }

        var number = Interlocked.Increment(ref _started);
        EnterList();
        try
        {
            if (!judgement)
            {
                DuringList?.Invoke();
            }

            WaitIfBlocked(number, cancellationToken);
            return ReadListing();
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
            if (judgement)
            {
                Interlocked.Increment(ref _judgeCompleted);
            }

            Interlocked.Increment(ref _completed);
        }
    }

    // 판정의 LSASS 검사와 주입 조사를 호출한 쪽의 타입 이름으로 구분한다. 둘이 같은 포트를 쓰기 때문이다.
    // 비동기 메서드가 되면 컴파일러가 만든 중첩 타입이 프레임에 나오므로 바깥 타입까지 거슬러 올라가 본다.
    private static bool CalledByJudgement() =>
        new System.Diagnostics.StackTrace().GetFrames().Any(frame => IsInsideJudgement(frame.GetMethod()?.DeclaringType));

    private static bool IsInsideJudgement(Type? type)
    {
        for (; type is not null; type = type.DeclaringType)
        {
            if (type.Name == "HealthServiceChecks")
            {
                return true;
            }
        }

        return false;
    }

    public ProcessDetail ReadDetail(int processId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_system.All(entry => entry.ProcessId != processId))
            {
                Interlocked.Increment(ref _detailReads);
            }

            return _details.GetValueOrDefault(processId, ProcessDetail.Gone);
        }
    }

    private void EnterList()
    {
        lock (_gate)
        {
            _startTimes.Add(_clock.GetUtcNow());
        }

        var running = Interlocked.Increment(ref _inFlight);
        lock (_gate)
        {
            _maxInFlight = Math.Max(_maxInFlight, running);
        }
    }

    private void WaitIfBlocked(int number, CancellationToken cancellationToken)
    {
        if (_blockFrom is { } from && number >= from)
        {
            cancellationToken.WaitHandle.WaitOne(CancelWaitLimit);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private ProcessListing ReadListing()
    {
        lock (_gate)
        {
            if (_faultOnce is { } fault)
            {
                _faultOnce = null;
                throw fault;
            }

            return ListErrorCode != 0 ? new ProcessListing(null, ListErrorCode) : new ProcessListing([.. _system, .. _entries], 0);
        }
    }
}
