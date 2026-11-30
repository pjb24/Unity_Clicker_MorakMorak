using System;
using System.Collections.Generic;
using System.Reflection;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    // Reflection keeps the existing asmdef graph: tests do not acquire an Editor assembly reference.
    // These exercise the actual window's delayed dispatch, not native modal dialogs or pixel layout.
    public sealed class PresentationAuthoringWindowTests
    {
        private EditorWindow _window;
        [SetUp]
        public void SetUp()
        {
            Type type = Type.GetType("MorakMorak.Editor.PresentationAuthoringWindow, MorakMorak.Editor", true);
            _window = (EditorWindow)ScriptableObject.CreateInstance(type);
        }

        [TearDown]
        public void TearDown()
        {
            if (_window != null)
            {
                _window.GetType().GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_window, null);
                typeof(EditorWindow).GetProperty("hasUnsavedChanges").GetSetMethod(true).Invoke(_window, new object[]{false});
                Object.DestroyImmediate(_window);
            }
        }

        [Test]
        public void Commands_AreDeferredSerializedAndNotRepeatedByReentrantDispatch()
        {
            int calls = 0;
            Invoke("QueueCommand", (Action)(() =>
            {
                calls++;
                Invoke("QueueCommand", (Action)(() => calls += 100));
                Invoke("ExecutePendingCommand");
            }

            ));
            Assert.That(calls, Is.Zero);
            Invoke("QueueCommand", (Action)(() => calls += 10));
            Invoke("ExecutePendingCommand");
            Invoke("ExecutePendingCommand");
            Assert.That(calls, Is.EqualTo(1));
            Invoke("QueueCommand", (Action)(() => calls++));
            Invoke("ExecutePendingCommand");
            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void CommandFailure_IsVisibleAndDoesNotBlockLaterDispatch()
        {
            Invoke("QueueCommand", (Action)(() =>
            {
                throw new InvalidOperationException("fixture-file-operation");
            }

            ));
            Invoke("ExecutePendingCommand");
            Assert.That((string)Field("_operation"), Does.Contain("fixture-file-operation"));
            Assert.That((bool)Field("_executingCommand"), Is.False);
            int calls = 0;
            Invoke("QueueCommand", (Action)(() => calls++));
            Invoke("ExecutePendingCommand");
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void LatestRawDraft_IsFlushedBeforeCommandWithoutImplicitValidationOrLineEndingRewrite()
        {
            PresentationDocumentEditorModel model = AttachModel();
            string original = model.Text;
            string first = "{\r\n invalid draft\r\n}";
            string latest = "{\r\n  \"selectionSchema\":1,\"mode\":\"Off\"\r\n}";
            string observed = null;
            Invoke("QueueText", first);
            Invoke("QueueText", latest);
            Invoke("QueueCommand", (Action)(() => observed = model.Text));
            Assert.That(model.Text, Is.EqualTo(original));
            Invoke("ExecutePendingCommand");
            Assert.That(observed, Is.EqualTo(latest));
            Assert.That(model.Text, Is.EqualTo(latest));
            Assert.That((string)Field("_text"), Is.EqualTo(latest));
            Assert.That(model.IsValidated, Is.False);
            int writes = 0;
            Invoke("QueueText", new string ('x', FeatureConfigurationEditorModel.MaximumHistoryCharacters + 1));
            Invoke("QueueCommand", (Action)(() => writes++));
            Invoke("ExecutePendingCommand");
            Assert.That(writes, Is.Zero);
            Assert.That(model.Text, Is.EqualTo(latest));
            Assert.That(model.Error.Code, Is.EqualTo("PresentationDraftBudgetExceeded"));
        }

        [Test]
        public void Disable_CancelsQueuedFileCommandButPreservesPendingUnsavedText()
        {
            PresentationDocumentEditorModel model = AttachModel();
            string draft = "{\nunsaved edit\n}";
            int writes = 0;
            Invoke("QueueText", draft);
            Invoke("QueueCommand", (Action)(() => writes++));
            Invoke("OnDisable");
            Invoke("ExecutePendingCommand");
            Assert.That(writes, Is.Zero);
            Assert.That(model.Text, Is.EqualTo(draft));
            Assert.That((string)Field("_text"), Is.EqualTo(draft));
            Assert.That(_window.hasUnsavedChanges, Is.True);
        }

        private PresentationDocumentEditorModel AttachModel()
        {
            PreparedPresentationPackage package = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot())).Value;
            Assert.That(package, Is.Not.Null);
            PresentationPackageEntry entry = null;
            foreach (PresentationPackageEntry item in package.Manifest.Entries)
            {
                if (item.Kind == PresentationDocumentKind.Selection && item.Key == "warm")
                {
                    entry = item;
                }
            }

            Assert.That(entry, Is.Not.Null);
            PresentationDocumentEditorModel model = new PresentationDocumentEditorModel(package, entry.Kind, entry.Key, new ConfigurationJsonCodec(), new PresentationDataCodec());
            model.Restore(new PresentationDataCodec().EncodeSelection(package.Selections["warm"]).Value, null, false, null);
            ((List<PresentationPackageEntry>)Field("_documents")).Add(entry);
            _window.GetType().GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_window, model);
            return model;
        }

        private object Field(string name)
        {
            return _window.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_window);
        }

        private void Invoke(string name, params object[] arguments)
        {
            _window.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_window, arguments);
        }
    }
}
