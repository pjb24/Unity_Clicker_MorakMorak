using System;
using System.IO;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class PresentationPackageFileSource : IPresentationPackageSource
    {
        private readonly string _root;
        public PresentationPackageFileSource(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                throw new ArgumentException("A package root is required.");
            }

            _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        public FeatureValidationResult<PresentationPackageFile> ReadManifest()
        {
            return ReadBounded("manifest.json", PresentationDataLimits.ManifestBytes);
        }

        public FeatureValidationResult<PresentationPackageFile> Read(string relativePath)
        {
            return ReadBounded(relativePath, PresentationDataLimits.MaximumAssetBytes);
        }

        private FeatureValidationResult<PresentationPackageFile> ReadBounded(string key, int maximum)
        {
            if (!PresentationRelativePath.IsValid(key))
            {
                return Fail("InvalidPresentationPath", "payloadPath");
            }

            foreach (string part in key.Split('/'))
            {
                if (part == "" || part == "." || part == "..")
                {
                    return Fail("InvalidPresentationPath", "payloadPath");
                }
            }

            try
            {
                string path = Path.GetFullPath(Path.Combine(_root, key));
                if (!path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
                {
                    return Fail("InvalidPresentationPath", key);
                }

                // Check every existing ancestor, including ancestors of the supplied root.
                string ancestor = path;
                while (!string.IsNullOrEmpty(ancestor))
                {
                    if ((File.Exists(ancestor) || Directory.Exists(ancestor)) && (File.GetAttributes(ancestor) & FileAttributes.ReparsePoint) != 0)
                    {
                        return Fail("PresentationLinkPathRejected", key);
                    }

                    ancestor = Path.GetDirectoryName(ancestor);
                }

                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length > maximum)
                    {
                        return Fail("PresentationPayloadBudgetExceeded", key);
                    }

                    byte[] bytes = new byte[(int)stream.Length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int count = stream.Read(bytes, offset, bytes.Length - offset);
                        if (count == 0)
                        {
                            return Fail("PresentationReadFailed", key);
                        }

                        offset += count;
                    }

                    if (stream.ReadByte() != -1)
                    {
                        return Fail("PresentationPayloadBudgetExceeded", key);
                    }

                    return FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(bytes));
                }
            }
            catch (IOException)
            {
                return Fail("PresentationReadFailed", key);
            }
            catch (UnauthorizedAccessException)
            {
                return Fail("PresentationReadFailed", key);
            }
            catch (ArgumentException)
            {
                return Fail("InvalidPresentationPath", key);
            }
        }

        private static FeatureValidationResult<PresentationPackageFile> Fail(string code, string field)
        {
            return FeatureValidationResult<PresentationPackageFile>.Failure(new FeatureDiagnostic(code, field));
        }
    }
}
