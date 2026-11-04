// S-15·S-16 표본: IServiceProvider를 받는 자리마다 타입 하나. 컴포지션 루트 대역은 이 이름공간의 Bootstrap이다.
namespace Purplex.Agent.Architecture.Tests.Samples.ServiceLocator
{
    internal sealed class FieldHolder
    {
        private readonly IServiceProvider? _services;

        public FieldHolder(object? seed)
        {
            _services = seed as IServiceProvider;
        }

        public bool HasServices => _services is not null;
    }

    internal sealed class PropertyHolder
    {
        public IServiceProvider? Services { get; init; }
    }

    internal sealed class ConstructorHolder
    {
        public ConstructorHolder(IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(services);
        }
    }

    internal static class MethodHolder
    {
        public static object? Run(IServiceProvider provider) => provider.GetService(typeof(string));
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.Bootstrap
{
    internal sealed class RootRegistrar
    {
        public RootRegistrar(IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(services);
        }
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.Bootstrap.Hosting
{
    internal sealed class HostRegistrar
    {
        public HostRegistrar(IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(services);
        }
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.BootstrapTools
{
    internal sealed class ToolRegistrar
    {
        public ToolRegistrar(IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(services);
        }
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.Workers
{
    internal sealed class PollingWorker
    {
        public PollingWorker(IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(services);
        }
    }
}
