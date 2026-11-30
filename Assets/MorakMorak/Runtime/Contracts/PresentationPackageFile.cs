using System;

namespace MorakMorak.Contracts
{
    public sealed class PresentationPackageFile
    {
        private readonly byte[] _bytes;
        public int Length
        {
            get
            {
                return _bytes.Length;
            }
        }

        public PresentationPackageFile(byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            _bytes = (byte[])bytes.Clone();
        }

        public byte[] CopyBytes()
        {
            return (byte[])_bytes.Clone();
        }
    }
}
