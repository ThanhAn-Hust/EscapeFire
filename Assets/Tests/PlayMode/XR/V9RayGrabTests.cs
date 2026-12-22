using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Core;
using EscapeFire.Interactions;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// V9 — picking things up with the ray, headset rules (no simulator in the scene). Playtest 16/12: the learner pointed
    /// at a thing, squeezed the grip and nothing happened. Pressing things from afar stays impossible (V0RigTests).
    /// </summary>
    public class V9RayGrabTests : XRSceneTest
    {
        private Quaternion _rot;

        private static NearFarInteractor RightHand() =>
            Object.FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None)
                .First(h => h.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Right")));

        /// <summary>Turns the wrist until the real ray goes through the target.</summary>
        private IEnumerator Aim(NearFarInteractor hand, Vector3 at, Vector3 target)
        {
            _rot = Quaternion.LookRotation(target - at);
            for (int i = 0; i < 4; i++)
            {
                Xr.SetHand(Hand.Right, at, _rot);
                yield return Xr.Wait(0.15f);
                var o = hand.curveOrigin;
                _rot = Quaternion.FromToRotation(o.forward, target - o.position) * _rot;
            }
            Xr.SetHand(Hand.Right, at, _rot);
            yield return Xr.Wait(0.3f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Block_PointAndGrip_IsPickedUpFromAfar()
        {
            yield return LoadLab();
            Assert.IsFalse(RayGrab.SimulatorPlaying, "headset rules");
            var blockGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blockGo.transform.localScale = Vector3.one * 0.1f;
            blockGo.transform.position = new Vector3(0f, 1.1f, -2.6f);
            blockGo.AddComponent<Rigidbody>().isKinematic = true;
            var near = blockGo.AddComponent<NearOnlyFilter>();
            var grab = blockGo.AddComponent<XRGrabInteractable>();
            grab.hoverFilters.Add(near);
            grab.selectFilters.Add(near);
            yield return StandAt(new Vector3(0f, 1.6f, -4f), blockGo.transform.position);
            var hand = RightHand();
            Vector3 at = new Vector3(0.15f, 1.25f, -3.7f);
            yield return Aim(hand, at, blockGo.transform.position);
            Assert.IsTrue(grab.isHovered, "the ray marks the block");
            Assert.IsFalse(grab.isSelected);
            Xr.Grip(Hand.Right, true);
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(grab.isSelected, "grip takes it from a metre away");
            float y = blockGo.transform.position.y;
            yield return Xr.MoveHand(Hand.Right, at + Vector3.up * 0.25f, _rot, 0.5f);
            yield return Xr.Wait(0.2f);
            Assert.Greater(blockGo.transform.position.y, y + 0.2f, "it goes up with the hand");
            Xr.Grip(Hand.Right, false);
            yield return Xr.Wait(0.2f);
            Assert.IsFalse(grab.isSelected, "letting go drops it");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Extinguisher_TakenWithTheRay_PulledIn_IsHeldByItsHandle()
        {
            yield return LoadLab();
            var co2 = Object.FindObjectsByType<FireExtinguisher>(FindObjectsSortMode.None).First(e => e.Type == ExtinguisherType.CO2);
            var grab = co2.GetComponent<XRGrabInteractable>();
            var mount = co2.GetComponent<ExtinguisherMount>();
            var hand = RightHand();
            // a spot 1.3 m away from which the ray reaches the bottle
            Vector3 body = grab.colliders.First(c => !c.isTrigger).bounds.center;
            Vector3 at = default;
            bool found = false;
            for (int a = 0; a < 360 && !found; a += 30)
            {
                Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                at = new Vector3(body.x, 1.2f, body.z) + d * 1.3f;
                if (Physics.CheckSphere(at, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                found = Physics.Raycast(at, body - at, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(co2.transform);
            }
            Assert.IsTrue(found, "a free spot in front of the bottle");
            yield return StandAt(new Vector3(at.x, 1.6f, at.z) + Flat(at - body) * 0.3f, body);
            yield return Aim(hand, at, body);
            Assert.IsTrue(grab.isHovered, "the ray marks the bottle");
            Xr.Grip(Hand.Right, true);
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(grab.isSelected, "taken with the ray");
            yield return Xr.MoveHand(Hand.Right, at + Vector3.up * 0.25f, _rot, 0.8f);
            yield return Xr.Wait(0.4f);
            Assert.IsTrue(mount == null || !mount.IsMounted, "lifted off its hook");
            Vector3 origin = Xr.Origin.transform.position;
            Xr.Thumbstick(Hand.Right, new Vector2(0f, -1f));
            for (float t = 0f; t < 6f && hand.selectionRegion.Value == NearFarInteractor.Region.Far; t += Time.deltaTime) yield return null;
            Xr.Thumbstick(Hand.Right, Vector2.zero);
            yield return Xr.Wait(1.2f);
            float gap = Vector3.Distance(grab.GetAttachTransform(hand).position, hand.GetAttachTransform(grab).position);
            Debug.Log($"[RayGrab] region {hand.selectionRegion.Value}, handle to hand {gap * 100f:F1} cm, dynamic {grab.useDynamicAttach}, learner moved {Vector3.Distance(origin, Xr.Origin.transform.position) * 100f:F0} cm");
            Shot("ray_bottle_in_hand");
            Assert.IsTrue(grab.isSelected, "still held");
            Assert.IsFalse(grab.useDynamicAttach, "held like a bottle taken by hand");
            Assert.Less(gap, 0.08f, "its handle is in the hand");
        }
    }
}
