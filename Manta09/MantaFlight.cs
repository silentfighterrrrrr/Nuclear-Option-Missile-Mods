using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Manta09.Runtime
{
    internal static class MantaFlight
    {
        private const string MissileKey = "manta09_missile";
        private const float JamRadius = 1250f;
        private static readonly FieldInfo Blast = AccessTools.Field(typeof(Missile), "blastYield");
        private static readonly FieldInfo Pierce = AccessTools.Field(typeof(Missile), "pierceDamage");
        private static readonly HashSet<Missile> Active = new HashSet<Missile>();

        internal static void Begin(Missile missile, ManualLogSource logger, bool splitChild)
        {
            Active.Add(missile);
            if (MantaWarhead.HasShockwave(missile))
                Blast?.SetValue(missile, 28000f);
            else
                BoostDamage(Blast, missile, 1f, 130f);
            BoostDamage(Pierce, missile, 6f, 8000f);
            if (!splitChild)
                missile.gameObject.AddComponent<MantaShipJammer>().Initialize(missile, logger);
        }

        private static void BoostDamage(FieldInfo field, Missile missile, float scale, float minimum)
        {
            if (field != null)
                field.SetValue(missile, Mathf.Max((float)field.GetValue(missile) * scale, minimum));
        }

        private static bool IsManta(Missile missile) =>
            missile.definition != null && missile.definition.jsonKey == MissileKey;

        [HarmonyPatch(typeof(Missile), "TakeDamage")]
        private static class IncomingDamage
        {
            private static bool Prefix(Missile __instance) => !IsManta(__instance);
        }

        [HarmonyPatch(typeof(Missile), "ApplyDamage")]
        private static class DirectDamage
        {
            private static bool Prefix(Missile __instance) => !IsManta(__instance);
        }

        [HarmonyPatch(typeof(Radar), "IsJammed")]
        private static class JamNearbyRadars
        {
            private static void Postfix(Radar __instance, ref bool __result)
            {
                if (__result || Active.Count == 0)
                    return;
                var point = __instance.transform.position;
                foreach (var missile in Active)
                {
                    if (missile != null && (missile.transform.position - point).sqrMagnitude < JamRadius * JamRadius)
                    {
                        __result = true;
                        return;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Unit), "OnDestroy")]
        private static class FlightCleanup
        {
            private static void Prefix(Unit __instance)
            {
                if (__instance is Missile missile)
                    Active.Remove(missile);
            }
        }
    }

    public sealed class MantaShipJammer : MonoBehaviour
    {
        private const float ShipJamRadius = 3500f;
        private const float PulseInterval = 0.2f;
        private readonly HashSet<Ship> reported = new HashSet<Ship>();
        private Ship[] ships = System.Array.Empty<Ship>();
        private Missile missile;
        private ManualLogSource logger;
        private float nextScan;
        private float nextPulse;

        internal void Initialize(Missile source, ManualLogSource log)
        {
            missile = source;
            logger = log;
        }

        private void FixedUpdate()
        {
            if (missile == null || !missile.IsServer || Time.time < nextPulse)
                return;

            var source = missile.owner;
            if (source == null || source.NetworkHQ == null)
                return;

            nextPulse = Time.time + PulseInterval;
            if (Time.time >= nextScan)
            {
                ships = FindObjectsOfType<Ship>();
                nextScan = Time.time + 1f;
            }

            var args = new Unit.JamEventArgs { jammingUnit = source, jamAmount = 2f };
            foreach (var ship in ships)
            {
                if (ship == null || ship.NetworkHQ == null || ship.NetworkHQ == source.NetworkHQ ||
                    (ship.transform.position - transform.position).sqrMagnitude > ShipJamRadius * ShipJamRadius)
                    continue;

                ship.Jam(args);
                if (reported.Add(ship))
                    logger.LogInfo("Manta-09 sent a radar-jam pulse to " + ship.name);
            }
        }
    }
}
