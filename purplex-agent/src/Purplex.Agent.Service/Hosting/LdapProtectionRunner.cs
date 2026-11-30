using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Portal.Rules;

namespace Purplex.Agent.Service.Hosting;

/// <summary>시작 경로의 단계들. 순서대로 안전 잠금, 규칙 고르기, 준비와 주입.</summary>
public sealed record StartPathSteps(LdapStartGuard Guard, StartupRuleStep Rules, InjectionStep Injection);

/// <summary>
/// LDAP 보호 시작 경로 전체(BR-56). 안전 잠금이 막으면 아무것도 건드리지 않고 끝낸다.
/// 시작 경로의 바깥 경계라서 예외를 로그와 주입 사유로 남기고 서비스는 계속 돌게 한다(BR-58).
/// </summary>
public sealed class LdapProtectionRunner
{
    private readonly StartPathSteps _steps;
    private readonly StartPathFailureReporter _failures;
    private readonly RuleTurns _turns;
    private int _started;

    public LdapProtectionRunner(StartPathSteps steps, StartPathFailureReporter failures, RuleTurns turns)
    {
        _steps = steps;
        _failures = failures;
        _turns = turns;
    }

    /// <summary>안전 잠금을 통과해 파이프와 주기 처리를 시작했을 수 있는지. 멈출 때 정리할 일이 있는지 판단한다.</summary>
    public bool Started => Volatile.Read(ref _started) == 1;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!_steps.Guard.Allows())
            {
                return;
            }

            Volatile.Write(ref _started, 1);
            var selection = _steps.Rules.Begin();
            NoteStartup(selection);
            await _steps.Injection.RunAsync(selection, cancellationToken).ConfigureAwait(false);
            _turns.Ldap.StartupDone();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 서비스가 멈추는 중이다. 사유를 켜지 않는다(BR-59).
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _turns.Ldap.StartupFailed(RuleStartFailure.PathError);
            _failures.Report(exception);
        }
    }

    // 함수 위치를 구하지 못하면 문서를 만들 수 없어 첫 쓰기가 없다. 문서가 없는 다른 경우도 기다릴 첫 쓰기가 없다(PORTAL-002 BR-20).
    private void NoteStartup(Purplex.Agent.Core.Rules.StartupRuleSelection selection)
    {
        if (selection.OffsetsUnavailable)
        {
            _turns.Ldap.StartupFailed(RuleStartFailure.OffsetsUnavailable);
        }
        else if (selection.Document is null)
        {
            _turns.Ldap.StartupDone();
        }
    }
}
