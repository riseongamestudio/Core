# PlatformKit

`com.riseon.core.platformkit` provides alerts, content sheets, banners, scoped lists, approximate material, motion and system feedback for pack authors. Unity 6000.7 and Odin Inspector are required. Install Odin from the Asset Store before importing this package; every implementation/test assembly is gated and the package supplies its own missing-Odin diagnostic.

## Runtime use

Call these APIs on Unity's main thread. `PlatformAlert.Show` always uses `UIAlertController` on iOS and `AlertDialog` on Android. Other players and the Editor use the pack-owned UI Toolkit host, theme and font setup; no EventSystem is created. There is no consumer native/drawn switch or runtime appearance flag.

```csharp
using RiseOn.Core.PlatformKit;
using UnityEngine;

public sealed class DeleteConfirm  {
    public static void Ask() {
        PlatformAlert.Show(new PlatformAlertRequest("Delete save?", "This cannot be undone.", new[] {
            new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel),
            new PlatformAlertAction("Delete", PlatformAlertActionStyle.Destructive)
        }), result => Debug.Log(result.ActionIndex));
    }
}
```

`await PlatformAlert.ShowAsync(request, token)` returns the chosen action. Canceling the token closes the alert. While the app has no screen to show it on, it waits for one.

PlatformKit keeps no queue. An alert opens on top of any popup already on the screen, and the player answers it first. Apple and Material advise against an alert over an alert, so open a second one after the first is answered when both are yours. A native alert is always above what the game draws.

An alert needs at least one enabled action and at most one Cancel. More than three actions, or a label with a second line, go one under another. iOS buttons have one line, so there the second line follows the first after a dot. `new PlatformAlertAction(label, enabled: false)` shows an action the player cannot choose. The request snapshots its actions. The result is the original action index; `-1` means no native presenter/activity was available. Outside taps and Android Back do not dismiss it. Transport completion is internal. Native dialogs own their sound/haptic moment; do not add feedback for selecting their actions.

`PlatformSheet.BuildView` provides content navigation and Back/Close/completion. The initial content is always the root, including with the default constructor; each pushed entry owns its content even when page names repeat. Closing removes the built view and emits one terminal result; a closed sheet cannot be reopened. `PlatformBanner.Build` provides a sized image and title/subtitle, anchored to the current safe area in panel units. `PlatformListSheet` provides virtualized rows and loading/empty/error state. `SetRows(rows, selfIndex)` snapshots the data and keeps self identity separate from selection. Replacing rows, loading or errors clear selection in both the model and control; control deselection also updates the model. `ScopeChanged` requests new All/Friend data from the consumer; the pack does not infer friend membership from display strings.

Add these drawn elements to a themed UIDocument owned by your consumer. The package stylesheet is attached by the builders. `PlatformMaterial.Apply` uses current platform appearance. `PlatformMotion.Start` runs separate scale, surface-opacity and scrim tracks; starting again on the same host cancels its previous handle. `PlatformKitMotion` owns/replaces a component's current handle. Cancellation/detachment does not invoke completion, and changing theme leaves animation progress intact.

`PlatformFeedback.Play(cue, ownership)` uses the current activity view's sound/haptic APIs on Android and UIKit generators/system click on iOS. NativeOwned emits nothing. OS settings remain authoritative. Editor feedback only logs a cue; it never plays sound or haptics. Simulator traces demonstrate API dispatch, not mechanical vibration or audible output.

## Settings and customization

Open **Project Settings > RiseOn > PlatformKit**. The single asset at `Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset` is included by Unity and loaded lazily after subsystem reset, including a fresh player. Opening the page only reads this location. Click **Create settings asset** to create it; existing assets elsewhere are never moved or selected automatically. Editing uses the shared Core SettingsTree (Undo, choice controls and deferred save).

