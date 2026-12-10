using System;
using System.IO;
using UnityEngine;

namespace EscapeFire.Core
{
    /// <summary>
    /// Where the laptop edge server is. The headset has no keyboard worth typing an IP on, so the address is read from
    /// <c>edge_server.txt</c> in <see cref="Application.persistentDataPath"/> (one line, e.g. 192.168.1.20:8765), which
    /// can be copied onto the device; without the file the classroom default is used.
    /// </summary>
    public static class EdgeServer
    {
        public const string DefaultAddress = "192.168.1.100:8765";
        public const string FileName = "edge_server.txt";

        /// <summary>Set by tests and tools: replaces the file and the default; "" = there is no server.</summary>
        public static string Override;

        public static string ConfigPath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The address the user or a tool chose, or null when nothing was chosen.</summary>
        public static string Configured
        {
            get
            {
                if (Override != null) return Normalize(Override);
                try
                {
                    if (!File.Exists(ConfigPath)) return null;
                    string address = Normalize(File.ReadAllText(ConfigPath));
                    return address.Length > 0 ? address : null;
                }
                catch (IOException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
            }
        }

        public static string Address => Configured ?? DefaultAddress;
        public static string HttpBase => Address.Length == 0 ? "" : "http://" + Address;

        /// <summary>host[:port] from whatever was typed (scheme and path dropped, port 8765 when missing).</summary>
        public static string Normalize(string raw)
        {
            string s = (raw ?? "").Trim().Trim('﻿').Trim();
            int line = s.IndexOfAny(new[] { '\r', '\n' });
            if (line >= 0) s = s.Substring(0, line).Trim();
            int scheme = s.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0) s = s.Substring(scheme + 3);
            int path = s.IndexOf('/');
            if (path >= 0) s = s.Substring(0, path);
            if (s.Length == 0) return "";
            return s.IndexOf(':') >= 0 ? s : s + ":8765";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Override = null;
    }
}
