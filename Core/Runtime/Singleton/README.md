# Singleton

[← RiseOn.Core](../../README.md)

MonoBehaviour only has one version in the game, accessible via class or interface.

## Used through class

Inherits `Singleton<T>` with `T` as the class itself:

```csharp
using RiseOn.Core;

public class GameManager : Singleton<GameManager> {
    protected override void OnAwake() { /* initializes, instead of Awake */ }

    protected override void OnDestroy() {
        base.OnDestroy();   // required: unsubscribe
    }

    public void StartLevel() { }

    // Elsewhere: GameManager.Ins.StartLevel();
    public static void Play() => GameManager.Ins.StartLevel();
}
```

## Using an interface

Let the interface inherit from `ISingleton<I>`, then take the interface itself as `T`. Place of use only needs to know the interface:

```csharp
using RiseOn.Core;

public interface IAudio : ISingleton<IAudio> {
    void Play(string id);
}

public class AudioManager : Singleton<IAudio>, IAudio {
    public void Play(string id) { /* ... */ }

    // Elsewhere
    public static void Click() => IAudio.Ins.Play("click");
}
```

## Note

- `Awake` is for internal registration and is not virtual; Initialization code placed inside `OnAwake`.
- `T.Ins` finds all disabled objects. Found then the registration section and `OnAwake` of that object runs immediately, before it is even enabled.
- A class can be registered as many types at the same time (class and interfaces `ISingleton<>` it installed). The registration type must be assignable from that class, otherwise an error will be reported.

## Register with type

Dev uses the DLL source generator included with the package. When compiling each assembly, generator finds the keys `ISingleton<T>` through both the parent class and parent interface, then generates a call `ISingleton<T>.RegisterGenerated()`. This method is for generated code; dev uses `Ins`, `HasIns`, `ExistIns` and the above lifecycles.

Dev sets the key `T` and the classes containing the key at `internal` or `public`, for the class to register top-level within the same accessible assembly. Private components can still be used if Its key is accessible. Key must be closed type; Abstract generic base can be used when child component closes style parameters. Dev does not need to declare `partial`.

Dev fixes error `RISEONUTILS004` by letting the component actually install or inherit the key selected. With `RISEONUTILS005`, the developer opens the accessibility of the key/class that contains or uses the key closes. These errors block compilation, located at the component or base declaration.

In the Editor, registration runs when loading the assembly. When entering Play Mode or running Player, registered to run at `SubsystemRegistration`, before `Awake`. Runtime checks with `is T` and `is ISingleton<T>`, do not detect interfaces or generic arguments by reflection. Repeat key registration is idempotent; Resetting the session only deletes the instance, keeping the list The key is styled so that it does not depend on the callback order when turning off domain reload.

Dev with multiple keys receives one atomic registration: one key has a live instance , the entire instance will be considered duplicate, not occupying the remaining keys. `OnDestroy` destroys all keys for that exact instance. Lookup and registration handle both Unity object caches has been cancelled.
