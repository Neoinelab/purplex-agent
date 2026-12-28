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
