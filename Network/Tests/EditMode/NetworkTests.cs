using System;
using System.Threading;
using NUnit.Framework;

namespace RiseOn.Core.Network.Tests {
    /// <summary>Only the paths that answer before a request leaves the device.</summary>
    public sealed class NetworkTests {
        [TestCase(0f), TestCase(-1f), TestCase(float.NaN), TestCase(float.PositiveInfinity)]
        public void InvalidTimeoutIsRefusedByTheCallItself(float seconds) {
            Assert.Throws<ArgumentOutOfRangeException>(() => NetworkTime.NowAsync(seconds));
            Assert.Throws<ArgumentOutOfRangeException>(() => Connectivity.HasNetworkAsync(seconds));
        }

        [Test]
        public void CanceledTimeRequestIsCanceledNotTimedOut() {
            var token = new CancellationToken(true);
            Assert.Catch<OperationCanceledException>(() => NetworkTime.NowAsync(cancellationToken: token).GetAwaiter().GetResult());
        }

        [Test]
        public void CanceledProbeIsCanceledNotOffline() {
            var token = new CancellationToken(true);
            Assert.Catch<OperationCanceledException>(() => Connectivity.HasNetworkAsync(cancellationToken: token).GetAwaiter().GetResult());
        }
    }
}