using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Resolves roles through the existing catalog; never assigns permanent IDs.
    public sealed class FeatureItemRequirementBuilder
    {
        private readonly FeatureCatalog _catalog;
        public FeatureItemRequirementBuilder(FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _catalog = catalog;
        }

        public FeatureValidationResult<FeatureItemRequirement> Statistics(string area)
        {
            return Build(() =>
            {
                if (area != "overall" && area != "tap" && area != "automation")
                {
                    FeatureInputReader.Fail("InvalidItemKey", "statistics.areaKey");
                }

                string[] requirements = area == "overall" ? new string[0] : new[]{Feature(area == "tap" ? "TapResource" : "AutomaticProduction")};
                return new FeatureItemRequirement(Feature("GrowthStatistics"), null, area, requirements);
            }

            );
        }

        public FeatureValidationResult<FeatureItemRequirement> PurchaseTarget(string ownerDocumentName, string contentId, string purchaseFeatureId)
        {
            return Build(() =>
            {
                if (ownerDocumentName != "AutoPurchase" && ownerDocumentName != "PurchaseLimit")
                {
                    FeatureInputReader.Fail("InvalidItemOwner", "purchase.owner");
                }

                Content(contentId, "purchase.contentId");
                FeatureDefinition purchase = Registered(purchaseFeatureId, "purchase.purchaseFeatureId");
                if (Array.IndexOf(new[]{"AutomationPurchase", "TapUpgrade", "ProductionUpgrade", "AutomationCooldownUpgrade", "CriticalTapUpgrade"}, purchase.DocumentName) < 0)
                {
                    FeatureInputReader.Fail("InvalidPurchaseFeature", "purchase.purchaseFeatureId", purchaseFeatureId);
                }

                return new FeatureItemRequirement(Feature(ownerDocumentName), contentId, null, new[]{purchaseFeatureId});
            }

            );
        }

        public FeatureValidationResult<FeatureItemRequirement> Conditional(string ownerDocumentName, string contentId, IEnumerable<string> conditionFeatureIds, IEnumerable<string> effectFeatureIds)
        {
            return Build(() =>
            {
                if (Array.IndexOf(new[]{"Achievements", "MilestoneBonus", "ConditionalUnlock", "CriticalTapBonus", "ProductionReward", "CooldownReward"}, ownerDocumentName) < 0)
                {
                    FeatureInputReader.Fail("InvalidItemOwner", "conditional.owner");
                }

                Content(contentId, "conditional.contentId");
                SortedSet<string> combined = new SortedSet<string>(StringComparer.Ordinal);
                AddRequirements(combined, conditionFeatureIds, "conditional.conditionFeatureIds");
                AddRequirements(combined, effectFeatureIds, "conditional.effectFeatureIds");
                if (ownerDocumentName == "ProductionReward" || ownerDocumentName == "CooldownReward")
                {
                    combined.Add(Feature("Conditions"));
                }

                return new FeatureItemRequirement(Feature(ownerDocumentName), contentId, null, combined);
            }

            );
        }

        public FeatureValidationResult<FeatureItemRequirement> InventoryItem(string contentId, string itemFeatureId)
        {
            return Build(() =>
            {
                Content(contentId, "inventory.contentId");
                if (_catalog.IdentifierRules.ContentKind(contentId) != "item")
                {
                    FeatureInputReader.Fail("ReferenceKindMismatch", "inventory.contentId", contentId);
                }

                FeatureDefinition item = Registered(itemFeatureId, "inventory.itemFeatureId");
                if (item.DocumentName != "ProductionBoostItem" && item.DocumentName != "InstantResourceItem")
                {
                    FeatureInputReader.Fail("InvalidItemEffectFeature", "inventory.itemFeatureId", itemFeatureId);
                }

                return new FeatureItemRequirement(Feature("Inventory"), contentId, null, new[]{itemFeatureId});
            }

            );
        }

        private static FeatureValidationResult<FeatureItemRequirement> Build(Func<FeatureItemRequirement> build)
        {
            try
            {
                return FeatureValidationResult<FeatureItemRequirement>.Success(build());
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<FeatureItemRequirement>.Failure(error.Diagnostic);
            }
        }

        internal void AssertRoleRequirements(FeatureItemRequirement item, string field)
        {
            FeatureDefinition owner = Registered(item.OwnerFeatureId, field + ".ownerFeatureId");
            if (item.AreaKey == "tap" || item.AreaKey == "automation")
            {
                string required = Feature(item.AreaKey == "tap" ? "TapResource" : "AutomaticProduction");
                if (!new HashSet<string>(item.AdditionalFeatureIds, StringComparer.Ordinal).Contains(required))
                {
                    FeatureInputReader.Fail("MissingItemFeatureRequirement", field + ".additionalFeatureIds", item.OwnerFeatureId, required);
                }
            }

            if (owner.DocumentName == "AutoPurchase" || owner.DocumentName == "PurchaseLimit" || owner.DocumentName == "Inventory")
            {
                if (owner.DocumentName == "Inventory" && _catalog.IdentifierRules.ContentKind(item.ContentId) != "item")
                {
                    FeatureInputReader.Fail("ReferenceKindMismatch", field + ".contentId", item.OwnerFeatureId, item.ContentId);
                }

                bool found = false;
                foreach (string id in item.AdditionalFeatureIds)
                {
                    string role = _catalog.Definitions[id].DocumentName;
                    bool applicable = owner.DocumentName == "Inventory" ? role == "ProductionBoostItem" || role == "InstantResourceItem" : Array.IndexOf(new[]{"AutomationPurchase", "TapUpgrade", "ProductionUpgrade", "AutomationCooldownUpgrade", "CriticalTapUpgrade"}, role) >= 0;
                    found |= applicable;
                }

                if (!found)
                {
                    FeatureInputReader.Fail("MissingItemFeatureRequirement", field + ".additionalFeatureIds", item.OwnerFeatureId);
                }
            }
        }

        private void AddRequirements(SortedSet<string> combined, IEnumerable<string> input, string field)
        {
            if (input == null)
            {
                FeatureInputReader.Fail("InvalidShape", field);
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            int index = 0;
            foreach (string id in input)
            {
                if (index >= FeatureInputReader.MaximumItemRequirements)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", field);
                }

                Registered(id, field + "[" + index + "]");
                if (!seen.Add(id))
                {
                    FeatureInputReader.Fail("DuplicateItemFeatureRequirement", field + "[" + index + "]", id);
                }

                combined.Add(id);
                if (combined.Count > FeatureInputReader.MaximumItemRequirements)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", field);
                }

                index++;
            }
        }

        private FeatureDefinition Registered(string id, string field)
        {
            FeatureInputReader.Identifier(id, "feature", field, _catalog.IdentifierRules);
            FeatureDefinition definition;
            if (!_catalog.Definitions.TryGetValue(id, out definition))
            {
                FeatureInputReader.Fail("UnknownFeature", field, id);
            }

            return definition;
        }

        private void Content(string id, string field)
        {
            FeatureInputReader.Identifier(id, "content", field, _catalog.IdentifierRules);
        }

        private string Feature(string documentName)
        {
            foreach (FeatureDefinition definition in _catalog.Definitions.Values)
            {
                if (definition.DocumentName == documentName)
                {
                    return definition.Id;
                }
            }

            FeatureInputReader.Fail("MissingFeatureRole", "catalog." + documentName);
            return null;
        }
    }
}
