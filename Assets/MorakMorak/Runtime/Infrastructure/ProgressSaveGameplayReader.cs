using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;
using static MorakMorak.Infrastructure.ProgressSaveScalars;

namespace MorakMorak.Infrastructure
{
    // Reads detached values from parsed save objects. Definition and fact reconciliation belongs to candidate validation.
    public sealed class ProgressSaveGameplayReader
    {
        private static readonly string[] StateFields = { "resourceId", "balance", "automations" };
        private static readonly string[] AutomationStateFields = { "contentId", "owned", "purchaseIndex", "groups" };
        private static readonly string[] GroupFields = { "automationId", "resourceId", "definitionIdentity", "quantity", "period", "production", "progress" };
        private static readonly string[] FactsFields = { "resourceId", "tapCount", "tapAcquired", "productionAcquired", "totalAcquired", "purchaseSpent", "automations" };
        private static readonly string[] AutomationFactsFields = { "contentId", "purchases", "spent", "produced", "completedUnitCycles" };

        public FeatureValidationResult<ProgressSaveState> ReadState(object value, NumericBudget budget)
        {
            return ReadState(value, new ProgressSaveReadWork(budget));
        }

        internal FeatureValidationResult<ProgressSaveState> ReadState(object value, ProgressSaveReadWork work)
        {
            const string path = "#/payload/state";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, StateFields);
                string resourceId = ReadId(fields["resourceId"], "resource", path + "/resourceId");
                ExactValue balance = ReadRatio(fields["balance"], path + "/balance", work);
                var automations = ReadAutomations(fields["automations"], path + "/automations", work, ReadAutomationState);
                return FeatureValidationResult<ProgressSaveState>.Success(new ProgressSaveState(resourceId, balance, automations));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveState>(error.Code, error.Field);
            }
        }

        public FeatureValidationResult<ProgressSaveFacts> ReadFacts(object value, NumericBudget budget)
        {
            return ReadFacts(value, new ProgressSaveReadWork(budget));
        }

        internal FeatureValidationResult<ProgressSaveFacts> ReadFacts(object value, ProgressSaveReadWork work)
        {
            const string path = "#/payload/facts";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, FactsFields);
                string resourceId = ReadId(fields["resourceId"], "resource", path + "/resourceId");
                BigInteger tapCount = ReadCount(fields["tapCount"], path + "/tapCount");
                ExactValue tapAcquired = ReadRatio(fields["tapAcquired"], path + "/tapAcquired", work);
                ExactValue productionAcquired = ReadRatio(fields["productionAcquired"], path + "/productionAcquired", work);
                ExactValue totalAcquired = ReadRatio(fields["totalAcquired"], path + "/totalAcquired", work);
                ExactValue purchaseSpent = ReadRatio(fields["purchaseSpent"], path + "/purchaseSpent", work);
                var automations = ReadAutomations(fields["automations"], path + "/automations", work, ReadAutomationFacts);
                return FeatureValidationResult<ProgressSaveFacts>.Success(new ProgressSaveFacts(resourceId, tapCount, tapAcquired,
                    productionAcquired, totalAcquired, purchaseSpent, automations));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveFacts>(error.Code, error.Field);
            }
        }

        private static List<T> ReadAutomations<T>(object value, string path, ProgressSaveReadWork work,
            Func<Dictionary<string, object>, string, string, ProgressSaveReadWork, T> read)
        {
            object[] items = ArrayValue(value, path);
            if (items.Length > PrototypePolicyLimits.MaximumAutomations)
            {
                throw new InvalidField("InvalidShape", path);
            }

            var automations = new List<T>(items.Length);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < items.Length; index++)
            {
                string itemPath = Item(path, index);
                var fields = Object(items[index], itemPath);
                string idPath = itemPath + "/contentId";
                string id = ReadId(Required(fields, "contentId", itemPath), "automation", idPath);
                if (!ids.Add(id))
                {
                    throw new InvalidField("DuplicateGameplayContent", idPath);
                }

                automations.Add(read(fields, id, itemPath, work));
            }

            return automations;
        }

        private static AutomationState ReadAutomationState(Dictionary<string, object> fields, string id, string path, ProgressSaveReadWork work)
        {
            Fields(fields, path, AutomationStateFields);
            BigInteger owned = ReadCount(fields["owned"], path + "/owned");
            BigInteger purchaseIndex = ReadCount(fields["purchaseIndex"], path + "/purchaseIndex");
            string groupsPath = path + "/groups";
            object[] groups = ArrayValue(fields["groups"], groupsPath);
            if (groups.Length > 1)
            {
                throw new InvalidField("InvalidShape", groupsPath);
            }

            var production = groups.Length == 0 ? Array.Empty<ProductionGroup>() : new[] { ReadGroup(groups[0], groupsPath + "/0", work) };
            return new AutomationState(id, owned, purchaseIndex, production);
        }

        private static ProductionGroup ReadGroup(object value, string path, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, GroupFields);
            string automationId = ReadId(fields["automationId"], "automation", path + "/automationId");
            string resourceId = ReadId(fields["resourceId"], "resource", path + "/resourceId");
            string identity = ReadDefinitionIdentity(fields["definitionIdentity"], path + "/definitionIdentity");
            BigInteger quantity = ReadCount(fields["quantity"], path + "/quantity", positive: true);
            ExactValue period = ReadRatio(fields["period"], path + "/period", work, positive: true);
            ExactValue production = ReadRatio(fields["production"], path + "/production", work, positive: true);
            ExactValue progress = ReadRatio(fields["progress"], path + "/progress", work);
            return new ProductionGroup(automationId, resourceId, identity, quantity, period, production, progress);
        }

        private static AutomationFacts ReadAutomationFacts(Dictionary<string, object> fields, string id, string path, ProgressSaveReadWork work)
        {
            Fields(fields, path, AutomationFactsFields);
            BigInteger purchases = ReadCount(fields["purchases"], path + "/purchases");
            ExactValue spent = ReadRatio(fields["spent"], path + "/spent", work);
            ExactValue produced = ReadRatio(fields["produced"], path + "/produced", work);
            BigInteger cycles = ReadCount(fields["completedUnitCycles"], path + "/completedUnitCycles");
            return new AutomationFacts(id, purchases, spent, produced, cycles);
        }
    }
}
