using System.Globalization;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Health;

/// <summary>LSASS 검사와 445 검사(BR-8~BR-11). 검사 자체를 하지 못하면 사유를 그대로 두고 H6만 남긴다.</summary>
internal sealed class HealthServiceChecks
{
    private const string PortItem = "445";
    private const int SmbPort = 445;

    // LDAP-002/S-04 허용 파일: BR-8이 Core 판정에서 이름을 직접 찾으라고 해서 이 파일에도 글자를 둔다.
    private static readonly string LsassItem = "LSASS";
    internal static readonly string LsassImage = "lsass.exe";
    private static readonly TimeSpan ConnectLimit = TimeSpan.FromMilliseconds(2000);

    private readonly HealthRoundInputs _inputs;
    private readonly StatusReasons _reasons;
    private readonly HealthCheckLog _log;

    public HealthServiceChecks(HealthRoundInputs inputs, StatusReasons reasons, HealthCheckLog log)
    {
        _inputs = inputs;
        _reasons = reasons;
        _log = log;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        CheckLsass(cancellationToken);
        await CheckPortAsync(cancellationToken).ConfigureAwait(false);
    }

    private void CheckLsass(CancellationToken cancellationToken)
    {
        try
        {
            var listing = _inputs.Processes.ListProcesses(cancellationToken);
            if (listing.ErrorCode != 0 || listing.Entries is null)
            {
                _log.CheckFailed(LsassItem, "오류 " + listing.ErrorCode.ToString(CultureInfo.InvariantCulture));
                return;
            }

            _log.CheckSucceeded(LsassItem);
            Apply(StatusReasonSlot.LsassMissing, HealthReasonTexts.LsassMissing, listing.Entries.Any(IsLsass));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.CheckFailed(LsassItem, exception.GetType().Name);
        }
    }

    private async Task CheckPortAsync(CancellationToken cancellationToken)
    {
        try
        {
            var reachable = await _inputs.Port445.CanConnectAsync(SmbPort, ConnectLimit, cancellationToken).ConfigureAwait(false);
            _log.CheckSucceeded(PortItem);
            Apply(StatusReasonSlot.Port445, HealthReasonTexts.Port445Unreachable, reachable);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.CheckFailed(PortItem, exception.GetType().Name);
        }
    }

    private static bool IsLsass(Probing.ProcessEntry entry) => string.Equals(entry.ImageName, LsassImage, StringComparison.OrdinalIgnoreCase);

    // ok가 true면 문제가 없는 것이라 사유를 끈다.
    private void Apply(StatusReasonSlot slot, string text, bool ok)
    {
        if (ok)
        {
            _reasons.Clear(slot);
        }
        else
        {
            _reasons.Set(slot, text);
        }
    }
}
