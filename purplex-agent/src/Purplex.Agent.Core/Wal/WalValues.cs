using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>진행 위치: 세그먼트 번호와 그 파일 안의 바이트 위치(머리말 16바이트 포함, PIPE-001 4.4절).</summary>
public readonly record struct WalPosition(long Segment, long Offset);

/// <summary>다시 보낼 WAL 이벤트 하나와 그 이벤트 마지막 레코드 뒤의 위치.</summary>
public sealed record WalItem(NormalizedEvent Event, WalPosition End);

/// <summary>WAL 문서 읽기 결과. Failure는 L507 원인 글자이고, 읽었으면 null이다.</summary>
public sealed record WalDocumentRead(NormalizedEvent? Event, string? Failure);
