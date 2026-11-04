// S-22 표본: 선언 멤버 8개(위반), 7개(허용), 상속 포함 8개지만 선언은 4개(허용).
namespace Purplex.Agent.Architecture.Tests.Samples.InterfaceSize;

internal interface IEight
{
    event EventHandler? Changed;

    int First { get; }

    int Second { get; set; }

    void M1();

    void M2();

    void M3();

    void M4();

    void M5();
}

internal interface ISeven
{
    int First { get; }

    int Second { get; }

    void M1();

    void M2();

    void M3();

    void M4();

    void M5();
}

internal interface IParent
{
    void P1();

    void P2();

    void P3();

    void P4();
}

internal interface IChild : IParent
{
    void C1();

    void C2();

    void C3();

    void C4();
}
