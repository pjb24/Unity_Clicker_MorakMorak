using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using HostFrame = MorakMorak.Tests.EditMode.SessionLifecycleHostTests.HostFrame;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeBootstrapStartupResumeTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string RootPrefix = "MorakMorak-BootstrapResume-";
        private const string Slot = "slot-0002";

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void PausedStartupInspectsOnceAfterResumeAndOnlyExplicitApprovalQueuesTheFirstSave(bool pauseDuringStorageSelection,
            bool loseCreateBeforeApproval)
        {
            string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.Combine(parent, RootPrefix + Guid.NewGuid().ToString("N"));
            var data = new ProductCompositionTestData();
            var assets = new List<TextAsset>();
            var workers = new Queue<Action>();
            var deliveries = new Queue<Action>();
            var publication = new PublicationDouble();
            int storageResolutions = 0;
            try
            {
                using (var frame = new HostFrame())
                {
                    var bootstrap = frame.Host.gameObject.AddComponent<PrototypeGameBootstrap>();
                    SetField(bootstrap, "_host", frame.Host);
                    SetField(bootstrap, "_controller", new PrototypeProductController(frame.Host, new ProgressSaveAdmission(),
                        workers.Enqueue, deliveries.Enqueue));
                    SetField(bootstrap, "_startupSlotId", Slot);
                    SetAsset(bootstrap, "_identifierProfile", data.Profile, assets);
                    SetAsset(bootstrap, "_featureGraph", data.Graph, assets);
                    SetAsset(bootstrap, "_gameRegistry", data.Registry, assets);
                    SetAsset(bootstrap, "_configuration", data.Configuration, assets);
                    SetAsset(bootstrap, "_policy", ProductCompositionTestData.Read("Assets/MorakMorak/Policies/PrototypePolicy.json"), assets);
                    bootstrap.ResolveProgressStorage = () =>
                    {
                        storageResolutions++;
                        if (pauseDuringStorageSelection && storageResolutions == 1) { frame.Pause(true); }
                        return PrototypeGameBootstrap.CreateProgressStorage(root, () => 37, _ => publication);
                    };

                    if (!pauseDuringStorageSelection) { frame.Pause(true); }
                    Invoke(bootstrap, "Start");
                    Invoke(bootstrap, "Update");
                    Assert.That(storageResolutions, Is.EqualTo(pauseDuringStorageSelection ? 1 : 0));
                    Assert.That(Directory.Exists(root), Is.False);
                    Assert.That(publication.CapabilityQueries, Is.Zero);
                    Assert.That(bootstrap.Current, Is.Null);
                    Assert.That(bootstrap.PendingStartup, Is.Null);

                    frame.Pause(false);
                    Invoke(bootstrap, "Update");
                    var choice = bootstrap.PendingStartup;
                    Assert.That(choice, Is.Not.Null);
                    Assert.That(choice.Kind, Is.EqualTo(PrototypeProductController.StartupChoiceKind.NewGame));
                    Assert.That(choice.Owner.SlotId, Is.EqualTo(Slot));
                    Assert.That(publication.CapabilityQueries, Is.EqualTo(1));
                    Assert.That(bootstrap.Current, Is.Null);
                    Assert.That(workers, Is.Empty);
                    string slotDirectory = Path.Combine(root, "saves", choice.Owner.GameId, Slot);
                    Assert.That(File.Exists(Path.Combine(slotDirectory, "progress.json")), Is.False);
                    Assert.That(Directory.Exists(Path.Combine(root, "saves", choice.Owner.GameId, "slot-0001")), Is.False);

                    frame.Pause(true);
                    ConfigurationTestData.Error(bootstrap.ConfirmStartup(choice), "SessionHostSuspended");
                    ConfigurationTestData.Error(bootstrap.InspectStartup(Slot), "SessionHostSuspended");
                    frame.Pause(false);
                    frame.Pause(false);
                    Invoke(bootstrap, "Update");
                    Invoke(bootstrap, "Update");
                    Assert.That(bootstrap.PendingStartup, Is.SameAs(choice));
                    Assert.That(bootstrap.Current, Is.Null);
                    Assert.That(storageResolutions, Is.EqualTo(pauseDuringStorageSelection ? 2 : 1));
                    Assert.That(publication.CapabilityQueries, Is.EqualTo(1));
                    Assert.That(workers, Is.Empty);
                    Assert.That(publication.Publishes, Is.Zero);

                    if (loseCreateBeforeApproval)
                    {
                        publication.SupportsCreate = false;
                        LogAssert.Expect(LogType.Error, "[PrototypeGameBootstrap] StorageCapabilityUnavailable Field=storage");
                        ConfigurationTestData.Error(bootstrap.ConfirmStartup(choice), "StorageCapabilityUnavailable");
                        frame.Pause(false);
                        Invoke(bootstrap, "Update");
                        Assert.That(bootstrap.PendingStartup, Is.Null);
                        Assert.That(bootstrap.Current, Is.Null);
                        Assert.That(workers, Is.Empty);
                        Assert.That(publication.Publishes, Is.Zero);
                        Assert.That(File.Exists(Path.Combine(slotDirectory, "progress.json")), Is.False);

                        publication.SupportsCreate = true;
                        ConfigurationTestData.Error(bootstrap.InspectStartup(Slot), "ProductStartupChoiceRequired");
                        var newChoice = bootstrap.PendingStartup;
                        Assert.That(newChoice, Is.Not.SameAs(choice));
                        LogAssert.Expect(LogType.Error, "[PrototypeGameBootstrap] ProductStartupChoiceStale Field=product.initialization");
                        ConfigurationTestData.Error(bootstrap.ConfirmStartup(choice), "ProductStartupChoiceStale");
                        Assert.That(bootstrap.PendingStartup, Is.SameAs(newChoice));
                        choice = newChoice;
                    }

                    var product = Valid(bootstrap.ConfirmStartup(choice));
                    Assert.That(product.StartupProgress.InitialSave, Is.Not.Null);
                    Assert.That(bootstrap.PendingStartup, Is.Null);
                    LogAssert.Expect(LogType.Error, "[PrototypeGameBootstrap] LiveConfigurationChangeNotSupported Field=product.initialization");
                    ConfigurationTestData.Error(bootstrap.ConfirmStartup(choice), "LiveConfigurationChangeNotSupported");
                    frame.Tick();
                    frame.Tick();
                    Assert.That(workers.Count, Is.EqualTo(1));
                    workers.Dequeue()();
                    deliveries.Dequeue()();
                    frame.Tick();
                    Assert.That(workers, Is.Empty);
                    Assert.That(publication.Publishes, Is.EqualTo(1));
                    Assert.That(product.Binding.LastSaveOutcome.Status,
                        Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed));
                    Assert.That(File.Exists(Path.Combine(slotDirectory, "progress.json")), Is.True);
                }
            }
            finally
            {
                foreach (var asset in assets) { UnityEngine.Object.DestroyImmediate(asset); }
                if (Directory.Exists(root))
                {
                    Assert.That(Path.GetDirectoryName(Path.GetFullPath(root)), Is.EqualTo(parent).IgnoreCase);
                    Assert.That(Path.GetFileName(root), Does.StartWith(RootPrefix));
                    Directory.Delete(root, recursive: true);
                }
            }
        }

        private static void Invoke(PrototypeGameBootstrap bootstrap, string name) =>
            typeof(PrototypeGameBootstrap).GetMethod(name, PrivateInstance).Invoke(bootstrap, null);

        private static void SetField(PrototypeGameBootstrap bootstrap, string name, object value) =>
            typeof(PrototypeGameBootstrap).GetField(name, PrivateInstance).SetValue(bootstrap, value);

        private static void SetAsset(PrototypeGameBootstrap bootstrap, string name, string text, List<TextAsset> assets)
        {
            var asset = new TextAsset(text) { name = name };
            assets.Add(asset);
            SetField(bootstrap, name, asset);
        }

        private sealed class PublicationDouble : IContextualProgressSaveFilePublication
        {
            internal int CapabilityQueries { get; private set; }
            internal int Publishes { get; private set; }
            internal bool SupportsCreate { get; set; } = true;

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory)
            {
                CapabilityQueries++;
                return SupportsCreate ? StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync : StorageGuarantees.None;
            }

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                Assert.That(context.Request.Mode, Is.EqualTo(StoragePublishMode.Create));
                var diagnostic = context.CheckBeforeMutation();
                if (diagnostic != null) { return StorageMutationResult.NotApplied(diagnostic); }
                File.Move(Path.Combine(context.OwnerDirectory, context.TemporaryName), Path.Combine(context.OwnerDirectory, context.CurrentName));
                Publishes++;
                return StorageMutationResult.Applied(StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync);
            }
        }
    }
}
