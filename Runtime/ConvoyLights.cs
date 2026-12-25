using System;
using GHPC;
using GHPC.Effects;
using GHPC.Equipment;
using GHPC.Equipment.Lamps;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kare.Trio
{
    // Model-space glass centres. Keep the game's electrical circuits, damage
    // states, vision bands and range clipping. Only the fixtures move.
    internal sealed class ConvoyLights
    {
        static readonly System.Reflection.FieldInfo LightList = AccessTools.Field(typeof(LightBandExclusiveItem), "_lights");
        static readonly System.Reflection.FieldInfo Values = AccessTools.Field(typeof(MergedVehicleNumberControl), "_allValues");
        readonly Vehicle owner;
        readonly Transform[] sockets = new Transform[7];
        readonly Renderer[] lenses = new Renderer[7];
        readonly Emitter[] emitters = new Emitter[7];
        readonly ConvoyPanel panel;
        readonly Transform plate;
        readonly Renderer numberFace;

        MergedVehicleNumberControl numberSource;
        int lastNumber = -2;
        float nextCheck;
        bool ready;


        sealed class Emitter
        {
            internal readonly Light source;
            readonly Transform socket;
            readonly Vector3 position;
            readonly Quaternion rotation;
            readonly LightBandExclusiveItem control;
            internal bool Lit => control && control.isActiveAndEnabled && control.SwitchedOn && source && source.isActiveAndEnabled;
            readonly int mask;
            readonly float distance;
            readonly Color oldColor;
            readonly bool rearID;
            public Emitter(LightBandExclusiveItem circuit, Light l, Transform anchor, float offset)
            {
                control = circuit;
                source = l;
                socket = anchor;
                distance = offset;
                position = l.transform.localPosition;
                rotation = l.transform.localRotation;
                mask = l.cullingMask;
                oldColor = l.color;
                // The T-55 donor used a green march lamp on the hull. Its
                // circuit now lights the red/amber turret fixture instead.
                rearID = l.name == "convoy light glow";
            }
            public void Sync(bool inspecting)
            {
                if (!source || !socket)
                    return;
                source.transform.SetPositionAndRotation(socket.position + socket.forward * distance, socket.rotation);
                if (rearID)
                    source.color = new Color(1f, .25f, .045f);
                int next = inspecting ? 0 : mask;
                if (source.cullingMask != next)
                    source.cullingMask = next;
            }
            public void Restore()
            {
                if (!source)
                    return;
                source.transform.localPosition = position;
                source.transform.localRotation = rotation;
                source.cullingMask = mask;
                if (rearID)
                    source.color = oldColor;
            }
        }


        internal ConvoyLights(Vehicle owner, ExteriorRig rig)
        {
            this.owner = owner;
            panel = new ConvoyPanel(rig.Variant.Is62);
            var hull = rig["骨骼"];
            var turret = rig["bone_turret"];
            // Centres at the lip of each lens, in the exterior's rest frame.
            // The two forward housings on the AMD and M1 are asymmetric.
            if (rig.Variant == VehicleVariant.AM)
            {
                Place(0, hull, new Vector3(-.986f, 1.497f, 2.1707f), Vector3.forward);
                Place(1, hull, new Vector3(.9837f, 1.497f, 2.1707f), Vector3.forward);
                Place(2, hull, new Vector3(-1.0178f, 1.497f, 1.976f), new Vector3(-0.5058f, 0, -0.8627f));
                Place(3, hull, new Vector3(1.0156f, 1.497f, 1.976f), new Vector3(0.506f, 0, -0.8625f));
                Place(4, hull, new Vector3(-1.104f, 1.346f, -2.9432f), Vector3.back);
                Place(5, hull, new Vector3(1.1039f, 1.346f, -2.9432f), Vector3.back);
                Place(6, turret, new Vector3(-.3644f, 2.1705f, -1.1425f), Vector3.back);
                plate = Mount(7, turret, new Vector3(-.2856f, 2.3204f, -1.1287f), Vector3.back);
            }
            else if (rig.Variant.HasAPS)
            {
                Place(0, hull, new Vector3(-1.0203f, 1.4948f, 2.1693f), Vector3.forward);
                Place(1, hull, new Vector3(1.0242f, 1.4724f, 2.1864f), Vector3.forward);
                Place(2, hull, new Vector3(-1.0792f, 1.5039f, 1.9313f), new Vector3(-0.4994f, 0, -0.8664f));
                Place(3, hull, new Vector3(1.098f, 1.5334f, 1.9448f), new Vector3(0.6244f, 0, -0.7811f));
                Place(4, hull, new Vector3(-1.104f, 1.346f, -2.9432f), Vector3.back);
                Place(5, hull, new Vector3(1.1039f, 1.346f, -2.9432f), Vector3.back);
                Place(6, turret, new Vector3(-.5741f, 2.1825f, -1.3046f), Vector3.back);
                plate = Mount(7, turret, new Vector3(-.4991f, 2.3047f, -1.3219f), Vector3.back);
            }
            else
            {
                Place(0, hull, new Vector3(-.9764f, 1.5525f, 2.3132f), Vector3.forward);
                Place(1, hull, new Vector3(1.0557f, 1.4974f, 2.2277f), Vector3.forward);
                Place(2, hull, new Vector3(-.9603f, 1.5928f, 2.11f), new Vector3(-0.4236f, 0, -0.9059f));
                Place(3, hull, new Vector3(1.0016f, 1.5928f, 2.1098f), new Vector3(0.4236f, 0, -0.9059f));
                Place(4, hull, new Vector3(-1.1162f, 1.3896f, -3.0379f), Vector3.back);
                Place(5, hull, new Vector3(1.1168f, 1.3896f, -3.0379f), Vector3.back);
                Place(6, turret, new Vector3(.0842f, 2.2903f, -.5088f), Vector3.back);
                plate = Mount(7, turret, new Vector3(-.0787f, 2.3551f, -.4838f), Vector3.back);
            }
            numberFace = Surface(plate, "Convoy stencil", panel.mesh, rig.Variant.Is62 ? .946f : 1f, rig.Variant.Is62 ? -.002f : 0f);
        }
        static Transform Mount(int index, ExteriorRig.Node node, Vector3 center, Vector3 normal)
        {
            var anchor = new GameObject(index == 7 ? "Convoy identification" : "Convoy marker " + index).transform;
            anchor.gameObject.layer = node.joint.gameObject.layer;
            node.Mount(anchor, center);
            anchor.localRotation = Quaternion.Inverse(node.basis) * Quaternion.LookRotation(normal, Vector3.up);
            return anchor;
        }
        void Place(int index, ExteriorRig.Node node, Vector3 center, Vector3 normal)
        {
            var anchor = sockets[index] = Mount(index, node, center, normal);
            lenses[index] = Surface(anchor, "GST glass", ConvoyGlass.Lens(), .0375f, .0009f);
        }
        static Renderer Surface(Transform parent, string name, Mesh mesh, float width, float depth)
        {
            var t = new GameObject(name).transform;
            t.gameObject.layer = parent.gameObject.layer;
            t.SetParent(parent, false);
            t.localPosition = Vector3.forward * depth;
            t.localScale = Vector3.one * width;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }
        static int Socket(string name)
        {
            int side = name.EndsWith("(1)", StringComparison.Ordinal) ? 1 : 0;
            if (name.StartsWith("GST light green", StringComparison.Ordinal))
                return side;
            if (name.StartsWith("GST light yellow", StringComparison.Ordinal))
                return side + 2;
            if (name.StartsWith("GST light red", StringComparison.Ordinal))
                return side + 4;
            return name == "convoy light glow" || name == "numbers glow" ? 6 : -1;
        }

        // Keep the original lamp hierarchy intact. The T-55 uses a single
        // circuit, the T-62 has a separate circuit for the turret lamp.
        void Bind()
        {
            foreach (var manager in owner.GetComponentsInChildren<EquipmentManager>(true))
            {
                if (manager.AllLamps == null)
                    continue;
                foreach (var info in manager.AllLamps)
                {
                    if (info == null || info.Lamps == null ||
                       (info.Type != LampType.ConvoyMarker && info.Type != LampType.ConvoyNumber))
                        continue;
                    foreach (var c in info.Lamps)
                    {
                        if (!c)
                            continue;
                        var lights = LightList?.GetValue(c) as Light[];
                        if (lights == null)
                            continue;
                        foreach (var lamp in lights)
                        {
                            if (!lamp || lamp.GetComponentInParent<Vehicle>(true) != owner)
                                continue;
                            int i = Socket(lamp.name);
                            if (i < 0 || emitters[i]?.source)
                                continue;
                            emitters[i] = new Emitter(c, lamp, i == 6 ? plate : sockets[i], i == 6 ? .033f : .021f);
                        }
                    }
                }
            }
            foreach (var nc in owner.GetComponentsInChildren<MergedVehicleNumberControl>(true))
            {
                if (!nc || nc.GetComponentInParent<Vehicle>(true) != owner)
                    continue;
                if (!numberSource)
                    numberSource = nc;
                if (nc.Meshes == null)
                    continue;
                foreach (var mesh in nc.Meshes)
                    if (mesh && mesh.name == "convoy number lights")
                    {
                        numberSource = nc;
                        break;
                    }
            }
            foreach (var e in emitters)
                if (e == null || !e.source)
                    return;
            ready = true;
            MelonLogger.Msg("[" + owner.UniqueName + "] Convoy lamps linked, hull x6 and turret ID");
        }
        void RefreshNumber()
        {
            var values = numberSource ? Values?.GetValue(numberSource) as int[] : null;
            int id = -1;
            if (values != null && (values.Length == 3 || values.Length == 4))
            {
                id = 1;
                foreach (int d in values)
                {
                    if ((uint)d > 9)
                    {
                        id = -1;
                        break;
                    }
                    id = id * 10 + d;
                }
            }
            if (id == lastNumber)
                return;
            // With no valid number the glass lights up without inventing an ID.
            panel.Stamp(id >= 0 ? values : null);
            lastNumber = id;
        }
        internal void Step(bool hide)
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + (ready ? 1f : 2f);
                if (!ready)
                    Bind();
                RefreshNumber();
            }
            for (int i = 0; i < lenses.Length; i++)
            {
                var e = emitters[i];
                e?.Sync(hide);
                var r = lenses[i];
                if (!r)
                    continue;
                if (!hide)
                {
                    var mat = ConvoyGlass.Surface(i < 2 ? 1 : i < 4 ? 2 : 0, e != null && e.Lit);
                    if (r.sharedMaterial != mat)
                        r.sharedMaterial = mat;
                }
                if (r.enabled == hide)
                    r.enabled = !hide;
            }
            if (!numberFace)
                return;
            if (!hide)
            {
                var mat = panel.Surface(emitters[6] != null && emitters[6].Lit);
                if (numberFace.sharedMaterial != mat)
                    numberFace.sharedMaterial = mat;
            }
            if (numberFace.enabled == hide)
                numberFace.enabled = !hide;
        }
        internal void Suspend()
        {
            foreach (var e in emitters)
                e?.Restore();
            foreach (var r in lenses)
                if (r)
                    r.enabled = false;
            if (numberFace)
                numberFace.enabled = false;
        }
        internal void Release()
        {
            Suspend();
            foreach (var t in sockets)
                if (t)
                    UnityEngine.Object.Destroy(t.gameObject);
            if (plate)
                UnityEngine.Object.Destroy(plate.gameObject);
            panel.Release();
        }
    }
}
