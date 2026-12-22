# ForwardAttributesTo

[← RiseOn.Core](../../README.md)

Let Odin's attribute placed on a wrapper field have an effect on the field below. in wrapper. Useful with types that wrap a value to serialize, like `Ref<T>` below.

```csharp
using System;
using System.Collections.Generic;
using RiseOn.Core;
using Sirenix.OdinInspector;
using UnityEngine;
using Object = UnityEngine.Object;

[Serializable, ForwardAttributesTo(nameof(value))]
public struct Ref<T> where T : Object {
    public T value;
}

public class EnemyConfig : ScriptableObject { }

public class Enemy : MonoBehaviour {
    // [InlineEditor] and [Required] are moved to the field `value`
    [InlineEditor, Required] public Ref<EnemyConfig> config;
    [InlineEditor] public List<Ref<EnemyConfig>> variants;   // applies to each element of the list
}
```

## Default set

Includes only the attribute that refers to the value itself and does not name any members. Label, group, order stays on field wrapper; attribute has an expression that calls the member of the containing class (`ValidateInput`, `ValueDropdown`, `OnValueChanged`, `ShowIf`...) also stays, because goes down to the inner field and no longer sees that class.

The transferred attribute is removed from the field wrapper, so it is not drawn twice. With name list of wrappers and attributes on the field, the list moves down to each element.

Dev needs to transfer more attributes, declare `AdditionalAttributes` above `ForwardAttributesTo` of the main wrapper. The processor's default set is granular Internal ; project does not edit an attribute set that is common to all wrappers.

Dev has a separate drawer for attribute `AssetHintAttribute` on possible object values tells the wrapper to convert that attribute using the following configuration. Custom Attribute is recommended only reads the wrapped value, does not look up the member of the object containing the wrapper.

```csharp
using System;
using RiseOn.Core;
using Object = UnityEngine.Object;

[Serializable, ForwardAttributesTo(nameof(value), AdditionalAttributes = new[] { typeof(AssetHintAttribute) })]
public struct AssetRef<T> where T : Object {
    public T value;
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class AssetHintAttribute : Attribute { }
```

Need Odin Inspector; processor is located at `Editor/ForwardAttributes`.
