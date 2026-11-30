namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>RuleResponse를 JSON 글자로 적는다. 키 순서는 header, validation_errors 또는 조회 네 필드이다.</summary>
internal static class RulePayloadWriter
{
    public static string Write(RuleResponse response) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, response.Success, response.Message);
            if (response.ValidationErrors.Count > 0)
            {
                writer.WriteStartArray("validation_errors");
                foreach (var error in response.ValidationErrors)
                {
                    writer.WriteStringValue(error);
                }

                writer.WriteEndArray();
            }

            if (response.Pull is { } pull)
            {
                writer.WriteString("document", pull.Document);
                if (pull.Version is null)
                {
                    writer.WriteNull("version");
                }
                else
                {
                    writer.WriteString("version", pull.Version);
                }

                writer.WriteString("updatedAt", pull.UpdatedAt);
                writer.WriteBoolean("dllUpdated", pull.DllUpdated);
            }

            writer.WriteEndObject();
        });
}
