using Purplex.Agent.Core.Events;
using Xunit;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>보내기 작업의 기다림이 쌓이지 않는지 확인한다.</summary>
public sealed class WorkWaitsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task 오래_비어_있는_출처의_기다림은_새로_만들지_않는다()
    {
        // 준비: 메모리 큐처럼 매번 깨어나는 출처와 평소의 WAL처럼 깨어나지 않는 출처.
        var busyStarts = 0;
        var quietStarts = 0;
        var quiet = new TaskCompletionSource();
        var waits = new WorkWaits(
            [
                _ =>
                {
                    busyStarts++;
                    return Task.CompletedTask;
                },
                _ =>
                {
                    quietStarts++;
                    return quiet.Task;
                },
            ],
            CancellationToken.None);

        for (var turn = 0; turn < 100; turn++)
        {
            Assert.True(await waits.WaitAnyAsync().WaitAsync(Limit));
        }

        Assert.Equal(100, busyStarts);
        Assert.Equal(1, quietStarts);
    }

    [Fact]
    public async Task 다시_쓰던_기다림이_끝나면_깨어나고_다음에는_새로_기다린다()
    {
        var starts = new List<TaskCompletionSource>();
        var waits = new WorkWaits(
            [
                _ =>
                {
                    starts.Add(new TaskCompletionSource());
                    return starts[^1].Task;
                },
            ],
            CancellationToken.None);

        var first = waits.WaitAnyAsync();
        Assert.False(first.IsCompleted);
        starts[0].SetResult();
        Assert.True(await first.WaitAsync(Limit));

        var second = waits.WaitAnyAsync();
        Assert.False(second.IsCompleted);
        Assert.Equal(2, starts.Count);
        starts[1].SetResult();
        Assert.True(await second.WaitAsync(Limit));
    }

    [Fact]
    public async Task 멈춤_요청이_오면_기다림을_끝내고_거짓을_돌려준다()
    {
        using var stop = new CancellationTokenSource();
        var quiet = new TaskCompletionSource();
        var waits = new WorkWaits([token => quiet.Task.WaitAsync(token)], stop.Token);

        var waiting = waits.WaitAnyAsync();
        await stop.CancelAsync();

        Assert.False(await waiting.WaitAsync(Limit));
    }
}
