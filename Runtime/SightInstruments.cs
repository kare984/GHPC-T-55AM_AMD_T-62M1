using UnityEngine;
using UnityEngine.UI;

namespace Kare.Trio
{
    // Solid TShSM daylight instruments. Dimensions are in eyepiece space
    // (positive y down), independent of the selected optical magnification.
    internal sealed partial class SightLayer
    {
        static readonly Color32 black = new Color32(0, 0, 0, 255);
        static readonly Color32 green = new Color32(0, 255, 53, 255);
        static readonly int[] masks = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };
        int reading = -2;
        bool invalid, ready;
        internal void SetReading(int tens, bool fault, bool loaded)
        {
            if (reading == tens && invalid == fault && ready == loaded)
                return;
            reading = tens;
            invalid = fault;
            ready = loaded;
            SetVerticesDirty();
        }

        // The top edge of the case has a low left flange, round shoulders
        // and a recess over the three windows. Extend the case past the mask.
        static readonly Vector2[] outline ={
            new Vector2(-94,167),new Vector2(-82,129),new Vector2(-81,126),
            new Vector2(-79,123),new Vector2(-77,121.5f),new Vector2(-74,121),
            new Vector2(-65,121),new Vector2(-63,120),new Vector2(-58,104),
            new Vector2(-57,102),new Vector2(-55,100),new Vector2(-53,99),
            new Vector2(-50,98.7f),new Vector2(-44.5f,98.7f),new Vector2(-42,99.3f),
            new Vector2(-40,101),new Vector2(-35,105.7f),new Vector2(-33,106.4f),
            new Vector2(32,106.4f),new Vector2(34,105.7f),new Vector2(39,101),
            new Vector2(41,99.3f),new Vector2(43.5f,98.7f),new Vector2(49,98.7f),
            new Vector2(52,99),new Vector2(54,100),new Vector2(56,102),
            new Vector2(57,104),new Vector2(78,167)
        };
        void Case(VertexHelper v)
        {
            Vector2 prev = Vector2.zero;
            for (int i = 0; i < outline.Length; i++)
            {
                var p = new Vector2(outline[i].x, -outline[i].y) * scale;
                Pair(v, p, new Vector2(p.x, -175 * scale), black);
                if (i != 0)
                    Strip(v, v.currentVertCount - 4);
            }
            for (int i = 0; i < outline.Length; i++)
            {
                var p = new Vector2(outline[i].x, -outline[i].y) * scale;
                if (i != 0)
                    Line(v, prev, p, black, Mathf.Max(.66f, .26f * scale));
                prev = p;
            }
        }
        // Swept rounded rectangle with an optional luminous edge. Left and
        // right corners have separate radii for the flat end of the lamp.
        void Panel(VertexHelper v, float x, float y, float tilt, float length, float h, float left, float right, Color32 color, float feather)
        {
            float theta = tilt * Mathf.Deg2Rad;
            var origin = new Vector2(x, -y) * scale;
            var axis = new Vector2(Mathf.Cos(theta), -Mathf.Sin(theta));
            var up = new Vector2(-axis.y, axis.x);
            int mid = v.currentVertCount;
            v.AddVert(origin + axis * (length * scale * .5f), color, Vector2.zero);
            Color32 transparent = color;
            transparent.a = 0;
            const int n = 12;
            for (int i = 0; i <= 4 * (n + 1); i++)
            {
                int k = i % (4 * (n + 1)), corner = k / (n + 1);
                float a = (corner + (k % (n + 1)) / (float)n) * Mathf.PI * .5f;
                float r = corner == 1 || corner == 2 ? left : right;
                float cx = corner == 1 || corner == 2 ? r : length - r;
                float cy = (corner < 2 ? 1 : -1) * (h - r);
                var radial = axis * Mathf.Cos(a) + up * Mathf.Sin(a);
                var p = origin + (axis * cx + up * cy + radial * r) * scale;
                v.AddVert(p, color, Vector2.zero);
                v.AddVert(p + radial * feather, transparent, Vector2.zero);
                if (i > 0)
                {
                    int m = v.currentVertCount - 4;
                    v.AddTriangle(mid, m + 2, m);
                    Strip(v, m);
                }
            }
        }
        void Bulb(VertexHelper v, Vector4 point)
        {
            float r = point.z * .97f;
            Panel(v, point.x - r, point.y, 0, 2 * r, r, r, r, green, Mathf.Max(1.2f, .62f * scale));
        }
        void DrawInstruments(VertexHelper v)
        {
            // Position the lenses, led windows and bezels from the original
            // BLK glyph groups. No text font is used by the runtime.
            var inst = face.instruments;
            if (night)
            {
                var point = inst[0];
                var bracket = inst[1];
                Panel(v, bracket.x - 1.4f, bracket.y + 2.25f, bracket.z, 58, bracket.w + .68f, 2.8f, 1, black, Mathf.Max(1.1f, .27f * scale));
                if (ready)
                    Bulb(v, point);
                return;
            }
            Case(v);
            var top = inst[4];
            var lower = inst[5];
            var led = inst[6];
            Panel(v, top.x, top.y, top.z, 94, top.w + 4.35f, 3.7f, 2f, black, Mathf.Max(1.2f, .47f * scale));
            Panel(v, lower.x + 1.5f, lower.y + 10f, lower.z, 102, lower.w + 4, 3.9f, 2f, black, Mathf.Max(1.2f, .47f * scale));
            if (ready)
                Panel(v, led.x - 7.2f, led.y + 1.22f, top.z, led.z - 1.8f, led.w + .4f, led.w + .35f, 1.2f, green, 1.5f * scale);

            // The native FCS reports metres. Display one unit per ten metres.
            // The lower round lamp replaces the spurious fourth digit.
            int divisor = 100;
            for (int n = 0; n < 3; n++, divisor /= 10)
            {
                var box = inst[n];
                var c = new Vector2(box.x, -box.y) * scale;
                int mask = invalid ? 0x40 : masks[reading / divisor % 10];
                float w = box.z * scale, h = box.w * scale;
                for (int k = 0; k < 7; k++)
                {
                    if ((mask & (1 << k)) == 0)
                        continue;
                    bool horizontal = k % 3 == 0;
                    float x = horizontal ? 0 : (k < 3 ? w : -w);
                    float y = horizontal ? (k == 0 ? h : k == 3 ? -h : 0) : (k == 1 || k == 5 ? h * .5f : -h * .5f);
                    var p = c + new Vector2(x, y);
                    float trim = .85f * scale;
                    var d = horizontal ? Vector2.right * (w - trim) : Vector2.up * (h * .5f - trim);
                    Line(v, p - d, p + d, new Color32(160, 0, 6, 56), 1.28f * scale);
                    Line(v, p - d, p + d, new Color32(253, 11, 34, 255), Mathf.Max(.78f, .745f * scale));
                }
            }
            if (!invalid)
                Bulb(v, inst[3]);
        }
    }
}
