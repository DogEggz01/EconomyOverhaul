using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public const float CutJoin = .01f, CutMeshTolerance = .003f, CutSquareEnd = .001f;
        public const float CutInkWidth = .003f, CutInkLift = .0005f, CutEraseReach = .01f, CutBoxSize = .01f;
        public const int CutSides = 8, CutMaxMarks = 200, CutMaxPoints = 4096, CutInks = 16, CutMaxChops = CutMaxMarks * CutMaxPoints;
        public const float CutMaxFar = 100;
        public const string CutVersion = "v1", CutNoPath = "Draw a line across it first.", CutSizeFixed = "Size fixed: cut wood", CutModeFixed = "A cut plank stays in placement mode";
        public static float CutArea(IList<Vector2> p)
        {
            double s = 0; int n = p.Count;
            for (int i = 0, j = n - 1; i < n; j = i++) s += (double)p[j].x * p[i].y - (double)p[i].x * p[j].y;
            return (float)(s / 2);
        }
        public static void CutMoments(IList<Vector2> p, out float area, out Vector2 centre, out float suu, out float svv, out float suv)
        {
            int n = p.Count; double ox = n > 0 ? p[0].x : 0, oy = n > 0 ? p[0].y : 0, a = 0, cx = 0, cy = 0, xx = 0, yy = 0, xy = 0;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double x0 = p[j].x - ox, y0 = p[j].y - oy, x1 = p[i].x - ox, y1 = p[i].y - oy, c = x0 * y1 - x1 * y0;
                a += c; cx += (x0 + x1) * c; cy += (y0 + y1) * c;
                xx += (x0 * x0 + x0 * x1 + x1 * x1) * c; yy += (y0 * y0 + y0 * y1 + y1 * y1) * c; xy += (x0 * y1 + 2 * x0 * y0 + 2 * x1 * y1 + x1 * y0) * c;
            }
            a /= 2;
            if (Math.Abs(a) < 1e-12) { area = 0; centre = n > 0 ? p[0] : Vector2.zero; suu = svv = suv = 0; return; }
            double mx = cx / (6 * a), my = cy / (6 * a), sign = a < 0 ? -1 : 1, A = Math.Abs(a);
            area = (float)A; centre = new Vector2((float)(mx + ox), (float)(my + oy));
            suu = (float)(sign * xx / 12 - A * mx * mx); svv = (float)(sign * yy / 12 - A * my * my); suv = (float)(sign * xy / 24 - A * mx * my);
        }
        public static bool CutInside(IList<Vector2> p, Vector2 q)
        {
            bool inside = false; int n = p.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
                if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            return inside;
        }
        private static bool SegCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t, out float s)
        {
            float rx = b.x - a.x, ry = b.y - a.y, qx = d.x - c.x, qy = d.y - c.y, den = rx * qy - ry * qx;
            t = s = 0;
            if (Math.Abs(den) < 1e-14f) return false;
            float ex = c.x - a.x, ey = c.y - a.y;
            t = (ex * qy - ey * qx) / den; s = (ex * ry - ey * rx) / den;
            return t >= 0 && t <= 1 && s >= 0 && s <= 1;
        }
        public static float CutSegmentGap(Vector2 q, Vector2 a, Vector2 b)
        {
            var d = b - a; float l = d.sqrMagnitude;
            float t = l > 0 ? Math.Max(0, Math.Min(1, Vector2.Dot(q - a, d) / l)) : 0;
            return (a + d * t - q).magnitude;
        }
        public static Vector2[] CutSimplify(IList<Vector2> p, float tolerance)
        {
            int n = p.Count; if (n <= 2) return p.ToArray();
            var keep = new bool[n]; keep[0] = keep[n - 1] = true;
            var open = new Stack<KeyValuePair<int, int>>(); open.Push(new KeyValuePair<int, int>(0, n - 1));
            while (open.Count > 0)
            {
                var span = open.Pop(); int a = span.Key, b = span.Value, at = -1; float far = 0;
                for (int i = a + 1; i < b; i++) { float d = CutSegmentGap(p[i], p[a], p[b]); if (d > far) { far = d; at = i; } }
                if (at < 0 || far <= tolerance) continue;
                keep[at] = true; open.Push(new KeyValuePair<int, int>(a, at)); open.Push(new KeyValuePair<int, int>(at, b));
            }
            var kept = new List<Vector2>(); for (int i = 0; i < n; i++) if (keep[i]) kept.Add(p[i]);
            return kept.ToArray();
        }
        public static Vector2[] CutClean(IList<Vector2> p)
        {
            var r = new List<Vector2>(p.Count);
            foreach (var q in p) if (r.Count == 0 || (q - r[r.Count - 1]).sqrMagnitude > 1e-10f) r.Add(q);
            while (r.Count > 1 && (r[0] - r[r.Count - 1]).sqrMagnitude <= 1e-10f) r.RemoveAt(r.Count - 1);
            for (bool flat = true; flat && r.Count > 3;)
            {
                flat = false;
                for (int i = 0; i < r.Count && r.Count > 3; i++)
                {
                    Vector2 a = r[(i + r.Count - 1) % r.Count], b = r[i], c = r[(i + 1) % r.Count];
                    if (Math.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) <= 1e-12f && Vector2.Dot(b - a, c - b) >= 0) { r.RemoveAt(i); flat = true; break; }
                }
            }
            return r.ToArray();
        }
        public static Vector2[] CutRectangle(float length, float width) =>
            new[] { new Vector2(0, -width / 2), new Vector2(length, -width / 2), new Vector2(length, width / 2), new Vector2(0, width / 2) };
        private static Vector2 ChainAt(IList<Vector2> chain, float at)
        {
            int k = Math.Min(chain.Count - 2, Math.Max(0, (int)Math.Floor(at))); float t = at - k;
            return chain[k] + (chain[k + 1] - chain[k]) * t;
        }
        private static List<float> Crossings(IList<Vector2> poly, IList<Vector2> line)
        {
            var hits = new List<float>(); int n = poly.Count;
            for (int k = 0; k + 1 < line.Count; k++)
                for (int i = 0; i < n; i++)
                    if (SegCross(line[k], line[k + 1], poly[i], poly[(i + 1) % n], out float t, out _)) hits.Add(k + t);
            hits.Sort();
            var kept = new List<float>(hits.Count);
            foreach (var h in hits) if (kept.Count == 0 || h - kept[kept.Count - 1] > 1e-4f) kept.Add(h);
            return kept;
        }
        private static Vector2[] Stretch(IList<Vector2> line, float a0, float a1)
        {
            var s = new List<Vector2> { ChainAt(line, a0) };
            for (int k = (int)Math.Floor(a0) + 1; k <= (int)Math.Ceiling(a1) - 1 && k < line.Count; k++) if (k > a0 && k < a1) s.Add(line[k]);
            s.Add(ChainAt(line, a1));
            var r = new List<Vector2>(s.Count);
            foreach (var q in s) if (r.Count == 0 || (q - r[r.Count - 1]).sqrMagnitude > 1e-10f) r.Add(q);
            return r.ToArray();
        }
        public static List<Vector2[]> CutClipLine(IList<Vector2> poly, IList<Vector2> line)
        {
            var result = new List<Vector2[]>(); if (line.Count < 2) return result;
            var cuts = Crossings(poly, line); cuts.Insert(0, 0); cuts.Add(line.Count - 1);
            for (int h = 0; h + 1 < cuts.Count; h++)
            {
                if (cuts[h + 1] - cuts[h] < 1e-5f || !CutInside(poly, ChainAt(line, (cuts[h] + cuts[h + 1]) / 2))) continue;
                var s = Stretch(line, cuts[h], cuts[h + 1]); if (s.Length >= 2) result.Add(s);
            }
            return result;
        }
        private static List<Vector2> ClipHalf(IList<Vector2> poly, float at, float sign)
        {
            var r = new List<Vector2>(poly.Count + 2); int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n]; float da = sign * (a.x - at), db = sign * (b.x - at);
                if (da >= 0) r.Add(a);
                if (da >= 0 != db >= 0) r.Add(a + (b - a) * (da / (da - db)));
            }
            return r;
        }
        public static Vector2[] CutClipStrip(IList<Vector2> convex, float u0, float u1)
        {
            var r = ClipHalf(ClipHalf(convex, u0, 1), u1, -1);
            return r.Count >= 3 ? CutClean(r) : null;
        }
        private static string CutNumber(float f) => f.ToString("0.#####", CultureInfo.InvariantCulture);
        private static void CutPoints(System.Text.StringBuilder sb, Vector2[] path)
        {
            for (int i = 0; i < path.Length; i++) { if (i > 0) sb.Append(' '); sb.Append(CutNumber(path[i].x)).Append(' ').Append(CutNumber(path[i].y)); }
        }
        private static float CutFloat(string s)
        {
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) || float.IsNaN(f) || float.IsInfinity(f) || Math.Abs(f) > CutMaxFar) throw new InvalidDataException("Bad number in the cut records: " + s);
            return f;
        }
        private static Vector2[] CutReadPoints(string s, int least)
        {
            var parts = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length % 2 != 0 || parts.Length / 2 < least || parts.Length / 2 > CutMaxPoints) throw new InvalidDataException("Bad point list in the cut records");
            var r = new Vector2[parts.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector2(CutFloat(parts[2 * i]), CutFloat(parts[2 * i + 1]));
            return r;
        }
        public const float CutStraightLeast = .1f, CutStraightTolerance = CutMeshTolerance, CutStraightLeastDepth = .01f, CutStraightBend = 24 * CutMeshTolerance;
        public const int CutStraightMost = 8;
        public struct CutStraight { public Vector2 a, b, o; public float length, depth; public int from, to; }
        public struct CutRun { public Vector2[] pts; public float[] arc; public bool ccw; }
        public const float CutCurveWindow = .05f, CutCurvePiece = .1f;
        public static CutRun[] CutRuns(IList<Vector2> p, CutStraight[] kept) => CutRuns(p, kept, p != null && CutArea(p) > 0);
        public static CutRun[] CutRuns(IList<Vector2> p, CutStraight[] kept, bool ccw)
        {
            int n = p == null ? 0 : p.Count; if (n < 3) return new CutRun[0];
            var covered = new bool[n];
            foreach (var st in kept) for (int k = 0, i = st.from; k < n && i != st.to; k++, i = (i + 1) % n) covered[i] = true;
            int first = 0;
            for (int i = 0; i < n; i++) if (covered[i] && !covered[(i + 1) % n]) { first = (i + 1) % n; break; }
            var runs = new List<CutRun>(); List<Vector2> pts = null;
            for (int k = 0; k < n; k++)
            {
                int i = (first + k) % n;
                if (covered[i]) { if (pts != null) { runs.Add(RunOf(pts, ccw)); pts = null; } continue; }
                if (pts == null) pts = new List<Vector2> { p[i] };
                pts.Add(p[(i + 1) % n]);
            }
            if (pts != null) runs.Add(RunOf(pts, ccw));
            return runs.ToArray();
        }
        private static CutRun RunOf(List<Vector2> pts, bool ccw)
        {
            var arc = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) arc[i] = arc[i - 1] + (pts[i] - pts[i - 1]).magnitude;
            return new CutRun { pts = pts.ToArray(), arc = arc, ccw = ccw };
        }
        public static bool CutCurveAt(CutRun run, Vector2 q, out Vector2 at, out Vector2 dir, out Vector2 o, out float sup)
        {
            var p = run.pts; var arc = run.arc; at = dir = o = Vector2.zero; sup = 0;
            if (p == null || p.Length < 2) return false;
            float best = float.MaxValue, s = 0;
            for (int i = 0; i + 1 < p.Length; i++)
            {
                Vector2 a = p[i], d = p[i + 1] - a; float l2 = d.sqrMagnitude; if (l2 < 1e-12f) continue;
                float t = Math.Max(0, Math.Min(1, Vector2.Dot(q - a, d) / l2)); var c = a + d * t; float g = (c - q).sqrMagnitude;
                if (g < best) { best = g; s = arc[i] + (arc[i + 1] - arc[i]) * t; at = c; }
            }
            float s0 = Math.Max(0, s - CutCurveWindow), s1 = Math.Min(arc[arc.Length - 1], s + CutCurveWindow);
            Vector2 q0 = CurvePoint(run, s0), q1 = CurvePoint(run, s1); dir = q1 - q0; float m = dir.magnitude;
            if (m < 1e-6f) return false;
            dir /= m; o = run.ccw ? new Vector2(dir.y, -dir.x) : new Vector2(-dir.y, dir.x);
            sup = Math.Max(0, Math.Max(Vector2.Dot(q0 - at, o), Vector2.Dot(q1 - at, o)));
            for (int i = 0; i < p.Length; i++) if (arc[i] > s0 && arc[i] < s1) sup = Math.Max(sup, Vector2.Dot(p[i] - at, o));
            return true;
        }
        public static Vector2 CurvePoint(CutRun run, float s)
        {
            var p = run.pts; var arc = run.arc;
            for (int i = 1; i < p.Length; i++)
                if (arc[i] >= s) { float l = arc[i] - arc[i - 1]; return l > 1e-9f ? p[i - 1] + (p[i] - p[i - 1]) * ((s - arc[i - 1]) / l) : p[i]; }
            return p[p.Length - 1];
        }
        public static CutStraight[] CutStraights(IList<Vector2> p) => CutStraights(p, null, p != null && CutArea(p) > 0, CutStraightMost);
        public static CutStraight[] CutStraights(IList<Vector2> p, IList<Vector2[]> walls, bool ccw, int most)
        {
            int n = p == null ? 0 : p.Count; if (n < 3) return new CutStraight[0];
            int start = 0; float sharp = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 d0 = p[i] - p[(i + n - 1) % n], d1 = p[(i + 1) % n] - p[i]; float m = d0.magnitude * d1.magnitude;
                if (m < 1e-12f) continue;
                float turn = 1 - Vector2.Dot(d0, d1) / m; if (turn > sharp) { sharp = turn; start = i; }
            }
            var found = new List<CutStraight>();
            for (int s = 0; s < n;)
            {
                int e = s + 1;
                while (e + 1 <= n && StraightRun(p, start, s, e + 1)) e++;
                var st = StraightOf(p, start, s, e, ccw, walls);
                if (st.length >= CutStraightLeast && Corner(p, start, s - 1 + n, s, e, st.length) && Corner(p, start, s, e, e + 1, st.length)) found.Add(st);
                s = e;
            }
            return found.OrderByDescending(x => x.length).Take(most).ToArray();
        }
        private static Vector2 RingAt(IList<Vector2> p, int start, int k) => p[(start + k) % p.Count];
        private static bool Corner(IList<Vector2> p, int start, int i, int j, int k, float length)
        {
            Vector2 u = RingAt(p, start, j) - RingAt(p, start, i), v = RingAt(p, start, k) - RingAt(p, start, j); double m = (double)u.magnitude * v.magnitude;
            return m > 1e-12 && Math.Acos(Math.Max(-1, Math.Min(1, Vector2.Dot(u, v) / m))) * length >= CutStraightBend;
        }
        private static bool StraightRun(IList<Vector2> p, int start, int s, int f)
        {
            Vector2 a = RingAt(p, start, s), b = RingAt(p, start, f);
            if ((b - a).sqrMagnitude < 1e-10f) return false;
            for (int k = s + 1; k < f; k++) if (CutSegmentGap(RingAt(p, start, k), a, b) > CutStraightTolerance) return false;
            return true;
        }
        private static CutStraight StraightOf(IList<Vector2> p, int start, int s, int e, bool ccw, IList<Vector2[]> walls)
        {
            int n = p.Count; Vector2 a = RingAt(p, start, s), d = RingAt(p, start, e) - a; float len = d.magnitude;
            if (len < 1e-6f) return default;
            d /= len; var o = ccw ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
            float sup = 0, lo = 0, hi = 0;
            for (int k = s; k <= e; k++) { var q = RingAt(p, start, k) - a; sup = Math.Max(sup, Vector2.Dot(q, o)); lo = Math.Min(lo, Vector2.Dot(q, d)); hi = Math.Max(hi, Vector2.Dot(q, d)); }
            var st = new CutStraight { a = a + d * lo + o * sup, b = a + d * hi + o * sup, o = o, length = hi - lo, from = (start + s) % n, to = (start + e) % n };
            float depth = float.MaxValue, far = 0;
            foreach (float t in new[] { .25f, .5f, .75f })
            {
                var m = st.a + (st.b - st.a) * t;
                for (int k = e; k < s + n; k++) depth = Math.Min(depth, RayCross(m, -o, RingAt(p, start, k), RingAt(p, start, k + 1)));
                if (walls != null) foreach (var w in walls) if (!ReferenceEquals(w, p)) for (int k = 0; k < w.Length; k++) depth = Math.Min(depth, RayCross(m, -o, w[k], w[(k + 1) % w.Length]));
            }
            for (int k = e + 1; k < s + n; k++) far = Math.Max(far, Vector2.Dot(st.a - RingAt(p, start, k), o));
            st.depth = Math.Max(depth < float.MaxValue ? depth : far, CutStraightLeastDepth);
            return st;
        }
        private static float RayCross(Vector2 m, Vector2 dir, Vector2 p, Vector2 q)
        {
            Vector2 e = q - p, w = p - m; float den = dir.x * e.y - dir.y * e.x;
            if (Math.Abs(den) < 1e-12f) return float.MaxValue;
            float l = (w.x * e.y - w.y * e.x) / den, u = (w.x * dir.y - w.y * dir.x) / den;
            return l > 1e-5f && u >= 0 && u <= 1 ? l : float.MaxValue;
        }
        public static void CutStrip(CutStraight s, float thick, out Vector3 centre, out Quaternion turn, out Vector3 size)
        {
            var m = (s.a + s.b) * .5f - s.o * (s.depth * .5f);
            centre = new Vector3(m.y, 0, -m.x);
            var x = new Vector3(s.o.y, 0, -s.o.x); var y = Vector3.up;
            turn = CutTurn(x, y, Vector3.Cross(x, y)); size = new Vector3(s.depth, thick, s.length);
        }
        public static Quaternion CutTurn(Vector3 x, Vector3 y, Vector3 z)
        {
            double t = x.x + y.y + z.z, qw, qx, qy, qz;
            if (t > 0) { double s = Math.Sqrt(t + 1) * 2; qw = s / 4; qx = (y.z - z.y) / s; qy = (z.x - x.z) / s; qz = (x.y - y.x) / s; }
            else if (x.x > y.y && x.x > z.z) { double s = Math.Sqrt(1 + x.x - y.y - z.z) * 2; qw = (y.z - z.y) / s; qx = s / 4; qy = (y.x + x.y) / s; qz = (z.x + x.z) / s; }
            else if (y.y > z.z) { double s = Math.Sqrt(1 + y.y - x.x - z.z) * 2; qw = (z.x - x.z) / s; qx = (y.x + x.y) / s; qy = s / 4; qz = (z.y + y.z) / s; }
            else { double s = Math.Sqrt(1 + z.z - x.x - y.y) * 2; qw = (x.y - y.x) / s; qx = (z.x + x.z) / s; qy = (z.y + y.z) / s; qz = s / 4; }
            return new Quaternion((float)qx, (float)qy, (float)qz, (float)qw);
        }
        public static Quaternion CutBack(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        public const int ShapePlankViews = 3, ShapePoleViews = 5, ShapeCellCap = 16, ShapeGridMost = 48;
        public const float ShapeMerge = 1e-5f, ShapeAreaLeast = 1e-8f, ShapeVolumeLeast = 1e-10f, ShapePlaneGap = 2e-6f, ShapeGridGap = 1e-3f;
        public const string ShapeVersion = "v3", ShapeThroughVersion = "v2", ShapeBentVersion = "v4", ShapeLocked = "Marked before a cut", BendStraightFirst = "Straighten it first";
        public const int BendMost = 8, BendMostSlices = 24, BendPartCap = 16, BendCutPartCap = 32;
        public const float BendMostAngle = 180, BendAngleGap = .01f, BendNotch = 3, BendGrid = .05f, BendOverlap = 1e-4f, BendChord = .003f, BendWring = .005f, BendPartChord = .01f, BendPartMost = .64f;
        public const float BendSharpLeast = .01f, BendReach = 4, BendLine = .004f, BendTintLift = .001f, BendLineLift = .002f, BendFloatStep = .25f, BendFlatTie = 1e-3f, BendTarpStep = .001f;
        public const int BendFloatLeast = 3, BendFloatMost = 16;
        public const string BendTooShort = "Too short to bend more", BendTooMany = "At most 8 bends", BendFixedPlank = "Bend fixed: things on the plank", BendFixedPole = "Bend fixed: things on the pole";
        public const int ShapeBallRound = 24, ShapeBallLeast = 6;
        public const float ShapeFloorGap = 1e-4f;
        public static readonly float[] ShapeColliderSteps = { .01f, .02f, .04f, .08f, .16f };
        public struct ShapeMark { public int view, side, colour; public Vector2[] path; public bool deep, ball; public float floor, radius; public Vector3 centre; }
        public struct ShapeChop { public Vector3 at; public int marks; }
        public struct ShapeBend { public float from, length, flat, side, twist; public int slices; public float End => from + length; }
        public sealed class ShapeRecord
        {
            public int id; public bool pole; public float length, width, thick;
            public readonly List<ShapeMark> marks = new List<ShapeMark>();
            public readonly List<ShapeChop> chops = new List<ShapeChop>();
            public readonly List<ShapeBend> bends = new List<ShapeBend>();
            public float along, exact; public Vector2 across;
            public int edits, bendEdits;
            public bool Cut => chops.Count > 0;
            public bool Bent => bends.Count > 0;
            public bool Shaped => chops.Count > 0 || bends.Count > 0;
            public bool Placed => along != 0 || across.x != 0 || across.y != 0 || exact != 0;
            public int Views => pole ? ShapePoleViews : ShapePlankViews;
            public int Locked { get { int k = 0; foreach (var c in chops) if (c.marks > k) k = c.marks; return k; } }
            public ShapeRecord Copy(int newId)
            {
                var r = new ShapeRecord { id = newId, pole = pole, length = length, width = width, thick = thick, along = along, across = across, exact = exact };
                r.marks.AddRange(marks); r.chops.AddRange(chops); r.bends.AddRange(bends); return r;
            }
        }
        public struct ShapeView
        {
            public Vector3 o, e1, e2, d; public float half; public Vector2[] hull;
            public Vector3 At(Vector2 q, float h) => o + e1 * q.x + e2 * q.y + d * h;
            public Vector2 Of(Vector3 p) { var l = p - o; return new Vector2(Vector3.Dot(l, e1), Vector3.Dot(l, e2)); }
            public float Height(Vector3 p) => Vector3.Dot(p - o, d);
        }
        public static Vector2[] ShapeSpan(float a, float b) => new[] { new Vector2(-a / 2, -b / 2), new Vector2(a / 2, -b / 2), new Vector2(a / 2, b / 2), new Vector2(-a / 2, b / 2) };
        public static float ShapeAcross(float radius) => radius * (float)Math.Cos(Math.PI / CutSides);
        public static ShapeView ShapeViewOf(bool pole, int view, float length, float width, float thick)
        {
            var back = new Vector3(0, 0, -1);
            if (!pole)
            {
                if (view == 0) return new ShapeView { o = Vector3.zero, e1 = back, e2 = Vector3.right, d = Vector3.up, half = thick / 2, hull = CutRectangle(length, width) };
                if (view == 1) return new ShapeView { o = Vector3.zero, e1 = back, e2 = Vector3.up, d = Vector3.right, half = width / 2, hull = CutRectangle(length, thick) };
                return new ShapeView { o = new Vector3(0, 0, -length / 2), e1 = Vector3.right, e2 = Vector3.up, d = Vector3.forward, half = length / 2, hull = ShapeSpan(width, thick) };
            }
            float r = width / 2;
            if (view < ShapePoleViews - 1)
            {
                double a = (view + .5) * 2 * Math.PI / CutSides; float c = (float)Math.Cos(a), s = (float)Math.Sin(a), across = ShapeAcross(r);
                return new ShapeView { o = Vector3.zero, e1 = back, e2 = new Vector3(-s, c, 0), d = new Vector3(c, s, 0), half = across, hull = CutRectangle(length, 2 * across) };
            }
            var ring = new Vector2[CutSides];
            for (int k = 0; k < CutSides; k++) { double a = k * 2 * Math.PI / CutSides; ring[k] = new Vector2((float)(r * Math.Cos(a)), (float)(r * Math.Sin(a))); }
            return new ShapeView { o = new Vector3(0, 0, -length / 2), e1 = Vector3.right, e2 = Vector3.up, d = Vector3.forward, half = length / 2, hull = ring };
        }
        public static ShapeView[] ShapeViewsOf(ShapeRecord r)
        {
            var v = new ShapeView[r.Views];
            for (int i = 0; i < v.Length; i++) v[i] = ShapeViewOf(r.pole, i, r.length, r.width, r.thick);
            return v;
        }
        public static float ShapeSurface(ShapeRecord r, ShapeView v, int view, int side, Vector2 q) => ShapeSurface(r.pole, r.width, v, view, side, q);
        public static float ShapeSurface(bool pole, float width, ShapeView v, int view, int side, Vector2 q)
        {
            if (!pole || view == ShapePoleViews - 1) return side * v.half;
            float best = side > 0 ? float.MinValue : float.MaxValue, radius = width / 2, w = q.y;
            for (int k = 0; k < CutSides; k++)
            {
                double a0 = k * 2 * Math.PI / CutSides, a1 = (k + 1) * 2 * Math.PI / CutSides;
                var p0 = new Vector3((float)(radius * Math.Cos(a0)), (float)(radius * Math.Sin(a0)), 0); var p1 = new Vector3((float)(radius * Math.Cos(a1)), (float)(radius * Math.Sin(a1)), 0);
                float w0 = Vector3.Dot(p0, v.e2), w1 = Vector3.Dot(p1, v.e2), h0 = Vector3.Dot(p0, v.d), h1 = Vector3.Dot(p1, v.d);
                if (Math.Abs(w1 - w0) < 1e-9f || w < Math.Min(w0, w1) - 1e-6f || w > Math.Max(w0, w1) + 1e-6f) continue;
                float h = h0 + (h1 - h0) * (w - w0) / (w1 - w0);
                best = side > 0 ? Math.Max(best, h) : Math.Min(best, h);
            }
            return best == float.MinValue || best == float.MaxValue ? side * v.half : best;
        }

        public sealed class ShapePoly
        {
            public readonly List<Vector3[]> faces = new List<Vector3[]>(); public readonly List<Vector3> normals = new List<Vector3>(); public readonly List<float> offsets = new List<float>();
            public void Add(Vector3[] face, Vector3 normal, float offset) { faces.Add(face); normals.Add(normal); offsets.Add(offset); }
            public void Add(Vector3[] face, Vector3 normal) => Add(face, normal, Vector3.Dot(normal, face[0]));
        }
        public static ShapePoly ShapeSolidOf(ShapeRecord r)
        {
            var p = new ShapePoly(); float L = r.length;
            if (!r.pole)
            {
                float x = r.width / 2, y = r.thick / 2;
                p.Add(new[] { new Vector3(-x, y, 0), new Vector3(x, y, 0), new Vector3(x, y, -L), new Vector3(-x, y, -L) }, Vector3.up);
                p.Add(new[] { new Vector3(-x, -y, 0), new Vector3(-x, -y, -L), new Vector3(x, -y, -L), new Vector3(x, -y, 0) }, Vector3.down);
                p.Add(new[] { new Vector3(x, -y, 0), new Vector3(x, -y, -L), new Vector3(x, y, -L), new Vector3(x, y, 0) }, Vector3.right);
                p.Add(new[] { new Vector3(-x, -y, 0), new Vector3(-x, y, 0), new Vector3(-x, y, -L), new Vector3(-x, -y, -L) }, Vector3.left);
                p.Add(new[] { new Vector3(-x, -y, 0), new Vector3(x, -y, 0), new Vector3(x, y, 0), new Vector3(-x, y, 0) }, Vector3.forward);
                p.Add(new[] { new Vector3(-x, -y, -L), new Vector3(-x, y, -L), new Vector3(x, y, -L), new Vector3(x, -y, -L) }, Vector3.back);
                return p;
            }
            float rad = r.width / 2; var ring = new Vector3[CutSides];
            for (int k = 0; k < CutSides; k++) { double a = k * 2 * Math.PI / CutSides; ring[k] = new Vector3((float)(rad * Math.Cos(a)), (float)(rad * Math.Sin(a)), 0); }
            for (int k = 0; k < CutSides; k++)
            {
                Vector3 a = ring[k], b = ring[(k + 1) % CutSides]; double m = (k + .5) * 2 * Math.PI / CutSides;
                p.Add(new[] { a, b, b + Vector3.back * L, a + Vector3.back * L }, new Vector3((float)Math.Cos(m), (float)Math.Sin(m), 0));
            }
            var butt = new Vector3[CutSides]; var tip = new Vector3[CutSides];
            for (int k = 0; k < CutSides; k++) { butt[k] = ring[k]; tip[k] = ring[CutSides - 1 - k] + Vector3.back * L; }
            p.Add(butt, Vector3.forward); p.Add(tip, Vector3.back);
            return p;
        }
        public static float ShapeFaceArea(IList<Vector3> f)
        {
            var s = Vector3.zero;
            for (int i = 1; i + 1 < f.Count; i++) s += Vector3.Cross(f[i] - f[0], f[i + 1] - f[0]);
            return s.magnitude / 2;
        }
        public struct ShapeMass
        {
            public double v, x, y, z, xx, yy, zz, xy, xz, yz;
            public void Add(ShapeMass m) { v += m.v; x += m.x; y += m.y; z += m.z; xx += m.xx; yy += m.yy; zz += m.zz; xy += m.xy; xz += m.xz; yz += m.yz; }
            public Vector3 Centre => v > 0 ? new Vector3((float)(x / v), (float)(y / v), (float)(z / v)) : Vector3.zero;
        }
        public static void ShapeAxes(ShapeMass m, out Vector3[] axes, out Vector3 spread)
        {
            axes = new[] { Vector3.right, Vector3.up, Vector3.forward }; spread = Vector3.zero;
            if (m.v <= 0) return;
            double cx = m.x / m.v, cy = m.y / m.v, cz = m.z / m.v;
            var a = new double[3, 3]; a[0, 0] = m.xx / m.v - cx * cx; a[1, 1] = m.yy / m.v - cy * cy; a[2, 2] = m.zz / m.v - cz * cz;
            a[0, 1] = a[1, 0] = m.xy / m.v - cx * cy; a[0, 2] = a[2, 0] = m.xz / m.v - cx * cz; a[1, 2] = a[2, 1] = m.yz / m.v - cy * cz;
            double trace = Math.Abs(a[0, 0]) + Math.Abs(a[1, 1]) + Math.Abs(a[2, 2]);
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j && Math.Abs(a[i, j]) <= 1e-9 * trace) a[i, j] = 0;
            var e = new double[3, 3]; e[0, 0] = e[1, 1] = e[2, 2] = 1;
            for (int sweep = 0; sweep < 50; sweep++)
            {
                if (a[0, 1] == 0 && a[0, 2] == 0 && a[1, 2] == 0) break;
                for (int p = 0; p < 2; p++)
                    for (int q = p + 1; q < 3; q++)
                    {
                        if (Math.Abs(a[p, q]) <= 1e-15 * trace) { a[p, q] = a[q, p] = 0; continue; }
                        double th = (a[q, q] - a[p, p]) / (2 * a[p, q]), t = th >= 0 ? 1 / (th + Math.Sqrt(th * th + 1)) : -1 / (-th + Math.Sqrt(th * th + 1)), c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                        for (int k = 0; k < 3; k++) { double kp = a[k, p], kq = a[k, q]; a[k, p] = c * kp - s * kq; a[k, q] = s * kp + c * kq; }
                        for (int k = 0; k < 3; k++) { double pk = a[p, k], qk = a[q, k]; a[p, k] = c * pk - s * qk; a[q, k] = s * pk + c * qk; }
                        for (int k = 0; k < 3; k++) { double kp = e[k, p], kq = e[k, q]; e[k, p] = c * kp - s * kq; e[k, q] = s * kp + c * kq; }
                        a[p, q] = a[q, p] = 0;
                    }
            }
            for (int k = 0; k < 3; k++) { axes[k] = new Vector3((float)e[0, k], (float)e[1, k], (float)e[2, k]).normalized; spread[k] = (float)Math.Max(0, a[k, k]); }
        }
        public static void ShapeFrameAxes(ShapeMass m, bool pole, out Vector3 x, out Vector3 y, out Vector3 z, out Vector3 spread)
        {
            ShapeAxes(m, out var axes, out var sp);
            int iy, iz;
            if (pole)
            {
                iz = 0; for (int k = 1; k < 3; k++) if (Math.Abs(axes[k].z) > Math.Abs(axes[iz].z)) iz = k;
                iy = -1; for (int k = 0; k < 3; k++) if (k != iz && (iy < 0 || Math.Abs(axes[k].y) > Math.Abs(axes[iy].y))) iy = k;
            }
            else
            {
                iy = 0; for (int k = 1; k < 3; k++) if (Math.Abs(axes[k].y) > Math.Abs(axes[iy].y)) iy = k;
                iz = -1; for (int k = 0; k < 3; k++) if (k != iy && (iz < 0 || sp[k] > sp[iz] + 1e-12f || Math.Abs(sp[k] - sp[iz]) <= 1e-12f && Math.Abs(axes[k].z) > Math.Abs(axes[iz].z))) iz = k;
            }
            int ix = 3 - iy - iz;
            y = axes[iy].y < 0 ? -axes[iy] : axes[iy]; z = axes[iz].z > 0 ? -axes[iz] : axes[iz];
            z = (z - y * Vector3.Dot(z, y)).normalized; x = Vector3.Cross(y, z);
            spread = new Vector3(sp[ix], sp[iy], sp[iz]);
        }

        private struct ShapeSeg { public double ax, ay, bx, by; public ShapeSeg(double ax, double ay, double bx, double by) { this.ax = ax; this.ay = ay; this.bx = bx; this.by = by; } }
        public sealed class ShapePlan
        {
            public Vector2[] hull;
            public readonly List<Vector2[]> outer = new List<Vector2[]>();
            public readonly List<List<Vector2[]>> holes = new List<List<Vector2[]>>();
            public readonly List<float> areas = new List<float>();
            public readonly List<Vector2> points = new List<Vector2>();
            public readonly List<int> from = new List<int>(), to = new List<int>(), left = new List<int>();
            public List<int>[] leaving;
            public int Count => outer.Count;
            public int RegionAt(Vector2 q)
            {
                for (int i = 0; i < outer.Count; i++)
                {
                    if (!CutInside(outer[i], q)) continue;
                    bool hole = false; foreach (var h in holes[i]) if (CutInside(h, q)) { hole = true; break; }
                    if (!hole) return i;
                }
                return -1;
            }
        }
        private static bool ShapeClipSegment(Vector2[] hull, Vector2 a, Vector2 b, out ShapeSeg s)
        {
            s = default; double t0 = 0, t1 = 1, dx = (double)b.x - a.x, dy = (double)b.y - a.y; int n = hull.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = hull[i], q = hull[(i + 1) % n];
                double ox = (double)q.y - p.y, oy = -((double)q.x - p.x), num = ox * (a.x - p.x) + oy * (a.y - p.y), den = ox * dx + oy * dy;
                if (Math.Abs(den) < 1e-18) { if (num > 1e-12) return false; continue; }
                double t = -num / den;
                if (den > 0) { if (t < t1) t1 = t; } else if (t > t0) t0 = t;
                if (t0 > t1) return false;
            }
            if ((t1 - t0) * Math.Sqrt(dx * dx + dy * dy) <= ShapeMerge) return false;
            s = new ShapeSeg(a.x + dx * t0, a.y + dy * t0, a.x + dx * t1, a.y + dy * t1);
            return true;
        }
        private static void ShapeOnSegment(ShapeSeg p, double x, double y, List<double> into)
        {
            double rx = p.bx - p.ax, ry = p.by - p.ay, l2 = rx * rx + ry * ry; if (l2 < 1e-24) return;
            double t = ((x - p.ax) * rx + (y - p.ay) * ry) / l2; if (t <= 0 || t >= 1) return;
            double gx = p.ax + rx * t - x, gy = p.ay + ry * t - y;
            if (gx * gx + gy * gy <= (double)ShapeMerge * ShapeMerge) into.Add(t);
        }
        private static void ShapeCross(ShapeSeg p, ShapeSeg q, List<double> tp, List<double> tq)
        {
            double e = ShapeMerge;
            if (Math.Min(p.ax, p.bx) > Math.Max(q.ax, q.bx) + e || Math.Max(p.ax, p.bx) < Math.Min(q.ax, q.bx) - e || Math.Min(p.ay, p.by) > Math.Max(q.ay, q.by) + e || Math.Max(p.ay, p.by) < Math.Min(q.ay, q.by) - e) return;
            ShapeOnSegment(p, q.ax, q.ay, tp); ShapeOnSegment(p, q.bx, q.by, tp); ShapeOnSegment(q, p.ax, p.ay, tq); ShapeOnSegment(q, p.bx, p.by, tq);
            double rx = p.bx - p.ax, ry = p.by - p.ay, sx = q.bx - q.ax, sy = q.by - q.ay, lr = Math.Sqrt(rx * rx + ry * ry), ls = Math.Sqrt(sx * sx + sy * sy);
            double den = rx * sy - ry * sx; if (lr < 1e-12 || ls < 1e-12 || Math.Abs(den) <= 1e-9 * lr * ls) return;
            double ex = q.ax - p.ax, ey = q.ay - p.ay, t = (ex * sy - ey * sx) / den, s = (ex * ry - ey * rx) / den;
            if (t < -e / lr || t > 1 + e / lr || s < -e / ls || s > 1 + e / ls) return;
            tp.Add(Math.Max(0, Math.Min(1, t))); tq.Add(Math.Max(0, Math.Min(1, s)));
        }
        private static bool ShapeMeet(Vector2 p0, Vector2 p1, Vector2 q0, Vector2 q1, out Vector2 x)
        {
            x = p0;
            if (CutSegmentGap(q0, p0, p1) <= ShapeMerge) { x = q0; return true; }
            if (CutSegmentGap(q1, p0, p1) <= ShapeMerge) { x = q1; return true; }
            if (CutSegmentGap(p0, q0, q1) <= ShapeMerge) return true;
            if (CutSegmentGap(p1, q0, q1) <= ShapeMerge) { x = p1; return true; }
            if (!SegCross(p0, p1, q0, q1, out float t, out _)) return false;
            x = p0 + (p1 - p0) * t; return true;
        }
        private static bool ShapeEndsMeet(Vector2[] a, bool aStart, Vector2[] b, bool bStart, bool same)
        {
            Vector2 ea = aStart ? a[0] : a[a.Length - 1], eb = bStart ? b[0] : b[b.Length - 1]; float j2 = CutJoin * CutJoin;
            var near = new List<int>();
            for (int t = 0; t + 1 < b.Length; t++) if (CutSegmentGap(eb, b[t], b[t + 1]) <= CutJoin) near.Add(t);
            for (int s = 0; s + 1 < a.Length; s++)
            {
                if (CutSegmentGap(ea, a[s], a[s + 1]) > CutJoin) continue;
                foreach (int t in near)
                    if (!(same && Math.Abs(s - t) < 2) && ShapeMeet(a[s], a[s + 1], b[t], b[t + 1], out var x) && (x - ea).sqrMagnitude <= j2 && (x - eb).sqrMagnitude <= j2) return true;
            }
            return false;
        }
        public static ShapePlan ShapePlanOf(Vector2[] hull, IList<Vector2[]> paths, bool join = true)
        {
            var plan = new ShapePlan { hull = hull }; var segs = new List<ShapeSeg>(); int nh = hull.Length;
            for (int i = 0; i < nh; i++) { Vector2 a = hull[i], b = hull[(i + 1) % nh]; segs.Add(new ShapeSeg(a.x, a.y, b.x, b.y)); }
            var ends = new List<Vector2>(); var endMark = new List<int>();
            for (int m = 0; m < paths.Count; m++)
            {
                var p = paths[m]; if (p == null || p.Length < 2) continue;
                for (int i = 0; i + 1 < p.Length; i++) if (ShapeClipSegment(hull, p[i], p[i + 1], out var s)) segs.Add(s);
                ends.Add(p[0]); endMark.Add(m); ends.Add(p[p.Length - 1]); endMark.Add(m);
            }
            float j2 = CutJoin * CutJoin, m2 = ShapeMerge * ShapeMerge;
            if (join) for (int i = 0; i < ends.Count; i++)
                for (int k = i + 1; k < ends.Count; k++)
                {
                    if (endMark[i] == endMark[k] && paths[endMark[i]].Length < 3) continue;
                    float d2 = (ends[i] - ends[k]).sqrMagnitude;
                    if (d2 <= j2 && d2 > m2 && !ShapeEndsMeet(paths[endMark[i]], i % 2 == 0, paths[endMark[k]], k % 2 == 0, endMark[i] == endMark[k]) && ShapeClipSegment(hull, ends[i], ends[k], out var s)) segs.Add(s);
                }
            int S = segs.Count; var cuts = new List<double>[S];
            for (int i = 0; i < S; i++) cuts[i] = new List<double> { 0, 1 };
            for (int i = 0; i < S; i++) for (int j = i + 1; j < S; j++) ShapeCross(segs[i], segs[j], cuts[i], cuts[j]);
            var px = new List<double>(); var py = new List<double>(); var grid = new Dictionary<long, List<int>>(); double cell = 4.0 * ShapeMerge;
            int Vertex(double x, double y)
            {
                long gx = (long)Math.Floor(x / cell), gy = (long)Math.Floor(y / cell);
                for (long a = gx - 1; a <= gx + 1; a++)
                    for (long b = gy - 1; b <= gy + 1; b++)
                        if (grid.TryGetValue(a * 4000037L + b, out var list))
                            foreach (int v in list) { double dx = px[v] - x, dy = py[v] - y; if (dx * dx + dy * dy <= (double)ShapeMerge * ShapeMerge) return v; }
                int id = px.Count; px.Add(x); py.Add(y); long key = gx * 4000037L + gy;
                if (!grid.TryGetValue(key, out var at)) grid[key] = at = new List<int>();
                at.Add(id); return id;
            }
            for (int i = 0; i < nh; i++) Vertex(hull[i].x, hull[i].y);
            var adj = new List<HashSet<int>>();
            void Link(int a, int b) { while (adj.Count <= Math.Max(a, b)) adj.Add(new HashSet<int>()); if (a == b) return; adj[a].Add(b); adj[b].Add(a); }
            for (int i = 0; i < S; i++)
            {
                var c = cuts[i]; c.Sort(); var s = segs[i]; int prev = -1;
                foreach (double t in c) { int v = Vertex(s.ax + (s.bx - s.ax) * t, s.ay + (s.by - s.ay) * t); if (prev >= 0 && v != prev) Link(prev, v); prev = v; }
            }
            while (adj.Count < px.Count) adj.Add(new HashSet<int>());
            int N = px.Count; long Key(int a, int b) => (long)a * N + b;
            Dictionary<long, int> faceOf = null; List<List<int>> faces = null; List<int>[] sorted = null;
            for (int round = 0; round < 64; round++)
            {
                var queue = new Queue<int>(); for (int v = 0; v < N; v++) if (adj[v].Count == 1) queue.Enqueue(v);
                while (queue.Count > 0) { int v = queue.Dequeue(); if (adj[v].Count != 1) continue; int u = adj[v].First(); adj[v].Remove(u); adj[u].Remove(v); if (adj[u].Count == 1) queue.Enqueue(u); }
                sorted = new List<int>[N];
                for (int v = 0; v < N; v++) { var l = new List<int>(adj[v]); double vx = px[v], vy = py[v]; l.Sort((a, b) => Math.Atan2(py[a] - vy, px[a] - vx).CompareTo(Math.Atan2(py[b] - vy, px[b] - vx))); sorted[v] = l; }
                faceOf = new Dictionary<long, int>(); faces = new List<List<int>>();
                for (int v = 0; v < N; v++)
                    foreach (int n0 in sorted[v])
                    {
                        if (faceOf.ContainsKey(Key(v, n0))) continue;
                        var ring = new List<int>(); int a = v, b = n0, id = faces.Count;
                        for (int guard = 0; guard <= 4 * N + 8; guard++)
                        {
                            faceOf[Key(a, b)] = id; ring.Add(a);
                            var nb = sorted[b]; int k = nb.IndexOf(a), c = nb[(k - 1 + nb.Count) % nb.Count]; a = b; b = c;
                            if (a == v && b == n0) break;
                        }
                        faces.Add(ring);
                    }
                var bridges = new List<int>();
                for (int v = 0; v < N; v++) foreach (int u in adj[v]) if (v < u && faceOf[Key(v, u)] == faceOf[Key(u, v)]) { bridges.Add(v); bridges.Add(u); }
                if (bridges.Count == 0 || round == 63) break;
                for (int i = 0; i + 1 < bridges.Count; i += 2) { adj[bridges[i]].Remove(bridges[i + 1]); adj[bridges[i + 1]].Remove(bridges[i]); }
            }
            var root = new int[N]; for (int v = 0; v < N; v++) root[v] = v;
            int Find(int v) { while (root[v] != v) { root[v] = root[root[v]]; v = root[v]; } return v; }
            for (int v = 0; v < N; v++) foreach (int u in adj[v]) { int a = Find(v), b = Find(u); if (a != b) root[a] = b; }
            var area = new double[faces.Count]; var comp = new int[faces.Count];
            for (int f = 0; f < faces.Count; f++)
            {
                var r = faces[f]; double s = 0;
                for (int i = 0; i < r.Count; i++) { int a = r[i], b = r[(i + 1) % r.Count]; s += px[a] * py[b] - px[b] * py[a]; }
                area[f] = s / 2; comp[f] = Find(r[0]);
            }
            var outerOf = new Dictionary<int, int>();
            for (int f = 0; f < faces.Count; f++) if (area[f] < 0 && (!outerOf.TryGetValue(comp[f], out int o) || area[f] < area[o])) outerOf[comp[f]] = f;
            Vector2[] Ring(List<int> r) { var q = new Vector2[r.Count]; for (int i = 0; i < r.Count; i++) q[i] = new Vector2((float)px[r[i]], (float)py[r[i]]); return q; }
            var regionOf = new int[faces.Count]; for (int f = 0; f < faces.Count; f++) regionOf[f] = -1;
            for (int f = 0; f < faces.Count; f++)
            {
                if (area[f] <= 0 || outerOf.TryGetValue(comp[f], out int o) && o == f) continue;
                regionOf[f] = plan.outer.Count; plan.outer.Add(Ring(faces[f])); plan.holes.Add(new List<Vector2[]>()); plan.areas.Add((float)area[f]);
            }
            int mainComp = N > 0 ? Find(0) : -1;
            foreach (var kv in outerOf)
            {
                if (kv.Key == mainComp) continue;
                var hole = faces[kv.Value]; var at = new Vector2((float)px[hole[0]], (float)py[hole[0]]); int best = -1; float bestArea = float.MaxValue;
                for (int f = 0; f < faces.Count; f++)
                {
                    int g = regionOf[f]; if (g < 0 || area[f] <= 0 || comp[f] == kv.Key || area[f] >= bestArea || !CutInside(plan.outer[g], at)) continue;
                    best = g; bestArea = (float)area[f];
                }
                if (best < 0) continue;
                plan.holes[best].Add(Ring(hole)); plan.areas[best] -= (float)-area[kv.Value]; regionOf[kv.Value] = best;
            }
            for (int g = 0; g < plan.outer.Count; g++)
                if (plan.areas[g] <= ShapeAreaLeast)
                    for (int f = 0; f < faces.Count; f++) if (regionOf[f] == g) regionOf[f] = -2;
            for (int v = 0; v < N; v++) plan.points.Add(new Vector2((float)px[v], (float)py[v]));
            plan.leaving = new List<int>[N];
            for (int v = 0; v < N; v++)
            {
                plan.leaving[v] = new List<int>();
                foreach (int u in sorted[v]) { plan.leaving[v].Add(plan.from.Count); plan.from.Add(v); plan.to.Add(u); plan.left.Add(regionOf[faceOf[Key(v, u)]]); }
            }
            return plan;
        }

        public sealed class ShapeCell
        {
            public ShapePoly poly; public int[] regions; public int piece; public bool kept = true; public Vector3 centre, lo, hi; public ShapeMass mass;
            public float Outside(Vector3 p)
            {
                float o = float.MinValue;
                for (int i = 0; i < poly.normals.Count; i++) { float d = Vector3.Dot(poly.normals[i], p) - poly.offsets[i]; if (d > o) o = d; }
                return o;
            }
        }
        public struct ShapeFace { public Vector3[] poly; public Vector3 normal; public bool cut; public int cell; }
        public sealed class ShapeGrid
        {
            private Vector3 lo, step; private int nx, ny, nz; private List<int>[] at;
            public static ShapeGrid Of(Vector3[] blo, Vector3[] bhi)
            {
                int n = blo.Length; var g = new ShapeGrid();
                Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
                for (int i = 0; i < n; i++) { lo = Vector3.Min(lo, blo[i]); hi = Vector3.Max(hi, bhi[i]); }
                if (n == 0) lo = hi = Vector3.zero;
                var ext = hi - lo; int dims = 0; double vol = 1;
                for (int k = 0; k < 3; k++) if (ext[k] > 1e-6f) { dims++; vol *= ext[k]; }
                double s = dims > 0 ? Math.Pow(vol / Math.Max(1, n), 1.0 / dims) : 1;
                g.lo = lo; g.nx = Count(ext.x, s); g.ny = Count(ext.y, s); g.nz = Count(ext.z, s);
                g.step = new Vector3(ext.x / g.nx, ext.y / g.ny, ext.z / g.nz);
                g.at = new List<int>[g.nx * g.ny * g.nz];
                for (int i = 0; i < n; i++)
                {
                    int x0 = g.Index(blo[i].x, 0, g.nx), x1 = g.Index(bhi[i].x, 0, g.nx), y0 = g.Index(blo[i].y, 1, g.ny), y1 = g.Index(bhi[i].y, 1, g.ny), z0 = g.Index(blo[i].z, 2, g.nz), z1 = g.Index(bhi[i].z, 2, g.nz);
                    for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                            for (int z = z0; z <= z1; z++) { int b = (x * g.ny + y) * g.nz + z; var l = g.at[b]; if (l == null) g.at[b] = l = new List<int>(); l.Add(i); }
                }
                return g;
            }
            private static int Count(float e, double s) => e > 1e-6f ? Math.Max(1, (int)Math.Min(ShapeGridMost, Math.Ceiling(e / s))) : 1;
            private int Index(float v, int k, int count)
            {
                float d = step[k]; if (!(d > 0)) return 0;
                double f = Math.Floor((v - lo[k]) / (double)d);
                return !(f >= 0) ? 0 : f >= count ? count - 1 : (int)f;
            }
            public List<int> At(Vector3 p) => at[(Index(p.x, 0, nx) * ny + Index(p.y, 1, ny)) * nz + Index(p.z, 2, nz)];
        }
        public sealed class ShapeModel
        {
            public ShapeRecord record; public int marks; public ShapeView[] views; public ShapePlan[] plans; public List<ShapeDeep> deeps;
            public readonly List<ShapeCell> cells = new List<ShapeCell>();
            public readonly List<int> touchA = new List<int>(), touchB = new List<int>();
            public int pieces; public bool[] chopped; public ShapeTree tree;
            private ShapeGrid grid; private ShapeGrid[] across;
            public ShapeGrid Grid
            {
                get
                {
                    if (grid != null) return grid;
                    int n = cells.Count; var lo = new Vector3[n]; var hi = new Vector3[n]; var g = Vector3.one * ShapeGridGap;
                    for (int i = 0; i < n; i++) { lo[i] = cells[i].lo - g; hi[i] = cells[i].hi + g; }
                    return grid = ShapeGrid.Of(lo, hi);
                }
            }
            public ShapeGrid Across(int view)
            {
                if (across == null) across = new ShapeGrid[views.Length];
                if (across[view] != null) return across[view];
                var v = views[view]; int n = cells.Count; var lo = new Vector3[n]; var hi = new Vector3[n]; float g = ShapeGridGap;
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = cells[i].lo - Vector3.one * g, b = cells[i].hi + Vector3.one * g; Vector2 l = new Vector2(float.MaxValue, float.MaxValue), h = new Vector2(float.MinValue, float.MinValue);
                    for (int k = 0; k < 8; k++) { var q = v.Of(new Vector3((k & 1) == 0 ? a.x : b.x, (k & 2) == 0 ? a.y : b.y, (k & 4) == 0 ? a.z : b.z)); l = Vector2.Min(l, q); h = Vector2.Max(h, q); }
                    lo[i] = new Vector3(l.x - g, l.y - g, 0); hi[i] = new Vector3(h.x + g, h.y + g, 0);
                }
                return across[view] = ShapeGrid.Of(lo, hi);
            }
        }
        public sealed class ShapeDeep { public int view, side, largest; public float floor; public ShapePlan plan; }
        public static int ShapeBallSides(float radius, float tolerance)
        {
            if (!(tolerance > 0)) return ShapeBallRound;
            if (!(radius > tolerance)) return ShapeBallLeast;
            int n = (int)Math.Ceiling(Math.PI / Math.Acos(1 - tolerance / (double)radius)); n += n & 1;
            return Math.Max(ShapeBallLeast, Math.Min(ShapeBallRound, n));
        }
        public static bool[] ShapeSkipped(ShapeModel m)
        {
            int nv = m.views.Length, stages = m.cells.Count > 0 ? m.cells[0].regions.Length : 0; if (stages <= nv) return null;
            var used = new bool[stages];
            for (int k = 0; k < m.touchA.Count; k++)
            {
                ShapeCell a = m.cells[m.touchA[k]], b = m.cells[m.touchB[k]]; if (a.kept == b.kept) continue;
                for (int s = nv; s < stages; s++) if (a.regions[s] != b.regions[s]) used[s] = true;
            }
            var skip = new bool[stages]; for (int s = nv; s < stages; s++) skip[s] = !used[s];
            return skip;
        }
        public static bool[] ShapeBallsUsed(ShapeModel m)
        {
            var used = new bool[m.record.marks.Count]; if (m.cells.Count == 0) return used;
            int stage = m.views.Length + (m.deeps != null ? m.deeps.Count : 0), stages = m.cells[0].regions.Length; var skip = ShapeSkipped(m);
            for (int k = 0; k < m.marks && k < m.record.marks.Count && stage < stages; k++)
            {
                var mk = m.record.marks[k]; if (!mk.ball || mk.view >= m.views.Length || !(mk.radius > 0)) continue;
                used[k] = skip != null && !skip[stage]; stage++;
            }
            return used;
        }
        public static ShapeMass ShapeKeptMass(ShapeModel m) { var s = new ShapeMass(); foreach (var c in m.cells) if (c.kept) s.Add(c.mass); return s; }
        public static int ShapeKeptPieces(ShapeModel m)
        {
            var seen = new HashSet<int>(); foreach (var c in m.cells) if (c.kept) seen.Add(c.piece);
            return seen.Count;
        }
        public static bool ShapeKeptExtent(ShapeModel m, out Vector3 lo, out Vector3 hi)
        {
            lo = Vector3.one * float.MaxValue; hi = Vector3.one * float.MinValue; bool any = false;
            foreach (var c in m.cells) if (c.kept) { lo = Vector3.Min(lo, c.lo); hi = Vector3.Max(hi, c.hi); any = true; }
            if (!any) lo = hi = Vector3.zero;
            return any;
        }
        public static List<ShapeFace> ShapeOuterFaces(ShapeModel m, Func<ShapeCell, bool> wood = null)
        {
            if (wood == null) wood = c => c.kept;
            return ShapeTreeOuter(m, wood);
        }
        public static List<List<int>> ShapeKeptParts(ShapeModel m, int without = -1)
        {
            int n = m.cells.Count; var root = new int[n]; for (int i = 0; i < n; i++) root[i] = i;
            int Find(int i) { while (root[i] != i) { root[i] = root[root[i]]; i = root[i]; } return i; }
            bool Kept(int i) => m.cells[i].kept && m.cells[i].piece != without;
            for (int k = 0; k < m.touchA.Count; k++)
            {
                int a = m.touchA[k], b = m.touchB[k]; if (!Kept(a) || !Kept(b)) continue;
                a = Find(a); b = Find(b); if (a != b) root[a] = b;
            }
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++) { if (!Kept(i)) continue; int g = Find(i); if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<int>(); l.Add(i); }
            var parts = groups.Values.ToList();
            double Volume(List<int> p) { double v = 0; foreach (int i in p) v += m.cells[i].mass.v; return v; }
            parts.Sort((a, b) => Volume(b).CompareTo(Volume(a)));
            return parts;
        }
        public static int ShapePieceAt(ShapeModel m, Vector3 p)
        {
            ShapeCell best = null; float near = float.MaxValue; var list = m.Grid.At(p);
            if (list != null) foreach (int i in list) { var c = m.cells[i]; if (!c.kept) continue; float o = c.Outside(p); if (o < near) { near = o; best = c; } }
            if (best != null && near <= 0) return best.piece;
            best = null; near = float.MaxValue;
            foreach (var c in m.cells) { if (!c.kept) continue; float o = c.Outside(p); if (o < near) { near = o; best = c; } }
            return best != null ? best.piece : -1;
        }
        public static Vector3 ShapePieceMark(ShapeModel m, int piece)
        {
            ShapeCell best = null; foreach (var c in m.cells) if (c.kept && c.piece == piece && (best == null || c.mass.v > best.mass.v)) best = c;
            return best != null ? best.centre : Vector3.zero;
        }
        public static string ShapeChopPiece(ShapeRecord r, ShapeModel m, int piece)
        {
            if (piece < 0 || ShapeKeptPieces(m) < 2) return CutNoPath;
            bool found = false; foreach (var c in m.cells) if (c.kept && c.piece == piece) { found = true; break; }
            if (!found) return CutNoPath;
            r.chops.Add(new ShapeChop { at = ShapePieceMark(m, piece), marks = r.marks.Count }); r.edits++;
            return null;
        }
        public static int ShapeLeftovers(ShapeRecord r, ShapeModel m)
        {
            var parts = ShapeKeptParts(m); if (parts.Count < 2) return 0;
            var pieces = new HashSet<int>();
            for (int k = 1; k < parts.Count; k++) foreach (int i in parts[k]) if (pieces.Add(m.cells[i].piece)) r.chops.Add(new ShapeChop { at = ShapePieceMark(m, m.cells[i].piece), marks = r.marks.Count });
            r.edits++;
            return parts.Count - 1;
        }
        public static bool[] ShapeGoes(ShapeModel m, int piece)
        {
            var goes = new bool[m.pieces]; if (piece < 0 || piece >= goes.Length) return goes;
            goes[piece] = true;
            var parts = ShapeKeptParts(m, piece);
            for (int k = 1; k < parts.Count; k++) foreach (int i in parts[k]) goes[m.cells[i].piece] = true;
            return goes;
        }
        public static bool ShapeFrame(ShapeModel m, List<ShapeFace> outer, out bool flip, out Vector3 origin)
        {
            flip = false; origin = Vector3.zero;
            if (!ShapeKeptExtent(m, out var lo, out var hi)) return false;
            float atLo = 0, atHi = 0;
            foreach (var f in outer)
            {
                if (f.normal.z > .999f) { bool on = true; foreach (var q in f.poly) if (Math.Abs(q.z - hi.z) > 1e-5f) { on = false; break; } if (on) atHi += ShapeFaceArea(f.poly); }
                else if (f.normal.z < -.999f) { bool on = true; foreach (var q in f.poly) if (Math.Abs(q.z - lo.z) > 1e-5f) { on = false; break; } if (on) atLo += ShapeFaceArea(f.poly); }
            }
            var r = m.record; flip = atLo > atHi + CutSquareEnd * (r.pole ? r.width : r.thick);
            origin = r.pole ? new Vector3(0, 0, flip ? lo.z : hi.z) : new Vector3((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, flip ? lo.z : hi.z);
            return true;
        }
        public static Vector3 ShapeToItem(Vector3 p, bool flip, Vector3 origin) { var l = p - origin; return flip ? new Vector3(-l.x, l.y, -l.z) : l; }
        public static Vector3 ShapeFromItem(Vector3 p, bool flip, Vector3 origin) => (flip ? new Vector3(-p.x, p.y, -p.z) : p) + origin;
        public static Vector3 ShapeTurnToItem(Vector3 d, bool flip) => flip ? new Vector3(-d.x, d.y, -d.z) : d;
        public static bool ShapeOffTop(ShapeRecord r)
        {
            if (r == null || r.pole) return false;
            foreach (var k in r.marks) if (k.ball || k.view != 0) return true;
            return false;
        }
        public const float ShapeSideways = 1e-4f;
        private struct ShapeEdgeKey : IEquatable<ShapeEdgeKey>
        {
            public long ax, ay, az, bx, by, bz;
            private static long Grid(float x) => (long)Math.Round(x / ShapeMerge);
            public static ShapeEdgeKey Of(Vector3 a, Vector3 b)
            {
                long x0 = Grid(a.x), y0 = Grid(a.y), z0 = Grid(a.z), x1 = Grid(b.x), y1 = Grid(b.y), z1 = Grid(b.z);
                bool first = x0 < x1 || x0 == x1 && (y0 < y1 || y0 == y1 && z0 <= z1);
                return first ? new ShapeEdgeKey { ax = x0, ay = y0, az = z0, bx = x1, by = y1, bz = z1 } : new ShapeEdgeKey { ax = x1, ay = y1, az = z1, bx = x0, by = y0, bz = z0 };
            }
            public bool Equals(ShapeEdgeKey o) => ax == o.ax && ay == o.ay && az == o.az && bx == o.bx && by == o.by && bz == o.bz;
            public override bool Equals(object o) => o is ShapeEdgeKey k && Equals(k);
            public override int GetHashCode() { long h = ((((ax * 397 ^ ay) * 397 ^ az) * 397 ^ bx) * 397 ^ by) * 397 ^ bz; return unchecked((int)h ^ (int)(h >> 32)); }
        }
        private static ShapePlan ShapeKeptPlan(ShapeModel m, List<ShapeFace> outer, HashSet<int> holds)
        {
            var v = m.views[0]; var index = new Dictionary<ShapeEdgeKey, int>(); var kinds = new List<int>(); var ends = new List<Vector3>();
            foreach (var f in outer)
            {
                var p = f.poly; if (!f.cut || p == null || p.Length < 2) continue;
                float up = Vector3.Dot(f.normal, v.d); int kind = up > ShapeSideways ? 1 : up < -ShapeSideways ? 2 : 4;
                for (int i = 0; i < p.Length; i++)
                {
                    Vector3 a = p[i], b = p[(i + 1) % p.Length]; var key = ShapeEdgeKey.Of(a, b);
                    if (index.TryGetValue(key, out int k)) kinds[k] = (kinds[k] | kind) + 8;
                    else { index[key] = kinds.Count; kinds.Add(kind | 8); ends.Add(a); ends.Add(b); }
                }
            }
            var paths = new List<Vector2[]>(); var flat = new HashSet<ShapeEdgeKey>(); float m2 = ShapeMerge * ShapeMerge;
            for (int k = 0; k < kinds.Count; k++)
            {
                int kind = kinds[k] & 7, faces = kinds[k] >> 3;
                if (faces == 2 && (kind == 1 || kind == 2)) continue;
                Vector2 a = v.Of(ends[2 * k]), b = v.Of(ends[2 * k + 1]); if ((b - a).sqrMagnitude <= m2) continue;
                if (flat.Add(ShapeEdgeKey.Of(a, b))) paths.Add(new[] { a, b });
            }
            var plan = ShapePlanOf(v.hull, paths, false); int R = plan.Count;
            var longest = new int[R]; var length = new float[R]; for (int g = 0; g < R; g++) longest[g] = -1;
            for (int h = 0; h < plan.from.Count; h++)
            {
                int g = plan.left[h]; if (g < 0) continue;
                float l = (plan.points[plan.to[h]] - plan.points[plan.from[h]]).sqrMagnitude; if (l > length[g]) { length[g] = l; longest[g] = h; }
            }
            for (int g = 0; g < R; g++)
            {
                int h = longest[g]; if (h < 0) continue;
                Vector2 a = plan.points[plan.from[h]], e = plan.points[plan.to[h]] - a; float l = e.magnitude; var inward = new Vector2(-e.y, e.x) / l; var mid = a + e / 2;
                for (float step = Math.Min(10 * ShapeMerge, l / 4); step > ShapeMerge / 100; step /= 10)
                {
                    var q = mid + inward * step; if (!ShapeInRegion(plan, g, q)) continue;
                    if (ShapeHeldAt(m, 0, q)) holds.Add(g);
                    break;
                }
            }
            return plan;
        }
        private static bool ShapeInRegion(ShapePlan plan, int g, Vector2 q)
        {
            if (!CutInside(plan.outer[g], q)) return false;
            foreach (var hole in plan.holes[g]) if (CutInside(hole, q)) return false;
            return true;
        }
        private static bool ShapeHeldAt(ShapeModel m, int view, Vector2 q)
        {
            var v = m.views[view]; var at = v.At(q, 0); var list = m.Across(view).At(new Vector3(q.x, q.y, 0)); if (list == null) return false;
            foreach (int i in list) { var c = m.cells[i]; if (c.mass.v >= ShapeVolumeLeast && !float.IsNaN(ShapeTopOf(c, at, v.d, 1, float.NaN))) return true; }
            return false;
        }
        public static List<Vector2[]> ShapePlanRings(ShapeModel m, List<ShapeFace> outer = null)
        {
            var rings = new List<Vector2[]>(); var holds = new HashSet<int>(); ShapePlan plan;
            if (ShapeOffTop(m.record)) plan = ShapeKeptPlan(m, outer ?? ShapeOuterFaces(m), holds);
            else { plan = m.plans[0]; foreach (var c in m.cells) if (c.kept && c.mass.v >= ShapeVolumeLeast) holds.Add(c.regions[0]); }
            int H = plan.from.Count; var reverse = new int[H]; var boundary = new bool[H];
            var at = new Dictionary<long, int>(); int N = plan.points.Count;
            for (int h = 0; h < H; h++) at[(long)plan.from[h] * N + plan.to[h]] = h;
            for (int h = 0; h < H; h++) { reverse[h] = at[(long)plan.to[h] * N + plan.from[h]]; }
            for (int h = 0; h < H; h++) boundary[h] = holds.Contains(plan.left[h]) && !holds.Contains(plan.left[reverse[h]]);
            var done = new bool[H];
            for (int h0 = 0; h0 < H; h0++)
            {
                if (!boundary[h0] || done[h0]) continue;
                var ring = new List<Vector2>(); int h = h0;
                for (int guard = 0; guard <= H; guard++)
                {
                    done[h] = true; ring.Add(plan.points[plan.from[h]]);
                    int b = plan.to[h], back = reverse[h]; var out0 = plan.leaving[b]; int k = out0.IndexOf(back), next = -1;
                    for (int s = 1; s <= out0.Count; s++) { int c = out0[(k - s + out0.Count) % out0.Count]; if (boundary[c]) { next = c; break; } }
                    if (next < 0 || next == h0) break;
                    h = next;
                }
                var clean = CutClean(ring);
                if (clean.Length >= 3 && Math.Abs(CutArea(clean)) > ShapeAreaLeast * 100) rings.Add(clean);
            }
            return rings;
        }
        public static List<Vector3[]> ShapeInkRuns(ShapeModel m, ShapeMark mark, bool used = false)
        {
            var runs = new List<Vector3[]>(); if (mark.ball || mark.path == null) return runs;
            var view = m.views[mark.view]; int side = mark.side;
            var pts = new List<Vector2>(); var run = new List<Vector3>();
            foreach (var piece in CutClipLine(view.hull, mark.path))
            {
                pts.Clear(); pts.Add(piece[0]);
                for (int i = 1; i < piece.Length; i++) ShapeInkFill(m, view, mark.view, side, used, piece[i - 1], piece[i], pts, 0);
                run.Clear();
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1], d = b - a; float l = d.magnitude; if (l < 1e-7f) continue;
                    var mid = (a + b) / 2; var perp = new Vector2(-d.y, d.x) * (Math.Min(ShapeInkSide, l / 4) / l);
                    bool shown = ShapeInkShown(m, view, mark.view, side, used, mid, perp);
                    if (shown) { if (run.Count == 0) run.Add(ShapeInkPoint(m, view, mark.view, side, a)); run.Add(ShapeInkPoint(m, view, mark.view, side, b)); }
                    else if (run.Count > 0) { ShapeInkKeep(runs, run, used); run.Clear(); }
                }
                ShapeInkKeep(runs, run, used);
            }
            return runs;
        }
        private static void ShapeInkKeep(List<Vector3[]> runs, List<Vector3> run, bool used)
        {
            if (run.Count < 2) return;
            if (used)
            {
                float l = 0; for (int i = 1; i < run.Count && l < CutJoin; i++) l += new Vector2(run[i].x - run[i - 1].x, run[i].y - run[i - 1].y).magnitude;
                if (l < CutJoin) return;
            }
            runs.Add(run.ToArray());
        }
        public static List<ShapeMark> ShapeMarksShown(ShapeModel kept, ShapeRecord r, int view, int side)
        {
            var list = new List<ShapeMark>(); int locked = kept != null ? r.Locked : 0;
            for (int k = 0; k < r.marks.Count; k++)
            {
                var mk = r.marks[k]; if (mk.ball || mk.view != view || mk.side != side) continue;
                if (k >= locked) { list.Add(mk); continue; }
                foreach (var run in ShapeInkRuns(kept, mk, true))
                {
                    var p = new Vector2[run.Length]; for (int i = 0; i < run.Length; i++) p[i] = new Vector2(run[i].x, run[i].y);
                    list.Add(new ShapeMark { view = mk.view, side = mk.side, colour = mk.colour, path = p });
                }
            }
            return list;
        }
        public static int ShapeErase(ShapeRecord r, int view, int side, Vector2 at, out bool locked)
        {
            locked = false; int lockAt = r.Locked, n = 0; ShapeView seen = default; bool looked = false;
            for (int k = r.marks.Count - 1; k >= 0; k--)
            {
                var m = r.marks[k]; bool near = false;
                if (m.ball)
                {
                    if (view < 0 || view >= r.Views) continue;
                    if (!looked) { seen = ShapeViewOf(r.pole, view, r.length, r.width, r.thick); looked = true; }
                    near = (seen.Of(m.centre) - at).sqrMagnitude <= CutEraseReach * CutEraseReach;
                }
                else
                {
                    if (m.view != view || side != 0 && m.side != side || m.path == null) continue;
                    for (int i = 0; i + 1 < m.path.Length && !near; i++) near = CutSegmentGap(at, m.path[i], m.path[i + 1]) <= CutEraseReach;
                }
                if (!near) continue;
                if (k < lockAt) { locked = true; continue; }
                r.marks.RemoveAt(k); n++;
            }
            if (n > 0) r.edits++;
            return n;
        }
        private static void ShapeVector(System.Text.StringBuilder sb, Vector3 v) => sb.Append(CutNumber(v.x)).Append(' ').Append(CutNumber(v.y)).Append(' ').Append(CutNumber(v.z));
        public static string ShapeWrite(IEnumerable<ShapeRecord> records)
        {
            bool bent = false; foreach (var r in records) if (r != null && r.Bent) { bent = true; break; }
            var sb = new System.Text.StringBuilder(bent ? ShapeBentVersion : ShapeVersion);
            foreach (var r in records)
            {
                if (r == null || r.id <= 0 || r.marks.Count == 0 && r.chops.Count == 0 && r.bends.Count == 0) continue;
                sb.Append('|').Append(r.id.ToString(CultureInfo.InvariantCulture)).Append(',').Append(r.pole ? '1' : '0').Append(',').Append(CutNumber(r.length)).Append(',')
                    .Append(CutNumber(r.width)).Append(',').Append(CutNumber(r.thick)).Append(';');
                for (int i = 0; i < r.chops.Count; i++) { if (i > 0) sb.Append(' '); ShapeVector(sb, r.chops[i].at); sb.Append(' ').Append(r.chops[i].marks.ToString(CultureInfo.InvariantCulture)); }
                foreach (var m in r.marks)
                {
                    sb.Append(';'); if (m.ball) sb.Append("b,");
                    sb.Append(m.view.ToString(CultureInfo.InvariantCulture)).Append(',').Append(m.side > 0 ? "1" : "-1").Append(',').Append(m.colour.ToString(CultureInfo.InvariantCulture)).Append(',');
                    if (m.ball) { ShapeVector(sb, m.centre); sb.Append(' ').Append(CutNumber(m.radius)); continue; }
                    if (m.deep) sb.Append(CutNumber(m.floor));
                    sb.Append(','); CutPoints(sb, m.path);
                }
                if (!bent) continue;
                foreach (var k in r.bends)
                    sb.Append(";k,").Append(CutNumber(k.from)).Append(',').Append(CutNumber(k.length)).Append(',').Append(CutNumber(k.flat)).Append(',').Append(CutNumber(k.side)).Append(',')
                        .Append(CutNumber(k.twist)).Append(',').Append(k.slices.ToString(CultureInfo.InvariantCulture));
                if (r.Bent && r.Placed) sb.Append(";a,").Append(CutNumber(r.along)).Append(',').Append(CutNumber(r.across.x)).Append(',').Append(CutNumber(r.across.y)).Append(',').Append(CutNumber(r.exact));
            }
            return sb.ToString();
        }
        public static Dictionary<int, ShapeRecord> ShapeRead(string text, out bool older)
        {
            var result = new Dictionary<int, ShapeRecord>(); older = false;
            if (string.IsNullOrEmpty(text)) return result;
            var records = text.Split('|');
            if (records[0] == CutVersion) { older = true; return result; }
            bool bent = records[0] == ShapeBentVersion, depths = bent || records[0] == ShapeVersion;
            if (!depths && records[0] != ShapeThroughVersion) throw new InvalidDataException("Unknown shape record version " + records[0]);
            for (int i = 1; i < records.Length; i++)
            {
                var fields = records[i].Split(';'); if (fields.Length < 2) throw new InvalidDataException("Bad shape record");
                var head = fields[0].Split(',');
                if (head.Length != 5 || !int.TryParse(head[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0 || result.ContainsKey(id) || head[1] != "0" && head[1] != "1")
                    throw new InvalidDataException("Bad shape record head");
                var r = new ShapeRecord { id = id, pole = head[1] == "1", length = CutFloat(head[2]), width = CutFloat(head[3]), thick = CutFloat(head[4]) };
                if (r.length <= 0 || r.width <= 0 || r.thick <= 0) throw new InvalidDataException("Bad shape record sizes");
                for (int k = 2; k < fields.Length; k++)
                {
                    if (bent && fields[k].StartsWith("k,", StringComparison.Ordinal)) { r.bends.Add(ShapeReadBend(fields[k])); continue; }
                    if (bent && fields[k].StartsWith("a,", StringComparison.Ordinal)) { ShapeReadPlace(fields[k], r); continue; }
                    if (r.marks.Count >= CutMaxMarks) throw new InvalidDataException("Too many shape marks");
                    if (depths && fields[k].StartsWith("b,", StringComparison.Ordinal)) { r.marks.Add(ShapeReadBall(fields[k], r.Views)); continue; }
                    int count = depths ? 5 : 4; var m = fields[k].Split(new[] { ',' }, count);
                    if (m.Length != count || !int.TryParse(m[0], NumberStyles.None, CultureInfo.InvariantCulture, out int view) || view >= r.Views || m[1] != "1" && m[1] != "-1"
                        || !int.TryParse(m[2], NumberStyles.None, CultureInfo.InvariantCulture, out int colour) || colour < 1 || colour > CutInks)
                        throw new InvalidDataException("Bad shape mark");
                    var mark = new ShapeMark { view = view, side = m[1] == "1" ? 1 : -1, colour = colour, path = CutReadPoints(m[count - 1], 2) };
                    if (depths && m[3].Length > 0) { mark.deep = true; mark.floor = CutFloat(m[3]); }
                    r.marks.Add(mark);
                }
                if (fields[1].Length > 0)
                {
                    var c = fields[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (c.Length % 4 != 0 || c.Length / 4 > CutMaxChops) throw new InvalidDataException("Bad shape chops");
                    for (int k = 0; k < c.Length; k += 4)
                    {
                        if (!int.TryParse(c[k + 3], NumberStyles.None, CultureInfo.InvariantCulture, out int before) || before > r.marks.Count) throw new InvalidDataException("Bad shape chop");
                        r.chops.Add(new ShapeChop { at = new Vector3(CutFloat(c[k]), CutFloat(c[k + 1]), CutFloat(c[k + 2])), marks = before });
                    }
                }
                if (r.marks.Count == 0 && r.chops.Count == 0 && r.bends.Count == 0) throw new InvalidDataException("An empty shape record");
                if (r.bends.Count > BendMost) throw new InvalidDataException("Too many bends");
                r.bends.Sort((a, b) => a.from.CompareTo(b.from));
                for (int k = 1; k < r.bends.Count; k++) if (r.bends[k].from < r.bends[k - 1].End - BendOverlap) throw new InvalidDataException("Bends overlap");
                result[id] = r;
            }
            return result;
        }
        private static ShapeBend ShapeReadBend(string s)
        {
            var f = s.Split(',');
            if (f.Length != 7 || !int.TryParse(f[6], NumberStyles.None, CultureInfo.InvariantCulture, out int slices) || slices < 1 || slices > BendMostSlices) throw new InvalidDataException("Bad bend");
            var b = new ShapeBend { from = CutFloat(f[1]), length = CutFloat(f[2]), flat = BendAngleRead(f[3]), side = BendAngleRead(f[4]), twist = BendAngleRead(f[5]), slices = slices };
            if (b.from < 0 || !(b.length > 0)) throw new InvalidDataException("Bad bend place");
            return b;
        }
        private static void ShapeReadPlace(string s, ShapeRecord r)
        {
            var f = s.Split(',');
            if (f.Length != 5) throw new InvalidDataException("Bad bend placement");
            r.along = CutFloat(f[1]); r.across = new Vector2(CutFloat(f[2]), CutFloat(f[3])); r.exact = CutFloat(f[4]);
            if (r.along < 0 || r.exact < 0) throw new InvalidDataException("Bad bend placement");
        }
        private static float BendAngleRead(string s)
        {
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) || !(Math.Abs(f) <= BendMostAngle + BendAngleGap)) throw new InvalidDataException("Bad bend angle: " + s);
            return f;
        }
        private static ShapeMark ShapeReadBall(string s, int views)
        {
            var b = s.Split(',');
            if (b.Length != 5 || !int.TryParse(b[1], NumberStyles.None, CultureInfo.InvariantCulture, out int view) || view >= views || b[2] != "1" && b[2] != "-1"
                || !int.TryParse(b[3], NumberStyles.None, CultureInfo.InvariantCulture, out int colour) || colour < 1 || colour > CutInks)
                throw new InvalidDataException("Bad shape ball");
            var n = b[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (n.Length != 4) throw new InvalidDataException("Bad shape ball");
            float radius = CutFloat(n[3]); if (!(radius > 0)) throw new InvalidDataException("Bad shape ball radius");
            return new ShapeMark { ball = true, view = view, side = b[2] == "1" ? 1 : -1, colour = colour, centre = new Vector3(CutFloat(n[0]), CutFloat(n[1]), CutFloat(n[2])), radius = radius };
        }
        public const float ShapeInkStep = .002f, ShapeInkBend = .0003f, ShapeInkSide = .001f, ShapeTintLift = .001f, ShapeAimDepth = .001f, ShapeAimReach = 1.8f;
        public static readonly Color CutTint = new Color(.55f, .2f, .1f, .45f);
        public static float ShapeTop(ShapeModel m, ShapeView view, int side, Vector2 q)
        {
            var at = view.At(q, 0); var d = view.d; float best = float.NaN; int k = ShapeViewIndex(m, view);
            if (k < 0) { foreach (var c in m.cells) best = ShapeTopOf(c, at, d, side, best); return best; }
            var list = m.Across(k).At(new Vector3(q.x, q.y, 0));
            if (list != null) foreach (int i in list) best = ShapeTopOf(m.cells[i], at, d, side, best);
            return best;
        }
        private static int ShapeViewIndex(ShapeModel m, ShapeView v)
        {
            for (int k = 0; k < m.views.Length; k++) { var w = m.views[k]; if (w.d == v.d && w.e1 == v.e1 && w.e2 == v.e2 && w.o == v.o) return k; }
            return -1;
        }
        private static float ShapeTopOf(ShapeCell c, Vector3 at, Vector3 d, int side, float best)
        {
            if (!c.kept || !ShapeLineMeets(at, d, c.lo, c.hi)) return best;
            float lo = float.MinValue, hi = float.MaxValue; bool none = false; var p = c.poly;
            for (int i = 0; i < p.normals.Count && !none; i++)
            {
                float a = Vector3.Dot(p.normals[i], at) - p.offsets[i], b = Vector3.Dot(p.normals[i], d);
                if (Math.Abs(b) < 1e-9f) { if (a > ShapePlaneGap) none = true; continue; }
                float t = -a / b;
                if (b > 0) { if (t < hi) hi = t; } else if (t > lo) lo = t;
                if (lo > hi + ShapePlaneGap) none = true;
            }
            if (none || hi - lo < 1e-6f) return best;
            float top = side > 0 ? hi : lo;
            return float.IsNaN(best) || (side > 0 ? top > best : top < best) ? top : best;
        }
        public static bool ShapeRayEnter(ShapeModel m, Vector3 from, Vector3 dir, out float enter, out Vector3 normal)
        {
            enter = float.MaxValue; normal = Vector3.zero; bool hit = false;
            foreach (var c in m.cells)
            {
                if (!c.kept || !ShapeRayBox(from, dir, c.lo, c.hi, enter)) continue;
                float lo = 0, hi = enter; int at = -1; bool none = false; var p = c.poly;
                for (int i = 0; i < p.normals.Count && !none; i++)
                {
                    float a = Vector3.Dot(p.normals[i], from) - p.offsets[i], b = Vector3.Dot(p.normals[i], dir);
                    if (Math.Abs(b) < 1e-9f) { if (a > ShapePlaneGap) none = true; continue; }
                    float t = -a / b;
                    if (b < 0) { if (t > lo) { lo = t; at = i; } } else if (t < hi) hi = t;
                    if (lo > hi) none = true;
                }
                if (none || at < 0) continue;
                enter = lo; normal = p.normals[at]; hit = true;
            }
            return hit;
        }
        private static bool ShapeRayBox(Vector3 from, Vector3 dir, Vector3 lo, Vector3 hi, float most)
        {
            float t0 = 0, t1 = most, g = ShapePlaneGap;
            for (int k = 0; k < 3; k++)
            {
                if (Math.Abs(dir[k]) < 1e-9f) { if (from[k] < lo[k] - g || from[k] > hi[k] + g) return false; continue; }
                float a = (lo[k] - g - from[k]) / dir[k], b = (hi[k] + g - from[k]) / dir[k];
                if (a > b) { var x = a; a = b; b = x; }
                if (a > t0) t0 = a; if (b < t1) t1 = b;
                if (t0 > t1) return false;
            }
            return true;
        }
        private static bool ShapeLineMeets(Vector3 at, Vector3 d, Vector3 lo, Vector3 hi)
        {
            float t0 = float.MinValue, t1 = float.MaxValue, g = ShapePlaneGap;
            for (int k = 0; k < 3; k++)
            {
                if (Math.Abs(d[k]) < 1e-9f) { if (at[k] < lo[k] - g || at[k] > hi[k] + g) return false; continue; }
                float a = (lo[k] - g - at[k]) / d[k], b = (hi[k] + g - at[k]) / d[k];
                if (a > b) { var x = a; a = b; b = x; }
                if (a > t0) t0 = a; if (b < t1) t1 = b;
                if (t0 > t1) return false;
            }
            return true;
        }
        private static bool ShapeInkShown(ShapeModel m, ShapeView view, int view0, int side, bool used, Vector2 q, Vector2 perp)
        {
            if (float.IsNaN(ShapeTop(m, view, side, q + perp)) || float.IsNaN(ShapeTop(m, view, side, q - perp))) return false;
            if (!used) return true;
            var far = perp * (CutJoin / perp.magnitude);
            return ShapeCutDown(m, view, view0, side, q + far) == ShapeCutDown(m, view, view0, side, q - far) && !ShapeStep(m, view, view0, side, q, far);
        }
        private static bool ShapeStep(ShapeModel m, ShapeView view, int view0, int side, Vector2 q, Vector2 far)
        {
            float a = ShapeStepEnd(m, view, view0, side, q, far), b = ShapeStepEnd(m, view, view0, side, q, -far);
            if (float.IsInfinity(a) || float.IsInfinity(b)) return false;
            return float.IsNaN(a) || float.IsNaN(b) || Math.Abs(a - b) > ShapeInkSide;
        }
        private static float ShapeStepEnd(ShapeModel m, ShapeView view, int view0, int side, Vector2 q, Vector2 far)
        {
            Vector2 near = q + far / 2, out2 = q + far;
            if (!CutInside(view.hull, near)) return float.PositiveInfinity;
            float a = ShapeTop(m, view, side, near);
            if (float.IsNaN(a)) return a;
            a -= ShapeSurface(m.record, view, view0, side, near);
            if (!CutInside(view.hull, out2)) return a;
            float b = ShapeTop(m, view, side, out2);
            return float.IsNaN(b) ? a : 2 * a - (b - ShapeSurface(m.record, view, view0, side, out2));
        }
        private static bool ShapeCutDown(ShapeModel m, ShapeView view, int view0, int side, Vector2 q)
        {
            if (!CutInside(view.hull, q)) return false;
            float h = ShapeTop(m, view, side, q);
            return float.IsNaN(h) || Math.Abs(h - ShapeSurface(m.record, view, view0, side, q)) > ShapeInkSide;
        }
        private static void ShapeInkFill(ShapeModel m, ShapeView view, int view0, int side, bool used, Vector2 a, Vector2 b, List<Vector2> into, int depth)
        {
            if (depth < 8 && (b - a).sqrMagnitude > 4 * ShapeInkStep * ShapeInkStep)
            {
                var mid = (a + b) / 2; var d = b - a; var perp = new Vector2(-d.y, d.x) * (ShapeInkSide / d.magnitude);
                float ta = ShapeTop(m, view, side, a), tb = ShapeTop(m, view, side, b), tm = ShapeTop(m, view, side, mid);
                bool shown = ShapeInkShown(m, view, view0, side, used, mid, perp);
                bool bend = float.IsNaN(ta) != float.IsNaN(tm) || float.IsNaN(tb) != float.IsNaN(tm) || !float.IsNaN(tm) && !float.IsNaN(ta) && !float.IsNaN(tb) && Math.Abs(tm - (ta + tb) / 2) > ShapeInkBend
                    || ShapeInkShown(m, view, view0, side, used, a, perp) != shown || ShapeInkShown(m, view, view0, side, used, b, perp) != shown;
                if (bend) { ShapeInkFill(m, view, view0, side, used, a, mid, into, depth + 1); ShapeInkFill(m, view, view0, side, used, mid, b, into, depth + 1); return; }
            }
            into.Add(b);
        }
        private static Vector3 ShapeInkPoint(ShapeModel m, ShapeView view, int view0, int side, Vector2 q)
        {
            float h = ShapeTop(m, view, side, q);
            return new Vector3(q.x, q.y, float.IsNaN(h) ? ShapeSurface(m.record, view, view0, side, q) : h);
        }

        public sealed class ShapeHull { public Vector3[] v, n, e; }
        public sealed class ShapeSkin
        {
            public Vector3[] normal; public float[] offset, half; public Vector3[][] edge; public float[][] edgeOff;
            public int Count => normal.Length;
            public float Off(int f, Vector3 q)
            {
                float o = float.MinValue; var en = edge[f]; var eo = edgeOff[f];
                for (int k = 0; k < en.Length; k++) { float d = Vector3.Dot(en[k], q) - eo[k]; if (d > o) o = d; }
                return o;
            }
        }
        public sealed class ShapeItem
        {
            public bool flip, partsInItem; public Vector3 origin, lo, hi, straightLo, straightHi, stub, massCentre, massSize, floatSize; public Quaternion massTurn = Quaternion.identity; public double volume;
            public List<ShapeFace> outer; public List<ShapePoly> parts; public float slack; public ShapeHull[] hulls; public ShapeSkin skin; public Vector2[] section; public ShapeCurve curve;
            public Vector3[] floats; public float[] floatShares; public Vector3 floatUp;
            public Vector3 ToItem(Vector3 p) => ShapeToItem(p, flip, origin);
            public Vector3 Place(Vector3 item) => curve != null ? curve.Place(item) : item;
        }
        public sealed class ShapeCurve
        {
            public float[] z, u; public Vector3[] at; public Quaternion[] turn;
            public int Seg(float zi)
            {
                int lo = 0, hi = z.Length - 1;
                while (hi - lo > 1) { int mid = (lo + hi) / 2; if (z[mid] >= zi) lo = mid; else hi = mid; }
                return lo;
            }
            public Vector3 Place(Vector3 p)
            {
                int n = z.Length;
                if (n < 2 || p.z >= z[0]) return at[0] + turn[0] * new Vector3(p.x, p.y, p.z - z[0]);
                if (p.z <= z[n - 1]) return at[n - 1] + turn[n - 1] * new Vector3(p.x, p.y, p.z - z[n - 1]);
                int i = Seg(p.z); float t = (z[i] - p.z) / (z[i] - z[i + 1]); var flat = new Vector3(p.x, p.y, 0);
                var a = at[i] + turn[i] * flat; var b = at[i + 1] + turn[i + 1] * flat;
                return a + (b - a) * t;
            }
            public Quaternion TurnAt(float zi)
            {
                int n = z.Length;
                if (n < 2 || zi >= z[0]) return turn[0];
                if (zi <= z[n - 1]) return turn[n - 1];
                int i = Seg(zi); return BendBlend(turn[i], turn[i + 1], (z[i] - zi) / (z[i] - z[i + 1]));
            }
        }
        public static Quaternion BendBlend(Quaternion a, Quaternion b, float t)
        {
            if (a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0) b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
            float x = a.x + (b.x - a.x) * t, y = a.y + (b.y - a.y) * t, z = a.z + (b.z - a.z) * t, w = a.w + (b.w - a.w) * t, m = (float)Math.Sqrt(x * x + y * y + z * z + w * w);
            return m > 1e-9f ? new Quaternion(x / m, y / m, z / m, w / m) : a;
        }
        private struct BendQ
        {
            public double x, y, z, w;
            public BendQ(double x, double y, double z, double w) { this.x = x; this.y = y; this.z = z; this.w = w; }
            public static readonly BendQ One = new BendQ(0, 0, 0, 1);
            public static BendQ Of(TreeVec v) { double a = v.Length; if (a < 1e-12) return One; double s = Math.Sin(a / 2) / a; return new BendQ(v.x * s, v.y * s, v.z * s, Math.Cos(a / 2)); }
            public static BendQ operator *(BendQ a, BendQ b) => new BendQ(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
            public BendQ Back => new BendQ(-x, -y, -z, w);
            public TreeVec Turn(TreeVec v) { var u = new TreeVec(x, y, z); var t = TreeVec.Cross(u, v) * 2; return v + t * w + TreeVec.Cross(u, t); }
            public Quaternion Single { get { double m = Math.Sqrt(x * x + y * y + z * z + w * w); return new Quaternion((float)(x / m), (float)(y / m), (float)(z / m), (float)(w / m)); } }
        }
        private struct BendStep { public double l; public TreeVec theta; }
        public static TreeVec BendTheta(ShapeBend b) => new TreeVec(b.flat * Math.PI / 180, -b.side * Math.PI / 180, b.twist * Math.PI / 180);
        public static int BendSlices(float length, float flat, float side, float twist, float width, float chord, float wring)
        {
            double a = Math.Sqrt((double)flat * flat + (double)side * side) * Math.PI / 180, h = Math.Abs(twist) * Math.PI / 180;
            double n = Math.Max(Math.Ceiling(Math.Sqrt(Math.Max(0, length) * a / (8 * chord))), Math.Ceiling(h * width / (4 * wring)));
            return (int)Math.Max(1, Math.Min(BendMostSlices, n));
        }
        public static float BendLeast(bool pole, float width, float thick, float flat, float side, float twist)
        {
            double f = Math.Abs(flat) * Math.PI / 180, s = Math.Abs(side) * Math.PI / 180, t = Math.Abs(twist) * Math.PI / 180;
            return (float)(pole ? width * Math.Sqrt(f * f + s * s) + width / 2 * t : thick * f + width * s + width / 2 * t);
        }
        private static TreeVec BendRun(TreeVec theta, double l)
        {
            var v = new TreeVec(0, 0, -l); double a = theta.Length;
            if (a < 1e-9) return v;
            var k = theta * (1 / a); var kv = TreeVec.Cross(k, v);
            return v + kv * ((1 - Math.Cos(a)) / a) + TreeVec.Cross(k, kv) * (1 - Math.Sin(a) / a);
        }
        public static ShapeCurve ShapeCurveOf(ShapeRecord r, bool coarse, float chord)
        {
            var steps = new List<BendStep>(); double u0 = 0;
            foreach (var b in r.bends)
            {
                if (b.from > u0 + 1e-7) steps.Add(new BendStep { l = b.from - u0, theta = new TreeVec(0, 0, 0) });
                int n = coarse ? BendSlices(b.length, b.flat, b.side, b.twist, r.width, chord, chord) : Math.Max(1, Math.Min(BendMostSlices, b.slices));
                var th = BendTheta(b) * (1.0 / n);
                for (int i = 0; i < n; i++) steps.Add(new BendStep { l = b.length / (double)n, theta = th });
                u0 = Math.Max(u0, b.from + (double)b.length);
            }
            double along = Math.Max(0, r.along);
            if (along > u0 + 1e-9) steps.Add(new BendStep { l = along - u0, theta = new TreeVec(0, 0, 0) });
            var d = new TreeVec(r.across.x, r.across.y, 0);
            var taus = new List<double>(); var cs = new List<TreeVec>(); var fs = new List<BendQ>(); var us = new List<double>();
            double u = 0, tau = 0; var c = new TreeVec(0, 0, 0); var f = BendQ.One; int start = along <= 1e-9 ? 0 : -1;
            taus.Add(0); cs.Add(c); fs.Add(f); us.Add(0);
            void Advance(BendStep s)
            {
                c = c + f.Turn(BendRun(s.theta, s.l)); tau += (new TreeVec(0, 0, -s.l) + TreeVec.Cross(s.theta, d)).Length; f = f * BendQ.Of(s.theta); u += s.l;
                taus.Add(tau); cs.Add(c); fs.Add(f); us.Add(u);
            }
            foreach (var s in steps)
            {
                if (start < 0 && along > u + 1e-9 && along < u + s.l - 1e-9)
                {
                    double part = (along - u) / s.l;
                    Advance(new BendStep { l = s.l * part, theta = s.theta * part }); start = taus.Count - 1;
                    Advance(new BendStep { l = s.l * (1 - part), theta = s.theta * (1 - part) });
                    continue;
                }
                Advance(s);
                if (start < 0 && Math.Abs(u - along) <= 1e-9) start = taus.Count - 1;
            }
            if (start < 0) start = taus.Count - 1;
            var fsBack = fs[start].Back; var cs0 = cs[start] + fs[start].Turn(d); int count = taus.Count - start;
            var curve = new ShapeCurve { z = new float[count], u = new float[count], at = new Vector3[count], turn = new Quaternion[count] };
            for (int j = 0; j < count; j++)
            {
                int k = start + j; var p = fsBack.Turn(cs[k] + fs[k].Turn(d) - cs0);
                curve.z[j] = (float)-(taus[k] - taus[start]); curve.u[j] = (float)us[k]; curve.at[j] = new Vector3((float)p.x, (float)p.y, (float)p.z); curve.turn[j] = (fsBack * fs[k]).Single;
            }
            return curve;
        }
        public static float BendU(ShapeCurve c, float along, float a)
        {
            if (c == null || c.u == null || c.z.Length < 2) return a + along;
            float z = -a; int n = c.z.Length;
            if (z >= c.z[0]) return c.u[0] - (z - c.z[0]);
            if (z <= c.z[n - 1]) return c.u[n - 1] + (c.z[n - 1] - z);
            int i = c.Seg(z); float t = (c.z[i] - z) / (c.z[i] - c.z[i + 1]);
            return c.u[i] + (c.u[i + 1] - c.u[i]) * t;
        }
        public static float BendOwn(ShapeCurve c, float along, float u)
        {
            if (c == null || c.u == null || c.z.Length < 2) return u - along;
            int n = c.u.Length;
            if (u <= c.u[0]) return -c.z[0] - (c.u[0] - u);
            if (u >= c.u[n - 1]) return -c.z[n - 1] + (u - c.u[n - 1]);
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (c.u[mid] <= u) lo = mid; else hi = mid; }
            float t = c.u[hi] > c.u[lo] ? (u - c.u[lo]) / (c.u[hi] - c.u[lo]) : 0;
            return -(c.z[lo] + (c.z[hi] - c.z[lo]) * t);
        }
        public static Vector3 BendPoint(ShapeCurve c, float a) => c != null ? c.Place(new Vector3(0, 0, -a)) : new Vector3(0, 0, -a);
        public static float BendNearest(ShapeCurve c, float length, Vector3 o, Vector3 d)
        {
            float best = float.MaxValue, at = 0;
            if (c == null || c.z.Length < 2) { BendCloser(Vector3.zero, new Vector3(0, 0, -length), 0, length, o, d, ref best, ref at); return at; }
            var prev = c.at[0]; float aPrev = -c.z[0];
            for (int j = 1; j <= c.z.Length && aPrev < length; j++)
            {
                float aNext = j < c.z.Length ? Math.Min(length, -c.z[j]) : length;
                var next = j < c.z.Length && aNext >= -c.z[j] ? c.at[j] : c.Place(new Vector3(0, 0, -aNext));
                if (aNext > aPrev + 1e-7f) BendCloser(prev, next, aPrev, aNext, o, d, ref best, ref at);
                prev = next; aPrev = aNext;
            }
            return at;
        }
        private static void BendCloser(Vector3 a, Vector3 b, float aA, float aB, Vector3 o, Vector3 d, ref float best, ref float at)
        {
            var e = b - a; float ee = Vector3.Dot(e, e); if (ee < 1e-12f) return;
            var w = a - o; float ew = Vector3.Dot(e, w), dd = Vector3.Dot(d, d), t, s = 0;
            if (dd < 1e-12f) t = Mathf.Clamp01(-ew / ee);
            else
            {
                float ed = Vector3.Dot(e, d), dw = Vector3.Dot(d, w), den = ee * dd - ed * ed;
                t = Mathf.Clamp01(den > 1e-12f ? (ed * dw - dd * ew) / den : 0); s = (dw + t * ed) / dd;
                if (s < 0) { s = 0; t = Mathf.Clamp01(-ew / ee); }
            }
            float gap = (w + e * t - d * s).sqrMagnitude;
            if (gap < best) { best = gap; at = aA + (aB - aA) * t; }
        }
        public static float BendSnap(float a, float length)
        {
            if (!(length > 0)) return 0;
            if (length - a <= BendGrid + 1e-5f) return length;
            float s = (float)Math.Round(Math.Round(a / BendGrid) * BendGrid, 4);
            return s < 0 ? 0 : s > length ? length : s;
        }
        public static int BendAt(ShapeRecord r, float u)
        {
            if (r == null) return -1;
            for (int k = 0; k < r.bends.Count; k++) if (u > r.bends[k].from + 1e-4f && u < r.bends[k].End - 1e-4f) return k;
            return -1;
        }
        public static void BendRoom(ShapeRecord r, int skip, float u, float low, float high, out float lo, out float hi)
        {
            lo = low; hi = high;
            if (r == null) return;
            for (int k = 0; k < r.bends.Count; k++)
            {
                if (k == skip) continue;
                var b = r.bends[k];
                if (b.End <= u + 1e-4f) lo = Math.Max(lo, b.End); else if (b.from >= u - 1e-4f) hi = Math.Min(hi, b.from);
            }
        }
        public static bool BendPlace(bool sharp, float start, float end, float need, float lo, float hi, out float from, out float length)
        {
            if (sharp) { length = Math.Max(need, BendSharpLeast); from = start - length / 2; }
            else
            {
                from = Math.Min(start, end); length = Math.Abs(end - start);
                if (length < need)
                {
                    float more = need - length, up = Math.Min(more, Math.Max(0, hi - from - length));
                    length += up; more -= up;
                    float down = Math.Min(more, Math.Max(0, from - lo)); from -= down; length += down;
                }
            }
            if (from + length > hi) from = hi - length;
            if (from < lo) from = lo;
            return from + length <= hi + 1e-5f && length >= need - 1e-5f && length > 0;
        }
        public static bool BendStraight(ShapeBend b) => Math.Abs(b.flat) < 1e-3f && Math.Abs(b.side) < 1e-3f && Math.Abs(b.twist) < 1e-3f;
        public static ShapeBend BendTurned(ShapeBend b, int which, int dir, Vector2 toward, bool pole)
        {
            float step = BendNotch * Math.Sign(dir);
            if (which == 2) { b.twist = BendClamp(b.twist + step); return b; }
            float f = b.flat + step * toward.y, s = b.side + step * toward.x, m = (float)Math.Sqrt(f * f + s * s);
            if (pole && m > BendMostAngle) { f *= BendMostAngle / m; s *= BendMostAngle / m; }
            b.flat = BendClamp(f); b.side = BendClamp(s);
            return b;
        }
        private static float BendClamp(float a) { a = (float)Math.Round(a, 4); return a > BendMostAngle ? BendMostAngle : a < -BendMostAngle ? -BendMostAngle : Math.Abs(a) < 1e-3f ? 0 : a; }
        public const float BendViewLeast = .1f;
        public static float BendViewSign(float first, float second, float third)
        {
            float v = Math.Abs(first) >= BendViewLeast ? first : Math.Abs(second) >= Math.Abs(third) ? second : third;
            return v >= 0 ? 1 : -1;
        }
        public static Vector2 BendSide(float x, float y)
        {
            if (x * x + y * y < 1e-10f) return new Vector2(0, 1);
            double a = Math.Round(Math.Atan2(y, x) / (Math.PI / 4)) * (Math.PI / 4);
            float cx = (float)Math.Round(Math.Cos(a), 6), cy = (float)Math.Round(Math.Sin(a), 6);
            return new Vector2(cx, cy);
        }
        public static string BendText(ShapeBend b, bool pole, bool degreeSign)
        {
            string unit = degreeSign ? "°" : " deg";
            var parts = new List<string>();
            if (pole) { float m = (float)Math.Sqrt(b.flat * b.flat + b.side * b.side); if (Math.Round(m) != 0) parts.Add(Math.Round(m).ToString(CultureInfo.InvariantCulture) + unit + " bend"); }
            else
            {
                if (Math.Round(b.flat) != 0) parts.Add(Math.Round(b.flat).ToString(CultureInfo.InvariantCulture) + unit + " flat");
                if (Math.Round(b.side) != 0) parts.Add(Math.Round(b.side).ToString(CultureInfo.InvariantCulture) + unit + " sideways");
            }
            if (Math.Round(b.twist) != 0) parts.Add(Math.Round(b.twist).ToString(CultureInfo.InvariantCulture) + unit + " twist");
            return parts.Count == 0 ? "straight" : string.Join(", ", parts);
        }
        public static bool BendTrim(ShapeRecord r, float uEnd)
        {
            bool changed = false;
            for (int k = r.bends.Count - 1; k >= 0; k--)
            {
                var b = r.bends[k];
                if (b.from >= uEnd - BendSharpLeast) { r.bends.RemoveAt(k); changed = true; continue; }
                bool cut = b.End > uEnd + 1e-5f; if (cut) b.length = uEnd - b.from;
                float need = BendLeast(r.pole, r.width, r.thick, b.flat, b.side, b.twist);
                if (need > b.length + 1e-5f) { float k2 = b.length / need; b.flat *= k2; b.side *= k2; b.twist *= k2; cut = true; }
                if (!cut) continue;
                if (BendStraight(b)) { r.bends.RemoveAt(k); changed = true; continue; }
                b.slices = BendSlices(b.length, b.flat, b.side, b.twist, r.width, BendChord, BendWring); r.bends[k] = b; changed = true;
            }
            return changed;
        }
        public static bool BendUnplace(ShapeRecord r)
        {
            if (r == null || r.Shaped || !r.Placed) return false;
            r.along = 0; r.across = default; r.exact = 0; return true;
        }
        public const float BendFitTurn = 10, BendFitGap = .05f, BendFitInto = .01f;
        public const int BendFitSteps = 10;
        public const string BendFitNonePlank = "Put it against a bent plank first", BendFitNonePole = "Put it against a bent pole first", BendFitUndone = "Fit undone";
        public sealed class BendFit
        {
            public readonly List<ShapeBend> bends = new List<ShapeBend>(); public float along, uFar, length; public Vector2 across; public bool reverse, hasFlat, hasSide, hasTwist;
        }
        public static bool BendFitFind(ShapeCurve c, float length, bool pole, float width, float thick, Vector3 at, Quaternion turn, float fWidth, float fThick, out float a, out Vector2 d, out bool reverse, out float roll)
            => BendFitFind(c, length, pole, width, thick, false, at, turn, fWidth, fThick, out a, out d, out reverse, out roll);
        public static bool BendFitFind(ShapeCurve c, float length, bool pole, float width, float thick, bool loose, Vector3 at, Quaternion turn, float fWidth, float fThick, out float a, out Vector2 d, out bool reverse, out float roll)
        {
            d = default; reverse = false; roll = 0;
            a = BendNearest(c, length, at, Vector3.zero);
            var q = c != null ? c.TurnAt(-a) : Quaternion.identity; var back = new Quaternion(-q.x, -q.y, -q.z, q.w);
            var local = back * (at - BendPoint(c, a));
            if (Math.Abs(local.z) > BendFitGap) return false;
            Vector3 dir = back * (turn * Vector3.back), right = back * (turn * Vector3.right);
            float cos = (float)Math.Cos(BendFitTurn * Math.PI / 180);
            if (dir.z <= -cos) roll = (float)Math.Atan2(right.y, right.x);
            else if (dir.z >= cos) { reverse = true; roll = (float)Math.Atan2(right.y, -right.x); }
            else return false;
            d = new Vector2(local.x, local.y);
            if (pole) { float g = d.magnitude - (width + fWidth) / 2; return g <= BendFitGap && (loose || g >= -BendFitInto); }
            float square = (float)(Math.Round(roll / (Math.PI / 2)) * (Math.PI / 2));
            if (Math.Abs(roll - square) > BendFitTurn * Math.PI / 180) return false;
            roll = square;
            float cr = Math.Abs((float)Math.Round(Math.Cos(roll))), sr = Math.Abs((float)Math.Round(Math.Sin(roll)));
            float gx = Math.Abs(d.x) - (width + cr * fWidth + sr * fThick) / 2, gy = Math.Abs(d.y) - (thick + sr * fWidth + cr * fThick) / 2, gap = Math.Max(gx, gy);
            return gap <= BendFitGap && (loose || gap >= -BendFitInto);
        }
        public static BendFit BendFitPath(ShapeRecord m, ShapeCurve c, float mLength, float a, Vector2 d, bool reverse, float roll)
        {
            var fit = new BendFit { reverse = reverse };
            float uStart = BendU(c, m.along, a), uEnd = BendU(c, m.along, mLength), uBegin = BendU(c, m.along, 0);
            var across = m.across + d;
            if (!reverse) { fit.bends.AddRange(m.bends); fit.along = uStart; fit.uFar = uEnd; }
            else
            {
                float top = uStart; foreach (var b in m.bends) top = Math.Max(top, b.End);
                for (int k = m.bends.Count - 1; k >= 0; k--) { var b = m.bends[k]; fit.bends.Add(new ShapeBend { from = top - b.End, length = b.length, flat = b.flat, side = -b.side, twist = b.twist, slices = b.slices }); }
                fit.along = top - uStart; fit.uFar = top - uBegin; across = new Vector2(-across.x, across.y);
            }
            float co = (float)Math.Round(Math.Cos(roll), 6), si = (float)Math.Round(Math.Sin(roll), 6);
            for (int k = 0; k < fit.bends.Count; k++)
            {
                var b = fit.bends[k]; float f = b.flat, s = b.side;
                b.flat = BendClamp(f * co - s * si); b.side = BendClamp(f * si + s * co); fit.bends[k] = b;
                fit.hasFlat |= b.flat != 0; fit.hasSide |= b.side != 0; fit.hasTwist |= b.twist != 0;
            }
            fit.across = new Vector2(across.x * co + across.y * si, -across.x * si + across.y * co);
            return fit;
        }
        public static float BendFitLength(BendFit fit, bool pole, float width, float thick)
        {
            var r = new ShapeRecord { pole = pole, width = width, thick = thick, along = fit.along, across = fit.across };
            r.bends.AddRange(fit.bends);
            return BendOwn(ShapeCurveOf(r, false, BendChord), fit.along, fit.uFar);
        }
        public static int BendFitMost(BendFit fit, int flat, int side, int twist) => Math.Max(fit.hasFlat ? flat : 0, Math.Max(fit.hasSide ? side : 0, fit.hasTwist ? twist : 0));
        public static bool BendFitDone(BendFit fit, int flat, int side, int twist) =>
            (fit.hasFlat || fit.hasSide || fit.hasTwist) && (!fit.hasFlat || flat == BendFitSteps) && (!fit.hasSide || side == BendFitSteps) && (!fit.hasTwist || twist == BendFitSteps);
        public static void BendFitShape(BendFit fit, int flat, int side, int twist, float own, ShapeRecord into)
        {
            into.bends.Clear();
            float kf = flat / (float)BendFitSteps, ks = side / (float)BendFitSteps, kt = twist / (float)BendFitSteps;
            foreach (var b in fit.bends)
            {
                var s = b; s.flat = BendClamp(b.flat * kf); s.side = BendClamp(b.side * ks); s.twist = BendClamp(b.twist * kt);
                if (!BendStraight(s)) into.bends.Add(s);
            }
            into.along = fit.along; into.across = fit.across;
            into.exact = (float)Math.Round(own + (fit.length - own) * BendFitMost(fit, flat, side, twist) / (float)BendFitSteps, 4);
        }
        public static float BendLevel(int end, float tHalf, float gHalf) => end * (tHalf - gHalf);
        public struct BendEndPiece { public CutStraight s; public bool tail; public int end; }
        public static BendEndPiece[] BendEndStraights(CutStraight[] found, float head, float tail, float length)
        {
            var into = new List<BendEndPiece>();
            foreach (var s in found)
                for (int k = 0; k < 2; k++)
                {
                    bool atTail = k == 1; float edge = atTail ? tail : head; var e = s.b - s.a;
                    if (Math.Abs(e.x) >= Math.Abs(e.y))
                    {
                        float t0 = 0, t1 = 1, tb = (edge - s.a.x) / e.x;
                        if (atTail == e.x > 0) t0 = Math.Max(t0, tb); else t1 = Math.Min(t1, tb);
                        if ((t1 - t0) * s.length < BendGrid) continue;
                        var c = s; c.a = s.a + e * t0; c.b = s.a + e * t1; c.length = (t1 - t0) * s.length;
                        var outer = atTail == e.x > 0 ? c.b : c.a; int end = 0;
                        if (atTail ? outer.x >= length - BendGrid : outer.x <= BendGrid) end = Vector2.Dot(outer - (c.a + c.b) * .5f, new Vector2(-s.o.y, s.o.x)) > 0 ? 1 : -1;
                        into.Add(new BendEndPiece { s = c, tail = atTail, end = end });
                    }
                    else
                    {
                        if (atTail ? Math.Min(s.a.x, s.b.x) < edge : Math.Max(s.a.x, s.b.x) > edge) continue;
                        var c = s; float inward = -s.o.x;
                        if (atTail ? inward < 0 : inward > 0) c.depth = Math.Min(s.depth, (atTail ? Math.Min(s.a.x, s.b.x) - edge : edge - Math.Max(s.a.x, s.b.x)) / Math.Abs(inward));
                        if (c.depth < CutStraightLeastDepth) continue;
                        into.Add(new BendEndPiece { s = c, tail = atTail });
                    }
                }
            return into.ToArray();
        }
        private static void BendSplit(List<Vector3> poly, float z, List<Vector3> above, List<Vector3> below)
        {
            above.Clear(); below.Clear(); int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = poly[i], c = poly[(i + 1) % n]; float da = a.z - z, dc = c.z - z;
                if (da >= 0) above.Add(a);
                if (da <= 0) below.Add(a);
                if (da > 0 && dc < 0 || da < 0 && dc > 0) { var x = a + (c - a) * (da / (da - dc)); above.Add(x); below.Add(x); }
            }
        }
        public static void BendCut(ShapeCurve c, List<Vector3> poly, List<Vector3[]> into)
        {
            float top = float.MinValue, low = float.MaxValue; foreach (var p in poly) { if (p.z > top) top = p.z; if (p.z < low) low = p.z; }
            var rest = new List<Vector3>(poly); var above = new List<Vector3>(); var below = new List<Vector3>();
            foreach (float z in c.z)
            {
                if (z >= top - 1e-7f) continue;
                if (z <= low + 1e-7f) break;
                BendSplit(rest, z, above, below);
                if (above.Count >= 3) into.Add(above.ToArray());
                rest.Clear(); rest.AddRange(below);
            }
            if (rest.Count >= 3) into.Add(rest.ToArray());
        }
        public static List<ShapeFace> ShapeBentFaces(ShapeItem s)
        {
            var list = new List<ShapeFace>(); var poly = new List<Vector3>(); var pieces = new List<Vector3[]>();
            foreach (var f in s.outer)
            {
                poly.Clear(); foreach (var q in f.poly) poly.Add(s.ToItem(q));
                var n = ShapeTurnToItem(f.normal, s.flip); pieces.Clear(); BendCut(s.curve, poly, pieces);
                foreach (var piece in pieces)
                {
                    float mid = 0; foreach (var q in piece) mid += q.z; mid /= piece.Length;
                    var placed = new Vector3[piece.Length]; for (int i = 0; i < piece.Length; i++) placed[i] = s.curve.Place(piece[i]);
                    list.Add(new ShapeFace { poly = placed, normal = s.curve.TurnAt(mid) * n, cut = f.cut, cell = f.cell });
                }
            }
            return list;
        }
        public static ShapeMass ShapeSurfaceMass(List<ShapeFace> faces)
        {
            var m = new ShapeMass();
            foreach (var f in faces)
            {
                var p = f.poly; if (p == null || p.Length < 3) continue; var n = TreeVec.Of(f.normal); var a = new TreeVec(0, 0, 0);
                foreach (var q in p) a = a + TreeVec.Of(q);
                a = a * (1.0 / p.Length);
                for (int i = 0; i < p.Length; i++)
                {
                    TreeVec b = TreeVec.Of(p[i]), c = TreeVec.Of(p[(i + 1) % p.Length]);
                    if (TreeVec.Dot(TreeVec.Cross(b - a, c - a), n) < 0) { var x = b; b = c; c = x; }
                    double v = TreeVec.Dot(a, TreeVec.Cross(b, c)) / 6, w = v / 20; var s = a + b + c;
                    m.v += v; m.x += v * s.x / 4; m.y += v * s.y / 4; m.z += v * s.z / 4;
                    m.xx += w * (a.x * a.x + b.x * b.x + c.x * c.x + s.x * s.x); m.yy += w * (a.y * a.y + b.y * b.y + c.y * c.y + s.y * s.y); m.zz += w * (a.z * a.z + b.z * b.z + c.z * c.z + s.z * s.z);
                    m.xy += w * (a.x * a.y + b.x * b.y + c.x * c.y + s.x * s.y); m.xz += w * (a.x * a.z + b.x * b.z + c.x * c.z + s.x * s.z); m.yz += w * (a.y * a.z + b.y * b.z + c.y * c.z + s.y * s.z);
                }
            }
            return m;
        }
        private static List<Vector3[]> BendSlab(List<Vector3[]> faces, float top, float low)
        {
            var result = new List<Vector3[]>(); var capTop = new List<Vector2>(); var capLow = new List<Vector2>(); var a = new List<Vector3>(); var b = new List<Vector3>();
            foreach (var face in faces)
            {
                a.Clear(); a.AddRange(face);
                BendClip(a, b, top, true, capTop); BendClip(b, a, low, false, capLow);
                if (a.Count >= 3) result.Add(a.ToArray());
            }
            foreach (var (cap, z) in new[] { (capTop, top), (capLow, low) })
            {
                if (cap.Count < 3 || float.IsInfinity(z)) continue;
                var h = ShapeHull2(cap); if (h.Length < 3) continue;
                var ring = new Vector3[h.Length]; for (int i = 0; i < h.Length; i++) ring[i] = new Vector3(h[i].x, h[i].y, z);
                result.Add(ring);
            }
            return result;
        }
        private static void BendClip(List<Vector3> from, List<Vector3> into, float z, bool keepBelow, List<Vector2> cap)
        {
            into.Clear(); int n = from.Count; if (n == 0) return;
            if (float.IsInfinity(z)) { into.AddRange(from); return; }
            for (int i = 0; i < n; i++)
            {
                Vector3 p = from[i], q = from[(i + 1) % n]; float dp = keepBelow ? z - p.z : p.z - z, dq = keepBelow ? z - q.z : q.z - z;
                if (dp >= 0) { into.Add(p); if (dp <= 1e-7f) cap.Add(new Vector2(p.x, p.y)); }
                if (dp > 0 && dq < 0 || dp < 0 && dq > 0) { var x = p + (q - p) * (dp / (dp - dq)); x.z = z; into.Add(x); cap.Add(new Vector2(x.x, x.y)); }
            }
        }
        private static List<ShapePoly> ShapeBentParts(ShapeItem s, List<ShapePoly> solidParts, ShapeRecord r, ref float slack)
        {
            var parts = new List<List<Vector3[]>>(); var tops = new List<float>(); var lows = new List<float>();
            foreach (var p in solidParts)
            {
                var faces = new List<Vector3[]>(); float top = float.MinValue, low = float.MaxValue;
                foreach (var face in p.faces) { var g = new Vector3[face.Length]; for (int i = 0; i < face.Length; i++) { g[i] = s.ToItem(face[i]); top = Math.Max(top, g[i].z); low = Math.Min(low, g[i].z); } faces.Add(g); }
                parts.Add(faces); tops.Add(top); lows.Add(low);
            }
            int cap = r.Cut ? BendCutPartCap : BendPartCap; float chord = BendPartChord; ShapeCurve coarse;
            for (;;)
            {
                coarse = ShapeCurveOf(r, true, chord); int count = 0;
                for (int k = 0; k < parts.Count; k++) { count++; foreach (float z in coarse.z) if (z < tops[k] - 1e-5f && z > lows[k] + 1e-5f) count++; }
                if (count <= cap || chord >= BendPartMost) break;
                chord *= 2;
            }
            slack = Math.Max(slack, chord);
            var result = new List<ShapePoly>(); var planes = new List<float>();
            for (int k = 0; k < parts.Count; k++)
            {
                planes.Clear(); planes.Add(float.PositiveInfinity);
                foreach (float z in coarse.z) if (z < tops[k] - 1e-5f && z > lows[k] + 1e-5f) planes.Add(z);
                planes.Add(float.NegativeInfinity);
                for (int i = 0; i + 1 < planes.Count; i++)
                {
                    var slab = BendSlab(parts[k], planes[i], planes[i + 1]); if (slab.Count < 4) continue;
                    var poly = new ShapePoly(); var centre = Vector3.zero; int n = 0;
                    var placed = new List<Vector3[]>();
                    foreach (var face in slab) { var g = new Vector3[face.Length]; for (int j = 0; j < face.Length; j++) { g[j] = coarse.Place(face[j]); centre += g[j]; n++; } placed.Add(g); }
                    centre /= Math.Max(1, n);
                    foreach (var g in placed)
                    {
                        int o = 0;
                        if (g.Length == 4)
                        {
                            var nrm = Vector3.Cross(g[1] - g[0], g[2] - g[0]); if (Vector3.Dot(nrm, (g[0] + g[1] + g[2]) / 3 - centre) < 0) nrm = -nrm;
                            if (Vector3.Dot(nrm, g[3] - g[0]) > 0) o = 1;
                        }
                        for (int j = 1; j + 1 < g.Length; j++) BendTriangle(poly, g[o], g[(o + j) % g.Length], g[(o + j + 1) % g.Length], centre);
                    }
                    if (poly.faces.Count >= 4) result.Add(poly);
                }
            }
            return result;
        }
        private static void BendTriangle(ShapePoly poly, Vector3 a, Vector3 b, Vector3 c, Vector3 centre)
        {
            var nrm = Vector3.Cross(b - a, c - a); float len = nrm.magnitude; if (len < 1e-10f) return;
            nrm /= len;
            if (Vector3.Dot(nrm, (a + b + c) / 3 - centre) < 0) poly.Add(new[] { a, c, b }, -nrm); else poly.Add(new[] { a, b, c }, nrm);
        }
        public static ShapeItem ShapeItemOf(ShapeModel m)
        {
            var s = new ShapeItem { outer = ShapeOuterFaces(m) };
            var r = m.record; bool cut = r.Cut, bent = r.Bent;
            if (cut) ShapeFrame(m, s.outer, out s.flip, out s.origin);
            var mass = ShapeKeptMass(m); s.volume = mass.v;
            s.lo = Vector3.one * float.MaxValue; s.hi = Vector3.one * float.MinValue;
            foreach (var f in s.outer) foreach (var q in f.poly) { var l = s.ToItem(q); s.lo = Vector3.Min(s.lo, l); s.hi = Vector3.Max(s.hi, l); }
            if (s.outer.Count == 0) s.lo = s.hi = Vector3.zero;
            s.straightLo = s.lo; s.straightHi = s.hi;
            if (!cut && !bent) return s;
            if (cut) s.parts = ShapeTreeColliders(m, out s.slack); else s.parts = new List<ShapePoly> { ShapeSolidOf(r) };
            ShapeCell big = null; foreach (var c in m.cells) if (c.kept && (big == null || c.mass.v > big.mass.v)) big = c;
            s.stub = big != null ? s.ToItem(big.centre) : (s.lo + s.hi) / 2;
            if (!bent)
            {
                s.hulls = new ShapeHull[s.parts.Count];
                for (int i = 0; i < s.parts.Count; i++) s.hulls[i] = ShapeHullOf(s.parts[i], s.flip, s.origin);
                s.skin = ShapeSkinOf(s.outer, s.flip, s.origin); s.section = ShapeSection(s.outer, s.flip, s.origin);
                ShapeEquivalent(m, s.outer, s.flip, s.origin, mass, out s.massCentre, out s.massSize, out s.floatSize, out s.massTurn);
                return s;
            }
            s.curve = ShapeCurveOf(r, false, BendChord);
            var faces = ShapeBentFaces(s);
            s.lo = Vector3.one * float.MaxValue; s.hi = Vector3.one * float.MinValue;
            foreach (var f in faces) foreach (var q in f.poly) { s.lo = Vector3.Min(s.lo, q); s.hi = Vector3.Max(s.hi, q); }
            if (faces.Count == 0) s.lo = s.hi = Vector3.zero;
            ShapeBentFloats(s, s.parts);
            s.parts = ShapeBentParts(s, s.parts, r, ref s.slack); s.partsInItem = true;
            s.hulls = new ShapeHull[s.parts.Count];
            for (int i = 0; i < s.parts.Count; i++) s.hulls[i] = ShapeHullOf(s.parts[i], false, Vector3.zero);
            s.skin = ShapeSkinOf(faces, false, Vector3.zero); s.section = ShapeSection(faces, false, Vector3.zero);
            s.stub = s.curve.Place(s.stub);
            var bentMass = ShapeSurfaceMass(faces);
            ShapeEquivalent(m, faces, false, Vector3.zero, bentMass, out s.massCentre, out s.massSize, out s.floatSize, out s.massTurn);
            s.floatUp = ShapeFlatUp(bentMass);
            return s;
        }
        public static bool BendPolePoints(ShapeRecord r, float length, List<Vector3> into)
        {
            into.Clear(); var c = ShapeCurveOf(r, true, BendPartChord);
            for (int i = 0; i < c.z.Length; i++) if (-c.z[i] < length - BendTarpStep) into.Add(c.at[i]);
            into.Add(c.Place(new Vector3(0, 0, -length)));
            return into.Count >= 2;
        }
        public static int BendFloatCount(float length) => Math.Max(BendFloatLeast, Math.Min(BendFloatMost, (int)Math.Ceiling(length / BendFloatStep - 1e-4f)));
        private static void ShapeBentFloats(ShapeItem s, List<ShapePoly> solid)
        {
            float top = s.straightHi.z, low = s.straightLo.z, length = top - low; int n = BendFloatCount(length);
            var v = new double[n]; var c = new Vector3[n]; var faces = new List<Vector3[]>();
            foreach (var p in solid)
            {
                faces.Clear(); float hi = float.MinValue, lo = float.MaxValue;
                foreach (var face in p.faces) { var g = new Vector3[face.Length]; for (int i = 0; i < face.Length; i++) { g[i] = s.ToItem(face[i]); hi = Math.Max(hi, g[i].z); lo = Math.Min(lo, g[i].z); } faces.Add(g); }
                for (int i = 0; i < n; i++)
                {
                    float a = top - length * i / n, b = top - length * (i + 1) / n;
                    if (b >= hi - 1e-5f || a <= lo + 1e-5f) continue;
                    var slab = BendSlab(faces, a < hi - 1e-5f ? a : float.PositiveInfinity, b > lo + 1e-5f ? b : float.NegativeInfinity);
                    BendSlabMass(slab, ref v[i], ref c[i]);
                }
            }
            double all = 0; int kept = 0;
            for (int i = 0; i < n; i++) if (v[i] > ShapeVolumeLeast) { all += v[i]; kept++; }
            s.floats = new Vector3[kept]; s.floatShares = new float[kept];
            for (int i = 0, k = 0; i < n; i++)
            {
                if (v[i] <= ShapeVolumeLeast) continue;
                s.floats[k] = s.curve.Place(c[i] / (float)v[i]); s.floatShares[k] = (float)(v[i] / all); k++;
            }
        }
        private static void BendSlabMass(List<Vector3[]> slab, ref double volume, ref Vector3 moment)
        {
            var o = Vector3.zero; int count = 0;
            foreach (var f in slab) foreach (var q in f) { o += q; count++; }
            if (count == 0) return;
            o /= count;
            foreach (var f in slab)
                for (int j = 1; j + 1 < f.Length; j++)
                {
                    Vector3 a = f[0] - o, b = f[j] - o, d = f[j + 1] - o;
                    double t = Math.Abs((double)Vector3.Dot(a, Vector3.Cross(b, d))) / 6;
                    volume += t; moment += (f[0] + f[j] + f[j + 1] + o) * (.25f * (float)t);
                }
        }
        public static Vector3 ShapeFlatUp(ShapeMass m)
        {
            ShapeAxes(m, out var axes, out var sp);
            float most = Math.Max(sp.x, Math.Max(sp.y, sp.z)); int k = 0;
            for (int i = 1; i < 3; i++)
            {
                float d = sp[i] - sp[k];
                if (d < -BendFlatTie * most || Math.Abs(d) <= BendFlatTie * most && Math.Abs(axes[i].y) > Math.Abs(axes[k].y)) k = i;
            }
            return axes[k].y < 0 ? -axes[k] : axes[k];
        }
        private static void ShapeAxis(List<Vector3> into, Vector3 d)
        {
            float m = d.magnitude; if (m < 1e-7f) return;
            d /= m; foreach (var x in into) if (Math.Abs(Vector3.Dot(x, d)) > 1 - 1e-6f) return;
            into.Add(d);
        }
        public static ShapeHull ShapeHullOf(ShapePoly p, bool flip, Vector3 origin)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var e = new List<Vector3>(); float g2 = ShapePlaneGap * ShapePlaneGap;
            for (int f = 0; f < p.faces.Count; f++)
            {
                var face = p.faces[f]; ShapeAxis(n, ShapeTurnToItem(p.normals[f], flip));
                for (int k = 0; k < face.Length; k++)
                {
                    var q = ShapeToItem(face[k], flip, origin); bool seen = false;
                    foreach (var w in v) if ((w - q).sqrMagnitude <= g2) { seen = true; break; }
                    if (!seen) v.Add(q);
                    ShapeAxis(e, ShapeTurnToItem(face[(k + 1) % face.Length] - face[k], flip));
                }
            }
            return new ShapeHull { v = v.ToArray(), n = n.ToArray(), e = e.ToArray() };
        }
        public static ShapeSkin ShapeSkinOf(List<ShapeFace> outer, bool flip, Vector3 origin)
        {
            int count = outer.Count; var s = new ShapeSkin { normal = new Vector3[count], offset = new float[count], half = new float[count], edge = new Vector3[count][], edgeOff = new float[count][] };
            var en = new List<Vector3>(); var eo = new List<float>(); Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            for (int f = 0; f < count; f++)
            {
                var poly = outer[f].poly; var n = ShapeTurnToItem(outer[f].normal, flip); var pts = new Vector3[poly.Length]; var mid = Vector3.zero;
                for (int k = 0; k < poly.Length; k++) { pts[k] = ShapeToItem(poly[k], flip, origin); mid += pts[k]; lo = Vector3.Min(lo, pts[k]); hi = Vector3.Max(hi, pts[k]); }
                if (pts.Length > 0) mid /= pts.Length;
                s.normal[f] = n; s.offset[f] = pts.Length > 0 ? Vector3.Dot(n, pts[0]) : 0; en.Clear(); eo.Clear();
                for (int k = 0; k < pts.Length; k++)
                {
                    var d = Vector3.Cross(pts[(k + 1) % pts.Length] - pts[k], n); float m = d.magnitude; if (m < 1e-9f) continue;
                    d /= m; if (Vector3.Dot(d, mid - pts[k]) > 0) d = -d;
                    en.Add(d); eo.Add(Vector3.Dot(d, pts[k]));
                }
                s.edge[f] = en.ToArray(); s.edgeOff[f] = eo.ToArray();
            }
            for (int f = 0; f < count; f++)
            {
                var n = s.normal[f]; float least = float.MaxValue;
                for (int k = 0; k < 8; k++) least = Math.Min(least, Vector3.Dot(n, new Vector3((k & 1) == 0 ? lo.x : hi.x, (k & 2) == 0 ? lo.y : hi.y, (k & 4) == 0 ? lo.z : hi.z)));
                s.half[f] = (s.offset[f] - least) / 2;
            }
            return s;
        }
        public static Vector2[] ShapeSection(List<ShapeFace> outer, bool flip, Vector3 origin)
        {
            var pts = new List<Vector2>();
            foreach (var f in outer) foreach (var q in f.poly) { var l = ShapeToItem(q, flip, origin); pts.Add(new Vector2(l.x, l.y)); }
            return ShapeHull2(pts);
        }
        public static Vector2[] ShapeHull2(List<Vector2> pts)
        {
            if (pts.Count < 3) return pts.ToArray();
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>(2 * pts.Count);
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int i = 0; i < pts.Count; i++)
                {
                    var p = pass == 0 ? pts[i] : pts[pts.Count - 1 - i];
                    while (h.Count >= start + 2 && (h[h.Count - 1].x - h[h.Count - 2].x) * (p.y - h[h.Count - 2].y) - (h[h.Count - 1].y - h[h.Count - 2].y) * (p.x - h[h.Count - 2].x) <= 1e-12f) h.RemoveAt(h.Count - 1);
                    h.Add(p);
                }
                h.RemoveAt(h.Count - 1);
            }
            return h.Count >= 3 ? h.ToArray() : pts.ToArray();
        }
        public static float ShapeLift(Vector2[] section, float side, float up)
        {
            float best = float.MinValue;
            for (int i = 0; i < section.Length; i++) { float h = -(section[i].x * side + section[i].y * up); if (h > best) best = h; }
            return section.Length > 0 ? best : 0;
        }
        public static void ShapeEquivalent(ShapeModel m, List<ShapeFace> outer, bool flip, Vector3 origin, ShapeMass mass, out Vector3 centre, out Vector3 size, out Vector3 span, out Quaternion turn)
        {
            ShapeFrameAxes(mass, m.record.pole, out _, out var y, out var z, out var spread);
            var c = mass.Centre;
            size = new Vector3((float)Math.Sqrt(Math.Max(0, 12 * spread.x)), (float)Math.Sqrt(Math.Max(0, 12 * spread.y)), (float)Math.Sqrt(Math.Max(0, 12 * spread.z)));
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var f in outer) foreach (var q in f.poly) { float d = Vector3.Dot(q - c, z); if (d < lo) lo = d; if (d > hi) hi = d; }
            span = new Vector3(size.x, size.y, hi > lo ? hi - lo : size.z);
            centre = ShapeToItem(c, flip, origin);
            var tz = ShapeTurnToItem(z, flip); var ty = ShapeTurnToItem(y, flip); turn = CutTurn(Vector3.Cross(ty, tz), ty, tz);
        }
        public static CutStraight[] ShapeStraights(ShapeModel m, ShapeItem s, out CutRun[] runs)
        {
            var rings = new List<Vector2[]>();
            foreach (var ring in ShapePlanRings(m, s.outer))
            {
                var r2 = new Vector2[ring.Length];
                for (int i = 0; i < ring.Length; i++) { var l = s.ToItem(new Vector3(ring[i].y, 0, -ring[i].x)); r2[i] = new Vector2(-l.z, l.x); }
                rings.Add(r2);
            }
            var per = new List<CutStraight[]>(); var order = new List<KeyValuePair<float, long>>();
            for (int k = 0; k < rings.Count; k++)
            {
                var st = CutStraights(rings[k], rings, true, int.MaxValue); per.Add(st);
                for (int i = 0; i < st.Length; i++) order.Add(new KeyValuePair<float, long>(st[i].length, (long)k << 32 | (uint)i));
            }
            order.Sort((a, b) => b.Key.CompareTo(a.Key));
            var chosen = new HashSet<long>(); for (int i = 0; i < order.Count && i < CutStraightMost; i++) chosen.Add(order[i].Value);
            var kept = new List<CutStraight>(); var runList = new List<CutRun>();
            for (int k = 0; k < rings.Count; k++)
            {
                var mine = new List<CutStraight>();
                for (int i = 0; i < per[k].Length; i++) if (chosen.Contains((long)k << 32 | (uint)i)) mine.Add(per[k][i]);
                kept.AddRange(mine); runList.AddRange(CutRuns(rings[k], mine.ToArray(), true));
            }
            kept.Sort((a, b) => b.length.CompareTo(a.length));
            runs = runList.ToArray();
            return kept.ToArray();
        }
        public static float ShapePlankMass(double volume, float plankLb) => WoodWeight((float)(plankLb * volume / ((double)PlankLength0 * PlankWidth0 * PlankThickness)));
        public static float ShapePoleMass(double volume, float diameter, float lbPerMetre, float scale)
        {
            double r = diameter / 2.0, section = 2 * Math.Sqrt(2) * r * r;
            return WoodWeight(section > 0 ? (float)(volume / section * lbPerMetre * scale * scale) : 0);
        }
        public const double TreeGap = 1e-9, TreeSnap = 1e-5, TreeParallel = 1e-6, TreeReach = 1e-7, TreeAreaLeast = 1e-14, TreeFacetLeast = 1e-12, TreeOver = .01;
        public struct TreeVec
        {
            public double x, y, z;
            public TreeVec(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
            public static TreeVec operator +(TreeVec a, TreeVec b) => new TreeVec(a.x + b.x, a.y + b.y, a.z + b.z);
            public static TreeVec operator -(TreeVec a, TreeVec b) => new TreeVec(a.x - b.x, a.y - b.y, a.z - b.z);
            public static TreeVec operator -(TreeVec a) => new TreeVec(-a.x, -a.y, -a.z);
            public static TreeVec operator *(TreeVec a, double s) => new TreeVec(a.x * s, a.y * s, a.z * s);
            public static double Dot(TreeVec a, TreeVec b) => a.x * b.x + a.y * b.y + a.z * b.z;
            public static TreeVec Cross(TreeVec a, TreeVec b) => new TreeVec(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
            public double Length => Math.Sqrt(x * x + y * y + z * z);
            public TreeVec Unit => this * (1 / Length);
            public static TreeVec Of(Vector3 v) => new TreeVec(v.x, v.y, v.z);
            public Vector3 V => new Vector3((float)x, (float)y, (float)z);
            public static TreeVec Min(TreeVec a, TreeVec b) => new TreeVec(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
            public static TreeVec Max(TreeVec a, TreeVec b) => new TreeVec(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
            public static bool Before(TreeVec a, TreeVec b) => a.x < b.x || a.x == b.x && (a.y < b.y || a.y == b.y && a.z < b.z);
        }
        public sealed class TreeFace { public TreeVec[] poly; public TreeVec n; public double o, area; public int a, b, plane; }
        public sealed class TreeNode { public TreeVec n; public double o; public TreeNode a, b; public int leaf = -1, id; }
        internal struct TreeStep { public int node; public double t0, t1; }
        public sealed class TreeLeaf
        {
            public readonly List<TreeFace> faces = new List<TreeFace>();
            public int[] labels, groups; public bool gone; public double volume; public TreeVec centre, lo, hi; public TreeNode node;
        }
        public sealed class ShapeTree
        {
            public ShapeRecord record; public ShapeView[] views; public ShapePlan[] plans; public List<ShapeDeep> deeps; public int added, stages, pieces, splits, balls, edits = -1;
            public bool solidPole; public float solidL, solidW, solidT;
            public readonly List<TreeLeaf> leaves = new List<TreeLeaf>(); public TreeNode root; public int[] piece; public bool[] lost; public bool stale = true;
            public readonly List<int> chopLeaf = new List<int>(); public readonly List<ShapeMark> grown = new List<ShapeMark>(); public readonly List<ShapeChop> chops = new List<ShapeChop>();
            internal List<Vector2[]>[] paths; internal readonly List<List<Vector2[]>> deepPaths = new List<List<Vector2[]>>();
            internal readonly List<List<TreeVec>> ballN = new List<List<TreeVec>>(); internal readonly List<List<double>> ballO = new List<List<double>>();
            internal readonly List<TreeVec> planeN = new List<TreeVec>(), cap = new List<TreeVec>(), pin = new List<TreeVec>(), pout = new List<TreeVec>(), flat = new List<TreeVec>(), clip = new List<TreeVec>();
            internal readonly List<double> planeO = new List<double>(); internal readonly List<TreeFace> keep = new List<TreeFace>(), was = new List<TreeFace>();
            internal readonly TreeVec[] quad = new TreeVec[4];
            internal readonly List<TreeNode> nodes = new List<TreeNode>(); internal readonly List<int> walk = new List<int>(); internal readonly List<TreeStep> steps = new List<TreeStep>();
            internal int kind, side, region, nextPlane = -100; internal TreeVec at, along, down, origin; internal double length, floor; internal TreeVec[] corners, facet; internal ShapePlan deepPlan; internal ShapeView deepView;
            public int LeafAt(Vector3 p) => LeafAt(TreeVec.Of(p));
            public int LeafAt(TreeVec q)
            {
                var t = root;
                while (t.leaf < 0) t = TreeVec.Dot(t.n, q) - t.o <= 0 ? t.a : t.b;
                return t.leaf;
            }
        }
        private static double TreeArea(TreeVec[] p, TreeVec n)
        {
            var s = new TreeVec(); for (int i = 1; i + 1 < p.Length; i++) s = s + TreeVec.Cross(p[i] - p[0], p[i + 1] - p[0]);
            return TreeVec.Dot(s, n) / 2;
        }
        private static TreeVec TreeNewell(TreeVec[] p)
        {
            var s = new TreeVec(); for (int i = 0; i < p.Length; i++) s = s + TreeVec.Cross(p[i], p[(i + 1) % p.Length]);
            return s.Unit;
        }
        private static void TreeBasis(TreeVec n, out TreeVec a, out TreeVec b)
        {
            a = (Math.Abs(n.x) < .9 ? TreeVec.Cross(n, new TreeVec(1, 0, 0)) : TreeVec.Cross(n, new TreeVec(0, 1, 0))).Unit; b = TreeVec.Cross(n, a);
        }
        private static TreeVec TreeCross(TreeVec a, TreeVec b, double da, double db)
        {
            if (TreeVec.Before(b, a)) { var s = a; a = b; b = s; double e = da; da = db; db = e; }
            return a + (b - a) * (da / (da - db));
        }
        private static void TreeAddPoint(List<TreeVec> into, TreeVec p)
        {
            for (int i = 0; i < into.Count; i++) { var d = into[i] - p; if (d.x * d.x + d.y * d.y + d.z * d.z <= TreeGap * TreeGap) return; }
            into.Add(p);
        }
        private static void TreePush(List<TreeVec> into, TreeVec p)
        {
            if (into.Count > 0) { var d = into[into.Count - 1] - p; if (d.x * d.x + d.y * d.y + d.z * d.z <= TreeGap * TreeGap) return; }
            into.Add(p);
        }
        private static TreeVec[] TreeOrder(List<TreeVec> pts, TreeVec n)
        {
            var c = new TreeVec(); foreach (var q in pts) c = c + q; c = c * (1.0 / pts.Count);
            TreeBasis(n, out var a, out var b); var keys = new double[pts.Count]; var ring = pts.ToArray();
            for (int i = 0; i < ring.Length; i++) { var d = ring[i] - c; keys[i] = Math.Atan2(TreeVec.Dot(d, b), TreeVec.Dot(d, a)); }
            Array.Sort(keys, ring);
            return TreeArea(ring, n) > TreeAreaLeast ? ring : null;
        }
        private static TreeFace TreePiece(TreeFace f, List<TreeVec> pts, int a, int b)
        {
            while (pts.Count > 1) { var d = pts[0] - pts[pts.Count - 1]; if (d.x * d.x + d.y * d.y + d.z * d.z > TreeGap * TreeGap) break; pts.RemoveAt(pts.Count - 1); }
            if (pts.Count < 3) return null;
            var poly = pts.ToArray(); double area = TreeArea(poly, f.n);
            return area > TreeAreaLeast ? new TreeFace { poly = poly, n = f.n, o = f.o, a = a, b = b, plane = f.plane, area = area } : null;
        }
        private static void TreeFinish(TreeLeaf c, int self)
        {
            TreeVec lo = new TreeVec(double.MaxValue, double.MaxValue, double.MaxValue), hi = new TreeVec(double.MinValue, double.MinValue, double.MinValue), m = new TreeVec(); int k = 0;
            foreach (var f in c.faces) foreach (var q in f.poly) { lo = TreeVec.Min(lo, q); hi = TreeVec.Max(hi, q); m = m + q; k++; }
            m = m * (1.0 / Math.Max(1, k)); double v = 0; var s = new TreeVec();
            foreach (var f in c.faces)
            {
                var p = f.poly; double sign = f.a == self ? 1 : -1;
                for (int i = 1; i + 1 < p.Length; i++)
                {
                    TreeVec a = p[0] - m, b = p[i] - m, d = p[i + 1] - m; double t = sign * TreeVec.Dot(a, TreeVec.Cross(b, d)) / 6;
                    v += t; s = s + (p[0] + p[i] + p[i + 1] + m) * (t / 4);
                }
            }
            c.volume = v; c.centre = v > 0 ? s * (1 / v) : m; c.lo = lo; c.hi = hi;
        }
        private static bool TreeWanted(ShapeTree t, TreeVec[] cap, TreeVec n)
        {
            if (t.kind == 0 || t.kind == 1)
            {
                double t0 = double.MaxValue, t1 = double.MinValue, h0 = double.MaxValue, h1 = double.MinValue;
                foreach (var q in cap) { double s = TreeVec.Dot(q - t.at, t.along), h = TreeVec.Dot(q - t.origin, t.down); t0 = Math.Min(t0, s); t1 = Math.Max(t1, s); h0 = Math.Min(h0, h); h1 = Math.Max(h1, h); }
                if (t1 <= TreeReach || t0 >= t.length - TreeReach) return false;
                return t.kind == 0 || (t.side > 0 ? h1 > t.floor + TreeReach : h0 < t.floor - TreeReach);
            }
            if (t.kind == 3)
            {
                var c = new TreeVec(); foreach (var q in cap) c = c + q; c = c * (1.0 / cap.Length);
                int g = t.deepPlan.RegionAt(t.deepView.Of(c.V)); return g >= 0 && g != t.region;
            }
            TreeBasis(n, out var a, out var b); var x = t.flat; x.Clear(); foreach (var q in cap) x.Add(new TreeVec(TreeVec.Dot(q, a), TreeVec.Dot(q, b), 0));
            var fp = t.facet;
            for (int k = 0; k < fp.Length && x.Count >= 3; k++)
            {
                TreeVec p = new TreeVec(TreeVec.Dot(fp[k], a), TreeVec.Dot(fp[k], b), 0), q = new TreeVec(TreeVec.Dot(fp[(k + 1) % fp.Length], a), TreeVec.Dot(fp[(k + 1) % fp.Length], b), 0);
                double dx = q.x - p.x, dy = q.y - p.y, l = Math.Sqrt(dx * dx + dy * dy); if (l < 1e-15) continue; dx /= l; dy /= l;
                var r = t.clip; r.Clear();
                for (int i = 0; i < x.Count; i++)
                {
                    TreeVec u = x[i], w = x[(i + 1) % x.Count]; double su = dx * (u.y - p.y) - dy * (u.x - p.x), sw = dx * (w.y - p.y) - dy * (w.x - p.x);
                    if (su >= -1e-12) r.Add(u);
                    if (su < -1e-12 && sw > 1e-12 || su > 1e-12 && sw < -1e-12) r.Add(u + (w - u) * (su / (su - sw)));
                }
                x.Clear(); x.AddRange(r);
            }
            if (x.Count < 3) return false;
            double area = 0; for (int i = 0; i < x.Count; i++) { var u = x[i]; var w = x[(i + 1) % x.Count]; area += u.x * w.y - w.x * u.y; }
            return area / 2 > TreeFacetLeast;
        }
        private static bool TreeSplit(ShapeTree t, int x, TreeVec n, double o, int plane)
        {
            var c = t.leaves[x]; double dmin = double.MaxValue, dmax = double.MinValue;
            foreach (var f in c.faces) foreach (var q in f.poly) { double d = TreeVec.Dot(n, q) - o; if (d < dmin) dmin = d; if (d > dmax) dmax = d; }
            if (dmax <= TreeGap || dmin >= -TreeGap) return false;
            var cap = t.cap; cap.Clear();
            foreach (var f in c.faces)
            {
                var p = f.poly;
                for (int k = 0; k < p.Length; k++)
                {
                    TreeVec a = p[k], b = p[(k + 1) % p.Length]; double da = TreeVec.Dot(n, a) - o, db = TreeVec.Dot(n, b) - o;
                    if (Math.Abs(da) <= TreeGap) TreeAddPoint(cap, a);
                    if (da < -TreeGap && db > TreeGap || da > TreeGap && db < -TreeGap) TreeAddPoint(cap, TreeCross(a, b, da, db));
                }
            }
            if (cap.Count < 3) return false;
            var ring = TreeOrder(cap, n); if (ring == null || !TreeWanted(t, ring, n)) return false;
            int y = t.leaves.Count; var outs = new TreeLeaf { labels = (int[])c.labels.Clone(), gone = c.gone };
            var keep = t.keep; keep.Clear(); var was = t.was; was.Clear(); was.AddRange(c.faces);
            foreach (var f in was)
            {
                bool anyIn = false, anyOut = false;
                foreach (var q in f.poly) { double d = TreeVec.Dot(n, q) - o; if (d < -TreeGap) anyIn = true; else if (d > TreeGap) anyOut = true; }
                if (!anyOut) { keep.Add(f); continue; }
                if (!anyIn) { if (f.a == x) f.a = y; else f.b = y; outs.faces.Add(f); continue; }
                t.pin.Clear(); t.pout.Clear(); var p = f.poly;
                for (int k = 0; k < p.Length; k++)
                {
                    TreeVec a = p[k], b = p[(k + 1) % p.Length]; double da = TreeVec.Dot(n, a) - o, db = TreeVec.Dot(n, b) - o;
                    if (da <= TreeGap) TreePush(t.pin, a);
                    if (da >= -TreeGap) TreePush(t.pout, a);
                    if (da < -TreeGap && db > TreeGap || da > TreeGap && db < -TreeGap) { var q = TreeCross(a, b, da, db); TreePush(t.pin, q); TreePush(t.pout, q); }
                }
                var fi = TreePiece(f, t.pin, f.a, f.b); var fo = TreePiece(f, t.pout, f.a == x ? y : f.a, f.b == x ? y : f.b);
                int other = f.a == x ? f.b : f.a;
                if (other >= 0) { var list = t.leaves[other].faces; list.Remove(f); if (fi != null) list.Add(fi); if (fo != null) list.Add(fo); }
                if (fi != null) keep.Add(fi);
                if (fo != null) outs.faces.Add(fo);
            }
            var capFace = new TreeFace { poly = ring, n = n, o = o, a = x, b = y, plane = plane, area = TreeArea(ring, n) };
            keep.Add(capFace); outs.faces.Add(capFace);
            c.faces.Clear(); c.faces.AddRange(keep);
            t.leaves.Add(outs); TreeFinish(c, x); TreeFinish(outs, y);
            var node = c.node; node.leaf = -1; node.n = n; node.o = o; node.a = c.node = TreeNodeOf(t, x); node.b = outs.node = TreeNodeOf(t, y);
            t.splits++; t.stale = true;
            return true;
        }
        private static TreeNode TreeNodeOf(ShapeTree t, int leaf)
        {
            var k = new TreeNode { leaf = leaf, id = t.nodes.Count }; t.nodes.Add(k); return k;
        }
        private static void TreeWalk(ShapeTree t, TreeVec n, double o, int plane)
        {
            var walk = t.walk; walk.Clear(); walk.Add(t.root.id); var cs = t.corners;
            while (walk.Count > 0)
            {
                var node = t.nodes[walk[walk.Count - 1]]; walk.RemoveAt(walk.Count - 1);
                if (node.leaf >= 0) { TreeSplit(t, node.leaf, n, o, plane); continue; }
                bool a = false, b = false;
                for (int i = 0; i < cs.Length && !(a && b); i++) { double d = TreeVec.Dot(node.n, cs[i]) - node.o; if (d < TreeGap) a = true; if (d > -TreeGap) b = true; }
                if (b) walk.Add(node.b.id);
                if (a) walk.Add(node.a.id);
            }
        }
        private static int TreeSnapPlane(ShapeTree t, ref TreeVec n, ref double o, TreeVec a, TreeVec b)
        {
            for (int i = 0; i < t.planeN.Count; i++)
            {
                var pn = t.planeN[i]; double d = TreeVec.Dot(pn, n), po = t.planeO[i];
                if (Math.Abs(d) < 1 - TreeParallel || Math.Abs(TreeVec.Dot(pn, a) - po) > TreeSnap || Math.Abs(TreeVec.Dot(pn, b) - po) > TreeSnap) continue;
                if (d > 0) { n = pn; o = po; } else { n = -pn; o = -po; }
                return i;
            }
            t.planeN.Add(n); t.planeO.Add(o); return t.planeN.Count - 1;
        }
        private static void TreeStrip(ShapeTree t, ShapeView view, Vector2 pa, Vector2 pb, int kind, int side, double floor)
        {
            TreeVec e1 = TreeVec.Of(view.e1), e2 = TreeVec.Of(view.e2), d = TreeVec.Of(view.d).Unit, o3 = TreeVec.Of(view.o);
            double dx = (double)pb.x - pa.x, dy = (double)pb.y - pa.y; if (dx * dx + dy * dy < 1e-18) return;
            var u = (e1 * dx + e2 * dy).Unit; var n = (e1 * dy - e2 * dx).Unit;
            var a3 = o3 + e1 * pa.x + e2 * pa.y; double len = TreeVec.Dot(o3 + e1 * pb.x + e2 * pb.y - a3, u), off = TreeVec.Dot(n, a3); var b3 = a3 + u * len;
            int plane = TreeSnapPlane(t, ref n, ref off, a3, b3);
            double reach = Math.Max(t.record.length, Math.Max(t.record.width, t.record.thick)) * 2, lo = -reach, hi = reach;
            if (kind == 1) { if (side > 0) { lo = floor; hi = view.half + TreeOver; } else { lo = -view.half - TreeOver; hi = floor; } }
            t.kind = kind; t.side = side; t.floor = floor; t.at = a3; t.along = u; t.length = len; t.origin = o3; t.down = d;
            var q = t.quad; q[0] = a3 + d * lo; q[1] = a3 + d * hi; q[2] = b3 + d * lo; q[3] = b3 + d * hi; t.corners = q;
            TreeWalk(t, n, off, plane);
        }
        private static List<int[]> TreeBoundary(ShapePlan plan)
        {
            var at = new Dictionary<long, int>(); int N = plan.points.Count, H = plan.from.Count; var list = new List<int[]>();
            for (int h = 0; h < H; h++) at[(long)plan.from[h] * N + plan.to[h]] = h;
            for (int h = 0; h < H; h++)
            {
                int back = at[(long)plan.to[h] * N + plan.from[h]];
                if (h < back && plan.left[h] != plan.left[back] && plan.left[h] != -1 && plan.left[back] != -1) list.Add(new[] { plan.from[h], plan.to[h] });
            }
            int n = list.Count, bits = 0; while ((1 << bits) < n) bits++;
            var order = new List<int[]>(n);
            for (int i = 0; i < 1 << bits; i++) { int r = 0; for (int k = 0; k < bits; k++) if ((i & (1 << k)) != 0) r |= 1 << (bits - 1 - k); if (r < n) order.Add(list[r]); }
            return order;
        }
        private static void TreePlan(ShapeTree t, ShapeView view, ShapePlan plan, int kind, int side, double floor)
        {
            foreach (var e in TreeBoundary(plan)) TreeStrip(t, view, plan.points[e[0]], plan.points[e[1]], kind, side, floor);
        }
        private static void TreeFloor(ShapeTree t, ShapeDeep g)
        {
            var view = t.views[g.view]; var d = TreeVec.Of(view.d).Unit; var n = d * g.side; double o = g.side * (g.floor + TreeVec.Dot(d, TreeVec.Of(view.o)));
            t.kind = 3; t.deepPlan = g.plan; t.deepView = view; t.region = g.largest; int plane = t.nextPlane--;
            for (int i = 0, count = t.leaves.Count; i < count; i++) TreeSplit(t, i, n, o, plane);
        }
        private static TreeVec TreeBallAt(ShapeView v, int band, int round, int bands, int sides)
        {
            double th = Math.PI * band / bands, p = 2 * Math.PI * round / sides, s = Math.Sin(th), x = s * Math.Cos(p), y = s * Math.Sin(p), z = Math.Cos(th);
            return new TreeVec(v.e1.x * x + v.e2.x * y + v.d.x * z, v.e1.y * x + v.e2.y * y + v.d.y * z, v.e1.z * x + v.e2.z * y + v.d.z * z);
        }
        private static double TreeBallFacets(Vector3 centre, float radius, ShapeView v, int sides, List<TreeVec> normals, List<double> offsets)
        {
            normals.Clear(); offsets.Clear(); sides = Math.Max(ShapeBallLeast, sides); int bands = sides / 2; var unit = new List<double>(); double volume = 0; var p = new TreeVec[4];
            for (int j = 0; j < bands; j++)
                for (int i = 0; i < sides; i++)
                {
                    p[0] = TreeBallAt(v, j, i, bands, sides); p[1] = TreeBallAt(v, j, i + 1, bands, sides); p[2] = TreeBallAt(v, j + 1, i + 1, bands, sides); p[3] = TreeBallAt(v, j + 1, i, bands, sides);
                    double nx = 0, ny = 0, nz = 0, cx = 0, cy = 0, cz = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        TreeVec a = p[k], b = p[(k + 1) % 4];
                        nx += (a.y - b.y) * (a.z + b.z); ny += (a.z - b.z) * (a.x + b.x); nz += (a.x - b.x) * (a.y + b.y); cx += a.x; cy += a.y; cz += a.z;
                    }
                    double len = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (len < 1e-12) continue;
                    var u = new TreeVec(nx / len, ny / len, nz / len); if (u.x * cx + u.y * cy + u.z * cz < 0) u = -u;
                    double o = 0; for (int k = 0; k < 4; k++) o += TreeVec.Dot(u, p[k]) / 4;
                    volume += len / 2 * o / 3; normals.Add(u); unit.Add(o);
                }
            double scale = volume > 0 ? Math.Pow(4 * Math.PI / 3 / volume, 1.0 / 3) * radius : radius; var c = TreeVec.Of(centre);
            for (int f = 0; f < normals.Count; f++) offsets.Add(TreeVec.Dot(normals[f], c) + unit[f] * scale);
            return scale;
        }
        private static void TreeKeepBelow(List<TreeVec[]> faces, List<int> tags, TreeVec n, double o, int tag, List<TreeVec> cap, List<TreeVec> kept)
        {
            cap.Clear();
            for (int i = faces.Count - 1; i >= 0; i--)
            {
                var p = faces[i]; kept.Clear();
                for (int k = 0; k < p.Length; k++)
                {
                    TreeVec a = p[k], b = p[(k + 1) % p.Length]; double da = TreeVec.Dot(n, a) - o, db = TreeVec.Dot(n, b) - o;
                    if (da <= TreeGap) TreePush(kept, a);
                    if (Math.Abs(da) <= TreeGap) TreeAddPoint(cap, a);
                    if (da < -TreeGap && db > TreeGap || da > TreeGap && db < -TreeGap) { var x = TreeCross(a, b, da, db); TreePush(kept, x); TreeAddPoint(cap, x); }
                }
                while (kept.Count > 1) { var d = kept[0] - kept[kept.Count - 1]; if (d.x * d.x + d.y * d.y + d.z * d.z > TreeGap * TreeGap) break; kept.RemoveAt(kept.Count - 1); }
                var ring = kept.ToArray();
                if (ring.Length < 3 || TreeArea(ring, TreeNewell(ring)) <= TreeAreaLeast) { faces.RemoveAt(i); tags.RemoveAt(i); } else faces[i] = ring;
            }
            if (cap.Count < 3) return;
            var c = TreeOrder(cap, n); if (c != null) { faces.Add(c); tags.Add(tag); }
        }
        private static void TreeBall(ShapeTree t, ShapeMark mk, int sides, List<TreeVec> ns, List<double> os)
        {
            double scale = TreeBallFacets(mk.centre, mk.radius, t.views[mk.view], sides, ns, os), h = scale * 2 + TreeOver; var c = TreeVec.Of(mk.centre);
            var faces = new List<TreeVec[]>(); var tags = new List<int>();
            TreeVec P(int i) => c + new TreeVec((i & 1) == 0 ? -h : h, (i & 2) == 0 ? -h : h, (i & 4) == 0 ? -h : h);
            int[][] box = { new[] { 0, 2, 6, 4 }, new[] { 1, 5, 7, 3 }, new[] { 0, 4, 5, 1 }, new[] { 2, 3, 7, 6 }, new[] { 0, 1, 3, 2 }, new[] { 4, 6, 7, 5 } };
            foreach (var q in box) { faces.Add(new[] { P(q[0]), P(q[1]), P(q[2]), P(q[3]) }); tags.Add(-1); }
            var cap = new List<TreeVec>(); var kept = new List<TreeVec>();
            for (int i = 0; i < ns.Count; i++) TreeKeepBelow(faces, tags, ns[i], os[i], i, cap, kept);
            t.kind = 2;
            for (int i = 0; i < faces.Count; i++)
            {
                if (tags[i] < 0) continue;
                t.facet = t.corners = faces[i]; TreeWalk(t, ns[tags[i]], os[tags[i]], t.nextPlane--);
            }
        }
        private static int TreeLabelOf(ShapeTree t, int s, TreeVec p)
        {
            int nv = t.views.Length;
            if (s < nv) return t.plans[s].RegionAt(t.views[s].Of(p.V));
            if (s < nv + t.deeps.Count)
            {
                var g = t.deeps[s - nv]; if (g.plan == null) return 0;
                var view = t.views[g.view]; double h = TreeVec.Dot(p - TreeVec.Of(view.o), TreeVec.Of(view.d).Unit);
                if (g.side > 0 ? h <= g.floor : h >= g.floor) return 0;
                int r = g.plan.RegionAt(view.Of(p.V)); return r < 0 ? -1 : r == g.largest ? 0 : r + 1;
            }
            int b = s - nv - t.deeps.Count; var ns = t.ballN[b]; if (ns == null) return 0; var os = t.ballO[b];
            for (int i = 0; i < ns.Count; i++) if (TreeVec.Dot(ns[i], p) - os[i] > 0) return 0;
            return 1;
        }
        private static void TreeLabel(ShapeTree t, int s) { foreach (var c in t.leaves) c.labels[s] = TreeLabelOf(t, s, c.centre); t.stale = true; }
        private static bool TreeTiny(ShapeTree t, TreeLeaf c)
        {
            if (c.volume < ShapeVolumeLeast) return true;
            int nv = t.views.Length;
            for (int v = 0; v < nv; v++) { int g = c.labels[v]; if (g < 0 || t.plans[v].areas[g] <= ShapeAreaLeast) return true; }
            for (int k = 0; k < t.deeps.Count; k++) { int g = c.labels[nv + k]; if (g < 0 || g > 0 && t.deeps[k].plan.areas[g - 1] <= ShapeAreaLeast) return true; }
            return false;
        }
        private static void TreePieces(ShapeTree t)
        {
            int n = t.leaves.Count; var root = new int[n]; var small = new bool[n];
            for (int i = 0; i < n; i++) { root[i] = i; small[i] = TreeTiny(t, t.leaves[i]); }
            int Find(int i) { while (root[i] != i) { root[i] = root[root[i]]; i = root[i]; } return i; }
            var shared = new Dictionary<int, double>();
            for (int i = 0; i < n; i++)
            {
                if (small[i]) continue;
                var c = t.leaves[i]; shared.Clear();
                foreach (var f in c.faces) { int j = f.a == i ? f.b : f.a; if (j <= i || small[j]) continue; shared.TryGetValue(j, out double s); shared[j] = s + f.area; }
                foreach (var kv in shared)
                {
                    if (kv.Value <= ShapeAreaLeast) continue;
                    var l = t.leaves[kv.Key].labels; bool same = true; for (int s = 0; s < l.Length && same; s++) same = l[s] == c.labels[s];
                    if (same) { int a = Find(i), b = Find(kv.Key); if (a != b) root[a] = b; }
                }
            }
            for (int i = 0; i < n; i++)
            {
                if (!small[i]) continue; int best = -1, any = -1;
                foreach (var f in t.leaves[i].faces)
                {
                    int j = f.a == i ? f.b : f.a; if (j < 0) continue;
                    if (!small[j] && (best < 0 || t.leaves[j].volume > t.leaves[best].volume)) best = j;
                    if (any < 0 || t.leaves[j].volume > t.leaves[any].volume) any = j;
                }
                if (best < 0) best = any;
                if (best >= 0) { int a = Find(i), b = Find(best); if (a != b) root[a] = b; }
            }
            var ids = new Dictionary<int, int>(); t.piece = new int[n];
            for (int i = 0; i < n; i++) { int k = Find(i); if (!ids.TryGetValue(k, out int id)) ids[k] = id = ids.Count; t.piece[i] = id; }
            var state = new int[ids.Count]; t.lost = new bool[n];
            for (int i = 0; i < n; i++) if (!small[i]) state[t.piece[i]] |= t.leaves[i].gone ? 2 : 1;
            for (int i = 0; i < n; i++) { int s = small[i] ? state[t.piece[i]] : 0; t.lost[i] = s == 1 ? false : s == 2 || t.leaves[i].gone; }
            t.pieces = ids.Count; t.stale = false;
        }
        public static ShapeTree ShapeTreeStart(ShapeRecord r)
        {
            var t = new ShapeTree { record = r, views = ShapeViewsOf(r), deeps = new List<ShapeDeep>(), solidPole = r.pole, solidL = r.length, solidW = r.width, solidT = r.thick }; int nv = t.views.Length;
            t.stages = nv; t.plans = new ShapePlan[nv]; t.paths = new List<Vector2[]>[nv];
            for (int v = 0; v < nv; v++) { t.paths[v] = new List<Vector2[]>(); t.plans[v] = ShapePlanOf(t.views[v].hull, t.paths[v]); }
            var solid = ShapeSolidOf(r); var leaf = new TreeLeaf { labels = new int[t.stages] };
            for (int i = 0; i < solid.faces.Count; i++)
            {
                var f = solid.faces[i]; var poly = new TreeVec[f.Length]; for (int k = 0; k < f.Length; k++) poly[k] = TreeVec.Of(f[k]);
                var n = TreeNewell(poly); if (TreeVec.Dot(n, TreeVec.Of(solid.normals[i])) < 0) { Array.Reverse(poly); n = -n; }
                double o = 0; foreach (var q in poly) o += TreeVec.Dot(n, q);
                leaf.faces.Add(new TreeFace { poly = poly, n = n, o = o / poly.Length, a = 0, b = -1, plane = -1 - i, area = TreeArea(poly, n) });
            }
            TreeFinish(leaf, 0); t.leaves.Add(leaf); t.root = leaf.node = TreeNodeOf(t, 0);
            for (int v = 0; v < nv; v++) leaf.labels[v] = TreeLabelOf(t, v, leaf.centre);
            return t;
        }
        private static void TreeStage(ShapeTree t, int s)
        {
            foreach (var c in t.leaves) { var l = new int[t.stages + 1]; Array.Copy(c.labels, 0, l, 0, s); Array.Copy(c.labels, s, l, s + 1, t.stages - s); c.labels = l; }
            t.stages++;
        }
        public static void ShapeTreeAdd(ShapeTree t)
        {
            int k = t.added++; var mk = t.record.marks[k]; int nv = t.views.Length; t.grown.Add(mk);
            if (mk.ball)
            {
                if (mk.view >= nv || !(mk.radius > 0)) return;
                int b = t.balls++; var ns = new List<TreeVec>(); var os = new List<double>(); t.ballN.Add(ns); t.ballO.Add(os); TreeStage(t, t.stages);
                TreeBall(t, mk, ShapeBallRound, ns, os); TreeLabel(t, nv + t.deeps.Count + b); return;
            }
            if (mk.deep)
            {
                if (mk.path == null || mk.view >= nv) return;
                int gi = -1;
                for (int g = 0; g < t.deeps.Count && gi < 0; g++) if (t.deeps[g].view == mk.view && t.deeps[g].side == mk.side && Math.Abs(t.deeps[g].floor - mk.floor) <= ShapeFloorGap) gi = g;
                if (gi < 0) { gi = t.deeps.Count; t.deeps.Add(new ShapeDeep { view = mk.view, side = mk.side, floor = mk.floor }); t.deepPaths.Add(new List<Vector2[]>()); TreeStage(t, nv + gi); }
                var dg = t.deeps[gi]; t.deepPaths[gi].Add(mk.path);
                var plan = dg.plan = ShapePlanOf(t.views[dg.view].hull, t.deepPaths[gi]); int big = 0;
                for (int i = 1; i < plan.Count; i++) if (plan.areas[i] > plan.areas[big]) big = i;
                dg.largest = big;
                TreePlan(t, t.views[dg.view], plan, 1, dg.side, dg.floor); TreeFloor(t, dg); TreeLabel(t, nv + gi); return;
            }
            if (mk.path == null || mk.view >= nv) return;
            int v = mk.view; t.paths[v].Add(mk.path); t.plans[v] = ShapePlanOf(t.views[v].hull, t.paths[v]);
            TreePlan(t, t.views[v], t.plans[v], 0, 1, 0); TreeLabel(t, v);
        }
        public static void ShapeTreeChop(ShapeTree t, ShapeChop chop)
        {
            if (t.stale) TreePieces(t);
            t.chops.Add(chop); var at = chop.at;
            int leaf = t.LeafAt(at); var c = t.leaves[leaf]; var q = TreeVec.Of(at);
            foreach (var f in c.faces) if ((f.a == leaf ? 1 : -1) * (TreeVec.Dot(f.n, q) - f.o) > TreeSnap) { t.chopLeaf.Add(-1); return; }
            t.chopLeaf.Add(leaf); int p = t.piece[leaf];
            for (int i = 0; i < t.leaves.Count; i++) if (t.piece[i] == p) { t.leaves[i].gone = true; t.lost[i] = true; }
        }
        public static ShapeTree ShapeTreeOf(ShapeRecord r)
        {
            var t = ShapeTreeStart(r);
            for (int k = 0; ; k++)
            {
                foreach (var c in r.chops) if (c.marks == k || k == r.marks.Count && c.marks > k) ShapeTreeChop(t, c);
                if (k >= r.marks.Count) break;
                ShapeTreeAdd(t);
            }
            if (t.stale) TreePieces(t);
            t.edits = r.edits; return t;
        }
        public static ShapeTree ShapeTreeFor(ShapeTree t, ShapeRecord r)
        {
            if (t != null && t.edits == r.edits && ReferenceEquals(t.record, r)) return t;
            if (t == null || !TreeGrows(t, r)) return ShapeTreeOf(r);
            int done = t.chops.Count;
            for (int k = t.added; ; k++)
            {
                for (int i = done; i < r.chops.Count; i++) { var c = r.chops[i]; if (c.marks == k || k == r.marks.Count && c.marks > k) ShapeTreeChop(t, c); }
                if (k >= r.marks.Count) break;
                ShapeTreeAdd(t);
            }
            t.edits = r.edits; return t;
        }
        private static bool TreeGrows(ShapeTree t, ShapeRecord r)
        {
            if (!ReferenceEquals(t.record, r) || t.solidPole != r.pole || t.solidL != r.length || t.solidW != r.width || t.solidT != r.thick || r.marks.Count < t.added || r.chops.Count < t.chops.Count) return false;
            for (int k = 0; k < t.added; k++) { ShapeMark a = t.grown[k], b = r.marks[k]; if (!TreeSameMark(a, b)) return false; }
            int last = t.added;
            for (int i = 0; i < r.chops.Count; i++)
            {
                var c = r.chops[i];
                if (i < t.chops.Count) { var d = t.chops[i]; if (c.marks != d.marks || c.at.x != d.at.x || c.at.y != d.at.y || c.at.z != d.at.z) return false; continue; }
                if (c.marks < last) return false;
                last = c.marks;
            }
            return true;
        }
        private static bool TreeSameMark(ShapeMark a, ShapeMark b) =>
            a.view == b.view && a.side == b.side && a.colour == b.colour && a.deep == b.deep && a.ball == b.ball && a.floor == b.floor && a.radius == b.radius
            && a.centre.x == b.centre.x && a.centre.y == b.centre.y && a.centre.z == b.centre.z && ReferenceEquals(a.path, b.path);
        public static string ShapeTreeChopApply(ShapeRecord r, ShapeTree t, ShapeModel m, int piece, out int leftovers)
        {
            leftovers = 0;
            if (t == null || m == null || !ReferenceEquals(m.tree, t) || t.stale || t.edits != r.edits || t.added != r.marks.Count || t.chops.Count != r.chops.Count || m.cells.Count != t.leaves.Count) return CutNoPath;
            string reason = ShapeChopPiece(r, m, piece); if (reason != null) return reason;
            TreeChopsNew(t, r, m);
            leftovers = ShapeLeftovers(r, m);
            TreeChopsNew(t, r, m);
            return null;
        }
        private static void TreeChopsNew(ShapeTree t, ShapeRecord r, ShapeModel m)
        {
            for (int i = t.chops.Count; i < r.chops.Count; i++) ShapeTreeChop(t, r.chops[i]);
            t.edits = r.edits; Array.Clear(m.chopped, 0, m.chopped.Length);
            for (int i = 0; i < m.cells.Count; i++) { bool lost = t.lost[i]; m.cells[i].kept = !lost; if (lost) m.chopped[t.piece[i]] = true; }
        }
        private static ShapeMass TreeMass(TreeLeaf c, int self)
        {
            var m = new ShapeMass(); double ox = 0, oy = 0, oz = 0; int n = 0;
            foreach (var f in c.faces) foreach (var q in f.poly) { ox += q.x; oy += q.y; oz += q.z; n++; }
            if (n == 0) return m;
            ox /= n; oy /= n; oz /= n;
            foreach (var f in c.faces)
            {
                var p = f.poly; double sign = f.a == self ? 1 : -1;
                for (int i = 1; i + 1 < p.Length; i++)
                {
                    double ax = p[0].x, ay = p[0].y, az = p[0].z, bx = p[i].x, by = p[i].y, bz = p[i].z, cx = p[i + 1].x, cy = p[i + 1].y, cz = p[i + 1].z;
                    double ux = ax - ox, uy = ay - oy, uz = az - oz, vx = bx - ox, vy = by - oy, vz = bz - oz, wx = cx - ox, wy = cy - oy, wz = cz - oz;
                    double vol = sign * (ux * (vy * wz - vz * wy) - uy * (vx * wz - vz * wx) + uz * (vx * wy - vy * wx)) / 6;
                    double sx = ox + ax + bx + cx, sy = oy + ay + by + cy, sz = oz + az + bz + cz, k = vol / 20;
                    m.v += vol; m.x += vol * sx / 4; m.y += vol * sy / 4; m.z += vol * sz / 4;
                    m.xx += k * (ox * ox + ax * ax + bx * bx + cx * cx + sx * sx); m.yy += k * (oy * oy + ay * ay + by * by + cy * cy + sy * sy); m.zz += k * (oz * oz + az * az + bz * bz + cz * cz + sz * sz);
                    m.xy += k * (ox * oy + ax * ay + bx * by + cx * cy + sx * sy); m.xz += k * (ox * oz + ax * az + bx * bz + cx * cz + sx * sz); m.yz += k * (oy * oz + ay * az + by * bz + cy * cz + sy * sz);
                }
            }
            return m;
        }
        private static Vector3[] TreeHull(List<TreeVec> pts, TreeVec n)
        {
            TreeBasis(n, out var a, out var b); int count = pts.Count; var u = new double[count]; var w = new double[count]; var order = new int[count];
            for (int i = 0; i < count; i++) { u[i] = TreeVec.Dot(pts[i], a); w[i] = TreeVec.Dot(pts[i], b); order[i] = i; }
            Array.Sort(order, (p, q) => u[p] != u[q] ? u[p].CompareTo(u[q]) : w[p].CompareTo(w[q]));
            double Turn(int p, int q, int r) => (u[q] - u[p]) * (w[r] - w[p]) - (w[q] - w[p]) * (u[r] - u[p]);
            var hull = new int[2 * count + 1]; int h = 0;
            for (int s = 0; s < count; s++) { int i = order[s]; while (h >= 2 && Turn(hull[h - 2], hull[h - 1], i) <= 1e-18) h--; hull[h++] = i; }
            for (int s = count - 2, low = h + 1; s >= 0; s--) { int i = order[s]; while (h >= low && Turn(hull[h - 2], hull[h - 1], i) <= 1e-18) h--; hull[h++] = i; }
            var face = new Vector3[Math.Max(0, h - 1)]; for (int i = 0; i < face.Length; i++) face[i] = pts[hull[i]].V;
            return face;
        }
        private static ShapeCell TreeCell(ShapeTree t, int i)
        {
            var c = t.leaves[i]; var poly = TreePoly(c, i); var mass = TreeMass(c, i);
            return new ShapeCell { poly = poly, regions = (int[])c.labels.Clone(), piece = t.piece[i], kept = !t.lost[i], mass = mass, centre = c.centre.V, lo = c.lo.V, hi = c.hi.V };
        }
        private static ShapePoly TreePoly(TreeLeaf c, int i)
        {
            var poly = new ShapePoly(); var planes = new List<int>(); var pts = new List<TreeVec>(); c.groups = new int[c.faces.Count];
            for (int k = 0; k < c.faces.Count; k++)
            {
                int g = planes.IndexOf(c.faces[k].plane);
                if (g < 0) { g = planes.Count; planes.Add(c.faces[k].plane); }
                c.groups[k] = g;
            }
            for (int g = 0; g < planes.Count; g++)
            {
                pts.Clear(); TreeFace first = null; int count = 0;
                for (int k = 0; k < c.faces.Count; k++) if (c.groups[k] == g) { var f = c.faces[k]; if (first == null) first = f; count++; foreach (var q in f.poly) pts.Add(q); }
                bool mine = first.a == i; var n = mine ? first.n : -first.n; double o = mine ? first.o : -first.o; Vector3[] face;
                if (count == 1) { face = new Vector3[first.poly.Length]; for (int k = 0; k < face.Length; k++) face[k] = first.poly[mine ? k : face.Length - 1 - k].V; }
                else face = TreeHull(pts, n);
                poly.Add(face, n.V, (float)o);
            }
            return poly;
        }
        private static List<Vector2[]> TreeCoarse(ShapePlan plan, float tolerance)
        {
            int N = plan.points.Count, H = plan.from.Count; var at = new Dictionary<long, int>(H); var back = new int[H]; var on = new bool[H]; var degree = new int[N];
            for (int h = 0; h < H; h++) at[(long)plan.from[h] * N + plan.to[h]] = h;
            for (int h = 0; h < H; h++)
            {
                int k = back[h] = at[(long)plan.to[h] * N + plan.from[h]];
                if (plan.left[h] != plan.left[k] && plan.left[h] != -1 && plan.left[k] != -1) { on[h] = true; degree[plan.from[h]]++; }
            }
            long Pair(int h) { int x = plan.left[h], y = plan.left[back[h]]; return x < y ? (long)x << 32 ^ (uint)y : (long)y << 32 ^ (uint)x; }
            bool Joint(int v)
            {
                if (degree[v] != 2) return true;
                int a = -1, b = -1; foreach (int h in plan.leaving[v]) if (on[h]) { if (a < 0) a = h; else b = h; }
                return Pair(a) != Pair(b);
            }
            var used = new bool[H]; var segs = new List<Vector2[]>(); var chain = new List<Vector2>();
            void Walk(int h)
            {
                chain.Clear(); chain.Add(plan.points[plan.from[h]]);
                while (true)
                {
                    used[h] = used[back[h]] = true; int v = plan.to[h]; chain.Add(plan.points[v]);
                    if (Joint(v)) return;
                    int next = -1; foreach (int g in plan.leaving[v]) if (on[g] && !used[g]) { next = g; break; }
                    if (next < 0) return;
                    h = next;
                }
            }
            void Keep(Vector2[] p) { for (int i = 0; i + 1 < p.Length; i++) segs.Add(new[] { p[i], p[i + 1] }); }
            for (int v = 0; v < N; v++)
            {
                if (degree[v] == 0 || !Joint(v)) continue;
                foreach (int h in plan.leaving[v]) if (on[h] && !used[h]) { Walk(h); Keep(TreeSimplify(chain, tolerance)); }
            }
            for (int h = 0; h < H; h++)
            {
                if (!on[h] || used[h]) continue;
                Walk(h); Keep(TreeSimplify(chain, tolerance));
            }
            int n = segs.Count, bits = 0; while ((1 << bits) < n) bits++;
            var order = new List<Vector2[]>(n);
            for (int i = 0; i < 1 << bits; i++) { int r = 0; for (int k = 0; k < bits; k++) if ((i & (1 << k)) != 0) r |= 1 << (bits - 1 - k); if (r < n) order.Add(segs[r]); }
            return order;
        }
        private static Vector2[] TreeSimplify(List<Vector2> p, float tolerance)
        {
            int n = p.Count; if (n <= 2) return p.ToArray();
            bool closed = (p[0] - p[n - 1]).sqrMagnitude <= 1e-12f; int far = -1; float most = 0;
            for (int i = 1; i < n - 1; i++) { float d = closed ? (p[i] - p[0]).magnitude : CutSegmentGap(p[i], p[0], p[n - 1]); if (d > most) { most = d; far = i; } }
            if (far < 0) return new[] { p[0], p[n - 1] };
            var a = closed ? TreeSimplify(p.GetRange(0, far + 1), tolerance) : CutSimplify(p.GetRange(0, far + 1), tolerance);
            var b = closed ? TreeSimplify(p.GetRange(far, n - far), tolerance) : CutSimplify(p.GetRange(far, n - far), tolerance);
            var r = new Vector2[a.Length + b.Length - 1]; a.CopyTo(r, 0); Array.Copy(b, 1, r, a.Length, b.Length - 1);
            return r;
        }
        private static bool TreeMostKept(ShapeTree t, TreeLeaf c)
        {
            int kept = t.lost[t.LeafAt(c.centre)] ? 0 : 2, all = 2;
            foreach (var f in c.faces)
            {
                var m = new TreeVec(); foreach (var q in f.poly) m = m + q;
                if (!t.lost[t.LeafAt((m * (1.0 / f.poly.Length) + c.centre) * .5)]) kept++;
                all++;
            }
            return 2 * kept > all;
        }
        public static List<ShapePoly> ShapeTreeColliders(ShapeModel exact, out float tolerance)
        {
            tolerance = 0; var t = exact.tree; var skip = ShapeSkipped(exact); int nv = exact.views.Length, nd = exact.deeps.Count; List<ShapePoly> parts = null;
            foreach (float tol in ShapeColliderSteps)
            {
                var c = ShapeTreeStart(exact.record);
                for (int v = 0; v < nv; v++) foreach (var e in TreeCoarse(exact.plans[v], tol)) TreeStrip(c, c.views[v], e[0], e[1], 0, 1, 0);
                for (int g = 0; g < nd; g++)
                {
                    var dg = exact.deeps[g]; if (dg.plan == null || skip != null && skip[nv + g]) continue;
                    foreach (var e in TreeCoarse(dg.plan, tol)) TreeStrip(c, c.views[dg.view], e[0], e[1], 1, dg.side, dg.floor);
                    TreeFloor(c, dg);
                }
                for (int k = 0, b = 0; k < exact.marks && k < exact.record.marks.Count; k++)
                {
                    var mk = exact.record.marks[k]; if (!mk.ball || mk.view >= nv || !(mk.radius > 0)) continue;
                    if (skip == null || !skip[nv + nd + b]) TreeBall(c, mk, ShapeBallSides(mk.radius, tol), new List<TreeVec>(), new List<double>());
                    b++;
                }
                var found = new List<ShapePoly>(); var vol = new List<double>();
                for (int i = 0; i < c.leaves.Count; i++)
                {
                    var leaf = c.leaves[i]; if (!TreeMostKept(t, leaf)) continue;
                    found.Add(TreePoly(leaf, i)); vol.Add(leaf.volume);
                }
                parts = found; tolerance = tol;
                if (found.Count <= ShapeCellCap) return found;
                if (tol >= ShapeColliderSteps[ShapeColliderSteps.Length - 1])
                {
                    var order = Enumerable.Range(0, found.Count).OrderByDescending(i => vol[i]).Take(ShapeCellCap).ToList(); order.Sort();
                    return order.Select(i => found[i]).ToList();
                }
            }
            return parts ?? new List<ShapePoly>();
        }
        public static ShapeModel ShapeTreeModel(ShapeTree t)
        {
            if (t.stale) TreePieces(t);
            var deeps = new List<ShapeDeep>(t.deeps.Count); foreach (var g in t.deeps) deeps.Add(new ShapeDeep { view = g.view, side = g.side, largest = g.largest, floor = g.floor, plan = g.plan });
            var m = new ShapeModel { record = t.record, marks = t.added, views = t.views, plans = (ShapePlan[])t.plans.Clone(), deeps = deeps, tree = t }; int n = t.leaves.Count;
            for (int i = 0; i < n; i++) m.cells.Add(TreeCell(t, i));
            var shared = new SortedDictionary<int, double>();
            for (int i = 0; i < n; i++)
            {
                shared.Clear();
                foreach (var f in t.leaves[i].faces) { int j = f.a == i ? f.b : f.a; if (j <= i) continue; shared.TryGetValue(j, out double s); shared[j] = s + f.area; }
                foreach (var kv in shared) if (kv.Value > ShapeAreaLeast) { m.touchA.Add(i); m.touchB.Add(kv.Key); }
            }
            m.pieces = t.pieces; m.chopped = new bool[t.pieces];
            for (int i = 0; i < n; i++) if (t.lost[i]) m.chopped[t.piece[i]] = true;
            return m;
        }
        public static ShapeModel ShapeTreeResolve(ShapeRecord r) => ShapeTreeModel(ShapeTreeOf(r));
        public static int ShapeTreeRay(ShapeTree t, Vector3 from, Vector3 dir, float most, out float enter)
        {
            enter = most; if (t == null || t.stale || t.lost == null || t.root == null || !(most > 0)) return -1;
            double at = 0; int face = -1; int leaf = TreeRay(t, TreeVec.Of(from), TreeVec.Of(dir), most, ref at, ref face);
            if (leaf >= 0) enter = (float)at;
            return leaf;
        }
        public static bool ShapeRayWood(ShapeModel m, Vector3 from, Vector3 dir, out float enter, out Vector3 normal)
        {
            var t = m.tree;
            if (t == null || t.stale || t.lost == null || t.root == null || m.cells.Count != t.leaves.Count) return ShapeRayEnter(m, from, dir, out enter, out normal);
            enter = float.MaxValue; normal = Vector3.zero; var r = m.record;
            float most = (from - new Vector3(0, 0, -r.length / 2)).magnitude + new Vector3(r.width, r.thick, r.length).magnitude + 1;
            double at = 0; int face = -1; int leaf = TreeRay(t, TreeVec.Of(from), TreeVec.Of(dir), most, ref at, ref face);
            if (leaf < 0 || face < 0) return false;
            var groups = t.leaves[leaf].groups; if (groups == null || face >= groups.Length) return ShapeRayEnter(m, from, dir, out enter, out normal);
            enter = (float)at; normal = m.cells[leaf].poly.normals[groups[face]]; return true;
        }
        private static int TreeRay(ShapeTree t, TreeVec o, TreeVec d, double t1, ref double enter, ref int face)
        {
            var steps = t.steps; steps.Clear(); var node = t.root; double t0 = 0;
            while (true)
            {
                while (node.leaf < 0)
                {
                    double a = TreeVec.Dot(node.n, o) - node.o, b = TreeVec.Dot(node.n, d), x = Math.Abs(b) < 1e-15 ? double.NaN : -a / b;
                    if (!(x > t0 && x < t1)) { node = a + b * (t0 + t1) / 2 <= 0 ? node.a : node.b; continue; }
                    bool first = a + b * t0 <= 0;
                    steps.Add(new TreeStep { node = (first ? node.b : node.a).id, t0 = x, t1 = t1 });
                    node = first ? node.a : node.b; t1 = x;
                }
                int hit = TreeRayLeaf(t, node.leaf, o, d, t0, t1, ref enter, ref face);
                if (hit >= 0 || steps.Count == 0) return hit;
                var s = steps[steps.Count - 1]; steps.RemoveAt(steps.Count - 1); node = t.nodes[s.node]; t0 = s.t0; t1 = s.t1;
            }
        }
        private static int TreeRayLeaf(ShapeTree t, int i, TreeVec o, TreeVec d, double t0, double t1, ref double enter, ref int face)
        {
            if (t.lost[i]) return -1;
            double lo = t0 - TreeGap, hi = t1 + TreeGap; int met = -1; var faces = t.leaves[i].faces;
            for (int k = 0; k < faces.Count; k++)
            {
                var f = faces[k]; double s = f.a == i ? 1 : -1, a = s * (TreeVec.Dot(f.n, o) - f.o), b = s * TreeVec.Dot(f.n, d);
                if (Math.Abs(b) < 1e-15) { if (a > TreeGap) return -1; continue; }
                double x = -a / b;
                if (b < 0) { if (x > lo) { lo = x; met = k; } } else if (x < hi) hi = x;
                if (lo > hi) return -1;
            }
            if (met < 0 || lo < 0) return -1;
            enter = lo; face = met; return i;
        }
        private static List<ShapeFace> ShapeTreeOuter(ShapeModel m, Func<ShapeCell, bool> wood)
        {
            var t = m.tree; int n = t.leaves.Count; var faces = new List<ShapeFace>(); var isWood = new bool[n];
            for (int i = 0; i < n; i++) isWood[i] = wood(m.cells[i]);
            var total = new List<int>(); var outer = new List<int>(); var done = new List<bool>();
            for (int i = 0; i < n; i++)
            {
                if (!isWood[i]) continue;
                var c = t.leaves[i]; var poly = m.cells[i].poly; total.Clear(); outer.Clear(); done.Clear();
                for (int g = 0; g < poly.faces.Count; g++) { total.Add(0); outer.Add(0); done.Add(false); }
                for (int k = 0; k < c.faces.Count; k++)
                {
                    var f = c.faces[k]; int j = f.a == i ? f.b : f.a; total[c.groups[k]]++;
                    if (j < 0 || !isWood[j]) outer[c.groups[k]]++;
                }
                for (int k = 0; k < c.faces.Count; k++)
                {
                    var f = c.faces[k]; int j = f.a == i ? f.b : f.a, g = c.groups[k];
                    if (j >= 0 && isWood[j]) continue;
                    if (outer[g] == total[g] && total[g] > 1)
                    {
                        if (!done[g]) { done[g] = true; faces.Add(new ShapeFace { poly = poly.faces[g], normal = poly.normals[g], cut = j >= 0, cell = i }); }
                        continue;
                    }
                    if (f.area <= ShapeAreaLeast * .01f) continue;
                    bool mine = f.a == i; var face = new Vector3[f.poly.Length]; for (int q = 0; q < face.Length; q++) face[q] = f.poly[mine ? q : face.Length - 1 - q].V;
                    faces.Add(new ShapeFace { poly = face, normal = (mine ? f.n : -f.n).V, cut = j >= 0, cell = i });
                }
            }
            return faces;
        }
        public const float CutStrokeTolerance = .001f, CutStrokeStart = 4;
        public const string CutNailed = "Un-nail it before cutting it", CutLoaded = "Take the things off it before cutting it", CutKitHint = "use charting kit\n";
        public const string CutHint = "\ncut", CutOffHint = "\ncut off", CutNoRoom = "No room for more marks: erase some first", CutUnread = "The saved wood marks could not be read: no new marks in this save";
        public const int DrawModeLine = 0, DrawModeCurve = 1, DrawModeCompass = 2, DrawModeFreehand = 3, DrawModeBall = 4, DrawArcPerTurn = 128, DrawArcLeastPerTurn = 8, DrawDepthBars = 20;
        public const float DrawArcTolerance = .0005f, DrawStraightRadius = 1000, DrawFacing = .01f, DrawCornerTurn = 20, DrawStraightTurn = 2, DrawLeastRun = .02f, DrawEdgeGap = 2e-5f;
        public const float DrawSnapPixels = 12, DrawClickPixels = 4, DrawStepSeconds = 3, DrawTurnLook = 2, DrawTurnSteepest = 89.5f, DrawTurnUnroll = 45f;
        public const string DrawModeLabel = "Draw mode", DrawAngleLabel = "Angle step", DrawSnapLabel = "Edge snap", DrawAngleOff = "Off", DrawDegrees = " degrees", DrawSnapOn = "X";
        public const string DrawDepthLabel = "Cut depth", DrawThroughName = "Through", DrawCm = " cm";
        public static readonly string[] DrawModeNames = { "Straight line", "Curve", "Compass circle", "Freehand", "Ball" };
        public static readonly int[] DrawAngleSteps = { 0, 5, 15, 30, 45, 90 };
        public static readonly string[][] DrawSteps =
        {
            new[] { "Click to assign starting point", "Click to assign end point" },
            new[] { "Click to assign start point", "Click to assign end point", "Move to bend the curve, click to confirm" },
            new[] { "Click to assign center", "Click to decide radius", "Draw the arc" },
            new[] { "Hold and drag to start drawing" },
            new[] { "Click to assign center", "Click to decide radius" }
        };
        public static string DrawAngleName(int degrees) => degrees <= 0 ? DrawAngleOff : degrees.ToString(CultureInfo.InvariantCulture) + DrawDegrees;
        public static int DrawDepthSteps(float size) => size > 0 ? Math.Max(0, (int)Math.Ceiling(size * 100 - 1e-3) - 1) : 0;
        public static float DrawDepthOf(int cm, int steps) => cm >= 1 && cm <= steps ? cm * .01f : -1;
        public static string DrawDepthName(int cm, int steps) => cm >= 1 && cm <= steps ? cm.ToString(CultureInfo.InvariantCulture) + DrawCm : DrawThroughName;
        public static int DrawDepthBarsOf(int cm, int steps)
        {
            steps = Math.Max(0, steps); int at = cm >= 1 && cm <= steps ? cm : steps + 1;
            return (int)Math.Round(DrawDepthBars * (double)at / (steps + 1), MidpointRounding.AwayFromZero);
        }
        public static int DrawDepthAt(float share, int steps)
        {
            steps = Math.Max(0, steps); int at = (int)Math.Round(Mathf.Clamp01(share) * (double)(steps + 1), MidpointRounding.AwayFromZero);
            at = Math.Max(1, Math.Min(steps + 1, at));
            return at > steps ? 0 : at;
        }

        public static void DrawTurnOf(Vector3 forward, Vector3 up, out float yaw, out float pitch)
        {
            pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg, -DrawTurnSteepest, DrawTurnSteepest);
            var flat = new Vector3(forward.x, 0, forward.z);
            if (flat.sqrMagnitude < 1e-6f) flat = new Vector3(up.x, 0, up.z) * (forward.y < 0 ? 1 : -1);
            yaw = flat.sqrMagnitude > 1e-12f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : 0;
        }
        public static Vector3 DrawTurnDir(float yaw, float pitch)
        {
            float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad, c = Mathf.Cos(p);
            return new Vector3(c * Mathf.Sin(y), Mathf.Sin(p), c * Mathf.Cos(y));
        }
        public static float DrawTurnPitch(float pitch, float by, float top) => Mathf.Clamp(pitch + by, -DrawTurnSteepest, Mathf.Max(0f, top));
        public static Vector3 DrawTurnUp(float yaw, float pitch, float roll)
        {
            var d = DrawTurnDir(yaw, pitch); float y = yaw * Mathf.Deg2Rad;
            var plain = Vector3.Cross(d, new Vector3(Mathf.Cos(y), 0, -Mathf.Sin(y)));
            if (roll == 0) return plain;
            float r = roll * Mathf.Deg2Rad; return plain * Mathf.Cos(r) + Vector3.Cross(d, plain) * Mathf.Sin(r);
        }
        public static float DrawTurnRoll(float yaw, float pitch, Vector3 up)
        {
            var d = DrawTurnDir(yaw, pitch); var plain = DrawTurnUp(yaw, pitch, 0);
            float x = Vector3.Dot(up, plain), z = Vector3.Dot(up, Vector3.Cross(d, plain));
            return x * x + z * z > 1e-12f ? Mathf.Atan2(z, x) * Mathf.Rad2Deg : 0;
        }
        public static float DrawTurnRollLeft(float roll, float turned) => roll * Mathf.Clamp01(1 - turned / DrawTurnUnroll);
        public const float DrawStickStart = .2f, DrawStickEnd = .1f;
        public static bool DrawStickTurns(bool turning, float push) => push > (turning ? DrawStickEnd : DrawStickStart);
        public static bool DrawEntry(Vector3[] centres, Vector3[] axes, float[] halves, int count, Vector3 from, Vector3 dir, out int view, out int side) => DrawEntry(centres, axes, halves, count, from, dir, out view, out side, out _);
        public static bool DrawEntry(Vector3[] centres, Vector3[] axes, float[] halves, int count, Vector3 from, Vector3 dir, out int view, out int side, out float at)
        {
            view = -1; side = 1; at = 0; float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
            for (int k = 0; k < count; k++)
            {
                var n = axes[k]; float d = Vector3.Dot(dir, n), o = Vector3.Dot(from - centres[k], n), h = halves[k];
                if (Mathf.Abs(d) < 1e-9f) { if (Mathf.Abs(o) > h) return false; continue; }
                float a = (-h - o) / d, b = (h - o) / d; int s = d > 0 ? -1 : 1;
                if (a > b) { float x = a; a = b; b = x; }
                if (a > enter) { enter = a; view = k; side = s; }
                if (b < leave) leave = b;
            }
            at = enter; return view >= 0 && enter <= leave && leave > 0;
        }
        public struct DrawRun { public int view, side; public Vector3 from, to; }
        public const int DrawCrossSamples = 64, DrawCrossHalvings = 24;
        public static int DrawCross(Vector3[] centres, Vector3[] axes, float[] halves, int count, Vector3 eye, Vector3 start, Vector3 end, DrawRun[] runs)
        {
            if (runs == null || runs.Length == 0 || !DrawEntry(centres, axes, halves, count, eye, start - eye, out int view, out int side, out _)) return 0;
            int n = 0, i = 1; var from = start; float lo = 0;
            while (i <= DrawCrossSamples)
            {
                float t = (float)i / DrawCrossSamples;
                if (!DrawEntry(centres, axes, halves, count, eye, start + (end - start) * t - eye, out int v, out int s, out _)) return 0;
                if (v == view && s == side) { lo = t; i++; continue; }
                float a = lo, b = t;
                for (int k = 0; k < DrawCrossHalvings; k++)
                {
                    float m = (a + b) * .5f; DrawEntry(centres, axes, halves, count, eye, start + (end - start) * m - eye, out int mv, out int ms, out _);
                    if (mv == view && ms == side) a = m; else b = m;
                }
                var dir = start + (end - start) * b - eye;
                if (!DrawEntry(centres, axes, halves, count, eye, dir, out v, out s, out float enter) || v == view && s == side || n >= runs.Length - 1) { lo = t; i++; continue; }
                var edge = DrawOnPlane(DrawOnPlane(eye + dir * enter, centres[view], axes[view], side * halves[view]), centres[v], axes[v], s * halves[v]);
                runs[n++] = new DrawRun { view = view, side = side, from = from, to = edge };
                from = edge; view = v; side = s; lo = b;
            }
            runs[n++] = new DrawRun { view = view, side = side, from = from, to = end };
            return n;
        }
        private static Vector3 DrawOnPlane(Vector3 p, Vector3 centre, Vector3 axis, float level) => p - axis * (Vector3.Dot(p - centre, axis) - level);
        public static bool DrawThrough(Vector2 a, Vector2 b, Vector2 lo, Vector2 hi, out Vector2 from, out Vector2 to)
        {
            from = a; to = b; var d = b - a; if (d.sqrMagnitude < 1e-12f) return false;
            float t0 = float.NegativeInfinity, t1 = float.PositiveInfinity;
            for (int k = 0; k < 2; k++)
            {
                if (Mathf.Abs(d[k]) < 1e-9f) { if (a[k] < lo[k] || a[k] > hi[k]) return false; continue; }
                float u = (lo[k] - a[k]) / d[k], w = (hi[k] - a[k]) / d[k]; if (u > w) { float x = u; u = w; w = x; }
                t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, w);
            }
            if (!(t0 < t1)) return false;
            from = a + d * t0; to = a + d * t1; return true;
        }
        public static void DrawFaceOf(bool pole, Vector3 dir, out int view, out int side)
        {
            if (pole)
            {
                if (dir.z * dir.z >= dir.x * dir.x + dir.y * dir.y) { view = ShapePoleViews - 1; side = dir.z >= 0 ? 1 : -1; return; }
                int j = (int)Math.Floor(Math.Atan2(dir.y, dir.x) / (2 * Math.PI / CutSides));
                j = (j % CutSides + CutSides) % CutSides;
                view = j % (CutSides / 2); side = j < CutSides / 2 ? 1 : -1;
                return;
            }
            float ax = Math.Abs(dir.x), ay = Math.Abs(dir.y), az = Math.Abs(dir.z);
            if (ay >= ax && ay >= az) { view = 0; side = dir.y >= 0 ? 1 : -1; }
            else if (ax >= az) { view = 1; side = dir.x >= 0 ? 1 : -1; }
            else { view = 2; side = dir.z >= 0 ? 1 : -1; }
        }
        public static bool DrawAngle(Vector2 from, Vector2 to, float degrees, out Vector2 at, out Vector2 dir)
        {
            at = to; dir = Vector2.zero; var d = to - from;
            if (degrees <= 0 || d.sqrMagnitude < 1e-18f) return false;
            double step = degrees * Math.PI / 180, a = Math.Round(Math.Atan2(d.y, d.x) / step) * step;
            dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)); at = from + dir * Vector2.Dot(d, dir);
            return true;
        }
        public static int DrawArcSteps(double sweep, double radius)
        {
            double t = radius > DrawArcTolerance ? 2 * Math.Acos(1 - DrawArcTolerance / radius) : Math.PI / 2;
            int turn = Math.Max(DrawArcLeastPerTurn, Math.Min(DrawArcPerTurn, (int)Math.Ceiling(2 * Math.PI / t)));
            return Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (2 * Math.PI) * turn - 1e-9));
        }
        private static double DrawWrap(double a) { a %= 2 * Math.PI; return a < 0 ? a + 2 * Math.PI : a; }
        public static void DrawArcInto(Vector2 a, Vector2 b, Vector2 c, List<Vector2> into)
        {
            into.Add(a);
            double bx = b.x - a.x, by = b.y - a.y, cx = c.x - a.x, cy = c.y - a.y, b2 = bx * bx + by * by, c2 = cx * cx + cy * cy, d = 2 * (bx * cy - by * cx);
            if (b2 < 1e-18 || Math.Abs(d) < 1e-15) { into.Add(b); return; }
            double ux = (cy * b2 - by * c2) / d, uy = (bx * c2 - cx * b2) / d, r = Math.Sqrt(ux * ux + uy * uy);
            if (r > DrawStraightRadius * Math.Sqrt(b2)) { into.Add(b); return; }
            double t0 = Math.Atan2(-uy, -ux), s = DrawWrap(Math.Atan2(by - uy, bx - ux) - t0), sc = DrawWrap(Math.Atan2(cy - uy, cx - ux) - t0);
            double sweep = sc <= s ? s : s - 2 * Math.PI; int n = DrawArcSteps(sweep, r);
            for (int i = 1; i < n; i++) { double t = t0 + sweep * i / n; into.Add(new Vector2((float)(a.x + ux + r * Math.Cos(t)), (float)(a.y + uy + r * Math.Sin(t)))); }
            into.Add(b);
        }
        public static void DrawCompassInto(Vector2 centre, Vector2 start, double sweep, List<Vector2> into)
        {
            into.Add(start);
            double dx = start.x - centre.x, dy = start.y - centre.y, r = Math.Sqrt(dx * dx + dy * dy);
            if (r < 1e-9 || Math.Abs(sweep) < 1e-9) return;
            bool full = DrawClosed(sweep); if (full) sweep = Math.Sign(sweep) * 2 * Math.PI;
            double t0 = Math.Atan2(dy, dx); int n = DrawArcSteps(sweep, r);
            for (int i = 1; i < n; i++) { double t = t0 + sweep * i / n; into.Add(new Vector2((float)(centre.x + r * Math.Cos(t)), (float)(centre.y + r * Math.Sin(t)))); }
            if (full) into.Add(start);
            else into.Add(new Vector2((float)(centre.x + r * Math.Cos(t0 + sweep)), (float)(centre.y + r * Math.Sin(t0 + sweep))));
        }
        public static bool DrawClosed(double sweep) => Math.Abs(sweep) >= 2 * Math.PI - 1e-6;
        public static double DrawTurn(double sweep, Vector2 centre, Vector2 from, Vector2 to)
        {
            if ((from - centre).sqrMagnitude < 1e-18f || (to - centre).sqrMagnitude < 1e-18f) return sweep;
            double d = Math.Atan2(to.y - centre.y, to.x - centre.x) - Math.Atan2(from.y - centre.y, from.x - centre.x);
            if (d > Math.PI) d -= 2 * Math.PI; else if (d <= -Math.PI) d += 2 * Math.PI;
            return Math.Max(-2 * Math.PI, Math.Min(2 * Math.PI, sweep + d));
        }

        public sealed class DrawTargets { public Vector2[] points, a, b; }
        private static float DrawCross(Vector2 p, Vector2 q) => p.x * q.y - p.y * q.x;
        private static int DrawLower(float[] sorted, float x)
        {
            int lo = 0, hi = sorted.Length;
            while (lo < hi) { int mid = (lo + hi) / 2; if (sorted[mid] < x) lo = mid + 1; else hi = mid; }
            return lo;
        }
        private static float DrawTurnAt(Vector2 u, Vector2 w)
        {
            float c = Mathf.Clamp(Vector2.Dot(u, w) / Math.Max(u.magnitude * w.magnitude, 1e-12f), -1, 1);
            return 180 - (float)(Math.Acos(c) * 180 / Math.PI);
        }
        public static DrawTargets DrawTargetsOf(IList<Vector3[]> polys, IList<Vector3> normals, ShapeView v, int side)
        {
            var dir = v.d * side; float g = DrawEdgeGap, g2 = g * g;
            var rings = new List<Vector2[]>(); var ringNormal = new List<Vector3>(); var ringOffset = new List<float>();
            for (int i = 0; i < polys.Count; i++)
            {
                var p = polys[i]; if (p == null || p.Length < 3 || Vector3.Dot(normals[i], dir) <= DrawFacing) continue;
                var r = new Vector2[p.Length]; for (int k = 0; k < p.Length; k++) r[k] = v.Of(p[k]);
                rings.Add(r); ringNormal.Add(normals[i]); ringOffset.Add(Vector3.Dot(normals[i], p[0]));
            }
            var verts = new List<Vector2>(); foreach (var r in rings) verts.AddRange(r);
            verts.Sort((p, q) => p.x.CompareTo(q.x));
            var vx = new float[verts.Count]; for (int i = 0; i < vx.Length; i++) vx[i] = verts[i].x;
            var sa = new List<Vector2>(); var sb = new List<Vector2>(); var sf = new List<int>(); var cuts = new List<float>();
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i];
                for (int k = 0; k < r.Length; k++)
                {
                    Vector2 p = r[k], q = r[(k + 1) % r.Length], e = q - p; float l2 = e.sqrMagnitude; if (l2 <= g2) continue;
                    cuts.Clear(); cuts.Add(0); cuts.Add(1); float hiX = Math.Max(p.x, q.x) + g;
                    for (int j = DrawLower(vx, Math.Min(p.x, q.x) - g); j < vx.Length && vx[j] <= hiX; j++)
                    {
                        var w = verts[j]; float t = Vector2.Dot(w - p, e) / l2;
                        if (t > 0 && t < 1 && (p + e * t - w).sqrMagnitude <= g2) cuts.Add(t);
                    }
                    cuts.Sort();
                    for (int j = 0; j + 1 < cuts.Count; j++) { Vector2 x = p + e * cuts[j], y = p + e * cuts[j + 1]; if ((y - x).sqrMagnitude > g2) { sa.Add(x); sb.Add(y); sf.Add(i); } }
                }
            }
            int n = sa.Count; var order = new int[n]; var key = new float[n];
            for (int i = 0; i < n; i++) { order[i] = i; key[i] = Math.Min(sa[i].x, sb[i].x); }
            Array.Sort(key, order);
            var ka = new List<Vector2>(); var kb = new List<Vector2>();
            for (int ii = 0; ii < n; ii++)
            {
                int i = order[ii]; bool drop = false;
                for (int step = -1; step <= 1 && !drop; step += 2)
                    for (int jj = ii + step; jj >= 0 && jj < n && Math.Abs(key[jj] - key[ii]) <= g && !drop; jj += step)
                    {
                        int j = order[jj]; if (sf[j] == sf[i]) continue;
                        bool same = (sa[i] - sa[j]).sqrMagnitude <= g2 && (sb[i] - sb[j]).sqrMagnitude <= g2 || (sa[i] - sb[j]).sqrMagnitude <= g2 && (sb[i] - sa[j]).sqrMagnitude <= g2;
                        bool flat = Vector3.Dot(ringNormal[sf[i]], ringNormal[sf[j]]) > 1 - 1e-4f && Math.Abs(ringOffset[sf[i]] - ringOffset[sf[j]]) <= g;
                        if (same && (flat || j < i)) drop = true;
                    }
                if (!drop) { ka.Add(sa[i]); kb.Add(sb[i]); }
            }
            int m = ka.Count; var ends = new Vector2[2 * m]; var eo = new int[2 * m]; var ex = new float[2 * m];
            for (int i = 0; i < m; i++) { ends[2 * i] = ka[i]; ends[2 * i + 1] = kb[i]; }
            for (int i = 0; i < 2 * m; i++) { eo[i] = i; ex[i] = ends[i].x; }
            Array.Sort(ex, eo);
            var id = new int[2 * m]; var reps = new List<Vector2>();
            for (int ii = 0; ii < 2 * m; ii++)
            {
                int e = eo[ii]; id[e] = -1;
                for (int jj = ii - 1; jj >= 0 && ex[ii] - ex[jj] <= g; jj--) if ((ends[eo[jj]] - ends[e]).sqrMagnitude <= g2) { id[e] = id[eo[jj]]; break; }
                if (id[e] < 0) { id[e] = reps.Count; reps.Add(ends[e]); }
            }
            var deg = new int[reps.Count]; var at0 = new int[reps.Count]; var at1 = new int[reps.Count];
            for (int s = 0; s < m; s++)
                for (int k = 0; k < 2; k++) { int p = id[2 * s + k]; if (deg[p] == 0) at0[p] = s; else if (deg[p] == 1) at1[p] = s; deg[p]++; }
            Vector2 Far(int s, int p) => id[2 * s] == p ? kb[s] : ka[s];
            int FarId(int s, int p) => id[2 * s] == p ? id[2 * s + 1] : id[2 * s];
            var points = new List<Vector2>();
            for (int p = 0; p < reps.Count; p++)
                if (deg[p] != 2 || DrawTurnAt(Far(at0[p], p) - reps[p], Far(at1[p], p) - reps[p]) >= DrawCornerTurn) points.Add(reps[p]);
            var used = new bool[m]; float straight = (float)Math.Cos(DrawStraightTurn * Math.PI / 180);
            for (int s = 0; s < m; s++)
            {
                if (used[s]) continue; used[s] = true;
                var along = (kb[s] - ka[s]).normalized; Vector2 head = kb[s], tail = ka[s]; int hp = id[2 * s + 1], tp = id[2 * s];
                for (int guard = 0; guard < m && deg[hp] == 2; guard++)
                {
                    int u = at0[hp] == s || used[at0[hp]] ? at1[hp] : at0[hp]; if (used[u]) break;
                    var far = Far(u, hp); if (Vector2.Dot((far - head).normalized, along) < straight) break;
                    used[u] = true; hp = FarId(u, hp); head = far;
                }
                for (int guard = 0; guard < m && deg[tp] == 2; guard++)
                {
                    int u = used[at0[tp]] ? at1[tp] : at0[tp]; if (used[u]) break;
                    var far = Far(u, tp); if (Vector2.Dot((far - tail).normalized, -along) < straight) break;
                    used[u] = true; tp = FarId(u, tp); tail = far;
                }
                if ((head - tail).magnitude >= DrawLeastRun) points.Add((head + tail) / 2);
            }
            return new DrawTargets { points = points.ToArray(), a = ka.ToArray(), b = kb.ToArray() };
        }
        public static DrawTargets DrawMarkTargets(DrawTargets face, IList<ShapeMark> marks, int view, int side)
        {
            var points = new List<Vector2>(face.points); var a = new List<Vector2>(face.a); var b = new List<Vector2>(face.b); float g2 = DrawEdgeGap * DrawEdgeGap;
            foreach (var m in marks)
            {
                var p = m.path; if (m.view != view || m.side != side || p == null || p.Length < 2) continue;
                int n = p.Length; bool closed = (p[n - 1] - p[0]).sqrMagnitude <= g2;
                if (!closed) { points.Add(p[0]); points.Add(p[n - 1]); }
                for (int i = closed ? 0 : 1; i + 1 < n; i++)
                {
                    Vector2 u = p[i > 0 ? i - 1 : n - 2] - p[i], w = p[i + 1] - p[i];
                    if (u.sqrMagnitude > g2 && w.sqrMagnitude > g2 && DrawTurnAt(u, w) >= DrawCornerTurn) points.Add(p[i]);
                }
                for (int i = 0; i + 1 < n; i++) if ((p[i + 1] - p[i]).sqrMagnitude > g2) { a.Add(p[i]); b.Add(p[i + 1]); }
            }
            return new DrawTargets { points = points.ToArray(), a = a.ToArray(), b = b.ToArray() };
        }
        public static DrawTargets DrawBallTargets(DrawTargets have, IList<ShapeMark> marks, ShapeView v)
        {
            List<Vector2> extra = null;
            foreach (var m in marks) if (m.ball) (extra ?? (extra = new List<Vector2>())).Add(v.Of(m.centre));
            if (extra == null) return have;
            if (have != null && have.points != null) extra.AddRange(have.points);
            return new DrawTargets { points = extra.ToArray(), a = have != null && have.a != null ? have.a : new Vector2[0], b = have != null && have.b != null ? have.b : new Vector2[0] };
        }
        public static Vector2 DrawClosest(Vector2 a, Vector2 b, Vector2 p)
        {
            var e = b - a; float l2 = e.sqrMagnitude; if (l2 < 1e-18f) return a;
            return a + e * Mathf.Clamp01(Vector2.Dot(p - a, e) / l2);
        }
        public static bool DrawSnap(DrawTargets t, Vector2 p, float reach, out Vector2 at)
        {
            at = p; if (t == null || reach <= 0) return false;
            float best = reach * reach; bool found = false;
            foreach (var q in t.points) { float d = (q - p).sqrMagnitude; if (d <= best) { best = d; at = q; found = true; } }
            if (found) return true;
            for (int i = 0; i < t.a.Length; i++) { var c = DrawClosest(t.a[i], t.b[i], p); float d = (c - p).sqrMagnitude; if (d <= best) { best = d; at = c; found = true; } }
            return found;
        }
        public static bool DrawSnapOnLine(DrawTargets t, Vector2 from, Vector2 dir, Vector2 p, float reach, out Vector2 at)
        {
            at = p; if (t == null || reach <= 0) return false;
            float best = reach * reach; bool found = false;
            for (int i = 0; i < t.a.Length; i++)
            {
                Vector2 a = t.a[i], e = t.b[i] - a, w = a - from; float den = DrawCross(dir, e); if (Math.Abs(den) < 1e-12f) continue;
                float u = DrawCross(w, dir) / den; if (u < -1e-4f || u > 1 + 1e-4f) continue;
                var x = from + dir * (DrawCross(w, e) / den); float d = (x - p).sqrMagnitude;
                if (d <= best) { best = d; at = x; found = true; }
            }
            return found;
        }
        public static bool DrawSnapOnCircle(DrawTargets t, Vector2 centre, float radius, Vector2 p, float reach, out Vector2 at)
        {
            at = p; if (t == null || reach <= 0 || radius <= 0) return false;
            float best = reach * reach; bool found = false;
            for (int i = 0; i < t.a.Length; i++)
            {
                Vector2 a = t.a[i], e = t.b[i] - a, f = a - centre;
                double A = (double)e.x * e.x + (double)e.y * e.y, B = 2 * ((double)e.x * f.x + (double)e.y * f.y), C = (double)f.x * f.x + (double)f.y * f.y - (double)radius * radius, disc = B * B - 4 * A * C;
                if (A < 1e-18 || disc < 0) continue;
                double s = Math.Sqrt(disc);
                for (int k = -1; k <= 1; k += 2)
                {
                    double u = (-B + k * s) / (2 * A); if (u < -1e-4 || u > 1 + 1e-4) continue;
                    var x = a + e * (float)u; float d = (x - p).sqrMagnitude;
                    if (d <= best) { best = d; at = x; found = true; }
                }
            }
            return found;
        }
    }

    internal struct WoodBox { internal Vector3 center, size; internal bool found; }
    internal sealed class WoodShape
    {
        internal WoodBox box, snap; internal bool pole, plank, rod, cut, bent; internal float length, halfSide, halfUp; internal Vector2[] section;
        private int era;
        private static int eras;
        internal static void Forget() => eras++;
        internal static void Changed(ShipItem item) { var look = item ? item.GetComponent<RodLook>() : null; if (look && look.shape != null) look.shape = null; }
        internal static WoodShape Of(ShipItem item)
        {
            var look = item ? item.GetComponent<RodLook>() : null; if (!look) return null;
            var s = look.shape;
            if (s == null || s.era != eras) look.shape = s = Make(item);
            return s;
        }
        internal static WoodBox Box(ShipItem item) { var s = Of(item); return s != null ? s.box : WoodCuts.Box(item); }
        internal static WoodBox SnapBox(ShipItem item) { var s = Of(item); return s != null ? s.snap : WoodCuts.Box(item); }
        internal static bool IsCut(ShipItem item) { var s = Of(item); return s != null ? s.cut : WoodCuts.Count > 0 && WoodCuts.IsCut(item); }
        internal static bool IsBent(ShipItem item) { var s = Of(item); return s != null ? s.bent : WoodCuts.Count > 0 && WoodCuts.IsBent(item); }
        internal static bool IsShaped(ShipItem item) { var s = Of(item); return s != null ? s.cut || s.bent : WoodCuts.Count > 0 && WoodCuts.IsShaped(item); }
        internal float Lift(Quaternion turn, Vector3 normal)
        {
            if (!rod) return 0;
            float side = Vector3.Dot(turn * Vector3.right, normal), up = Vector3.Dot(turn * Vector3.up, normal);
            return section != null ? Rules.ShapeLift(section, side, up) : Rules.RestLift(side, up, halfSide, halfUp, pole);
        }
        private static WoodShape Make(ShipItem item)
        {
            var s = new WoodShape { era = eras, box = WoodCuts.Box(item), pole = WoodPoles.IsPole(item), plank = WoodPlanks.IsPlank(item), rod = WoodPoles.IsRod(item), cut = WoodCuts.Count > 0 && WoodCuts.IsCut(item), bent = WoodCuts.Count > 0 && WoodCuts.IsBent(item) };
            s.snap = s.box;
            if (s.pole)
            {
                s.length = WoodPoles.Length(item); s.halfSide = s.halfUp = WoodPoles.Diameter(item) / 2;
                if (s.cut) s.snap = new WoodBox { center = new Vector3(0, 0, -s.length / 2), size = new Vector3(2 * s.halfSide, 2 * s.halfSide, s.length), found = true };
            }
            else if (s.plank) { s.length = WoodPlanks.Length(item); s.halfSide = WoodPlanks.Width(item) / 2; s.halfUp = s.cut ? s.box.size.y / 2 : WoodPlanks.Thick(item) / 2; }
            if (s.cut || s.bent) s.section = WoodCuts.Section(item);
            return s;
        }
    }
    internal static class WoodCuts
    {
        internal const string PartName = "wood cut part", InkName = "wood cut ink", TintName = "wood cut tint";
        internal static string Key => Plugin.Guid + ".cuts";
        private static readonly Dictionary<int, Rules.ShapeRecord> records = new Dictionary<int, Rules.ShapeRecord>();
        private static readonly Dictionary<int, Built> built = new Dictionary<int, Built>();
        private static readonly Quaternion Turned = Quaternion.Euler(0, 180, 0), Repair = Quaternion.LookRotation(Vector3.left, Vector3.forward);
        private static string unread; private static int builds;
        private sealed class Built
        {
            internal Rules.ShapeTree tree; internal Rules.ShapeModel kept; internal Rules.ShapeItem shape; internal Rules.ShapeRecord shapeFor; internal int build, keptAdded = -1, keptChops = -1, shapeChops = -1, shapeBends = -1, piecesKept;
            internal float keptL, keptW, keptT; internal bool keptPole, end;
            internal Mesh mesh, ink; internal Material[] inkMats; internal int meshBuild = -1, texture = -1, steps = -1, look = -1, partsBuild = -1, stripsBuild = -1, inkBuild = -1, inkEdits = -1;
            internal Strip[] strips, ends; internal Rules.CutRun[] runs; internal int endsBuild = -1;
            internal GameObject inkRoot, inkHeld; internal ItemRigidbody copy;
            internal readonly List<Collider> parts = new List<Collider>(), copyParts = new List<Collider>();
            internal readonly List<Mesh> partMeshes = new List<Mesh>();
            internal readonly Dictionary<int, Mesh> tints = new Dictionary<int, Mesh>();
        }
        internal struct Face { internal Vector3 o, a, c, n; internal Vector2 lo, hi; internal float half, length, width, thick, radius; internal int view, side; internal bool pole; internal Rules.ShapeView shape; }
        internal struct Strip { internal WoodBox box; internal Quaternion turn, back; internal int end; }
        internal static int Count => records.Count;
        internal static IEnumerable<Rules.ShapeRecord> Records => records.Values;
        internal static bool Recorded(int id) => records.Count > 0 && records.ContainsKey(id);
        internal static int IdOf(ShipItem item) { var s = item ? item.GetComponent<SaveablePrefab>() : null; return s ? s.instanceId : 0; }
        internal static Rules.ShapeRecord Of(ShipItem item)
        {
            if (records.Count == 0 || !item) return null;
            return records.TryGetValue(IdOf(item), out var r) ? r : null;
        }
        internal static bool IsCut(ShipItem item) { var r = Of(item); return r != null && r.Cut; }
        internal static bool IsBent(ShipItem item) { var r = Of(item); return r != null && r.Bent; }
        internal static bool IsShaped(ShipItem item) { var r = Of(item); return r != null && r.Shaped; }
        internal static Rules.ShapeModel Kept(ShipItem item) { var r = Of(item); return r != null ? Ready(item, r).kept : null; }
        internal static bool Marked(ShipItem item) { var r = Of(item); return r != null && r.marks.Count > 0; }
        private static Built BuiltOf(int id) { if (!built.TryGetValue(id, out var b)) built[id] = b = new Built(); return b; }

        private static void Sizes(ShipItem item, out bool pole, out float length, out float width, out float thick, Rules.ShapeRecord r = null)
        {
            pole = WoodPoles.IsPole(item);
            if (pole) { length = Rules.PoleLengthOf(item.health); width = thick = WoodPoles.Diameter(item); }
            else { var s = WoodPlanks.Shape(item); length = Rules.PlankLength(s.length); width = Rules.PlankWidth(s); thick = Rules.PlankThick(s.thick); }
            if (r != null && r.exact > 0) length = r.exact;
        }
        private static Built Ready(ShipItem item, Rules.ShapeRecord r)
        {
            if (!r.Cut && item)
            {
                Sizes(item, out bool pole, out float l, out float w, out float t, r);
                if (r.pole != pole || r.length != l || r.width != w || r.thick != t)
                {
                    r.pole = pole; r.length = l; r.width = w; r.thick = t; r.edits++;
                    if (r.Bent && Rules.BendTrim(r, r.Placed ? Rules.BendU(Rules.ShapeCurveOf(r, true, Rules.BendPartChord), r.along, l) : r.along + l)) r.bendEdits++;
                }
            }
            return Ready(r, BuiltOf(r.id));
        }
        private static Built Ready(Rules.ShapeRecord r, Built b)
        {
            var t = Rules.ShapeTreeFor(b.tree, r);
            if (!ReferenceEquals(t, b.tree) || b.kept == null || b.keptAdded != t.added || b.keptChops != t.chops.Count)
            {
                b.tree = t; b.kept = Rules.ShapeTreeModel(t); b.keptAdded = t.added; b.keptChops = t.chops.Count; b.piecesKept = Rules.ShapeKeptPieces(b.kept); ClearTints(b);
            }
            if (b.shape == null || !ReferenceEquals(b.shapeFor, r) || b.shapeChops != r.chops.Count || b.shapeBends != r.bendEdits || b.keptL != r.length || b.keptW != r.width || b.keptT != r.thick || b.keptPole != r.pole) Seed(r, b);
            return b;
        }
        private static void Seed(Rules.ShapeRecord r, Built b)
        {
            b.shape = Rules.ShapeItemOf(b.kept); b.build = ++builds; b.shapeFor = r;
            b.shapeChops = r.chops.Count; b.shapeBends = r.bendEdits; b.keptL = r.length; b.keptW = r.width; b.keptT = r.thick; b.keptPole = r.pole;
            b.strips = null; b.runs = null; b.stripsBuild = -1; ClearTints(b);
        }
        internal static void Frame(ShipItem item, out Vector3 o, out Quaternion q)
        {
            if (WoodPlanks.IsPlank(item) && !WoodPlanks.Shape(item).end)
            {
                var filter = item.GetComponent<MeshFilter>();
                var b = filter && filter.sharedMesh ? filter.sharedMesh.bounds : new Bounds(new Vector3(Rules.PlankLength0 / 2, 0, -Rules.PlankThickness / 2), new Vector3(Rules.PlankLength0, Rules.PlankWidth0, Rules.PlankThickness));
                o = new Vector3(b.min.x, b.center.y, b.center.z); q = Repair; return;
            }
            var r = Of(item); bool flip = false; var origin = Vector3.zero;
            if (r != null && r.Cut) { var s = Ready(item, r).shape; flip = s.flip; origin = s.origin; }
            q = flip ? Turned : Quaternion.identity; o = -(q * origin);
        }
        internal static Rules.ShapeItem ShapeOf(ShipItem item) { var r = Of(item); return r != null ? Ready(item, r).shape : null; }
        internal static Pose PoseOf(ShipItem item, Vector3 o, Quaternion q, Rules.ShapeItem s)
        {
            var t = item.transform;
            return new Pose(t.TransformPoint(o + q * s.origin), t.rotation * q * (s.flip ? Turned : Quaternion.identity));
        }

        private static Face FaceFor(ShipItem item, Rules.ShapeRecord r, int view, int side)
        {
            Sizes(item, out bool pole, out float L, out float W, out float T, r);
            if (r != null && r.Cut) { pole = r.pole; L = r.length; W = r.width; T = r.thick; }
            view = Mathf.Clamp(view, 0, (pole ? Rules.ShapePoleViews : Rules.ShapePlankViews) - 1); side = side < 0 ? -1 : 1;
            var sv = Rules.ShapeViewOf(pole, view, L, W, T);
            Frame(item, out var o, out var q);
            var f = new Face { o = o + q * sv.o, a = q * sv.e1, c = q * sv.e2, n = q * sv.d, half = sv.half, thick = 2 * sv.half, view = view, side = side, pole = pole, radius = pole ? W / 2 : 0, shape = sv };
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
            if (r != null && r.Cut) { foreach (var face in Ready(item, r).shape.outer) foreach (var p in face.poly) { var u = sv.Of(p); lo = Vector2.Min(lo, u); hi = Vector2.Max(hi, u); } }
            else foreach (var p in sv.hull) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
            if (lo.x > hi.x) lo = hi = Vector2.zero;
            f.lo = lo; f.hi = hi; f.length = hi.x - lo.x; f.width = hi.y - lo.y;
            return f;
        }
        private static Face face; private static ShipItem faceFor; private static Rules.ShapeRecord faceRec;
        private static int faceView = -1, faceSide, faceEdits; private static float faceL, faceW, faceT; private static bool faceEnd;
        internal static Face FrameOf(ShipItem item, int view, int side)
        {
            var r = Of(item); Sizes(item, out _, out float L, out float W, out float T, r); bool end = WoodPlanks.EndMode(item); int edits = r != null ? r.edits : -1;
            if (!ReferenceEquals(item, faceFor) || !ReferenceEquals(r, faceRec) || view != faceView || side != faceSide || edits != faceEdits || L != faceL || W != faceW || T != faceT || end != faceEnd)
            {
                face = FaceFor(item, r, view, side);
                if (!ReferenceEquals(faceFor, item)) faceFor = item;
                if (!ReferenceEquals(faceRec, r)) faceRec = r;
                faceView = view; faceSide = side; faceEdits = edits; faceL = L; faceW = W; faceT = T; faceEnd = end;
            }
            return face;
        }
        internal static void Seen(ShipItem item, List<Vector3[]> polys, List<Vector3> normals)
        {
            polys.Clear(); normals.Clear();
            var r = Of(item);
            if (r != null && r.Cut) { foreach (var f in Ready(item, r).shape.outer) { polys.Add(f.poly); normals.Add(f.normal); } return; }
            Sizes(item, out bool pole, out float l, out float w, out float t);
            var s = Rules.ShapeSolidOf(new Rules.ShapeRecord { pole = pole, length = l, width = w, thick = t });
            polys.AddRange(s.faces); normals.AddRange(s.normals);
        }
        internal static float Surface(Face f, Vector2 q) => Rules.ShapeSurface(f.pole, 2 * f.radius, f.shape, f.view, f.side, q);
        internal static float Height(Rules.ShapeModel kept, Face f, Vector2 q)
        {
            if (kept == null) return Surface(f, q);
            float h = Rules.ShapeTop(kept, f.shape, f.side, q);
            return float.IsNaN(h) ? Surface(f, q) : h;
        }
        internal static Vector3 OnWood(Rules.ShapeModel kept, Face f, Vector2 q, float lift) => f.o + f.a * q.x + f.c * q.y + f.n * (Height(kept, f, q) + f.side * lift);
        internal static float Far(Rules.ShapeModel kept, Face f, Vector2 q)
        {
            float h = kept != null ? Rules.ShapeTop(kept, f.shape, -f.side, q) : float.NaN;
            return float.IsNaN(h) ? Rules.ShapeSurface(f.pole, 2 * f.radius, f.shape, f.view, -f.side, q) : h;
        }
        internal static Vector3 ToItem(ShipItem item, Vector3 solid) { Frame(item, out var o, out var q); return o + q * solid; }
        internal static Rules.ShapeModel CutModel(ShipItem item) { var r = Of(item); return r != null && r.Cut ? Ready(item, r).kept : null; }
        internal static bool Under(ShipItem item, Rules.ShapeModel kept, Ray ray, out Vector3 local, out Vector3 normal, out bool outer)
        {
            local = normal = Vector3.zero; outer = false;
            if (kept == null) return false;
            var t = item.transform; Frame(item, out var o, out var q); var back = Quaternion.Inverse(q);
            Vector3 from = back * (t.InverseTransformPoint(ray.origin) - o), dir = back * t.InverseTransformDirection(ray.direction);
            if (ReferenceEquals(underOf, kept) && (from - underFrom).sqrMagnitude < 1e-12f && (dir - underDir).sqrMagnitude < 1e-12f)
            { if (!underMet) return false; local = o + q * underAt; normal = underNormal; outer = underOuter; return true; }
            if (!ReferenceEquals(underOf, kept)) underOf = kept; underFrom = from; underDir = dir;
            underMet = Rules.ShapeRayWood(kept, from, dir, out float enter, out normal); underNormal = normal;
            if (!underMet) return false;
            var p = underAt = from + dir * enter; local = o + q * p;
            Rules.DrawFaceOf(kept.record.pole, normal, out int view, out int side);
            var sv = kept.views[view]; outer = underOuter = Mathf.Abs(sv.Height(p) - Rules.ShapeSurface(kept.record, sv, view, side, sv.Of(p))) < OuterGap;
            return true;
        }
        private const float OuterGap = 1e-4f;
        private static Rules.ShapeModel underOf; private static Vector3 underFrom, underDir, underAt, underNormal; private static bool underMet, underOuter;
        internal static Vector3 Local(Face f, Vector2 q, float lift) => f.o + f.a * q.x + f.c * q.y + f.n * (Surface(f, q) + f.side * lift);
        internal static void Ribbon(Face f, IList<Vector3> pts, int count, List<Vector3> v, List<Vector3> nor, List<int> tri)
        {
            if (count < 2) return;
            var normal = f.n * f.side; float half = Rules.CutInkWidth / 2; int start = v.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(count - 1, i + 1)], p = pts[i];
                var d = new Vector2(b.x - a.x, b.y - a.y); float l = d.magnitude;
                var perp = l > 1e-9f ? new Vector2(-d.y, d.x) * (half / l) : new Vector2(0, half);
                var at = f.o + f.a * p.x + f.c * p.y + f.n * (p.z + f.side * Rules.CutInkLift); var across = f.a * perp.x + f.c * perp.y;
                v.Add(at - across); v.Add(at + across);
                if (nor != null) { nor.Add(normal); nor.Add(normal); }
            }
            for (int i = 0; i + 1 < count; i++)
            {
                int a = start + 2 * i, b = a + 1, c = a + 2, e = a + 3;
                bool front = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), normal) >= 0;
                if (front) { tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(e); tri.Add(c); }
                else { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(e); }
            }
        }

        internal static float Length(ShipItem item) { var r = Of(item); if (r == null) return -1; if (!r.Cut) return r.exact > 0 ? r.exact : -1; var s = Ready(item, r).shape; return s.straightHi.z - s.straightLo.z; }
        internal static float Width(ShipItem item) { var r = Of(item); if (r == null || !r.Cut) return -1; var s = Ready(item, r).shape; return s.straightHi.x - s.straightLo.x; }
        internal static double Volume(ShipItem item) { var r = Of(item); return r != null && r.Cut ? Ready(item, r).shape.volume : -1; }
        internal static Vector2[] Section(ShipItem item) { var r = Of(item); return r != null && r.Shaped ? Ready(item, r).shape.section : null; }
        internal static WoodBox Box(ShipItem item)
        {
            var r = records.Count > 0 && (WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)) ? Of(item) : null;
            if (r != null && r.Shaped) { var s = Ready(item, r).shape; return new WoodBox { center = (s.lo + s.hi) / 2, size = s.hi - s.lo, found = true }; }
            var box = item ? item.GetComponent<BoxCollider>() : null;
            return box ? new WoodBox { center = box.center, size = box.size, found = true } : default;
        }
        internal static bool MassBox(ShipItem item, out Vector3 centre, out Vector3 size, out Quaternion turn) => Equivalent(item, false, out centre, out size, out turn);
        internal static bool FloatBox(ShipItem item, out Vector3 centre, out Vector3 size, out Quaternion turn)
        {
            centre = size = Vector3.zero; turn = Quaternion.identity;
            return records.Count > 0 && (WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)) && IsShaped(item) && Equivalent(item, true, out centre, out size, out turn);
        }
        internal static bool PoleCurve(ShipItem pole, float length, List<Vector3> into)
        {
            into.Clear(); var r = records.Count > 0 && WoodPoles.IsPole(pole) ? Of(pole) : null;
            return r != null && r.Bent && Rules.BendPolePoints(r, length, into);
        }
        internal static bool FloatCurve(ShipItem item, out Vector3[] points, out float[] shares, out Vector3 up)
        {
            points = null; shares = null; up = Vector3.up;
            var r = records.Count > 0 && (WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)) ? Of(item) : null;
            if (r == null || !r.Bent) return false;
            var s = Ready(item, r).shape; if (s.floats == null || s.floats.Length == 0) return false;
            points = s.floats; shares = s.floatShares; up = s.floatUp; return true;
        }
        private static bool Equivalent(ShipItem item, bool span, out Vector3 centre, out Vector3 size, out Quaternion turn)
        {
            turn = Quaternion.identity;
            var r = records.Count > 0 && (WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)) ? Of(item) : null;
            if (r != null && r.Shaped) { var s = Ready(item, r).shape; centre = s.massCentre; size = span ? s.floatSize : s.massSize; turn = s.massTurn; return true; }
            var box = item ? item.GetComponent<BoxCollider>() : null;
            centre = box ? box.center : Vector3.zero; size = box ? box.size : Vector3.zero;
            return box;
        }
        internal static bool Stub(ShipItem rod, ref Bounds bounds)
        {
            var r = Of(rod); if (r == null || !r.Shaped) return false;
            bounds = new Bounds(Ready(rod, r).shape.stub, Vector3.one * Rules.CutBoxSize); return true;
        }
        internal static bool TrueBox(ShipItem rod, ItemRigidbody copy, out Vector3 centre, out Vector3 size)
        {
            centre = size = Vector3.zero; var box = copy ? WoodFields.BoxCol(copy) : null;
            if (!box || records.Count == 0 || !(WoodPlanks.IsPlank(rod) || WoodPoles.IsPole(rod)) || !IsShaped(rod)) return false;
            centre = box.center; size = box.size; var t = Box(rod); box.center = t.center; box.size = t.size;
            return true;
        }
        internal static void KeepBox(ItemRigidbody copy, Vector3 centre, Vector3 size) { var box = copy ? WoodFields.BoxCol(copy) : null; if (box) { box.center = centre; box.size = size; } }
        internal static int Strips(ShipItem plank, out Strip[] strips, out Rules.CutRun[] runs)
        {
            strips = null; runs = null; var r = Of(plank); if (r == null || !r.Cut || r.pole) return 0;
            var b = Ready(plank, r);
            if (b.strips == null || b.stripsBuild != b.build)
            {
                var s = b.shape; var found = Rules.ShapeStraights(b.kept, s, out b.runs); float T = s.hi.y - s.lo.y, mid = (s.hi.y + s.lo.y) / 2;
                b.strips = new Strip[found.Length];
                for (int i = 0; i < found.Length; i++)
                {
                    Rules.CutStrip(found[i], T, out var c, out var q, out var size); c.y = mid; var back = Rules.CutBack(q);
                    b.strips[i] = new Strip { box = new WoodBox { center = back * c, size = size, found = true }, turn = q, back = back };
                }
                b.stripsBuild = b.build;
            }
            strips = b.strips; runs = b.runs; return strips.Length;
        }
        internal static int BentEnds(ShipItem item, out Strip[] ends)
        {
            ends = null; var r = Of(item); if (r == null || !r.Bent) return 0;
            var b = Ready(item, r);
            if (b.ends == null || b.endsBuild != b.build)
            {
                var c = b.shape.curve; float l = r.Cut ? -b.shape.straightLo.z : r.length, head = l, tail = 0;
                foreach (var k in r.bends)
                {
                    float s = Rules.BendOwn(c, r.along, k.from), e = Rules.BendOwn(c, r.along, k.End);
                    if (e <= 0 || s >= l) continue;
                    head = Mathf.Min(head, Mathf.Max(0, s)); tail = Mathf.Max(tail, Mathf.Min(l, e));
                }
                head = Mathf.Clamp(Mathf.Max(head, Rules.BendGrid), 0, l); tail = Mathf.Clamp(Mathf.Min(tail, l - Rules.BendGrid), 0, l);
                var q = c != null ? c.TurnAt(-l) : Quaternion.identity; var back = Quaternion.Inverse(q); float run = l - tail;
                var mid = Rules.BendPoint(c, tail) + q * new Vector3(0, 0, -run / 2);
                b.ends = r.Cut && !r.pole ? CutEnds(b, c, head, tail, l, q) : new[]
                {
                    new Strip { box = new WoodBox { center = new Vector3(0, 0, -head / 2), size = new Vector3(r.width, r.thick, head), found = true }, turn = Quaternion.identity, back = Quaternion.identity, end = 1 },
                    new Strip { box = new WoodBox { center = back * mid, size = new Vector3(r.width, r.thick, run), found = true }, turn = q, back = back, end = -1 },
                };
                b.endsBuild = b.build;
            }
            ends = b.ends; return ends.Length;
        }
        private static Strip[] CutEnds(Built b, Rules.ShapeCurve c, float head, float tail, float l, Quaternion q)
        {
            var s = b.shape; var found = Rules.BendEndStraights(Rules.ShapeStraights(b.kept, s, out _), head, tail, l);
            float thick = s.straightHi.y - s.straightLo.y, mid = (s.straightHi.y + s.straightLo.y) / 2;
            var q0 = c != null ? c.TurnAt(0) : Quaternion.identity; var far = new Vector3(0, 0, -l);
            Vector3 p0 = c != null ? c.Place(Vector3.zero) : Vector3.zero, pl = c != null ? c.Place(far) : far;
            var ends = new Strip[found.Length];
            for (int i = 0; i < found.Length; i++)
            {
                Rules.CutStrip(found[i].s, thick, out var centre, out var sq, out var size); centre.y = mid;
                bool atTail = found[i].tail; var turn = (atTail ? q : q0) * sq; var at = atTail ? pl + q * (centre - far) : p0 + q0 * centre; var back = Rules.CutBack(turn);
                ends[i] = new Strip { box = new WoodBox { center = back * at, size = size, found = true }, turn = turn, back = back, end = found[i].end };
            }
            return ends;
        }
        internal static void Unfit(ShipItem item) { var r = Of(item); if (r != null && r.exact > 0 && !r.Cut) r.exact = 0; }
        internal static float Slack(ShipItem item) { var r = Of(item); return r != null && r.Shaped ? Ready(item, r).shape.slack : 0; }
        internal static void Solid(ShipItem item, ref Rules.RidePiece p)
        {
            var r = Of(item); if (r == null || !r.Shaped) return;
            var s = Ready(item, r).shape; p.hulls = s.hulls; p.skin = s.skin; p.section = s.section;
        }
        internal static bool Parted(ShipItem item) => built.Count > 0 && built.TryGetValue(IdOf(item), out var b) && b.parts.Count > 0;
        internal static bool Aim(ShipItem plank, Ray eye, float near, out float enter, out Vector3 normal)
        {
            enter = near; normal = Vector3.zero; bool hit = false;
            if (!built.TryGetValue(IdOf(plank), out var b)) return false;
            foreach (var c in b.parts) if (c && c.Raycast(eye, out var h, enter)) { enter = h.distance; normal = h.normal; hit = true; }
            return hit;
        }

        internal static Mesh CutMesh(ShipItem plank, Rules.PlankShape s, int texture)
        {
            var r = Of(plank); if (r == null || !r.Shaped || r.pole) return null;
            var b = Ready(plank, r);
            if (b.mesh && b.meshBuild == b.build && b.texture == texture && b.look == s.look) return b.mesh;
            if (b.mesh) UnityEngine.Object.Destroy(b.mesh);
            b.mesh = Look(r, b, texture, s.look); b.meshBuild = b.build; b.texture = texture; b.look = s.look; b.steps = -1;
            return b.mesh;
        }
        internal static Mesh CutPoleMesh(ShipItem pole, int steps, int texture)
        {
            var r = Of(pole); if (r == null || !r.Shaped || !r.pole) return null;
            var b = Ready(pole, r);
            if (b.mesh && b.meshBuild == b.build && b.texture == texture && b.steps == steps) return b.mesh;
            if (b.mesh) UnityEngine.Object.Destroy(b.mesh);
            b.mesh = Look(r, b, texture, 0); b.meshBuild = b.build; b.texture = texture; b.steps = steps; b.look = -1;
            return b.mesh;
        }
        private static readonly List<Vector3> slab = new List<Vector3>(), slabAbove = new List<Vector3>(), slabBelow = new List<Vector3>(), bentPoly = new List<Vector3>();
        private static readonly List<Vector3[]> bentPieces = new List<Vector3[]>();
        private static void Split(List<Vector3> poly, float z, List<Vector3> above, List<Vector3> below)
        {
            above.Clear(); below.Clear(); int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = poly[i], c = poly[(i + 1) % n]; float da = a.z - z, dc = c.z - z;
                if (da >= 0) above.Add(a);
                if (da <= 0) below.Add(a);
                if (da > 0 && dc < 0 || da < 0 && dc > 0) { var x = a + (c - a) * (da / (da - dc)); above.Add(x); below.Add(x); }
            }
        }
        private static Mesh Look(Rules.ShapeRecord r, Built b, int texture, int look)
        {
            bool pole = r.pole; var s = b.shape;
            var map = pole ? null : WoodPlanks.MapFor(texture, look);
            if (pole && !Rules.PoleBoard(texture)) texture = 0;
            float L0 = Rules.PlankLength0, W0 = Rules.PlankWidth0, T = r.thick, W = r.width, R = r.width / 2, edge = Mathf.Min(T, W0), endGrain = Mathf.Min(T, L0);
            double step = pole ? Rules.PoleRingStep(texture) : L0;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector2 Uv(Vector3 p, int kind)
            {
                float u = -p.z;
                if (pole)
                {
                    if (kind == 2) return Rules.PoleUv(texture, p.y + R, (p.x / R + 1) / 2);
                    float a = Mathf.Atan2(p.y, p.x); if (a < 0) a += 2 * Mathf.PI;
                    return Rules.PoleUv(texture, Rules.PoleAlong(texture, u), 1 - Mathf.Abs(a / Mathf.PI - 1));
                }
                float across = (p.x + W / 2) * W0 / W, high = T / 2 - p.y;
                if (kind == 2) return map.Uv(high * endGrain / T, across);
                return map.Uv((float)Rules.Mirrored(u, L0), kind == 1 ? across : high * edge / T);
            }
            void Emit(List<Vector3> poly, int kind, Vector3 normal, bool smooth)
            {
                if (poly.Count < 3) return;
                if (s.curve != null) { EmitBent(poly, kind, normal, smooth); return; }
                int start = v.Count;
                foreach (var p in poly)
                {
                    v.Add(s.ToItem(p)); uv.Add(Uv(p, kind));
                    var radial = new Vector3(p.x, p.y, 0);
                    n.Add(smooth && radial.sqrMagnitude > 1e-12f ? Rules.ShapeTurnToItem(radial.normalized, s.flip) : normal);
                }
                for (int i = 1; i + 1 < poly.Count; i++)
                {
                    int i0 = start, i1 = start + i, i2 = start + i + 1;
                    if (Vector3.Dot(Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]), normal) >= 0) { tri.Add(i0); tri.Add(i1); tri.Add(i2); }
                    else { tri.Add(i0); tri.Add(i2); tri.Add(i1); }
                }
            }
            void EmitBent(List<Vector3> poly, int kind, Vector3 normal, bool smooth)
            {
                bentPoly.Clear(); foreach (var p in poly) bentPoly.Add(s.ToItem(p));
                bentPieces.Clear(); Rules.BendCut(s.curve, bentPoly, bentPieces);
                foreach (var piece in bentPieces)
                {
                    int start = v.Count; float mid = 0; foreach (var q in piece) mid += q.z; mid /= piece.Length;
                    var outward = s.curve.TurnAt(mid) * normal;
                    foreach (var q in piece)
                    {
                        var solid = Rules.ShapeFromItem(q, s.flip, s.origin); var radial = new Vector3(solid.x, solid.y, 0);
                        v.Add(s.curve.Place(q)); uv.Add(Uv(solid, kind));
                        n.Add(s.curve.TurnAt(q.z) * (smooth && radial.sqrMagnitude > 1e-12f ? Rules.ShapeTurnToItem(radial.normalized, s.flip) : normal));
                    }
                    for (int i = 1; i + 1 < piece.Length; i++)
                    {
                        int i0 = start, i1 = start + i, i2 = start + i + 1;
                        if (Vector3.Dot(Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]), outward) >= 0) { tri.Add(i0); tri.Add(i1); tri.Add(i2); }
                        else { tri.Add(i0); tri.Add(i2); tri.Add(i1); }
                    }
                }
            }
            foreach (var f in s.outer)
            {
                float ax = Mathf.Abs(f.normal.x), ay = Mathf.Abs(f.normal.y), az = Mathf.Abs(f.normal.z);
                int kind = pole ? (az >= .7f ? 2 : 0) : az >= ax && az >= ay ? 2 : ay >= ax ? 1 : 0;
                var normal = Rules.ShapeTurnToItem(f.normal, s.flip); bool smooth = pole && kind == 0 && !f.cut;
                slab.Clear(); slab.AddRange(f.poly);
                if (kind != 2)
                {
                    float lo = float.MaxValue, hi = float.MinValue; foreach (var p in f.poly) { lo = Mathf.Min(lo, -p.z); hi = Mathf.Max(hi, -p.z); }
                    for (double g = (Math.Floor(lo / step + 1e-6) + 1) * step; g < hi - 1e-6; g += step)
                    {
                        Split(slab, -(float)g, slabAbove, slabBelow);
                        Emit(slabAbove, kind, normal, smooth);
                        slab.Clear(); slab.AddRange(slabBelow);
                    }
                }
                Emit(slab, kind, normal, smooth);
            }
            var m = new Mesh { name = pole ? "wood pole cut" : "wood plank cut" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); if (texture > 0) m.SetUVs(1, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
        private static Mesh HullMesh(Rules.ShapePoly p, Rules.ShapeItem s)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            foreach (var f in p.faces)
            {
                int start = v.Count; foreach (var q in f) v.Add(s.partsInItem ? q : s.ToItem(q));
                for (int i = 1; i + 1 < f.Length; i++) { t.Add(start); t.Add(start + i); t.Add(start + i + 1); }
            }
            var m = new Mesh { name = PartName }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateNormals();
            return m;
        }

        internal static void Shape(ShipItem item)
        {
            if (!item) return;
            int id = IdOf(item); records.TryGetValue(id, out var r); built.TryGetValue(id, out var b);
            if (r == null) { if (b != null) { ClearParts(item, b); ClearInk(item, b); ClearTints(b); } return; }
            b = Ready(item, r);
            if (r.Shaped) Parts(item, b); else ClearParts(item, b);
            Ink(item, r, b);
        }
        private static void Parts(ShipItem item, Built b)
        {
            var copy = item.itemRigidbodyC; bool body = copy && copy.GetBody();
            bool same = b.partsBuild == b.build && b.parts.Count > 0 && b.parts[0];
            if (same && (!body || ReferenceEquals(b.copy, copy) && b.copyParts.Count == b.parts.Count && b.copyParts[0])) return;
            if (!same)
            {
                ClearParts(item, b);
                foreach (var p in b.shape.parts) AddPart(item, b, HullMesh(p, b.shape));
                b.partsBuild = b.build;
                Mark(item, item.GetComponent<BoxCollider>(), b.parts);
            }
            if (body && b.parts.Count > 0) CopyParts(copy, b);
        }
        private static void AddPart(ShipItem item, Built b, Mesh mesh)
        {
            b.partMeshes.Add(mesh);
            var g = new GameObject(PartName); g.transform.SetParent(item.transform, false); g.layer = item.gameObject.layer; g.tag = "ItemSubcollider";
            var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true; mc.isTrigger = true;
            b.parts.Add(mc);
        }
        private static void Mark(ShipItem item, Collider stub, List<Collider> parts)
        {
            if (!item) return;
            var look = item.GetComponent<RodLook>(); if (look) look.Parts(stub, parts);
        }
        private static void CopyParts(ItemRigidbody copy, Built b)
        {
            var list = WoodFields.Subcolliders(copy); if (list == null) WoodFields.Subcolliders(copy) = list = new List<Collider>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var c = list[i]; if (c && !c.name.StartsWith(PartName, StringComparison.Ordinal)) continue;
                if (c) { c.enabled = false; UnityEngine.Object.Destroy(c.gameObject); }
                list.RemoveAt(i);
            }
            b.copyParts.Clear();
            var owner = copy.GetShipItem(); bool held = owner && owner.held;
            foreach (var p in b.parts)
            {
                if (!p) continue;
                var g = new GameObject(PartName); g.transform.SetParent(copy.transform, false); g.layer = 2;
                var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = ((MeshCollider)p).sharedMesh; mc.convex = true; mc.isTrigger = held;
                list.Add(mc); b.copyParts.Add(mc);
            }
            b.copy = copy;
            var rb = copy.GetBody(); if (rb) { rb.ResetCenterOfMass(); rb.ResetInertiaTensor(); }
            GroupBody.Changed(owner);
        }
        private static void ClearParts(ShipItem item, Built b)
        {
            if (b.parts.Count == 0 && b.copyParts.Count == 0) return;
            foreach (var c in b.parts) if (c) { c.enabled = false; UnityEngine.Object.Destroy(c.gameObject); }
            var list = b.copy ? WoodFields.Subcolliders(b.copy) : null;
            foreach (var c in b.copyParts) { if (list != null) list.Remove(c); if (c) { c.enabled = false; UnityEngine.Object.Destroy(c.gameObject); } }
            foreach (var m in b.partMeshes) if (m) UnityEngine.Object.Destroy(m);
            b.parts.Clear(); b.copyParts.Clear(); b.partMeshes.Clear(); b.partsBuild = -1; b.copy = null;
            Mark(item, null, null);
            var rb = item && item.itemRigidbodyC ? item.itemRigidbodyC.GetBody() : null; if (rb) { rb.ResetCenterOfMass(); rb.ResetInertiaTensor(); }
            GroupBody.Changed(item);
        }
        private static void ClearInk(ShipItem item, Built b)
        {
            if (b.ink) UnityEngine.Object.Destroy(b.ink);
            b.ink = null; b.inkMats = null; b.inkBuild = b.inkEdits = -1;
            if (b.inkRoot) UnityEngine.Object.Destroy(b.inkRoot);
            if (b.inkHeld) UnityEngine.Object.Destroy(b.inkHeld);
            b.inkRoot = b.inkHeld = null;
            Tell(item, null);
        }
        private static void ClearTints(Built b)
        {
            if (b.tints.Count == 0) return;
            foreach (var m in b.tints.Values) if (m) UnityEngine.Object.Destroy(m);
            b.tints.Clear();
        }
        private static void Tell(ShipItem item, GameObject ink)
        {
            if (!item) return;
            var look = item.GetComponent<RodLook>(); if (look) look.Ink(ink);
        }
        private static void Ink(ShipItem item, Rules.ShapeRecord r, Built b)
        {
            bool end = WoodPlanks.EndMode(item); if (b.end != end) { b.end = end; b.inkBuild = -1; ClearTints(b); }
            var lines = MapChartTextureRenderer.instance ? MapChartTextureRenderer.instance.lineColors : null;
            if (r.marks.Count == 0 || r.Bent || lines == null || lines.Length < 2) { ClearInk(item, b); return; }
            if (!b.ink || b.inkBuild != b.build || b.inkEdits != r.edits)
            {
                var v = new List<Vector3>(); var nor = new List<Vector3>(); var byColour = new SortedDictionary<int, List<int>>(); var faces = new Dictionary<int, Face>(); int locked = r.Locked;
                for (int at = 0; at < r.marks.Count; at++)
                {
                    var m = r.marks[at]; if (m.ball) continue;
                    if (!byColour.TryGetValue(m.colour, out var tris)) byColour[m.colour] = tris = new List<int>();
                    int key = 2 * m.view + (m.side > 0 ? 1 : 0); if (!faces.TryGetValue(key, out var f)) faces[key] = f = FaceFor(item, r, m.view, m.side);
                    foreach (var run in Rules.ShapeInkRuns(b.kept, m, at < locked)) Ribbon(f, run, run.Length, v, nor, tris);
                }
                int used = 0; foreach (var kv in byColour) if (kv.Value.Count > 0) used++;
                if (used == 0) { ClearInk(item, b); return; }
                var mesh = new Mesh { name = InkName };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(nor); mesh.subMeshCount = used;
                var mats = new Material[used]; int k = 0;
                foreach (var kv in byColour) { if (kv.Value.Count == 0) continue; mesh.SetTriangles(kv.Value, k); mats[k] = lines[Mathf.Clamp(kv.Key, 1, lines.Length - 1)]; k++; }
                mesh.RecalculateBounds();
                if (b.ink) UnityEngine.Object.Destroy(b.ink);
                b.ink = mesh; b.inkMats = mats; b.inkBuild = b.build; b.inkEdits = r.edits;
            }
            b.inkRoot = InkObject(b.inkRoot, item.transform, b.ink, b.inkMats);
            var held = item.transform.Find(WoodPoles.HeldLookName);
            if (held) b.inkHeld = InkObject(b.inkHeld, held, b.ink, b.inkMats);
            Tell(item, b.inkRoot);
        }
        private static GameObject InkObject(GameObject o, Transform parent, Mesh mesh, Material[] mats)
        {
            if (!o)
            {
                o = new GameObject(InkName); o.transform.SetParent(parent, false); o.AddComponent<MeshFilter>();
                var mr = o.AddComponent<MeshRenderer>(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            o.layer = parent.gameObject.layer; o.GetComponent<MeshFilter>().sharedMesh = mesh; o.GetComponent<MeshRenderer>().sharedMaterials = mats;
            return o;
        }

        internal static int PieceAt(ShipItem item, GoPointer pointer)
        {
            var r = Of(item); if (r == null || r.marks.Count == 0 || r.Bent || !pointer || WoodFields.Hit == null) return -1;
            var hit = WoodFields.Hit(pointer); var c = hit.collider; if (!c) return -1;
            var t = item.transform; var ct = c.transform; if (ct != t && ct.parent != t) return -1;
            var b = Ready(item, r); var m = b.kept; if (b.piecesKept < 2) return -1;
            Frame(item, out var o, out var q); var back = Quaternion.Inverse(q); var eye = pointer.transform; var from = t.InverseTransformPoint(eye.position);
            int cell = Rules.ShapeTreeRay(b.tree, back * (from - o), back * (t.InverseTransformPoint(eye.position + eye.forward) - from), Rules.ShapeAimReach, out _);
            if (cell >= 0 && cell < m.cells.Count) return m.cells[cell].piece;
            var p = back * (t.InverseTransformPoint(hit.point) - o) - back * t.InverseTransformDirection(hit.normal) * Rules.ShapeAimDepth;
            return Rules.ShapePieceAt(m, p);
        }
        internal static void DrawTint(ShipItem item, int piece, Material material)
        {
            var r = Of(item); if (r == null || !material) return;
            var b = Ready(item, r); var mesh = TintOf(item, b, piece); if (!mesh) return;
            Graphics.DrawMesh(mesh, item.transform.localToWorldMatrix, material, item.gameObject.layer);
        }
        private static Mesh TintOf(ShipItem item, Built b, int piece)
        {
            var m = b.kept;
            if (b.tints.TryGetValue(piece, out var mesh) && mesh) return mesh;
            Frame(item, out var o, out var q);
            var v = new List<Vector3>(); var t = new List<int>();
            var goes = Rules.ShapeGoes(m, piece);
            foreach (var f in Rules.ShapeOuterFaces(m, c => c.kept && goes[c.piece]))
            {
                int start = v.Count; var lift = f.normal * Rules.ShapeTintLift; var normal = q * f.normal;
                foreach (var p in f.poly) v.Add(o + q * (p + lift));
                for (int i = 1; i + 1 < f.poly.Length; i++)
                {
                    int i0 = start, i1 = start + i, i2 = start + i + 1;
                    if (Vector3.Dot(Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]), normal) >= 0) { t.Add(i0); t.Add(i1); t.Add(i2); } else { t.Add(i0); t.Add(i2); t.Add(i1); }
                }
            }
            mesh = new Mesh { name = TintName }; if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); mesh.RecalculateNormals();
            b.tints[piece] = mesh;
            return mesh;
        }
        internal static string Chop(ShipItem item, int piece, out int leftovers)
        {
            leftovers = 0; var r = Of(item); if (r == null) return Rules.CutNoPath;
            var b = Ready(item, r);
            string reason = Rules.ShapeTreeChopApply(r, b.tree, b.kept, piece, out leftovers); if (reason != null) return reason;
            Ready(item, r);
            return null;
        }
        internal static string Refused(ShipItem item, int more)
        {
            var r = Of(item);
            if (r == null) return unread != null ? Rules.CutUnread : null;
            return r.marks.Count + more > Rules.CutMaxMarks ? Rules.CutNoRoom : null;
        }
        internal static Rules.ShapeRecord Ensure(ShipItem item)
        {
            var r = Of(item); if (r != null) return r;
            if (unread != null) { Notice.Show(Rules.CutUnread); return null; }
            int id = IdOf(item); if (id <= 0) return null;
            Sizes(item, out bool pole, out float l, out float w, out float t);
            r = new Rules.ShapeRecord { id = id, pole = pole, length = l, width = w, thick = t };
            records[id] = r; return r;
        }
        internal static bool AddMark(ShipItem item, int view, int side, int colour, Vector2[] path, bool deep = false, float floor = 0)
        {
            if (path == null || path.Length < 2 || colour < 1 || deep && !(Math.Abs(floor) <= Rules.CutMaxFar)) return false;
            foreach (var p in path) if (!(Math.Abs(p.x) <= Rules.CutMaxFar && Math.Abs(p.y) <= Rules.CutMaxFar)) return false;
            var r = Ensure(item); if (r == null || view < 0 || view >= r.Views) return false;
            if (r.marks.Count >= Rules.CutMaxMarks) { Notice.Show(Rules.CutNoRoom); return false; }
            r.marks.Add(new Rules.ShapeMark { view = view, side = side < 0 ? -1 : 1, colour = Mathf.Min(colour, Rules.CutInks), path = path, deep = deep, floor = deep ? floor : 0 }); r.edits++;
            Ink(item, r, Ready(item, r));
            return true;
        }
        internal static bool AddBall(ShipItem item, int view, int side, int colour, Vector3 centre, float radius)
        {
            if (!(radius > 0 && radius <= Rules.CutMaxFar) || colour < 1 || !(Math.Abs(centre.x) <= Rules.CutMaxFar && Math.Abs(centre.y) <= Rules.CutMaxFar && Math.Abs(centre.z) <= Rules.CutMaxFar)) return false;
            var r = Ensure(item); if (r == null || view < 0 || view >= r.Views) return false;
            if (r.marks.Count >= Rules.CutMaxMarks) { Notice.Show(Rules.CutNoRoom); return false; }
            r.marks.Add(new Rules.ShapeMark { ball = true, view = view, side = side < 0 ? -1 : 1, colour = Mathf.Min(colour, Rules.CutInks), centre = centre, radius = radius }); r.edits++;
            Ink(item, r, Ready(item, r));
            return true;
        }
        internal static int Erase(ShipItem item, int view, int side, Vector2 at, out bool locked)
        {
            locked = false; var r = Of(item); if (r == null) return 0;
            int n = Rules.ShapeErase(r, view, side, at, out locked);
            if (n == 0) return 0;
            if (!r.Shaped && r.marks.Count == 0)
            {
                records.Remove(r.id);
                if (built.TryGetValue(r.id, out var b)) { ClearInk(item, b); ClearTints(b); Free(b); built.Remove(r.id); }
            }
            else Ink(item, r, Ready(item, r));
            return n;
        }

        internal static bool Unread => unread != null;
        internal static Rules.ShapeCurve CurveOf(ShipItem item) { var r = Of(item); return r != null && r.Bent ? Ready(item, r).shape.curve : null; }
        internal static bool BendsChanged(Rules.ShapeRecord r)
        {
            r.bendEdits++;
            if (r.marks.Count > 0 || r.chops.Count > 0 || r.bends.Count > 0 || r.Placed) return false;
            records.Remove(r.id); return true;
        }
        private static readonly List<Vector3> bandA = new List<Vector3>(), bandB = new List<Vector3>(), bandC = new List<Vector3>(), bandD = new List<Vector3>();
        internal static void Band(ShipItem item, float a0, float a1, float lift, List<Vector3> v, List<int> tri)
        {
            var r = Of(item); var s = r != null && r.Shaped ? Ready(item, r).shape : null; var curve = s?.curve;
            if (s != null) { foreach (var f in s.outer) { bandA.Clear(); foreach (var q in f.poly) bandA.Add(s.ToItem(q)); BandFace(curve, Rules.ShapeTurnToItem(f.normal, s.flip), a0, a1, lift, v, tri); } return; }
            Sizes(item, out bool pole, out float l, out float w, out float t);
            var solid = Rules.ShapeSolidOf(new Rules.ShapeRecord { pole = pole, length = l, width = w, thick = t });
            for (int k = 0; k < solid.faces.Count; k++) { bandA.Clear(); bandA.AddRange(solid.faces[k]); BandFace(null, solid.normals[k], a0, a1, lift, v, tri); }
        }
        private static void BandFace(Rules.ShapeCurve curve, Vector3 normal, float a0, float a1, float lift, List<Vector3> v, List<int> tri)
        {
            Split(bandA, -a0, bandB, bandC); Split(bandC, -a1, bandD, bandB);
            if (bandD.Count < 3) return;
            if (curve == null) { BandPiece(bandD, normal, normal * lift, v, tri); return; }
            bentPieces.Clear(); Rules.BendCut(curve, bandD, bentPieces);
            foreach (var piece in bentPieces)
            {
                float mid = 0; foreach (var q in piece) mid += q.z; mid /= piece.Length;
                var n = curve.TurnAt(mid) * normal; bandB.Clear(); foreach (var q in piece) bandB.Add(curve.Place(q));
                BandPiece(bandB, n, n * lift, v, tri);
            }
        }
        private static void BandPiece(List<Vector3> poly, Vector3 normal, Vector3 lift, List<Vector3> v, List<int> tri)
        {
            int start = v.Count; foreach (var q in poly) v.Add(q + lift);
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                int i0 = start, i1 = start + i, i2 = start + i + 1;
                if (Vector3.Dot(Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]), normal) >= 0) { tri.Add(i0); tri.Add(i1); tri.Add(i2); } else { tri.Add(i0); tri.Add(i2); tri.Add(i1); }
            }
        }

        internal static void Reset()
        {
            foreach (var b in built.Values) Free(b);
            built.Clear(); records.Clear(); unread = null; WoodShape.Forget();
        }
        private static void Free(Built b)
        {
            if (b.mesh) UnityEngine.Object.Destroy(b.mesh);
            if (b.ink) UnityEngine.Object.Destroy(b.ink);
            foreach (var m in b.partMeshes) if (m) UnityEngine.Object.Destroy(m);
            ClearTints(b);
            b.mesh = b.ink = null; b.partMeshes.Clear();
        }
        internal static void Gone(ShipItem item)
        {
            if (built.Count == 0 || ReferenceEquals(item, null)) return;
            var save = item.GetComponent<SaveablePrefab>(); if (!save) return;
            if (built.TryGetValue(save.instanceId, out var b)) { Free(b); built.Remove(save.instanceId); }
        }
        internal static void Removed(ShipItem item)
        {
            if (records.Count == 0 || !item || GameState.currentlyLoading) return;
            var save = item.GetComponent<SaveablePrefab>(); if (!save) return;
            int parent = save.GetParentObject(); if (parent == -2 || parent == -3) return;
            records.Remove(save.instanceId);
        }
        internal static void Save()
        {
            var data = GameState.modData; if (data == null) return;
            if (Uninstall.Prepared) { data.Remove(Key); return; }
            if (records.Count == 0) { if (unread != null) data[Key] = unread; else data.Remove(Key); return; }
            try { data[Key] = Rules.ShapeWrite(records.Values); }
            catch (Exception e) { Plugin.Log?.LogError("The cut planks and poles could not be written; the save keeps their records as last saved. " + e); }
        }
        internal static void Apply(ShipItem rod)
        {
            try { if (WoodPoles.IsPole(rod)) WoodPoles.ApplyLength(rod); else WoodPlanks.ApplyLook(rod); }
            catch (Exception e) { Plugin.Log?.LogError("Wood piece " + IdOf(rod) + " could not be shaped at its load; its saved marks and cuts are kept. " + e); }
        }
        internal static void Load()
        {
            records.Clear(); unread = null; WoodShape.Forget();
            var data = GameState.modData; if (data == null || !data.TryGetValue(Key, out string text)) return;
            try
            {
                var read = Rules.ShapeRead(text, out bool older); foreach (var kv in read) records[kv.Key] = kv.Value;
                if (older) Plugin.Log?.LogWarning("The cut planks and poles were saved by an older build; they load whole, their marks dropped.");
            }
            catch (Exception e)
            {
                records.Clear(); unread = text;
                Plugin.Log?.LogError("The cut planks and poles could not be read; they load whole and the save keeps their records. " + (e is InvalidDataException ? e.Message : e.ToString()));
                return;
            }
            int planks = 0, poles = 0;
            foreach (var p in WoodPlanks.Live) if (p && records.ContainsKey(IdOf(p))) { Apply(p); planks++; }
            foreach (var p in WoodPoles.Live) if (p && records.ContainsKey(IdOf(p))) { Apply(p); poles++; }
            if (records.Count > 0) Plugin.Log?.LogInfo("Wood cuts and marks loaded: " + records.Count + " record(s), " + planks + " plank(s) and " + poles + " pole(s) shaped now, the rest when their ship's items load.");
        }
    }

    internal struct WoodFace
    {
        private readonly int v, s;
        internal int view => v;
        internal int side => s < 0 ? -1 : 1;
        internal WoodFace(int view, int side) { v = view; s = side < 0 ? -1 : 1; }
        internal bool Same(WoodFace o) => o.view == view && o.side == side;
        internal static WoodFace Along(ShipItem item, Vector3 worldDir)
        {
            WoodCuts.Frame(item, out _, out var q);
            Rules.DrawFaceOf(WoodPoles.IsPole(item), Quaternion.Inverse(q) * item.transform.InverseTransformDirection(worldDir), out int view, out int side);
            return new WoodFace(view, side);
        }
        internal static bool Hit(ShipItem item, GoPointer pointer, out WoodFace face, out Vector3 point)
        {
            face = default; point = default;
            if (!item || !pointer || WoodFields.Hit == null) return false;
            var hit = WoodFields.Hit(pointer); var c = hit.collider; if (!c) return false;
            var t = item.transform; var ct = c.transform; if (ct != t && ct.parent != t) return false;
            WoodCuts.Frame(item, out var o, out var q); var back = Quaternion.Inverse(q);
            Vector3 n = back * t.InverseTransformDirection(hit.normal), p = back * (t.InverseTransformPoint(hit.point) - o);
            if (WoodPoles.IsPole(item) && n.z * n.z < n.x * n.x + n.y * n.y && p.x * p.x + p.y * p.y > 1e-10f) n = new Vector3(p.x, p.y, 0);
            Rules.DrawFaceOf(WoodPoles.IsPole(item), n, out int view, out int side);
            face = new WoodFace(view, side); point = hit.point;
            return true;
        }
    }

    internal static class ViewInput
    {
        internal static bool TestOn; internal static Vector3 TestMouse; internal static bool TestLeft, TestRight, TestMiddle, TestActivate, TestEscape, TestTurn; internal static float TestScroll;
        private const float TestAxis = .1f;
        private static bool stickTurning;
        internal static Vector3 Mouse { get; private set; }
        internal static Vector3 LastMouse { get; private set; }
        internal static bool Left { get; private set; }
        internal static bool Right { get; private set; }
        internal static bool Middle { get; private set; }
        internal static bool LeftDown { get; private set; }
        internal static bool LeftUp { get; private set; }
        internal static bool RightDown { get; private set; }
        internal static bool Activate { get; private set; }
        internal static float Scroll { get; private set; }
        internal static float Horizontal { get; private set; }
        internal static float Vertical { get; private set; }
        internal static bool Turn { get; private set; }
        internal static float TurnX { get; private set; }
        internal static float TurnY { get; private set; }
        private static bool leftWas, rightWas, holdLeft, holdRight;
        private static bool LeftNow() => TestOn ? TestLeft : Input.GetMouseButton(0) || GameInput.GetKey(InputName.PickUp);
        private static bool RightNow() => TestOn ? TestRight : Input.GetMouseButton(1);
        internal static void Begin()
        {
            leftWas = holdLeft = LeftNow(); rightWas = holdRight = RightNow();
            Mouse = LastMouse = TestOn ? TestMouse : Input.mousePosition;
            Left = Right = Middle = LeftDown = LeftUp = RightDown = Activate = Turn = stickTurning = false; TurnX = TurnY = 0;
        }
        internal static void Read()
        {
            LastMouse = Mouse; Mouse = TestOn ? TestMouse : Input.mousePosition;
            bool left = LeftNow(), right = RightNow(), heldL = holdLeft, heldR = holdRight;
            if (!left) holdLeft = false;
            if (!right) holdRight = false;
            Left = left && !heldL; Right = right && !heldR; Middle = TestOn ? TestMiddle : Input.GetMouseButton(2);
            LeftDown = left && !leftWas; LeftUp = !left && leftWas && !heldL; RightDown = right && !rightWas && !heldR;
            leftWas = left; rightWas = right;
            Activate = TestOn ? Take(ref TestActivate) : GameInput.GetKeyDown(InputName.Activate) && !right && !Input.GetMouseButtonDown(1);
            Scroll = TestOn ? Take(ref TestScroll) : GameInput.GetScrollAxis();
            Horizontal = TestOn ? 0 : GameInput.GetPrimaryHorizontal(); Vertical = TestOn ? 0 : GameInput.GetPrimaryVertical();
            float sx = TestOn ? 0 : GameInput.GetSecondaryHorizontal(), sy = TestOn ? 0 : GameInput.GetSecondaryVertical();
            stickTurning = Rules.DrawStickTurns(stickTurning, Mathf.Abs(sx) + Mathf.Abs(sy));
            Turn = TestOn ? TestTurn : GameInput.GetKey(InputName.RotateH) || stickTurning;
            TurnX = TestOn ? (Mouse.x - LastMouse.x) * TestAxis : sx + Input.GetAxis("Mouse X"); TurnY = TestOn ? (Mouse.y - LastMouse.y) * TestAxis : sy + Input.GetAxis("Mouse Y");
        }
        internal static bool Escape() => TestOn ? Take(ref TestEscape) : Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F10) || Input.GetKeyDown(KeyCode.JoystickButton6);
        private static bool Take(ref bool flag) { bool was = flag; flag = false; return was; }
        private static float Take(ref float value) { float was = value; value = 0; return was; }
    }

    internal interface IDrawMode
    {
        int Step { get; }
        void Reset();
        Vector2 Aim(Vector2 raw);
        void Track(Vector2 at);
        Vector2[] Click(Vector2 at);
        bool Preview(List<Vector2> into, Vector2 at);
        bool Ruler(out Vector2 from);
    }
    internal static class DrawAids
    {
        internal static float Angle, Reach; internal static Rules.DrawTargets Targets;
        internal static bool None(Vector2 a, Vector2 b) => (b - a).sqrMagnitude <= DrawView.NoLength;
        internal static Vector2 Free(Vector2 raw) => Targets != null && Rules.DrawSnap(Targets, raw, Reach, out var at) ? at : raw;
        internal static Vector2 From(Vector2 from, Vector2 raw)
        {
            if (!Rules.DrawAngle(from, raw, Angle, out var at, out var dir)) return Free(raw);
            return Targets != null && Rules.DrawSnapOnLine(Targets, from, dir, at, Reach, out var on) ? on : at;
        }
        internal static Vector2 Round(Vector2 centre, float radius, Vector2 raw)
        {
            var d = raw - centre; if (d.sqrMagnitude < 1e-18f) return raw;
            var on = centre + d * (radius / d.magnitude);
            return Targets != null && Rules.DrawSnapOnCircle(Targets, centre, radius, on, Reach, out var at) ? at : on;
        }
    }
    internal sealed class LineMode : IDrawMode
    {
        private Vector2 start; private int step;
        public int Step => step;
        public void Reset() => step = 0;
        public Vector2 Aim(Vector2 raw) => step == 0 ? DrawAids.Free(raw) : DrawAids.From(start, raw);
        public void Track(Vector2 at) { }
        public Vector2[] Click(Vector2 at)
        {
            if (step == 0) { start = at; step = 1; return null; }
            step = 0; return DrawAids.None(start, at) ? null : new[] { start, at };
        }
        public bool Preview(List<Vector2> into, Vector2 at) { if (step == 0) return false; into.Add(start); into.Add(at); return true; }
        public bool Ruler(out Vector2 from) { from = start; return step == 1; }
        internal Vector2 Start => start;
    }
    internal sealed class CurveMode : IDrawMode
    {
        private Vector2 start, end; private int step; private readonly List<Vector2> arc = new List<Vector2>(Rules.DrawArcPerTurn + 2);
        public int Step => step;
        public void Reset() => step = 0;
        public Vector2 Aim(Vector2 raw) => step == 1 ? DrawAids.From(start, raw) : DrawAids.Free(raw);
        public void Track(Vector2 at) { }
        public Vector2[] Click(Vector2 at)
        {
            if (step == 0) { start = at; step = 1; return null; }
            if (step == 1) { end = at; step = 2; return null; }
            step = 0; if (DrawAids.None(start, end)) return null;
            arc.Clear(); Rules.DrawArcInto(start, end, at, arc); return arc.ToArray();
        }
        public bool Preview(List<Vector2> into, Vector2 at)
        {
            if (step == 1) { into.Add(start); into.Add(at); return true; }
            if (step == 2) { Rules.DrawArcInto(start, end, at, into); return true; }
            return false;
        }
        public bool Ruler(out Vector2 from) { from = start; return step == 1; }
    }
    internal sealed class CompassMode : IDrawMode
    {
        private Vector2 centre, rim, last; private float radius; private double sweep; private int step; private readonly List<Vector2> arc = new List<Vector2>(Rules.DrawArcPerTurn + 2);
        public int Step => step;
        internal double Sweep => sweep;
        public void Reset() { step = 0; sweep = 0; }
        public Vector2 Aim(Vector2 raw) => step == 0 ? DrawAids.Free(raw) : step == 1 ? DrawAids.From(centre, raw) : DrawAids.Round(centre, radius, raw);
        public void Track(Vector2 at) { if (step == 2) { sweep = Rules.DrawTurn(sweep, centre, last, at); last = at; } }
        public Vector2[] Click(Vector2 at)
        {
            if (step == 0) { centre = at; step = 1; return null; }
            if (step == 1)
            {
                if (DrawAids.None(centre, at)) { step = 0; return null; }
                rim = last = at; radius = (at - centre).magnitude; sweep = 0; step = 2; return null;
            }
            Track(at); step = 0; if (Math.Abs(sweep) < 1e-6) return null;
            arc.Clear(); Rules.DrawCompassInto(centre, rim, sweep, arc); return arc.ToArray();
        }
        public bool Preview(List<Vector2> into, Vector2 at)
        {
            if (step != 2) return false;
            Rules.DrawCompassInto(centre, rim, Rules.DrawTurn(sweep, centre, last, at), into); return into.Count > 1;
        }
        public bool Ruler(out Vector2 from) { from = centre; return step >= 1; }
    }
    internal sealed class FreehandMode : IDrawMode
    {
        private readonly Vector2[] stroke = new Vector2[Rules.CutMaxPoints]; private int count; private bool armed, stroking; private Vector2 downAt; private Vector3 downMouse;
        public int Step => armed || stroking ? 1 : 0;
        internal int Points => stroking ? count : 0;
        public void Reset() { armed = stroking = false; count = 0; }
        public Vector2 Aim(Vector2 raw) => raw;
        public void Track(Vector2 at) { }
        public Vector2[] Click(Vector2 at) => null;
        internal void Arm(Vector2 at, Vector3 mouse) { armed = true; stroking = false; count = 0; downAt = at; downMouse = mouse; }
        internal void Drag(Vector2 at, bool onFace, Vector3 mouse)
        {
            if (armed && !stroking && (mouse - downMouse).magnitude > Rules.CutStrokeStart) { stroking = true; count = 0; stroke[count++] = downAt; }
            if (stroking && onFace && count < stroke.Length - 1 && (at - stroke[count - 1]).magnitude >= DrawView.StrokeStep) stroke[count++] = at;
        }
        internal Vector2[] Finish()
        {
            bool was = stroking; int n = count; armed = stroking = false; count = 0;
            if (!was || n < 2) return null;
            var path = new Vector2[n]; Array.Copy(stroke, path, n);
            var kept = Rules.CutSimplify(path, Rules.CutStrokeTolerance);
            return kept.Length >= 2 ? kept : null;
        }
        public bool Preview(List<Vector2> into, Vector2 at) { if (!stroking) return false; for (int i = 0; i < count; i++) into.Add(stroke[i]); into.Add(at); return true; }
        public bool Ruler(out Vector2 from) { from = default; return false; }
        internal bool Stroking => stroking;
        internal Vector2 Last => count > 0 ? stroke[count - 1] : downAt;
        internal Vector2[] FinishAt(Vector2 at) { if (stroking && count < stroke.Length) stroke[count++] = at; return Finish(); }
        internal void Continue(Vector2 at) { armed = stroking = true; count = 0; downAt = at; stroke[count++] = at; }
    }
    internal sealed class BallMode : IDrawMode
    {
        private Vector2 centre; private float radius; private int step; private bool done;
        public int Step => step;
        internal Vector2 Centre => centre;
        internal float Radius => radius;
        public void Reset() { step = 0; done = false; }
        public Vector2 Aim(Vector2 raw) => step == 0 ? DrawAids.Free(raw) : DrawAids.From(centre, raw);
        public void Track(Vector2 at) { }
        public Vector2[] Click(Vector2 at)
        {
            done = false;
            if (step == 0) { centre = at; step = 1; return null; }
            step = 0; if (DrawAids.None(centre, at)) return null;
            radius = (at - centre).magnitude; done = true; return null;
        }
        internal bool Take() { bool was = done; done = false; return was; }
        public bool Preview(List<Vector2> into, Vector2 at) => false;
        public bool Ruler(out Vector2 from) { from = centre; return step == 1; }
    }

    internal static class DrawPanel
    {
        internal const float MenuDepth = 2.53f, Edge = .04f, Pitch = 1.4f, Gap = .6f, Pad = .5f, ListPad = .3f, InsetX = .12f, InsetY = .16f, Thin = .002f, TagGap = .3f, TagTilt = .3f;
        internal const int Outside = -1, OnBoard = 0, ModeButton = 1, AngleButton = 2, SnapBox = 3, DepthSlider = 4, ModeEntry = 100, AngleEntry = 200, Rows = 4;
        internal const int Nothing = 0, Toggled = 1, ModeChosen = 2, AngleChosen = 3, SnapToggled = 4, ListClosed = 5, DepthSet = 6;
        internal static int Mode, AngleIndex, Depth; internal static bool Snap = true;
        internal static int DepthSteps { get; private set; } = -1;
        internal static int Open { get; private set; }
        internal static Rect Seen { get; private set; }
        internal static Transform Root => root;
        internal static float Angle => Rules.DrawAngleSteps[Mathf.Clamp(AngleIndex, 0, Rules.DrawAngleSteps.Length - 1)];
        internal static Rect PanelRect => boardRect;
        internal static Rect ModeRect => buttons[0];
        internal static Rect AngleRect => buttons[1];
        internal static Rect SnapRect => buttons[2];
        internal static Rect DepthRect => buttons[3];
        internal static Rect BarsRect => barsRect;
        internal static Transform Tag => tagRoot;
        internal static string TagText => tagText ? tagText.text : null;
        internal static TextAnchor TagAnchor => tagText ? tagText.anchor : TextAnchor.MiddleLeft;
        internal static Rect EntryRect(int list, int i) => list == ModeButton ? modeRects[i] : angleRects[i];
        internal static Rect ListRect(int list) => list == ModeButton ? modeListRect : angleListRect;
        internal static Rect LabelRect(int row) => labelRects[row];
        internal static string Value(int row) { var t = row == 0 ? modeText : row == 1 ? angleText : row == 2 ? snapText : depthText; return t ? t.text : null; }
        internal static string Bars => depthBars ? depthBars.text : null;
        private static Transform root, modeList, angleList, tagRoot; private static TextMesh modeText, angleText, snapText, depthBars, depthText, tagText; private static bool failed;
        private static Rect boardRect, modeListRect, angleListRect, barsRect; private static readonly Rect[] buttons = new Rect[Rows], labelRects = new Rect[Rows];
        private static Rect[] modeRects, angleRects; private static readonly GameObject[] rows = new GameObject[Rows]; private static string[] barTexts; private static float tagLift; private static int tagCm = -1, shownDepth = -1;

        private static bool InButton(Transform t, Transform top) { for (var q = t; q && q != top; q = q.parent) if (q.GetComponent<GoPointerButton>()) return true; return false; }
        private static Transform Copy(Component source, Transform parent, Quaternion back, int layer, string name)
        {
            var go = UnityEngine.Object.Instantiate(source.gameObject, parent); go.name = name;
            foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(b);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            go.SetActive(true);
            var tr = go.transform; tr.localPosition = Vector3.zero; tr.localRotation = back * source.transform.rotation; tr.localScale = source.transform.lossyScale;
            return tr;
        }
        private static Vector3 Corner(Transform frame, Renderer r, int i, out bool any)
        {
            var f = r.GetComponent<MeshFilter>(); var mesh = f ? f.sharedMesh : null; var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            if (mesh) { var b = mesh.bounds; any = true; return frame.InverseTransformPoint(r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, sign))); }
            var w = r.bounds; any = w.size != Vector3.zero; return frame.InverseTransformPoint(w.center + Vector3.Scale(w.extents, sign));
        }
        private static Rect RectOf(Transform frame, Transform t)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
                for (int i = 0; i < 8; i++)
                {
                    var c = Corner(frame, r, i, out bool any); if (!any) break;
                    x0 = Math.Min(x0, c.x); x1 = Math.Max(x1, c.x); y0 = Math.Min(y0, c.y); y1 = Math.Max(y1, c.y);
                }
            return x0 > x1 ? new Rect(0, 0, 0, 0) : Rect.MinMaxRect(x0, y0, x1, y1);
        }
        private static float DepthOf(Transform frame, Transform t, bool front)
        {
            float z = front ? float.MaxValue : float.MinValue;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
                for (int i = 0; i < 8; i++)
                {
                    float c = Corner(frame, r, i, out bool any).z; if (!any) break;
                    z = front ? Math.Min(z, c) : Math.Max(z, c);
                }
            return z == float.MaxValue || z == float.MinValue ? 0 : z;
        }
        private static void Move(Transform frame, Transform t, Vector2 centre, float z)
        {
            var r = RectOf(frame, t); var p = t.localPosition;
            t.localPosition = new Vector3(p.x + centre.x - r.center.x, p.y + centre.y - r.center.y, z);
        }
        private static void Fit(Transform frame, Transform board, Rect inner, float insetX, float insetY, float z, bool back, bool flat)
        {
            var have = RectOf(frame, board); var s = board.localScale; float wantW = inner.width / (1 - 2 * insetX), wantH = inner.height / (1 - 2 * insetY), deep = DepthOf(frame, board, false) - DepthOf(frame, board, true);
            for (int a = 0; a < 3; a++)
            {
                var axis = board.localRotation * (a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward);
                if (Mathf.Abs(axis.x) > .9f) s[a] *= wantW / Mathf.Max(have.width, 1e-6f);
                else if (Mathf.Abs(axis.y) > .9f) s[a] *= wantH / Mathf.Max(have.height, 1e-6f);
                else if (flat) s[a] *= Thin / Mathf.Max(deep, 1e-6f);
            }
            board.localScale = s;
            var now = RectOf(frame, board); var p = board.localPosition;
            board.localPosition = new Vector3(p.x + inner.center.x - now.center.x, p.y + inner.center.y - now.center.y, p.z);
            float at = DepthOf(frame, board, !back); p = board.localPosition; board.localPosition = new Vector3(p.x, p.y, p.z + z - at);
        }
        internal static bool Build(Camera cam, int layer)
        {
            if (root) return true;
            if (failed || !cam) return false;
            GameObject hold = null;
            try
            {
                StartMenu menu = null; foreach (var x in Resources.FindObjectsOfTypeAll<StartMenu>()) if (x && x.gameObject.scene.IsValid()) { menu = x; break; }
                var settings = menu ? Fields.Get<GameObject>(menu, "settingsUI") : null; if (!settings) throw new InvalidOperationException("no settings menu");
                GPButtonResolutionUI drop = null; foreach (var x in settings.GetComponentsInChildren<GPButtonResolutionUI>(true)) if (x.openList && x.text) { drop = x; break; }
                GPButtonScreenResolution entry = null; foreach (var x in settings.GetComponentsInChildren<GPButtonScreenResolution>(true)) if (!x.maxResolution && x.text) { entry = x; break; }
                GPButtonSettingsCheckbo box = null; foreach (var x in settings.GetComponentsInChildren<GPButtonSettingsCheckbo>(true)) if (x.text && x.text.transform.IsChildOf(x.transform)) { box = x; break; }
                TextMesh label = null; foreach (var x in settings.GetComponentsInChildren<TextMesh>(true)) if (x.text.Contains("mute sound") && !InButton(x.transform, settings.transform)) { label = x; break; }
                GPButtonSliderVolume slide = null; foreach (var x in settings.GetComponentsInChildren<GPButtonSliderVolume>(true)) if (x.text && x.text.transform.IsChildOf(x.transform) && (slide == null || x.extraText && !slide.extraText)) slide = x;
                var bg = settings.transform.Find("bg"); if (!bg) bg = settings.transform.Find("_panel mid/bg"); var paper = bg ? bg.GetComponent<MeshRenderer>() : null;
                if (!drop || !entry || !box || !label || !paper || !slide) throw new InvalidOperationException("the settings menu's list button, list entry, checkbox, slider, label or board not found");
                var back = Quaternion.Inverse(menu.transform.rotation);
                hold = new GameObject("wood draw panel hold"); hold.SetActive(false);
                var r = new GameObject("wood draw panel").transform; r.SetParent(hold.transform, false);
                var board = Copy(paper, r, back, layer, "board");
                var labels = new Transform[Rows]; var names = new[] { Rules.DrawModeLabel, Rules.DrawAngleLabel, Rules.DrawSnapLabel, Rules.DrawDepthLabel };
                for (int i = 0; i < Rows; i++)
                {
                    labels[i] = Copy(label, r, back, layer, "label " + i); var tm = labels[i].GetComponent<TextMesh>();
                    tm.text = names[i]; tm.anchor = TextAnchor.MiddleRight; tm.alignment = TextAlignment.Right;
                }
                var mode = Copy(drop, r, back, layer, "draw mode"); var angle = Copy(drop, r, back, layer, "angle step"); var snap = Copy(box, r, back, layer, "edge snap");
                modeText = mode.GetComponentInChildren<TextMesh>(true); angleText = angle.GetComponentInChildren<TextMesh>(true); snapText = snap.GetComponentInChildren<TextMesh>(true);
                var depthRow = new GameObject("cut depth row").transform; depthRow.SetParent(r, false);
                var depth = Copy(slide, depthRow, back, layer, "cut depth"); depthBars = depth.GetComponentInChildren<TextMesh>(true);
                var value = Copy(slide.extraText ? (Component)slide.extraText : label, depthRow, back, layer, "cut depth value"); depthText = value.GetComponentInChildren<TextMesh>(true);
                if (!depthBars || !depthText) throw new InvalidOperationException("the slider's bars or value text not found in the copy");
                string bar = !string.IsNullOrEmpty(slide.bar) ? slide.bar : depthBars.text; if (string.IsNullOrEmpty(bar)) bar = "|";
                barTexts = new string[Rules.DrawDepthBars + 1]; for (int i = 0; i <= Rules.DrawDepthBars; i++) barTexts[i] = new string(bar[0], i);
                depthText.anchor = TextAnchor.MiddleLeft; depthText.alignment = TextAlignment.Left;
                var tagHold = new GameObject("wood draw depth tag").transform; tagHold.SetParent(hold.transform, false);
                tagText = Copy(label, tagHold, back, layer, "depth tag").GetComponent<TextMesh>(); tagText.anchor = TextAnchor.MiddleLeft; tagText.alignment = TextAlignment.Left; tagCm = -1;
                modeList = new GameObject("draw mode list").transform; modeList.SetParent(r, false); angleList = new GameObject("angle step list").transform; angleList.SetParent(r, false);
                var modeBoard = Copy(paper, modeList, back, layer, "list board"); var angleBoard = Copy(paper, angleList, back, layer, "list board");
                var modeEntries = new Transform[Rules.DrawModeNames.Length]; var angleEntries = new Transform[Rules.DrawAngleSteps.Length];
                for (int i = 0; i < modeEntries.Length; i++) { modeEntries[i] = Copy(entry, modeList, back, layer, "entry " + i); modeEntries[i].GetComponentInChildren<TextMesh>(true).text = Rules.DrawModeNames[i]; }
                for (int i = 0; i < angleEntries.Length; i++) { angleEntries[i] = Copy(entry, angleList, back, layer, "entry " + i); angleEntries[i].GetComponentInChildren<TextMesh>(true).text = Rules.DrawAngleName(Rules.DrawAngleSteps[i]); }
                root = r; Refresh();
                r.SetParent(null, false); r.SetPositionAndRotation(Vector3.zero, Quaternion.identity); r.localScale = Vector3.one;
                var q = RectOf(r, mode); var e = RectOf(r, modeEntries[0]); float pitch = q.height * Pitch, gap = q.height * Gap;
                var controls = new[] { mode, angle, snap, depth };
                for (int i = 0; i < Rows; i++)
                {
                    var c = RectOf(r, controls[i]); Move(r, controls[i], new Vector2(c.width / 2, -i * pitch), 0);
                    var l = RectOf(r, labels[i]); Move(r, labels[i], new Vector2(-gap - l.width / 2, -i * pitch), 0);
                    buttons[i] = RectOf(r, controls[i]); labelRects[i] = RectOf(r, labels[i]);
                }
                barsRect = RectOf(r, depthBars.transform);
                var vr = RectOf(r, value); Move(r, value, new Vector2(buttons[3].xMax + gap * .5f + vr.width / 2, -3 * pitch), 0);
                var content = labelRects[0]; for (int i = 0; i < Rows; i++) { content = Union(content, labelRects[i]); content = Union(content, buttons[i]); }
                content = Union(content, RectOf(r, value)); tagLift = labelRects[0].height;
                float pad = q.height * Pad; var inner = Rect.MinMaxRect(content.xMin - pad, content.yMin - pad, content.xMax + pad, content.yMax + pad);
                Fit(r, board, inner, InsetX, InsetY, Thin * 2, false, false);
                boardRect = RectOf(r, board);
                modeRects = Entries(r, modeEntries, buttons[0], e.height, modeBoard, out modeListRect);
                angleRects = Entries(r, angleEntries, buttons[1], e.height, angleBoard, out angleListRect);
                rows[0] = null; rows[1] = angle.gameObject; rows[2] = snap.gameObject; rows[3] = depthRow.gameObject;
                modeList.gameObject.SetActive(false); angleList.gameObject.SetActive(false); Open = 0;
                r.gameObject.SetActive(false); r.SetParent(cam.transform, false);
                tagHold.gameObject.SetActive(false); tagHold.SetParent(cam.transform, false); tagRoot = tagHold;
                Plugin.Log?.LogInfo("The drawing panel was made from the settings menu's own controls: board " + boardRect.width.ToString("F3", CultureInfo.InvariantCulture) + " x " + boardRect.height.ToString("F3", CultureInfo.InvariantCulture) + " m at the menu's size, labels up to " + Math.Max(Math.Max(labelRects[0].width, labelRects[3].width), Math.Max(labelRects[1].width, labelRects[2].width)).ToString("F3", CultureInfo.InvariantCulture) + " m wide, the cut depth slider copied from \"" + slide.name + "\" (" + barsRect.width.ToString("F3", CultureInfo.InvariantCulture) + " m of bars).");
                return true;
            }
            catch (Exception e)
            {
                failed = true; if (root) UnityEngine.Object.Destroy(root.gameObject); root = null; if (tagRoot) UnityEngine.Object.Destroy(tagRoot.gameObject); tagRoot = null;
                Plugin.Log?.LogWarning("The drawing panel could not be made from the game's settings menu; the view draws with its last choices: " + e.Message);
                return false;
            }
            finally { if (hold) UnityEngine.Object.Destroy(hold); }
        }
        private static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Math.Min(a.xMin, b.xMin), Math.Min(a.yMin, b.yMin), Math.Max(a.xMax, b.xMax), Math.Max(a.yMax, b.yMax));
        private static Rect[] Entries(Transform r, Transform[] items, Rect under, float height, Transform board, out Rect listRect)
        {
            var rects = new Rect[items.Length]; float top = under.yMin;
            for (int i = 0; i < items.Length; i++) { Move(r, items[i], new Vector2(under.center.x, top - height * (i + .5f)), 0); rects[i] = RectOf(r, items[i]); }
            var all = rects[0]; foreach (var x in rects) all = Union(all, x);
            float pad = height * ListPad; Fit(r, board, Rect.MinMaxRect(all.xMin - pad, all.yMin - pad, all.xMax + pad, all.yMax + pad), InsetX * .5f, InsetY * .5f, -Thin, true, true);
            float front = DepthOf(r, board, true) - Thin * 2;
            foreach (var x in items) { var p = x.localPosition; x.localPosition = new Vector3(p.x, p.y, front); }
            listRect = RectOf(r, board);
            return rects;
        }
        private static void Refresh()
        {
            if (modeText) modeText.text = Rules.DrawModeNames[Mathf.Clamp(Mode, 0, Rules.DrawModeNames.Length - 1)];
            if (angleText) angleText.text = Rules.DrawAngleName((int)Angle);
            if (snapText) snapText.text = Snap ? Rules.DrawSnapOn : "";
            int steps = Math.Max(0, DepthSteps); shownDepth = Depth;
            if (depthBars && barTexts != null) depthBars.text = barTexts[Mathf.Clamp(Rules.DrawDepthBarsOf(Depth, steps), 0, Rules.DrawDepthBars)];
            if (depthText) depthText.text = Rules.DrawDepthName(Depth, steps);
        }
        internal static void Range(int steps) { if (steps == DepthSteps && Depth == shownDepth) return; DepthSteps = steps; Refresh(); }
        internal static bool DepthAt(Ray ray)
        {
            if (!root || !root.gameObject.activeInHierarchy) return false;
            var plane = new Plane(root.forward, root.position); if (!plane.Raycast(ray, out float enter)) return false;
            Vector2 p = root.InverseTransformPoint(ray.GetPoint(enter));
            int cm = Rules.DrawDepthAt((p.x - barsRect.xMin) / Mathf.Max(barsRect.width, 1e-6f), Math.Max(0, DepthSteps));
            if (cm == Depth) return false;
            Depth = cm; Refresh(); return true;
        }
        private static Vector2 Flat(Vector3 v, float w, float h) => new Vector2((v.x - .5f) * 2 * w, (v.y - .5f) * 2 * h);
        internal static void ShowTag(Camera cam, Vector3 surface, Vector3 centre, Vector3 cursor, bool away, float dot, float ball, float depth, int cm)
        {
            if (!tagRoot || !tagText) return;
            Vector3 vm = cam.WorldToViewportPoint((surface + centre) / 2), vs = cam.WorldToViewportPoint(surface), vc = cam.WorldToViewportPoint(centre);
            if (vm.z <= 0 || vs.z <= 0 || vc.z <= 0) { HideTag(); return; }
            float s = depth / MenuDepth, h = depth * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), w = h * cam.aspect;
            Vector2 m = Flat(vm, w, h), u = Vector2.right;
            if (away) { var vr = cam.WorldToViewportPoint(cursor); var off = Flat(vs, w, h) - Flat(vr, w, h); if (vr.z > 0 && off.sqrMagnitude > 1e-12f) u = off.normalized; }
            float clear = dot * depth / vc.z, far = (centre - cam.transform.position).sqrMagnitude;
            if (ball > 0 && far > ball * ball) clear = Mathf.Max(clear, depth * ball * far / (vc.z * vc.z * Mathf.Sqrt(far - ball * ball)));
            var at = m + u * (clear + Mathf.Abs(Vector2.Dot(Flat(vc, w, h) - m, u)) + TagGap * tagLift * s);
            var anchor = u.y > TagTilt ? (u.x < 0 ? TextAnchor.LowerRight : TextAnchor.LowerLeft) : u.y < -TagTilt ? (u.x < 0 ? TextAnchor.UpperRight : TextAnchor.UpperLeft) : u.x < 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            if (tagText.anchor != anchor) tagText.anchor = anchor;
            tagRoot.localPosition = new Vector3(at.x, at.y, depth); tagRoot.localRotation = Quaternion.identity; tagRoot.localScale = new Vector3(s, s, s);
            if (cm != tagCm) { tagCm = cm; tagText.text = cm.ToString(CultureInfo.InvariantCulture) + Rules.DrawCm; }
            if (!tagRoot.gameObject.activeSelf) tagRoot.gameObject.SetActive(true);
        }
        internal static void HideTag() { if (tagRoot && tagRoot.gameObject.activeSelf) tagRoot.gameObject.SetActive(false); }
        private static void SetOpen(int list)
        {
            Open = list;
            if (modeList) modeList.gameObject.SetActive(list == ModeButton);
            if (angleList) angleList.gameObject.SetActive(list == AngleButton);
            if (rows[1]) rows[1].SetActive(list != ModeButton);
            if (rows[2]) rows[2].SetActive(list == 0);
            if (rows[3]) rows[3].SetActive(list == 0);
        }
        internal static void Close() { if (Open != 0) SetOpen(0); }
        internal static void Hide() { Close(); HideTag(); if (root && root.gameObject.activeSelf) root.gameObject.SetActive(false); }
        internal static void Show(Camera cam, int kitSide, float depth)
        {
            if (!root) return;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float s = depth / MenuDepth, h = depth * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), w = h * cam.aspect, margin = Edge * 2 * h;
            float x = kitSide >= 0 ? -w + margin - boardRect.xMin * s : w - margin - boardRect.xMax * s, y = h - margin - boardRect.yMax * s;
            root.localPosition = new Vector3(x, y, depth); root.localRotation = Quaternion.identity; root.localScale = new Vector3(s, s, s);
            var seen = boardRect; if (Open == ModeButton) seen = Union(seen, modeListRect); else if (Open == AngleButton) seen = Union(seen, angleListRect);
            float vx0 = .5f + (x + seen.xMin * s) / (2 * w), vx1 = .5f + (x + seen.xMax * s) / (2 * w), vy0 = .5f + (y + seen.yMin * s) / (2 * h), vy1 = .5f + (y + seen.yMax * s) / (2 * h);
            Seen = Rect.MinMaxRect(vx0, vy0, vx1, vy1);
        }
        internal static int Hit(Ray ray)
        {
            if (!root || !root.gameObject.activeInHierarchy) return Outside;
            var plane = new Plane(root.forward, root.position); if (!plane.Raycast(ray, out float enter)) return Outside;
            Vector2 p = root.InverseTransformPoint(ray.GetPoint(enter));
            if (Open == ModeButton) { for (int i = 0; i < modeRects.Length; i++) if (modeRects[i].Contains(p)) return ModeEntry + i; if (modeListRect.Contains(p)) return OnBoard; }
            if (Open == AngleButton) { for (int i = 0; i < angleRects.Length; i++) if (angleRects[i].Contains(p)) return AngleEntry + i; if (angleListRect.Contains(p)) return OnBoard; }
            if (buttons[0].Contains(p)) return ModeButton;
            if (Open != ModeButton && buttons[1].Contains(p)) return AngleButton;
            if (Open == 0 && buttons[2].Contains(p)) return SnapBox;
            if (Open == 0 && buttons[3].Contains(p)) return DepthSlider;
            return boardRect.Contains(p) ? OnBoard : Outside;
        }
        internal static int Click(int id)
        {
            if (id >= AngleEntry) { AngleIndex = Mathf.Clamp(id - AngleEntry, 0, Rules.DrawAngleSteps.Length - 1); SetOpen(0); Refresh(); return AngleChosen; }
            if (id >= ModeEntry) { Mode = Mathf.Clamp(id - ModeEntry, 0, Rules.DrawModeNames.Length - 1); SetOpen(0); Refresh(); return ModeChosen; }
            if (id == ModeButton || id == AngleButton) { SetOpen(Open == id ? 0 : id); return Toggled; }
            if (id == SnapBox) { Snap = !Snap; Refresh(); return SnapToggled; }
            if (id == DepthSlider) return DepthSet;
            if (Open != 0) { SetOpen(0); return ListClosed; }
            return Nothing;
        }
    }

    internal static class DrawGuide
    {
        internal const float Grow = 5, Least = .5f;
        internal const int TextQueue = 3002;
        internal static string Text { get; private set; }
        internal static bool Held => Text != null && ReferenceEquals(Text, held);
        internal static Rect Seen { get; private set; }
        internal static Transform Root => root;
        internal static float UiFov { get; private set; }
        internal static float GameTextY { get; private set; }
        internal static Transform TextAt => text ? text.transform : null;
        private static Transform root, copy, lens; private static TextMesh text; private static bool failed, guiding; private static int shownMode = -1, shownStep = -1;
        private static string held, flash; private static float flashUntil, tanUi; private static Vector3 rel; private static Quaternion relTurn; private static Vector3 relScale, textAt; private static Rect body;

        internal static void Restart() { guiding = true; shownStep = -1; held = null; }
        internal static void Say(string line) { flash = line; flashUntil = Time.unscaledTime + Rules.DrawStepSeconds; }
        internal static void Follow(int mode, int step)
        {
            if (mode != shownMode) { shownMode = mode; shownStep = -1; }
            if (!guiding || step == shownStep) return;
            shownStep = step; var steps = Rules.DrawSteps[Mathf.Clamp(mode, 0, Rules.DrawSteps.Length - 1)];
            if (step >= steps.Length) { held = null; guiding = false; return; }
            if (step == steps.Length - 1 && mode != Rules.DrawModeFreehand) { held = null; Say(steps[step]); guiding = false; return; }
            held = steps[step]; flash = null;
        }
        internal static void Hide()
        {
            held = flash = null; Text = null; guiding = false; shownMode = shownStep = -1;
            if (root && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }
        internal static bool Build(Camera cam, int layer)
        {
            if (root) return true;
            if (failed || !cam) return false;
            GameObject hold = null;
            try
            {
                var ui = NotificationUi.instance; var box = ui ? Fields.Get<GameObject>(ui, "UI") : null; var line = ui ? Fields.Get<TextMesh>(ui, "text") : null;
                if (!box || !line || !line.transform.IsChildOf(box.transform)) throw new InvalidOperationException("no notice board and text");
                Camera eye = null;
                for (var up = box.transform.parent; up && !eye; up = up.parent) foreach (var c in up.GetComponentsInChildren<Camera>(true)) if (c && (c.cullingMask & (1 << box.layer)) != 0 && c != cam) { eye = c; break; }
                if (!eye) throw new InvalidOperationException("no UI camera");
                var parent = box.transform.parent; var et = eye.transform; if (!parent) throw new InvalidOperationException("the notice has no parent");
                rel = et.InverseTransformPoint(parent.position); relTurn = Quaternion.Inverse(et.rotation) * parent.rotation;
                relScale = parent.lossyScale / Mathf.Max(et.lossyScale.x, 1e-6f); UiFov = eye.fieldOfView; GameTextY = eye.WorldToViewportPoint(line.transform.position).y; tanUi = Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad);
                if (et.InverseTransformPoint(line.transform.position).z <= 0) throw new InvalidOperationException("the notice is behind its camera");
                string path = ""; for (var t = line.transform; t && t != box.transform; t = t.parent) path = path.Length == 0 ? t.name : t.name + "/" + path;
                hold = new GameObject("wood draw notice hold"); hold.SetActive(false);
                var r = new GameObject("wood draw notice").transform; r.SetParent(hold.transform, false);
                var go = UnityEngine.Object.Instantiate(box, r); go.name = "notice";
                foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(b);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                go.SetActive(true); copy = go.transform; copy.localPosition = box.transform.localPosition; copy.localRotation = box.transform.localRotation; copy.localScale = Vector3.one;
                r.localRotation = relTurn; r.localScale = relScale;
                var found = copy.Find(path); text = found ? found.GetComponent<TextMesh>() : null; if (!text) throw new InvalidOperationException("no notice text in the copy");
                text.GetComponent<Renderer>().material.renderQueue = TextQueue;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var f in copy.GetComponentsInChildren<Renderer>(true))
                {
                    bool shown = true; for (var t = f.transform; t && t != r; t = t.parent) shown &= t.gameObject.activeSelf;
                    var mesh = f is SkinnedMeshRenderer s ? s.sharedMesh : f.GetComponent<MeshFilter>() ? f.GetComponent<MeshFilter>().sharedMesh : null;
                    if (!shown || !mesh) continue; var b = mesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var p = hold.transform.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                        x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x); y0 = Math.Min(y0, p.y); y1 = Math.Max(y1, p.y);
                    }
                }
                if (x0 > x1) throw new InvalidOperationException("no notice board mesh");
                body = Rect.MinMaxRect(x0, y0, x1, y1); textAt = hold.transform.InverseTransformPoint(text.transform.position);
                if (!lens) { lens = new GameObject("wood draw notice lens").transform; lens.SetParent(cam.transform, false); }
                r.gameObject.SetActive(false); r.SetParent(lens, false); root = r;
                return true;
            }
            catch (Exception e)
            {
                failed = true; root = null;
                Plugin.Log?.LogWarning("The drawing guidance could not copy the game's notice; the view shows no guidance: " + e.Message);
                return false;
            }
            finally { if (hold) UnityEngine.Object.Destroy(hold); }
        }
        internal static void Show(Camera cam, float depth, float left, float right, bool steps)
        {
            string want = flash != null && Time.unscaledTime < flashUntil ? flash : steps ? held : null;
            if (flash != null && Time.unscaledTime >= flashUntil) flash = null;
            if (!root) { Text = want; return; }
            if (want == null)
            {
                Text = null; if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            if (!ReferenceEquals(want, Text)) { Text = want; text.text = Notice.Wrap(want); copy.localScale = new Vector3(0, 1, 1); }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            copy.localScale = Vector3.Lerp(copy.localScale, Vector3.one, Time.unscaledDeltaTime * Grow);
            float a = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / tanUi, h = depth * tanUi, w = h * cam.aspect;
            if (lens.localScale.x != a) lens.localScale = new Vector3(a, a, 1);
            float k = depth / rel.z, bandL = (left - .5f) * 2 * w, bandR = (right - .5f) * 2 * w, width = body.width * k;
            if (bandR - bandL < width) k *= Mathf.Max(Least, (bandR - bandL) / Mathf.Max(width, 1e-6f));
            float y = (GameTextY - .5f) * 2 * tanUi * (depth + textAt.z * k) - textAt.y * k;
            float x = (bandL + bandR) / 2 - (body.xMin + body.xMax) / 2 * k;
            root.localPosition = new Vector3(x, y, depth); root.localRotation = relTurn; root.localScale = relScale * k;
            Seen = Rect.MinMaxRect(.5f + (x + body.xMin * k) / (2 * w), .5f + (y + body.yMin * k) / (2 * h), .5f + (x + body.xMax * k) / (2 * w), .5f + (y + body.yMax * k) / (2 * h));
        }
    }

    internal static class DrawView
    {
        internal const float FaceMargin = .25f, StrokeStep = .002f, PenLift = .002f, ToolLift = .001f, Fov = 60, OpenSpan = .7f;
        internal const int UiLayer = 30, SurfaceSteps = 4, FaceKeys = 2 * Rules.ShapePoleViews;
        internal const float FaceShare = .25f, KitNear = .6f, OverlayNear = .3f, ClipNear = .1f, ClipLeast = .002f, ZoomLeast = 20, ZoomMost = 90, ZoomRate = 25, NoLength = 1e-12f, BandGap = .02f;
        internal const float NeighbourReach = .001f, ThroughGap = .01f; internal const int CrossMost = 4;
        internal static ShipItem Piece { get; private set; }
        internal static WoodFace Face { get; private set; }
        internal static Vector2 PanAt => pan;
        internal static Vector2 Hover { get; private set; }
        internal static Vector2 Aimed { get; private set; }
        internal static bool OnFace { get; private set; }
        internal static int Frames { get; private set; }
        internal static float Distance { get; private set; }
        internal static float ClipWas => clipWas;
        internal static int KitSide => kitSide;
        internal static Rect KitSeen => kitRect;
        internal static IDrawMode Active => active;
        internal static bool LineOpen => active != null && active.Step > 0;
        internal static Rules.DrawTargets Targets => targets;
        internal static Light Lamp => lamp;
        internal static bool Turning => turning;
        internal static bool Turned => turned;
        internal static Vector2 TurnLook => new Vector2(lookX, lookY);
        internal static readonly LineMode Line = new LineMode(), Measure = new LineMode();
        internal static readonly CurveMode Curve = new CurveMode();
        internal static readonly CompassMode Compass = new CompassMode();
        internal static readonly FreehandMode Freehand = new FreehandMode();
        internal static readonly BallMode Ball = new BallMode();
        private static readonly IDrawMode[] modes = { Line, Curve, Compass, Freehand, Ball };
        internal const float BallNear = .55f, BallDot = 2.5f, FaintShare = .34f; internal const int RingSteps = 64, FaintSteps = 48, Dashes = 9;
        internal static int PlacedRings => ballsAt.Count;
        private static readonly List<Vector3> ballV = new List<Vector3>(1600), ballsV = new List<Vector3>(); private static readonly List<int> ballT = new List<int>(4800); private static Mesh ballMesh, ballsMesh;
        private static readonly List<Vector4> ballsAt = new List<Vector4>(); private static readonly List<int> ballsColours = new List<int>(); private static ShipItem ballsFor; private static int ballsEdits = -1, downPanel;
        private static WoodFace ballFace; private static float ballTop, ballFar; private static Vector3 ballCentre;
        internal static void PanTo(Vector2 at) => pan = at;
        private static Vector2 pan; private static Vector3 upLocal, downMouse, kitBase, quillBase; private static int kitSide = 1, downOn;
        private static float zoom = Fov, baseDistance = 1, clipWas = -1, fovWas = -1, protBase = 1; private static bool scaled, pressed, dragging, kitRead;
        private static IDrawMode active; private static Rules.DrawTargets targets; private static Rect kitRect; private static Renderer[] kitRenderers;
        private static readonly List<Vector3[]> seenPolys = new List<Vector3[]>(); private static readonly List<Vector3> seenNormals = new List<Vector3>();
        private static Light lamp, uiLamp; private static Vector3 lampAt; private static float lampRange, lampDepth = -1; private static int maskWas; private static bool masked, lampFailed;
        private static bool turning, turned; private static float yaw, pitch, pitchTop, roll, rollStart, rollTurned, lookX = Rules.DrawTurnLook, lookY = Rules.DrawTurnLook; private static Quaternion fromLocal; private static Vector3 pivotLocal;
        private static readonly WoodCuts.Face[] faceBy = new WoodCuts.Face[FaceKeys]; private static readonly Rules.DrawTargets[] edgeTargetsBy = new Rules.DrawTargets[FaceKeys], markTargetsBy = new Rules.DrawTargets[FaceKeys];
        private static readonly int[] markEditsBy = new int[FaceKeys]; private static readonly Rules.ShapeRecord[] markRecordBy = new Rules.ShapeRecord[FaceKeys]; private static readonly Vector3[] entryAt = new Vector3[Rules.ShapePoleViews], entryAxis = new Vector3[Rules.ShapePoleViews];
        private static readonly float[] entryHalf = new float[Rules.ShapePoleViews]; private static ShipItem facesFor; private static int facesEdits, faceViews;
        private static readonly Mesh[] previews = new Mesh[CrossMost]; private static readonly List<Vector3> previewV = new List<Vector3>(512); private static readonly List<int> previewT = new List<int>(1536);
        private static readonly Rules.DrawRun[] crossRuns = new Rules.DrawRun[CrossMost]; private static readonly WoodFace[] crossFaces = new WoodFace[CrossMost];
        private static readonly Vector2[] crossFrom = new Vector2[CrossMost], crossTo = new Vector2[CrossMost]; private static int crossCount; private static Vector3 crossEnd, crossNormal;
        private static readonly List<Vector2> previewPts = new List<Vector2>(512); private static readonly List<Vector3> previewAt = new List<Vector3>(512);
        private static readonly List<Vector2> heightsQ = new List<Vector2>(512); private static readonly List<float> heightsH = new List<float>(512); private static Rules.ShapeModel heightsOf; private static int heightsKey = -1;

        internal static bool Markable(ShipItem item)
        {
            if (!item || !item.sold || item.held || item.nailed || !(WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item))) return false;
            var copy = item.itemRigidbodyC;
            return copy && !copy.GetCurrentInventorySlot() && !copy.GetCurrentBox() && !copy.inStove && WoodCuts.IdOf(item) > 0 && !PoleCarry.Riding(item) && PoleBrace.Braced != item;
        }
        private static WoodFace Facing(ShipItem item)
        {
            var main = Camera.main; var dir = main ? main.transform.position - item.transform.position : Vector3.up;
            return WoodFace.Along(item, dir.sqrMagnitude > 1e-8f ? dir : Vector3.up);
        }
        internal static bool Open(ShipItem piece, PickupableItem kit)
        {
            var m = MapTableCamera.instance; if (!m || !kit || !Markable(piece)) return false;
            if (WoodShape.IsBent(piece)) { Notice.Show(Rules.BendStraightFirst); return false; }
            bool clicked = WoodFace.Hit(piece, kit.held, out var face, out var at);
            Adopt(m, piece, kit.transform.position, clicked ? face : Facing(piece), clicked, at);
            m.EnableMapCam(piece, kit, kitSide);
            if (m.cam) m.cam.fieldOfView = Fov;
            DrawGuide.Restart();
            Plugin.Log?.LogInfo((WoodPoles.IsPole(piece) ? "Wood pole" : "Wood plank") + " opened in the chart view to mark it (view " + Face.view + ", side " + Face.side + (clicked ? ", the face clicked" : ", the face toward the eye") + ", the camera "
                + Distance.ToString("F3", CultureInfo.InvariantCulture) + " m from it, " + (WoodCuts.Of(piece)?.marks.Count ?? 0) + " mark(s)).");
            return true;
        }
        private static Vector3 FacePoint(Transform t, WoodCuts.Face f, Vector2 q) => t.TransformPoint(f.o + f.a * q.x + f.c * q.y + f.n * (f.side * f.half));
        private static void Adopt(MapTableCamera m, ShipItem piece, Vector3 kitAt, WoodFace face, bool clicked, Vector3 at)
        {
            if (!ReferenceEquals(Piece, null)) Restore(m);
            Piece = piece; Face = face; var t = piece.transform;
            var f = WoodCuts.FrameOf(piece, face.view, face.side);
            Vector3 N = t.TransformDirection(f.n * f.side), A = t.TransformDirection(f.a), up = Vector3.ProjectOnPlane(Vector3.up, N);
            up = up.sqrMagnitude > .5f ? up.normalized : Vector3.Cross(-N, A).normalized; upLocal = t.InverseTransformDirection(up);
            float tan = Mathf.Tan(Fov * .5f * Mathf.Deg2Rad);
            baseDistance = Mathf.Min(1f, Mathf.Max(Mathf.Min(f.length, f.width), .01f) / (FaceShare * 2 * tan));
            zoom = Fov; Distance = baseDistance;
            if (clicked) { var d = t.InverseTransformPoint(at) - f.o; pan = new Vector2(Mathf.Clamp(Vector3.Dot(d, f.a), f.lo.x, f.hi.x), Mathf.Clamp(Vector3.Dot(d, f.c), f.lo.y, f.hi.y)); }
            else
            {
                var main = Camera.main; var eye = main ? main.transform.position : t.position; float along = Vector3.Dot(t.InverseTransformPoint(eye) - f.o, f.a), span = OpenSpan * baseDistance;
                pan = new Vector2(f.length <= 2 * span ? (f.lo.x + f.hi.x) / 2 : Mathf.Clamp(along, f.lo.x + span, f.hi.x - span), (f.lo.y + f.hi.y) / 2);
            }
            var right = Vector3.Cross(up, -N);
            kitSide = Vector3.Dot(kitAt - FacePoint(t, f, pan), right) < 0 ? -1 : 1;
            ViewInput.Begin(); pressed = dragging = turning = turned = false; downOn = 0; Frames = 0; kitRead = false; facesFor = null; ballsFor = null; Forget();
            foreach (var x in modes) x.Reset();
            Measure.Reset(); active = null; targets = null;
            clipWas = m.cam ? m.cam.nearClipPlane : -1; fovWas = m.cam ? m.cam.fieldOfView : -1; kitBase = m.kit.localScale; quillBase = m.quill.localScale; protBase = m.prot.localScale.x; scaled = true;
            if (m.cam)
            {
                int layer = m.kit.gameObject.layer;
                if (Lit(m.cam)) { layer = UiLayer; maskWas = m.cam.cullingMask; m.cam.cullingMask = maskWas | 1 << UiLayer; masked = true; }
                DrawPanel.Build(m.cam, layer); DrawGuide.Build(m.cam, layer);
            }
        }
        private static bool Lit(Camera cam)
        {
            if (lamp) return true;
            if (lampFailed) return false;
            var night = UnityEngine.Object.FindObjectOfType<UINightLight>(); var ui = night ? night.light : null; Camera eye = null;
            if (ui && ui.transform.parent) foreach (var c in ui.transform.parent.GetComponentsInChildren<Camera>()) if ((c.cullingMask & ui.cullingMask) != 0) { eye = c; break; }
            if (!ui || !eye) { lampFailed = true; Plugin.Log?.LogWarning("The drawing panel found no UI light; it is drawn as the world is lit."); return false; }
            uiLamp = ui; lampAt = eye.transform.InverseTransformPoint(ui.transform.position); lampRange = ui.range; lampDepth = -1;
            var go = new GameObject("wood draw lamp"); go.SetActive(false); go.layer = UiLayer; go.transform.SetParent(cam.transform, false);
            go.transform.localRotation = Quaternion.Inverse(eye.transform.rotation) * ui.transform.rotation;
            lamp = go.AddComponent<Light>(); lamp.type = ui.type; lamp.spotAngle = ui.spotAngle; lamp.renderMode = LightRenderMode.ForcePixel; lamp.shadows = LightShadows.None;
            lamp.cullingMask = 1 << UiLayer; lamp.color = ui.color; lamp.intensity = ui.intensity; lamp.range = ui.range;
            return true;
        }
        private static void ShowLamp(float depth)
        {
            if (!lamp) return;
            if (depth != lampDepth) { lampDepth = depth; float s = depth / DrawPanel.MenuDepth; lamp.transform.localPosition = lampAt * s; lamp.range = lampRange * s; }
            if (uiLamp) { if (lamp.color != uiLamp.color) lamp.color = uiLamp.color; if (lamp.intensity != uiLamp.intensity) lamp.intensity = uiLamp.intensity; }
            if (!lamp.gameObject.activeSelf) lamp.gameObject.SetActive(true);
        }
        private static void Restore(MapTableCamera m)
        {
            DrawPanel.Hide(); DrawGuide.Hide();
            if (lamp && lamp.gameObject.activeSelf) lamp.gameObject.SetActive(false);
            if (masked && m && m.cam) m.cam.cullingMask = maskWas;
            masked = false;
            if (!scaled || !m) return;
            scaled = false;
            if (m.cam && clipWas > 0) m.cam.nearClipPlane = clipWas;
            if (m.cam && fovWas > 0) m.cam.fieldOfView = fovWas;
            if (m.kit) m.kit.localScale = kitBase;
            if (m.quill) m.quill.localScale = quillBase;
            if (m.prot) m.prot.localScale = Vector3.one * protBase;
            if (m.ruler) m.ruler.localScale = Vector3.one;
        }
        private static void Closed(MapTableCamera m)
        {
            Restore(m);
            Piece = null; pressed = dragging = turning = turned = false; downOn = 0; ballsFor = null; foreach (var x in modes) x.Reset();
            Measure.Reset(); active = null; targets = null; DrawAids.Targets = null; facesFor = null; Forget();
            if (m && m.looklight && m.looklight.gameObject.activeSelf) m.looklight.gameObject.SetActive(false);
        }
        internal static void Close(MapTableCamera m, bool force = false)
        {
            if (!m) return;
            try { if (force || m.currentMap) m.DisableMapCam(); }
            catch (Exception e) { Plugin.Log?.LogWarning("The chart view over the wood could not close cleanly: " + e.Message); }
            Closed(m);
        }
        internal static bool Escape(bool run)
        {
            if (!run) return false;
            if (ReferenceEquals(Piece, null)) return true;
            if (!ViewInput.Escape()) return true;
            var m = MapTableCamera.instance;
            if (!m || !m.currentMap || !ReferenceEquals(m.currentMap, Piece)) { Closed(m); return true; }
            Close(m); return false;
        }
        private static Quaternion Square(Transform t, WoodCuts.Face f, out Vector3 A, out Vector3 C, out Vector3 N)
        {
            A = t.TransformDirection(f.a); C = t.TransformDirection(f.c); N = t.TransformDirection(f.n * f.side);
            var up = Vector3.ProjectOnPlane(t.TransformDirection(upLocal), N); up = up.sqrMagnitude > 1e-8f ? up.normalized : Vector3.Cross(-N, A).normalized;
            return Quaternion.LookRotation(-N, up);
        }
        private static void BeginTurn(Transform t, WoodCuts.Face f, Quaternion square)
        {
            var rot = turned ? t.rotation * fromLocal : square;
            if (!turned) pivotLocal = t.InverseTransformPoint(FacePoint(t, f, pan));
            Rules.DrawTurnOf(rot * Vector3.forward, rot * Vector3.up, out yaw, out pitch); pitchTop = pitch;
            rollStart = roll = Rules.DrawTurnRoll(yaw, pitch, rot * Vector3.up); rollTurned = 0;
            turning = true; dragging = false;
            if (!(pressed && downOn == 3 && ReferenceEquals(active, Freehand))) { pressed = false; downOn = 0; }
            ReadLook();
        }
        private static void EndTurn(MapTableCamera m, Transform t)
        {
            turning = false; turned = true; fromLocal = Quaternion.Inverse(t.rotation) * m.transform.rotation;
            Plugin.Log?.LogInfo("The drawing view turned and kept its angle: marks go on the face under the cursor.");
        }
        private static int Key(WoodFace face) => 2 * face.view + (face.side > 0 ? 1 : 0);
        private static void Forget() { Array.Clear(edgeTargetsBy, 0, FaceKeys); Array.Clear(markTargetsBy, 0, FaceKeys); Array.Clear(markRecordBy, 0, FaceKeys); }
        private static void FacesOf(ShipItem item)
        {
            var r = WoodCuts.Of(item); int edits = r != null ? r.edits : -1;
            if (ReferenceEquals(facesFor, item) && edits == facesEdits) return;
            faceViews = WoodPoles.IsPole(item) ? Rules.ShapePoleViews : Rules.ShapePlankViews;
            for (int v = 0; v < faceViews; v++)
            {
                faceBy[2 * v] = WoodCuts.FrameOf(item, v, -1); var f = faceBy[2 * v + 1] = WoodCuts.FrameOf(item, v, 1);
                entryAt[v] = f.o; entryAxis[v] = f.n; entryHalf[v] = f.half;
            }
            facesFor = item; facesEdits = edits;
        }
        private static bool FaceUnder(Ray ray, Transform t, out WoodFace face) => Enters(ray, t, out face, out _);
        private static bool UnderCursor(ShipItem item, Transform t, Ray ray, bool onWood, Vector3 normal, out WoodFace face)
        {
            if (!onWood) return FaceUnder(ray, t, out face);
            Rules.DrawFaceOf(WoodPoles.IsPole(item), normal, out int view, out int side); face = new WoodFace(view, side); return true;
        }
        private static bool Enters(Ray ray, Transform t, out WoodFace face, out Vector3 at)
        {
            face = default; at = default; Vector3 from = t.InverseTransformPoint(ray.origin), dir = t.InverseTransformVector(ray.direction);
            if (!Rules.DrawEntry(entryAt, entryAxis, entryHalf, faceViews, from, dir, out int view, out int side, out float enter)) return false;
            face = new WoodFace(view, side); at = from + dir * enter; return true;
        }
        private static Vector2 ToFace(WoodCuts.Face f, Vector3 p) { var d = p - f.o; return new Vector2(Vector3.Dot(d, f.a), Vector3.Dot(d, f.c)); }
        private static bool Cross(ShipItem item, Camera cam, Transform t, Ray ray, WoodCuts.Face f)
        {
            crossCount = 0;
            if (!Enters(ray, t, out var under, out var at) || under.Same(Face)) return false;
            var start = Line.Start;
            if (f.pole)
            {
                crossFaces[0] = Face; crossFrom[0] = start; crossTo[0] = DrawAids.From(start, ToFace(f, at)); crossCount = 1;
                crossEnd = t.TransformPoint(WoodCuts.Local(f, crossTo[0], 0)); crossNormal = t.TransformDirection(f.n * f.side).normalized;
                return true;
            }
            int n = Rules.DrawCross(entryAt, entryAxis, entryHalf, faceViews, t.InverseTransformPoint(cam.transform.position), WoodCuts.Local(f, start, 0), at, crossRuns);
            if (n == 0) return false;
            for (int i = 0; i < n; i++)
            {
                var on = new WoodFace(crossRuns[i].view, crossRuns[i].side); var fr = faceBy[Key(on)];
                crossFaces[i] = on; crossFrom[i] = ToFace(fr, crossRuns[i].from); crossTo[i] = ToFace(fr, crossRuns[i].to);
            }
            var last = faceBy[Key(crossFaces[n - 1])]; var was = DrawAids.Targets;
            DrawAids.Targets = DrawPanel.Snap ? TargetsFor(item, last, crossFaces[n - 1]) : null;
            crossTo[n - 1] = DrawAids.From(crossFrom[n - 1], crossTo[n - 1]); DrawAids.Targets = was;
            crossCount = n; crossEnd = t.TransformPoint(WoodCuts.Local(last, crossTo[n - 1], 0)); crossNormal = t.TransformDirection(last.n * last.side).normalized;
            return true;
        }
        private static void StoreCross(ShipItem item, int colour)
        {
            int n = crossCount; crossCount = 0; Line.Reset();
            if (n == 0 || colour <= 0) return;
            var why = WoodCuts.Refused(item, n); if (why != null) { DrawGuide.Say(why); return; }
            if (crossFaces[0].Same(Face) && faceBy[Key(Face)].pole)
            {
                var f = faceBy[Key(Face)];
                if (Rules.DrawThrough(crossFrom[0], crossTo[0], f.lo - Vector2.one * ThroughGap, f.hi + Vector2.one * ThroughGap, out var a, out var b)) StoreOn(item, Face, colour, new[] { a, b });
                return;
            }
            for (int i = 0; i < n; i++) if (!DrawAids.None(crossFrom[i], crossTo[i])) StoreOn(item, crossFaces[i], colour, new[] { crossFrom[i], crossTo[i] });
            Face = crossFaces[n - 1];
        }
        private static bool Carry(ShipItem item, Camera cam, Transform t, Ray ray, WoodCuts.Face f, int colour, Vector3 mouse)
        {
            if (!Enters(ray, t, out var under, out var at) || under.Same(Face)) return false;
            if (f.pole) { Freehand.Drag(ToFace(f, at), true, mouse); return true; }
            int n = Rules.DrawCross(entryAt, entryAxis, entryHalf, faceViews, t.InverseTransformPoint(cam.transform.position), WoodCuts.Local(f, Freehand.Last, 0), at, crossRuns);
            if (n == 0) return false;
            int first = crossRuns[0].view == Face.view && crossRuns[0].side == Face.side ? 1 : 0;
            Store(item, colour, first == 1 ? Freehand.FinishAt(ToFace(f, crossRuns[0].to)) : Freehand.Finish());
            for (int i = first; i < n - 1; i++) { var on = new WoodFace(crossRuns[i].view, crossRuns[i].side); var fr = faceBy[Key(on)]; StoreOn(item, on, colour, new[] { ToFace(fr, crossRuns[i].from), ToFace(fr, crossRuns[i].to) }); }
            var next = new WoodFace(crossRuns[n - 1].view, crossRuns[n - 1].side); var fn = faceBy[Key(next)]; Face = next;
            Freehand.Continue(ToFace(fn, crossRuns[n - 1].from)); Freehand.Drag(ToFace(fn, at), true, mouse);
            return true;
        }
        private static bool Locked() => active != null && active.Step > 0 || pressed && downOn == 3;
        private static void ReadLook()
        {
            lookX = lookY = Rules.DrawTurnLook;
            var rig = Refs.ovrCameraRig; if (!rig) return;
            var look = rig.GetComponent<MouseLook>(); if (look) lookY = look.sensitivityY;
            for (var p = rig.parent; p; p = p.parent) { var l = p.GetComponent<MouseLook>(); if (l && l.axes == MouseLook.RotationAxes.MouseX) { lookX = l.sensitivityX; break; } }
        }
        private static void PanTurned(MapTableCamera m, Camera cam, Transform t, float d)
        {
            var at = t.TransformPoint(pivotLocal); var depth = new Plane(-cam.transform.forward, at); var move = Vector3.zero;
            if ((dragging || ViewInput.Middle) && Grab(cam, depth, ViewInput.Mouse, out var now) && Grab(cam, depth, ViewInput.LastMouse, out var was)) move -= now - was;
            if (ViewInput.Horizontal != 0 || ViewInput.Vertical != 0) move += (cam.transform.right * ViewInput.Horizontal + cam.transform.up * ViewInput.Vertical) * (m.controllerScrollSpeed * d);
            if (move == Vector3.zero) return;
            var p = t.InverseTransformPoint(at + move); float slack = FaceMargin * d;
            for (int v = 0; v < faceViews; v++)
            {
                var n = entryAxis[v]; float s = Vector3.Dot(p - entryAt[v], n), h = entryHalf[v] + slack;
                if (s > h) p -= n * (s - h); else if (s < -h) p -= n * (s + h);
            }
            pivotLocal = p;
        }
        private static bool Grab(Camera cam, Plane plane, Vector3 mouse, out Vector3 at)
        {
            at = default; var ray = cam.ScreenPointToRay(mouse);
            if (!plane.Raycast(ray, out float enter) || enter <= 0) return false;
            at = ray.GetPoint(enter); return true;
        }
        private static Vector2 OnSurface(Camera cam, Transform t, WoodCuts.Face f, Vector3 mouse, Vector2 q, ref Vector3 hit)
        {
            if (!f.pole || f.view == Rules.ShapePoleViews - 1) return q;
            var ray = cam.ScreenPointToRay(mouse); Vector3 from = t.InverseTransformPoint(ray.origin), dir = t.InverseTransformVector(ray.direction);
            float dn = Vector3.Dot(dir, f.n); if (Mathf.Abs(dn) < 1e-6f) return q;
            for (int i = 0; i < SurfaceSteps; i++)
            {
                float enter = (WoodCuts.Surface(f, q) - Vector3.Dot(from - f.o, f.n)) / dn; if (enter <= 0) break;
                var p = from + dir * enter - f.o; var next = new Vector2(Vector3.Dot(p, f.a), Vector3.Dot(p, f.c)); hit = ray.GetPoint(enter);
                bool done = (next - q).sqrMagnitude < 1e-12f; q = next; if (done) break;
            }
            return q;
        }
        private static void Place(MapTableCamera m, Transform t, WoodCuts.Face f, Quaternion turn, float d)
        {
            var at = FacePoint(t, f, pan); var rot = turn;
            if (turning) { at = t.TransformPoint(pivotLocal); rot = Quaternion.LookRotation(Rules.DrawTurnDir(yaw, pitch), Rules.DrawTurnUp(yaw, pitch, roll)); }
            else if (turned) { at = t.TransformPoint(pivotLocal); rot = t.rotation * fromLocal; }
            m.transform.SetPositionAndRotation(at - rot * Vector3.forward * d - rot * m.cam.transform.localPosition, rot);
            var eye = m.cam.transform.position; var native = m.transform.TransformPoint(kitSide < 0 ? m.kitPosLeft : m.kitPosRight); float s = Mathf.Min(1f, KitNear * d);
            m.kit.position = eye + (native - eye) * s; m.kit.localEulerAngles = kitSide < 0 ? m.kitRotLeft : m.kitRotRight; m.kit.localScale = kitBase * s;
        }
        private static bool FaceAt(Camera cam, Plane plane, Vector3 origin, Vector3 A, Vector3 C, Vector3 mouse, out Vector2 q, out Vector3 hit)
        {
            q = default; hit = default; var ray = cam.ScreenPointToRay(mouse);
            if (!plane.Raycast(ray, out float enter) || enter <= 0) return false;
            hit = ray.GetPoint(enter); var d = hit - origin; q = new Vector2(Vector3.Dot(d, A), Vector3.Dot(d, C));
            return true;
        }
        private static Rect ViewRect(Camera cam, Renderer[] rs)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            if (rs != null)
                foreach (var r in rs)
                {
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var b = r.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var v = cam.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (v.z <= 0) continue;
                        x0 = Math.Min(x0, v.x); x1 = Math.Max(x1, v.x); y0 = Math.Min(y0, v.y); y1 = Math.Max(y1, v.y);
                    }
                }
            if (x0 <= x1) return Rect.MinMaxRect(x0, y0, x1, y1);
            return kitSide < 0 ? Rect.MinMaxRect(0, 0, .3f, 1) : Rect.MinMaxRect(.7f, 0, 1, 1);
        }
        private static Rules.DrawTargets TargetsOf(ShipItem item, WoodCuts.Face f) => targets = TargetsFor(item, f, Face);
        private static Rules.DrawTargets TargetsFor(ShipItem item, WoodCuts.Face f, WoodFace on)
        {
            int key = Key(on); var r = WoodCuts.Of(item); int edits = r != null ? r.edits : -1;
            var have = markTargetsBy[key];
            if (have != null && markEditsBy[key] == edits && ReferenceEquals(markRecordBy[key], r)) return have;
            var edge = edgeTargetsBy[key];
            if (edge == null)
            {
                WoodCuts.Seen(item, seenPolys, seenNormals);
                edgeTargetsBy[key] = edge = Rules.DrawTargetsOf(seenPolys, seenNormals, f.shape, f.side);
                seenPolys.Clear(); seenNormals.Clear();
            }
            have = r != null && r.marks.Count > 0 ? Rules.DrawMarkTargets(edge, r.Locked > 0 ? Rules.ShapeMarksShown(WoodCuts.Kept(item), r, on.view, on.side) : r.marks, on.view, on.side) : edge;
            if (r != null && r.marks.Count > 0) have = Rules.DrawBallTargets(have, r.marks, f.shape);
            if (r != null && r.marks.Count > 0 && !f.pole) have = Neighbours(r, f, on, have);
            markTargetsBy[key] = have; markEditsBy[key] = edits; markRecordBy[key] = r;
            return have;
        }
        private static Rules.DrawTargets Neighbours(Rules.ShapeRecord r, WoodCuts.Face f, WoodFace on, Rules.DrawTargets have)
        {
            List<Vector2> extra = null; float g = NeighbourReach;
            foreach (var m in r.marks)
            {
                if (m.view == on.view && (m.side > 0) == (on.side > 0) || m.path == null || m.path.Length == 0 || m.view >= faceViews) continue;
                var fm = faceBy[2 * m.view + (m.side > 0 ? 1 : 0)];
                for (int e = 0; e < 2; e++)
                {
                    var p = WoodCuts.Local(fm, m.path[e == 0 ? 0 : m.path.Length - 1], 0);
                    if (Mathf.Abs(Vector3.Dot(p - f.o, f.n) - f.side * f.half) > g) continue;
                    var q = ToFace(f, p);
                    if (q.x < f.lo.x - g || q.x > f.hi.x + g || q.y < f.lo.y - g || q.y > f.hi.y + g) continue;
                    (extra ?? (extra = new List<Vector2>())).Add(q);
                }
            }
            if (extra == null) return have;
            if (have.points != null) extra.AddRange(have.points);
            return new Rules.DrawTargets { points = extra.ToArray(), a = have.a, b = have.b };
        }
        internal static bool Step(MapTableCamera m)
        {
            var item = m.currentMap;
            if (!item || !(WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)))
            {
                if (!ReferenceEquals(Piece, null)) { bool gone = ReferenceEquals(item, Piece); Closed(m); if (gone && m.cam && m.cam.enabled) Close(m, true); }
                return true;
            }
            if (!ReferenceEquals(item, Piece)) { Adopt(m, item, m.kit ? m.kit.position : item.transform.position, Facing(item), false, default); DrawGuide.Restart(); }
            if (!Markable(item)) { Close(m); return false; }
            var pointer = m.controllerPointer; if (pointer && pointer.gameObject.activeSelf) pointer.gameObject.SetActive(false);
            Frames++;
            ViewInput.Read();
            var cam = m.cam; var t = item.transform; FacesOf(item); var f = faceBy[Key(Face)];
            var turn = Square(t, f, out var A, out var C, out var N);
            if (ViewInput.Turn && !turning && Frames > 1) BeginTurn(t, f, turn);
            else if (!ViewInput.Turn && turning) EndTurn(m, t);
            if (turning)
            {
                float k = global::Settings.mouseSens / 5f + .1f, by = ViewInput.TurnX * lookX * k, pitchWas = pitch;
                yaw += by; pitch = Rules.DrawTurnPitch(pitch, ViewInput.TurnY * lookY * k, pitchTop);
                if (roll != 0) { rollTurned += Mathf.Abs(by) + Mathf.Abs(pitch - pitchWas); roll = Rules.DrawTurnRollLeft(rollStart, rollTurned); }
            }
            bool still = !turning;
            int colour = m.currentLineColor; bool prot = WoodFields.ProtActive(m), large = protBase > .8f;
            m.kitQuill.gameObject.SetActive(colour == 0); m.kitRuler.gameObject.SetActive(colour != 0);
            m.kitProtSmall.gameObject.SetActive(!prot || large); m.kitProtLarge.gameObject.SetActive(!prot || !large);
            var want = prot ? null : colour > 0 ? modes[Mathf.Clamp(DrawPanel.Mode, 0, modes.Length - 1)] : colour == 0 ? Measure : null;
            if (!ReferenceEquals(want, active)) { if (active != null) active.Reset(); active = want; }
            bool strokes = ReferenceEquals(active, Freehand);
            zoom = Mathf.Clamp(zoom - ViewInput.Scroll * ZoomRate, ZoomLeast, ZoomMost);
            float tan = Mathf.Tan(Fov * .5f * Mathf.Deg2Rad), d = baseDistance * Mathf.Tan(zoom * .5f * Mathf.Deg2Rad) / tan; Distance = d;
            if (cam.fieldOfView != Fov) cam.fieldOfView = Fov;
            float clip = Mathf.Max(ClipLeast, ClipNear * d); if (cam.nearClipPlane != clip) cam.nearClipPlane = clip;
            var origin = FacePoint(t, f, Vector2.zero); var plane = new Plane(N, origin);
            Place(m, t, f, turn, d);
            Vector3 mouse = ViewInput.Mouse, hit;
            if (still && !turned && (dragging || ViewInput.Middle) && FaceAt(cam, plane, origin, A, C, mouse, out var now, out _) && FaceAt(cam, plane, origin, A, C, ViewInput.LastMouse, out var was, out _)) pan -= now - was;
            if (still && !turned && (ViewInput.Horizontal != 0 || ViewInput.Vertical != 0))
            {
                var move = (cam.transform.right * ViewInput.Horizontal + cam.transform.up * ViewInput.Vertical) * (m.controllerScrollSpeed * d);
                pan += new Vector2(Vector3.Dot(move, A), Vector3.Dot(move, C));
            }
            float slack = FaceMargin * d, margin = FaceMargin;
            if (turned) { if (still) PanTurned(m, cam, t, d); } else { pan.x = Mathf.Clamp(pan.x, f.lo.x - slack, f.hi.x + slack); pan.y = Mathf.Clamp(pan.y, f.lo.y - slack, f.hi.y + slack); }
            Place(m, t, f, turn, d);
            var kept = WoodCuts.CutModel(item); var ray = cam.ScreenPointToRay(mouse);
            bool onWood = WoodCuts.Under(item, still ? kept : null, ray, out var woodAt, out var woodN, out bool woodOuter);
            if (turned && still && !Locked() && UnderCursor(item, t, ray, onWood, woodN, out var under) && !under.Same(Face))
            { Face = under; f = faceBy[Key(Face)]; turn = Square(t, f, out A, out C, out N); origin = FacePoint(t, f, Vector2.zero); plane = new Plane(N, origin); }
            float depth = OverlayNear * d;
            DrawPanel.Range(Rules.DrawDepthSteps(2 * f.half));
            DrawPanel.Show(cam, kitSide, depth); ShowLamp(depth);
            if (!kitRead) { if (kitRenderers == null || kitRenderers.Length == 0 || !kitRenderers[0]) kitRenderers = m.kit.GetComponentsInChildren<Renderer>(true); kitRect = ViewRect(cam, kitRenderers); kitRead = true; }
            int panelHit = DrawPanel.Hit(ray);
            bool kitHover = false; ChartKitButton kitButton = null;
            if (panelHit == DrawPanel.Outside && Physics.Raycast(ray, out var kh, 160f, 1))
            {
                kitButton = kh.collider.GetComponent<ChartKitButton>();
                if (kitButton)
                {
                    kitHover = true;
                    var light = m.looklight; if (!light.gameObject.activeSelf) light.gameObject.SetActive(true);
                    var lt = light.transform; lt.position = kh.transform.position; lt.rotation = kh.transform.rotation;
                    var ps = lt.parent ? lt.parent.lossyScale : Vector3.one; var ks = kh.transform.lossyScale;
                    lt.localScale = new Vector3(ks.x / ps.x, ks.y / ps.y, ks.z / ps.z) * 1.01f;
                    var shape = kitButton.GetComponent<MeshFilter>(); if (shape && light.sharedMesh != shape.sharedMesh) light.sharedMesh = shape.sharedMesh;
                }
            }
            if (!kitHover && m.looklight.gameObject.activeSelf) m.looklight.gameObject.SetActive(false);
            bool face = false; hit = default;
            if (still && panelHit == DrawPanel.Outside && !kitHover && (!turned || Vector3.Dot(N, ray.direction) < 0) && FaceAt(cam, plane, origin, A, C, mouse, out var q, out hit))
            {
                if (onWood) { q = ToFace(f, woodAt); hit = t.TransformPoint(woodAt); }
                else if (turned) q = OnSurface(cam, t, f, mouse, q, ref hit);
                face = q.x >= f.lo.x - margin && q.x <= f.hi.x + margin && q.y >= f.lo.y - margin && q.y <= f.hi.y + margin;
                Hover = q;
            }
            OnFace = face;
            DrawAids.Angle = DrawPanel.Angle; DrawAids.Reach = Rules.DrawSnapPixels * 2 * (turned && face ? (hit - cam.transform.position).magnitude : d) * tan / Mathf.Max(Screen.height, 1);
            var aids = DrawPanel.Snap && active != null && !strokes ? TargetsOf(item, f) : null; if (!ReferenceEquals(aids, DrawAids.Targets)) DrawAids.Targets = aids;
            Aimed = face && active != null ? active.Aim(Hover) : Hover;
            if (face && active != null) active.Track(Aimed);
            bool crossable = !onWood || woodOuter;
            bool cross = turned && still && crossable && ReferenceEquals(active, Line) && Line.Step > 0 && panelHit == DrawPanel.Outside && !kitHover && Cross(item, cam, t, ray, f);
            if (ViewInput.LeftDown)
            {
                pressed = true; downMouse = mouse; dragging = false; downPanel = panelHit;
                downOn = panelHit != DrawPanel.Outside ? 1 : kitHover ? 2 : face || cross ? 3 : 0;
                if (strokes && downOn == 3) Freehand.Arm(Hover, mouse);
            }
            if (pressed && ViewInput.Left && !dragging && !(strokes && downOn == 3) && downOn != 1 && downOn != 2 && (mouse - downMouse).magnitude > Rules.DrawClickPixels) dragging = true;
            if (pressed && ViewInput.Left && downOn == 1 && downPanel == DrawPanel.DepthSlider) DrawPanel.DepthAt(ray);
            if (strokes && ViewInput.Left && !(turned && still && crossable && Freehand.Stroking && Carry(item, cam, t, ray, f, colour, mouse))) Freehand.Drag(Hover, face, mouse);
            if (ViewInput.LeftUp && pressed)
            {
                if (strokes && Freehand.Step > 0) Store(item, colour, Freehand.Finish());
                else if (!dragging)
                {
                    if (panelHit != DrawPanel.Outside) { if (panelHit == downPanel) PanelClick(DrawPanel.Click(panelHit)); }
                    else if (DrawPanel.Open != 0) DrawPanel.Close();
                    else if (kitHover && downOn != 1) { kitButton.OnActivate(); if (kitButton.setLineColor <= -2) protBase = m.prot.localScale.x; }
                    else if ((face || cross) && downOn == 3 && active != null && !strokes)
                    {
                        if (cross) StoreCross(item, colour);
                        else
                        {
                            int before = active.Step; var path = active.Click(Aimed);
                            if (path != null) Store(item, colour, path);
                            else if (ReferenceEquals(active, Ball)) BallClicked(item, kept, f, colour, before);
                            else if (colour > 0 && active.Step > before) Write();
                        }
                    }
                }
                pressed = dragging = false;
            }
            if (ViewInput.Right && face)
            {
                int erased = WoodCuts.Erase(item, Face.view, Face.side, Hover, out bool locked);
                if (erased > 0) { if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.buttonClick, .5f, 1.5f); }
                else if (locked && ViewInput.RightDown) DrawGuide.Say(Rules.ShapeLocked);
            }
            if (ViewInput.Activate)
            {
                if (active != null && active.Step > 0) { active.Reset(); DrawGuide.Restart(); }
                else if (DrawPanel.Open != 0) DrawPanel.Close();
                else { Close(m); return false; }
            }
            bool ink = colour > 0 && !prot;
            var aimAt = cross ? crossEnd : face ? (kept != null || turned ? t.TransformPoint(WoodCuts.OnWood(kept, f, Aimed, 0)) : FacePoint(t, f, Aimed)) : hit;
            bool quill = ink && (face || cross);
            if (m.quill.gameObject.activeSelf != quill) m.quill.gameObject.SetActive(quill);
            if (quill) { m.quill.position = aimAt + (cross ? crossNormal : N) * PenLift; m.quill.localScale = quillBase * d; }
            bool showProt = prot && face;
            if (m.prot.gameObject.activeSelf != showProt) m.prot.gameObject.SetActive(showProt);
            if (showProt) { m.prot.position = hit + N * ToolLift; m.prot.localScale = Vector3.one * (protBase * d); }
            Cursor.visible = !(quill || showProt);
            if (face && !cross && active != null && active.Ruler(out var from))
            {
                var a0 = t.TransformPoint(WoodCuts.OnWood(kept, f, from, ToolLift)); var a1 = aimAt + N * ToolLift; var along = Vector3.ProjectOnPlane(a1 - a0, N);
                m.ToggleRuler(true); m.UpdateRulerScale(d, false); m.UpdateRulerPositions(a0, a1); m.UpdateRuler();
                m.ruler.rotation = Quaternion.LookRotation(along.sqrMagnitude > 1e-8f ? along : A, N);
            }
            else if (face && colour == 0 && !prot) { m.ToggleRuler(true); m.UpdateRulerScale(d, false); m.RulerToWorldPos(hit + N * ToolLift); m.ruler.rotation = Quaternion.LookRotation(A, N); }
            else if (m.ruler.gameObject.activeSelf) m.ToggleRuler(false);
            if (ink && face && !cross && active != null) { previewPts.Clear(); if (active.Preview(previewPts, Aimed)) DrawPreview(item, kept, f, colour, 0); }
            if (ink && cross) for (int i = 0; i < crossCount; i++) { previewPts.Clear(); previewPts.Add(crossFrom[i]); previewPts.Add(crossTo[i]); DrawPreview(item, kept, faceBy[Key(crossFaces[i])], colour, i); }
            if (ink && ReferenceEquals(active, Ball)) BallPreview(cam, item, t, kept, f, colour, face, d, depth); else DrawPanel.HideTag();
            PlacedBalls(cam, item, t, d);
            if (ink && active != null) DrawGuide.Follow(DrawPanel.Mode, active.Step);
            var seen = DrawPanel.Root ? DrawPanel.Seen : (kitSide > 0 ? Rect.MinMaxRect(0, 0, 0, 1) : Rect.MinMaxRect(1, 0, 1, 1));
            float left = kitSide > 0 ? seen.xMax + BandGap : kitRect.xMax + BandGap, right = kitSide > 0 ? kitRect.xMin - BandGap : seen.xMin - BandGap;
            DrawGuide.Show(cam, depth * .99f, left, right, ink);
            return false;
        }
        private static void PanelClick(int result)
        {
            if (result == DrawPanel.Nothing) return;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.buttonClick, .5f, 1f);
            if (result == DrawPanel.ModeChosen) { foreach (var x in modes) x.Reset(); DrawGuide.Restart(); }
        }
        private static void Store(ShipItem item, int colour, Vector2[] path) => StoreOn(item, Face, colour, path);
        private static void StoreOn(ShipItem item, WoodFace on, int colour, Vector2[] path)
        {
            if (path == null || colour <= 0 || ReferenceEquals(active, Measure)) return;
            var why = WoodCuts.Refused(item, 1); if (why != null) { DrawGuide.Say(why); return; }
            var fo = faceBy[Key(on)]; float cut = Rules.DrawDepthOf(DrawPanel.Depth, Rules.DrawDepthSteps(2 * fo.half)); bool deep = cut > 0 && path.Length > 0;
            float floor = deep ? WoodCuts.Height(WoodCuts.CutModel(item), fo, path[0]) - fo.side * cut : 0;
            if (WoodCuts.AddMark(item, on.view, on.side, colour, path, deep, floor)) Write();
        }
        private static float BallHeight(WoodCuts.Face fb, float top, float far)
        {
            float cut = Rules.DrawDepthOf(DrawPanel.Depth, Rules.DrawDepthSteps(2 * fb.half));
            return cut > 0 ? top - fb.side * cut : (top + far) / 2;
        }
        private static void BallClicked(ShipItem item, Rules.ShapeModel kept, WoodCuts.Face f, int colour, int before)
        {
            if (before == 0) { if (Ball.Step == 1) { ballFace = Face; ballTop = WoodCuts.Height(kept, f, Ball.Centre); ballFar = WoodCuts.Far(kept, f, Ball.Centre); Write(); } return; }
            if (!Ball.Take() || colour <= 0) return;
            var fb = faceBy[Key(ballFace)]; ballCentre = fb.shape.At(Ball.Centre, BallHeight(fb, ballTop, ballFar));
            var why = WoodCuts.Refused(item, 1); if (why != null) { DrawGuide.Say(why); return; }
            if (WoodCuts.AddBall(item, ballFace.view, ballFace.side, colour, ballCentre, Ball.Radius)) Write();
        }
        private static Matrix4x4 Overlay(Vector3 eye, float s) => Matrix4x4.Translate(eye) * Matrix4x4.Scale(new Vector3(s, s, s)) * Matrix4x4.Translate(-eye);
        private static void Quad(List<Vector3> v, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 e)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(e);
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i); tri.Add(i + 3); tri.Add(i + 2);
        }
        private static void Ring(List<Vector3> v, List<int> tri, Vector3 c, Vector3 u, Vector3 w, float r, float width, int steps)
        {
            float h = width / 2; var n = Vector3.Cross(u, w).normalized * h;
            for (int k = 0; k < steps; k++)
            {
                float a0 = k * 2 * Mathf.PI / steps, a1 = (k + 1) * 2 * Mathf.PI / steps;
                Vector3 d0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1), p0 = c + d0 * r, p1 = c + d1 * r;
                Quad(v, tri, p0 - d0 * h, p0 + d0 * h, p1 + d1 * h, p1 - d1 * h);
                Quad(v, tri, p0 - n, p0 + n, p1 + n, p1 - n);
            }
        }
        private static void Dash(Vector3 from, Vector3 to, Vector3 eye, float width)
        {
            var along = to - from; if (along.sqrMagnitude < 1e-10f) return;
            var across = Vector3.Cross(along, eye - (from + to) / 2); if (across.sqrMagnitude < 1e-14f) return;
            across = across.normalized * (width / 2);
            for (int i = 0; i < Dashes; i += 2) { Vector3 a = from + along * ((float)i / Dashes), b = from + along * ((float)(i + 1) / Dashes); Quad(ballV, ballT, a - across, a + across, b + across, b - across); }
        }
        private static void Dot(Vector3 at, Vector3 eye, float radius)
        {
            var look = eye - at; if (look.sqrMagnitude < 1e-12f) return; look.Normalize();
            var x = Vector3.Cross(look, Mathf.Abs(look.y) < .9f ? Vector3.up : Vector3.right).normalized * radius; var y = Vector3.Cross(look, x);
            int start = ballV.Count; ballV.Add(at);
            for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; ballV.Add(at + x * Mathf.Cos(a) + y * Mathf.Sin(a)); }
            for (int k = 0; k < 8; k++) { int p = start + 1 + k, q = start + 1 + (k + 1) % 8; ballT.Add(start); ballT.Add(p); ballT.Add(q); ballT.Add(start); ballT.Add(q); ballT.Add(p); }
        }
        private static void BallPreview(Camera cam, ShipItem item, Transform t, Rules.ShapeModel kept, WoodCuts.Face f, int colour, bool face, float d, float depth)
        {
            var lines = MapChartTextureRenderer.instance ? MapChartTextureRenderer.instance.lineColors : null; bool placing = Ball.Step > 0;
            if (lines == null || lines.Length < 2 || !placing && !face) { DrawPanel.HideTag(); return; }
            var fb = placing ? faceBy[Key(ballFace)] : f; var q = placing ? Ball.Centre : Aimed;
            float top = placing ? ballTop : WoodCuts.Height(kept, f, q), far = placing ? ballFar : WoodCuts.Far(kept, f, q), h = BallHeight(fb, top, far);
            Vector3 surface = fb.o + fb.a * q.x + fb.c * q.y + fb.n * top, centre = fb.o + fb.a * q.x + fb.c * q.y + fb.n * h;
            float radius = placing ? (Aimed - Ball.Centre).magnitude : 0, width = Rules.CutInkWidth;
            ballV.Clear(); ballT.Clear(); var eye = t.InverseTransformPoint(cam.transform.position);
            Dash(surface, centre, eye, width); Dot(centre, eye, width * BallDot);
            if (radius > 0) { Ring(ballV, ballT, centre, fb.a, fb.c, radius, width, RingSteps); Ring(ballV, ballT, centre, fb.a, fb.n, radius, width, RingSteps); Ring(ballV, ballT, centre, fb.c, fb.n, radius, width, RingSteps); }
            if (!ballMesh) { ballMesh = new Mesh { name = "wood ball preview" }; ballMesh.MarkDynamic(); }
            ballMesh.Clear(); ballMesh.SetVertices(ballV); ballMesh.SetTriangles(ballT, 0);
            var ep = cam.transform.position; var fwd = cam.transform.forward;
            float most = Mathf.Max(Vector3.Dot(t.TransformPoint(centre) - ep, fwd) + Mathf.Max(radius, width * BallDot), Vector3.Dot(t.TransformPoint(surface) - ep, fwd));
            if (most > 1e-4f) Graphics.DrawMesh(ballMesh, Overlay(ep, BallNear * d / most) * t.localToWorldMatrix, lines[Mathf.Clamp(colour, 1, lines.Length - 1)], item.gameObject.layer, cam);
            DrawPanel.ShowTag(cam, t.TransformPoint(surface), t.TransformPoint(centre), t.TransformPoint(fb.o + fb.a * Aimed.x + fb.c * Aimed.y + fb.n * top), placing, width * BallDot * t.lossyScale.x, radius * t.lossyScale.x, depth, Mathf.RoundToInt(Mathf.Abs(top - h) * 100));
        }
        private static void PlacedBalls(Camera cam, ShipItem item, Transform t, float d)
        {
            var r = WoodCuts.Of(item); int edits = r != null ? r.edits : -1;
            if (!ReferenceEquals(ballsFor, item) || ballsEdits != edits)
            {
                ballsFor = item; ballsEdits = edits; ballsAt.Clear(); ballsColours.Clear();
                bool any = false; if (r != null) foreach (var k in r.marks) if (k.ball) { any = true; break; }
                if (any)
                {
                    var kept = WoodCuts.CutModel(item); var used = kept != null ? Rules.ShapeBallsUsed(kept) : null;
                    var colours = new SortedDictionary<int, List<int>>(); ballsV.Clear(); float w = Rules.CutInkWidth * FaintShare;
                    for (int i = 0; i < r.marks.Count; i++)
                    {
                        var k = r.marks[i]; if (!k.ball || used != null && i < used.Length && used[i]) continue;
                        var fb = faceBy[2 * Mathf.Clamp(k.view, 0, faceViews - 1) + (k.side > 0 ? 1 : 0)]; var c = WoodCuts.ToItem(item, k.centre);
                        if (!colours.TryGetValue(k.colour, out var tris)) colours[k.colour] = tris = new List<int>();
                        Ring(ballsV, tris, c, fb.a, fb.c, k.radius, w, FaintSteps); Ring(ballsV, tris, c, fb.a, fb.n, k.radius, w, FaintSteps); Ring(ballsV, tris, c, fb.c, fb.n, k.radius, w, FaintSteps);
                        ballsAt.Add(new Vector4(c.x, c.y, c.z, k.radius));
                    }
                    if (ballsAt.Count > 0)
                    {
                        if (!ballsMesh) ballsMesh = new Mesh { name = "wood balls placed" };
                        ballsMesh.Clear(); ballsMesh.indexFormat = ballsV.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                        ballsMesh.SetVertices(ballsV); ballsMesh.subMeshCount = colours.Count; int sub = 0;
                        foreach (var kv in colours) { ballsMesh.SetTriangles(kv.Value, sub++); ballsColours.Add(kv.Key); }
                    }
                }
            }
            if (ballsAt.Count == 0 || !ballsMesh) return;
            var lines = MapChartTextureRenderer.instance ? MapChartTextureRenderer.instance.lineColors : null; if (lines == null || lines.Length < 2) return;
            var ep = cam.transform.position; var fwd = cam.transform.forward; float most = 0;
            for (int i = 0; i < ballsAt.Count; i++) { var b = ballsAt[i]; most = Mathf.Max(most, Vector3.Dot(t.TransformPoint(new Vector3(b.x, b.y, b.z)) - ep, fwd) + b.w); }
            if (most <= 1e-4f) return;
            var at = Overlay(ep, BallNear * d / most) * t.localToWorldMatrix;
            for (int i = 0; i < ballsColours.Count; i++) Graphics.DrawMesh(ballsMesh, at, lines[Mathf.Clamp(ballsColours[i], 1, lines.Length - 1)], item.gameObject.layer, cam, i);
        }
        private static void Write() { if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.write, 1f, UnityEngine.Random.Range(.9f, 1.1f)); }
        private static void DrawPreview(ShipItem item, Rules.ShapeModel kept, WoodCuts.Face f, int colour, int slot)
        {
            var lines = MapChartTextureRenderer.instance ? MapChartTextureRenderer.instance.lineColors : null; if (lines == null || lines.Length < 2) return;
            var preview = previews[slot]; if (!preview) { previews[slot] = preview = new Mesh { name = "wood mark preview" }; preview.MarkDynamic(); }
            if (f.pole && previewPts.Count == 2) { var a = previewPts[0]; var b = previewPts[1]; previewPts.Clear(); for (int i = 0; i <= 16; i++) previewPts.Add(a + (b - a) * (i / 16f)); }
            int key = Key(new WoodFace(f.view, f.side));
            if (slot == 0 && (!ReferenceEquals(heightsOf, kept) || heightsKey != key)) { heightsQ.Clear(); heightsH.Clear(); if (!ReferenceEquals(heightsOf, kept)) heightsOf = kept; heightsKey = key; }
            previewAt.Clear();
            for (int i = 0; i < previewPts.Count; i++)
            {
                var q = previewPts[i]; float h;
                if (slot == 0 && i < heightsQ.Count && heightsQ[i] == q) h = heightsH[i];
                else
                {
                    h = WoodCuts.Height(kept, f, q);
                    if (slot == 0) { if (i < heightsQ.Count) { heightsQ[i] = q; heightsH[i] = h; } else { heightsQ.Add(q); heightsH.Add(h); } }
                }
                previewAt.Add(new Vector3(q.x, q.y, h));
            }
            previewV.Clear(); previewT.Clear();
            WoodCuts.Ribbon(f, previewAt, previewAt.Count, previewV, null, previewT);
            preview.Clear(); preview.SetVertices(previewV); preview.SetTriangles(previewT, 0);
            Graphics.DrawMesh(preview, item.transform.localToWorldMatrix, lines[Mathf.Clamp(colour, 1, lines.Length - 1)], item.gameObject.layer);
        }
    }

    internal static class PlankCut
    {
        internal static ShipItem LastCut; internal static string LastRefusal; internal static int LastLeftovers;
        internal static ShipItem Aimed { get; private set; }
        internal static int AimedPiece { get; private set; } = -1;
        private static ShipItem chopping; private static int chopPiece = -1;
        private static Material tint; private static bool tintTried;
        internal static bool Cuttable(ShipItem item)
        {
            if (!item || !item.sold || item.held || !(WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item))) return false;
            var copy = item.itemRigidbodyC;
            return copy && !copy.GetCurrentInventorySlot() && !copy.GetCurrentBox() && !copy.inStove && PoleBrace.Braced != item;
        }
        internal static string BlockReason(ShipItem item)
        {
            if (item.nailed) return Rules.CutNailed;
            if (WoodShape.IsBent(item)) return Rules.BendStraightFirst;
            if (PoleCarry.Riding(item) || PoleCarry.Carries(item) || PoleCarry.ThingsOn(item, false)) return Rules.CutLoaded;
            return WoodCuts.Marked(item) ? null : Rules.CutNoPath;
        }
        internal static bool AimsAt(ShipItem item) => item && ReferenceEquals(Aimed, item) && AimedPiece >= 0;
        internal static void Tint(GoPointer pointer)
        {
            var held = pointer ? pointer.GetHeldItem() as ShipItem : null; ShipItem item = null; int part = -1;
            if (WoodCuts.Count > 0 && GameState.playing && PalletCut.Hatchet(held))
            {
                item = pointer.GetPointedAtItem();
                if (item && !item.nailed && Cuttable(item) && WoodCuts.Marked(item)) part = WoodCuts.PieceAt(item, pointer);
            }
            if (part < 0) { if (!ReferenceEquals(Aimed, null)) Aimed = null; AimedPiece = -1; return; }
            if (!ReferenceEquals(Aimed, item)) Aimed = item;
            AimedPiece = part;
            var m = TintMaterial(pointer);
            if (m) WoodCuts.DrawTint(item, part, m);
        }
        internal static Material TintMaterial(GoPointer pointer)
        {
            if (!tint && !tintTried) { tintTried = true; tint = MakeTint(pointer); }
            return tint;
        }
        private static Material MakeTint(GoPointer pointer)
        {
            var targeter = pointer ? pointer.GetTargeter() : null;
            var source = targeter && WoodFields.TargeterMaterial != null ? WoodFields.TargeterMaterial(targeter) : null;
            var c = Rules.CutTint; Material m;
            if (source)
            {
                m = new Material(source) { name = WoodCuts.TintName };
                if (m.HasProperty("_Color")) { float a = m.color.a; m.color = new Color(c.r, c.g, c.b, a > 0 && a < 1 ? a : c.a); }
                else if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
                return m;
            }
            var shader = Shader.Find("Sprites/Default"); if (!shader) { Plugin.Log?.LogWarning("The hatchet's aim on cut wood shows no tint: no material for it."); return null; }
            return new Material(shader) { name = WoodCuts.TintName, color = c };
        }
        internal static void Begin(ShipItemAxe axe)
        {
            if (!axe || !axe.sold || !axe.held || !GameState.playing) return;
            var piece = axe.held.GetPointedAtItem(); if (!Cuttable(piece)) return;
            string reason = BlockReason(piece);
            int part = reason == null ? WoodCuts.PieceAt(piece, axe.held) : -1;
            if (reason == null && part < 0) reason = Rules.CutNoPath;
            LastRefusal = reason;
            if (reason != null) { Notice.Show(reason); return; }
            chopping = piece; chopPiece = part;
            WoodFields.Chopped(axe) = piece;
        }
        internal static void Cut(ShipItem piece)
        {
            if (!GameState.playing || !Cuttable(piece)) return;
            string reason = BlockReason(piece);
            int part = AimsAt(piece) ? AimedPiece : ReferenceEquals(chopping, piece) ? chopPiece : -1;
            if (reason == null && part < 0) reason = Rules.CutNoPath;
            LastRefusal = reason;
            if (reason != null) { Notice.Show(reason); return; }
            bool pole = WoodPoles.IsPole(piece);
            var area = WaterEntry.CoverEvents.WorldBounds(piece);
            float massBefore = piece.mass;
            WoodCuts.Frame(piece, out var o, out var q);
            reason = WoodCuts.Chop(piece, part, out int leftovers); LastRefusal = reason;
            if (reason != null) { Notice.Show(reason); return; }
            chopping = null; chopPiece = -1; Aimed = null; AimedPiece = -1;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, .25f);
            if (!pole) { var s = WoodPlanks.Shape(piece); s.end = true; piece.health = Rules.PlankCode(s); }
            var pose = WoodCuts.PoseOf(piece, o, q, WoodCuts.ShapeOf(piece));
            if (pole) WoodPoles.ApplyLength(piece); else { WoodPlanks.ApplyLook(piece); WoodPoles.ResetLean(piece); }
            WoodPallets.Place(piece, pose);
            WoodPoles.ForgetRest(piece);
            area.Encapsulate(WaterEntry.CoverEvents.WorldBounds(piece));
            WaterEntry.CoverEvents.RecheckBeneath(piece, area);
            LastCut = piece; LastLeftovers = leftovers;
            string size = pole ? WoodPoles.SizeText(piece) : WoodPlanks.SizeText(piece);
            Plugin.Log?.LogInfo((pole ? "Wood pole" : "Wood plank") + " cut: the piece aimed at chopped off" + (leftovers > 0 ? ", " + leftovers + " piece(s) left over gone with it" : "")
                + ": now " + size + ", " + Rules.WeightLabel(piece.mass, false) + " (was " + Rules.WeightLabel(massBefore, false) + "), " + (WoodCuts.Of(piece)?.marks.Count ?? 0) + " mark(s).");
        }
    }
    [HarmonyPatch(typeof(ShipItemInkSet), "AllowOnItemClick")] internal static class PlankKitPointPatch
    { static void Postfix(GoPointerButton lookedAtButton, ref bool __result) { if (!__result && DrawView.Markable(lookedAtButton as ShipItem)) __result = true; } }
    [HarmonyPatch(typeof(ShipItem), "OnItemClick")] internal static class PlankKitClickPatch
    {
        static bool Prefix(ShipItem __instance, PickupableItem heldItem, ref bool __result)
        {
            if (!(heldItem is ShipItemInkSet) || !DrawView.Markable(__instance)) return true;
            DrawView.Open(__instance, heldItem); __result = false; return false;
        }
    }
    [HarmonyPatch(typeof(MapTableCamera), "Update")] internal static class PlankViewPatch
    { static bool Prefix(MapTableCamera __instance) => DrawView.Step(__instance); }
    internal static class PlankViewEscapePatch { internal static bool Prefix(bool __runOriginal) => DrawView.Escape(__runOriginal); }
}
