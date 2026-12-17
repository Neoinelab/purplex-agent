using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>RPC 조회의 적용 판단 재료: 적용 추적기(보호 부품이 없는 호스트에서는 null)와 내장 필터 상태가 있는 상태 사유.</summary>
public sealed record RpcPullState(RpcApplyTracker? Tracker, StatusReasons Reasons);

/// <summary>
/// 조회가 보는 종류별 사실: 규칙 파일(없으면 null, 읽지 못하면 IO 예외), 그 경로, 문서 종류, DLL이 지금 규칙을 적용했는지.
/// LDAP의 ruleUpdated는 적용 이력 맨 앞 항목의 규칙 묶음 해시와 같고(PORTAL-002 BR-33) DLL이 연결돼 있을 때 참이고(PORTAL-004 BR-23),
/// RPC는 현재 문서가 파일과 같고 적용 보고가 있고 거부·불일치 보고가 없을 때만 참이다(BR-34). fileHash는 16자리 소문자 16진수이다.
/// </summary>
public sealed record RulePullSource
{
    public required RuleDeployKind Kind { get; init; }

    public required RuleKind DocumentKind { get; init; }

    public required string Path { get; init; }

    public required Func<RuleFileContent?> Read { get; init; }

    public required Func<string, bool> RuleUpdated { get; init; }

    /// <summary>그 순간의 미적용 항목. 보호 부품이 없는 종류는 비어 있다(PORTAL-004 BR-25).</summary>
    public Func<IReadOnlyList<NotInjectedItem>> NotInjected { get; init; } = static () => [];

    public Func<string?> FilterFailure { get; init; } = static () => null;

    public Func<string?> ApplyFailure { get; init; } = static () => null;

    public Func<string?> UserSidFailure { get; init; } = static () => null;

    public Func<RuleFileContent?> RejectedUserSidFile { get; init; } = static () => null;

    public static RulePullSource ForLdap(RuleFileStore store, LdapPullState state, AgentSettings settings) => new()
    {
        Kind = RuleDeployKind.Ldap,
        DocumentKind = RuleKind.LdapRuleSet,
        Path = settings.LdapRulesPath,
        Read = store.ReadRulesFile,
        RuleUpdated = state.RuleUpdated,
        NotInjected = state.NotInjected,
        ApplyFailure = state.ApplyFailure,
    };

    /// <summary>Windows 내장 필터를 적용하지 못한 동안과, RPC 보호 부품이 조립되지 않은 호스트에서는 추적기가 없는 호스트에서는 ruleUpdated가 false이다.</summary>
    public static RulePullSource ForRpc(RuleFileStore store, RpcPullState state, AgentSettings settings) => new()
    {
        Kind = RuleDeployKind.Rpc,
        DocumentKind = RuleKind.RpcRuleSet,
        Path = settings.RpcRulesPath,
        Read = store.ReadRulesFile,
        RuleUpdated = fileHash => state.Tracker is { } tracker
            && !PlatformFilterReporter.NotApplied(state.Reasons)
            && RpcRuleUpdated.Judge(new RpcDllState(fileHash, tracker.Current?.Hash, tracker.Applied, tracker.Rejected, tracker.Mismatched)),
        FilterFailure = () => PlatformFilterReporter.NotApplied(state.Reasons) ? state.Reasons.Get(StatusReasonSlot.PlatformFilters) : null,
        ApplyFailure = () => state.Reasons.Get(StatusReasonSlot.RpcRulesNotApplied),
    };
}

/// <summary>
/// 조회 응답을 만든다(PORTAL-002 BR-31·BR-32). 배포 차례를 기다리지 않고 그 순간의 디스크 파일을 읽는다(BR-27).
/// 보호가 꺼진 종류만 거절하고, 시작하지 못한 종류도 파일과 ruleUpdated false를 돌려준다.
/// </summary>
public sealed class RulePullReader
{
    private readonly RuleNormalizationPipeline _pipeline;
    private readonly RulePullSource _source;
    private readonly RuleTurn _turn;

    public RulePullReader(RuleNormalizationPipeline pipeline, RulePullSource source, RuleTurn turn)
    {
        _pipeline = pipeline;
        _source = source;
        _turn = turn;
    }

    public RuleDeployKind Kind => _source.Kind;

    public RuleResponse Read()
    {
        if (!_turn.Enabled)
        {
            return RuleResponses.ProtectionOff(_source.Kind, _turn.Mode);
        }

        RuleFileContent? file;
        try
        {
            file = _source.Read();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return RuleResponses.PullUnreadable(_source.Path, exception.GetType().Name);
        }

        if (file is null && _source.RejectedUserSidFile() is { } rejected && _source.UserSidFailure() is { } failure)
        {
            return RuleResponses.Pulled(new RulePullInput(rejected.Bytes, rejected.Modified, null, false) { UserSidFailure = failure });
        }

        return file is null ? RuleResponses.PullMissing(_source.Path) : Answer(file);
    }

    private RuleResponse Answer(RuleFileContent file)
    {
        try
        {
            var normalized = _pipeline.Run(file.Bytes.Span, _source.DocumentKind, file.Modified);
            if (!normalized.Accepted)
            {
                if (normalized.UserSidFailure)
                {
                    return RuleResponses.PullInvalid(new RulePullInput(file.Bytes, file.Modified, null, false)
                    {
                        NotInjected = _source.NotInjected(), UserSidFailure = string.Join("; ", normalized.Errors),
                    }, normalized.Errors.Count);
                }

                return Invalid(file, normalized.Errors.Count);
            }

            var hash = normalized.Hash.ToString("x16", CultureInfo.InvariantCulture);
            var input = new RulePullInput(file.Bytes, file.Modified, normalized.Summary, _source.RuleUpdated(hash))
            {
                NotInjected = _source.NotInjected(),
                FilterFailure = _source.FilterFailure(),
                ApplyFailure = ApplyFailure(),
                UserSidFailure = _source.UserSidFailure(),
            };
            return RuleResponses.Pulled(input);
        }
        catch (RulesLibraryException)
        {
            return Invalid(file, 1);
        }
    }

    // 시작하지 못한 보호는 미적용 항목이 없어도 대기가 아니라 오류다.
    private string? ApplyFailure() =>
        _turn.Failure is { } cause ? RuleResponses.NotStarted(_source.Kind, cause).Message : _source.ApplyFailure();

    private RuleResponse Invalid(RuleFileContent file, int errorCount) =>
        RuleResponses.PullInvalid(
            new RulePullInput(file.Bytes, file.Modified, null, false) { NotInjected = _source.NotInjected() },
            errorCount);
}
