using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Service.Portal;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 처리 수·유실 수·대기 수의 원천을 켜진 보호의 부품에서만 모은다(PORTAL-001 BR-50~BR-54).
/// 켜지지 않은 보호의 부품은 등록되어 있지 않아 0으로 센다. 유실 수는 다섯 가지의 합이다(BR-52).
/// </summary>
public static class PortalTotalsWiring
{
    public static void AddTotals(IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var ldap = LdapTotals.From(provider);
            var rpc = RpcTotals.From(provider);
            var queue = provider.GetService<EventMemoryQueue>();
            var consumer = provider.GetService<EventConsumer>();
            return new PortalEventTotals(
                () => ldap.Processed() + rpc.Processed(),
                () => ldap.Lost() + rpc.Lost() + (queue?.DroppedCount ?? 0) + (consumer?.FailedCount ?? 0),
                () => queue?.Count ?? 0);
        });
    }

    private sealed record LdapTotals(RuntimeCounters? Counters, ReceiveBuffer? Buffer, LdapEventLineReader? Reader, EventThrottle? Throttle)
    {
        public static LdapTotals From(IServiceProvider provider) => new(
            provider.GetService<RuntimeCounters>(),
            provider.GetService<ReceiveBuffer>(),
            provider.GetService<LdapEventLineReader>(),
            provider.GetService<EventThrottle>());

        public long Processed() => Counters?.Processed ?? 0;

        public long Lost() => (Buffer?.DroppedCount ?? 0) + (Reader?.FailedCount ?? 0) + (Throttle?.FailedCount ?? 0);
    }

    private sealed record RpcTotals(RuntimeCounters? Counters, RpcEventIntake? Intake, EventThrottle? Throttle)
    {
        public static RpcTotals From(IServiceProvider provider) => new(
            provider.GetKeyedService<RuntimeCounters>(RpcChannelWiring.ServiceKey),
            provider.GetService<RpcEventIntake>(),
            provider.GetKeyedService<EventThrottle>(RpcChannelWiring.ServiceKey));

        public long Processed() => Counters?.Processed ?? 0;

        public long Lost() => (Intake?.FailedCount ?? 0) + (Throttle?.FailedCount ?? 0);
    }
}
