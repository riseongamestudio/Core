using System;
using System.ComponentModel;
using UnityEngine;

namespace RiseOn.Utility.Pause {
    /// <summary>
    /// Pauses audio independently of gameplay.<br/>
    /// Use on Unity's main thread and dispose each request when its owner finishes.<br/>
    /// A concrete, non-generic, top-level class can replace the default with explicit OnPause and OnResume implementations.
    /// </summary>
    public interface IAudioPauseHandler {
        private static bool savedAudioPause;
        private static readonly PauseState<IAudioPauseHandler> state = new(
            handler => handler.OnPause(), handler => handler.OnResume(),
            () => { savedAudioPause = AudioListener.pause; AudioListener.pause = true; },
            () => { AudioListener.pause = savedAudioPause; },
            () => { if (!AudioListener.pause) throw new InvalidOperationException("AudioListener.pause changed during an audio pause. Use IAudioPauseHandler.Pause() and dispose its handle."); });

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
        public static void RegisterGenerated(Func<IAudioPauseHandler> factory) {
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