using System.Security.Principal;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Infrastructure.Markers;
using Purplex.Agent.Infrastructure.Wal;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>WAL 시험 도구가 정하는 환경. 폴더는 임시 폴더 아래 경로다.</summary>
public sealed record WalRigSetup
{
    public required string Folder { get; init; }

    public EventOrigin Channel { get; init; } = EventOrigin.Ldap;

    /// <summary>기본 WalOptions를 시험이 바꾼다.</summary>
    public Func<WalOptions, WalOptions> Tune { get; init; } = options => options;

    /// <summary>여러 WAL이 같은 시계를 쓰게 할 때 넘긴다.</summary>
    public ManualTimeProvider? Clock { get; init; }

    public ListAgentLog? Log { get; init; }
}

/// <summary>
/// 실제 EventWal과 실제 WAL 폴더 구현(임시 폴더)에 가짜 시계·드라이브·로그를 붙인 시험 도구(PIPE-001 BR-74).
/// 파일 실패·지연은 <see cref="Files"/>(ScriptedWalFolder)로 정한다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class WalRig : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task? _writer;

    public WalRig(WalRigSetup setup)
    {
        Folder = setup.Folder;
        Clock = setup.Clock ?? new ManualTimeProvider();
        Log = setup.Log ?? new ListAgentLog();
        Drive = new FakeDrive(Clock);
        Files = new ScriptedWalFolder(new WalFolderFiles(setup.Folder, Access), Clock);
        Options = setup.Tune(new WalOptions { Channel = setup.Channel });
        Wal = new EventWal(Options, new WalPorts(Files, Drive, Clock, Log));
    }

    /// <summary>새 폴더 권한: 운영 계정(SYSTEM·Administrators)에 시험을 돌리는 계정을 더한다. 관리자 권한 없이도 시험이 폴더에 쓰게 한다.</summary>
    public static MarkerAccess Access { get; } = MarkerAccess.Production.With(WindowsIdentity.GetCurrent().User!);

    public string Folder { get; }

    public ManualTimeProvider Clock { get; }

    public ListAgentLog Log { get; }

    public FakeDrive Drive { get; }

    public ScriptedWalFolder Files { get; }

    public WalOptions Options { get; }

    public EventWal Wal { get; }

    public static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    /// <summary>쓰기 작업을 배경에서 돌린다.</summary>
    public void StartWriter() => _writer ??= Task.Run(() => Wal.RunWriterAsync(_stop.Token));

    /// <summary>이벤트를 넣고 묶음 시간을 옮겨 가며 모두 쓰일 때까지 기다린다.</summary>
    public void Write(params NormalizedEvent[] items)
    {
        StartWriter();
        var before = Wal.PendingCount;
        foreach (var item in items)
        {
            Assert.True(Wal.TryEnqueue(item), "쓰기 대기열에 넣지 못했습니다");
        }

        PumpUntil(() => Wal.PendingCount >= before + items.Length);
    }

    /// <summary>조건이 참이 될 때까지 쓰기 작업의 타이머가 걸리기를 기다렸다가 묶음 시간만큼 시계를 옮긴다.</summary>
    public void PumpUntil(Func<bool> condition)
    {
        for (var round = 0; round < 500 && !condition(); round++)
        {
            SpinWait.SpinUntil(() => condition() || Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(Options.CommitIntervalMs)), TimeSpan.FromMilliseconds(200));
            if (!condition())
            {
                Clock.Advance(TimeSpan.FromMilliseconds(Options.CommitIntervalMs));
            }
        }

        Assert.True(WaitUntil(condition), "WAL 쓰기가 끝나지 않았습니다");
    }

    /// <summary>쓰기가 실패해 100ms·1초를 여러 번 쉬는 동안 시계를 옮긴다. PumpUntil은 20ms씩 옮겨 이런 시험에는 너무 느리다.</summary>
    public void PumpRetries(Func<bool> condition)
    {
        for (var round = 0; round < 500 && !condition(); round++)
        {
            Clock.Advance(TimeSpan.FromMilliseconds(100));
            Thread.Sleep(2);
        }

        Assert.True(WaitUntil(condition), "쓰기를 다시 시도하지 않았습니다");
    }

    /// <summary>다음 WAL 이벤트를 보낸 것으로 처리한다.</summary>
    public NormalizedEvent SendNext()
    {
        Assert.True(Wal.TryPeek(out var item), "보낼 WAL 이벤트가 없습니다");
        Wal.Complete(item, SendResult.Sent);
        return item.Event;
    }

    /// <summary>읽을 수 있는 이벤트를 모두 보낸 것으로 처리하고 그 이름(Dn·Endpoint)을 돌려준다.</summary>
    public IReadOnlyList<string> SendAll()
    {
        var names = new List<string>();
        while (Wal.TryPeek(out var item))
        {
            names.Add(WalSamples.NameOf(item.Event));
            Wal.Complete(item, SendResult.Sent);
        }

        return names;
    }

    public IReadOnlyList<string> FileNames() =>
        Directory.Exists(Folder) ? [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)!).Order(StringComparer.Ordinal)] : [];

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_writer is not null)
        {
            await Task.WhenAny(_writer, Task.Delay(TimeSpan.FromSeconds(10)));
        }

        await Wal.DisposeAsync();
        _stop.Dispose();
    }
}
