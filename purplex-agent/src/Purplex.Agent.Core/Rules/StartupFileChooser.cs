namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 파일 하나로 문서를 만들어 본 결과. <see cref="Quiet"/>이면 거부 오류를 로그 문장으로 남기지 않는다.</summary>
internal sealed record DocumentAttempt<TDocument>(TDocument? Document, IReadOnlyList<string> Errors, bool Quiet)
    where TDocument : class;

/// <summary>고른 결과. 문서가 null이면 빈 규칙마저 만들지 못한 것이다.</summary>
internal sealed record ChosenFile<TDocument>(StartupRuleSource Source, string? Reason, TDocument? Document)
    where TDocument : class
{
    public IReadOnlyList<string> Rejections { get; init; } = [];

    public ReadOnlyMemory<byte>? FileBytes { get; init; }
}

/// <summary>.bak 규칙과 빈 규칙으로 시작했다는 사유 문구. LDAP과 RPC가 앞머리만 다르다.</summary>
internal sealed record StartupReasonTexts(string Backup, string Empty);

/// <summary>
/// 시작 때 규칙 파일, .bak, 빈 규칙 순서로 고른다. 파일이 없으면 빈 규칙이고 사유가 없다.
/// 파일이 깨졌으면 .bak으로, .bak도 안 되면 빈 규칙으로 시작하며 사유를 남긴다. 파일은 고치거나 다시 쓰지 않는다.
/// 문서를 만드는 규칙은 호출한 쪽(LDAP은 후킹 문서, RPC는 RPC 문서)이 넘긴다.
/// </summary>
internal sealed class StartupFileChooser<TDocument>
    where TDocument : class
{
    private const string RulesFileLabel = "규칙 파일";
    private const string BackupLabel = ".bak 파일";

    private readonly IStartupRuleFiles _files;
    private readonly Func<RuleFileContent, DocumentAttempt<TDocument>> _build;
    private readonly StartupReasonTexts _texts;

    public StartupFileChooser(IStartupRuleFiles files, Func<RuleFileContent, DocumentAttempt<TDocument>> build, StartupReasonTexts texts)
    {
        _files = files;
        _build = build;
        _texts = texts;
    }

    /// <summary>문서를 만들 수 없을 때도 규칙 파일의 거부 오류는 남기고 싶을 때 쓴다.</summary>
    public IReadOnlyList<string> RulesFileRejections()
    {
        var rejections = new List<string>();
        TryDocument(_files.ReadRulesFile, RulesFileLabel, rejections);
        return rejections;
    }

    public ChosenFile<TDocument> Choose(TDocument? emptyDocument)
    {
        var rejections = new List<string>();
        var file = TryDocument(_files.ReadRulesFile, RulesFileLabel, rejections);
        if (file.Document is not null)
        {
            return new ChosenFile<TDocument>(StartupRuleSource.RulesFile, null, file.Document)
            {
                Rejections = rejections,
                FileBytes = file.Content!.Bytes,
            };
        }

        if (!file.Failed)
        {
            return Empty(null, emptyDocument, rejections);
        }

        var backup = TryDocument(_files.ReadBackup, BackupLabel, rejections);
        return backup.Document is null
            ? Empty(_texts.Empty, emptyDocument, rejections)
            : new ChosenFile<TDocument>(StartupRuleSource.Backup, _texts.Backup, backup.Document) { Rejections = rejections };
    }

    private Attempt TryDocument(Func<RuleFileContent?> read, string label, List<string> rejections)
    {
        RuleFileContent? content;
        try
        {
            content = read();
        }
        catch (IOException exception)
        {
            rejections.Add($"시작 때 {label}을 읽지 못했습니다: {exception.Message}");
            return new Attempt(null, null, true);
        }

        if (content is null)
        {
            return new Attempt(null, null, false);
        }

        var outcome = _build(content);
        if (outcome.Document is null && !outcome.Quiet)
        {
            rejections.AddRange(outcome.Errors.Select(error => $"시작 때 {label}을 거부했습니다: {error}"));
        }

        return new Attempt(content, outcome.Document, outcome.Document is null);
    }

    private static ChosenFile<TDocument> Empty(string? reason, TDocument? document, List<string> rejections) =>
        new(StartupRuleSource.Empty, reason, document) { Rejections = rejections };

    /// <summary>읽고 문서로 만들어 본 결과. <see cref="Failed"/>는 읽지 못했거나 거부된 경우다(파일이 없으면 false).</summary>
    private sealed record Attempt(RuleFileContent? Content, TDocument? Document, bool Failed);
}
