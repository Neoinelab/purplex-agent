using Grpc.Core;
using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Communication.Collector;

/// <summary>스트림이 빌려 쓰는 노드 연결 하나. 같은 노드의 스트림은 모두 같은 연결을 빌린다(COLL-001 BR-43).</summary>
internal sealed class CollectorLinkLease
{
    private readonly CollectorLinkPool _pool;

    internal CollectorLinkLease(string address, ICollectorLink link, CollectorLinkPool pool)
    {
        Address = address;
        Link = link;
        _pool = pool;
    }

    public string Address { get; }

    public CallInvoker Invoker => Link.Invoker;

    internal ICollectorLink Link { get; }

    /// <summary>지금 이 연결을 쓰는 스트림 수(열린 것과 닫는 중인 것).</summary>
    internal int Users { get; set; }

    /// <summary>새 스트림에 더 내주지 않는 연결. 쓰는 스트림이 없어지면 놓는다.</summary>
    internal bool Retired { get; set; }

    /// <summary>스트림 하나가 연결을 다 썼다. broken이면 그 연결을 더 내주지 않는다.</summary>
    public void Release(bool broken) => _pool.Release(this, broken);
}

/// <summary>연결 만들기의 결과: 빌린 연결 또는 실패 원인(C1~C5, C7, C8).</summary>
internal sealed record CollectorLinkAttempt(CollectorLinkLease? Lease, string? Failure);

/// <summary>
/// 노드 주소마다 연결 하나를 둔다. 새 연결마다 인증서 파일을 읽고(BR-59) 5,000ms 안에 연결한다(BR-45).
/// 실패한 연결은 다시 쓰지 않는다. 다음 시도가 새 연결을 만들어 고친 인증서와 새 연결 상태를 쓰게 하려는 것이다.
/// </summary>
internal sealed class CollectorLinkPool : IDisposable
{
    private static readonly TimeSpan ConnectLimit = TimeSpan.FromMilliseconds(5000);

    private readonly object _gate = new();
    private readonly Dictionary<string, CollectorLinkLease> _links = new(StringComparer.Ordinal);
    private readonly ICollectorLinkFactory _factory;
    private readonly CollectorCredentialFiles _credentials;
    private readonly TimeProvider _clock;

    public CollectorLinkPool(ICollectorLinkFactory factory, CollectorCredentialFiles credentials, TimeProvider clock)
    {
        _factory = factory;
        _credentials = credentials;
        _clock = clock;
    }

    /// <summary>멈춤 토큰이 취소되면 취소 예외를 던진다. 그 밖의 실패는 원인 글자로 돌려준다.</summary>
    public async Task<CollectorLinkAttempt> AcquireAsync(string address, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_links.TryGetValue(address, out var existing))
            {
                existing.Users++;
                return new CollectorLinkAttempt(existing, null);
            }
        }

        var created = CollectorLinkCreation.Create(_factory, _credentials.Prepare(address));
        if (created.Link is not { } link)
        {
            return new CollectorLinkAttempt(null, created.Failure);
        }

        var failure = await ConnectAsync(link, cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            link.Dispose();
            return new CollectorLinkAttempt(null, failure);
        }

        var lease = new CollectorLinkLease(address, link, this) { Users = 1 };
        CollectorLinkLease? earlier;
        lock (_gate)
        {
            if (_links.TryGetValue(address, out earlier))
            {
                earlier.Users++;
            }
            else
            {
                _links[address] = lease;
            }
        }

        if (earlier is null)
        {
            return new CollectorLinkAttempt(lease, null);
        }

        // 연결하는 동안 다른 작업이 먼저 맺었다. 덮어쓰면 먼저 맺은 연결을 닫을 곳이 없어지므로 이쪽을 닫고 그것을 쓴다.
        link.Dispose();
        return new CollectorLinkAttempt(earlier, null);
    }

    internal void Release(CollectorLinkLease lease, bool broken)
    {
        bool dispose;
        lock (_gate)
        {
            lease.Users--;
            if (broken)
            {
                RetireLocked(lease);
            }

            dispose = lease.Retired && lease.Users == 0;
        }

        if (dispose)
        {
            lease.Link.Dispose();
        }
    }

    /// <summary>두 채널 어느 전송 대상에도 없는 주소의 연결을 놓는다(BR-40).</summary>
    public void RetireExcept(IReadOnlySet<string> targeted)
    {
        List<CollectorLinkLease> idle = [];
        lock (_gate)
        {
            foreach (var lease in _links.Values.Where(lease => !targeted.Contains(lease.Address)).ToList())
            {
                RetireLocked(lease);
                if (lease.Users == 0)
                {
                    idle.Add(lease);
                }
            }
        }

        idle.ForEach(lease => lease.Link.Dispose());
    }

    public void Dispose()
    {
        List<CollectorLinkLease> all;
        lock (_gate)
        {
            all = [.. _links.Values];
            _links.Clear();
        }

        all.ForEach(lease => lease.Link.Dispose());
    }

    private void RetireLocked(CollectorLinkLease lease)
    {
        lease.Retired = true;
        if (_links.TryGetValue(lease.Address, out var current) && ReferenceEquals(current, lease))
        {
            _links.Remove(lease.Address);
        }
    }

    private async Task<string?> ConnectAsync(ICollectorLink link, CancellationToken cancellationToken)
    {
        // 시간 제한 타이머를 연결 전에 만들어 가짜 시계를 옮기는 시험과 실제 시계가 같은 순서로 동작하게 한다.
        using var limit = new CancellationTokenSource(ConnectLimit, _clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await link.ConnectAsync(linked.Token).WaitAsync(linked.Token).ConfigureAwait(false);
            return null;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            link.Dispose();
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception) when (limit.IsCancellationRequested)
        {
            return CollectorCause.ConnectTimeout;
        }
        catch (Exception exception)
        {
            return CollectorFailureText.Of(exception);
        }
    }
}
