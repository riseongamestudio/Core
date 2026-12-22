using System;
using NUnit.Framework;

namespace RiseOn.Core.Tests {
    public sealed class ResultTests {
        private enum Code { Done, Offline }

        [Test]
        public void SuccessCarriesItsCodeAndValue() {
            var plain = Result<Code>.Success(Code.Done);
            Assert.That(plain.IsSuccess, Is.True); Assert.That(plain.Error, Is.Null); Assert.That(plain.ToString(), Is.EqualTo("Done"));
            var valued = Result<int, Code>.Success(7, Code.Done);
            Assert.That(valued.Value, Is.EqualTo(7)); Assert.That(valued.TryGetValue(out int value), Is.True); Assert.That(value, Is.EqualTo(7));
        }

        [Test]
        public void ReadingAFailedValueSaysWhyTheCallFailed() {
            var cause = new TimeoutException("No answer");
            var result = Result<int, Code>.Failure(Code.Offline, new ResultError("LoadAsync", "The service did not respond", "GooglePlay", "7", cause));
            Assert.That(result.IsSuccess, Is.False); Assert.That(result.TryGetValue(out _), Is.False);
            var error = Assert.Throws<InvalidOperationException>(() => _ = result.Value);
            Assert.That(error.InnerException, Is.SameAs(cause));
            Assert.That(error.Message, Does.Contain("Offline: LoadAsync: The service did not respond (GooglePlay/7) [TimeoutException: No answer]"));
            Assert.That(((Result<Code>)result).ToString(), Is.EqualTo(result.ToString()));
        }

        [Test]
        public void LogLineDoesNotRepeatTheExceptionMessage() {
            Assert.That(new ResultError("SaveAsync", "Disk full", exception: new Exception("Disk full")).ToString(), Is.EqualTo("SaveAsync: Disk full [Exception]"));
            Assert.That(new ResultError("SaveAsync", "Disk full", vendorCode: "28").ToString(), Is.EqualTo("SaveAsync: Disk full (vendor/28)"));
        }

        [Test]
        public void AFailureNeedsAnExplanation() {
            Assert.Throws<ArgumentNullException>(() => Result<Code>.Failure(Code.Offline, null));
            Assert.Throws<ArgumentNullException>(() => Result<int, Code>.Failure(Code.Offline, null));
            Assert.Throws<ArgumentException>(() => _ = new ResultError("", "x")); Assert.Throws<ArgumentException>(() => _ = new ResultError("x", " "));
        }
    }
}