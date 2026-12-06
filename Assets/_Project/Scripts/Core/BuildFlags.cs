namespace FitBeasts.Core
{
    /// <summary>Test builds (FitBeasts > Release > 3) define FITBEASTS_TEST: they keep indoor test tools such as simulated walking.
    /// Production AAB builds never define it.</summary>
    public static class BuildFlags
    {
#if FITBEASTS_TEST
        public const bool TestTools = true;
#else
        public static bool TestTools => UnityEngine.Debug.isDebugBuild;
#endif
    }
}
