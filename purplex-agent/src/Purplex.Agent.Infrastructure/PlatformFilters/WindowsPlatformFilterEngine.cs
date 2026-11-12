using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>
/// Windows 내장 필터 엔진 포트의 운영 구현. 연산마다 세션을 열고 닫으며(BR-18), 바꾸는 연산은 한 트랜잭션이다(BR-15·BR-20).
/// 만들 때는 Windows를 부르지 않는다.
/// </summary>
public sealed class WindowsPlatformFilterEngine : IPlatformFilterEngine
{
    /// <summary>C# 쪽 변환 오류를 Windows 오류와 구분하려고 Windows가 쓰지 않는 사용자 정의 영역(0xE...)의 값을 쓴다.</summary>
    private const uint ConversionFailure = 0xE0000057;

    private readonly PlatformFilterIdentity _identity;
    private readonly ISessionSource _source;
    private readonly FilterRecordWriter _writer;
    private readonly bool _breakLastFilter;

    public WindowsPlatformFilterEngine()
        : this(
            new EngineSetup(new PlatformFilterIdentity(PlatformFilterIds.ProviderKey, PlatformFilterIds.SublayerKey), Persistent: true),
            new PersistentSessionSource())
    {
    }

    internal WindowsPlatformFilterEngine(EngineSetup setup, ISessionSource source)
    {
        _breakLastFilter = setup.BreakLastFilter;
        _identity = setup.Identity;
        _source = source;
        _writer = new FilterRecordWriter(setup.Identity, setup.Persistent);
    }

    public EngineResult<OpnumProbeResult> ProbeOpnumSupport() => OpnumProbe.Run();

    public EngineResult<EngineCounts> Apply(PlatformFilterPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Run(store =>
        {
            store.EnsureProvider();
            store.EnsureSublayer();
            var removed = store.DeleteOwnFilters();
            var filters = plan.Decisions.Concat(plan.Audits).ToList();
            for (var index = 0; index < filters.Count; index++)
            {
                var broken = _breakLastFilter && index == filters.Count - 1;
                store.AddFilter(filters[index], broken ? Guid.NewGuid() : null);
            }

            return removed;
        });
    }

    public EngineResult<EngineCounts> RemoveOwnFilters() => Run(store => store.DeleteOwnFilters());

    public EngineResult<EngineRemoval> RemoveAll() => Run(store =>
    {
        var counts = store.DeleteOwnFilters();
        var sublayer = store.DeleteSublayer();
        return new EngineRemoval(counts, sublayer, store.DeleteProvider());
    });

    public EngineResult<EngineSnapshot> ReadOwn()
    {
        try
        {
            using var session = _source.Open();
            var store = new OwnObjectStore(session.Handle, _identity, _writer);
            var provider = store.ProviderExists(PlatformFilterStep.ReadFilters);
            var sublayer = store.SublayerExists(PlatformFilterStep.ReadFilters);
            var items = store.ListFilters();
            return EngineResult<EngineSnapshot>.Ok(new EngineSnapshot(provider, sublayer, Sorted(items, audit: false), Sorted(items, audit: true)));
        }
        catch (FilterEngineException exception)
        {
            return EngineResult<EngineSnapshot>.Fail(exception.Failure);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            return EngineResult<EngineSnapshot>.Fail(new EngineFailure(PlatformFilterStep.ReadFilters, ConversionFailure));
        }
    }

    private static List<EngineFilter> Sorted(IReadOnlyList<OwnFilterItem> items, bool audit) =>
        items.Where(item => item.IsAudit == audit).Select(item => item.Filter).OrderByDescending(filter => filter.Weight).ToList();

    /// <summary>세션을 열고 트랜잭션 안에서 일하고 커밋한다. 어느 단계든 실패하면 취소되어 이전 상태가 남는다.</summary>
    private EngineResult<T> Run<T>(Func<OwnObjectStore, T> work)
    {
        try
        {
            using var session = _source.Open();
            using var transaction = FilterTransaction.Begin(session.Handle);
            var result = work(new OwnObjectStore(session.Handle, _identity, _writer));
            transaction.Commit();
            return EngineResult<T>.Ok(result);
        }
        catch (FilterEngineException exception)
        {
            return EngineResult<T>.Fail(exception.Failure);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            return EngineResult<T>.Fail(new EngineFailure(PlatformFilterStep.AddFilter, ConversionFailure));
        }
    }
}

/// <summary>엔진 하나의 설정. <paramref name="BreakLastFilter"/>는 시험 전용으로, 마지막 필터를 없는 하위 계층에 두어 Windows가 거부하게 한다.</summary>
internal sealed record EngineSetup(PlatformFilterIdentity Identity, bool Persistent, bool BreakLastFilter = false);
