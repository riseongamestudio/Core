using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using RiseOn.Utility.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    internal sealed class DeferredOwnershipTests {
        [Test]
        public void ReplacedPackageCompletionCannotEndNewJob() {
            const BindingFlags Members = BindingFlags.Static | BindingFlags.NonPublic;
            var token = typeof(PackageJobs).GetField("currentJob", Members);
            var wait = typeof(PackageJobs).GetMethods(Members).Single(method => method.Name.Contains("g__Wait"));
            var done = 0;
            EditorApplication.CallbackFunction callback = () => { };
            try {
                PackageJobs.Begin("First");
                var first = token.GetValue(null);
                PackageJobs.End();
                PackageJobs.Begin("Second");
                EditorApplication.update += callback;
                // A stale request must be ignored even before its result is read.
                wait.Invoke(null, new object[] { null, null, null, "First", (Action<bool>)(_ => done++), callback, first });
                Assert.That(PackageJobs.Running, Is.EqualTo("Second"));
                Assert.That(done, Is.Zero);
                Assert.That(EditorApplication.update.GetInvocationList().Contains(callback), Is.False);
            } finally {
                EditorApplication.update -= callback;
                PackageJobs.End();
            }
        }

        [Test]
        public void ReplacedFocusRequestDoesNotClickOldField() {
            var host = ScriptableObject.CreateInstance<LifecycleHost>();
            var asset = ScriptableObject.CreateInstance<FocusRequestAsset>();
            var presses = 0;
            try {
                host.position = new Rect(-10000, -10000, 320, 200);
                host.ShowUtility();
                host.Focus();
                SettingsFocus.Request(asset, "old");
                var before = EditorApplication.delayCall?.GetInvocationList() ?? Array.Empty<Delegate>();
                host.Draw = () => {
                    if (Event.current.type != EventType.Repaint) return;
                    SettingsFocus.Drawn(asset, "old", new Rect(10, 10, 100, 20));
                    SettingsFocus.Drawn(asset, "old", new Rect(10, 10, 100, 20));
                };
                SearchWindow.repaintNow(host);
                var queued = (EditorApplication.delayCall?.GetInvocationList() ?? Array.Empty<Delegate>()).Except(before).ToArray();
                Assert.That(queued, Is.Not.Empty);
                SettingsFocus.Request(asset, "new");
                host.Draw = () => { if (Event.current.type == EventType.MouseDown) presses++; };
                foreach (var call in queued) ((EditorApplication.CallbackFunction)call)();
                Assert.That(presses, Is.Zero);
                Assert.That(SettingsFocus.Asset, Is.SameAs(asset));
            } finally {
                SettingsFocus.Request(null, null);
                host.Close();
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }

    internal sealed class FocusRequestAsset : ScriptableObject { }
}