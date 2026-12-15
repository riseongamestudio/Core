using UnityEngine;

namespace RiseOn.Utility.UI.Tests {
    public class SimulatedSafeArea : SafeArea {
        public Rect Safe = new Rect(0, 100, 1200, 2350);
        public Vector2Int Size = new Vector2Int(1200, 2600);
        public ScreenOrientation Orientation = ScreenOrientation.Portrait;
        public int Reads;

        protected override void ReadScreen(out Rect safeArea, out Vector2Int size, out ScreenOrientation orientation) {
            Reads++;
            safeArea = Safe;
            size = Size;
            orientation = Orientation;
        }

        public void Tick() {
            base.Update();
        }
    }
}