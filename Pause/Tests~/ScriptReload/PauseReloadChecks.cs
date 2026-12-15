// This fixture deliberately writes the defaults' initial state.
#pragma warning disable PAUSE004
using System;
using System.IO;
using RiseOn.Utility.Pause;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
#if PAUSE_RELOAD_FIXTURE
using RiseOn.Utility.Pause.ReloadTests;
#endif

public static class PauseReloadChecks {
    private const string Key = "RiseOn.Pause.ReloadChecks.";
    private static IDisposable gameplay;
    private static IDisposable audio;
    private static int frames;
    private static string Output {
        get {
            #if PAUSE_RELOAD_FIXTURE
            return Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, "r1-reload-custom.txt");
            #endif

            #pragma warning disable CS0162 // Unreachable code detected
            return Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, "r1-reload-default.txt");
            #pragma warning restore CS0162 // Unreachable code detected
        }
    }

    public static void Run() {
        try {
            SessionState.SetBool(Key + "enabled", EditorSettings.enterPlayModeOptionsEnabled);
            SessionState.SetInt(Key + "options", (int)EditorSettings.enterPlayModeOptions);
            SessionState.SetInt(Key + "phase", 1);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        } catch (Exception error) { Fail(error); }

        static void BeforeReload() {
            try {
                if (SessionState.GetInt(Key + "phase", 0) is not 2) return;
                CheckRestored();
        #if PAUSE_RELOAD_FIXTURE
                Check(GameplayPauseManager.Resumes is 1 && AudioPauseManager.Resumes is 1, "Reload must resume both custom handlers before their statics disappear.");
        #endif
                using (IGameplayPauseHandler.Pause()) using (IAudioPauseHandler.Pause()) {
                    gameplay.Dispose(); gameplay.Dispose();
                    audio.Dispose(); audio.Dispose();
                    Check(IGameplayPauseHandler.IsPaused && IAudioPauseHandler.IsPaused, "Old handles must not release requests after reload cleanup.");
                }
                CheckRestored();
                File.AppendAllText(Output, "PASS before unload: restored 0.4/False; stale Dispose cannot release fresh requests\n");
            } catch (Exception error) { Fail(error); }
        }
    }

    private static void Tick() {
        try {
            if (++frames < 20) return;
            if (SessionState.GetInt(Key + "phase", 0) is 3) {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EditorApplication.update -= Tick;
                Restore();
                EditorApplication.Exit(0);
                return;
            }
            if (!EditorApplication.isPlaying) return;
            Time.timeScale = 0.4f;
            AudioListener.pause = false;
            gameplay = IGameplayPauseHandler.Pause();
            audio = IAudioPauseHandler.EditorPause();
            Check(IGameplayPauseHandler.IsPaused && IAudioPauseHandler.IsPaused, "Both requests must be live before reload.");
            Check(Time.timeScale is 0 && AudioListener.pause, "Both adapters must pause before reload.");
#if PAUSE_RELOAD_FIXTURE
            Check(GameplayPauseManager.Pauses is 1 && AudioPauseManager.Pauses is 1, "Both generated factories must be installed before reload.");
#endif
            File.WriteAllText(Output, "PASS before reload: both live, scale=0, listener=True\n");
            SessionState.SetInt(Key + "phase", 2);
            EditorApplication.update -= Tick;
            EditorUtility.RequestScriptReload();
        } catch (Exception error) { Fail(error); }
    }

    [DidReloadScripts(-10000)]
    private static void Reloaded() {
        try {
            if (SessionState.GetInt(Key + "phase", 0) is not 2) return;
            Check(EditorApplication.isPlaying, "The regression must reload scripts inside the same Play session.");
            CheckRestored();
#if PAUSE_RELOAD_FIXTURE
            Check(GameplayPauseManager.Pauses is 0 && AudioPauseManager.Pauses is 0, "Factories must remain lazy after reload.");
#endif
            using (IGameplayPauseHandler.EditorPause()) using (IAudioPauseHandler.Pause()) {
                Check(IGameplayPauseHandler.IsPaused && IAudioPauseHandler.IsPaused, "Both fresh requests must be live.");
                Check(Time.timeScale is 0 && AudioListener.pause, "Both fresh requests must pause their seam.");
#if PAUSE_RELOAD_FIXTURE
                Check(GameplayPauseManager.Pauses is 1 && AudioPauseManager.Pauses is 1, "First caller after reload must use both generated factories.");
#endif
            }
            CheckRestored();
#if PAUSE_RELOAD_FIXTURE
            Check(GameplayPauseManager.Resumes is 1 && AudioPauseManager.Resumes is 1, "Fresh custom requests must each resume exactly once.");
#endif
            File.AppendAllText(Output, "PASS after real reload: no live requests, correct factories, fresh acquire/dispose restores 0.4/False\n");
            SessionState.SetInt(Key + "phase", 3);
            frames = 0;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = false;
        } catch (Exception error) { Fail(error); }
    }

    private static void CheckRestored() {
        Check(!IGameplayPauseHandler.IsPaused && !IAudioPauseHandler.IsPaused, "Cleanup must end both requests.");
        Check(Mathf.Approximately(Time.timeScale, 0.4f) && !AudioListener.pause, "Cleanup must restore the captured 0.4/False state.");
    }

    private static void Check(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Restore() {
        SessionState.SetInt(Key + "phase", 0);
        EditorSettings.enterPlayModeOptionsEnabled = SessionState.GetBool(Key + "enabled", false);
        EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(Key + "options", 0);
    }

    private static void Fail(Exception error) {
        Debug.LogException(error);
        File.AppendAllText(Output, "FAIL " + error + "\n");
        Restore();
        EditorApplication.Exit(1);
    }
}