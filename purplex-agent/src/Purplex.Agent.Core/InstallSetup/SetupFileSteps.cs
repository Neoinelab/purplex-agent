namespace Purplex.Agent.Core.InstallSetup;

/// <summary>설정 덮어쓰기 파일, 토큰 파일, 빈 규칙 파일, 인증서 폴더 단계(BR-17~BR-34).</summary>
internal sealed class SetupFileSteps
{
    private readonly SetupPaths _paths;
    private readonly ISetupFiles _files;
    private readonly PortalTokenFileWriter _tokenWriter;

    public SetupFileSteps(SetupPaths paths, ISetupFiles files, PortalTokenFileWriter tokenWriter)
    {
        _paths = paths;
        _files = files;
        _tokenWriter = tokenWriter;
    }

    public SetupStepResult OverrideFile(SetupOptions options)
    {
        try
        {
            _files.ReplaceFile(Path.Combine(_paths.InstallDirectory, SetupOverrideFile.FileName), SetupOverrideFile.Render(options));
            return SetupStepResult.Done(SetupStepNames.OverrideFile);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Failure(SetupStepNames.OverrideFile, exception.Message);
        }
    }

    public SetupStepResult Token(SetupOptions options)
    {
        if (options.PortalToken is null)
        {
            return SetupStepResult.Warning(SetupStepNames.PortalToken, "속성이 비어 있어 기존 파일을 그대로 둡니다");
        }

        try
        {
            _tokenWriter.Write(Path.Combine(_paths.ProgramDataDirectory, ".portal-token"), options.PortalToken);
            return SetupStepResult.Done(SetupStepNames.PortalToken);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            // 예외 메시지에 토큰 조각이 들어갈 수 있어 형식 이름만 남긴다(BR-26).
            return SetupStepResult.Failure(SetupStepNames.PortalToken, exception.GetType().Name);
        }
    }

    public SetupStepResult RuleFiles()
    {
        try
        {
            var rulesDirectory = Path.Combine(_paths.ProgramDataDirectory, "rules");
            _files.EnsureDirectory(rulesDirectory);
            string[] names = [EmptyRuleDocuments.LdapFileName, EmptyRuleDocuments.RpcFileName];
            var created = names.Count(name => _files.CreateIfAbsent(Path.Combine(rulesDirectory, name), EmptyRuleDocuments.For(name)));
            return SetupStepResult.Done(SetupStepNames.RuleFiles, $"만든 파일 {created}개");
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Failure(SetupStepNames.RuleFiles, exception.Message);
        }
    }

    public SetupStepResult CertificateFolder(SetupPlan plan)
    {
        try
        {
            if (plan.CertificateFolderToCreate is { } folder)
            {
                _files.EnsureDirectory(folder);
            }

            return SetupStepResult.Done(SetupStepNames.CertificateFolder);
        }
        catch (Exception exception) when (SetupFailure.IsReportable(exception))
        {
            return SetupStepResult.Failure(SetupStepNames.CertificateFolder, exception.Message);
        }
    }
}
