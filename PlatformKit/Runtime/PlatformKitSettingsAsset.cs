using UnityEngine;
using UnityEngine.UIElements;
using Sirenix.OdinInspector;

namespace RiseOn.Core.PlatformKit
{
    internal sealed class PlatformKitSettingsAsset : ScriptableObject
    {
        [SerializeField, Tooltip("A UIDocument prefab for pack-drawn surfaces. Native alerts on devices always use the OS dialog.")]
        GameObject customizationPrefab;
        [SerializeField, PropertyRange(30000, 32767)] int sortingOrder = 32000;
        [SerializeField, Tooltip("Reduce motion in addition to the OS accessibility setting.")] bool reducedMotion;

        internal GameObject CustomizationPrefab => customizationPrefab;
        internal int SortingOrder => sortingOrder;
        internal bool ReducedMotion => reducedMotion;

        internal void Configure(GameObject prefab, int order, bool reduced)
        {
            if (prefab != null && prefab.GetComponent<UIDocument>() == null)
                throw new System.ArgumentException("The customization prefab requires a UIDocument.", nameof(prefab));
            if (order < 30000 || order > 32767) throw new System.ArgumentOutOfRangeException(nameof(order));
            customizationPrefab = prefab;
            sortingOrder = order;
            reducedMotion = reduced;
        }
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
        internal static GameObject CustomizationPrefab => Asset == null ? null : Asset.CustomizationPrefab;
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