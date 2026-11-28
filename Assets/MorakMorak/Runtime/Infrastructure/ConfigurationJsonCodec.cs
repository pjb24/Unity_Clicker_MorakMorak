using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class ConfigurationJsonCodec : IConfigurationCodec
    {
        public const int MaximumCharacters = 1048576;
        public const int MaximumDepth = 64;
        public FeatureValidationResult<object> Parse(string text)
        {
            if (text == null)
            {
                return Fail<object>("InvalidJson", "text");
            }

            if (text.Length > MaximumCharacters)
            {
                return Fail<object>("ConfigurationJsonBudgetExceeded", "text");
            }

            try
            {
                Reader reader = new Reader(text);
                object value = reader.Value(0);
                reader.Space();
                if (reader.Position != text.Length)
                {
                    reader.Invalid();
                }

                if (value == null)
                {
                    return Fail<object>("InvalidShape", "definition");
                }

                return FeatureValidationResult<object>.Success(value);
            }
            catch (JsonError error)
            {
                return Fail<object>(error.Code, "text[" + error.Position + "]");
            }
        }

        public FeatureValidationResult<string> Encode(FeatureConfigurationSnapshot configuration)
        {
            if (configuration == null)
            {
                return Fail<string>("MissingFeatureConfiguration", "configuration");
            }

            StringBuilder text = new StringBuilder();
            text.Append("{\"definitionSchema\":").Append(configuration.Revision.DefinitionSchema.ToString(CultureInfo.InvariantCulture));
            text.Append(",\"gameId\":");
            Quote(text, configuration.Revision.GameId);
            text.Append(",\"contentRevision\":").Append(configuration.Revision.ContentRevision.ToString(CultureInfo.InvariantCulture));
            text.Append(",\"themeId\":");
            Quote(text, configuration.ThemeId);
            text.Append(",\"featureFlags\":[");
            List<string> ids = new List<string>(configuration.Features.Keys);
            ids.Sort(StringComparer.Ordinal);
            bool first = true;
            foreach (string id in ids)
            {
                FeatureSelection selection = configuration.Features[id];
                if (!selection.IsExplicit)
                {
                    continue;
                }

                if (!first)
                {
                    text.Append(',');
                }

                first = false;
                text.Append("{\"id\":");
                Quote(text, id);
                text.Append(",\"requested\":").Append(selection.Requested ? "true}" : "false}");
            }

            text.Append("],\"contents\":[");
            first = true;
            foreach (FeatureConfigurationSnapshot.Content content in configuration.Contents)
            {
                if (!first)
                {
                    text.Append(',');
                }

                first = false;
                text.Append("{\"id\":");
                Quote(text, content.Id);
                text.Append(",\"references\":[");
                bool firstReference = true;
                foreach (FeatureConfigurationSnapshot.Reference reference in content.References)
                {
                    if (!firstReference)
                    {
                        text.Append(',');
                    }

                    firstReference = false;
                    text.Append("{\"id\":");
                    Quote(text, reference.Id);
                    text.Append(",\"expectedKind\":");
                    Quote(text, reference.ExpectedKind);
                    text.Append('}');
                }

                text.Append("]}");
            }

            text.Append("]}");
            if (text.Length > MaximumCharacters)
            {
                return Fail<string>("ConfigurationJsonBudgetExceeded", "text");
            }

            return FeatureValidationResult<string>.Success(text.ToString());
        }

        private static void Quote(StringBuilder output, string text)
        {
            output.Append('"');
            foreach (char character in text)
            {
                if (character == '"' || character == '\\')
                {
                    output.Append('\\').Append(character);
                }
                else if (character < 32)
                {
                    output.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    output.Append(character);
                }
            }

            output.Append('"');
        }

        private static FeatureValidationResult<T> Fail<T>(string code, string field)
            where T : class
        {
            return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, field));
        }

        private sealed class JsonError : Exception
        {
            internal readonly string Code;
            internal readonly int Position;
            internal JsonError(string code, int position)
            {
                Code = code;
                Position = position;
            }
        }

        private sealed class Reader
        {
            private readonly string _text;
            internal int Position;
            internal Reader(string text)
            {
                _text = text;
            }

            internal void Invalid()
            {
                throw new JsonError("InvalidJson", Position);
            }

            internal void Space()
            {
                while (Position < _text.Length && (_text[Position] == ' ' || _text[Position] == '\r' || _text[Position] == '\n' || _text[Position] == '\t'))
                {
                    Position++;
                }
            }

            private bool Take(char character)
            {
                Space();
                if (Position < _text.Length && _text[Position] == character)
                {
                    Position++;
                    return true;
                }

                return false;
            }

            private void Require(char character)
            {
                if (!Take(character))
                {
                    Invalid();
                }
            }

            internal object Value(int depth)
            {
                Space();
                if (depth > MaximumDepth)
                {
                    throw new JsonError("ConfigurationJsonBudgetExceeded", Position);
                }

                if (Position >= _text.Length)
                {
                    Invalid();
                }

                char next = _text[Position];
                if (next == '"')
                {
                    return String();
                }

                if (Take('{'))
                {
                    Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Take('}'))
                    {
                        return result;
                    }

                    do
                    {
                        string key = String();
                        Require(':');
                        if (result.ContainsKey(key))
                        {
                            throw new JsonError("DuplicateJsonKey", Position);
                        }

                        result.Add(key, Value(depth + 1));
                    }
                    while (Take(','));
                    Require('}');
                    return result;
                }

                if (Take('['))
                {
                    List<object> result = new List<object>();
                    if (Take(']'))
                    {
                        return result.ToArray();
                    }

                    do
                    {
                        result.Add(Value(depth + 1));
                    }
                    while (Take(','));
                    Require(']');
                    return result.ToArray();
                }

                if (next == 't')
                {
                    Literal("true");
                    return true;
                }

                if (next == 'f')
                {
                    Literal("false");
                    return false;
                }

                if (next == 'n')
                {
                    Literal("null");
                    return null;
                }

                return Number();
            }

            private void Literal(string text)
            {
                if (Position + text.Length > _text.Length || string.Compare(_text, Position, text, 0, text.Length, StringComparison.Ordinal) != 0)
                {
                    Invalid();
                }

                Position += text.Length;
            }

            private object Number()
            {
                int start = Position;
                if (Position < _text.Length && _text[Position] == '-')
                {
                    Position++;
                }

                if (Position >= _text.Length || !Digit(_text[Position]))
                {
                    Invalid();
                }

                if (_text[Position] == '0')
                {
                    Position++;
                }
                else
                {
                    while (Position < _text.Length && Digit(_text[Position]))
                    {
                        Position++;
                    }
                }

                bool integer = true;
                if (Position < _text.Length && _text[Position] == '.')
                {
                    integer = false;
                    Position++;
                    Digits();
                }

                if (Position < _text.Length && (_text[Position] == 'e' || _text[Position] == 'E'))
                {
                    integer = false;
                    Position++;
                    if (Position < _text.Length && (_text[Position] == '+' || _text[Position] == '-'))
                    {
                        Position++;
                    }

                    Digits();
                }

                string token = _text.Substring(start, Position - start);
                long value;
                if (integer && long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                {
                    return value;
                }

                return new ConfigurationJsonNumber(token);
            }

            private static bool Digit(char value)
            {
                return value >= '0' && value <= '9';
            }

            private void Digits()
            {
                int start = Position;
                while (Position < _text.Length && Digit(_text[Position]))
                {
                    Position++;
                }

                if (Position == start)
                {
                    Invalid();
                }
            }

            private string String()
            {
                Require('"');
                StringBuilder value = new StringBuilder();
                bool ended = false;
                while (Position < _text.Length)
                {
                    char character = _text[Position++];
                    if (character == '"')
                    {
                        ended = true;
                        break;
                    }

                    if (character < 32)
                    {
                        Invalid();
                    }

                    if (character != '\\')
                    {
                        value.Append(character);
                        continue;
                    }

                    if (Position >= _text.Length)
                    {
                        Invalid();
                    }

                    char escape = _text[Position++];
                    switch (escape)
                    {
                        case '"':
                        case '\\':
                        case '/':
                            value.Append(escape);
                            break;
                        case 'b':
                            value.Append('\b');
                            break;
                        case 'f':
                            value.Append('\f');
                            break;
                        case 'n':
                            value.Append('\n');
                            break;
                        case 'r':
                            value.Append('\r');
                            break;
                        case 't':
                            value.Append('\t');
                            break;
                        case 'u':
                            if (Position + 4 > _text.Length)
                            {
                                Invalid();
                            }

                            int code;
                            if (!int.TryParse(_text.Substring(Position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                            {
                                Invalid();
                            }

                            value.Append((char)code);
                            Position += 4;
                            break;
                        default:
                            Invalid();
                            break;
                    }
                }

                if (!ended)
                {
                    Invalid();
                }

                string result = value.ToString();
                for (int index = 0; index < result.Length; index++)
                {
                    if (char.IsHighSurrogate(result[index]))
                    {
                        if (index + 1 >= result.Length || !char.IsLowSurrogate(result[index + 1]))
                        {
                            Invalid();
                        }

                        index++;
                    }
                    else if (char.IsLowSurrogate(result[index]))
                    {
                        Invalid();
                    }
                }

                return result;
            }
        }
    }
}
