using System;
using System.IO;
using UnityEngine;

namespace Kare.Trio
{
    // Each of the three original mantlet covers is one rigid object. The
    // embedded map includes every original vertex and its lining/UV copies.
    internal static class MantletCanvas
    {
        internal static bool IsCover(VehicleVariant variant, string name) =>
            name == (variant == VehicleVariant.AM ? "ex_decor_01" :
                     variant == VehicleVariant.AMD ? "ex_decor_turret_01" : "ex_decor_08");

        // Apply a sparse XY correction only on the hidden visual liner. This
        // runs after the independent surface/collider mesh has been built.
        internal static void FitLining(VehicleVariant variant, string name, Mesh display, Vector3[] vertices)
        {
            if (name != (variant.HasAPS ? "gun_mask" : "bone_gun"))
                return;
            string key = variant.Key + ".lining.bytes";
            using (var stream = typeof(MantletCanvas).Assembly.GetManifestResourceStream(key))
            {
                if (stream == null)
                    throw new InvalidDataException("Missing " + key);
                using (var reader = new BinaryReader(stream))
                {
                    if (new string(reader.ReadChars(4)) != "CL10" || reader.ReadInt32() != vertices.Length)
                        throw new InvalidDataException("Incompatible " + key);
                    int count = reader.ReadInt32();
                    if (count < 1 || count > vertices.Length || stream.Length != 12L + count * 10L)
                        throw new InvalidDataException("Invalid entry count in " + key);
                    int last = -1;
                    for (int i = 0; i < count; ++i)
                    {
                        int index = reader.ReadUInt16();
                        if (index <= last || index >= vertices.Length)
                            throw new InvalidDataException(key);
                        vertices[index].x = reader.ReadSingle();
                        vertices[index].y = reader.ReadSingle();
                        last = index;
                    }
                }
            }
            display.vertices = vertices;
        }

        static Matrix4x4 Bind(ExteriorRig.Node node, Vector3 origin) =>
            Matrix4x4.TRS(node.pivot, node.basis, Vector3.one).inverse *
            Matrix4x4.Translate(origin);

        // Called once per cached mesh, in the model's rest frame. Neither the
        // current elevation nor the spawning vehicle's world pose enters it.
        static void Prepare(Mesh mesh, ExteriorRig rig, Vector3 origin)
        {
            var key = rig.Variant.Key + ".canvas.bytes";
            using (var stream = typeof(MantletCanvas).Assembly.GetManifestResourceStream(key))
            {
                if (stream == null || stream.Length != 8L + 2L * mesh.vertexCount)
                    throw new InvalidDataException("Missing or incompatible map " + key);
                using (var reader = new BinaryReader(stream))
                {
                    if (new string(reader.ReadChars(4)) != "CV20" || reader.ReadInt32() != mesh.vertexCount)
                        throw new InvalidDataException("Incompatible map " + key);
                    var weights = new BoneWeight[mesh.vertexCount];
                    for (int i = 0; i < weights.Length; i++)
                    {
                        float gun = reader.ReadUInt16() / 65535f;
                        bool gunFirst = gun > .5f;
                        weights[i] = new BoneWeight
                        {
                            boneIndex0 = gunFirst ? 1 : 0,
                            weight0 = gunFirst ? gun : 1f - gun,
                            boneIndex1 = gunFirst ? 0 : 1,
                            weight1 = gunFirst ? 1f - gun : gun
                        };
                    }
                    mesh.bindposes = new[] { Bind(rig["bone_turret"], origin), Bind(rig["bone_gun"], origin) };
                    mesh.boneWeights = weights;
                }
            }
        }

        internal static Renderer Attach(GameObject go, Mesh mesh, ExteriorRig rig, Vector3 origin)
        {
            // The collar sits on the elevating cradle. The barrel recoils inside
            // it, so the sliding bone_gun_barrel must never pull on the fabric.
            if (mesh.bindposeCount == 0)
                Prepare(mesh, rig, origin);
            var turret = rig["bone_turret"].joint;
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.rootBone = turret;
            skin.bones = new[] { turret, rig["bone_gun"].joint };
            skin.quality = SkinQuality.Bone2;
            skin.sharedMesh = mesh;
            // Local culling bounds in the turret frame, including both stops.
            var bounds = mesh.bounds;
            bounds.center = mesh.bindposes[0].MultiplyPoint3x4(bounds.center);
            bounds.Expand(new Vector3(.04f, .60f, .44f));
            skin.localBounds = bounds;
            return skin;
        }
    }
}
