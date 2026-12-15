using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace RiseOn.Utility.Editor {
    // SHA-256 remains byte-for-byte identical. All files are read for every revision.
    // Unity Mono's managed SHA-256 is slow for large project trees on Windows.
    internal sealed class RevisionContentHash : IDisposable {
        IncrementalHash managed;
        IntPtr algorithm, hash, storage;
        bool finished;
        internal string Backend => managed == null ? "WindowsCngSHA256" : "ManagedSHA256";
        internal RevisionContentHash(bool forceManaged = false) {
            if (!forceManaged && Path.DirectorySeparatorChar == '\\') {
                try { Open(); return; }
                catch (DllNotFoundException) { Release(); }
                catch (EntryPointNotFoundException) { Release(); }
                catch (CryptographicException) { Release(); }
                catch { Release(); throw; }
            }
            managed = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        }
        void Open() {
            Check(BCryptOpenAlgorithmProvider(out algorithm, "SHA256", null, 0));
            var length = new byte[4]; int written;
            Check(BCryptGetProperty(algorithm, "ObjectLength", length, length.Length, out written, 0));
            if (written != 4 || BitConverter.ToInt32(length, 0) <= 0) throw new CryptographicException("Invalid SHA256 provider object length.");
            int size = BitConverter.ToInt32(length, 0); storage = Marshal.AllocHGlobal(size);
            Check(BCryptCreateHash(algorithm, out hash, storage, size, null, 0, 0));
        }
        internal void AppendData(byte[] bytes) => AppendData(bytes, 0, bytes.Length);
        internal void AppendData(byte[] bytes, int offset, int count) {
            if (finished) throw new InvalidOperationException("Hash already finished.");
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (offset < 0 || count < 0 || offset > bytes.Length - count) throw new ArgumentOutOfRangeException(nameof(count));
            if (managed != null) { managed.AppendData(bytes, offset, count); return; }
            if (count == 0) return;
            if (offset == 0) Check(BCryptHashData(hash, bytes, count, 0));
            else { var part = new byte[count]; Buffer.BlockCopy(bytes, offset, part, 0, count); Check(BCryptHashData(hash, part, count, 0)); }
        }
        internal byte[] Finish() {
            if (finished) throw new InvalidOperationException("Hash already finished.");
            finished = true;
            if (managed != null) return managed.GetHashAndReset();
            var result = new byte[32]; Check(BCryptFinishHash(hash, result, result.Length, 0)); return result;
        }
        static void Check(int status) { if (status < 0) throw new CryptographicException("Windows SHA256 failed with NTSTATUS 0x" + status.ToString("X8")); }
        void Release() {
            if (hash != IntPtr.Zero) { BCryptDestroyHash(hash); hash = IntPtr.Zero; }
            if (storage != IntPtr.Zero) { Marshal.FreeHGlobal(storage); storage = IntPtr.Zero; }
            if (algorithm != IntPtr.Zero) { BCryptCloseAlgorithmProvider(algorithm, 0); algorithm = IntPtr.Zero; }
        }
        public void Dispose() { finished = true; managed?.Dispose(); managed = null; Release(); }
        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptOpenAlgorithmProvider(out IntPtr handle, string id, string implementation, int flags);
        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptGetProperty(IntPtr handle, string property, [Out] byte[] output, int size, out int written, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptCreateHash(IntPtr algorithm, out IntPtr hash, IntPtr storage, int storageSize, byte[] secret, int secretSize, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptHashData(IntPtr hash, byte[] input, int length, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptFinishHash(IntPtr hash, [Out] byte[] output, int length, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptDestroyHash(IntPtr hash);
        [DllImport("bcrypt.dll")] static extern int BCryptCloseAlgorithmProvider(IntPtr algorithm, int flags);
    }
}