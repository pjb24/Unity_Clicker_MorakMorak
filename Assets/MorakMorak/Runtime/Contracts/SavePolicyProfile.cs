using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MorakMorak.Contracts
{
    // Trusted schema-1 limits. A document's own declarations cannot change the parser's input limits.
    public sealed class SavePolicyDocumentLimits
    {
        public static readonly SavePolicyDocumentLimits Policy = new SavePolicyDocumentLimits(
            utf8Bytes: 262144, utf16Units: 262144, depth: 16, nodes: 32768,
            members: 128, items: 1024, propertyUnits: 128, stringUnits: 16384);
        public static readonly SavePolicyDocumentLimits Progress = new SavePolicyDocumentLimits(
            utf8Bytes: 33554432, utf16Units: 33554432, depth: 24, nodes: 524288,
            members: 64, items: 4096, propertyUnits: 128, stringUnits: 1048576);

        public int MaxUtf8Bytes { get; }
        public int MaxDecodedUtf16Units { get; }
        public int MaxContainerDepth { get; }
        public int MaxValueNodes { get; }
        public int MaxMembersPerObject { get; }
        public int MaxItemsPerArray { get; }
        public int MaxPropertyNameUtf16Units { get; }
        public int MaxStringUtf16Units { get; }

        private SavePolicyDocumentLimits(int utf8Bytes, int utf16Units, int depth, int nodes, int members, int items,
            int propertyUnits, int stringUnits)
        {
            MaxUtf8Bytes = utf8Bytes;
            MaxDecodedUtf16Units = utf16Units;
            MaxContainerDepth = depth;
            MaxValueNodes = nodes;
            MaxMembersPerObject = members;
            MaxItemsPerArray = items;
            MaxPropertyNameUtf16Units = propertyUnits;
            MaxStringUtf16Units = stringUnits;
        }
    }

    // An immutable candidate for policy validation. Nested objects and arrays are detached from the parser.
    public sealed class SavePolicyProfile
    {
        public IReadOnlyDictionary<string, object> Fields { get; }
        public int ProfileSchema { get { return (int)(long)Fields["profileSchema"]; } }
        public string Scope { get { return (string)Fields["scope"]; } }
        public string ProgressRoot { get { return (string)Fields["progressRoot"]; } }
        public IReadOnlyDictionary<string, object> RequestPolicy
        {
            get { return (IReadOnlyDictionary<string, object>)Fields["requestPolicy"]; }
        }
        public ExactValue AutomaticForegroundIntervalSeconds
        {
            get { return (ExactValue)RequestPolicy["automaticForegroundIntervalSeconds"]; }
        }

        public SavePolicyProfile(IReadOnlyDictionary<string, object> fields)
        {
            Fields = PolicyProfileFields.Freeze(fields, allowNull: false);
        }
    }

    internal static class PolicyProfileFields
    {
        internal static IReadOnlyDictionary<string, object> Freeze(IReadOnlyDictionary<string, object> fields, bool allowNull)
        {
            if (fields == null)
            {
                throw new ArgumentNullException(nameof(fields));
            }
            return CopyObject(fields, 0, allowNull);
        }

        private static IReadOnlyDictionary<string, object> CopyObject(IReadOnlyDictionary<string, object> fields, int depth, bool allowNull)
        {
            var copy = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> field in fields)
            {
                copy.Add(field.Key, CopyValue(field.Value, depth + 1, allowNull));
            }
            return new ReadOnlyDictionary<string, object>(copy);
        }

        private static object CopyValue(object value, int depth, bool allowNull)
        {
            // The reader bounds nesting first. Also guard callers supplying their own object graph.
            if (depth > SavePolicyDocumentLimits.Policy.MaxContainerDepth)
            {
                throw new ArgumentException("Policy value exceeds the allowed nesting.", nameof(value));
            }
            if (value is IReadOnlyDictionary<string, object> fields)
            {
                return CopyObject(fields, depth, allowNull);
            }
            if (value is IReadOnlyList<object> items)
            {
                var copy = new object[items.Count];
                for (int index = 0; index < items.Count; index++)
                {
                    copy[index] = CopyValue(items[index], depth + 1, allowNull);
                }
                return Array.AsReadOnly(copy);
            }
            if ((allowNull && value == null) || value is string || value is long || value is bool || value is ExactValue)
            {
                return value;
            }
            throw new ArgumentException("Expected a supported policy value.", nameof(value));
        }
    }
}
