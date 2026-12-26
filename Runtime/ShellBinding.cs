using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        // All vertices are in the variant's rest pose. Frame supplies the same
        // inverse bind offset as the corresponding exterior model joint.
        internal void AttachBelts(RunningGear left, RunningGear right)
        {
            left.AttachBelt(shells["Left track"]);
            right.AttachBelt(shells["Right track"]);
        }

        void BuildShells()
        {
            var rig = view.Rig;
            var key = rig.Variant.Key + ".fit.bytes";
            using (var input = typeof(GameHitBinding).Assembly.GetManifestResourceStream(key))
            using (var r = new BinaryReader(input ?? throw new InvalidDataException(key)))
            {
                if (r.ReadUInt32() != 0x32544946)
                    throw new InvalidDataException(key);
                int count = r.ReadInt32();
                if (count < 1 || count > 256)
                    throw new InvalidDataException(key);
                for (int i = 0; i < count; ++i)
                {
                    string id = r.ReadString(), frame = r.ReadString(), role = r.ReadString();
                    float ke = r.ReadSingle(), ce = r.ReadSingle();
                    bool angle = r.ReadBoolean();
                    int n = r.ReadInt32(), length = r.ReadInt32();
                    if (n < 3 || n > 65535 || length < 3 || length > 400000 || length % 3 != 0)
                        throw new InvalidDataException(id);
                    var v = new Vector3[n];
                    var f = new int[length];
                    for (int j = 0; j < n; j++)
                        v[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int j = 0; j < length; j++)
                        f[j] = r.ReadInt32();
                    var mesh = Section(id, v, f);
                    // The lamp mesh uses the moving housing's pivot. Keep its reflector
                    // and back faces out of the penetration path.
                    if (role == "Lamp")
                    {
                        shells.Add(id, Plate(id, rig.Mesh(frame), Vector3.zero, Quaternion.identity, mesh, ke, ce, angle));
                        continue;
                    }
                    if (role == "Track") role = "";
                    var c = Plate(id, view.Frame(frame), Vector3.zero, Quaternion.identity, mesh, ke, ce, angle);
                    shells.Add(id, c);
                    switch (role)
                    {
                        case "": break;
                        case "Hull": AddLayer(c, Zone.Hull, Kind.Foundation); break;
                        case "Left": AddLayer(c, Zone.Left, Kind.Foundation); break;
                        case "Right": AddLayer(c, Zone.Right, Kind.Foundation); break;
                        case "Shield": AddLayer(c, Zone.Left, Kind.Shield); break;
                        default: throw new InvalidDataException(role);
                    }
                }
                if (input.Position != input.Length)
                    throw new InvalidDataException(key);
            }

            MeshCollider Art(string id, string name, float rating)
            {
                var c = Plate(id, rig.Mesh(name), Vector3.zero, Quaternion.identity, rig.Query(name), rating, rating, false);
                shells.Add(id, c);
                return c;
            }

            for (int side = 0; side < 2; ++side)
            {
                string suffix = side == 0 ? "l" : "r", label = side == 0 ? "Left" : "Right";
                for (int j = 1; j <= 5; j++)
                {
                    string name = "wheel_" + suffix + "_" + j.ToString("00");
                    Art(name, name, 18);
                }
                Art(label + " idler", "wheel_" + suffix + "_front", 18);
                Art(label + " sprocket", "wheel_" + suffix + "_drive", 18);
                if (!rig.Variant.HasAPS)
                {
                    string name = rig.Variant.Is62 ? "ex_armor_turret_" + suffix + "_01"
                        : side == 0 ? "ex_armor_02" : "ex_armor_01";
                    var brow = Art(label + " brow", name, 26);
                    AddLayer(brow, side == 0 ? Zone.Left : Zone.Right, Kind.Brow);
                }
            }
        }

    }
}