- **Custom Sheet View:** empty uses the built-in view. Otherwise a prefab with a UIDocument and VisualTreeAsset containing a named `platformkit-content` slot. The builders clone this template and insert their surface into that slot, preserving its stylesheet resources. The emulation host instantiates the prefab and owns a cloned PanelSettings. Native mobile alerts continue to use the OS dialog.
- **Player text:** the labels of the drawn sheets (Back, Close, Scope, All, Friends, Loading, Empty, Error), English by default. A game in another language assigns `PlatformSheet.BackText`, `PlatformListSheet.AllText` and the other properties before building a view.
- **Sorting order:** defaults to 32000 in the native-emulation band 30000–32767. The emulation host applies this value to its owned panel.
- **Reduced motion:** additionally reduces motion when enabled. OS Reduce Motion on iOS and disabled animator duration scale on Android also reduce it.

Mobile appearance follows the OS night/light mode; Editor appearance follows the current skin and active Android/iOS build target. The component preview's local Light/Dark and iOS/Android selectors do not change player settings or EditorPrefs. Open **Window > RiseOn > PlatformKit Preview** to inspect every surface. Other desktop players currently use the Light/iOS-family approximation.

The emulation host persists across scenes, resets at subsystem registration, and releases its cloned panel on destruction. Prefab/assets remain project-owned. Callbacks from native UI are delivered through UnitySendMessage on Unity's normal update loop. Caller-owned documents and drawn views retain their caller's lifetime.

## Presets, provenance and limits

Native measurements below were taken on iOS 26.5 (iPhone 17 Simulator, 402×874 pt, scale 3) and Android 36.1 DeviceDefault alerts (411.43 dp viewport, density 2.625), on December 11, 2026. Frames came from accessibility trees, UILabel/TextView runtime values and PNG geometry. They are dated observations, not cross-version vendor guarantees. Native runtime uses the current OS rather than forcing these numbers.

