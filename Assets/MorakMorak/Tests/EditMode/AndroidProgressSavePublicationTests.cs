using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidProgressSavePublicationTests
    {
        private const string Root = "/app";
        private const string SlotPath = Root + "/saves/game-0003/slot-0001";
        private const string Current = "progress.json";
        private const string Backup = "progress.last-good.json";
        private const string Temporary = "progress.candidate.tmp";
        private const uint RegularFile = 0x8000;
        private const uint DirectoryMode = 0x4000;
        private const uint SymbolicLink = 0xa000;
        private static readonly StorageFileState Present = StorageFileState.Present(Convert.ToBase64String(new byte[32]));
        private const StorageGuarantees CreateWithSync = StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync;

        [TestCase(24, true, 0)]
        [TestCase(25, true, 0)]
        [TestCase(29, true, 0)]
        [TestCase(30, false, 1)]
        [TestCase(30, true, 1)]
        public void ResolveRenameNoReplace_UsesSdkGateBeforeOptionalSymbolLookup(int api, bool exported, int expectedLookups)
        {
            var lookups = new List<string>();
            var address = new IntPtr(7);

            var result = AndroidSaveFileOperations.ResolveRenameNoReplace(api, name =>
            {
                lookups.Add(name);
                return exported ? address : IntPtr.Zero;
            });

            Assert.That(lookups.Count, Is.EqualTo(expectedLookups));
            if (expectedLookups != 0)
            {
                Assert.That(lookups[0], Is.EqualTo("renameat2"));
            }
            Assert.That(result, Is.EqualTo(expectedLookups != 0 && exported ? address : IntPtr.Zero));
        }

        [TestCase(25)]
        [TestCase(30)]
        public void CreateForPlayer_EditMode_DoesNotSelectAndroidNativeCalls(int api)
        {
            Assert.That(AndroidProgressSavePublication.CreateForPlayer(api), Is.Null);
        }

        [TestCase("missing-symbol", false, false)]
        [TestCase("missing-symbol-with-link", true, false)]
        [TestCase("unsupported-flag-with-link", true, true)]
        [TestCase("unsupported-filesystem", false, true)]
        public void GetCapabilities_RequiresPathSupportAndAnImplementedMode(string scenario, bool supported, bool looksUpOptionalOperation)
        {
            var native = new FileOperationsDouble
            {
                HasRenameNoReplace = looksUpOptionalOperation,
                ProbeNoReplaceError = AndroidSaveErrno.Invalid,
                ProbeLinkError = supported ? 0 : AndroidSaveErrno.NotSupported
            };
            var mode = new ModeDouble();
            var publication = new AndroidProgressSavePublication(native, mode);

            var capabilities = publication.GetCapabilities(Root, SlotPath);

            Assert.That(capabilities, Is.EqualTo(supported ? CreateWithSync : StorageGuarantees.None), scenario);
            Assert.That(native.ProbeNoReplaceCalls, Is.EqualTo(looksUpOptionalOperation ? 1 : 0));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.ScratchDirectories, Is.Zero);
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(mode.Calls, Is.Zero);
            if (!supported)
            {
                AssertResult(publication.Publish(Context()), StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable");
                Assert.That(native.SlotChanges, Is.Empty);
                Assert.That(mode.Calls, Is.Zero);
            }
        }

        [TestCase("/other/saves/game-0003/slot-0001")]
        [TestCase("/app/saves/../slot-0001")]
        [TestCase("/app/saves/game-0003/slot-0001/extra")]
        public void Publish_OutsideOrMalformedOwnerPath_OpensNoHandlesAndDoesNotMutate(string owner)
        {
            var native = new FileOperationsDouble();
            var mode = new ModeDouble();
            var publication = new AndroidProgressSavePublication(native, mode);

            var result = publication.Publish(Context(owner));

            AssertResult(result, StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable");
            Assert.That(native.OpenCalls, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(mode.Calls, Is.Zero);
        }

        [TestCase("mount", "StorageCapabilityUnavailable")]
        [TestCase("slot-kind", "StorageCapabilityUnavailable")]
        [TestCase("temporary-kind", "StorageCapabilityUnavailable")]
        [TestCase("temporary-mount", "StorageCapabilityUnavailable")]
        [TestCase("temporary-missing", "StorageVersionChanged")]
        [TestCase("budget", "SaveIoBudgetExceeded")]
        [TestCase("path-sync", "StorageCapabilityUnavailable")]
        [TestCase("pre-publication-sync", "StorageDirectorySyncFailed")]
        public void Publish_UnsafeSlotOrPreflightFailure_SkipsModeAndSaveMutations(string fault, string code)
        {
            var native = new FileOperationsDouble();
            var mode = new ModeDouble();
            var context = Context();
            switch (fault)
            {
                case "mount": native.SlotMount = 2; break;
                case "slot-kind": native.SlotMode = SymbolicLink; break;
                case "temporary-kind": native.PutFile(Temporary, SymbolicLink); break;
                case "temporary-mount": native.PutFile(Temporary, RegularFile, mount: 2); break;
                case "temporary-missing": native.RemoveFile(Temporary); break;
                case "path-sync": native.FailSlotSyncNumber = 1; break;
                case "pre-publication-sync": native.FailSlotSyncNumber = 2; break;
                default:
                    for (int index = 0; index < StorageIoBudget.MaximumDirectoryEntries - context.ConfirmationEntries; index++)
                    {
                        Assert.That(context.Operation.Budget.ExamineDirectoryEntry(), Is.Null);
                    }
                    break;
            }
            var publication = new AndroidProgressSavePublication(native, mode);

            var result = publication.Publish(context);

            AssertResult(result, StorageMutationStatus.NotApplied, code);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

        [Test]
        public void Publish_UnimplementedRepair_DoesNotUseCreateCapabilityForAnAbsentCurrent()
        {
            var native = new FileOperationsDouble();
            native.PutFile(Backup, RegularFile);
            var mode = new ModeDouble();
            var publication = new AndroidProgressSavePublication(native, mode);
            Assert.That(publication.GetCapabilities(Root, SlotPath), Is.EqualTo(CreateWithSync));

            var result = publication.Publish(Context(mode: StoragePublishMode.Repair));

            AssertResult(result, StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable");
            Assert.That(result.Diagnostic.Details, Is.EqualTo("RepairMissing"));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(mode.Calls, Is.Zero);
            var withoutModes = new AndroidProgressSavePublication(native, modes: null);
            Assert.That(withoutModes.GetCapabilities(Root, SlotPath), Is.EqualTo(StorageGuarantees.None));
            AssertResult(withoutModes.Publish(Context()), StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable");
        }

        [TestCase("rename-success", StorageMutationStatus.Applied, null, true, false, 1)]
        [TestCase("link-success", StorageMutationStatus.Applied, null, true, false, 2)]
        [TestCase("conflict", StorageMutationStatus.NotApplied, "StoragePublicationConflict", true, true, 1)]
        [TestCase("unsupported", StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable", false, true, 1)]
        [TestCase("late-conflict", StorageMutationStatus.PartiallyApplied, "StoragePublicationConflict", true, true, 2)]
        [TestCase("unlink-error", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", true, true, 2)]
        [TestCase("rename-unknown", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", false, true, 1)]
        [TestCase("sync-after-change", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", true, false, 1)]
        [TestCase("close-after-change", StorageMutationStatus.OutcomeUnknown, "StoragePublicationCloseFailed", true, false, 1)]
        [TestCase("missing-guarantee", StorageMutationStatus.OutcomeUnknown, "StoragePublicationGuaranteeUnverified", true, false, 1)]
        [TestCase("no-change", StorageMutationStatus.OutcomeUnknown, "StoragePublicationGuaranteeUnverified", false, true, 0)]
        public void Publish_ActualCalls_DetermineMutationStatusAndObservedGuarantees(string scenario,
            StorageMutationStatus status, string code, bool hasCurrent, bool hasTemporary, int mutationCalls)
        {
            bool link = scenario == "link-success" || scenario == "late-conflict" || scenario == "unlink-error";
            var native = new FileOperationsDouble
            {
                HasRenameNoReplace = !link,
                SlotRenameError = scenario == "unsupported" ? AndroidSaveErrno.NotSupported
                    : scenario == "rename-unknown" ? AndroidSaveErrno.Io : 0,
                ConflictAtFirstChange = scenario == "conflict",
                SlotUnlinkError = scenario == "unlink-error" ? AndroidSaveErrno.Io : 0,
                FailSlotSyncNumber = scenario == "sync-after-change" ? 3 : 0,
                FailSlotCloseAfterChange = scenario == "close-after-change"
            };
            var mode = new ModeDouble
            {
                RepeatLink = scenario == "late-conflict",
                OmitGuarantee = scenario == "missing-guarantee",
                SkipMutation = scenario == "no-change"
            };
            var publication = new AndroidProgressSavePublication(native, mode);

            var result = publication.Publish(Context());

            var observed = status == StorageMutationStatus.Applied ? CreateWithSync
                : scenario == "close-after-change" ? StorageGuarantees.DirectorySync : StorageGuarantees.None;
            AssertResult(result, status, code, observed);
            Assert.That(mode.Calls, Is.EqualTo(1));
            Assert.That(native.SlotChanges.Count, Is.EqualTo(mutationCalls));
            Assert.That(native.HasFile(Current), Is.EqualTo(hasCurrent));
            Assert.That(native.HasFile(Temporary), Is.EqualTo(hasTemporary));
            Assert.That(native.HasFile(Backup), Is.False);
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
            if (scenario == "conflict" || scenario == "late-conflict")
            {
                Assert.That(result.Diagnostic.Details, Is.EqualTo((link ? "Link/" : "RenameNoReplace/") + AndroidSaveErrno.Exists));
                Assert.That(native.SameSlotFile(Current, Temporary), Is.EqualTo(link));
            }
        }

        internal static ProgressSaveFilePublicationContext Context(string ownerPath = SlotPath, StoragePublishMode mode = StoragePublishMode.Create,
            Func<FeatureDiagnostic> checkCreateBeforeMutation = null)
        {
            var owner = GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            var operation = new StorageOperation(owner, Guid.NewGuid());
            var request = new StoragePublishRequest(operation, mode, StorageFileState.Absent,
                mode == StoragePublishMode.Repair ? Present : StorageFileState.Absent, Present);
            return new ProgressSaveFilePublicationContext(Root, ownerPath, operation, request,
                Current, Backup, Temporary, quarantineName: null, confirmationEntries: mode == StoragePublishMode.Create ? 8 : 5,
                checkBeforeMutation: checkCreateBeforeMutation ?? (() => null));
        }

        private static void AssertResult(StorageMutationResult result, StorageMutationStatus status, string code,
            StorageGuarantees observed = StorageGuarantees.None)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(observed));
            if (code == null)
            {
                Assert.That(result.Diagnostic, Is.Null);
            }
            else
            {
                Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            }
        }

        internal sealed class ModeDouble : IAndroidSavePublicationModes
        {
            public AndroidSavePublicationModes ImplementedModes => AndroidSavePublicationModes.Create;
            internal bool RepeatLink { get; set; }
            internal bool OmitGuarantee { get; set; }
            internal bool SkipMutation { get; set; }
            internal int Calls { get; private set; }

            public StorageMutationResult Publish(AndroidSavePublicationExecution execution)
            {
                Calls++;
                var context = execution.Context;
                StorageMutationResult failure = null;
                if (!SkipMutation)
                {
                    if (execution.Support.NoReplaceError == 0)
                    {
                        failure = execution.RenameNoReplace(context.TemporaryName, context.CurrentName);
                    }
                    else
                    {
                        failure = execution.Link(context.TemporaryName, context.CurrentName);
                        if (failure == null && RepeatLink)
                        {
                            failure = execution.Link(context.TemporaryName, context.CurrentName);
                            // Exercise the execution boundary's stop after a failed native mutation.
                            execution.Unlink(context.TemporaryName);
                        }
                        if (failure == null)
                        {
                            failure = execution.Unlink(context.TemporaryName);
                        }
                    }
                }

                return failure ?? StorageMutationResult.Applied(OmitGuarantee ? StorageGuarantees.None : StorageGuarantees.AtomicCreate);
            }
        }

        internal sealed class FileOperationsDouble : IAndroidSaveFileOperations
        {
            private readonly Dictionary<int, Entry> _handles = new Dictionary<int, Entry>();
            private readonly Entry _root = new Entry(1, DirectoryMode);
            private readonly Entry _app;
            private readonly Entry _game;
            private readonly Entry _slot;
            private int _nextDescriptor;
            private ulong _nextInode = 1;
            private int _slotSyncs;
            private int? _publicationSlotDescriptor;

            internal FileOperationsDouble()
            {
                _app = Add(_root, "app", DirectoryMode);
                var saves = Add(_app, "saves", DirectoryMode);
                _game = Add(saves, "game-0003", DirectoryMode);
                _slot = Add(_game, "slot-0001", DirectoryMode);
                PutFile(Temporary, RegularFile);
            }

            public bool HasRenameNoReplace { get; set; } = true;
            internal int ProbeNoReplaceError { get; set; }
            internal int ProbeRenameError { get; set; }
            internal int ProbeLinkError { get; set; }
            internal int SlotRenameError { get; set; }
            internal int SlotUnlinkError { get; set; }
            internal bool ConflictAtFirstChange { get; set; }
            internal int FailSlotSyncNumber { get; set; }
            internal bool FailSlotCloseAfterChange { get; set; }
            internal bool LoseSlotChangeResult { get; set; }
            internal int SlotMount { set { _slot.Mount = value; } }
            internal uint SlotMode { set { _slot.Mode = value; } }
            internal int ProbeNoReplaceCalls { get; private set; }
            internal int OpenCalls { get; private set; }
            internal int OpenHandles => _handles.Count;
            internal int SlotSyncs => _slotSyncs;
            internal int SlotSyncsAtFirstChange { get; private set; }
            internal int SlotSyncsAtUnlink { get; private set; }
            internal Action AfterSlotLink { get; set; }
            internal Action<string> BeforeSlotChange { get; set; }
            internal Action<int> OnSlotSync { get; set; }
            internal int ScratchDirectories => _app.Children.Count - 1;
            internal List<string> SlotChanges { get; } = new List<string>();
            internal IEnumerable<string> SlotFiles => _slot.Children.Keys;

            internal void PutFile(string name, uint mode = RegularFile, int mount = 1) => Add(_slot, name, mode).Mount = mount;
            internal void RemoveFile(string name) => _slot.Children.Remove(name);
            internal bool HasFile(string name) => _slot.Children.ContainsKey(name);
            internal ulong SlotFileIdentity(string name) => _slot.Children[name].Inode;
            internal void AliasSlotFile(string source, string destination) => _slot.Children[destination] = _slot.Children[source];
            internal void ReplaceSlot()
            {
                var replacement = Add(_game, "slot-0001", DirectoryMode);
                replacement.Children.Add(Temporary, _slot.Children[Temporary]);
            }
            internal bool SameSlotFile(string first, string second) =>
                ReferenceEquals(_slot.Children[first], _slot.Children[second]);

            public int OpenDirectory(int parent, string name, bool pathOnly, out int descriptor)
            {
                OpenCalls++;
                descriptor = -1;
                if (name == "/")
                {
                    descriptor = Hold(_root);
                    return 0;
                }
                if (!_handles[parent].Children.TryGetValue(name, out var entry))
                {
                    return AndroidSaveErrno.Missing;
                }
                if (entry.Mode != DirectoryMode)
                {
                    return AndroidSaveErrno.NotDirectory;
                }

                descriptor = Hold(entry);
                return 0;
            }

            public int OpenEntry(int directory, string name, out int descriptor)
            {
                if (!_handles[directory].Children.TryGetValue(name, out var entry))
                {
                    descriptor = -1;
                    return AndroidSaveErrno.Missing;
                }

                descriptor = Hold(entry);
                return 0;
            }

            public int GetEntry(int descriptor, out AndroidSaveEntry entry)
            {
                var node = _handles[descriptor];
                entry = new AndroidSaveEntry(device: 1, node.Inode, node.Mode, node.Mount);
                return 0;
            }

            public int CheckDirectoryAccess(int directory) => 0;
            public int CreateDirectory(int parent, string name)
            {
                Add(_handles[parent], name, DirectoryMode);
                return 0;
            }

            public int CreateFile(int directory, string name, out int descriptor)
            {
                descriptor = Hold(Add(_handles[directory], name, RegularFile));
                return 0;
            }

            public int Rename(int directory, string source, string destination) =>
                Change(directory, source, destination, "rename", noReplace: false, keepSource: false, probeError: ProbeRenameError);

            public int RenameNoReplace(int directory, string source, string destination)
            {
                if (!ReferenceEquals(_handles[directory], _slot))
                {
                    ProbeNoReplaceCalls++;
                }
                return Change(directory, source, destination, "rename-no-replace", noReplace: true, keepSource: false,
                    probeError: ProbeNoReplaceError);
            }

            public int Link(int directory, string source, string destination) =>
                Change(directory, source, destination, "link", noReplace: true, keepSource: true, probeError: ProbeLinkError);

            public int Unlink(int directory, string name)
            {
                var parent = _handles[directory];
                if (ReferenceEquals(parent, _slot))
                {
                    SlotChanges.Add("unlink");
                    SlotSyncsAtUnlink = _slotSyncs;
                    if (SlotUnlinkError != 0)
                    {
                        return SlotUnlinkError;
                    }
                }
                return parent.Children.Remove(name) ? 0 : AndroidSaveErrno.Missing;
            }

            public int RemoveDirectory(int parent, string name)
            {
                var entries = _handles[parent].Children;
                if (entries[name].Children.Count != 0)
                {
                    return AndroidSaveErrno.Io;
                }
                entries.Remove(name);
                return 0;
            }

            public int Sync(int descriptor)
            {
                if (!ReferenceEquals(_handles[descriptor], _slot))
                {
                    return 0;
                }

                _slotSyncs++;
                if (OnSlotSync != null)
                {
                    OnSlotSync(_slotSyncs);
                }
                return _slotSyncs == FailSlotSyncNumber ? AndroidSaveErrno.Io : 0;
            }

            public int Close(int descriptor)
            {
                var node = _handles[descriptor];
                _handles.Remove(descriptor);
                // Identity checks open and close their own slot handle during publication.
                return FailSlotCloseAfterChange && ReferenceEquals(node, _slot) && descriptor == _publicationSlotDescriptor
                    ? AndroidSaveErrno.Io : 0;
            }

            private int Change(int directory, string source, string destination, string operation, bool noReplace, bool keepSource, int probeError)
            {
                var parent = _handles[directory];
                if (ReferenceEquals(parent, _slot))
                {
                    if (BeforeSlotChange != null)
                    {
                        BeforeSlotChange(operation);
                    }
                    SlotChanges.Add(operation);
                    if (SlotChanges.Count == 1)
                    {
                        SlotSyncsAtFirstChange = _slotSyncs;
                    }
                    if (ConflictAtFirstChange && SlotChanges.Count == 1)
                    {
                        PutFile(Current, RegularFile);
                    }
                    if (SlotRenameError != 0)
                    {
                        return SlotRenameError;
                    }
                }
                else if (probeError != 0)
                {
                    return probeError;
                }

                if (noReplace && parent.Children.ContainsKey(destination))
                {
                    return AndroidSaveErrno.Exists;
                }
                if (!parent.Children.TryGetValue(source, out var entry))
                {
                    return AndroidSaveErrno.Missing;
                }

                parent.Children[destination] = entry;
                if (ReferenceEquals(parent, _slot) && !_publicationSlotDescriptor.HasValue)
                {
                    _publicationSlotDescriptor = directory;
                }
                if (!keepSource)
                {
                    parent.Children.Remove(source);
                }
                else if (ReferenceEquals(parent, _slot) && AfterSlotLink != null)
                {
                    AfterSlotLink();
                }
                return ReferenceEquals(parent, _slot) && LoseSlotChangeResult ? AndroidSaveErrno.Io : 0;
            }

            private Entry Add(Entry parent, string name, uint mode)
            {
                var node = new Entry(++_nextInode, mode);
                parent.Children[name] = node;
                return node;
            }

            private int Hold(Entry entry)
            {
                int descriptor = ++_nextDescriptor;
                _handles.Add(descriptor, entry);
                return descriptor;
            }

            private sealed class Entry
            {
                internal Entry(ulong inode, uint mode)
                {
                    Inode = inode;
                    Mode = mode;
                }

                internal ulong Inode { get; }
                internal uint Mode { get; set; }
                internal int Mount { get; set; } = 1;
                internal Dictionary<string, Entry> Children { get; } = new Dictionary<string, Entry>(StringComparer.Ordinal);
            }
        }
    }
}
