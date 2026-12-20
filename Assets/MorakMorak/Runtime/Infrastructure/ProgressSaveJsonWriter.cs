using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    internal sealed class ProgressSaveJsonWriter
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly SavePolicyDocumentLimits Limits = SavePolicyDocumentLimits.Progress;
        private readonly StringBuilder _text = new StringBuilder();
        private readonly StringBuilder _quoted = new StringBuilder();
        private readonly ProgressSaveReadWork _numeric;
        private readonly ProgressSaveValidationWork _work;
        private string _path = "#";
        private int _bytes;
        private int _values;
        private int _depth;
        private int _members;

        internal ProgressSaveJsonWriter(ProgressSaveValidationWork work)
        {
            _work = work;
            _numeric = new ProgressSaveReadWork(work);
        }

        internal byte[] Finish()
        {
            return Utf8.GetBytes(_text.ToString());
        }

        internal void Object(Action writeFields)
        {
            BeginContainer("{");
            int parentMembers = _members;
            _members = 0;
            writeFields();
            _members = parentMembers;
            EndContainer("}");
        }

        internal void ObjectField<T>(string name, T value, Action<T> write) where T : class
        {
            string parent = BeginField(name);
            if (value == null)
            {
                Scalar("null");
            }
            else
            {
                Object(() => write(value));
            }

            _path = parent;
        }

        internal void ArrayField<T>(string name, IEnumerable<T> values, Action<T> write, Func<T, T, bool> outOfOrder = null)
        {
            string parent = BeginField(name);
            string arrayPath = _path;
            BeginContainer("[");
            int index = 0;
            T prior = default;
            foreach (T value in values)
            {
                _path = Item(arrayPath, index);
                if (index == Limits.MaxItemsPerArray)
                {
                    throw Budget("maxItemsPerArray");
                }

                if (index != 0)
                {
                    Ascii(",");
                }

                write(value);
                if (index != 0 && outOfOrder != null && outOfOrder(prior, value))
                {
                    throw new InvalidField("OutOfOrder", _path);
                }

                prior = value;
                index++;
                _path = arrayPath;
            }

            EndContainer("]");
            _path = parent;
        }

        internal void ObjectValue<T>(T value, Action<T> write) where T : class
        {
            if (value == null)
            {
                throw new InvalidField("InvalidShape", _path);
            }

            Object(() => write(value));
        }

        internal void StringValue(string value)
        {
            if (value == null)
            {
                Scalar("null");
                return;
            }

            CountValue();
            Quoted(value, Limits.MaxStringUtf16Units, "maxStringUtf16Units");
        }

        internal void Field(string name, string value)
        {
            string parent = BeginField(name);
            StringValue(value);
            _path = parent;
        }

        internal void Field(string name, bool value)
        {
            string parent = BeginField(name);
            Scalar(value ? "true" : "false");
            _path = parent;
        }

        internal void Field(string name, int value)
        {
            string parent = BeginField(name);
            Scalar(value.ToString(CultureInfo.InvariantCulture));
            _path = parent;
        }

        internal void Field(string name, long? value)
        {
            Field(name, value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : null);
        }

        internal void Field(string name, long value)
        {
            Field(name, (long?)value);
        }

        internal void Field(string name, BigInteger value)
        {
            string parent = BeginField(name);
            _numeric.Take(_path).Consume();
            string digits = value.ToString(CultureInfo.InvariantCulture);
            if (digits.Length > ExactValue.MaximumDigits)
            {
                throw new InvalidField("NumericLimitExceeded", _path);
            }

            StringValue(digits);
            _path = parent;
        }

        internal void Field(string name, ExactValue value)
        {
            string parent = BeginField(name);
            if (value == null)
            {
                Scalar("null");
                _path = parent;
                return;
            }

            (string Numerator, string Denominator) parts;
            try
            {
                parts = NumericSavePolicy.CanonicalParts(value, _numeric.Take(_path));
            }
            catch (PolicyException error)
            {
                throw new InvalidField(error.Code, _path);
            }

            Object(() =>
            {
                Field("numericSchema", 1);
                Field("numerator", parts.Numerator);
                Field("denominator", parts.Denominator);
            });
            _path = parent;
        }

        internal bool Descends(ExactValue prior, ExactValue next)
        {
            return prior != null && next != null && ProgressSaveScalars.Compare(prior, next, _path, _numeric) > 0;
        }

        private string BeginField(string name)
        {
            string parent = _path;
            _path = Child(parent, name);
            if (_members == Limits.MaxMembersPerObject)
            {
                throw Budget("maxMembersPerObject");
            }

            if (_members++ != 0)
            {
                Ascii(",");
            }

            Quoted(name, Limits.MaxPropertyNameUtf16Units, "maxPropertyNameUtf16Units");
            Ascii(":");
            return parent;
        }

        private void BeginContainer(string token)
        {
            CountValue();
            if (_depth == Limits.MaxContainerDepth)
            {
                throw Budget("maxContainerDepth");
            }

            _depth++;
            Ascii(token);
        }

        private void EndContainer(string token)
        {
            Ascii(token);
            _depth--;
        }

        private void Scalar(string token)
        {
            CountValue();
            Ascii(token);
        }

        private void CountValue()
        {
            if (_values++ == Limits.MaxValueNodes)
            {
                throw Budget("maxValueNodes");
            }

            if (_work != null)
            {
                _work.Visit(_path);
            }
        }

        private void Quoted(string value, int maximumUnits, string limit)
        {
            if (value.Length > maximumUnits)
            {
                throw Budget(limit);
            }

            _quoted.Clear();
            StrictJson.Quote(_quoted, value);
            string token = _quoted.ToString();
            try
            {
                Append(token, Utf8.GetByteCount(token));
            }
            catch (EncoderFallbackException)
            {
                throw new InvalidField("InvalidEncoding", _path);
            }
        }

        private void Ascii(string token)
        {
            Append(token, token.Length);
        }

        private void Append(string token, int bytes)
        {
            if (bytes > Limits.MaxUtf8Bytes - _bytes)
            {
                throw Budget("maxUtf8Bytes");
            }

            if (token.Length > Limits.MaxDecodedUtf16Units - _text.Length)
            {
                throw Budget("maxDecodedUtf16Units");
            }

            _text.Append(token);
            _bytes += bytes;
        }

        private InvalidField Budget(string limit)
        {
            return new InvalidField("SaveInputBudgetExceeded", _path, limit);
        }
    }
}
