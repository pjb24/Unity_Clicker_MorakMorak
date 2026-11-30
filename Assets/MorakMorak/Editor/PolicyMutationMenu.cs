using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    // Invoked explicitly by the user, never by import/build/test callbacks.
    public static class PolicyMutationMenu
    {
        [Serializable]
        private sealed class MutationState
        {
            public string Mode;
            public string RelativePath;
            public string Original;
            public string Mutated;
        }

        private static string ProjectRoot
        {
            get
            {
                return Path.GetDirectoryName(UnityEngine.Application.dataPath);
            }
        }

        private static string StatePath
        {
            get
            {
                return Path.Combine(ProjectRoot, "Library", "MorakMorakPolicyMutation.json");
            }
        }

        [MenuItem("MorakMorak/Policy Tests/1 Apply - Drop small addition")]
        private static void DropSmallAddition()
        {
            Apply("DropSmallAddition");
        }

        [MenuItem("MorakMorak/Policy Tests/2 Apply - Late expiry")]
        private static void LateExpiry()
        {
            Apply("LateExpiry");
        }

        [MenuItem("MorakMorak/Policy Tests/3 Apply - Shared game key")]
        private static void SharedGameKey()
        {
            Apply("SharedGameKey");
        }

        [MenuItem("MorakMorak/Policy Tests/4 Restore original code")]
        private static void RestoreMenu()
        {
            if (Restore())
            {
                AssetDatabase.Refresh();
            }
        }

        [MenuItem("MorakMorak/Policy Tests/5 Show mutation status")]
        private static void Status()
        {
            if (!File.Exists(StatePath))
            {
                Debug.Log("Policy mutation: None");
                return;
            }

            MutationState state = JsonUtility.FromJson<MutationState>(File.ReadAllText(StatePath));
            Debug.Log("Policy mutation: " + state.Mode + ". Restore original code before the final Run All.");
        }

        private static string SourceName(string mode)
        {
            switch (mode)
            {
                case "DropSmallAddition":
                    return "NumericPolicy.cs";
                case "LateExpiry":
                    return "TimePolicy.cs";
                case "SharedGameKey":
                    return "IdentifierPolicy.cs";
                default:
                    throw new InvalidOperationException("Unknown mutation mode");
            }
        }

        private static void Apply(string mode)
        {
            if (File.Exists(Path.Combine(ProjectRoot, "Library/MorakMorakFeatureMutation.json")))
            {
                Debug.LogError("Restore the feature/presentation mutation before applying a policy mutation.");
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Stop Play Mode before changing policy test mutations.");
                return;
            }

            if (!Restore())
            {
                return;
            }

            string relative = "Assets/MorakMorak/Runtime/Core/" + SourceName(mode);
            string path = Path.Combine(ProjectRoot, relative);
            string original = File.ReadAllText(path);
            string from;
            string to;
            switch (mode)
            {
                case "DropSmallAddition":
                    from = "left.Numerator * right.Denominator + right.Numerator * left.Denominator";
                    to = "left.Numerator * right.Denominator";
                    break;
                case "LateExpiry":
                    from = "_numbers.Compare(now, end) >= 0";
                    to = "_numbers.Compare(now, end) > 0";
                    break;
                default:
                    from = "\"saves/\" + gameId + \"/\" + slotId + \"/progress.json\"";
                    to = "\"saves/shared/\" + slotId + \"/progress.json\"";
                    break;
            }

            if (!original.Contains(from))
            {
                Debug.LogError("Mutation source changed. No mutation applied: " + relative);
                return;
            }

            MutationState state = new MutationState{Mode = mode, RelativePath = relative, Original = original, Mutated = original.Replace(from, to)};
            File.WriteAllText(StatePath, JsonUtility.ToJson(state, true));
            File.WriteAllText(path, state.Mutated);
            Debug.Log("Policy mutation applied: " + mode + ". Wait for compilation, run its selected EditMode test, then restore original code.");
            AssetDatabase.Refresh();
        }

        private static bool Restore()
        {
            if (!File.Exists(StatePath))
            {
                return true;
            }

            MutationState state = JsonUtility.FromJson<MutationState>(File.ReadAllText(StatePath));
            if (state == null || state.RelativePath != "Assets/MorakMorak/Runtime/Core/" + SourceName(state.Mode))
            {
                Debug.LogError("Invalid mutation backup. No source overwritten.");
                return false;
            }

            string path = Path.Combine(ProjectRoot, state.RelativePath);
            string current = File.ReadAllText(path);
            if (current != state.Mutated && current != state.Original)
            {
                Debug.LogError("Policy source changed after mutation. Preserve/merge those edits before restoring: " + path + ". Original and mutated text remain in " + StatePath);
                return false;
            }

            if (current != state.Original)
            {
                File.WriteAllText(path, state.Original);
            }

            File.Delete(StatePath);
            Debug.Log("Policy mutation restored: None");
            return true;
        }
    }
}
