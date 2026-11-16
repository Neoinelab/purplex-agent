namespace Purplex.Agent.Core.Probing;

/// <summary>조사의 기준: 조사하는 프로세스 자신과 "우리 DLL"의 파일 이름(RPC-002 BR-2, BR-3).</summary>
public sealed record ScanTarget(int SelfProcessId, string? SelfImagePath, string OurDllName)
{
    public bool IncludesProcess(int processId) => processId is not (0 or 4) && processId != SelfProcessId;

    public bool IsSelfImage(string? path) => SelfImagePath is not null && path is not null &&
        string.Equals(SelfImagePath, path, StringComparison.OrdinalIgnoreCase);

    /// <summary>설정 파일을 읽지 않는 <c>injection</c> 명령은 설치 기본 파일 이름으로 본다(BR-38).</summary>
    public const string DefaultDllName = "purplex-rpc.dll";

    /// <summary>조사 작업은 <c>RpcHookDllPath</c>의 파일 이름을 따른다. 폴더는 쓰지 않는다.</summary>
    public static ScanTarget FromHookPath(string dllPath, int selfProcessId, string? selfImagePath) =>
        new(selfProcessId, selfImagePath, Path.GetFileName(dllPath));

    public static ScanTarget ForCommand(int selfProcessId, string? selfImagePath) =>
        new(selfProcessId, selfImagePath, DefaultDllName);
}
