// These fixtures deliberately set and corrupt the state owned by the defaults.
#pragma warning disable PAUSE004
using System;
using System.Collections;
using UnityEditor;
using UnityEngine.TestTools;
using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Utility.Pause.Tests {
    public class PauseTests {
        // UTF serializes the fixture when pending compilation reloads the domain.
        [SerializeField] private float timeScale;
        [SerializeField] private bool audioPause;

        [SetUp]
        public void SetUp() {
            PauseSession.Reset();
            timeScale = Time.timeScale;
            audioPause = AudioListener.pause;
        }

        [TearDown]
        public void TearDown() {
            PauseSession.Reset();
            Time.timeScale = timeScale;
            AudioListener.pause = audioPause;
        }

        [Test]
        public void DefaultsRestoreCapturedValuesAfterLastIndependentRequest() {
            Time.timeScale = 0.35f;
            AudioListener.pause = false;
            var gameplay = IGameplayPauseHandler.Pause();
            var nested = IGameplayPauseHandler.EditorPause();
            var audio = IAudioPauseHandler.Pause();
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
            gameplay.Dispose();
            gameplay.Dispose();
            Assert.That(IGameplayPauseHandler.IsPaused, Is.True);
            audio.Dispose();
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            nested.Dispose();
            Assert.That(Time.timeScale, Is.EqualTo(0.35f));
            Assert.That(IGameplayPauseHandler.IsPaused, Is.False);
        }

        [Test]
        public void AlreadyPausedDefaultsStayPausedAfterRelease() {
            Time.timeScale = 0;
            AudioListener.pause = true;
            using (IGameplayPauseHandler.Pause()) using (IAudioPauseHandler.EditorPause()) {}
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
        }

        [Test]
        public void ResetRestoresDefaultsAndInvalidatesOldHandles() {
            Time.timeScale = 0.6f;
            AudioListener.pause = false;
            var oldGame = IGameplayPauseHandler.Pause();
            var oldAudio = IAudioPauseHandler.Pause();
            PauseSession.Reset();
            Assert.That(Time.timeScale, Is.EqualTo(0.6f));
            Assert.That(AudioListener.pause, Is.False);
            using (IGameplayPauseHandler.Pause()) using (IAudioPauseHandler.Pause()) {
                oldGame.Dispose(); oldAudio.Dispose();
                Assert.That(IGameplayPauseHandler.IsPaused && IAudioPauseHandler.IsPaused, Is.True);
            }
        }

        [Test]
        public void DirectChangesDuringDefaultPauseSurfaceAnError() {
            var request = IGameplayPauseHandler.Pause();
            Time.timeScale = 1;
            Assert.Throws<InvalidOperationException>(() => request.Dispose());
            Time.timeScale = 0;
            request.Dispose();
            var audio = IAudioPauseHandler.Pause();
            AudioListener.pause = false;
            Assert.Throws<InvalidOperationException>(() => IAudioPauseHandler.Pause());
            AudioListener.pause = true;
            audio.Dispose();
        }

        [Test]
        public void CustomHandlerIsLazyAndReceivesOnlyBoundaryTransitions() {
            int made = 0, paused = 0, resumed = 0;
            var state = new PauseState<object>(_ => ++paused, _ => ++resumed, () => Assert.Fail(), () => Assert.Fail(), () => Assert.Fail());
            state.Register(() => { ++made; return new object(); });
            Assert.That(made, Is.Zero);
            var first = state.Acquire();
            var second = state.Acquire();
            first.Dispose(); first.Dispose();
            Assert.That((made, paused, resumed), Is.EqualTo((1, 1, 0)));
            second.Dispose();
            using (state.Acquire()) {}
            Assert.That((made, paused, resumed), Is.EqualTo((1, 2, 2)));
        }

        [Test]
        public void RegistrationIsUniqueAndFixedForTheSession() {
            var state = NewState();
            Assert.Throws<ArgumentNullException>(() => state.Register(null));
            state.Register(() => new object());
            Assert.Throws<InvalidOperationException>(() => state.Register(() => new object()));
            state.Reset(); state.Seal();
            Assert.Throws<InvalidOperationException>(() => state.Register(() => new object()));
            state.Reset(); using (state.Acquire()) {}
            Assert.Throws<InvalidOperationException>(() => state.Register(() => new object()));
        }

        [Test]
        public void CustomResetResumesOnceAndOldDisposeCannotReleaseNewSession() {
            int resumes = 0;
            var state = new PauseState<object>(_ => {}, _ => ++resumes, () => {}, () => {}, () => {});
            state.Register(() => new object());
            var old = state.Acquire();
            state.Reset(); state.Register(() => new object());
            using (state.Acquire()) { old.Dispose(); Assert.That(state.IsPaused, Is.True); }
            Assert.That(resumes, Is.EqualTo(2));
        }

        [Test]
        public void FailedFactoryOrTransitionIsNotSilentlyReplacedByDefault() {
            var state = NewState();
            state.Register(() => throw new InvalidOperationException("factory"));
            Assert.Throws<InvalidOperationException>(() => state.Acquire());
            Assert.That(state.IsPaused, Is.False);
            state.Reset(); state.Register(() => null);
            Assert.Throws<InvalidOperationException>(() => state.Acquire());
            Assert.That(state.IsPaused, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedResumeConsumesOnlyItsOwnRequest(bool custom) {
            int resumes = 0;
            Action resume = () => { if (++resumes is 1) throw new InvalidOperationException("resume"); };
            var state = new PauseState<object>(_ => {}, _ => resume(), () => {}, resume, () => {});
            if (custom) state.Register(() => new object());
            var old = state.Acquire();
            Assert.Throws<InvalidOperationException>(() => old.Dispose());
            Assert.That(state.IsPaused, Is.False);
            using (state.Acquire()) {
                old.Dispose();
                Assert.That(state.IsPaused, Is.True);
                Assert.That(resumes, Is.EqualTo(1));
            }
            Assert.That(resumes, Is.EqualTo(2));
        }

        [Test]
        public void ReentrantTransitionIsRejected() {
            PauseState<object> state = null;
            state = new PauseState<object>(_ => state.Acquire(), _ => {}, () => {}, () => {}, () => {});
            state.Register(() => new object());
            Assert.Throws<InvalidOperationException>(() => state.Acquire());
            Assert.That(state.IsPaused, Is.False);
        }

        [Test]
        public void InertHandleIsReusable() {
            EmptyPause.instance.Dispose(); EmptyPause.instance.Dispose();
            Assert.That(IGameplayPauseHandler.IsPaused || IAudioPauseHandler.IsPaused, Is.False);
        }


        private sealed class PlayBoundaries {
            internal int enteredPlay;
            internal int enteredEdit;

            internal void Observe(PlayModeStateChange state) {
                if (state is PlayModeStateChange.EnteredPlayMode) ++enteredPlay;
                if (state is PlayModeStateChange.EnteredEditMode) ++enteredEdit;
            }
        }

        [UnityTest]
        public IEnumerator RealPlaySessionsResetWhenDomainReloadIsDisabled() {
            // Earlier EditMode tests can leave a script reload pending behind UTF's reload lock.
            // Consume it before saving options or subscribing to either Play session.
            if (EditorApplication.isCompiling) yield return new WaitForDomainReload();
            Assert.That(EditorApplication.isCompiling, Is.False, "Script compilation is still pending before Play.");
            Assert.That(EditorUtility.scriptCompilationFailed, Is.False, "Script compilation failed before Play.");

            bool enabled = EditorSettings.enterPlayModeOptionsEnabled;
            var options = EditorSettings.enterPlayModeOptions;
            var boundaries = new PlayBoundaries();
            EditorApplication.playModeStateChanged += boundaries.Observe;
            try {
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                yield return new EnterPlayMode(false);
                var deadline = EditorApplication.timeSinceStartup + 10;
                while (boundaries.enteredPlay < 1 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(boundaries.enteredPlay, Is.EqualTo(1), "First Play entry did not complete.");
                Assert.That(EditorApplication.isPlaying, Is.True);
                var oldGame = IGameplayPauseHandler.Pause();
                var oldAudio = IAudioPauseHandler.Pause();
                yield return new ExitPlayMode();
                deadline = EditorApplication.timeSinceStartup + 10;
                while (boundaries.enteredEdit < 1 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(boundaries.enteredEdit, Is.EqualTo(1), "First Play exit did not complete.");
                Assert.That(IGameplayPauseHandler.IsPaused || IAudioPauseHandler.IsPaused, Is.False);
                yield return new EnterPlayMode(false);
                deadline = EditorApplication.timeSinceStartup + 10;
                while (boundaries.enteredPlay < 2 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(boundaries.enteredPlay, Is.EqualTo(2), "Second Play entry did not complete.");
                Assert.That(EditorApplication.isPlaying, Is.True);
                using (IGameplayPauseHandler.Pause()) using (IAudioPauseHandler.Pause()) {
                    oldGame.Dispose(); oldAudio.Dispose();
                    Assert.That(IGameplayPauseHandler.IsPaused && IAudioPauseHandler.IsPaused, Is.True);
                }
                yield return new ExitPlayMode();
                deadline = EditorApplication.timeSinceStartup + 10;
                while (boundaries.enteredEdit < 2 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(boundaries.enteredEdit, Is.EqualTo(2), "Second Play exit did not complete.");
                Assert.That(IGameplayPauseHandler.IsPaused || IAudioPauseHandler.IsPaused, Is.False);
            } finally {
                EditorApplication.playModeStateChanged -= boundaries.Observe;
                EditorSettings.enterPlayModeOptionsEnabled = enabled;
                EditorSettings.enterPlayModeOptions = options;
            }
        }

        private static PauseState<object> NewState() {
            return new PauseState<object>(_ => {}, _ => {}, () => {}, () => {}, () => {});
        }
    }
}