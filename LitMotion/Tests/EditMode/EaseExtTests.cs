using System;
using LitMotion;
using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Core.LitMotion.Tests {
    public sealed class EaseExtTests {
        [Serializable] private sealed class Holder { public EaseExt value; }

        [Test]
        public void EveryEaseStartsAtZeroAndEndsAtOne() {
            foreach (Ease ease in Enum.GetValues(typeof(Ease))) {
                var value = new EaseExt(ease);
                Assert.That(value.Evaluate(0f), Is.EqualTo(0f).Within(0.001f), ease.ToString());
                Assert.That(value.Evaluate(1f), Is.EqualTo(1f).Within(0.001f), ease.ToString());
            }
        }

        [Test]
        public void TheCurveCountsOnlyForTheCustomEase() {
            var curve = AnimationCurve.Constant(0f, 1f, 0.25f);
            Assert.That(new EaseExt(Ease.CustomAnimationCurve, curve).Evaluate(0.5f), Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(new EaseExt(Ease.Linear, curve).Evaluate(0.5f), Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void AnUnsetFieldIsLinear() => Assert.That(default(EaseExt).Evaluate(0.3f), Is.EqualTo(0.3f).Within(0.001f));

        [Test]
        public void SavedValueKeepsItsEaseAndCurve() {
            var saved = new Holder { value = new EaseExt(Ease.CustomAnimationCurve, AnimationCurve.Constant(0f, 1f, 0.75f)) };
            var loaded = JsonUtility.FromJson<Holder>(JsonUtility.ToJson(saved));
            Assert.That(loaded.value.Evaluate(0.5f), Is.EqualTo(0.75f).Within(0.001f));
        }

        [Test]
        public void BadInputIsRefused() {
            Assert.Throws<ArgumentNullException>(() => new EaseExt(Ease.Linear, null));
            Assert.Throws<ArgumentException>(() => new EaseExt(Ease.Linear).Evaluate(float.NaN));
            Assert.Throws<ArgumentException>(() => new EaseExt(Ease.Linear).Evaluate(float.PositiveInfinity));
        }
    }
}