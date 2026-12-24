using System;
using System.Threading;
using UnityEngine;

namespace RiseOn.Core {
    /// <summary>Marks the times a screen outside the game takes the player away on purpose: a payment sheet, a sign-in, a permission prompt, a store page.
    /// Coming back from one is not a new visit, so com.riseon.ads shows no App Open ad for it. RiseOn packs mark their own screens.<br/>
    /// It only keeps the marks. For a screen that does not tell when it closed, use <c>PlatformSdk</c> of com.riseon.platform, which marks, opens and notices the return.</summary>
    public static class PlannedLeave {
        // Also read from native callbacks on other threads.
        private static int active, session;

        public static bool IsActive => Volatile.Read(ref active) > 0;

        /// <summary>Call it before opening the screen, and dispose the result when the screen closed: <c>using var leave = PlannedLeave.Begin();</c></summary>
        public static IDisposable Begin() => new Scope();

        // Static state outlives a play session when the Editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ++session; active = 0; }

        private sealed class Scope : IDisposable {
            private readonly int owner = session;
            private int disposed;
            internal Scope() { Interlocked.Increment(ref active); }
            public void Dispose() {
                if (Interlocked.Exchange(ref disposed, 1) == 0 && owner == session) Interlocked.Decrement(ref active);
            }
        }
    }
}