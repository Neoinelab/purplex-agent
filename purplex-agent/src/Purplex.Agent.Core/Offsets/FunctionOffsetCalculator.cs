using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Offsets;

/// <summary>
/// ntdsai.dll 파일에서 후킹할 함수 위치를 계산한다(BR-5~12). export 표에서 먼저 찾고, 못 찾은 키만 심볼로 찾는다.
/// 하나라도 빠지거나 불확실하면 null이다. 시간 제한(BR-18)은 심볼 포트 쪽이 지킨다.
/// </summary>
public sealed class FunctionOffsetCalculator
{
    private readonly INtdsaiFile _file;
    private readonly ISymbolSource _symbols;
    private readonly IAgentLog _log;
    private readonly PeImageReader _reader = new();

    public FunctionOffsetCalculator(INtdsaiFile file, ISymbolSource symbols, IAgentLog log)
    {
        _file = file;
        _symbols = symbols;
        _log = log;
    }

    /// <summary>서비스 시작 때 쓰는 계산. 결과는 로그로 남긴다.</summary>
    public HookOffsets? Calculate(string symbolSearchPath)
    {
        var inspection = Inspect(symbolSearchPath);
        if (inspection.ReadError is { } readError)
        {
            _log.Error(OffsetsFailureTexts.ReadFailed(_file.Path, readError));
        }

        if (inspection.Offsets is null)
        {
            _log.Error(OffsetsFailureTexts.NotFound(inspection.MissingKeys));
            return null;
        }

        LogFound(inspection);
        return inspection.Offsets;
    }

    /// <summary>같은 계산을 로그 없이 하고 찾은 수와 찾지 못한 키를 돌려준다. offsets 명령이 출력을 만드는 데 쓴다(HEALTH-001 BR-38).</summary>
    public OffsetsInspection Inspect(string symbolSearchPath)
    {
        var (image, readError) = ReadImage();
        var resolved = new Dictionary<string, uint>(StringComparer.Ordinal);
        var exportCount = 0;
        var missing = new List<FunctionTarget>();
        foreach (var target in FunctionTargetTable.All)
        {
            var finding = image.IsReadable ? CandidateFinding.Resolve(target, name => Export(image, name), image) : null;
            if (finding is null)
            {
                missing.Add(target);
            }
            else if (Accept(resolved, target, finding))
            {
                exportCount++;
            }
        }

        var lookup = new SymbolLookup(new SymbolSessionRequest(symbolSearchPath, _file.Path), image);
        var symbolCount = FindInSymbols(lookup, missing, resolved);
        if (missing.Count > 0 && image.IsReadable && FindChange(image) is { } change)
        {
            return new OffsetsInspection(_file.Path, null, new OffsetsCounts(0, 0), [.. HookOffsets.KeyNames]) { ReadError = change };
        }

        var absent = HookOffsets.KeyNames.Where(key => !resolved.ContainsKey(key)).ToList();
        var offsets = absent.Count > 0 ? null : new HookOffsets(HookOffsets.KeyNames.Select(key => resolved[key]).ToList()) { Build = image.Build };
        return new OffsetsInspection(_file.Path, offsets, new OffsetsCounts(exportCount, symbolCount), absent) { ReadError = readError };
    }

    private static uint? Export(PeImage image, string name) =>
        image.Exports.TryGetValue(name, out var position) ? position : null;

    private static bool Accept(Dictionary<string, uint> resolved, FunctionTarget target, CandidateFinding finding)
    {
        if (finding.Position is not { } position)
        {
            return false;
        }

        resolved[target.Key] = position;
        if (target.VersionKey is not null && finding.OnlyCandidate?.Version is { } version)
        {
            resolved[target.VersionKey] = version;
        }

        return true;
    }

    private (PeImage Image, string? ReadError) ReadImage()
    {
        try
        {
            return (_reader.Read(_file.ReadAllBytes()), null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (PeImage.Unreadable, exception.Message);
        }
    }

    /// <summary>
    /// 심볼 조회는 같은 경로의 파일을 다시 연다. 그사이 업데이트가 파일을 바꿨으면 새 파일의 위치에 옛 파일의 빌드 정보가 붙어
    /// 주입 직전의 빌드 확인을 그대로 지나가므로, 조회가 끝난 뒤 다시 읽어 견준다. 그대로면 null이다.
    /// </summary>
    private string? FindChange(PeImage image)
    {
        var (now, readError) = ReadImage();
        return readError ?? (now.Build == image.Build ? null : OffsetsFailureTexts.ChangedDuringLookup);
    }

    private int FindInSymbols(SymbolLookup lookup, List<FunctionTarget> missing, Dictionary<string, uint> resolved)
    {
        if (missing.Count == 0 || !lookup.Image.IsReadable)
        {
            return 0;
        }

        var found = 0;
        using var session = _symbols.Open(lookup.Request);
        foreach (var target in missing)
        {
            var finding = CandidateFinding.Resolve(target, session.Find, lookup.Image);
            if (finding is not null && Accept(resolved, target, finding))
            {
                found++;
            }
        }

        return found;
    }

    private void LogFound(OffsetsInspection inspection)
    {
        var values = inspection.Offsets!.Values;
        var searchVersion = values[HookOffsets.KeyNames.ToList().IndexOf("searchRequestVersion")];
        var extendedVersion = values[HookOffsets.KeyNames.ToList().IndexOf("extendedRequestVersion")];
        _log.Information(
            $"함수 위치를 구했습니다 (export {inspection.Counts.Export}개, 심볼 {inspection.Counts.Symbol}개, "
            + $"searchRequestVersion {searchVersion}, extendedRequestVersion {extendedVersion})");
    }

    /// <summary>심볼 조회 한 번의 입력. 세션을 열 요청과 위치를 확인할 PE 정보.</summary>
    private sealed record SymbolLookup(SymbolSessionRequest Request, PeImage Image);
}
