namespace Purplex.Agent.Core.Events;

/// <summary>RPC DLL이 보낸 적용 보고(config_updated, config_rejected)와 보호 해제를 받는 입구. 상태를 보여 주는 데만 쓰고 규칙은 바꾸지 않는다.</summary>
public interface IRpcReportHandler
{
    void HandleReport(RpcEventEntry entry);
}
