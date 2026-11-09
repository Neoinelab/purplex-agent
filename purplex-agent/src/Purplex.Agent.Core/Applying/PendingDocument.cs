using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Applying;

/// <summary>DLL의 적용 보고를 기다리는 문서. 하나만 둔다(BR-65).</summary>
public sealed record PendingDocument(ulong Sequence, HookDocument Document, ApplyOrigin Origin);
