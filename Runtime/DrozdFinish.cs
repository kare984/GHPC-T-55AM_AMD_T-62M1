using System;
using UnityEngine;
namespace Kare.Trio
{
    internal sealed partial class AssetSet
    {
        // The supplied section meshes have a hatch material. Their vertices are
        // already seated in all eight bores. Leave their positions untouched.
        void FinishRound(Mesh mesh, Part part, Vector3[] points)
        {
            int slot = int.Parse(part.name.Substring(9, 2));
            var socket = manifest.bones["emtr_gun_flame_" + (slot + 1).ToString("D2")];
            var d = (V(socket.tail) - V(socket.pivot)).normalized;
            float far = float.NegativeInfinity;
            foreach (var v in points)
                far = Mathf.Max(far, Vector3.Dot(v, d));
            var uv = new Vector2[points.Length];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(Mathf.Clamp01((far - Vector3.Dot(points[i], d)) / .84f), .5f);
            mesh.uv = uv;
        }
        // The tube casting ends in an open annulus behind the original
        // smaller breech. Retain the bore, shadows and recessed original cap.
        // One display-only insert on the turret, shared across all AMD models.
        void FitLiners(ExteriorRig rig)
        {
            const string key = "Drozd tube liners";
            if (!meshes.TryGetValue(key, out var mesh))
            {
                float[] depth = { .584f, .585f, .603f, .605f, .566f, .565f, .593f, .594f };
                const int n = 32;
                var points = new Vector3[8 * (3 * n + 1)];
                var normals = new Vector3[points.Length];
                var indices = new int[8 * n * 9];
                for (int i = 0; i < depth.Length; i++)
                {
                    var tube = rig["emtr_gun_flame_" + (i + 2).ToString("D2")];
                    var normal = tube.basis * Vector3.forward;
                    int j = i * (3 * n + 1);
                    points[j] = tube.pivot - normal * (depth[i] - .133f);
                    normals[j] = normal;
                    for (int k = 0; k < n; k++)
                    {
                        float t = 2 * Mathf.PI * k / n;
                        points[j + 1 + k] = points[j] + tube.basis * new Vector3(.0633f * Mathf.Cos(t), .0633f * Mathf.Sin(t), 0);
                        normals[j + 1 + k] = normal;
                        int tri = (i * n + k) * 9;
                        int next = (k + 1) % n;
                        indices[tri] = j;
                        indices[tri + 1] = j + 1 + k;
                        indices[tri + 2] = j + 1 + next;
                        // The back of each sleeve is cut by the join between
                        // castings. Bridge that seam from inside, behind the mouth.
                        var radial = tube.basis * new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0);
                        int low = j + 1 + n, high = low + n;
                        points[low + k] = points[j] + radial * .0603f - normal * .003f;
                        points[high + k] = points[j] + radial * .0603f + normal * .171f;
                        normals[low + k] = normals[high + k] = -radial;
                        indices[tri + 3] = low + k;
                        indices[tri + 4] = high + k;
                        indices[tri + 5] = low + next;
                        indices[tri + 6] = low + next;
                        indices[tri + 7] = high + k;
                        indices[tri + 8] = high + next;
                    }
                }
                mesh = new Mesh { name = key, vertices = points, normals = normals, triangles = indices };
                mesh.RecalculateBounds();
                meshes.Add(key, mesh);
            }
            if (!materials.TryGetValue(key, out var mat))
            {
                mat = new Material(Shader.Find("Standard")) { name = key, color = new Color(.072f, .068f, .062f), enableInstancing = true };
                mat.SetFloat("_Glossiness", .06f);
                mat.SetFloat("_Metallic", 0);
                materials.Add(key, mat);
            }
            var go = new GameObject(key) { layer = rig.root.gameObject.layer };
            rig["bone_turret"].Mount(go.transform, Vector3.zero);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        Material LoadedFinish()
        {
            const string key = "Drozd round finish";
            if (materials.TryGetValue(key, out var old))
                return old;
            const int n = 1024;
            var map = new Texture2D(n, 4, TextureFormat.RGBA32, true, false) { name = key, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            textures.Add(key, map);
            var pixels = new Color32[n * 4];
            for (int i = 0; i < n; i++)
            {
                float mm = (i + .5f) / n * 840;
                Color32 gray = new Color32(78, 76, 62, 255), rim = new Color32(110, 103, 85, 255);
                Color32 joint = new Color32(39, 39, 33, 255), body = new Color32(72, 73, 56, 255);
                var c = mm < 4.8f ? joint : mm < 10f ? rim : mm < 16 ? gray : mm < 18 ? joint : mm < 45.8f ? new Color32(90, 86, 69, 255) :
                    mm < 48 ? rim : mm < 53 ? joint : mm < 88 ? body : mm < 92 ? rim : mm < 101 ? joint : mm < 280 ? gray : mm < 300 ? joint : body;
                for (int r = 0; r < 4; r++)
                    pixels[r * n + i] = c;
            }
            map.SetPixels32(pixels);
            map.Apply(true, true);
            var mat = new Material(Shader.Find("Standard")) { name = key, mainTexture = map, enableInstancing = true };
            mat.SetFloat("_Glossiness", .235f);
            mat.SetFloat("_Metallic", .23f);
            materials.Add(key, mat);
            return mat;
        }
    }
}
