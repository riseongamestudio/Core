# Utility for UGUI

[← RiseOn.Core.UI](../../README.md)

`ImageUtility`, namespace `RiseOn.Core.UI`:

```csharp
using RiseOn.Core.UI;
using UnityEngine.UI;

public sealed class FadeExample  {
    // Changes only the alpha of Image.color; SetColorR/G/B and SetColor(index, value) work the same way.
    public static void Run(Image icon) => icon.SetColorA(0.5f);
}
```
