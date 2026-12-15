using System;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using RiseOn.Utility.Editor;

namespace RiseOn.Utility.Tests {
    public sealed class RevisionContentHashTests {
        static string Hex(byte[] data) => BitConverter.ToString(data).Replace("-", "").ToLowerInvariant();
        static string Digest(byte[] data, int chunk, bool managed = false) {
            using var hash = new RevisionContentHash(managed);
            for (int offset = 0; offset < data.Length; offset += chunk) hash.AppendData(data, offset, Math.Min(chunk, data.Length - offset));
            return Hex(hash.Finish());
        }
        [TestCase("", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
        [TestCase("abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
        public void StandardVectorsHaveTheSameDigest(string value, string expected) => Assert.That(Digest(Encoding.UTF8.GetBytes(value), 1), Is.EqualTo(expected));
        [TestCase(55)][TestCase(56)][TestCase(63)][TestCase(64)][TestCase(65)][TestCase(65535)][TestCase(65536)][TestCase(65537)]
        public void ChunkBoundariesAndManagedFallbackAreByteEquivalent(int length) {
            var bytes = new byte[length]; new Random(length).NextBytes(bytes); using var sha = SHA256.Create(); var expected = Hex(sha.ComputeHash(bytes));
            foreach (var chunk in new[] { 1, 7, 65536 }) Assert.That(Digest(bytes, chunk), Is.EqualTo(expected));
            Assert.That(Digest(bytes, 65536, true), Is.EqualTo(expected));
        }
        [Test] public void InvalidRangeAndFinishedOrDisposedInstancesFailClosed() {
            using var hash = new RevisionContentHash();
            Assert.Throws<ArgumentOutOfRangeException>(() => hash.AppendData(new byte[2], 1, 2));
            hash.Finish(); Assert.Throws<InvalidOperationException>(() => hash.AppendData(new byte[1]));
            Assert.Throws<InvalidOperationException>(() => hash.Finish());
            var disposed = new RevisionContentHash(); disposed.Dispose(); Assert.Throws<InvalidOperationException>(() => disposed.AppendData(new byte[1]));
        }
    }
}