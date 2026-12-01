using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Enrichment;

/// <summary>
/// LDAP 일반 이벤트에 객체 종류·하위 개수를 붙인다(PIPE-001 BR-48~BR-56). 판정이 끝난 뒤의 일이라 실패해도 이벤트는 그대로 흐른다.
/// 붙일 것이 없거나 대상이 아니면 받은 인스턴스를 그대로 돌려준다.
/// </summary>
public sealed class DirectoryEnricher
{
    private const int ChildLimit = 1000;
    private static readonly TimeSpan LookupLimit = TimeSpan.FromMilliseconds(1000);
    private static readonly TimeSpan Rest = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private readonly IDirectoryLookup _lookup;
    private readonly EnricherReporting _reporting;
    private readonly DirectoryAnswerCache _cache = new();
    private DateTimeOffset _restUntil = DateTimeOffset.MinValue;
    private bool _resting;

    public DirectoryEnricher(IDirectoryLookup lookup, EnricherReporting reporting)
    {
        _lookup = lookup;
        _reporting = reporting;
    }

    public NormalizedEvent Enrich(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (QueryFor(item) is not { } query)
        {
            return item;
        }

        var now = _reporting.Clock.GetUtcNow();
        DirectoryAnswer? answer;
        lock (_gate)
        {
            answer = _cache.TryGet(query, now, out var remembered) ? remembered : null;
            if (answer is null && now < _restUntil)
            {
                return item;
            }
        }

        answer ??= Look(query, now);
        return answer is null ? item : Attach(item, answer, query.CountChildren);
    }

    // 검색·비교·확장은 너무 많아 조회하지 않는다(BR-49). 에이전트 자신의 조회가 검색 이벤트로 돌아와도 되풀이되지 않는다.
    private static DirectoryQuery? QueryFor(NormalizedEvent item)
    {
        if (item.Origin != EventOrigin.Ldap || item.Source.Dn.Length == 0)
        {
            return null;
        }

        return item.Source.Operation switch
        {
            "delete" => new DirectoryQuery(item.Source.Dn, true),
            "add" or "modify" or "modifydn" => new DirectoryQuery(item.Source.Dn, false),
            _ => null,
        };
    }

    private static NormalizedEvent Attach(NormalizedEvent item, DirectoryAnswer answer, bool countChildren)
    {
        if (!answer.Found || answer.ObjectClasses.Count == 0)
        {
            return item;
        }

        int? children = countChildren ? Math.Min(answer.ChildCount, ChildLimit) : null;
        return item with { Directory = new DirectoryDetails(answer.ObjectClasses[^1], children) };
    }

    private DirectoryAnswer? Look(DirectoryQuery query, DateTimeOffset started)
    {
        using var limit = new CancellationTokenSource(LookupLimit, _reporting.Clock);
        string cause;
        try
        {
            // 처리 단계는 이벤트를 하나씩 동기로 처리한다. 1000ms 상한이 있어 오래 막히지 않는다(BR-51, Q10).
            var answer = _lookup.LookAsync(query, limit.Token).GetAwaiter().GetResult();
            Remember(query, answer, started);
            return answer;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && limit.IsCancellationRequested)
        {
            // 상한으로 멈춘 조회는 취소 예외가 아니라 LDAP 오류로 끝나기도 한다. 원인은 끝난 모양이 아니라 상한으로 정한다(BR-53).
            cause = "시간 초과 (1000ms)";
        }
        catch (DirectoryLookupException exception)
        {
            cause = "LDAP " + exception.ResultName;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            cause = exception.GetType().Name;
        }

        lock (_gate)
        {
            // 쉼은 실패한 조회를 시작한 시각부터 잰다. 시간 초과로 끝난 시각부터 재면 그만큼 더 쉰다.
            _restUntil = started + Rest;
            _resting = true;
        }

        _reporting.Log.Warning($"AD 정보를 조회하지 못해 30초 동안 보강을 건너뜁니다: {cause}");
        return null;
    }

    private void Remember(DirectoryQuery query, DirectoryAnswer answer, DateTimeOffset at)
    {
        bool recovered;
        lock (_gate)
        {
            _cache.Store(query, answer, at);
            recovered = _resting;
            _resting = false;
        }

        if (recovered)
        {
            _reporting.Log.Information("AD 정보 조회가 다시 됩니다");
        }
    }
}
