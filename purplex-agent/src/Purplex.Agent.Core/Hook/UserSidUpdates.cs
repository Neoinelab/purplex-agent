using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Hook;

public sealed record UserSidRetry(long Generation, RuleFileContent File, int Failures, DateTimeOffset Due);

/// <summary>SID 변환 실패와 재시도를 최신 문서에 묶고, 실제 적용 전까지 조회 실패를 유지한다.</summary>
public sealed class UserSidUpdates
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly TimeSpan _interval;
    private long _generation;
    private UserSidRetry? _retry;
    private string? _failure;
    private HookDocument? _submitted;
    private bool _stopped;

    public UserSidUpdates(TimeProvider clock, TimeSpan interval)
    {
        _clock = clock;
        _interval = interval;
    }

    public long Begin()
    {
        lock (_gate)
        {
            _retry = null;
            _submitted = null;
            return ++_generation;
        }
    }

    public void Complete(long generation, RuleFileContent file, HookDocumentOutcome result)
    {
        lock (_gate)
        {
            if (generation != _generation) { return; }
            Remember(generation, file, result, 1);
        }
    }

    public void RejectRefresh(RuleFileContent file, HookDocumentOutcome result)
    {
        lock (_gate)
        {
            // 주기 조회가 더 새 배포의 실패나 재시도를 덮지 않는다.
            if (!result.UserSidFailure || _retry is not null || _submitted is not null || _failure is not null) { return; }
            Remember(++_generation, file, result, 1);
        }
    }

    public string? FailureFor(HookDocument? applied)
    {
        lock (_gate)
        {
            // 같은 해시의 옛 적용 보고는 이번 재배포의 성공이 아니다.
            if (_submitted is not null && ReferenceEquals(_submitted, applied))
            {
                _failure = null;
                _submitted = null;
            }

            return _failure;
        }
    }

    public UserSidRetry? Due()
    {
        lock (_gate)
        {
            return !_stopped && _retry is { } retry && retry.Due <= _clock.GetUtcNow() ? retry : null;
        }
    }

    public RuleFileContent? RejectedFile
    {
        get { lock (_gate) { return _retry?.File; } }
    }

    public void RetryCompleted(UserSidRetry retry, HookDocumentOutcome result, Func<HookDocument, RulePublishOutcome> publish)
    {
        lock (_gate)
        {
            if (_stopped || !ReferenceEquals(_retry, retry) || retry.Generation != _generation) { return; }
            if (result.Document is { } document)
            {
                Remember(retry.Generation, retry.File, result, retry.Failures + 1);
                var sent = publish(document);
                if (sent.Applied) { return; }
                _submitted = null;
                result = HookDocumentOutcome.Failure(sent.Errors) with { UserSidFailure = true };
            }
            else
            {
                result = result with { UserSidFailure = true };
            }

            Remember(retry.Generation, retry.File, result, retry.Failures + 1);
        }
    }

    public void Stop()
    {
        lock (_gate) { _stopped = true; }
    }

    private void Remember(long generation, RuleFileContent file, HookDocumentOutcome result, int failures)
    {
        _retry = null;
        if (result.Document is { } document)
        {
            _submitted = document;
            return;
        }

        if (!result.UserSidFailure) { return; }
        _failure = string.Join("; ", result.Errors);
        var delay = result.UserSidNameNotFound ? _interval : TimeSpan.FromSeconds(failures switch
        {
            1 => 30, 2 => 60, 3 => 120, 4 => 240, _ => 300,
        });
        _retry = new UserSidRetry(generation, file, failures, _clock.GetUtcNow() + delay);
    }
}
