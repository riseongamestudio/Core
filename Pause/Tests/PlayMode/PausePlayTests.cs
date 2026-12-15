// These fixtures deliberately set and corrupt the state owned by the defaults.
#pragma warning disable PAUSE004
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Utility.Pause.Tests {
    public class PausePlayTests {
        [SetUp]
        public void SetUp() {
            // Default-handler tests must not inherit a generated adapter from another package.
            PauseSession.Reset();
        }

        [UnityTest]
        public IEnumerator EditorRequestsShareLifetimeAndRestoreAfterFrames() {
            float saved = Time.timeScale;
            bool paused = AudioListener.pause;
            try {
                Time.timeScale = 0.7f;
                AudioListener.pause = false;
                var gameplay = IGameplayPauseHandler.Pause();
                var editor = IGameplayPauseHandler.EditorPause();
                var audio = IAudioPauseHandler.EditorPause();
                yield return null;
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(AudioListener.pause, Is.True);
                gameplay.Dispose();
                yield return null;
                Assert.That(IGameplayPauseHandler.IsPaused, Is.True);
                editor.Dispose(); audio.Dispose();
                yield return null;
                Assert.That(Time.timeScale, Is.EqualTo(0.7f));
                Assert.That(AudioListener.pause, Is.False);
            } finally {
                PauseSession.Reset();
                Time.timeScale = saved;
                AudioListener.pause = paused;
            }
        }

        [UnityTest]
        public IEnumerator RestartWithoutDomainReloadInvalidatesBothSeams() {
            var gameplay = IGameplayPauseHandler.Pause();
            var audio = IAudioPauseHandler.Pause();
            PauseSession.Reset();
            using (IGameplayPauseHandler.Pause()) using (IAudioPauseHandler.Pause()) {
                gameplay.Dispose(); audio.Dispose();
                yield return null;
                Assert.That(IGameplayPauseHandler.IsPaused && IAudioPauseHandler.IsPaused, Is.True);
            }
            Assert.That(IGameplayPauseHandler.IsPaused || IAudioPauseHandler.IsPaused, Is.False);
        }
    }
}