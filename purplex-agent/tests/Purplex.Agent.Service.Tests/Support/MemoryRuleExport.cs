using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>선적재 요청 한 번의 기록. 요청과 가짜 시계로 본 시각, 어느 종류의 요청인지.</summary>
public sealed record RecordedExport(RuleExportRequest Request, DateTimeOffset At, RuleDeployKind Kind);

/// <summary>한 번의 시도를 어떻게 처리할지. 본문을 읽은 바이트 수는 <see cref="CountingStream"/>가 센다.</summary>
public sealed record ExportPlan
{
    public int StatusCode { get; init; } = 200;

    public string? ContentType { get; init; } = "application/json; charset=utf-8";

    public byte[] Body { get; init; } = [];

    /// <summary>참이면 취소될 때까지 답하지 않는다(10초 제한이 가짜 시계로 풀린다).</summary>
    public bool Hangs { get; init; }

    public Exception? Failure { get; init; }

    public static ExportPlan Json(string body) => new() { Body = System.Text.Encoding.UTF8.GetBytes(body) };

    public static ExportPlan Status(int statusCode) => new() { StatusCode = statusCode, ContentType = null };

    public static ExportPlan Hang() => new() { Hangs = true };

    public static ExportPlan Throw(Exception exception) => new() { Failure = exception };
}

/// <summary>읽은 바이트 수를 세는 본문 스트림(S-53).</summary>
public sealed class CountingStream : Stream
{
    private readonly MemoryStream _inner;

    public CountingStream(byte[] bytes)
    {
        _inner = new MemoryStream(bytes);
    }

    public long BytesRead { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => _inner.Length;

    public override long Position { get => _inner.Position; set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _inner.Read(buffer, offset, count);
        BytesRead += read;
        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        var read = _inner.Read(buffer);
        BytesRead += read;
        return read;
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Read(buffer.Span));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        Task.FromResult(Read(buffer, offset, count));

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>
/// 메모리 REST 원천(PORTAL-002 BR-48). 선적재 요청의 주소·헤더·시각을 기록하고, 종류마다 시도 순서대로 정한 결과를 돌려준다.
/// 계획을 다 쓰면 그 종류의 <c>Fallback</c>을 쓴다. 기본 Fallback은 204(배포된 규칙 없음)다.
/// </summary>
public sealed class MemoryRuleExport : IRuleExportSource
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly CallOrder? _order;
    private readonly Dictionary<RuleDeployKind, CountingStream> _bodies = [];
    private readonly List<RecordedExport> _requests = [];
    private readonly Dictionary<RuleDeployKind, Queue<ExportPlan>> _plans = new()
    {
        [RuleDeployKind.Ldap] = new Queue<ExportPlan>(),
        [RuleDeployKind.Rpc] = new Queue<ExportPlan>(),
    };

    public MemoryRuleExport(TimeProvider clock, CallOrder? order = null)
    {
        _clock = clock;
        _order = order;
    }

    public ExportPlan LdapFallback { get; set; } = ExportPlan.Status(204);

    public ExportPlan RpcFallback { get; set; } = ExportPlan.Status(204);

    /// <summary>그 종류의 마지막 응답 본문. 에이전트가 읽은 바이트 수를 센다.</summary>
    public CountingStream? BodyOf(RuleDeployKind kind)
    {
        lock (_gate)
        {
            return _bodies.GetValueOrDefault(kind);
        }
    }

    public IReadOnlyList<RecordedExport> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public IReadOnlyList<RecordedExport> RequestsOf(RuleDeployKind kind) => Requests.Where(r => r.Kind == kind).ToList();

    public void Enqueue(RuleDeployKind kind, params ExportPlan[] plans)
    {
        lock (_gate)
        {
            foreach (var plan in plans)
            {
                _plans[kind].Enqueue(plan);
            }
        }
    }

    public async Task<RuleExportResponse> GetAsync(RuleExportRequest request, CancellationToken cancellationToken)
    {
        var kind = request.Url.Contains("kind=RpcRuleSet", StringComparison.Ordinal) ? RuleDeployKind.Rpc : RuleDeployKind.Ldap;
        ExportPlan plan;
        lock (_gate)
        {
            _requests.Add(new RecordedExport(request, _clock.GetUtcNow(), kind));
            plan = _plans[kind].Count > 0 ? _plans[kind].Dequeue() : kind == RuleDeployKind.Ldap ? LdapFallback : RpcFallback;
        }

        if (plan.Hangs)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        if (plan.Failure is not null)
        {
            throw plan.Failure;
        }

        var body = new CountingStream(plan.Body);
        lock (_gate)
        {
            _bodies[kind] = body;
        }

        _order?.Add("REST 응답");
        return new RuleExportResponse(plan.StatusCode, plan.ContentType, body);
    }
}
