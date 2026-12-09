using System;
using System.Collections.Generic;
using System.Reflection;
using MorakMorak.Bootstrap;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerObservationHostTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        [Test]
        public void DisabledHost_ReturnsBeforeLeaseAndClockAndAwakeCannotRestartCapture()
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                Invoke(rig.Host, "Awake"); // Pinned Resources profile is OFF; no build-mode dependency.
                Assert.That(rig.Host.ObservationStatus, Is.EqualTo("Disabled"));
                int calls = 0;
                using (var session = new PlayerObservationSession(false, () => { calls++; return 0; }, line => calls++))
                {
                    Set(rig.Host, session);
                    Invoke(rig.Host, "AdvanceObservation", new Func<PrototypeProductComposition, VisualElement, bool>((p, r) => { calls++; throw new Exception(); }));
                    Assert.That(calls, Is.Zero);
                }
                var active = new PlayerObservationSession(true, () => 0, line => { }); Set(rig.Host, active);
                Invoke(rig.Host, "Awake"); Assert.That(rig.Host.ObservationStatus, Is.EqualTo("Ready"));
                rig.Host.StopObservation(); Assert.That(rig.Host.ObservationStatus, Is.EqualTo("Stopped"));
            }
        }
        [TestCase("disable")]
        [TestCase("retry")]
        [TestCase("root")]
        [TestCase("product")]
        public void Rebinding_ChangesSegmentPreservesCaptureQuotaAndMapsActualExecution(string change)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var other = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                double now = 0; var lines = new List<string>(); int clocks = 0;
                var session = new PlayerObservationSession(true, () => { clocks++; return now; }, lines.Add); Set(rig.Host, session);
                rig.Frame(); f.Layout(); Frame(rig.Host, f.Run.Product, f.Root);
                Assert.That(lines.Count, Is.EqualTo(5)); var first = Parse(lines[0]); string capture = (string)first["captureId"];
                var rootBefore = f.Run.Current; int reads = f.Run.Inputs.Clock.Reads, utc = f.Run.Inputs.Clock.UtcReads;
                var old = rig.Owner;
                if (change == "disable")
                {
                    rig.Disable(); int before = clocks; Frame(rig.Host, f.Run.Product, f.Root);
                    Assert.That(clocks, Is.EqualTo(before)); rig.Host.enabled = true;
                }
                if (change == "retry") { rig.Host.RetryPresentationBinding(); }
                var run = change == "product" ? other.Run : f.Run; var tree = change == "root" ? other.Root : f.Root;
                rig.Frame(run, tree); f.Layout(); other.Layout();
                Frame(rig.Host, run.Product, tree); Assert.That(lines.Count, Is.EqualTo(5)); // Same time cannot reset cadence.
                now = 1; Frame(rig.Host, run.Product, tree);
                Assert.That(session.Attempts, Is.EqualTo(2)); Assert.That(lines.Count, Is.EqualTo(10));
                var second = Parse(lines[5]);
                Assert.That(second["captureId"], Is.EqualTo(capture)); Assert.That(second["segmentId"], Is.EqualTo("2"));
                Assert.That(second["execution"], Is.EqualTo(change == "product" ? "2" : "1"));
                Assert.That(second["presentationGeneration"], Is.EqualTo("2")); Assert.That(old.IsClosed, Is.True);
                Assert.That(f.Run.Current, Is.SameAs(rootBefore)); Assert.That(f.Run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(f.Run.Inputs.Clock.UtcReads, Is.EqualTo(utc));
            }
        }
        [TestCase("OnApplicationPause", true, false)]
        [TestCase("OnApplicationFocus", false, true)]
        public void PauseOrFocusLoss_StopsPortsAndResumesOnlyLatestSample(string callback, bool stop, bool resume)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                double now = 0; int clocks = 0; var lines = new List<string>();
                var session = new PlayerObservationSession(true, () => { clocks++; return now; }, lines.Add); Set(rig.Host, session);
                rig.Frame(); f.Layout(); Frame(rig.Host, f.Run.Product, f.Root); var root = f.Run.Current;
                Invoke(rig.Host, callback, stop); int before = clocks;
                now = 100; Frame(rig.Host, f.Run.Product, f.Root); Assert.That(clocks, Is.EqualTo(before)); Assert.That(lines.Count, Is.EqualTo(5));
                Invoke(rig.Host, callback, resume); Frame(rig.Host, f.Run.Product, f.Root); Frame(rig.Host, f.Run.Product, f.Root);
                Assert.That(session.Attempts, Is.EqualTo(2)); Assert.That(lines.Count, Is.EqualTo(10)); Assert.That(f.Run.Current, Is.SameAs(root));
                Assert.That(Parse(lines[5])["observationId"], Is.EqualTo("2"));
            }
        }
        [Test]
        public void RetryDuringFormatting_DropsOldFrameAndFreshOwnerUsesNextAttempt()
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                double now = 0; var lines = new List<string>(); bool retry = true;
                var session = new PlayerObservationSession(true, () => now, lines.Add, (o, c, s, i, e) =>
                {
                    var packet = PlayerObservationFormatter.Format(o, c, s, i, e);
                    if (retry) { rig.Host.RetryPresentationBinding(); retry = false; }
                    return packet;
                }); Set(rig.Host, session);
                rig.Frame(); f.Layout(); var before = f.Run.Current;
                Frame(rig.Host, f.Run.Product, f.Root); Assert.That(lines.Count, Is.Zero); Assert.That(session.Attempts, Is.EqualTo(1));
                now = 1; rig.Frame(); f.Layout(); Frame(rig.Host, f.Run.Product, f.Root);
                Assert.That(lines.Count, Is.EqualTo(5)); Assert.That(Parse(lines[0])["observationId"], Is.EqualTo("2"));
                Assert.That(Parse(lines[0])["presentationGeneration"], Is.EqualTo("2")); Assert.That(f.Run.Current, Is.SameAs(before));
            }
        }
        [Test]
        public void PauseDuringFirstPart_LeavesIncompleteOldFrameAndNeverReplaysItsRemainder()
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                double now = 0; bool pause = true; var lines = new List<string>();
                var session = new PlayerObservationSession(true, () => now, line =>
                { lines.Add(line); if (pause) { pause = false; Invoke(rig.Host, "OnApplicationPause", true); } }); Set(rig.Host, session);
                rig.Frame(); f.Layout(); Frame(rig.Host, f.Run.Product, f.Root);
                Assert.That(lines.Count, Is.EqualTo(1)); Assert.That(Parse(lines[0])["parts"], Is.EqualTo(5L));
                Invoke(rig.Host, "OnApplicationPause", false); now = 1; Frame(rig.Host, f.Run.Product, f.Root);
                Assert.That(lines.Count, Is.EqualTo(6)); Assert.That(Parse(lines[1])["part"], Is.EqualTo(1L));
                Assert.That(Parse(lines[1])["observationId"], Is.EqualTo("2"));
            }
        }
        [Test]
        public void SinkFailure_PreservesGameHostAndStopsDiagnosticsWithoutLoggingRecursion()
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                int writes = 0; var session = new PlayerObservationSession(true, () => 0,
                    line => { writes++; throw new InvalidOperationException("fixture sink"); }); Set(rig.Host, session);
                rig.Frame(); f.Layout(); var root = f.Run.Current; var owner = rig.Owner;
                int reads = f.Run.Inputs.Clock.Reads, utc = f.Run.Inputs.Clock.UtcReads;
                Frame(rig.Host, f.Run.Product, f.Root); Frame(rig.Host, f.Run.Product, f.Root);
                Assert.That(rig.Host.ObservationStatus, Is.EqualTo("SinkFailed")); Assert.That(writes, Is.EqualTo(1));
                Assert.That(rig.Host.LastError, Is.Null); Assert.That(rig.Owner, Is.SameAs(owner)); Assert.That(owner.IsPublished, Is.True);
                Assert.That(f.Run.Current, Is.SameAs(root)); Assert.That(f.Run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(f.Run.Inputs.Clock.UtcReads, Is.EqualTo(utc));
                Invoke(rig.Host, "OnDestroy"); Assert.That(session.Status, Is.EqualTo("Disposed"));
            }
        }
        private static void Set(PlayerGameplayHost host, PlayerObservationSession session)
        { typeof(PlayerGameplayHost).GetField("_observation", PrivateInstance).SetValue(host, session); }
        private static void Invoke(PlayerGameplayHost host, string name, params object[] arguments)
        {
            var method = typeof(PlayerGameplayHost).GetMethod(name, PrivateInstance); Assert.That(method, Is.Not.Null, name);
            method.Invoke(host, arguments);
        }
        private static void Frame(PlayerGameplayHost host, PrototypeProductComposition product, VisualElement tree)
        {
            Invoke(host, "AdvanceObservation", new Func<PrototypeProductComposition, VisualElement, bool>((p, r) =>
                ReferenceEquals(p, product) && ReferenceEquals(r, tree) && tree.panel != null));
        }
        private static IDictionary<string, object> Parse(string line)
        {
            var result = new ConfigurationJsonCodec().Parse(line.Substring(PlayerObservationFormatter.Prefix.Length));
            Assert.That(result.IsValid, Is.True); return (IDictionary<string, object>)result.Value;
        }
    }
}
