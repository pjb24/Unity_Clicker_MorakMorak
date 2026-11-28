using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class FeatureDiagnostic
    {
        public string Code
        {
            get;
        }

        public string Field
        {
            get;
        }

        public string TargetId
        {
            get;
        }

        public string CauseId
        {
            get;
        }

        public IReadOnlyList<string> DependencyPath
        {
            get;
        }

        public FeatureRevisionStamp Revision
        {
            get;
        }

        public string Details
        {
            get;
        }

        public FeatureDiagnostic(string code, string field, string targetId = null, string causeId = null, IEnumerable<string> dependencyPath = null, FeatureRevisionStamp revision = null, string details = null)
        {
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(field))
            {
                throw new ArgumentException("A diagnostic requires a code and field.");
            }

            Code = code;
            Field = field;
            TargetId = targetId;
            CauseId = causeId;
            DependencyPath = new List<string>(dependencyPath ?? new string[0]).AsReadOnly();
            Revision = revision;
            Details = details;
        }
    }
}
