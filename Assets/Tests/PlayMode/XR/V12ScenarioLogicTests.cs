using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Hazards;
using EscapeFire.Interactions;
using EscapeFire.Scenario;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>What is seen and said must agree (user review of the exam video, 22/12): cabinets there from the start, sparks before the fire, smoke lines only in smoke one can see.</summary>
    public class V12ScenarioLogicTests : BuildingSceneTest
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerCabinets_AreThereBeforeTheFire_AndSparkFirst()
        {
            yield return LoadLab(TrainingMode.Exam);
            var c = LabProgressiveScenarioController.Instance;
            Assert.AreEqual(ScenarioPhase.Phase0_PeacefulPractice, c.CurrentPhase);
            var cabinets = Object.FindFirstObjectByType<ServerCabinets>();
            Assert.IsFalse(c.ServerFire.gameObject.activeInHierarchy, "no fire yet");
            int shown = 0;
            foreach (var r in cabinets.GetComponentsInChildren<MeshRenderer>()) if (r.enabled && r.name.StartsWith("Cabinet_")) shown++;
            Assert.AreEqual(3, shown, "three cabinets seen from the first second");
            PlaceRig(new Vector3(2.5f, 0f, -1f));
            Body(35f, 1.65f, 4f);
            yield return Xr.Wait(0.3f);
            Shot("cabinets_before");
            c.SetPhase(ScenarioPhase.Phase1_PowerFlickerWarning);
            bool sparks = false;
            for (float t = 0f; t < 4f && !sparks; t += Time.deltaTime)
            {
                var ps = cabinets.transform.Find("Sparks");
                if (ps != null && ps.GetComponent<ParticleSystem>().particleCount > 5) { sparks = true; yield return null; Shot("cabinets_spark"); }
                yield return null;
            }
            Assert.IsTrue(sparks, "the line says sparks: there are sparks");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FireOut_NothingSpreadsFromIt_AndNoBlackoutWithoutPower()
        {
            yield return LoadLab(TrainingMode.Exam);
            var c = LabProgressiveScenarioController.Instance;
            c.SetPhase(ScenarioPhase.Phase2_ServerExplosionFire);
            yield return Xr.Wait(0.5f);
            c.ServerFire.Extinguish(100000f); // scenario setup: somebody put it out
            yield return Xr.Wait(0.5f);
            Assert.IsTrue(c.ServerFire.IsExtinguished, "setup: fire out");
            var governor = Object.FindFirstObjectByType<MicroAIGovernor>();
            governor.TryExecute(Directive.EscalateSecondaryFire, "test");
            foreach (var s in Object.FindObjectsByType<SecondaryFireSlot>(FindObjectsSortMode.None)) Assert.IsFalse(s.IsBurning, "no spreading from a dead fire");
            EventBus<PowerStateChangedEvent>.Publish(new PowerStateChangedEvent(false)); // setup: breaker down
            var blackout = Object.FindFirstObjectByType<BlackoutController>();
            if (blackout == null) blackout = new GameObject("Blackout").AddComponent<BlackoutController>();
            Assert.IsFalse(blackout.Trigger(), "the lights are out already");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Stairwell_LeakedSmoke_StaysInTheTopStorey()
        {
            yield return LoadLab(TrainingMode.Exam);
            var stairs = GameObject.Find("[BUILDING_V2]").transform.Find("StairwellA/StairwellA_Smoke").GetComponent<SmokeZone>();
            stairs.Flood(0.6f);
            Vector3 at = stairs.Space.center;
            Assert.IsTrue(SmokeAir.AtHead(new Vector3(at.x, 2.5f, at.z)), "under the roof");
            Assert.IsFalse(SmokeAir.AtHead(new Vector3(at.x, -0.3f, at.z)), "half a storey down: clear, so nobody is told to duck");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Corridor_SmokeAtHeadHeight_IsSaidOnlyWhenItIsThere()
        {
            yield return LoadLab(TrainingMode.Exam);
            var c = LabProgressiveScenarioController.Instance;
            c.SetPhase(ScenarioPhase.Phase2_ServerExplosionFire);
            var lab = Object.FindFirstObjectByType<SmokeDensityController>();
            lab.Surge(5f, 1f); // the lab is full of smoke
            PlaceRig(new Vector3(-3f, 0f, -10f));
            Body(80f, 1.65f, 0f);
            yield return Xr.Wait(0.5f);
            Vector3 head = Xr.Camera.transform.position;
            Assert.Less(lab.CurrentSmokeHeight, head.y, "head height in the lab");
            Assert.IsFalse(SmokeAir.AtHead(head), "but the lab door is shut and the corridor is clear");
            var corridor = GameObject.Find("[BUILDING_V2]").transform.Find("Smoke_Corridor").GetComponent<SmokeZone>();
            corridor.Flood(0.68f); // as thick as the open lab door makes it
            yield return Xr.Wait(6f);
            Shot("corridor_smoke_standing");
            Assert.IsTrue(SmokeAir.AtHead(Xr.Camera.transform.position), "standing: head in the corridor smoke");
            var puffs = corridor.transform.Find("SmokePuffs").GetComponent<ParticleSystem>();
            Assert.Greater(puffs.particleCount, 60, "smoke that can be seen");
            Body(80f, 1.05f, 0f);
            yield return Xr.Wait(1.5f);
            Shot("corridor_smoke_low");
            Assert.IsFalse(SmokeAir.AtHead(Xr.Camera.transform.position), "bent low: under it");
        }
    }
}
