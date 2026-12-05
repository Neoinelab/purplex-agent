namespace Purplex.Agent.Core.Uninstall;

/// <summary>500밀리초마다 확인하고 30초에서 그만둔다(INS-003 BR-15·BR-24). 첫 확인은 부르는 쪽이 이미 한 상태다.</summary>
internal static class HalfSecondPoll
{
    // 시각을 빼서 재지 않고 횟수를 세면 서버 시각이 바뀌어도 기다림에 상한이 있다.
    private const int Attempts = 60;
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    public static async Task<bool> UntilAsync(Func<bool> reached, TimeProvider clock, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            await Task.Delay(Interval, clock, cancellationToken).ConfigureAwait(false);
            if (reached())
            {
                return true;
            }
        }

        return false;
    }
}
