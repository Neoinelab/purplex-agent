namespace Purplex.Agent.Core.Portal;

public enum PortalLogSeverity
{
    Debug,
    Information,
    Warning,
}

/// <summary>호출한 쪽이 남길 로그 한 줄(문장은 완성된 글자).</summary>
public sealed record PortalLogEntry(PortalLogSeverity Severity, string Text);
