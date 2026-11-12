using System.Diagnostics.CodeAnalysis;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>Windows 필터 엔진 연산 실패 하나. 단계와 Windows 오류 코드.</summary>
public readonly record struct EngineFailure(PlatformFilterStep Step, uint ErrorCode);

/// <summary>엔진 연산 결과. 성공이면 값, 실패면 <see cref="Failure"/>가 있다.</summary>
[SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "RPC-005 테스트 계약이 EngineResult<T>.Ok·Fail 모양을 정했다.")]
public sealed record EngineResult<T>
{
    private EngineResult(T? value, EngineFailure? failure)
    {
        Value = value;
        Failure = failure;
    }

    public T? Value { get; }

    public EngineFailure? Failure { get; }

    public bool Succeeded => Failure is null;

    public static EngineResult<T> Ok(T value) => new(value, null);

    public static EngineResult<T> Fail(EngineFailure failure) => new(default, failure);
}

/// <summary>opnum 판별 결과. 받지 않으면 <paramref name="RejectionCode"/>에 Windows 거부 코드가 있고, 받으면 0이다.</summary>
public sealed record OpnumProbeResult(bool Accepted, uint RejectionCode);

/// <summary>지운 또는 읽은 우리 필터 수.</summary>
public sealed record EngineCounts(int Decision, int Audit);

/// <summary>모두 지우기 결과. 하위 계층·공급자는 있어서 지웠으면 참이다.</summary>
public sealed record EngineRemoval(EngineCounts Counts, bool SublayerRemoved, bool ProviderRemoved);

/// <summary>Windows에서 읽은 우리 필터 하나.</summary>
public sealed record EngineFilter(
    Guid Key,
    PlatformFilterAction Action,
    ulong Weight,
    IReadOnlyList<WindowsCondition> Conditions,
    string DisplayName,
    string Description,
    ulong RawContext);

/// <summary>Windows에서 읽은 우리 객체들. 필터 목록은 가중치 큰 순이다.</summary>
public sealed record EngineSnapshot(
    bool ProviderExists,
    bool SublayerExists,
    IReadOnlyList<EngineFilter> Decisions,
    IReadOnlyList<EngineFilter> Audits);
