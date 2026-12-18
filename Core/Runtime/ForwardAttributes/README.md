# ForwardAttributesTo

[← RiseOn.Core](../../README.md)

Let Odin's attribute placed on the wrapper field have an effect on the side field
in wrapper. Useful with types that wrap a value to serialize, like `Ref<T>` 
below.

 ```csharp
[Serializable, ForwardAttributesTo(nameof(value))]
public struct Ref<T> where T : Object {
    public T value;
}

public class Enemy : MonoBehaviour {
    // [InlineEditor] and [Required] are moved to field `value`
    [InlineEditor, Required] public Ref<EnemyConfig> config;
    [InlineEditor] public List <Ref<EnemyConfig> > variants;   // apply to each element of the array / list wrapper
}
``` 

## Default set

Includes only the attribute that talks about the value itself and does not name any members. Label, group,
the order stays on the field wrapper; attribute has an expression that calls the member of the containing class
( `ValidateInput` , `ValueDropdown` , `OnValueChanged` , `ShowIf` ...) also stays, because
If you go down to the field inside, you can no longer see that class.

The passed attribute is removed from the field wrapper, so it is not drawn twice. With name
list of wrappers and attributes on the field, the list moves down to each element.

Dev needs to transfer additional attributes, then declare `AdditionalAttributes` above
 `ForwardAttributesTo`'s main wrapper. The processor's default set is granular
internal; project does not edit an attribute set that is common to all wrappers.

Dev has a separate drawer for the `AssetHintAttribute` attribute on possible object values
Let the wrapper pass that attribute using the following configuration. Custom Attribute is recommended only
Read the wrapped value, not the member of the object containing the wrapper.

 ```csharp
[Serializable, ForwardAttributesTo(nameof(value), AdditionalAttributes = new[] { typeof(AssetHintAttribute) })]
public struct AssetRef<T> where T : Object {
    public T value;
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class AssetHintAttribute : Attribute { }
``` 

Need Odin Inspector; processor is located at `Editor/ForwardAttributes` .