| Displayed preset | Value | Source and limitation |
|---|---|---|
| iOS alert | Width 320; radius 34; text inset 30; title/body/action 17/15/17; action height 48, inset 16, gap 8, radius 24 | Dated UIKit measurement above; two short actions share a row, three stack; height follows copy/font metrics |
| Android alert | Width 87.04% (358.10 at 411.43); radius 28; text inset 24; title/body/action 20/16/14; action height 40, horizontal button bar | Dated DeviceDefault measurement; percentages preserve observed viewport margin, OEM geometry can differ |
| Scrim | iOS Light .20 / Dark .4784; Android .60 | Dated PNG measurement against orange/white backgrounds |
| Row / toolbar | 44 row, 44 minimum toolbar action, 48 toolbar | [Apple button hit regions](https://developer.apple.com/design/human-interface-guidelines/buttons), [Android touch targets](https://support.google.com/accessibility/android/answer/7101858); shared compact list uses iOS minimum; custom templates may enlarge it |
| Banner | Icon 40, text gap 12, padding 8×16, content minimum 56 | [Material lists](https://m1.material.io/components/lists.html); adapted compact banner composition, not a measured Game Center/Play Games banner |
| Approximate surface | Light RGB .97/.97/.98; Dark .12/.12/.13; rim black .12 / white .16; tint iOS .50/.50/.60 at .03, Android .20/.30/.50 at .04 | Deliberate fixed opaque/tonal approximation following [Apple materials](https://developer.apple.com/design/human-interface-guidelines/materials) and [Material tonal surfaces](https://github.com/material-components/material-components-android/blob/master/docs/theming/Color.md); these RGBA choices are pack design deviations, not measured vendor shader colors |
| Approximate shadow | Black .18 Light / .42 Dark; 4-unit external rounded stroke, downward extent 6; radius follows surface | Deliberate bounded silhouette instead of blur; drawing stays outside the surface, never a filled square over content; geometry/alphas are unmeasured design deviations |
| Motion | 300 ms scrim, 200 ms surface fade/scale settle, scale starts 1.084375 → 1; SmoothStep scale and cubic ease-out scrim, sampled every 16 ms | Dated iOS video observed width peak 1.084375 and settle around 200 ms, scrim around 300 ms; analytical curves approximate those observations, not UIKit's private spring. Android native timing was not measurable at valid cadence: drawn Android uses this documented approximation and [Material duration/easing guidance](https://m1.material.io/motion/duration-easing.html), not a claimed native measurement |
| Drawing host | Reference width 402, reference height 874; sorting order 32000 | Dated iOS fixture geometry and the RiseOn native-emulation sorting band; consumer panels choose their own point/dp scale |

Material is explicitly **approximate material**: there is no live blur or snapshot blur. A fixed opaque surface cannot reproduce iOS 26 glass compositing, refraction, dynamic tint or system fonts. The default Unity runtime theme supplies its font; the package owns the importing theme asset. That font is used, so label metrics can differ from SF/Roboto despite the sourced point/sp sizes. Toolbar, sheet and banner geometry reuses the documented family presets rather than claiming a public native API for those surfaces. Theme updates refresh existing surface/rim/tint/shadow colors; the 1-second appearance and 100-ms safe-area sampling periods are lifecycle polling choices, not animation timing measurements.

## Installation and ownership

The package depends on `com.riseon.core` and Unity's UI Toolkit/Android JNI modules. Configure the RiseOn scoped registry used by your project and install `com.riseon.core.platformkit`. It does not migrate or modify IAP, permission, consent, bootstrap, leaderboard, achievement or friends packages. Their adapters own data loading, permissions, store transactions and navigation results; PlatformKit owns only the displayed surface and requested feedback.

## Platform notes

The native bridge is verified on Android and the iOS Simulator. It is **not yet verified on an iOS device**; the designated iPhone was unreachable during this round. Simulator feedback traces verify dispatch, not physical vibration or audible output. Physical feedback remains subject to the device and its OS settings.

Package maintainers validating Android feedback must keep native-dialog and pack-owned cues separate. Capture `dumpsys vibrator_manager`, `dumpsys audio` and app-PID logcat before opening the alert, while it is open, and after Confirm and Cancel. Check the original action indices and once-only callbacks. Calls with `NativeOwned` must produce no PlatformKit feedback dispatch in these phases; the OS can still produce its own button feedback. Then request pack-owned cues separately and correlate the bridge trace with the device service receipts and current OS settings. An accepted API call alone does not prove mechanical vibration or audible output, and emulator measurements must not be reported as physical-device results.

On a Redmi Note 11 running Android 13 / HyperOS V816.0.8.0, the December 12, 2026 probe returned Confirm index 1 and Cancel index 0 once each, with no additional PlatformKit feedback during the native-owned phases. Separate pack-owned Confirm and Reject requests recorded finished vibrator-service entries of 143 ms and 165 ms. Selection returned accepted but its vibrator entry was `ignored_unsupported`; LongPress returned false. Tap reached the sound-effect API, while sound effects were disabled and the system stream was muted. These are device-service observations under the existing OS settings, not acoustic or mechanical measurements or guarantees for other devices.

For the drawn family, 15-unit body/list text and 17-unit headings reuse the dated iOS alert typography; this is an explicit shared component preset rather than a social-UI measurement. Android action horizontal padding is 12 units from the observed 31px at density 2.625. Toolbar/button colors reuse the documented approximate surface/action colors. Borders (1 unit), list self marker (3 units), 16-unit sheet content padding, 240-unit list minimum and four visible 44-unit rows (176-unit list viewport minimum) are deliberate composition choices for an always-drawn component, not native geometry claims. Entry motion on sheets, lists and banners reuses the documented approximate alert tracks; their native SDK counterparts have no measured public timing contract. The Unity theme's label line metrics/margins are retained, so content height and text baselines can differ from the native captures.

Destructive actions use UIKit's semantic destructive style on iOS. Android has no corresponding AlertDialog role, so the adapter adds a deliberate red emphasis (#BE1414); the drawn destructive action uses RGB .80/.05/.05. These are explicit fixed-color design deviations, not sampled vendor error palettes. The 24-unit alert top padding, 16-unit bottom padding/action separation, 8-unit inter-action spacing and 24-unit action radius adapt the dated alert family; Android retains a horizontal button bar. The Android drawn heading uses Unity's bold heading weight rather than claiming the exact DeviceDefault typeface/weight. The list self tint/active scope reuses the dated Android action color #4B5D8B at .16 alpha for the highlight; its opacity is a deliberate selection cue, not a native measurement.
