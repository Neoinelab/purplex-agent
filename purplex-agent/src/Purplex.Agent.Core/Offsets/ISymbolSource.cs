namespace Purplex.Agent.Core.Offsets;

/// <summary>심볼 세션을 여는 포트. DbgHelp 호출과 제한 시간(BR-17, BR-18)은 어댑터가 지킨다.</summary>
public interface ISymbolSource
{
    ISymbolSession Open(SymbolSessionRequest request);
}

/// <summary>심볼 조회 한 번에 필요한 입력. 심볼 경로는 설정값을 글자 그대로 넘긴다(BR-13).</summary>
public sealed record SymbolSessionRequest(string SearchPath, string ImagePath);

/// <summary>열려 있는 심볼 세션. 찾지 못하면 null.</summary>
public interface ISymbolSession : IDisposable
{
    uint? Find(string decoratedName);
}
