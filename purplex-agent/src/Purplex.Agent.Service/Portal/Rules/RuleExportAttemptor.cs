using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>선적재 시도 한 번의 결과: 분류와, 받은 본문. 상한을 넘으면 더 읽지 않고 OverLimit만 켠다(BR-40).</summary>
public sealed record RuleExportResult(RuleExportVerdict Verdict, byte[] Body, bool OverLimit);

/// <summary>
/// 선적재 REST 시도 한 번(PORTAL-002 BR-37·BR-38·BR-40). 응답 본문을 다 받을 때까지 10,000ms 제한을 시계로 센다.
/// 제한 원천은 요청을 보내기 전에 만든다. 분류는 Core <see cref="RuleExportClassifier"/>가 한다.
/// </summary>
public sealed class RuleExportAttemptor
{
    private const int BodyLimit = 1_048_576;
    private static readonly TimeSpan AttemptLimit = TimeSpan.FromMilliseconds(10000);

    private readonly IRuleExportSource _source;
    private readonly PortalRestSecurity _security;
    private readonly TimeProvider _clock;

    public RuleExportAttemptor(IRuleExportSource source, PortalRestSecurity security, TimeProvider clock)
    {
        _source = source;
        _security = security;
        _clock = clock;
    }

    public DateTimeOffset Now => _clock.GetUtcNow();

    public Task WaitAsync(TimeSpan delay, CancellationToken stop) => Task.Delay(delay, _clock, stop);

    /// <summary>서비스가 멈추면 취소 예외가 난다.</summary>
    public async Task<RuleExportResult> AttemptAsync(string url, CancellationToken stop)
    {
        var security = _security.Read();
        if (security.Failure is not null)
        {
            // CA 파일을 못 읽는 것은 운영 설정 문제라 5초 간격으로 다시 시도해도 풀리지 않는다. 바로 디스크 규칙으로 진행한다.
            return Failure(new RuleExportVerdict(RuleExportNext.UseDisk, security.Failure));
        }

        using var timeout = new CancellationTokenSource(AttemptLimit, _clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, timeout.Token);
        try
        {
            return await GetAsync(Request(url, security), linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            return Failure(RuleExportClassifier.Classify(RuleExportAttempt.TimedOut()));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // 연결·TLS·HTTP 오류는 모두 다시 시도할 수 있는 실패다. 원인 글자만 로그에 남는다.
            return Failure(RuleExportClassifier.Classify(RuleExportAttempt.Failed(exception)));
        }
    }

    private static RuleExportRequest Request(string url, RestSecurity security) => new(url)
    {
        Authorization = security.Authorization,
        InsecureSkipVerify = security.InsecureSkipVerify,
        PrivateCaCertificate = security.PrivateCa,
    };

    private async Task<RuleExportResult> GetAsync(RuleExportRequest request, CancellationToken token)
    {
        using var response = await _source.GetAsync(request, token).ConfigureAwait(false);
        var body = await ReadBodyAsync(response.Body, token).ConfigureAwait(false);
        var verdict = RuleExportClassifier.Classify(RuleExportAttempt.Http(response.StatusCode, response.ContentType, body.Length));
        return new RuleExportResult(verdict, body, body.Length > BodyLimit);
    }

    // 상한보다 1바이트 많이까지만 읽는다. 넘는지만 알면 되고 나머지는 읽지 않는다.
    private static async Task<byte[]> ReadBodyAsync(Stream stream, CancellationToken token)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (memory.Length < BodyLimit + 1)
        {
            var want = (int)Math.Min(buffer.Length, BodyLimit + 1 - memory.Length);
            var read = await stream.ReadAsync(buffer.AsMemory(0, want), token).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }

    private static RuleExportResult Failure(RuleExportVerdict verdict) => new(verdict, [], false);
}
