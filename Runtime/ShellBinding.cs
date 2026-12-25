using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kare.Trio
{
    // Low-poly collision skin in the exported model frame. Individual panels
    // are open on their inner face. There is no second donor hull under them.
    internal sealed partial class GameHitBinding
    {
        void BuildShells()
        {
            var rig = view.Rig;
            var variant = rig.Variant;
            bool m = variant.Is62;
            var hull = rig.root;
            var turret = view.Frame("Turret");
            var gun = view.Frame("Gun");
            var tube = view.Frame("Breech");
            float dx = m ? 1.046f : 1.018f, back = m ? -3.105f : -2.814f, floor = m ? .468f : .46f, top = m ? 1.516f : 1.455f;
            float nose = m ? 3.079f : 2.931f, chin = m ? .95f : .892f, slope = m ? 2.102f : 1.954f;
            int[] seq = { 0, 1, 2, 0, 2, 3 };
            MeshCollider Panel(string id, Transform parent, float ke, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, bool angle = true)
            {
                var quad = Section(id, new[] { a, b, c, d }, Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0 ? seq : new[] { 0, 2, 1, 0, 3, 2 });
                return shells[id] = Plate(id, parent, Vector3.zero, Quaternion.identity, quad, ke, ke, angle);
            }
            MeshCollider End(string id, float z1, float y1, float z2, float y2, float ke, Vector3 normal, bool angle = true) =>
                Panel(id, hull, ke, P(-dx, y1, z1), P(dx, y1, z1), P(dx, y2, z2), P(-dx, y2, z2), normal, angle);
            var basePlate = End("Upper hull", nose, chin, slope, top, 200, Vector3.forward, false);
            AddLayer(basePlate, Zone.Hull, Kind.Foundation);
            End("Bow", nose - .59f, floor, nose, chin, 100, Vector3.forward);
            End("Rear", back, floor, back - .076f, top, 45, Vector3.back);
            End("Floor", back, floor, nose - .59f, floor, 20, Vector3.down);
            End("Power pack deck", back - .076f, top, m ? -1.18f : -1.012f, top, 25, Vector3.up);
            End("Front deck", m ? 1.42f : 1.16f, top, slope, top, 30, Vector3.up);
            Vector3 center = rig["bone_turret"].pivot;
            float wide = m ? 1.252f : 1.127f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                float x = side * dx;
                string n = i == 0 ? "Left" : "Right";
                Vector3 normal = Vector3.right * side;
                Panel(n + " hull", hull, 80, P(x, floor, back), P(x, top, back - .076f), P(x, top, slope), P(x, floor, slope), normal);
                Panel(n + " nose", hull, 80, P(x, floor, slope), P(x, top, slope), P(x, chin, nose), P(x, floor, nose - .59f), normal);
                float outer = side * (m ? 1.69f : 1.68f);
                Panel(n + " skirt", hull, 5, P(outer, .69f, back), P(outer, 1.25f, back), P(outer, 1.25f, nose), P(outer, .69f, nose), normal);
                string suffix = i == 0 ? "l" : "r";
                var track = rig.Mesh("track_" + suffix);
                var shape = rig.Query("track_" + suffix);
                shells[n + " track"] = Plate(n + " track", track, Vector3.zero, Quaternion.identity, shape, 20, 20, false);
                for (int j = 1; j <= 5; j++)
                {
                    string name = "wheel_" + suffix + "_" + j.ToString("00");
                    var tire = rig.Mesh(name);
                    shells[name] = Plate(name, tire, Vector3.zero, Quaternion.identity, rig.Query(name), 18, 18, false);
                }
                if (!variant.HasAPS)
                {
                    string key = m ? "ex_armor_turret_" + suffix + "_01" : i == 0 ? "ex_armor_02" : "ex_armor_01";
                    var art = rig.Mesh(key);
                    var skin = Plate(n + " brow", art, Vector3.zero, Quaternion.identity, rig.Query(key), 26, 26, false);
                    AddLayer(skin, i == 0 ? Zone.Left : Zone.Right, Kind.Brow);
                    shells[n + " brow"] = skin;
                }
            }
            // The ring and its deck border use matching vertices. The patch
            // in the frontal arc acts as a collar if the moving mantlet rises.
            const int sectors = 32;
            var ring = new List<Vector3>();
            var cap = new List<Vector3>();
            var capFaces = new List<int>();
            for (int i = 0; i < sectors; i++)
            {
                float a = 2 * Mathf.PI * i / sectors;
                Vector3 radial = P(Mathf.Sin(a), 0, Mathf.Cos(a));
                Vector3 rim = center + P(radial.x * (m ? 1.09f : .987f), 0, radial.z * (m ? 1.19f : 1.08f));
                float z = radial.z > 0 ? (m ? 1.42f : 1.16f) : (m ? -1.18f : -1.012f);
                float dist = Mathf.Min(dx / Mathf.Max(.00001f, Mathf.Abs(radial.x)), Mathf.Abs(z - center.z) / Mathf.Max(.00001f, Mathf.Abs(radial.z)));
                ring.Add(P(rim.x, top, rim.z));
                ring.Add(P(radial.x * dist, top, center.z + radial.z * dist));
                float span = radial.z > 0 ? (m ? 1.27f : 1.146f) : (m ? 1.38f : 1.26f);
                for (int j = 0; j < 4; j++)
                {
                    float scale = j == 0 ? .92f : j == 1 ? 1 : j == 2 ? .91f : .68f;
                    float height = j == 0 ? -.018f : j == 1 ? .166f : j == 2 ? .415f : (m ? .602f : .663f);
                    cap.Add(center + P(radial.x * wide * scale, height, radial.z * span * scale));
                }
            }
            for (int i = 0; i < sectors; i++)
            {
                int a = i * 4, b = ((i + 1) % sectors) * 4;
                int sector = Math.Min(i, sectors - 1 - i);
                Panel("Ring border " + i, hull, 28, ring[a / 2], ring[b / 2], ring[b / 2 + 1], ring[a / 2 + 1], Vector3.up);
                if (i > 0 && i < sectors - 1)
                    capFaces.AddRange(new[] { 3, a + 3, b + 3 });
                for (int j = 0; j < 3; j++)
                {
                    bool gap = sector < 2 && j < 2;
                    float value = gap ? (m ? 195 : 180) : j == 2 ? 72 : sector < 6 ? (m ? 210 : 200) : sector < 12 ? 105 : 65;
                    var skin = Panel("Cast " + i + "." + j, turret, value, cap[a + j], cap[b + j], cap[b + j + 1], cap[a + j + 1],
                        (cap[a + j] + cap[b + j]) * .5f - center, false);
                    if (sector < 9)
                        AddLayer(skin, i < 16 ? Zone.Right : Zone.Left, Kind.Foundation);
                }
            }
            var roof = Section("Roof", cap.ToArray(), capFaces);
            shells["Roof"] = Plate("Roof", turret, Vector3.zero, Quaternion.identity, roof, 32, 32, true);
            float mantel = m ? 1.53f : 1.257f;
            Vector3 M(float x, float y) => P(x, y, mantel);
            // Fit the mobile plate to the central mask. The surrounding
            // stationary collar and the authored cheeks remain separate.
            float left = m ? -.218f : -.184f, right = m ? .218f : variant.HasAPS ? .322f : .291f;
            float low = m ? 1.536f : 1.485f, high = m ? 2.014f : 2.001f;
            var shield = Panel("Mantlet", gun, m ? 195 : 180, M(left, low), M(right, low), M(right, high), M(left, high), Vector3.forward, false);
            AddLayer(shield, Zone.Left, Kind.Shield);
            var bore = rig["emtr_gun_flame"].pivot;
            var pts = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                var q = P(Mathf.Sin(a), Mathf.Cos(a), 0);
                pts.Add(P(bore.x, bore.y, mantel) + q * .096f);
                pts.Add(bore + q * .077f);
                int a0 = i * 2, a1 = (i + 1) % 16 * 2;
                tri.AddRange(new[] { a0, a0 + 1, a1 + 1, a0, a1 + 1, a1 });
            }
            shells["Barrel"] = Plate("Barrel", tube, Vector3.zero, Quaternion.identity, Section("Tube", pts.ToArray(), tri), 25, 25, false);
        }
    }
}
