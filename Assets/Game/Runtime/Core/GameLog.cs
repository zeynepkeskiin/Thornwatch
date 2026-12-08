using UnityEngine;

namespace Game.Runtime.Core
{
    /// <summary>
    /// The single place that talks to <see cref="Debug"/>. Call sites pass a group so a log line says
    /// which system it came from.
    /// </summary>
    public static class GameLog
    {
        public static void Log(string message, string group)
        {
            Debug.Log(Format(message, group));
        }

        public static void Warning(string message, string group)
        {
            Debug.LogWarning(Format(message, group));
        }

        public static void Error(string message, string group)
        {
            Debug.LogError(Format(message, group));
        }

        private static string Format(string message, string group)
        {
            return "[" + group + "] " + message;
        }
    }
}
