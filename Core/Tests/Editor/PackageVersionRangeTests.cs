using NUnit.Framework;

namespace RiseOn.Core.Editor.Tests {
    public sealed class PackageVersionRangeTests {
        [TestCase("8.0.0", true)]
        [TestCase("8.0.1-alpha.0+build.01", true)]
        [TestCase("0.0.0", true)]
        [TestCase("01.0.0", false)]
        [TestCase("8.00.0", false)]
        [TestCase("8.0.01", false)]
        [TestCase("8.0.0-01", false)]
        [TestCase("8.0.0-alpha..1", false)]
        [TestCase("8.0.0+build..1", false)]
        [TestCase("8.0.0\n", false)]
        [TestCase("8.\u0661.0", false)]
        [TestCase(null, false)]
        [TestCase("", false)]
        public void ExactVersionUsesTheSameStrictSemVerBoundary(string version, bool expected) {
            Assert.That(PackageVersionRange.IsExactVersion(version), Is.EqualTo(expected));
        }

        [TestCase("1.0.0", 1, 2, true)]
        [TestCase("1.0.0-preview", 1, 2, false)]
        [TestCase("1.0.1-preview", 1, 2, true)]
        [TestCase("2.0.0-preview", 1, 2, false)]
        [TestCase("4.0.0", 4, 5, true)]
        [TestCase("4.0.0-preview", 4, 5, false)]
        [TestCase("4.1.0-preview", 4, 5, true)]
        [TestCase("5.0.0", 4, 5, false)]
        [TestCase("8.0.0", 8, 9, true)]
        [TestCase("8.0.0+01", 8, 9, true)]
        [TestCase("8.0.1-0", 8, 9, true)]
        [TestCase("8.0.1-00", 8, 9, false)]
        [TestCase("8.0.1-alpha.01", 8, 9, false)]
        [TestCase("8.0.1-alpha.0", 8, 9, true)]
        [TestCase("8.0.1+build..x", 8, 9, false)]
        [TestCase("8.0.1\n", 8, 9, false)]
        [TestCase("8.0.0", 8, 8, false)]
        [TestCase("8.0.0", 9, 8, false)]
        [TestCase("8.0.0", -1, 9, false)]
        [TestCase("0.0.0", 0, 1, true)]
        [TestCase("0.0.0-alpha", 0, 1, false)]
        [TestCase("4.0.0", 3, 5, true)]
        [TestCase("4.0.0-alpha", 3, 5, true)]
        [TestCase("3.0.0-alpha", 3, 5, false)]
        [TestCase("3.0.1-alpha", 3, 5, true)]
        [TestCase("5.0.0-alpha", 3, 5, false)]
        [TestCase("999999999999999999999999.0.0", 5, 6, false)]
        [TestCase("5.999999999999999999999999.0", 5, 6, true)]
        [TestCase("05.0.0", 5, 6, false)]
        [TestCase("5.\u0661.0", 5, 6, false)]
        [TestCase(null, 5, 6, false)]
        [TestCase("", 5, 6, false)]
        [TestCase("5.0.0\r\n", 5, 6, false)]
        [TestCase("5.0.0+build.01", 5, 6, true)]
        public void MajorRangeUsesStrictSemVer(string version, int minimum, int maximum, bool expected) {
            Assert.That(PackageVersionRange.SupportsMajor(version, minimum, maximum), Is.EqualTo(expected));
        }
    }
}