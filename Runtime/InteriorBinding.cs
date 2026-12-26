using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Effects;
using GHPC.Equipment;
using GHPC.Utility;
using GHPC.Weaponry;
using GHPC.Weapons;
using GHPC.PhysicsHelpers;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using DC = GHPC.Equipment.DestructibleComponent;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        static readonly FieldInfo UnitField = AccessTools.Field(typeof(DC), "<Unit>k__BackingField");
        readonly List<Channel> channels = new List<Channel>();
        readonly List<Action> cleanup = new List<Action>();
        bool bound, failed, roofBound;
        internal bool Failed => failed;
        int frames;
        float roofCheck;

        // All physical surfaces are built in variant art space on the independent
        // raycast holders. LiveRound follows Parent once to the game's real
        // subsystem. No second damage pass or scripted destruction.
        sealed class Channel
        {
            internal Collider hit;
            internal DC link, target;
            internal UniformArmor lining;
            internal Unit unit;
            internal bool stock;
            Collider original;
            Unit originalUnit;
            bool primary;

            internal void Disconnect()
            {
                if (target)
                {
                    if (link)
                        target.Children?.Remove(link);
                    if (primary && target.ComponentCollision == hit)
                        target.ComponentCollision = original;
                    if (stock && target.Unit == unit)
                        UnitField.SetValue(target, originalUnit);
                }
                if (link)
                    DamageParent.SetValue(link, null);
                target = null;
                if (stock && hit)
                    hit.enabled = false;
            }
            internal void Connect(DC value, bool ownCollision = true)
            {
                Disconnect();
                if (!value)
                    return;
                if (value.Unit && value.Unit != unit)
                    throw new InvalidDataException("Foreign hit state " + value.name);
                target = value;
                originalUnit = target.Unit;
                if (!target.Unit)
                    UnitField.SetValue(target, unit);
                original = target.ComponentCollision;
                primary = ownCollision;
                if (primary)
                    target.ComponentCollision = hit;
                if (target.Children == null)
                    DamageChildren.SetValue(target, new List<DC>());
                DamageParent.SetValue(link, target);
                // Start adds a link once, after Awake. Stock connections can
                // change many times after Start. Avoid stale pooled references.
                if (stock && link.isActiveAndEnabled && link.ComponentCollision != null && !target.Children.Contains(link))
                    target.Children.Add(link);
                link.SetName(unit.FriendlyName + " " + value.Name);
                if (lining)
                {
                    var profile = target.GetComponent<UniformArmor>();
                    if (profile)
                    {
                        lining.PrimarySabotRha = profile.SabotRha;
                        lining.PrimaryHeatRha = profile.HeatRha;
                        lining.AngleMatters = profile.AngleMatters;
                    }
                    lining.SetName(link.Name);
                    lining.Unit = unit;
                }
                hit.enabled = true;
            }
        }
        Transform InteriorParent(Transform reference)
        {
            var holder = GetHolder(reference);
            if (!holder.root.activeSelf)
                holder.root.SetActive(true);
            return holder.root.transform;
        }
        GameObject Location(Transform parent, string name)
        {
            var go = new GameObject(view.Rig.Variant.Key + "_Inside_" + name) { layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY, tag = "Penetrable" };
            go.transform.SetParent(InteriorParent(parent), false);
            return go;
        }
        DC Health(Collider c)
        {
            var value = c.gameObject.AddComponent<DC>();
            DamageChildren.SetValue(value, new List<DC>());
            UnitField.SetValue(value, owner);
            value.SetName(c.name.Replace(view.Rig.Variant.Key + "_Inside_", ""));
            return value;
        }
        Channel NewChannel(Collider hit, bool stock = false)
        {
            var zone = new Channel { unit = owner, hit = hit, link = Health(hit), stock = stock };
            channels.Add(zone);
            custom.Add(hit);
            if (stock)
            {
                hit.enabled = false;
                zone.lining = hit.gameObject.AddComponent<UniformArmor>();
                zone.lining.Unit = owner;
            }
            return zone;
        }
        Channel Connect(Collider hit, DC target, bool primary = true)
        {
            if (!target)
                throw new InvalidDataException("No health state for " + hit.name);
            var zone = NewChannel(hit);
            if (!hit.GetComponent<UniformArmor>() && target.GetComponent<UniformArmor>())
                zone.lining = hit.gameObject.AddComponent<UniformArmor>();
            zone.Connect(target, primary);
            return zone;
        }
        Mesh Section(string name, Vector3[] v, IList<int> raw)
        {
            var indices = new int[raw.Count];
            var vertices = new List<Vector3>();
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < indices.Length; i++)
            {
                int old = raw[i];
                if (!remap.TryGetValue(old, out int index))
                {
                    remap[old] = index = vertices.Count;
                    vertices.Add(v[old]);
                }
                indices[i] = index;
            }
            var mesh = new Mesh { name = name + " (Trio hit)" };
            generated.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            return mesh;
        }
        MeshCollider Shape(MeshFilter art)
        {
            var obj = Location(art.transform.parent, art.name);
            obj.transform.localPosition = art.transform.localPosition;
            obj.transform.localRotation = art.transform.localRotation;
            obj.transform.localScale = art.transform.localScale;
            var c = obj.AddComponent<MeshCollider>();
            c.sharedMesh = view.Query[art.name];
            return c;
        }
        Channel MeshZone(MeshFilter art, bool stock) => NewChannel(Shape(art), stock);
        DC Independent(string key)
        {
            var hit = Shape(view.InteriorArt[key + "_xray"]);
            custom.Add(hit);
            cleanup.Add(() => custom.Remove(hit));
            var value = Health(hit);
            value.ComponentCollision = hit;
            return value;
        }
        void InstallGear(Dictionary<string, DC> equipment)
        {
            bool m = view.Rig.Variant.Is62;
            void Bind(string part, string key, bool primary = true)
            {
                if (!view.InteriorArt.TryGetValue(part + "_xray", out var art))
                    return;
                if (!equipment.TryGetValue(key, out var hp))
                    throw new InvalidDataException("Missing system " + key);
                Connect(Shape(art), hp, primary);
            }
            Bind("engine", "Engine");
            Bind("radiator", "Radiator");
            Bind("transmission", "Transmission.001");
            Bind("cannon_breech", m ? "gun breech" : "Breech block");
            Bind("gun_barrel_02", "PKT");
            Bind("drive_turret_h", m ? "traversing gear" : "Turret Drive");
            Bind("drive_turret_v", m ? "manual elevation" : "vertical drive");
            Bind("optic_gun", m ? "Optic" : "gunner sight");
            Bind("optic_turret_08", m ? "Optic" : "gunner sight", !m);
            if (equipment.TryGetValue(m ? "IR spotlight" : "LP_IRlamp.001", out var spotlight))
                Connect(shells["Searchlight"], spotlight);
            Connect(shells["Barrel"], equipment[m ? "barrel" : "gun barrel"]);
            Connect(shells["Left track"], equipment[m ? "track_L_armour" : "tracks_R.002"]);
            Connect(shells["Right track"], equipment[m ? "track_R_armour" : "tracks_R.001"]);
            if (view.Rig.Variant.HasAPS)
                BindAps();
        }
        void Roof()
        {
            if (roofBound || Time.unscaledTime < roofCheck)
                return;
            roofCheck = Time.unscaledTime + .2f;
            foreach (var w in owner.WeaponsManager.Weapons)
            {
                if (w.Role != WeaponSystemRole.RoofGun || !w.Weapon || !w.Weapon.BarrelHitZone)
                    continue;
                Connect(Shape(view.InteriorArt["gun_barrel_01_xray"]), w.Weapon.BarrelHitZone);
                roofBound = true;
                MelonLogger.Msg("[" + view.Rig.Variant.Key + "] [Interior] DShKM linked");
                break;
            }
        }
        internal void StepInterior(NativeHitMask mask)
        {
            if (failed)
                return;
            try
            {
                if (!bound)
                {
                    // The game moves the crew and equipment out of the vehicle
                    // hierarchy at startup. Resolve through this instance's groups.
                    if (++frames < 3)
                        return;
                    var groups = mask.Groups.Where(g => g).ToArray();
                    var own = groups.FirstOrDefault(g => g.gameObject == owner.gameObject);
                    if (!own || groups.Length < 4)
                    {
                        if (frames < 180)
                            return;
                        throw new InvalidDataException("Missing crew groups");
                    }
                    var cells = groups.SelectMany(g => mask.Members(g)).Where(c => c).Distinct().ToArray();
                    var gear = cells.Select(c => c.GetComponent<DC>()).Where(d => d && d.Unit == owner)
                        .GroupBy(d => d.name).ToDictionary(g => g.Key, g => g.First());
                    if (!gear.ContainsKey("Engine") && frames < 180)
                        return;
                    magazine = owner.GetComponent<MainMagazine>();
                    if (!magazine || !magazine.Gun)
                        throw new InvalidDataException("magazine entry");

                    InstallGear(gear);
                    BindCrew(mask, groups);
                    BindCompartments(cells);
                    BindSeats();
                    bound = true;
                    MelonLogger.Msg("[" + view.Rig.Variant.Key + "] [Interior] crew=4 zones=" + crewCount + " gear=" + gear.Count +
                        " compartments=" + volumes.Count + " seats=" + seats.Count + " occupied=" + seats.Count(x => x.round.target));
                }
                Roof();
                system?.Sync();

                EndReview();
                foreach (var seat in seats)
                    seat.Align();
                foreach (var v in volumes)
                    v.Pose();
            }
            catch (Exception ex)
            {
                failed = true;
                MelonLogger.Error("[" + view.Rig.Variant.Key + "] [Interior] " + ex);
            }
        }
        void ReleaseInterior()
        {
            ReleaseSeats();
            ReleaseAps();
            foreach (var ch in channels)
            {
                custom.Remove(ch.hit);
                ch.Disconnect();
            }
            channels.Clear();
            foreach (var f in cleanup)
                f();
            cleanup.Clear();
            foreach (var v in volumes)
            {
                custom.Remove(v.collider);
                v.Release();
            }
            volumes.Clear();
        }
    }
}
