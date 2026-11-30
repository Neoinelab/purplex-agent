using System.CodeDom.Compiler;

namespace Purplex.Agent.Grpc;

// Grpc.Tools가 빌드 때 proto에서 만든 형식인데, 형식 자체에는 생성 표시가 없고 멤버에만 있다.
// 아키텍처 검사(A4·A12)가 생성 코드를 사람이 쓴 코드로 보지 않도록 partial 선언으로 표시만 더한다(COLL-001 BR-14).
[GeneratedCode("Grpc.Tools", "2.62.0")]
public static partial class PurplexCollectorV1Reflection;

[GeneratedCode("Grpc.Tools", "2.62.0")]
public static partial class LdapEventCollector;

[GeneratedCode("Grpc.Tools", "2.62.0")]
public static partial class RpcEventCollector;

[GeneratedCode("Grpc.Tools", "2.62.0")]
public static partial class AgentClusterService;
