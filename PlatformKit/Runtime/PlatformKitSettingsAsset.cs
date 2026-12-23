using UnityEngine;
using UnityEngine.UIElements;
using Sirenix.OdinInspector;

namespace RiseOn.Core.PlatformKit
{
    // What players read on the pack-drawn sheets. A game in another language assigns the properties of the sheet classes.
    [System.Serializable]
    internal sealed class PlatformKitText
    {
        public string back = "Back";
        public string close = "Close";
        public string scope = "Scope";
        public string all = "All";
        public string friends = "Friends";
        public string loading = "Loading";
        public string empty = "Empty";
        public string error = "Error";
    }

    internal sealed class PlatformKitSettingsAsset : ScriptableObject
    {
        [InfoBox("Empty uses the built-in view.", InfoMessageType.None, nameof(UsesBuiltInView))]

        [SerializeField, LabelText("Custom Sheet View"), Tooltip("A UIDocument prefab for pack-drawn surfaces. Empty uses the built-in view. Native alerts on devices always use the OS dialog.")]
        GameObject customSheetView;
        [SerializeField, PropertyRange(30000, 32767)] int sortingOrder = 32000;
        [SerializeField, Tooltip("Reduce motion in addition to the OS accessibility setting.")] bool reducedMotion;

        [SerializeField, LabelText("Player text")] PlatformKitText text = new();

        bool UsesBuiltInView => customSheetView == null;



        internal GameObject CustomSheetView => customSheetView;
        internal PlatformKitText Text => text;
        internal int SortingOrder => sortingOrder;
        internal bool ReducedMotion => reducedMotion;

        internal void Configure(GameObject prefab, int order, bool reduced)
        {
            if (prefab != null && prefab.GetComponent<UIDocument>() == null)
                throw new System.ArgumentException("The custom sheet view requires a UIDocument.", nameof(prefab));
            if (order < 30000 || order > 32767) throw new System.ArgumentOutOfRangeException(nameof(order));
            customSheetView = prefab;
            sortingOrder = order;
            reducedMotion = reduced;
        }
    }

    /// <summary>What the player chose on the device. The Editor follows its own skin and the preview.</summary>
    public static class PlatformAppearance
    {
        public static bool IsDark => PlatformKitSettings.ResolveTheme() is PlatformTheme.Dark;
    }

    internal static class PlatformKitSettings
    {
        internal const string ResourcePath = "PlatformKitSettings";
        static PlatformKitSettingsAsset asset;
        static bool loaded;
#if UNITY_EDITOR
        internal static PlatformTheme PreviewTheme { get; set; }
        internal static PlatformStyle PreviewStyle { get; set; }
#endif
        static PlatformKitSettingsAsset Asset
        {
            get
            {
                if (!loaded) { asset = Resources.Load<PlatformKitSettingsAsset>(ResourcePath); loaded = true; }
                return asset;
            }
        }
        internal static GameObject CustomSheetView => Asset == null ? null : Asset.CustomSheetView;
        internal static PlatformKitText Text => Asset == null ? DefaultText : Asset.Text;
        static readonly PlatformKitText DefaultText = new();
        internal static int SortingOrder => Asset == null ? 32000 : Asset.SortingOrder;
        internal static bool ReducedMotion => (Asset != null && Asset.ReducedMotion) || SystemReducedMotion();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reload()
        {
            InvalidateResources();
#if UNITY_EDITOR
            PreviewTheme = PlatformTheme.System;
            PreviewStyle = PlatformStyle.System;
#endif
        }

        // Settings edits and owner replacement invalidate resources, not tester selections.
        internal static void InvalidateResources()
        {
            asset = null;
            loaded = false;
        }

        internal static PlatformTheme ResolveTheme(PlatformTheme requested = PlatformTheme.System)
        {
            if (requested is PlatformTheme.Light or PlatformTheme.Dark) return requested;
#if UNITY_EDITOR
            if (PreviewTheme is PlatformTheme.Light or PlatformTheme.Dark) return PreviewTheme;
            return UnityEditor.EditorGUIUtility.isProSkin ? PlatformTheme.Dark : PlatformTheme.Light;
#else
            if (Application.platform is RuntimePlatform.Android)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.riseon.platformkit.PlatformKitBridge");
                return bridge.CallStatic<bool>("isDarkTheme", activity) ? PlatformTheme.Dark : PlatformTheme.Light;
            }
#if UNITY_IOS
            if (Application.platform is RuntimePlatform.IPhonePlayer) return RiseOnPlatformKit_IsDarkTheme() ? PlatformTheme.Dark : PlatformTheme.Light;
#endif
            return PlatformTheme.Light;
#endif
        }

        internal static PlatformStyle ResolveStyle(PlatformStyle requested = PlatformStyle.System)
        {
            if (requested is PlatformStyle.Ios or PlatformStyle.Android) return requested;
#if UNITY_EDITOR
            if (PreviewStyle is PlatformStyle.Ios or PlatformStyle.Android) return PreviewStyle;
            return EditorStyle(UnityEditor.EditorUserBuildSettings.activeBuildTarget);
#else
            return PlayerStyle(Application.platform);
#endif
        }

#if UNITY_EDITOR
        internal static PlatformStyle EditorStyle(UnityEditor.BuildTarget target) => target switch
        {
            UnityEditor.BuildTarget.Android => PlatformStyle.Android,
            UnityEditor.BuildTarget.iOS or UnityEditor.BuildTarget.StandaloneOSX or UnityEditor.BuildTarget.StandaloneWindows
                or UnityEditor.BuildTarget.StandaloneWindows64 or UnityEditor.BuildTarget.StandaloneLinux64
                or UnityEditor.BuildTarget.WebGL or UnityEditor.BuildTarget.NoTarget => PlatformStyle.Ios,
            _ => throw new System.ArgumentOutOfRangeException(nameof(target), target, "Unsupported preview target.")
        };
#endif
        internal static PlatformStyle PlayerStyle(RuntimePlatform platform) => platform switch
        {
            RuntimePlatform.Android => PlatformStyle.Android,
            RuntimePlatform.IPhonePlayer or RuntimePlatform.OSXPlayer or RuntimePlatform.WindowsPlayer
                or RuntimePlatform.LinuxPlayer or RuntimePlatform.WebGLPlayer => PlatformStyle.Ios,
            _ => throw new System.ArgumentOutOfRangeException(nameof(platform), platform, "Unsupported player platform.")
        };

        static bool SystemReducedMotion()
        {
            if (Application.platform is RuntimePlatform.Android)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.riseon.platformkit.PlatformKitBridge");
                return bridge.CallStatic<bool>("isReducedMotion", activity);
            }
#if UNITY_IOS && !UNITY_EDITOR
            if (Application.platform is RuntimePlatform.IPhonePlayer) return RiseOnPlatformKit_IsReducedMotion();
#endif
            return false;
        }
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.I1)]
        static extern bool RiseOnPlatformKit_IsDarkTheme();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.I1)]
        static extern bool RiseOnPlatformKit_IsReducedMotion();
#endif
    }
}