using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// allow 규칙의 판정·적용 로직을 시험하는 조립에서만 쓴다. 운영 조립은 allow 규칙과 조건 없는 block 을
/// 거부한다(PRD FR-RULE-07·08). allow 를 다시 열면 이 도우미는 필요 없다.
/// </summary>
internal static class PermissiveRules
{
    public static void Register(IServiceCollection services, string libraryDirectory)
    {
        services.AddSingleton(_ => new NativeRuleDocumentValidator(libraryDirectory, rejectBannedRules: false));
        services.AddSingleton<IRuleDocumentValidator>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
        services.AddSingleton<IRuleNormalizer>(provider => provider.GetRequiredService<NativeRuleDocumentValidator>());
    }
}
