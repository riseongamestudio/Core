using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RiseOn.Utility.Tests {
    public class SingletonTests {
        public interface IFirst : ISingleton<IFirst> { }
        public interface ISecond : ISingleton<ISecond> { }
        public interface IInherited : IFirst { }
        public abstract class GenericBase<T> : Singleton<T> where T : class, ISingleton<T> { }
        public class Multiple : GenericBase<Multiple>, IInherited, ISecond {
            public int Awakenings { get; private set; }
            protected override void OnAwake() { ++Awakenings; }
        }
        public class SecondOnly : Singleton<SecondOnly>, ISecond { }
        public class Separate : Singleton<Separate> { }
        public class Derived : Multiple { }
        public class LeavesCache : Multiple {
            // Simulates a destroyed scene object whose cleanup never ran.
            protected override void OnDestroy() { }
        }

        private bool savedOptionsEnabled;
        private EnterPlayModeOptions savedOptions;

        [SetUp] public void SetUp() {
            savedOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            savedOptions = EditorSettings.enterPlayModeOptions;
            SingletonHub.Reset();
        }

        [TearDown] public void TearDown() {
            EditorSettings.enterPlayModeOptionsEnabled = savedOptionsEnabled;
            EditorSettings.enterPlayModeOptions = savedOptions;
            foreach (var ins in Object.FindObjectsByType<Singleton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (ins is Multiple or SecondOnly or Separate) Object.DestroyImmediate(ins.gameObject);
            }
            SingletonHub.Reset();
        }

        [Test] public void GeneratedKeysRegisterClassAndEveryInheritedInterface() {
            var ins = Make<Multiple>();
            Assert.That(SingletonHub.Register(ins), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            Assert.That(Multiple.Ins, Is.SameAs(ins));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(ins));
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(ins));
            Assert.That(Multiple.HasIns && ISingleton<IFirst>.HasIns && ISingleton<ISecond>.HasIns, Is.True);
        }

        [Test] public void AwakeRunsOnceAndUsesGeneratedKeys() {
            var ins = Make<Multiple>();
            ins.Awake();
            ins.Awake();
            Assert.That(ins.Awakenings, Is.EqualTo(1));
            Assert.That(Multiple.Ins, Is.SameAs(ins));
        }

        [Test] public void LookupFindsInactiveObjectAndAwakensItOnce() {
            var ins = Make<Multiple>();
            Assert.That(Multiple.HasIns, Is.False);
            Assert.That(Multiple.Ins, Is.SameAs(ins));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(ins));
            Assert.That(ins.Awakenings, Is.EqualTo(1));
        }

        [Test] public void SameInstanceIsAlreadyRegistered() {
            var ins = Make<Multiple>();
            SingletonHub.Register(ins);
            Assert.That(SingletonHub.Register(ins), Is.EqualTo(SingletonHub.RegisterResult.AlreadyRegistered));
        }

        [Test] public void DuplicateDoesNotReplaceAnyKey() {
            var first = Make<Multiple>();
            SingletonHub.Register(first);
            var duplicate = Make<Multiple>();
            Assert.That(SingletonHub.Register(duplicate), Is.EqualTo(SingletonHub.RegisterResult.Duplicate));
            SingletonHub.Unregister(duplicate);
            Assert.That(Multiple.Ins, Is.SameAs(first));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(first));
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(first));
        }

        [Test] public void InterfaceCollisionDoesNotPartiallyRegisterOtherKeys() {
            var first = Make<SecondOnly>();
            SingletonHub.Register(first);
            var duplicate = Make<Multiple>();
            Assert.That(SingletonHub.Register(duplicate), Is.EqualTo(SingletonHub.RegisterResult.Duplicate));
            Assert.That(Multiple.HasIns || ISingleton<IFirst>.HasIns, Is.False);
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(first));
        }

        [Test] public void UnregisterRemovesEveryKeyAndAllowsReplacement() {
            var first = Make<Multiple>();
            SingletonHub.Register(first);
            SingletonHub.Unregister(first);
            SingletonHub.Unregister(first);
            Assert.That(Multiple.HasIns || ISingleton<IFirst>.HasIns || ISingleton<ISecond>.HasIns, Is.False);
            var next = Make<Multiple>();
            Assert.That(SingletonHub.Register(next), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            Assert.That(Multiple.Ins, Is.SameAs(next));
        }

        [Test] public void DestroyUnregistersEveryKey() {
            var ins = Make<Multiple>();
            ins.Awake();
            Object.DestroyImmediate(ins.gameObject);
            Assert.That(Multiple.HasIns || ISingleton<IFirst>.HasIns || ISingleton<ISecond>.HasIns, Is.False);
        }

        [Test] public void ResetClearsInstancesAndKeepsGeneratedKeysAcrossBothCallbackOrders() {
            var ins = Make<Multiple>();
            SingletonHub.Register(ins);
            SingletonHub.Reset();
            Assert.That(Multiple.HasIns || ISingleton<IFirst>.HasIns || ISingleton<ISecond>.HasIns, Is.False);
            Assert.That(SingletonHub.Register(ins), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            ISingleton<IFirst>.RegisterGenerated();
            ISingleton<ISecond>.RegisterGenerated();
            SingletonHub.Reset();
            ISingleton<IFirst>.RegisterGenerated();
            Assert.That(SingletonHub.Register(ins), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(ins));
        }

        [Test] public void ResetLookupReawakensExistingObject() {
            var ins = Make<Multiple>();
            ins.Awake();
            SingletonHub.Reset();
            Assert.That(Multiple.Ins, Is.SameAs(ins));
            Assert.That(ins.Awakenings, Is.EqualTo(2));
        }

        [Test] public void DerivedInstanceSharesBaseAndInterfaceKeys() {
            var ins = Make<Derived>();
            Assert.That(SingletonHub.Register(ins), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            Assert.That(Multiple.Ins, Is.SameAs(ins));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(ins));
        }

        [Test] public void UnrelatedSingletonsCoexist() {
            var first = Make<Multiple>();
            var separate = Make<Separate>();
            SingletonHub.Register(first);
            Assert.That(SingletonHub.Register(separate), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            SingletonHub.Unregister(first);
            Assert.That(Separate.Ins, Is.SameAs(separate));
        }

        [Test] public void EmptyLookupReturnsNull() {
            Assert.That(Multiple.Ins, Is.Null);
            Assert.That(Multiple.ExistIns, Is.False);
        }

        [Test] public void LookupRemovesDestroyedCachedInstance() {
            var old = Make<LeavesCache>();
            SingletonHub.Register(old);
            Object.DestroyImmediate(old.gameObject);
            Assert.That(Multiple.HasIns, Is.False);
            Assert.That(ISingleton<IFirst>.HasIns || ISingleton<ISecond>.HasIns, Is.False);
            var next = Make<Multiple>();
            Assert.That(SingletonHub.Register(next), Is.EqualTo(SingletonHub.RegisterResult.Registered));
        }

        [Test] public void RegistrationReplacesDestroyedCachedInstanceAtomically() {
            var old = Make<LeavesCache>();
            SingletonHub.Register(old);
            Object.DestroyImmediate(old.gameObject);
            var next = Make<Multiple>();
            Assert.That(SingletonHub.Register(next), Is.EqualTo(SingletonHub.RegisterResult.Registered));
            Assert.That(Multiple.Ins, Is.SameAs(next));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(next));
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(next));
        }

        [UnityTest] public IEnumerator PlaySessionsWithoutDomainReloadResetInstancesAndRegisterBeforeAwake() {
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            yield return new EnterPlayMode(false);
            Assert.That(CachedCount(), Is.EqualTo(0));
            var first = new GameObject("First play session").AddComponent<Multiple>();
            Assert.That(Multiple.Ins, Is.SameAs(first));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(first));
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(first));
            Assert.That(first.Awakenings, Is.EqualTo(1));
            var duplicate = new GameObject("Duplicate").AddComponent<Multiple>();
            // Test coroutines can resume in the same game frame, before deferred Destroy completes.
            var deadline = EditorApplication.timeSinceStartup + 5;
            while (duplicate != null && EditorApplication.timeSinceStartup < deadline) yield return null;
            Assert.That(duplicate == null, Is.True, "The duplicate must be destroyed before the deadline.");
            Assert.That(Multiple.Ins, Is.SameAs(first));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(first));
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(first));
            Assert.That(first.Awakenings, Is.EqualTo(1));
            yield return new ExitPlayMode();
            yield return new EnterPlayMode(false);
            Assert.That(CachedCount(), Is.EqualTo(0));
            var second = new GameObject("Second play session").AddComponent<Multiple>();
            Assert.That(Multiple.Ins, Is.SameAs(second));
            Assert.That(ISingleton<IFirst>.Ins, Is.SameAs(second));
            Assert.That(ISingleton<ISecond>.Ins, Is.SameAs(second));
            Assert.That(second.Awakenings, Is.EqualTo(1));
            yield return new ExitPlayMode();

            static int CachedCount() {
                return ((Dictionary<Type, Singleton>) typeof(SingletonHub).GetField("insDict", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).Count;
            }
        }

        private static T Make<T>() where T : Singleton {
            var gameObject = new GameObject(typeof(T).Name);
            gameObject.SetActive(false);
            return gameObject.AddComponent<T>();
        }
    }
}