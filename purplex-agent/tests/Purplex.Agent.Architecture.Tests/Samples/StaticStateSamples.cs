using System.Collections.Frozen;
using System.Collections.Immutable;

// S-17·S-18 표본: 쓰기 가능한 정적 상태(Breaking)와 불변 정적 멤버(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.StaticState.Breaking
{
    internal static class Holder
    {
        private static readonly List<string> _names = [];
        private static readonly string[] _allowed = ["a"];
        private static int _count;
        [ThreadStatic]
        private static int _slot;

        public static event Action? Changed;

        public static string Mode { get; set; } = "";

        public static int Level { get; private set; }

        public static int Touch()
        {
            _count++;
            _slot++;
            Level = _count;
            _names.Add(Mode);
            Changed?.Invoke();
            return _allowed.Length + _slot;
        }
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.StaticState.Conforming
{
    internal static class Settled
    {
        public const int Limit = 3;
        public static readonly string Name = "purplex";
        public static readonly TimeSpan Period = TimeSpan.FromSeconds(1);
        public static readonly IReadOnlyList<string> Kinds = ["ldap", "rpc"];
        public static readonly FrozenSet<string> Frozen = new[] { "a" }.ToFrozenSet();
        public static readonly ImmutableArray<int> Numbers = [1, 2];

        public static int One => 1;

        public static int Two { get; } = 2;
    }
}
