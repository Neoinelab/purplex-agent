namespace Purplex.Agent.Core.Events;

/// <summary>DLL의 보호 시작·해제 보고를 받는 곳. 대기 판단과 크래시 방지 표시의 10분 재기가 이 알림을 따른다.</summary>
public interface IProtectionEventSink
{
    void OnProtectionAdded();

    void OnProtectionRemoved(string reason);
}
