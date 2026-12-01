using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>드라이브 용량 대역(PIPE-001 BR-41). 읽은 시각을 기록하고, 사용률을 시험이 바꾼다. Service.Tests도 링크해서 쓴다.</summary>
public sealed class FakeDrive : ILogDriveUsage
{
    private readonly object _gate = new();
    private readonly List<DateTimeOffset> _reads = [];
    private readonly TimeProvider _clock;

    public FakeDrive(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>시나리오 기본값: 전체 100GB, 남은 용량 50GB.</summary>
    public DiskSpace Space { get; set; } = new(100_000_000_000, 50_000_000_000);

    public Exception? Failure { get; set; }

    public IReadOnlyList<DateTimeOffset> ReadTimes
    {
        get
        {
            lock (_gate)
            {
                return [.. _reads];
            }
        }
    }

    /// <summary>사용률을 퍼센트로 정한다(전체 100GB).</summary>
    public void UsePercent(int percent) => Space = new DiskSpace(100_000_000_000, 100_000_000_000 - (percent * 1_000_000_000L));

    public DiskSpace Read()
    {
        lock (_gate)
        {
            _reads.Add(_clock.GetUtcNow());
        }

        return Failure is { } failure ? throw failure : Space;
    }
}

/// <summary>AD 조회 대역(PIPE-001 BR-74). 받은 요청을 기록하고, 요청마다 정한 답·예외·지연을 돌려준다.</summary>
public sealed class FakeDirectoryLookup : IDirectoryLookup
{
    private readonly object _gate = new();
    private readonly List<DirectoryQuery> _queries = [];

    /// <summary>기본 답: objectClass [top, organizationalUnit], 하위 3개.</summary>
    public Func<DirectoryQuery, DirectoryAnswer> Answer { get; set; } = _ => new DirectoryAnswer(true, ["top", "organizationalUnit"], 3);

    /// <summary>요청 번호(0부터)를 받아 던질 예외를 정한다. null이면 던지지 않는다.</summary>
    public Func<int, Exception?> Failure { get; set; } = _ => null;

    /// <summary>요청 번호를 받아 응답하지 않을지 정한다. 참이면 취소될 때까지 기다린다.</summary>
    public Func<int, bool> Hang { get; set; } = _ => false;

    /// <summary>붙잡은 요청이 취소되면 이 예외로 끝난다. null이면 취소 예외 그대로다.</summary>
    public Exception? CancelledFailure { get; set; }

    public IReadOnlyList<DirectoryQuery> Queries
    {
        get
        {
            lock (_gate)
            {
                return [.. _queries];
            }
        }
    }

    public async Task<DirectoryAnswer> LookAsync(DirectoryQuery query, CancellationToken cancellationToken)
    {
        int index;
        lock (_gate)
        {
            index = _queries.Count;
            _queries.Add(query);
        }

        if (Hang(index))
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException) when (CancelledFailure is { } replaced)
            {
                throw replaced;
            }
        }

        return Failure(index) is { } failure ? throw failure : Answer(query);
    }
}

/// <summary>Windows 이벤트 로그 대역(PIPE-001 BR-74). 원본 확인·등록·쓰기 요청을 기록한다.</summary>
public sealed class FakeWindowsEventLog : IWindowsEventLog
{
    private readonly object _gate = new();
    private readonly List<string> _calls = [];
    private readonly List<(string Source, EventLogEntry Entry)> _written = [];

    public bool SourcePresent { get; set; } = true;

    public Exception? CreateFailure { get; set; }

    /// <summary>원본 등록 한 번이 <see cref="Clock"/>으로 이만큼 걸린다. 실패도 이 시간 뒤에 던진다.</summary>
    public TimeSpan CreateDelay { get; set; }

    public TimeProvider Clock { get; set; } = TimeProvider.System;

    public Exception? WriteFailure { get; set; }

    /// <summary>켜져 있으면 쓰기가 <see cref="WriteReleased"/>까지 멈춘다.</summary>
    public bool HoldWrites { get; set; }

    public ManualResetEventSlim WriteReleased { get; } = new(false);

    /// <summary>원본 확인, 원본 등록, 쓰기 요청을 받은 차례("exists", "create", "write").</summary>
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

    /// <summary>쓰기 요청(실패한 것 포함).</summary>
    public IReadOnlyList<(string Source, EventLogEntry Entry)> Written
    {
        get
        {
            lock (_gate)
            {
                return [.. _written];
            }
        }
    }

    public bool SourceExists(string source)
    {
        Record("exists");
        return SourcePresent;
    }

    public void CreateSource(string source)
    {
        Record("create");
        if (CreateDelay > TimeSpan.Zero)
        {
            Task.Delay(CreateDelay, Clock).Wait();
        }

        if (CreateFailure is { } failure)
        {
            throw failure;
        }

        SourcePresent = true;
    }

    public void Write(string source, EventLogEntry entry)
    {
        if (HoldWrites)
        {
            Assert.True(WriteReleased.Wait(TimeSpan.FromSeconds(30)), "시험이 쓰기를 풀지 않았습니다");
        }

        lock (_gate)
        {
            _calls.Add("write");
            _written.Add((source, entry));
        }

        if (WriteFailure is { } failure)
        {
            throw failure;
        }
    }

    private void Record(string call)
    {
        lock (_gate)
        {
            _calls.Add(call);
        }
    }
}
