using System;

namespace MarbleCraft.Core
{
    /// <summary>Centralized logger that forwards to Unity Debug when running inside the engine.</summary>
    public static class Log
    {
        private static Action<string> _infoSink;
        private static Action<string> _warnSink;
        private static Action<string> _errorSink;

        /// <summary>Overrides log sinks for non-Unity test hosts.</summary>
        public static void ConfigureSinks(Action<string> infoSink, Action<string> warnSink, Action<string> errorSink)
        {
            _infoSink = infoSink;
            _warnSink = warnSink;
            _errorSink = errorSink;
        }

        /// <summary>Logs an informational message with MarbleCraft prefix.</summary>
        public static void Info(string category, string message)
        {
            string formatted = $"[MarbleCraft.{category}] {message}";
            if (_infoSink != null)
            {
                _infoSink(formatted);
                return;
            }
#if UNITY_5_3_OR_NEWER
            UnityEngine.Debug.Log(formatted);
#else
            Console.WriteLine(formatted);
#endif
        }

        /// <summary>Logs a warning message with MarbleCraft prefix.</summary>
        public static void Warn(string category, string message)
        {
            string formatted = $"[MarbleCraft.{category}] {message}";
            if (_warnSink != null)
            {
                _warnSink(formatted);
                return;
            }
#if UNITY_5_3_OR_NEWER
            UnityEngine.Debug.LogWarning(formatted);
#else
            Console.WriteLine("WARN: " + formatted);
#endif
        }

        /// <summary>Logs an error message with MarbleCraft prefix.</summary>
        public static void Error(string category, string message)
        {
            string formatted = $"[MarbleCraft.{category}] {message}";
            if (_errorSink != null)
            {
                _errorSink(formatted);
                return;
            }
#if UNITY_5_3_OR_NEWER
            UnityEngine.Debug.LogError(formatted);
#else
            Console.Error.WriteLine("ERROR: " + formatted);
#endif
        }
    }
}
