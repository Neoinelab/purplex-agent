namespace Purplex.Agent.Core.Settings;

/// <summary>WAL 폴더 키 검증(PIPE-001 4.7절, BR-72). 허용 문구는 스펙 표의 글자 그대로다.</summary>
internal sealed partial class SettingValueReader
{
    private const string FolderAllowed = "빈 값이 아닌 절대 경로";
    private const string SecondFolderAllowed = "QueueDirectory와 다른 절대 경로";

    public string QueueFolder(string key, string fallback)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (!string.IsNullOrWhiteSpace(value) && Path.IsPathFullyQualified(value))
        {
            return value;
        }

        Reject(key, value, FolderAllowed);
        return fallback;
    }

    /// <summary>두 채널이 한 폴더에 쓰면 세그먼트 번호와 진행 위치가 섞이므로 RpcQueueDirectory는 QueueDirectory와 달라야 한다.</summary>
    public string SecondQueueFolder(string fallback, string firstFolder)
    {
        const string key = SettingKeys.RpcQueueDirectory;
        var present = TryGet(key, out var raw);
        var folder = QueueFolder(key, fallback);
        if (!SameFolder(folder, firstFolder))
        {
            return folder;
        }

        Reject(key, present ? raw : folder, SecondFolderAllowed);
        return fallback;
    }

    private static bool SameFolder(string left, string right) =>
        string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string folder) => Path.GetFullPath(folder).TrimEnd('\\');
}
