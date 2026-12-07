using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using EscapeFire.Core;

namespace EscapeFire.Generation
{
    /// <summary>
    /// The room a teacher sent from the server's /teacher page (GET /rooms/latest). The headset checks it again — rules
    /// and a walkable layout — before opening it, and keeps the last good one for when the server is not there.
    /// </summary>
    public static class TeacherRoom
    {
        private static string Key => ProgressionStore.KeyPrefix + "teacher_room";

        /// <summary>onDone(spec or null, reached): reached = the server answered, with or without a room.</summary>
        public static IEnumerator Fetch(string httpBase, int timeoutSeconds, Action<JObject, bool> onDone)
        {
            if (string.IsNullOrEmpty(httpBase)) { onDone(null, false); yield break; }
            UnityWebRequest req;
            try { req = UnityWebRequest.Get(httpBase.TrimEnd('/') + "/rooms/latest"); }
            catch (UriFormatException) { onDone(null, false); yield break; }
            using (req)
            {
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.ProtocolError && req.responseCode == 404) { onDone(null, true); yield break; }
                if (req.result != UnityWebRequest.Result.Success) { onDone(null, false); yield break; }
                JObject spec = null;
                try { spec = JObject.Parse(req.downloadHandler.text)["spec"] as JObject; }
                catch (Newtonsoft.Json.JsonException e) { Debug.LogWarning("[TeacherRoom] bad reply: " + e.Message); }
                onDone(spec, true);
            }
        }

        /// <summary>Tier-1 rules and a layout with a way out; gives the seed the room can be built with.</summary>
        public static bool CanBuild(JObject spec, int firstSeed, out int seed)
        {
            seed = firstSeed;
            var parsed = spec == null ? null : ScenarioSpec.Parse(spec, out _);
            if (parsed == null) return false;
            for (int i = 0; i < 8; i++, seed++)
                if (new LayoutSolver(parsed, seed).Solve().Ok) return true;
            return false;
        }

        public static void Save(JObject spec)
        {
            PlayerPrefs.SetString(Key, spec.ToString(Newtonsoft.Json.Formatting.None));
            PlayerPrefs.Save();
        }

        public static JObject Saved()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (json.Length == 0) return null;
            try { return JObject.Parse(json); }
            catch (Newtonsoft.Json.JsonException) { return null; }
        }

        public static void Forget() => PlayerPrefs.DeleteKey(Key);
    }
}
