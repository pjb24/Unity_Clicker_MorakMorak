using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class ConfigurationFileStore : IRawConfigurationStore
    {
        private readonly string _root;
        private readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);
        public ConfigurationFileStore(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                throw new ArgumentException("A configuration root is required.");
            }

            _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        public FeatureValidationResult<ConfigurationFileSnapshot> Read(string key)
        {
            string path;
            if (!TryPath(key, out path))
            {
                return Fail("InvalidConfigurationPath", key);
            }

            try
            {
                if (!File.Exists(path))
                {
                    return Fail("ConfigurationFileNotFound", key);
                }

                if (new FileInfo(path).Length > ConfigurationJsonCodec.MaximumCharacters * 4)
                {
                    return Fail("ConfigurationJsonBudgetExceeded", key);
                }

                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length > ConfigurationJsonCodec.MaximumCharacters * 4)
                {
                    return Fail("ConfigurationJsonBudgetExceeded", key);
                }

                return FeatureValidationResult<ConfigurationFileSnapshot>.Success(new ConfigurationFileSnapshot(Decode(bytes), Version(bytes), bytes));
            }
            catch (IOException)
            {
                return Fail("ConfigurationReadFailed", key);
            }
            catch (UnauthorizedAccessException)
            {
                return Fail("ConfigurationReadFailed", key);
            }
            catch (DecoderFallbackException)
            {
                return Fail("InvalidConfigurationEncoding", key);
            }
        }

        public FeatureValidationResult<ConfigurationFileSnapshot> Commit(string key, string validatedText, string expectedVersion)
        { return CommitCore(key, validatedText, expectedVersion, null); }

        public FeatureValidationResult<ConfigurationFileSnapshot> CommitRaw(string key, string validatedText, byte[] originalBytes, string expectedVersion)
        {
            if (originalBytes == null || originalBytes.Length > ConfigurationJsonCodec.MaximumCharacters * 4) { return Fail("ConfigurationJsonBudgetExceeded", key); }
            byte[] bytes = (byte[])originalBytes.Clone();
            try { if (Decode(bytes) != validatedText) { return Fail("InvalidConfigurationEncoding", key); } }
            catch (DecoderFallbackException) { return Fail("InvalidConfigurationEncoding", key); }
            return CommitCore(key, validatedText, expectedVersion, bytes);
        }
        private FeatureValidationResult<ConfigurationFileSnapshot> CommitCore(string key, string validatedText, string expectedVersion, byte[] originalBytes)
        {
            string path;
            if (!TryPath(key, out path))
            {
                return Fail("InvalidConfigurationPath", key);
            }

            FeatureValidationResult<object> syntax = new ConfigurationJsonCodec().Parse(validatedText);
            if (!syntax.IsValid)
            {
                return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(syntax.Error);
            }

            string temporary = null;
            FeatureValidationResult<ConfigurationFileSnapshot> outcome;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // Delete through the owned handle, never with a racy delete-after-unlock.
                // A legacy leftover is opened exclusively and removed on this handle's close too.
                FileStream lease;
                try
                {
                    lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                }
                catch (IOException error)
                {
                    return Fail("ConfigurationLockUnavailable", key, error.Message);
                }

                using (lease)
                {
                    if (!Matches(path, expectedVersion))
                    {
                        return Fail("ConfigurationWriteConflict", key, expectedVersion == null ? "새 파일 생성 대상이 이미 존재합니다. 기존 파일을 열거나 명시적으로 덮어쓰기를 선택하세요." : "파일을 읽거나 저장한 뒤 대상 내용이 변경되었습니다. 다시 열어 변경 내용을 확인하세요.");
                    }

                    byte[] bytes = originalBytes ?? _utf8.GetBytes(validatedText);
                    string version = Version(bytes);
                    temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }

                    byte[] verified = File.ReadAllBytes(temporary);
                    if (Version(verified) != version || Decode(verified) != validatedText)
                    {
                        throw new IOException("Temporary configuration verification failed.");
                    }

                    if (!Matches(path, expectedVersion))
                    {
                        throw new WriteConflict();
                    }

                    if (expectedVersion == null)
                    {
                        File.Move(temporary, path);
                    }
                    else
                    {
                        File.Replace(temporary, path, null);
                    }

                    temporary = null;
                    outcome = FeatureValidationResult<ConfigurationFileSnapshot>.Success(new ConfigurationFileSnapshot(validatedText, version, bytes));
                }
            }
            catch (WriteConflict)
            {
                outcome = Fail("ConfigurationWriteConflict", key, "저장 준비 중 대상 내용이 변경되어 덮어쓰기를 중단했습니다.");
            }
            catch (IOException error)
            {
                outcome = Fail("ConfigurationWriteFailed", key, error.Message);
            }
            catch (UnauthorizedAccessException error)
            {
                outcome = Fail("ConfigurationWriteFailed", key, error.Message);
            }
            catch (EncoderFallbackException)
            {
                outcome = Fail("InvalidConfigurationEncoding", key);
            }
            catch (DecoderFallbackException)
            {
                outcome = Fail("InvalidConfigurationEncoding", key);
            }

            if (temporary != null && File.Exists(temporary))
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (IOException)
                {
                    return Fail("ConfigurationTemporaryCleanupFailed", key);
                }
                catch (UnauthorizedAccessException)
                {
                    return Fail("ConfigurationTemporaryCleanupFailed", key);
                }
            }

            return outcome;
        }

        private bool TryPath(string key, out string path)
        {
            path = null;
            if (string.IsNullOrWhiteSpace(key) || key.IndexOf('\0') >= 0 || Path.IsPathRooted(key) || !key.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string[] parts = key.Replace('\\', '/').Split('/');
            foreach (string part in parts)
            {
                if (part == ".." || part == "." || part.Length == 0 || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    return false;
                }
            }

            try
            {
                path = Path.GetFullPath(Path.Combine(_root, key));
                return path.StartsWith(_root, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (NotSupportedException)
            {
                return false;
            }
            catch (PathTooLongException)
            {
                return false;
            }
        }

        private bool Matches(string path, string expected)
        {
            if (expected == null)
            {
                return !File.Exists(path);
            }

            return File.Exists(path) && new FileInfo(path).Length <= ConfigurationJsonCodec.MaximumCharacters * 4 && Version(File.ReadAllBytes(path)) == expected;
        }

        private string Decode(byte[] bytes)
        {
            int start = bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191 ? 3 : 0;
            return _utf8.GetString(bytes, start, bytes.Length - start);
        }

        private static string Version(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
            {
                return Convert.ToBase64String(hash.ComputeHash(bytes));
            }
        }

        private static FeatureValidationResult<ConfigurationFileSnapshot> Fail(string code, string key, string details = null)
        {
            return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(new FeatureDiagnostic(code, "configurationFile", key, details: details));
        }

        private sealed class WriteConflict : IOException
        {
        }
    }
}
