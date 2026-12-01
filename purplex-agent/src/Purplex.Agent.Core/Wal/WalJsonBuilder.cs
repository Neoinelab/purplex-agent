using System.Globalization;
using System.Text;

namespace Purplex.Agent.Core.Wal;

/// <summary>
/// WAL 문서 글자 쓰기(PIPE-001 4.2절 글자 쓰기 규칙). Utf8JsonWriter는 16진수를 대문자로 쓰고 글자를 더 많이 바꾸므로 직접 쓴다.
/// 키 사이에 공백을 넣지 않는다.
/// </summary>
internal sealed class WalJsonBuilder
{
    private const char Replacement = '�';

    private readonly StringBuilder _text = new();
    private readonly Stack<bool> _firstInScope = new();

    public void StartObject(string? name = null)
    {
        Key(name);
        _text.Append('{');
        _firstInScope.Push(true);
    }

    public void EndObject()
    {
        _firstInScope.Pop();
        _text.Append('}');
    }

    public void Text(string name, string value)
    {
        Key(name);
        Quote(value);
    }

    public void Number(string name, long value)
    {
        Key(name);
        _text.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    public void Flag(string name, bool value)
    {
        Key(name);
        _text.Append(value ? "true" : "false");
    }

    public void Null(string name)
    {
        Key(name);
        _text.Append("null");
    }

    public void Texts(string name, IReadOnlyList<string> values)
    {
        Key(name);
        _text.Append('[');
        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0)
            {
                _text.Append(',');
            }

            Quote(values[index]);
        }

        _text.Append(']');
    }

    public byte[] ToBytes() => new UTF8Encoding(false).GetBytes(_text.ToString());

    private void Key(string? name)
    {
        if (_firstInScope.Count > 0)
        {
            if (!_firstInScope.Pop())
            {
                _text.Append(',');
            }

            _firstInScope.Push(false);
        }

        if (name is not null)
        {
            Quote(name);
            _text.Append(':');
        }
    }

    private void Quote(string value)
    {
        _text.Append('"');
        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];
            if (char.IsHighSurrogate(current) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))
            {
                _text.Append(current).Append(value[++index]);
                continue;
            }

            AppendChar(char.IsSurrogate(current) ? Replacement : current);
        }

        _text.Append('"');
    }

    private void AppendChar(char value)
    {
        switch (value)
        {
            case '"':
                _text.Append("\\\"");
                break;
            case '\\':
                _text.Append("\\\\");
                break;
            case '\n':
                _text.Append("\\n");
                break;
            case '\r':
                _text.Append("\\r");
                break;
            case '\t':
                _text.Append("\\t");
                break;
            case '\b':
                _text.Append("\\b");
                break;
            case '\f':
                _text.Append("\\f");
                break;
            case < ' ':
                _text.Append("\\u00").Append(((int)value).ToString("x2", CultureInfo.InvariantCulture));
                break;
            default:
                _text.Append(value);
                break;
        }
    }
}
