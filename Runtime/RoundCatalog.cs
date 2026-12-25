using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Mission;
using UnityEngine.AddressableAssets;
using System.Collections.Generic;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;

namespace Kare.Trio
{
    internal static class RoundCatalog
    {
        static readonly MethodInfo copy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo radius = typeof(AmmoType).GetField("_radius", BindingFlags.Instance | BindingFlags.NonPublic);
        // Missions without Soviet missile tanks may never load their ammo lists.
        // Only request missing codices from game ammo bundles. Do not instantiate
        // extra vehicles or depend on another mod owning those references.
        static readonly Dictionary<string, AssetReference> sources = new Dictionary<string, AssetReference>();
        internal static void Release()
        {
            foreach (var reference in sources.Values)
                if (reference.IsValid())
                    reference.ReleaseAsset();
            sources.Clear();
        }
        static ILookup<string, AmmoCodexScriptable> Templates() => Resources.FindObjectsOfTypeAll<AmmoCodexScriptable>()
            .Where(c => c && c.AmmoType != null && c.AmmoType.VisualModel && c.AmmoType.ShotVisual)
            .OrderByDescending(c => c.AmmoType.CachedIndex > 0)
            .ThenByDescending(c => c.GetInstanceID() > 0)
            .ThenBy(c => c.GetInstanceID())
            .ToLookup(c => c.name, StringComparer.OrdinalIgnoreCase);
        static void LoadList(string key)
        {
            if (sources.ContainsKey(key))
                return;
            var raw = Resources.FindObjectsOfTypeAll<UnitPrefabLookupScriptable>()
                .Where(t => t && t.AllUnits != null).SelectMany(t => t.AllUnits)
                .FirstOrDefault(m => m?.Name == key)?.BaseAmmoClipsReference;
            if (raw == null || string.IsNullOrEmpty(raw.AssetGUID))
                return;
            var handle = new AssetReference(raw.AssetGUID) { SubObjectName = raw.SubObjectName };
            try
            {
                var list = handle.LoadAssetAsync<VehicleAmmoListScriptable>().WaitForCompletion();
                if (list)
                {
                    sources.Add(key, handle);
                    return;
                }
            }
            catch (Exception e) { MelonLoader.MelonLogger.Warning("[Trio] ammo assets " + key + " " + e.Message); }
            if (handle.IsValid())
                handle.ReleaseAsset();
        }
        internal static AmmoClipCodexScriptable[] Create(string[] ids, LoadoutManager manager, string vehicleKey)
        {
            // Scene bundles and runtime clones can all have the original codex
            // name. Some clones have lost both cached impact references (index 0).
            // Prefer initialized assets and the game's own earlier loaded copy.
            // Never take a variant supplied under the same name by a different mod.
            var all = Templates();
            AmmoType Find(string name) => all["ammo_" + name].FirstOrDefault()?.AmmoType ??
                all.SelectMany(group => group).FirstOrDefault(c => c.AmmoType.Name != null &&
                  c.AmmoType.Name.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase))?.AmmoType;
            AmmoType Source(string id)
            {
                if (id == "9M117")
                    return Find("9M112M") ?? Find("9M112");
                if (id == "3BM25")
                    return Find("3BM20");
                if (id == "3BK17M")
                    return Find("3BK5M");
                if (id == "3D3")
                    return Find("3OF412");
                return Find(id);
            }
            foreach (var key in new[] { "T55A", "T62", "T64B", "T80B", "T64B81" })
            {
                if (ids.All(id => Source(id) != null))
                    break;
                LoadList(key);
                all = Templates();
            }
            var compatibility = manager.LoadedAmmoList.AmmoClips.First(c => c).CompatibleWeaponSystems;
            var model = VehicleVariant.Find(vehicleKey);
            foreach (var id in ids)
                if (Source(id) == null)
                    throw new InvalidOperationException("No in-game cartridge " + id);
            return ids.Select(id =>
            {
                bool missile = id == "9M117";
                var source = Source(id);
                var ammo = (AmmoType)copy.Invoke(source, null);
                // Use the native effects table. Mod-specific balance lives on
                // a private ammo instance, never on the source codex.
                ammo.CachedIndex = source.CachedIndex;
                if (missile)
                {
                    ammo.Name = id + " ATGM";
                    ammo.ShortName = AmmoType.AmmoShortName.Missile;
                    ammo.NoLeadCompensation = true;
                    ammo.VisualModel = Find(model.Is62 ? "3BK15M" : "3BK5M").VisualModel;
                    ammo.RhaPenetration = 550;
                    ammo.Tandem = false;
                    ammo.Caliber = model.Is62 ? 115 : 100;
                    radius.SetValue(ammo, 0f);
                }
                else if (id == "3BM25")
                {
                    ammo.Name = id + " APFSDS-T";
                    ammo.RhaPenetration = 335;
                }
                else if (id == "3BK17M")
                {
                    ammo.Name = id + " HEAT-FS-T";
                    ammo.RhaPenetration = 380;
                }
                else if (id == "3D3")
                {
                    ammo.Name = id + " Smoke";
                    ammo.RhaPenetration = 0;
                    ammo.TntEquivalentKg = 0;
                    ammo.SpallMultiplier = 0;
                    ammo.DoScabEffect = false;
                    ammo.MicroFragScaling = 0;
                    ammo.SphericalSpall = false;
                }
                if (!ammo.ShotVisual || !ammo.VisualModel || (missile && ammo.Guidance == AmmoType.GuidanceType.Unguided))
                    throw new InvalidOperationException("Incomplete game template for " + id);
                var entry = ScriptableObject.CreateInstance<AmmoCodexScriptable>();
                entry.name = vehicleKey + " " + id;
                entry.AmmoType = ammo;
                var clip = ScriptableObject.CreateInstance<AmmoClipCodexScriptable>();
                clip.name = entry.name + " clip";
                clip.CompatibleWeaponSystems = compatibility;
                clip.ClipType = new AmmoType.AmmoClip { Name = ammo.Name, Capacity = 1, MinimalPattern = new[] { entry } };
                BallisticComputerRepository.Instance.RegisterAmmoType(ammo);
                return clip;
            }).ToArray();
        }
    }
}
