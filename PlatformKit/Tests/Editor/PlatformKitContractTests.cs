using System;
using System.Collections;
using System.IO;
using RiseOn.Core.PlatformKit.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RiseOn.Core.PlatformKit.Tests
{
    internal sealed class PlatformKitContractTests
    {
        [TestCase(RuntimePlatform.Android, PlatformStyle.Android)]
        [TestCase(RuntimePlatform.IPhonePlayer, PlatformStyle.Ios)]
        [TestCase(RuntimePlatform.OSXPlayer, PlatformStyle.Ios)]
        [TestCase(RuntimePlatform.WindowsPlayer, PlatformStyle.Ios)]
        [TestCase(RuntimePlatform.LinuxPlayer, PlatformStyle.Ios)]
        [TestCase(RuntimePlatform.WebGLPlayer, PlatformStyle.Ios)]
        public void StyleSelectionUsesExplicitSupportedPlatforms(RuntimePlatform platform, PlatformStyle expected)
        {
            Assert.AreEqual(expected, PlatformKitSettings.PlayerStyle(platform));
            Assert.AreEqual(PlatformStyle.Android, PlatformKitSettings.EditorStyle(BuildTarget.Android));
            foreach (var target in new[] { BuildTarget.iOS, BuildTarget.StandaloneOSX, BuildTarget.StandaloneWindows,
                BuildTarget.StandaloneWindows64, BuildTarget.StandaloneLinux64, BuildTarget.WebGL, BuildTarget.NoTarget })
                Assert.AreEqual(PlatformStyle.Ios, PlatformKitSettings.EditorStyle(target));
            PlatformKitSettings.PreviewStyle = PlatformStyle.Android;
            Assert.AreEqual(PlatformStyle.Android, PlatformKitSettings.ResolveStyle());
            PlatformKitSettings.PreviewStyle = PlatformStyle.Ios;
            Assert.AreEqual(PlatformStyle.Ios, PlatformKitSettings.ResolveStyle());
            Assert.AreEqual(expected, PlatformKitSettings.ResolveStyle(expected));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlatformKitSettings.PlayerStyle((RuntimePlatform)(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlatformKitSettings.EditorStyle((BuildTarget)(-999)));
        }

        [Test]
        public void AlertRejectsADefaultActionAndAnUndefinedStyle()
        {
            Assert.Throws<ArgumentException>(() => new PlatformAlertRequest("t", "m", new PlatformAlertAction[1]));
            Assert.Throws<ArgumentException>(() => new PlatformAlertAction("OK", (PlatformAlertActionStyle)9));
        }

        const string SettingsPath = PlatformKitSettingsProvider.AssetPath;
        const string UnrelatedSettingsPath = "Assets/PlatformKitSettings.asset";
        const string FixtureFolder = "Assets/PlatformKitTestFixture";
        const string OwnerPath = FixtureFolder + "/owned-by-platformkit-tests.txt";
        static int callbackCount;
        static int selectedIndex;
        static int motionCount;

        [SetUp]
        public void SetUp()
        {
            PlatformKitSettings.Reload();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            if (File.Exists(OwnerPath))
            {
                AssetDatabase.DeleteAsset(SettingsPath);
                AssetDatabase.DeleteAsset(UnrelatedSettingsPath);
                AssetDatabase.DeleteAsset(FixtureFolder);
            }
            PlatformKitSettings.Reload();
        }

        [Test]
        public void AlertSnapshotsActionsAndRejectsUnsupportedRequests()
        {
            var actions = new[] { new PlatformAlertAction("OK") };
            var request = new PlatformAlertRequest("t", "m", actions);
            actions[0] = new PlatformAlertAction("Changed");
            Assert.AreEqual("OK", request.Actions[0].Label);
            var nativeActions = new PlatformAlertRequest("t", "m", new[] { new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("Delete", PlatformAlertActionStyle.Destructive), new PlatformAlertAction("Continue") });
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, PlatformAlert.ActionOrder(nativeActions, PlatformStyle.Ios));
            CollectionAssert.AreEqual(new[] { 1, 0, 2 }, PlatformAlert.ActionOrder(nativeActions, PlatformStyle.Android));
            var list = new PlatformAlertRequest("t", "m", new[] { new PlatformAlertAction("Later", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("2", enabled: false), new PlatformAlertAction("3"), new PlatformAlertAction("4") });
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, PlatformAlert.ActionOrder(list, PlatformStyle.Android));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, PlatformAlert.ActionOrder(list, PlatformStyle.Ios));
            Assert.Throws<ArgumentException>(() => new PlatformAlertRequest("t", "m", new[] { new PlatformAlertAction("1", enabled: false) }));
            Assert.Throws<ArgumentException>(() => new PlatformAlertRequest("t", "m", new[] { new PlatformAlertAction("1", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("2", PlatformAlertActionStyle.Cancel) }));
        }

        [TestCase("")]
        [TestCase("root")]
        public void SheetEntriesOwnContentAndTerminalLifetime(string initialPage)
        {
            var sheet = new PlatformSheet(initialPage);
            var initial = new Label("initial-content");
            var root = sheet.BuildView(initial);
            var host = root.Q<VisualElement>("content");
            var first = new Label("first-detail");
            sheet.Push("detail", first);
            sheet.Push("detail", new Label("second-detail"));
            Assert.IsTrue(sheet.Back());
            Assert.AreSame(first, host[0]);
            Assert.AreEqual("detail", sheet.CurrentPage);
            Assert.IsTrue(sheet.Back());
            Assert.AreSame(initial, host[0]);
            Assert.AreEqual(initialPage, sheet.CurrentPage);
            Assert.AreEqual(PlatformSheetResult.None, sheet.Result);
            Assert.Throws<ArgumentException>(() => sheet.Close(PlatformSheetResult.None));
            var count = 0;
            sheet.Completed += _ => count++;
            Assert.IsFalse(sheet.Back());
            sheet.Complete();
            Assert.IsFalse(sheet.Back());
            Assert.Throws<InvalidOperationException>(() => sheet.Push("reopen"));
            Assert.Throws<InvalidOperationException>(() => sheet.BuildView(new Label()));
            Assert.AreEqual(PlatformSheetResult.Back, sheet.Result);
            Assert.AreEqual(1, count);
        }

        [Test]
        public void ListStatePublishesOwnedSnapshotsAndCompleteSelection()
        {
            var list = new PlatformListSheet();
            var view = list.BuildView();
            var control = view.Q<ListView>();
            var input = new[] { "self", "other", "third" };
            list.SetRows(input, 0);
            input[0] = "changed outside";
            Assert.AreEqual("self", list.Rows[0]);
            Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IList<string>)list.Rows)[0] = "mutate");
            list.Select(1);
            Assert.AreEqual(0, list.SelfIndex);
            Assert.AreEqual(1, control.selectedIndex);
            var previous = list.Rows;
            list.SetRows(list.Rows, 0);
            CollectionAssert.AreEqual(previous, list.Rows);
            Assert.AreEqual(0, list.SelfIndex);
            Assert.AreEqual(-1, list.SelectedIndex);
            Assert.AreEqual(-1, control.selectedIndex);
            var count = 0;
            list.ScopeChanged += scope => { Assert.AreEqual(PlatformListScope.Friends, scope); count++; };
            list.SetScope(PlatformListScope.Friends);
            list.SetScope(PlatformListScope.Friends);
            Assert.AreEqual(1, count);
            Assert.Throws<InvalidOperationException>(() => list.SetRows(FailingRows()));
            CollectionAssert.AreEqual(previous, list.Rows);
            foreach (var transition in new Action[]
            {
                () => list.SetRows(new[] { "replacement", "other", "third" }, 2),
                () => list.SetRows(Array.Empty<string>()),
                list.SetLoading,
                list.SetError
            })
            {
                list.SetRows(new[] { "self", "other", "third" }, 0);
                list.Select(1);
                transition();
                Assert.AreEqual(-1, list.SelectedIndex);
                Assert.AreEqual(-1, control.selectedIndex);
                Assert.IsEmpty(control.selectedIndices);
                Assert.AreSame(list.Rows, control.itemsSource);
                Assert.AreEqual(list.State is PlatformListState.Ready ? "" : list.State.ToString(), view.Q<Label>("state").text);
            }
        }

        static System.Collections.Generic.IEnumerable<string> FailingRows()
        {
            yield return "partial";
            throw new InvalidOperationException("Data provider failed.");
        }

        [Test]
        public void BannerHasSizedIconAndMaterialCanChangeTheme()
        {
            var icon = new Texture2D(2, 2);
            try
            {
                var view = PlatformBanner.Build(new PlatformBannerData("t", "s", icon));
                Assert.AreSame(icon, view.Q<Image>("icon").image);
                Assert.AreEqual(40, view.Q<Image>("icon").style.width.value.value);
                PlatformMaterial.Apply(view, PlatformTheme.Light, PlatformStyle.Ios);
                var tint = view.Q<VisualElement>("approximate-tint");
                var oldTint = tint.style.backgroundColor.value;
                PlatformMaterial.Apply(view, PlatformTheme.Dark, PlatformStyle.Android);
                Assert.AreNotEqual(oldTint, tint.style.backgroundColor.value);
                Assert.AreEqual(28, view.style.borderTopLeftRadius.value.value);
                Assert.AreEqual(1, view.Query<PlatformKitShadow>().ToList().Count);
                Assert.AreEqual(0.42f, view.Q<PlatformKitShadow>().Color.a);
                var safe = PlatformKitView.SafeAreaInPanel(new Rect(60, 0, 960, 2280), new Vector2Int(1080, 2400), new Rect(0, 0, 360, 800));
                Assert.AreEqual(20, safe.x, 0.001f);
                Assert.AreEqual(40, safe.y, 0.001f);
                Assert.AreEqual(320, safe.width, 0.001f);
                Assert.AreEqual(760, safe.height, 0.001f);
                var changed = PlatformKitView.SafeAreaInPanel(new Rect(0, 0, 2400, 1020), new Vector2Int(2400, 1080), new Rect(0, 0, 800, 360));
                Assert.AreEqual(20, changed.y, 0.001f);
            }
            finally { Object.DestroyImmediate(icon); }
        }

        [Test]
        public void SettingsLoadThroughResourcesAndDriveMotion()
        {
            Assume.That(PlatformKitSettingsProvider.LoadAsset() == null, "Runs only in a project without PlatformKit settings.");
            var asset = CreateSettings();
            var unrelated = ScriptableObject.CreateInstance<PlatformKitSettingsAsset>();
            unrelated.Configure(null, 32001, false);
            AssetDatabase.CreateAsset(unrelated, UnrelatedSettingsPath);
            Assert.AreSame(asset, PlatformKitSettingsProvider.LoadAsset());
            Assert.AreSame(asset, PlatformKitSettingsProvider.CreateAsset());
            Assert.AreSame(unrelated, AssetDatabase.LoadAssetAtPath<PlatformKitSettingsAsset>(UnrelatedSettingsPath));
            Assert.AreEqual(32001, unrelated.SortingOrder);
            Assert.AreEqual(SettingsPath, AssetDatabase.GetAssetPath(asset));
            asset.Configure(asset.CustomSheetView, 32123, true);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            PlatformKitSettings.Reload();
            Assert.AreEqual(32123, PlatformKitSettings.SortingOrder);
            Assert.AreEqual(EditorGUIUtility.isProSkin ? PlatformTheme.Dark : PlatformTheme.Light, PlatformKitSettings.ResolveTheme());
            var count = 0;
            var element = new VisualElement();
            new PlatformKitMotion().Apply(element, () => count++);
            Assert.AreEqual(1, count);
            Assert.AreEqual(1, element.style.opacity.value);
        }

        [Test]
        public void MotionReplacementCancelsPreviousCompletion()
        {
            var host = new VisualElement();
            var count = 0;
            var motion = new PlatformKitMotion();
            motion.Apply(host, () => count++);
            motion.Apply(host, () => count++);
            motion.Cancel();
            Assert.AreEqual(0, count);
        }

        [UnityTest]
        public IEnumerator PublicShowRendersAndCompletesThroughAction()
        {
            var settings = CreateSettings();
            settings.Configure(settings.CustomSheetView, 32123, true);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            yield return new EnterPlayMode();
            callbackCount = 0;
            selectedIndex = -1;
            PlatformAlert.Show(new PlatformAlertRequest("Continue download?", "Additional data is required to continue.", new[] { new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("Continue") }), OnSelected);
            var document = GameObject.Find("RiseOnPlatformKitEditorHost").GetComponent<UIDocument>();
            Assert.IsNotNull(document.rootVisualElement.Q<Label>("customization-marker"));
            Assert.IsNotNull(document.panelSettings.themeStyleSheet);
            Assert.AreEqual(32123, document.panelSettings.sortingOrder);
            var texture = new RenderTexture(1206, 2622, 24);
            texture.Create();
            document.panelSettings.targetTexture = texture;
            document.panelSettings.clearColor = true;
            document.panelSettings.colorClearValue = new Color(1, 136f / 255, 0);
            yield return null;
            yield return null;
            yield return null;
            var view = document.rootVisualElement.Q<VisualElement>("platform-alert");
            var title = view.Q<Label>("title");
            var action = view.Q<Button>("action-1");
            Assert.Greater(title.layout.height, 10);
            Assert.Greater(action.layout.height, 30);
            Assert.Greater(view.Q<VisualElement>("surface").layout.width, 250);
            motionCount = 0;
            var motionElement = new VisualElement();
            document.rootVisualElement.Add(motionElement);
            var handle = PlatformMotion.Start(motionElement, motionElement, null, false, OnMotionCompleted);
            yield return null;
            handle.Cancel();
            var canceledOpacity = motionElement.style.opacity.value;
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual(0, motionCount);
            Assert.AreEqual(canceledOpacity, motionElement.style.opacity.value);
            motionElement.RemoveFromHierarchy();
            var attachedList = new PlatformListSheet();
            attachedList.SetRows(new[] { "self", "other", "third" }, 0);
            var listSurface = attachedList.BuildView();
            document.rootVisualElement.Add(listSurface);
            yield return null;
            var control = listSurface.Q<ListView>();
            control.SetSelection(1);
            Assert.AreEqual(1, attachedList.SelectedIndex);
            control.ClearSelection();
            Assert.AreEqual(-1, attachedList.SelectedIndex);
            Assert.AreEqual(0, attachedList.SelfIndex);
            control.SetSelection(1);
            attachedList.SetRows(new[] { "new-self", "new-other", "new-third" }, 0);
            yield return null;
            Assert.AreEqual(-1, control.selectedIndex);
            Assert.AreEqual(-1, attachedList.SelectedIndex);
            Assert.IsEmpty(control.selectedIndices);
            listSurface.RemoveFromHierarchy();
            var evidence = Environment.GetEnvironmentVariable("PLATFORMKIT_EVIDENCE");
            if (!string.IsNullOrEmpty(evidence)) Capture(document, texture, evidence + "/public-show.png");
            using (var click = NavigationSubmitEvent.GetPooled())
            {
                click.target = action;
                action.SendEvent(click);
            }
            Assert.AreEqual(1, callbackCount);
            Assert.AreEqual(1, selectedIndex);
            Assert.IsNull(document.rootVisualElement.Q<VisualElement>("platform-alert"));
            Assert.AreEqual(0, PlatformAlert.PendingCount);
            if (!string.IsNullOrEmpty(evidence))
            {
                Resources.Load<PlatformKitSettingsAsset>(PlatformKitSettings.ResourcePath).Configure(null, 32123, true);
                foreach (var style in new[] { PlatformStyle.Ios, PlatformStyle.Android })
                foreach (var theme in new[] { PlatformTheme.Light, PlatformTheme.Dark })
                {
                    PlatformKitSettings.PreviewStyle = style;
                    PlatformKitSettings.PreviewTheme = theme;
                    var variantTexture = new RenderTexture(style is PlatformStyle.Android ? 1080 : 1206, style is PlatformStyle.Android ? 1920 : 2622, 24);
                    variantTexture.Create();
                    document.panelSettings.targetTexture = variantTexture;
                    document.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
                    document.panelSettings.scale = style is PlatformStyle.Android ? 2.625f : 3f;
                    PlatformAlert.Show(new PlatformAlertRequest("Continue download?", "Additional data is required to continue.", new[] { new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("Continue") }));
                    yield return null;
                    yield return null;
                    yield return null;
                    var prefix = evidence + "/" + style + "-" + theme;
                    Capture(document, variantTexture, prefix + "-alert.png");
                    var alert = document.rootVisualElement.Q<VisualElement>("platform-alert");
                    var surface = alert.Q<VisualElement>("surface");
                    File.AppendAllText(evidence + "/surface-metrics.log", style + " " + theme + " surface=" + surface.layout + " title=" + alert.Q<Label>("title").layout + " action=" + alert.Q<Button>("action-0").layout + " radius=" + surface.resolvedStyle.borderTopLeftRadius + "\n");
                    document.rootVisualElement.Clear();
                    var sheet = new PlatformSheet("Home");
                    var sheetView = sheet.BuildView(new Label("Sheet content"));
                    sheetView.style.position = Position.Absolute;
                    sheetView.style.top = 100;
                    sheetView.style.left = 16;
                    sheetView.style.right = 16;
                    sheetView.style.height = 240;
                    document.rootVisualElement.Add(sheetView);
                    var list = new PlatformListSheet();
                    list.SetRows(new[] { "Alice - self", "Bob", "Charlie", "Diana" }, 0);
                    list.Select(1);
                    var listView = list.BuildView();
                    listView.style.position = Position.Absolute;
                    listView.style.top = 380;
                    listView.style.left = 16;
                    listView.style.right = 16;
                    listView.style.height = 300;
                    document.rootVisualElement.Add(listView);
                    var scopeCount = 0;
                    list.ScopeChanged += _ => scopeCount++;
                    using (var changeScope = NavigationSubmitEvent.GetPooled())
                    {
                        changeScope.target = listView.Q<Button>("scope-friends");
                        listView.Q<Button>("scope-friends").SendEvent(changeScope);
                    }
                    Assert.AreEqual(PlatformListScope.Friends, list.Scope);
                    Assert.AreEqual(1, scopeCount);
                    Assert.AreEqual(0, list.SelfIndex);
                    Assert.AreEqual(1, list.SelectedIndex);
                    document.rootVisualElement.Add(PlatformBanner.Build(new PlatformBannerData("Achievement unlocked", "Banner subtitle")));
                    yield return null;
                    yield return null;
                    yield return null;
                    Capture(document, variantTexture, prefix + "-components.png");
                    document.rootVisualElement.Clear();
                    document.panelSettings.targetTexture = null;
                    variantTexture.Release();
                    Object.Destroy(variantTexture);
                }
            }
            document.panelSettings.targetTexture = null;
            texture.Release();
            Object.Destroy(texture);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator DarkButtonStylesStayWithinTheirComponents()
        {
            var settings = CreateSettings();
            settings.Configure(null, 32123, true);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            yield return new EnterPlayMode();
            PlatformKitSettings.PreviewStyle = PlatformStyle.Android;
            PlatformKitSettings.PreviewTheme = PlatformTheme.Dark;
            PlatformAlert.Show(new PlatformAlertRequest("Continue download?", "Additional data is required to continue.", new[] { new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("Continue") }));
            var document = GameObject.Find("RiseOnPlatformKitEditorHost").GetComponent<UIDocument>();
            var texture = new RenderTexture(1080, 1920, 24);
            texture.Create();
            try
            {
                document.panelSettings.targetTexture = texture;
                document.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
                document.panelSettings.scale = 2.625f;
                document.panelSettings.clearColor = true;
                document.panelSettings.colorClearValue = new Color(1, 136f / 255, 0);
                yield return null;
                yield return null;
                yield return null;
                var alert = document.rootVisualElement.Q<VisualElement>("platform-alert");
                foreach (var button in alert.Query<Button>().ToList())
                {
                    Assert.AreEqual(0, button.resolvedStyle.backgroundColor.a, button.name);
                    Assert.AreEqual(new Color(182f / 255, 196f / 255, 1), button.resolvedStyle.color, button.name);
                }
                var evidence = Environment.GetEnvironmentVariable("PLATFORMKIT_DARK_EVIDENCE");
                if (!string.IsNullOrEmpty(evidence)) Capture(document, texture, evidence + "/Android-Dark-alert.png");
                var action = alert.Q<Button>("action-0");
                using (var click = NavigationSubmitEvent.GetPooled())
                {
                    click.target = action;
                    action.SendEvent(click);
                }
                var sheet = new PlatformSheet("Home").BuildView(new Label("Sheet content"));
                var list = new PlatformListSheet();
                list.SetRows(new[] { "Alice", "Bob" });
                list.SetScope(PlatformListScope.Friends);
                var listView = list.BuildView();
                document.rootVisualElement.Add(sheet);
                document.rootVisualElement.Add(listView);
                yield return null;
                yield return null;
                foreach (var button in sheet.Q<VisualElement>("toolbar").Query<Button>().ToList())
                    Assert.AreEqual(0.16f, button.resolvedStyle.backgroundColor.a, 0.001f);
                Assert.AreEqual(0.16f, listView.Q<Button>("scope-all").resolvedStyle.backgroundColor.a, 0.001f);
                Assert.AreEqual(new Color(75f / 255, 93f / 255, 139f / 255), listView.Q<Button>("scope-friends").resolvedStyle.backgroundColor);
                document.rootVisualElement.Clear();
            }
            finally
            {
                document.panelSettings.targetTexture = null;
                texture.Release();
                Object.Destroy(texture);
            }
            yield return new ExitPlayMode();
        }

        PlatformKitSettingsAsset CreateSettings()
        {
            if (File.Exists(SettingsPath) || Directory.Exists(FixtureFolder)) Assert.Ignore("This integration test requires a disposable project without PlatformKit settings.");
            if (File.Exists(UnrelatedSettingsPath)) Assert.Ignore("The disposable settings fixture requires an unused asset path.");
            Assert.IsNull(PlatformKitSettingsProvider.LoadAsset());
            Assert.IsFalse(File.Exists(SettingsPath));
            AssetDatabase.CreateFolder("Assets", "PlatformKitTestFixture");
            File.WriteAllText(OwnerPath, "PlatformKit test fixture", new System.Text.UTF8Encoding(false));
            var asset = PlatformKitSettingsProvider.CreateAsset();
            var templatePath = FixtureFolder + "/Template.uxml";
            File.WriteAllText(templatePath, "<ui:UXML xmlns:ui=\"UnityEngine.UIElements\"><ui:Label name=\"customization-marker\" text=\"Custom template\"/><ui:VisualElement name=\"platformkit-content\"/></ui:UXML>", new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(templatePath, ImportAssetOptions.ForceSynchronousImport);
            var host = new GameObject("Customization");
            var document = host.AddComponent<UIDocument>();
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(templatePath);
            var prefab = UnityEditor.PrefabUtility.SaveAsPrefabAsset(host, FixtureFolder + "/Customization.prefab");
            Object.DestroyImmediate(host);
            asset.Configure(prefab, 32000, false);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        static void OnSelected(PlatformAlertResult result)
        {
            callbackCount++;
            selectedIndex = result.ActionIndex;
        }

        static void OnMotionCompleted() { motionCount++; }

        static void Capture(UIDocument document, RenderTexture texture, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
        }
    }
}