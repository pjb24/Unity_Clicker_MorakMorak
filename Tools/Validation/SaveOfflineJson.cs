using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MorakMorak.HostValidation
{
    public sealed class SaveOfflineJsonNumber
    {
        public string Token { get; private set; }

        internal SaveOfflineJsonNumber(string token)
        {
            Token = token;
        }
    }

    public static class SaveOfflineJson
    {
        public static object Read(string path, IDictionary<string, int> limits, string budgetCode)
        {
            string sourceVersion;
            int byteCount;
            return Read(path, limits, budgetCode, false, out sourceVersion, out byteCount);
        }

        public static object Read(string path, IDictionary<string, int> limits, string budgetCode,
            bool measureSource, out string sourceVersion, out int byteCount)
        {
            const string byteLimit = "maxUtf8Bytes";
            byte[] bytes;
            try
            {
                using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    long length = stream.Length;
                    if (length > limits[byteLimit])
                    {
                        throw Failure(budgetCode, "", byteLimit, limits[byteLimit], path, "byte");
                    }

                    bytes = new byte[(int)length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int count = stream.Read(bytes, offset, bytes.Length - offset);
                        if (count == 0)
                        {
                            throw Failure("InputReadFailed", "", "", offset, path, "byte");
                        }

                        offset += count;
                    }

                    if (stream.ReadByte() != -1)
                    {
                        throw length == limits[byteLimit]
                            ? Failure(budgetCode, "", byteLimit, limits[byteLimit], path, "byte")
                            : Failure("InputReadFailed", "", "", offset, path, "byte");
                    }
                }
            }
            catch (IOException)
            {
                throw Failure("InputReadFailed", "", "", -1, path, "");
            }
            catch (UnauthorizedAccessException)
            {
                throw Failure("InputReadFailed", "", "", -1, path, "");
            }

            int start = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
            string text;
            try
            {
                UTF8Encoding encoding = new UTF8Encoding(false, true);
                const string characterLimit = "maxDecodedUtf16Units";
                if (encoding.GetCharCount(bytes, start, bytes.Length - start) > limits[characterLimit])
                {
                    throw Failure(budgetCode, "", characterLimit, limits[characterLimit], path, "utf16");
                }

                text = encoding.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                throw Failure("InvalidEncoding", "", "", FindInvalidUtf8(bytes, start), path, "byte");
            }

            object value = new Reader(text, limits, budgetCode, path).Read();
            sourceVersion = null;
            byteCount = bytes.Length;
            if (measureSource)
            {
                using (SHA256 hash = SHA256.Create())
                {
                    sourceVersion = Convert.ToBase64String(hash.ComputeHash(bytes));
                }
            }

            return value;
        }

        // DecoderFallbackException.Index differs across .NET runtimes. On failure,
        // locate the start of the first ill-formed sequence in original file bytes.
        private static int FindInvalidUtf8(byte[] bytes, int index)
        {
            while (index < bytes.Length)
            {
                int lead = bytes[index];
                if (lead < 0x80)
                {
                    index++;
                    continue;
                }

                if (lead < 0xc2 || lead > 0xf4)
                {
                    return index;
                }

                int width = lead < 0xe0 ? 2 : lead < 0xf0 ? 3 : 4;
                if (bytes.Length - index < width)
                {
                    return index;
                }

                int next = bytes[index + 1];
                if ((lead == 0xe0 && next < 0xa0) || (lead == 0xed && next > 0x9f) ||
                    (lead == 0xf0 && next < 0x90) || (lead == 0xf4 && next > 0x8f))
                {
                    return index;
                }

                for (int offset = 1; offset < width; offset++)
                {
                    if ((bytes[index + offset] & 0xc0) != 0x80)
                    {
                        return index;
                    }
                }

                index += width;
            }

            return -1;
        }

        private static Exception Failure(string code, string pointer, string limit, int offset, string path, string unit)
        {
            var failure = new InvalidOperationException(code);
            failure.Data["Code"] = code;
            failure.Data["Field"] = "#" + pointer;
            failure.Data["Limit"] = limit;
            failure.Data["Offset"] = offset;
            failure.Data["InputPath"] = path;
            failure.Data["OffsetUnit"] = unit;
            return failure;
        }

        private sealed class Reader
        {
            private static readonly Regex Token = new Regex(@"\G(?:true|false|null|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)",
                RegexOptions.CultureInvariant);
            private readonly string text;
            private readonly IDictionary<string, int> limits;
            private readonly string budgetCode;
            private readonly string path;
            private readonly List<string> segments = new List<string>();
            private int position;
            private int nodes;

            internal Reader(string text, IDictionary<string, int> limits, string budgetCode, string path)
            {
                this.text = text;
                this.limits = limits;
                this.budgetCode = budgetCode;
                this.path = path;
            }

            internal object Read()
            {
                object value = Value(0);
                Space();
                if (position != text.Length)
                {
                    Invalid();
                }

                return value;
            }

            private object Value(int depth)
            {
                Space();
                if (position == text.Length)
                {
                    Invalid();
                }

                Check(++nodes, "maxValueNodes");
                switch (text[position])
                {
                    case '{':
                        Check(depth + 1, "maxContainerDepth");
                        position++;
                        return Object(depth + 1);
                    case '[':
                        Check(depth + 1, "maxContainerDepth");
                        position++;
                        return Array(depth + 1);
                    case '"':
                        return String("maxStringUtf16Units");
                }

                Match token = Token.Match(text, position);
                if (!token.Success)
                {
                    Invalid();
                }

                position += token.Length;
                string lexeme = token.Value;
                switch (lexeme)
                {
                    case "null": return null;
                    case "true": return true;
                    case "false": return false;
                    default: return new SaveOfflineJsonNumber(lexeme);
                }
            }

            private object Object(int depth)
            {
                var result = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Take('}'))
                {
                    return result;
                }

                do
                {
                    Space();
                    int keyStart = position;
                    Check(result.Count + 1, "maxMembersPerObject");
                    string key = String("maxPropertyNameUtf16Units");
                    segments.Add(key);
                    if (result.ContainsKey(key))
                    {
                        throw Error("DuplicateJsonKey", "", keyStart);
                    }

                    Require(':');
                    result.Add(key, Value(depth));
                    segments.RemoveAt(segments.Count - 1);
                }
                while (Take(','));
                Require('}');
                return result;
            }

            private object Array(int depth)
            {
                var result = new List<object>();
                if (Take(']'))
                {
                    return result.ToArray();
                }

                do
                {
                    segments.Add(result.Count.ToString(CultureInfo.InvariantCulture));
                    Space();
                    Check(result.Count + 1, "maxItemsPerArray");
                    result.Add(Value(depth));
                    segments.RemoveAt(segments.Count - 1);
                }
                while (Take(','));
                Require(']');
                return result.ToArray();
            }

            private string String(string limit)
            {
                Require('"');
                var value = new StringBuilder();
                bool highSurrogate = false;
                while (position < text.Length)
                {
                    char character = text[position++];
                    if (character == '"' && !highSurrogate)
                    {
                        return value.ToString();
                    }

                    if (character < 32)
                    {
                        Invalid();
                    }

                    if (character == '\\')
                    {
                        character = Escape();
                    }

                    if (char.IsLowSurrogate(character) != highSurrogate)
                    {
                        Invalid();
                    }

                    highSurrogate = char.IsHighSurrogate(character);
                    Check(value.Length + 1, limit);
                    value.Append(character);
                }

                throw Error("InvalidJson", "", position);
            }

            private char Escape()
            {
                if (position < text.Length)
                {
                    char escape = text[position++];
                    switch (escape)
                    {
                        case '"': case '\\': case '/': return escape;
                        case 'b': return '\b';
                        case 'f': return '\f';
                        case 'n': return '\n';
                        case 'r': return '\r';
                        case 't': return '\t';
                        case 'u': return UnicodeUnit();
                    }
                }

                throw Error("InvalidJson", "", position);
            }

            private char UnicodeUnit()
            {
                int code = 0;
                for (int index = 0; index < 4; index++)
                {
                    if (position == text.Length)
                    {
                        Invalid();
                    }

                    int digit = "0123456789abcdef".IndexOf(char.ToLowerInvariant(text[position]));
                    if (digit < 0)
                    {
                        Invalid();
                    }

                    position++;
                    code = code * 16 + digit;
                }

                return (char)code;
            }

            private void Space()
            {
                while (position < text.Length && " \t\r\n".IndexOf(text[position]) >= 0)
                {
                    position++;
                }
            }

            private bool Take(char character)
            {
                Space();
                if (position == text.Length || text[position] != character)
                {
                    return false;
                }

                position++;
                return true;
            }

            private void Require(char character)
            {
                if (!Take(character))
                {
                    Invalid();
                }
            }

            private void Check(int observed, string limit)
            {
                if (observed > limits[limit])
                {
                    throw Error(budgetCode, limit, position);
                }
            }

            private void Invalid()
            {
                throw Error("InvalidJson", "", position);
            }

            private Exception Error(string code, string limit, int offset)
            {
                var pointer = new StringBuilder();
                foreach (string segment in segments)
                {
                    pointer.Append('/').Append(segment.Replace("~", "~0").Replace("/", "~1"));
                }

                return Failure(code, pointer.ToString(), limit, offset, path, "utf16");
            }
        }
    }
}
