using System;
using System.Collections.Generic;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class FeatureConfigurationRow
    {
        public FeatureDefinition Definition
        {
            get;
        }

        public FeatureAvailabilityState State
        {
            get;
        }

        public string ReasonsText
        {
            get;
        }

        public bool CanEdit
        {
            get
            {
                return State != null && !Definition.IsRequiredFoundation;
            }
        }

        public string Classification
        {
            get
            {
                return Definition.IsRequiredFoundation ? "필수 기반" : "선택 기능";
            }
        }

        internal FeatureConfigurationRow(FeatureDefinition definition, FeatureAvailabilityState state, FeatureCatalog catalog)
        {
            Definition = definition;
            State = state;
            ReasonsText = state == null ? "검증 후 상태를 표시합니다." : Describe(state.BlockReasons, catalog);
        }

        public static string Describe(IEnumerable<FeatureBlockReason> reasons, FeatureCatalog catalog)
        {
            StringBuilder text = new StringBuilder();
            foreach (FeatureBlockReason reason in reasons)
            {
                if (text.Length > 0)
                {
                    text.AppendLine();
                }

                text.Append(Name(reason.CauseFeatureId, catalog)).Append(reason.Kind == FeatureBlockReasonKind.RequestedOff ? " : 설정 Off" : " : 미구현");
                foreach (IReadOnlyList<string> path in reason.Paths)
                {
                    text.AppendLine();
                    for (int index = 0; index < path.Count; index++)
                    {
                        if (index > 0)
                        {
                            text.Append(" → ");
                        }

                        text.Append(Name(path[index], catalog));
                    }
                }
            }

            return text.Length == 0 ? "차단 원인 없음" : text.ToString();
        }

        private static string Name(string id, FeatureCatalog catalog)
        {
            FeatureDefinition definition;
            return catalog.Definitions.TryGetValue(id, out definition) ? definition.DocumentName + " (" + id + ")" : id;
        }
    }
}
