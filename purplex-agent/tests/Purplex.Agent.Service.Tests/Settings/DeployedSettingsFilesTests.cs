using System.Text.Json;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Settings;

public sealed class DeployedSettingsFilesTests
{
    private static readonly string[] ForbiddenFragments = ["://", ".crt", ".key", ".pfx", ".pem"];

    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Scenario: AGT-001/S-25 배포하는 설정 파일에는 고객 값이 없고 프로필 파일은 MetricsPort만 바꾼다
    [Theory]
    [Trait("Scenario", "AGT-001/S-25")]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Local.json")]
    [InlineData("appsettings.Dev.json")]
    [InlineData("appsettings.Production.json")]
    public void DeployedFile_HasNoUrlOrCertificateFileName(string fileName)
    {
        var text = File.ReadAllText(DeployedSettings.PathOf(fileName));

        Assert.All(ForbiddenFragments, fragment => Assert.DoesNotContain(fragment, text, StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: AGT-001/S-25 배포하는 설정 파일에는 고객 값이 없고 프로필 파일은 MetricsPort만 바꾼다
    [Fact]
    [Trait("Scenario", "AGT-001/S-25")]
    public void BaseFile_HasOnlyAnAgentSectionWithoutValues()
    {
        using var document = Parse("appsettings.json");

        var properties = document.RootElement.EnumerateObject().ToList();

        Assert.Equal("Agent", Assert.Single(properties).Name);
        Assert.Empty(ScalarValues(document.RootElement));
    }

    // Scenario: AGT-001/S-25 배포하는 설정 파일에는 고객 값이 없고 프로필 파일은 MetricsPort만 바꾼다
    [Theory]
    [Trait("Scenario", "AGT-001/S-25")]
    [InlineData("appsettings.Local.json", "9101")]
    [InlineData("appsettings.Dev.json", "9101")]
    [InlineData("appsettings.Production.json", "0")]
    public void ProfileFile_SetsOnlyMetricsPort(string fileName, string expectedPort)
    {
        using var document = Parse(fileName);

        var values = ScalarValues(document.RootElement);

        Assert.Equal(new Dictionary<string, string> { ["Agent:MetricsPort"] = expectedPort }, values);
    }

    private static JsonDocument Parse(string fileName) =>
        JsonDocument.Parse(File.ReadAllText(DeployedSettings.PathOf(fileName)), ParseOptions);

    /// <summary>값이 있는 잎(스칼라)만 "구역:키" 이름으로 평탄화한다. 빈 객체는 값이 없다.</summary>
    private static Dictionary<string, string> ScalarValues(JsonElement root)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        Collect(root, string.Empty, values);
        return values;
    }

    private static void Collect(JsonElement element, string path, Dictionary<string, string> values)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            values[path] = element.ToString();
            return;
        }

        foreach (var property in element.EnumerateObject())
        {
            Collect(property.Value, path.Length == 0 ? property.Name : $"{path}:{property.Name}", values);
        }
    }
}
