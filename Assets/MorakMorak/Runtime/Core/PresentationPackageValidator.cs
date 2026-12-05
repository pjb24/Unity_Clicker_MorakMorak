using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class PresentationPackageValidator
    {
        public FeatureValidationResult<PresentationPackageManifest> Validate(object value)
        {
            try
            {
                ThemeValueReader.CheckBudget(value, "package", PresentationDataLimits.ManifestCharacters, PresentationDataLimits.ManifestDepth, PresentationDataLimits.ManifestValueNodes);
                Dictionary<string, object> root = ThemeValueReader.Object(value, "package", "packageSchema", "scope", "entries");
                int schema = FeatureInputReader.Version(root["packageSchema"], "package.packageSchema");
                if (schema != 1 && schema != 2)
                {
                    FeatureInputReader.Fail("UnsupportedPresentationPackageSchema", "package.packageSchema");
                }

                string scope = FeatureInputReader.Text(root["scope"], "package.scope");
                if (scope != "editor-demo" && scope != "product")
                {
                    FeatureInputReader.Fail("UnknownPresentationScope", "package.scope");
                }

                object[] rows = FeatureInputReader.ArrayValue(root["entries"], "package.entries");
                if (rows.Length > PresentationDataLimits.MaximumEntries)
                {
                    FeatureInputReader.Fail("PresentationPackageBudgetExceeded", "package.entries");
                }

                SortedDictionary<string, PresentationPackageEntry> entries = new SortedDictionary<string, PresentationPackageEntry>(StringComparer.Ordinal);
                HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                paths.Add("manifest.json");
                int profiles = 0, graphs = 0, configurations = 0;
                for (int index = 0; index < rows.Length; index++)
                {
                    string field = ThemeValueReader.Index("package.entries", index);
                    Dictionary<string, object> row = schema == 1
                        ? ThemeValueReader.Object(rows[index], field, "kind", "key", "sourcePath", "sourceSha256", "payloadPath", "payloadSha256")
                        : ThemeValueReader.Object(rows[index], field, "kind", "key", "sourcePath", "sourceSha256", "payloadPath", "payloadSha256", "documentSchema");
                    int documentSchema = schema == 1 ? 1 : FeatureInputReader.Version(row["documentSchema"], field + ".documentSchema");
                    string kindText = FeatureInputReader.Text(row["kind"], field + ".kind");
                    PresentationDocumentKind kind = ReadKind(kindText, field + ".kind");
                    string key = FeatureInputReader.Text(row["key"], field + ".key");
                    string source = Relative(row["sourcePath"], field + ".sourcePath");
                    string payload = Relative(row["payloadPath"], field + ".payloadPath");
                    string sourceHash = ReadHash(row["sourceSha256"], field + ".sourceSha256");
                    string payloadHash = ReadHash(row["payloadSha256"], field + ".payloadSha256");
                    if (sourceHash != payloadHash)
                    {
                        FeatureInputReader.Fail("PresentationSourceHashMismatch", field + ".payloadSha256");
                    }

                    if (!paths.Add(payload) || payload == "manifest.json")
                    {
                        FeatureInputReader.Fail("DuplicatePresentationPayloadPath", field + ".payloadPath");
                    }

                    Relative(key, field + ".key");
                    if (kind == PresentationDocumentKind.IdentifierProfile)
                    {
                        if (key != "identifiers")
                        {
                            FeatureInputReader.Fail("InvalidPresentationEntryKey", field + ".key");
                        }

                        profiles++;
                    }

                    if (kind == PresentationDocumentKind.FeatureGraph)
                    {
                        if (key != "dependencies")
                        {
                            FeatureInputReader.Fail("InvalidPresentationEntryKey", field + ".key");
                        }

                        graphs++;
                    }

                    if (kind == PresentationDocumentKind.Configuration)
                    {
                        configurations++;
                    }

                    string identity = kindText + ":" + key;
                    if (entries.ContainsKey(identity))
                    {
                        FeatureInputReader.Fail("DuplicatePresentationEntry", field + ".key", key);
                    }

                    entries.Add(identity, new PresentationPackageEntry(kind, key, source, sourceHash, payload, payloadHash, documentSchema));
                }

                if (profiles != 1 || graphs != 1 || configurations < 1)
                {
                    FeatureInputReader.Fail("IncompletePresentationPackage", "package.entries");
                }

                return FeatureValidationResult<PresentationPackageManifest>.Success(new PresentationPackageManifest(schema, scope, entries.Values));
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<PresentationPackageManifest>.Failure(error.Diagnostic);
            }
        }

        private static PresentationDocumentKind ReadKind(string kind, string field)
        {
            switch (kind)
            {
                case "identifier-profile":
                    return PresentationDocumentKind.IdentifierProfile;
                case "feature-graph":
                    return PresentationDocumentKind.FeatureGraph;
                case "configuration":
                    return PresentationDocumentKind.Configuration;
                case "theme":
                    return PresentationDocumentKind.Theme;
                case "selection":
                    return PresentationDocumentKind.Selection;
                case "theme-assets":
                    return PresentationDocumentKind.ThemeAssets;
                default:
                    FeatureInputReader.Fail("UnknownPresentationEntryKind", field);
                    return PresentationDocumentKind.Manifest;
            }
        }

        private static string Relative(object value, string field)
        {
            string text = FeatureInputReader.Text(value, field);
            if (!PresentationRelativePath.IsValid(text))
            {
                FeatureInputReader.Fail("InvalidPresentationPath", field);
            }

            return text;
        }

        private static string ReadHash(object value, string field)
        {
            string hash = FeatureInputReader.Text(value, field);
            if (hash.Length != 64)
            {
                FeatureInputReader.Fail("InvalidPresentationHash", field);
            }

            foreach (char letter in hash)
            {
                if (!(letter >= '0' && letter <= '9' || letter >= 'A' && letter <= 'F'))
                {
                    FeatureInputReader.Fail("InvalidPresentationHash", field);
                }
            }

            return hash;
        }
    }
}
