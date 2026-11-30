using System.Collections;
using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>만든 protobuf 메시지의 필드를 예시 표의 표기로 읽고, 바이트에 실린 필드 번호를 모은다.</summary>
internal static class WireText
{
    public static string Render(IMessage message, int number)
    {
        var field = message.Descriptor.FindFieldByNumber(number) ?? throw new InvalidOperationException($"필드 {number}가 없습니다");
        var value = field.Accessor.GetValue(message);
        return value switch
        {
            null => string.Empty,
            string text => text,
            int whole => whole.ToString(CultureInfo.InvariantCulture),
            long whole => whole.ToString(CultureInfo.InvariantCulture),
            Timestamp time => $"{time.Seconds.ToString(CultureInfo.InvariantCulture)}/{time.Nanos.ToString(CultureInfo.InvariantCulture)}",
            IEnumerable list => string.Join('|', list.Cast<object>()),
            var other => throw new InvalidOperationException($"알 수 없는 값: {other.GetType().Name}"),
        };
    }

    public static IReadOnlyList<int> FieldNumbersIn(byte[] bytes)
    {
        var numbers = new List<int>();
        var input = new CodedInputStream(bytes);
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            numbers.Add(WireFormat.GetTagFieldNumber(tag));
            input.SkipLastField();
        }

        return numbers;
    }
}
