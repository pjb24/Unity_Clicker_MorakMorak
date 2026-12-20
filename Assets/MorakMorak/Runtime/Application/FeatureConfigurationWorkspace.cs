using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // Serialized owner requests only. A future GameSession owns this component and its applied value.
    // No live gameplay quantities/records or mutable global session state are stored here.
    public sealed class FeatureConfigurationWorkspace
    {
        private readonly IConfigurationCodec _codec;
        private readonly bool _allowTestSupport;
        private readonly FeatureEvaluationStamp.Scope _previewScope = new FeatureEvaluationStamp.Scope();
        private readonly FeatureEvaluationStamp.Scope _appliedScope = new FeatureEvaluationStamp.Scope();
        private int _previewRevision;
        private int _appliedRevision;
        private bool _executing;
        public ConfigurationDraft Draft
        {
            get;
            private set;
        }

        public PreparedFeatureConfiguration Prepared
        {
            get;
            private set;
        }

        public AppliedFeatureConfiguration Applied
        {
            get;
            private set;
        }

        public ConfigurationLifetime Lifetime
        {
            get;
            private set;
        }

        public FeatureConfigurationWorkspace(IConfigurationCodec codec, bool allowTestSupport = false)
        {
            if (codec == null)
            {
                throw new ArgumentNullException(nameof(codec));
            }

            _codec = codec;
            _allowTestSupport = allowTestSupport;
            Lifetime = ConfigurationLifetime.Editing;
        }

        public FeatureValidationResult<ConfigurationDraft> Edit(string text, IEnumerable<FeatureItemRequirement> items)
        {
            if (_executing)
            {
                return Fail<ConfigurationDraft>("ConfigurationRequestInProgress", "draft");
            }

            if (text == null || items == null)
            {
                return Fail<ConfigurationDraft>("InvalidShape", "draft");
            }

            FeatureValidationResult<ConfigurationRevisionRules.ConfigurationRevision> next = ConfigurationRevisionRules.Next(Draft == null ? 0 : Draft.Revision);
            if (!next.IsValid)
            {
                return FeatureValidationResult<ConfigurationDraft>.Failure(next.Error);
            }

            Draft = new ConfigurationDraft(text, next.Value.Value, items);
            // An older candidate can remain visible but can no longer be applied or saved.
            return FeatureValidationResult<ConfigurationDraft>.Success(Draft);
        }

        public FeatureValidationResult<PreparedFeatureConfiguration> Prepare(FeatureCatalog catalog, FeatureDependencyGraph graph, FeatureSupportInput support, int policyRevision)
        {
            if (Draft == null)
            {
                return Fail<PreparedFeatureConfiguration>("MissingConfigurationDraft", "draft");
            }

            return PrepareDraft(Draft, catalog, graph, support, policyRevision);
        }

        public FeatureValidationResult<PreparedFeatureConfiguration> Open(string text, IEnumerable<FeatureItemRequirement> items, FeatureCatalog catalog, FeatureDependencyGraph graph, FeatureSupportInput support, int policyRevision)
        {
            if (text == null || items == null)
            {
                return Fail<PreparedFeatureConfiguration>("InvalidShape", "draft");
            }

            FeatureValidationResult<ConfigurationRevisionRules.ConfigurationRevision> next = ConfigurationRevisionRules.Next(Draft == null ? 0 : Draft.Revision);
            if (!next.IsValid)
            {
                return FeatureValidationResult<PreparedFeatureConfiguration>.Failure(next.Error);
            }

            ConfigurationDraft draft = new ConfigurationDraft(text, next.Value.Value, items);
            FeatureValidationResult<PreparedFeatureConfiguration> result = PrepareDraft(draft, catalog, graph, support, policyRevision);
            if (result.IsValid)
            {
                Draft = draft;
            }

            return result;
        }

        private FeatureValidationResult<PreparedFeatureConfiguration> PrepareDraft(ConfigurationDraft draft, FeatureCatalog catalog, FeatureDependencyGraph graph, FeatureSupportInput support, int policyRevision)
        {
            if (_executing)
            {
                return Fail<PreparedFeatureConfiguration>("ConfigurationRequestInProgress", "draft");
            }

            if (catalog == null || graph == null)
            {
                return Fail<PreparedFeatureConfiguration>("MissingConfigurationEnvironment", "environment");
            }

            FeatureValidationResult<ConfigurationRevisionRules.ConfigurationRevision> next = ConfigurationRevisionRules.Next(_previewRevision);
            if (!next.IsValid)
            {
                return FeatureValidationResult<PreparedFeatureConfiguration>.Failure(next.Error);
            }

            FeatureValidationResult<object> parsed = _codec.Parse(draft.Text);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<PreparedFeatureConfiguration>.Failure(parsed.Error);
            }

            FeatureValidationResult<FeatureConfigurationSnapshot> validated = new FeatureConfigurationValidator(catalog).Validate(parsed.Value, support, draft.Items, graph.Revision, policyRevision);
            if (!validated.IsValid)
            {
                return FeatureValidationResult<PreparedFeatureConfiguration>.Failure(validated.Error);
            }

            FeatureValidationResult<FeatureAvailabilitySnapshot> evaluated = new FeatureAvailabilityEvaluator().Evaluate(validated.Value, graph, _previewScope, next.Value.Value);
            if (!evaluated.IsValid)
            {
                return FeatureValidationResult<PreparedFeatureConfiguration>.Failure(evaluated.Error);
            }

            PreparedFeatureConfiguration candidate = new PreparedFeatureConfiguration(this, draft, catalog, validated.Value, graph, evaluated.Value);
            _previewRevision = next.Value.Value;
            Prepared = candidate;
            return FeatureValidationResult<PreparedFeatureConfiguration>.Success(candidate);
        }

        public FeatureValidationResult<PreparedFeatureConfiguration> CheckCandidate(PreparedFeatureConfiguration candidate)
        {
            if (_executing)
            {
                return Fail<PreparedFeatureConfiguration>("ConfigurationRequestInProgress", "candidate");
            }

            if (candidate == null || candidate.Owner != this || !ReferenceEquals(candidate, Prepared) || Draft == null || candidate.Draft.Revision != Draft.Revision || candidate.Preview.Stamp.EvaluationRevision != _previewRevision)
            {
                return Fail<PreparedFeatureConfiguration>("StaleConfigurationCandidate", "candidate");
            }

            return FeatureValidationResult<PreparedFeatureConfiguration>.Success(candidate);
        }

        public FeatureValidationResult<AppliedFeatureConfiguration> Apply(PreparedFeatureConfiguration candidate, ConfigurationRestoreContext context)
        {
            FeatureValidationResult<PreparedFeatureConfiguration> current = CheckCandidate(candidate);
            if (!current.IsValid)
            {
                return FeatureValidationResult<AppliedFeatureConfiguration>.Failure(current.Error);
            }

            if (Lifetime != ConfigurationLifetime.Editing && Lifetime != ConfigurationLifetime.Initializing)
            {
                return Fail<AppliedFeatureConfiguration>("LiveConfigurationChangeNotSupported", "lifetime");
            }

            if (context == null || !context.IsKnown)
            {
                return Fail<AppliedFeatureConfiguration>("CompatibilityReviewRequired", "restore");
            }

            if (candidate.Configuration.IsTestSupport && !_allowTestSupport)
            {
                return Fail<AppliedFeatureConfiguration>("TestFeatureSupportNotAllowed", "support");
            }

            FeatureDiagnostic conflict = Applied == null ? null : Compare(Applied.Candidate, candidate, false);
            if (conflict != null)
            {
                return FeatureValidationResult<AppliedFeatureConfiguration>.Failure(conflict);
            }

            if (context.HasProgress)
            {
                conflict = Compare(context.Source.Candidate, candidate, true);
                if (conflict != null)
                {
                    return FeatureValidationResult<AppliedFeatureConfiguration>.Failure(conflict);
                }
            }

            FeatureValidationResult<ConfigurationRevisionRules.ConfigurationRevision> next = ConfigurationRevisionRules.Next(_appliedRevision);
            if (!next.IsValid)
            {
                return FeatureValidationResult<AppliedFeatureConfiguration>.Failure(next.Error);
            }

            FeatureValidationResult<FeatureAvailabilitySnapshot> result = new FeatureAvailabilityEvaluator().Evaluate(candidate.Configuration, candidate.Graph, _appliedScope, next.Value.Value);
            if (!result.IsValid)
            {
                return FeatureValidationResult<AppliedFeatureConfiguration>.Failure(result.Error);
            }

            AppliedFeatureConfiguration applied = new AppliedFeatureConfiguration(candidate, result.Value);
            _appliedRevision = next.Value.Value;
            Applied = applied;
            return FeatureValidationResult<AppliedFeatureConfiguration>.Success(applied);
        }

        internal static FeatureDiagnostic Compare(PreparedFeatureConfiguration before, PreparedFeatureConfiguration after, bool progress)
        {
            FeatureRevisionStamp left = before.Configuration.Revision, right = after.Configuration.Revision;
            if (left.GameId != right.GameId)
            {
                return new FeatureDiagnostic("ConfigurationOwnerMismatch", "configuration.gameId", right.GameId);
            }

            int[] oldVersions = {left.ContentRevision, left.GraphRevision, left.SupportRevision, left.PolicyRevision};
            int[] newVersions = {right.ContentRevision, right.GraphRevision, right.SupportRevision, right.PolicyRevision};
            string[] oldKeys = {before.Identity.Definition, before.Identity.Graph, before.Identity.Support, before.Identity.Policy};
            string[] newKeys = {after.Identity.Definition, after.Identity.Graph, after.Identity.Support, after.Identity.Policy};
            string[] fields = {"contentRevision", "graphRevision", "supportRevision", "policyRevision"};
            for (int index = 0; index < fields.Length; index++)
            {
                if (newVersions[index] < oldVersions[index])
                {
                    return new FeatureDiagnostic("StaleConfigurationRevision", fields[index]);
                }

                if (newVersions[index] == oldVersions[index] && newKeys[index] != oldKeys[index])
                {
                    return new FeatureDiagnostic("ConfigurationRevisionConflict", fields[index]);
                }

                if (progress && (newVersions[index] != oldVersions[index] || newKeys[index] != oldKeys[index]))
                {
                    return new FeatureDiagnostic("CompatibilityReviewRequired", fields[index]);
                }
            }

            return null;
        }

        public FeatureValidationResult<ConfigurationLifetimeValue> Transition(ConfigurationLifetime next)
        {
            if (_executing)
            {
                return Fail<ConfigurationLifetimeValue>("ConfigurationRequestInProgress", "lifetime");
            }

            bool valid = Lifetime == ConfigurationLifetime.Editing && next == ConfigurationLifetime.Initializing || Lifetime == ConfigurationLifetime.Initializing && next == ConfigurationLifetime.Running && Applied != null || Lifetime == ConfigurationLifetime.Running && (next == ConfigurationLifetime.Suspended || next == ConfigurationLifetime.Closing) || Lifetime == ConfigurationLifetime.Suspended && (next == ConfigurationLifetime.Running || next == ConfigurationLifetime.Closing) || (Lifetime == ConfigurationLifetime.Closing || Lifetime == ConfigurationLifetime.Initializing) && next == ConfigurationLifetime.Closed;
            if (!valid)
            {
                return Fail<ConfigurationLifetimeValue>("InvalidConfigurationLifetime", "lifetime");
            }

            Lifetime = next;
            return FeatureValidationResult<ConfigurationLifetimeValue>.Success(new ConfigurationLifetimeValue(next));
        }

        public FeatureValidationResult<FeatureExecutionReceipt> ExecuteFeature(AppliedFeatureConfiguration expected, string featureId, Action handler)
        {
            return Execute(expected, featureId, null, null, false, handler);
        }

        public FeatureValidationResult<FeatureExecutionReceipt> ExecuteItem(AppliedFeatureConfiguration expected, string ownerFeatureId, string contentId, string areaKey, Action handler)
        {
            return Execute(expected, ownerFeatureId, contentId, areaKey, true, handler);
        }

        public FeatureValidationResult<FeatureExecutionReceipt> CheckFeature(AppliedFeatureConfiguration expected, string featureId)
        {
            return CheckExecution(expected, featureId, null, null, false, true);
        }

        public FeatureValidationResult<FeatureExecutionReceipt> CheckItem(AppliedFeatureConfiguration expected, string featureId, string contentId, string areaKey)
        {
            return CheckExecution(expected, featureId, contentId, areaKey, true, true);
        }

        public FeatureValidationResult<OfflineProductionFeatures> CheckOfflineProduction(AppliedFeatureConfiguration expected)
        {
            var error = CheckExecutionContext(expected);
            if (error != null)
            {
                return FeatureValidationResult<OfflineProductionFeatures>.Failure(error);
            }

            return OfflineProductionFeatures.FromEvaluation(expected.Candidate.Catalog, expected.Availability);
        }

        private FeatureDiagnostic CheckExecutionContext(AppliedFeatureConfiguration expected)
        {
            if (_executing)
            {
                return new FeatureDiagnostic("ConfigurationRequestInProgress", "execution");
            }

            if (Lifetime != ConfigurationLifetime.Running)
            {
                return new FeatureDiagnostic("ConfigurationNotRunning", "lifetime");
            }

            if (expected == null || !ReferenceEquals(expected, Applied))
            {
                return new FeatureDiagnostic("StaleFeatureEvaluation", "execution.evaluation");
            }

            return null;
        }

        private FeatureValidationResult<FeatureExecutionReceipt> CheckExecution(AppliedFeatureConfiguration expected, string featureId, string contentId, string areaKey, bool item, bool handlerPresent)
        {
            var context = CheckExecutionContext(expected);
            if (context != null)
            {
                return FeatureValidationResult<FeatureExecutionReceipt>.Failure(context);
            }

            if (!handlerPresent)
            {
                return Fail<FeatureExecutionReceipt>("MissingFeatureHandler", "execution.handler");
            }

            FeatureAvailabilityState feature;
            if (featureId == null || !Applied.Availability.Features.TryGetValue(featureId, out feature))
            {
                return Fail<FeatureExecutionReceipt>("UnknownFeature", "execution.featureId");
            }

            if (!feature.IsAvailable)
            {
                return Fail<FeatureExecutionReceipt>("FeatureUnavailable", "execution.featureId");
            }

            if (item)
            {
                if ((contentId == null) == (areaKey == null))
                {
                    return Fail<FeatureExecutionReceipt>("InvalidItemKey", "execution.item");
                }

                FeatureItemAvailabilityState found = null;
                foreach (FeatureItemAvailabilityState state in Applied.Availability.Items)
                {
                    if (state.Requirement.OwnerFeatureId == featureId && state.Requirement.ContentId == contentId && state.Requirement.AreaKey == areaKey)
                    {
                        found = state;
                        break;
                    }
                }

                if (found == null)
                {
                    return Fail<FeatureExecutionReceipt>("UnknownItemRequirement", "execution.item");
                }

                if (!found.IsAvailable)
                {
                    return Fail<FeatureExecutionReceipt>("FeatureItemUnavailable", "execution.item");
                }
            }

            FeatureExecutionReceipt receipt = new FeatureExecutionReceipt(Applied.Availability.Stamp, featureId, contentId, areaKey);
            return FeatureValidationResult<FeatureExecutionReceipt>.Success(receipt);
        }

        private FeatureValidationResult<FeatureExecutionReceipt> Execute(AppliedFeatureConfiguration expected, string featureId, string contentId, string areaKey, bool item, Action handler)
        {
            FeatureValidationResult<FeatureExecutionReceipt> admission = CheckExecution(expected, featureId, contentId, areaKey, item, handler != null);
            if (!admission.IsValid)
            {
                return admission;
            }
            FeatureExecutionReceipt receipt = admission.Value;
            _executing = true;
            try
            {
                handler();
            }
            finally
            {
                _executing = false;
            }

            return FeatureValidationResult<FeatureExecutionReceipt>.Success(receipt);
        }

        internal FeatureValidationResult<string> Encode(PreparedFeatureConfiguration candidate)
        {
            FeatureValidationResult<PreparedFeatureConfiguration> current = CheckCandidate(candidate);
            if (!current.IsValid)
            {
                return FeatureValidationResult<string>.Failure(current.Error);
            }

            FeatureValidationResult<string> encoded = _codec.Encode(candidate.Configuration);
            if (!encoded.IsValid)
            {
                return encoded;
            }

            FeatureValidationResult<object> parsed = _codec.Parse(encoded.Value);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<string>.Failure(parsed.Error);
            }

            FeatureConfigurationSnapshot original = candidate.Configuration;
            FeatureSupportInput support = new FeatureSupportInput(original.Revision.SupportRevision, original.IsTestSupport, original.Support);
            FeatureValidationResult<FeatureConfigurationSnapshot> roundTrip = new FeatureConfigurationValidator(candidate.Catalog).Validate(parsed.Value, support, original.Items, original.Revision.GraphRevision, original.Revision.PolicyRevision);
            if (!roundTrip.IsValid)
            {
                return FeatureValidationResult<string>.Failure(roundTrip.Error);
            }

            ConfigurationBundleIdentity identity = new ConfigurationBundleIdentity(roundTrip.Value, candidate.Graph, candidate.Catalog);
            if (identity.Definition != candidate.Identity.Definition || roundTrip.Value.ThemeId != original.ThemeId || roundTrip.Value.Revision.ContentRevision != original.Revision.ContentRevision || roundTrip.Value.Revision.GameId != original.Revision.GameId)
            {
                return Fail<string>("ConfigurationRoundTripMismatch", "configuration");
            }

            return encoded;
        }

        private static FeatureValidationResult<T> Fail<T>(string code, string field)
            where T : class
        {
            return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, field));
        }

        public sealed class ConfigurationLifetimeValue
        {
            public ConfigurationLifetime Value
            {
                get;
            }

            internal ConfigurationLifetimeValue(ConfigurationLifetime value)
            {
                Value = value;
            }
        }
    }
}
