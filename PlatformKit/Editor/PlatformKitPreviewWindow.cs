using RiseOn.Utility.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.PlatformKit.Editor
{
    internal sealed class PlatformKitPreviewWindow : EditorWindow
    {
        PlatformTheme theme = PlatformTheme.Light;
        PlatformStyle style = PlatformStyle.Ios;
        VisualElement preview;

        [MenuItem("Window/RiseOn/PlatformKit Preview")]
        internal static void Open() => GetWindow<PlatformKitPreviewWindow>("PlatformKit Preview");

        void CreateGUI()
        {
            rootVisualElement.Add(new IMGUIContainer(() =>
            {
                ChoiceFieldUtility.Enum(new GUIContent("Theme"), theme, picked => { theme = picked; Rebuild(); });
                ChoiceFieldUtility.Enum(new GUIContent("Style"), style, picked => { style = picked; Rebuild(); });
            }));
            preview = new ScrollView { name = "preview" };
            rootVisualElement.Add(preview);
            Rebuild();
        }

        void Rebuild()
        {
            if (preview == null) return;
            preview.Clear();
            var alertHost = new VisualElement();
            alertHost.style.height = 420;
            alertHost.style.flexShrink = 0;
            alertHost.Add(PlatformAlert.BuildEditorView(new PlatformAlertRequest("Title", "Message", new[] { new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("OK") }), null, theme, style));
            preview.Add(alertHost);
            preview.Add(PlatformBanner.Build(new PlatformBannerData("Banner title", "Subtitle"), theme, style));
            preview.Add(new PlatformSheet("Home").BuildView(new Label("Sheet content"), null, theme, style));
            var list = new PlatformListSheet();
            list.SetRows(new[] { "Alice", "Bob" }, 0);
            preview.Add(list.BuildView(theme, style));
        }
    }
}