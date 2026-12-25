using System;
using GHPC;
using GHPC.Effects;
using GHPC.Equipment;
using GHPC.Equipment.Lamps;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
namespace Kare.Trio
{
    // Retain the game's illumination switch, electrical damage and light
    // band filter. Do not clone spotlights or reveal IR on a normal camera.
    internal sealed class InfraredLamp
    {
        static readonly System.Reflection.FieldInfo list = AccessTools.Field(typeof(LightBandExclusiveItem), "_lights");
        readonly Vehicle vehicle;
        readonly ExteriorRig rig;
        readonly ExteriorRig.Node head, link;
        readonly Transform socket;
        readonly Vector3 tiePoint, baseVector;
        Light source;
        LightRenderMode mode;
        int mask;
        float check;
        Vector3 home;
        Quaternion neutral;
        internal InfraredLamp(Vehicle owner, ExteriorRig model)
        {
            vehicle = owner;
            rig = model;
            bool m = rig.Variant.Is62;
            var housing = m ? "ex_lantern_03" : "ex_lantern_02";
            if (!rig.Mesh(housing))
                return;
            head = rig[m ? "bone_roll_07" : "bone_gun_roller_02"];
            link = rig[m ? "bone_roll_06" : "bone_gun_roller_01"];
            var face = m ? new Vector3(.472f, 2.277f, 1.561f) : new Vector3(.513f, 2.265f, rig.Variant.HasAPS ? 1.251f : 1.250f);
            tiePoint = m ? new Vector3(.249f, 1.985f, 1.986f) : new Vector3(.303f, 1.986f, 1.660f);
            baseVector = tiePoint - link.pivot;
            socket = new GameObject(rig.Variant.Key + " IR glass").transform;
            head.Mount(socket, face);
        }
        void Bind()
        {
            check = Time.unscaledTime + 1f;
            foreach (var m in vehicle.GetComponentsInChildren<EquipmentManager>(true))
            {
                if (m.AllLamps == null)
                    continue;
                foreach (var info in m.AllLamps)
                {
                    if (info == null || info.Type != LampType.GunnerSpotlight || info.Lamps == null)
                        continue;
                    foreach (var item in info.Lamps)
                    {
                        if (!item || item.ShowInStandard || !item.ShowInNightVision)
                            continue;
                        var lights = list?.GetValue(item) as Light[];
                        if (lights == null)
                            continue;
                        foreach (var l in lights)
                        {
                            if (!l || l.type != LightType.Spot || l.GetComponentInParent<Vehicle>(true) != vehicle)
                                continue;
                            source = l;
                            mode = l.renderMode;
                            mask = l.cullingMask;
                            home = l.transform.localPosition;
                            neutral = l.transform.localRotation;
                            MelonLogger.Msg("[" + rig.Variant.Key + "] LUNA linked to " + head.joint.name + " IR only, range=" + l.range + " power=" + l.intensity);
                            return;
                        }
                    }
                }
            }
        }
        internal void Pose(float pitch)
        {
            if (!socket)
                return;
            head.Pitch(pitch);
            var parent = link.joint.parent;
            var top = parent.InverseTransformPoint(head.joint.TransformPoint(tiePoint - head.pivot));
            link.Pose(Quaternion.FromToRotation(baseVector, top - link.joint.localPosition));
        }
        internal void Step(bool hide)
        {
            if (!socket)
                return;
            if (!source && Time.unscaledTime >= check)
                Bind();
            if (!source)
                return;
            source.transform.SetPositionAndRotation(socket.position + socket.forward * .032f, socket.rotation);
            source.renderMode = LightRenderMode.ForcePixel;
            int target = hide ? 0 : mask;
            if (source.cullingMask != target)
                source.cullingMask = target;
        }
        internal void Release()
        {
            if (source)
            {
                source.cullingMask = mask;
                source.renderMode = mode;
                source.transform.localPosition = home;
                source.transform.localRotation = neutral;
            }
            if (socket)
                UnityEngine.Object.Destroy(socket.gameObject);
        }
    }
}
