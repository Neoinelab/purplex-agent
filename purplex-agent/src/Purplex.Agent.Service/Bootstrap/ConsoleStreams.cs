namespace Purplex.Agent.Service.Bootstrap;

/// <summary>표준 출력·오류. Console 전역을 쓰지 않고 주입해 병렬 테스트가 서로 섞이지 않게 한다.</summary>
public sealed record ConsoleStreams
{
    public required TextWriter Output { get; init; }

    public required TextWriter Error { get; init; }
}
