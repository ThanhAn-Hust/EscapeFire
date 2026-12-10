using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Text;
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
    /// Button 4 opens the room a teacher sent: from the server, from the headset's copy when the server is gone, and
    /// from the built-in samples when there is neither. The server here is a stand-in inside the test; set the
    /// ESCAPEFIRE_E2E_SERVER environment variable (host:port) to run the first part against the real edge server.
    /// </summary>
    public class V7TeacherRoomTests : BuildingSceneTest
    {
        private const string Title = "Thư viện do giảng viên mô tả";

        private sealed class StandInServer : IDisposable
        {
            private readonly HttpListener _listener = new HttpListener();
            public string Address { get; }
            public int Status = 200;
            public string Body = "";

            public StandInServer()
            {
                var probe = new TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                int port = ((IPEndPoint)probe.LocalEndpoint).Port;
                probe.Stop();
                Address = "127.0.0.1:" + port;
                _listener.Prefixes.Add("http://" + Address + "/");
                _listener.Start();
                _listener.BeginGetContext(Serve, null);
            }

            private void Serve(IAsyncResult result)
            {
                if (!_listener.IsListening) return;
                var context = _listener.EndGetContext(result);
                var bytes = Encoding.UTF8.GetBytes(Body);
                context.Response.StatusCode = context.Request.Url.AbsolutePath == "/rooms/latest" ? Status : 404;
                context.Response.ContentType = "application/json";
                context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                context.Response.Close();
                _listener.BeginGetContext(Serve, null);
            }

            public void Dispose() => _listener.Close();
        }

        private static string Reply(string title, string buildingType = null, int? floor = null)
        {
            var spec = JObject.Parse(Resources.Load<TextAsset>("Scenarios/library").text);
            spec["title"] = title;
            if (!string.IsNullOrEmpty(buildingType)) spec["building_type"] = buildingType;
            if (floor.HasValue) spec["floor"] = floor.Value;
            return new JObject { ["id"] = "1", ["spec"] = spec }.ToString();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Button4_OpensStructuredFormRoom_WithBuildingAndFloor_AndIsPlayable()
        {
            Application.targetFrameRate = 72;
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            ProgressionStore.ResetAll();
            ProgressionStore.LessonDone = true; // scenario setup: lesson finished (V1LessonTests)
            TeacherRoom.Forget();
            var server = new StandInServer { Body = Reply("Chung cư mini tầng 4", "mini_apartment", 4) };
            try
            {
                EdgeServer.Override = server.Address;
                yield return OpenRoom();
                var builder = Object.FindFirstObjectByType<ScenarioBuilder>();
                Assert.IsTrue(builder.Built, string.Join(",", builder.Errors));
                Assert.AreEqual("mini_apartment", builder.Spec.BuildingType);
                Assert.AreEqual(4, builder.Spec.Floor);

                var exit = ScenarioBuilder.ExitBounds(builder.Layout.Exits[0]).center;
                yield return StickWalk(new Vector3(builder.Layout.Exits[0].X, 0f, builder.Layout.Exits[0].Z), new Vector3(exit.x, 0f, exit.z));
                Assert.AreEqual(GeneratedDrill.State.Won, builder.GetComponent<GeneratedDrill>().Current);
                yield return WaitForScene(SceneNames.AAR);
            }
            finally
            {
                EdgeServer.Override = null;
                server.Dispose();
                TeacherRoom.Forget();
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Button4_OpensTheTeacherRoom_ThenTheSavedCopy_ThenASample()
        {
            Application.targetFrameRate = 72; // headless runs spin so fast that a thumbstick step falls under minMoveDistance
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            ProgressionStore.ResetAll();
            ProgressionStore.LessonDone = true; // scenario setup: lesson finished (V1LessonTests)
            TeacherRoom.Forget();
            var server = new StandInServer { Body = Reply(Title) };
            try
            {
                string real = Environment.GetEnvironmentVariable("ESCAPEFIRE_E2E_SERVER");
                EdgeServer.Override = string.IsNullOrEmpty(real) ? server.Address : real;
                yield return OpenRoom();
                var builder = Object.FindFirstObjectByType<ScenarioBuilder>();
                Assert.IsTrue(builder.Built, string.Join(",", builder.Errors));
                string title = builder.Spec.Title;
                if (string.IsNullOrEmpty(real)) Assert.AreEqual(Title, title);
                else Assert.AreEqual("Phòng của giảng viên. ", GeneratedScenario.Origin, "the real server had no usable room: publish one on /teacher first");
                Debug.Log($"[V7] teacher room opened: '{title}'");
                Shot("teacher_room");

                // playable: walk out through its exit and the drill is won
                var exit = ScenarioBuilder.ExitBounds(builder.Layout.Exits[0]).center;
                yield return StickWalk(new Vector3(builder.Layout.Exits[0].X, 0f, builder.Layout.Exits[0].Z), new Vector3(exit.x, 0f, exit.z));
                Assert.AreEqual(GeneratedDrill.State.Won, builder.GetComponent<GeneratedDrill>().Current);
                yield return WaitForScene(SceneNames.AAR);

                EdgeServer.Override = "127.0.0.1:1"; // the server is gone
                yield return OpenRoom();
                Assert.AreEqual(title, Object.FindFirstObjectByType<ScenarioBuilder>().Spec.Title, "the saved copy");
                StringAssert.Contains("đã lưu", GeneratedScenario.Origin);

                EdgeServer.Override = server.Address; // reachable, but it sends a room the headset must refuse
                server.Body = "{\"spec\":{\"room_type\":\"spaceship\"}}";
                TeacherRoom.Forget();
                yield return OpenRoom();
                Assert.IsTrue(Object.FindFirstObjectByType<ScenarioBuilder>().Built);
                Assert.AreEqual("Phòng mẫu. ", GeneratedScenario.Origin);
            }
            finally
            {
                EdgeServer.Override = null;
                server.Dispose();
                TeacherRoom.Forget();
            }
        }

        private IEnumerator OpenRoom()
        {
            GameSession.Reset();
            yield return SceneManager.LoadSceneAsync(SceneNames.MAIN_MENU, LoadSceneMode.Single);
            yield return WaitForScene(SceneNames.MAIN_MENU);
            yield return FaceBoard();
            yield return PressUi("4. THỬ THÁCH PHÒNG LẠ");
            yield return WaitForScene(SceneNames.GENERATED);
        }
    }
}
