using System.Runtime.InteropServices;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>열거한 우리 필터 하나와 그 필터가 놓인 하위 계층·영구 표시.</summary>
internal sealed record OwnFilterItem(EngineFilter Filter, Guid SublayerKey, bool Persistent)
{
    public bool IsAudit => SublayerKey == FilterNativeValues.SublayerRpcAudit;
}

/// <summary>
/// 공급자 GUID를 넣은 열거 템플릿으로 Windows가 우리 필터만 먼저 거르게 하고(BR-14), 필터마다 공급자 키를 다시 확인한 뒤(BR-16)
/// 조건을 해석한다. 남의 필터의 조건은 해석하지 않는다.
/// </summary>
internal static unsafe class OwnFilterEnumerator
{
    private const uint PageSize = 100;
    private const uint AllActions = 0xFFFFFFFF;

    public static IReadOnlyList<OwnFilterItem> List(FilterEngineHandle handle, Guid providerKey, PlatformFilterStep step)
    {
        var items = new List<OwnFilterItem>();
        using var scope = new NativeScope();
        var template = scope.Store(new EnumTemplateRecord { ProviderKey = scope.Store(providerKey), LayerKey = FilterNativeValues.LayerRpcUm, ActionMask = AllActions });
        Visit(handle, new EnumRequest(template, step), record =>
        {
            if (record.ProviderKey != 0 && *(Guid*)record.ProviderKey == providerKey)
            {
                items.Add(ToItem(record));
            }
        });
        return items;
    }

    /// <summary>시스템의 모든 필터 키와 공급자 키(시험이 남의 필터가 그대로인지 볼 때 쓴다). 조건은 읽지 않는다.</summary>
    public static IReadOnlyList<(Guid Key, Guid Provider)> ListAllKeys(FilterEngineHandle handle)
    {
        var keys = new List<(Guid, Guid)>();
        Visit(handle, new EnumRequest(0, PlatformFilterStep.ReadFilters), record =>
            keys.Add((record.FilterKey, record.ProviderKey == 0 ? Guid.Empty : *(Guid*)record.ProviderKey)));
        return keys;
    }

    private sealed record EnumRequest(nint Template, PlatformFilterStep Step);

    private sealed record Cursor(FilterEngineHandle Handle, nint EnumHandle, PlatformFilterStep Step);

    private static void Visit(FilterEngineHandle handle, EnumRequest request, Action<FilterRecord> visit)
    {
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmFilterCreateEnumHandle0(handle, request.Template, out var enumHandle), request.Step);
        try
        {
            var cursor = new Cursor(handle, enumHandle, request.Step);
            while (VisitPage(cursor, visit) > 0)
            {
            }
        }
        finally
        {
            _ = FilterNativeMethods.FwpmFilterDestroyEnumHandle0(handle, enumHandle);
        }
    }

    private static uint VisitPage(Cursor cursor, Action<FilterRecord> visit)
    {
        FilterEngineException.ThrowIfFailed(FilterNativeMethods.FwpmFilterEnum0(cursor.Handle, cursor.EnumHandle, PageSize, out var entries, out var count), cursor.Step);
        try
        {
            for (var index = 0; index < count; index++)
            {
                visit(*((FilterRecord**)entries)[index]);
            }
        }
        finally
        {
            FilterNativeMethods.FwpmFreeMemory0(ref entries);
        }

        return count;
    }

    private static OwnFilterItem ToItem(FilterRecord record)
    {
        var conditions = new List<WindowsCondition>();
        for (var index = 0; index < record.ConditionCount; index++)
        {
            conditions.Add(ConditionDecoder.Decode(((ConditionRecord*)record.Conditions)[index]));
        }

        var filter = new EngineFilter(
            record.FilterKey,
            record.ActionType == FilterNativeValues.ActionBlock ? PlatformFilterAction.Block : PlatformFilterAction.Permit,
            WeightOf(record.Weight),
            conditions,
            Text(record.DisplayData.Name),
            Text(record.DisplayData.Description),
            record.RawContext);
        return new OwnFilterItem(filter, record.SublayerKey, (record.Flags & FilterNativeValues.PersistentFlag) != 0);
    }

    /// <summary>가중치는 64비트면 포인터로, 8비트면 값으로 들어 있다.</summary>
    private static ulong WeightOf(ValueRecord weight) => weight.Type switch
    {
        FilterNativeValues.TypeUint64 => weight.Raw == 0 ? 0 : *(ulong*)weight.Raw,
        FilterNativeValues.TypeUint8 => (byte)weight.Raw,
        _ => 0,
    };

    private static string Text(nint pointer) => pointer == 0 ? string.Empty : Marshal.PtrToStringUni(pointer) ?? string.Empty;
}
