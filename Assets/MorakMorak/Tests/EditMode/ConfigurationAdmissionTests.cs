using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ConfigurationAdmissionTests
    {
        [Test]
        public void CheckAndExecute_UseSameAppliedAndFeatureItemRulesWithoutFakeHandlers()
        {
            var data = new ConfigurationTestData();
            var workspace = ConfigurationTestData.Workspace();
            var item = new FeatureItemRequirement("feature-0005", "resource-0001", null, new string[0]);
            var applied = data.Apply(workspace, data.Open(workspace, PrototypeSupplyTestData.ConfigurationText(), items: new[] { item }));
            ConfigurationTestData.Running(workspace);
            Assert.That(workspace.CheckFeature(applied, "feature-0005").IsValid, Is.True);
            Assert.That(workspace.CheckItem(applied, "feature-0005", "resource-0001", null).IsValid, Is.True);
            int calls = 0;
            Assert.That(workspace.ExecuteItem(applied, "feature-0005", "resource-0001", null, () => calls++).IsValid, Is.True);
            Assert.That(calls, Is.EqualTo(1));
            ConfigurationTestData.Error(workspace.CheckItem(applied, "feature-0005", "automation-0001", null), "UnknownItemRequirement");
            ConfigurationTestData.Error(workspace.ExecuteItem(applied, "feature-0005", "automation-0001", null, () => calls++), "UnknownItemRequirement");
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void AdmissionAndExecute_KeepReentryRunningAppliedHandlerErrorPriority()
        {
            var data = new ConfigurationTestData();
            var workspace = ConfigurationTestData.Workspace();
            var applied = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(resource: false)));
            ConfigurationTestData.Error(workspace.CheckFeature(null, null), "ConfigurationNotRunning");
            ConfigurationTestData.Running(workspace);
            ConfigurationTestData.Error(workspace.CheckFeature(null, null), "StaleFeatureEvaluation");
            ConfigurationTestData.Error(workspace.ExecuteFeature(applied, "feature-0005", null), "MissingFeatureHandler");
            ConfigurationTestData.Error(workspace.CheckFeature(applied, "feature-0005"), "FeatureUnavailable");
            var running = ConfigurationTestData.Workspace();
            var active = data.Apply(running, data.Open(running, ConfigurationTestData.Definition()));
            ConfigurationTestData.Running(running);
            running.ExecuteFeature(active, "feature-0005", () =>
            {
                ConfigurationTestData.Error(running.CheckFeature(null, null), "ConfigurationRequestInProgress");
                ConfigurationTestData.Error(running.ExecuteFeature(null, null, null), "ConfigurationRequestInProgress");
            });
        }
    }
}
