using Newtonsoft.Json.Linq;
using NUnit.Framework;
using EscapeFire.Core;
using EscapeFire.Generation;

namespace EscapeFire.Tests.EditMode
{
    public class TeacherRoomTests
    {
        [TestCase("192.168.1.20:8765", "192.168.1.20:8765")]
        [TestCase("  http://10.0.0.5:9000/teacher\r\n", "10.0.0.5:9000")]
        [TestCase("ws://laptop/session", "laptop:8765")]
        [TestCase("﻿127.0.0.1", "127.0.0.1:8765")]
        [TestCase("", "")]
        public void ServerAddress_IsNormalised(string typed, string expected) => Assert.AreEqual(expected, EdgeServer.Normalize(typed));

        [Test]
        public void ServerAddress_EmptyOverride_MeansNoServer()
        {
            EdgeServer.Override = "";
            try { Assert.AreEqual("", EdgeServer.HttpBase); }
            finally { EdgeServer.Override = null; }
        }

        [Test]
        public void ARoomThatBreaksTheRules_IsNotOpened()
        {
            Assert.IsFalse(TeacherRoom.CanBuild(null, 1, out _));
            Assert.IsFalse(TeacherRoom.CanBuild(JObject.Parse("{\"room_type\":\"spaceship\"}"), 1, out _));
        }
    }
}
