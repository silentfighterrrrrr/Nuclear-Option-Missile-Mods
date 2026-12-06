using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Manta09.Runtime
{
    public sealed class MantaSplit : MonoBehaviour
    {
        private const float SplitRange = 1800f;
        private static readonly FieldInfo TargetField = AccessTools.Field(typeof(Missile), "target");
        private static readonly FieldInfo BlastField = AccessTools.Field(typeof(Missile), "blastYield");
        private static readonly FieldInfo PierceField = AccessTools.Field(typeof(Missile), "pierceDamage");
        internal static bool IsSpawningChild { get; private set; }

        private Missile missile;
        private ManualLogSource logger;
        private bool split;

        internal void Initialize(Missile source, ManualLogSource log)
        {
            missile = source;
            logger = log;
        }

        private void FixedUpdate()
        {
            if (split || missile == null || !missile.IsServer || missile.timeSinceSpawn < 0.65f)
                return;

            var target = TargetField?.GetValue(missile) as Ship;
            if (target == null || (target.transform.position - transform.position).sqrMagnitude > SplitRange * SplitRange)
                return;

            var owner = missile.owner;
            var spawner = Spawner.i;
            var body = GetComponent<Rigidbody>();
            var prefab = missile.definition?.unitPrefab;
            var objects = missile.Identity.ServerObjectManager;
            if (owner == null || spawner == null || body == null || prefab == null || objects == null)
                return;

            split = true;
            var velocity = body.velocity;
            var heading = velocity.sqrMagnitude > 1f ? velocity.normalized : transform.forward;
            var rotation = Quaternion.LookRotation(heading, Vector3.up);
            var right = rotation * Vector3.right;
            var children = new List<Missile>(3);
            IsSpawningChild = true;
            try
            {
                foreach (var side in new[] { -1f, 0f, 1f })
                {
                    var separation = right * (8f * side);
                    var child = spawner.SpawnMissile(prefab, body.position + heading * 4f + separation, rotation,
                        velocity + separation, owner, target);
                    if (child == null)
                        throw new InvalidOperationException("The game did not spawn all three rounds.");
                    children.Add(child);

                    var nestedSplit = child.GetComponent<MantaSplit>();
                    if (nestedSplit != null)
                        nestedSplit.split = true;
                    child.gameObject.AddComponent<MantaChildGuidance>().Assign(target);
                    var visual = child.transform.Find("Manta-09 visual");
                    if (visual != null)
                        visual.localScale *= 0.62f;
                    BoostImpact(child);
                }
            }
            catch (Exception error)
            {
                foreach (var child in children)
                    if (child != null)
                        objects.Destroy(child.gameObject, true);
                logger.LogError("Manta-09 naval split failed: " + error);
                return;
            }
            finally
            {
                IsSpawningChild = false;
            }

            try { MantaVisual.BreakApart(body.position, rotation, velocity); }
            catch (Exception error) { logger.LogWarning("Manta-09 breakup effect: " + error.Message); }

            objects.Destroy(missile.gameObject, true);
            logger.LogInfo("Manta-09 naval split: three guided rounds assigned to " + target.name + "; parent despawned.");
        }

        private static void BoostImpact(Missile round)
        {
            if (MantaWarhead.HasShockwave(round))
                BlastField?.SetValue(round, 48000f);
            PierceField?.SetValue(round, 24000f);
        }
    }

    public sealed class MantaChildGuidance : MonoBehaviour
    {
        private static readonly FieldInfo ArmDelay = AccessTools.Field(typeof(ARHSeeker), "armDelay");
        private static readonly FieldInfo GuidanceDelay = AccessTools.Field(typeof(ARHSeeker), "guidanceDelay");
        private Ship assignedShip;

        internal void Assign(Ship ship)
        {
            assignedShip = ship;
            var seeker = GetComponent<ARHSeeker>();
            if (seeker == null)
                return;
            ArmDelay?.SetValue(seeker, 0.18f);
            GuidanceDelay?.SetValue(seeker, 0.08f);
        }

        [HarmonyPatch(typeof(Missile), "Steering")]
        private static class InheritedShipTrack
        {
            private static void Prefix(Missile __instance)
            {
                if (__instance.definition == null || __instance.definition.jsonKey != "manta09_missile")
                    return;
                var track = __instance.GetComponent<MantaChildGuidance>();
                if (track == null || track.assignedShip == null)
                    return;

                var ship = track.assignedShip;
                var velocity = ship.rb != null ? ship.rb.velocity : Vector3.zero;
                __instance.SetAimpoint(ship.GlobalPosition(), velocity);
            }
        }
    }
}
