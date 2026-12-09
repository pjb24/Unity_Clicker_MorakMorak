using System;
using System.Collections.Generic;
using System.IO;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ConfigurationReplaceRetryTests
    {
        private string _root, _parent;
        [SetUp]
        public void SetUp()
        {
            _parent = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), ".utmp")) + Path.DirectorySeparatorChar;
            _root = Path.Combine(_parent, "ReplaceRetryTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }
        [TearDown]
        public void TearDown()
        {
            string resolved = Path.GetFullPath(_root);
            Assert.That(resolved.StartsWith(_parent, StringComparison.OrdinalIgnoreCase), Is.True);
            Assert.That(Path.GetFileName(resolved), Does.StartWith("ReplaceRetryTests-"));
            if (Directory.Exists(resolved)) { Directory.Delete(resolved, true); }
        }
        [TestCase(32)]
        [TestCase(33)]
        [TestCase(1175)]
        public void TransientReplaceError_RetriesVerifiedPayloadAndReturnsNewVersion(int code)
        {
            int attempts = 0; var delays = new List<int>(); string published = null;
            var store = new ConfigurationFileStore(_root, (temporary, target) =>
            {
                if (++attempts == 1) { throw Io(code); }
                Assert.That(Path.GetFullPath(target), Is.EqualTo(Path.Combine(_root, "game.json")));
                // Fake successful native port: capture and consume the verified payload, with no OS timing dependency.
                // Actual atomic replace/reopen remains covered by ConfigurationStorageTests using the default port.
                published = File.ReadAllText(temporary); File.Delete(temporary);
            }, delays.Add);
            var original = store.Commit("game.json", "{\"v\":1}", null);
            Assert.That(original.IsValid, Is.True); Assert.That(attempts, Is.Zero);
            var saved = store.Commit("game.json", "{\"v\":2,\"text\":\"한글\"}", original.Value.Version);
            Assert.That(saved.IsValid, Is.True, saved.Error == null ? null : saved.Error.Details);
            Assert.That(attempts, Is.EqualTo(2)); Assert.That(delays, Is.EqualTo(new[] { 10 }));
            Assert.That(published, Is.EqualTo("{\"v\":2,\"text\":\"한글\"}"));
            Assert.That(saved.Value.Text, Is.EqualTo(published));
            Assert.That(saved.Value.Version, Is.Not.EqualTo(original.Value.Version));
            AssertClean();
        }
        [TestCase(32)]
        [TestCase(1175)]
        public void PersistentContention_StopsAfterFourAttemptsAndPreservesOriginal(int code)
        {
            int attempts = 0; var delays = new List<int>();
            var store = new ConfigurationFileStore(_root, (temporary, target) => { attempts++; throw Io(code); }, delays.Add);
            var original = store.Commit("game.json", "{\"v\":1}", null).Value;
            var failed = store.Commit("game.json", "{\"v\":2}", original.Version);
            Assert.That(failed.IsValid, Is.False); Assert.That(failed.Error.Code, Is.EqualTo("ConfigurationWriteFailed"));
            Assert.That(failed.Error.Details, Does.Contain("HResult=0x"));
            Assert.That(attempts, Is.EqualTo(4)); Assert.That(delays, Is.EqualTo(new[] { 10, 20, 40 }));
            Assert.That(store.Read("game.json").Value.Version, Is.EqualTo(original.Version)); AssertClean();
        }
        [TestCase(5)]
        [TestCase(1176)]
        [TestCase(1177)]
        public void NonRetryableOrAmbiguousReplaceError_DoesNotRetryOrDeleteOriginal(int code)
        {
            int attempts = 0; var delays = new List<int>();
            var store = new ConfigurationFileStore(_root, (temporary, target) => { attempts++; throw Io(code); }, delays.Add);
            var original = store.Commit("game.json", "{\"v\":1}", null).Value;
            var failed = store.Commit("game.json", "{\"v\":2}", original.Version);
            Assert.That(failed.IsValid, Is.False); Assert.That(failed.Error.Code, Is.EqualTo("ConfigurationWriteFailed"));
            Assert.That(attempts, Is.EqualTo(1)); Assert.That(delays, Is.Empty);
            Assert.That(store.Read("game.json").Value.Text, Is.EqualTo(original.Text)); AssertClean();
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ExternalChangeOrDeletionDuringRetry_RejectsWithoutAnotherReplace(bool delete)
        {
            int attempts = 0; var delays = new List<int>(); string path = Path.Combine(_root, "game.json");
            var store = new ConfigurationFileStore(_root, (temporary, target) => { attempts++; throw Io(1175); }, delay =>
            {
                delays.Add(delay);
                if (delete) { File.Delete(path); } else { File.WriteAllText(path, "{\"external\":true}"); }
            });
            var original = store.Commit("game.json", "{\"v\":1}", null).Value;
            var failed = store.Commit("game.json", "{\"v\":2}", original.Version);
            Assert.That(failed.IsValid, Is.False); Assert.That(failed.Error.Code, Is.EqualTo("ConfigurationWriteConflict"));
            Assert.That(attempts, Is.EqualTo(1)); Assert.That(delays, Is.EqualTo(new[] { 10 }));
            if (delete) { Assert.That(File.Exists(path), Is.False); }
            else { Assert.That(File.ReadAllText(path), Is.EqualTo("{\"external\":true}")); }
            AssertClean();
        }
        private void AssertClean()
        {
            Assert.That(Directory.GetFiles(_root, "*.tmp"), Is.Empty);
            Assert.That(Directory.GetFiles(_root, "*.lock"), Is.Empty);
        }
        private static IOException Io(int code) { return new IOException("Injected native replace failure", unchecked((int)0x80070000) | code); }
    }
}
