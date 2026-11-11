namespace Purplex.Agent.Core.Settings;

/// <summary>정수 설정 값의 허용 범위(양 끝 포함).</summary>
internal readonly record struct IntRange(int Minimum, int Maximum);
