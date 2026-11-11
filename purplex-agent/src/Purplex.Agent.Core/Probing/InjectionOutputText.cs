using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary><c>injection</c> 명령의 출력 글자(RPC-002 4.2절). 줄 끝은 콘솔 기본이 아니라 LF다.</summary>
public static class InjectionOutputText
{
    public static string Format(ScanResult result)
    {
        if (!result.Succeeded)
        {
            return $"injection-error: {result.FailureReason}\n";
        }

        var text = new StringBuilder(Summary(result));
        AppendLines(text, "missing", result.Of(ProcessClass.Missing));
        AppendLines(text, "protected", result.Of(ProcessClass.Protected));
        return text.ToString();
    }

    private static string Summary(ScanResult result) =>
        $"injection: injected={Count(result, ProcessClass.Injected)} missing={Count(result, ProcessClass.Missing)} " +
        $"protected={Count(result, ProcessClass.Protected)} wow64={Count(result, ProcessClass.Wow64)} unreadable={Count(result, ProcessClass.Unreadable)}\n";

    private static string Count(ScanResult result, ProcessClass kind) => result.CountOf(kind).ToString(CultureInfo.InvariantCulture);

    private static void AppendLines(StringBuilder text, string label, IReadOnlyList<RpcProcess> processes)
    {
        foreach (var process in processes)
        {
            var name = process.Name.Length == 0 ? "?" : process.Name;
            text.Append(CultureInfo.InvariantCulture, $"{label}: {process.ProcessId} {name}\n");
        }
    }
}
