// S-23·S-24 표본: 밖에서 바꿀 수 있는 콜백(Breaking)과 허용되는 콜백 모양(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.Callbacks.Breaking
{
    internal delegate void SampleHandler(int value);

    internal sealed class Hooks
    {
#pragma warning disable CA1051 // A8이 잡아야 하는 공개 가변 대리자 필드를 일부러 둔다.
        public Action? Raw;
#pragma warning restore CA1051

        public Action? OnChanged { get; set; }

        public Func<int>? Next { get; internal set; }

        public SampleHandler? Handler { get; set; }

        public void Reset() => Raw = null;
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.Callbacks.Conforming
{
    internal sealed class Notifier
    {
        private readonly Action _done;

        public Notifier(Action done, Action fixedAction)
        {
            _done = done;
            Fixed = fixedAction;
        }

        public event Action? Changed;

        public Action? Inner { get; private set; }

        public Action Fixed { get; }

        public void Finish()
        {
            Inner = _done;
            Changed?.Invoke();
            Inner();
        }
    }

    internal sealed record class Strategy
    {
        public Func<int> Pick { get; init; } = static () => 0;
    }
}
