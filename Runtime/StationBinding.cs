using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using Reticle;
using UnityEngine;

namespace Kare.Trio
{
    // Rebind the native slots and keep the game's damage, night processing
    // and linked sight transitions.
    internal sealed class StationBinding
    {
        static readonly Dictionary<WeaponSystem, VisualBinding> owners = new Dictionary<WeaponSystem, VisualBinding>();
        static bool installed;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            var method = AccessTools.Method(typeof(WeaponSystem), "Fire", new[] { typeof(IUnit) });
            if (method == null)
                throw new MissingMethodException("WeaponSystem.Fire");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(StationBinding), nameof(PrepareFire)));

            GunnerView.Install(harmony);
            ScopeRendering.Install(harmony);
            installed = true;
        }
        // A shot can precede LateUpdate. Never touch a weapon belonging to
        // the template or to any other vehicle.
        static void PrepareFire(WeaponSystem __instance)
        {
            if (owners.TryGetValue(__instance, out var binding) && binding)
                binding.BeforeFire();
        }

        sealed class Anchor
        {
            readonly Transform source, parent, target;
            readonly Vector3 offset, saved;
            internal Anchor(Transform source, Transform target, Vector3 offset)
            {
                this.source = source;
                this.target = target;
                this.offset = offset;
                parent = source.parent;
                saved = source.localPosition;
            }
            internal void Align()
            {
                if (source && target && source.parent == parent)
                    source.position = target.TransformPoint(offset);
            }
            internal void Restore()
            {
                if (source && source.parent == parent)
                    source.localPosition = saved;
            }
        }
        readonly List<Anchor> anchors = new List<Anchor>();
        readonly Vehicle owner;
        readonly VisualBinding binding;
        readonly ExteriorRig rig;
        readonly List<WeaponSystem> guns = new List<WeaponSystem>();
        readonly ExteriorRig.Node barrel;
        readonly Vector3 rest;
        float recoil;
        readonly SightDisplay display = new SightDisplay();
        readonly ReticleLight illumination = new ReticleLight();
        readonly CameraSlot day, night;
        readonly FireControlSystem fcs;
        readonly PostMeshComp[] original = Array.Empty<PostMeshComp>();
        readonly bool[] passStates;
        readonly float savedDistance, savedFov;
        readonly int savedIncrement;
        WeaponSystem gun, pkt;
        AmmoType lastLoaded;
        // Row numbers run from the bottom (outermost) to the top.
        internal static int DrumRow(bool m1, bool coaxial, string name)
        {
            if (coaxial)
                return 4;
            if (m1)
            {
                if (name.StartsWith("3BK15", StringComparison.Ordinal))
                    return 3; // БК15
                if (name.StartsWith("3OF", StringComparison.Ordinal))
                    return 2;  // ОФ
                if (name.StartsWith("3BK", StringComparison.Ordinal))
                    return 1;  // БК
                return 0;                                                     // БР
            }
            if (name.StartsWith("3D3", StringComparison.Ordinal))
                return 3;     // ОФ/ПОЛН
            if (name.StartsWith("3BK", StringComparison.Ordinal))
                return 2;     // БК
            if (name.StartsWith("BR-", StringComparison.Ordinal))
                return 1;     // БР/412Д
            return 0;                                                         // ПОДК
        }
        GunnerView view;
        internal bool Uses(CameraSlot slot) => slot && (slot == day || slot == night);
        void Position(CameraSlot slot, Vector3 glass)
        {
            if (!slot)
                return;
            var node = rig["bone_turret"];
            anchors.Add(new Anchor(slot.transform, node.joint, Quaternion.Inverse(node.basis) * (glass - node.pivot)));
        }
        internal StationBinding(Vehicle v, ExteriorRig model, VisualBinding link)
        {
            owner = v;
            rig = model;
            binding = link;
            barrel = rig["bone_gun_barrel"];
            rest = barrel.joint.localPosition;
            var commander = rig[rig.Variant.Commander];
            foreach (var slot in owner.GetComponentsInChildren<CameraSlot>(true))
            {
                if (slot.GetComponentInParent<Vehicle>(true) != v)
                    continue;
                if (slot.name == "Sights (and FCS)")
                    day = slot;
                if (slot.name == "commander head")
                    anchors.Add(new Anchor(slot.transform, commander.joint, Vector3.up * .47f));
            }
            if (day)
            {
                night = day.LinkedNightSight;
                savedFov = day.DefaultFov;
                // Keep the game's high magnification detent. A wider initial
                // angle makes the angular reticle fit between both AC dials.
                day.DefaultFov = day.fovAspect ? 26.67f : 15f;
                var shape = rig.Variant;
                // The eye is placed in front of the protective lip. Both
                // transforms use model coordinates and follow the turret.
                var mainAnchor = rig["bone_camera_gunner"].pivot;
                Position(day, mainAnchor + Vector3.forward * .075f);
                Position(night, shape.Is62 ? new Vector3(-.704f, 2.22f, .695f) :
                     shape.HasAPS ? new Vector3(-.591f, 2.155f, .535f) : new Vector3(-.628f, 2.151f, .535f));
                fcs = day.GetComponent<FireControlSystem>();
                original = day.GetComponentsInChildren<PostMeshComp>(true);
                passStates = new bool[original.Length];
                for (int i = 0; i < original.Length; i++)
                    passStates[i] = original[i].enabled;
                if (fcs)
                {
                    savedDistance = fcs.MaxLaserRange;
                    savedIncrement = fcs.DisplayRangeIncrement;
                    fcs.MaxLaserRange = 4000f;
                    fcs.DisplayRangeIncrement = 10;
                }
                MelonLogger.Msg("[" + shape.Key + "] sight " + (shape.Is62 ? "TShSM-41U withAC" : "TShSM-32PV wthAC") + " + 1K13 " + night?.VisionType + " laser=" + fcs?.MaxLaserRange + " post=" + original.Length);
            }
            Register();
        }
        void Register()
        {
            if (!owner.WeaponsManager || owner.WeaponsManager.Weapons == null)
                return;
            foreach (var info in owner.WeaponsManager.Weapons)
            {
                if (info == null)
                    continue;
                var weapon = info.Weapon;
                if (!weapon || !weapon.MuzzleIdentity || owners.ContainsKey(weapon))
                    continue;
                bool main = info.Role == WeaponSystemRole.MainGun;
                if (!main && info.Role != WeaponSystemRole.Coaxial)
                    continue;
                var target = rig[main ? "emtr_gun_flame" : "emtr_mg_flame_01"].joint;
                anchors.Add(new Anchor(weapon.MuzzleIdentity, target, Vector3.zero));
                owners.Add(weapon, binding);
                guns.Add(weapon);
                if (main)
                {
                    gun = weapon;
                    weapon.Fired += Recoil;
                }
                else
                    pkt = weapon;
            }
        }
        void Recoil(AmmoType round, LiveRound shot)
        {
            recoil = .34f;
        }
        internal void Align()
        {
            foreach (var a in anchors)
                a.Align();
        }
        internal void Step()
        {
            if (guns.Count < 2)
                Register();
            if (recoil > 0)
            {
                float t = .34f - recoil;
                float value = t < .047f ? Mathf.Sin(Mathf.PI * .5f * t / .047f) : Mathf.SmoothStep(1, 0, (t - .047f) / .293f);
                recoil = Mathf.Max(0, recoil - Time.deltaTime);
                barrel.joint.localPosition = rest - Vector3.forward * (recoil > 0 ? value * .23f : 0);
            }
            Align();
            if (view == null && gun && pkt && fcs)
                view = new GunnerView(owner, day, fcs, gun, pkt);
            view?.Step();
            var eye = CameraSlot.ActiveInstance;
            if (!Uses(eye) || !fcs)
            {
                display.Hide();
                return;
            }
            var input = PlayerInput.Instance;
            var cam = CameraManager.MainCam;
            if (!cam || cam.transform.parent != eye.transform || !input || input.CurrentPlayerUnit != owner ||
                input.IsMapActive || input.SuspendCameraInputs || WorldScript.HideHud || AarController.InAar ||
                (input.MenuController != null && input.MenuController.HasActiveMenu))
            {
                display.Hide();
                return;
            }
            foreach (var pass in original)
                if (pass && pass.enabled)
                {
                    pass.enabled = false;
                    NativeInspection.Suppress(pass.GetComponent<Renderer>());
                }
            bool coaxial = pkt && input.CurrentPlayerWeapon?.Weapon == pkt;
            // Do not turn the drum just for a queued round. During the
            // reload use the last loaded type until the native breech changes.
            if (gun && gun.Feed && gun.Feed.AmmoTypeInBreech != null)
                lastLoaded = gun.Feed.AmmoTypeInBreech;
            var ammo = coaxial ? pkt.CurrentAmmoType : lastLoaded ?? gun?.CurrentAmmoType ?? fcs.CurrentAmmoType;
            bool guided = !coaxial && ammo != null && ammo.Guidance != AmmoType.GuidanceType.Unguided;
            int index = eye == night || guided ? 2 : rig.Variant.Is62 ? 1 : 0;
            int row = DrumRow(rig.Variant.Is62, coaxial, ammo?.Name ?? "");
            // The large right window follows the main breech even with PKT
            // selected. Inhibits and the laser status do not unload the gun.
            var feed = gun ? gun.Feed : null;
            bool loaded = feed && feed.AmmoTypeInBreech != null && !feed.Reloading && !feed.Cycling;
            display.Show(cam.fieldOfView, fcs.CurrentRange, index, row, fcs.ReportedRange, fcs.RangeInvalid || fcs.FcsFault, loaded, index != 2 && illumination.Read(eye));
        }
        internal void Suspend()
        {
            view?.Suspend();
            display.Hide();
        }
        internal void Release()
        {
            view?.Release();
            display.Release();
            if (day)
                day.DefaultFov = savedFov;
            for (int i = 0; i < original.Length; i++)
                if (original[i])
                    original[i].enabled = passStates[i];
            if (fcs)
            {
                fcs.MaxLaserRange = savedDistance;
                fcs.DisplayRangeIncrement = savedIncrement;
            }
            foreach (var a in anchors)
                a.Restore();
            foreach (var weapon in guns)
            {
                owners.Remove(weapon);
                if (weapon)
                    weapon.Fired -= Recoil;
            }
        }
    }
}
