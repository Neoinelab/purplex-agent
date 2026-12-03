namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup 인수를 검증해 옵션과 실행 단계를 만든다. 파일·콘솔을 건드리지 않는다.</summary>
public static class SetupPlanner
{
    private const string CertificateFolderName = "certs";

    public static SetupPlan Plan(IReadOnlyList<string> arguments, SetupPaths paths)
    {
        var split = SetupArguments.Split(arguments);
        if (split.Values is null)
        {
            return SetupPlan.Usage(split.UsageLine ?? string.Empty);
        }

        var checker = new SetupValueChecker(split.Values);
        var url = checker.Url();
        var mode = checker.Mode();
        var profile = checker.Profile();
        var agentId = checker.AgentId();
        var useTls = checker.Switch(SetupPropertyNames.UseTls);
        var grpcTls = checker.Switch(SetupPropertyNames.GrpcTls);
        var givenCertificates = checker.CertificateDirectory();
        var offsets = checker.OffsetExtraction();
        var token = checker.Token();
        if (checker.Errors.Count > 0)
        {
            return SetupPlan.Invalid(checker.Errors);
        }

        var defaultCertificates = Path.Combine(paths.ProgramDataDirectory, CertificateFolderName);
        var options = new SetupOptions
        {
            ServerPortalUrl = url,
            ProtectionMode = mode,
            AgentProfile = profile,
            AgentId = agentId,
            UseTls = useTls,
            GrpcTls = grpcTls,
            CertificateDirectory = givenCertificates ?? defaultCertificates,
            RunOffsetExtraction = offsets,
            PortalToken = token,
        };
        return new SetupPlan
        {
            ExitCode = 0,
            Options = options,
            Steps = SetupStepNames.For(offsets),
            CertificateFolderToCreate = givenCertificates is null ? defaultCertificates : null,
        };
    }
}
