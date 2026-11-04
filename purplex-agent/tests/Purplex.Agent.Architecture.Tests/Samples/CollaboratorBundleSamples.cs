// S-29·S-30 표본: 협력자를 모두 든 묶음 클래스(Breaking)와 허용되는 매개변수 모양(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.CollaboratorBundles.Breaking
{
    internal interface IAlphaPort;

    internal interface IBetaPort;

    internal interface IGammaPort;

    internal sealed class Everything
    {
        public IAlphaPort? Alpha { get; init; }

        public IBetaPort? Beta { get; init; }

        public IGammaPort? Gamma { get; init; }

        public TimeProvider? Clock { get; init; }
    }

    internal sealed class Stage
    {
        public Stage(Everything everything)
        {
            ArgumentNullException.ThrowIfNull(everything);
        }
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.CollaboratorBundles.Conforming
{
    internal interface IOnePort;

    internal interface ITwoPort;

    internal interface IThreePort;

    internal sealed record class Ports(IOnePort One, ITwoPort Two, IThreePort Three, IOnePort Four, ITwoPort Five, IThreePort Six);

    internal sealed class Few
    {
        public IOnePort? One { get; init; }

        public ITwoPort? Two { get; init; }

        public IThreePort? Three { get; init; }
    }

    internal sealed class Opts
    {
        public string Name { get; init; } = "";

        public string Path { get; init; } = "";

        public string Host { get; init; } = "";

        public int Port { get; init; }

        public int Retries { get; init; }

        public int Limit { get; init; }

        public TimeSpan Timeout { get; init; }

        public TimeSpan Period { get; init; }

        public TimeSpan Delay { get; init; }

        public TimeSpan Grace { get; init; }
    }

    internal sealed class Lists
    {
        public IReadOnlyList<string> A { get; init; } = [];

        public IReadOnlyList<string> B { get; init; } = [];

        public IReadOnlyList<string> C { get; init; } = [];

        public IReadOnlyList<string> D { get; init; } = [];

        public IReadOnlyList<string> E { get; init; } = [];
    }

    internal sealed class Stage
    {
        public Stage(Ports ports, Few few)
        {
            ArgumentNullException.ThrowIfNull(ports);
            ArgumentNullException.ThrowIfNull(few);
        }

        public Stage(Opts opts, Lists lists)
        {
            ArgumentNullException.ThrowIfNull(opts);
            ArgumentNullException.ThrowIfNull(lists);
        }
    }
}
