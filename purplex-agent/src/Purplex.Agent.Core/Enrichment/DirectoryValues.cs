using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Enrichment;

/// <summary>AD 보강 값(PIPE-001 BR-50·BR-55). ChildCount는 delete에만 있고 1000까지다.</summary>
public sealed record DirectoryDetails(string ObjectType, int? ChildCount);

/// <summary>AD 조회 요청 하나. CountChildren은 delete일 때만 참이다(BR-49).</summary>
public sealed record DirectoryQuery(string Dn, bool CountChildren);

/// <summary>Found가 false면 "객체 없음"(noSuchObject). ChildCount는 조회가 센 수 그대로이고 Core가 1000으로 자른다.</summary>
public sealed record DirectoryAnswer(bool Found, IReadOnlyList<string> ObjectClasses, int ChildCount)
{
    public static DirectoryAnswer Missing { get; } = new(false, [], 0);
}

/// <summary>보강기의 로그와 조회 상한·쉼·기억 시간을 재는 시계.</summary>
public sealed record EnricherReporting(IAgentLog Log, TimeProvider Clock);
