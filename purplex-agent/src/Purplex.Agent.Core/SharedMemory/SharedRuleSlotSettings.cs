namespace Purplex.Agent.Core.SharedMemory;

/// <summary>칸 정보에 함께 적어 DLL에 넘기는 설정 값.</summary>
public sealed record SharedRuleSlotSettings(int CheckIntervalSec, int EventQueueMaxLines);
