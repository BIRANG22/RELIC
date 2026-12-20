using System.Diagnostics;

// Enable RELIC_VERBOSE_LOGS to include routine startup and gameplay diagnostics.
internal static class RelicTrace
{
    [Conditional("RELIC_VERBOSE_LOGS")]
    internal static void Log(object message, UnityEngine.Object context = null)
    {
        UnityEngine.Debug.Log(message, context);
    }
}
