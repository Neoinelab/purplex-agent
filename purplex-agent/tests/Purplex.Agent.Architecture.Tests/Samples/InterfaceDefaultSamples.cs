// S-25·S-26 표본: 인터페이스에 구현이 들어간 경우(Breaking)와 계약만 둔 경우(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.InterfaceDefaults.Breaking
{
    internal interface IDefaults
    {
        string Name => "x";

        static int Make() => 0;

        int F() => 1;
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.InterfaceDefaults.Conforming
{
    internal interface IContract<TSelf>
        where TSelf : IContract<TSelf>
    {
        const int Limit = 3;

        event EventHandler? Changed;

        int Size { get; }

        static abstract TSelf Create();

        int Measure();
    }
}
