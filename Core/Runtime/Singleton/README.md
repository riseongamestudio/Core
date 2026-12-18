# Singleton

[← RiseOn.Core](../../README.md)

MonoBehaviour only has one version in the game, accessible via class or interface.

## Used in class

Inherit `Singleton<T>` with `T` as the class itself:

 ```csharp
public class GameManager : Singleton<GameManager> {
    protected override void OnAwake() { /* initialize, instead of Awake */ }

    protected override void OnDestroy() {
        base.OnDestroy();   // required: unsubscribe
    }
}

// elsewhere
GameManager.Ins.StartLevel();
``` 

## Used via interface

Let the interface inherit from `ISingleton<I>` , then take the interface itself as `T` . Place of use
just need to know the interface:

 ```csharp
public interface IAudio : ISingleton<IAudio> {
    void Play(string id);
}

public class AudioManager : Singleton<IAudio>, IAudio {
    public void Play(string id) { /* ... */ }
}

IAudio.Ins.Play("click");
``` 

## Note

- `Awake` is for internal use for registration and is not virtual; Initialization code placed inside
   `OnAwake` .
- `T.Ins` finds objects that are turned off. Found then the registration section and `OnAwake` of
  That object runs immediately, before it is even turned on.
- A class can be registered as many types at the same time (class and interfaces
   `ISingleton<>` it installed). The registration type must be assignable from that class, otherwise an error will be reported.

## Registration has type

Dev uses the DLL source generator included with the package. When compiling each assembly, generator
Find the keys `ISingleton<T>` through both the parent class and parent interface, then generate the call
 `ISingleton<T>.RegisterGenerated()` . This method is for generated code; dev uses
 `Ins` , `HasIns` , `ExistIns` and the above lifecycles.

Dev sets the key `T` and the classes containing the key at `internal` or `public` , so that the class can register
top-level within the same accessible assembly. Private components can still be used if
Its key is accessible. Key must be closed type; Abstract generic base can be used
when the child component closes the style parameters. Dev does not need to declare `partial`.

Dev fixes error `RISEONUTILS004` by letting the component actually install or inherit the key
selected. With `RISEONUTILS005` , developers open accessibility of keys/classes containing or using keys
close. These errors block compilation, located at the component or base declaration.

In the Editor, register runs when the assembly loads. When entering Play Mode or running Player,
registered to run at `SubsystemRegistration` , before `Awake` . Runtime tested with `is T` 
and `is ISingleton<T>` , do not detect interfaces or generic arguments by reflection.
Repeat key registration is idempotent; Resetting the session only deletes the instance, keeping the list
The key has a type that does not depend on the callback order when turning off domain reload.

Devs with multiple keys receive one atomic registration: one key has a live instance
then the entire instance will be considered duplicate, not occupying the remaining keys.  `OnDestroy` 
destroy all keys of that exact instance. Lookup and registration handle both Unity object caches
has been cancelled.
