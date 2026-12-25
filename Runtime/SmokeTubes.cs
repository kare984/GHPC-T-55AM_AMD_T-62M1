using System;
using System.Linq;
using System.Reflection;
using GHPC.Equipment;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using Slot = GHPC.Equipment.VehicleSmokeManager.SmokeSlot;
using Salvo = GHPC.Equipment.VehicleSmokeManager.SmokePattern;

namespace Kare.Trio
{
    // Ring centres on each of the three exterior meshes. All points are in
    // rest coordinates. The animated mount supplies the round's orientation.
    internal sealed class SmokeTubes
    {
        static readonly Vector3[][] mouths ={
            new[]{new Vector3(1.018f,2.197f,.018f),new Vector3(1.132f,2.223f,-.006f),
                new Vector3(1.088f,2.124f,.087f),new Vector3(1.212f,2.160f,.054f),
                new Vector3(1.263f,2.082f,.128f),new Vector3(1.144f,2.036f,.171f),
                new Vector3(1.274f,1.996f,.210f),new Vector3(1.176f,1.946f,.256f)},
            new[]{new Vector3(-.961f,1.930f,1.021f),new Vector3(1.032f,1.922f,.799f),
                new Vector3(-.950f,1.833f,1.114f),new Vector3(.924f,1.933f,.987f),
                new Vector3(1.039f,1.828f,.895f),new Vector3(-.823f,1.927f,1.207f),
                new Vector3(.930f,1.839f,1.082f),new Vector3(-.815f,1.832f,1.302f)},
            new[]{new Vector3(1.132f,2.222f,-.017f),new Vector3(1.250f,2.222f,-.017f),
                new Vector3(1.383f,2.222f,-.017f),new Vector3(1.230f,2.085f,.033f),
                new Vector3(1.348f,2.085f,.033f),new Vector3(1.468f,2.085f,.033f),
                new Vector3(1.348f,1.949f,.082f),new Vector3(1.468f,1.949f,.082f)}
        };
        readonly System.Collections.Generic.Dictionary<FieldInfo, object> saved = new System.Collections.Generic.Dictionary<FieldInfo, object>();
        void Change(string key, object value)
        {
            var field = typeof(VehicleSmokeManager).GetField(key, flags);
            if (!saved.ContainsKey(field))
                saved.Add(field, field.GetValue(manager));
            field.SetValue(manager, value);
        }
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo Slots = typeof(VehicleSmokeManager).GetField("_smokeSlots", flags),
            Groups = typeof(VehicleSmokeManager).GetField("_smokeGroups", flags);
        readonly Vehicle vehicle;
        readonly ExteriorRig rig;
        readonly Transform[] mounts = new Transform[8];
        VehicleSmokeManager manager;
        Slot[] previous, installed;
        Salvo[] patterns;
        bool failed;
        float next;
        internal SmokeTubes(Vehicle owner, ExteriorRig frame)
        {
            vehicle = owner;
            rig = frame;
        }

