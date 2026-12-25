using UnityEngine;
using UnityEngine.Rendering;
using GHPC;

namespace Kare.Trio
{
    // Visual only. No rigid bodies, colliders, blast damage or audio sources.
    // Use one short-lived root per event and share the two billboard materials.
    internal static class DrozdEffects
    {
        static Material smoke, flash;

        static Material Surface(bool fire)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Standard Unlit");
            if (!shader || !shader.isSupported)
                return null;
            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = fire ? "Drozd glow" : "Drozd vapour",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixel = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size, v = (y + .5f) / size;
                    float r = new Vector2(u - .5f, v - .5f).magnitude * 2f;
                    float noise = .53f * Mathf.PerlinNoise(2 + u * 4, 6 + v * 4)
                               + .31f * Mathf.PerlinNoise(4 + u * 10, 3 + v * 10)
                               + .16f * Mathf.PerlinNoise(11 + u * 24, 7 + v * 24);
                    float mask = (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.66f, .995f, r)));
                    float power = Mathf.Clamp01((.91f - r) * 1.45f + (noise - .5f) * (fire ? 1.01f : 1.18f));
                    float value = .46f + noise * .58f + .11f * v;
                    float core = Mathf.Clamp01(power * 1.42f - .36f);
                    pixel[y * size + x] = fire ?
                        new Color(1, Mathf.Lerp(.56f, 1, core), Mathf.Lerp(.04f, .87f, core * core), power * power * mask) :
                        new Color(value, value, value, mask * power);
                }
            tex.SetPixels32(pixel);
            tex.Apply(true, true);
            var m = new Material(shader) { name = tex.name, mainTexture = tex, renderQueue = fire ? 3040 : 3000 };
            if (m.HasProperty("_Color"))
                m.color = fire ? new Color(1.95f, 1.62f, 1.08f) : Color.white;
            if (m.HasProperty("_ZWrite"))
                m.SetInt("_ZWrite", 0);
            return m;
        }
        internal static void Release()
        {
            foreach (var mat in new[] { flash, smoke })
                if (mat)
                {
                    if (mat.mainTexture)
                        Object.Destroy(mat.mainTexture);
                    Object.Destroy(mat);
                }
            flash = smoke = null;
        }

        static GameObject Child(Transform parent, string name, Vector3 point, Vector3 axis)
        {
            var go = new GameObject("Drozd " + name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(axis));
            return go;
        }

        enum Kind
        {
            Gas, Ignition, Flash, Smoke, Sparks
        }

        static void Puff(Transform root, Kind kind, Vector3 point, Vector3 axis, int count, float width, float speed, float life)
        {
            bool sparks = kind == Kind.Sparks, gas = kind == Kind.Gas, flame = kind == Kind.Ignition;
            bool fire = sparks || flame || kind == Kind.Flash;
            var mat = fire ? flash : smoke;
            if (!mat)
                return;
            var go = Child(root, kind.ToString(), point, axis);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = .1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .59f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .28f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(width * .48f, width);
            if (!sparks)
                main.startRotation = new ParticleSystem.MinMaxCurve(-3.14f, 3.14f);
            main.maxParticles = count;
            main.gravityModifier = sparks ? .89f : fire ? 0f : -.091f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = gas || flame ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            if (gas || flame)
                shape.angle = gas ? 18 : 13;
            shape.radius = gas || flame ? .034f : fire ? .13f : .17f;
            var tint = ps.colorOverLifetime;
            tint.enabled = true;
            var g = new Gradient();
            var start = fire ? Color.white : gas ? new Color(.66f, .65f, .62f) : new Color(.32f, .29f, .255f);
            var middle = fire ? new Color(1f, .76f, .49f) : gas ? new Color(.66f, .65f, .61f) : new Color(.46f, .44f, .41f);
            var end = fire ? new Color(.86f, .34f, .09f) : new Color(.62f, .6f, .56f);
            g.SetKeys(new[] { new GradientColorKey(start, 0), new GradientColorKey(middle, .29f), new GradientColorKey(end, 1) },
                new[]{new GradientAlphaKey(fire?.92f:.39f,0),new GradientAlphaKey(fire?.76f:.33f,.28f),
                      new GradientAlphaKey(fire?.35f:.11f,.65f),new GradientAlphaKey(0,1)});
            tint.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, fire ? 1f : .36f, 1, sparks ? .18f : fire ? 1.66f : 2.25f));
            if (!fire)
            {
                var slow = ps.limitVelocityOverLifetime;
                slow.enabled = true;
                slow.limit = .8f;
                slow.dampen = .14f;
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = fire ? 2 : 1;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 1.5f;
            if (sparks)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = .019f;
                r.lengthScale = 1.1f;
            }
            ps.Play();
            ps.Emit(count);
        }

        internal static void Launch(MeshFilter model, Vector3 origin, Vector3 axis, Material metal, Vector3 contact, bool success)
        {
            if (!smoke)
                smoke = Surface(false);
            if (!flash)
                flash = Surface(true);
            var fx = new GameObject("Drozd discharge");
            var flight = fx.AddComponent<DrozdFlight>();
            flight.Origin = origin;
            flight.Axis = axis.normalized;
            flight.Point = contact;
            flight.Intercept = success;
            var go = Child(fx.transform, "flight", model.transform.position, axis);
            go.transform.rotation = model.transform.rotation;
            go.transform.localScale = model.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = model.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = metal;
            flight.Round = go.transform;
            flight.Initial = go.transform.position;
            Puff(fx.transform, Kind.Ignition, origin + axis * .105f, axis, 9, .275f, 7f, .088f);
            Puff(fx.transform, Kind.Gas, origin + axis * .07f, axis, 22, .47f, 6.2f, 1.16f);
            flight.Glow = Child(fx.transform, "brief light", origin + axis * .24f, axis).AddComponent<Light>();
            flight.Glow.type = LightType.Point;
            flight.Glow.shadows = LightShadows.None;
            flight.Glow.color = new Color(1f, .62f, .24f);
            flight.Glow.range = 2.1f;
            flight.Glow.intensity = 2.2f;
        }
        internal static void Burst(Transform fx, Vector3 point, Vector3 axis, bool success)
        {
            // A miss can expend a tube, but must never simulate a second impact.
            Puff(fx, Kind.Flash, point, axis, success ? 12 : 6, success ? 1.05f : .55f, 9.6f, success ? .169f : .12f);
            Puff(fx, Kind.Sparks, point, axis, success ? 55 : 12, .044f, success ? 27 : 13, .32f);
            Puff(fx, Kind.Smoke, point, axis, success ? 46 : 14, success ? 1.40f : .61f, 6.8f, success ? 2.1f : 1.12f);
        }
    }

    internal sealed class DrozdFlight : MonoBehaviour
    {
        internal Transform Round;
        internal Vector3 Initial, Origin, Axis, Point;
        internal Light Glow;
        internal bool Intercept;
        internal float age;
        bool burst;
        void Update()
        {
            if (AarController.InAar)
            {
                Destroy(gameObject);
                return;
            }
            age += Time.deltaTime;
            if (age > 2.34f)
            {
                Destroy(gameObject);
                return;
            }
            const float flare = .072f;
            if (age < flare)
            {
                // Exit the tube on its authored axis, then traverse the remaining
                // gap to the game's already-resolved encounter in a brief flash.
                float t = age / flare;
                float forward = Mathf.Min(1.4f, (Point - Origin).magnitude * .4f);
                Vector3 start = Initial + Axis * (forward * 2 * t);
                Vector3 end = Intercept ? Point : Origin + Axis * forward * 1.7f;
                if (Round)
                    Round.position = Vector3.Lerp(start, end, Mathf.InverseLerp(.48f, 1f, t));
                if (Glow)
                    Glow.intensity = 2.2f * (1 - t);
                return;
            }
            if (!burst)
            {
                burst = true;
                if (Round)
                    Round.gameObject.SetActive(false);
                var point = Intercept ? Point : Origin + Axis * Mathf.Min(2.38f, (Point - Origin).magnitude * .68f);
                if (Glow)
                {
                    Glow.transform.position = point;
                    Glow.range = Intercept ? 5.9f : 2.4f;
                }
                DrozdEffects.Burst(transform, point, Axis, Intercept);
            }
            if (Glow)
            {
                float t = Mathf.Clamp01(1 - (age - flare) / .137f);
                Glow.intensity = (Intercept ? 5.6f : 2.3f) * t * t;
                if (t <= 0)
                {
                    Glow.enabled = false;
                    Glow = null;
                }
            }
        }
    }
}
