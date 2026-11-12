namespace Purplex.Agent.Service;

/// <summary>운영자·스크립트가 읽는 종료 코드(스펙 4.4절).</summary>
public static class ExitCodes
{
    public const int Success = 0;
    public const int Rejected = 1;
    public const int SettingsError = 1;
    public const int UsageError = 2;
    public const int RulesLibraryError = 3;
    public const int PlatformFilterError = 4;
}