        internal void Step(bool hidden)
        {
            if (failed)
                return;
            if (installed == null)
            {
                if (Time.unscaledTime < next)
                    return;
                next = Time.unscaledTime + .4f;
                if (!manager)
                    manager = vehicle.GetComponentsInChildren<VehicleSmokeManager>(true)
                    .FirstOrDefault(s => s.PoolObject);
                if (!manager || !manager.IsInitialized)
                    return;
                try
                {
                    Install();
                }
                catch (Exception ex)
                {
                    failed = true;
                    Release();
                    MelonLogger.Warning("[" + rig.Variant.Key + "] Smoke rack unavailable: " + ex.Message);
                    return;
                }
            }
            for (int i = 0; i < installed.Length; i++)
            {
                var slot = installed[i];
                if (!slot.DisplayBone)
                    continue;
                var scale = !hidden && slot.Rounds > 0 ? Vector3.one : Vector3.zero;
                if (slot.DisplayBone.localScale != scale)
                    slot.DisplayBone.localScale = scale;
            }
        }
        void Install()
        {
            previous = (Slot[])Slots.GetValue(manager);
            patterns = (Salvo[])Groups.GetValue(manager);
            var order = rig.Variant.HasAPS ? new[] { 0, 5, 3, 1, 2, 7, 6, 4 } : new[] { 0, 2, 4, 6, 1, 3, 5, 7 };
            var groups = new Salvo[2];
            for (int j = 0; j < 2; j++)
                groups[j] = new Salvo
                {
                    SmokePatternData = Enumerable.Range(0, 4)
                .Select(i => new VehicleSmokeManager.SmokePatternData { SmokeSlotIndex = order[4 * j + i], TimeOffset = i > 0 ? .06f : 0 }).ToArray()
                };
            var lips = mouths[rig.Variant.Index];
            var slots = new Slot[8];
            for (int i = 0; i < 8; i++)
            {
                var node = rig["emtr_mortar_flame_" + (i + 1).ToString("00")];
                var t = mounts[i] = new GameObject(rig.Variant.Key + " smoke mouth " + (i + 1)).transform;
                node.Mount(t, lips[i] + node.axis * .004f);
                t.localRotation *= Quaternion.LookRotation(node.axis, Vector3.up);
                t.gameObject.layer = rig.root.gameObject.layer;
                var display = Visual(manager.PoolObject, t);
                int index = Array.IndexOf(order, i) % 4;
                slots[i] = new Slot
                {
                    SpawnLocation = t,
                    DisplayBone = display,
                    ScaleBoneToZero = true,
                    DisableVisualOnUse = false,
                    Angle = (index - 1.5f) * 7.5f,
                    Rounds = 1
                };
            }
            installed = slots;
            Slots.SetValue(manager, slots);
            Groups.SetValue(manager, groups);
            Change("_currentSmokeGroupIndex", 0);
            Change("_forwardReference", rig["bone_turret"].joint);
            Change("_launchAngle", 44f);
            Change("_distanceRange", new Vector2(51f, 61f));
            Change("_requiredActiveLauncherObject", null);
            var brainFlag = typeof(VehicleSmokeManager).GetField("_smokeGrenadeRequiredCrewPositions", flags);
            var flag = Enum.ToObject(brainFlag.FieldType, 6);
            var crew = typeof(VehicleSmokeManager).GetMethod("GetCrewBrainsArrayFromFlag", flags).Invoke(manager, new[] { flag });
            Change("_smokeGrenadeCrewBrains", crew);
            Change("_smokeGrenadeRequiresCrewBrain", true);
            Change("_hasSmokeLauncher", true);
            MelonLogger.Msg("[" + rig.Variant.Key + "] smoke " + manager.PoolObject.name + " loaded=" + slots.Sum(p => p.Rounds) + " native salvos=4+4");
        }
        // Copy only the visible mesh. The game's own pool launches real rounds.
        static Transform Visual(GameObject prefab, Transform mouth)
        {
            Transform root = new GameObject("Loaded smoke grenade").transform;
            root.SetParent(mouth, false);
            root.gameObject.layer = mouth.gameObject.layer;
            Bounds box = new Bounds();
            bool found = false;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = f.GetComponent<MeshRenderer>();
                if (!f.sharedMesh || !renderer || !renderer.enabled || renderer.forceRenderingOff)
                    continue;
                var matrix = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var child = new GameObject(f.name).transform;
                child.SetParent(root, false);
                child.gameObject.layer = mouth.gameObject.layer;
                child.localPosition = matrix.GetColumn(3);
                child.localRotation = matrix.rotation;
                child.localScale = matrix.lossyScale;
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                child.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                var b = f.sharedMesh.bounds;
                for (int j = 0; j < 8; j++)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((j & 1) == 0 ? -1 : 1, (j & 2) == 0 ? -1 : 1, (j & 4) == 0 ? -1 : 1)));
                    if (!found)
                    {
                        box = new Bounds(p, Vector3.zero);
                        found = true;
                    }
                    else
                        box.Encapsulate(p);
                }
            }
            if (!found)
                throw new InvalidOperationException("Smoke prefab has no mesh");
            root.localPosition = new Vector3(-box.center.x, -box.center.y, -box.max.z - .006f);
            return root;
        }
        internal void Release()
        {
            if (manager && installed != null && ReferenceEquals(Slots.GetValue(manager), installed))
            {
                foreach (var item in saved)
                    item.Key.SetValue(manager, item.Value);
                Slots.SetValue(manager, previous);
                Groups.SetValue(manager, patterns);
            }
            installed = null;
            foreach (var t in mounts)
                if (t)
                    UnityEngine.Object.Destroy(t.gameObject);
        }
    }
}
