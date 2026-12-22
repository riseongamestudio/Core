# Utility for renderers

[← RiseOn.Core.Renderer](../../README.md)

Namespace `RiseOn.Core.Renderer`.

## SpriteRendererUtility

```csharp
using RiseOn.Core.Renderer;
using UnityEngine;

public sealed class FadeExample  {
    // Changes only the alpha of SpriteRenderer.color; SetColorR/G/B and SetColor(index, value) work the same way.
    public static void Run(SpriteRenderer sprite) => sprite.SetColorA(0.5f);
}
```
