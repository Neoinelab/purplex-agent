namespace Purplex.Agent.Core.Startup;

/// <summary>표시 파일에서 읽은 바이트와 소유자 확인 결과(BR-45). 파일이 없으면 <see cref="Bytes"/>가 null이다.</summary>
public sealed record MarkerFileRead(byte[]? Bytes, bool OwnerAllowed);

/// <summary>
/// 크래시 방지 표시 파일 포트(BR-41). 권한 설정과 임시 파일 뒤 이름 바꾸기는 구현이 맡고, 해석은 <see cref="CrashMarkerFormat"/>이 한다.
/// 모든 실패는 IOException이다.
/// </summary>
public interface ICrashMarkerFile
{
    string Path { get; }

    MarkerFileRead Read();

    void Write(byte[] bytes);

    /// <summary>파일이 없으면 아무 일도 하지 않는다.</summary>
    void Delete();
}
