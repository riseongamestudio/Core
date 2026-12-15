using UnityEngine;

namespace RiseOn.Utility.Pause {
    internal static class PauseSession {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() {
            try {
                IGameplayPauseHandler.ResetSession();
            } finally {
                IAudioPauseHandler.ResetSession();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Seal() {
            IGameplayPauseHandler.SealRegistration();
            IAudioPauseHandler.SealRegistration();
        }
    }
}