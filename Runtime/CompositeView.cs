using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kare.Trio
{
    internal sealed class CompositeView : MonoBehaviour
    {
        internal readonly Dictionary<string, MeshFilter> InteriorArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, MeshFilter> HitArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, Mesh> Query = new Dictionary<string, Mesh>();
        internal ExteriorRig Rig
        {
            get; private set;
        }
        internal bool CompositeBound;
        public bool Inspecting
        {
            get; private set;
        }
        readonly List<Material> palette = new List<Material>();
        readonly Dictionary<Color, Material> finishes = new Dictionary<Color, Material>();
        readonly List<Renderer> sections = new List<Renderer>();
        readonly Dictionary<Renderer, Material[]> exterior = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<int, Material[]> veil = new Dictionary<int, Material[]>();
        readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        // Both modes use the exact same Transform, MeshFilter and active state.
        // This also keeps disabled/spent rounds hidden across inspection changes.
        readonly Dictionary<Renderer, Material> ammunition = new Dictionary<Renderer, Material>();
        internal Material LoadedMetal
        {
            get; private set;
        }
        internal void FitRounds(Material metal)
        {
            LoadedMetal = metal;
            foreach (var kv in InteriorArt)
            {
                if (!kv.Key.StartsWith("aps_ammo_", StringComparison.Ordinal))
                    continue;
                var r = kv.Value.GetComponent<MeshRenderer>();
                ammunition.Add(r, r.sharedMaterial);
                ShowRound(r, Inspecting);
            }
            if (ammunition.Count != 8)
                throw new InvalidOperationException("Incomplete AMD countermeasures");
        }
        void ShowRound(Renderer r, bool inspect)
        {
            r.sharedMaterial = inspect ? ammunition[r] : LoadedMetal;
            r.shadowCastingMode = inspect ? ShadowCastingMode.Off : ShadowCastingMode.On;
            r.receiveShadows = !inspect;
            r.enabled = true;
        }
        int showingLayer = -1;
        Shader shader;
        Material Make(Shader shader, string name, Color tint, bool ghost)
        {
            var m = new Material(shader) { name = Rig.Variant.Key + "_" + name };
            palette.Add(m);
            if (!ghost)
                tint = new Color(tint.r * .84f, tint.g * .84f, tint.b * .84f, tint.a);
            m.color = tint;
            m.SetFloat("_Metallic", ghost ? 0f : .16f);
            m.SetFloat("_Glossiness", ghost ? .12f : .32f);
            if (tint.a < .999f)
            {
                m.SetFloat("_Mode", 2);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = (int)RenderQueue.Transparent + (ghost ? 0 : 5);
            }
            // Preserve the collection colours under the dim lighting in the showcase.
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", tint.linear * (ghost ? .09f : .165f));
            return m;
        }

        internal static Color Tint(string name, bool composite)
        {
            if (composite)
            {
                if (name == "H12" || name.Contains("0C"))
                    return new Color(.32f, .45f, .51f);
                if (name == "H01" || name.Contains("0A") || name.Contains("0B"))
                    return new Color(.55f, .66f, .68f);
                int index = int.Parse(name.Substring(name.StartsWith("H") ? 1 : 2, 2));
                return index % 2 == 0 ? new Color(.29f, .59f, .67f) : new Color(.77f, .66f, .48f);
            }
            if (name.StartsWith("ammo_"))
                return new Color(.90f, .51f, .18f);
            if (name.StartsWith("aps_"))
                return name.StartsWith("aps_ammo") ? new Color(1, .32f, .22f) : new Color(.22f, .54f, .78f);
            if (name.StartsWith("fuel"))
                return new Color(.83f, .68f, .18f);
            if (name == "commander_xray" || name == "driver_xray" || name == "loader_xray" || name == "gunner_xray")
                return new Color(.52f, .77f, .39f);
            if (name.StartsWith("optic"))
                return new Color(.26f, .71f, .96f);
            return new Color(.62f, .59f, .59f);
        }
        internal Transform Frame(string group)
        {
            if (groups.TryGetValue(group, out var t))
                return t;
            var joint = Rig[group == "Turret" ? "bone_turret" : group == "Gun" ? "bone_gun" : group == "Roof" ? "bone_mg_aa_v_01" : group == "Breech" ? "bone_gun_barrel" : "骨骼"];
            t = new GameObject("Sections " + group).transform;
            joint.Mount(t, Vector3.zero);
            groups.Add(group, t);
            return t;
        }
        internal MeshFilter Part(string name, string group, Vector3 pivot, Mesh display, Mesh hit, bool composite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Frame(group), false);
            go.transform.localPosition = pivot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = display;
            var r = go.AddComponent<MeshRenderer>();
            var tint = Tint(name, composite);
            // Per face, so the entire stack still reveals the modules behind it.
            if (composite)
            {
                bool casing = name == "H01" || name == "H12" || name.Contains("0A") || name.Contains("0B") || name.Contains("0C");
                tint.a = name.Contains("0C") ? .41f : casing ? .32f : name.StartsWith("H") ? .085f : .14f;
            }
            if (!finishes.TryGetValue(tint, out var mat))
                finishes[tint] = mat = Make(shader, name, tint, false);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = Inspecting;
            go.layer = Inspecting ? showingLayer : gameObject.layer;
            sections.Add(r);
            (composite ? HitArt : InteriorArt).Add(name, mf);
            Query.Add(name, hit);
            return mf;
        }
        public void Initialize(AssetSet.Model armor, AssetSet.Model inside, ExteriorRig rig, Func<AssetSet.Part, Mesh> load, Dictionary<string, Mesh> queries)
        {
            Rig = rig;
            shader = Shader.Find("Standard");
            var glass = Make(shader, "InspectionShell", new Color(.41f, .54f, .63f, .054f), true);
            // At this stage the hierarchy contains only exterior surfaces, including the flexible cover.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var materials = exterior[r] = r.sharedMaterials;
                if (!veil.ContainsKey(materials.Length))
                {
                    var v = veil[materials.Length] = new Material[materials.Length];
                    for (int i = 0; i < v.Length; i++)
                        v[i] = glass;
                }
            }
            foreach (var block in new[] { inside, armor })
                foreach (var p in block.parts)
                {
                    var display = load(p);
                    var pivot = new Vector3(p.pivot[0], p.pivot[1], p.pivot[2]);
                    Part(p.name, p.name == "cannon_breech_xray" ? "Breech" : p.group, pivot, display, queries[p.file], block == armor);
                }
        }
        public void SetNativeInspection(bool show, int layer)
        {
            if (show && (layer < 0 || layer > 31) || Inspecting == show && (!show || layer == showingLayer))
                return;
            Inspecting = show;
            showingLayer = show ? layer : -1;
            foreach (var r in sections)
                if (r)
                {
                    r.gameObject.layer = show ? layer : gameObject.layer;
                    r.enabled = show;
                }
            foreach (var r in ammunition.Keys)
                if (r)
                    ShowRound(r, show);
            foreach (var pair in exterior)
                if (pair.Key)
                {
                    pair.Key.sharedMaterials = show ? veil[pair.Value.Length] : pair.Value;
                    pair.Key.shadowCastingMode = show ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
        }
        void OnDestroy()
        {
            foreach (var mat in palette)
                if (mat)
                    Destroy(mat);
        }
    }
}
