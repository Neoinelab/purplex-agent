namespace Purplex.Agent.Communication.Channels;

/// <summary>확인할 객체의 이름과 종류. 오류 문구에 이름을, 읽기 권한 값에 종류를 쓴다.</summary>
internal sealed record ChannelObjectTarget(string Name, ChannelObjectKind Kind);
