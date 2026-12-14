// 이 프로젝트의 시험은 서비스의 여러 클래스를 실제로 이어 놓고 결과를 보므로 functional로 분류합니다(harness-guide 7.2절).
// 게이트와 기본 dotnet test에서는 지금처럼 모두 돕니다.
[assembly: AssemblyTrait("Category", "functional")]
