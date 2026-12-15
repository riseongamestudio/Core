# RebuildLayoutFixer

[← RiseOn.Utility.UI](../../README.md)

Dev sets component at root RectTransform of nested layout cluster when frame size head is not stable. With layouts that change multiple frames, developers should change the order of updates or calls rebuilds at the moment the data is ready, instead of turning on the component continuously.

Devs inheriting the component and overriding `Update` must call `base.Update()` to keep the layout editing operation.
