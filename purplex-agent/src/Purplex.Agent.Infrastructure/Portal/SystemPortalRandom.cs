using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>재연결 대기의 무작위 폭에 쓰는 난수. 보안 용도가 아니다.</summary>
public sealed class SystemPortalRandom : IPortalRandom
{
    public double Next() => Random.Shared.NextDouble();
}
