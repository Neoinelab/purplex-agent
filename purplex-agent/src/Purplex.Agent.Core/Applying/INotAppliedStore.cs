namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 되돌린 뒤의 미적용 기록을 다음 실행까지 남기는 포트(PORTAL-004 BR-29~BR-33).
/// 구현은 읽기·쓰기 실패를 경고 로그로만 남기고 예외를 밖으로 내지 않는다. 적용 추적기가 잠금 안에서 부르기 때문이다.
/// </summary>
public interface INotAppliedStore
{
    /// <summary>저장한 기록. 없거나 읽을 수 없으면 null.</summary>
    NotAppliedRecord? Load();

    void Save(NotAppliedRecord record);

    /// <summary>기록을 지운다. 저장한 기록이 없으면 아무것도 하지 않는다.</summary>
    void Clear();
}
