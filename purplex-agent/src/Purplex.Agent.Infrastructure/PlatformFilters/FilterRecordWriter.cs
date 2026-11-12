using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>공급자·하위 계층·필터를 Windows가 받는 구조체로 써 둔다. 영구 표시(flags)는 운영만 켠다.</summary>
internal sealed unsafe class FilterRecordWriter
{
    private readonly PlatformFilterIdentity _identity;
    private readonly uint _objectFlags;

    public FilterRecordWriter(PlatformFilterIdentity identity, bool persistent)
    {
        _identity = identity;
        _objectFlags = persistent ? FilterNativeValues.PersistentFlag : 0;
    }

    public nint Provider(NativeScope scope) => scope.Store(new ProviderRecord
    {
        ProviderKey = _identity.ProviderKey,
        DisplayData = Display(scope, PlatformFilterIds.ProviderName, PlatformFilterIds.ProviderName),
        Flags = _objectFlags,
    });

    public nint Sublayer(NativeScope scope) => scope.Store(new SublayerRecord
    {
        SublayerKey = _identity.SublayerKey,
        DisplayData = Display(scope, PlatformFilterIds.SublayerName, PlatformFilterIds.SublayerName),
        Flags = _objectFlags,
        ProviderKey = scope.Store(_identity.ProviderKey),
        Weight = (ushort)PlatformFilterIds.SublayerWeight,
    });

    /// <summary>계획의 필터 하나. 키는 이번에 새로 만든 GUID이고 공급자는 우리 것이다(BR-15).</summary>
    public nint Filter(PlannedFilter filter, NativeScope scope, Guid? sublayerOverride = null)
    {
        var sublayer = sublayerOverride
            ?? (filter.Sublayer == PlatformSublayer.RpcAudit ? FilterNativeValues.SublayerRpcAudit : _identity.SublayerKey);
        var record = Base(filter.DisplayName, filter.Description, scope);
        record.Flags = _objectFlags;
        record.ProviderKey = scope.Store(_identity.ProviderKey);
        record.SublayerKey = sublayer;
        record.Weight = new ValueRecord { Type = FilterNativeValues.TypeUint64, Raw = (ulong)scope.Store(filter.Weight) };
        record.ActionType = filter.Action == PlatformFilterAction.Block ? FilterNativeValues.ActionBlock : FilterNativeValues.ActionPermit;
        record.RawContext = filter.RawContext;
        SetConditions(ref record, filter.Conditions, scope);
        return scope.Store(record);
    }

    /// <summary>opnum 판별용 시험 필터. 동적 세션의 트랜잭션 안에서만 더하고 늘 취소한다(BR-17).</summary>
    public static nint ProbeFilter(NativeScope scope)
    {
        var conditions = new[]
        {
            new WindowsCondition(WindowsConditionField.InterfaceUuid, WindowsComparison.Equal, PlatformFilterIds.ProbeInterfaceUuid.ToString("D")),
            new WindowsCondition(WindowsConditionField.Opnum, WindowsComparison.Equal, "0"),
        };
        var record = Base(PlatformFilterIds.ProbeFilterName, PlatformFilterIds.ProbeFilterName, scope);
        record.SublayerKey = FilterNativeValues.SublayerRpcAudit;
        record.Weight = new ValueRecord { Type = FilterNativeValues.TypeUint64, Raw = (ulong)scope.Store(1UL) };
        record.ActionType = FilterNativeValues.ActionPermit;
        SetConditions(ref record, conditions, scope);
        return scope.Store(record);
    }

    private static FilterRecord Base(string name, string description, NativeScope scope) => new()
    {
        FilterKey = Guid.NewGuid(),
        DisplayData = Display(scope, name, description),
        LayerKey = FilterNativeValues.LayerRpcUm,
    };

    private static DisplayDataRecord Display(NativeScope scope, string name, string description) =>
        new() { Name = scope.StoreText(name), Description = scope.StoreText(description) };

    private static void SetConditions(ref FilterRecord record, IReadOnlyList<WindowsCondition> conditions, NativeScope scope)
    {
        var array = (ConditionRecord*)scope.Allocate(sizeof(ConditionRecord) * Math.Max(conditions.Count, 1));
        for (var index = 0; index < conditions.Count; index++)
        {
            array[index] = ConditionEncoder.Encode(conditions[index], scope);
        }

        record.ConditionCount = (uint)conditions.Count;
        record.Conditions = (nint)array;
    }
}
