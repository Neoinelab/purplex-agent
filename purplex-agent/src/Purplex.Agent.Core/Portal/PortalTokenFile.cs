namespace Purplex.Agent.Core.Portal;

public enum PortalTokenFileState
{
    Decrypted,
    Missing,
    ReadFailed,
    DecryptFailed,
}

/// <summary>토큰 파일을 읽은 결과. 상태마다 쓰는 값이 달라 팩터리로만 만든다(BR-7).</summary>
public sealed record PortalTokenFileRead(PortalTokenFileState State, string? Text = null, string? ExceptionType = null, uint ErrorCode = 0)
{
    public static PortalTokenFileRead Decrypted(string text) => new(PortalTokenFileState.Decrypted, text);

    public static PortalTokenFileRead Missing() => new(PortalTokenFileState.Missing);

    public static PortalTokenFileRead ReadFailed(string exceptionType) => new(PortalTokenFileState.ReadFailed, null, exceptionType);

    public static PortalTokenFileRead DecryptFailed(uint errorCode) => new(PortalTokenFileState.DecryptFailed, null, null, errorCode);
}

/// <summary>토큰 파일 읽기 포트. 구현은 Infrastructure의 DPAPI 어댑터다.</summary>
public interface IPortalTokenFile
{
    PortalTokenFileRead Read();
}
