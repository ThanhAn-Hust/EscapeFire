using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Generation;
using Object = UnityEngine.Object;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// Builds every room spec in a folder in the real generated-room scene — used to check rooms written by the real
    /// model. Set ESCAPEFIRE_ROOMS_DIR to a folder of ScenarioSpec JSON files; without it the test is skipped.
    /// </summary>
    public class V7RealRoomsTests : BuildingSceneTest
    {
        [UnityTest, Timeout(900000)]
        public IEnumerator EveryRoomInTheFolder_IsBuilt()
        {
            string dir = Environment.GetEnvironmentVariable("ESCAPEFIRE_ROOMS_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("set ESCAPEFIRE_ROOMS_DIR to a folder of room specs");
            var files = Directory.GetFiles(dir, "*.json").OrderBy(f => f).ToArray();
            Assert.IsNotEmpty(files, dir);

            Application.targetFrameRate = 72;
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            var refused = new List<string>();
            foreach (var file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                var spec = JObject.Parse(File.ReadAllText(file));
                if (!TeacherRoom.CanBuild(spec, 1, out int seed)) // the check button 4 runs before opening a room
                {
                    refused.Add(name);
                    Debug.Log($"[V7R] {name}: refused by the headset");
                    continue;
                }
                GameSession.Reset();
                GeneratedScenario.Pending = spec;
                GeneratedScenario.Seed = seed;
                yield return SceneManager.LoadSceneAsync(SceneNames.GENERATED, LoadSceneMode.Single);
                yield return null;
                var builder = Object.FindFirstObjectByType<ScenarioBuilder>();
                if (!builder.Built)
                {
                    refused.Add(name);
                    Debug.Log($"[V7R] {name}: not built: {string.Join(",", builder.Errors)}");
                    continue;
                }
                int asked = builder.Spec.Items.Sum(i => i.Count) + (builder.Spec.Items.Any(i => i.Category == builder.Spec.FireSource) ? 0 : 1);
                Debug.Log($"[V7R] {name}: built, furniture {builder.Layout.Items.Count}/{asked}, " +
                          $"npcs {builder.Layout.Npcs.Count}, exits {builder.Layout.Exits.Count}, reachable {builder.Layout.ReachableFraction:P0}");
                Xr?.Dispose(); // each scene brings its own camera
                Xr = XRInputDriver.Create();
                for (int i = 0; i < 20; i++) yield return null;
                Shot("real_room_" + name);
            }
            GeneratedScenario.Pending = null;
            Assert.IsEmpty(refused, $"{refused.Count}/{files.Length} rooms could not be built: {string.Join(", ", refused)}");
        }
    }
}
