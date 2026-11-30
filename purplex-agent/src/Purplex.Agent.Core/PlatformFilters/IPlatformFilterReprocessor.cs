namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>RPC-005 BR-21 표의 결과. 앞 셋과 ClearedFileMissing·ClearedNoRules는 성공(M2), 나머지 넷은 실패(M13)이다.</summary>
public enum PlatformFilterReprocessKind
{
    AllCreated,
    PartiallyCreated,
    ClearedFileMissing,
    ClearedNoRules,
    FileUnreadable,
    ValidationFailed,
    ApplyFailed,
    ClearFailed,
}

/// <summary>Reason은 실패 네 가지에서 그 순간 켜진 R1~R4 상태 사유의 글자 전체이다. 성공이면 null이다.</summary>
public sealed record PlatformFilterReprocessResult(PlatformFilterReprocessKind Kind, string? Reason);

/// <summary>RPC 배포 뒤 내장 필터 파일을 한 번 다시 처리하는 포트(RPC-005 BR-28·BR-17). 마지막 처리 바이트와 같아도 건너뛰지 않는다.</summary>
public interface IPlatformFilterReprocessor
{
    PlatformFilterReprocessResult Reprocess();
}
