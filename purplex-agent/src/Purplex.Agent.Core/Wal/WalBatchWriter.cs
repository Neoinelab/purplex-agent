using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Wal;

/// <summary>
/// 묶음 하나를 세그먼트에 쓴다(PIPE-001 BR-12~BR-15·BR-18·BR-41~BR-43). 시도는 디스크 사용률 확인, 덧붙이기, 내려 쓰기이고 100ms 간격으로 3번까지 한다.
/// 3번 모두 실패하면 부른 쪽이 묶음을 붙잡아 두었다가 다시 부른다.
/// 쓰기 작업 하나만 부른다. CloseActive는 쓰는 중이 아닐 때만 다른 쪽이 부른다.
/// </summary>
internal sealed class WalBatchWriter : IDisposable
{
    private const int Attempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);

    private readonly WalOptions _options;
    private readonly WalPorts _ports;
    private readonly WalFolderLabel _label;
    private readonly LossNotice _lossNotice;
    private readonly object _serialGate = new();
    private IWalFileWriter? _active;
    private long? _activeNumber;
    private bool _headerPending;
    private bool _diskBlocked;
    private bool _writeBlocked;
    private bool _driveUnreadable;
    private double _lastUsage;
    private long _nextSerial = 1;
    private long _firstOwnSegment;

    public WalBatchWriter(WalOptions options, WalPorts ports)
    {
        _options = options;
        _ports = ports;
        _label = new WalFolderLabel(options.Channel, ports.Folder.Path);
        _lossNotice = new LossNotice(ports.Clock, (count, cause) => ports.Log.Warning(WalLogText.Lost(options.Channel, count, cause)));
    }

    /// <summary>이번 실행이 처음 만든 세그먼트 번호. 0이면 아직 없다. 시작 확인이 이번 실행의 세그먼트를 이전 것으로 읽지 않게 한다.</summary>
    public long FirstOwnSegment => Interlocked.Read(ref _firstOwnSegment);

    /// <summary>다음 실행은 남은 세그먼트의 가장 큰 일련번호에 1을 더해 이어 간다(4.3절).</summary>
    public void RaiseSerial(long floor)
    {
        lock (_serialGate)
        {
            _nextSerial = Math.Max(_nextSerial, floor);
        }
    }

    public async Task<WalBatchResult> WriteAsync(IReadOnlyList<NormalizedEvent> batch, CancellationToken cancellationToken)
    {
        long firstSerial;
        lock (_serialGate)
        {
            firstSerial = _nextSerial;
        }

        var (bytes, written, tooLarge) = Encode(batch, firstSerial);
        if (written == 0)
        {
            NoteTooLarge(tooLarge);
            return Result(0, tooLarge, 0);
        }

        var (cause, kind) = (string.Empty, string.Empty);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(RetryDelay, _ports.Clock, cancellationToken).ConfigureAwait(false);
            }

            var failure = TryOnce(bytes);
            if (failure is null)
            {
                NoteTooLarge(tooLarge);
                Succeeded(firstSerial + written);
                return Result(written, tooLarge, attempt);
            }

            cause = failure.Value.Disk ? cause : failure.Value.Cause;
            kind = failure.Value.Kind;
        }

        NoteBlocked(cause);
        if (!_headerPending)
        {
            // 핸들이 망가졌으면 같은 파일에는 계속 실패한다. 다음에는 새 세그먼트에 쓴다.
            CloseActive();
        }

        return Result(0, 0, Attempts) with { FailureKind = kind, Held = true };
    }

    /// <summary>덧붙이는 중인 세그먼트를 닫는다. 다음 쓰기는 새 세그먼트에 한다.</summary>
    public void CloseActive()
    {
        _active?.Dispose();
        if (_headerPending && _activeNumber is { } number)
        {
            DeleteUnused(WalSegmentHeader.FileName(number));
        }

        _active = null;
        _activeNumber = null;
        _headerPending = false;
    }

    public void Dispose()
    {
        CloseActive();
        _lossNotice.Dispose();
    }

    private WalBatchResult Result(int written, int lost, int errors) => new()
    {
        Written = written,
        Lost = lost,
        Errors = errors,
        ActiveSegment = _activeNumber,
        Length = _active?.Length ?? 0,
    };

    // 붙잡은 묶음은 다시 쓸 때 또 나누므로, 묶음을 끝낼 때만 세어 같은 이벤트를 두 번 세지 않는다.
    private void NoteTooLarge(int count)
    {
        if (count > 0)
        {
            _lossNotice.Add(count, WalLogText.TooLargeCause);
        }
    }

    // 실패가 이어지는 동안 1초마다 부르므로, 원인마다 시작할 때 한 번만 남긴다. 디스크 상한이 아닌 원인이 없으면 cause는 빈 글자다.
    private void NoteBlocked(string cause)
    {
        if (cause.Length == 0 && !_diskBlocked)
        {
            _diskBlocked = true;
            _ports.Log.Critical(WalLogText.DiskFull(_label, _lastUsage, _options.MaxDiskUsagePercent));
        }
        else if (cause.Length > 0 && !_writeBlocked)
        {
            _writeBlocked = true;
            _ports.Log.Warning(WalLogText.WriteHeld(_label, cause));
        }
    }

    // 한 묶음도 쓰지 못한 파일이다. 남겨 두면 실패가 이어지는 동안 쓸모없는 파일이 계속 쌓인다.
    private void DeleteUnused(string name)
    {
        try
        {
            _ports.Folder.Delete(name);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 남은 파일은 다음 시작 확인이 다룬다.
        }
    }

    private (byte[] Bytes, int Written, int TooLarge) Encode(IReadOnlyList<NormalizedEvent> batch, long firstSerial)
    {
        using var buffer = new MemoryStream();
        var (written, tooLarge) = (0, 0);
        foreach (var item in batch)
        {
            var records = WalRecords.Split(WalDocument.Write(item), firstSerial + written, _options.MaxRecordBytes);
            if (records is null)
            {
                tooLarge++;
                continue;
            }

            foreach (var record in records)
            {
                buffer.Write(record);
            }

            written++;
        }

        return (buffer.ToArray(), written, tooLarge);
    }

    private void Succeeded(long nextSerial)
    {
        lock (_serialGate)
        {
            _nextSerial = Math.Max(_nextSerial, nextSerial);
        }

        if (_diskBlocked || _writeBlocked)
        {
            (_diskBlocked, _writeBlocked) = (false, false);
            _ports.Log.Information(WalLogText.Resumed(_label));
        }
    }

    private (string Cause, bool Disk, string Kind)? TryOnce(byte[] bytes)
    {
        if (!DiskAllows(bytes.Length))
        {
            return (WalLogText.DiskLimitCause, true, WalLogText.DiskLimitCause);
        }

        var before = -1L;
        try
        {
            var file = EnsureSegment(bytes.Length);
            before = file.Length;
            if (_headerPending)
            {
                file.Append(WalSegmentHeader.Build(_activeNumber!.Value));
            }

            file.Append(bytes);
            file.Flush();
            _headerPending = false;
            return null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            RollBack(before);
            return (WalLogText.CauseOf(exception), false, exception.GetType().Name);
        }
    }

    // 드라이브 용량을 읽지 못하면 확인을 건너뛴다. 실제로 디스크가 차면 쓰기 실패로 잡힌다(BR-43).
    private bool DiskAllows(long batchBytes)
    {
        try
        {
            var space = _ports.Drive.Read();
            _driveUnreadable = false;
            _lastUsage = WalDiskGuard.UsagePercent(space, batchBytes);
            return WalDiskGuard.Allows(space, batchBytes, _options.MaxDiskUsagePercent);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            if (!_driveUnreadable)
            {
                _driveUnreadable = true;
                _ports.Log.Warning(WalLogText.DriveUnreadable(_label, exception));
            }

            return true;
        }
    }

    private IWalFileWriter EnsureSegment(long batchBytes)
    {
        var limit = (long)_options.SegmentSizeMB * 1024 * 1024;
        if (_active is not null && !_headerPending && _active.Length > WalSegmentHeader.Size && _active.Length + batchBytes > limit)
        {
            CloseActive();
        }

        if (_active is not null)
        {
            return _active;
        }

        var files = _ports.Folder.ListFiles();
        if (files is null)
        {
            _ports.Folder.Create();
            _ports.Log.Information(WalLogText.FolderCreated(_label));
            files = [];
        }

        // 이전 실행의 세그먼트는 끝이 잘려 있을 수 있어 덧붙이지 않고 늘 새 번호로 시작한다(BR-15).
        var number = files.Select(WalSegmentHeader.NumberOf).Max() ?? 0;
        Interlocked.CompareExchange(ref _firstOwnSegment, number + 1, 0);
        _active = _ports.Folder.CreateNew(WalSegmentHeader.FileName(number + 1));
        _activeNumber = number + 1;
        _headerPending = true;
        return _active;
    }

    // 되돌리지 못하면 그 세그먼트를 닫고 다음 시도는 새 세그먼트에 쓴다(BR-13).
    private void RollBack(long before)
    {
        if (_active is null || before < 0)
        {
            return;
        }

        try
        {
            _active.SetLength(before);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            CloseActive();
        }
    }
}
