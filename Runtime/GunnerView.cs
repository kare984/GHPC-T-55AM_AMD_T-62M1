using System.Collections.Generic;
using GHPC;
using GHPC.World;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Trio
{
    // GHPC still slews the actual mounts, animates recoil and spawns every round.
    internal sealed class GunnerView
    {
        static GunnerView active;
        readonly Dictionary<AmmoType, BallisticComputer> tables = new Dictionary<AmmoType, BallisticComputer>();
        float density, temperature;
        readonly Vehicle owner;
        readonly WeaponSystem gun, pkt;
        readonly FireControlSystem fcs;
        readonly CameraSlot day, night;
        readonly WeaponSystemInfo coax;
        CameraSlot pupil;
        WeaponSystem weapon;
        bool priorExclusion, priorSuper;
        bool previousAuthority;
        UsableOptic priorOptic;
        AmmoType loaded;
        Transform originalLaser, originalGate;
        readonly Transform rangefinder;
        OpticSetup daytime, nighttime;
        sealed class OpticSetup
        {
            readonly UsableOptic optic;
            readonly OpticAlignment alignment;
            readonly bool yaw, elevation;
            readonly Quaternion local;
            internal OpticSetup(CameraSlot slot)
            {
                optic = slot ? slot.PairedOptic : null;
                if (!optic)
                    return;
                alignment = optic.Alignment;
                yaw = optic.RotateAzimuth;
                elevation = optic.RotateElevation;
                local = slot.transform.localRotation;
            }

            internal void Enable(bool on)
            {
                if (!optic)
                    return;
                optic.RotateAzimuth = on || yaw;
                optic.RotateElevation = on || elevation;
                optic.Alignment = on ? OpticAlignment.BoresightStabilized : alignment;
                if (!on && optic.slot)
                    optic.slot.transform.localRotation = local;
            }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(FireControlSystem), "CompensatedWeaponVector", new[] { typeof(bool) }), postfix: new HarmonyMethod(typeof(GunnerView), nameof(CorrectVector)));
        }
        internal GunnerView(Vehicle owner, CameraSlot day, FireControlSystem fcs, WeaponSystem gun, WeaponSystem pkt)
        {
            this.owner = owner;
            this.day = day;
            this.fcs = fcs;
            this.gun = gun;
            this.pkt = pkt;
            night = day.LinkedNightSight;
            foreach (var item in owner.WeaponsManager.Weapons)
                if (item != null && item.Weapon == pkt && item.FCS == fcs)
                {
                    coax = item;
                    break;
                }

            rangefinder = new GameObject("Volna rangefinder").transform;
            rangefinder.SetParent(day.transform, false);

        }

        // The stock shared tables assume the default air density and quantize
        // the last integration step. Leave those tables intact for every
        // other vehicle and use the game's own computer at scene conditions.
        float Elevation(AmmoType ammo, float distance)
        {
            float air = WorldEnvironmentManager.AirDensity;
            float temp = WorldEnvironmentManager.AmmoTempFahrenheit;
            if (!(air > 0f))
                return BallisticComputerRepository.Instance.GetSuperelevation(ammo, distance);
            if (Mathf.Abs(density - air) > .002f || Mathf.Abs(temperature - temp) > .5f)
            {
                tables.Clear();
                density = air;
                temperature = temp;
            }

            if (!tables.TryGetValue(ammo, out var table))
            {
                table = new BallisticComputer
                {
                    AirDensity = air,
                    SimTimeStep = .004f,
                    FineElevationStep = .025f,
                    MaxFineElevation = 1.5f,
                    ElevationStep = .1f,
                    MaxElevation = 4f
                };
                table.SetAmmoType(ammo);
                tables.Add(ammo, table);
            }

            if (table.AllSimPoints.Count < 2 || distance > table.AllSimPoints[table.AllSimPoints.Count - 1].ImpactDistance)
                return BallisticComputerRepository.Instance.GetSuperelevation(ammo, distance);
            return table.GetSuperelevation(distance);
        }

        // Only override the native return value for the current player's own
        // shared fire-control instance. The stock vector uses weapon zero for every muzzle.
        static void CorrectVector(FireControlSystem __instance, bool __0, ref Vector3 __result)
        {
            var view = active;
            if (view == null || view.fcs != __instance || !view.pupil || __instance.FcsFault || !__instance.StabsActive || __instance.CurrentStabMode != StabilizationMode.Vector)
                return;
            var selected = __instance.CurrentWeaponSystem;
            if (!selected || (selected != view.gun && selected != view.pkt) || !selected.MuzzleIdentity)
                return;
            var ammo = selected.CurrentAmmoType;
            if (ammo == null || ammo.Guidance != AmmoType.GuidanceType.Unguided)
                return;
            Vector3 sightLine = __instance.DistanceVectorToImpactPoint(__0);
            if (__instance.CurrentRange < 20f)
            {
                __result = sightLine;
                return;
            }

            var eyeToMuzzle = selected.MuzzleIdentity.position - view.pupil.transform.position;
            Vector3 fromMuzzle = sightLine - eyeToMuzzle;
            float distance = fromMuzzle.magnitude;
            float elevation = view.Elevation(ammo, distance);
            if (float.IsNaN(elevation) || float.IsInfinity(elevation))
                return;
            __result = fromMuzzle + Vector3.up * (distance * Mathf.Tan(elevation * Mathf.Deg2Rad));
        }

        void AlignLaser()
        {
            if (!pupil || !rangefinder)
                return;
            var t = pupil.transform;
            rangefinder.SetPositionAndRotation(t.position, t.rotation);
        }

        internal void Step()
        {
            var input = PlayerInput.Instance;
            var next = input && input.CurrentPlayerUnit == owner ? input.CurrentPlayerWeapon?.Weapon : null;
            if (!fcs || !next || (next != gun && next != pkt) || AarController.InAar)
            {
                Suspend();
                return;
            }

            var slot = CameraSlot.ActiveInstance;
            var eye = night && slot == night ? night : slot == day || !pupil ? day : pupil;
            bool changed = active != this || pupil != eye || weapon != next;
            pupil = eye;
            weapon = next;
            if (active != this)
            {
                active?.Suspend();
                active = this;
                priorSuper = fcs.SuperelevateWeapon;
                previousAuthority = fcs.WeaponAuthoritative;
                priorOptic = fcs.AuthoritativeOptic;
                originalLaser = fcs.LaserOrigin;
                originalGate = fcs.FireGateOverrideTransform;
                if (coax != null)
                {
                    priorExclusion = coax.ExcludeFromFcsUpdates;
                    coax.ExcludeFromFcsUpdates = false;
                }

                fcs.LaserOrigin = rangefinder;
                fcs.LaserFired += AlignLaser;
            }

            // Slots register their optics in Start, after the model has loaded.
            if (daytime == null && day.PairedOptic)
            {
                daytime = new OpticSetup(day);
                daytime.Enable(true);
            }

            if (nighttime == null && night && night.PairedOptic)
            {
                nighttime = new OpticSetup(night);
                nighttime.Enable(true);
            }

            AlignLaser();
            bool compensate = fcs.StabsActive && fcs.CurrentStabMode == StabilizationMode.Vector && !fcs.FcsFault;
            // Keep the factory elevation interlock, limits and tolerance. Use
            // GHPC's mount goal for the compensated gun instead of the GPS axis.
            fcs.FireGateOverrideTransform = compensate && fcs.CurrentRange >= 20f ? null : originalGate;
            if (fcs.SuperelevateWeapon != compensate)
            {
                fcs.SuperelevateWeapon = compensate;
                changed = true;
            }

            // The original fixed sight integrates from the previous barrel angle.
            // Once correction is active the previous barrel includes fall of shot.
            // Integrate from the sight line instead to prevent elevation drift.
            fcs.WeaponAuthoritative = compensate ? false : previousAuthority;
            fcs.AuthoritativeOptic = compensate ? null : priorOptic;
            if (loaded != next.CurrentAmmoType)
            {
                loaded = next.CurrentAmmoType;
                changed = true;
            }
            if (gun.GuidanceUnit && gun.GuidanceUnit.AimElement != rangefinder)
                gun.GuidanceUnit.AimElement = rangefinder;
            if (fcs.CurrentWeaponSystem != next)
                fcs.SetWeaponSystem(next);
            else if (changed && compensate)
                fcs.AdjustAimByDegrees(0f, 0f, true);
        }

        internal void Suspend()
        {
            if (active != this)
                return;
            active = null;
            pupil = null;
            weapon = null;
            if (coax != null)
                coax.ExcludeFromFcsUpdates = priorExclusion;
            daytime?.Enable(false);
            nighttime?.Enable(false);
            daytime = nighttime = null;
            if (!fcs)
                return;
            fcs.AuthoritativeOptic = priorOptic;
            fcs.WeaponAuthoritative = previousAuthority;
            fcs.LaserFired -= AlignLaser;
            if (fcs.LaserOrigin == rangefinder)
                fcs.LaserOrigin = originalLaser;
            if (gun && gun.GuidanceUnit && gun.GuidanceUnit.AimElement == rangefinder)
                gun.GuidanceUnit.AimElement = originalLaser;
            fcs.FireGateOverrideTransform = originalGate;
            fcs.SuperelevateWeapon = priorSuper;
        }

        internal void Release()
        {
            Suspend();
            if (gun && gun.GuidanceUnit && gun.GuidanceUnit.AimElement == rangefinder)
                gun.GuidanceUnit.AimElement = fcs ? fcs.ReferenceTransform : null;
            if (rangefinder)
                Object.Destroy(rangefinder.gameObject);
        }
    }
}
