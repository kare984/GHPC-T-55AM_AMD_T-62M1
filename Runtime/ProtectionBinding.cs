using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Linq;
using GHPC;
using GHPC.Weapons;
using GHPC.Vehicle;
using UnityEngine;
using HarmonyLib;
using MelonLoader;
using NativeShotInfo = GHPC.Weapons.ShotInfo;
using DC = GHPC.Equipment.DestructibleComponent;
using Tuning = Kare.Trio.ProtectionSettings;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        readonly Dictionary<string, DC> defenses = new Dictionary<string, DC>();
        Drozd system;
        void BindAps()
        {
            foreach (var art in view.InteriorArt.Where(p => p.Key.StartsWith("aps_")))
            {
                var key = art.Key.Replace("_xray", "");
                defenses[key] = Independent(key);
            }
            if (defenses.Count != 14)
                throw new InvalidOperationException("Incomplete AMD kit");
            system = new Drozd(owner, view, defenses);
        }
        void ReleaseAps()
        {
            system?.Release();
            system = null;
            defenses.Clear();
        }
    }

    // Gameplay rules for the eight meshes carried by this instance only.
    internal sealed class Drozd
    {
        sealed class Tube
        {
            internal Transform tube;
            internal MeshFilter model;
            internal DC charge, launcher, sensor;
            internal bool spent;
            internal bool Ready => !spent && charge && !charge.IsDestroyed && launcher && !launcher.IsDestroyed && sensor && !sensor.IsDestroyed;
            internal void Spend()
            {
                spent = true;
                if (charge && charge.ComponentCollision)
                    charge.ComponentCollision.enabled = false;
                if (model)
                    model.gameObject.SetActive(false);
            }
        }
        static readonly List<Drozd> rigs = new List<Drozd>();
        static readonly FieldInfo failed = AccessTools.Field(typeof(LiveRound), "_failedToDetonate");
        static readonly FieldInfo impactCount = AccessTools.Field(typeof(LiveRound), "_impactEffectCount");
        static readonly FieldInfo nonTerrainFx = AccessTools.Field(typeof(LiveRound), "_didNonTerrainImpactVfx");
        static readonly FieldInfo detonated = AccessTools.Field(typeof(LiveRound), "_detonated");
        readonly Tube[] slots = new Tube[8];
        // A pooled projectile receives a fresh ShotInfo on Init. Keep one
        // weak claim across all AMD units, including unsuccessful attempts.
        static readonly object attempted = new object();
        static readonly ConditionalWeakTable<NativeShotInfo, object> claims = new ConditionalWeakTable<NativeShotInfo, object>();
        enum Response { None, Miss, Stopped }
        readonly Material loadedMetal;
        readonly Vehicle owner;
        readonly Transform turret;
        readonly Vector3 origin;
        bool faulted;
        internal static void Install(HarmonyLib.Harmony h)
        {
            if (failed == null || impactCount == null || nonTerrainFx == null || detonated == null)
            {
                MelonLogger.Warning("[Trio] No compatible GHPC protection hook");
                return;
            }
            h.Patch(AccessTools.Method(typeof(LiveRound), "DoUpdate", new[] { typeof(float) }),
                    prefix: new HarmonyMethod(typeof(Drozd), nameof(BeforeRound)));
        }
        internal Drozd(Vehicle v, CompositeView view, Dictionary<string, DC> hp)
        {
            owner = v;
            loadedMetal = view.LoadedMetal;
            turret = view.Rig["bone_turret"].joint;
            Vector3 sum = Vector3.zero;
            int[] groups = { 1, 1, 3, 3, 2, 2, 4, 4 };
            var axes = new List<string>();
            for (int i = 0; i < slots.Length; i++)
            {
                string id = "aps_ammo_" + (i + 1).ToString("D2");
                var socket = view.Rig["emtr_gun_flame_" + (i + 2).ToString("D2")];
                slots[i] = new Tube
                {
                    tube = socket.joint,
                    model = view.InteriorArt[id + "_xray"],
                    charge = hp[id],
                    launcher = hp["aps_launcher_0" + groups[i]],
                    sensor = hp[i < 4 ? "aps_sensor_01" : "aps_sensor_02"]
                };
                sum += turret.InverseTransformPoint(socket.joint.position);
                axes.Add((Mathf.Atan2(socket.axis.x, socket.axis.z) * Mathf.Rad2Deg).ToString("F1"));
            }
            origin = sum / slots.Length;
            rigs.Add(this);
            MelonLogger.Msg("[T55AMD] Drozd model slots " + string.Join(", ", axes));
        }
        internal void Release()
        {
            rigs.Remove(this);
        }
        internal void Sync()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (!s.spent && s.charge && s.charge.IsDestroyed)
                {
                    s.Spend();
                    MelonLogger.Msg("[T55AMD] Drozd damaged slot=" + (i + 1) + " unit=" + owner.GetInstanceID() + " available=" + Available());
                }
            }
        }
        internal int Available()
        {
            int n = 0;
            foreach (var s in slots)
                if (s.Ready)
                    n++;
            return n;
        }
        internal int Select(Vector3 incoming)
        {
            float best = float.NegativeInfinity;
            int picked = -1;
            var dir = turret.InverseTransformDirection(incoming.normalized);
            float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (!s.Ready)
                    continue;
                var axis = turret.InverseTransformDirection(s.tube.forward);
                float h = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
                float p = Mathf.Asin(Mathf.Clamp(axis.y, -1f, 1f)) * Mathf.Rad2Deg + Tuning.Center;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, h)) > Tuning.Width + .001f || Mathf.Abs(pitch - p) > Tuning.Height + .001f)
                    continue;
                var fit = Vector3.Dot(dir, axis);
                if (fit > best)
                {
                    best = fit;
                    picked = i;
                }
            }
            return picked;
        }
        internal static bool Approach(Vector3 point, Vector3 direction, Vector3 centre, float radius, float miss, out float entry)
        {
            entry = 0;
            if (direction.sqrMagnitude < 1e-8f)
                return false;
            direction.Normalize();
            var delta = centre - point;
            float along = Vector3.Dot(delta, direction);
            if (along <= 0)
                return false;
            float distanceSq = Mathf.Max(0, delta.sqrMagnitude - along * along);
            if (distanceSq > miss * miss || distanceSq > radius * radius)
                return false;
            entry = Mathf.Max(0, along - Mathf.Sqrt(Mathf.Max(0, radius * radius - distanceSq)));
            return true;
        }
        internal static float SpeedOf(LiveRound round) => round.Guided && round.Info != null ? round.Info.MuzzleVelocity : round.CurrentSpeed;
        internal static Vector3 StepDirection(LiveRound round, float dt)
        {
            var forward = round.transform.forward;
            // Guided DoUpdate moves at Info.MuzzleVelocity and turns its displacement
            // toward GoalVector. CurrentSpeed belongs to the ballistic state branch.
            if (round.Guided && round.Info != null && round.GoalVector.sqrMagnitude > 1e-8f)
                return Vector3.RotateTowards(forward, round.GoalVector, Mathf.Max(0, round.Info.TurnSpeed) * dt, 0).normalized;
            return forward;
        }

        bool Clear(Vector3 start, Vector3 end)
        {
            Vector3 d = end - start;
            if (d.sqrMagnitude < .0001f)
                return true;
            foreach (var h in Physics.RaycastAll(start, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                var c = h.collider;
                if (!c || c.gameObject.layer == 15 || c.GetComponentInParent<Vehicle>() == owner)
                    continue;
                if (ReferenceEquals(c.GetComponent<UniformArmor>()?.Unit, owner) || c.GetComponent<DC>()?.Unit == owner)
                    continue;
                return false;
            }
            return true;
        }
        Response Observe(LiveRound r, float dt, float speed, float chance)
        {
            if (!owner || !turret || !owner.isActiveAndEnabled || owner.Destroyed || r.Shooter == owner || ReferenceEquals(r.ShotInfo.Shooter, owner))
                return Response.None;
            var pos = r.transform.position;
            var centre = turret.TransformPoint(origin);
            float travel = speed * dt;
            float far = Tuning.Detect + travel;
            if ((pos - centre).sqrMagnitude > far * far)
                return Response.None;
            var heading = StepDirection(r, dt);
            if (!Approach(pos, heading, centre, Tuning.Detect, Tuning.Miss, out var detection) || detection > travel)
                return Response.None;
            if (!Approach(pos, heading, centre, Tuning.Intercept, Tuning.Miss, out var entry) || entry > travel)
                return Response.None;
            var contact = pos + heading * entry;
            int index = Select(contact - centre);
            if (index < 0)
                return Response.None;
            var slot = slots[index];
            var socket = slot.tube.position;
            if (!Clear(pos, contact) || !Clear(socket, contact))
                return Response.None;
            // Run on the game thread. Claim before spending, replay or FX
            // callbacks. A blocked shot has not claimed anything.
            var shot = r.ShotInfo;
            claims.Add(shot, attempted);
            bool success = chance >= 1f || UnityEngine.Random.value < chance;
            slot.Spend();
            r.Story?.TryAddStoryEvent("Drozd " + slot.tube.name + (success ? " interception" : " miss"));
            if (Tuning.Effects)
            {
                try
                {
                    DrozdEffects.Launch(slot.model, socket, slot.tube.forward, loadedMetal, contact, success);
                }
                catch (Exception ex) { MelonLogger.Warning("[T55AMD] APS visual " + ex.Message); }
            }
            MelonLogger.Msg("[T55AMD] Drozd fired slot=" + (index + 1) + " success=" + success + " available=" + Available() +
                " shot=" + shot.Id + " unit=" + owner.GetInstanceID());
            if (!success)
                return Response.Miss;
            Finish(r, contact, owner);
            return Response.Stopped;
        }
        static bool BeforeRound(LiveRound __instance, float __0)
        {
            var r = __instance;
            if (rigs.Count == 0 || !Tuning.Enabled || !r || r.Pooled || r.IsDestroyed || r.IsSpall || r.Info == null || r.ShotInfo == null || r.ShotInfo.ParentShot != null ||
               !(__0 > 0) || Time.timeScale == 0 || AarController.InAar)
                return true;
            float speed = SpeedOf(r);
            if (!(speed > 0))
                return true;
            float odds = Tuning.Chance(speed);
            if (odds <= 0 || (r.Info.Caliber > 0 ? r.Info.Caliber : r.Info.Radius * 2000f) < Tuning.Caliber || (bool)detonated.GetValue(r) || claims.TryGetValue(r.ShotInfo, out _))
                return true;
            for (int i = 0; i < rigs.Count; i++)
            {
                var unit = rigs[i];
                if (unit.faulted)
                    continue;
                try
                {
                    var result = unit.Observe(r, __0, speed, odds);
                    if (result != Response.None)
                        return result == Response.Miss;
                }
                catch (Exception ex)
                {
                    unit.faulted = true;
                    MelonLogger.Error("[T55AMD] Drozd " + ex);
                    if (!r || r.Pooled || r.IsDestroyed)
                        return false;
                    if (r.ShotInfo == null || claims.TryGetValue(r.ShotInfo, out _))
                        return true;
                }
            }
            return true;
        }
        internal static void Finish(LiveRound round, Vector3 contact, Vehicle protectedVehicle)
        {
            round.transform.position = contact;
            // Leave a non-damaging terminal frame for the game replay.
            failed.SetValue(round, true);
            impactCount.SetValue(round, 1);
            nonTerrainFx.SetValue(round, true);
            try
            {
                RecordInterception(round, contact, protectedVehicle);
            }
            catch (Exception e) { MelonLogger.Msg("[T55AMD_APS] replay frame unavailable: " + e); }
            try
            {
                round.Detonate();
            }
            finally { round.ForceDestroy(); }
            MelonLogger.Msg("[T55AMD_APS_INTERCEPT] stopped at " + contact.ToString("F2") + " nativeTermination=1 damagingWarheadBlast=0");
        }
        internal static void RecordInterception(LiveRound round, Vector3 contact, Vehicle protectedVehicle)
        {
            var shot = round.ShotInfo;
            if (shot == null)
                return;
            shot.IsHit = true;
            shot.Story = round.Story;
            // An APS stops the round before penCheck creates a terminal frame. AAR needs
            // that frame and the protected unit for its hit/player filters and poses.
            // This is a non-damaging interception record, with no armor penetration.
            var parent = protectedVehicle != null ? protectedVehicle.transform : null;
            // The shot-camera replay requires an approach leg before its terminal leg.
            if (shot.AllShotFrames.Count == 0)
                shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(shot.StartPosition, shot.StartPosition, round.transform.forward, null, null, null, false));
            // Use the native serializable frame directly, without NotifyStruck: APS
            // metadata must not generate an artificial physical hit/AI damage response.
            shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(parent != null ? parent.InverseTransformPoint(contact) : contact, contact, round.transform.forward, parent, null, protectedVehicle, false));
            if (protectedVehicle != null)
            {
                shot.RegisterUnitToStatusList(protectedVehicle, false);
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == protectedVehicle)
                {
                    shot.HitPlayerUnit = true;
                    shot.HitPlayerUnitFirst = shot.HitUnits.Count == 1;
                }
            }
            shot.StopPosition = contact;
            shot.Distance = Vector3.Distance(shot.StartPosition, contact);
            shot.ForceUnitPoses();
            shot.TempUnitPoses = false;
            MelonLogger.Msg("[T55AMD_APS_AAR] terminalFrames=" + shot.AllShotFrames.Count + " poses=" + shot.UnitPoses.Count + " protectedUnit=" + (protectedVehicle != null ? protectedVehicle.UniqueName : "none") + " hitPlayer=" + shot.HitPlayerUnit + " damaging=" + shot.IsDamagingShot);
        }
    }
}
