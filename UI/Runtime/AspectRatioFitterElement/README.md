# AspectRatioFitterElement

[← RiseOn.Core.UI](../../README.md)

Keep the aspect ratio of an element within `HorizontalLayoutGroup` /
 `VerticalLayoutGroup` .

 Unity's built-in `AspectRatioFitter` sets the RectTransform size itself, so there's a struggle
with parent layout group. This component does something else: it is a `ILayoutElement` ,
Tell the layout group the minimum size proportionally, so that the layout group itself
set size.

## How to use

1. Add components to child elements of a layout group. Pre-selected mode
   According to the parent layout group: Vertical is *Width Controls Height*, Horizontal is
   *Height Controls Width*.
2. Set *Aspect Ratio* = width / height (eg. `1.7778` for 16:9).
3. In the parent layout group, turn on *Control Child Size* for the controlled axis: Height
   with *Width Controls Height*, Width with *Height Controls Width*.

The controlled axis is locked in the RectTransform (driven) Inspector, as shown
component layout is available.

Change from code:

 ```csharp
fitter.AspectMode  = AspectRatioFitterElement.AspectModeId.WidthControlsHeight;
fitter.AspectRatio = 16f / 9f;   // layout is marked for immediate rebuild
``` 

## Note

- Component reports *minimum* size, *preferred* and *flexible* are blank
  ( `-1` ); The layout group uses that minimum value as its size.
- In the first frame, the layout is marked to be rebuilt one more time after one frame, to click
  The size is correct even if the parent layout is unstable at `Start` .
