using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Manta09.Runtime
{
    internal static class MantaSystems
    {
        private static readonly FieldInfo SeekerField = AccessTools.Field(typeof(Missile), "seeker");
        private static readonly FieldInfo SeekerMissileField = AccessTools.Field(typeof(MissileSeeker), "missile");
        private static readonly FieldInfo FlarePrefabField = AccessTools.Field(typeof(FlareEjector), "flarePrefab");

        private static GameObject flarePrefab;

        internal static void Install(Encyclopedia catalog, GameObject missileObject, GameObject aircraftPrefab)
        {
            var radarDonor = catalog.missiles.Where(item => item != null && item.unitPrefab != null)
                .Select(item => item.unitPrefab.GetComponent<ARHSeeker>())
                .FirstOrDefault(seeker => seeker != null);
            if (radarDonor == null)
                throw new InvalidOperationException("Manta-09 could not find a stock ARH seeker.");

            flarePrefab = FindFlare(aircraftPrefab) ?? catalog.aircraft
                .Where(item => item != null && item.unitPrefab != null)
                .Select(item => FindFlare(item.unitPrefab))
                .FirstOrDefault(prefab => prefab != null) ?? catalog.weaponMounts
                .Where(item => item != null && item.prefab != null)
                .Select(item => FindFlare(item.prefab))
                .FirstOrDefault(prefab => prefab != null);
            if (flarePrefab == null)
                throw new InvalidOperationException("Manta-09 could not find a stock IR flare prefab.");

            var missile = missileObject.GetComponent<Missile>();
            var previous = missileObject.GetComponent<MissileSeeker>();
            if (previous == null || SeekerField == null || SeekerMissileField == null)
                throw new InvalidOperationException("Manta-09 could not bind the ARH seeker.");

            var proximityFuse = previous.proximityFuse;
            Object.DestroyImmediate(previous);
            var seekerComponent = missileObject.AddComponent<ARHSeeker>();
            foreach (var field in typeof(ARHSeeker).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (field.DeclaringType != typeof(ARHSeeker) || !field.IsDefined(typeof(SerializeField), false))
                    continue;
                var value = field.GetValue(radarDonor);
                if (value is JinkEvasion)
                    value = JsonUtility.FromJson(JsonUtility.ToJson(value), field.FieldType);
                field.SetValue(seekerComponent, value);
            }
            seekerComponent.proximityFuse = proximityFuse;
            seekerComponent.triggerMissileWarning = true;
            SeekerMissileField.SetValue(seekerComponent, missile);
            SeekerField.SetValue(missile, seekerComponent);
        }

        internal static void StartFlares(Missile missile)
        {
            if (flarePrefab != null)
                missile.gameObject.AddComponent<MantaFlareBurst>().Initialize(missile, flarePrefab);
        }

        private static GameObject FindFlare(GameObject aircraft)
        {
            return aircraft.GetComponentsInChildren<FlareEjector>(true)
                .Select(ejector => FlarePrefabField?.GetValue(ejector) as GameObject)
                .FirstOrDefault(prefab => prefab != null && prefab.GetComponent<IRFlare>() != null);
        }
    }

    public sealed class MantaFlareBurst : MonoBehaviour
    {
        private static readonly FieldInfo SourceField = AccessTools.Field(typeof(IRFlare), "IR");
        private Missile missile;
        private GameObject prefab;
        private float nextFlare;
        private int remaining = 4;

        internal void Initialize(Missile vehicle, GameObject flarePrefab)
        {
            missile = vehicle;
            prefab = flarePrefab;
            nextFlare = Time.time + 0.8f;
        }

        private void FixedUpdate()
        {
            if (missile == null || prefab == null || remaining == 0 || Time.time < nextFlare ||
                !(missile.owner is Aircraft aircraft))
                return;
            var body = missile.GetComponent<Rigidbody>();
            if (body == null)
                return;

            var side = (remaining % 2 == 0) ? 1f : -1f;
            var velocity = body.velocity * 0.4f + transform.right * (18f * side) - transform.up * 7f;
            var flare = Instantiate(prefab, transform.position, transform.rotation).GetComponent<IRFlare>();
            flare.LaunchFlare(aircraft, transform, velocity);
            if (SourceField?.GetValue(flare) is IRSource source)
            {
                aircraft.RemoveIRSource(source);
                missile.AddIRSource(source);
                flare.gameObject.AddComponent<MantaFlareSource>().Initialize(missile, source);
            }
            remaining--;
            nextFlare = Time.time + 0.22f;
        }
    }

    public sealed class MantaFlareSource : MonoBehaviour
    {
        private Missile missile;
        private IRSource source;

        internal void Initialize(Missile owner, IRSource emittedSource)
        {
            missile = owner;
            source = emittedSource;
        }

        private void OnDestroy()
        {
            if (missile != null && source != null)
                missile.RemoveIRSource(source);
        }
    }
}
