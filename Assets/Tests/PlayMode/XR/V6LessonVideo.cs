using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Lesson;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// The lesson video: all six stations played with the two simulated VR hands — the same run as
    /// <see cref="V1LessonTests.AllStations_ThroughVRInputOnly"/>, at a human pace, recorded from the learner's eyes.
    /// Output: Logs/Video/&lt;time&gt;_lesson/gameplay.mp4 + timeline.md. Needs a GPU:
    /// bash Tools/run_playmode.sh "EscapeFire.Tests.PlayMode.XR.V6LessonVideo.RecordLesson" lessonvideo
    /// </summary>
    [Category("Demo")]
    public class V6LessonVideo : V1LessonTests
    {
        private XRVideoRecorder _rec;
        private bool _recording;

        protected override bool HumanPace => _recording;
        protected override void SceneReady() { if (_recording) Xr.HandPace = 1.6f; }
        protected override void Note(string caption) => _rec?.Caption(caption);

        protected override IEnumerator ReadBoard(LessonStation s)
        {
            if (!_recording) yield break;
            Vector3 eye = Xr.HeadPosition, was = eye + Xr.HeadRotation * Vector3.forward;
            yield return Glide(eye, s.CurrentBoard.transform.position);
            yield return Xr.Wait(2.5f);
            yield return Glide(eye, was);
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator RecordLesson()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Recording needs a GPU (run without -nographics).");
            _rec = XRVideoRecorder.Begin(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Video", DateTime.Now.ToString("yyyyMMdd_HHmm") + "_lesson"));
            _rec.Title("<b>EscapeFire</b> · Phòng bài giảng · thao tác bằng tay cầm VR");
            _rec.Caption("Phòng bài giảng — làm xong trạm này, trạm tiếp theo mới hiện ra");
            _recording = XRInputDriver.ShowHands = true;
            try
            {
                yield return AllStations_ThroughVRInputOnly();
                yield return Xr.Wait(4f);
            }
            finally
            {
                _recording = XRInputDriver.ShowHands = false;
                Debug.Log($"[Video] {_rec.VideoPath} frames={_rec.Frames} ({_rec.Frames / 30f:0.0}s)");
                _rec.Stop();
                _rec = null;
            }
        }
    }
}
