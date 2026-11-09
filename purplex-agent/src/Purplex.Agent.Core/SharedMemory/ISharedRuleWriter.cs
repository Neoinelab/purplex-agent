namespace Purplex.Agent.Core.SharedMemory;

public interface ISharedRuleWriter
{
    SharedRuleWriteResult Write(ReadOnlySpan<byte> document);
}
