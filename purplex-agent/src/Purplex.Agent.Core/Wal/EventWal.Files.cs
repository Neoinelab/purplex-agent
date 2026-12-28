using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>시작 확인, 진행 위치 저장, 다 보낸 파일 지우기, 닫기(BR-29~BR-33).</summary>
public sealed partial class EventWal
{
    private WalStartupCheck _check;

    /// <summary>
    /// 시작 확인을 할 WAL이라고 표시만 한다(BR-78). 확인은 OpenPreviousAsync가 한다.
    /// 쓰기 작업보다 먼저 불러야 한다. 표시가 없으면 확인 전에 이번 실행의 위치만으로 진행 위치 파일을 덮어쓸 수 있다.
    /// 표시한 뒤 확인이 성공으로 끝나기 전에는 진행 위치 파일을 쓰거나 지우지 않는다.
    /// </summary>
    public void RequestPreviousCheck()
    {
        lock (_gate)
        {
            if (_check == WalStartupCheck.NotRequested)
            {
                _check = WalStartupCheck.Running;
            }
        }
    }

    /// <summary>시작 확인(BR-32·BR-33). 폴더가 없으면 아무것도 하지 않는다. 열지 못하면 L518이고 이전 실행의 WAL은 다시 보내지 않는다.</summary>
    public async Task OpenPreviousAsync(CancellationToken cancellationToken)
    {
        // RequestPreviousCheck를 먼저 불렀든 아니든 여기서 Running이다. 끝나기 전에는 진행 위치 파일을 건드리지 않고,
        // 취소되어 끝나지 못해도 그대로 둔다(BR-78).
        lock (_gate)
        {
            _check = WalStartupCheck.Running;
        }

        var result = await Task.Run(() => new WalPreviousScan(_options, _ports).Run(() => _writer.FirstOwnSegment), cancellationToken).ConfigureAwait(false);
        _writer.RaiseSerial(result.MaxSerial + 1);
        lock (_readGate)
        {
            lock (_gate)
            {
                if (_disposed || result.Failed)
                {
                    foreach (var segment in result.Segments)
                    {
                        segment.Reader?.Dispose();
                    }

                    _check = result.Failed ? WalStartupCheck.Failed : _check;
                    return;
                }

                _segments.AddRange(result.Segments);
                _segments.Sort((left, right) => left.Number.CompareTo(right.Number));
                _pending += result.Pending;
                _lost += result.Lost;
                _hasFiles |= result.Segments.Count > 0 || result.PositionFile;
                _positionFileMayExist |= result.PositionFile;
                _check = WalStartupCheck.Succeeded;
                CleanUpLocked();
                SignalReadableLocked();
            }
        }

        if (result.Segments.Count > 0)
        {
            _ports.Log.Information(WalLogText.Opened(_options.Channel, result.Pending));
        }
    }

    /// <summary>진행 위치를 지금 파일에 쓴다(멈출 때 5단계). 못 보낸 것이 없거나 시작 확인이 성공으로 끝나지 않았으면 쓰지 않는다. 확인을 기다리지 않는다.</summary>
    public void SavePosition()
    {
        lock (_gate)
        {
            _saveTimer?.Dispose();
            _saveTimer = null;
            SavePositionLocked();
        }
    }

    /// <summary>파일을 닫는다. 진행 위치는 저장하지 않는다(꺼짐과 같다).</summary>
    public ValueTask DisposeAsync()
    {
        lock (_readGate)
        {
            lock (_gate)
            {
                _disposed = true;
                _restTimer?.Dispose();
                _saveTimer?.Dispose();
                _segments.ForEach(segment => segment.Reader?.Dispose());
                _writer.Dispose();
                _queueFullNotice.Dispose();
            }
        }

        return ValueTask.CompletedTask;
    }

    // 모든 레코드가 진행 위치 앞에 있는 세그먼트를 지운다. 덧붙이는 중인 세그먼트는 남긴다(BR-30).
    private void CleanUpLocked()
    {
        foreach (var segment in _segments.Where(segment => segment.Consumed && !ReferenceEquals(segment, _currentSegment)).ToList())
        {
            segment.Reader?.Dispose();
            segment.Reader = null;
            _segments.Remove(segment);
            TryDelete(segment.Name);
        }
    }

    // 쓰지 못해 붙잡아 두는 중이면 쓸 것이 남아 있어도 지운다. 다 보낸 이 파일이 디스크를 채우고 있을 수 있다(BR-42).
    // 못 보낸 것도 쓸 것도 없으면 파일을 모두 지운다. 다음에 쓸 이벤트는 세그먼트 1부터 쓴다(BR-31).
    // 시작 확인이 성공으로 끝나지 않았으면 _segments에는 이번 실행의 세그먼트만 있다. 그것만 지우고, 이전 실행의 이벤트가 남았을 수 있어 진행 위치 파일과 L508은 두지 않는다(BR-79).
    private void FinishIfEmpty()
    {
        bool settled;
        lock (_gate)
        {
            if (!_hasFiles || _disposed || _pending > 0 || _inFlight > 0 || _current is not null || (_queue.Count > 0 && !_held))
            {
                return;
            }

            settled = PreviousSettledLocked;
            _writer.CloseActive();
            foreach (var segment in _segments)
            {
                segment.Reader?.Dispose();
                TryDelete(segment.Name);
            }

            if (settled && _positionFileMayExist)
            {
                TryDelete(WalPositionFile.FileName);
            }

            _segments.Clear();
            _saveTimer?.Dispose();
            (_saveTimer, _hasFiles) = (null, false);
            _positionFileMayExist &= !settled;
        }

        if (settled)
        {
            _ports.Log.Information(WalLogText.AllSent(_options.Channel));
        }
    }

    private void SaveFromTimer()
    {
        lock (_gate)
        {
            _saveTimer?.Dispose();
            _saveTimer = null;
            SavePositionLocked();
        }
    }

    // 시작 확인을 부른 WAL은 그 확인이 성공해야 이전 세그먼트까지 포함한 위치가 된다(BR-78).
    private bool PreviousSettledLocked => _check is WalStartupCheck.NotRequested or WalStartupCheck.Succeeded;

    // 저장하기 전에 꺼지면 다음 실행이 같은 message_id로 다시 보낸다. 잃지는 않는다(BR-5·BR-29).
    private void SavePositionLocked()
    {
        if (_disposed || !PreviousSettledLocked || _pending == 0 || _segments.Count == 0)
        {
            return;
        }

        try
        {
            _ports.Folder.Replace(WalPositionFile.FileName, WalPositionFile.Build(Position));
            _positionFileMayExist = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 다음 저장이나 멈출 때 다시 쓴다. 못 써도 중복만 생기고 잃지는 않는다(BR-33).
        }
    }

    private void TryDelete(string name)
    {
        try
        {
            _ports.Folder.Delete(name);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 남은 파일은 다음 시작 확인이 다시 다룬다.
        }
    }
}
