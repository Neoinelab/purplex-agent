using System.Text;
using Purplex.Agent.Core.InstallSetup;

namespace Purplex.Agent.Core.Uninstall;

/// <summary>
/// 다시 설치할 때 이전 데이터를 지우는 clean-data 명령(INS-002 BR-64). 이번 설치가 방금 놓은 예시 규칙과 인증서만 남긴다.
/// 설치 프로그램(SYSTEM)만 실행한다.
/// </summary>
public sealed class CleanInstallRunner
{
    private const string LocalSystemSid = "S-1-5-18";
    private const string LogName = "clean-data.log";

    private readonly SetupPaths _paths;
    private readonly UninstallPorts _ports;

    public CleanInstallRunner(SetupPaths paths, UninstallPorts ports)
    {
        _paths = paths;
        _ports = ports;
    }

    public UninstallOutcome Run(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0 || _ports.Account.Sid != LocalSystemSid)
        {
            return UninstallOutcome.UsageError("사용 오류: clean-data는 설치 프로그램만 실행합니다");
        }

        var root = _paths.ProgramDataDirectory;
        var state = _ports.Data.Security.Inspect(root);
        if (state.Kind == SetupFolderKind.Missing)
        {
            return new UninstallOutcome(0, ["완료: 데이터 정리 (데이터 폴더가 없습니다)"], []);
        }

        if (SetupFolderRefusal.ReasonFor(state) is { } refusal)
        {
            return new UninstallOutcome(1, [$"경고: 데이터 정리 ({refusal})"], []);
        }

        // 기본 certs 폴더의 인증서 3개도 이번 설치가 방금 놓은 파일이라 남긴다. 이 명령은 파일 복사 뒤에 돈다.
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(root, "rules", "samples"), Path.Combine(root, "certs") };
        var report = new DataFolderSweep(_ports.Data.Entries, root, kept).Run();
        var code = report.Failures.Count == 0 ? 0 : 1;
        List<string> lines =
        [
            code == 0 ? $"완료: 데이터 정리 (지운 항목 {report.Deleted}개)" : $"경고: 데이터 정리 (지우지 못한 항목 {report.Failures.Count}개)",
            .. report.Failures,
            $"종료 코드 {code}",
        ];
        TryWriteLog(lines);
        return new UninstallOutcome(code, lines, []);
    }

    // 기록을 못 써도 정리 결과는 바꾸지 않는다.
    private void TryWriteLog(IReadOnlyList<string> lines)
    {
        try
        {
            _ports.Data.Files.ReplaceFile(Path.Combine(_paths.ProgramDataDirectory, LogName), Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
        }
    }
}
