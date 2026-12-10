using System.ComponentModel;
using System.Text;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>set-token 명령: 토큰 파일만 바꾸고 서비스를 다시 시작한다(INS-002 BR-60·BR-61). 토큰 값은 어떤 줄에도 싣지 않는다.</summary>
public sealed class TokenChangeRunner
{
    private const string ArgumentPrefix = SetupPropertyNames.PortalToken + "=";
    private const string RestartStep = "서비스 다시 시작";
    private const int FailureCode = 3;

    private readonly SetupPaths _paths;
    private readonly PortalTokenFileWriter _writer;
    private readonly ISetupFiles _files;
    private readonly IAgentServiceRestarter _service;

    public TokenChangeRunner(SetupPaths paths, SetupPorts ports, IAgentServiceRestarter service)
    {
        _paths = paths;
        _writer = new PortalTokenFileWriter(ports.Protector, ports.Files);
        _files = ports.Files;
        _service = service;
    }

    public SetupOutcome Run(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1 || !arguments[0].StartsWith(ArgumentPrefix, StringComparison.Ordinal))
        {
            return SetupOutcome.UsageError(["사용법: purplex-agent set-token PORTAL_TOKEN=<값>"]);
        }

        var token = PortalTokenParser.Parse(arguments[0][ArgumentPrefix.Length..]);
        if (token is null)
        {
            return new SetupOutcome(1, [], [SettingsMessages.Invalid(SetupPropertyNames.PortalToken, "(숨김)", "공백·제어 문자가 없는 글자")]);
        }

        var lines = new List<string>();
        var code = Apply(token.Reveal(), lines);
        lines.Add($"종료 코드 {code}");
        WriteLog(lines);
        return new SetupOutcome(code, lines, []);
    }

    private int Apply(string token, List<string> lines)
    {
        try
        {
            _writer.Write(Path.Combine(_paths.ProgramDataDirectory, ".portal-token"), token);
            lines.Add($"완료: {SetupStepNames.PortalToken}");
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            lines.Add($"실패: {SetupStepNames.PortalToken} ({exception.GetType().Name})");
            return FailureCode;
        }

        try
        {
            lines.Add(_service.Restart() == ServiceRestartResult.Restarted
                ? $"완료: {RestartStep}"
                : $"경고: {RestartStep} (서비스가 돌고 있지 않습니다)");
            return 0;
        }
        catch (Exception exception) when (exception is Win32Exception or TimeoutException)
        {
            lines.Add($"실패: {RestartStep} ({exception.Message})");
            return FailureCode;
        }
    }

    // 기록을 못 써도 토큰 변경의 결과는 바꾸지 않는다.
    private void WriteLog(IReadOnlyList<string> lines)
    {
        try
        {
            _files.ReplaceFile(Path.Combine(_paths.ProgramDataDirectory, "token-change.log"), Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
        }
    }
}
