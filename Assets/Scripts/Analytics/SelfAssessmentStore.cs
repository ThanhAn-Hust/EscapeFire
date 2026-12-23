using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using EscapeFire.Core;

namespace EscapeFire.Analytics
{
    /// <summary>The learner's self-assessments on this device (newest last, at most 50), kept like the skill model.</summary>
    public static class SelfAssessmentStore
    {
        public sealed class Record
        {
            public string At;
            public SelfAssessmentResult Result;
        }

        private static string Key => ProgressionStore.KeyPrefix + "selfcheck_" + GameSession.StudentId;

        public static List<Record> Load()
        {
            try { return JsonConvert.DeserializeObject<List<Record>>(PlayerPrefs.GetString(Key, "")) ?? new List<Record>(); }
            catch (JsonException) { return new List<Record>(); }
        }

        public static void Add(SelfAssessmentResult result)
        {
            var list = Load();
            list.Add(new Record { At = DateTime.Now.ToString("s"), Result = result });
            if (list.Count > 50) list.RemoveRange(0, list.Count - 50);
            PlayerPrefs.SetString(Key, JsonConvert.SerializeObject(list));
            PlayerPrefs.Save();
        }

        public static void Clear() => PlayerPrefs.DeleteKey(Key);
    }
}
