using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    internal static class StrictJson
    {
        internal static FeatureValidationResult<object> Parse(string text, int maximumCharacters, int maximumDepth, string budgetCode, string rootField,
            bool containersOnly = false, CollectionLimits collectionLimits = null, bool preserveNegativeZero = false,
            ProgressSaveValidationWork saveWork = null)
        {
            if (text == null)
            {
                return FeatureValidationResult<object>.Failure(new FeatureDiagnostic("InvalidJson", "text"));
            }

            if (text.Length > maximumCharacters)
            {
                return FeatureValidationResult<object>.Failure(new FeatureDiagnostic(budgetCode, "text", details: "maxDecodedUtf16Units"));
            }

            try
            {
                Reader reader = new Reader(text, maximumDepth, budgetCode, containersOnly, collectionLimits, preserveNegativeZero, saveWork);
                object value = reader.Value(0);
                reader.Space();
                if (reader.Position != text.Length)
                {
                    reader.Invalid();
                }

                if (value == null)
                {
                    return FeatureValidationResult<object>.Failure(new FeatureDiagnostic("InvalidShape", rootField));
                }

                return FeatureValidationResult<object>.Success(value);
            }
            catch (JsonError error)
            {
                string field = "text[" + error.Position.ToString(CultureInfo.InvariantCulture) + "]";
                return FeatureValidationResult<object>.Failure(new FeatureDiagnostic(error.Code, field, details: error.Limit));
            }
            catch (ProgressSaveValidationWork.LimitExceeded error)
            {
                return FeatureValidationResult<object>.Failure(error.Diagnostic);
            }
        }

        internal static void Quote(StringBuilder output, string text)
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

        internal sealed class CollectionLimits
        {
            internal readonly int Values;
            internal readonly int Members;
            internal readonly int Items;
            internal readonly int PropertyCharacters;
            internal readonly int StringCharacters;

            internal CollectionLimits(int values, int members, int items, int propertyCharacters, int stringCharacters)
            {
                Values = values;
                Members = members;
                Items = items;
                PropertyCharacters = propertyCharacters;
                StringCharacters = stringCharacters;
            }
        }

        private sealed class JsonError : Exception
        {
            internal readonly string Code;
            internal readonly int Position;
            internal readonly string Limit;
            internal JsonError(string code, int position, string limit = null)
            {
                Code = code;
                Position = position;
                Limit = limit;
            }
        }

        private sealed class Reader
        {
            private readonly string _text;
            private readonly int _maximumDepth;
            private readonly string _budgetCode;
            private readonly bool _containersOnly;
            private readonly CollectionLimits _collectionLimits;
            private readonly bool _preserveNegativeZero;
            private readonly ProgressSaveValidationWork _saveWork;
            private int _values;
            internal int Position;
            internal Reader(string text, int maximumDepth, string budgetCode, bool containersOnly, CollectionLimits collectionLimits,
                bool preserveNegativeZero, ProgressSaveValidationWork saveWork)
            {
                _text = text;
                _maximumDepth = maximumDepth;
                _budgetCode = budgetCode;
                _containersOnly = containersOnly;
                _collectionLimits = collectionLimits;
                _preserveNegativeZero = preserveNegativeZero;
                _saveWork = saveWork;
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
                if (!_containersOnly && depth > _maximumDepth)
                {
                    throw new JsonError(_budgetCode, Position, "maxContainerDepth");
                }

                if (Position >= _text.Length)
                {
                    Invalid();
                }
                if (_collectionLimits != null && ++_values > _collectionLimits.Values)
                {
                    throw new JsonError(_budgetCode, Position, "maxValueNodes");
                }

                if (_saveWork != null)
                {
                    _saveWork.Visit("#");
                }

                char next = _text[Position];
                if (next == '"')
                {
                    return String(_collectionLimits == null ? (int?)null : _collectionLimits.StringCharacters, "maxStringUtf16Units");
                }

                if (Take('{'))
                {
                    if (_containersOnly && depth >= _maximumDepth)
                    {
                        throw new JsonError(_budgetCode, Position, "maxContainerDepth");
                    }

                    Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Take('}'))
                    {
                        return result;
                    }

                    do
                    {
                        if (_collectionLimits != null && result.Count == _collectionLimits.Members)
                        {
                            throw new JsonError(_budgetCode, Position, "maxMembersPerObject");
                        }
                        string key = String(_collectionLimits == null ? (int?)null : _collectionLimits.PropertyCharacters, "maxPropertyNameUtf16Units");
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
                    if (_containersOnly && depth >= _maximumDepth)
                    {
                        throw new JsonError(_budgetCode, Position, "maxContainerDepth");
                    }

                    List<object> result = new List<object>();
                    if (Take(']'))
                    {
                        return result.ToArray();
                    }

                    do
                    {
                        if (_collectionLimits != null && result.Count == _collectionLimits.Items)
                        {
                            throw new JsonError(_budgetCode, Position, "maxItemsPerArray");
                        }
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
                if (integer && (!_preserveNegativeZero || token != "-0") &&
                    long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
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

            private string String(int? maximumCharacters, string limit)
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
                    if (value.Length == maximumCharacters)
                    {
                        throw new JsonError(_budgetCode, Position - 1, limit);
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
