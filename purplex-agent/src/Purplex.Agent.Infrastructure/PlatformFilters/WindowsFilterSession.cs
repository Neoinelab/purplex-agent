using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>
/// integration 시험용 동적 세션. 이 세션 위에서 만든 객체는 영구가 아니고 세션을 닫으면 모두 사라진다(BR-51).
/// 운영 코드는 쓰지 않는다. 시험은 운영 GUID 대신 새로 만든 GUID를 넘긴다.
/// </summary>
public sealed class WindowsFilterSession : IDisposable
{
    private readonly FilterSession _session;

    private WindowsFilterSession(FilterSession session)
    {
        _session = session;
    }

    public static WindowsFilterSession OpenDynamic() => new(FilterSession.OpenNew(dynamic: true));

    /// <summary>같은 세션 위에서 동작하는 엔진. 연산마다 세션을 닫지 않는다.</summary>
    public IPlatformFilterEngine CreateEngine(PlatformFilterIdentity identity) =>
        new WindowsPlatformFilterEngine(new EngineSetup(identity, Persistent: false), new SharedSessionSource(_session.Handle));

    /// <summary>시스템의 모든 필터 키. 시험이 "남의 필터를 건드리지 않았다"를 확인할 때 쓴다.</summary>
    public IReadOnlyList<Guid> ListAllFilterKeys() => OwnFilterEnumerator.ListAllKeys(_session.Handle).Select(entry => entry.Key).ToList();

    /// <summary>필터의 공급자 GUID. 그 필터가 없거나 공급자가 없으면 null.</summary>
    public Guid? ProviderOfFilter(Guid filterKey)
    {
        var entry = OwnFilterEnumerator.ListAllKeys(_session.Handle).Where(item => item.Key == filterKey).Select(item => (Guid?)item.Provider).FirstOrDefault();
        return entry == Guid.Empty ? null : entry;
    }

    /// <summary>시험 전용 엔진: 적용할 때 마지막 필터만 존재하지 않는 하위 계층에 두어 Windows가 <c>필터 추가</c>에서 거부하게 한다.</summary>
    public IPlatformFilterEngine CreateEngineWithBrokenLastFilter(PlatformFilterIdentity identity) =>
        new WindowsPlatformFilterEngine(new EngineSetup(identity, Persistent: false, BreakLastFilter: true), new SharedSessionSource(_session.Handle));

    public bool ProviderExists(Guid providerKey) => Store(new PlatformFilterIdentity(providerKey, Guid.Empty)).ProviderExists(PlatformFilterStep.ReadFilters);

    public bool SublayerExists(Guid sublayerKey) => Store(new PlatformFilterIdentity(Guid.Empty, sublayerKey)).SublayerExists(PlatformFilterStep.ReadFilters);

    /// <summary>이 식별자의 공급자·하위 계층·필터 중 영구로 표시된 것이 있으면 참.</summary>
    public bool HasPersistentObjects(PlatformFilterIdentity identity)
    {
        var store = Store(identity);
        return store.IsProviderPersistent() || store.IsSublayerPersistent() || store.ListFilters().Any(item => item.Persistent);
    }

    public void Dispose() => _session.Dispose();

    private OwnObjectStore Store(PlatformFilterIdentity identity) =>
        new(_session.Handle, identity, new FilterRecordWriter(identity, persistent: false));
}
