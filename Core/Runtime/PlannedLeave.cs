using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Core {
    /// <summary>Marks the times a screen outside the game takes the player away on purpose: a payment sheet, a sign-in, a permission prompt, a store page.
    /// Coming back from one is not a new visit, so com.riseon.ads shows no App Open ad for it. RiseOn packs mark their own screens.</summary>
    public static class PlannedLeave {
        private const int NextLimit = 5000;
        // Also read from native callbacks on other threads.
        private static int active, session;

        public static bool IsActive => Volatile.Read(ref active) > 0;

        /// <summary>For a screen that tells when it closed. Dispose the result then: <c>using var leave = PlannedLeave.Begin();</c></summary>
        public static IDisposable Begin() => new Scope();

        /// <summary>For a screen whose task ends when it closed.</summary>
        public static async Task<T> During<T>(Task<T> screen) {
            using var leave = Begin();
            return await screen;
        }

        /// <summary>For a screen that tells nothing, such as <c>Application.OpenURL</c>. Call it right before: it marks only the next time the player leaves.</summary>
        public static async void Next() {
            using var leave = Begin();
            bool left = false;
            var back = new TaskCompletionSource<bool>();
            Application.focusChanged += OnFocus;
            try {
                await Task.WhenAny(back.Task, Task.Delay(NextLimit));
                if (left) await back.Task;
            } finally { Application.focusChanged -= OnFocus; }

            void OnFocus(bool focused) {
                if (!focused) left = true;
                else if (left) back.TrySetResult(true);
            }
        }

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