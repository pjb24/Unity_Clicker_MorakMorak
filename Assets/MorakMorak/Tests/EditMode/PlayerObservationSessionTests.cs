using System;
using System.Collections.Generic;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerObservationSessionTests
    {
        [TestCase(null, false)]
        [TestCase("{\"schemaVersion\":1,\"enabled\":false}", false)]
        [TestCase("{\"enabled\":true,\"schemaVersion\":1}", true)]
        public void Profile_MissingIsOffAndOnlyExplicitBooleanEnables(string text, bool enabled)
        {
            var result = PlayerObservationProfile.Read(text);
            Assert.That(result.IsValid, Is.True); Assert.That(result.Value.Enabled, Is.EqualTo(enabled));
        }
        [TestCase("{broken")]
        [TestCase("{}")]
        [TestCase("[]")]
        [TestCase("{\"schemaVersion\":1,\"enabled\":\"true\"}")]
        [TestCase("{\"schemaVersion\":1.0,\"enabled\":true}")]
        [TestCase("{\"schemaVersion\":\"1\",\"enabled\":true}")]
        [TestCase("{\"schemaVersion\":2,\"enabled\":true}")]
        [TestCase("{\"schemaVersion\":1,\"enabled\":true,\"extra\":0}")]
        [TestCase("{\"schemaVersion\":1,\"enabled\":true,\"enabled\":false}")]
        public void InvalidProfile_CannotEnableObservation(string text)
        {
            var result = PlayerObservationProfile.Read(text);
            Assert.That(result.IsValid, Is.False); Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo("InvalidPlayerObservationProfile"));
        }
        [Test]
        public void AuthoredProfile_IsOffAndOversizedProfileFailsClosed()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>("Assets/MorakMorak/Resources/Diagnostics/PlayerObservation.json");
            Assert.That(asset, Is.Not.Null); Assert.That(PlayerObservationProfile.Read(asset.text).Value.Enabled, Is.False);
            Assert.That(PlayerObservationProfile.Read(new string(' ', 257)).IsValid, Is.False);
        }
        [Test]
        public void DisabledSession_CallsNoneOfItsPortsEvenWithInvalidArguments()
        {
            int ports = 0;
            using (var session = new PlayerObservationSession(false, () => { ports++; throw new Exception(); }, line => ports++,
                (o, c, s, i, e) => { ports++; throw new Exception(); }))
            {
                for (int i = 0; i < 10; i++) { session.Advance(null, null, () => { ports++; return true; }, () => { ports++; return null; }); }
                session.Suspend(); Assert.That(ports, Is.Zero); Assert.That(session.Attempts, Is.Zero); Assert.That(session.Status, Is.EqualTo("Disabled"));
            }
        }
        [Test]
        public void FixedClock_EmitsAtMostOncePerSecondAndNeverCatchesUp()
        {
            using (var f = new Fixture())
            {
                f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(1)); Assert.That(f.Lines.Count, Is.EqualTo(5));
                f.Advance(); f.Now = 0.999; f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(1));
                f.Now = 1; f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(2));
                f.Now = 100; f.Advance(); f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(3));
                Assert.That(f.Collects, Is.EqualTo(3)); Assert.That(f.Formats, Is.EqualTo(3)); Assert.That(f.Lines.Count, Is.EqualTo(15));
                Assert.That(f.Run.Current, Is.SameAs(f.Initial)); Assert.That(f.Run.Inputs.Clock.Reads, Is.EqualTo(f.GameClockReads));
                Assert.That(f.Run.Inputs.Clock.UtcReads, Is.EqualTo(f.UtcReads));
                GameSessionTestData.Success(ProductCompositionTestData.Tap(f.Run.Product, 0));
            }
        }
        [Test]
        public void SuspendAndNewSegments_DoNotResetQuotaOrCadence()
        {
            using (var f = new Fixture())
            {
                for (int i = 0; i < 600; i++)
                {
                    f.Now = i; f.Session.Suspend(); f.Token = new object(); f.Advance(); f.Advance();
                }
                Assert.That(f.Session.Attempts, Is.EqualTo(600)); Assert.That(f.Lines.Count, Is.EqualTo(3000));
                Assert.That(f.Session.Enabled, Is.False); Assert.That(f.Session.Status, Is.EqualTo("QuotaReached"));
                int clocks = f.ClockReads; f.Now = 1000; f.Session.Suspend(); f.Advance();
                Assert.That(f.ClockReads, Is.EqualTo(clocks)); Assert.That(f.Collects, Is.EqualTo(600));
                Assert.That(f.Run.Current, Is.SameAs(f.Initial));
            }
        }
        [TestCase("collect")]
        [TestCase("format")]
        [TestCase("sink")]
        public void SuspensionDuringCallback_DropsOldRemainderAndResumesWithFreshIds(string phase)
        {
            using (var f = new Fixture())
            {
                Action suspend = () => f.Session.Suspend();
                if (phase == "collect") { f.OnCollect = suspend; }
                if (phase == "format") { f.OnFormat = suspend; }
                if (phase == "sink") { f.OnSink = suspend; }
                f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(1)); Assert.That(f.Lines.Count, Is.EqualTo(phase == "sink" ? 1 : 0));
                f.OnCollect = null; f.OnFormat = null; f.OnSink = null;
                f.Now = 0.5; f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(1));
                f.Now = 1; f.Advance(); Assert.That(f.Session.Attempts, Is.EqualTo(2));
                Assert.That(f.Lines[f.Lines.Count - 5], Does.Contain("\"segmentId\":\"2\""));
                Assert.That(f.Lines[f.Lines.Count - 5], Does.Contain("\"observationId\":\"2\""));
                Assert.That(f.Run.Current, Is.SameAs(f.Initial));
            }
        }
        [TestCase("clock", "ClockFailed")]
        [TestCase("collect", "CaptureFailed")]
        [TestCase("format", "FormatFailed")]
        [TestCase("sink", "SinkFailed")]
        public void PortException_StopsOnlyDiagnosticsWithoutRetry(string phase, string expected)
        {
            using (var f = new Fixture())
            {
                Action fail = () => { throw new InvalidOperationException("fixture"); };
                if (phase == "clock") { f.OnClock = fail; }
                if (phase == "collect") { f.OnCollect = fail; }
                if (phase == "format") { f.OnFormat = fail; }
                if (phase == "sink") { f.OnSink = fail; }
                f.Advance(); Assert.That(f.Session.Enabled, Is.False); Assert.That(f.Session.Status, Is.EqualTo(expected));
                int clocks = f.ClockReads, collects = f.Collects; f.Now = 100; f.Advance();
                Assert.That(f.ClockReads, Is.EqualTo(clocks)); Assert.That(f.Collects, Is.EqualTo(collects));
                Assert.That(f.Run.Current, Is.SameAs(f.Initial)); Assert.That(f.Run.Inputs.Clock.Reads, Is.EqualTo(f.GameClockReads));
            }
        }
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(-1)]
        public void InvalidClock_StopsBeforeCollecting(double now)
        {
            using (var f = new Fixture())
            {
                f.Now = now; f.Advance(); Assert.That(f.Session.Status, Is.EqualTo("InvalidClock")); Assert.That(f.Collects, Is.Zero);
            }
        }
        [Test]
        public void BackwardsClock_StopsAndInvalidLeaseDoesNotReadClock()
        {
            using (var f = new Fixture())
            {
                f.Current = false; f.Advance(); Assert.That(f.ClockReads, Is.Zero);
                f.Current = true; f.Now = 2; f.Advance(); f.Now = 1; f.Advance();
                Assert.That(f.Session.Status, Is.EqualTo("InvalidClock")); Assert.That(f.Collects, Is.EqualTo(1));
            }
        }
        [Test]
        public void ReentrantSink_CannotEmitNestedFrameAndDisposePreventsAllPorts()
        {
            using (var f = new Fixture())
            {
                f.OnSink = () => f.Advance(); f.Advance();
                Assert.That(f.Session.Attempts, Is.EqualTo(1)); Assert.That(f.Lines.Count, Is.EqualTo(5));
                f.Session.Dispose(); int clocks = f.ClockReads; f.Now = 1; f.Advance();
                Assert.That(f.Session.Status, Is.EqualTo("Disposed")); Assert.That(f.ClockReads, Is.EqualTo(clocks));
            }
        }
        private sealed class Fixture : IDisposable
        {
            internal readonly ProductDomainTestData Run = new ProductDomainTestData();
            internal readonly PlayerGameplayView View;
            internal readonly PlayerObservationSession Session;
            internal readonly List<string> Lines = new List<string>();
            internal readonly SessionReadSnapshot Initial;
            internal readonly int GameClockReads, UtcReads;
            internal object Token = new object();
            internal double Now;
            internal bool Current = true;
            internal int ClockReads, Collects, Formats;
            internal Action OnClock, OnCollect, OnFormat, OnSink;
            internal Fixture()
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml");
                View = new PlayerGameplayView(asset.CloneTree(), Run.Product.Definition.Policy); View.Render(Run.Read(), true);
                Initial = Run.Current; GameClockReads = Run.Inputs.Clock.Reads; UtcReads = Run.Inputs.Clock.UtcReads;
                Session = new PlayerObservationSession(true, () => { ClockReads++; if (OnClock != null) { OnClock(); } return Now; },
                    line => { Lines.Add(line); if (OnSink != null) { OnSink(); } },
                    (o, c, s, i, e) => { Formats++; var packet = PlayerObservationFormatter.Format(o, c, s, i, e); if (OnFormat != null) { OnFormat(); } return packet; });
            }
            internal void Advance()
            {
                Session.Advance(Token, Run.Current.Gameplay.State.Stamp, () => Current,
                    () => { Collects++; if (OnCollect != null) { OnCollect(); } return PlayerObservationCapture.Read(Run.Product.Binding, View, 1, true, false, () => Current); });
            }
            public void Dispose() { Session.Dispose(); View.Dispose(); Run.Dispose(); }
        }
    }
}
