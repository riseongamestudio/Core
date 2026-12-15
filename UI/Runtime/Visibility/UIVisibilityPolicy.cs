using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiseOn.Utility.UI {
    /// <summary>How a registered surface responds when the global UI is hidden.
    /// Show exempts only this registration; it cannot override a hidden ancestor.</summary>
    public enum UIVisibilityMode { Show, Hide, HideAndInteractable }

    /// <summary>Coordinates caller-owned surfaces without enabling controls their owners disabled.</summary>
    public static class UIVisibilityPolicy {
        private sealed class Target {
            internal readonly string Id;
            internal readonly CanvasGroup Group;
            internal UIVisibilityMode Mode;
            private bool applied;
            private float alpha;
            private bool interactable, raycasts, imposedInteractable, imposedRaycasts;

            internal Target(string id, CanvasGroup group, UIVisibilityMode mode) {
                Id = id; Group = group; Mode = mode;
            }

            internal void Apply() {
                if (Group == null) return;
                if (Mode == UIVisibilityMode.Show) { Restore(); return; }
                if (!applied) {
                    alpha = Group.alpha;
                    interactable = Group.interactable;
                    raycasts = Group.blocksRaycasts;
                    applied = true;
                } else CaptureOwnerChanges();
                imposedInteractable = Mode == UIVisibilityMode.HideAndInteractable && interactable;
                imposedRaycasts = Mode == UIVisibilityMode.HideAndInteractable && raycasts;
                Group.alpha = 0;
                Group.interactable = imposedInteractable;
                Group.blocksRaycasts = imposedRaycasts;
            }

            private void CaptureOwnerChanges() {
                if (Group.alpha != 0) alpha = Group.alpha;
                if (Group.interactable != imposedInteractable) interactable = Group.interactable;
                if (Group.blocksRaycasts != imposedRaycasts) raycasts = Group.blocksRaycasts;
            }

            internal void Restore() {
                if (!applied) return;
                if (Group != null) {
                    CaptureOwnerChanges();
                    Group.alpha = alpha;
                    Group.interactable = interactable;
                    Group.blocksRaycasts = raycasts;
                }
                applied = false;
            }
        }

        private sealed class Registration : IDisposable {
            private Target target;
            internal Registration(Target target) { this.target = target; }
            public void Dispose() {
                if (target == null) return;
                target.Restore();
                if (targets.TryGetValue(target.Id, out var current) && ReferenceEquals(current, target)) targets.Remove(target.Id);
                target = null;
            }
        }

        private static readonly Dictionary<string, Target> targets = new(StringComparer.Ordinal);
        private static bool hidden, changing;
        private static bool? pending;
        public static bool IsHidden => hidden;
        public static event Action<bool> HiddenChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() {
            foreach (var target in targets.Values) target.Restore();
            targets.Clear(); hidden = changing = false; pending = null; HiddenChanged = null;
        }

        private static void ValidateMode(UIVisibilityMode mode) {
            if (mode < UIVisibilityMode.Show || mode > UIVisibilityMode.HideAndInteractable) throw new ArgumentOutOfRangeException(nameof(mode));
        }

        /// <summary>Registers a policy-owned CanvasGroup. Animate child groups, not this mask.</summary>
        /// <remarks>The group is reserved for the policy until disposal. Concurrent writes to this
        /// same group cannot be preserved reliably (including writes matching the imposed state).
        /// Use RegisterWithMask for a separate owner-controlled group. Show does not escape parent
        /// alpha or interaction gates, including other registered surfaces.</remarks>
        public static IDisposable Register(string id, CanvasGroup group, UIVisibilityMode mode = UIVisibilityMode.HideAndInteractable) {
            ValidateMode(mode);
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A UI surface needs a stable id.", nameof(id));
            if (group == null) throw new ArgumentNullException(nameof(group));
            if (targets.ContainsKey(id)) throw new InvalidOperationException("UI surface already registered: " + id);
            foreach (var target in targets.Values)
                if (ReferenceEquals(target.Group, group)) throw new InvalidOperationException("CanvasGroup already owned by UI surface: " + target.Id);
            var entry = new Target(id, group, mode);
            targets.Add(id, entry);
            if (hidden) entry.Apply();
            return new Registration(entry);
        }

        /// <summary>Registers an existing dedicated ancestor mask without modifying owner state or hierarchy.</summary>
        /// <remarks>The owner and mask must be distinct objects. The mask is exclusively policy-owned;
        /// animations and disabled flags belong to owner or its descendants. Keep this ancestry stable
        /// until disposal. No parent override is provided: Show removes only this mask's policy gate.
        /// Validation occurs once, without a per-frame hierarchy scan.</remarks>
        public static IDisposable RegisterWithMask(string id, CanvasGroup owner, CanvasGroup mask,
            UIVisibilityMode mode = UIVisibilityMode.HideAndInteractable) {
            ValidateMode(mode);
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (mask == null) throw new ArgumentNullException(nameof(mask));
            if (owner.transform == mask.transform || !owner.transform.IsChildOf(mask.transform))
                throw new ArgumentException("The visibility mask must be on a distinct ancestor of the owner.", nameof(mask));
            // An ignoreParentGroups boundary can bypass interaction gates on the supplied mask.
            // Inspect only the registered path; no unrelated descendants are visited.
            for (var current = owner.transform; current != mask.transform; current = current.parent) {
                foreach (var group in current.GetComponents<CanvasGroup>())
                    if (group.ignoreParentGroups)
                        throw new ArgumentException("The owner-to-mask path must not ignore parent CanvasGroups.", nameof(owner));
            }
            return Register(id, mask, mode);
        }

        public static void SetMode(string id, UIVisibilityMode mode) {
            ValidateMode(mode);
            if (!targets.TryGetValue(id, out var target)) throw new KeyNotFoundException(id);
            target.Mode = mode;
            if (hidden) target.Apply();
        }

        public static bool TrySetMode(string id, UIVisibilityMode mode) {
            ValidateMode(mode);
            if (!targets.ContainsKey(id)) return false;
            SetMode(id, mode);
            return true;
        }

        public static void SetHidden(bool value) {
            if (changing) { pending = value; return; }
            if (hidden == value) return;
            changing = true;
            List<Exception> errors = null;
            try {
                var desired = value;
                for (var transition = 0; ; ++transition) {
                    pending = null;
                    hidden = desired;
                    foreach (var target in new List<Target>(targets.Values)) {
                        if (hidden) target.Apply(); else target.Restore();
                    }
                    var listeners = HiddenChanged;
                    if (listeners != null) foreach (Action<bool> callback in listeners.GetInvocationList()) {
                        try { callback(hidden); }
                        catch (Exception error) { (errors ??= new List<Exception>()).Add(error); }
                    }
                    if (pending is not bool next || next == hidden) break;
                    if (transition == 31) {
                        (errors ??= new List<Exception>()).Add(new InvalidOperationException("UI visibility listeners did not converge."));
                        break;
                    }
                    desired = next;
                }
            } finally { changing = false; pending = null; }
            if (errors != null) throw new AggregateException("UI visibility listeners failed.", errors);
        }
    }
}