namespace Purplex.Agent.Core.Applying;

public enum ApplyResult
{
    None,
    Confirmed,
    Mismatch,
    Rejected,
    TimedOut,
    LateConfirmationRewritten,
}
