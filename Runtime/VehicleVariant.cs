using System;
namespace Kare.Trio
{
    internal sealed class VehicleVariant
    {
        internal static readonly VehicleVariant AM = new VehicleVariant(0, "T55AM", "T-55AM", "T55A", 111, 55, 193, 186, 1166.5f, 1632.8f);
        internal static readonly VehicleVariant AMD = new VehicleVariant(1, "T55AMD", "T-55AMD", "T55A", 112, 69, 29, 205, 1164.8f, 1640.0f);
        internal static readonly VehicleVariant M1 = new VehicleVariant(2, "T62M1", "T-62M1", "T62", 121, 56, 177, 221, 1163.1f, 1647.2f);
        internal static readonly VehicleVariant[] All = { AM, AMD, M1 };
        internal readonly string Key, Display, Template;
        internal readonly int Index, MeshCount, InteriorCount, CompositeCount, JointCount;
        internal readonly float BayX, BayZ;
        internal bool Is62 => this == M1;
        internal bool HasAPS => this == AMD;
        internal string Commander => Is62 ? "bone_turret_02" : "bone_commander_sight_h";
        internal string DriverHatch => HasAPS ? "hatch_01" : "hatch_05";
        internal string LoaderHatch => this == AM ? "hatch_03" : "hatch_02";
        internal string CommanderHatch => Is62 ? "hatch_01" : HasAPS ? "hatch_03" : "hatch_04";
        internal string TurretPath => Is62 ? "---T62_rig---/HULL/TURRET" : "T55A_skeleton/HULL/Turret";
        internal VehicleVariant(int index, string key, string title, string donor, int meshes, int inner, int layers, int joints, float x, float z)
        {
            Index = index;
            Key = key;
            Display = title;
            Template = donor;
            MeshCount = meshes;
            InteriorCount = inner;
            CompositeCount = layers;
            JointCount = joints;
            BayX = x;
            BayZ = z;
        }
        internal static VehicleVariant Find(string id) => id == AM.Key ? AM : id == AMD.Key ? AMD : id == M1.Key ? M1 : null;
    }
}
