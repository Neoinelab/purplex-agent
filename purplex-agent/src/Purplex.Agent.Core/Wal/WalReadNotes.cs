using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Wal;

/// <summary>읽다 만난 문제 하나와 그 세그먼트 파일 이름.</summary>
internal readonly record struct WalReadNote(EventOrigin Channel, string File, WalReadStep Step);

/// <summary>깨진 구간(L506)과 읽을 수 없는 이벤트(L507)를 로그로 남긴다. 시작 확인과 이번 실행의 다시 읽기가 같은 글자를 쓴다.</summary>
internal static class WalReadNotes
{
    public static void Write(IAgentLog log, WalReadNote note)
    {
        var step = note.Step;
        if (step.Kind == WalReadKind.Skipped)
        {
            log.Warning(WalLogText.Skipped(note.Channel, note.File, (step.Offset, step.Count)));
        }
        else if (step.Kind == WalReadKind.Lost && step.Cause is { } cause)
        {
            log.Warning(WalLogText.Unreadable(note.Channel, note.File, cause));
        }
    }
}
