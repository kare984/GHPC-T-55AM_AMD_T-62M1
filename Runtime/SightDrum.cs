using UnityEngine;
using UnityEngine.UI;

namespace Kare.Trio
{
    internal sealed partial class SightLayer
    {
        static Vector2 Rotate(float x, float y, float c, float s)
        {
            return new Vector2(c * x + s * y, c * y - s * x);
        }
        // Numeric strokes matching the narrow engraved figures. Only used
        // where the selected 100 m graduation has no number in the BLK.
        static readonly string[] figures ={
            "207091987929080120",
            "034049",
            "0220709284070999",
            "012070928345759698792908",
            "600595",
            "90000424749598792908",
            "8030020829799896752506",
            "009029",
            "207092831506082979989685130220",
            "0969989170200103247493"
        };
        void Supplement(VertexHelper v, int digit, float origin, float height, float c, float s, Color32 ink, float weight)
        {
            void Stroke(string pattern)
            {
                Vector2 prev = Vector2.zero;
                for (int i = 0; i + 1 < pattern.Length; i += 2)
                {
                    var p = Rotate(origin + (pattern[i] - '0') * .134f, -height + 1.45f - (pattern[i + 1] - '0') * .314f, c, s) * scale;
                    if (i != 0)
                        Line(v, prev, p, ink, weight);
                    prev = p;
                }
            }
            if (digit == 4)
            {
                Stroke(figures[4]);
                Stroke("7079");
            }
            else
                Stroke(figures[digit]);
        }
        void DrawDrum(VertexHelper v, Color32 ink, float weight)
        {
            if (activeRow < 0 || face == null)
                return;
            float a = drumAngle * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            void Group(int start, int end, float radius)
            {
                for (int i = start; i < end; i++)
                {
                    var line = lines[i];
                    var p = Rotate(line.x, SightDisplay.PivotY - line.y, c, s);
                    var q = Rotate(line.z, SightDisplay.PivotY - line.w, c, s);
                    Line(v, p * scale, q * scale, ink, radius);
                }
            }
            // Drop a number and its tick as a single group when it passes
            // the reading line. Otherwise the trailing digit crosses the index.
            if (drumAngle < .56f)
                Group(0, 16, weight);
            for (int row = 0; row < face.ticks.Length; row++)
            {
                float r = face.radius[row];
                var marks = face.ticks[row];
                if (row == activeRow && activeMark >= marks.Length)
                {
                    float w = weight * 1.15f;
                    Line(v, Vector2.down * r * scale, Vector2.down * (r - 3.7f) * scale, ink, w);
                    Supplement(v, activeMark / 10, .58f, r - 4.16f, 1, 0, ink, w);
                    Supplement(v, activeMark % 10, 2.15f, r - 4.16f, 1, 0, ink, w);
                    continue;
                }
                for (int n = 1; n < marks.Length; n++)
                {
                    var t = marks[n];
                    float delta = t.angle - drumAngle;
                    if (delta < -2.1f || delta > 87)
                        continue;
                    float angle = delta * Mathf.Deg2Rad;
                    float x = Mathf.Sin(angle) * r;
                    bool selected = row == activeRow && n == activeMark;
                    if (x < -.06f && !selected)
                        continue;
                    float w = selected ? weight * 1.15f : weight;
                    Group(t.start, t.stroke, w);
                    if (t.stroke < t.end)
                    {
                        Group(t.stroke, t.end, w);
                        continue;
                    }
                    if (!selected)
                        continue;
                    float u = Mathf.Cos(angle), z = -Mathf.Sin(angle);
                    if (t.start == t.stroke)
                        Line(v, Rotate(0, -r, u, z) * scale, Rotate(0, -r + 3.7f, u, z) * scale, ink, w);
                    // Full original ticks, including the flanking engraved
                    // numbers, stay on the same cylinder at all zoom levels.
                    if (n >= 10)
                        Supplement(v, n / 10, .58f, r - 4.16f, u, z, ink, w);
                    Supplement(v, n % 10, n >= 10 ? 2.15f : 1.23f, r - 4.16f, u, z, ink, w);
                }
            }
        }
    }
}
