// S-20·S-21 표본: 만든 뒤 바뀔 수 있는 record(Breaking)와 불변 record·일반 클래스(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.RecordMutability.Breaking
{
    internal sealed record class Loose
    {
        public int A { get; set; }
    }

    internal sealed record class Hidden
    {
        public int B { get; private set; }

        public void Raise() => B++;
    }

    internal record struct Point(int X, int Y);

    internal sealed record class Open
    {
#pragma warning disable CA1051 // A6가 잡아야 하는 가변 공개 필드를 일부러 둔다.
        public int C;
#pragma warning restore CA1051

        public void Bump() => C++;
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.RecordMutability.Conforming
{
    internal sealed record class Positional(int A, string B);

    internal sealed record class InitOnly
    {
        public int A { get; init; }
    }

    internal sealed record class GetOnly
    {
        public GetOnly(int a)
        {
            A = a;
        }

        public int A { get; }
    }

    internal readonly record struct Frozen(int X, int Y);

    internal sealed class BindingOptions
    {
        public int Port { get; set; }
    }
}
