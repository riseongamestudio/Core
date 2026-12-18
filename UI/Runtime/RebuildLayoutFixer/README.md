# RebuildLayoutFixer

[← RiseOn.Core.UI](../../README.md)

Dev places the component in the root RectTransform of the nested layout cluster when the frame size
Head is not stable. With layouts that change multiple frames, developers should change the order of updates or calls
rebuild at the moment the data is ready, instead of turning on the component continuously.

The dev who inherits the component and overrides `Update` must call `base.Update()` to keep the layout editing operation.
