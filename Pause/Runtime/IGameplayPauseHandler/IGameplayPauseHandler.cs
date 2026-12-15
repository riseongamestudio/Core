using System;
using System.ComponentModel;
using UnityEngine;

namespace RiseOn.Utility.Pause {
    /// <summary>
    /// Pauses gameplay independently of audio.<br/>
    /// Use on Unity's main thread and dispose each request when its owner finishes.<br/>
    /// A concrete, non-generic, top-level class can replace the default with explicit OnPause and OnResume implementations.
    /// </summary>
    public interface IGameplayPauseHandler {
        private static float savedTimeScale;
        private static readonly PauseState<IGameplayPauseHandler> state = new(
            handler => handler.OnPause(), handler => handler.OnResume(),
            () => { savedTimeScale = Time.timeScale; Time.timeScale = 0; },
            () => { Time.timeScale = savedTimeScale; },
            () => { if (Time.timeScale is not 0) throw new InvalidOperationException("Time.timeScale changed during a gameplay pause. Use IGameplayPauseHandler.Pause() and dispose its handle."); });

        /// <summary>Whether this seam has any live requests; a late-starting handler can read it before starting work.</summary>
        public static bool IsPaused => state.IsPaused;

        /// <summary>Acquires one pause request on every platform; only the last live request resumes this seam.</summary>
        public static IDisposable Pause() {
            return state.Acquire();
        }

        /// <summary>Acquires the same pause in the Editor; outside the Editor, returns an inert disposable.</summary>
        public static IDisposable EditorPause() {
            return Application.isEditor ? Pause() : EmptyPause.instance;
        }

        /// <summary>Pauses this seam on its first request.</summary>
        protected void OnPause();

        /// <summary>Resumes this seam after its last request is disposed.</summary>
        protected void OnResume();

        /// <summary>Called only by generated registration before scene loading.</summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public static void RegisterGenerated(Func<IGameplayPauseHandler> factory) {
            state.Register(factory);
        }

        internal static void ResetSession() {
            state.Reset();
        }

        internal static void SealRegistration() {
            state.Seal();
        }
    }
}