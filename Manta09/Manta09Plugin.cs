using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Manta09.Runtime
{
    [BepInPlugin("local.manta09", "Manta-09", "0.1.7")]
    public sealed class Manta09Plugin : BaseUnityPlugin
    {
        private const string MountKey = "manta09_pylon";
        private const string MissileKey = "manta09_missile";
        private const string DisplayName = "Manta-09";
        private const int PrefabHash = 0x34967009;
        
        private static Manta09Plugin instance;
        private static readonly FieldInfo MissileInfoField = AccessTools.Field(typeof(Missile), "info");

        
        private Harmony harmony;
        private GameObject holder;
        private MissileDefinition missileDefinition;
        private WeaponInfo weaponInfo;
        private WeaponMount mount;
        private NetworkIdentity identity;
        private ClientObjectManager client;
        private Encyclopedia catalog;
        private HardpointSet[] stations = Array.Empty<HardpointSet>();
        private bool networkPrefabRegistered;

        private void Awake()
        {
            instance = this;
            harmony = new Harmony(Info.Metadata.GUID);
            harmony.PatchAll(typeof(Manta09Plugin).Assembly);
            Logger.LogInfo("Manta-09 ready for offline Singleplayer and Mission Editor.");
        }

        private void OnDestroy()
        {
            RemoveRegistration();
            if (harmony != null)
                harmony.UnpatchSelf();
            instance = null;
        }

        private void Register(NetworkManagerNuclearOption manager)
        {
            if (mount != null)
                return;

            catalog = Encyclopedia.i;
            var donor = Encyclopedia.WeaponLookup["AGM_heavy_single"];
            var donorMissile = donor.info.weaponPrefab.GetComponent<Missile>();
            var donorDefinition = donorMissile.definition as MissileDefinition;
            var aircraft = catalog.aircraft.FirstOrDefault(candidate => candidate != null &&
                (candidate.unitName.IndexOf("Brawler", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 candidate.unitName.IndexOf("A-19", StringComparison.OrdinalIgnoreCase) >= 0));
            if (donorDefinition == null || aircraft == null)
                throw new InvalidOperationException("AGM-68 or A-19 definition was not found.");

            var managerPrefab = aircraft.unitPrefab.GetComponent<Aircraft>().weaponManager;
            stations = managerPrefab.hardpointSets.Where(station => station != null &&
                station.weaponOptions != null && station.weaponOptions.Any(option => option != null &&
                    !option.missileBay && option.info == donor.info)).ToArray();
            if (stations.Length == 0)
                throw new InvalidOperationException("The A-19 has no compatible external station.");
            if (Encyclopedia.WeaponLookup.ContainsKey(MountKey) || Encyclopedia.Lookup.ContainsKey(MissileKey))
                throw new InvalidOperationException("A Manta-09 catalog key is already in use.");

            client = manager.ClientObjectManager;
            if (client.spawnPrefabs.Any(prefab => prefab != null && prefab.PrefabHash == PrefabHash) ||
                client.spawnableObjects.ContainsKey((ulong)PrefabHash))
                throw new InvalidOperationException("The Manta-09 network prefab hash is already in use.");

            holder = new GameObject("Manta-09 Prefabs");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);

            weaponInfo = Instantiate(donor.info);
            weaponInfo.name = DisplayName;
            weaponInfo.weaponName = DisplayName;
            weaponInfo.shortName = "M09";
            weaponInfo.description = "High-speed cruise missile for heavy surface targets.";

            var flying = Instantiate(donor.info.weaponPrefab, holder.transform, false);
            flying.name = "Manta09_Flying";
            ReplaceVisual(flying, "Manta09_Flying");
            identity = flying.GetComponent<NetworkIdentity>();
            identity.PrefabHash = PrefabHash;
            missileDefinition = Instantiate(donorDefinition);
            missileDefinition.name = MissileKey;
            missileDefinition.jsonKey = MissileKey;
            missileDefinition.unitName = DisplayName;
            missileDefinition.unitPrefab = flying;
            var missile = flying.GetComponent<Missile>();
            missile.definition = missileDefinition;
            MissileInfoField.SetValue(missile, weaponInfo);
            MantaSystems.Install(catalog, flying, aircraft.unitPrefab);
            if (!MantaWarhead.Install(catalog, missile))
                Logger.LogWarning("Manta-09: no compatible stock shockwave effect was found; using the normal impact effect.");
            weaponInfo.weaponPrefab = flying;
            weaponInfo.blastDamage *= 7f;
            weaponInfo.pierceDamage *= 6f;

            var mounted = Instantiate(donor.prefab, holder.transform, false);
            mounted.name = "Manta09_Mounted";
            ReplaceVisual(mounted, "Manta09_Mounted");
            var rails = mounted.GetComponentsInChildren<MountedMissile>(true);
            if (rails.Length != 1)
                throw new InvalidOperationException("The source mount does not contain one missile rail.");
            rails[0].info = weaponInfo;
            mount = Instantiate(donor);
            mount.name = MountKey;
            mount.jsonKey = MountKey;
            mount.info = weaponInfo;
            mount.mountName = DisplayName;
            mount.prefab = mounted;
            mount.Initialize();

            missileDefinition.CacheMass();
            AddDefinition(missileDefinition);
            AddDefinition(mount);
            catalog.missiles.Add(missileDefinition);
            catalog.weaponMounts.Add(mount);
            Encyclopedia.Lookup.Add(MissileKey, missileDefinition);
            Encyclopedia.WeaponLookup.Add(MountKey, mount);
            client.RegisterPrefab(identity);
            networkPrefabRegistered = true;
            foreach (var station in stations)
                station.weaponOptions.Add(mount);

            Logger.LogInfo("Registered Manta-09 (ARH, flares and jammer) for " + aircraft.unitName +
                " on " + stations.Length + " external stations.");
        }

        private void AddDefinition(INetworkDefinition definition)
        {
            definition.LookupIndex = catalog.IndexLookup.Count;
            catalog.IndexLookup.Add(definition);
        }

        private void ReplaceVisual(GameObject target, string visualName)
        {
            foreach (var existing in target.GetComponentsInChildren<MeshRenderer>(true))
                existing.enabled = false;
            MantaVisual.Attach(target, visualName.EndsWith("_Flying", StringComparison.Ordinal));
        }
        private void RemoveRegistration()
        {
            if (mount != null)
                foreach (var station in stations)
                    station.weaponOptions.Remove(mount);
            stations = Array.Empty<HardpointSet>();

            if (networkPrefabRegistered && client != null && identity != null)
                client.UnregisterPrefab(identity);
            networkPrefabRegistered = false;

            if (catalog != null && mount != null)
            {
                catalog.weaponMounts.Remove(mount);
                if (Encyclopedia.WeaponLookup.TryGetValue(MountKey, out var registered) && registered == mount)
                    Encyclopedia.WeaponLookup.Remove(MountKey);
                RemoveIndex(mount);
            }
            if (catalog != null && missileDefinition != null)
            {
                catalog.missiles.Remove(missileDefinition);
                var masses = AccessTools.Field(typeof(Encyclopedia), "massLookup")?.GetValue(catalog) as System.Collections.IDictionary;
                masses?.Remove(missileDefinition);
                if (Encyclopedia.Lookup.TryGetValue(MissileKey, out var registered) && registered == missileDefinition)
                    Encyclopedia.Lookup.Remove(MissileKey);
                RemoveIndex(missileDefinition);
            }

            if (holder != null) Object.Destroy(holder);
            if (missileDefinition != null) Object.Destroy(missileDefinition);
            if (mount != null) Object.Destroy(mount);
            if (weaponInfo != null) Object.Destroy(weaponInfo);
            holder = null;
            missileDefinition = null;
            mount = null;
            weaponInfo = null;
        }

        private void RemoveIndex(INetworkDefinition definition)
        {
            var indices = catalog.IndexLookup;
            var slot = definition.LookupIndex;
            if (!slot.HasValue || slot.Value < 0 || slot.Value >= indices.Count ||
                !ReferenceEquals(indices[slot.Value], definition))
                return;

            indices[slot.Value] = null;
            while (indices.Count > 0 && ReferenceEquals(indices[indices.Count - 1], null))
                indices.RemoveAt(indices.Count - 1);
            definition.LookupIndex = null;
        }

        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "StartHostAsync")]
        private static class OfflineMission
        {
            private static void Prefix(NetworkManagerNuclearOption __instance, HostOptions __0)
            {
                if (__0.SocketType != SocketType.Offline ||
                    (__0.GameState != GameState.SinglePlayer && __0.GameState != GameState.Editor))
                {
                    instance.RemoveRegistration();
                    return;
                }

                try { instance.Register(__instance); }
                catch (Exception error)
                {
                    instance.RemoveRegistration();
                    instance.Logger.LogError("Manta-09 registration failed: " + error);
                }
            }
        }

        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "StartClient")]
        private static class OnlineClient
        {
            private static void Prefix() => instance.RemoveRegistration();
        }

        [HarmonyPatch(typeof(Missile), "OnStartServer")]
        private static class LaunchCheck
        {
            private static void Postfix(Missile __instance)
            {
                if (__instance.definition != null && __instance.definition.jsonKey == MissileKey)
                {
                    var splitChild = MantaSplit.IsSpawningChild;
                    MantaFlight.Begin(__instance, instance.Logger, splitChild);
                    if (!splitChild)
                    {
                        MantaSystems.StartFlares(__instance);
                        __instance.gameObject.AddComponent<MantaSplit>().Initialize(__instance, instance.Logger);
                    }
                    instance.Logger.LogInfo("Manta-09 launched with seeker: " + __instance.GetSeekerType());
                }
            }
        }
    }
}

