using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Effects;
using UnityEngine;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        readonly List<Room> volumes = new List<Room>();
        // Compartment's damage, fire, exits, and rack clusters already hold the
        // component identity. Replace its volume, leaving no old hull behind.
        sealed class Room
        {
            internal MeshCollider collider;
            internal MeshFilter filter;
            internal Transform frame, parent;
            internal Mesh old, oldArt, shape;
            internal Vector3 position, scale;
            internal Quaternion rotation;
            internal void Pose()
            {
                if (!frame || !collider || !parent || collider.transform.parent != parent)
                    return;
                var tf = collider.transform;
                tf.SetPositionAndRotation(frame.position, frame.rotation);
                var s = parent.lossyScale;
                var f = frame.lossyScale;
                if (Mathf.Abs(s.x * s.y * s.z) > 1e-6f)
                    tf.localScale = new Vector3(f.x / s.x, f.y / s.y, f.z / s.z);
            }
            internal void Release()
            {
                if (!collider)
                    return;
                if (collider.sharedMesh == shape)
                    collider.sharedMesh = old;
                if (filter && filter.sharedMesh == shape)
                    filter.sharedMesh = oldArt;
                var tf = collider.transform;
                if (tf.parent != parent)
                    return;
                tf.localPosition = position;
                tf.localRotation = rotation;
                tf.localScale = scale;
            }
        }
        // Inner sections of the Trio floor, rear deck, sloping nose, ring
        // and roof in the same frame as the Trio shell mesh.
        Mesh Volume(string name)
        {
            var rings = new List<Vector3[]>();
            void Hull(float z, float floor, float roof, float width = 1.004f)
            {
                rings.Add(new[] { P(-width, floor, z), P(width, floor, z), P(width, roof, z), P(-width, roof, z) });
            }
            bool m = view.Rig.Variant.Is62;
            float partition = m ? -1.2f : -1.04f;
            if (name == "Engine")
            {
                Hull(m ? -3.08f : -2.81f, .57f, 1.388f);
                Hull(m ? -2.53f : -2.35f, .48f, 1.436f);
                Hull(partition, .48f, m ? 1.50f : 1.445f);
            }
            else if (name == "Hull")
            {
                Hull(partition, .48f, m ? 1.50f : 1.445f);
                Hull(m ? 2.04f : 1.89f, .48f, m ? 1.50f : 1.445f);
                Hull(m ? 2.53f : 2.38f, .48f, m ? 1.19f : 1.14f);
                Hull(m ? 2.99f : 2.84f, .86f, m ? .91f : .87f);
            }
            else if (name == "Turret")
            {
                var axis = view.Rig["bone_turret"];
                void Level(float height, float width, float length)
                {
                    var row = new Vector3[32];
                    for (int i = 0; i < row.Length; i++)
                    {
                        float a = i * Mathf.PI / 16f;
                        row[i] = axis.pivot + axis.basis * P(width * Mathf.Sin(a), height, length * Mathf.Cos(a) - .068f);
                    }
                    rings.Add(row);
                }
                Level(-.063f, m ? 1.126f : .978f, m ? 1.212f : 1.044f);
                Level(.31f, m ? 1.063f : .965f, m ? 1.061f : 1.027f);
                Level(m ? .556f : .605f, .765f, .86f);
            }
            else
                throw new InvalidDataException(name);
            var faces = new List<int>();
            var points = rings.SelectMany(r => r).ToArray();
            var center = points.Aggregate(Vector3.zero, (p, q) => p + q) / points.Length;
            void Triangle(int a, int b, int c)
            {
                var n = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                bool reverse = Vector3.Dot(n, points[a] - center) < 0;
                faces.Add(a);
                faces.Add(reverse ? c : b);
                faces.Add(reverse ? b : c);
            }
            int count = rings[0].Length;
            for (int j = 0; j < rings.Count - 1; j++)
                for (int i = 0; i < count; i++)
                {
                    int a = j * count + i, b = j * count + (i + 1) % count;
                    Triangle(a, b, b + count);
                    Triangle(a, a + count, b + count);
                }
            for (int i = 2; i < count; i++)
            {
                int last = points.Length - count;
                Triangle(0, i - 1, i);
                Triangle(last, last + i, last + i - 1);
            }
            return Section("Trio " + name + " room", points, faces);
        }
        void BindCompartments(IEnumerable<Collider> cells)
        {
            foreach (var mc in cells.OfType<MeshCollider>().Where(c => c.CompareTag("Compartment") && c.GetComponent<Compartment>()))
            {
                string n = mc.name.ToLowerInvariant();
                string name = n.Contains("turret") ? "Turret" : n.Contains("engine") ? "Engine" : "Hull";
                var tf = mc.transform;
                var filter = mc.GetComponent<MeshFilter>();
                var frame = name == "Turret" ? view.InteriorArt["gunner_xray"].transform.parent : view.Rig.root;
                var room = new Room
                {
                    collider = mc,
                    filter = filter,
                    frame = frame,
                    parent = tf.parent,
                    position = tf.localPosition,
                    rotation = tf.localRotation,
                    scale = tf.localScale,
                    old = mc.sharedMesh,
                    oldArt = filter ? filter.sharedMesh : null,
                    shape = Volume(name)
                };
                volumes.Add(room);
                mc.sharedMesh = room.shape;
                if (filter)
                    filter.sharedMesh = room.shape;
                room.Pose();
                custom.Add(mc);
                mc.enabled = true;
            }
            if (volumes.Count != 3)
                throw new InvalidDataException("Trio compartment identities");
        }
    }
}
