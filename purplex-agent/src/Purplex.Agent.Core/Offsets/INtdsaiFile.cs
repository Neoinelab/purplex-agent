namespace Purplex.Agent.Core.Offsets;

/// <summary>ntdsai.dll 파일을 읽는 포트. 에이전트는 이 DLL을 자기 프로세스에 로드하지 않고 바이트만 읽는다(BR-7).</summary>
public interface INtdsaiFile
{
    string Path { get; }

    /// <summary>읽지 못하면 IOException 또는 UnauthorizedAccessException.</summary>
    byte[] ReadAllBytes();
}
