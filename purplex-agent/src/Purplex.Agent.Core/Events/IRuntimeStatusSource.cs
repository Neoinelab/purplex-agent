namespace Purplex.Agent.Core.Events;

public interface IRuntimeStatusSource
{
    StatusAttachment Current();
}
