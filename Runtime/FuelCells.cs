using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        // One shared immutable set per type. The cavities are modelled as
        // through-bores so the surrounding material and each live round have
        // separate collision surfaces in both inspection and mission views.
        sealed class Cell
        {
            internal Mesh shape;
            internal float ke, ce;
        }
        static readonly Cell[][] cells = new Cell[3][];
        void BuildFuel()
        {
            var variant = view.Rig.Variant;
            var parts = cells[variant.Index];
            if (parts == null || !parts[0].shape)
                parts = cells[variant.Index] = ReadCells(variant);
            foreach (var part in parts)
            {
                var shape = part.shape;
                var art = view.Part(shape.name, "Hull", Vector3.zero, shape, shape, false);
                Plate("Inside_" + shape.name, art.transform.parent, Vector3.zero, Quaternion.identity,
                    shape, part.ke, part.ce, false);
            }
        }
        static Cell[] ReadCells(VehicleVariant type)
        {
            var parts = new Cell[9];
            using (var file = typeof(GameHitBinding).Assembly.GetManifestResourceStream(type.Key + ".fuel"))
            using (var r = new BinaryReader(file))
            {
                if (r.ReadUInt32() != 0x314c4647)
                    throw new InvalidDataException("Fuel data");
                for (int i = 0; i < parts.Length; i++)
                {
                    string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32()));
                    var cell = new Cell { ke = r.ReadSingle(), ce = r.ReadSingle() };
                    var v = new Vector3[r.ReadInt32()];
                    var t = new int[r.ReadInt32() * 3];
                    for (int k = 0; k < v.Length; k++)
                        v[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int k = 0; k < t.Length; k++)
                        t[k] = r.ReadInt32();
                    cell.shape = new Mesh { name = name, vertices = v, triangles = t, hideFlags = HideFlags.HideAndDontSave };
                    cell.shape.RecalculateNormals();
                    cell.shape.RecalculateBounds();
                    parts[i] = cell;
                }
                if (file.Position != file.Length)
                    throw new InvalidDataException("Fuel cell count " + type.Key);
            }
            return parts;
        }
    }
}
