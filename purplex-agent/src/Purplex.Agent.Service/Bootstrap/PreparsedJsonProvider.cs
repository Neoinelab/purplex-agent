using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 만들 때 JSON을 한 번 파싱해 두는 구성 공급자. JSON 파일 공급자와 같은 평탄화(키 대소문자, 배열 인덱스, null과 빈 값은 "")를
/// 쓰되, 읽기·파싱 실패가 계층을 쌓는 시점이 아니라 파일 단위로 드러나게 한다.
/// </summary>
internal sealed class PreparsedJsonProvider : JsonStreamConfigurationProvider
{
    private PreparsedJsonProvider()
        : base(new JsonStreamConfigurationSource())
    {
    }

    public static PreparsedJsonProvider Parse(Stream json)
    {
        var provider = new PreparsedJsonProvider();
        provider.Load(json);
        return provider;
    }

    public IConfigurationSource AsSource() => new ProvidedSource(this);

    // 계층을 쌓을 때 다시 읽지 않는다. 내용은 Parse에서 이미 채워졌다.
    public override void Load()
    {
    }

    private sealed class ProvidedSource : IConfigurationSource
    {
        private readonly PreparsedJsonProvider _provider;

        public ProvidedSource(PreparsedJsonProvider provider)
        {
            _provider = provider;
        }

        public IConfigurationProvider Build(IConfigurationBuilder builder) => _provider;
    }
}
