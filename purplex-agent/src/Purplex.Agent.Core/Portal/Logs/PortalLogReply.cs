namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>응답 payload 글자들(보낼 순서)과 남길 로그.</summary>
public sealed record PortalLogReply(IReadOnlyList<string> Payloads, IReadOnlyList<PortalLogEntry> Logs);
