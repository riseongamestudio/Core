using System;
using UnityEngine.UIElements;

namespace RiseOn.Core.PlatformKit
{
    public sealed class PlatformKitMotion
    {
        PlatformMotionHandle current;
        public PlatformMotionHandle Apply(VisualElement element, Action completed = null)
        {
            current?.Cancel();
            current = PlatformMotion.Start(element, element, null, completed);
            return current;
        }
        public void Cancel() => current?.Cancel();
    }
}