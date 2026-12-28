namespace Purplex.Agent.Core.Offsets;

/// <summary>프로세스에 올라간 DLL의 앞부분 바이트. 읽지 못하면 바이트 대신 오류 코드를 담는다.</summary>
public sealed record LoadedImageHeader(byte[]? Bytes, int ErrorCode);

/// <summary>프로세스가 메모리에 올린 ntdsai.dll의 머리말을 읽는 포트(LDAP-002 BR-100).</summary>
public interface ILoadedImageReader
{
    LoadedImageHeader ReadHeader(int processId);
}
