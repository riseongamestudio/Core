namespace RiseOn.Utility {
    public interface ISingleton<T> where T : class, ISingleton<T> {
        /// <summary>Called by the Utility source generator to register this singleton key.</summary>
        public static void RegisterGenerated() {
            SingletonHub.AddType<T>();
        }

        public static T Ins => SingletonHub.Ins<T>();
        public static bool HasIns => SingletonHub.HasIns<T>();
        public static bool ExistIns => SingletonHub.ExistIns<T>();
    }
}