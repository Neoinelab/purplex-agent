using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 규칙 파일 변경 알림을 모아(마지막 알림 뒤 500ms) 한 번만 읽고 적용한다(BR-53~56).
/// 시계를 주입받아 폴링으로 돈다. 편집기가 저장 한 번에 알림을 여러 번 보내기 때문이다.
/// </summary>
public sealed class RuleChangeProcessor
{
    public static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(500);

    private readonly object _gate = new();
    private readonly IRuleFileReader _reader;
    private readonly IRuleApplier _applier;
    private readonly RuleChangeOptions _options;
    private DateTimeOffset? _lastNotified;

    public RuleChangeProcessor(IRuleFileReader reader, IRuleApplier applier, RuleChangeOptions options)
    {
        _reader = reader;
        _applier = applier;
        _options = options;
    }

    public void NotifyChanged()
    {
        lock (_gate)
        {
            _lastNotified = _options.Clock.GetUtcNow();
        }
    }

    public void Poll()
    {
        lock (_gate)
        {
            if (!IsQuiet())
            {
                return;
            }

            _lastNotified = null;
            ProcessFile();
        }
    }

    private bool IsQuiet() => _lastNotified is { } notified && _options.Clock.GetUtcNow() - notified >= QuietPeriod;

    private void ProcessFile()
    {
        var file = TryRead();
        if (file is null || _options.Baseline.Matches(file.Bytes.Span))
        {
            return;
        }

        var result = _applier.Apply(file, ApplyOrigin.OperatorEdit);
        if (result.Applied)
        {
            // 실패한 내용은 기준으로 삼지 않는다. 운영자가 이전 내용으로 되돌려 저장하면 건너뛰어도 DLL의 규칙과 같다.
            _options.Baseline.Update(file.Bytes);
            _options.Reasons.Clear(StatusReasonSlot.RulesFileInvalid);
            return;
        }

        if (result.Logged)
        {
            return;
        }

        foreach (var error in result.Errors)
        {
            _options.Log.Warning($"규칙 파일을 적용하지 못해 이전 규칙을 유지합니다: {error}");
        }
    }

    private RuleFileContent? TryRead()
    {
        try
        {
            return _reader.Read();
        }
        catch (IOException exception)
        {
            _options.Log.Warning($"규칙 파일을 읽지 못해 이전 규칙을 유지합니다: {exception.Message}");
        }
        catch (UnauthorizedAccessException exception)
        {
            _options.Log.Warning($"규칙 파일을 읽지 못해 이전 규칙을 유지합니다: {exception.Message}");
        }

        return null;
    }
}
