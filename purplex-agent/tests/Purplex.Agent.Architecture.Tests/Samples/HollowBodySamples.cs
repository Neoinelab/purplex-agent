// S-27·S-28 표본: 할 일 없는 인터페이스 구현(Breaking)과 허용되는 구현(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.HollowBodies.Breaking
{
    internal interface IWorker
    {
        void Stop();

        Task FlushAsync();

        int Count();
    }

    internal sealed class IdleWorker : IWorker
    {
        public void Stop()
        {
        }

        public Task FlushAsync() => Task.CompletedTask;

        public int Count() => throw new NotImplementedException("나중에");
    }

    internal sealed class QuietWorker : IWorker
    {
        private int _flushes;

        void IWorker.Stop()
        {
        }

        public Task FlushAsync()
        {
            _flushes++;
            return Task.CompletedTask;
        }

        public int Count()
        {
            return _flushes;
        }
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.HollowBodies.Conforming
{
    internal interface ICounter
    {
        void Add();
    }

    internal sealed class Tally : ICounter, IDisposable
    {
        private int _total;

        public int Total => _total;

        public void Add()
        {
            _total++;
        }

        public void Dispose()
        {
        }
    }

    internal abstract class CounterBase : ICounter
    {
        public virtual void Add()
        {
        }
    }
}

// Debug 빌드는 블록 본문의 return을 "지역 변수 저장 → 분기 → 다시 적재"로 만든다. 그 모양도 빈 본문으로 봐야 한다.
namespace Purplex.Agent.Architecture.Tests.Samples.HollowBodies.BlockBodies
{
    internal interface IFlusher
    {
        Task FlushAsync();

        int Count();
    }

    internal sealed class BlockFlusher : IFlusher
    {
        public Task FlushAsync()
        {
            return Task.CompletedTask;
        }

        public int Count()
        {
            throw new NotImplementedException();
        }
    }
}
