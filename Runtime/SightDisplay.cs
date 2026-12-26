using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Kare.Trio
{
    // The two optical drums and the Volna plate are drawn at the actual
    // camera scale. Only the moving drum layer changes with the range scale.
    internal sealed class SightDisplay
    {
        internal const float PivotY = -250f;
        internal sealed class Drawing
        {
            internal readonly Vector4[] centre, fixedMarks, drum, rings, instruments;
            internal struct Tick
            {
                internal float angle;
                internal int start, stroke, end;
            }
            internal readonly Tick[][] ticks = new Tick[5][];
            internal readonly float[] radius = new float[5];
            static int Count(BinaryReader r, int max = 3000)
            {
                int n = r.ReadInt32();
                if (n < 0 || n > max)
                    throw new InvalidDataException("Sight count");
                return n;
            }
            static Vector4[] Strokes(BinaryReader r)
            {
                var lines = new Vector4[Count(r)];
                for (int i = 0; i < lines.Length; i++)
                    lines[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                return lines;
            }
            internal Drawing(BinaryReader r)
            {
                centre = Strokes(r);
                fixedMarks = Strokes(r);
                drum = Strokes(r);
                rings = Strokes(r);
                instruments = Strokes(r);
                if (instruments.Length != (drum.Length == 0 ? 2 : 7))
                    throw new InvalidDataException("Sight panel count");
                if (drum.Length == 0)
                    return;
                int offset = 16;  // zero marker and its 14 outline strokes
                for (int k = 0; k < ticks.Length; k++)
                {
                    var row = ticks[k] = new Tick[Count(r, 40) + 1];
                    radius[k] = r.ReadSingle();
                    if (row.Length < 2 || !(radius[k] > 150f && radius[k] < 200f))
                        throw new InvalidDataException("Drum radius");
                    for (int i = 1; i < row.Length; i++)
                    {
                        float a = r.ReadSingle();
                        if (!(a > row[i - 1].angle && a < 180f))
                            throw new InvalidDataException("Drum graduation");
                        int stroke = offset + Count(r, 1), end = stroke + Count(r, 64);
                        row[i] = new Tick { angle = a, start = offset, stroke = stroke, end = end };
                        offset = end;
                    }
                }
                if (offset != drum.Length)
                    throw new InvalidDataException("Incomplete drum graphics");
            }
            internal bool TryRead(float range, int row, out float angle, out int graduation)
            {
                angle = 0;
                graduation = 0;
                var line = ticks[row];
                if (line == null || line.Length < 2)
                    return false;
                // Every table is now indexed in hundreds of metres. The true
                // angular spacing of each engraved row is retained by the importer.
                float step = Mathf.Clamp(range * .01f, 0f, 99f);
                // Some rows are short (e.g. PKT ends at 10). Keep the
                // UI readout equal to the native setting. Beyond the last
                // engraving, move the end just out of view and show only
                // the requested index. This never modifies the game FCS.
                int last = line.Length - 1;
                if (step > last)
                {
                    graduation = Mathf.RoundToInt(step);
                    float gap = line[last].angle - line[last - 1].angle;
                    angle = line[last].angle + Mathf.Min(6f, (step - last) * gap);
                    return true;
                }
                int i = Mathf.Min((int)step, line.Length - 2);
                angle = Mathf.Lerp(line[i].angle, line[i + 1].angle, step - i);
                graduation = Mathf.RoundToInt(step);
                return true;
            }
        }
        static Drawing[] drawings;
        static void ReadDrawings()
        {
            if (drawings != null)
                return;
            using (var stream = typeof(SightDisplay).Assembly.GetManifestResourceStream("TrioOptics.bytes"))
            using (var r = new BinaryReader(stream))
            {
                if (new string(r.ReadChars(4)) != "GSV4")
                    throw new InvalidDataException("Reticle signature");
                var data = new[] { new Drawing(r), new Drawing(r), new Drawing(r) };
                if (stream.Position != stream.Length)
                    throw new InvalidDataException("Reticle length");
                drawings = data;
            }
        }
        Canvas canvas;
        SightLayer centre, fixedMarks, drum, aperture, meter;
        int width, height, plate = -1;
        float scale;
        SightLayer Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)) { layer = 5 };
            go.transform.SetParent(canvas.transform, false);
            var layer = go.AddComponent<SightLayer>();
            layer.raycastTarget = false;
            return layer;
        }
        void Build()
        {
            ReadDrawings();
            var top = new GameObject("Trio optical unit", typeof(RectTransform), typeof(Canvas)) { layer = 5 };
            canvas = top.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            centre = Layer("TShSM angular grid");
            drum = Layer("TShSM drum");
            fixedMarks = Layer("TShSM fixed");
            meter = Layer("TShSM range display");
            aperture = Layer("TShSM eyepiece");
            width = -1;
        }
        internal void Show(float fov, float range, int index, int row, float reported, bool invalid, bool ready, bool lit)
        {
            if (Screen.width <= 0 || Screen.height <= 0 || !(fov > 0f))
            {
                Hide();
                return;
            }
            if (!canvas)
                Build();
            if (!canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(true);
            float s = Screen.height / (2000f * Mathf.Tan(.5f * fov * Mathf.Deg2Rad));
            var draw = drawings[index];
            if (width != Screen.width || height != Screen.height || plate != index || Mathf.Abs(s - scale) > .002f)
            {
                width = Screen.width;
                height = Screen.height;
                scale = s;
                plate = index;
                // The AC drawing has two focal planes. Only the grid covering
                // the target subtends real angles. Its centre stays on the
                // optical axis. The drum, index and LEDs are in the eyepiece.
                bool nv = index == 2;
                var size = new Vector2(width, height);
                float instrument = nv ? Mathf.Max(s, Mathf.Min(height / 135.3f, width / 155f)) : Mathf.Min(height / 321f, width / 368f);
                centre.Setup(draw.centre, s, size, false, null, nv);
                fixedMarks.Setup(draw.fixedMarks, instrument, size, false, draw, nv);
                drum.Setup(draw.drum, instrument, Vector2.one * (415f * instrument), true, draw);
                aperture.Setup(null, instrument, size, false, null, nv);
                float lampScale = nv ? Mathf.Min(instrument, height / 128f, width / 154f) : instrument;
                meter.Setup(Array.Empty<Vector4>(), lampScale, size, false, draw, nv);
            }
            centre.SetLit(lit);
            fixedMarks.SetLit(lit);
            drum.SetLit(lit);
            meter.SetReading(Mathf.Clamp(Mathf.RoundToInt(reported * .1f), 0, 999), invalid, ready);
            bool active = draw.TryRead(range >= 0f ? range : 0f, row, out var angle, out var graduation);
            if (drum.gameObject.activeSelf != active)
                drum.gameObject.SetActive(active);
            if (active)
                drum.SetAngle(angle, row, graduation);
        }
        internal void Hide()
        {
            if (canvas && canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(false);
        }
        internal void Release()
        {
            Hide();
            if (canvas)
                UnityEngine.Object.Destroy(canvas.gameObject);
            canvas = null;
        }
    }

    internal sealed partial class SightLayer : Graphic
    {
        Vector4[] lines;
        float scale; bool moving, night, illuminated;

        internal void SetLit(bool lit)
        {
            if (illuminated == lit)
                return;
            illuminated = lit;
            SetVerticesDirty();
        }

        SightDisplay.Drawing face;
        internal void Setup(Vector4[] lines, float scale, Vector2 size, bool moving, SightDisplay.Drawing face = null, bool night = false)
        {
            this.lines = lines;
            this.scale = scale;
            this.moving = moving;
            this.face = face;
            this.night = night;
            rectTransform.sizeDelta = size;
            rectTransform.anchoredPosition = moving ? Vector2.down * (SightDisplay.PivotY * scale) : Vector2.zero;
            SetVerticesDirty();
        }
        float drumAngle;
        int activeRow = -1, activeMark;
        internal void SetAngle(float degrees, int row, int mark)
        {
            if (activeRow == row && activeMark == mark && Mathf.Abs(drumAngle - degrees) < .0001f)
                return;
            drumAngle = degrees;
            activeRow = row;
            activeMark = mark;
            SetVerticesDirty();
        }
        static void Strip(VertexHelper v, int i)
        {
            v.AddTriangle(i, i + 1, i + 2);
            v.AddTriangle(i + 2, i + 1, i + 3);
        }
        static void Pair(VertexHelper v, Vector2 a, Vector2 b, Color32 color)
        {
            v.AddVert(a, color, Vector2.zero);
            v.AddVert(b, color, Vector2.zero);
        }
        void Line(VertexHelper v, Vector2 a, Vector2 b, Color32 ink, float radius)
        {
            Vector2 d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x);
            a -= d * radius * .44f;
            b += d * radius * .44f;
            Vector2 outside = n * (radius + .54f), inside = n * (radius - .52f);
            int first = v.currentVertCount;
            var clear = ink;
            clear.a = 0;
            Pair(v, a - outside, b - outside, clear);
            Pair(v, a - inside, b - inside, ink);
            Pair(v, a + inside, b + inside, ink);
            Pair(v, a + outside, b + outside, clear);
            Strip(v, first);
            Strip(v, first + 2);
            Strip(v, first + 4);
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (lines == null)
            {
                Aperture(v);
                return;
            }
            if (reading != -2)
            {
                DrawInstruments(v);
                return;
            }
            float radius = night ? Mathf.Max(Mathf.Clamp(Screen.height * .00068f, .78f, 1.59f), scale * .089f) :
                face != null || moving ? Mathf.Max(.605f, scale * .163f) : Mathf.Clamp(scale * .127f, .66f, 1.69f);
            if (illuminated)
                radius = Mathf.Max(.82f, radius);
            Color32 ink = night || illuminated ? new Color32(255, 62, 48, 248) : new Color32(9, 10, 9, 246);
            if (moving)
            {
                DrawDrum(v, ink, radius);
                return;
            }
            if (night && face != null)
                ink = new Color32(255, 50, 50, 114);
            foreach (var line in lines)
                Line(v, new Vector2(line.x, -line.y) * scale, new Vector2(line.z, -line.w) * scale, ink, radius);
            if (face == null)
                return;
            var size = rectTransform.rect.size;
            float far = .51f * size.magnitude;
            foreach (var ring in face.rings)
            {
                if (ring.y == 0)
                    continue; // concentric bands are the optical mask, below
                var center = new Vector2(ring.x, -ring.y) * scale;
                float rad = ring.z * scale;
                if (Mathf.Abs(rad - center.magnitude) > far)
                    continue;
                const int count = 320;
                var prev = center + Vector2.right * rad;
                Color32 edge = night ? new Color32(12, 12, 10, 213) : new Color32(5, 5, 6, 255);
                for (int i = 1; i <= count; i++)
                {
                    float angle = i * 2f * Mathf.PI / count;
                    var next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rad;
                    if (prev.sqrMagnitude <= far * far)
                        Line(v, prev, next, edge, night ? Mathf.Max(.66f, .062f * scale) : Mathf.Max(.9f, .61f * scale));
                    prev = next;
                }
            }
        }
        void Aperture(VertexHelper v)
        {
            Vector2 size = rectTransform.rect.size;
            float radius = Mathf.Min(size.y * .83f, size.x * .468f);
            if (night)
                radius = Mathf.Min(radius, scale * 72.5f);
            // Retain the original wide daylight aperture, clipped at top and
            // bottom. The HUD's physical size must not restrict the view.
            else
                radius = scale * 172f;
            float width = night ? Mathf.Min(size.y * .1f, radius * .24f) : scale * 36f;
            const int divisions = 224, bands = 10;
            for (int j = 0; j <= bands; j++)
            {
                float r = radius + width * (j / (float)bands - .5f);
                float next = j == bands ? size.magnitude : r + width / bands;
                Color c = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, j / (float)bands));
                Color end = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, (j + 1) / (float)bands));
                for (int i = 0; i <= divisions; i++)
                {
                    float theta = i * (2f * Mathf.PI / divisions);
                    var dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                    v.AddVert(dir * r, c, Vector2.zero);
                    v.AddVert(dir * next, end, Vector2.zero);
                    if (i > 0)
                        Strip(v, v.currentVertCount - 4);
                }
            }
        }
    }
}
