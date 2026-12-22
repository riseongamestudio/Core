# AspectRatioFitterElement

[← RiseOn.Core.UI](../../README.md)

Keeps the aspect ratio of an element within `HorizontalLayoutGroup` / Unity's built-in `VerticalLayoutGroup`.

`AspectRatioFitter` automatically sets the RectTransform size, so there is a struggle. with parent layout group. This component does something else: it is a `ILayoutElement`, tells the layout group the minimum size proportionally, so that the layout group itself sets the size.

## Usage

1. Add component to child element of a layout group. The default mode follows the parent layout group: *Width Controls Height* for Vertical, *Height Controls Width* for Horizontal.
2. Set *Aspect Ratio* = width / height (eg. `1.7778` for 16:9).
3. In the parent layout group, turn on *Control Child Size* for the controlled axis: Height with *Width Controls Height*, Width with *Height Controls Width*.

The controlled axis is locked in the RectTransform (driven) Inspector, as component layout is available.

Change from code:

```csharp
using RiseOn.Core.UI;

public sealed class FitterExample  {
    public static void Widescreen(AspectRatioFitterElement fitter) {
        fitter.AspectMode  = AspectRatioFitterElement.AspectModeId.WidthControlsHeight;
        fitter.AspectRatio = 16f / 9f;   // the layout is marked for rebuild
    }
}
```

## Note

- Component reports *minimum*, *preferred* and *flexible* sizes are blank (`-1`); The layout group uses that minimum value as its size.
- In the first frame, the marked layout is rebuilt one more time after one frame, to measures correctly even if the parent layout is not stable at `Start`.
