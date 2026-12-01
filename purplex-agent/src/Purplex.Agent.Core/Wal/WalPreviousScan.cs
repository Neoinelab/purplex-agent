using System.Globalization;

namespace Purplex.Agent.Core.Wal;

/// <summary>시작 확인 결과. Segments는 번호 순서이고, 다시 읽을 Reader가 붙어 있다. Failed는 L518로 끝난 확인이다.</summary>
internal sealed record WalPreviousResult(IReadOnlyList<WalSegment> Segments, long Pending, long Lost)
{
    public static WalPreviousResult Nothing => new([], 0, 0);

    public static WalPreviousResult Failure => new([], 0, 0) { Failed = true };

    public long MaxSerial { get; init; }

    public bool PositionFile { get; init; }

    public bool Failed { get; init; }
}

/// <summary>
/// 이전 실행이 남긴 세그먼트를 진행 위치부터 끝까지 읽어 못 보낸 수와 잃은 수를 센다(PIPE-001 BR-23·BR-24·BR-32·BR-33).
/// 잃은 것은 여기서 한 번만 로그로 남긴다. 세그먼트 파일은 연 채로 넘겨 다시 보낼 때 또 열지 않게 한다.
/// </summary>
internal sealed class WalPreviousScan
{
    private readonly WalOptions _options;
    private readonly WalPorts _ports;

    public WalPreviousScan(WalOptions options, WalPorts ports)
    {
        _options = options;
        _ports = ports;
    }

    /// <summary>이번 실행이 만든 번호(ownFrom 이상)는 빼고 읽는다. 폴더가 없으면 Nothing, 열지 못하면 L518을 남기고 Failure다.</summary>
    public WalPreviousResult Run(Func<long> ownFrom)
    {
        var opened = new List<(WalSegment Segment, Stream Stream)>();
        try
        {
            var files = _ports.Folder.ListFiles();
            if (files is null)
            {
                return WalPreviousResult.Nothing;
            }

            // 목록을 읽은 뒤에 이번 실행의 첫 번호를 읽는다. 쓰기 작업은 파일을 만들기 전에 번호를 정하므로, 목록에 든 이번 실행의 파일은 반드시 빠진다.
            var first = ownFrom();
            var numbers = files.Select(WalSegmentHeader.NumberOf).OfType<long>()
                .Where(number => first == 0 || number < first).Order().ToList();
            foreach (var number in numbers)
            {
                var segment = new WalSegment(number, previous: true);
                opened.Add((segment, _ports.Folder.OpenRead(segment.Name)));
            }

            var readable = opened.Where(pair => OpenHeader(pair.Segment, pair.Stream)).ToList();
            ApplyPosition(files, readable.Select(pair => pair.Segment).ToList());
            return Scan(readable) with { PositionFile = files.Contains(WalPositionFile.FileName, StringComparer.OrdinalIgnoreCase) };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            foreach (var (_, stream) in opened)
            {
                stream.Dispose();
            }

            _ports.Log.Warning(WalLogText.OpenFailed(new WalFolderLabel(_options.Channel, _ports.Folder.Path), exception));
            return WalPreviousResult.Failure;
        }
    }

    // 머리말 표시가 틀리면 16바이트 뒤부터 레코드를 찾는다. 더 새 버전이면 읽지도 지우지도 않는다(BR-23).
    private bool OpenHeader(WalSegment segment, Stream stream)
    {
        var length = stream.Length;
        segment.Limit = length;
        segment.ReadOffset = WalSegmentHeader.Size;
        if (length < WalSegmentHeader.Size)
        {
            segment.ReadOffset = length;
            return true;
        }

        var header = new byte[WalSegmentHeader.Size];
        stream.Position = 0;
        stream.ReadExactly(header);
        if (!WalSegmentHeader.HasMagic(header))
        {
            _ports.Log.Warning(WalLogText.Skipped(_options.Channel, segment.Name, (0, WalSegmentHeader.Size)));
            return true;
        }

        var version = WalSegmentHeader.VersionOf(header);
        if (version <= WalSegmentHeader.Version)
        {
            return true;
        }

        stream.Dispose();
        segment.Limit = 0;
        segment.ReadOffset = 0;
        var cause = "모르는 세그먼트 버전 " + version.ToString(CultureInfo.InvariantCulture);
        _ports.Log.Warning(WalLogText.Unreadable(_options.Channel, segment.Name, cause));
        return false;
    }

    // 진행 위치를 믿을 수 없으면 남은 것 중 가장 작은 세그먼트의 처음부터 읽는다. 잃는 것보다 다시 보내는 쪽을 고른 것이다(BR-33).
    private void ApplyPosition(IReadOnlyList<string> files, List<WalSegment> segments)
    {
        if (segments.Count == 0 || !files.Contains(WalPositionFile.FileName, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var cause = PositionProblem(segments, out var position);
        if (cause is not null)
        {
            _ports.Log.Warning(WalLogText.PositionUnreadable(_options.Channel, cause));
            return;
        }

        foreach (var segment in segments)
        {
            if (segment.Number < position.Segment)
            {
                segment.ReadOffset = segment.Limit;
            }
            else if (segment.Number == position.Segment)
            {
                segment.ReadOffset = position.Offset;
            }
        }
    }

    private string? PositionProblem(List<WalSegment> segments, out WalPosition position)
    {
        position = default;
        byte[] bytes;
        try
        {
            using var stream = _ports.Folder.OpenRead(WalPositionFile.FileName);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            bytes = copy.ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "파일이 깨짐";
        }

        if (!WalPositionFile.TryRead(bytes, out position) || position.Offset < WalSegmentHeader.Size)
        {
            return "파일이 깨짐";
        }

        var target = position.Segment;
        if (segments.Find(segment => segment.Number == target) is not { } found)
        {
            return $"세그먼트 {target.ToString(CultureInfo.InvariantCulture)} 없음";
        }

        return position.Offset > found.Limit ? "위치가 파일 길이를 넘음" : null;
    }

    private WalPreviousResult Scan(List<(WalSegment Segment, Stream Stream)> readable)
    {
        var (pending, lost, maxSerial) = (0L, 0L, 0L);
        foreach (var (segment, stream) in readable)
        {
            var reader = new WalEventReader(new WalRecordCursor(stream, segment.ReadOffset), _options.Channel);
            for (var step = reader.Next(segment.Limit, final: true); step.Kind != WalReadKind.End; step = reader.Next(segment.Limit, final: true))
            {
                if (step.Kind == WalReadKind.Event)
                {
                    segment.EventsLeft++;
                    continue;
                }

                lost += step.Kind == WalReadKind.Lost ? step.Count : 0;
                WalReadNotes.Write(_ports.Log, new WalReadNote(_options.Channel, segment.Name, step));
            }

            pending += segment.EventsLeft;
            maxSerial = Math.Max(maxSerial, reader.MaxSerial);
            segment.Reader = new WalEventReader(new WalRecordCursor(stream, segment.ReadOffset), _options.Channel);
        }

        return new WalPreviousResult([.. readable.Select(pair => pair.Segment)], pending, lost) { MaxSerial = maxSerial };
    }
}
