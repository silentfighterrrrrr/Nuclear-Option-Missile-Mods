using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Manta09.Runtime
{
    internal static class MantaWarhead
    {
        private static readonly FieldInfo Warhead = AccessTools.Field(typeof(Missile), "warhead");
        private static readonly MethodInfo Clone = AccessTools.Method(typeof(object), "MemberwiseClone");
        private static readonly FieldInfo[] Surfaces = Warhead == null ? Array.Empty<FieldInfo>() :
            new[] { "terrainEffect", "armorEffect", "airEffect", "underwaterEffect" }
                .Select(name => AccessTools.Field(Warhead.FieldType, name)).ToArray();

        internal static bool Install(Encyclopedia catalog, Missile missile)
        {
            if (Warhead == null || Clone == null || Surfaces.Any(field => field == null))
                return false;
            var original = Warhead.GetValue(missile);
            if (original == null)
                return false;

            var donorWarheads = catalog.missiles.Where(item => item != null && item.unitPrefab != null)
                .Select(item => item.unitPrefab.GetComponent<Missile>())
                .Where(component => component != null)
                .Select(component => Warhead.GetValue(component))
                .Where(warhead => warhead != null)
                .ToArray();
            var fallback = donorWarheads.SelectMany(warhead => Surfaces.Select(field => Effect(field, warhead)))
                .FirstOrDefault(IsShockwave);
            if (fallback == null)
                return false;

            var ownWarhead = Clone.Invoke(original, null);
            foreach (var surface in Surfaces)
            {
                var effect = donorWarheads.Select(warhead => Effect(surface, warhead)).FirstOrDefault(IsShockwave);
                surface.SetValue(ownWarhead, effect != null ? effect : fallback);
            }
            Warhead.SetValue(missile, ownWarhead);
            return true;
        }

        internal static bool HasShockwave(Missile missile)
        {
            var warhead = Warhead?.GetValue(missile);
            return warhead != null && Surfaces.Length > 0 &&
                Surfaces.All(field => field != null && IsShockwave(Effect(field, warhead)));
        }

        private static GameObject Effect(FieldInfo field, object warhead) => field.GetValue(warhead) as GameObject;

        private static bool IsShockwave(GameObject effect) =>
            effect != null && effect.GetComponentInChildren<Shockwave>() != null;
    }
}
