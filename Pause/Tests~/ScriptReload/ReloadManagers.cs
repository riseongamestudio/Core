using RiseOn.Utility.Pause;
using UnityEngine;

namespace RiseOn.Utility.Pause.ReloadTests {
    public sealed class GameplayPauseManager : IGameplayPauseHandler {
        private float saved;
        public static int Pauses { get; private set; }
        public static int Resumes { get; private set; }

        void IGameplayPauseHandler.OnPause() {
            ++Pauses;
            saved = Time.timeScale;
            Time.timeScale = 0;
        }

        void IGameplayPauseHandler.OnResume() {
            ++Resumes;
            Time.timeScale = saved;
        }
    }

    public sealed class AudioPauseManager : IAudioPauseHandler {
        private bool saved;
        public static int Pauses { get; private set; }
        public static int Resumes { get; private set; }

        void IAudioPauseHandler.OnPause() {
            ++Pauses;
            saved = AudioListener.pause;
            AudioListener.pause = true;
        }

        void IAudioPauseHandler.OnResume() {
            ++Resumes;
            AudioListener.pause = saved;
        }
    }
}