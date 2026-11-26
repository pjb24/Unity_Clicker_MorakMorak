using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MorakMorak.Tests.EditMode
{
    // Test-data reader only; deliberately not a product save serializer.
    internal sealed class FixtureJson
    {
        private readonly string _text;
        private int _position;
        private FixtureJson(string text)
        {
            _text = text;
        }

        internal static object Parse(string text)
        {
            FixtureJson reader = new FixtureJson(text);
            object result = reader.Value();
            reader.Space();
            if (reader._position != text.Length)
            {
                throw new FormatException("Trailing fixture JSON");
            }

            return result;
        }

        private void Space()
        {
            while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
            {
                _position++;
            }
        }

        private bool Take(char value)
        {
            Space();
            if (_position < _text.Length && _text[_position] == value)
            {
                _position++;
                return true;
            }

            return false;
        }

        private void Require(char value)
        {
            if (!Take(value))
            {
                throw new FormatException("Expected " + value);
            }
        }

        private object Value()
        {
            Space();
            if (_position >= _text.Length)
            {
                throw new FormatException("Unexpected fixture EOF");
            }

            if (_text[_position] == '"')
            {
                return String();
            }

            if (Take('{'))
            {
                Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Take('}'))
                {
                    return dictionary;
                }

                do
                {
                    string key = String();
                    Require(':');
                    dictionary.Add(key, Value());
                }
                while (Take(','));
                Require('}');
                return dictionary;
            }

            if (Take('['))
            {
                List<object> array = new List<object>();
                if (Take(']'))
                {
                    return array.ToArray();
                }

                do
                {
                    array.Add(Value());
                }
                while (Take(','));
                Require(']');
                return array.ToArray();
            }

            foreach (string literal in new[]{"true", "false", "null"})
            {
                if (_text.Substring(_position).StartsWith(literal, StringComparison.Ordinal))
                {
                    _position += literal.Length;
                    if (literal == "null")
                    {
                        return null;
                    }

                    return literal == "true";
                }
            }

            int start = _position;
            while (_position < _text.Length && "-+0123456789.eE".IndexOf(_text[_position]) >= 0)
            {
                _position++;
            }

            if (start == _position)
            {
                throw new FormatException("Invalid fixture token");
            }

            string number = _text.Substring(start, _position - start);
            if (number.IndexOfAny(new[]{'.', 'e', 'E'}) >= 0)
            {
                return decimal.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            return long.Parse(number, CultureInfo.InvariantCulture);
        }

        private string String()
        {
            Require('"');
            StringBuilder result = new StringBuilder();
            while (_position < _text.Length)
            {
                char value = _text[_position++];
                if (value == '"')
                {
                    return result.ToString();
                }

                if (value != '\\')
                {
                    result.Append(value);
                    continue;
                }

                if (_position == _text.Length)
                {
                    throw new FormatException("Incomplete escape");
                }

                char escape = _text[_position++];
                switch (escape)
                {
                    case '"':
                        result.Append('"');
                        break;
                    case '\\':
                        result.Append('\\');
                        break;
                    case '/':
                        result.Append('/');
                        break;
                    case 'b':
                        result.Append('\b');
                        break;
                    case 'f':
                        result.Append('\f');
                        break;
                    case 'n':
                        result.Append('\n');
                        break;
                    case 'r':
                        result.Append('\r');
                        break;
                    case 't':
                        result.Append('\t');
                        break;
                    case 'u':
                        result.Append((char)int.Parse(_text.Substring(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        _position += 4;
                        break;
                    default:
                        throw new FormatException("Unknown escape");
                }
            }

            throw new FormatException("Unterminated fixture string");
        }

        internal static string Snapshot(object value)
        {
            if (value == null)
            {
                return "null";
            }

            IDictionary<string, object> dictionary = value as IDictionary<string, object>;
            if (dictionary != null)
            {
                List<string> keys = new List<string>(dictionary.Keys);
                keys.Sort(StringComparer.Ordinal);
                StringBuilder result = new StringBuilder("{");
                foreach (string key in keys)
                {
                    result.Append(key.Length).Append(':').Append(key).Append(Snapshot(dictionary[key]));
                }

                return result.Append('}').ToString();
            }

            object[] array = value as object[];
            if (array != null)
            {
                StringBuilder result = new StringBuilder("[");
                foreach (object item in array)
                {
                    result.Append(Snapshot(item)).Append(';');
                }

                return result.Append(']').ToString();
            }

            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            return value.GetType().Name + ":" + text.Length + ":" + text;
        }
    }
}
