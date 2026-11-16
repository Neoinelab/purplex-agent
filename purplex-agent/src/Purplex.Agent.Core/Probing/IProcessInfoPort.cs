using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Probing;

/// <summary>프로세스 목록의 한 줄. 이름은 프로세스를 열지 못해도 있다(RPC-002 BR-1).</summary>
public sealed record ProcessEntry(int ProcessId, string ImageName);

/// <summary>프로세스 목록 읽기 결과. <see cref="ErrorCode"/> 0이 성공이고, 실패면 <see cref="Entries"/>가 null이다.</summary>
public sealed record ProcessListing(IReadOnlyList<ProcessEntry>? Entries, int ErrorCode);

/// <summary>
/// 프로세스 하나의 정보. 읽지 못한 값은 null(모름)이다. 조사 중 프로세스가 끝났으면 <see cref="Exists"/>가 false다(BR-4).
/// </summary>
public sealed record ProcessDetail
{
    public static ProcessDetail Gone { get; } = new() { Exists = false };

    public bool Exists { get; init; } = true;

    public string? ImagePath { get; init; }

    public bool? IsProtected { get; init; }

    public bool? IsWow64 { get; init; }

    public long? CreationTime { get; init; }

    public bool? CanReceiveRules { get; init; }

    public ModuleList Modules { get; init; } = new(null, 0);
}

/// <summary>주입 조사가 프로세스 정보를 읽는 포트. 구현은 읽기만 하고 판단하지 않는다(RPC-002 3.1절, 5절).</summary>
public interface IProcessInfoPort
{
    ProcessListing ListProcesses(CancellationToken cancellationToken);

    ProcessDetail ReadDetail(int processId, CancellationToken cancellationToken);
}
