using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>시작 때 읽는 규칙 파일과 .bak의 대역. 바이트와 수정 시각을 시험이 정한다(null이면 파일이 없음). 수정 시각은 규칙의 기본 갱신 시각이 된다.</summary>
public sealed class FixedStartupFiles : IStartupRuleFiles
{
    private readonly byte[]? _file;
    private readonly byte[]? _backup;
    private readonly DateTimeOffset _modified;

    public FixedStartupFiles(byte[]? file, byte[]? backup, DateTimeOffset modified)
    {
        _file = file;
        _backup = backup;
        _modified = modified;
    }

    public RuleFileContent? ReadRulesFile() => _file is null ? null : new RuleFileContent(_file, _modified);

    public RuleFileContent? ReadBackup() => _backup is null ? null : new RuleFileContent(_backup, _modified);

    public RuleFileContent? ReadLastApplied() => null;
}
