using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using RiseOn.Utility.Editor.SearchWindow;

internal sealed class PublicPopupLifecycleProbe : EditorWindow {
    private static PublicPopupLifecycleProbe host;
    private static ChoiceSearchWindow picker;
    private static bool opened, executing, selected, allowOpen;
    private static int callbacks, stage;
    private static double deadline, selectedAt;
    private static readonly List<string> events = new();
    internal static bool Finished;
    internal static string Result;
    private static bool control, settled, waitingForRow;
    public static void Run(bool afterSettling) {
        opened = executing = selected = allowOpen = Finished = settled = waitingForRow = false;
        callbacks = stage = 0;
        events.Clear();
        control = afterSettling;
        host = CreateInstance<PublicPopupLifecycleProbe>();
        host.position = new Rect(-10000,-10000,340,200);
        host.ShowUtility();
        deadline = EditorApplication.timeSinceStartup + 20;
        EditorApplication.update += Tick;
    }
    private void OnGUI() {
        if (!allowOpen || opened || Event.current.type != EventType.Repaint) return;
        opened = true;
        picker = ChoiceSearchWindow.Open(new Rect(10,10,300,20), "Target As",
            new[] { new SearchChoice<int>("AssetTarget",1),new SearchChoice<int>("Behaviour",2),new SearchChoice<int>("IAssetTarget",3),new SearchChoice<int>("MonoBehaviour",4) },
            (int _) => { callbacks++; events.Add($"CALLBACK t={EditorApplication.timeSinceStartup} frame={picker.position}"); });
        events.Add($"OPEN t={EditorApplication.timeSinceStartup} frame={picker.position}");
    }
    private static void Tick() {
        if (executing) return;
        executing = true;
        try {
            if (EditorApplication.timeSinceStartup > deadline) { Finish("PROBE_LIVENESS"); return; }
            if (stage == 0) {
                allowOpen=true;
                events.Add($"CONTROLLED_OPEN_BEGIN t={EditorApplication.timeSinceStartup} wasAlreadyOpen={opened}");
                host.SendEvent(new Event { type=EventType.Layout });
                host.SendEvent(new Event { type=EventType.Repaint });
                if(!picker){Finish("NO_PICKER");return;}
                stage=10;
                return;
            }
            if(stage==10) {
                var list=Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(view=>view.rootVisualElement.Q(className:"search-window__content") is not null);
                if(!list || picker.position.height<=1 || list.position.height<=1){host.Repaint();picker.Repaint();return;}
                events.Add($"BEFORE_FINAL_OPEN_TICK t={EditorApplication.timeSinceStartup} list={list.position} header={picker.position}");
                // Run before movement: let its final frame advance, then select before settling.
                System.Threading.Thread.Sleep(180);
                stage=11;
                return;
            }
            if(stage==11) {
                if(control && !settled){settled=true;return;}
                foreach(var view in Resources.FindObjectsOfTypeAll<EditorWindow>()) {
                    if(view.rootVisualElement.Q(className:"search-window__content") is null)continue;
                    foreach(var label in view.rootVisualElement.Query<Label>().ToList()) {
                        if(label.parent is not { } row || row.userData is not int index || index!=0 || label.text!="AssetTarget")continue;
                        var point=label.worldBound.center;
                        if(!new Rect(Vector2.zero,view.position.size).Contains(point))continue;
                        var hit=row.panel?.Pick(point);
                        if(hit is null || hit!=row&&!row.Contains(hit))continue;
                        events.Add($"BEFORE_SELECTION t={EditorApplication.timeSinceStartup} nativeList={view.position} header={picker.position} hit={hit} point={point}");
                        using(var press=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,button=0,clickCount=1,mousePosition=point})){press.target=hit;row.SendEvent(press);events.Add($"DOWN target={press.target} callbacks={callbacks}");}
                        if(row.panel is not null)using(var up=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,button=0,clickCount=1,mousePosition=point})){up.target=hit;row.SendEvent(up);events.Add($"UP target={up.target} callbacks={callbacks}");}
                        selected=true;selectedAt=EditorApplication.timeSinceStartup;stage=12;
                        events.Add($"RETURN_BEFORE_OLD_SETTLE t={selectedAt} pickerAlive={(bool)picker} callbacks={callbacks}");
                        return;
                    }
                }
                if (control) {
                    if (!waitingForRow) events.Add("CONTROL_WAITING_FOR_HITTABLE_ROW");
                    waitingForRow = true;
                    picker.Repaint();
                    foreach (var view in Resources.FindObjectsOfTypeAll<EditorWindow>())
                        if (view.rootVisualElement.Q(className:"search-window__content") != null) view.Repaint();
                    return;
                }
                Finish("NO_HITTABLE_ROW_AT_SETTLING_TICK");
                return;
            }
            // Allow closing time and two full ticks before deciding liveness.
            if(stage==99){stage=100;return;}
            if(stage!=100){if(EditorApplication.timeSinceStartup-selectedAt<.25)return;stage=99;return;}
            events.Add($"AFTER_DELAY t={EditorApplication.timeSinceStartup} pickerAlive={(bool)picker} frame={(picker ? picker.position.ToString() : "closed")} callbacks={callbacks}");
            Finish(callbacks==1 && picker ? "STUCK_AFTER_SELECTION" : callbacks==1 ? "CLOSED_AFTER_SELECTION" : "NO_CALLBACK");
        } catch(Exception error){events.Add(error.ToString());Finish("ERROR");}
        finally { executing=false; }
    }
    internal static void Finish(string result) {
        EditorApplication.update-=Tick;
        var receipt=new Receipt { Result=result, Callbacks=callbacks, PickerAlive=picker, Events=events.ToArray(), Utc=DateTime.UtcNow.ToString("O") };
        Result=result;
        Finished=true;
        Debug.Log("POPUP_RACE_RESULT "+JsonUtility.ToJson(receipt));
        if(picker)picker.Close();
        if(host)host.Close();

    }
    [Serializable] private sealed class Receipt { public string Result,Utc;public int Callbacks;public bool PickerAlive;public string[] Events; }
}


namespace RiseOn.Utility.Tests {
    internal sealed class PublicPopupLifecycleTests {
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator SelectionBeforeSettlingTickCloses() => Check(false);

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator SelectionAfterSettlingTickCloses() => Check(true);

        private static System.Collections.IEnumerator Check(bool afterSettling) {
            PublicPopupLifecycleProbe.Run(afterSettling);
            try {
                while (!PublicPopupLifecycleProbe.Finished) yield return null;
                NUnit.Framework.Assert.That(PublicPopupLifecycleProbe.Result, NUnit.Framework.Is.EqualTo("CLOSED_AFTER_SELECTION"));
            } finally {
                if (!PublicPopupLifecycleProbe.Finished) PublicPopupLifecycleProbe.Finish("TEST_ABORTED");
            }
        }
    }
}