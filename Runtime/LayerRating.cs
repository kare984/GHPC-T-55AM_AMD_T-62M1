using System;
using System.Collections.Generic;
using GHPC;
using LiveRound = GHPC.Weapons.LiveRound;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        enum Zone
        {
            Hull, Left, Right
        }
        enum Kind
        {
            Cover, Backing, Core, Front, Rear, Foundation, Brow, Shield
        }
        sealed class PlateRef
        {
            internal UniformArmor key;
            internal MeshCollider mesh;
            internal Kind type;
            internal Zone zone;
            internal GameHitBinding set;
        }
        readonly List<PlateRef>[] stacks = { new List<PlateRef>(), new List<PlateRef>(), new List<PlateRef>() };
        static readonly Dictionary<UniformArmor, PlateRef> layers = new Dictionary<UniformArmor, PlateRef>();
        static readonly Dictionary<Collider, PlateRef> surfaces = new Dictionary<Collider, PlateRef>();
        static readonly int[] MinimumCore = { 5, 8, 4 };
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Drozd.Install(harmony);
            harmony.Patch(AccessTools.Method(typeof(LiveRound), "penCheck"),
                prefix: new HarmonyMethod(typeof(GameHitBinding), nameof(EnterContact)),
                finalizer: new HarmonyMethod(typeof(GameHitBinding), nameof(LeaveContact)));
            harmony.Patch(AccessTools.Method(typeof(UniformArmor), "GetLosThickness"),
                postfix: new HarmonyMethod(typeof(GameHitBinding), nameof(RateStack)));
        }
        void AddLayer(MeshCollider c, Zone z, Kind k)
        {
            var p = new PlateRef { key = c.GetComponent<UniformArmor>(), mesh = c, type = k, zone = z, set = this };
            stacks[(int)z].Add(p);
            layers.Add(p.key, p);
            surfaces.Add(c, p);
        }
        void ReleaseLayers()
        {
            foreach (var list in stacks)
                foreach (var entry in list)
                {
                    if (!ReferenceEquals(entry.key, null))
                        layers.Remove(entry.key);
                    if (!ReferenceEquals(entry.mesh, null))
                        surfaces.Remove(entry.mesh);
                }
        }
        void BuildLayers()
        {
            foreach (var pair in view.HitArt)
            {
                string n = pair.Key;
                var a = pair.Value;
                Zone z = n[0] == 'H' ? Zone.Hull : n[1] == 'L' ? Zone.Left : Zone.Right;
                Kind k = z == Zone.Hull ? n == "H01" ? Kind.Cover : n == "H12" ? Kind.Backing : Kind.Core :
                    n.Contains("0A") ? Kind.Front : n.Contains("0B") ? Kind.Rear : n.Contains("0C") ? Kind.Backing : Kind.Core;
                float ke = k == Kind.Backing ? 200 : k == Kind.Cover ? 60 : k == Kind.Core ? 15 : 35;
                var c = Plate("Layer_" + n, a.transform.parent, a.transform.localPosition, Quaternion.identity, view.Query[n], ke, ke, false);
                AddLayer(c, z, k);
            }
        }

        // Prepare a short-lived record for this projectile only. GHPC pools
        // LiveRounds, but creates a fresh ShotInfo each time. Multiple child
        // projectiles and simultaneous hits therefore have independent state.
        // Only the native contact on one of our surfaces may debit a layer.
        internal sealed class Passage
        {
            internal readonly Span hull = new Span(), turret = new Span();
            internal sealed class Span
            {
                internal GameHitBinding vehicle;
                internal Vector3 point, heading;
                internal float backing, front, cover, rear, fill, share;
                internal int samples;
                internal void Begin(GameHitBinding owner, Vector3 touch, Vector3 dir)
                {
                    if (vehicle == owner && (touch - point).sqrMagnitude < 1.21f && Vector3.Dot(heading, dir) > .77f)
                        return;
                    vehicle = owner;
                    point = touch;
                    heading = dir;
                    backing = front = cover = rear = fill = share = 0;
                    samples = 0;
                }
                internal static float Debit(ref float used, float nominal)
                {
                    float amount = Mathf.Max(0, nominal - used);
                    used += amount;
                    return amount;
                }
            }
        }
        // No long lived reference to an old mission through the round pool.
        readonly ConditionalWeakTable<GHPC.Weapons.ShotInfo, Passage> crossings = new ConditionalWeakTable<GHPC.Weapons.ShotInfo, Passage>();
        internal struct Contact
        {
            internal UniformArmor surface;
            internal Passage pass;
        }
        [ThreadStatic] static Contact current;
        static void EnterContact(LiveRound __instance, Collider __0, out Contact __state)
        {
            __state = current;
            current = default;
            if (surfaces.Count == 0 || ReferenceEquals(__0, null) || !surfaces.TryGetValue(__0, out var p))
                return;
            var shot = __instance.ShotInfo;
            if (shot == null)
                return;
            current = new Contact { surface = p.key, pass = p.set.crossings.GetValue(shot, NewPassage) };
        }
        static Passage NewPassage(GHPC.Weapons.ShotInfo shot) => new Passage();
        static void LeaveContact(Contact __state)
        {
            current = __state;
        }

        // Standalone inspectors have no shot: they may ask for an isolated
        // leaf. In combat accept a debit only when its mesh is actually hit.
        static void RateStack(UniformArmor __instance, ResistanceType __0, Vector3 __1, Vector3 __3, bool __5, ref float __result)
        {
            if (__5 || !layers.TryGetValue(__instance, out var p))
                return;
            var pass = ReferenceEquals(current.surface, __instance) ? current.pass : null;
            __result = p.set.Rating(p, __0 == ResistanceType.KE, __1, __3, pass);
        }
        int Leaves(PlateRef part, Vector3 point, Vector3 dir)
        {
            var ray = new Ray(point - dir * 1.1f, dir);
            int count = 0;
            foreach (var other in stacks[(int)part.zone])
            {
                if (other.type != Kind.Core)
                    continue;
                var c = other.mesh;
                if (other == part || c && c.enabled && c.bounds.IntersectRay(ray) && c.Raycast(ray, out var hit, 2.2f))
                    count++;
            }
            return count;
        }
        // The sculpted casing sits almost flush with the outer leaf.
        // A native round can step past the second face in a single update.
        // Use the actual outer leaf on this line as the shared face. The
        // wider unsupported rim keeps just the shell rating.
        float BrowFace(PlateRef part, Vector3 point, Vector3 dir)
        {
            var line = new Ray(point - dir * .5f, dir);
            foreach (var candidate in stacks[(int)part.zone])
            {
                if (candidate.type != Kind.Front)
                    continue;
                var c = candidate.mesh;
                if (c && c.enabled && c.bounds.IntersectRay(line) && c.Raycast(line, out var hit, 1f))
                    return 35;
            }
            return 26;
        }
        float Rating(PlateRef part, bool kinetic, Vector3 point, Vector3 direction, Passage pass)
        {
            bool hull = part.zone == Zone.Hull;
            bool m1 = view.Rig.Variant.Is62;
            var span = pass == null ? null : hull ? pass.hull : pass.turret;
            var dir = direction.normalized;
            if (span != null)
                span.Begin(this, point, dir);
            // The cast shell and its authored backing, and the outer brow
            // and its face plate, can be two representations of one surface.
            // Never discard the first actual contact on a predicted overlap.
            switch (part.type)
            {
                case Kind.Backing:
                case Kind.Foundation:
                case Kind.Shield:
                    float baseValue = part.type == Kind.Backing ? (!hull && m1 ? 210 : 200) : part.key.PrimarySabotRha;
                    return span == null ? baseValue : Passage.Span.Debit(ref span.backing, baseValue);
                case Kind.Cover:
                    return span == null ? 60 : Passage.Span.Debit(ref span.cover, 60);
                case Kind.Brow:
                case Kind.Front:
                    float face = part.type == Kind.Brow ? BrowFace(part, point, dir) : 35;
                    return span == null ? face : Passage.Span.Debit(ref span.front, face);
                case Kind.Rear:
                    return span == null ? 35 : Passage.Span.Debit(ref span.rear, 35);
            }
            if (view.Rig.Variant.HasAPS && !hull)
                return 0;
            float target = hull ? (m1 ? (kinetic ? 450 : 500) : (kinetic ? 410 : 380)) : (m1 ? (kinetic ? 400 : 450) : (kinetic ? 380 : 450));
            float budget = target - (hull ? 260 : m1 ? 280 : 270);
            int full = MinimumCore[hull ? 0 : m1 ? 2 : 1];
            // Sample the stack once, at the first actual core. Missing
            // leaves, empty cells and gaps receive no replacement hits.
            if (span == null)
                return budget / Math.Max(full, Leaves(part, point, dir));
            if (span.samples == 0)
            {
                span.samples = Math.Max(full, Leaves(part, point, dir));
                span.share = budget / span.samples;
            }
            float leaf = Mathf.Clamp(budget - span.fill, 0, span.share);
            span.fill += leaf;
            return leaf;
        }
    }
}
