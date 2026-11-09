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

    public HookOffsets? Calculate(string symbolSearchPath)
    {
        var image = ReadImage();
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
        var absent = HookOffsets.KeyNames.Where(key => !resolved.ContainsKey(key)).ToList();
        if (absent.Count > 0)
        {
            _log.Error("함수 위치를 찾지 못했습니다: " + string.Join(", ", absent));
            return null;
        }

        LogFound(resolved, exportCount, symbolCount);
        return new HookOffsets(HookOffsets.KeyNames.Select(key => resolved[key]).ToList());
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

    private PeImage ReadImage()
    {
        try
        {
            return _reader.Read(_file.ReadAllBytes());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Error($"ntdsai.dll을 읽지 못했습니다 ({_file.Path}): {exception.Message}");
            return PeImage.Unreadable;
        }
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

    private void LogFound(Dictionary<string, uint> resolved, int exportCount, int symbolCount) =>
        _log.Information(
            $"함수 위치를 구했습니다 (export {exportCount}개, 심볼 {symbolCount}개, "
            + $"searchRequestVersion {resolved["searchRequestVersion"]}, extendedRequestVersion {resolved["extendedRequestVersion"]})");

    /// <summary>심볼 조회 한 번의 입력. 세션을 열 요청과 위치를 확인할 PE 정보.</summary>
    private sealed record SymbolLookup(SymbolSessionRequest Request, PeImage Image);
}
