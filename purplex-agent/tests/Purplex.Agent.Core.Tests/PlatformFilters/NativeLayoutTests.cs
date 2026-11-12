using System.Runtime.InteropServices;
using Purplex.Agent.Infrastructure.PlatformFilters;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// Windows 필터 엔진에 넘기는 구조체의 크기와 필드 위치가 Windows SDK(x64) 헤더와 같은지 잰다. Windows를 부르지 않는다.
/// 쓰는 쪽과 읽는 쪽이 같은 잘못된 배치를 쓰면 왕복 시험(S-59)이 통과하므로, 헤더 값을 직접 적어 비교한다.
/// 필요한 공개 범위: Infrastructure의 <c>InternalsVisibleTo Purplex.Agent.Core.Tests</c>. 조건 구조체의 값 칸 이름은 <c>Value</c>(값 종류와 값을 담은 <c>ValueRecord</c>)다.
/// </summary>
public sealed class NativeLayoutTests
{
    // Scenario: RPC-005/S-60 Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-60")]
    public void ConditionValue_Is16BytesWithTypeAt0AndValueAt8()
    {
        // Given 64비트 프로세스
        Assert.True(Environment.Is64BitProcess);
        // When
        // Then
        Assert.Equal(16, Marshal.SizeOf<ValueRecord>());
        Assert.Equal(0, (int)Marshal.OffsetOf<ValueRecord>(nameof(ValueRecord.Type)));
        Assert.Equal(8, (int)Marshal.OffsetOf<ValueRecord>(nameof(ValueRecord.Raw)));
    }

    // Scenario: RPC-005/S-60 Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-60")]
    public void FilterCondition_Is40BytesWithFieldKey0MatchType16AndConditionValue24()
    {
        // Given 64비트 프로세스
        Assert.True(Environment.Is64BitProcess);
        // When
        // Then
        Assert.Equal(40, Marshal.SizeOf<ConditionRecord>());
        Assert.Equal(0, (int)Marshal.OffsetOf<ConditionRecord>(nameof(ConditionRecord.FieldKey)));
        Assert.Equal(16, (int)Marshal.OffsetOf<ConditionRecord>(nameof(ConditionRecord.MatchType)));
        Assert.Equal(24, (int)Marshal.OffsetOf<ConditionRecord>(nameof(ConditionRecord.Value)));
        Assert.Equal(ValueRecordType, typeof(ConditionRecord).GetField(nameof(ConditionRecord.Value))!.FieldType);
    }

    // Scenario: RPC-005/S-60 Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-60")]
    public void Filter_Is200BytesWithFieldsWhereTheSdkHeaderPutsThem()
    {
        // Given 64비트 프로세스 (fwpmtypes.h FWPM_FILTER0: 이름 16, 설명 24, 플래그 32, 공급자 키 40, 공급자 데이터 48, 계층 64, 하위 계층 80, 가중치 96,
        // 조건 수 112, 조건 포인터 120, 동작 128, rawContext 152, 예약 168, 필터 번호 176, 실제 가중치 184)
        Assert.True(Environment.Is64BitProcess);
        // When
        // Then
        Assert.Equal(200, Marshal.SizeOf<FilterRecord>());
        Assert.Equal(0, Offset<FilterRecord>(nameof(FilterRecord.FilterKey)));
        Assert.Equal(16, Offset<FilterRecord>(nameof(FilterRecord.DisplayData)));
        Assert.Equal(32, Offset<FilterRecord>(nameof(FilterRecord.Flags)));
        Assert.Equal(40, Offset<FilterRecord>(nameof(FilterRecord.ProviderKey)));
        Assert.Equal(64, Offset<FilterRecord>(nameof(FilterRecord.LayerKey)));
        Assert.Equal(80, Offset<FilterRecord>(nameof(FilterRecord.SublayerKey)));
        Assert.Equal(96, Offset<FilterRecord>(nameof(FilterRecord.Weight)));
        Assert.Equal(112, Offset<FilterRecord>(nameof(FilterRecord.ConditionCount)));
        Assert.Equal(120, Offset<FilterRecord>(nameof(FilterRecord.Conditions)));
        Assert.Equal(128, Offset<FilterRecord>(nameof(FilterRecord.ActionType)));
        Assert.Equal(152, Offset<FilterRecord>(nameof(FilterRecord.RawContext)));
    }

    // Scenario: RPC-005/S-60 Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-60")]
    public void SessionProviderSublayerAndBlob_HaveTheSdkSizes()
    {
        // Given 64비트 프로세스
        Assert.True(Environment.Is64BitProcess);
        // When
        // Then
        Assert.Equal(72, Marshal.SizeOf<SessionRecord>());
        Assert.Equal(64, Marshal.SizeOf<ProviderRecord>());
        Assert.Equal(72, Marshal.SizeOf<SublayerRecord>());
        Assert.Equal(16, Marshal.SizeOf<ByteBlobRecord>());
        Assert.Equal(16, Marshal.SizeOf<DisplayDataRecord>());
        Assert.Equal(8, Offset<ByteBlobRecord>(nameof(ByteBlobRecord.Data)));
    }

    // Scenario: RPC-005/S-60 Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-60")]
    public void EnumTemplate_Is72BytesWithFieldsWhereTheSdkHeaderPutsThem()
    {
        // Given 64비트 프로세스 (fwpmtypes.h FWPM_FILTER_ENUM_TEMPLATE0)
        Assert.True(Environment.Is64BitProcess);
        // When
        // Then
        Assert.Equal(72, Marshal.SizeOf<EnumTemplateRecord>());
        Assert.Equal(0, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.ProviderKey)));
        Assert.Equal(8, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.LayerKey)));
        Assert.Equal(24, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.EnumType)));
        Assert.Equal(28, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.Flags)));
        Assert.Equal(32, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.ProviderContextTemplate)));
        Assert.Equal(40, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.ConditionCount)));
        Assert.Equal(48, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.Conditions)));
        Assert.Equal(56, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.ActionMask)));
        Assert.Equal(64, Offset<EnumTemplateRecord>(nameof(EnumTemplateRecord.CalloutKey)));
    }

    // Scenario: RPC-005/S-60 Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-60")]
    public void AddressMaskV4_Is8BytesWithAddress0AndMask4()
    {
        // Given 64비트 프로세스 (fwptypes.h FWP_V4_ADDR_AND_MASK)
        Assert.True(Environment.Is64BitProcess);
        // When
        // Then
        Assert.Equal(8, Marshal.SizeOf<AddressMaskV4>());
        Assert.Equal(0, Offset<AddressMaskV4>(nameof(AddressMaskV4.Address)));
        Assert.Equal(4, Offset<AddressMaskV4>(nameof(AddressMaskV4.Mask)));
    }

    private static Type ValueRecordType => typeof(ValueRecord);

    private static int Offset<T>(string field) => (int)Marshal.OffsetOf<T>(field);
}
