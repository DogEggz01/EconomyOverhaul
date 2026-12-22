using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Crest;
using HarmonyLib;
using UnityEngine;

namespace EconomyOverhaul
{
    using WoodPlanksShared = WoodPlanks;
    using ObjMeshShared = ObjMesh;
    using WoodPolesShared = WoodPoles;
    using PoleCarryShared = PoleCarry;
    using WoodPalletsShared = WoodPallets;
    using CustomShipPaintCompatShared = CustomShipPaintCompat;
    using WoodCutsShared = WoodCuts;
    public static partial class Rules
    {
        public static int PlanksPerPercent(int boatPrice, double capacity, double lumberValue)
        {
            double planks = boatPrice > 0 && lumberValue > 0 ? boatPrice * 3.5 * .01 * capacity * .1 / (lumberValue / 128) : capacity / 120;
            return double.IsNaN(planks) || planks < 1.5 ? 1 : (int)Math.Min(1000000, Math.Round(planks, MidpointRounding.AwayFromZero));
        }
        public const double PlankRepairLeast = .5, PlankRepairMost = 10, PlankRepairStep = .5;
        public static double PlankRepairPercent(double percent) =>
            double.IsNaN(percent) ? PlankRepairLeast : Math.Max(PlankRepairLeast, Math.Min(PlankRepairMost, Math.Round(percent / PlankRepairStep, MidpointRounding.AwayFromZero) * PlankRepairStep));
        public static string PercentText(double percent) => percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        public static string HullHintFixed(double progress, double damage, double percent)
        {
            var lines = HullHint(progress, damage, 1).Split('\n');
            return lines[0] + "\n" + lines[1] + "\nHull repaired per plank: " + PercentText(PlankRepairPercent(percent)) + "%";
        }
        public static bool Caulked(double oakum, double damage, double capacity) =>
            capacity > 0 && damage > 0 && oakum + .01 >= Math.Min(.01, damage) * capacity;
        public static string HullHint(double progress, double damage, int planks)
        {
            int percent = progress >= 1 ? 100 : progress > 0 ? Math.Min(99, (int)Math.Floor(progress * 100 + 1e-4)) : 0;
            return percent + "%\nShip hull damage: " + (damage * 100).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%\nPlanks required to fix 1%: " + planks;
        }
        public static int PlankLook(bool lumber, int i, int k, int j) => lumber ? 8 + 4 * i + j : 4 * i + 2 * k + j;

        public const int PlankLooks = 24, PlankLengthCodes = 37, PlankWidthCodes = 15, PlankMinWidthSteps = -2, PlankMaxWidthSteps = 12, PlankGridSizes = 40, PlankOldGridSizes = 20;
        public const float PlankLength0 = .872f, PlankWidth0 = .152f, PlankThickness = .045f, PlankMass0 = 5;
        public const int PlankBundleCount = 8;
        public const float PlankBundleMass = PlankBundleCount * PlankMass0;
        public const float WoodLeast = .01f, PlankWeightMost = 10, PlankWeightStep = 1, PoleWeightMost = PoleLbPerMetre, PoleWeightStep = .5f;
        public static float WoodWeight(float lb) => float.IsNaN(lb) || lb < WoodLeast ? WoodLeast : lb;
        public static float WeightStep(float value, float step, float most, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = fallback;
            float v = (float)Math.Round(Math.Min(Math.Max(value, 0), most) / step, MidpointRounding.AwayFromZero) * step;
            return v < WoodLeast ? WoodLeast : v;
        }
        public static string WeightLabel(float lb, bool perMetre) =>
            (lb < .095f ? lb.ToString("F2", CultureInfo.InvariantCulture) : lb.ToString("0.#", CultureInfo.InvariantCulture)) + (perMetre ? " lb/m" : " lb");
        public static float PlankBundleWeight(float plankLb) => WoodWeight(PlankBundleCount * plankLb);
        public static bool PalletHolds(bool nailed, bool down, bool nailNeeded) => nailed || !nailNeeded && down;
        public static bool RidesPallet(bool nailed, bool nailNeeded) => nailed || !nailNeeded;
        public static bool PalletLetsGo(bool attached, bool held, bool inSlot, bool nailed, bool nailNeeded) => attached && !held && !inSlot && !RidesPallet(nailed, nailNeeded);
        public const float KnotNailSeconds = 2, KnotSwingSpeed = 550;
        public const float FloatPerLb = 1.25f, SurfaceFloat = 2.15f;
        public const float CrestDragUp = 3, CrestRighting = 8;
        public static bool FloatRightingOff(bool plank, bool placement) => plank && !placement;
        public const float GroupUpKept = .7071068f;
        public static Vector3 GroupUp(Vector3 localUp, bool righted) => righted && localUp.y < GroupUpKept ? localUp.normalized : Vector3.zero;
        public static Vector3 DropUp(Vector3 handUp, bool righted)
        {
            float x = Math.Abs(handUp.x), y = Math.Abs(handUp.y), z = Math.Abs(handUp.z);
            if (!righted || x + y + z == 0) return Vector3.zero;
            if (y >= x && y >= z) return handUp.y > 0 ? Vector3.zero : Vector3.down;
            if (x >= z) return handUp.x > 0 ? Vector3.right : Vector3.left;
            return handUp.z > 0 ? Vector3.forward : Vector3.back;
        }
        public static float HeaveDrag(float bodyUp, float waterUp) => (waterUp - bodyUp) * CrestDragUp;
        public const int RodFloatPoints = 3;
        public static readonly float LiftDepth = SurfaceFloat * (float)Math.Pow(FloatPerLb, 1.0 / 3.0); public static float PointLift(float coeff, float depth, float share) { if (depth <= 0) return 0; float d = Math.Min(depth, LiftDepth); return share * coeff * d * d * d; }
        public static float PointDrag(float pointUp, float waterUp, float share) => share * HeaveDrag(pointUp, waterUp);
        public static int UpAxis(Vector3 up)
        {
            float x = Math.Abs(up.x), y = Math.Abs(up.y), z = Math.Abs(up.z);
            return y >= x && y >= z ? 1 : x >= z ? 0 : 2;
        }
        public static int FloatAxis(Vector3 size, int upAxis)
        {
            int a = upAxis == 0 ? 1 : 0, b = upAxis == 2 ? 1 : 2;
            return size[b] >= size[a] ? b : a;
        }
        public static int FloatPointsOf(Vector3 centre, Vector3 size, Vector3 up, Vector3[] into, int from)
        {
            int u = UpAxis(up), f = FloatAxis(size, u);
            if (size[f] < size[u]) { if (into != null) into[from] = centre; return 1; }
            if (into != null) { var half = Vector3.zero; half[f] = size[f] * .5f; into[from] = centre + half; into[from + 1] = centre; into[from + 2] = centre - half; }
            return RodFloatPoints;
        }
        public static float PointShare(float pieceMass, float groupMass, int points) => groupMass > 0 && points > 0 ? pieceMass / (groupMass * points) : 0;
        public static Vector3 Across(Vector3 lever, Vector3 up) => lever - up * Vector3.Dot(lever, up);
        public static float AxisTurnDrag(float drag, float inertia, float step) => step > 0 ? Math.Min(drag, inertia / step) : drag;
        public static Vector3 TurnDragTorque(Vector3 spin, Vector3 inertia, float drag, float step) =>
            new Vector3(-AxisTurnDrag(drag, inertia.x, step) * spin.x, -AxisTurnDrag(drag, inertia.y, step) * spin.y, -AxisTurnDrag(drag, inertia.z, step) * spin.z);
        public const float CrestNormalStep = .1f;
        public static Vector3 CrestNormal(Vector3 at, Vector3 right, Vector3 ahead, float step)
        {
            var n = Vector3.Cross(at - new Vector3(right.x - step, right.y, right.z), at - new Vector3(ahead.x, ahead.y, ahead.z - step)).normalized;
            n.y = -n.y; return n;
        }
        public static Vector3 BoxInertia(Vector3 size, float mass, Quaternion turn, Vector3 at)
        {
            float x = turn.x, y = turn.y, z = turn.z, w = turn.w, k = mass / 12;
            float a = k * (size.y * size.y + size.z * size.z), b = k * (size.x * size.x + size.z * size.z), c = k * (size.x * size.x + size.y * size.y);
            float r00 = 1 - 2 * (y * y + z * z), r01 = 2 * (x * y - z * w), r02 = 2 * (x * z + y * w);
            float r10 = 2 * (x * y + z * w), r11 = 1 - 2 * (x * x + z * z), r12 = 2 * (y * z - x * w);
            float r20 = 2 * (x * z - y * w), r21 = 2 * (y * z + x * w), r22 = 1 - 2 * (x * x + y * y);
            return new Vector3(r00 * r00 * a + r01 * r01 * b + r02 * r02 * c + mass * (at.y * at.y + at.z * at.z),
                r10 * r10 * a + r11 * r11 * b + r12 * r12 * c + mass * (at.x * at.x + at.z * at.z),
                r20 * r20 * a + r21 * r21 * b + r22 * r22 * c + mass * (at.x * at.x + at.y * at.y));
        }
        public static Vector3 GroupInertia(Vector3 sum, float bodyMass, float groupMass) => groupMass > 0 ? sum * (bodyMass / groupMass) : sum;
        public struct RestBox
        {
            public Vector3 c, x, y, z, h;
            public Vector3 Axis(int k) => k == 0 ? x : k == 1 ? y : z;
            public float Reach(Vector3 l) => h.x * Math.Abs(Vector3.Dot(x, l)) + h.y * Math.Abs(Vector3.Dot(y, l)) + h.z * Math.Abs(Vector3.Dot(z, l));
            public static RestBox Of(Vector3 c, Quaternion turn, Vector3 h) => new RestBox { c = c, x = turn * Vector3.right, y = turn * Vector3.up, z = turn * Vector3.forward, h = h };
        }
        public const float SideOverlap = .05f, TouchGap = .0505f;
        public static bool BoxesTouch(RestBox a, RestBox b, float gap)
        {
            var d = b.c - a.c;
            for (int i = 0; i < 3; i++) if (BoxesApart(a, b, d, a.Axis(i), gap) || BoxesApart(a, b, d, b.Axis(i), gap)) return false;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (BoxesApart(a, b, d, Vector3.Cross(a.Axis(i), b.Axis(j)), gap)) return false;
            return true;
        }
        private static bool BoxesApart(RestBox a, RestBox b, Vector3 d, Vector3 l, float near)
        {
            float s = l.sqrMagnitude;
            return s > 1e-6f && Math.Abs(Vector3.Dot(d, l)) > a.Reach(l) + b.Reach(l) + near * (float)Math.Sqrt(s);
        }
        public struct RidePiece { public RestBox box; public Vector3 at; public float reach, length, radius, halfSide, halfUp; public bool plank, pole, rod, boxed, nailed; public IList<ShapeHull> hulls; public ShapeSkin skin; public Vector2[] section; }
        private sealed class HullBuffer { internal readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), e = new List<Vector3>(); }
        private static readonly HullBuffer hullA = new HullBuffer(), hullB = new HullBuffer();
        public static bool PiecesTouch(RidePiece a, RidePiece b, float gap)
        {
            if (a.hulls == null && b.hulls == null) return BoxesTouch(a.box, b.box, gap);
            int na = a.hulls != null ? a.hulls.Count : 1, nb = b.hulls != null ? b.hulls.Count : 1;
            for (int i = 0; i < na; i++)
            {
                PieceHull(a, i, hullA);
                for (int j = 0; j < nb; j++) { PieceHull(b, j, hullB); if (HullsTouch(hullA, hullB, gap)) return true; }
            }
            return false;
        }
        private static void PieceHull(RidePiece p, int part, HullBuffer h)
        {
            h.v.Clear(); h.n.Clear(); h.e.Clear(); var b = p.box;
            if (p.hulls == null)
            {
                for (int k = 0; k < 8; k++) h.v.Add(b.c + b.x * ((k & 1) == 0 ? -b.h.x : b.h.x) + b.y * ((k & 2) == 0 ? -b.h.y : b.h.y) + b.z * ((k & 4) == 0 ? -b.h.z : b.h.z));
                h.n.Add(b.x); h.n.Add(b.y); h.n.Add(b.z); h.e.Add(b.x); h.e.Add(b.y); h.e.Add(b.z);
                return;
            }
            var s = p.hulls[part];
            for (int k = 0; k < s.v.Length; k++) { var q = s.v[k]; h.v.Add(p.at + b.x * q.x + b.y * q.y + b.z * q.z); }
            for (int k = 0; k < s.n.Length; k++) { var q = s.n[k]; h.n.Add(b.x * q.x + b.y * q.y + b.z * q.z); }
            for (int k = 0; k < s.e.Length; k++) { var q = s.e[k]; h.e.Add(b.x * q.x + b.y * q.y + b.z * q.z); }
        }
        private static bool HullsTouch(HullBuffer a, HullBuffer b, float gap)
        {
            for (int i = 0; i < a.n.Count; i++) if (HullsApart(a.v, b.v, a.n[i], gap)) return false;
            for (int i = 0; i < b.n.Count; i++) if (HullsApart(a.v, b.v, b.n[i], gap)) return false;
            for (int i = 0; i < a.e.Count; i++) for (int j = 0; j < b.e.Count; j++) if (HullsApart(a.v, b.v, Vector3.Cross(a.e[i], b.e[j]), gap)) return false;
            return true;
        }
        private static bool HullsApart(List<Vector3> a, List<Vector3> b, Vector3 l, float gap)
        {
            float s = l.sqrMagnitude; if (s <= 1e-6f) return false;
            float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
            for (int i = 0; i < a.Count; i++) { float d = Vector3.Dot(a[i], l); if (d < a0) a0 = d; if (d > a1) a1 = d; }
            for (int i = 0; i < b.Count; i++) { float d = Vector3.Dot(b[i], l); if (d < b0) b0 = d; if (d > b1) b1 = d; }
            float g = gap * (float)Math.Sqrt(s);
            return b0 - a1 > g || a0 - b1 > g;
        }
        private static Vector3 PieceLocal(RidePiece on, Vector3 w) { var l = w - on.at; return new Vector3(Vector3.Dot(l, on.box.x), Vector3.Dot(l, on.box.y), Vector3.Dot(l, on.box.z)); }
        private static bool OnSkin(RidePiece on, RidePiece item, float near)
        {
            var s = on.skin; var q = PieceLocal(on, item.at); int best = -1; float gap = float.MaxValue;
            for (int f = 0; f < s.Count; f++)
            {
                float d = Vector3.Dot(s.normal[f], q) - s.offset[f]; if (Math.Abs(d) > near) continue;
                float o = s.Off(f, q); if (o > near) continue;
                float g = o > 0 ? (float)Math.Sqrt(d * d + o * o) : Math.Abs(d);
                if (g < gap) { gap = g; best = f; }
            }
            return best >= 0 && -Vector3.Dot(BoxLocal(on.box, item.box.z), s.normal[best]) > .9f;
        }
        public static RidePiece Ride(Vector3 at, Quaternion turn, bool boxed, Vector3 centre, Vector3 size)
        {
            var h = boxed ? size * .5f : Vector3.zero;
            return new RidePiece { at = at, boxed = boxed, reach = h.magnitude, box = RestBox.Of(boxed ? at + turn * centre : at, turn, h) };
        }
        private static Vector3 BoxLocal(RestBox b, Vector3 v) => new Vector3(Vector3.Dot(v, b.x), Vector3.Dot(v, b.y), Vector3.Dot(v, b.z));
        public static bool OnBoxFace(RidePiece on, RidePiece item, float near)
        {
            if (!on.boxed) return false;
            if (on.skin != null) return OnSkin(on, item, near);
            var q = BoxLocal(on.box, item.at - on.box.c); var into = BoxLocal(on.box, item.box.z); var h = on.box.h;
            int face = -1; float gap = float.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                if (Math.Abs(q[k]) > h[k] + near) return false;
                float g = Math.Abs(h[k] - Math.Abs(q[k])); if (g < gap) { gap = g; face = k; }
            }
            return gap <= near && (q[face] >= 0 ? -into[face] : into[face]) > .9f;
        }
        public static bool OnPoleSide(RidePiece pole, RidePiece item, float near)
        {
            if (pole.skin != null) return OnSkin(pole, item, near);
            var q = BoxLocal(pole.box, item.at - pole.at); var into = BoxLocal(pole.box, item.box.z); float half = pole.radius + near;
            if (Math.Abs(q.x) > half || Math.Abs(q.y) > half || q.z > near || q.z < -pole.length - near) return false;
            if (q.z <= -pole.length + .01f && into.z > .9f || q.z >= -.01f && into.z < -.9f) return true;
            var toLine = new Vector3(-q.x, -q.y, 0);
            return toLine.magnitude > .01f && Vector3.Dot(into, toLine.normalized) > .7f;
        }
        public static bool FaceOn(RidePiece on, RidePiece item, float near) => on.plank ? OnBoxFace(on, item, near) : on.pole && OnPoleSide(on, item, near);
        public static bool Beneath(RidePiece piece, RidePiece thing, float near) => piece.boxed && thing.boxed && thing.box.c.y + thing.box.Reach(Vector3.up) <= piece.box.c.y - piece.box.Reach(Vector3.up) + near;
        public static bool Rides(RidePiece on, RidePiece item, float gap)
        {
            float r = on.reach + 2 * gap + item.reach;
            return (!on.boxed || (item.at - on.box.c).sqrMagnitude <= r * r) && FaceOn(on, item, gap);
        }
        public static bool Touching(RidePiece a, RidePiece b, float gap)
        {
            if (!a.boxed || !b.boxed) return false;
            float m = a.reach + b.reach + gap;
            return (b.box.c - a.box.c).sqrMagnitude <= m * m && PiecesTouch(a, b, gap);
        }
        public static List<List<int>> TouchParts(int count, Func<int, int, bool> touch)
        {
            var parts = new List<List<int>>(); var seen = new bool[count]; var open = new Queue<int>();
            for (int s = 0; s < count; s++)
            {
                if (seen[s]) continue;
                var part = new List<int>(); seen[s] = true; open.Enqueue(s);
                while (open.Count > 0)
                {
                    int i = open.Dequeue(); part.Add(i);
                    for (int j = 0; j < count; j++) if (!seen[j] && touch(i, j)) { seen[j] = true; open.Enqueue(j); }
                }
                parts.Add(part);
            }
            return parts;
        }
        public const string GroupsHead = "g1";
        public static string GroupsWrite(IEnumerable<IList<int>> groups)
        {
            var text = new System.Text.StringBuilder(GroupsHead);
            foreach (var g in groups)
            {
                if (g == null || g.Count < 2) continue;
                text.Append('\n');
                for (int i = 0; i < g.Count; i++) { if (i > 0) text.Append(' '); text.Append(g[i].ToString(CultureInfo.InvariantCulture)); }
            }
            return text.ToString();
        }
        public static List<List<int>> GroupsRead(string text, out bool known)
        {
            var groups = new List<List<int>>(); known = false;
            if (string.IsNullOrEmpty(text)) return groups;
            var lines = text.Split('\n');
            if (lines[0].Trim() != GroupsHead) return groups;
            known = true;
            var taken = new HashSet<int>();
            for (int l = 1; l < lines.Length; l++)
            {
                var g = new List<int>();
                foreach (var part in lines[l].Split(new[] { ' ', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id > 0 && taken.Add(id)) g.Add(id);
                if (g.Count >= 2) groups.Add(g); else foreach (var id in g) taken.Remove(id);
            }
            return groups;
        }
        public const float TapLongest = .6f;
        public const float GroupGap = .0205f, SwingDepth = 60, SwingSpeed = 550, SwingTime = 2 * SwingDepth / SwingSpeed;
        public static float SwingAngle(float t) => t <= 0 || t >= SwingTime ? 0 : -SwingSpeed * Math.Min(t, SwingTime - t);
        public struct KeyTap
        {
            private bool down, spoiled; private float at;
            public bool Step(bool held, bool spoil, float now)
            {
                if (held)
                {
                    if (!down) { down = true; spoiled = false; at = now; }
                    if (spoil || now - at > TapLongest) spoiled = true;
                    return false;
                }
                bool act = down && !spoiled; down = false; spoiled = false;
                return act;
            }
        }
        public const string GroupTooFew = "At least 2 pieces", GroupFixFirst = "Nail or attach it first", GroupCantHere = "Can't group it here",
            GroupMixed = "All on one ship, or all off ships", GroupEnded = "Left the group: the group ended";
        public static string GroupSelected(int count, string make) => "Selected " + count + (count >= 2 ? ": " + make + " makes the group" : "");
        public static string GroupUnselected(int count) => "Unselected (" + count + " selected)";
        public static string GroupMade(int count) => "Group made: " + count + " pieces";
        public static string GroupAdded(int count) => "Added to the group: " + count + " pieces";
        public static string GroupApart(int count) => "Not touching: " + count + (count == 1 ? " piece" : " pieces");
        public static string GroupLeft(int left, int groups) =>
            groups == 0 ? GroupEnded : groups > 1 ? "Left the group: it split in " + (groups == 2 ? "two" : groups.ToString(CultureInfo.InvariantCulture)) : "Left the group (" + left + " left)";
        public static List<(string key, string what)> GroupHintLines(string select, string make, bool grouped, bool selected, int count, bool onGroup)
        {
            var lines = new List<(string, string)> { (select, grouped ? "leave group" : selected ? "unselect" : "group") };
            if (count > 0) lines.Add((make, onGroup ? "add to this group" : "make group (" + count + ")"));
            return lines;
        }
        public const int GroupNone = 0, GroupRider = 1, GroupBase = 2, GroupHeld = 3, GroupLoose = 4, GroupLinkTop = 16383, GroupWhole = 16777216;
        public const float GroupRiderMark = -1048576, GroupBaseMark = -2097152, GroupHeldMark = -2097153, GroupLooseMark = -3145728;
        public struct GroupRecord { public int kind, baseId, linkId, up; }
        public static int UpCode(Vector3 up)
        {
            float x = Math.Abs(up.x), y = Math.Abs(up.y), z = Math.Abs(up.z), sum = x + y + z;
            if (!(sum > 0) || float.IsInfinity(sum)) return 0;
            if (y >= x && y >= z) return up.y > 0 ? 3 : 4;
            if (x >= z) return up.x > 0 ? 1 : 2;
            return up.z > 0 ? 5 : 6;
        }
        public static Vector3 UpOf(int code) => code == 1 ? Vector3.right : code == 2 ? Vector3.left : code == 3 ? Vector3.up : code == 4 ? Vector3.down : code == 5 ? Vector3.forward : code == 6 ? Vector3.back : Vector3.zero;
        public static void GroupWrite(GroupRecord r, out float ev2, out float ev3, out float ev4)
        {
            ev2 = ev3 = ev4 = 0;
            if (r.kind == GroupLoose) ev4 = GroupLooseMark;
            else if (r.kind == GroupBase || r.kind == GroupHeld) { ev2 = r.up >= 0 && r.up <= 6 ? r.up : 0; ev4 = r.kind == GroupHeld ? GroupHeldMark : GroupBaseMark; }
            else if (r.kind == GroupRider && r.baseId > 0)
            {
                int b = r.baseId, l = r.linkId > 0 ? r.linkId : 0;
                ev2 = (b & 0xFFFF) | ((l & 0xFF) << 16);
                ev3 = ((b >> 16) & 0x7FFF) | (((l >> 8) & 0x1FF) << 15);
                ev4 = GroupRiderMark - ((l >> 17) & GroupLinkTop);
            }
        }
        private static bool Whole(float f) => !float.IsNaN(f) && !float.IsInfinity(f) && f == Math.Floor(f);
        public static GroupRecord GroupRead(float ev2, float ev3, float ev4)
        {
            var none = new GroupRecord();
            if (!Whole(ev2) || !Whole(ev3) || !Whole(ev4)) return none;
            if (ev4 == GroupLooseMark) return ev2 == 0 && ev3 == 0 ? new GroupRecord { kind = GroupLoose } : none;
            if (ev4 == GroupBaseMark || ev4 == GroupHeldMark) return ev3 == 0 && ev2 >= 0 && ev2 <= 6 ? new GroupRecord { kind = ev4 == GroupHeldMark ? GroupHeld : GroupBase, up = (int)ev2 } : none;
            if (ev4 > GroupRiderMark || ev4 < GroupRiderMark - GroupLinkTop || ev2 < 0 || ev2 >= GroupWhole || ev3 < 0 || ev3 >= GroupWhole) return none;
            int a = (int)ev2, c = (int)ev3, top = (int)(GroupRiderMark - ev4);
            int baseId = (a & 0xFFFF) | ((c & 0x7FFF) << 16);
            return baseId > 0 ? new GroupRecord { kind = GroupRider, baseId = baseId, linkId = (a >> 16) | ((c >> 15) << 8) | (top << 17) } : none;
        }
        public const int PointerMask = -67713029;
        public const float PlankMinLength = .5f, PlankMaxLength = 4, PlankLengthStep = .1f, PlankWidthStep = .25f, PlankGridStep = .05f;
        public const int PlankMaxThickSteps = PlankGridSizes, PlankGridCodes = PlankOldGridSizes + 1, PlankThickCodes = PlankMaxThickSteps + 1, PlankCodeSpan = PlankLooks * PlankLengthCodes * PlankWidthCodes * 2, PlankBaseSpan = PlankLooks * PlankLengthCodes * 2;
        public struct PlankShape { public int look, length, width, grid, thick; public bool end; }
        public static bool PlankTable(bool sold, bool nailed, bool placement, bool wallItemHeld) => sold && nailed && placement && !wallItemHeld;
        public const float PlankShortest = .15f, PlankFineStep = .05f;
        public const int PlankFineLengths = 42, PlankFineStart = 1000, PlankWidthKinds = PlankWidthCodes + PlankGridSizes, PlankFineSpan = PlankLooks * 2 * PlankWidthKinds * PlankThickCodes,
            PlankFineBottom = -(PlankFineStart + PlankFineLengths * PlankFineSpan - 1), PlankAllLengths = PlankLengthCodes + PlankFineLengths;
        public static int PlankFives(int code)
        {
            if (code >= 1 && code < PlankLengthCodes) return PlankFivesOf(PlankMinLength) + 2 * (code - 1);
            if (code < PlankLengthCodes || code >= PlankAllLengths) return 0;
            int k = code - PlankLengthCodes, below = PlankFivesOf(PlankMinLength) - PlankFivesOf(PlankShortest);
            return k < below ? PlankFivesOf(PlankShortest) + k : PlankFivesOf(PlankMinLength) + 1 + 2 * (k - below);
        }
        public static int PlankFivesOf(float metres) => (int)Math.Round(metres / PlankFineStep);
        public static int PlankCodeOfFives(int fives)
        {
            int least = PlankFivesOf(PlankShortest), half = PlankFivesOf(PlankMinLength);
            fives = Clamp(fives, least, PlankFivesOf(PlankMaxLength));
            if (fives < half) return PlankLengthCodes + fives - least;
            if ((fives - half) % 2 == 0) return 1 + (fives - half) / 2;
            return PlankLengthCodes + half - least + (fives - half - 1) / 2;
        }
        public static float PlankCode(PlankShape s)
        {
            int grid = Clamp(s.grid, 0, PlankGridSizes), thick = Clamp(s.thick, 0, PlankMaxThickSteps), look = Clamp(s.look, 0, PlankLooks - 1), length = Clamp(s.length, 0, PlankAllLengths - 1), end = s.end ? 1 : 0;
            if (length >= PlankLengthCodes)
            {
                int kind = grid > 0 ? PlankWidthCodes + grid - 1 : (Clamp(s.width, PlankMinWidthSteps, PlankMaxWidthSteps) + PlankWidthCodes) % PlankWidthCodes;
                return -(PlankFineStart + look + PlankLooks * (end + 2 * (kind + PlankWidthKinds * (thick + PlankThickCodes * (length - PlankLengthCodes)))));
            }
            if (grid > 0 && (grid > PlankOldGridSizes || thick > PlankOldGridSizes))
                return PlankGridStart + ((grid - 1) * PlankThickCodes + thick) * PlankBaseSpan + look + PlankLooks * (length + PlankLengthCodes * end);
            int field = grid > 0 ? 0 : (Clamp(s.width, PlankMinWidthSteps, PlankMaxWidthSteps) + PlankWidthCodes) % PlankWidthCodes;
            int lower = look + PlankLooks * (length + PlankLengthCodes * (field + PlankWidthCodes * end));
            return thick > PlankOldGridSizes ? PlankThickStart + (thick - PlankGridCodes) * PlankCodeSpan + lower : lower + PlankCodeSpan * (thick + PlankGridCodes * grid);
        }
        public const int PlankOldTopCode = PlankCodeSpan * PlankGridCodes * PlankGridCodes - 1, PlankThickStart = PlankOldTopCode + 1,
            PlankGridStart = PlankThickStart + (PlankMaxThickSteps - PlankOldGridSizes) * PlankCodeSpan, PlankTopCode = PlankGridStart + PlankGridSizes * PlankThickCodes * PlankBaseSpan - 1;
        public static PlankShape PlankDecode(double health)
        {
            if (double.IsNaN(health) || double.IsInfinity(health) || health < PlankFineBottom || health > PlankTopCode) return default;
            int c = (int)Math.Round(health);
            if (c < 0)
            {
                int f = -c - PlankFineStart; if (f < 0) return default;
                int fineLook = f % PlankLooks; f /= PlankLooks; bool fineEnd = f % 2 == 1; f /= 2;
                int kind = f % PlankWidthKinds; f /= PlankWidthKinds;
                return new PlankShape { look = fineLook, end = fineEnd, thick = f % PlankThickCodes, length = PlankLengthCodes + f / PlankThickCodes, grid = kind >= PlankWidthCodes ? kind - PlankWidthCodes + 1 : 0,
                    width = kind >= PlankWidthCodes ? 0 : kind <= PlankMaxWidthSteps ? kind : kind - PlankWidthCodes };
            }
            if (c >= PlankGridStart)
            {
                c -= PlankGridStart; int b = c % PlankBaseSpan, pair = c / PlankBaseSpan;
                return new PlankShape { look = b % PlankLooks, length = b / PlankLooks % PlankLengthCodes, end = b / (PlankLooks * PlankLengthCodes) == 1, grid = pair / PlankThickCodes + 1, thick = pair % PlankThickCodes };
            }
            int thickAbove = 0;
            if (c >= PlankThickStart) { c -= PlankThickStart; thickAbove = PlankGridCodes + c / PlankCodeSpan; c %= PlankCodeSpan; }
            int look = c % PlankLooks; c /= PlankLooks;
            int length = c % PlankLengthCodes; c /= PlankLengthCodes;
            int width = c % PlankWidthCodes; c /= PlankWidthCodes;
            int top = c / 2, grid = top / PlankGridCodes;
            return new PlankShape { look = look, length = length, width = grid > 0 ? 0 : width <= PlankMaxWidthSteps ? width : width - PlankWidthCodes, grid = grid, end = c % 2 == 1, thick = thickAbove > 0 ? thickAbove : top % PlankGridCodes };
        }
        private static int Clamp(int x, int lo, int hi) => x < lo ? lo : x > hi ? hi : x;
        public static float PlankLength(int code) { int f = PlankFives(code); return f <= 0 ? PlankLength0 : (float)Math.Round(f * (double)PlankFineStep, 2); }
        public static int PlankLengthStepped(int code, int step)
        {
            if (step == 0) return code;
            int f = PlankFives(code);
            if (f <= 0) f = step > 0 ? (int)Math.Floor(PlankLength0 / PlankFineStep + 1e-6) + step : (int)Math.Ceiling(PlankLength0 / PlankFineStep - 1e-6) + step;
            else f += step;
            return PlankCodeOfFives(f);
        }
        public static float PlankWidth(int steps) => PlankWidth0 * (1 + PlankWidthStep * Clamp(steps, PlankMinWidthSteps, PlankMaxWidthSteps));
        public static float PlankGrid(int size) => PlankGridStep * Clamp(size, 1, PlankGridSizes);
        public static float PlankWidth(PlankShape s) => s.grid > 0 ? PlankGrid(s.grid) : PlankWidth(s.width);
        public static float PlankThick(int thick) => thick <= 0 ? PlankThickness : PlankGrid(thick);
        public static float PlankThickScale(int thick) => PlankThick(thick) / PlankThickness;
        public static PlankShape PlankWider(PlankShape s, int step)
        {
            if (step == 0) return s;
            double at = PlankWidth(s) / (double)PlankGridStep;
            int to = step > 0 ? (int)Math.Floor(at + 1e-4) + 1 : (int)Math.Ceiling(at - 1e-4) - 1;
            s.grid = Clamp(to, 1, PlankGridSizes); s.width = 0; return s;
        }
        public static float PlankMass(PlankShape s) => PlankMass(s, PlankMass0);
        public static float PlankMass(PlankShape s, float plankLb) => WoodWeight(plankLb * PlankLength(s.length) * PlankWidth(s) / (PlankLength0 * PlankWidth0) * PlankThickScale(s.thick));
        public static bool PlankPlain(PlankShape s) => s.length == 0 && s.width == 0 && s.grid == 0 && s.thick == 0 && !s.end;
        public static string WeightText(float lb) => ", " + (lb < .095f ? lb.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : lb < 99.95f ? lb.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : Math.Round(lb).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)) + " lb";
        public static float RestLift(float side, float up, float halfSide, float halfUp, bool round) =>
            round ? halfSide * (float)Math.Sqrt(side * side + up * up) : halfSide * Math.Abs(side) + halfUp * Math.Abs(up);
        public static float Reach(Vector3 d, Vector3 centre, Vector3 extents) => Vector3.Dot(d, centre) + Math.Abs(d.x) * extents.x + Math.Abs(d.y) * extents.y + Math.Abs(d.z) * extents.z;
        public const float SnapGap = .5f, SnapTurn = 45f, SnapLetGo = 1.5f, SnapCornerShare = .1f, SnapLineUpRank = 1000f, SnapSideHold = .01f, SnapInto = .005f, SnapOnFace = .01f, SnapCurveFace = .94f;
        public const int SnapNone = 0, SnapBeside = 1, SnapEnds = 2, SnapEndFace = 3, SnapSquare = 4, SnapPosts = 5, SnapFrameSquare = 6, SnapFrameBeside = 7, SnapFrameFace = 8, SnapStanding = 9;
        public const int HoldNone = 0, HoldParallel = 1, HoldSquare = 2;
        public static bool PostBeside(Vector3 d, Vector3 axis, Vector3 n, float reach, float gap, float halfLengths, out Vector3 move)
        {
            move = Vector3.zero;
            if (Math.Abs(Vector3.Dot(axis, n)) < .01f) return false;
            var p = d - axis * Vector3.Dot(d, axis); float m = p.magnitude;
            if (m < 1e-4f || Math.Abs(m - reach) > gap) return false;
            return SlideOnSurface(d, p * (reach / m - 1), axis, n, halfLengths, out move);
        }
        public static bool SlideOnSurface(Vector3 d, Vector3 shift, Vector3 axis, Vector3 n, float halfLengths, out Vector3 move)
        {
            float an = Vector3.Dot(axis, n);
            if (Math.Abs(an) < .01f) { move = Vector3.zero; return false; }
            move = shift - axis * (Vector3.Dot(shift, n) / an);
            return halfLengths - Math.Abs(Vector3.Dot(d + move, axis)) >= SideOverlap;
        }
        public static bool SnapLineUp(int kind) => kind == SnapEndFace || kind == SnapFrameSquare || kind == SnapFrameBeside || kind == SnapFrameFace;
        public static float SnapScore(int kind, bool kept, float move) => (SnapLineUp(kind) ? SnapLineUpRank : 0) + (kept ? -1 : move);
        public static bool OnFace(float s, float c, float tS, float tC, float gS, float gC) => Overlaps(s, tS, gS) && Overlaps(c, tC, gC);
        public static float HalfTurn(float degrees)
        {
            float a = degrees % 180f;
            if (a > 90f) a -= 180f; else if (a <= -90f) a += 180f;
            return a;
        }
        public static float SquareRoll(float degrees)
        {
            float a = degrees % 90f;
            if (a > 45f) a -= 90f; else if (a <= -45f) a += 90f;
            return a;
        }
        public static float FlushTo(float x, float tHalf, float gHalf, float near)
        {
            float best = x, gap = near, edge = Math.Abs(tHalf - gHalf);
            if (Math.Abs(x) <= gap) { best = 0; gap = Math.Abs(x); }
            if (edge > 1e-4f) { float e = x < 0 ? -edge : edge; if (Math.Abs(x - e) <= gap) best = e; }
            return best;
        }
        public static bool Overlaps(float d, float tHalf, float gHalf) => tHalf + gHalf - Math.Abs(d) >= Math.Min(SideOverlap, Math.Min(tHalf, gHalf));
        public static bool FlushOn(float d, float tHalf, float gHalf, float near, out float at) { at = FlushTo(d, tHalf, gHalf, near); return Overlaps(at, tHalf, gHalf); }
        public static int EdgeSide(float aimed, int kept)
        {
            int side = aimed < 0 ? -1 : 1;
            return kept != 0 && side != kept && Math.Abs(aimed) < SnapSideHold ? kept : side;
        }
        public static float CentreOrFlush(float x, float tHalf, float gHalf, float near)
        {
            float edge = Math.Abs(tHalf - gHalf), off = Math.Abs(Math.Abs(x) - edge);
            return edge > 1e-4f && off <= near && off < Math.Abs(x) ? (x < 0 ? -edge : edge) : 0;
        }
        public static float SnapRoll(float degrees)
        {
            float a = degrees % 45f;
            if (a > 22.5f) a -= 45f; else if (a <= -22.5f) a += 45f;
            return a;
        }
        public static float HeldRoll(float degrees, int hold)
        {
            if (hold == HoldParallel || hold == HoldSquare)
            {
                float h = HalfTurn(hold == HoldSquare ? degrees - 90 : degrees);
                if (Math.Abs(h) <= SnapTurn * SnapLetGo) return h;
            }
            return SquareRoll(degrees);
        }
        public static int HoldOf(float degrees, float roll) => Math.Abs(HalfTurn(degrees - roll)) > 45 ? HoldSquare : HoldParallel;
        public static bool HeldSquare(float degrees, int hold) => HoldOf(degrees, HeldRoll(degrees, hold)) == HoldSquare;
        public static float RodRoll(float degrees, bool pole, int hold) => pole ? SnapRoll(degrees) : HeldRoll(degrees, hold);
        public static bool SnapStandsUp(float along, int keptKind)
        {
            double turn = SnapTurn * Math.PI / 180, loose = turn * SnapLetGo;
            if (keptKind == SnapPosts || keptKind == SnapStanding || keptKind == SnapFrameSquare || keptKind == SnapEndFace) return along >= Math.Cos(loose);
            if (keptKind == SnapBeside || keptKind == SnapEnds || keptKind == SnapSquare || keptKind == SnapFrameBeside || keptKind == SnapFrameFace) return along > Math.Sin(loose);
            return along >= Math.Cos(turn);
        }
        public static int SnapPlace(float phi, float dx, float dz, float ox, float oz, float tAlong, float tAcross, float hAlong, float hAcross, bool square, float gap, float turnLimit,
            out float turn, out float x, out float z, bool squareFirst = false, bool endsToo = true)
        {
            turn = 0; x = dx; z = dz;
            float p = HalfTurn(phi);
            if (square && squareFirst && SquarePlace(p, dx, dz, ox, oz, tAlong, tAcross, hAlong, hAcross, gap, turnLimit, ref turn, ref x, ref z)) return SnapSquare;
            if (Math.Abs(p) <= turnLimit)
            {
                Turned(p, ox, oz, out float rx, out float rz);
                float cx = dx + rx, cz = dz + rz, sx = cx < 0 ? -1 : 1, sz = cz < 0 ? -1 : 1;
                float along = tAlong + hAlong, across = tAcross + hAcross, near = gap * SnapCornerShare;
                float ends = Math.Abs(Math.Abs(cx) - along), side = Math.Abs(Math.Abs(cz) - across);
                bool endOk = endsToo && ends <= gap && Math.Abs(cz) < across, sideOk = side <= gap && Math.Abs(cx) < along;
                if (!endOk && !sideOk) return SnapNone;
                turn = p;
                if (endOk && (!sideOk || ends + Math.Abs(cz) < side)) { x = sx * along - rx; z = CentreOrFlush(cz, tAcross, hAcross, near) - rz; return SnapEnds; }
                x = FlushTo(cx, tAlong, hAlong, near) - rx; z = sz * across - rz; return SnapBeside;
            }
            if (!square || squareFirst) return SnapNone;
            return SquarePlace(p, dx, dz, ox, oz, tAlong, tAcross, hAlong, hAcross, gap, turnLimit, ref turn, ref x, ref z) ? SnapSquare : SnapNone;
        }
        private static bool SquarePlace(float p, float dx, float dz, float ox, float oz, float tAlong, float tAcross, float hAlong, float hAcross, float gap, float turnLimit,
            ref float turn, ref float x, ref float z)
        {
            if (Math.Abs(90 - Math.Abs(p)) > turnLimit) return false;
            float t = p - (p < 0 ? -90 : 90);
            Turned(t, ox, oz, out float rx, out float rz);
            float cx = dx + rx, cz = dz + rz, sx = cx < 0 ? -1 : 1, sz = cz < 0 ? -1 : 1;
            float length = tAlong + hAcross, reach = tAcross + hAlong;
            if (Math.Abs(Math.Abs(cz) - reach) > gap || Math.Abs(cx) >= length) return false;
            turn = t; x = cx - rx; z = sz * reach - rz;
            float corner = tAlong - hAcross;
            if (corner > 0 && Math.Abs(Math.Abs(cx) - corner) <= gap * SnapCornerShare) x = sx * corner - rx;
            return true;
        }
        private static void Turned(float degrees, float ox, float oz, out float rx, out float rz)
        {
            if (ox == 0 && oz == 0) { rx = 0; rz = 0; return; }
            double a = degrees * Math.PI / 180; float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            rx = ox * c - oz * s; rz = ox * s + oz * c;
        }

        public const string PlankDefault = "Default";
        public static readonly string[] PlankTextureNames = { PlankDefault, "Dhow hull", "Dhow inner hull", "Dhow frame", "Sanbuq hull", "Sanbuq inner hull", "Sanbuq frame",
            "Baghlah hull", "Baghlah deck", "Baghlah frame", "Cog hull", "Cog inner hull", "Cog frame", "Brig hull", "Brig inner hull", "Brig frame", "Kakam hull", "Kakam inner hull",
            "Kakam frame", "Junk hull", "Junk inner hull", "Junk frame", "Jong hull", "Jong cabin wall", "Jong deck", "Jong frame" };
        public static readonly string[] PlankColourChoices = new[] { PlankDefault }.Concat(SailColourNames.Select((n, i) => "Sail colour " + (i + 1) + ": " + n)).Concat(new[] { TarpCustom }).ToArray();
        public const int PlankCustomLeast = -(1 << 24);
        public static int PlankTextureOf(string choice) { int i = Array.IndexOf(PlankTextureNames, choice); return i < 0 ? 0 : i; }
        public static string PlankTextureChoice(string value) => PlankTextureNames[PlankTextureOf(value)];
        public static string PlankColourChoice(string value) => Array.IndexOf(PlankColourChoices, value) > 0 ? value : PlankDefault;
        public static int PlankCodeRgb(string code)
        {
            var s = (code ?? "").Trim(); if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            return s.Length == 6 && int.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb) ? rgb : -1;
        }
        public static int PlankColourOf(string choice, string code)
        {
            int i = Array.IndexOf(PlankColourChoices, PlankColourChoice(choice));
            if (i <= 0) return 0;
            if (i < PlankColourChoices.Length - 1) return i;
            int rgb = PlankCodeRgb(code); return rgb < 0 ? 0 : -1 - rgb;
        }
        public static int PlankColourRgb(int colour) => colour < 0 && colour >= PlankCustomLeast ? -1 - colour : -1;
        public static int NextPlankColour(int colour, string choice, string code, out string nextChoice)
        {
            nextChoice = PlankColourChoice(choice);
            int now = PlankColourOf(nextChoice, code);
            if (colour != now) return now;
            nextChoice = PlankColourChoices[(Array.IndexOf(PlankColourChoices, nextChoice) + 1) % PlankColourChoices.Length];
            return PlankColourOf(nextChoice, code);
        }
        public static int StepPlankLook(int texture, ref int colour, string textureChoice, string colourChoice, string code, out string nextChoice)
        {
            int want = PlankTextureOf(textureChoice);
            if (texture != want) { nextChoice = PlankColourChoice(colourChoice); colour = PlankColourOf(nextChoice, code); return want; }
            colour = NextPlankColour(colour, colourChoice, code, out nextChoice); return want;
        }
        public static int PlankTextureLoad(float value) => float.IsNaN(value) || value < .5f || value > PlankTextureNames.Length - .5f ? 0 : (int)Math.Round(value);
        public static int PlankColourLoad(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0;
            double c = Math.Round((double)value);
            return c >= PlankCustomLeast && c <= SailColourNames.Length ? (int)c : 0;
        }
        public struct PlankBoard
        {
            public string boat, texture; public int part; public bool detail; public float u, v, au, av, cu, cv;
            public PlankBoard(string boat, int part, string texture, bool detail, float u, float v, float au, float av, float cu, float cv)
            { this.boat = boat; this.part = part; this.texture = texture; this.detail = detail; this.u = u; this.v = v; this.au = au; this.av = av; this.cu = cu; this.cv = cv; }
        }
        public const int PlankPartTrim = 0, PlankPartHull = 1, PlankPartCabin = 2, PlankPartHullExtra = 5;
        public static readonly PlankBoard[] PlankBoards = {
            default,
            new PlankBoard("dhow small", 1, "dhow small paint", false, 0.4934082f, 0.1962891f, 0f, 0.03124639f, 0.009521484f, 0f),
            new PlankBoard("dhow small", 1, "dhow small paint", false, 0.2900391f, 0.1474609f, 0f, 0.03151711f, 0.008911133f, 0f),
            new PlankBoard("dhow small", 0, "dhow small paint", false, 0.1240234f, 0.3710938f, 0f, 0.03153408f, 0.005859375f, 0f),
            new PlankBoard("dhow medium", 1, "dhow medium paint", false, 0.1834717f, 0.5566406f, 0f, 0.01517879f, 0.00390625f, 0f),
            new PlankBoard("dhow medium", 1, "dhow medium paint", false, 0.4890137f, 0.4394531f, 0f, 0.01518684f, 0.004760742f, 0f),
            new PlankBoard("dhow medium", 0, "dhow medium paint", false, 0.1933594f, 0.9091797f, 0f, 0.01518631f, 0.002929688f, 0f),
            new PlankBoard("dhow large", 1, "dhow large_hull_exterior_paint_Albedo", true, 0.312147f, 0.2567776f, 0.02796964f, 0.02732384f, 0.007349407f, -0.00752311f),
            new PlankBoard("dhow large", 2, "dhow large_hull_paint_Albedo", true, 0.2727051f, 0.3417969f, 0f, 0.0285257f, 0.007568359f, 0f),
            new PlankBoard("dhow large", 0, "dhow large_trim_paint_Albedo", false, 0.6308594f, 0.1923828f, 0f, 0.02335704f, 0.004882812f, 0f),
            new PlankBoard("medi small", 1, "medi small paint Diffuse Color", true, 0.0814209f, 0.2011719f, 0f, 0.02478438f, 0.005859375f, 0f),
            new PlankBoard("medi small", 1, "medi small paint Diffuse Color", true, 0.4034424f, 0.2539062f, 0f, 0.02497545f, 0.006469727f, 0f),
            new PlankBoard("medi small", 0, "medi small paint Diffuse Color", true, 0.002929688f, 0.9082031f, 0f, 0.02471389f, 0.004882812f, 0f),
            new PlankBoard("medi medium", 1, "medi medium paint Diffuse Color", true, 0.7121582f, 0.796875f, 0f, 0.01535103f, 0.003540039f, 0f),
            new PlankBoard("medi medium", 1, "medi medium paint Diffuse Color", true, 0.6650391f, 0.3691406f, 0f, 0.01533322f, 0.004760742f, 0f),
            new PlankBoard("medi medium", 0, "medi medium paint Diffuse Color", true, 0.0078125f, 0.9023438f, 0f, 0.01536935f, 0.002929688f, 0f),
            new PlankBoard("junk small", 1, "junk small paint Diffuse Color", true, 0.5539551f, 0.1630859f, 0f, 0.02957153f, 0.008300781f, 0f),
            new PlankBoard("junk small", 1, "junk small paint Diffuse Color", true, 0.1914062f, 0.3562012f, 0.03042474f, 0f, 0f, -0.008789062f),
            new PlankBoard("junk small", 0, "junk small paint Diffuse Color", true, 0.00390625f, 0.1123047f, 0f, 0.03095127f, 0.005859375f, 0f),
            new PlankBoard("junk medium", 1, "junk medium paint Diffuse Color", true, 0.2492676f, 0.3105469f, 0f, 0.01501687f, 0.002685547f, 0f),
            new PlankBoard("junk medium", 1, "junk medium paint Diffuse Color", true, 0.4675293f, 0.2802734f, 0f, 0.01623611f, 0.004516602f, 0f),
            new PlankBoard("junk medium", 0, "junk medium paint Diffuse Color", true, 0.004882812f, 0.3935547f, 0f, 0.01663461f, 0.002929688f, 0f),
            new PlankBoard("junk large", 1, "junk large_Z hull_Albedo", true, 0.4216309f, 0.6611328f, 0f, 0.02751183f, 0.008789062f, 0f),
            new PlankBoard("junk large", 2, "junk large_Z planks_Albedo", false, 0.1611328f, 0.5524902f, 0.02175174f, 0f, 0f, -0.005615234f),
            new PlankBoard("junk large", 5, "junk large_Z floor_Albedo", true, 0.1464844f, 0.6186523f, 0.02541976f, 0f, 0f, -0.006103516f),
            new PlankBoard("junk large", 0, "junk large_Z trim_Albedo", false, 0.001953125f, 0.8837891f, 0f, 0.01944474f, 0.00390625f, 0f),
        };
        public static Vector2 PlankBoardUv(PlankBoard b, float along, float across) =>
            new Vector2(b.u + along / PlankLength0 * b.au + across / PlankWidth0 * b.cu, b.v + along / PlankLength0 * b.av + across / PlankWidth0 * b.cv);
        public const string PaintCopy = " customcolor", FleetCloneMark = " (fleet clone)", CustomPaintMark = " (custom)";
        public static bool BoardTexture(string name, string texture) => name != null && texture != null && (name == texture
            || name.Length == texture.Length + CustomPaintMark.Length && name.StartsWith(texture, StringComparison.Ordinal) && name.EndsWith(CustomPaintMark, StringComparison.Ordinal));
        public const int PaleLift = 102, PaleMost = 242;
        public static byte PaleGrey(byte r, byte g, byte b) { int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)); return (byte)Math.Min(PaleMost, (mx + mn + 1) / 2 + PaleLift); }

        public const float PoleMin = .2f, PoleMax = 8, PoleStep = .1f, PoleShopLength = 2, PoleLbPerMetre = 2;
        public const float PolePush = 1.25f;
        public const float PoleFender = 1.908f;
        public const double PoleStrip = 3.4;
        public static double PoleGrain(double d) => Mirrored(d, PoleStrip);
        public static double Mirrored(double d, double strip) { double period = 2 * strip, m = (d % period + period) % period; return m <= strip ? m : period - m; }
        public const float PoleU0 = .7645f, PoleUWidth = .0120f, PoleV0 = .26f, PoleUvPerMetre = .0925f;
        public static bool PoleBoard(int texture) => texture > 0 && texture < PlankBoards.Length;
        public static double PoleRingStep(int texture) => PoleBoard(texture) ? PlankLength0 : PoleStrip;
        public static List<float> PoleRings(double length, int texture)
        {
            double step = PoleRingStep(texture); var rings = new List<float> { 0 };
            for (double d = step; d < length - .001; d += step) rings.Add((float)d);
            rings.Add((float)length); return rings;
        }
        public static float PoleAlong(int texture, double d) => (float)Mirrored(d, PoleRingStep(texture));
        public static Vector2 PoleUv(int texture, float along, float round) => PoleBoard(texture)
            ? PlankBoardUv(PlankBoards[texture], Math.Min(along, PlankLength0), round * PlankWidth0) : new Vector2(PoleU0 + round * PoleUWidth, PoleV0 + along * PoleUvPerMetre);
        public static double Eased(double t) { t = Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        public const int PoleValue = 60;
        public const int PoleBundleCount = 4, PoleBundleValue = PoleValue * PoleBundleCount;
        public static float PoleBundleMass => PoleMass(PoleShopLength) * PoleBundleCount;
        public static int PoleTenths(double metres) => double.IsNaN(metres) || double.IsInfinity(metres) ? (int)Math.Round(PoleShopLength * 10) : (int)Math.Round(Clamp(metres, PoleMin, PoleMax) * 10);
        public static float PoleLength(double metres) => PoleTenths(metres) / 10f;
        public static float PoleMass(double metres) => PoleLength(metres) * PoleLbPerMetre;
        public const int PoleMaxDiameterSteps = 45; public const float PoleDiameterStep = .2f, PoleCodeSpan = 10;
        public static int PoleDiameterSteps(double health) =>
            double.IsNaN(health) || double.IsInfinity(health) || health < PoleCodeSpan ? 0 : Clamp((int)Math.Floor(health / PoleCodeSpan), 0, PoleMaxDiameterSteps);
        public static float PoleLengthOf(double health) => PoleLength(health - PoleCodeSpan * PoleDiameterSteps(health));
        public static float PoleCode(double metres, int steps) => PoleLength(metres) + PoleCodeSpan * Clamp(steps, 0, PoleMaxDiameterSteps);
        public static float PoleDiameterScale(int steps) => 1 + PoleDiameterStep * Clamp(steps, 0, PoleMaxDiameterSteps);
        public static float PoleMass(double metres, int steps) { float k = PoleDiameterScale(steps); return PoleMass(metres) * k * k; }
        public static float PoleMass(double metres, int steps, float lbPerMetre) { float k = PoleDiameterScale(steps); return WoodWeight(PoleLength(metres) * lbPerMetre * k * k); }
        public static float PoleBundleWeight(float lbPerMetre) => WoodWeight(PoleMass(PoleShopLength, 0, lbPerMetre) * PoleBundleCount);

        public const int BundleHundredthsKicia = 10, BundleHundredthsElsewhere = 12, PalletHundredthsKicia = 20, PalletHundredthsElsewhere = 24;
        public const int KiciaPort = 22;
        public static int WoodHundredths(bool pallet, int port) =>
            pallet ? (port == KiciaPort ? PalletHundredthsKicia : PalletHundredthsElsewhere) : (port == KiciaPort ? BundleHundredthsKicia : BundleHundredthsElsewhere);
        public static int WoodShare(int lumber, int hundredths) => (int)Math.Ceiling(lumber * (long)hundredths / 100.0);

        public const float PalletWidth = 1.45f, PalletDepth = 1.28f, PalletHeight = .25f, PalletMass = 45, PalletLumber = 2f / 16;
        public const int PalletValue = 750;
        public const float HalfDepth = PalletDepth / 2, HalfMass = PalletMass / 2, HalfMark = -645f;
        public const int HalfValue = PalletValue / 2, HalfPlanks = 5;
        public static bool IsHalfMark(float health) => health == HalfMark;

        public static List<(string key, string what)> RodHintLines(bool pole, bool endMode, bool sizeFixed, string brace, string length = "Q/E", string width = "O/L", string thick = "I/K", string punt = "P", string snap = null, bool modeFixed = false)
        {
            var lines = new List<(string, string)>();
            if (pole || endMode)
            {
                if (!sizeFixed) lines.AddRange(RodSizeLines(pole, length, width, thick));
                if (pole || !modeFixed) lines.Add((brace, pole ? "brace" : "repair mode"));
                if (pole) lines.Add((punt, "punt mode"));
                if (snap != null) lines.Add((snap, "snap"));
            }
            else lines.Add((brace, "placement mode"));
            return lines;
        }
        public static List<(string key, string what)> PuntHintLines(string forward = "Q", string back = "R", string punt = "P") =>
            new List<(string, string)> { (forward, "punt forward"), (back, "punt back"), (punt, "leave punt mode") };
        public const float PuntLean = 20, PuntStroke = 1, PuntSettle = .3f;
        public static float PuntLeanNow(int stroke, float sinceStroke, float endLean, float sinceEnd) =>
            stroke != 0 ? Math.Sign(stroke) * PuntLean * (float)Eased(sinceStroke / PuntStroke) : endLean * (1 - (float)Eased(sinceEnd / PuntSettle));
        public static bool PuntPushes(int stroke, float sinceStroke, bool bottom, bool aboard) => stroke != 0 && sinceStroke <= PuntStroke && bottom && aboard;
        public const float PuntSideDeadBand = .05f;
        public static float PuntSide(float across, float facing, float was) => Math.Abs(across) < PuntSideDeadBand ? was : (across > 0) == (facing >= 0) ? 1 : -1;
        public static float PuntTip(float bottom, float free, float upright) => bottom < 0 ? free : Math.Min(free, bottom / Math.Max(.5f, upright));
        public static List<(string key, string what)> RodSizeLines(bool pole, string length = "Q/E", string width = "O/L", string thick = "I/K")
        {
            var lines = new List<(string, string)> { (length, "length"), (width, pole ? "diameter" : "width") };
            if (!pole) lines.Add((thick, "thickness"));
            return lines;
        }
        public static List<(string key, string what)> BendHintLines(bool started, string t = "T", string r = "R", string q = "Q", string e = "E") => started
            ? new List<(string, string)> { (t, "end of bend"), ("wheel", "sharp bend"), (r, "cancel") }
            : new List<(string, string)> { ("wheel", "bend"), (q + " + wheel", "sideways"), (e + " + wheel", "twist"), (t, "done"), (r, "cancel") };
        public static List<string> PointedControlLines(string game, List<(string key, string what)> sizes, out int sizeLines)
        {
            var parts = (game ?? "").Split('\n'); var lines = sizes.Select(s => s.what).ToList(); sizeLines = lines.Count;
            int from = parts.Length >= 2 && parts[0].Length == 0 ? 1 : 0;
            for (int i = from; i < parts.Length; i++) lines.Add(parts[i]);
            return lines;
        }
        public const float PalletTopBoards = .04f, PalletShade = .85f;

        public const float RopeHalf = .0125f, RopeOpening = .295f, RopeBand = .55f;
        public static bool Roped(int slots, int loaded, int nailed) => slots > 0 && loaded == slots && nailed == slots;
        public static (Vector3 min, Vector3 max) LoadBox(PalletLoad load, bool half = false)
        {
            var size = LoadSize(load, half); Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var s in LoadSlots(load, half))
            {
                var c = s + new Vector3(0, PalletHeight + size.y / 2, 0);
                lo = Vector3.Min(lo, c - size / 2); hi = Vector3.Max(hi, c + size / 2);
            }
            return (lo, hi);
        }
        public const float HalfRopeOpening = .025f;
        public static List<Vector3[]> RopeLoops(PalletLoad load, bool half = false)
        {
            var loops = new List<Vector3[]>(); if (LoadSlots(load, half).Length == 0) return loops;
            var (lo, hi) = LoadBox(load, half); float r = RopeHalf;
            float x = Math.Max(Math.Max(-lo.x, hi.x), PalletWidth / 2) + r, top = hi.y + r, under = PalletHeight - PalletTopBoards - r;
            foreach (float z in half ? new[] { HalfRopeOpening } : new[] { -RopeOpening, RopeOpening })
                loops.Add(new[] { new Vector3(-x, under, z), new Vector3(-x, top, z), new Vector3(x, top, z), new Vector3(x, under, z) });
            float y = PalletHeight + (hi.y - PalletHeight) * RopeBand, bx = Math.Max(-lo.x, hi.x) + r, bz = Math.Max(-lo.z, hi.z) + r;
            loops.Add(new[] { new Vector3(-bx, y, -bz), new Vector3(-bx, y, bz), new Vector3(bx, y, bz), new Vector3(bx, y, -bz) });
            return loops;
        }
        public enum PalletLoad { None, LargeCrate, StandardCrate, SmallCrate, LargePackage, MediumPackage, StandardPackage, SmallPackage }
        public static PalletLoad LoadOf(string sizeDescription)
        {
            switch ((sizeDescription ?? "").Trim().ToLowerInvariant())
            {
                case "large crate": return PalletLoad.LargeCrate;
                case "standard crate": return PalletLoad.StandardCrate;
                case "small crate": return PalletLoad.SmallCrate;
                case "large package": return PalletLoad.LargePackage;
                case "medium package": return PalletLoad.MediumPackage;
                case "standard package": return PalletLoad.StandardPackage;
                case "small package": return PalletLoad.SmallPackage;
                default: return PalletLoad.None;
            }
        }
        public static Vector3 LoadSize(PalletLoad load, bool half = false)
        {
            if (half && load == PalletLoad.StandardCrate) return new Vector3(1.270f, 1.029f, .710f);
            if (half && load == PalletLoad.MediumPackage) return new Vector3(1.216f, 1.016f, .698f);
            switch (load)
            {
                case PalletLoad.LargeCrate: return new Vector3(1.270f, 1.093f, 1.229f);
                case PalletLoad.StandardCrate: return new Vector3(.710f, 1.029f, 1.270f);
                case PalletLoad.SmallCrate: return new Vector3(.462f, 1.056f, .626f);
                case PalletLoad.LargePackage: return new Vector3(1.436f, .968f, 1.460f);
                case PalletLoad.MediumPackage: return new Vector3(.698f, 1.016f, 1.216f);
                case PalletLoad.StandardPackage: return new Vector3(1.866f, 1.066f, .606f);
                case PalletLoad.SmallPackage: return new Vector3(1.466f, 1.066f, .406f);
                default: return Vector3.zero;
            }
        }
        public static Vector3[] LoadSlots(PalletLoad load, bool half)
        {
            if (!half) return LoadSlots(load);
            switch (load)
            {
                case PalletLoad.StandardCrate: case PalletLoad.MediumPackage: case PalletLoad.StandardPackage: case PalletLoad.SmallPackage: return new[] { Vector3.zero };
                case PalletLoad.SmallCrate: return new[] { new Vector3(-.478f, 0, 0), Vector3.zero, new Vector3(.478f, 0, 0) };
                default: return new Vector3[0];
            }
        }
        public static Vector3[] LoadSlots(PalletLoad load)
        {
            switch (load)
            {
                case PalletLoad.LargeCrate: case PalletLoad.LargePackage: return new[] { Vector3.zero };
                case PalletLoad.StandardCrate: return new[] { new Vector3(-.360f, 0, 0), new Vector3(.360f, 0, 0) };
                case PalletLoad.SmallCrate: return new[] { -.478f, 0f, .478f }.SelectMany(x => new[] { new Vector3(x, 0, -.32f), new Vector3(x, 0, .32f) }).ToArray();
                case PalletLoad.MediumPackage: return new[] { new Vector3(-.352f, 0, 0), new Vector3(.352f, 0, 0) };
                case PalletLoad.StandardPackage: return new[] { new Vector3(0, 0, -.31f), new Vector3(0, 0, .31f) };
                case PalletLoad.SmallPackage: return new[] { new Vector3(0, 0, -.42f), Vector3.zero, new Vector3(0, 0, .42f) };
                default: return new Vector3[0];
            }
        }
        public static (int z, int y) LoadAxes(Vector3 size, Vector3 want)
        {
            int[] best = null; float err = float.MaxValue;
            foreach (var perm in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } })
            {
                float e = Math.Abs(size[perm[0]] - want.x) + Math.Abs(size[perm[1]] - want.y) + Math.Abs(size[perm[2]] - want.z);
                if (e < err) { err = e; best = perm; }
            }
            return (Array.IndexOf(best, 2), Array.IndexOf(best, 1));
        }
        public const int VendorPallets = 8, VendorPlankBundles = 12, VendorPoleBundles = 9, KiciaPoleBundles = 6;
        public static int PoleBundlesAt(bool shared) => shared ? KiciaPoleBundles : VendorPoleBundles;
        public static int PoleColumnsAt(bool shared) => 3;
        public const float PalletStep = .252f, PlankBundleStep = .119f, PlankBundleAcross = .34f, PoleBundleStep = .2f;
        public const float PlankRowsZ = 1.77f, PoleRowsZ = 2.51f;
    }

    internal static class WoodEntry
    {
        internal static class WoodPlanks
        {
            internal const int LumberGood = WoodPlanksShared.LumberGood;
            internal const float BundleLumber = WoodPlanksShared.BundleLumber;
            internal static int Index(ShipItem item) => WoodPlanksShared.Index(item);
            internal static bool IsBundle(ShipItem item) => WoodPlanksShared.IsBundle(item);
            internal static void Float(ShipItem item) => WoodPlanksShared.Float(item);
            internal static void ScaleOne(Transform t) => WoodPlanksShared.ScaleOne(t);
        }
        internal static class ObjMesh
        {
            internal static Mesh Load(string resource, string name) => ObjMeshShared.Load(resource, name);
            internal static List<Mesh> LoadAll(string resource, string name) => ObjMeshShared.LoadAll(resource, name);
        }
        internal static class WoodPoles
        {
            internal static GameObject BundleTemplate => WoodPolesShared.BundleTemplate;
            internal static bool Registered => WoodPolesShared.Registered;
            internal static HashSet<ShipItem> Live => WoodPolesShared.Live;
            internal static bool IsPole(ShipItem item) => WoodPolesShared.IsPole(item);
            internal static float Length(ShipItem pole) => WoodPolesShared.Length(pole);
        }
        internal static class PoleCarry
        {
            internal static bool Riding(ShipItem item) => PoleCarryShared.Riding(item);
        }
        internal static class CustomShipPaintCompat
        {
            internal static Dictionary<Renderer, Material[]> Before => CustomShipPaintCompatShared.Before;
            internal static void Unswap(Material m) => CustomShipPaintCompatShared.Unswap(m);
            internal static void Unswap(GameObject root) => CustomShipPaintCompatShared.Unswap(root);
        }
        internal static class WoodCuts
        {
            internal static bool Recorded(int id) => WoodCutsShared.Recorded(id);
            internal static bool PoleCurve(ShipItem pole, float length, List<Vector3> into) => WoodCutsShared.PoleCurve(pole, length, into);
        }
        internal static class WoodPallets
        {
            internal static bool IsPallet(ShipItem item) => WoodPalletsShared.IsPallet(item);
        }
    }

    internal static class WoodFields
    {
        private static AccessTools.FieldRef<T, F> Ref<T, F>(string name)
        {
            try { return AccessTools.FieldRefAccess<T, F>(name); }
            catch (Exception e) { Plugin.Log?.LogWarning("The game's field " + typeof(T).Name + "." + name + " was not found: " + e.Message); return null; }
        }
        private static D Call<D>(Type type, string name) where D : Delegate
        {
            try { return AccessTools.MethodDelegate<D>(AccessTools.Method(type, name)); }
            catch (Exception e) { Plugin.Log?.LogWarning("The game's method " + type.Name + "." + name + " was not found: " + e.Message); return null; }
        }
        internal static readonly AccessTools.FieldRef<GPButtonBoatPushCol, float> PushForceMult = Ref<GPButtonBoatPushCol, float>("pushForceMult"),
            UpForceMult = Ref<GPButtonBoatPushCol, float>("upForceMult"), VerticalOffset = Ref<GPButtonBoatPushCol, float>("verticalOffset"), BaseMass = Ref<GPButtonBoatPushCol, float>("baseMass");
        internal static readonly AccessTools.FieldRef<DockPushCol, float> DockPushMult = Ref<DockPushCol, float>("pushForceMult");
        internal static readonly AccessTools.FieldRef<ShipItem, bool> InRangeOfWall = Ref<ShipItem, bool>("inRangeOfWall");
        internal static readonly AccessTools.FieldRef<GoPointerButton, bool> OverrideOutline = Ref<GoPointerButton, bool>("overrideEnableOutline");
        internal static readonly AccessTools.FieldRef<ShipItem, Vector3> AttachPos = Ref<ShipItem, Vector3>("attachPos");
        internal static readonly AccessTools.FieldRef<ShipItem, Quaternion> AttachRot = Ref<ShipItem, Quaternion>("attachRot");
        internal static readonly AccessTools.FieldRef<ShipItem, Collider> BoatCollider = Ref<ShipItem, Collider>("currentBoatCollider");
        internal static readonly Action<ShipItem, Collider> EnterBoat = Call<Action<ShipItem, Collider>>(typeof(ShipItem), "EnterBoat");
        internal static readonly Action<ShipItem> ExitBoat = Call<Action<ShipItem>>(typeof(ShipItem), "ExitBoat");
        internal static readonly Action<ShipItem, Vector3, Quaternion, Mesh> SetUpTargeter = Call<Action<ShipItem, Vector3, Quaternion, Mesh>>(typeof(ShipItem), "SetUpTargeter");
        internal static readonly AccessTools.FieldRef<ItemRigidbody, BoxCollider> BoxCol = Ref<ItemRigidbody, BoxCollider>("boxCol");
        internal static readonly AccessTools.FieldRef<ItemRigidbody, bool> OnBoat = Ref<ItemRigidbody, bool>("onBoat");
        internal static readonly AccessTools.FieldRef<ItemRigidbody, SimpleFloatingObject> Floater = Ref<ItemRigidbody, SimpleFloatingObject>("floater");
        internal static readonly AccessTools.FieldRef<ItemRigidbody, List<Collider>> Subcolliders = Ref<ItemRigidbody, List<Collider>>("subcolliders");
        internal static readonly AccessTools.FieldRef<SimpleFloatingObject, float> Righting = Ref<SimpleFloatingObject, float>("_boyancyTorque"), SampleWidth = Ref<SimpleFloatingObject, float>("_objectWidth"),
            DragRight = Ref<SimpleFloatingObject, float>("_dragInWaterRight"), DragForward = Ref<SimpleFloatingObject, float>("_dragInWaterForward");
        internal static readonly AccessTools.FieldRef<SimpleFloatingObject, bool> InWater = Ref<SimpleFloatingObject, bool>("_inWater");
        internal static readonly AccessTools.FieldRef<SimpleFloatingObject, SampleFlowHelper> FlowHelper = Ref<SimpleFloatingObject, SampleFlowHelper>("_sampleFlowHelper");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, bool> TargeterActive = Ref<GoPointerTargeter, bool>("targeterActive");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, GameObject> TargeterObject = Ref<GoPointerTargeter, GameObject>("targeter");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, MeshFilter> TargeterFilter = Ref<GoPointerTargeter, MeshFilter>("filter");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, MeshRenderer> TargeterRenderer = Ref<GoPointerTargeter, MeshRenderer>("renderer");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, Material> TargeterMaterial = Ref<GoPointerTargeter, Material>("targeterMaterial");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, Mesh> ActiveMesh = Ref<GoPointerTargeter, Mesh>("activeMesh");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, Vector3> ActivePos = Ref<GoPointerTargeter, Vector3>("activePos");
        internal static readonly AccessTools.FieldRef<GoPointerTargeter, Quaternion> ActiveRot = Ref<GoPointerTargeter, Quaternion>("activeRot");
        internal static readonly AccessTools.FieldRef<GoPointer, GoPointerButton> PointedAtButton = Ref<GoPointer, GoPointerButton>("pointedAtButton");
        internal static readonly AccessTools.FieldRef<GoPointer, RaycastHit> Hit = Ref<GoPointer, RaycastHit>("hit");
        internal static readonly AccessTools.FieldRef<GoPointer, float> ThrowPower = Ref<GoPointer, float>("currentThrowPower");
        internal static readonly AccessTools.FieldRef<GoPointerButton, bool> IsClicked = Ref<GoPointerButton, bool>("isClicked"), Outlined = Ref<GoPointerButton, bool>("overrideEnableOutline");
        internal static readonly AccessTools.FieldRef<PickupableItemCollisionChecker, ShipItem> CheckerItem = Ref<PickupableItemCollisionChecker, ShipItem>("item");
        internal static readonly AccessTools.FieldRef<LookUI, GoPointer> LookPointer = Ref<LookUI, GoPointer>("pointer");
        internal static readonly AccessTools.FieldRef<LookUI, TextMesh> ControlsText = Ref<LookUI, TextMesh>("controlsText"), HintText = Ref<LookUI, TextMesh>("hintText"),
            TextLicon = Ref<LookUI, TextMesh>("textLicon"), TextRIcon = Ref<LookUI, TextMesh>("textRIcon");
        internal static readonly AccessTools.FieldRef<LookUI, Renderer> MouseRIcon = Ref<LookUI, Renderer>("mouseRIcon");
        internal static readonly AccessTools.FieldRef<NotificationUi, TextMesh> NoticeText = Ref<NotificationUi, TextMesh>("text");
        internal static readonly Action<LookUI> HideIcons = Call<Action<LookUI>>(typeof(LookUI), "HideIcons"), ShowLicon = Call<Action<LookUI>>(typeof(LookUI), "ShowLicon"),
            ShowRicon = Call<Action<LookUI>>(typeof(LookUI), "ShowRicon");
        internal static readonly AccessTools.FieldRef<HangableItem, Collider> CurrentHook = Ref<HangableItem, Collider>("currentHook");
        internal static readonly Action<HangableItem> HangLate = Call<Action<HangableItem>>(typeof(HangableItem), "LateUpdate");
        internal static readonly AccessTools.FieldRef<ShipItemAxe, ShipItem> Chopped = Ref<ShipItemAxe, ShipItem>("currentlyChoppedItem");
        internal static readonly AccessTools.FieldRef<ShopArea, Shopkeeper> Keeper = Ref<ShopArea, Shopkeeper>("keeper");
        internal static readonly AccessTools.FieldRef<MapTableCamera, bool> ProtActive = Ref<MapTableCamera, bool>("protActive");
    }

    internal static class WoodPlanks
    {
        internal const int BundleIndex = 640, PlankIndex = 641, LumberIndex = 217, PaintingIndex = 120, LumberGood = 47, KiciaScene = 27;
        internal const float SwingSpeed = 275;
        internal static float PlankSeconds => Settings.HammerSeconds;
        internal const float BundleLumber = 1f / 16;
        internal const float SurfaceTolerance = .01f;
        internal const int BundleLooks = 8, Looks = 24;
        internal static GameObject BundleTemplate, PlankTemplate;
        internal static Mesh[] PlankMeshes;
        internal static Material WoodMaterial;
        internal static bool Registered => BundleTemplate && PlankTemplate;
        private static Mesh bundleMesh;

        internal static int Index(ShipItem item) { var save = item ? item.GetComponent<SaveablePrefab>() : null; return save ? save.prefabIndex : -1; }
        internal static bool IsBundle(ShipItem item) => Registered && Index(item) == BundleIndex;
        internal static bool IsPlank(ShipItem item) => Registered && Index(item) == PlankIndex;
        internal static int LumberValue => PrefabsDirectory.instance && PrefabsDirectory.instance.directory.Length > LumberIndex && PrefabsDirectory.instance.directory[LumberIndex]
            ? PrefabsDirectory.instance.directory[LumberIndex].GetComponent<ShipItem>().value : 6000;

        internal static void Register(PrefabsDirectory directory)
        {
            if (Registered || !directory || directory.directory == null) return;
            var dir = directory.directory;
            if (dir.Length > PlankIndex && (dir[BundleIndex] || dir[PlankIndex]))
            { Plugin.Log?.LogError("Prefab slots 640/641 are used by another mod; wood plank bundles and planks are disabled."); return; }
            if (dir.Length <= LumberIndex || !dir[LumberIndex] || !dir[PaintingIndex])
            { Plugin.Log?.LogError("Lumber or painting prefab missing; wood plank bundles and planks are disabled."); return; }
            try
            {
                bundleMesh = ObjMesh.Load(Plugin.Namespace + ".Data.wood_planks_bundle.obj", "wood plank bundle");
                var looks = ObjMesh.LoadAll(Plugin.Namespace + ".Data.wood_plank_variants.obj", "wood plank");
                if (looks.Count != Looks) throw new InvalidDataException("Expected " + Looks + " wood plank looks, found " + looks.Count);
                foreach (var look in looks) ObjMesh.Shift(look, new Vector3(0, 0, -look.bounds.max.z));
                var holder = new GameObject(Plugin.Namespace + " item templates"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
                var wood = dir[LumberIndex].GetComponent<MeshRenderer>().sharedMaterial;
                var bundle = Template(dir[LumberIndex], holder.transform, "640 wood plank bundle", bundleMesh, wood, BundleIndex, "wood plank bundle", 375, Rules.PlankBundleWeight(WoodWeights.PlankLb), true);
                UnityEngine.Object.DestroyImmediate(bundle.GetComponent<Good>());
                var plank = Template(dir[PaintingIndex], holder.transform, "641 wood plank", looks[0], wood, PlankIndex, "wood plank", 46, Rules.PlankMass(default, WoodWeights.PlankLb), false);
                var plankItem = plank.GetComponent<ShipItem>(); plankItem.health = 0; plankItem.amount = 0;
                WoodPoles.HeldLook(plank, looks[0]);
                plank.AddComponent<PlankMark>();
                if (dir.Length <= PlankIndex) { var resized = new GameObject[PlankIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[BundleIndex] = bundle; dir[PlankIndex] = plank; BundleTemplate = bundle; PlankTemplate = plank; PlankMeshes = looks.ToArray(); WoodMaterial = wood;
                Plugin.Log?.LogInfo("Registered wood plank bundle (640) and wood plank (641, " + Looks + " looks).");
            }
            catch (Exception e) { BundleTemplate = PlankTemplate = null; PlankMeshes = null; Plugin.Log?.LogError("Wood plank registration failed; bundles and planks are disabled. " + e); }
        }
        internal static void Float(ShipItem item) { item.buoyancy = item.mass * Rules.FloatPerLb; item.floaterMin = item.floaterHeight = Rules.SurfaceFloat; }
        internal static GameObject Template(GameObject source, Transform holder, string objectName, Mesh mesh, Material material, int index, string itemName, int value, float mass, bool big)
        {
            var o = UnityEngine.Object.Instantiate(source, holder, false); o.name = objectName;
            o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; o.transform.localScale = Vector3.one;
            o.GetComponent<MeshFilter>().sharedMesh = mesh; o.GetComponent<MeshRenderer>().sharedMaterials = new[] { material };
            var box = o.GetComponent<BoxCollider>(); box.size = mesh.bounds.size; box.center = mesh.bounds.center;
            var item = o.GetComponent<ShipItem>();
            item.name = itemName; item.value = value; item.mass = mass; item.big = big; item.category = TransactionCategory.toolsAndSupplies; Float(item);
            item.sold = false; item.lookText = ""; item.description = "";
            o.GetComponent<SaveablePrefab>().prefabIndex = index;
            return o;
        }
        internal static readonly HashSet<ShipItem> Live = new HashSet<ShipItem>();
        internal static Rules.PlankShape Shape(ShipItem plank) => Rules.PlankDecode(plank ? plank.health : 0);
        internal static int Look(ShipItem plank) => Shape(plank).look;
        internal static bool EndMode(ShipItem plank) => IsPlank(plank) && Shape(plank).end;
        internal static float Length(ShipItem plank) { float l = WoodCuts.Count > 0 ? WoodCuts.Length(plank) : -1; return l >= 0 ? l : Rules.PlankLength(Shape(plank).length); }
        internal static float Width(ShipItem plank) { float w = WoodCuts.Count > 0 ? WoodCuts.Width(plank) : -1; return w >= 0 ? w : Rules.PlankWidth(Shape(plank)); }
        internal static float Thick(ShipItem plank) => Rules.PlankThick(Shape(plank).thick);
        internal static string SizeText(ShipItem plank)
        {
            bool cut = WoodShape.IsCut(plank);
            return Length(plank).ToString("F2", CultureInfo.InvariantCulture) + " m x " + Width(plank).ToString("F2", CultureInfo.InvariantCulture) + " m"
                + (Shape(plank).thick > 0 ? " x " + Thick(plank).ToString("F2", CultureInfo.InvariantCulture) + " m" : "") + (cut ? ", cut" : "") + (WoodShape.IsBent(plank) ? ", bent" : "");
        }
        internal static float Mass(ShipItem plank, float plankLb)
        {
            double volume = WoodCuts.Count > 0 ? WoodCuts.Volume(plank) : -1;
            return volume >= 0 ? Rules.ShapePlankMass(volume, plankLb) : Rules.PlankMass(Shape(plank), plankLb);
        }
        internal static void SetLook(ShipItem plank, int look) { var s = Shape(plank); s.look = look >= 0 && look < Looks ? look : 0; SetShape(plank, s); }
        internal static void SetShape(ShipItem plank, Rules.PlankShape s) { if (!plank) return; plank.health = Rules.PlankCode(s); ApplyLook(plank); }
        internal static void ApplyLook(ShipItem plank)
        {
            if (!plank || PlankMeshes == null) return;
            WoodPoles.FitShape(plank, ShowLook(plank, Shape(plank)), WoodCuts.Count > 0, false);
        }
        internal static Mesh ShowLook(ShipItem plank, Rules.PlankShape s)
        {
            WoodPoles.LookOf(plank, out int texture, out int colour);
            var cut = WoodCuts.Count > 0 ? WoodCuts.CutMesh(plank, s, texture) : null;
            var mesh = cut ? cut : texture == 0 && Rules.PlankPlain(s) ? PlankMeshes[s.look] : MadeMesh(s, texture);
            WoodPoles.ShowMesh(plank, mesh, PlankLooks.MaterialOf(texture, colour), Length(plank));
            return mesh;
        }
        private static readonly Dictionary<long, Mesh> made = new Dictionary<long, Mesh>();
        internal static Mesh MadeMesh(Rules.PlankShape s, int texture = 0)
        {
            long key = (long)texture << 32 | (uint)(int)Rules.PlankCode(s);
            if (made.TryGetValue(key, out var cached) && cached) return cached;
            var map = texture > 0 ? BoardMap(texture, s.look) : MapOf(s.look);
            float L = Rules.PlankLength(s.length), W = Rules.PlankWidth(s), T = Rules.PlankThick(s.thick), L0 = Rules.PlankLength0, W0 = Rules.PlankWidth0;
            float edge = Math.Min(T, W0), endGrain = Math.Min(T, L0);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3 At(float sl, float sw, float z) => s.end ? new Vector3(sw - W / 2, z + T / 2, -sl) : new Vector3(map.centre.x - L / 2 + sl, map.centre.y - W / 2 + sw, z);
            Vector3 Turn(Vector3 d) => s.end ? new Vector3(d.y, d.z, -d.x) : d;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                for (int k = 0; k < 4; k++) n.Add(normal);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0) tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            var alongCuts = new List<float> { 0 }; for (float d = L0; d < L - .001f; d += L0) alongCuts.Add(d); alongCuts.Add(L);
            var acrossCuts = new List<float> { 0, W };
            float Grain(float d) => (float)Rules.Mirrored(d, L0);
            Vector2 Wood(float along, float across) => map.Uv(along, across * W0 / W);
            for (int i = 0; i + 1 < alongCuts.Count; i++)
            {
                float a0 = alongCuts[i], a1 = alongCuts[i + 1], g0 = Grain(a0), g1 = i % 2 == 0 ? g0 + (a1 - a0) : g0 - (a1 - a0);
                for (int j = 0; j + 1 < acrossCuts.Count; j++)
                {
                    float c0 = acrossCuts[j], c1 = acrossCuts[j + 1], w1 = c1 - c0;
                    foreach (float z in new[] { 0f, -T })
                        Quad(At(a0, c0, z), At(a1, c0, z), At(a1, c1, z), At(a0, c1, z), Turn(z == 0 ? Vector3.forward : Vector3.back), Wood(g0, 0), Wood(g1, 0), Wood(g1, w1), Wood(g0, w1));
                }
                foreach (var (sw, normal) in new[] { (0f, Vector3.down), (W, Vector3.up) })
                    Quad(At(a0, sw, 0), At(a1, sw, 0), At(a1, sw, -T), At(a0, sw, -T), Turn(normal), map.Uv(g0, 0), map.Uv(g1, 0), map.Uv(g1, edge), map.Uv(g0, edge));
            }
            for (int j = 0; j + 1 < acrossCuts.Count; j++)
            {
                float c0 = acrossCuts[j], c1 = acrossCuts[j + 1], w1 = c1 - c0;
                foreach (var (sl, normal) in new[] { (0f, Vector3.left), (L, Vector3.right) })
                    Quad(At(sl, c0, 0), At(sl, c1, 0), At(sl, c1, -T), At(sl, c0, -T), Turn(normal), Wood(0, 0), Wood(0, w1), Wood(endGrain, w1), Wood(endGrain, 0));
            }
            var m = new Mesh { name = "wood plank " + L.ToString("F1", CultureInfo.InvariantCulture) + " x " + W.ToString("F3", CultureInfo.InvariantCulture) + " x " + T.ToString("F3", CultureInfo.InvariantCulture) + (s.end ? " by one end" : "") };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); if (texture > 0) m.SetUVs(1, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return made[key] = m;
        }
        internal sealed class WoodMap
        {
            internal Vector2 centre, start; internal Vector2 u, v;
            internal float u0, v0;
            internal Vector2 Uv(float along, float across) { float x = start.x + along, y = start.y + across; return new Vector2(u.x * x + u.y * y + u0, v.x * x + v.y * y + v0); }
        }
        internal static WoodMap MapFor(int texture, int look) => texture > 0 ? BoardMap(texture, look) : MapOf(look);
        private static WoodMap BoardMap(int texture, int look)
        {
            var b = Rules.PlankBoards[texture];
            return new WoodMap { centre = MapOf(look).centre, u = new Vector2(b.au / Rules.PlankLength0, b.cu / Rules.PlankWidth0), u0 = b.u, v = new Vector2(b.av / Rules.PlankLength0, b.cv / Rules.PlankWidth0), v0 = b.v };
        }
        private static readonly Dictionary<int, WoodMap> maps = new Dictionary<int, WoodMap>();
        private static WoodMap MapOf(int look)
        {
            if (maps.TryGetValue(look, out var cached)) return cached;
            var mesh = PlankMeshes[look]; var pos = mesh.vertices; var nor = mesh.normals; var tex = mesh.uv;
            double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, cnt = 0, sxu = 0, syu = 0, su = 0, sxv = 0, syv = 0, sv = 0;
            float xmin = float.MaxValue, ymin = float.MaxValue;
            for (int i = 0; i < pos.Length; i++)
            {
                if (nor[i].z > -.5f) continue;
                double x = pos[i].x, y = pos[i].y, uu = tex[i].x, vv = tex[i].y;
                sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; cnt++; sxu += x * uu; syu += y * uu; su += uu; sxv += x * vv; syv += y * vv; sv += vv;
                xmin = Mathf.Min(xmin, pos[i].x); ymin = Mathf.Min(ymin, pos[i].y);
            }
            var a = new double[,] { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, cnt } };
            var pu = Solve3(a, new[] { sxu, syu, su }); var pv = Solve3(a, new[] { sxv, syv, sv });
            var b = mesh.bounds;
            var map = new WoodMap { centre = new Vector2(b.center.x, b.center.y), start = new Vector2(xmin, ymin), u = new Vector2((float)pu[0], (float)pu[1]), u0 = (float)pu[2], v = new Vector2((float)pv[0], (float)pv[1]), v0 = (float)pv[2] };
            return maps[look] = map;
        }
        private static double[] Solve3(double[,] a, double[] r)
        {
            double Det(double[,] m) => m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0]) + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
            double d = Det(a); var x = new double[3]; if (Math.Abs(d) < 1e-12) return x;
            for (int k = 0; k < 3; k++) { var m = (double[,])a.Clone(); for (int i = 0; i < 3; i++) m[i, k] = r[i]; x[k] = Det(m) / d; }
            return x;
        }
        internal static void ModeKey(GoPointer pointer, ShipItem held)
        {
            if (!pointer || !IsPlank(held) || !held.sold || held.nailed || !GameState.playing || GameState.inCursorMenu || !PoleBrace.KeyDown()) return;
            SwitchMode(held);
        }
        internal static void Tables(GoPointer pointer)
        {
            var held = pointer ? pointer.GetHeldItem() as ShipItem : null; bool wall = held && held.wallAttachment;
            foreach (var plank in Live) if (plank) plank.allowPlacingItems = Rules.PlankTable(plank.sold, plank.nailed, !wall && plank.sold && plank.nailed && Shape(plank).end, wall);
        }
        internal static string PlacementNotice => "Placement mode (" + RodKeys.LengthPair(false) + " length, " + RodKeys.WidthPair(false) + " width, " + RodKeys.ThickPair() + " thickness)";
        internal const string RepairNotice = "Repair mode";
        internal static void SwitchMode(ShipItem plank)
        {
            if (WoodShape.IsCut(plank)) { Notice.Show(Rules.CutModeFixed); return; }
            if (WoodShape.IsBent(plank)) { Notice.Show(Rules.BendStraightFirst); return; }
            if (PoleCarry.Carries(plank)) { Notice.Show(PoleCarry.PlankFixed); return; }
            var s = Shape(plank); s.end = !s.end; SetShape(plank, s);
            WoodPoles.ResetLean(plank); DeftHands.Hold(plank);
            Notice.Show(s.end ? WoodPlanks.PlacementNotice : WoodPlanks.RepairNotice);
        }

        internal static void ScaleOne(Transform t)
        {
            var p = t && t.parent ? t.parent.lossyScale : Vector3.one;
            if (Mathf.Abs(p.x) > 1e-4f && Mathf.Abs(p.y) > 1e-4f && Mathf.Abs(p.z) > 1e-4f) t.localScale = new Vector3(1 / p.x, 1 / p.y, 1 / p.z);
        }
        internal static readonly float[] StockAcross = { -.16063f, -.11537f }, StockHeight = { -.30697f, -.28289f, -.25881f, -.23473f };
        internal static Mesh StockMesh => bundleMesh;
        internal const float StockAlong = .0153f;
        internal const string StallName = "shop area (15)";
        internal static void AddStock(ShopArea area)
        {
            if (!Registered || Uninstall.Prepared || !area || area.name != StallName || area.gameObject.scene.buildIndex != KiciaScene) return;
            var stall = area.transform; var along = Vector3.ProjectOnPlane(stall.forward, Vector3.up).normalized;
            var rotation = Quaternion.LookRotation(Vector3.up, along);
            foreach (float x in StockAcross)
                foreach (float y in StockHeight)
                {
                    var slot = new GameObject(Plugin.Namespace + " wood plank bundle stock");
                    slot.transform.SetParent(stall.parent, false); ScaleOne(slot.transform);
                    slot.transform.SetPositionAndRotation(stall.TransformPoint(new Vector3(x, y, StockAlong)) - rotation * bundleMesh.bounds.center, rotation);
                    var spawner = slot.AddComponent<ShopItemSpawner>(); spawner.itemPrefab = BundleTemplate; spawner.availableAtNight = false; spawner.priceMult = 1;
                }
        }

        internal static ShipItem Pending;
        private static Vector3 popupOffset; private static int popupFrame;
        private static TextMesh title, body, button; private static string titleText, bodyText, buttonText;
        internal static bool Unbundleable(ShipItem item) => item && item.sold && !item.held && (Registered && (Index(item) == BundleIndex || Index(item) == LumberIndex) || WoodPoles.IsBundle(item));
        internal static string BlockReason(ShipItem item)
        {
            if (!Unbundleable(item) || item.GetCurrentInventorySlot() != -1) return "";
            var good = item.GetComponent<Good>();
            if (good && good.GetMissionIndex() != -1) return "Mission cargo cannot be unbundled";
            var record = CargoRecords.Of(item);
            if (record != null && record.loan) return "Repay or sell the financed lumber first";
            if (record != null && Rules.Ruined(record.health)) return "Ruined lumber cannot be unbundled";
            return null;
        }
        internal static int PlankCount(ShipItem item) => Rules.Round((Index(item) == LumberIndex ? 128 : Rules.PlankBundleCount) * WaterEntry.CargoCondition.Factor(item));
        internal static void Ask(ShipItem item)
        {
            string reason = BlockReason(item); if (reason != null) { if (reason.Length > 0) Notice.Show(reason); return; }
            var ui = CrateSealUI.instance; var camera = Camera.main;
            if (!ui || !camera) { Unbundle(item); return; }
            if (ui.showingUI) ui.HideUI(false);
            var t = ui.transform; var panel = t.GetChild(0);
            panel.gameObject.SetActive(true); ui.showingUI = true; ui.currentCrate = null;
            t.position = camera.transform.position + camera.transform.forward; t.LookAt(camera.transform);
            for (int guard = 0; guard < 20 && Vector3.Distance(t.position, item.transform.position) < .7f; guard++) t.Translate(Vector3.forward * .2f, Space.Self);
            popupOffset = t.position - item.transform.position; popupFrame = Time.frameCount;
            if (!title) { title = Text(panel, "text (1)"); body = Text(panel, "text (2)"); button = Text(panel, "break seal button/text"); }
            if (title) { titleText = title.text; title.text = "BUNDLED\n"; }
            if (body) { bodyText = body.text; body.text = WoodPoles.IsBundle(item) ? "Unbundling removes the ropes.\n\nYou get " + Rules.PoleBundleCount + " wood poles." : "Unbundling removes the ropes.\n\nYou get " + PlankCount(item) + " wood planks.\nPlanks cannot be sold\nin the trade book."; }
            if (button) { buttonText = button.text; button.text = "Unbundle\n(remove ropes)"; }
            foreach (var mesh in ui.GetComponentsInChildren<TextMesh>(true)) if (mesh.name == "Respondentia repayment prompt") mesh.gameObject.SetActive(false);
            Pending = item;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.crateOpen, 1f, 1f);
        }
        private static TextMesh Text(Transform panel, string path) { var t = panel.Find(path); return t ? t.GetComponent<TextMesh>() : null; }
        internal static bool PopupUpdate(CrateSealUI ui)
        {
            if (ReferenceEquals(Pending, null)) return true;
            var camera = Camera.main;
            if (!Pending || !camera || Pending.held) { ui.HideUI(false); return false; }
            ui.transform.position = Pending.transform.position + popupOffset; ui.transform.LookAt(camera.transform);
            if (Time.frameCount != popupFrame && ActivateDown() || Vector3.Distance(ui.transform.position, camera.transform.position) > 2.25f) ui.HideUI(true);
            return false;
        }
        internal static bool PopupConfirm(CrateSealUI ui)
        {
            if (ReferenceEquals(Pending, null)) return true;
            var item = Pending; ui.HideUI(false);
            if (item) Unbundle(item);
            return false;
        }
        internal static void PopupClosed()
        {
            if (ReferenceEquals(Pending, null)) return;
            if (title) title.text = titleText; if (body) body.text = bodyText; if (button) button.text = buttonText;
            Pending = null;
        }
        private static bool ActivateDown() => GameInput.GetKeyDown(InputName.Activate);
        internal static List<KeyValuePair<Pose, int>> Layout(ShipItem item)
        {
            bool lumber = Index(item) == LumberIndex;
            int wide = lumber ? 4 : 2, high = lumber ? 8 : 2, along = lumber ? 4 : 2;
            var step = new Vector3(.155f, .8745f, .048f);
            var filter = item.GetComponent<MeshFilter>(); var centre = filter && filter.sharedMesh ? filter.sharedMesh.bounds.center : Vector3.zero;
            var plankMesh = PlankTemplate ? PlankTemplate.GetComponent<MeshFilter>().sharedMesh : null;
            var plankCentre = plankMesh ? plankMesh.bounds.center : Vector3.zero;
            var plankSize = plankMesh ? plankMesh.bounds.size : new Vector3(.872f, .152f, .045f);
            var half = new Vector3(((wide - 1) * step.x + plankSize.y) / 2, ((along - 1) * step.y + plankSize.x) / 2, ((high - 1) * step.z + plankSize.z) / 2);
            var down = item.transform.InverseTransformDirection(Vector3.down);
            int axis = Mathf.Abs(down.x) >= Mathf.Abs(down.y) && Mathf.Abs(down.x) >= Mathf.Abs(down.z) ? 0 : Mathf.Abs(down.y) >= Mathf.Abs(down.z) ? 1 : 2;
            float side = down[axis] < 0 ? -1 : 1;
            var box = item.GetComponent<BoxCollider>();
            if (box)
            {
                float drop = side * (box.center[axis] + side * box.size[axis] / 2 - (centre[axis] + side * half[axis]));
                if (drop > 0) centre[axis] += side * drop;
            }
            var rotation = item.transform.rotation * (axis == 2 && side > 0 ? Quaternion.LookRotation(Vector3.forward, Vector3.left) : Quaternion.LookRotation(Vector3.back, Vector3.right));
            var layout = new List<KeyValuePair<Pose, int>>();
            for (int i = 0; i < wide; i++)
                for (int k = 0; k < high; k++)
                    for (int j = 0; j < along; j++)
                        layout.Add(new KeyValuePair<Pose, int>(new Pose(item.transform.TransformPoint(centre + new Vector3((i - (wide - 1) / 2f) * step.x, (j - (along - 1) / 2f) * step.y, (k - (high - 1) / 2f) * step.z))
                            - rotation * plankCentre, rotation), Rules.PlankLook(lumber, i, k, j)));
            return layout;
        }
        internal static void Unbundle(ShipItem item)
        {
            string reason = BlockReason(item); if (reason != null) { if (reason.Length > 0) Notice.Show(reason); return; }
            bool poles = WoodPoles.IsBundle(item);
            var layout = poles ? WoodPoles.BundleLayout(item).Select(x => new KeyValuePair<Pose, int>(x, 0)).ToList() : Layout(item).OrderBy(p => p.Key.position.y).Take(PlankCount(item)).ToList();
            var boat = item.currentActualBoat; Collider embark = null;
            if (boat && WoodFields.BoatCollider != null) embark = WoodFields.BoatCollider(item);
            var holder = item.transform.parent ? item.transform.parent : FloatingOriginManager.instance ? FloatingOriginManager.instance.transform : null;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.crateSealBreak, 1f, 1f);
            Retire(item);
            var planks = new List<ShipItem>(layout.Count); var onBoat = new List<Pose>(layout.Count);
            foreach (var entry in layout)
            {
                var o = UnityEngine.Object.Instantiate(poles ? WoodPoles.Template : PlankTemplate, entry.Key.position, entry.Key.rotation, holder);
                var plank = o.GetComponent<ShipItem>(); plank.sold = true; plank.amount = 0; PlankLooks.TakeConfig(plank); if (poles) WoodPoles.SetLength(plank, Rules.PoleShopLength); else SetLook(plank, entry.Value);
                o.GetComponent<SaveablePrefab>().RegisterToSave(); planks.Add(plank);
                if (boat) onBoat.Add(new Pose(boat.InverseTransformPoint(entry.Key.position), Quaternion.Inverse(boat.rotation) * entry.Key.rotation));
            }
            if (boat && embark && Plugin.Instance) Plugin.Instance.StartCoroutine(Board(item, planks, onBoat, boat, embark));
            else item.DestroyItem();
        }
        internal static void Retire(ShipItem item)
        {
            var save = item.GetComponent<SaveablePrefab>();
            if (save && World.Ready && !World.Loading && !GameState.currentlyLoading && !World.SaveBlocked && save.GetParentObject() != -2 && save.GetParentObject() != -3)
                CargoRecords.Destroyed(save.instanceId);
            if (save) save.Unregister();
            if (item.itemRigidbodyC) item.itemRigidbodyC.gameObject.SetActive(false);
            foreach (var r in item.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in item.GetComponentsInChildren<Collider>()) c.enabled = false;
        }
        internal static int Spawning;
        internal static IEnumerator Board(ShipItem old, List<ShipItem> planks, List<Pose> onBoat, Transform boat, Collider embark)
        {
            Spawning++;
            try
            {
                yield return new WaitForFixedUpdate();
                for (int n = 0; n < planks.Count; n++)
                {
                    var plank = planks[n];
                    if (!plank || !boat || !embark || plank.held || !plank.itemRigidbodyC) continue;
                    if (!plank.currentActualBoat)
                    {
                        try { WoodFields.EnterBoat(plank, embark); }
                        catch (Exception e) { Plugin.Log?.LogWarning("A wood plank could not board its boat: " + (e.InnerException ?? e).Message); continue; }
                    }
                    if (plank.currentActualBoat != boat) continue;
                    plank.transform.SetPositionAndRotation(boat.TransformPoint(onBoat[n].position), boat.rotation * onBoat[n].rotation);
                    plank.itemRigidbodyC.ForceRigidbodyToWalkCol();
                }
            }
            finally { Spawning--; if (old) old.DestroyItem(); }
        }

        internal static BoatDamage Hull(ShipItem plank)
        {
            if (!IsPlank(plank) || !plank.sold || plank.held || !plank.currentActualBoat || !plank.currentWalkCol || Shape(plank).end) return null;
            var body = plank.itemRigidbodyC; var walk = plank.currentWalkCol;
            if (!body || !body.attached || !body.transform.IsChildOf(walk)) return null;
            var damage = plank.currentActualBoat.GetComponentInParent<BoatDamage>();
            if (!damage || damage.durabilityDays <= 0) return null;
            var t = body.transform;
            foreach (var hit in Physics.RaycastAll(t.position - t.forward * .1f, t.forward, .25f, ~0, QueryTriggerInteraction.Ignore))
                if (Mathf.Abs(hit.distance - .1f) <= SurfaceTolerance && hit.collider.transform.IsChildOf(walk)
                    && !hit.collider.GetComponentInParent<ItemRigidbody>() && !hit.collider.GetComponentInParent<ShipItem>()) return damage;
            return null;
        }
        internal static int PlanksPerPercent(BoatDamage damage)
        {
            var boat = damage.GetComponent<PurchasableBoat>();
            return Rules.PlanksPerPercent(boat ? boat.price : 0, damage.waterUnitsCapacity, LumberValue);
        }
        internal static float RepairPerPlank(BoatDamage damage) => Settings.FixedPlanks ? (float)(Settings.FixedRepairPercent / 100) : .01f / PlanksPerPercent(damage);
        internal static string HullHint(ShipItem plank)
        {
            var hull = plank ? Hull(plank) : null; if (!hull) return null;
            return Settings.FixedPlanks ? Rules.HullHintFixed(Progress(plank), hull.hullDamage, Settings.FixedRepairPercent) : Rules.HullHint(Progress(plank), hull.hullDamage, PlanksPerPercent(hull));
        }
        private sealed class Job { internal ShipItemHammer hammer; internal ShipItem plank; internal float startOffset; internal bool back; internal int frame; }
        private static Job job;
        internal static float Progress(ShipItem plank) => plank && plank.amount > 0 ? Mathf.Min(1, plank.amount) : 0;
        internal static bool Hammering => job != null;
        internal static bool HammerStart(ShipItemHammer hammer)
        {
            if (!hammer.sold || !hammer.held) return true;
            var plank = hammer.held.GetPointedAtItem(); var hull = Hull(plank);
            if (!hull) return true;
            if (hull.hullDamage <= 0) { Notice.Show("The hull needs no repair"); return false; }
            if (job == null || job.plank != plank) { EndJob(); job = new Job { hammer = hammer, plank = plank, startOffset = hammer.heldRotationOffset }; }
            job.frame = Time.frameCount;
            return false;
        }
        internal static bool HammerHeld(ShipItemHammer hammer)
        {
            if (job == null || job.hammer != hammer) return true;
            var hull = Hull(job.plank);
            if (!hull || !hammer.held || hammer.held.GetPointedAtItem() != job.plank || hull.hullDamage <= 0) { EndJob(); return true; }
            job.frame = Time.frameCount;
            float capacity = Mathf.Max(0, hull.waterUnitsCapacity);
            bool caulked = Rules.Caulked(hull.oakum, hull.hullDamage, capacity);
            float seconds = caulked ? PlankSeconds / 2 : PlankSeconds;
            float done = seconds > 0 ? Progress(job.plank) + Time.deltaTime / seconds : 1;
            if (hammer.heldRotationOffset < -95f) { job.back = true; if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchClick, 1f, .7f); }
            if (hammer.heldRotationOffset > -35f) job.back = false;
            hammer.heldRotationOffset += Time.deltaTime * SwingSpeed * (job.back ? 1 : -1);
            if (done < 1) { job.plank.amount = done; return false; }
            Finish(job.plank, hull, caulked);
            return false;
        }
        internal static void Finish(ShipItem plank, BoatDamage hull, bool caulked)
        {
            float capacity = Mathf.Max(0, hull.waterUnitsCapacity), repair = RepairPerPlank(hull);
            hull.hullDamage = Mathf.Max(0, hull.hullDamage - repair);
            if (caulked) hull.oakum = Mathf.Max(0, hull.oakum - repair * capacity);
            hull.oakum = Mathf.Min(hull.oakum, hull.hullDamage * capacity);
            if (job != null && job.plank == plank) EndJob();
            WaterEntry.CoverEvents.RecheckBeneath(plank, WaterEntry.CoverEvents.WorldBounds(plank));
            Retire(plank);
            plank.DestroyItem();
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, .6f);
        }
        internal static void Tick()
        {
            if (job != null && (Time.frameCount - job.frame > 1 || !job.hammer || !job.plank || job.hammer.held == null)) EndJob();
        }
        private static void EndJob() { if (job != null && job.hammer) job.hammer.heldRotationOffset = job.startOffset; job = null; }
    }

    internal static class WoodWeights
    {
        internal static float PlankLb => Rules.WeightStep(Settings.PlankWeight?.Value ?? Rules.PlankMass0, Rules.PlankWeightStep, Rules.PlankWeightMost, Rules.PlankMass0);
        internal static float PoleLbm => Rules.WeightStep(Settings.PoleWeight?.Value ?? Rules.PoleLbPerMetre, Rules.PoleWeightStep, Rules.PoleWeightMost, Rules.PoleLbPerMetre);
        internal static void DrawPlank(BepInEx.Configuration.ConfigEntryBase entry) => Draw(Settings.PlankWeight, Rules.PlankWeightStep, Rules.PlankWeightMost, Rules.PlankMass0, false);
        internal static void DrawPole(BepInEx.Configuration.ConfigEntryBase entry) => Draw(Settings.PoleWeight, Rules.PoleWeightStep, Rules.PoleWeightMost, Rules.PoleLbPerMetre, true);
        private static void Draw(BepInEx.Configuration.ConfigEntry<float> entry, float step, float most, float fallback, bool perMetre)
        {
            if (entry == null) return;
            float was = Rules.WeightStep(entry.Value, step, most, fallback);
            GUILayout.BeginHorizontal();
            float now = Rules.WeightStep(GUILayout.HorizontalSlider(was, 0, most, GUILayout.ExpandWidth(true)), step, most, fallback);
            GUILayout.Label(Rules.WeightLabel(now, perMetre), GUILayout.Width(60));
            GUILayout.EndHorizontal();
            if (now != entry.Value) entry.Value = now;
        }
        internal static void Changed()
        {
            float plank = PlankLb, pole = PoleLbm;
            foreach (var p in WoodPlanks.Live) if (p) Apply(p, WoodPlanks.Mass(p, plank));
            foreach (var p in WoodPoles.Live) if (p) Apply(p, WoodPoles.Mass(p, pole));
            Apply(WoodPlanks.PlankTemplate, Rules.PlankMass(default, plank)); Apply(WoodPlanks.BundleTemplate, Rules.PlankBundleWeight(plank));
            Apply(WoodPoles.Template, Rules.PoleMass(Rules.PoleShopLength, 0, pole)); Apply(WoodPoles.BundleTemplate, Rules.PoleBundleWeight(pole));
            int bundles = 0;
            foreach (var item in UnityEngine.Object.FindObjectsOfType<ShipItem>())
                if (WoodPlanks.IsBundle(item)) { Apply(item, Rules.PlankBundleWeight(plank)); bundles++; }
                else if (WoodPoles.IsBundle(item)) { Apply(item, Rules.PoleBundleWeight(pole)); bundles++; }
            PoleCarry.Rechain();
            Plugin.Log?.LogInfo("Wood weights: plank " + Rules.WeightLabel(plank, false) + ", pole " + Rules.WeightLabel(pole, true) + "; " + WoodPlanks.Live.Count + " plank(s), " + WoodPoles.Live.Count + " pole(s), " + bundles + " bundle(s) set.");
        }
        private static void Apply(GameObject template, float lb) { var item = template ? template.GetComponent<ShipItem>() : null; if (item) { item.mass = lb; WoodPlanks.Float(item); } }
        private static void Apply(ShipItem item, float lb)
        {
            if (Mathf.Abs(item.mass - lb) < 1e-6f) return;
            item.mass = lb; WoodPlanks.Float(item);
            var body = item.itemRigidbodyC; if (body && body.GetBody()) body.UpdateMass();
        }
    }

    internal static class PlankLooks
    {
        internal const string Hint = "pick up\nchange color";
        private const string MainSlot = "_MainTex", DetailSlot = "_DetailAlbedoMap";
        private const int RetryFrames = 600;
        private static Material[] hulls, paints;
        private static int triedFrame = -RetryFrames - 1, lastFound = -1;
        private static readonly Dictionary<long, Material> painted = new Dictionary<long, Material>();
        private static readonly Dictionary<string, Material> own = new Dictionary<string, Material>();
        private static Texture2D pale; private static bool paleFailed;
        private static bool textureOpen, colourOpen, poleTextureOpen, poleColourOpen;

        internal static bool Ready(int texture)
        {
            if (texture <= 0 || texture >= Rules.PlankBoards.Length) return false;
            if ((hulls == null || !hulls[texture] || !paints[texture]) && Time.frameCount - triedFrame > RetryFrames) Resolve();
            return hulls != null && hulls[texture] && paints[texture];
        }
        private static void Resolve()
        {
            triedFrame = Time.frameCount;
            int n = Rules.PlankBoards.Length, found = 0;
            if (hulls == null) { hulls = new Material[n]; paints = new Material[n]; }
            var boats = Resources.FindObjectsOfTypeAll<BoatCustomColors>();
            for (int t = 1; t < n; t++)
            {
                var b = Rules.PlankBoards[t]; string slot = b.detail ? DetailSlot : MainSlot;
                if (!hulls[t] || !paints[t])
                    foreach (var boat in boats)
                    {
                        if (!boat || !boat.gameObject.scene.IsValid() || !boat.name.StartsWith("BOAT " + b.boat, StringComparison.Ordinal) || Copied(boat.transform)) continue;
                        Material hull = Initial(boat, b.part), paint = Painted(boat, b.part);
                        if (Holds(hull, slot, b.texture) && Holds(paint, slot, b.texture + Rules.PaintCopy)) { hulls[t] = Own(hull, t); paints[t] = paint; break; }
                    }
                if (hulls[t] && paints[t]) found++;
            }
            if (found == lastFound) return;
            lastFound = found;
            if (found == n - 1) Plugin.Log?.LogInfo("Plank textures: all " + found + " hull materials found.");
            else Plugin.Log?.LogWarning("Plank textures: " + found + " of " + (n - 1) + " hull materials found; the others show the plank's own wood.");
        }
        private static bool Copied(Transform t)
        {
            for (; t; t = t.parent) if (t.name.EndsWith(Rules.FleetCloneMark, StringComparison.Ordinal)) return true;
            return false;
        }
        private static MeshRenderer[] Parts(BoatCustomColors boat, int part) =>
            part == Rules.PlankPartTrim ? boat.trims : part == Rules.PlankPartCabin ? boat.upperHulls : part == Rules.PlankPartHullExtra ? boat.mainHullsExtra : boat.mainHulls;
        private static Material Initial(BoatCustomColors boat, int part)
        {
            string name = part == Rules.PlankPartTrim ? "initialTrimMat" : part == Rules.PlankPartCabin ? "initialUpperHullMat" : part == Rules.PlankPartHullExtra ? "initialMainHullExtraMat" : "initialMainHullMat";
            var field = AccessTools.Field(typeof(BoatCustomColors), name);
            if (field != null && field.GetValue(boat) is Material kept && kept) return kept;
            var parts = Parts(boat, part);
            if (parts == null || parts.Length == 0 || !parts[0]) return null;
            var shared = parts[0].sharedMaterials; return shared.Length > 0 ? shared[shared.Length - 1] : null;
        }
        private static Material Painted(BoatCustomColors boat, int part) =>
            part == Rules.PlankPartTrim ? boat.paintedTrimMat : part == Rules.PlankPartCabin ? boat.paintedUpperHullMat : part == Rules.PlankPartHullExtra ? boat.paintedMainHullExtraMat : boat.paintedMainHullMat;
        private static bool Holds(Material m, string slot, string texture)
        {
            if (!m || !m.HasProperty(slot)) return false;
            var t = m.GetTexture(slot); return t && Rules.BoardTexture(t.name, texture);
        }
        private static Material Own(Material hull, int texture)
        {
            if (CustomShipPaintCompat.Swapped == null) return hull;
            var copy = new Material(hull) { name = hull.name + " (plank " + texture.ToString(CultureInfo.InvariantCulture) + ")" };
            Keep(copy); return copy;
        }
        private static void Keep(Material m)
        {
            if (CustomShipPaintCompat.Swapped == null) return;
            CustomShipPaintCompat.Unswap(m); own[m.name] = m;
        }
        internal static void Unpaint()
        {
            if (own.Count == 0) return;
            foreach (var m in own.Values) if (m) CustomShipPaintCompat.Unswap(m);
            var before = CustomShipPaintCompat.Before; if (before == null || before.Count == 0) return;
            string mark = CustomShipPaintCompat.OverrideMark;
            foreach (var r in before.Keys)
            {
                if (!r) continue;
                var mats = r.sharedMaterials; bool back = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m || !m.name.EndsWith(mark, StringComparison.Ordinal) || !own.TryGetValue(m.name.Substring(0, m.name.Length - mark.Length), out var mine) || !mine) continue;
                    UnityEngine.Object.Destroy(m); mats[i] = mine; back = true;
                }
                if (back) r.sharedMaterials = mats;
            }
        }

        internal static Material MaterialOf(int texture, int colour)
        {
            var plain = texture > 0 ? hulls[texture] : WoodPlanks.WoodMaterial;
            if (colour == 0 || !plain) return plain;
            long key = (long)texture << 32 | (uint)colour;
            if (painted.TryGetValue(key, out var made) && made) return made;
            if (!PaintColour(colour, out var c)) return plain;
            Texture2D copy = null;
            if (texture == 0) { copy = Pale(); if (!copy) return plain; }
            made = new Material(texture > 0 ? paints[texture] : plain) { name = "wood plank " + Rules.PlankTextureNames[texture] + " painted " + colour.ToString(CultureInfo.InvariantCulture), color = c };
            if (copy) made.mainTexture = copy;
            Keep(made);
            return painted[key] = made;
        }
        private static bool PaintColour(int colour, out Color c)
        {
            c = Color.white;
            if (colour > 0)
            {
                var sail = PrefabsDirectory.instance ? PrefabsDirectory.instance.sailColors : null;
                if (sail == null || colour > sail.Length) return false;
                c = sail[colour - 1]; c.a = 1; return true;
            }
            int rgb = Rules.PlankColourRgb(colour); if (rgb < 0) return false;
            c = new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, 1); return true;
        }
        private static Texture2D Pale()
        {
            if (pale || paleFailed) return pale;
            var atlas = WoodPlanks.WoodMaterial ? WoodPlanks.WoodMaterial.mainTexture as Texture2D : null;
            if (!atlas) { paleFailed = true; Plugin.Log?.LogWarning("Plank textures: the plank's wood texture was not found; painted Default planks keep their wood."); return null; }
            var watch = System.Diagnostics.Stopwatch.StartNew(); var before = RenderTexture.active; RenderTexture rt = null;
            try
            {
                rt = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(atlas, rt); RenderTexture.active = rt;
                var copy = new Texture2D(atlas.width, atlas.height, TextureFormat.RGB24, true, false) { name = "wood plank pale copy", wrapMode = atlas.wrapMode, filterMode = atlas.filterMode, anisoLevel = atlas.anisoLevel };
                copy.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0, false);
                var px = copy.GetPixels32();
                for (int i = 0; i < px.Length; i++) { var p = px[i]; byte g = Rules.PaleGrey(p.r, p.g, p.b); px[i] = new Color32(g, g, g, 255); }
                copy.SetPixels32(px); copy.Apply(true, false); copy.Compress(false); copy.Apply(false, true);
                pale = copy;
                Plugin.Log?.LogInfo("Plank textures: the pale copy of the plank's wood made (" + atlas.width + " x " + atlas.height + ", " + pale.format + ") in " + watch.ElapsedMilliseconds + " ms.");
            }
            catch (Exception e) { paleFailed = true; Plugin.Log?.LogWarning("Plank textures: the pale copy failed; painted Default planks keep their wood. " + e.Message); }
            finally { RenderTexture.active = before; if (rt) RenderTexture.ReleaseTemporary(rt); }
            return pale;
        }

        internal static void TakeConfig(ShipItem item)
        {
            var mark = item ? item.GetComponent<PlankMark>() : null;
            if (mark && Settings.PlankTexture != null)
            {
                mark.texture = Rules.PlankTextureOf(Settings.PlankTexture.Value);
                mark.colour = Rules.PlankColourOf(Settings.PlankColour.Value, Settings.PlankColourCode.Value);
            }
            var pole = item && !mark ? item.GetComponent<PoleHeldLook>() : null;
            if (pole && Settings.PoleTexture != null)
            {
                pole.texture = Rules.PlankTextureOf(Settings.PoleTexture.Value);
                pole.colour = Rules.PlankColourOf(Settings.PoleColour.Value, Settings.PoleColourCode.Value);
            }
        }
        internal static void Loaded(ShipItem item, float texture, float colour)
        {
            int t = Rules.PlankTextureLoad(texture), c = Rules.PlankColourLoad(colour);
            var look = item.GetComponent<RodLook>(); if (look) { look.texture = t; look.colour = c; }
        }
        internal static bool Steppable(ShipItem item)
        {
            if (!item || !item.sold || item.nailed || item.held) return false;
            int index = WoodPlanks.Index(item);
            return index == WoodPlanks.PlankIndex ? Settings.PlankTexture != null && WoodPlanks.Registered : index == WoodPoles.PoleIndex && Settings.PoleTexture != null && WoodPoles.Registered;
        }
        internal static void Step(ShipItem item)
        {
            if (!Steppable(item)) return;
            var mark = item.GetComponent<PlankMark>();
            if (mark)
            {
                int colour = mark.colour;
                mark.texture = Rules.StepPlankLook(mark.texture, ref colour, Settings.PlankTexture.Value, Settings.PlankColour.Value, Settings.PlankColourCode.Value, out string choice);
                mark.colour = colour;
                WoodPlanks.ShowLook(item, WoodPlanks.Shape(item));
                if (Settings.PlankColour.Value != choice) Settings.PlankColour.Value = choice;
                Stepped("Wood plank", mark.texture, colour, choice);
                return;
            }
            var pole = item.GetComponent<PoleHeldLook>(); if (!pole) return;
            int now = pole.colour;
            pole.texture = Rules.StepPlankLook(pole.texture, ref now, Settings.PoleTexture.Value, Settings.PoleColour.Value, Settings.PoleColourCode.Value, out string poleChoice);
            pole.colour = now;
            WoodPoles.ShowLook(item, WoodPoles.Length(item), WoodPoles.DiameterSteps(item));
            if (Settings.PoleColour.Value != poleChoice) Settings.PoleColour.Value = poleChoice;
            Stepped("Wood pole", pole.texture, now, poleChoice);
        }
        private static void Stepped(string what, int texture, int colour, string choice) =>
            Plugin.Log?.LogInfo(what + " recoloured: " + Rules.PlankTextureNames[texture] + ", " + choice + (colour < 0 ? " #" + Rules.PlankColourRgb(colour).ToString("X6", CultureInfo.InvariantCulture) : "") + ".");
        internal static void DrawTexture(BepInEx.Configuration.ConfigEntryBase entry) =>
            WaterEntry.ConfigList.Draw(Settings.PlankTexture, Rules.PlankTextureNames, Rules.PlankTextureChoice(Settings.PlankTexture.Value), ref textureOpen, null, null);
        internal static void DrawColour(BepInEx.Configuration.ConfigEntryBase entry) =>
            WaterEntry.ConfigList.Draw(Settings.PlankColour, Rules.PlankColourChoices, Rules.PlankColourChoice(Settings.PlankColour.Value), ref colourOpen, Settings.PlankColourCode, Rules.TarpCustom);
        internal static void DrawPoleTexture(BepInEx.Configuration.ConfigEntryBase entry) =>
            WaterEntry.ConfigList.Draw(Settings.PoleTexture, Rules.PlankTextureNames, Rules.PlankTextureChoice(Settings.PoleTexture.Value), ref poleTextureOpen, null, null);
        internal static void DrawPoleColour(BepInEx.Configuration.ConfigEntryBase entry) =>
            WaterEntry.ConfigList.Draw(Settings.PoleColour, Rules.PlankColourChoices, Rules.PlankColourChoice(Settings.PoleColour.Value), ref poleColourOpen, Settings.PoleColourCode, Rules.TarpCustom);
    }

    internal static class CustomShipPaintCompat
    {
        internal const string Guid = "local.customshippaint", OverrideMark = " (override)";
        internal static Dictionary<Texture, Texture> Swapped;
        internal static Dictionary<Renderer, Material[]> Before;
        internal static Action AfterScan;
        internal static void Install(Harmony harmony, string kept)
        {
#pragma warning disable SW016
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info?.Instance == null) return;
#pragma warning restore SW016
            var type = info.Instance.GetType();
            var scan = AccessTools.Method(type, "Scan"); var overrides = AccessTools.Method(type, "ScanOverrides");
            var swapped = AccessTools.Field(type, "_origOf")?.GetValue(info.Instance) as Dictionary<Texture, Texture>;
            var before = AccessTools.Field(type, "_origMats")?.GetValue(info.Instance) as Dictionary<Renderer, Material[]>;
            if (scan?.ReturnType != typeof(bool) || overrides?.ReturnType != typeof(bool) || swapped == null || before == null)
            { Plugin.Log?.LogWarning("Custom Ship Paint compatibility unavailable: its scans or maps changed; " + kept + " show its paint."); return; }
            Swapped = swapped; Before = before;
            var post = new HarmonyMethod(typeof(CustomShipPaintCompat), nameof(Scanned));
            harmony.Patch(scan, postfix: post); harmony.Patch(overrides, postfix: post);
            Plugin.Log?.LogInfo("Custom Ship Paint compatibility: " + kept + " keep the game's paint.");
        }
        private static void Scanned(bool __result)
        {
            if (!__result) return;
            try { PlankLooks.Unpaint(); }
            catch (Exception e) { Plugin.Log?.LogWarning("Custom Ship Paint compatibility: the planks' and poles' wood not put back (" + e.Message + ")."); }
            try { AfterScan?.Invoke(); }
            catch (Exception e) { Plugin.Log?.LogWarning("Custom Ship Paint compatibility: the game's paint not put back (" + e.Message + ")."); }
        }
        internal static void Unswap(GameObject root)
        {
            if (Swapped == null || Swapped.Count == 0 || !root) return;
            var seen = new HashSet<Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m && seen.Add(m)) Unswap(m);
        }
        internal static void Unswap(Material m)
        {
            if (Swapped == null || Swapped.Count == 0) return;
            foreach (var name in m.GetTexturePropertyNames()) { var tex = m.GetTexture(name); if (tex && Swapped.TryGetValue(tex, out var game) && game) m.SetTexture(name, game); }
        }
    }

    internal static class ObjMesh
    {
        internal static Mesh Load(string resource, string name) => Read(resource, name, false)[0];
        internal static List<Mesh> LoadAll(string resource, string name) => Read(resource, name, true);
        private static List<Mesh> Read(string resource, string name, bool split)
        {
            var v = new List<Vector3>(); var vt = new List<Vector2>(); var vn = new List<Vector3>(); var meshes = new List<Mesh>();
            List<Vector3> positions = null, normals = null; List<Vector2> uvs = null; List<int> triangles = null; Dictionary<string, int> map = null;
            var face = new List<int>();
            void Begin() { positions = new List<Vector3>(); uvs = new List<Vector2>(); normals = new List<Vector3>(); triangles = new List<int>(); map = new Dictionary<string, int>(); }
            void End()
            {
                if (positions.Count == 0 || triangles.Count == 0) return;
                var mesh = new Mesh { name = split ? name + " " + meshes.Count : name };
                if (positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(positions); mesh.SetUVs(0, uvs); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
                meshes.Add(mesh);
            }
            Begin();
            using (var stream = typeof(ObjMesh).Assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream ?? throw new InvalidDataException("Missing resource " + resource)))
            {
                string raw;
                while ((raw = reader.ReadLine()) != null)
                {
                    var p = raw.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 0 || p[0].StartsWith("#")) continue;
                    float N(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                    if (p[0] == "o" && split) { End(); Begin(); }
                    else if (p[0] == "v") v.Add(new Vector3(-N(1), N(2), N(3)));
                    else if (p[0] == "vt") vt.Add(new Vector2(N(1), N(2)));
                    else if (p[0] == "vn") vn.Add(new Vector3(-N(1), N(2), N(3)));
                    else if (p[0] == "f")
                    {
                        face.Clear();
                        for (int i = 1; i < p.Length; i++)
                        {
                            if (!map.TryGetValue(p[i], out int index))
                            {
                                var parts = p[i].Split('/');
                                int Ix(int k, int count) { if (k >= parts.Length || parts[k].Length == 0) return -1; int n = int.Parse(parts[k], CultureInfo.InvariantCulture); return n > 0 ? n - 1 : count + n; }
                                int a = Ix(0, v.Count), b = Ix(1, vt.Count), c = Ix(2, vn.Count);
                                index = positions.Count; map[p[i]] = index;
                                positions.Add(v[a]); uvs.Add(b >= 0 ? vt[b] : Vector2.zero); normals.Add(c >= 0 ? vn[c] : Vector3.up);
                            }
                            face.Add(index);
                        }
                        for (int i = 1; i + 1 < face.Count; i++) { triangles.Add(face[0]); triangles.Add(face[i + 1]); triangles.Add(face[i]); }
                    }
                }
            }
            End();
            if (meshes.Count == 0) throw new InvalidDataException("Empty mesh " + resource);
            return meshes;
        }
        internal static void Shift(Mesh mesh, Vector3 offset)
        {
            var v = mesh.vertices; for (int i = 0; i < v.Length; i++) v[i] += offset;
            mesh.vertices = v; mesh.RecalculateBounds();
        }
    }

    internal static class PlankRegistrationPatch
    { internal static void Prefix(PrefabsDirectory __instance) { WoodPlanks.Register(__instance); WaterEntry.Tarps.Register(__instance); WoodPoles.Register(__instance); WoodPallets.Register(__instance); } }
    [HarmonyPatch(typeof(ShopArea), "Awake")] internal static class PlankStockPatch
    { static void Postfix(ShopArea __instance) { WoodPlanks.AddStock(__instance); WaterEntry.Tarps.AddStock(__instance); WoodVendors.Build(__instance); } }
    internal static class UnbundlePatch
    {
        internal static void Postfix(GoPointerButton __instance, GoPointer activatingPointer)
        {
            if (__instance is ShipItem item && activatingPointer && !activatingPointer.GetHeldItem() && WoodPlanks.Unbundleable(item)) WoodPlanks.Ask(item);
        }
    }
    [HarmonyPatch(typeof(CrateSealUI), "Update")] internal static class UnbundlePopupPatch { static bool Prefix(CrateSealUI __instance) => WoodPlanks.PopupUpdate(__instance); }
    [HarmonyPatch(typeof(CrateSealUI), "Activate")] internal static class UnbundleConfirmPatch { static bool Prefix(CrateSealUI __instance) => WoodPlanks.PopupConfirm(__instance); }
    [HarmonyPatch(typeof(CrateSealUI), "HideUI")] internal static class UnbundleClosePatch { static void Postfix() => WoodPlanks.PopupClosed(); }
    internal static class UnbundleCratePatch { internal static void Prefix() => WoodPlanks.PopupClosed(); }
    internal static class PlankHammerPatch { internal static bool Prefix(ShipItemHammer __instance, bool __runOriginal) => __runOriginal && WoodPlanks.HammerStart(__instance); }
    internal static class PlankHammerHeldPatch { internal static bool Prefix(ShipItemHammer __instance) => WoodPlanks.HammerHeld(__instance); }
    internal static class PlankPickupPatch
    { internal static void Postfix(ShipItem __instance) { if (WoodPlanks.IsPlank(__instance)) __instance.amount = 0; } }
    internal static class PlankLoadPatch
    {
        internal static void Postfix(SaveablePrefab __instance, SavePrefabData data)
        {
            var item = __instance.GetComponent<ShipItem>();
            if (WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)) { if (data != null) PlankLooks.Loaded(item, data.extraValue0, data.extraValue1); WoodCuts.Apply(item); if (data != null) PoleCarry.ReadGroup(item, data); }
            else if (WoodPallets.IsHalf(item)) WoodPallets.ApplyHalf(item);
        }
    }
    [HarmonyPatch(typeof(SaveablePrefab), "PrepareSaveData")] internal static class PlankSavePatch
    {
        static void Postfix(SaveablePrefab __instance, SavePrefabData __result)
        {
            if (__result == null) return;
            if (__instance.prefabIndex != WoodPlanks.PlankIndex && __instance.prefabIndex != WoodPoles.PoleIndex) return;
            var look = __instance.GetComponent<RodLook>(); if (!look) return;
            int texture = look.texture, colour = look.colour;
            PoleCarry.WriteGroup(__instance, __result);
            if (texture == 0 && colour == 0) return;
            __result.extraValue0 = texture; __result.extraValue1 = colour;
        }
    }
    internal static class PlankStepPatch
    {
        internal static void Postfix(GoPointerButton __instance, GoPointer activatingPointer)
        {
            if (__instance is ShipItem item && activatingPointer && !activatingPointer.GetHeldItem() && !WoodBends.Active && !WoodBends.FitTakeBack(item)) PlankLooks.Step(item);
        }
    }
    [HarmonyPatch(typeof(ShipItem), "UpdateLookText")] internal static class PlankLookTextPatch
    {
        static void Postfix(ShipItem __instance)
        {
            if (!WoodPlanks.IsPlank(__instance)) return;
            var hint = WoodPlanks.HullHint(__instance);
            if (hint != null) { __instance.lookText = hint; __instance.description = ""; }
        }
    }
    internal static class PlankLookUIPatch
    {
        internal static void Postfix(LookUI __instance, GoPointerButton button, TextMesh ___controlsText, TextMesh ___hintText)
        {
            if (!(button is ShipItem item) || !WoodPlanks.Registered) return;
            if (WoodPlanks.IsPlank(item) && WoodPlanks.HullHint(item) != null)
            {
                ___controlsText.text = ""; ___hintText.text = "";
                WoodFields.HideIcons(__instance);
                return;
            }
            var pointer = WoodFields.LookPointer(__instance);
            if (global::Settings.controlsTextEnabled && pointer && pointer.GetHeldItem() is ShipItemInkSet && DrawView.Markable(item))
            {
                WoodFields.HideIcons(__instance); WoodFields.ShowLicon(__instance);
                ___controlsText.text = Rules.CutKitHint;
                return;
            }
            if (global::Settings.controlsTextEnabled && pointer && PalletCut.Hatchet(pointer.GetHeldItem() as ShipItem) && PlankCut.Cuttable(item) && WoodCuts.Marked(item))
            {
                WoodFields.HideIcons(__instance); WoodFields.ShowRicon(__instance);
                ___controlsText.text = PlankCut.AimsAt(item) ? Rules.CutOffHint : Rules.CutHint;
                return;
            }
            if (global::Settings.controlsTextEnabled && pointer && PalletCut.Hatchet(pointer.GetHeldItem() as ShipItem) && PalletCut.Cuttable(item) && PalletCut.BlockReason(item) == null)
            {
                WoodFields.HideIcons(__instance); WoodFields.ShowRicon(__instance);
                ___controlsText.text = "\ncut";
                return;
            }
            if (global::Settings.controlsTextEnabled && WoodPlanks.Unbundleable(item) && pointer && !pointer.GetHeldItem() && WoodPlanks.BlockReason(item) == null)
            {
                WoodFields.ShowLicon(__instance); WoodFields.ShowRicon(__instance);
                ___controlsText.text = item.nailed ? "\nunbundle" : "pick up\nunbundle";
                return;
            }
            if (global::Settings.controlsTextEnabled && pointer && !pointer.GetHeldItem() && PlankLooks.Steppable(item))
            {
                WoodFields.ShowLicon(__instance); WoodFields.ShowRicon(__instance);
                ___controlsText.text = PlankLooks.Hint;
            }
        }
    }

    internal static class WoodPoles
    {
        internal const int PoleIndex = 643, BundleIndex = 644;
        internal const float Thickness = .08f;
        private const int Sides = 8;
        private const float UvPerMetre = Rules.PoleUvPerMetre, U0 = Rules.PoleU0, UWidth = Rules.PoleUWidth, V0 = Rules.PoleV0;
        internal static GameObject Template, BundleTemplate;
        internal static bool Registered => Template;
        internal static readonly HashSet<ShipItem> Live = new HashSet<ShipItem>();
        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        internal static bool IsPole(ShipItem item) => Registered && WoodPlanks.Index(item) == PoleIndex;
        internal static bool IsBundle(ShipItem item) => BundleTemplate && WoodPlanks.Index(item) == BundleIndex;
        internal static float Length(ShipItem pole) { float l = WoodCuts.Count > 0 ? WoodCuts.Length(pole) : -1; return l >= 0 ? l : Rules.PoleLengthOf(pole.health); }
        internal static int DiameterSteps(ShipItem pole) => Rules.PoleDiameterSteps(pole.health);
        internal static float Diameter(ShipItem pole) => Thickness * Rules.PoleDiameterScale(DiameterSteps(pole));
        internal static string SizeText(ShipItem pole)
        {
            bool cut = WoodShape.IsCut(pole);
            return (cut ? Length(pole).ToString("F2", CultureInfo.InvariantCulture) + " m" : Format(Length(pole))) + (DiameterSteps(pole) > 0 ? " x " + (Diameter(pole) * 100).ToString("F1", CultureInfo.InvariantCulture) + " cm" : "") + (cut ? ", cut" : "") + (WoodShape.IsBent(pole) ? ", bent" : "");
        }
        internal static float Mass(ShipItem pole, float lbPerMetre)
        {
            double volume = WoodCuts.Count > 0 ? WoodCuts.Volume(pole) : -1;
            if (volume < 0) return Rules.PoleMass(Length(pole), DiameterSteps(pole), lbPerMetre);
            return Rules.ShapePoleMass(volume, Diameter(pole), lbPerMetre, Rules.PoleDiameterScale(DiameterSteps(pole)));
        }
        internal static bool IsRod(ShipItem item) => IsPole(item) || WoodPlanks.EndMode(item);
        internal static float RodLength(ShipItem item) => IsPole(item) ? Length(item) : WoodPlanks.Length(item);
        internal static bool ShowsHeldLook(ShipItem item) => item && item.held && (IsRod(item) || WoodPlanks.IsPlank(item));
        internal static string Format(float metres) => Rules.PoleLength(metres).ToString("F1", CultureInfo.InvariantCulture) + " m";

        internal static void Register(PrefabsDirectory directory)
        {
            if (Registered || !directory || directory.directory == null) return;
            var dir = directory.directory;
            if (dir.Length > PoleIndex && dir[PoleIndex])
            { Plugin.Log?.LogError("Prefab slot 643 is used by another mod; wood poles are disabled."); return; }
            if (dir.Length <= WoodPlanks.LumberIndex || !dir[WoodPlanks.LumberIndex] || !dir[WoodPlanks.PaintingIndex])
            { Plugin.Log?.LogError("Lumber or painting prefab missing; wood poles are disabled."); return; }
            try
            {
                var holder = new GameObject(Plugin.Namespace + " pole template"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
                var wood = dir[WoodPlanks.LumberIndex].GetComponent<MeshRenderer>().sharedMaterial;
                var o = WoodPlanks.Template(dir[WoodPlanks.PaintingIndex], holder.transform, "643 wood pole", Mesh(Rules.PoleShopLength), wood, PoleIndex,
                    "wood pole", Rules.PoleValue, Rules.PoleMass(Rules.PoleShopLength, 0, WoodWeights.PoleLbm), false);
                var item = o.GetComponent<ShipItem>(); item.wallAttachment = true; item.health = Rules.PoleShopLength; item.amount = 0;
                HeldPose(HeldLook(o, Mesh(Rules.PoleShopLength)), Rules.PoleShopLength); o.AddComponent<PoleHeldLook>();
                if (dir.Length <= BundleIndex) { var resized = new GameObject[BundleIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[PoleIndex] = o; Template = o;
                Plugin.Log?.LogInfo("Registered wood pole (643).");
                if (dir[BundleIndex]) Plugin.Log?.LogError("Prefab slot 644 is used by another mod; wood pole bundles are disabled (no poles in shops).");
                else
                {
                    var bundle = WoodPlanks.Template(dir[WoodPlanks.PaintingIndex], holder.transform, "644 wood pole bundle", BundleMesh(), wood, BundleIndex,
                        "wood pole bundle", Rules.PoleBundleValue, Rules.PoleBundleWeight(WoodWeights.PoleLbm), true);
                    var bundled = bundle.GetComponent<ShipItem>(); bundled.wallAttachment = false; bundled.amount = 0;
                    dir[BundleIndex] = bundle; BundleTemplate = bundle;
                    Plugin.Log?.LogInfo("Registered wood pole bundle (644).");
                }
            }
            catch (Exception e) { Template = null; Plugin.Log?.LogError("Wood pole registration failed; wood poles are disabled. " + e); }
        }

        internal static Mesh Mesh(float metres, int steps = 0) => LookMesh(metres, steps, 0);
        internal static Mesh LookMesh(float metres, int steps, int texture)
        {
            int tenths = Rules.PoleTenths(metres); steps = Mathf.Clamp(steps, 0, Rules.PoleMaxDiameterSteps); if (!Rules.PoleBoard(texture)) texture = 0;
            int key = tenths + 1000 * steps + 100000 * texture;
            if (meshes.TryGetValue(key, out var cached) && cached) return cached;
            float length = tenths / 10f, r = Thickness * Rules.PoleDiameterScale(steps) / 2;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var rings = Rules.PoleRings(length, texture);
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * 2 * Mathf.PI / Sides; var out_ = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                float round = 1 - Mathf.Abs(2f * i / Sides - 1);
                foreach (var d in rings) { v.Add(out_ * r + Vector3.back * d); n.Add(out_); uv.Add(Rules.PoleUv(texture, Rules.PoleAlong(texture, d), round)); }
            }
            int k = rings.Count;
            for (int i = 0; i < Sides; i++) for (int j = 0; j < k - 1; j++) { int p = i * k + j, q = p + k; t.AddRange(new[] { p, p + 1, q, q, p + 1, q + 1 }); }
            Cap(v, n, uv, t, Vector3.zero, r, 0, Vector3.forward, texture);
            Cap(v, n, uv, t, Vector3.zero, r, -length, Vector3.back, texture);
            var m = new Mesh { name = "wood pole " + Format(length) + (steps > 0 ? " x" + Rules.PoleDiameterScale(steps).ToString("F1", CultureInfo.InvariantCulture) : "") + (texture > 0 ? ", " + Rules.PlankTextureNames[texture] : "") };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); if (texture > 0) m.SetUVs(1, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            meshes[key] = m;
            return m;
        }

        private static void Cap(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 at, float r, float z, Vector3 normal, int texture)
        {
            int centre = v.Count; v.Add(at + Vector3.forward * z); n.Add(normal); uv.Add(Rules.PoleUv(texture, r, .5f));
            for (int i = 0; i < Sides; i++)
            {
                float a = i * 2 * Mathf.PI / Sides;
                v.Add(at + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); n.Add(normal);
                uv.Add(Rules.PoleUv(texture, (Mathf.Sin(a) + 1) * r, (Mathf.Cos(a) + 1) / 2));
            }
            for (int i = 0; i < Sides; i++)
            {
                int a = centre + 1 + i, b = centre + 1 + (i + 1) % Sides;
                if (normal == Vector3.forward) t.AddRange(new[] { centre, a, b }); else t.AddRange(new[] { centre, b, a });
            }
        }
        internal const float BundleBand = .1f;
        private static Mesh bundleMesh;
        internal static Mesh BundleMesh()
        {
            if (bundleMesh) return bundleMesh;
            float r = Thickness / 2, length = Rules.PoleShopLength;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Tube(Vector2 at, float radius, float z0, float z1, bool wood)
            {
                int start = v.Count; var dark = new Vector2(.01f, .01f);
                for (int i = 0; i <= Sides; i++)
                {
                    float a = i * 2 * Mathf.PI / Sides, u = U0 + UWidth * (1 - Mathf.Abs(2f * i / Sides - 1)); var out_ = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    v.Add((Vector3)at + out_ * radius + Vector3.forward * z0); n.Add(out_); uv.Add(wood ? new Vector2(u, V0) : dark);
                    v.Add((Vector3)at + out_ * radius + Vector3.forward * z1); n.Add(out_); uv.Add(wood ? new Vector2(u, V0 + (z0 - z1) * UvPerMetre) : dark);
                }
                for (int i = 0; i < Sides; i++) { int p = start + 2 * i; t.AddRange(new[] { p, p + 1, p + 2, p + 2, p + 1, p + 3 }); }
                if (!wood) return;
                Cap(v, n, uv, t, at, r, z0, Vector3.forward, 0);
                Cap(v, n, uv, t, at, r, z1, Vector3.back, 0);
            }
            foreach (var at in new[] { new Vector2(-r, -r), new Vector2(r, -r), new Vector2(r, r), new Vector2(-r, r) }) Tube(at, r, 0, -length, true);
            foreach (float z in new[] { -.4f, -length + .4f }) Tube(Vector2.zero, BundleBand, z + .025f, z - .025f, false);
            var m = new Mesh { name = "wood pole bundle" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return bundleMesh = m;
        }
        internal static List<Pose> BundleLayout(ShipItem bundle)
        {
            float r = Thickness / 2;
            return new[] { new Vector2(-r, -r), new Vector2(r, -r), new Vector2(r, r), new Vector2(-r, r) }
                .Select(a => new Pose(bundle.transform.TransformPoint(new Vector3(a.x, a.y, 0)), bundle.transform.rotation)).ToList();
        }

        internal static void SetLength(ShipItem pole, float metres) { if (pole) SetShape(pole, metres, DiameterSteps(pole)); }
        internal static void SetShape(ShipItem pole, float metres, int steps)
        {
            if (!pole) return;
            float length = Rules.PoleLength(metres); steps = Mathf.Clamp(steps, 0, Rules.PoleMaxDiameterSteps);
            bool cut = WoodCuts.Count > 0 && WoodCuts.IsCut(pole);
            if (!cut) pole.health = Rules.PoleCode(length, steps);
            FitShape(pole, ShowLook(pole, length, steps), cut || WoodCuts.Count > 0 && WoodCuts.IsBent(pole), true);
        }
        internal static void ApplyLength(ShipItem pole) => SetShape(pole, Length(pole), DiameterSteps(pole));
        internal static Mesh ShowLook(ShipItem pole, float length, int steps)
        {
            LookOf(pole, out int texture, out int colour);
            var cut = WoodCuts.Count > 0 ? WoodCuts.CutPoleMesh(pole, steps, texture) : null;
            var mesh = cut ? cut : LookMesh(length, steps, texture);
            ShowMesh(pole, mesh, PlankLooks.MaterialOf(texture, colour), length);
            return mesh;
        }
        internal static void LookOf(ShipItem rod, out int texture, out int colour)
        {
            var look = rod.GetComponent<RodLook>();
            texture = look && PlankLooks.Ready(look.texture) ? look.texture : 0; colour = look ? look.colour : 0;
        }
        internal static void ShowMesh(ShipItem rod, Mesh mesh, Material material, float length)
        {
            var filter = rod.GetComponent<MeshFilter>(); if (filter) filter.sharedMesh = mesh;
            var root = rod.GetComponent<MeshRenderer>(); if (root && material && root.sharedMaterial != material) root.sharedMaterial = material;
            var held = rod.transform.Find(HeldLookName);
            if (held)
            {
                held.GetComponent<MeshFilter>().sharedMesh = mesh; HeldPose(held, length, Lean(rod), Spin(rod));
                var shown = held.GetComponent<MeshRenderer>(); if (shown && material && shown.sharedMaterial != material) shown.sharedMaterial = material;
            }
        }
        internal static void FitShape(ShipItem rod, Mesh mesh, bool stub, bool pole)
        {
            WoodShape.Changed(rod);
            var bounds = mesh.bounds; if (stub) WoodCuts.Stub(rod, ref bounds);
            var box = rod.GetComponent<BoxCollider>(); if (box) { box.size = bounds.size; box.center = bounds.center; }
            var body = rod.itemRigidbodyC; var copy = body ? WoodFields.BoxCol(body) : null;
            if (copy) { copy.size = bounds.size; copy.center = bounds.center; }
            if (WoodCuts.Count > 0) WoodCuts.Shape(rod);
            rod.mass = pole ? Mass(rod, WoodWeights.PoleLbm) : WoodPlanks.Mass(rod, WoodWeights.PlankLb); WoodPlanks.Float(rod);
            if (body && body.GetBody()) body.UpdateMass();
            WoodShape.Changed(rod);
        }
        internal static Transform HeldLook(GameObject o, Mesh mesh)
        {
            var rootLook = o.GetComponent<MeshRenderer>();
            var held = new GameObject(HeldLookName); held.transform.SetParent(o.transform, false); held.SetActive(false);
            held.AddComponent<MeshFilter>().sharedMesh = mesh;
            var heldRenderer = held.AddComponent<MeshRenderer>(); heldRenderer.sharedMaterials = rootLook.sharedMaterials;
            heldRenderer.shadowCastingMode = rootLook.shadowCastingMode; heldRenderer.receiveShadows = rootLook.receiveShadows;
            return held.transform;
        }

        internal const string HeldLookName = "wood pole held look";
        private static readonly Vector3 HeldAxis = new Vector3(0, Mathf.Cos(15 * Mathf.Deg2Rad), Mathf.Sin(15 * Mathf.Deg2Rad));
        internal static void HeldLocal(float length, float lean, float spin, out Vector3 at, out Quaternion turn)
        {
            var roll = Quaternion.AngleAxis(-lean, Vector3.forward);
            turn = roll * Quaternion.FromToRotation(Vector3.back, HeldAxis); at = Vector3.right * HeldRight + roll * (-HeldAxis * (length / 3));
            if (spin != 0) turn *= Quaternion.AngleAxis(spin, Vector3.forward);
        }
        internal const float HeldRight = .3f;
        internal static void HeldPose(Transform look, float length, float lean = 0, float spin = 0)
        { HeldLocal(length, lean, spin, out var at, out var turn); look.localRotation = turn; look.localPosition = at; look.localScale = Vector3.one; }
        internal static Vector3 Low(ShipItem rod, Vector3 at, Quaternion turn)
        {
            var eye = rod && rod.held ? rod.held.transform : null; var filter = rod ? rod.GetComponent<MeshFilter>() : null; var mesh = filter ? filter.sharedMesh : null;
            if (!eye || !mesh) return at;
            var up = eye.up; var right = eye.right; var b = mesh.bounds; var back = Quaternion.Inverse(turn);
            at -= up * (Vector3.Dot(at - eye.position, up) + Rules.Reach(back * up, b.center, b.extents));
            float left = Vector3.Dot(at - eye.position, right) - Rules.Reach(back * -right, b.center, b.extents);
            return left < HeldRight ? at + right * (HeldRight - left) : at;
        }
        internal static void HoldLow(GoPointer pointer) => DrawLow(pointer ? pointer.GetHeldItem() as ShipItem : null);
        internal static void DrawLow(ShipItem rod)
        {
            if (!ShowsHeldLook(rod) || PoleBrace.Braced == rod || PoleBrace.Punting == rod) return;
            var look = rod.transform.Find(HeldLookName); if (!look) return;
            if (!IsRod(rod))
            {
                var flat = Low(rod, rod.transform.position, rod.transform.rotation);
                if ((flat - look.position).sqrMagnitude > 1e-8f || look.localRotation != Quaternion.identity) look.SetPositionAndRotation(flat, rod.transform.rotation);
                return;
            }
            HeldLocal(RodLength(rod), Lean(rod), Spin(rod), out var at, out var turn);
            var to = Low(rod, rod.transform.TransformPoint(at), rod.transform.rotation * turn);
            if ((to - look.position).sqrMagnitude > 1e-8f) look.position = to;
        }

        internal const float MaxLean = 90, DegreesPerInput = 1.2f;
        private static ShipItem leanPole; private static float lean, spin; private static char changed;
        internal static float Lean(ShipItem pole) => pole && pole == leanPole ? lean : 0;
        internal static float Spin(ShipItem pole) => pole && pole == leanPole ? spin : 0;
        internal const float NoTiltLimit = 180;
        internal static float TiltLimit(ShipItem pole) => pole && PoleBrace.Braced == pole ? PoleBrace.MaxTilt : DeftHands.Installed ? NoTiltLimit : MaxLean;
        internal static float Tilt(ShipItem pole) => pole ? Mathf.Clamp(Mathf.DeltaAngle(0, pole.heldRotationOffset), -TiltLimit(pole), TiltLimit(pole)) : 0;
        internal static void ResetLean(ShipItem pole)
        {
            if (!pole) return;
            if (pole == leanPole) { lean = 0; spin = 0; changed = default; }
            pole.heldRotationOffset = 0;
            var look = pole.transform.Find(HeldLookName); if (look) HeldPose(look, RodLength(pole));
        }
        private static ShipItem hungRod; private static Vector3 hungAngle;
        internal static void ReadAngle(ShipItem rod)
        {
            hungRod = null;
            var copy = IsRod(rod) && rod.sold && rod.held ? rod.itemRigidbodyC : null;
            if (!copy || !copy.attached || PoleCarry.Stored(rod) || !DeftHands.HasReset(rod)) return;
            var rest = RestNormal(rod); if (!rest.HasValue) return;
            var turn = copy.transform.rotation; var normal = turn * rest.Value;
            var right = turn * Quaternion.Inverse(rod.transform.rotation) * rod.held.transform.right;
            if (!TipFrame(normal, right, out var frame)) return;
            var line = Quaternion.Inverse(frame) * (turn * Vector3.back); float away = Mathf.Sqrt(line.y * line.y + line.z * line.z);
            float l = Mathf.Atan2(line.x, away) * Mathf.Rad2Deg, t = away < 1e-4f ? 0 : Mathf.Atan2(line.z, line.y) * Mathf.Rad2Deg;
            var straight = Quaternion.Inverse(SurfaceFrame(-normal, right)) * frame; var tipped = Quaternion.Inverse(frame) * turn;
            Vector3 Reading(float tilt, float side)
            {
                var about = straight * Quaternion.AngleAxis(side, Vector3.forward) * Quaternion.Euler(-tilt, 0, 0) * tipped;
                return new Vector3(tilt, side, Vector3.SignedAngle(Vector3.up, about * Vector3.up, Vector3.forward));
            }
            var one = Reading(t, l); var other = Reading(Mathf.DeltaAngle(180, t), Mathf.DeltaAngle(l, 180));
            float Size(Vector3 a) => Mathf.Abs(a.x) + Mathf.Abs(a.y) + Mathf.Abs(a.z);
            hungAngle = Size(one) <= Size(other) ? one : other; hungRod = rod;
            for (int k = 0; k < 3; k++) if (Mathf.Abs(hungAngle[k]) < .05f) hungAngle[k] = 0;
        }
        internal static void SetAngle(ShipItem rod)
        {
            if (!rod || rod != hungRod) return;
            hungRod = null; Own(rod);
            rod.heldRotationOffset = hungAngle.x; lean = hungAngle.y; spin = hungAngle.z;
            var look = rod.transform.Find(HeldLookName); if (look) HeldPose(look, RodLength(rod), lean, spin);
        }
        internal static void DeftReset(PickupableItem item)
        { if (item is ShipItem rod && IsRod(rod) && PoleBrace.Braced != rod && PoleBrace.Punting != rod) ResetLean(rod); }
        private static void Own(ShipItem pole) { if (pole != leanPole) { leanPole = pole; lean = 0; spin = 0; changed = default; } }
        internal static bool Scroll(PickupableItem item, float input)
        {
            var pole = item as ShipItem;
            if (!IsRod(pole) || !pole.sold || !pole.held) return true;
            if (PoleBrace.Punting == pole) return false;
            Own(pole); changed = 't';
            float limit = TiltLimit(pole), tilt = Tilt(pole) + input * DegreesPerInput;
            pole.heldRotationOffset = limit >= NoTiltLimit ? Mathf.DeltaAngle(0, tilt) : Mathf.Clamp(tilt, -limit, limit);
            return false;
        }
        internal static bool KeepScroll;
        private static int leanFrame = -1, spinFrame = -1;
        internal static Func<bool> TestLeanKey, TestSpinKey;
        internal static float TestWheel;
        internal static void LeanScroll(GoPointer pointer)
        {
            KeepScroll = false; float test = TestWheel; TestWheel = 0;
            var pole = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (!IsRod(pole) || !pole.sold) return;
            bool leaning = TestLeanKey?.Invoke() ?? GameInput.GetKey(InputName.RotateH);
            if (!leaning && !(TestSpinKey?.Invoke() ?? GameInput.GetKey(InputName.RotateV))) return;
            float input = test != 0 ? test : GameInput.GetScrollAxis() * 25;
            if (input == 0) return;
            KeepScroll = true;
            if (PoleBrace.Braced == pole || PoleBrace.Punting == pole) return;
            Own(pole);
            if (leaning) { changed = 'l'; leanFrame = Time.frameCount; lean = Turned(lean + input * DegreesPerInput); }
            else { changed = 's'; spinFrame = Time.frameCount; spin = Turned(spin + input * DegreesPerInput); }
            var look = pole.transform.Find(HeldLookName); if (look) HeldPose(look, RodLength(pole), lean, spin);
        }
        private static float Turned(float degrees) => LeanLimit >= NoTiltLimit ? Mathf.DeltaAngle(0, degrees) : Mathf.Clamp(degrees, -MaxLean, MaxLean);
        private static ShipItem rolledPole; private static float otherRoll; private static int rolledFrame = -10;
        internal static void SeeHeld(GoPointer pointer)
        {
            var pole = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (!IsRod(pole) || !pole.sold || PoleBrace.Braced == pole) return;
            var beyond = Quaternion.Inverse(pointer.transform.rotation * Quaternion.Euler(pole.heldRotationOffset, 0, 0)) * pole.transform.rotation;
            float roll = Vector3.Angle(beyond * Vector3.forward, Vector3.forward) > 1 ? 0 : Vector3.SignedAngle(Vector3.up, beyond * Vector3.up, Vector3.forward);
            if (!ReferenceEquals(rolledPole, pole)) rolledPole = pole; otherRoll = Mathf.Abs(roll) < .05f ? 0 : roll; rolledFrame = Time.frameCount;
        }
        internal static float LeanLimit => DeftHands.Installed ? NoTiltLimit : MaxLean;
        internal static float SeenLean(ShipItem pole)
        {
            float l = Lean(pole) - (pole && pole == rolledPole && Time.frameCount - rolledFrame <= 2 ? otherRoll : 0);
            return LeanLimit >= NoTiltLimit ? Mathf.DeltaAngle(0, l) : Mathf.Clamp(l, -MaxLean, MaxLean);
        }
        internal static string AngleText(ShipItem pole, bool degreeSign)
        {
            if (!Angle(pole, out char kind, out int v)) return "";
            return ", " + (kind == 't' ? "tilt " : kind == 's' ? "spin " : "lean ") + (v > 0 ? "+" : "") + v + (degreeSign ? "\u00B0" : " deg");
        }
        internal static bool Angle(ShipItem pole, out char kind, out int v)
        {
            kind = default; v = 0;
            if (!pole || pole != leanPole || changed == default) return false;
            kind = changed; v = Mathf.RoundToInt(changed == 't' ? Tilt(pole) : changed == 's' ? spin : lean);
            return true;
        }
        internal static Quaternion Tipped(Vector3 normal, Quaternion straight, float tilt, float lean, float spin, Vector3 right)
        {
            if (Mathf.Abs(spin) >= .01f) straight *= Quaternion.AngleAxis(spin, Vector3.forward);
            if (Mathf.Abs(tilt) < .01f && Mathf.Abs(lean) < .01f || !TipFrame(normal, right, out var frame)) return straight;
            return frame * Quaternion.Euler(tilt, 0, 0) * Quaternion.AngleAxis(-lean, Vector3.forward) * Quaternion.Inverse(frame) * straight;
        }
        private static bool TipFrame(Vector3 normal, Vector3 right, out Quaternion frame)
        {
            Vector3 side; frame = Quaternion.identity;
            if (Mathf.Abs(normal.y) > .8f) side = Vector3.ProjectOnPlane(right, normal);
            else { side = Vector3.Cross(Vector3.up, normal); if (Vector3.Dot(side, right) < 0) side = -side; }
            if (side.sqrMagnitude < 1e-6f) return false;
            frame = Quaternion.LookRotation(Vector3.Cross(side.normalized, normal), normal); return true;
        }
        internal static float RestLift(ShipItem rod, Quaternion turn, Vector3 normal) { var s = WoodShape.Of(rod); return s != null ? s.Lift(turn, normal) : 0; }
        internal static void LeanOnWall(ShipItem held)
        {
            float l = SeenLean(held), t = Tilt(held), s = Spin(held);
            if (!IsRod(held) || !held.held || !held.itemRigidbodyC || AimedPole && aimedBy == held && aimedFrame == Time.frameCount) return;
            if (Mathf.Abs(l) < .01f && Mathf.Abs(t) < .01f && Mathf.Abs(s) < .01f && !(WoodFields.InRangeOfWall(held) && DeftHands.Turned(held))) return;
            var copy = held.itemRigidbodyC.transform;
            var toCopy = copy.rotation * Quaternion.Inverse(held.transform.rotation);
            if (Mathf.Abs(t) >= .01f && !Untilted(held, copy, toCopy)) return;
            if (!WoodFields.InRangeOfWall(held)) return;
            var straight = WoodFields.AttachRot(held); var normal = straight * (DeftHands.SurfaceTurn(held, out var deft) ? Quaternion.Inverse(deft) * Vector3.back : Vector3.back);
            WoodFields.AttachRot(held) = Tipped(normal, straight, t, l, s, toCopy * held.held.transform.right);
            WoodFields.AttachPos(held) += normal * RestLift(held, WoodFields.AttachRot(held), normal);
            SeeRest(held, normal);
            try { WoodFields.SetUpTargeter(held, WoodFields.AttachPos(held), WoodFields.AttachRot(held), held.GetComponent<MeshFilter>().sharedMesh); }
            catch (Exception e) { Plugin.Log?.LogWarning("The tilted pole's ghost could not be drawn: " + (e.InnerException ?? e).Message); }
        }
        private static bool Untilted(ShipItem held, Transform copy, Quaternion toCopy)
        {
            float offset = Mathf.DeltaAngle(0, held.heldRotationOffset); var side = held.held.transform.right;
            var forward = Quaternion.AngleAxis(-offset, toCopy * side) * copy.forward;
            if (Physics.Raycast(new Ray(copy.position, forward), out var hit, 1.3f) && hit.distance >= .1f)
            {
                WoodFields.AttachPos(held) = hit.point;
                WoodFields.AttachRot(held) = Quaternion.LookRotation(-hit.normal, hit.normal.y > .8f ? Quaternion.AngleAxis(-offset, side) * held.transform.up : Vector3.up);
                WoodFields.InRangeOfWall(held) = true;
                var rot = WoodFields.AttachRot(held); if (DeftTurn(held, -hit.normal, toCopy * side, ref rot)) WoodFields.AttachRot(held) = rot;
                return true;
            }
            WoodFields.InRangeOfWall(held) = false;
            var targeter = held.held.GetTargeter(); if (targeter) WoodFields.TargeterActive(targeter) = false;
            return false;
        }

        internal const float DeftWallUp = .8f;
        internal static bool DeftTurn(ShipItem held, Vector3 into, Vector3 right, ref Quaternion rot)
        {
            if (!DeftHands.SurfaceTurn(held, out var turn)) return false;
            rot = SurfaceFrame(into, right) * turn; return true;
        }
        private static Quaternion SurfaceFrame(Vector3 into, Vector3 right)
        {
            if (Mathf.Abs(into.y) <= DeftWallUp) return Quaternion.LookRotation(into, Vector3.up);
            var side = Vector3.ProjectOnPlane(right, into);
            return side.sqrMagnitude >= 1e-6f ? Quaternion.LookRotation(into, Vector3.Cross(into, side.normalized)) : Quaternion.FromToRotation(Vector3.forward, into);
        }

        internal const float TapSeconds = .4f;
        private static bool qHeld, qBraced, qRepeated; private static int qDownFrame; private static float qRepeatAt;
        private static bool eHeld, eBraced, eRepeated; private static int eDownFrame; private static float eRepeatAt;
        internal static Func<bool> TestQKey, TestEKey;
        private static bool testQWas, testEWas;

        internal const float AttachReach = 2.55f;
        internal static ShipItem AimedPole;
        internal static Pose AimedAt;
        private static ShipItem aimedBy; private static int aimedFrame; private static Transform aimedShip; private static Pose aimedLocal;
        private static RaycastHit[] aimHits = new RaycastHit[32];
        internal static bool SnapTarget(ShipItem t) => t.nailed || t.wallAttachment && t.itemRigidbodyC && t.itemRigidbodyC.attached;
        private static void Consider(ShipItem pole, ShipItem held, Ray eye, bool snapping, ref ShipItem target, ref float near, ref Vector3 normal)
        {
            if (!pole || pole == held || !pole.sold || !(pole.nailed || snapping && SnapTarget(pole)) || PoleCarry.Riding(pole)) return;
            float far = near + Span(pole, IsPole(pole)); if ((pole.transform.position - eye.origin).sqrMagnitude > far * far) return;
            if (WoodCuts.Count > 0 && WoodCuts.Parted(pole))
            {
                if (WoodCuts.Aim(pole, eye, near, out float at, out var face) && at >= .1f && at < near) { target = pole; near = at; normal = face; }
                return;
            }
            var box = pole.GetComponent<BoxCollider>(); if (!box) return;
            var t = pole.transform; Vector3 o = t.InverseTransformPoint(eye.origin) - box.center, d = t.InverseTransformDirection(eye.direction), half = box.size / 2;
            float enter = 0, leave = near; int axis = -1; float sign = 0; bool miss = false;
            for (int k = 0; k < 3 && !miss; k++)
            {
                if (Mathf.Abs(d[k]) < 1e-6f) { miss = Mathf.Abs(o[k]) > half[k]; continue; }
                float a = (-half[k] - o[k]) / d[k], b = (half[k] - o[k]) / d[k];
                if (a > b) { var x = a; a = b; b = x; }
                if (a > enter) { enter = a; axis = k; sign = d[k] > 0 ? -1 : 1; }
                leave = Mathf.Min(leave, b); miss = enter > leave;
            }
            if (miss || axis < 0 || enter < .1f || enter >= near) return;
            var n = Vector3.zero; n[axis] = sign;
            target = pole; near = enter; normal = t.TransformDirection(n).normalized;
        }
        internal static void AimAtPole(ShipItem held, Ray eye)
        {
            ShipItem target = null; float near = 0; Vector3 normal = default;
            if (held.held) target = AimTarget(held, eye, out near, out normal);
            if (!ReferenceEquals(AimedPole, target)) AimedPole = target;
            if (!target) { if (ReferenceEquals(aimedBy, held)) aimedBy = null; return; }
            var at = eye.GetPoint(near);
            var turn = Mathf.Abs(normal.y) > .8f ? Quaternion.LookRotation(-normal, held.transform.up) : Quaternion.LookRotation(-normal, Vector3.up);
            WoodFields.InRangeOfWall(held) = true; DeftTurn(held, -normal, held.held.transform.right, ref turn);
            if (IsRod(held)) { turn = Tipped(normal, turn, Tilt(held), SeenLean(held), Spin(held), held.held.transform.right); at += normal * RestLift(held, turn, normal); SeeRest(held, normal); }
            WoodFields.InRangeOfWall(held) = true; WoodFields.AttachPos(held) = at; WoodFields.AttachRot(held) = turn; AimedAt = new Pose(at, turn);
            held.held.GetTargeter().DisplayTargeter(at, turn, held.GetComponent<MeshFilter>().sharedMesh);
            if (!ReferenceEquals(aimedBy, held)) aimedBy = held;
            aimedFrame = Time.frameCount;
            var ship = target.currentActualBoat; if (aimedShip != ship) aimedShip = ship;
            if (ship) aimedLocal = new Pose(ship.InverseTransformPoint(at), Quaternion.Inverse(ship.rotation) * turn);
        }
        private static ShipItem AimTarget(ShipItem held, Ray eye, out float near, out Vector3 normal)
        {
            ShipItem target = null; near = AttachReach; normal = default; bool snapping = TestSnapKey?.Invoke() ?? RodKeys.SnapHeld();
            foreach (var pole in Live) Consider(pole, held, eye, snapping, ref target, ref near, ref normal);
            foreach (var pole in WoodPlanks.Live) Consider(pole, held, eye, snapping, ref target, ref near, ref normal);
            if (!target) return null;
            int hits = Physics.RaycastNonAlloc(eye, aimHits, near - .05f, Rules.PointerMask, QueryTriggerInteraction.Ignore);
            while (hits == aimHits.Length) { aimHits = new RaycastHit[hits * 2]; hits = Physics.RaycastNonAlloc(eye, aimHits, near - .05f, Rules.PointerMask, QueryTriggerInteraction.Ignore); }
            for (int i = 0; i < hits; i++)
            {
                var h = aimHits[i]; var c = h.collider;
                if (h.distance < .1f || c.transform.IsChildOf(held.transform) || held.itemRigidbodyC && c.transform.IsChildOf(held.itemRigidbodyC.transform) || c.GetComponentInParent<ItemRigidbody>() || c.GetComponentInParent<ShipItem>()) continue;
                return null;
            }
            return target;
        }
        internal static void OnPoleDrop(ShipItem pole)
        {
            if (pole != aimedBy || aimedFrame != Time.frameCount || !aimedShip || !pole.itemRigidbodyC || !WoodFields.InRangeOfWall(pole)) return;
            var ship = aimedShip; aimedBy = null;
            if (pole.currentActualBoat != ship)
            {
                var embark = WaterEntry.Tarps.Link(ship)?.GetComponent<Collider>();
                if (embark) try { WoodFields.EnterBoat(pole, embark); } catch (Exception e) { Plugin.Log?.LogWarning("A wood pole could not board the ship: " + (e.InnerException ?? e).Message); }
            }
            if (pole.currentActualBoat != ship) return;
            pole.transform.SetPositionAndRotation(ship.TransformPoint(aimedLocal.position), ship.rotation * aimedLocal.rotation);
#pragma warning disable SW052
            pole.itemRigidbodyC.ForceRigidbodyToWalkCol(); pole.itemRigidbodyC.attached = true;
#pragma warning restore SW052
        }

        internal const int DropPasses = 4;
        private static Collider[] dropHits = new Collider[16];
        private static int dropMask, dropMaskLayer = -1;
        internal static void DropAsHeld(ShipItem rod)
        {
            if (!ShowsHeldLook(rod) || !rod.sold || PoleBrace.Braced == rod || WoodFields.PointedAtButton(rod.held)) return;
            var copy = rod.itemRigidbodyC;
            if (!copy || copy.attached || copy.GetCurrentInventorySlot() || copy.GetCurrentBox() || copy.inStove) return;
            var look = rod.transform.Find(HeldLookName); if (!look) return;
            var pose = new Pose(look.position, look.rotation);
            PoleCarry.Dropped(rod, Quaternion.Inverse(pose.rotation) * rod.held.transform.up);
            look.localPosition = Vector3.zero; look.localRotation = Quaternion.identity;
            WoodPallets.Place(rod, pose);
            var boat = rod.currentActualBoat; var walk = rod.currentWalkCol;
            bool trueBox = WoodCuts.TrueBox(rod, copy, out var keepCentre, out var keepSize);
            var push = DropClear(copy, boat && walk ? walk.up : Vector3.up);
            if (trueBox) WoodCuts.KeepBox(copy, keepCentre, keepSize);
            if (push == Vector3.zero) return;
            if (boat && walk) push = boat.rotation * (Quaternion.Inverse(walk.rotation) * push);
            WoodPallets.Place(rod, new Pose(pose.position + push, pose.rotation));
        }
        internal const int LiftSteps = 14, OverHalvings = 8; internal const float LiftSpare = .5f, OverStep = .05f, LeftInside = .001f;
        private static Collider[] overHits = new Collider[16];
        private static Vector3 DropClear(ItemRigidbody copy, Vector3 up)
        {
            var box = WoodFields.BoxCol(copy); if (!box) return Vector3.zero;
            int layer = copy.gameObject.layer;
            if (layer != dropMaskLayer) { dropMask = 0; for (int i = 0; i < 32; i++) if (!Physics.GetIgnoreLayerCollision(layer, i)) dropMask |= 1 << i; dropMaskLayer = layer; }
            var t = copy.transform; var at = t.position; var turn = t.rotation; var half = box.size * .5f;
            var cc = Refs.charController; var player = cc ? cc.transform : null; var rod = copy.GetShipItem();
            float reach = Rules.Reach(Quaternion.Inverse(turn) * up, Vector3.zero, half), rise = 2 * reach + LiftSpare, floor = 0, lift = 0;
            float clear = cc ? Vector3.Dot(player.TransformPoint(cc.center + Vector3.down * (cc.height * .5f)), up) + cc.stepOffset - Vector3.Dot(at + turn * box.center, up) + reach : 0;
            int n = DropOverlap(box, at, turn, half);
            for (int i = 0; i < n; i++)
            {
                var c = dropHits[i]; if (!Solid(c, box, player, rod)) continue;
                float l = c is MeshCollider mesh && !mesh.convex ? RiseOver(box, at, turn, half, c, up, rise) : Rise(box, at, turn, c, up, rise);
                lift = Mathf.Max(lift, l);
                if (clear > 0 && !Into(box, at + up * clear, turn, c)) floor = Mathf.Max(floor, l);
            }
            var low = Passes(box, at + up * floor, turn, half, player, rod); float left = Inside(box, low, turn, half, player, rod);
            if (left > LeftInside && lift > floor) { var high = Passes(box, at + up * lift, turn, half, player, rod); if (Inside(box, high, turn, half, player, rod) < left) low = high; }
            return low - t.position;
        }
        private static Vector3 Passes(BoxCollider box, Vector3 at, Quaternion turn, Vector3 half, Transform player, ShipItem rod)
        {
            for (int pass = 0; pass < DropPasses; pass++)
            {
                int n = DropOverlap(box, at, turn, half);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    var c = dropHits[i];
                    if (!Solid(c, box, player, rod)) continue;
                    if (!Physics.ComputePenetration(box, at, turn, c, c.transform.position, c.transform.rotation, out var dir, out float depth) || depth < 1e-4f) continue;
                    at += dir * depth; moved = true;
                }
                if (!moved) break;
            }
            return at;
        }
        private static float Inside(BoxCollider box, Vector3 at, Quaternion turn, Vector3 half, Transform player, ShipItem rod)
        {
            int n = DropOverlap(box, at, turn, half); float most = 0;
            for (int i = 0; i < n; i++)
            {
                var c = dropHits[i];
                if (Solid(c, box, player, rod) && Physics.ComputePenetration(box, at, turn, c, c.transform.position, c.transform.rotation, out _, out float depth) && depth > most) most = depth;
            }
            return most;
        }
        private static bool Overlaps(BoxCollider box, Vector3 at, Quaternion turn, Vector3 half, Collider c)
        {
            int n = Physics.OverlapBoxNonAlloc(at + turn * box.center, half, overHits, turn, dropMask, QueryTriggerInteraction.Ignore);
            if (n == overHits.Length) { overHits = new Collider[n * 2]; n = Physics.OverlapBoxNonAlloc(at + turn * box.center, half, overHits, turn, dropMask, QueryTriggerInteraction.Ignore); }
            for (int i = 0; i < n; i++) if (overHits[i] == c) return true;
            return false;
        }
        private static float RiseOver(BoxCollider box, Vector3 at, Quaternion turn, Vector3 half, Collider c, Vector3 up, float rise)
        {
            if (!Overlaps(box, at, turn, half, c)) return 0;
            float low = 0, high = -1;
            for (int k = 1; k * OverStep <= rise + .001f; k++) { float s = k * OverStep; if (!Overlaps(box, at + up * s, turn, half, c)) { high = s; break; } low = s; }
            if (high < 0) return 0;
            for (int k = 0; k < OverHalvings; k++) { float mid = (low + high) * .5f; if (Overlaps(box, at + up * mid, turn, half, c)) low = mid; else high = mid; }
            return high;
        }
        private static int DropOverlap(BoxCollider box, Vector3 at, Quaternion turn, Vector3 half)
        {
            int n = Physics.OverlapBoxNonAlloc(at + turn * box.center, half, dropHits, turn, dropMask, QueryTriggerInteraction.Ignore);
            if (n == dropHits.Length) { dropHits = new Collider[n * 2]; n = Physics.OverlapBoxNonAlloc(at + turn * box.center, half, dropHits, turn, dropMask, QueryTriggerInteraction.Ignore); }
            return n;
        }
        private static bool Solid(Collider c, BoxCollider box, Transform player, ShipItem rod)
        {
            if (!c || c == box || c.CompareTag("Boat") || player && c.transform.IsChildOf(player)) return false;
            var other = c.GetComponentInParent<ItemRigidbody>(); var item = GroupBody.RiderOf(c);
            if (!item) item = other ? other.GetShipItem() : c.GetComponentInParent<ShipItem>();
            return !other && !item || item && item != rod && item.sold && SnapTarget(item) && !PoleCarry.Riding(item);
        }
        private static bool Into(BoxCollider box, Vector3 at, Quaternion turn, Collider c) =>
            Physics.ComputePenetration(box, at, turn, c, c.transform.position, c.transform.rotation, out _, out float depth) && depth >= 1e-4f;
        private static float Rise(BoxCollider box, Vector3 at, Quaternion turn, Collider c, Vector3 up, float rise)
        {
            if (!Into(box, at, turn, c) || Into(box, at + up * rise, turn, c)) return 0;
            float low = 0, high = rise;
            for (int k = 0; k < LiftSteps; k++) { float mid = (low + high) * .5f; if (Into(box, at + up * mid, turn, c)) low = mid; else high = mid; }
            return high;
        }

        internal static Func<bool> TestSnapKey;
        internal static ShipItem SnappedTo;
        internal static int SnappedFrame = -1, SnapKind, SnappedPiece, SnappedHeld;
        private static ShipItem keptTarget, keptBy; private static int keptKind, keptHold, keptSide, keptPiece, keptHeld, keptFrame = -1;
        private struct HeldPiece { internal Quaternion turn, laid, back; internal Vector3 rod, pivot; internal WoodBox box; internal bool standing, strip; }
        private struct SnapBest { internal ShipItem to; internal int kind, hold, side, piece, heldPiece; internal Pose pose; internal float score; }
        private static readonly HeldPiece[] heldPoses = new HeldPiece[Rules.CutStraightMost];
        private static float Lift(WoodShape hs, in HeldPiece hp, Quaternion turn, Vector3 n) => hs.Lift(hp.strip ? turn * hp.back : turn, n);
        private static readonly float cosTight = (float)Math.Cos(Rules.SnapTurn * Math.PI / 180), cosLoose = (float)Math.Cos(Rules.SnapTurn * Rules.SnapLetGo * Math.PI / 180),
            sinTight = (float)Math.Sin(Rules.SnapTurn * Math.PI / 180), sinLoose = (float)Math.Sin(Rules.SnapTurn * Rules.SnapLetGo * Math.PI / 180), tanLoose = (float)Math.Tan(Rules.SnapTurn * Rules.SnapLetGo * Math.PI / 180);
        private struct SnapPiece
        {
            internal Rules.RestBox box; internal int k, end; internal bool round;
            internal SnapPiece(Vector3 at, Quaternion turn, Vector3 centre, Vector3 size, int axis, bool round)
            { box = Rules.RestBox.Of(at + turn * centre, turn, size * .5f); k = axis; this.round = round; }
            internal SnapPiece(Vector3 centre, Vector3 x, Vector3 y, Vector3 z, Vector3 size) { box = new Rules.RestBox { c = centre, x = x, y = y, z = z, h = size * .5f }; k = 2; round = false; }
            internal float Support(Vector3 d)
            {
                float z = Vector3.Dot(d, box.z);
                return round ? Mathf.Abs(z) * box.h.z + box.h.x * Mathf.Sqrt(Mathf.Max(0, 1 - z * z)) : Mathf.Abs(Vector3.Dot(d, box.x)) * box.h.x + Mathf.Abs(Vector3.Dot(d, box.y)) * box.h.y + Mathf.Abs(z) * box.h.z;
            }
        }
        private static void Unsnap() { if (!ReferenceEquals(keptTarget, null)) keptTarget = null; }
        internal static void Snap(ShipItem held)
        {
            if (!(TestSnapKey?.Invoke() ?? RodKeys.SnapHeld()) || !held.held || !WoodFields.InRangeOfWall(held) || !IsRod(held) || PoleBrace.Braced == held || PoleBrace.Punting == held) { Unsnap(); return; }
            var targeter = held.held.GetTargeter(); var hs = WoodShape.Of(held); var hb = hs != null ? hs.snap : default;
            if (!targeter || !WoodFields.TargeterActive(targeter) || !hb.found || hs.bent) { Unsnap(); return; }
            if (!ReferenceEquals(keptBy, held) || keptFrame < Time.frameCount - 1) Unsnap();
            var turn = WoodFields.ActiveRot(targeter); var at = WoodFields.ActivePos(targeter);
            var n = (restSeenBy == held && restSeenFrame == Time.frameCount ? turn * (Quaternion.Inverse(WoodFields.AttachRot(held)) * restSeenNormal) : turn * Vector3.back).normalized;
            bool pole = IsPole(held), kept = keptTarget;
            var face = aimedBy == held && aimedFrame == Time.frameCount && AimedPole ? AimedPole : null;
            var aimed = face && IsPole(face) == pole ? face : null;
            var foot = at - n * hs.Lift(turn, n);
            bool heldCut = !pole && hs.cut;
            int hCount = HeldPieces(held, hs, hb, turn, at, n, foot, pole, kept, heldCut, out bool anyStanding);
            SnapPiece onto = default; bool onFace = false;
            if (face && !WoodShape.IsBent(face))
            {
                var fb = WoodShape.SnapBox(face);
                if (fb.found) { var ft = face.transform; onto = new SnapPiece(ft.position, ft.rotation, fb.center, fb.size, 2, IsPole(face)); onFace = true; }
            }
            float own = hb.center.magnitude + hb.size.magnitude + Rules.SnapGap * Rules.SnapLetGo * (anyStanding ? 1 + tanLoose : 1);
            var best = new SnapBest { score = float.MaxValue };
            foreach (var t in pole ? Live : WoodPlanks.Live)
            {
                if (!t || t == held || !t.sold || !SnapTarget(t) || PoleCarry.Riding(t)) continue;
                var tt = t.transform; float far = own + Span(t, pole); if ((tt.position - at).sqrMagnitude > far * far) continue;
                var tsh = WoodShape.Of(t); var tb = tsh.snap; if (!tb.found) continue;
                WoodCuts.Strip[] ts = null; Rules.CutRun[] tr = null; bool bent = tsh.bent, cut = !pole && tsh.cut && !bent, pieced = cut || bent;
                int tStraight = bent ? WoodCuts.BentEnds(t, out ts) : cut ? WoodCuts.Strips(t, out ts, out tr) : 1, tCount = cut ? tStraight + tr.Length : tStraight;
                float tThick = cut ? tb.size.y : 0, tMid = cut ? tb.center.y : 0;
                bool end = pole || WoodPlanks.EndMode(t), line = t == aimed;
                for (int ti = 0; ti < tCount; ti++)
                {
                    bool curve = cut && ti >= tStraight;
                    var tp = curve ? default : pieced ? new SnapPiece(tt.position, tt.rotation * ts[ti].turn, ts[ti].box.center, ts[ti].box.size, 2, pole) : new SnapPiece(tt.position, tt.rotation, tb.center, tb.size, end ? 2 : 0, pole);
                    if (bent) tp.end = ts[ti].end;
                    if (pieced && !curve && line && !OnPiece(tp, foot, n)) continue;
                    for (int hi = 0; hi < hCount; hi++)
                    {
                        var hp = heldPoses[hi]; var fn = n;
                        if (curve)
                        {
                            var near = line ? foot : hp.standing ? at + hp.turn * hp.box.center : hp.pivot + hp.laid * hp.box.center;
                            if (!CurvePiece(tt, tr[ti - tStraight], tThick, tMid, near, out tp)) continue;
                            if (line) { float fx = Vector3.Dot(n, tp.box.x); if (Mathf.Abs(fx) >= Rules.SnapCurveFace) fn = fx > 0 ? tp.box.x : -tp.box.x; if (!OnPiece(tp, foot, fn)) continue; }
                        }
                        bool mine = t == keptTarget && ti == keptPiece && hi == keptHeld;
                        int kind = Kind(hs, hp, at, foot, n, fn, tp, line, pieced, end, pole, mine, out var pose, out int hold, out int side);
                        if (kind == Rules.SnapNone) continue;
                        if (hp.strip) pose.rotation *= hp.back;
                        if (!line && onFace && !StaysOn(onto, n, pose, hb, pole)) continue;
                        float score = Rules.SnapScore(kind, mine && kind == keptKind, Vector3.ProjectOnPlane(pose.position - at, n).sqrMagnitude);
                        if (score >= best.score || (pieced || heldCut) && !Clear(held, pose, t)) continue;
                        best = new SnapBest { to = t, kind = kind, hold = hold, side = side, pose = pose, piece = ti, heldPiece = hi, score = score };
                    }
                }
            }
            if (!best.to) { Unsnap(); return; }
            Take(held, targeter, best);
        }
        private static int HeldPieces(ShipItem held, WoodShape hs, WoodBox hb, Quaternion turn, Vector3 at, Vector3 n, Vector3 foot, bool pole, bool kept, bool heldCut, out bool anyStanding)
        {
            WoodCuts.Strip[] strips = null;
            int hCount = heldCut ? WoodCuts.Strips(held, out strips, out _) : 1; anyStanding = false;
            for (int hi = 0; hi < hCount; hi++)
            {
                var hp = new HeldPiece { turn = turn, back = Quaternion.identity, box = hb };
                if (heldCut) { var s = strips[hi]; hp.strip = true; hp.turn = turn * s.turn; hp.back = s.back; hp.box = s.box; }
                var h = new SnapPiece(at, hp.turn, hp.box.center, hp.box.size, 2, pole);
                hp.standing = Rules.SnapStandsUp(Mathf.Abs(Vector3.Dot(h.box.z, n)), kept && keptHeld == hi ? keptKind : Rules.SnapNone);
                hp.rod = hp.turn * Vector3.back;
                hp.laid = hp.standing ? hp.turn : Laid(hp.turn, n, pole); hp.pivot = hp.standing ? at : foot + n * Lift(hs, hp, hp.laid, n);
                heldPoses[hi] = hp; anyStanding |= hp.standing;
            }
            return hCount;
        }
        private static int Kind(WoodShape hs, in HeldPiece hp, Vector3 at, Vector3 foot, Vector3 n, Vector3 fn, SnapPiece tp, bool line, bool cut, bool end, bool pole, bool mine, out Pose pose, out int hold, out int side)
        {
            hold = Rules.HoldNone; side = 0;
            if (!line) return !hp.standing ? Lying(hp, n, tp, pole, mine, !cut && !hp.strip, !pole && !hp.strip, out pose) : pole ? Post(hs, hp, foot, n, tp, mine, out pose) : Standing(hs, hp, foot, n, tp, end, mine, out pose, out hold);
            if (!hp.standing) return FrameLying(hs, hp, at, fn, tp, end, pole, mine, out pose, out hold, out side);
            pose = default;
            if (hp.strip) return Rules.SnapNone;
            int kind = Rules.SnapNone;
            if (!cut) kind = EndFace(hs, hp, n, tp, end, pole, mine, out pose, out hold);
            if (kind == Rules.SnapNone) kind = FrameSquare(hs, hp, foot, fn, tp, pole, mine, out pose, out hold);
            return kind;
        }
        private static void Take(ShipItem held, GoPointerTargeter targeter, in SnapBest best)
        {
            var pose = best.pose; var to = best.to;
            WoodFields.AttachPos(held) = pose.position; WoodFields.AttachRot(held) = pose.rotation; AimedAt = pose;
            targeter.DisplayTargeter(pose.position, pose.rotation, WoodFields.ActiveMesh(targeter));
            var ship = to.currentActualBoat;
            if (aimedBy != held) aimedBy = held;
            if (aimedShip != ship) aimedShip = ship;
            aimedFrame = Time.frameCount;
            if (ship) aimedLocal = new Pose(ship.InverseTransformPoint(pose.position), Quaternion.Inverse(ship.rotation) * pose.rotation);
            if (keptTarget != to) keptTarget = to;
            if (!ReferenceEquals(keptBy, held)) keptBy = held;
            if (SnappedTo != to) SnappedTo = to;
            keptKind = best.kind; keptHold = best.hold; keptSide = best.side; keptPiece = best.piece; keptHeld = best.heldPiece; keptFrame = Time.frameCount;
            SnapKind = best.kind; SnappedPiece = best.piece; SnappedHeld = best.heldPiece; SnappedFrame = Time.frameCount;
        }
        private static bool OnPiece(SnapPiece tp, Vector3 foot, Vector3 n) => Mathf.Abs(Vector3.Dot(foot - tp.box.c, n) - tp.Support(n)) <= Rules.SnapOnFace;
        private static bool CurvePiece(Transform tt, Rules.CutRun run, float thick, float mid, Vector3 near, out SnapPiece tp)
        {
            tp = default; var l = tt.InverseTransformPoint(near);
            if (!Rules.CutCurveAt(run, new Vector2(-l.z, l.x), out var at, out var dir, out var o, out float sup)) return false;
            float deep = Mathf.Max(thick, Rules.CutCurvePiece); var c = at + o * (sup - deep / 2);
            var x = tt.TransformDirection(new Vector3(o.y, 0, -o.x)); var y = tt.up;
            tp = new SnapPiece(tt.TransformPoint(new Vector3(c.y, mid, -c.x)), x, y, Vector3.Cross(x, y), new Vector3(deep, thick, Rules.CutCurvePiece));
            return true;
        }
        private static bool Clear(ShipItem held, Pose pose, ShipItem t)
        {
            var a = PoleCarry.Piece(held, pose.position, pose.rotation); var b = PoleCarry.Piece(t);
            return !Rules.PiecesTouch(a, b, -(Mathf.Max(WoodCuts.Slack(held), WoodCuts.Slack(t)) + Rules.SnapInto));
        }
        private static float Span(ShipItem t, bool pole)
        {
            if (pole) return Length(t) + Diameter(t);
            return WoodPlanks.Length(t) + WoodPlanks.Width(t) + WoodPlanks.Thick(t);
        }
        private static Quaternion Laid(Quaternion turn, Vector3 n, bool pole)
        {
            var dir = turn * Vector3.back; var flat = Vector3.ProjectOnPlane(dir, n);
            if (flat.sqrMagnitude < 1e-6f) return turn;
            flat.Normalize();
            var q = Quaternion.FromToRotation(dir, flat) * turn;
            return Quaternion.AngleAxis(Rules.RodRoll(Vector3.SignedAngle(q * Vector3.up, n, flat), pole, Rules.HoldNone), flat) * q;
        }
        private static bool StaysOn(SnapPiece face, Vector3 n, Pose pose, WoodBox hb, bool pole)
        {
            int k = 0; float most = Mathf.Abs(Vector3.Dot(face.box.x, n));
            for (int i = 1; i < 3; i++) { float a = Mathf.Abs(Vector3.Dot(face.box.Axis(i), n)); if (a > most) { most = a; k = i; } }
            Vector3 u = face.box.Axis((k + 1) % 3), v = face.box.Axis((k + 2) % 3);
            var g = new SnapPiece(pose.position, pose.rotation, hb.center, hb.size, 2, pole); var d = g.box.c - face.box.c;
            return Rules.OnFace(Vector3.Dot(d, u), Vector3.Dot(d, v), face.Support(u), face.Support(v), g.Support(u), g.Support(v));
        }
        private static int Lying(in HeldPiece hp, Vector3 n, SnapPiece tp, bool pole, bool mine, bool ends, bool square, out Pose pose)
        {
            WoodBox hb = hp.box; Quaternion laid = hp.laid; Vector3 pivot = hp.pivot;
            pose = default;
            bool keep = mine && (keptKind == Rules.SnapBeside || keptKind == Rules.SnapEnds || keptKind == Rules.SnapSquare);
            var ax = tp.box.Axis(tp.k); float tilt = Vector3.Dot(ax, n);
            if (Mathf.Abs(tilt) > (keep ? sinLoose : sinTight)) return Rules.SnapNone;
            var g = new SnapPiece(pivot, laid, hb.center, hb.size, 2, pole);
            if (Mathf.Abs(Vector3.Dot(g.box.c - tp.box.c, n)) >= Mathf.Max(tp.Support(n), g.Support(n))) return Rules.SnapNone;
            var x = (ax - n * tilt).normalized; var z = Vector3.Cross(n, x); Vector3 e = pivot - tp.box.c, o = g.box.c - pivot;
            float phi = Vector3.SignedAngle(g.box.z, x, n), dx = Vector3.Dot(e, x), dz = Vector3.Dot(e, z), ox = Vector3.Dot(o, x), oz = Vector3.Dot(o, z);
            float tx = tp.Support(x), tz = tp.Support(z), ha = g.Support(g.box.z), hc = g.Support(Vector3.Cross(n, g.box.z));
            int kind = Rules.SnapPlace(phi, dx, dz, ox, oz, tx, tz, ha, hc, square, keep ? Rules.SnapGap * Rules.SnapLetGo : Rules.SnapGap, keep ? Rules.SnapTurn * Rules.SnapLetGo : Rules.SnapTurn,
                out float rot, out float nx, out float nz, keep && keptKind == Rules.SnapSquare, ends);
            if (keep && kind != keptKind) kind = Rules.SnapPlace(phi, dx, dz, ox, oz, tx, tz, ha, hc, square, Rules.SnapGap, Rules.SnapTurn, out rot, out nx, out nz, false, ends);
            if (kind != Rules.SnapNone) pose = new Pose(pivot + x * (nx - dx) + z * (nz - dz), Quaternion.AngleAxis(rot, n) * laid);
            return kind;
        }
        private static int Post(WoodShape hs, in HeldPiece hp, Vector3 foot, Vector3 n, SnapPiece tp, bool mine, out Pose pose)
        {
            WoodBox hb = hp.box; Quaternion turn = hp.turn; Vector3 back = hp.rod;
            pose = default;
            bool keep = mine && keptKind == Rules.SnapPosts;
            var a = Vector3.Dot(tp.box.z, n) < 0 ? -tp.box.z : tp.box.z;
            if (Vector3.Dot(a, n) < (keep ? cosLoose : cosTight)) return Rules.SnapNone;
            var r2 = Quaternion.FromToRotation(back, a) * turn; var at = foot + n * Lift(hs, hp, r2, n);
            if (!Rules.PostBeside(at + r2 * hb.center - tp.box.c, a, n, tp.box.h.x + hb.size.x * .5f, keep ? Rules.SnapGap * Rules.SnapLetGo : Rules.SnapGap, tp.box.h.z + hb.size.z * .5f, out var slide)) return Rules.SnapNone;
            pose = new Pose(at + slide, r2);
            return Rules.SnapPosts;
        }
        private static int Standing(WoodShape hs, in HeldPiece hp, Vector3 foot, Vector3 n, SnapPiece tp, bool end, bool mine, out Pose pose, out int hold)
        {
            WoodBox hb = hp.box; Quaternion turn = hp.turn; Vector3 back = hp.rod;
            pose = default; hold = Rules.HoldNone;
            bool keep = mine && keptKind == Rules.SnapStanding;
            var ta = tp.box.Axis(tp.k); var a = Vector3.Dot(ta, n) < 0 ? -ta : ta;
            if (Vector3.Dot(a, n) < (keep ? cosLoose : cosTight)) return Rules.SnapNone;
            var r1 = Quaternion.FromToRotation(back, a) * turn;
            var x = tp.box.Axis(end ? 0 : 1); var z = Vector3.Cross(a, x);
            var d = foot + n * Lift(hs, hp, r1, n) + r1 * hb.center - tp.box.c; d -= a * Vector3.Dot(d, a);
            float phi = Vector3.SignedAngle(r1 * Vector3.right, x, a), dx = Vector3.Dot(d, x), dz = Vector3.Dot(d, z);
            int place = Rules.SnapPlace(phi, dx, dz, 0, 0, tp.Support(x), tp.Support(z), hb.size.x / 2, hb.size.y / 2, true, keep ? Rules.SnapGap * Rules.SnapLetGo : Rules.SnapGap,
                keep ? Rules.SnapTurn * Rules.SnapLetGo : Rules.SnapTurn, out float rot, out float nx, out float nz, keep && keptHold == Rules.HoldSquare);
            if (place == Rules.SnapNone) return place;
            var r2 = Quaternion.AngleAxis(rot, a) * r1; var at = foot + n * Lift(hs, hp, r2, n);
            var p = at + r2 * hb.center - tp.box.c;
            if (!Rules.SlideOnSurface(p, x * nx + z * nz - (p - a * Vector3.Dot(p, a)), a, n, tp.Support(ta) + hb.size.z / 2, out var slide)) return Rules.SnapNone;
            pose = new Pose(at + slide, r2); hold = place == Rules.SnapSquare ? Rules.HoldSquare : Rules.HoldParallel;
            return Rules.SnapStanding;
        }
        private static int EndFace(WoodShape hs, in HeldPiece hp, Vector3 n, SnapPiece tp, bool end, bool pole, bool mine, out Pose pose, out int hold)
        {
            Quaternion turn = hp.turn;
            pose = default; hold = Rules.HoldNone;
            if (Mathf.Abs(Vector3.Dot(tp.box.Axis(tp.k), n)) < .999f) return Rules.SnapNone;
            var r2 = Quaternion.FromToRotation(turn * Vector3.back, n) * turn;
            var wt = tp.box.Axis(end ? 0 : 1); wt = (wt - n * Vector3.Dot(wt, n)).normalized;
            float spin = Vector3.SignedAngle(r2 * Vector3.right, wt, n), roll = Rules.RodRoll(spin, pole, mine && keptKind == Rules.SnapEndFace ? keptHold : Rules.HoldNone);
            r2 = Quaternion.AngleAxis(roll, n) * r2;
            pose = new Pose(tp.box.c + n * tp.Support(n) + n * Lift(hs, hp, r2, n), r2);
            if (!pole) hold = Rules.HoldOf(spin, roll);
            return Rules.SnapEndFace;
        }
        private static int FrameSquare(WoodShape hs, in HeldPiece hp, Vector3 foot, Vector3 n, SnapPiece tp, bool pole, bool mine, out Pose pose, out int hold)
        {
            WoodBox hb = hp.box; Quaternion turn = hp.turn;
            pose = default; hold = Rules.HoldNone;
            var a = tp.box.Axis(tp.k); if (Mathf.Abs(Vector3.Dot(a, n)) > .01f) return Rules.SnapNone;
            bool keep = mine && keptKind == Rules.SnapFrameSquare;
            var b = Vector3.Cross(n, a);
            var r = Quaternion.FromToRotation(turn * Vector3.back, n) * turn;
            float spin = Vector3.SignedAngle(r * Vector3.right, a, n), roll = Rules.RodRoll(spin, pole, keep ? keptHold : Rules.HoldNone);
            r = Quaternion.AngleAxis(roll, n) * r;
            var g = new SnapPiece(Vector3.zero, r, hb.center, hb.size, 2, pole);
            var off = Vector3.ProjectOnPlane(r * hb.center, n); var face = tp.box.c + n * tp.Support(n); var d = foot + off - face;
            float s = Vector3.Dot(d, a), c = Vector3.Dot(d, b), ta = tp.Support(a), tc = tp.Support(b), ga = g.Support(a), gc = g.Support(b);
            float near = Rules.SnapGap * Rules.SnapCornerShare * (keep ? Rules.SnapLetGo : 1);
            if (!Rules.FlushOn(s, ta, ga, near, out var fs) || !Rules.FlushOn(c, tc, gc, near, out var fc)) return Rules.SnapNone;
            pose = new Pose(face + a * fs + b * fc - off + n * Lift(hs, hp, r, n), r);
            if (!pole) hold = Rules.HoldOf(spin, roll);
            return Rules.SnapFrameSquare;
        }
        private static int FrameLying(WoodShape hs, in HeldPiece hp, Vector3 at, Vector3 n, SnapPiece tp, bool end, bool pole, bool mine, out Pose pose, out int hold, out int edgeSide)
        {
            WoodBox hb = hp.box; Quaternion turn = hp.turn;
            pose = default; hold = Rules.HoldNone; edgeSide = 0;
            var a = tp.box.Axis(tp.k); if (Mathf.Abs(Vector3.Dot(a, n)) > .01f) return Rules.SnapNone;
            bool keep = mine && (keptKind == Rules.SnapFrameBeside || keptKind == Rules.SnapFrameFace); int was = keep ? keptHold : Rules.HoldNone;
            var w = tp.box.Axis(end ? 0 : 1); var th = tp.box.Axis(end ? 1 : 2);
            if (tp.Support(th) > tp.Support(w)) th = w;
            var dir = turn * Vector3.back; var foot = at - n * Lift(hs, hp, turn, n);
            float near = Rules.SnapGap * Rules.SnapCornerShare * (keep ? Rules.SnapLetGo : 1), ta = tp.Support(a), along = Vector3.Dot(dir, a);
            bool edge = pole || Mathf.Abs(Vector3.Dot(n, th)) < .99f;
            if (edge && !Rules.HeldSquare(Mathf.Acos(Mathf.Min(1, Mathf.Abs(along))) * Mathf.Rad2Deg, was))
            {
                var ad = along < 0 ? -a : a;
                var r = Quaternion.FromToRotation(dir, ad) * turn;
                r = Quaternion.AngleAxis(Rules.RodRoll(Vector3.SignedAngle(r * Vector3.right, n, ad), pole, Rules.HoldNone), ad) * r;
                var g = new SnapPiece(Vector3.zero, r, hb.center, hb.size, 2, pole); var d = foot + n * Lift(hs, hp, r, n) + r * hb.center - tp.box.c;
                var side = Vector3.Cross(a, n); float s = Vector3.Dot(d, a), ga = g.Support(a), ts = tp.Support(side), gs = g.Support(side), o = 0;
                if (!Rules.FlushOn(s, ta, ga, near, out var fs)) return Rules.SnapNone;
                if (tp.end != 0) fs = Rules.BendLevel(tp.end, ta, ga);
                if (!pole && Mathf.Abs(ts - gs) > 1e-4f)
                {
                    edgeSide = Rules.EdgeSide(Vector3.Dot(at + turn * hb.center - tp.box.c, side), keep && keptKind == Rules.SnapFrameBeside ? keptSide : 0);
                    o = edgeSide * Mathf.Abs(ts - gs);
                }
                pose = new Pose(tp.box.c + n * (tp.Support(n) + g.Support(n)) + a * fs + side * o - r * hb.center, r);
                hold = Rules.HoldParallel;
                return Rules.SnapFrameBeside;
            }
            if (Vector3.ProjectOnPlane(dir, n).sqrMagnitude < 1e-6f) return Rules.SnapNone;
            var q = Laid(turn, n, pole);
            float spin = Vector3.SignedAngle(q * Vector3.back, a, n), roll = Rules.HeldRoll(spin, edge ? Rules.HoldSquare : was);
            q = Quaternion.AngleAxis(roll, n) * q;
            var gq = new SnapPiece(Vector3.zero, q, hb.center, hb.size, 2, pole); var d2 = foot + n * Lift(hs, hp, q, n) + q * hb.center - tp.box.c;
            var across = Vector3.Cross(n, a);
            float s2 = Vector3.Dot(d2, a), c2 = Vector3.Dot(d2, across), tc = tp.Support(across), ga2 = gq.Support(a), gc = gq.Support(across);
            if (!Rules.FlushOn(s2, ta, ga2, near, out var fa) || !Rules.FlushOn(c2, tc, gc, near, out var fc)) return Rules.SnapNone;
            hold = Rules.HoldOf(spin, roll);
            if (tp.end != 0 && hold == Rules.HoldParallel) fa = Rules.BendLevel(tp.end, ta, ga2);
            pose = new Pose(tp.box.c + n * (tp.Support(n) + gq.Support(n)) + a * fa + across * fc - q * hb.center, q);
            return Rules.SnapFrameFace;
        }
        internal static void DrawNow(ShipItem held)
        {
            int index = WoodPlanks.Index(held);
            if (index != PoleIndex && index != WoodPlanks.PlankIndex || !held.held) return;
            var targeter = held.held.GetTargeter(); if (!targeter) return;
            var shown = WoodFields.TargeterRenderer(targeter); var ghost = WoodFields.TargeterObject(targeter);
            if (!shown || !ghost) return;
            if (!WoodFields.TargeterActive(targeter)) { if (shown.enabled) shown.enabled = false; return; }
            var mesh = WoodFields.ActiveMesh(targeter); var filter = WoodFields.TargeterFilter(targeter);
            if (filter && filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            ghost.transform.SetPositionAndRotation(WoodFields.ActivePos(targeter), WoodFields.ActiveRot(targeter));
            if (!shown.enabled) shown.enabled = true;
            PoleGhost.Draw(targeter);
        }

        internal static bool AttachesAnyway(ShipItem item) => item && item.held && item.sold && (IsPole(item) || WoodPlanks.IsPlank(item)) && PoleBrace.Braced != item && WoodFields.InRangeOfWall(item);
        internal static void UnblockedLook(PickupableItemCollisionChecker checker)
        {
            if (checker.collisions <= 0) return;
            var item = WoodFields.CheckerItem(checker); if (AttachesAnyway(item)) item.enableRedOutline = false;
        }
        internal static void UnblockedDrop(GoPointer pointer)
        {
            var item = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (AttachesAnyway(item) && item.colChecker) item.colChecker.allowObstructedDropping = true;
        }

        internal static string PickupNotice(ShipItem pole) => "Wood pole " + SizeText(pole) + (WoodShape.IsCut(pole) ? "" : PoleCarry.Carries(pole) ? " (things on it: size fixed)" : " (" + RodKeys.LengthPair(true) + ": length, " + RodKeys.WidthPair(true) + ": diameter)");
        private static bool CutFixed(ShipItem rod) { if (!WoodShape.IsCut(rod)) return false; Notice.Show(Rules.CutSizeFixed); return true; }
        internal static void Keys(GoPointer pointer)
        {
            var held = pointer ? pointer.GetHeldItem() as ShipItem : null;
            PoleBrace.Keys(pointer, held);
            WoodPlanks.ModeKey(pointer, held);
            if (held && PoleBrace.Punting == held) { eHeld = false; qHeld = false; widthRepeating = 0; thickRepeating = 0; lengthRepeating = 0; return; }
            if (!GameState.playing || !IsRod(held) || !held.sold || held.nailed)
            {
                eHeld = false; qHeld = false;
                if (!PointedKeys(pointer)) { widthRepeating = 0; thickRepeating = 0; lengthRepeating = 0; }
                return;
            }
            bool pole = IsPole(held);
            WidthKeys(held);
            if (WoodPlanks.IsPlank(held)) PlankThickKeys(held);
            int step = 0; float now = Time.unscaledTime;
            var shorter = RodKeys.ShorterKey(pole); var longer = RodKeys.LongerKey(pole);
            bool e, eDown;
            if (TestEKey != null) { e = TestEKey(); eDown = e && !testEWas; testEWas = e; }
            else { e = RodKeys.Held(shorter); eDown = RodKeys.Down(shorter); testEWas = false; }
            if (eDown)
            {
                eHeld = true; eDownFrame = Time.frameCount; eBraced = PoleBrace.Braced == held; eRepeated = false; eRepeatAt = now + TapSeconds;
                if (eBraced) step = -1;
            }
            else if (eHeld && e && now >= eRepeatAt && (eBraced || spinFrame < eDownFrame)) { step = -1; eRepeated = true; eRepeatAt = now + (pole ? RepeatSeconds : FineRepeatSeconds); }
            if (eHeld && !e) { if (!eBraced && !eRepeated && spinFrame < eDownFrame) step = -1; eHeld = false; }
            bool q, qDown;
            if (TestQKey != null) { q = TestQKey(); qDown = q && !testQWas; testQWas = q; }
            else { q = RodKeys.Held(longer); qDown = RodKeys.Down(longer); testQWas = false; }
            if (qDown)
            {
                qHeld = true; qDownFrame = Time.frameCount; qBraced = PoleBrace.Braced == held; qRepeated = false; qRepeatAt = now + TapSeconds;
                if (qBraced) step = 1;
            }
            else if (qHeld && q && now >= qRepeatAt && (qBraced || leanFrame < qDownFrame)) { step = 1; qRepeated = true; qRepeatAt = now + (pole ? RepeatSeconds : FineRepeatSeconds); }
            if (qHeld && !q) { if (!qBraced && !qRepeated && leanFrame < qDownFrame) step = 1; qHeld = false; }
            if (Resizable(held, step, pole ? PoleCarry.LengthFixed : PoleCarry.PlankFixed)) StepLength(held, step);
        }
        private static bool Resizable(ShipItem rod, int step, string refused)
        {
            if (step == 0 || CutFixed(rod)) return false;
            if (PoleCarry.Carries(rod)) { Notice.Show(refused); return false; }
            return true;
        }
        private static void StepLength(ShipItem rod, int step)
        {
            WoodCuts.Unfit(rod); WoodBends.Forget(rod);
            if (WoodPlanks.IsPlank(rod))
            {
                var s = WoodPlanks.Shape(rod); int to = Rules.PlankLengthStepped(s.length, step);
                if (to != s.length) { s.length = to; WoodPlanks.SetShape(rod, s); }
                float metres = Rules.PlankLength(to);
                if (metres >= Rules.PlankMaxLength || metres <= Rules.PlankShortest) Notice.Show("Wood plank " + metres.ToString("F2", CultureInfo.InvariantCulture) + " m" + (metres >= Rules.PlankMaxLength ? " (longest)" : " (shortest)"));
                return;
            }
            float before = Length(rod), after = Rules.PoleLength(before + step * Rules.PoleStep);
            if (after != before) SetLength(rod, after);
            if (after >= Rules.PoleMax || after <= Rules.PoleMin) Notice.Show("Wood pole " + Format(after) + (after >= Rules.PoleMax ? " (longest)" : " (shortest)"));
        }

        internal const KeyCode LongerKey = KeyCode.Q, ShorterKey = KeyCode.E;
        internal static Func<KeyCode, bool> TestLengthKey;
        private static int lengthRepeating; private static float lengthRepeatAt;
        internal static ShipItem Pointed(GoPointer pointer)
        {
            var item = pointer ? pointer.GetPointedAtItem() : null;
            if (!item || item == pointer.GetHeldItem() || pointer.GetHeldItem() is ShipItemHammer || !IsRod(item) || !item.sold || item.nailed || item.held) return null;
            var copy = item.itemRigidbodyC;
            return copy && copy.attached && !copy.GetCurrentInventorySlot() && !copy.GetCurrentBox() && !copy.inStove ? item : null;
        }
        private static bool PointedKeys(GoPointer pointer)
        {
            var rod = GameState.playing && !GameState.inCursorMenu && !WoodBends.Active ? Pointed(pointer) : null;
            if (!rod) return false;
            bool pole = IsPole(rod);
            int length = TestLengthKey != null ? (TestLengthKey(LongerKey) ? 1 : TestLengthKey(ShorterKey) ? -1 : 0)
                : PairStep(RodKeys.LongerKey(pole), RodKeys.ShorterKey(pole), ref lengthRepeating, ref lengthRepeatAt, pole ? RepeatSeconds : FineRepeatSeconds);
            int width = WidthStep(pole), thick = pole ? 0 : ThickStep();
            if ((length != 0 || width != 0 || thick != 0) && CutFixed(rod)) return true;
            if (length != 0) ResizeAttached(rod, () => StepLength(rod, length), pole ? PoleCarry.LengthFixed : PoleCarry.PlankFixed);
            if (width != 0) ResizeAttached(rod, () => StepWidth(rod, width), pole ? SizeFixed : PoleCarry.PlankFixed);
            if (thick != 0) ResizeAttached(rod, () => StepThick(rod, thick), PoleCarry.PlankFixed);
            return true;
        }
        private static void ResizeAttached(ShipItem rod, Action step, string refused)
        {
            if (PoleCarry.ThingsOn(rod)) { Notice.Show(refused); return; }
            var area = WaterEntry.CoverEvents.WorldBounds(rod);
            var normal = RestNormal(rod); var turn = rod.transform.rotation;
            float before = normal.HasValue ? RestLift(rod, turn, turn * normal.Value) : 0, code = rod.health;
            step();
            var moved = Vector3.zero;
            if (normal.HasValue)
            {
                float lift = RestLift(rod, turn, turn * normal.Value) - before;
                if (Mathf.Abs(lift) > 1e-5f) { moved = turn * normal.Value * lift; MoveAttached(rod, moved); }
            }
            if (rod.health != code) PoleCarry.Resized(rod, moved);
            area.Encapsulate(WaterEntry.CoverEvents.WorldBounds(rod));
            WaterEntry.CoverEvents.RecheckBeneath(rod, area);
        }
        private static void MoveAttached(ShipItem rod, Vector3 by)
        {
            var at = rod.transform.position + by; rod.transform.position = at;
            var copy = rod.itemRigidbodyC; var boat = rod.currentActualBoat; var walk = rod.currentWalkCol;
            var p = WoodFields.OnBoat(copy) && boat && walk ? walk.TransformPoint(boat.InverseTransformPoint(at)) : at;
            copy.transform.position = p; var body = copy.GetBody(); if (body) body.position = p;
        }
        private static readonly Dictionary<ShipItem, Vector3> restNormals = new Dictionary<ShipItem, Vector3>();
        private static ShipItem restSeenBy; private static int restSeenFrame = -1; private static Vector3 restSeenNormal;
        private static void SeeRest(ShipItem held, Vector3 normal) { restSeenBy = held; restSeenFrame = Time.frameCount; restSeenNormal = normal; }
        internal static void Attached(ShipItem rod)
        {
            if (!IsRod(rod) || !rod.itemRigidbodyC) return;
            restNormals.Remove(rod);
            foreach (var gone in restNormals.Keys.Where(k => !k).ToList()) restNormals.Remove(gone);
            if (!rod.itemRigidbodyC.attached) return;
            var turn = WoodFields.AttachRot(rod);
            restNormals[rod] = Quaternion.Inverse(turn) * (rod == restSeenBy && restSeenFrame == Time.frameCount ? restSeenNormal : turn * Vector3.back);
            WoodBends.Placed(rod);
        }
        private static Vector3? RestNormal(ShipItem rod)
        {
            if (restNormals.TryGetValue(rod, out var n)) return n;
            var found = FindRest(rod); if (found.HasValue) restNormals[rod] = found.Value;
            return found;
        }
        internal static Vector3? FindRest(ShipItem rod)
        {
            var copy = rod && rod.itemRigidbodyC ? rod.itemRigidbodyC.transform : null; if (!copy) return null;
            var turn = copy.rotation; var pivot = copy.position; var from = pivot + turn * Vector3.back * .02f;
            Vector3? best = null; float near = float.MaxValue;
            foreach (var way in new[] { Vector3.forward, Vector3.right, Vector3.left, Vector3.up, Vector3.down })
            {
                var dir = turn * way;
                foreach (var h in Physics.RaycastAll(from, dir, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var c = h.collider.transform;
                    if (h.distance >= near || c.IsChildOf(rod.transform) || c.IsChildOf(copy) || Vector3.Dot(h.normal, dir) >= 0) continue;
                    if (Mathf.Abs(Vector3.Dot(pivot - h.point, h.normal) - RestLift(rod, turn, h.normal)) > .01f) continue;
                    near = h.distance; best = Quaternion.Inverse(turn) * h.normal;
                }
            }
            return best;
        }
        internal static bool KeepsRest(ShipItem rod) => rod && restNormals.ContainsKey(rod);
        internal static void ForgetRest(ShipItem rod) { if (rod) restNormals.Remove(rod); }
        internal const KeyCode WiderKey = KeyCode.O, NarrowerKey = KeyCode.L;
        internal const string SizeFixed = "Diameter fixed: things on the pole";
        private static int widthRepeating; private static float widthRepeatAt;
        internal static Func<KeyCode, bool> TestWidthKey;
        private static void WidthKeys(ShipItem rod)
        {
            bool pole = IsPole(rod); if (!pole && !WoodPlanks.IsPlank(rod)) return;
            int step = WidthStep(pole);
            if (Resizable(rod, step, pole ? SizeFixed : PoleCarry.PlankFixed)) StepWidth(rod, step);
        }
        private static void StepWidth(ShipItem rod, int step) { if (IsPole(rod)) StepDiameter(rod, step); else if (WoodPlanks.IsPlank(rod)) StepPlankWidth(rod, step); }
        private static void StepDiameter(ShipItem pole, int step)
        {
            int was = DiameterSteps(pole), to = Mathf.Clamp(was + step, 0, Rules.PoleMaxDiameterSteps);
            if (to != was) SetShape(pole, Length(pole), to);
            if (to >= Rules.PoleMaxDiameterSteps || to <= 0) Notice.Show("Wood pole " + (Diameter(pole) * 100).ToString("F1", CultureInfo.InvariantCulture) + " cm across" + (to >= Rules.PoleMaxDiameterSteps ? " (thickest)" : " (thinnest)"));
        }
        private static int WidthStep(bool pole) =>
            TestWidthKey != null ? (TestWidthKey(WiderKey) ? 1 : TestWidthKey(NarrowerKey) ? -1 : 0)
            : PairStep(pole ? RodKeys.Key.PoleThicker : RodKeys.Key.PlankWider, pole ? RodKeys.Key.PoleThinner : RodKeys.Key.PlankNarrower, ref widthRepeating, ref widthRepeatAt);
        internal const float RepeatSeconds = .08f, FineRepeatSeconds = .04f;
        private static int PairStep(RodKeys.Key up, RodKeys.Key down, ref int held, ref float at, float every = RepeatSeconds)
        {
            float now = Time.unscaledTime;
            int step = KeyStep(up, 1, now, ref held, ref at, every), back = KeyStep(down, -1, now, ref held, ref at, every);
            return back != 0 ? back : step;
        }
        private static int KeyStep(RodKeys.Key key, int dir, float now, ref int held, ref float at, float every)
        {
            int step = 0;
            if (RodKeys.Down(key)) { step = dir; held = dir; at = now + TapSeconds; }
            else if (held == dir && RodKeys.Held(key) && now >= at) { step = dir; at = now + every; }
            if (held == dir && !RodKeys.Held(key)) held = 0;
            return step;
        }
        private static void StepPlankWidth(ShipItem plank, int step)
        {
            var s = WoodPlanks.Shape(plank); var to = Rules.PlankWider(s, step);
            if (to.grid != s.grid || to.width != s.width) WoodPlanks.SetShape(plank, to);
            if (to.grid >= Rules.PlankGridSizes || to.grid <= 1) Notice.Show("Wood plank " + WoodPlanks.Width(plank).ToString("F2", CultureInfo.InvariantCulture) + " m wide" + (to.grid >= Rules.PlankGridSizes ? " (widest)" : " (narrowest)"));
        }
        internal const KeyCode ThickerKey = KeyCode.I, ThinnerKey = KeyCode.K;
        private static int thickRepeating; private static float thickRepeatAt;
        internal static Func<KeyCode, bool> TestThickKey;
        private static int ThickStep() => TestThickKey != null ? (TestThickKey(ThickerKey) ? 1 : TestThickKey(ThinnerKey) ? -1 : 0)
            : PairStep(RodKeys.Key.PlankThicker, RodKeys.Key.PlankThinner, ref thickRepeating, ref thickRepeatAt);
        private static void PlankThickKeys(ShipItem plank)
        {
            int step = ThickStep();
            if (Resizable(plank, step, PoleCarry.PlankFixed)) StepThick(plank, step);
        }
        private static void StepThick(ShipItem plank, int step)
        {
            var s = WoodPlanks.Shape(plank); int to = Mathf.Clamp(s.thick + step, 0, Rules.PlankMaxThickSteps);
            if (to != s.thick) { s.thick = to; WoodPlanks.SetShape(plank, s); }
            if (to >= Rules.PlankMaxThickSteps || to <= 0) Notice.Show("Wood plank " + WoodPlanks.Thick(plank).ToString("F3", CultureInfo.InvariantCulture) + " m thick" + (to >= Rules.PlankMaxThickSteps ? " (thickest)" : " (thinnest)"));
        }
    }
    internal static class WoodBends
    {
        internal const int Idle = 0, Started = 1, Sharp = 2, Part = 3, Chosen = 4;
        internal static int Stage { get; private set; }
        internal static ShipItem Piece { get; private set; }
        internal static Rules.ShapeBend Work => work;
        internal static float Live => live;
        internal static Func<bool> TestT, TestR, TestQ, TestE; internal static float TestWheel;
        private static Rules.ShapeBend work, before;
        private static bool inRecord, turned, pole, degreeSign, degreeRead;
        private static float start, end, live, uStart, uEnd, length, along;
        private static Rules.ShapeCurve curve; private static Vector3 startAt;
        private static int version, drawnVersion = -1; private static float drawnA0 = -1, drawnA1 = -1;
        private static Mesh tint; private static readonly List<Vector3> tintV = new List<Vector3>(); private static readonly List<int> tintT = new List<int>();
        private static List<(string key, string what)> lines; private static int linesFor = -1; private static KeyCode lineT, lineR, lineQ, lineE;

        internal static bool Active => Stage != Idle;
        internal static bool Making(ShipItem rod) => Stage != Idle && ReferenceEquals(Piece, rod);
        internal static bool Bendable(ShipItem rod) => rod && rod.sold && !rod.nailed && (WoodPoles.IsPole(rod) || WoodPlanks.EndMode(rod));

        internal static void Update(GoPointer pointer)
        {
            bool t = TestT != null ? TestT() : GameInput.GetKeyDown(InputName.Throw);
            if (Stage == Idle)
            {
                if (!ReferenceEquals(fitPiece, null) && (!fitPiece || fitPiece.held)) Forget();
                if (t) { Begin(pointer); return; }
                if (TestShift != null ? TestShift() : RodKeys.SnapHeld()) FitKeys(pointer); else if (!ReferenceEquals(litFor, null) || !ReferenceEquals(lit, null)) Unlight();
                return;
            }
            if (!Holds(pointer)) { Finish(); return; }
            if (TestR != null ? TestR() : !GameState.inCursorMenu && GameInput.GetKeyDown(InputName.Activate)) { TakeBack(); if (Stage == Idle) return; }
            else if (t) { Press(); if (Stage == Idle) return; }
            float wheel = TestWheel != 0 ? TestWheel : GameInput.GetScrollAxis(); TestWheel = 0;
            if (wheel != 0 && !RodKeys.SnapHeld())
            {
                bool q = TestQ != null ? TestQ() : GameInput.GetKey(InputName.RotateH), e = !q && (TestE != null ? TestE() : GameInput.GetKey(InputName.RotateV));
                Turn(pointer.transform, wheel > 0 ? 1 : -1, q ? 1 : e ? 2 : 0);
            }
            if (Stage == Started) Follow(pointer.transform);
            if (Stage != Idle) Draw(pointer);
        }
        private static bool Holds(GoPointer pointer)
        {
            var p = Piece;
            if (!p || p.held || !p.sold || p.nailed || !GameState.playing || BoatCamera.on || !pointer || pointer.GetHeldItem()) return false;
            var copy = p.itemRigidbodyC; if (!copy || !copy.attached) return false;
            return (pointer.transform.position - p.transform.TransformPoint(startAt)).sqrMagnitude <= Rules.BendReach * Rules.BendReach;
        }
        private static void Begin(GoPointer pointer)
        {
            if (!GameState.playing || GameState.inCursorMenu || BoatCamera.on || !pointer || pointer.GetHeldItem() || WoodFields.Hit == null) return;
            var rod = WoodPoles.Pointed(pointer); if (!Bendable(rod)) return;
            var hit = WoodFields.Hit(pointer); if (!hit.collider) return;
            Read(pointer.lookUI);
            Start(rod, Rules.BendNearest(WoodCuts.CurveOf(rod), WoodPoles.RodLength(rod), rod.transform.InverseTransformPoint(hit.point), Vector3.zero));
        }
        internal static bool Start(ShipItem rod, float a)
        {
            if (!Bendable(rod)) return false;
            if (ReferenceEquals(rod, fitPiece)) Forget();
            bool isPole = WoodPoles.IsPole(rod);
            if (PoleCarry.ThingsOn(rod)) { Notice.Show(isPole ? Rules.BendFixedPole : Rules.BendFixedPlank); return false; }
            if (WoodCuts.Unread) { Notice.Show(Rules.CutUnread); return false; }
            Piece = rod; pole = isPole; Measure();
            var r = WoodCuts.Of(rod); int k = Rules.BendAt(r, Rules.BendU(curve, along, a));
            if (k >= 0)
            {
                before = work = r.bends[k]; inRecord = true; turned = false; uStart = work.from; uEnd = work.End;
                start = Rules.BendOwn(curve, along, uStart); end = Rules.BendOwn(curve, along, uEnd); Stage = Chosen; Moved();
                Notice.Show("Bend: " + Rules.BendText(work, pole, degreeSign));
                return true;
            }
            if (r != null && r.bends.Count >= Rules.BendMost) { Notice.Show(Rules.BendTooMany); Clear(); return false; }
            start = live = end = Rules.BendSnap(a, length); uStart = uEnd = Rules.BendU(curve, along, start); work = default; inRecord = false; turned = false; Stage = Started; Moved();
            return true;
        }
        internal static void EndAt(float a) { if (Stage != Started) return; live = Rules.BendSnap(a, length); Press(); }
        internal static void Press()
        {
            if (Stage != Started) { Finish(); return; }
            if (Mathf.Abs(live - start) < 1e-4f) return;
            end = live; uEnd = Rules.BendU(curve, along, end);
            work = new Rules.ShapeBend { from = Mathf.Min(uStart, uEnd), length = Mathf.Abs(uEnd - uStart) }; inRecord = false; turned = false; Stage = Part; version++;
        }
        internal static void Finish()
        {
            if (Stage >= Sharp && turned && Piece)
                Plugin.Log?.LogInfo((pole ? "Wood pole" : "Wood plank") + " bent: " + Rules.BendText(work, pole, false) + " over " + work.length.ToString("F2", CultureInfo.InvariantCulture)
                    + " m from " + work.from.ToString("F2", CultureInfo.InvariantCulture) + " m, " + (WoodCuts.Of(Piece)?.bends.Count ?? 0) + " bend(s) on it.");
            Clear();
        }
        private static void Clear()
        {
            var rod = Piece; var r = rod ? WoodCuts.Of(rod) : null;
            Stage = Idle; if (!ReferenceEquals(Piece, null)) Piece = null; curve = null; inRecord = false; turned = false; version++;
            if (Rules.BendUnplace(r)) Reshaped(rod, pole, r);
        }
        internal static void TakeBack()
        {
            if (Stage == Started) { Clear(); return; }
            var r = WoodCuts.Of(Piece);
            if (Stage == Chosen)
            {
                if (r == null) r = WoodCuts.Ensure(Piece);
                if (r != null) Put(r, inRecord ? IndexOf(r, work) : -1, before);
                Clear(); return;
            }
            if (inRecord && r != null) { int at = IndexOf(r, work); if (at >= 0) { r.bends.RemoveAt(at); Reshape(r); } }
            work = default; inRecord = false; turned = false; live = end = start; uEnd = uStart; Stage = Started; version++;
        }
        internal static bool Turn(Transform eye, int dir, int which)
        {
            if (Stage == Idle || !Piece) return false;
            var r = WoodCuts.Ensure(Piece); if (r == null) return false;
            if (Stage == Started) { Stage = Sharp; work = new Rules.ShapeBend { from = uStart, length = Rules.BendSharpLeast }; inRecord = false; }
            int at = inRecord ? IndexOf(r, work) : -1;
            var next = Rules.BendTurned(work, which, dir, Toward(eye, which), pole);
            if (next.flat == work.flat && next.side == work.side && next.twist == work.twist) return false;
            Rules.BendRoom(r, at, uStart, Rules.BendU(curve, along, 0), Rules.BendU(curve, along, length), out float lo, out float hi);
            float need = Rules.BendLeast(pole, r.width, r.thick, next.flat, next.side, next.twist);
            float a0 = Stage == Chosen ? before.from : uStart, a1 = Stage == Chosen ? before.End : uEnd;
            if (!Rules.BendPlace(Stage == Sharp, a0, a1, need, lo, hi, out float from, out float span)) { Notice.Show(Rules.BendTooShort); return false; }
            next.from = from; next.length = span; next.slices = Rules.BendSlices(span, next.flat, next.side, next.twist, r.width, Rules.BendChord, Rules.BendWring);
            Put(r, at, next); work = next; turned = true;
            Notice.Show("Bend: " + Rules.BendText(next, pole, degreeSign));
            return true;
        }
        private static Vector2 Toward(Transform eye, int which)
        {
            if (which == 2 || !eye) return Vector2.zero;
            var t = Piece.transform; float own = Rules.BendOwn(curve, along, Stage == Sharp ? uStart : work.from);
            var turn = t.rotation * (curve != null ? curve.TurnAt(-own) : Quaternion.identity);
            Vector3 x = turn * Vector3.right, y = turn * Vector3.up, away = (t.TransformPoint(Rules.BendPoint(curve, own)) - eye.position).normalized;
            if (!pole) return which == 0 ? new Vector2(0, Rules.BendViewSign(Vector3.Dot(y, away), Vector3.Dot(y, eye.up), -Vector3.Dot(y, eye.right)))
                : new Vector2(Rules.BendViewSign(-Vector3.Dot(x, eye.right), Vector3.Dot(x, away), Vector3.Dot(x, eye.up)), 0);
            float bx = Vector3.Dot(away, x), by = Vector3.Dot(away, y);
            if (bx * bx + by * by < .04f) { bx = Vector3.Dot(eye.up, x); by = Vector3.Dot(eye.up, y); }
            var b = Rules.BendSide(bx, by);
            if (which == 0) return b;
            var side = new Vector2(-b.y, b.x); var w = x * side.x + y * side.y;
            return Rules.BendViewSign(-Vector3.Dot(w, eye.right), Vector3.Dot(w, away), Vector3.Dot(w, eye.up)) > 0 ? side : -side;
        }
        private static void Put(Rules.ShapeRecord r, int at, Rules.ShapeBend next)
        {
            if (at >= 0) r.bends.RemoveAt(at);
            inRecord = !Rules.BendStraight(next);
            if (inRecord) { int k = 0; while (k < r.bends.Count && r.bends[k].from < next.from) k++; r.bends.Insert(k, next); }
            Reshape(r);
        }
        private static int IndexOf(Rules.ShapeRecord r, Rules.ShapeBend b)
        {
            for (int k = 0; k < r.bends.Count; k++) if (Mathf.Abs(r.bends[k].from - b.from) < 1e-6f && Mathf.Abs(r.bends[k].length - b.length) < 1e-6f) return k;
            return -1;
        }
        private static void Reshape(Rules.ShapeRecord r) { Reshaped(Piece, pole, r); Measure(); Moved(); }
        private static void Reshaped(ShipItem rod, bool isPole, Rules.ShapeRecord r)
        {
            bool gone = WoodCuts.BendsChanged(r);
            var area = WaterEntry.CoverEvents.WorldBounds(rod);
            if (isPole) WoodPoles.ApplyLength(rod); else WoodPlanks.ApplyLook(rod);
            if (gone) WoodCuts.Gone(rod);
            PoleCarry.Rebody(rod);
            area.Encapsulate(WaterEntry.CoverEvents.WorldBounds(rod)); WaterEntry.CoverEvents.RecheckBeneath(rod, area);
        }
        private static void Measure()
        {
            length = WoodPoles.RodLength(Piece); var r = WoodCuts.Of(Piece); along = r != null ? r.along : 0; curve = WoodCuts.CurveOf(Piece);
            if (Stage != Idle) start = Rules.BendOwn(curve, along, uStart);
        }
        private static void Moved() { startAt = Rules.BendPoint(curve, start); version++; }
        private static void Follow(Transform eye)
        {
            var t = Piece.transform;
            float a = Rules.BendSnap(Rules.BendNearest(curve, length, t.InverseTransformPoint(eye.position), t.InverseTransformDirection(eye.forward)), length);
            Rules.BendRoom(WoodCuts.Of(Piece), -1, uStart, Rules.BendU(curve, along, 0), Rules.BendU(curve, along, length), out float lo, out float hi);
            a = Mathf.Clamp(a, Rules.BendOwn(curve, along, lo), Rules.BendOwn(curve, along, hi));
            if (a == live) return;
            live = a;
            if (Mathf.Abs(a - start) > 1e-4f) Notice.Show("Bend " + Mathf.Abs(a - start).ToString("F2", CultureInfo.InvariantCulture) + " m");
        }
        private static void Draw(GoPointer pointer)
        {
            var material = PlankCut.TintMaterial(pointer); if (!material || !Piece) return;
            float a0, a1;
            if (Stage == Started) { a0 = Mathf.Min(start, live); a1 = Mathf.Max(start, live); }
            else if (inRecord) { a0 = Rules.BendOwn(curve, along, work.from); a1 = Rules.BendOwn(curve, along, work.End); }
            else if (Stage == Part) { a0 = Mathf.Min(start, end); a1 = Mathf.Max(start, end); }
            else a0 = a1 = start;
            if (version != drawnVersion || a0 != drawnA0 || a1 != drawnA1 || !tint)
            {
                tintV.Clear(); tintT.Clear();
                if (a1 - a0 > 1e-4f) WoodCuts.Band(Piece, a0, a1, Rules.BendTintLift, tintV, tintT);
                if (Stage != Chosen) WoodCuts.Band(Piece, Mathf.Max(0, start - Rules.BendLine), Mathf.Min(length, start + Rules.BendLine), Rules.BendLineLift, tintV, tintT);
                if (!tint) tint = new Mesh { name = WoodCuts.TintName };
                tint.Clear(); tint.SetVertices(tintV); tint.SetTriangles(tintT, 0); tint.RecalculateBounds(); tint.RecalculateNormals();
                drawnVersion = version; drawnA0 = a0; drawnA1 = a1;
            }
            Graphics.DrawMesh(tint, Piece.transform.localToWorldMatrix, material, Piece.gameObject.layer);
        }
        internal static Func<bool> TestShift;
        internal static ShipItem FitPiece => fitPiece;
        internal static ShipItem FitMaster => fitMaster;
        internal static ShipItem Lit => lit;
        internal static int FitFlat => fitF;
        internal static int FitSide => fitS;
        internal static int FitTwist => fitT;
        private static ShipItem fitPiece, fitMaster, fitBy, fitTo, lit, litFor;
        private static Rules.BendFit fit; private static Rules.ShapeRecord fitBefore; private static int fitF, fitS, fitT; private static float fitCode, fitOwn; private static bool fitPole;
        internal static void Placed(ShipItem rod)
        {
            var to = WoodPoles.SnappedTo;
            if (WoodPoles.SnappedFrame < Time.frameCount - 1 || !to || to == rod || !WoodShape.IsBent(to)) return;
            if (!ReferenceEquals(fitBy, rod)) fitBy = rod;
            if (!ReferenceEquals(fitTo, to)) fitTo = to;
        }
        internal static void Forget(ShipItem rod) { if (!ReferenceEquals(rod, null) && ReferenceEquals(rod, fitPiece)) Forget(); }
        private static void Forget()
        {
            fit = null; fitBefore = null;
            if (!ReferenceEquals(fitPiece, null)) fitPiece = null;
            if (!ReferenceEquals(fitMaster, null)) fitMaster = null;
        }
        private static void Light(ShipItem m)
        {
            if (ReferenceEquals(lit, m)) return;
            if (lit) WoodFields.OverrideOutline(lit) = false;
            lit = m; if (m) WoodFields.OverrideOutline(m) = true;
        }
        private static void Unlight() { Light(null); if (!ReferenceEquals(litFor, null)) litFor = null; }
        private static void FitKeys(GoPointer pointer)
        {
            var rod = GameState.playing && !GameState.inCursorMenu && !BoatCamera.on && pointer && !pointer.GetHeldItem() ? WoodPoles.Pointed(pointer) : null;
            if (rod && !Bendable(rod)) rod = null;
            if (!ReferenceEquals(litFor, rod)) { litFor = rod; Light(!rod ? null : ReferenceEquals(rod, fitPiece) && fitMaster ? fitMaster : MasterOf(rod, out _)); }
            float wheel = TestWheel != 0 ? TestWheel : GameInput.GetScrollAxis(); TestWheel = 0;
            if (wheel == 0 || !rod) return;
            bool q = TestQ != null ? TestQ() : GameInput.GetKey(InputName.RotateH), e = !q && (TestE != null ? TestE() : GameInput.GetKey(InputName.RotateV));
            Fit(rod, wheel > 0 ? 1 : -1, q ? 1 : e ? 2 : 0);
            if (ReferenceEquals(fitPiece, rod) && fitMaster) Light(fitMaster);
        }
        internal static ShipItem MasterOf(ShipItem rod, out Rules.BendFit data)
        {
            data = null; bool isPole = WoodPoles.IsPole(rod);
            if (ReferenceEquals(fitBy, rod) && Follows(rod, fitTo, isPole, out data)) return fitTo;
            ShipItem best = null; float near = float.MaxValue; var at = rod.transform.position;
            foreach (var m in isPole ? WoodPoles.Live : WoodPlanks.Live)
            {
                if (!m || m == rod) continue;
                float far = WoodPoles.RodLength(m) + 1, dd = (m.transform.position - at).sqrMagnitude;
                if (dd > far * far || dd >= near || !Follows(rod, m, isPole, out var d)) continue;
                best = m; near = dd; data = d;
            }
            return best;
        }
        private static bool Follows(ShipItem rod, ShipItem m, bool isPole, out Rules.BendFit data)
        {
            data = null;
            if (!m || m == rod || !m.sold || m.held || WoodPoles.IsPole(m) != isPole || !WoodShape.IsBent(m)) return false;
            var rm = WoodCuts.Of(m); if (rm == null) return false;
            var c = WoodCuts.CurveOf(m); float lm = WoodPoles.RodLength(m);
            var mt = m.transform; var rt = rod.transform;
            float mw = isPole ? WoodPoles.Diameter(m) : WoodPlanks.Width(m), mh = isPole ? mw : WoodPlanks.Thick(m), fw = isPole ? WoodPoles.Diameter(rod) : WoodPlanks.Width(rod), fh = isPole ? fw : WoodPlanks.Thick(rod);
            if (!Rules.BendFitFind(c, lm, isPole, mw, mh, rm.Cut, mt.InverseTransformPoint(rt.position), Quaternion.Inverse(mt.rotation) * rt.rotation, fw, fh, out float a, out var d, out bool reverse, out float roll)) return false;
            data = Rules.BendFitPath(rm, c, lm, a, d, reverse, roll);
            data.length = Rules.BendFitLength(data, isPole, fw, fh);
            if (data.length >= (isPole ? Rules.PoleMin : Rules.PlankShortest)) return true;
            data = null; return false;
        }
        internal static bool Fit(ShipItem rod, int dir, int which)
        {
            if (Stage != Idle || !Bendable(rod)) return false;
            bool isPole = WoodPoles.IsPole(rod);
            if (WoodShape.IsCut(rod)) { Notice.Show(Rules.CutSizeFixed); return false; }
            if (PoleCarry.ThingsOn(rod)) { Notice.Show(isPole ? Rules.BendFixedPole : Rules.BendFixedPlank); return false; }
            if (WoodCuts.Unread) { Notice.Show(Rules.CutUnread); return false; }
            if (!ReferenceEquals(fitPiece, rod) || fit == null || !fitMaster)
            {
                if (dir < 0) return false;
                var m = MasterOf(rod, out var data);
                if (!m) { Notice.Show(isPole ? Rules.BendFitNonePole : Rules.BendFitNonePlank); return false; }
                var r0 = WoodCuts.Of(rod);
                fitBefore = r0?.Copy(r0.id); fitCode = rod.health; fitOwn = WoodPoles.RodLength(rod); fitPole = isPole;
                fit = data; fitF = fitS = fitT = 0; fitPiece = rod; fitMaster = m;
            }
            int f0 = fitF, s0 = fitS, t0 = fitT;
            if (which == 0) fitF = Mathf.Clamp(fitF + dir, 0, Rules.BendFitSteps);
            if (which != 2) fitS = Mathf.Clamp(fitS + dir, 0, Rules.BendFitSteps);
            if (which != 1) fitT = Mathf.Clamp(fitT + dir, 0, Rules.BendFitSteps);
            if (fitF == f0 && fitS == s0 && fitT == t0) { if (dir > 0 && Rules.BendFitDone(fit, fitF, fitS, fitT)) Notice.Show(FitText(true, 0)); return false; }
            if (fitF == 0 && fitS == 0 && fitT == 0) { Restore(); Notice.Show(Rules.BendFitUndone); return true; }
            ApplyFit();
            bool done = Rules.BendFitDone(fit, fitF, fitS, fitT);
            if (done && !Rules.BendFitDone(fit, f0, s0, t0))
            {
                if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.buttonClick, 1f, 1f);
                Plugin.Log?.LogInfo((fitPole ? "Wood pole" : "Wood plank") + " fitted to a bent one: " + FitText(true, 0) + (fit.reverse ? ", the other way along it" : "") + ", " + (WoodCuts.Of(rod)?.bends.Count ?? 0) + " bend(s).");
            }
            Notice.Show(FitText(done, which == 1 ? fitS : which == 2 ? fitT : Rules.BendFitMost(fit, fitF, fitS, fitT)));
            return true;
        }
        private static string FitText(bool done, int tenths)
        {
            string metres = WoodPoles.RodLength(fitPiece).ToString("F2", CultureInfo.InvariantCulture) + " m";
            return done ? "Fits: " + metres : "Fit " + (tenths * 100 / Rules.BendFitSteps).ToString(CultureInfo.InvariantCulture) + "%: " + metres;
        }
        private static void ApplyFit()
        {
            var rod = fitPiece; var r = WoodCuts.Ensure(rod); if (r == null) return;
            Rules.BendFitShape(fit, fitF, fitS, fitT, fitOwn, r); r.length = r.exact;
            if (!fitPole) { var s = WoodPlanks.Shape(rod); s.length = Rules.PlankCodeOfFives(Rules.PlankFivesOf(r.exact)); rod.health = Rules.PlankCode(s); }
            Reshaped(rod, fitPole, r);
        }
        private static void Restore()
        {
            var rod = fitPiece; var r = rod ? WoodCuts.Of(rod) ?? WoodCuts.Ensure(rod) : null;
            if (r != null)
            {
                rod.health = fitCode; r.bends.Clear(); var b = fitBefore;
                if (b != null) { r.bends.AddRange(b.bends); r.along = b.along; r.across = b.across; r.exact = b.exact; r.length = b.length; }
                else { r.along = 0; r.across = Vector2.zero; r.exact = 0; }
                Reshaped(rod, fitPole, r);
            }
            Forget();
        }
        internal static bool FitTakeBack(ShipItem item)
        {
            if (fit == null || !ReferenceEquals(item, fitPiece) || !(TestShift != null ? TestShift() : RodKeys.SnapHeld())) return false;
            Restore(); Notice.Show(Rules.BendFitUndone); return true;
        }
        private static void Read(LookUI ui)
        {
            if (degreeRead) return;
            var text = NotificationUi.instance && WoodFields.NoticeText != null ? WoodFields.NoticeText(NotificationUi.instance) : ui && WoodFields.ControlsText != null ? WoodFields.ControlsText(ui) : null;
            if (!text || !text.font) return;
            degreeRead = true; degreeSign = text.font.HasCharacter('°');
        }
        internal static List<(string key, string what)> Lines()
        {
            int group = Stage == Started ? 1 : 2;
            KeyCode t = GameInput.GetKeyCode(InputName.Throw, false, false), r = GameInput.GetKeyCode(InputName.Activate, false, false),
                q = GameInput.GetKeyCode(InputName.RotateH, false, false), e = GameInput.GetKeyCode(InputName.RotateV, false, false);
            if (lines == null || group != linesFor || t != lineT || r != lineR || q != lineQ || e != lineE)
            {
                linesFor = group; lineT = t; lineR = r; lineQ = q; lineE = e;
                lines = Rules.BendHintLines(group == 1, t.ToString(), r.ToString(), q.ToString(), e.ToString());
            }
            return lines;
        }
    }
    internal static class RodKeys
    {
        private static BepInEx.Configuration.KeyboardShortcut Get(BepInEx.Configuration.ConfigEntry<BepInEx.Configuration.KeyboardShortcut> entry, KeyCode fallback) =>
            entry?.Value ?? new BepInEx.Configuration.KeyboardShortcut(fallback);
        internal static BepInEx.Configuration.KeyboardShortcut PoleLonger => Get(Settings.PoleLongerKey, KeyCode.Q);
        internal static BepInEx.Configuration.KeyboardShortcut PoleShorter => Get(Settings.PoleShorterKey, KeyCode.E);
        internal static BepInEx.Configuration.KeyboardShortcut PoleThicker => Get(Settings.PoleThickerKey, KeyCode.O);
        internal static BepInEx.Configuration.KeyboardShortcut PoleThinner => Get(Settings.PoleThinnerKey, KeyCode.L);
        internal static BepInEx.Configuration.KeyboardShortcut PlankLonger => Get(Settings.PlankLongerKey, KeyCode.Q);
        internal static BepInEx.Configuration.KeyboardShortcut PlankShorter => Get(Settings.PlankShorterKey, KeyCode.E);
        internal static BepInEx.Configuration.KeyboardShortcut PlankWider => Get(Settings.PlankWiderKey, KeyCode.O);
        internal static BepInEx.Configuration.KeyboardShortcut PlankNarrower => Get(Settings.PlankNarrowerKey, KeyCode.L);
        internal static BepInEx.Configuration.KeyboardShortcut PlankThicker => Get(Settings.PlankThickerKey, KeyCode.I);
        internal static BepInEx.Configuration.KeyboardShortcut PlankThinner => Get(Settings.PlankThinnerKey, KeyCode.K);
        internal static BepInEx.Configuration.KeyboardShortcut PuntKey => Get(Settings.PuntKey, KeyCode.P);
        internal enum Key { PoleLonger, PoleShorter, PoleThicker, PoleThinner, PlankLonger, PlankShorter, PlankWider, PlankNarrower, PlankThicker, PlankThinner, Punt, Snap, GroupSelect, MakeGroup, Brace }
        internal static BepInEx.Configuration.KeyboardShortcut Shortcut(Key key)
        {
            switch (key)
            {
                case Key.PoleLonger: return PoleLonger;
                case Key.PoleShorter: return PoleShorter;
                case Key.PoleThicker: return PoleThicker;
                case Key.PoleThinner: return PoleThinner;
                case Key.PlankLonger: return PlankLonger;
                case Key.PlankShorter: return PlankShorter;
                case Key.PlankWider: return PlankWider;
                case Key.PlankNarrower: return PlankNarrower;
                case Key.PlankThicker: return PlankThicker;
                case Key.PlankThinner: return PlankThinner;
                case Key.Punt: return PuntKey;
                case Key.Snap: return Get(Settings.SnapKey, KeyCode.LeftShift);
                case Key.GroupSelect: return Get(Settings.GroupSelectKey, KeyCode.Q);
                case Key.MakeGroup: return Get(Settings.MakeGroupKey, KeyCode.E);
                default: return Get(Settings.BraceKey, KeyCode.H);
            }
        }
        private static readonly KeyCode[] mains = new KeyCode[(int)Key.Brace + 1];
        private static readonly KeyCode[][] modifiers = new KeyCode[(int)Key.Brace + 1][];
        private static int readStamp = -1;
        private static void Read()
        {
            bool kept = Kept();
            if (kept && readStamp == stamp) return;
            for (int i = 0; i < mains.Length; i++) { var k = Shortcut((Key)i); mains[i] = k.MainKey; modifiers[i] = k.Modifiers.ToArray(); }
            readStamp = kept ? stamp : -1;
        }
        internal static bool SnapHeld() => Held(Key.Snap);
        internal static BepInEx.Configuration.KeyboardShortcut Longer(bool pole) => pole ? PoleLonger : PlankLonger;
        internal static BepInEx.Configuration.KeyboardShortcut Shorter(bool pole) => pole ? PoleShorter : PlankShorter;
        internal static Key LongerKey(bool pole) => pole ? Key.PoleLonger : Key.PlankLonger;
        internal static Key ShorterKey(bool pole) => pole ? Key.PoleShorter : Key.PlankShorter;
        internal static bool Down(Key key) { Read(); var m = mains[(int)key]; return m != KeyCode.None && Input.GetKeyDown(m) && Mods(modifiers[(int)key]); }
        internal static bool Held(Key key) { Read(); var m = mains[(int)key]; return m != KeyCode.None && Input.GetKey(m) && Mods(modifiers[(int)key]); }
        private static bool Mods(KeyCode[] mods) { for (int i = 0; i < mods.Length; i++) if (!Input.GetKey(mods[i])) return false; return true; }
        internal static string Name(BepInEx.Configuration.KeyboardShortcut k) => k.MainKey == KeyCode.None ? "-" : k.ToString();
        internal static string LengthPair(bool pole) => !Kept() ? MakeLength(pole) : pole ? lengthPole ?? (lengthPole = MakeLength(true)) : lengthPlank ?? (lengthPlank = MakeLength(false));
        internal static string WidthPair(bool pole) => !Kept() ? MakeWidth(pole) : pole ? widthPole ?? (widthPole = MakeWidth(true)) : widthPlank ?? (widthPlank = MakeWidth(false));
        internal static string ThickPair() => !Kept() ? MakeThick() : thick ?? (thick = MakeThick());
        internal static string BraceName() => !Kept() ? MakeBrace() : brace ?? (brace = MakeBrace());
        internal static string PuntName() => !Kept() ? MakePunt() : punt ?? (punt = MakePunt());
        internal static string SnapName() => !Kept() ? MakeSnap() : snapName ?? (snapName = MakeSnap());
        internal static int Stamp() { Kept(); return stamp; }
        internal static string GroupSelectName() => Name(Shortcut(Key.GroupSelect));
        internal static string MakeGroupName() => Name(Shortcut(Key.MakeGroup));
        internal static string PuntForwardName => "Q";
        private static KeyCode backKey, throwKey; private static string back, throwName;
        internal static string PuntBackName()
        {
            var k = GameInput.GetKeyCode(InputName.Activate, false, false);
            if (back == null || k != backKey) { backKey = k; back = k.ToString(); }
            return back;
        }
        internal static string ThrowName()
        {
            var k = GameInput.GetKeyCode(InputName.Throw, false, false);
            if (throwName == null || k != throwKey) { throwKey = k; throwName = k.ToString(); }
            return throwName;
        }
        private static string MakeLength(bool pole) => Name(Longer(pole)) + "/" + Name(Shorter(pole));
        private static string MakeWidth(bool pole) => pole ? Name(PoleThicker) + "/" + Name(PoleThinner) : Name(PlankWider) + "/" + Name(PlankNarrower);
        private static string MakeThick() => Name(PlankThicker) + "/" + Name(PlankThinner);
        private static string MakeBrace() => Name(Settings.BraceKey?.Value ?? new BepInEx.Configuration.KeyboardShortcut(KeyCode.H));
        private static string MakePunt() => Name(PuntKey);
        private static string MakeSnap() => Name(Get(Settings.SnapKey, KeyCode.LeftShift));
        private static string lengthPole, lengthPlank, widthPole, widthPlank, thick, brace, punt, snapName;
        private static int stamp;
        private static BepInEx.Configuration.ConfigEntry<BepInEx.Configuration.KeyboardShortcut> hookedTo;
        private static bool Kept()
        {
            if (hookedTo != null && hookedTo == Settings.PoleLongerKey) return true;
            var entries = new[] { Settings.BraceKey, Settings.PuntKey, Settings.SnapKey, Settings.GroupSelectKey, Settings.MakeGroupKey, Settings.PoleLongerKey, Settings.PoleShorterKey, Settings.PoleThickerKey, Settings.PoleThinnerKey,
                Settings.PlankLongerKey, Settings.PlankShorterKey, Settings.PlankWiderKey, Settings.PlankNarrowerKey, Settings.PlankThickerKey, Settings.PlankThinnerKey };
            if (entries.Any(e => e == null)) return false;
            foreach (var e in entries) e.SettingChanged += (s, a) => Forget();
            hookedTo = Settings.PoleLongerKey; Forget();
            return true;
        }
        private static void Forget() { lengthPole = lengthPlank = widthPole = widthPlank = thick = brace = punt = snapName = null; stamp++; }
    }
    internal abstract class RodLook : MonoBehaviour
    {
        public int texture, colour;
        internal WoodShape shape;
        protected ShipItem item; private MeshRenderer root; private GameObject look, ink; private bool shown;
        private Collider stub; private List<Collider> parts; private bool partsOn = true; private int partsLayer = -1;
        protected abstract HashSet<ShipItem> Live { get; }
        protected abstract bool Showing { get; }
        protected virtual void Shows() { }
        private void Awake() { item = GetComponent<ShipItem>(); root = GetComponent<MeshRenderer>(); var t = transform.Find(WoodPoles.HeldLookName); look = t ? t.gameObject : null; if (item) Live.Add(item); }
        private void OnDestroy() { Live.Remove(item); WoodCuts.Gone(item); }
        internal void Ink(GameObject o) { ink = o; if (ink) ink.SetActive(!shown); }
        internal void Parts(Collider own, List<Collider> list) { stub = own; parts = list; partsOn = true; partsLayer = -1; }
        private void LateUpdate()
        {
            if (parts != null && stub)
            {
                if (stub.enabled != partsOn) { partsOn = stub.enabled; foreach (var p in parts) if (p) p.enabled = partsOn; }
                int layer = gameObject.layer; if (layer != partsLayer) { partsLayer = layer; foreach (var p in parts) if (p) p.gameObject.layer = layer; }
            }
            bool held = Showing;
            if (held == shown) return;
            shown = held; if (look) { if (held) Shows(); look.SetActive(held); } if (root) root.enabled = !held; if (ink) ink.SetActive(!held);
        }
    }
    internal sealed class PoleHeldLook : RodLook
    {
        protected override HashSet<ShipItem> Live => WoodPoles.Live;
        protected override bool Showing => item && item.held;
    }
    internal sealed class PlankMark : RodLook
    {
        protected override HashSet<ShipItem> Live => WoodPlanks.Live;
        protected override bool Showing => WoodPoles.ShowsHeldLook(item);
        protected override void Shows() => WoodPoles.DrawLow(item);
    }
    internal static class PoleText
    {
        internal const float Ahead = .75f, Down = .25f, Below = .12f;
        internal static TextMesh Text;
        private static Transform root; private static GoPointer owner; private static bool degreeSign;
        internal static void Update(GoPointer pointer)
        {
            var held = pointer ? pointer.GetHeldItem() as ShipItem : null; var cam = Camera.main;
            bool holds = held && WoodPoles.IsRod(held) && held.sold && cam && pointer.lookUI && GameState.playing && !GameState.inCursorMenu && !GameState.sleeping;
            if (!holds)
            {
                if (pointer == owner || !owner) { owner = null; if (!ReferenceEquals(lineFor, null)) lineFor = null; if (root) root.gameObject.SetActive(false); }
                return;
            }
            if ((!root || !Text) && !Make(pointer.lookUI)) return;
            if (!ReferenceEquals(owner, pointer)) owner = pointer;
            var eye = cam.transform;
            root.position = eye.position + eye.forward * Ahead - Vector3.up * (Down + Below);
            root.LookAt(eye);
            bool plank = WoodPlanks.IsPlank(held), weight = Settings.RodWeightShown, angled = WoodPoles.Angle(held, out char kind, out int angle);
            if (lineText == null || !ReferenceEquals(held, lineFor) || plank != linePlank || held.health != lineHealth || weight != lineWeight || weight && held.mass != lineMass ||
                angled != lineAngled || kind != lineKind || angle != lineAngle || degreeSign != lineDegree)
            {
                lineText = (plank ? "wood plank " + WoodPlanks.SizeText(held) : "wood pole " + WoodPoles.SizeText(held)) + WeightText(held) + WoodPoles.AngleText(held, degreeSign);
                lineFor = held; linePlank = plank; lineHealth = held.health; lineWeight = weight; lineMass = held.mass;
                lineAngled = angled; lineKind = kind; lineAngle = angle; lineDegree = degreeSign;
            }
            if (!ReferenceEquals(shownText, lineText)) { Text.text = lineText; shownText = lineText; }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }
        private static string lineText, shownText; private static ShipItem lineFor; private static float lineHealth, lineMass; private static char lineKind; private static int lineAngle;
        private static bool linePlank, lineWeight, lineAngled, lineDegree;
        internal static string WeightText(ShipItem rod) => !Settings.RodWeightShown || !rod ? "" : Rules.WeightText(rod.mass);
        private static bool Make(LookUI look)
        {
            var source = WoodFields.HintText(look); if (!source) return false;
            if (root) UnityEngine.Object.Destroy(root.gameObject);
            root = new GameObject(Plugin.Namespace + " pole length").transform; UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
            var copy = UnityEngine.Object.Instantiate(source.gameObject, root, false);
            foreach (Transform child in copy.transform) UnityEngine.Object.Destroy(child.gameObject);
            foreach (var c in copy.GetComponents<Component>()) if (!(c is Transform || c is TextMesh || c is MeshRenderer || c is MeshFilter)) UnityEngine.Object.Destroy(c);
            copy.transform.localPosition = Vector3.zero; copy.transform.localRotation = Quaternion.Inverse(look.transform.rotation) * source.transform.rotation;
            copy.transform.localScale = source.transform.lossyScale;
            Text = copy.GetComponent<TextMesh>(); shownText = null;
            degreeSign = Text && Text.font && Text.font.HasCharacter('\u00B0');
            return Text;
        }
    }
    internal static class DeftHands
    {
        internal const string Guid = "com.keevi.defthands";
        internal const string ApiType = "DeftHands.Api.DeftHandsApi";
        internal static bool Installed { get; private set; }
        private static bool handsBack;
        internal static void Start(BepInEx.PluginInfo info)
        {
            try
            {
                if (info == null || !info.Instance) return;
                if (info.Instance.GetType().Assembly.GetType(ApiType, false) == null)
                {
                    Plugin.Log?.LogWarning("Deft Hands " + info.Metadata.Version + " has no API: the wood pole and plank work with it only from Deft Hands 2.0.0.");
                    return;
                }
                DeftHandsApiCalls.AddRules();
                Installed = handsBack = true;
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Deft Hands' API could not be used: " + e.Message); }
        }
        internal static void Hold(ShipItem item)
        {
            if (!handsBack || !item || !item.held) return;
            try { DeftHandsApiCalls.HandBack(item); }
            catch (Exception e) { handsBack = false; Plugin.Log?.LogWarning("The wood pole or plank could not be handed back to Deft Hands: " + e.Message); }
        }
        private static bool turnRead = true;
        internal static bool SurfaceTurn(ShipItem item, out Quaternion turn)
        {
            turn = Quaternion.identity;
            if (!Installed || !turnRead || !item) return false;
            try { return DeftHandsApiCalls.SurfaceTurn(item, out turn); }
            catch (Exception e) { turnRead = false; Plugin.Log?.LogWarning("Deft Hands' turn of a ghost on a surface could not be read: " + e.Message); return false; }
        }
        internal static bool Turned(ShipItem item)
        {
            if (!Installed || !turnRead) return false;
            try { return DeftHandsApiCalls.Turned(item); }
            catch (Exception e) { turnRead = false; Plugin.Log?.LogWarning("Deft Hands' turn of a ghost on a surface could not be read: " + e.Message); return false; }
        }
        internal static bool HasReset(ShipItem item)
        {
            if (!Installed) return false;
            try { return DeftHandsApiCalls.HasReset(item); }
            catch (Exception e) { Plugin.Log?.LogWarning("Deft Hands' reset key could not be read, so the wood pole or plank is picked up upright: " + e.Message); return false; }
        }
    }
    internal static class DeftHandsApiCalls
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void AddRules()
        {
            global::DeftHands.Api.DeftHandsApi.AddRules(IsWood, new global::DeftHands.Api.ItemRules { RestoreHungPose = Never, ExtendedRotation = Never, LetGoPose = Never, DrawAside = Never });
            global::DeftHands.Api.DeftHandsApi.ResetStarted += WoodPoles.DeftReset;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool Turned(ShipItem item) => global::DeftHands.Api.DeftHandsApi.TryGetHangingPose(item, out var turn, out _) && turn != Quaternion.identity;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool HasReset(ShipItem item) => global::DeftHands.Api.DeftHandsApi.IsFeatureOn(item, global::DeftHands.Api.Feature.Reset);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void HandBack(ShipItem item) => global::DeftHands.Api.DeftHandsApi.HandBack(item, false);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool SurfaceTurn(ShipItem item, out Quaternion turn)
        {
            turn = Quaternion.identity;
            if (!global::DeftHands.Api.DeftHandsApi.IsFeatureOn(item, global::DeftHands.Api.Feature.EasyWallHanging) || !global::DeftHands.Api.DeftHandsApi.IsHanging(item)
                || !(global::DeftHands.Api.DeftHandsApi.IsFeatureOn(item, global::DeftHands.Api.Feature.WallRoll) || global::DeftHands.Api.DeftHandsApi.IsFeatureOn(item, global::DeftHands.Api.Feature.WallTilt)
                || global::DeftHands.Api.DeftHandsApi.IsFeatureOn(item, global::DeftHands.Api.Feature.WallDepth))) return false;
            return global::DeftHands.Api.DeftHandsApi.TryGetHangingPose(item, out turn, out _);
        }
        private static bool IsWood(PickupableItem item) => item is ShipItem s && (WoodPoles.IsPole(s) || WoodPlanks.IsPlank(s));
        private static bool Never(PickupableItem item) => false;
    }
    internal static class PoleBrace
    {
        internal const float GripRight = .3f, GripDown = .45f, GripAhead = .35f, Behind = .4f, Radius = .02f, TipGap = .01f;
        internal const float FenderSpeed = .05f, LetGoAngle = 30;
        internal const float LaySeconds = 1, MaxTilt = 80, Jump = 2;
        internal const float GameDockPush = -.55f;
        internal static float DockPush { get; private set; } = GameDockPush;
        internal static void DockSeen(DockPushCol col) { if (col) DockPush = WoodFields.DockPushMult(col); }
        internal static ShipItem Braced;
        internal static float Lay { get; private set; }
        internal static bool Raising { get; private set; }
        internal static Collider ContactCol; internal static Rigidbody ContactBoat; private static Vector3 contactLocal;
        internal static Vector3 ContactPoint => ContactCol ? ContactCol.transform.TransformPoint(contactLocal) : default;
        internal static Vector3 LastForce, LastAxis, LastButt; internal static float LastSpeed, LastClosing; internal static Rigidbody LastForceOn; internal static bool LastFender;
        internal static bool TestPush;
        internal static Func<Transform> TestEye;
        internal static readonly AccessTools.FieldRef<ItemRigidbody, BoxCollider> boxCol = WoodFields.BoxCol;
        internal static Behaviour Floater(ItemRigidbody copy) => copy ? WoodFields.Floater(copy) : null;
        internal static readonly AccessTools.FieldRef<GoPointerButton, bool> isClicked = WoodFields.IsClicked;

        internal static void Keys(GoPointer pointer, ShipItem held)
        {
            if ((object)Braced != null && (!Braced || !Braced.held)) Release();
            if ((object)Punting != null && (!Punting || !Punting.held || Punting.nailed)) EndPunt();
            if ((object)puntNext != null && (!puntNext || puntNext != held)) puntNext = null;
            if (!pointer || !WoodPoles.IsPole(held) || !held.sold || held.nailed || !GameState.playing || GameState.inCursorMenu) return;
            if ((object)puntNext != null && (object)Braced == null) { puntNext = null; StartPunt(held); }
            if (KeyDown())
            {
                if (Punting == held) { EndPunt(); Brace(held); }
                else if (Braced == held) { Raising = !Raising; puntNext = null; }
                else Brace(held);
            }
            else if (PuntKeyDown())
            {
                if (Punting == held) EndPunt();
                else if (Braced == held) { Raising = true; puntNext = held; }
                else StartPunt(held);
            }
            if (Punting == held) StrokeKeys();
        }
        internal static Func<bool> TestKey;
        internal static bool KeyDown()
        {
            if (TestKey != null) return TestKey();
            return RodKeys.Down(RodKeys.Key.Brace);
        }

        internal const KeyCode PuntForwardKey = KeyCode.Q;
        internal const string PuntOn = "Punting mode", TooDeep = "Too deep to punt", PuntAboard = "Punting only from a boat";
        internal static ShipItem Punting; internal static ItemRigidbody PuntBody;
        internal static int Stroke; internal static float Bottom = -1;
        internal static Func<bool> TestPuntKey; internal static Func<int> TestStroke;
        private static ShipItem puntNext;
        private static float strokeAt, strokeEnd = -10, endLean; private static bool forwardWas, backWas;
        private static RaycastHit[] bottomHits = new RaycastHit[32], touchHits = new RaycastHit[32];
        internal static bool PuntKeyDown() => TestPuntKey != null ? TestPuntKey() : RodKeys.Down(RodKeys.Key.Punt);
        internal static void StartPunt(ShipItem pole)
        {
            if (!pole || !pole.held || !pole.sold || pole.nailed || !WoodPoles.IsPole(pole)) return;
            if (WoodShape.IsBent(pole)) { Notice.Show(Rules.BendStraightFirst); return; }
            if (!GameState.currentBoat || PlayerSwimming.swimming) { Notice.Show(PuntAboard); return; }
            if ((object)Braced != null) Release();
            Punting = pole; PuntBody = pole.itemRigidbodyC; pole.wallAttachment = false;
            Stroke = 0; strokeEnd = -10; endLean = 0; Bottom = -1; forwardWas = backWas = true;
            PoleCarry.Hook();
            DeftHands.Hold(pole);
            Notice.Show(PuntOn);
        }
        internal static void EndPunt()
        {
            var pole = Punting; Punting = null; PuntBody = null; Stroke = 0; Bottom = -1;
            ContactCol = null; ContactBoat = null; planted = false; LastForce = Vector3.zero; LastForceOn = null; LastFender = false;
            if (!pole) return;
            pole.wallAttachment = true;
            var look = pole.transform.Find(WoodPoles.HeldLookName); if (look) WoodPoles.HeldPose(look, WoodPoles.Length(pole), WoodPoles.Lean(pole), WoodPoles.Spin(pole));
            DeftHands.Hold(pole);
        }
        private static bool PuntAboardNow => GameState.currentBoat && !PlayerSwimming.swimming;
        private static void StrokeKeys()
        {
            int test = TestStroke != null ? TestStroke() : 0;
            bool forward = TestStroke != null ? test > 0 : Input.GetKey(PuntForwardKey);
            bool back = TestStroke != null ? test < 0 : GameInput.GetKey(InputName.Activate);
            bool forwardDown = forward && !forwardWas, backDown = back && !backWas; forwardWas = forward; backWas = back;
            float now = Time.time;
            if (forwardDown || backDown)
            {
                if (Stroke != 0) EndStroke(now);
                Stroke = forwardDown ? 1 : -1; strokeAt = now;
                if (!PuntAboardNow) Notice.Show(PuntAboard); else if (Bottom < 0) Notice.Show(TooDeep);
            }
            else if (Stroke != 0 && ((Stroke > 0 ? !forward : !back) || now - strokeAt > Rules.PuntStroke)) EndStroke(now);
        }
        private static void EndStroke(float now) { endLean = Rules.PuntLeanNow(Stroke, now - strokeAt, 0, 0); Stroke = 0; strokeEnd = now; }
        internal static void PuntStep()
        {
            var pole = Punting;
            if (!pole || !pole.held || !GameState.playing || GameState.sleeping || GameState.recovering) { Unpushed(); return; }
            var eye = TestEye?.Invoke() ?? pole.held.transform;
            Level(eye, out var forward, out var right);
            var grip = PuntGrip(eye, forward, right);
            Bottom = FindBottom(grip, PoleCarry.Reach(pole) - Behind);
            if (GameState.inCursorMenu || !Rules.PuntPushes(Stroke, Time.time - strokeAt, Bottom >= 0, PuntAboardNow)) { Unpushed(); return; }
            Push(eye, grip, -Stroke * forward, true);
        }
        private static void Unpushed() { if (LastForce != Vector3.zero) LastForce = Vector3.zero; if (!ReferenceEquals(LastForceOn, null)) LastForceOn = null; LastFender = false; }
        private static void Level(Transform eye, out Vector3 forward, out Vector3 right)
        {
            forward = eye.forward; forward.y = 0;
            if (forward.sqrMagnitude < 1e-4f) { forward = eye.up; forward.y = 0; }
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.forward;
            forward.Normalize(); right = new Vector3(forward.z, 0, -forward.x);
        }
        internal static Vector3 PuntGrip(Transform eye) { Level(eye, out var forward, out var right); return PuntGrip(eye, forward, right); }
        private static Vector3 PuntGrip(Transform eye, Vector3 forward, Vector3 right) => eye.position + right * (GripRight * PuntSide(eye, forward)) + forward * GripAhead - Vector3.up * GripDown;
        internal static float Side { get; private set; } = 1;
        private static float PuntSide(Transform eye, Vector3 forward)
        {
            var boat = GameState.currentBoat ? GameState.currentBoat.parent : null;
            if (boat) Side = Rules.PuntSide(Vector3.Dot(eye.position - boat.position, boat.right), Vector3.Dot(forward, boat.forward), Side);
            return Side;
        }
        private static float FindBottom(Vector3 from, float reach)
        {
            int best = -1; float near = float.MaxValue;
            if (reach > 0)
            {
                int n = Physics.SphereCastNonAlloc(from, Radius, Vector3.down, bottomHits, reach, ~0, QueryTriggerInteraction.Ignore);
                while (n == bottomHits.Length) { bottomHits = new RaycastHit[n * 2]; n = Physics.SphereCastNonAlloc(from, Radius, Vector3.down, bottomHits, reach, ~0, QueryTriggerInteraction.Ignore); }
                for (int i = 0; i < n; i++)
                {
                    var c = bottomHits[i].collider; float d = bottomHits[i].distance;
                    if (d > 0 && d < near && !Skip(c) && !Boat(c)) { near = d; best = i; }
                }
            }
            if (best < 0) { if (!ReferenceEquals(ContactCol, null)) ContactCol = null; return -1; }
            var hit = bottomHits[best].collider;
            if (!ReferenceEquals(ContactCol, hit)) ContactCol = hit;
            if (!ReferenceEquals(ContactBoat, null)) ContactBoat = null;
            contactLocal = hit.transform.InverseTransformPoint(bottomHits[best].point);
            return near;
        }
        internal static (Vector3 butt, Quaternion turn) PuntPose(ShipItem pole, Transform eye, float now)
        {
            Level(eye, out var forward, out var right);
            var grip = PuntGrip(eye, forward, right);
            var down = Quaternion.AngleAxis(Rules.PuntLeanNow(Stroke, now - strokeAt, endLean, now - strokeEnd), right) * Vector3.down;
            float reach = PoleCarry.Reach(pole), tip = Rules.PuntTip(Bottom, reach - Behind, -down.y);
            return (grip + down * (tip - reach), Quaternion.LookRotation(-down, forward));
        }
        private static void DrawPunt()
        {
            var pole = Punting; if (!pole || !pole.held) return;
            var look = pole.transform.Find(WoodPoles.HeldLookName); if (!look) return;
            var (butt, turn) = PuntPose(pole, TestEye?.Invoke() ?? pole.held.transform, Time.time);
            look.SetPositionAndRotation(butt, turn);
        }
        internal static void Laid() { if (Braced) { Lay = 1; Raising = false; } }
        internal static void Brace(ShipItem pole)
        {
            if (pole && WoodShape.IsBent(pole)) { Notice.Show(Rules.BendStraightFirst); return; }
            if ((object)Braced != null) Release();
            var copy = pole ? pole.itemRigidbodyC : null; var body = copy ? copy.GetBody() : null;
            if (!body || !pole.held || !pole.sold || pole.nailed) return;
            Braced = pole; pole.wallAttachment = false; hasLast = false; Lay = 0; Raising = false;
            worldBody = !Aboard(pole, copy); var (sp, sr) = Staff(pole); var (p, r) = ToBody(pole, copy, sp, sr);
            copy.transform.SetPositionAndRotation(p, r); body.position = p; body.rotation = r;
            PoleCarry.Hook();
            DeftHands.Hold(pole);
        }
        internal static void Raise() { if (Braced) Raising = true; }
        internal static void Release()
        {
            var pole = Braced; Braced = null; ContactCol = null; ContactBoat = null; LastForce = Vector3.zero; LastForceOn = null; planted = false;
            Lay = 0; Raising = false; Unlight();
            if (!pole) return;
            ToWalkCopy(pole);
            pole.wallAttachment = true;
            WoodPoles.SetLength(pole, WoodPoles.Length(pole));
            DeftHands.Hold(pole);
        }
        internal static void HoldTilt()
        {
            var pole = Braced; if (!pole) return;
            float t = Mathf.DeltaAngle(0, pole.heldRotationOffset);
            if (Mathf.Abs(t) > MaxTilt) pole.heldRotationOffset = Mathf.Clamp(t, -MaxTilt, MaxTilt);
        }
        private static bool worldBody;
        private static void ToWalkCopy(ShipItem pole)
        {
            var copy = pole.itemRigidbodyC;
            if (!worldBody || !copy || !WoodFields.OnBoat(copy) || !pole.currentWalkCol || !pole.currentActualBoat) return;
            Transform ship = pole.currentActualBoat, walk = pole.currentWalkCol, t = copy.transform;
            var p = walk.TransformPoint(ship.InverseTransformPoint(t.position)); var r = walk.rotation * (Quaternion.Inverse(ship.rotation) * t.rotation);
            t.SetPositionAndRotation(p, r);
            var body = copy.GetBody(); if (body) { body.position = p; body.rotation = r; }
        }
        internal static float Tilt(ShipItem pole) => Mathf.Clamp(Mathf.DeltaAngle(0, pole.heldRotationOffset), -MaxTilt, MaxTilt);
        internal static (Vector3, Quaternion) Staff(ShipItem pole)
        {
            WoodPoles.HeldLocal(WoodPoles.Length(pole), WoodPoles.Lean(pole), WoodPoles.Spin(pole), out var at, out var turn);
            var r = pole.transform.rotation * turn;
            return (WoodPoles.Low(pole, pole.transform.TransformPoint(at), r), r);
        }

        internal static bool Step(ItemRigidbody copy)
        {
            var pole = Braced; var body = copy ? copy.GetBody() : null;
            if (!pole || !pole.held || pole.nailed || !body) { Release(); return false; }
            if (!GameState.playing || GameState.sleeping || GameState.recovering) { worldBody = false; return false; }
            var drift = WoodFields.Floater(copy); if (drift && drift.enabled) drift.enabled = false;
            Lay = Mathf.Clamp01(Lay + (Raising ? -1 : 1) * Time.fixedDeltaTime / LaySeconds);
            if (Raising && Lay <= 0) { Release(); return false; }
            var eye = TestEye?.Invoke() ?? pole.held.transform;
            var box = WoodFields.BoxCol(copy);
            float length = PoleCarry.Reach(pole); body.mass = PoleCarry.Mass(pole);
            bool braced = Lay >= 1 && !Raising;
            if (braced) { Aim(pole, eye, out var g, out var a, out _); Touch(g, a, length - Behind); } else { if (!ReferenceEquals(ContactCol, null)) ContactCol = null; if (!ReferenceEquals(ContactBoat, null)) ContactBoat = null; planted = false; }
            var (butt, turn, grip, axis) = Pose(pole, eye, Lay, braced);
            LastButt = butt; worldBody = !Aboard(pole, copy);
            if (box)
            {
                box.enabled = true; box.isTrigger = true;
                float across = WoodPoles.Diameter(pole); box.size = new Vector3(across, across, Mathf.Max(.05f, length)); box.center = new Vector3(0, 0, -length / 2);
            }
            var (p, r) = ToBody(pole, copy, butt, turn);
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; body.isKinematic = true;
            Move(body, p, r, ToBody(pole, copy, grip, turn).Item1);
            if (braced) Push(eye, grip, axis, false); else { LastForce = Vector3.zero; if (!ReferenceEquals(LastForceOn, null)) LastForceOn = null; LastFender = false; }
            return true;
        }
        private static void Aim(ShipItem pole, Transform eye, out Vector3 grip, out Vector3 axis, out Vector3 up)
        {
            var aim = eye.rotation * Quaternion.Euler(Tilt(pole), 0, 0); axis = aim * Vector3.forward; up = aim * Vector3.up;
            grip = eye.position + eye.right * GripRight - eye.up * GripDown + eye.forward * GripAhead;
        }
        private static (Vector3 butt, Quaternion turn, Vector3 grip, Vector3 axis) Pose(ShipItem pole, Transform eye, float lay, bool braced)
        {
            Aim(pole, eye, out var grip, out var axis, out var up);
            var butt = grip - axis * Behind;
            if (braced && ContactCol) { var at = ContactPoint; axis = (at - grip).normalized; butt = at - axis * (PoleCarry.Reach(pole) + TipGap); }
            var turn = Quaternion.LookRotation(-axis, up);
            if (!braced)
            {
                var (sp, sr) = Staff(pole); float s = (float)Rules.Eased(lay);
                Vector3 from = sr * Vector3.back, to = turn * Vector3.back, line = Vector3.Slerp(from, to, s);
                var swung = Quaternion.FromToRotation(from, line) * sr;
                butt = Vector3.Lerp(sp, butt, s); turn = Quaternion.Slerp(swung, Quaternion.LookRotation(-line, turn * Vector3.up), s);
            }
            return (butt, turn, grip, axis);
        }
        private static bool Aboard(ShipItem pole, ItemRigidbody copy) => pole.currentWalkCol && pole.currentActualBoat && WoodFields.OnBoat(copy) && GameState.currentBoat == pole.currentActualBoat;
        private static (Vector3, Quaternion) ToBody(ShipItem pole, ItemRigidbody copy, Vector3 p, Quaternion r) => !Aboard(pole, copy) ? (p, r) :
            (pole.currentWalkCol.TransformPoint(pole.currentActualBoat.InverseTransformPoint(p)), pole.currentWalkCol.rotation * (Quaternion.Inverse(pole.currentActualBoat.rotation) * r));
        private static Vector3 lastBody, lastHand; private static bool hasLast;
        internal static int Placed;
        internal static Vector3 DrawnAt; internal static bool DrawnPlanted;
        private static void Move(Rigidbody body, Vector3 at, Quaternion turn, Vector3 hand)
        {
            if (hasLast && (hand - lastHand).magnitude > Jump && (body.position - lastBody - (hand - lastHand)).magnitude > Jump)
            { body.position = at; body.rotation = turn; Placed++; }
            else { body.MovePosition(at); body.MoveRotation(turn); }
            lastBody = at; lastHand = hand; hasLast = true;
        }
        private static bool planted;
        private static void Touch(Vector3 grip, Vector3 axis, float reach)
        {
            if (ContactCol && !planted) { ContactCol = null; ContactBoat = null; }
            if (ContactCol)
            {
                var to = ContactPoint - grip;
                if (ContactCol.enabled && ContactCol.gameObject.activeInHierarchy && to.magnitude <= reach + .05f && Vector3.Angle(to, axis) <= LetGoAngle) return;
                ContactCol = null; ContactBoat = null;
            }
            if (reach <= 0) return;
            RaycastHit best = default; float near = float.MaxValue;
            int n = Physics.SphereCastNonAlloc(grip, Radius, axis, touchHits, reach, ~0, QueryTriggerInteraction.Ignore);
            while (n == touchHits.Length) { touchHits = new RaycastHit[n * 2]; n = Physics.SphereCastNonAlloc(grip, Radius, axis, touchHits, reach, ~0, QueryTriggerInteraction.Ignore); }
            for (int i = 0; i < n; i++)
            {
                var h = touchHits[i];
                if (h.distance > 0 && h.distance < near && !Skip(h.collider)) { near = h.distance; best = h; }
            }
            if (!best.collider) return;
            ContactCol = best.collider; contactLocal = best.collider.transform.InverseTransformPoint(best.point); ContactBoat = Boat(best.collider);
        }
        private static bool Skip(Collider c)
        {
            if (c.gameObject.layer == 12 || c.GetComponentInParent<ShipItem>() || c.GetComponentInParent<ItemRigidbody>()) return true;
            if (Refs.charController && c.transform.IsChildOf(Refs.charController.transform)) return true;
            var own = GameState.currentBoat ? GameState.currentBoat.parent : null;
            return own && c.transform.IsChildOf(own);
        }
        internal static Rigidbody Boat(Collider c)
        {
            var rb = c ? c.attachedRigidbody : null;
            return rb && (rb.GetComponent<PurchasableBoat>() || BoatPart(rb)) ? rb : null;
        }
        private static readonly Dictionary<Rigidbody, GPButtonBoatPushCol> parts = new Dictionary<Rigidbody, GPButtonBoatPushCol>();
        internal static GPButtonBoatPushCol BoatPart(Rigidbody boat)
        {
            if (!boat) return null;
            if (!parts.TryGetValue(boat, out var part) || (object)part != null && !part) parts[boat] = part = boat.GetComponentInChildren<GPButtonBoatPushCol>(true);
            return part;
        }
        private static void Push(Transform eye, Vector3 grip, Vector3 axis, bool punt)
        {
            LastForce = Vector3.zero; LastForceOn = null; LastFender = false; planted = false;
            if (!ContactCol) return;
            var at = ContactPoint;
            var own = GameState.currentBoat ? GameState.currentBoat.parent.GetComponent<Rigidbody>() : null;
            var closing = Vector3.Dot((own ? own.GetPointVelocity(grip) : Vector3.zero) - (ContactBoat ? ContactBoat.GetPointVelocity(at) : Vector3.zero), axis);
            LastClosing = closing;
            bool pushing = punt || TestPush || !GameState.inCursorMenu && GameInput.GetKey(InputName.PickUp), fending = !punt && closing > FenderSpeed;
            if (!pushing && !fending) return;
            LastFender = fending && !pushing; planted = true;
            if (own)
            {
                if (ContactBoat == own) return;
                LastAxis = axis; LastSpeed = own.velocity.magnitude;
                Vector3 f;
                if (pushing) f = Rules.PolePush * DockPush * own.mass * axis / Mathf.Max(1, own.velocity.magnitude);
                else
                {
                    float mass = ContactBoat ? own.mass * ContactBoat.mass / (own.mass + ContactBoat.mass) : own.mass;
                    f = Rules.PoleFender * Rules.PolePush * DockPush * mass * axis / Mathf.Max(1, closing);
                }
                own.AddForceAtPosition(f, eye.position); LastForce = f; LastForceOn = own;
                if (ContactBoat) ContactBoat.AddForceAtPosition(-f, at);
            }
            else if (ContactBoat)
            {
                if (PlayerSwimming.swimming || Refs.charController && !Refs.charController.isGrounded) return;
                var col = BoatPart(ContactBoat);
                float mult = col ? WoodFields.PushForceMult(col) : 3, up = col ? WoodFields.UpForceMult(col) : 1;
                float below = col ? WoodFields.VerticalOffset(col) : -2, mass = col ? WoodFields.BaseMass(col) : ContactBoat.mass;
                LastAxis = axis; LastSpeed = ContactBoat.velocity.magnitude;
                var f = Rules.PolePush * (mult * mass * axis + up * mass * Vector3.up) / Mathf.Max(1, ContactBoat.velocity.magnitude);
                ContactBoat.AddForceAtPosition(f, new Vector3(at.x, eye.position.y + below, at.z)); LastForce = f; LastForceOn = ContactBoat;
            }
        }
        internal static GoPointerButton Lit { get; private set; }
        internal static void Highlight()
        {
            GoPointerButton part = null;
            if (Braced && ContactCol) part = ContactBoat ? (GoPointerButton)BoatPart(ContactBoat) : ContactCol.GetComponentInParent<DockPushCol>();
            if (Lit && Lit != part) WoodFields.Outlined(Lit) = false;
            Lit = part; if (!part) return;
            if (planted) { WoodFields.Outlined(part) = false; part.FlashOutline(.1f); } else WoodFields.Outlined(part) = true;
        }
        private static void Unlight() { if (Lit) WoodFields.Outlined(Lit) = false; Lit = null; }
        internal static void Draw()
        {
            if ((object)Punting != null) DrawPunt();
            var pole = Braced; if (!pole || !pole.held) return;
            var look = pole.transform.Find(WoodPoles.HeldLookName); if (!look) return;
            var eye = TestEye?.Invoke() ?? pole.held.transform;
            bool braced = Lay >= 1 && !Raising;
            float since = GameState.playing ? Mathf.Clamp(Time.time - Time.fixedTime, 0, Time.fixedDeltaTime) : 0;
            float lay = braced ? 1 : Mathf.Clamp01(Lay + (Raising ? -1 : 1) * since / LaySeconds);
            var (butt, turn, _, _) = Pose(pole, eye, lay, braced);
            look.SetPositionAndRotation(butt, turn);
            DrawnPlanted = planted && ContactCol; if (DrawnPlanted) DrawnAt = ContactPoint;
        }
        internal static bool InPointer;
        internal static void BeforePointer(GoPointer pointer)
        {
            InPointer = true;
            if (Braced && Braced.held == pointer && !GameInput.GetKey(InputName.Throw)) WoodFields.ThrowPower(pointer) = 0;
        }
        internal static bool AllowsDrop(GoPointer pointer) => !(InPointer && Braced && Braced.held == pointer && !GameInput.GetKeyUp(InputName.Throw));
    }
    internal static class PoleBraceStepPatch
    {
        internal static bool Prefix(ItemRigidbody __instance)
        {
            if (ReferenceEquals(PoleBrace.PuntBody, __instance)) PoleBrace.PuntStep();
            return !(PoleBrace.Braced && PoleBrace.Braced.itemRigidbodyC == __instance && PoleBrace.Step(__instance));
        }
    }
    [HarmonyPatch(typeof(ItemRigidbody), nameof(ItemRigidbody.UpdateMass))] internal static class RodFloatPatch
    {
        internal static readonly AccessTools.FieldRef<ItemRigidbody, Crest.SimpleFloatingObject> floater = WoodFields.Floater;
        static void Postfix(ItemRigidbody __instance)
        {
            var item = __instance.GetShipItem(); bool plank = WoodPlanks.IsPlank(item);
            if (!plank && !WoodPoles.IsPole(item) && !WoodPoles.IsBundle(item)) return;
            var f = WoodFields.Floater(__instance); if (!f) return;
            var load = PoleCarry.Of(item);
            WoodFields.Righting(f) = Rules.FloatRightingOff(plank, plank && WoodPlanks.EndMode(item)) || load != null && load.up != Vector3.zero ? 0 : Rules.CrestRighting;
            RodHeave.Set(__instance, f, load);
        }
    }
    [HarmonyPatch(typeof(Crest.SimpleFloatingObject), "FixedUpdate")] internal static class WoodFloatStepPatch
    {
        static bool Prefix(Crest.SimpleFloatingObject __instance) => !RodHeave.Steps(__instance);
    }
    internal sealed class RodHeave : MonoBehaviour
    {
        private sealed class Same : IEqualityComparer<Crest.SimpleFloatingObject>
        {
            public bool Equals(Crest.SimpleFloatingObject a, Crest.SimpleFloatingObject b) => ReferenceEquals(a, b);
            public int GetHashCode(Crest.SimpleFloatingObject f) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(f);
        }
        private static readonly Dictionary<Crest.SimpleFloatingObject, RodHeave> served = new Dictionary<Crest.SimpleFloatingObject, RodHeave>(new Same());
        private Rigidbody body; private Transform self; private Crest.SimpleFloatingObject floater; private Crest.SampleFlowHelper flow;
        private Vector3[] local, at, water, speed; private float[] shares;
        private Vector3 up, axis, top; private int key; private float width; private bool flat;
        internal static bool Steps(Crest.SimpleFloatingObject f)
        {
            if (served.Count == 0 || !served.TryGetValue(f, out var heave)) return false;
            heave.Step(); return true;
        }
        internal static void Set(ItemRigidbody copy, Crest.SimpleFloatingObject f, PoleCarry.Load load)
        {
            var b = copy ? copy.GetBody() : null; var item = copy ? copy.GetShipItem() : null;
            if (!b || !f || !item) return;
            var heave = copy.GetComponent<RodHeave>(); if (!heave) heave = copy.gameObject.AddComponent<RodHeave>();
            bool plank = WoodPlanks.IsPlank(item); var up = load != null ? load.up : Vector3.zero;
            var bentUp = Vector3.up; bool flat = up == Vector3.zero && WoodCuts.FloatCurve(item, out _, out _, out bentUp);
            var axis = up != Vector3.zero ? up.normalized : flat ? bentUp : Rules.FloatRightingOff(plank, plank && WoodPlanks.EndMode(item)) ? Vector3.forward : Vector3.up;
            var own = load == null ? WoodFields.BoxCol(copy) : null; if (!own) own = item.GetComponent<BoxCollider>();
            float mass = load != null ? PoleCarry.GroupMass(load) : item.mass;
            int n = own ? Points(item, own, axis, null, null, 0, 0, 0) : 1;
            if (load != null) foreach (var t in load.things) { var box = FloatBox(t); if (box) n += Points(t.item, box, Quaternion.Inverse(t.turn) * axis, null, null, 0, 0, 0); }
            if (heave.local == null || heave.local.Length != n)
            { heave.local = new Vector3[n]; heave.shares = new float[n]; heave.at = new Vector3[n + 3]; heave.water = new Vector3[n + 3]; heave.speed = new Vector3[n + 3]; }
            int k = own ? Points(item, own, axis, heave.local, heave.shares, 0, item.mass, mass) : 1;
            if (!own) { heave.local[0] = b.centerOfMass; heave.shares[0] = Rules.PointShare(item.mass, mass, 1); }
            if (load != null) foreach (var t in load.things)
            {
                var box = FloatBox(t); if (!box) continue;
                int m = Points(t.item, box, Quaternion.Inverse(t.turn) * axis, heave.local, heave.shares, k, t.item.mass, mass);
                for (int i = k; i < k + m; i++) heave.local[i] = t.at + t.turn * heave.local[i];
                k += m;
            }
            heave.body = b; heave.self = copy.transform; heave.floater = f; heave.flow = WoodFields.FlowHelper(f); heave.up = up != Vector3.zero ? axis : Vector3.zero; heave.axis = axis;
            heave.flat = flat; heave.top = flat ? axis : Vector3.up;
            heave.key = heave.GetInstanceID() ^ (n << 20); heave.width = WoodFields.SampleWidth(f); heave.enabled = true; served[f] = heave;
        }
        private static BoxCollider FloatBox(PoleCarry.Thing t) => !t.hung && t.item && PoleCarry.Wood(t.item) ? t.item.GetComponent<BoxCollider>() : null;
        private static int Points(ShipItem item, BoxCollider box, Vector3 axis, Vector3[] into, float[] shares, int from, float pieceMass, float groupMass)
        {
            if (WoodCuts.FloatCurve(item, out var curve, out var each, out _))
            {
                if (into != null) for (int i = 0; i < curve.Length; i++) { into[from + i] = curve[i]; shares[from + i] = Rules.PointShare(pieceMass, groupMass, 1) * each[i]; }
                return curve.Length;
            }
            int m;
            if (!WoodCuts.FloatBox(item, out var c, out var s, out var q)) m = Rules.FloatPointsOf(box.center, box.size, axis, into, from);
            else
            {
                m = Rules.FloatPointsOf(Vector3.zero, s, Quaternion.Inverse(q) * axis, into, from);
                if (into != null) for (int i = from; i < from + m; i++) into[i] = c + q * into[i];
            }
            if (shares != null) for (int i = from; i < from + m; i++) shares[i] = Rules.PointShare(pieceMass, groupMass, m);
            return m;
        }
        private void OnDestroy() { if (!ReferenceEquals(floater, null)) served.Remove(floater); }
        private void Step()
        {
            var b = body; if (b.isKinematic) return;
            var ocean = OceanRenderer.Instance; if (!ocean) return;
            Vector3 p = self.position; Quaternion q = self.rotation; int n = local.Length;
            for (int i = 0; i < n; i++) at[i] = p + q * local[i];
            at[n] = p; at[n + 1] = new Vector3(p.x + Rules.CrestNormalStep, p.y, p.z); at[n + 2] = new Vector3(p.x, p.y, p.z + Rules.CrestNormalStep);
            var provider = ocean.CollisionProvider;
            bool data = provider != null && provider.RetrieveSucceeded(provider.Query(key, width, at, water, null, speed));
            flow.Init(p, width); flow.Sample(out Vector2 stream);
            float sea = ocean.SeaLevel, raise = floater._raiseObject;
            bool wet = (data ? water[n].y : 0f) + sea - p.y + raise > 0f;
            WoodFields.InWater(floater) = wet;
            Vector3 v = b.velocity, w = b.angularVelocity, com = p + q * b.centerOfMass, force = Vector3.zero, lever = Vector3.zero;
            if (enabled)
            {
                float coeff = floater._buoyancyCoeff; var across = q * axis;
                for (int i = 0; i < n; i++)
                {
                    float depth = (data ? water[i].y : 0f) + sea - at[i].y + raise; if (depth <= 0f) continue;
                    var r = at[i] - com;
                    float push = Rules.PointLift(coeff, depth, shares[i]) + Rules.PointDrag(v.y + w.z * r.x - w.x * r.z, data ? speed[i].y : 0f, shares[i]);
                    var arm = Rules.Across(r, across);
                    force.y += push; lever.x -= arm.z * push; lever.z += arm.x * push;
                }
                if (wet)
                {
                    var through = v - new Vector3(stream.x, 0f, stream.y); if (data) through -= speed[n];
                    Vector3 right = q * Vector3.right, ahead = q * Vector3.forward;
                    force -= right * (Vector3.Dot(right, through) * WoodFields.DragRight(floater)) + ahead * (Vector3.Dot(ahead, through) * WoodFields.DragForward(floater));
                }
            }
            if (force != Vector3.zero) b.AddForce(force, ForceMode.Acceleration);
            var torque = lever * b.mass;
            if (wet)
            {
                if (up != Vector3.zero) b.AddTorque(Vector3.Cross(q * up, Vector3.up) * Rules.CrestRighting, ForceMode.Acceleration);
                else
                {
                    float upright = WoodFields.Righting(floater);
                    if (upright != 0f)
                    {
                        var side = q * top; if (flat && side.y < 0f) side = -side;
                        b.AddTorque(Vector3.Cross(side, data ? Rules.CrestNormal(water[n], water[n + 1], water[n + 2], Rules.CrestNormalStep) : Vector3.up) * upright, ForceMode.Acceleration);
                    }
                }
                var frame = q * b.inertiaTensorRotation;
                torque += frame * Rules.TurnDragTorque(new Quaternion(-frame.x, -frame.y, -frame.z, frame.w) * w, b.inertiaTensor, floater._dragInWaterRotational, Time.fixedDeltaTime);
            }
            if (torque != Vector3.zero) b.AddTorque(torque, ForceMode.Force);
        }
    }
    internal static class PoleBracePointerPatch
    {
        internal static void Prefix(GoPointer __instance) => PoleBrace.BeforePointer(__instance);
        internal static void Postfix() => PoleBrace.InPointer = false;
        internal static void Finalizer() { PoleBrace.InPointer = false; }
    }
    internal static class PoleBraceDropPatch
    {
        internal static bool Prefix(GoPointer __instance) => PoleBrace.AllowsDrop(__instance);
    }
    [HarmonyPatch(typeof(GPButtonBoatPushCol), "ExtraFixedUpdate")] internal static class PoleBraceBoatPushPatch
    { static bool Prefix(GPButtonBoatPushCol __instance) => !(PoleBrace.Braced && WoodFields.IsClicked(__instance)); }
    [HarmonyPatch(typeof(DockPushCol), "ExtraFixedUpdate")] internal static class PoleBraceDockPushPatch
    {
        static bool Prefix(DockPushCol __instance) => !(PoleBrace.Braced && WoodFields.IsClicked(__instance));
        static void Postfix(DockPushCol __instance) => PoleBrace.DockSeen(__instance);
    }
    internal static class PoleKeysPatch
    { internal static void Postfix(GoPointer __instance) { if (!WoodPoles.Registered) return; WoodBends.Update(__instance); WoodPoles.Keys(__instance); WoodPlanks.Tables(__instance); WoodPoles.SeeHeld(__instance); PoleBrace.HoldTilt(); WoodPoles.HoldLow(__instance); PoleBrace.Highlight(); PoleText.Update(__instance); GroupKeys.Update(__instance); } }
    [HarmonyPatch(typeof(ShipItem), "OnDrop")] internal static class PoleDropPatch
    {
        static void Postfix(ShipItem __instance)
        {
            if (WoodPoles.Registered && __instance.wallAttachment) { WoodPoles.OnPoleDrop(__instance); WoodPoles.Attached(__instance); PoleCarry.Joined(__instance); }
            if (WoodPoles.Registered || WoodPlanks.Registered) WoodPoles.DropAsHeld(__instance);
        }
    }
    [HarmonyPatch(typeof(ShipItem), "Update"), HarmonyAfter("com.keevi.defthands")] internal static class PoleOnPolePatch
    { static void Postfix(ShipItem __instance) { if (__instance.held && __instance.wallAttachment && WoodPoles.Registered && __instance.sold) { WoodPoles.AimAtPole(__instance, new Ray(__instance.held.transform.position, __instance.held.transform.forward)); WoodPoles.LeanOnWall(__instance); WoodPoles.Snap(__instance); WoodPoles.DrawNow(__instance); } } }
    [HarmonyPatch(typeof(PickupableItem), "OnScroll"), HarmonyAfter("com.keevi.defthands")] internal static class PoleLeanScrollPatch
    { static bool Prefix(PickupableItem __instance, float input, bool __runOriginal) => __runOriginal && WoodPoles.Scroll(__instance, input); }
    internal static class PoleLeanPointerPatch
    {
        internal static void Prefix(GoPointer __instance) { if (WoodPoles.Registered) WoodPoles.LeanScroll(__instance); }
        internal static void Postfix() => WoodPoles.KeepScroll = false;
    }
    [HarmonyPatch(typeof(GameInput), "GetScrollAxis")] internal static class PoleLeanWheelPatch
    { static bool Prefix(ref float __result) { if (!WoodPoles.KeepScroll) return true; __result = 0; return false; } }
    [HarmonyPatch(typeof(PickupableItemCollisionChecker), "Update")] internal static class RodUnblockedLookPatch
    { static void Postfix(PickupableItemCollisionChecker __instance) => WoodPoles.UnblockedLook(__instance); }
    internal static class RodUnblockedDropPatch
    { internal static void Prefix(GoPointer __instance) { if (WoodPoles.Registered || WoodPlanks.Registered) WoodPoles.UnblockedDrop(__instance); } }
    [HarmonyPatch(typeof(ShipItem), "UpdateLookText")] internal static class PoleLookTextPatch
    { static void Postfix(ShipItem __instance) { if (WoodPoles.IsPole(__instance)) __instance.description = WoodPoles.SizeText(__instance); else if (WoodPlanks.IsPlank(__instance) && __instance.lookText == "" && !Rules.PlankPlain(WoodPlanks.Shape(__instance))) __instance.description = WoodPlanks.SizeText(__instance); } }
    internal static class PolePickupPatch
    {
        internal static void Prefix(ShipItem __instance) { if (!WoodPoles.Registered) return; WoodPoles.ReadAngle(__instance); PoleCarry.PickedUp(__instance); }
        internal static void Postfix(ShipItem __instance)
        {
            if (WoodPlanks.IsPlank(__instance)) { if (WoodPlanks.EndMode(__instance)) { WoodPoles.ResetLean(__instance); WoodPoles.SetAngle(__instance); } return; }
            if (!WoodPoles.IsPole(__instance)) return;
            WoodPoles.ResetLean(__instance); WoodPoles.SetAngle(__instance);
            if (__instance.sold) InventoryBrace.TakenOut(__instance);
            if (__instance.sold && !global::Settings.controlsTextEnabled) Notice.Show(WoodPoles.PickupNotice(__instance));
        } }
    internal static class InventoryBrace
    {
        internal const float Mark = 1;
        internal static void PutAway(ShipItem item) { if (item && PoleBrace.Braced == item) item.amount = Mark; }
        internal static void TakenOut(ShipItem pole)
        {
            if (!WoodPoles.IsPole(pole) || pole.amount < Mark) return;
            pole.amount = 0;
            PoleBrace.Brace(pole); PoleBrace.Laid();
            if (PoleBrace.Braced == pole) Plugin.Log?.LogInfo("Wood pole taken out of the inventory braced.");
        }
    }
    [HarmonyPatch(typeof(GPButtonInventorySlot), "InsertItem")] internal static class PoleInventoryBracePatch
    { static void Prefix(ShipItem item) { if (WoodPoles.Registered) InventoryBrace.PutAway(item); } }
    [HarmonyPatch(typeof(CrateInventory), "WithdrawItem")] internal static class PoleCrateWithdrawPatch
    { static void Prefix(ShipItem item) { if (WoodPoles.IsPole(item)) PoleCarry.WithdrawnFromCrate(item); } }
    internal static class PoleRemovePatch
    {
        internal static void Prefix(ShipItem __instance, bool __runOriginal)
        {
            if (!__runOriginal) return;
            WoodCuts.Removed(__instance);
            if (PoleCarry.Wood(__instance)) WoodGroups.Removed(__instance);
            if (PoleCarry.Active) PoleCarry.Removed(__instance);
            if (WaterEntry.Tarps.Registered && __instance.nailed)
            {
                WaterEntry.Tarps.UntieFrom(__instance);
                if (WoodPoles.IsPole(__instance)) WaterEntry.TarpCloth.PoleMoved(__instance, true);
            }
        }
    }
    [HarmonyPatch(typeof(ShipItemHammer), "NailItem")] internal static class PoleNailPatch
    { static void Postfix(ShipItem item) { if (item && item.nailed && WoodPoles.IsPole(item)) WaterEntry.TarpCloth.PoleMoved(item, false); } }

    internal static class GroupBody
    {
        internal const int OffLayer = 26;
        internal const string PartName = Plugin.Namespace + " group part";
        private sealed class Body { internal ItemRigidbody copy; internal Vector3 centre, inertia; internal Quaternion inertiaTurn; internal readonly List<Collider> parts = new List<Collider>(); }
        private static readonly Dictionary<ShipItem, Body> bodies = new Dictionary<ShipItem, Body>();
        private static readonly Dictionary<Collider, ShipItem> riderOf = new Dictionary<Collider, ShipItem>();
        private static readonly Dictionary<ShipItem, List<KeyValuePair<GameObject, int>>> hidden = new Dictionary<ShipItem, List<KeyValuePair<GameObject, int>>>();
        private static readonly List<Collider> found = new List<Collider>();
        internal static ShipItem RiderOf(Collider c) => c && riderOf.TryGetValue(c, out var r) ? r : null;
        internal static int Parts(ShipItem carrier) => carrier && bodies.TryGetValue(carrier, out var b) ? b.parts.Count : 0;
        internal static bool Hidden(ShipItem rider) => rider && hidden.ContainsKey(rider);
        internal static bool Begin(ShipItem carrier)
        {
            Clear(carrier);
            var copy = carrier ? carrier.itemRigidbodyC : null; var rb = copy ? copy.GetBody() : null; if (!rb) return false;
            rb.ResetCenterOfMass(); rb.ResetInertiaTensor();
            bodies[carrier] = new Body { copy = copy, centre = rb.centerOfMass, inertia = rb.inertiaTensor, inertiaTurn = rb.inertiaTensorRotation };
            return true;
        }
        internal static void Add(ShipItem carrier, ShipItem rider, Vector3 at, Quaternion turn)
        {
            if (!carrier || !rider || !bodies.TryGetValue(carrier, out var b) || !b.copy) return;
            var own = rider.itemRigidbodyC; if (!own || own == b.copy) return;
            var list = WoodFields.Subcolliders(b.copy); if (list == null) WoodFields.Subcolliders(b.copy) = list = new List<Collider>();
            if (!hidden.TryGetValue(rider, out var was)) hidden[rider] = was = new List<KeyValuePair<GameObject, int>>();
            var root = own.transform; var back = Quaternion.Inverse(root.rotation); var scale = b.copy.transform.lossyScale;
            own.GetComponentsInChildren(true, found);
            foreach (var c in found)
            {
                if (!c || !c.enabled || c.name.StartsWith(PartName, StringComparison.Ordinal)) continue;
                var t = c.transform; var g = new GameObject(PartName) { layer = 2 };
                g.transform.SetParent(b.copy.transform, false);
                g.transform.localPosition = at + turn * (back * (t.position - root.position));
                g.transform.localRotation = turn * (back * t.rotation);
                var s = t.lossyScale; g.transform.localScale = new Vector3(s.x / scale.x, s.y / scale.y, s.z / scale.z);
                var made = Copy(c, g); if (!made) { UnityEngine.Object.Destroy(g); continue; }
                made.isTrigger = carrier.held; list.Add(made); b.parts.Add(made); riderOf[made] = rider;
            }
            foreach (var c in found)
            {
                if (!c) continue;
                var g = c.gameObject; if (g.layer == OffLayer) continue;
                was.Add(new KeyValuePair<GameObject, int>(g, g.layer)); g.layer = OffLayer;
            }
        }
        internal static void Finish(ShipItem carrier)
        {
            if (!carrier || !bodies.TryGetValue(carrier, out var b) || !b.copy) return;
            var rb = b.copy.GetBody(); if (!rb) return;
            rb.centerOfMass = b.centre; rb.inertiaTensorRotation = b.inertiaTurn; rb.inertiaTensor = b.inertia;
        }
        internal static void Clear(ShipItem carrier)
        {
            if ((object)carrier == null || !bodies.TryGetValue(carrier, out var b)) return;
            bodies.Remove(carrier);
            var list = b.copy ? WoodFields.Subcolliders(b.copy) : null;
            foreach (var c in b.parts) { riderOf.Remove(c); if (list != null) list.Remove(c); if (c) { c.enabled = false; UnityEngine.Object.Destroy(c.gameObject); } }
            b.parts.Clear();
            var rb = b.copy ? b.copy.GetBody() : null; if (rb) { rb.ResetCenterOfMass(); rb.ResetInertiaTensor(); }
        }
        internal static void Show(ShipItem rider)
        {
            if ((object)rider == null || !hidden.TryGetValue(rider, out var was)) return;
            hidden.Remove(rider);
            foreach (var p in was) if (p.Key && p.Key.layer == OffLayer) p.Key.layer = p.Value;
        }
        internal static void Forget()
        {
            if (bodies.Count > 0) foreach (var dead in bodies.Where(x => !x.Key || !x.Value.copy).Select(x => x.Key).ToList()) Clear(dead);
            if (hidden.Count > 0) foreach (var dead in hidden.Keys.Where(k => !k).ToList()) hidden.Remove(dead);
        }
        internal static void Changed(ShipItem item)
        {
            if (!item) return;
            PoleCarry.Rebody(item);
        }
        private static Collider Copy(Collider c, GameObject g)
        {
            Collider made = null;
            if (c is BoxCollider box) { var x = g.AddComponent<BoxCollider>(); x.center = box.center; x.size = box.size; made = x; }
            else if (c is SphereCollider ball) { var x = g.AddComponent<SphereCollider>(); x.center = ball.center; x.radius = ball.radius; made = x; }
            else if (c is CapsuleCollider cap) { var x = g.AddComponent<CapsuleCollider>(); x.center = cap.center; x.radius = cap.radius; x.height = cap.height; x.direction = cap.direction; made = x; }
            else if (c is MeshCollider mesh && mesh.sharedMesh) { var x = g.AddComponent<MeshCollider>(); x.convex = true; x.sharedMesh = mesh.sharedMesh; made = x; }
            if (made) made.sharedMaterial = c.sharedMaterial;
            return made;
        }
    }
    internal static class PoleCarry
    {
        internal const float Near = .02f, Straight = .996f;
        internal const string LengthFixed = "Length fixed: things on the pole";
        internal const string PlankFixed = "Size fixed: things on the plank";
        internal sealed class Thing { internal ShipItem item, hook; internal Vector3 at; internal Quaternion turn; internal bool hung; }
        internal sealed class Load
        {
            internal ShipItem pole; internal float reach, mass; internal bool steady; internal Vector3 up;
            internal readonly List<Thing> things = new List<Thing>();
        }
        private static readonly Dictionary<ItemRigidbody, Load> loads = new Dictionary<ItemRigidbody, Load>();
        private static readonly Dictionary<ShipItem, Load> riding = new Dictionary<ShipItem, Load>();
        internal static bool Active => loads.Count > 0;
        internal static bool Riding(ShipItem item) => item && riding.ContainsKey(item);
        internal static ShipItem BaseOf(ShipItem item) => item && riding.TryGetValue(item, out var load) ? load.pole : null;
        internal static Load Of(ShipItem pole) => pole && pole.itemRigidbodyC && loads.TryGetValue(pole.itemRigidbodyC, out var load) ? load : null;
        internal static bool Carries(ShipItem pole) => (Of(pole)?.things.Count ?? 0) > 0;
        internal static bool ThingsOn(ShipItem rod, bool under = true)
        {
            var all = rod && SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentPrefabs() : null; if (all == null) return false;
            var on = Piece(rod);
            foreach (var p in all)
            {
                var c = p ? p.GetComponent<ShipItem>() : null; if (!c || c == rod || !Fixed(c)) continue;
                var item = Piece(c); if (!under && Rules.Beneath(on, item, Near)) continue;
                if (Rules.FaceOn(on, item, Rules.TouchGap)) return true;
            }
            return false;
        }
        internal static float Reach(ShipItem pole) => Of(pole)?.reach ?? WoodPoles.Length(pole);
        internal static float Mass(ShipItem pole) => Of(pole)?.mass ?? pole.mass;
        private static Transform Frame(ShipItem pole)
        {
            var look = WoodPoles.ShowsHeldLook(pole) ? pole.transform.Find(WoodPoles.HeldLookName) : null;
            return look ? look : pole.transform;
        }
        private static bool Fixed(ShipItem item) => item && item.sold && !item.held && item.itemRigidbodyC && (item.nailed || item.wallAttachment && item.itemRigidbodyC.attached)
            && !item.itemRigidbodyC.GetCurrentInventorySlot() && !item.itemRigidbodyC.GetCurrentBox() && !item.itemRigidbodyC.inStove;
        private static ShipItem crateWithdrawn; private static int crateWithdrawnFrame = -1;
        internal static void WithdrawnFromCrate(ShipItem pole) { crateWithdrawn = pole; crateWithdrawnFrame = Time.frameCount; }
        internal static bool Stored(ShipItem pole) => pole.itemRigidbodyC.GetCurrentInventorySlot() || pole.transform.localScale != Vector3.one
            || pole == crateWithdrawn && Time.frameCount == crateWithdrawnFrame;
        internal static bool On(ShipItem pole, ShipItem item) => pole && item && (Wood(pole) && Wood(item) ? WoodGroups.Same(pole, item) : Rules.Rides(Piece(pole), Piece(item), Rules.TouchGap));
        internal static bool Touch(ShipItem a, ShipItem b) => a && b && Rules.Touching(Piece(a), Piece(b), Rules.GroupGap);
        internal static bool Wood(ShipItem item) => WoodPoles.IsPole(item) || WoodPlanks.IsPlank(item);
        internal static Rules.RidePiece Piece(ShipItem item) => Piece(item, item.transform.position, item.transform.rotation);
        internal static Rules.RidePiece Piece(ShipItem item, Vector3 at, Quaternion turn)
        {
            var shape = WoodShape.Of(item); var box = shape != null ? shape.box : WoodCuts.Box(item);
            var p = Rules.Ride(at, turn, box.found, box.center, box.size);
            p.nailed = item.nailed;
            if (shape == null) return p;
            p.plank = shape.plank; p.pole = shape.pole;
            if (p.pole) { p.rod = true; p.length = shape.length; p.radius = p.halfSide = p.halfUp = shape.halfSide; }
            else if (p.plank) { p.rod = shape.rod; p.halfSide = shape.halfSide; p.halfUp = shape.halfUp; }
            if ((shape.cut || shape.bent) && WoodCuts.Count > 0) WoodCuts.Solid(item, ref p);
            return p;
        }
        internal static bool OnBox(ShipItem plank, ShipItem item) => plank && item && Rules.OnBoxFace(Piece(plank), Piece(item), Near);
        private static ShipItem HungOn(ShipItem hook)
        {
            if (!hook || !hook.GetComponent<ShipItemLampHook>() || !hook.itemRigidbodyC) return null;
            var joint = hook.itemRigidbodyC.GetComponent<ConfigurableJoint>(); var body = joint ? joint.connectedBody : null;
            var copy = body ? body.GetComponent<ItemRigidbody>() : null; var item = copy ? copy.GetShipItem() : null;
            var hangs = item ? item.GetComponent<HangableItem>() : null;
            return hangs && hangs.IsHanging() ? item : null;
        }
        private static bool StillHung(Thing t)
        {
            var hangs = t.item ? t.item.GetComponent<HangableItem>() : null;
            return hangs && hangs.IsHanging() && t.hook && !t.hook.held && HungOn(t.hook) == t.item;
        }

        internal static void PickedUp(ShipItem item)
        {
            Leave(item);
            if (!Wood(item) || !item.sold || !item.itemRigidbodyC || Stored(item)) return;
            var pole = item; Prune(); var boat = pole.currentActualBoat;
            var before = new List<Thing>(); var last = Of(pole); if (last != null) before.AddRange(last.things); Forget(last);
            var members = WoodGroups.Carried(pole, c => Carriable(c, boat));
            foreach (var m in members) { var own = Of(m); if (own != null) { before.AddRange(own.things); Forget(own); } }
            var carried = new List<ShipItem>(members.Count + 1) { pole }; carried.AddRange(members);
            var pieces = new List<Rules.RidePiece>(carried.Count); foreach (var c in carried) pieces.Add(Piece(c));
            var seen = new HashSet<ShipItem>(carried); var found = new List<ShipItem>(members); var loose = new List<ShipItem>();
            foreach (var t in before) if (!t.hung && t.item && !Wood(t.item) && seen.Add(t.item)) Sort(t.item, pieces, found, loose);
            foreach (var c in carried) NearThings(c, seen, pieces, found, loose);
            var took = new HashSet<ShipItem>(found); took.UnionWith(loose); took.Add(pole); int freed = 0;
            foreach (var t in before)
                if (!t.hung && t.item && t.item.itemRigidbodyC && !took.Contains(t.item)) { Leave(t.item); t.item.nailed = false; t.item.itemRigidbodyC.attached = false; freed++; }
            foreach (var c in loose) { Leave(c); c.itemRigidbodyC.attached = false; }
            foreach (var m in members) if (!m.nailed && !m.itemRigidbodyC.attached) m.itemRigidbodyC.attached = true;
            bool plank = WoodPlanks.IsPlank(pole);
            if (found.Count == 0)
            {
                if (loose.Count + freed > 0) Plugin.Log?.LogInfo((plank ? "Wood plank" : "Wood pole") + " picked up: " + (loose.Count + freed) + " thing(s) on it not locked or not in its group, let go.");
                return;
            }
            var load = new Load { pole = pole, up = Rules.GroupUp(Quaternion.Inverse(pole.transform.rotation) * (pole.currentActualBoat ? pole.currentActualBoat.up : Vector3.up), !Rules.FloatRightingOff(plank, plank && WoodPlanks.EndMode(pole))) };
            int hung = Form(load, found);
            int untied = 0;
            if (WaterEntry.Tarps.Registered) foreach (var c in found) { untied += WaterEntry.Tarps.UntieFrom(c); if (WoodPoles.IsPole(c)) WaterEntry.TarpCloth.PoleMoved(c, true); }
            Plugin.Log?.LogInfo((plank ? "Wood plank" : "Wood pole") + " picked up with " + members.Count + " piece(s) of its group and " + (found.Count - members.Count) + " locked thing(s)" + (hung > 0 ? ", " + hung + " hung on its hooks" : "") +
                (loose.Count + freed > 0 ? ", " + (loose.Count + freed) + " not locked or not in its group let go" : "") + ", reach " + WoodPoles.Format(load.reach) + (untied > 0 ? "; " + untied + " canvas tarp(s) untied" : "") + ".");
        }
        private static bool Carriable(ShipItem c, Transform boat)
        {
            var copy = c ? c.itemRigidbodyC : null;
            return copy && c.sold && !c.held && PoleBrace.Braced != c && !copy.GetCurrentInventorySlot() && !copy.GetCurrentBox() && !copy.inStove
                && c.transform.localScale == Vector3.one && c.currentActualBoat == boat;
        }
        private static void Sort(ShipItem thing, List<Rules.RidePiece> pieces, List<ShipItem> found, List<ShipItem> loose)
        {
            if (!Fixed(thing)) return;
            var p = Piece(thing);
            for (int k = 0; k < pieces.Count; k++) if (Rules.Rides(pieces[k], p, Rules.TouchGap)) { (thing.nailed ? found : loose).Add(thing); return; }
        }
        private static void NearThings(ShipItem piece, HashSet<ShipItem> seen, List<Rules.RidePiece> pieces, List<ShipItem> found, List<ShipItem> loose)
        {
            var copy = piece.itemRigidbodyC; if (!copy) return;
            var t = copy.transform; var box = WoodShape.Box(piece);
            int n = JoinOverlap(t, box);
            if (n == joinHits.Length) { joinHits = new Collider[n * 2]; n = JoinOverlap(t, box); }
            for (int i = 0; i < n; i++)
            {
                var c = joinHits[i]; if (!c) continue;
                var on = GroupBody.RiderOf(c); var other = c.GetComponentInParent<ItemRigidbody>();
                if (!on) on = other ? other.GetShipItem() : c.GetComponentInParent<ShipItem>();
                if (!on || Wood(on) || !seen.Add(on)) continue;
                Sort(on, pieces, found, loose);
            }
        }
        private static int Form(Load load, List<ShipItem> found)
        {
            var pole = load.pole; var frame = pole.transform;
            for (int i = 0; i < found.Count; i++)
            {
                var c = found[i]; Leave(c);
                load.things.Add(new Thing { item = c, at = frame.InverseTransformPoint(c.transform.position), turn = Quaternion.Inverse(frame.rotation) * c.transform.rotation });
                riding[c] = load;
            }
            int hung = 0;
            foreach (var c in found)
            {
                var lantern = HungOn(c); if (!lantern || riding.TryGetValue(lantern, out var with) && with == load) continue;
                Leave(lantern); load.things.Add(new Thing { item = lantern, hook = c, hung = true }); riding[lantern] = load; hung++;
            }
            Chain(load); loads[pole.itemRigidbodyC] = load; Hook();
            return hung;
        }

        internal const int RebuildSteps = 10;
        private static readonly Dictionary<ShipItem, Rules.GroupRecord> pending = new Dictionary<ShipItem, Rules.GroupRecord>();
        private static readonly WaitForFixedUpdate fixedStep = new WaitForFixedUpdate();
        private static bool rebuilding; private static int quiet;
        internal static int Waiting => pending.Count;
        private static int IdOf(ShipItem item) { var s = item ? item.GetComponent<SaveablePrefab>() : null; return s ? s.instanceId : 0; }
        private static bool Saved(Load load) => load != null && load.pole && load.pole.itemRigidbodyC && load.things.Count > 0 && (load.pole.held || !load.pole.nailed && !load.pole.itemRigidbodyC.attached);
        private static bool Unfixed(ShipItem item)
        {
            var copy = item ? item.itemRigidbodyC : null;
            return copy && item.sold && !item.held && !item.nailed && PoleBrace.Braced != item && !riding.ContainsKey(item) && !loads.ContainsKey(copy)
                && !copy.GetCurrentInventorySlot() && !copy.GetCurrentBox() && !copy.inStove && item.transform.localScale == Vector3.one;
        }
        internal static void WriteGroup(SaveablePrefab saveable, SavePrefabData data)
        {
            if (data.extraValue2 != 0 || data.extraValue3 != 0 || data.extraValue4 != 0) return;
            var item = saveable.GetComponent<ShipItem>(); if (!item) return;
            var record = new Rules.GroupRecord(); Transform frame = null; Thing rider = null;
            if (riding.TryGetValue(item, out var load))
            {
                if (!Saved(load)) return;
                foreach (var t in load.things) if (t.item == item && !t.hung) { rider = t; break; }
                if (rider == null) return;
                record.kind = Rules.GroupRider; record.baseId = IdOf(load.pole);
                frame = Frame(load.pole);
            }
            else if ((load = Of(item)) != null && load.pole == item)
            {
                if (!Saved(load)) return;
                record.kind = item.held ? Rules.GroupHeld : Rules.GroupBase; record.up = Rules.UpCode(load.up);
                if (item.held) frame = Frame(item);
            }
            else if (Unfixed(item) && !item.itemRigidbodyC.attached) record.kind = Rules.GroupLoose;
            else return;
            Rules.GroupWrite(record, out data.extraValue2, out data.extraValue3, out data.extraValue4);
            if (!frame) return;
            Vector3 at = rider != null ? frame.TransformPoint(rider.at) : frame.position; var turn = rider != null ? frame.rotation * rider.turn : frame.rotation;
            int parent = saveable.GetParentObject(); var holder = parent > 0 && SaveLoadManager.instance ? SaveLoadManager.instance.GetObject(parent) : null;
            if (parent > 0 && !holder) return;
            data.position = holder ? holder.transform.InverseTransformPoint(at) : at - FloatingOriginManager.instance.outCurrentOffset; data.rotation = turn;
        }
        internal static void ReadGroup(ShipItem item, SavePrefabData data)
        {
            var record = Rules.GroupRead(data.extraValue2, data.extraValue3, data.extraValue4);
            if (record.kind == Rules.GroupNone || !item) return;
            pending[item] = record; quiet = 0;
            if (!rebuilding && Plugin.Instance) { rebuilding = true; Plugin.Instance.StartCoroutine(RebuildLater()); }
        }
        private static IEnumerator RebuildLater()
        {
            while (quiet < RebuildSteps)
            {
                yield return fixedStep;
                quiet = GameState.currentlyLoading || GameState.loadingBoatLocalItems ? 0 : quiet + 1;
            }
            rebuilding = false;
            try { Rebuild(); }
            catch (Exception e) { Plugin.Log?.LogError("Wood groups not rebuilt after the load: " + e); }
        }
        private static void Rebuild()
        {
            if (pending.Count == 0) return;
            var records = new List<KeyValuePair<ShipItem, Rules.GroupRecord>>(pending); pending.Clear(); Prune();
            var byId = new Dictionary<int, ShipItem>(); var ridersOf = new Dictionary<ShipItem, List<ShipItem>>();
            foreach (var p in records) { int id = p.Key ? IdOf(p.Key) : 0; if (id > 0) byId[id] = p.Key; }
            int freed = 0, groups = 0, pieces = 0, made = 0, left = 0;
            foreach (var p in records)
            {
                var item = p.Key; var r = p.Value; if (!item) continue;
                if (r.kind == Rules.GroupLoose) { if (Unfixed(item) && item.itemRigidbodyC.attached) { item.itemRigidbodyC.attached = false; freed++; } }
                else if (r.kind == Rules.GroupRider)
                {
                    if (!byId.TryGetValue(r.baseId, out var b) || b == item) { left++; continue; }
                    if (!ridersOf.TryGetValue(b, out var list)) ridersOf[b] = list = new List<ShipItem>();
                    list.Add(item);
                }
            }
            var loose = new List<Load>(); var found = new List<List<ShipItem>>(); int held = 0;
            var none = new List<ShipItem>(); var near = new List<Rules.RidePiece>();
            foreach (var p in records)
            {
                var b = p.Key; var r = p.Value;
                if (!b || r.kind != Rules.GroupBase && r.kind != Rules.GroupHeld) continue;
                if (!ridersOf.TryGetValue(b, out var riders)) riders = none; else ridersOf.Remove(b);
                if (!Unfixed(b)) { left += riders.Count; continue; }
                var basePiece = Piece(b); float reach = 2 * basePiece.reach + .1f;
                var members = new List<ShipItem>(riders.Count); near.Clear();
                foreach (var m in riders) if (Fixed(m) && !riding.ContainsKey(m) && !loads.ContainsKey(m.itemRigidbodyC)) { var piece = Piece(m); members.Add(m); near.Add(piece); reach += 2 * piece.reach; }
                for (int i = members.Count - 1; i >= 0; i--) if ((near[i].box.c - basePiece.box.c).sqrMagnitude > reach * reach) members.RemoveAt(i);
                left += riders.Count - members.Count;
                if (r.kind == Rules.GroupHeld)
                {
                    if (members.Count == 0) continue;
                    held++; if (WoodGroups.Migrate(b, members)) made++;
                    continue;
                }
                loose.Add(new Load { pole = b, up = Rules.UpOf(r.up) }); found.Add(members);
            }
            foreach (var rest in ridersOf.Values) left += rest.Count;
            if (loose.Count > 0) JoinFaces(loose, found);
            for (int g = 0; g < loose.Count; g++)
            {
                var load = loose[g];
                if (found[g].Count > 0) { if (WoodGroups.Migrate(load.pole, found[g])) made++; Form(load, found[g]); groups++; pieces += found[g].Count; } else freed++;
                load.pole.itemRigidbodyC.attached = false;
            }
            if (freed + groups + held + left > 0)
                Plugin.Log?.LogInfo("Wood groups after the load: " + groups + " rebuilt with " + pieces + " thing(s)" + (held > 0 ? ", " + held + " held at the save left hanging for the next pick-up" : "") + (made > 0 ? ", " + made + " made groups of a save from before hand-made groups" : "") +
                    (freed > 0 ? ", " + freed + " lone plank(s) or pole(s) freed" : "") + (left > 0 ? ", " + left + " left as loaded (base missing or out of reach)" : "") + ".");
        }
        private static void JoinFaces(List<Load> loose, List<List<ShipItem>> found)
        {
            var all = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentPrefabs() : null; if (all == null) return;
            var pieces = new List<List<Rules.RidePiece>>(loose.Count);
            for (int g = 0; g < loose.Count; g++)
            {
                var w = new List<ShipItem>(found[g].Count + 1) { loose[g].pole }; w.AddRange(found[g]);
                var p = new List<Rules.RidePiece>(w.Count); foreach (var x in w) p.Add(Piece(x));
                pieces.Add(p);
            }
            var taken = new HashSet<ShipItem>();
            foreach (var s in all)
            {
                var c = s ? s.GetComponent<ShipItem>() : null; if (!Fixed(c) || Wood(c) || riding.ContainsKey(c) || !taken.Add(c)) continue;
                var item = Piece(c); bool joined = false;
                for (int g = 0; g < loose.Count && !joined; g++)
                    for (int k = 0; k < pieces[g].Count && !joined; k++)
                        if (Rules.Rides(pieces[g][k], item, Rules.TouchGap)) { found[g].Add(c); joined = true; }
            }
        }
        internal static void Dropped(ShipItem pole, Vector3 handUp)
        {
            var load = Of(pole); if (load == null) return;
            bool plank = WoodPlanks.IsPlank(pole), righted = !Rules.FloatRightingOff(plank, plank && WoodPlanks.EndMode(pole));
            load.up = Rules.DropUp(handUp, righted);
            var copy = pole.itemRigidbodyC; var f = copy ? WoodFields.Floater(copy) : null;
            if (f) { WoodFields.Righting(f) = load.up != Vector3.zero || !righted ? 0 : Rules.CrestRighting; RodHeave.Set(copy, f, load); }
            Plugin.Log?.LogInfo((plank ? "Wood plank" : "Wood pole") + " dropped with " + load.things.Count + " thing(s) on it: it floats with " + (load.up == Vector3.zero ? "its own up" : load.up.ToString("F0") + " in its frame") + " up, the side most up in the hand (" + handUp.ToString("F2") + ").");
        }
        private static Collider[] joinHits = new Collider[16];
        internal static void Joined(ShipItem item)
        {
            if (!Active || !item || Riding(item)) return;
            var copy = item.itemRigidbodyC; if (!copy || !copy.attached) return;
            var own = Of(item); var t = copy.transform; var box = WoodShape.Box(item);
            CopyPose(item, out var at, out var turn);
            int n = JoinOverlap(t, box);
            if (n == joinHits.Length) { joinHits = new Collider[n * 2]; n = JoinOverlap(t, box); }
            var piece = Piece(item, at, turn);
            Load load = null; bool wood = Wood(item);
            for (int i = 0; i < n && load == null; i++)
            {
                var c = joinHits[i]; if (!c) continue;
                var other = c.GetComponentInParent<ItemRigidbody>(); var on = GroupBody.RiderOf(c);
                if (!on) on = other ? other.GetShipItem() : c.GetComponentInParent<ShipItem>();
                if (!on || on == item || !Wood(on)) continue;
                if (!riding.TryGetValue(on, out var found) && on.itemRigidbodyC) loads.TryGetValue(on.itemRigidbodyC, out found);
                if (found == null || found == own || !found.pole || found.pole.held) continue;
                CopyPose(on, out var onAt, out var onTurn);
                var onPiece = Piece(on, onAt, onTurn);
                if (wood ? !Rules.Touching(onPiece, piece, Rules.GroupGap) : !Rules.Rides(onPiece, piece, Rules.TouchGap)) continue;
                load = found;
            }
            if (load == null) return;
            CopyPose(load.pole, out var baseAt, out var baseTurn); var back = Quaternion.Inverse(baseTurn);
            load.things.Add(new Thing { item = item, at = back * (at - baseAt), turn = back * turn });
            riding[item] = load;
            var lantern = HungOn(item);
            if (lantern && !riding.ContainsKey(lantern)) { load.things.Add(new Thing { item = lantern, hook = item, hung = true }); riding[lantern] = load; }
            int moved = own != null ? Merge(own, load, at, turn, baseAt, back) : 0;
            Chain(load);
            if (item.currentActualBoat != load.pole.currentActualBoat) Board(item, load.pole);
            Plugin.Log?.LogInfo((WoodPlanks.IsPlank(item) ? "Wood plank" : WoodPoles.IsPole(item) ? "Wood pole" : item.name) + " attached onto a loose group: it rides with it" + (wood ? " (in no hand-made group until grouped)" : "") + (moved > 0 ? ", with the " + moved + " thing(s) it carried" : "") + " (" + load.things.Count + " thing(s) on its base).");
        }
        private static int JoinOverlap(Transform t, WoodBox box) => box.found
            ? Physics.OverlapBoxNonAlloc(t.TransformPoint(box.center), box.size * .5f + new Vector3(Rules.TouchGap, Rules.TouchGap, Rules.TouchGap), joinHits, t.rotation, ~0, QueryTriggerInteraction.Collide)
            : Physics.OverlapSphereNonAlloc(t.position, 2 * Rules.TouchGap, joinHits, ~0, QueryTriggerInteraction.Collide);
        private static void CopyPose(ShipItem item, out Vector3 at, out Quaternion turn)
        {
            var copy = item.itemRigidbodyC; var t = copy ? copy.transform : item.transform; at = t.position; turn = t.rotation;
            var boat = item.currentActualBoat; var walk = item.currentWalkCol;
            if (copy && WoodFields.OnBoat(copy) && boat && walk) { at = boat.TransformPoint(walk.InverseTransformPoint(at)); turn = boat.rotation * (Quaternion.Inverse(walk.rotation) * turn); }
        }
        private static int Merge(Load own, Load into, Vector3 at, Quaternion turn, Vector3 baseAt, Quaternion back)
        {
            var carrier = own.pole; Remove(own);
            if (WoodPlanks.IsPlank(carrier)) WoodPlanks.ApplyLook(carrier);
            int moved = 0;
            foreach (var x in own.things)
            {
                if (!x.item || x.item == into.pole) continue;
                if (x.hung) { into.things.Add(x); riding[x.item] = into; moved++; continue; }
                into.things.Add(new Thing { item = x.item, at = back * (at + turn * x.at - baseAt), turn = back * (turn * x.turn) });
                riding[x.item] = into; moved++;
            }
            own.things.Clear();
            return moved;
        }
        internal static void Rechain() { foreach (var load in loads.Values.Distinct().ToList()) if (load.pole) Chain(load); }
        internal static void Rebody(ShipItem item)
        {
            var load = Of(item); if (load == null && item && riding.TryGetValue(item, out var on)) load = on;
            if (load != null && load.pole) Chain(load);
        }
        internal static void Resized(ShipItem item, Vector3 moved)
        {
            if (!item || !riding.TryGetValue(item, out var load) || !load.pole) return;
            var local = Frame(load.pole).InverseTransformVector(moved);
            foreach (var t in load.things) if (!t.hung && t.item == item) t.at += local;
            Chain(load);
        }
        private static void Body(Load load)
        {
            if (!GroupBody.Begin(load.pole)) return;
            foreach (var t in load.things) if (!t.hung && t.item) GroupBody.Add(load.pole, t.item, t.at, t.turn);
            GroupBody.Finish(load.pole);
        }
        private static void Chain(Load load)
        {
            Body(load);
            var pole = load.pole; float reach = pole ? WoodPoles.RodLength(pole) : 0, mass = pole ? pole.mass : 0;
            if (!WoodPoles.IsPole(pole)) { load.reach = reach; load.mass = mass; Steady(load); return; }
            var end = new Vector3(0, 0, -reach); float radius = WoodPoles.Diameter(pole) / 2;
            for (int n = 0; n < load.things.Count; n++)
            {
                bool more = false;
                foreach (var t in load.things)
                {
                    if (t.hung || !t.item || !WoodPoles.IsPole(t.item) || (t.turn * Vector3.forward).z < Straight) continue;
                    if (Mathf.Abs(t.at.z - end.z) > Near || new Vector2(t.at.x - end.x, t.at.y - end.y).magnitude > radius + Near) continue;
                    end = t.at + t.turn * (Vector3.back * WoodPoles.Length(t.item)); reach = -end.z; mass += t.item.mass; radius = WoodPoles.Diameter(t.item) / 2; more = true; break;
                }
                if (!more) break;
            }
            load.reach = reach; load.mass = mass; Steady(load);
        }
        internal static float GroupMass(Load load)
        {
            float mass = load.pole ? load.pole.mass : 0f;
            foreach (var t in load.things) if (!t.hung && t.item) mass += t.item.mass;
            return mass;
        }
        private static void Steady(Load load)
        {
            var pole = load.pole; var copy = pole ? pole.itemRigidbodyC : null; var body = copy ? copy.GetBody() : null;
            var f = copy ? WoodFields.Floater(copy) : null;
            bool boxed = WoodCuts.MassBox(pole, out var bc, out var bs, out var bq);
            if (!body || !f || !boxed || load.things.Count == 0) { Unsteady(load); return; }
            if (load.up != Vector3.zero) WoodFields.Righting(f) = 0;
            float mass = GroupMass(load); var com = bc * pole.mass;
            foreach (var t in load.things)
            {
                if (t.hung || !t.item) continue;
                WoodCuts.MassBox(t.item, out var c, out _, out _); com += (t.at + t.turn * c) * t.item.mass;
            }
            com = mass > 0 ? com / mass : bc;
            var sum = Rules.BoxInertia(bs, pole.mass, bq, bc - com);
            foreach (var t in load.things)
            {
                if (t.hung || !t.item) continue;
                WoodCuts.MassBox(t.item, out var c, out var s, out var q);
                sum += Rules.BoxInertia(s, t.item.mass, t.turn * q, t.at + t.turn * c - com);
            }
            body.centerOfMass = com; body.inertiaTensorRotation = Quaternion.identity; body.inertiaTensor = Rules.GroupInertia(sum, body.mass, mass);
            load.steady = true;
            RodHeave.Set(copy, f, load);
        }
        private static void Unsteady(Load load)
        {
            var copy = load.pole ? load.pole.itemRigidbodyC : null; var f = copy ? WoodFields.Floater(copy) : null;
            if (load.up != Vector3.zero && f) WoodFields.Righting(f) = Rules.CrestRighting;
            if (!load.steady) return;
            load.steady = false; var body = copy ? copy.GetBody() : null;
            if (body) { body.ResetCenterOfMass(); body.ResetInertiaTensor(); }
        }

        internal static void AfterStep(ItemRigidbody copy)
        {
            if (loads.TryGetValue(copy, out var load)) Follow(load);
        }
        private static void Follow(Load load)
        {
            var pole = load.pole; var copy = pole ? pole.itemRigidbodyC : null;
            if (!copy || copy.GetCurrentInventorySlot() || copy.inStove || copy.GetCurrentBox() && !pole.held && !copy.attached) { LetGo(load); return; }
            if (load.things.RemoveAll(t => { bool gone = !t.item || !t.item.itemRigidbodyC || t.item.held || (t.hung ? !StillHung(t) : !t.item.nailed && !t.item.itemRigidbodyC.attached); if (gone) Unride(t.item); return gone; }) > 0) Chain(load);
            if (load.things.Count == 0) { End(load); return; }
            var frame = Frame(pole); var boat = pole.currentActualBoat;
            foreach (var t in load.things)
            {
                if (!t.hung)
                {
                    var p = frame.TransformPoint(t.at); var r = frame.rotation * t.turn;
                    t.item.transform.SetPositionAndRotation(p, r);
                    if (t.item.currentActualBoat != boat) Board(t.item, pole);
                    var c = t.item.itemRigidbodyC;
                    if (WoodFields.OnBoat(c) && t.item.currentActualBoat && t.item.currentWalkCol)
                        c.transform.SetPositionAndRotation(t.item.currentWalkCol.TransformPoint(t.item.currentActualBoat.InverseTransformPoint(p)), t.item.currentWalkCol.rotation * (Quaternion.Inverse(t.item.currentActualBoat.rotation) * r));
                    else c.transform.SetPositionAndRotation(p, r);
                }
                else if (t.item.currentActualBoat != boat) Board(t.item, pole);
            }
            if (!pole.held && (pole.nailed || copy.attached)) { End(load); return; }
            if (PoleBrace.Braced == pole || !WoodPoles.IsPole(pole)) return;
            var box = WoodFields.BoxCol(copy); var body = copy.GetBody(); bool changed = false;
            if (box && Mathf.Abs(box.size.z - load.reach) > 1e-3f && !WoodShape.IsShaped(pole)) { box.size = new Vector3(box.size.x, box.size.y, load.reach); box.center = new Vector3(box.center.x, box.center.y, -load.reach / 2); changed = true; }
            if (body && Mathf.Abs(body.mass - load.mass) > 1e-3f) { body.mass = load.mass; changed = true; }
            if (changed) Steady(load);
        }
        private static void Board(ShipItem item, ShipItem pole) => ChangeShip(item, pole, "A thing on a wood pole");
        internal static void ChangeShip(ShipItem item, ShipItem carrier, string what)
        {
            var copy = item.itemRigidbodyC; bool attached = copy.attached;
            var hangs = item.GetComponent<HangableItem>(); var hook = hangs ? WoodFields.CurrentHook(hangs) : null;
            try
            {
                if (item.currentActualBoat) WoodFields.ExitBoat(item);
                var embark = carrier.currentActualBoat ? WoodFields.BoatCollider(carrier) : null;
                if (embark) WoodFields.EnterBoat(item, embark);
            }
            catch (Exception e) { Plugin.Log?.LogWarning(what + " could not change ship: " + (e.InnerException ?? e).Message); }
            copy.attached = attached;
            try { if (hook && !hangs.IsHanging()) hangs.ConnectJoint(hook); }
            catch (Exception e) { Plugin.Log?.LogWarning(what + " could not hang on its hook again: " + e.Message); }
        }
        private static bool hooked;
        internal static void Hook() { if (hooked) return; Application.onBeforeRender += Render; hooked = true; }
        private static void Render()
        {
            PoleBrace.Draw();
            foreach (var load in loads.Values)
            {
                if (!load.pole || !load.pole.held) continue;
                var frame = Frame(load.pole);
                foreach (var t in load.things) if (t.item && !t.hung) t.item.transform.SetPositionAndRotation(frame.TransformPoint(t.at), frame.rotation * t.turn);
                foreach (var t in load.things)
                {
                    var hangs = t.hung && t.item ? t.item.GetComponent<HangableItem>() : null;
                    if (hangs) try { WoodFields.HangLate(hangs); } catch (Exception) { }
                }
            }
        }

        private static void Unride(ShipItem item)
        {
            if ((object)item == null) return;
            riding.Remove(item);
            GroupBody.Show(item);
        }
        private static void Prune()
        {
            foreach (var dead in loads.Where(x => !x.Key || !x.Value.pole).Select(x => x.Value).ToList()) { Remove(dead); dead.things.Clear(); }
            foreach (var dead in riding.Keys.Where(k => !k).ToList()) riding.Remove(dead);
            GroupBody.Forget();
        }
        private static void Leave(ShipItem item)
        {
            if (!item || !riding.TryGetValue(item, out var load)) return;
            Unride(item); load.things.RemoveAll(t => t.item == item); Chain(load);
            if (load.things.Count == 0) End(load);
        }
        private static void Remove(Load load)
        {
            GroupBody.Clear(load.pole);
            Unsteady(load);
            if (load.pole && load.pole.itemRigidbodyC) loads.Remove(load.pole.itemRigidbodyC);
            foreach (var key in loads.Where(x => x.Value == load).Select(x => x.Key).ToList()) loads.Remove(key);
            if (load.pole && WoodPoles.IsPole(load.pole) && PoleBrace.Braced != load.pole) WoodPoles.SetLength(load.pole, WoodPoles.Length(load.pole));
            var copy = load.pole ? load.pole.itemRigidbodyC : null; var f = copy ? WoodFields.Floater(copy) : null; if (f) RodHeave.Set(copy, f, null);
            foreach (var t in load.things) Unride(t.item);
        }
        private static void Forget(Load load) { if (load == null) return; Remove(load); load.things.Clear(); }
        private static void End(Load load)
        {
            var nailedPoles = load.things.Where(t => !t.hung && t.item && t.item.nailed && WoodPoles.IsPole(t.item)).Select(t => t.item).ToList();
            Remove(load); load.things.Clear();
            if (WoodPlanks.IsPlank(load.pole)) WoodPlanks.ApplyLook(load.pole);
            if (WaterEntry.Tarps.Registered) foreach (var p in nailedPoles) WaterEntry.TarpCloth.PoleMoved(p, false);
        }
        private static void LetGo(Load load)
        {
            Remove(load); int n = 0;
            foreach (var t in load.things) { if (t.hung || !t.item || !t.item.itemRigidbodyC) continue; t.item.nailed = false; t.item.itemRigidbodyC.attached = false; n++; }
            load.things.Clear();
            if (n > 0) Plugin.Log?.LogInfo("A wood pole was removed or put away: " + n + " thing(s) on it let go.");
        }
        internal static void Removed(ShipItem item)
        {
            var load = Of(item); if (load != null) LetGo(load);
            Leave(item);
        }
    }
    internal static class WoodGroups
    {
        internal static string Key => Plugin.Guid + ".groups";
        private static readonly Dictionary<int, int> groupOf = new Dictionary<int, int>();
        private static readonly Dictionary<int, List<int>> members = new Dictionary<int, List<int>>();
        private static readonly Dictionary<int, ShipItem> itemOf = new Dictionary<int, ShipItem>();
        private static int next = 1, mappedFrame = -1; private static string unread;
        internal static int Count => members.Count;
        internal static int Pieces => groupOf.Count;
        internal static int Of(ShipItem item) { int id = WoodCuts.IdOf(item); return id > 0 && groupOf.TryGetValue(id, out int g) ? g : 0; }
        internal static bool Same(ShipItem a, ShipItem b) { int g = Of(a); return g != 0 && g == Of(b); }
        internal static int Size(int group) => members.TryGetValue(group, out var ids) ? ids.Count : 0;
        internal static ShipItem Find(int id)
        {
            if (itemOf.TryGetValue(id, out var item) && item && WoodCuts.IdOf(item) == id) return item;
            if (mappedFrame == Time.frameCount) return null;
            mappedFrame = Time.frameCount; itemOf.Clear();
            foreach (var p in WoodPlanks.Live) { int i = WoodCuts.IdOf(p); if (i > 0) itemOf[i] = p; }
            foreach (var p in WoodPoles.Live) { int i = WoodCuts.IdOf(p); if (i > 0) itemOf[i] = p; }
            return itemOf.TryGetValue(id, out item) && item ? item : null;
        }
        internal static void LiveMembers(int group, ShipItem except, List<ShipItem> into)
        {
            into.Clear(); if (!members.TryGetValue(group, out var ids)) return;
            for (int i = 0; i < ids.Count; i++) { var it = Find(ids[i]); if (it && it != except) into.Add(it); }
        }
        private static int NewNumber() { while (members.ContainsKey(next)) next++; return next++; }
        internal static int Make(List<ShipItem> pieces)
        {
            int g = NewNumber(); members[g] = new List<int>();
            foreach (var p in pieces) Put(p, g);
            if (members.TryGetValue(g, out var ids) && ids.Count < 2) End(g);
            return g;
        }
        internal static void Add(int group, List<ShipItem> pieces) { if (members.ContainsKey(group)) foreach (var p in pieces) Put(p, group); }
        private static void Put(ShipItem p, int g)
        {
            int id = WoodCuts.IdOf(p); if (id <= 0 || groupOf.TryGetValue(id, out int was) && was == g) return;
            Take(id); groupOf[id] = g; members[g].Add(id); itemOf[id] = p;
        }
        private static void Take(int id)
        {
            if (!groupOf.TryGetValue(id, out int g)) return;
            groupOf.Remove(id);
            if (members.TryGetValue(g, out var ids)) { ids.Remove(id); if (ids.Count < 2) End(g); }
        }
        private static void End(int g)
        {
            if (!members.TryGetValue(g, out var ids)) return;
            members.Remove(g); foreach (var id in ids) groupOf.Remove(id);
        }
        internal static string Leave(ShipItem item)
        {
            int id = WoodCuts.IdOf(item); if (id <= 0 || !groupOf.TryGetValue(id, out int g) || !members.TryGetValue(g, out var ids)) return null;
            groupOf.Remove(id); ids.Remove(id);
            var live = new List<ShipItem>(); var gone = new List<int>();
            foreach (var m in ids) { var it = Find(m); if (it) live.Add(it); else gone.Add(m); }
            var pieces = new List<Rules.RidePiece>(live.Count); foreach (var it in live) pieces.Add(PoleCarry.Piece(it));
            var parts = Rules.TouchParts(live.Count, (a, b) => Rules.Touching(pieces[a], pieces[b], Rules.GroupGap));
            parts.Sort((a, b) => b.Count.CompareTo(a.Count)); if (parts.Count == 0) parts.Add(new List<int>());
            End(g);
            int groups = 0, left = 0;
            for (int k = 0; k < parts.Count; k++)
            {
                var part = parts[k]; if (part.Count + (k == 0 ? gone.Count : 0) < 2) continue;
                int ng = k == 0 ? g : NewNumber(); var into = members[ng] = new List<int>();
                foreach (int i in part) { int pid = WoodCuts.IdOf(live[i]); groupOf[pid] = ng; into.Add(pid); }
                if (k == 0) foreach (int pid in gone) { groupOf[pid] = ng; into.Add(pid); }
                groups++; left += into.Count;
            }
            Plugin.Log?.LogInfo("Wood piece " + id + " taken out of its group: " + left + " piece(s) left in " + groups + " group(s).");
            return Rules.GroupLeft(left, groups);
        }
        internal static List<ShipItem> Carried(ShipItem pole, Func<ShipItem, bool> can)
        {
            var result = new List<ShipItem>(); int g = Of(pole); if (g == 0) return result;
            var cand = new List<ShipItem> { pole }; var drop = new List<int>();
            foreach (var id in members[g])
            {
                var it = Find(id); if (!it || it == pole) continue;
                if (can(it)) cand.Add(it); else drop.Add(id);
            }
            var pieces = new List<Rules.RidePiece>(cand.Count); foreach (var c in cand) pieces.Add(PoleCarry.Piece(c));
            var parts = Rules.TouchParts(cand.Count, (a, b) => Rules.Touching(pieces[a], pieces[b], Rules.GroupGap));
            for (int k = 0; k < parts.Count; k++)
                foreach (int i in parts[k]) { if (i == 0) continue; if (k == 0) result.Add(cand[i]); else drop.Add(WoodCuts.IdOf(cand[i])); }
            foreach (var id in drop) Take(id);
            if (drop.Count > 0) Plugin.Log?.LogInfo("Wood group picked up: " + drop.Count + " of its piece(s) no longer touching it or not where it is, taken out of the group.");
            return result;
        }
        internal static bool Migrate(ShipItem b, List<ShipItem> riders)
        {
            var wood = new List<ShipItem> { b }; foreach (var r in riders) if (PoleCarry.Wood(r)) wood.Add(r);
            if (wood.Count < 2) return false;
            foreach (var w in wood) if (Of(w) != 0) return false;
            Make(wood);
            return true;
        }
        internal static void Removed(ShipItem item)
        {
            if (groupOf.Count == 0 || !item || GameState.currentlyLoading) return;
            var save = item.GetComponent<SaveablePrefab>(); if (!save) return;
            int parent = save.GetParentObject(); if (parent == -2 || parent == -3) return;
            Take(save.instanceId);
        }
        internal static void Save()
        {
            var data = GameState.modData; if (data == null) return;
            if (Uninstall.Prepared) { data.Remove(Key); return; }
            if (members.Count == 0 && unread != null) { data[Key] = unread; return; }
            try { data[Key] = Rules.GroupsWrite(members.Values); }
            catch (Exception e) { Plugin.Log?.LogError("The wood groups could not be written; the save keeps them as last saved. " + e); }
        }
        internal static void Load()
        {
            groupOf.Clear(); members.Clear(); itemOf.Clear(); next = 1; unread = null; GroupKeys.Forget();
            var data = GameState.modData; if (data == null || !data.TryGetValue(Key, out string text)) return;
            var read = Rules.GroupsRead(text, out bool known);
            if (!known) { unread = text; Plugin.Log?.LogWarning("The wood groups were saved in a form this build can't read: planks and poles load in no group, and the save keeps the text."); return; }
            foreach (var ids in read) { int g = next++; members[g] = ids; foreach (var id in ids) groupOf[id] = g; }
            if (members.Count > 0) Plugin.Log?.LogInfo("Wood groups loaded: " + members.Count + " group(s) of " + groupOf.Count + " plank(s) and pole(s).");
        }
    }
    internal static class GroupKeys
    {
        internal static readonly List<ShipItem> Selected = new List<ShipItem>();
        internal static Func<bool> TestSelect, TestMake;
        internal static string LastNotice;
        private static Rules.KeyTap selectTap, makeTap;
        private static readonly List<ShipItem> flashed = new List<ShipItem>(), red = new List<ShipItem>();
        private static ShipItem flashFor; private static float flashNext, flashListAt, redUntil;
        private static ShipItemHammer swung; private static float swingFor, swingGiven; private static bool swinging, knocked;
        internal static bool Swinging => swinging;
        internal static bool Holding(GoPointer pointer) { var h = pointer ? pointer.GetHeldItem() as ShipItemHammer : null; return h && h.sold; }
        internal static ShipItem PieceAt(GoPointer pointer) { var p = pointer ? pointer.GetPointedAtItem() : null; return p && p.sold && PoleCarry.Wood(p) ? p : null; }
        internal static void Update(GoPointer pointer)
        {
            bool holding = Holding(pointer);
            if (swinging) SwingStep(holding && ReferenceEquals(pointer.GetHeldItem(), swung) && !GameInput.GetKey(InputName.Activate));
            if (red.Count > 0 && (!holding || Time.unscaledTime >= redUntil)) Unred();
            if (!holding) { if (Selected.Count > 0) Clear(); selectTap = default; makeTap = default; if (!ReferenceEquals(flashFor, null)) flashFor = null; return; }
            if (Selected.Count > 0) Prune();
            if (!GameState.playing || GameState.inCursorMenu) { selectTap = default; makeTap = default; return; }
            float now = Time.unscaledTime; bool spoil = GameInput.GetKey(InputName.Activate) || Input.mouseScrollDelta.y != 0;
            bool select = selectTap.Step(TestSelect != null ? TestSelect() : RodKeys.Held(RodKeys.Key.GroupSelect), spoil, now);
            bool make = makeTap.Step(TestMake != null ? TestMake() : RodKeys.Held(RodKeys.Key.MakeGroup), spoil, now);
            var piece = PieceAt(pointer);
            string notice = null;
            if (select && piece) { notice = Select(piece); SwingStart((ShipItemHammer)pointer.GetHeldItem()); }
            if (make) notice = Make(piece) ?? notice;
            if (notice != null) { if (!ReferenceEquals(LastNotice, notice)) LastNotice = notice; Notice.Show(notice); }
            Flash(piece, now);
        }
        internal static string Select(ShipItem piece)
        {
            if (WoodGroups.Of(piece) != 0) { Unselect(piece); return WoodGroups.Leave(piece); }
            if (Selected.Contains(piece)) { Unselect(piece); return Rules.GroupUnselected(Selected.Count); }
            var copy = piece.itemRigidbodyC;
            if (!copy || piece.held || PoleCarry.Stored(piece) || copy.GetCurrentBox() || copy.inStove) return Rules.GroupCantHere;
            if (!piece.nailed && !copy.attached && !PoleCarry.Riding(piece) && PoleCarry.Of(piece) == null) return Rules.GroupFixFirst;
            if (Selected.Count > 0 && Selected[0].currentActualBoat != piece.currentActualBoat) return Rules.GroupMixed;
            Selected.Add(piece); WoodFields.OverrideOutline(piece) = true;
            return Rules.GroupSelected(Selected.Count, RodKeys.MakeGroupName());
        }
        internal static string Make(ShipItem pointed)
        {
            if (Selected.Count > 0) Prune();
            if (Selected.Count == 0) return null;
            int g = pointed ? WoodGroups.Of(pointed) : 0;
            var all = new List<ShipItem>(Selected); int own = all.Count;
            if (g != 0)
            {
                if (pointed.currentActualBoat != Selected[0].currentActualBoat) return Rules.GroupMixed;
                var group = new List<ShipItem>(); WoodGroups.LiveMembers(g, null, group);
                foreach (var m in group) if (!all.Contains(m)) all.Add(m);
            }
            else if (own < 2) return Rules.GroupTooFew;
            var pieces = new List<Rules.RidePiece>(all.Count); foreach (var a in all) pieces.Add(PoleCarry.Piece(a));
            var parts = Rules.TouchParts(all.Count, (a, b) => Rules.Touching(pieces[a], pieces[b], Rules.GroupGap));
            var apart = new List<ShipItem>();
            if (parts.Count > 1)
            {
                List<int> keep = null;
                if (g == 0) foreach (var part in parts) if (keep == null || part.Count > keep.Count) keep = part;
                foreach (var part in parts)
                {
                    bool ok = g != 0 ? part.Exists(i => i >= own) : part == keep;
                    if (!ok) foreach (int i in part) if (i < own) apart.Add(all[i]);
                }
            }
            if (apart.Count > 0) { Red(apart); return Rules.GroupApart(apart.Count); }
            string done;
            if (g != 0) { WoodGroups.Add(g, Selected); done = Rules.GroupAdded(WoodGroups.Size(g)); }
            else { WoodGroups.Make(Selected); done = Rules.GroupMade(Selected.Count); }
            Plugin.Log?.LogInfo(done + ".");
            Clear();
            return done;
        }
        private static void Unselect(ShipItem p) { if (Selected.Remove(p) && p) WoodFields.OverrideOutline(p) = false; }
        internal static void Clear() { foreach (var p in Selected) if (p) WoodFields.OverrideOutline(p) = false; Selected.Clear(); }
        private static void Prune()
        {
            for (int i = Selected.Count - 1; i >= 0; i--)
            {
                var p = Selected[i];
                if (p && !p.held && p.itemRigidbodyC && !PoleCarry.Stored(p) && WoodGroups.Of(p) == 0) continue;
                if (p) WoodFields.OverrideOutline(p) = false;
                Selected.RemoveAt(i);
            }
        }
        private static void Red(List<ShipItem> pieces) { Unred(); foreach (var p in pieces) if (p) { if (p.colChecker) p.colChecker.enabled = false; p.enableRedOutline = true; red.Add(p); } redUntil = Time.unscaledTime + 2; }
        private static void Unred() { foreach (var p in red) if (p) { p.enableRedOutline = false; if (p.colChecker) p.colChecker.enabled = true; } red.Clear(); }
        private static void Flash(ShipItem piece, float now)
        {
            int g = piece ? WoodGroups.Of(piece) : 0;
            if (g == 0) { if (!ReferenceEquals(flashFor, null)) flashFor = null; return; }
            if (piece != flashFor || now >= flashListAt) { if (!ReferenceEquals(flashFor, piece)) flashFor = piece; flashListAt = now + 1; WoodGroups.LiveMembers(g, piece, flashed); flashNext = 0; }
            if (now < flashNext) return;
            flashNext = now + .25f;
            for (int i = 0; i < flashed.Count; i++) if (flashed[i]) flashed[i].FlashOutline(.35f);
        }
        private static void SwingStart(ShipItemHammer hammer)
        {
            if (swinging) SwingEnd();
            if (!ReferenceEquals(swung, hammer)) swung = hammer;
            swinging = true; knocked = false; swingFor = 0; swingGiven = 0;
        }
        private static void SwingStep(bool on)
        {
            if (!swung || !on) { SwingEnd(); return; }
            swingFor += Time.deltaTime;
            if (!knocked && swingFor >= Rules.SwingTime / 2) { knocked = true; if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchClick, 1, .7f); }
            if (swingFor >= Rules.SwingTime) { SwingEnd(); return; }
            float angle = Rules.SwingAngle(swingFor); swung.heldRotationOffset += angle - swingGiven; swingGiven = angle;
        }
        private static void SwingEnd() { if (swung) swung.heldRotationOffset -= swingGiven; swingGiven = 0; swinging = false; }
        internal static void Forget() { Clear(); Unred(); flashFor = null; flashed.Clear(); LastNotice = null; if (swinging) SwingEnd(); }
    }
    internal static class PoleGhost
    {
        internal static readonly List<KeyValuePair<ShipItem, Pose>> Shown = new List<KeyValuePair<ShipItem, Pose>>();
        internal static int ShownFrame = -1, Parts;
        private static readonly List<Renderer> renderers = new List<Renderer>();
        internal static Pose Place(PoleCarry.Load load, PoleCarry.Thing t, Pose pole) =>
            t.hung ? Hung(load, t, pole) : new Pose(pole.position + pole.rotation * t.at, pole.rotation * t.turn);
        private static Pose Hung(PoleCarry.Load load, PoleCarry.Thing t, Pose pole)
        {
            PoleCarry.Thing hook = null;
            for (int i = 0; i < load.things.Count && hook == null; i++) { var h = load.things[i]; if (h.item == t.hook && !h.hung) hook = h; }
            var hookAt = hook != null ? pole.position + pole.rotation * hook.at : pole.position;
            return new Pose(hookAt + (t.item.transform.position - t.hook.transform.position), t.item.transform.rotation);
        }
        internal static void Draw(GoPointerTargeter targeter)
        {
            if (!PoleCarry.Active || !targeter || !WoodFields.TargeterActive(targeter)) return;
            var pointer = targeter.GetComponent<GoPointer>(); var pole = pointer ? pointer.GetHeldItem() as ShipItem : null;
            var load = PoleCarry.Of(pole); if (load == null || load.things.Count == 0) return;
            var filter = pole.GetComponent<MeshFilter>(); var paint = WoodFields.TargeterMaterial(targeter);
            if (!filter || WoodFields.ActiveMesh(targeter) != filter.sharedMesh || !paint) return;
            var at = new Pose(WoodFields.ActivePos(targeter), WoodFields.ActiveRot(targeter));
            Shown.Clear(); ShownFrame = Time.frameCount; Parts = 0;
            foreach (var t in load.things)
            {
                if (!t.item || t.hung && !t.hook) continue;
                var place = Place(load, t, at); Shown.Add(new KeyValuePair<ShipItem, Pose>(t.item, place));
                var toPart = Matrix4x4.TRS(place.position, place.rotation, Vector3.one) * t.item.transform.worldToLocalMatrix;
                t.item.GetComponentsInChildren(false, renderers);
                foreach (var r in renderers)
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
                    if (!mesh) continue;
                    var m = toPart * r.transform.localToWorldMatrix;
                    for (int i = 0; i < mesh.subMeshCount; i++) Graphics.DrawMesh(mesh, m, paint, 0, null, i);
                    Parts++;
                }
            }
        }
    }
    internal static class PoleCarryStepPatch
    { internal static void Postfix(ItemRigidbody __instance) { if (PoleCarry.Active) PoleCarry.AfterStep(__instance); } }
    [HarmonyPatch(typeof(ShipItem), "ExtraFixedUpdate")] internal static class PoleCarryBoardPatch
    { static bool Prefix(ShipItem __instance) => !(PoleCarry.Active && PoleCarry.Riding(__instance)); }

    internal static class WoodPallets
    {
        internal const int PalletIndex = 645;
        internal const string RopesName = Plugin.Namespace + " pallet ropes";
        internal static GameObject Template; internal static Material Wood;
        internal static Mesh FullMesh, HalfMesh;
        internal static bool Registered => Template;
        internal static readonly HashSet<ShipItem> Live = new HashSet<ShipItem>();
        internal static bool IsPallet(ShipItem item) => Registered && WoodPlanks.Index(item) == PalletIndex;
        internal static bool IsHalf(ShipItem item) => IsPallet(item) && Rules.IsHalfMark(item.health);
        internal static void ApplyHalf(ShipItem pallet)
        {
            if (!IsPallet(pallet) || !FullMesh || !HalfMesh) return;
            bool half = IsHalf(pallet); var mesh = half ? HalfMesh : FullMesh;
            var filter = pallet.GetComponent<MeshFilter>(); if (filter && filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            var box = pallet.GetComponent<BoxCollider>(); if (box) { box.size = mesh.bounds.size; box.center = mesh.bounds.center; }
            var body = pallet.itemRigidbodyC; var copy = body ? WoodFields.BoxCol(body) : null;
            if (copy) { copy.size = mesh.bounds.size; copy.center = mesh.bounds.center; }
            pallet.mass = half ? Rules.HalfMass : Rules.PalletMass; pallet.value = half ? Rules.HalfValue : Rules.PalletValue; WoodPlanks.Float(pallet);
            pallet.name = half ? "half pallet" : "wood pallet";
            if (body && body.GetBody()) body.UpdateMass();
        }
        internal static void SetHalf(ShipItem pallet) { if (!IsPallet(pallet)) return; pallet.health = Rules.HalfMark; ApplyHalf(pallet); }

        internal static void Register(PrefabsDirectory directory)
        {
            if (Registered || !directory || directory.directory == null) return;
            var dir = directory.directory;
            if (dir.Length > PalletIndex && dir[PalletIndex]) { Plugin.Log?.LogError("Prefab slot 645 is used by another mod; wood pallets are disabled."); return; }
            if (dir.Length <= WoodPlanks.LumberIndex || !dir[WoodPlanks.LumberIndex]) { Plugin.Log?.LogError("Lumber prefab missing; wood pallets are disabled."); return; }
            try
            {
                var holder = new GameObject(Plugin.Namespace + " pallet template"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
                var wood = dir[WoodPlanks.LumberIndex].GetComponent<MeshRenderer>().sharedMaterial;
                var paint = new Material(wood) { name = wood.name + " (pallet)" };
                if (paint.HasProperty("_Color")) { var c = wood.color; float k = Rules.PalletShade; paint.color = new Color(c.r * k, c.g * k, c.b * k, c.a); }
                var mesh = ObjMesh.Load(Plugin.Namespace + ".Data.wood_pallet.obj", "wood pallet");
                HalfMesh = ObjMesh.Load(Plugin.Namespace + ".Data.wood_pallet_half.obj", "half pallet"); FullMesh = mesh;
                var o = WoodPlanks.Template(dir[WoodPlanks.LumberIndex], holder.transform, "645 wood pallet", mesh, paint, PalletIndex, "wood pallet", Rules.PalletValue, Rules.PalletMass, true);
                UnityEngine.Object.DestroyImmediate(o.GetComponent<Good>());
                o.AddComponent<PalletMark>();
                var ropes = new GameObject(RopesName); ropes.transform.SetParent(o.transform, false);
                ropes.AddComponent<MeshFilter>(); ropes.AddComponent<MeshRenderer>().sharedMaterial = wood; ropes.SetActive(false);
                Wood = wood;
                if (dir.Length <= PalletIndex) { var resized = new GameObject[PalletIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[PalletIndex] = o; Template = o;
                Plugin.Log?.LogInfo("Registered wood pallet (645).");
            }
            catch (Exception e) { Template = null; Plugin.Log?.LogError("Wood pallet registration failed; wood pallets are disabled. " + e); }
        }

        internal static Rules.PalletLoad LoadOf(ShipItem item)
        {
            if (!item || !item.big || IsPallet(item)) return Rules.PalletLoad.None;
            var good = item.GetComponent<Good>(); return good ? Rules.LoadOf(good.sizeDescription) : Rules.PalletLoad.None;
        }
        private static readonly Dictionary<int, Bounds> drawn = new Dictionary<int, Bounds>();
        private static Bounds Drawn(ShipItem item)
        {
            int index = WoodPlanks.Index(item);
            if (drawn.TryGetValue(index, out var cached)) return cached;
            var source = PrefabsDirectory.instance && index >= 0 && index < PrefabsDirectory.instance.directory.Length && PrefabsDirectory.instance.directory[index] ? PrefabsDirectory.instance.directory[index] : item.gameObject;
            var inv = source.transform.worldToLocalMatrix; bool any = false; var b = new Bounds();
            foreach (var mf in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !mf.GetComponent<MeshRenderer>()) continue;
                var mb = mf.sharedMesh.bounds; var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            drawn[index] = b;
            return b;
        }
        internal static Pose SlotPose(ShipItem item, Rules.PalletLoad load, int slot, bool half)
        {
            var s = Drawn(item); var (zTo, yTo) = Rules.LoadAxes(s.size, Rules.LoadSize(load, half));
            Vector3 Axis(int k) => k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward;
            var turn = Quaternion.LookRotation(Axis(zTo), Axis(yTo));
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var c = turn * (s.center + Vector3.Scale(s.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c);
            }
            var bottomMid = new Vector3((lo.x + hi.x) / 2, lo.y, (lo.z + hi.z) / 2);
            return new Pose(Rules.LoadSlots(load, half)[slot] + new Vector3(0, Rules.PalletHeight, 0) - bottomMid, turn);
        }
        internal static Pose World(ShipItem pallet, Pose local) => new Pose(pallet.transform.TransformPoint(local.position), pallet.transform.rotation * local.rotation);
        internal static List<(ShipItem crate, Rules.PalletLoad load, int slot)> Loaded(ShipItem pallet, bool any = false, float within = SlotMatch)
        {
            var found = new List<(ShipItem, Rules.PalletLoad, int)>();
            if (!pallet || !pallet.itemRigidbodyC) return found;
            var all = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentPrefabs() : null; if (all == null) return found;
            var at = pallet.transform.position;
            foreach (var p in all)
            {
                if (!p || (p.transform.position - at).sqrMagnitude > 4) continue;
                var crate = p.GetComponent<ShipItem>();
                if (!crate || crate == pallet || crate.held || !crate.itemRigidbodyC || !any && !crate.nailed && !crate.itemRigidbodyC.attached) continue;
                var load = LoadOf(crate); if (load == Rules.PalletLoad.None) continue;
                int slot = SlotOf(pallet, crate, load, within); if (slot >= 0) found.Add((crate, load, slot));
            }
            return found;
        }
        internal const float SlotMatch = .02f, PickupMatch = .1f;
        internal static int SlotOf(ShipItem pallet, ShipItem crate, Rules.PalletLoad load, float within = SlotMatch)
        {
            var local = pallet.transform.InverseTransformPoint(crate.transform.position); bool half = IsHalf(pallet);
            for (int k = 0; k < Rules.LoadSlots(load, half).Length; k++) if ((SlotPose(crate, load, k, half).position - local).magnitude < within) return k;
            return -1;
        }
        internal const float Reach = 2.55f;
        internal static ShipItem Aimed(ShipItem held, out int slot)
        {
            slot = -1; var pointer = held ? held.held : null; if (!pointer || !held.sold) return null;
            var load = LoadOf(held); if (load == Rules.PalletLoad.None) return null;
            var eye = new Ray(pointer.transform.position, pointer.transform.forward);
            ShipItem best = null; float near = Reach;
            foreach (var p in Live)
            {
                if (!Holds(p)) continue;
                var box = p.GetComponent<BoxCollider>(); if (!box) continue;
                float room = Rules.LoadSize(Rules.PalletLoad.LargeCrate).y;
                var centre = box.center + new Vector3(0, room / 2, 0); var half = box.size / 2 + new Vector3(0, room / 2, 0);
                if (Enter(p.transform, centre, half, eye, near, out float at)) { best = p; near = at; }
            }
            if (!best) return null;
            var loaded = Loaded(best);
            if (loaded.Count > 0 && loaded[0].load != load) return null;
            for (int k = 0; k < Rules.LoadSlots(load, IsHalf(best)).Length; k++) if (!loaded.Any(x => x.slot == k)) { slot = k; return best; }
            return null;
        }
        private static bool Enter(Transform t, Vector3 centre, Vector3 half, Ray eye, float reach, out float at)
        {
            Vector3 o = t.InverseTransformPoint(eye.origin) - centre, d = t.InverseTransformDirection(eye.direction);
            float enter = 0, leave = reach; at = 0;
            for (int k = 0; k < 3; k++)
            {
                if (Mathf.Abs(d[k]) < 1e-6f) { if (Mathf.Abs(o[k]) > half[k]) return false; continue; }
                float a = (-half[k] - o[k]) / d[k], b = (half[k] - o[k]) / d[k];
                if (a > b) { var x = a; a = b; b = x; }
                enter = Mathf.Max(enter, a); leave = Mathf.Min(leave, b);
                if (enter > leave) return false;
            }
            at = enter; return true;
        }

        internal static bool Snap(ShipItem crate, GoPointer pointer)
        {
            if (!crate || !pointer || crate.held != pointer || !GameState.playing) return false;
            var pallet = Aimed(crate, out int slot); if (!pallet) return false;
            var pose = World(pallet, SlotPose(crate, LoadOf(crate), slot, IsHalf(pallet)));
            crate.OnDrop(); pointer.DropItem();
            if (crate.currentActualBoat != pallet.currentActualBoat)
            {
                try
                {
                    if (crate.currentActualBoat) WoodFields.ExitBoat(crate);
                    var embark = pallet.currentActualBoat ? WoodFields.BoatCollider(pallet) : null;
                    if (embark) WoodFields.EnterBoat(crate, embark);
                }
                catch (Exception e) { Plugin.Log?.LogWarning("Wood pallet: " + crate.name + " could not change boat: " + (e.InnerException ?? e).Message); }
            }
            if (crate.itemRigidbodyC) crate.itemRigidbodyC.attached = true;
            Place(crate, pose);
            var mark = pallet.GetComponent<PalletMark>(); if (mark) Remember(mark.SnappedCrates, crate);
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, .6f);
            Plugin.Log?.LogInfo("Wood pallet: " + crate.name + " put in slot " + slot + " (" + LoadOf(crate) + ").");
            return true;
        }
        internal static bool StandsOnPallet(ShipItem item)
        {
            var body = item && item.itemRigidbodyC ? item.itemRigidbodyC.transform : null;
            if (!body || IsPallet(item) || !Physics.Raycast(body.position, Vector3.down, out var hit, 4f, -1)) return false;
            var under = hit.collider.GetComponentInParent<ShipItem>(); if (!under) { var copy = hit.collider.GetComponentInParent<ItemRigidbody>(); under = copy ? copy.GetShipItem() : null; }
            return IsPallet(under);
        }
        internal static bool Snapped(ShipItem crate) => crate && crate.sold && !crate.held && crate.itemRigidbodyC && crate.itemRigidbodyC.attached &&
            LoadOf(crate) != Rules.PalletLoad.None && OnPallet(crate);
        internal static bool Holds(ShipItem pallet) => pallet && pallet.sold && !pallet.held &&
            Rules.PalletHolds(pallet.nailed, pallet.itemRigidbodyC && pallet.GetCurrentInventorySlot() == -1, Settings.PalletNailToSnap?.Value ?? true);
        internal static bool Rides(ShipItem crate) => Rules.RidesPallet(crate.nailed, Settings.CargoNailToMove?.Value ?? true);
        internal static void Rehold(ShipItem pallet)
        {
            if (!Holds(pallet)) return;
            int n = 0;
            foreach (var (crate, _, _) in Loaded(pallet, true))
                if (crate.itemRigidbodyC && !crate.itemRigidbodyC.attached) { crate.itemRigidbodyC.attached = true; n++; }
            if (n > 0) Plugin.Log?.LogInfo("Wood pallet: " + n + " crate(s) held in their slots again.");
        }
        internal static void Place(ShipItem item, Pose pose)
        {
            item.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var body = item.itemRigidbodyC; if (!body) return;
            if (item.currentActualBoat && item.currentWalkCol) body.ForceRigidbodyToWalkCol();
            else body.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var rb = body.GetBody(); if (!rb) return;
            rb.position = body.transform.position; rb.rotation = body.transform.rotation;
            if (!rb.isKinematic) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        }
        internal static ShipItem GhostPallet; internal static int GhostSlot = -1, GhostFrame = -1;
        private static readonly List<MeshRenderer> ghostRenderers = new List<MeshRenderer>();
        internal static void Ghost(GoPointer pointer)
        {
            var crate = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (!crate || LoadOf(crate) == Rules.PalletLoad.None) return;
            var pallet = Aimed(crate, out int slot); if (!pallet) return;
            var targeter = pointer.GetTargeter(); var paint = targeter ? WoodFields.TargeterMaterial(targeter) : null; if (!paint) return;
            var pose = World(pallet, SlotPose(crate, LoadOf(crate), slot, IsHalf(pallet)));
            var toSlot = Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one) * crate.transform.worldToLocalMatrix;
            crate.GetComponentsInChildren(false, ghostRenderers);
            foreach (var r in ghostRenderers)
            {
                var mesh = r.enabled && r.gameObject.activeInHierarchy ? r.GetComponent<MeshFilter>()?.sharedMesh : null; if (!mesh) continue;
                var m = toSlot * r.transform.localToWorldMatrix;
                for (int i = 0; i < mesh.subMeshCount; i++) Graphics.DrawMesh(mesh, m, paint, 0, null, i);
            }
            if (!ReferenceEquals(GhostPallet, pallet)) GhostPallet = pallet; GhostSlot = slot; GhostFrame = Time.frameCount;
        }
        internal static bool OnPallet(ShipItem crate)
        {
            var load = LoadOf(crate);
            foreach (var p in Live) if (Holds(p) && (p.transform.position - crate.transform.position).sqrMagnitude < 4 && SlotOf(p, crate, load) >= 0) return true;
            return false;
        }

        private static readonly Dictionary<(Rules.PalletLoad, bool), Mesh> ropeMeshes = new Dictionary<(Rules.PalletLoad, bool), Mesh>();
        internal static Rules.PalletLoad RopedLoad(ShipItem pallet) => RopedLoad(pallet, Loaded(pallet));
        internal static Rules.PalletLoad RopedLoad(ShipItem pallet, List<(ShipItem crate, Rules.PalletLoad load, int slot)> loaded)
        {
            if (loaded.Count == 0) return Rules.PalletLoad.None;
            var load = loaded[0].load;
            return Rules.Roped(Rules.LoadSlots(load, IsHalf(pallet)).Length, loaded.Select(x => x.slot).Distinct().Count(), loaded.Count(x => x.crate.nailed)) ? load : Rules.PalletLoad.None;
        }
        internal static Mesh RopeMesh(Rules.PalletLoad load, bool half = false)
        {
            if (ropeMeshes.TryGetValue((load, half), out var cached)) return cached;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); float r = Rules.RopeHalf;
            foreach (var loop in Rules.RopeLoops(load, half))
                for (int i = 0; i < loop.Length; i++)
                {
                    Vector3 a = loop[i], b = loop[(i + 1) % loop.Length], d = (b - a).normalized;
                    a -= d * r; b += d * r;
                    var side = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.forward : Vector3.up).normalized; var up = Vector3.Cross(side, d);
                    foreach (var (u, w) in new[] { (side, up), (up, -side), (-side, -up), (-up, side) })
                    {
                        int s = v.Count;
                        v.Add(a + (u + w) * r); v.Add(a + (u - w) * r); v.Add(b + (u - w) * r); v.Add(b + (u + w) * r);
                        for (int k = 0; k < 4; k++) n.Add(u);
                        t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                    }
                    foreach (var (end, normal) in new[] { (a, -d), (b, d) })
                    {
                        int s = v.Count;
                        foreach (var (p, q) in new[] { (1, 1), (1, -1), (-1, -1), (-1, 1) }) { v.Add(end + (side * p + up * q) * r); n.Add(normal); }
                        if (normal == d) t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); else t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                    }
                }
            var m = new Mesh { name = (half ? "half pallet ropes " : "wood pallet ropes ") + load };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, Enumerable.Repeat(new Vector2(.01f, .01f), v.Count).ToList()); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return ropeMeshes[(load, half)] = m;
        }
        internal static void ShowRopes(ShipItem pallet, Rules.PalletLoad load)
        {
            var ropes = pallet ? pallet.transform.Find(RopesName) : null; if (!ropes) return;
            bool on = load != Rules.PalletLoad.None;
            if (on) { var f = ropes.GetComponent<MeshFilter>(); var mesh = RopeMesh(load, IsHalf(pallet)); if (f.sharedMesh != mesh) f.sharedMesh = mesh; }
            if (ropes.gameObject.activeSelf != on) ropes.gameObject.SetActive(on);
        }

        internal sealed class Rider { internal ShipItem crate; internal Vector3 at; internal Quaternion turn; }
        private static readonly Dictionary<ShipItem, List<Rider>> carried = new Dictionary<ShipItem, List<Rider>>();
        private static readonly HashSet<ShipItem> riders = new HashSet<ShipItem>();
        internal static bool Carrying => carried.Count > 0;
        internal static bool Riding(ShipItem crate) => crate && riders.Contains(crate);
        internal static List<Rider> Riders(ShipItem pallet) => pallet && carried.TryGetValue(pallet, out var list) ? list : null;
        internal static void PickedUp(ShipItem item)
        {
            if (!IsPallet(item)) { TakenOff(item); return; }
            if (!item.sold || !item.itemRigidbodyC) return;
            End(item);
            var list = new List<Rider>(); int dropped = 0;
            foreach (var (crate, load, slot) in Loaded(item, false, PickupMatch))
            {
                if (!Rides(crate)) { crate.itemRigidbodyC.attached = false; dropped++; continue; }
                var pose = SlotPose(crate, load, slot, IsHalf(item));
                list.Add(new Rider { crate = crate, at = pose.position, turn = pose.rotation });
                riders.Add(crate);
            }
            var mark = item.GetComponent<PalletMark>(); if (mark) dropped += LetGo(item, mark.SnappedCrates);
            if (list.Count > 0) { carried[item] = list; Body(item, list); Hook(); }
            if (list.Count + dropped > 0) Plugin.Log?.LogInfo("Wood pallet picked up with " + list.Count + " crate(s)" + (dropped > 0 ? "; " + dropped + " not nailed let go" : "") + ".");
        }
        internal static int LetGo(ShipItem pallet, List<ShipItem> snapped)
        {
            if (!(Settings.CargoNailToMove?.Value ?? true)) { snapped.Clear(); return 0; }
            int n = 0;
            for (int i = snapped.Count - 1; i >= 0; i--)
            {
                var crate = snapped[i]; var body = crate ? crate.itemRigidbodyC : null;
                bool mine = body && SlotOf(pallet, crate, LoadOf(crate), PickupMatch) >= 0;
                if (body && Rules.PalletLetsGo(body.attached, crate.held, mine || OnPallet(crate), crate.nailed, true)) { body.attached = false; n++; }
                if (!mine || !body.attached || crate.held || crate.nailed) snapped.RemoveAt(i);
            }
            return n;
        }
        internal static void Remember(List<ShipItem> snapped, ShipItem crate)
        {
            if ((Settings.CargoNailToMove?.Value ?? true) && crate && !crate.nailed && !crate.held && crate.itemRigidbodyC && crate.itemRigidbodyC.attached && !snapped.Contains(crate)) snapped.Add(crate);
        }
        internal static int Moved(ShipItem pallet, List<ShipItem> snapped, List<(ShipItem crate, Rules.PalletLoad load, int slot)> loaded)
        {
            int n = LetGo(pallet, snapped);
            foreach (var x in loaded) Remember(snapped, x.crate);
            if (n > 0) Plugin.Log?.LogInfo("Wood pallet moved: " + n + " crate(s) not nailed let go.");
            return n;
        }
        internal static void TakenOff(ShipItem item)
        {
            var body = item ? item.itemRigidbodyC : null;
            if (!body || !body.attached || item.wallAttachment || body.inStove || LoadOf(item) == Rules.PalletLoad.None) return;
            body.attached = false;
            Plugin.Log?.LogInfo("Wood pallet: " + item.name + " taken off its slot.");
        }
        internal static void AfterStep(ItemRigidbody copy)
        {
            var pallet = copy.GetShipItem(); if (pallet && carried.ContainsKey(pallet)) Follow(pallet);
        }
        private static void Follow(ShipItem pallet)
        {
            var list = carried[pallet];
            int left = list.RemoveAll(r =>
            {
                bool gone = !r.crate || !r.crate.itemRigidbodyC || r.crate.held || !Rides(r.crate); if (!gone) return false;
                if (r.crate && r.crate.itemRigidbodyC && !r.crate.held) r.crate.itemRigidbodyC.attached = false;
                Unride(r); return true;
            });
            if (list.Count == 0) { End(pallet); return; }
            if (left > 0) Body(pallet, list);
            var frame = pallet.transform; var boat = pallet.currentActualBoat;
            foreach (var r in list)
            {
                var p = frame.TransformPoint(r.at); var q = frame.rotation * r.turn;
                r.crate.transform.SetPositionAndRotation(p, q);
                if (r.crate.currentActualBoat != boat) Board(r.crate, pallet);
                var c = r.crate.itemRigidbodyC;
                if (WoodFields.OnBoat(c) && r.crate.currentActualBoat && r.crate.currentWalkCol)
                    c.transform.SetPositionAndRotation(r.crate.currentWalkCol.TransformPoint(r.crate.currentActualBoat.InverseTransformPoint(p)), r.crate.currentWalkCol.rotation * (Quaternion.Inverse(r.crate.currentActualBoat.rotation) * q));
                else c.transform.SetPositionAndRotation(p, q);
            }
            if (!pallet.held && pallet.nailed) End(pallet);
        }
        private static void Board(ShipItem crate, ShipItem pallet) => PoleCarry.ChangeShip(crate, pallet, "Wood pallet: " + crate.name);
        private static void Body(ShipItem pallet, List<Rider> list)
        {
            if (!GroupBody.Begin(pallet)) return;
            foreach (var r in list) if (r.crate) GroupBody.Add(pallet, r.crate, r.at, r.turn);
            GroupBody.Finish(pallet);
        }
        private static bool hooked;
        private static void Hook() { if (hooked) return; Application.onBeforeRender += Render; hooked = true; }
        private static void Render()
        {
            foreach (var pair in carried)
            {
                if (!pair.Key || !pair.Key.held) continue;
                var frame = pair.Key.transform;
                foreach (var r in pair.Value) if (r.crate) r.crate.transform.SetPositionAndRotation(frame.TransformPoint(r.at), frame.rotation * r.turn);
            }
        }
        private static void Unride(Rider r)
        {
            if (r == null || (object)r.crate == null) return;
            var crate = r.crate;
            riders.Remove(crate);
            GroupBody.Show(crate);
        }
        private static void End(ShipItem pallet)
        {
            if (!carried.TryGetValue(pallet, out var list)) return;
            GroupBody.Clear(pallet);
            foreach (var r in list) Unride(r);
            carried.Remove(pallet);
        }
        internal static void Removed(ShipItem item)
        {
            if (IsPallet(item))
            {
                if (carried.TryGetValue(item, out var list)) foreach (var r in list) if (r.crate) { r.crate.nailed = false; if (r.crate.itemRigidbodyC) r.crate.itemRigidbodyC.attached = false; }
                End(item);
                if (item.itemRigidbodyC) foreach (var (crate, _, _) in Loaded(item)) if (!crate.nailed && crate.itemRigidbodyC) crate.itemRigidbodyC.attached = false;
                return;
            }
            if (!riders.Contains(item)) return;
            foreach (var pair in carried) if (pair.Value.RemoveAll(r => { if (r.crate != item) return false; Unride(r); return true; }) > 0) Body(pair.Key, pair.Value);
        }
    }
    internal sealed class PalletMark : MonoBehaviour
    {
        private ShipItem item; private float next;
        internal readonly List<ShipItem> SnappedCrates = new List<ShipItem>();
        void OnEnable() { item = GetComponent<ShipItem>(); if (item) WoodPallets.Live.Add(item); }
        void OnDisable() { if (item) WoodPallets.Live.Remove(item); }
        private static readonly WaitForFixedUpdate fixedStep = new WaitForFixedUpdate();
        System.Collections.IEnumerator Start()
        {
            for (int i = 0; i < 30; i++) yield return fixedStep;
            if (item && item.sold) WoodPallets.Rehold(item);
        }
        void Update()
        {
            if (!item || !item.sold || Time.time < next) return;
            next = Time.time + .5f;
            var loaded = WoodPallets.Loaded(item);
            WoodPallets.Moved(item, SnappedCrates, loaded);
            WoodPallets.ShowRopes(item, WoodPallets.RopedLoad(item, loaded));
        }
    }
    [HarmonyPatch(typeof(ShipItemCrate), "OnAltActivate", new[] { typeof(GoPointer) })] internal static class PalletCrateSnapPatch
    { static bool Prefix(ShipItemCrate __instance, GoPointer activatingPointer) => !(WoodPallets.Registered && WoodPallets.Snap(__instance, activatingPointer)); }
    internal static class PalletItemSnapPatch
    { internal static void Postfix(GoPointerButton __instance, GoPointer activatingPointer) { if (WoodPallets.Registered && __instance is ShipItem item && !(item is ShipItemCrate)) WoodPallets.Snap(item, activatingPointer); } }
    internal static class PalletPointerPatch
    { internal static void Postfix(GoPointer __instance) { if (WoodPallets.Registered) WoodPallets.Ghost(__instance); PlankCut.Tint(__instance); } }
    [HarmonyPatch(typeof(ShipItemHammer), "RaycastHitsFloor")] internal static class PalletNailPatch
    {
        static void Postfix(ShipItem item, ref bool __result)
        {
            if (!WoodPallets.Registered || !item) return;
            if (__result) { if (!WoodPallets.Snapped(item) && WoodPallets.StandsOnPallet(item)) __result = false; return; }
            if (WoodPallets.Snapped(item)) { __result = true; return; }
            if (!WoodPallets.IsPallet(item) || !item.itemRigidbodyC) return;
            var body = item.itemRigidbodyC.transform;
            if (!Physics.Raycast(body.position + body.up * .1f, Vector3.down, out var hit, 4f, -1)) return;
            __result = hit.collider.gameObject.layer == 8 || !hit.collider.GetComponent<ShipItem>();
        }
    }
    internal static class PalletPickupPatch
    { internal static void Prefix(ShipItem __instance) { if (WoodPallets.Registered) WoodPallets.PickedUp(__instance); } }
    internal static class PalletCarryStepPatch
    { internal static void Postfix(ItemRigidbody __instance) { if (WoodPallets.Carrying) WoodPallets.AfterStep(__instance); } }
    [HarmonyPatch(typeof(ShipItem), "ExtraFixedUpdate")] internal static class PalletRiderBoardPatch
    { static bool Prefix(ShipItem __instance) => !(WoodPallets.Carrying && WoodPallets.Riding(__instance)); }
    internal static class PalletRemovePatch
    { internal static void Prefix(ShipItem __instance, bool __runOriginal) { if (__runOriginal && WoodPallets.Registered) WoodPallets.Removed(__instance); } }

    internal static class PalletCut
    {
        internal const string NailedNotice = "Un-nail the pallet before cutting it", LoadedNotice = "Take the cargo off the pallet before cutting it", MovingNotice = "Item is moving.";
        internal static bool Cuttable(ShipItem item) => WoodPallets.IsPallet(item) && item.sold && !item.held && item.GetCurrentInventorySlot() == -1
            && (!WoodPallets.IsHalf(item) || WoodPlanks.Registered);
        internal static bool Hatchet(ShipItem held) => held is ShipItemAxe && held.sold;
        internal static string BlockReason(ShipItem pallet) => pallet.nailed ? NailedNotice : WoodPallets.Loaded(pallet).Count > 0 ? LoadedNotice : null;
        private sealed class Pending { internal ShipItem old; internal List<ShipItem> pieces; internal Transform boat; internal Collider embark; }
        private static Pending pending;
        internal static ShipItem LastCut; internal static List<ShipItem> LastPieces;
        internal static readonly AccessTools.FieldRef<ShipItemAxe, ShipItem> Chopped = WoodFields.Chopped;
        internal static void Begin(ShipItemAxe axe)
        {
            if (!axe || !axe.sold || !axe.held || !GameState.playing) return;
            var pallet = axe.held.GetPointedAtItem(); if (!Cuttable(pallet)) return;
            string reason = BlockReason(pallet); if (reason != null) { Notice.Show(reason); return; }
            Chopped(axe) = pallet;
        }
        internal static bool Moving(ShipItem item)
        {
            var rigid = item.GetItemRigidbody(); var body = rigid ? rigid.GetBody() : null;
            return body && body.velocity != Vector3.zero;
        }
        internal static void Cut(ShipItem pallet)
        {
            pending = null;
            if (!GameState.playing || !Cuttable(pallet)) return;
            string reason = BlockReason(pallet); if (reason != null) { Notice.Show(reason); return; }
            UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, .25f);
            bool half = WoodPallets.IsHalf(pallet);
            var boat = pallet.currentActualBoat; Collider embark = null;
            if (boat && WoodFields.BoatCollider != null) embark = WoodFields.BoatCollider(pallet);
            var holder = pallet.transform.parent ? pallet.transform.parent : FloatingOriginManager.instance ? FloatingOriginManager.instance.transform : null;
            var poses = half ? PlankPoses(pallet) : HalfPoses(pallet);
            WoodPlanks.Retire(pallet);
            var pieces = new List<ShipItem>(poses.Count);
            foreach (var (pose, look) in poses)
            {
                var o = UnityEngine.Object.Instantiate(half ? WoodPlanks.PlankTemplate : WoodPallets.Template, pose.position, pose.rotation, holder);
                var piece = o.GetComponent<ShipItem>(); piece.sold = true; piece.amount = 0;
                if (half) { PlankLooks.TakeConfig(piece); WoodPlanks.SetLook(piece, look); } else WoodPallets.SetHalf(piece);
                o.GetComponent<SaveablePrefab>().RegisterToSave(); pieces.Add(piece);
            }
            pending = new Pending { old = pallet, pieces = pieces, boat = boat, embark = embark };
            LastCut = pallet; LastPieces = pieces;
            Plugin.Log?.LogInfo((half ? "Half pallet cut into " + pieces.Count + " wood planks" : "Wood pallet cut into two half pallets") + (boat ? " aboard." : "."));
        }
        internal static void Finish()
        {
            var p = pending; pending = null; if (p == null) return;
            if (p.boat && p.embark && Plugin.Instance)
            {
                var onBoat = p.pieces.Select(x => x ? new Pose(p.boat.InverseTransformPoint(x.transform.position), Quaternion.Inverse(p.boat.rotation) * x.transform.rotation) : default).ToList();
                Plugin.Instance.StartCoroutine(WoodPlanks.Board(p.old, p.pieces, onBoat, p.boat, p.embark));
            }
            else if (p.old) p.old.DestroyItem();
        }
        internal static List<(Pose pose, int look)> HalfPoses(ShipItem pallet)
        {
            var t = pallet.transform; var list = new List<(Pose, int)>();
            foreach (int side in new[] { -1, 1 })
                list.Add((new Pose(t.TransformPoint(new Vector3(0, 0, side * (Rules.HalfDepth / 2 + .005f))), t.rotation * (side < 0 ? Quaternion.identity : Quaternion.Euler(0, 180, 0))), 0));
            return list;
        }
        internal static List<(Pose pose, int look)> PlankPoses(ShipItem half)
        {
            var t = half.transform; var list = new List<(Pose, int)>();
            var turn = t.rotation * Quaternion.LookRotation(Vector3.down, Vector3.forward);
            for (int k = 0; k < Rules.HalfPlanks; k++)
            {
                var c = WoodPlanks.PlankMeshes != null ? WoodPlanks.PlankMeshes[k].bounds.center : Vector3.zero;
                var at = t.TransformPoint(new Vector3(0, .002f, (k - (Rules.HalfPlanks - 1) / 2f) * .155f));
                list.Add((new Pose(at - turn * new Vector3(c.x, c.y, 0), turn), k));
            }
            return list;
        }
    }
    [HarmonyPatch(typeof(ShipItemAxe), "AllowOnItemClick")] internal static class PalletHatchetPointPatch
    {
        static void Postfix(ShipItemAxe __instance, GoPointerButton lookedAtButton, ref bool __result)
        { if (!__result && __instance.sold && (WoodPallets.Registered && PalletCut.Cuttable(lookedAtButton as ShipItem) || PlankCut.Cuttable(lookedAtButton as ShipItem))) __result = true; }
    }
    [HarmonyPatch(typeof(ShipItemAxe), "OnAltActivate", new Type[0])] internal static class PalletHatchetStartPatch
    {
        static void Postfix(ShipItemAxe __instance) { if (WoodPallets.Registered) PalletCut.Begin(__instance); PlankCut.Begin(__instance); }
    }
    [HarmonyPatch(typeof(ShipItemAxe), "ChopItem")] internal static class PalletHatchetCutPatch
    {
        static bool Prefix(ShipItem item)
        {
            if (item && (WoodPlanks.IsPlank(item) || WoodPoles.IsPole(item)))
            {
                if (!PlankCut.Cuttable(item)) return false;
                if (PalletCut.Moving(item)) { PlankCut.LastRefusal = PalletCut.MovingNotice; Notice.Show(PalletCut.MovingNotice); } else PlankCut.Cut(item);
                return false;
            }
            if (!WoodPallets.Registered || !WoodPallets.IsPallet(item) || PalletCut.Moving(item)) return true;
            PalletCut.Cut(item); return false;
        }
        [HarmonyPriority(Priority.Last)] static void Finalizer() => PalletCut.Finish();
    }

    internal static class RodHints
    {
        private static LookUI owner; private static TextMesh[] boxes; private static string[] boxKeys; private static Vector3 lastLine, lineStep;
        internal static TextMesh[] Boxes => boxes;
        internal static string BraceKey() => RodKeys.BraceName();
        private static int shownState = -1, shownStamp = -1; private static string shownBack, shownText; private static List<(string key, string what)> shownLines;
        internal static void Show(LookUI ui, PickupableItem item)
        {
            var held = item as ShipItem;
            if (!global::Settings.controlsTextEnabled || !held || !held.sold || held.nailed || !(WoodPoles.IsPole(held) || WoodPlanks.IsPlank(held))) return;
            bool pole = WoodPoles.IsPole(held), punting = pole && ReferenceEquals(PoleBrace.Punting, held), end = WoodPlanks.EndMode(held), cut = WoodShape.IsCut(held), sizeFixed = cut || PoleCarry.Carries(held);
            bool snaps = (pole || end) && !punting && !ReferenceEquals(PoleBrace.Braced, held);
            int state = (pole ? 1 : 0) | (punting ? 2 : 0) | (end ? 4 : 0) | (sizeFixed ? 8 : 0) | (snaps ? 16 : 0) | (cut ? 32 : 0), stamp = RodKeys.Stamp();
            var back = punting ? RodKeys.PuntBackName() : null;
            if (state != shownState || stamp != shownStamp || !ReferenceEquals(back, shownBack))
            {
                shownState = state; shownStamp = stamp; shownBack = back;
                shownLines = punting ? Rules.PuntHintLines(RodKeys.PuntForwardName, back, RodKeys.PuntName())
                    : Rules.RodHintLines(pole, end, sizeFixed, BraceKey(), RodKeys.LengthPair(pole), RodKeys.WidthPair(pole), RodKeys.ThickPair(), RodKeys.PuntName(), snaps ? RodKeys.SnapName() : null, cut && !pole);
                shownText = string.Join("\n", shownLines.Select(l => l.what));
            }
            var text = WoodFields.ControlsText(ui); if (!text || !Make(ui)) return;
            text.text = shownText;
            var lines = shownLines;
            for (int i = 0; i < boxes.Length; i++)
            {
                bool on = i < lines.Count; if (on) Key(i, lines[i].key);
                if (on) boxes[i].transform.localPosition = lastLine - lineStep * (lines.Count - 1 - i);
                if (boxes[i].gameObject.activeSelf != on) boxes[i].gameObject.SetActive(on);
            }
        }
        private static ShipItem fixedFor; private static float fixedUntil; private static bool fixedOn;
        private static int groupState = -1, groupStamp = -1, groupCount, groupLines; private static string groupGame, groupText; private static List<(string key, string what)> groupHints;
        private static bool ShowGroup(LookUI ui, GoPointerButton button)
        {
            var piece = button as ShipItem;
            if (!global::Settings.controlsTextEnabled || !piece || !piece.sold || !PoleCarry.Wood(piece) || !GroupKeys.Holding(WoodFields.LookPointer(ui))) return false;
            var text = WoodFields.ControlsText(ui); if (!text || !Make(ui)) return true;
            bool grouped = WoodGroups.Of(piece) != 0, selected = GroupKeys.Selected.Contains(piece); int count = GroupKeys.Selected.Count;
            int state = (grouped ? 1 : 0) | (selected ? 2 : 0) | (count << 2), keys = RodKeys.Stamp(); string game = text.text;
            if (state != groupState || keys != groupStamp || groupHints == null || !string.Equals(game, groupGame, StringComparison.Ordinal))
            {
                groupState = state; groupStamp = keys; groupGame = game;
                groupHints = Rules.GroupHintLines(RodKeys.GroupSelectName(), RodKeys.MakeGroupName(), grouped, selected, count, grouped);
                var lines = Rules.PointedControlLines(game, groupHints, out groupCount);
                groupText = string.Join("\n", lines); groupLines = lines.Count;
            }
            text.text = groupText;
            for (int i = 0; i < boxes.Length; i++)
            {
                bool on = i < groupCount; if (on) Key(i, groupHints[i].key);
                if (on) boxes[i].transform.localPosition = lastLine - lineStep * (groupLines - 1 - i);
                if (boxes[i].gameObject.activeSelf != on) boxes[i].gameObject.SetActive(on);
            }
            covered = groupCount > 0 && TakesLeft(game) ? 1 : 0;
            return true;
        }
        internal static void ShowPointed(LookUI ui, GoPointerButton button)
        {
            if (ShowGroup(ui, button)) return;
            var rod = button as ShipItem;
            if (!global::Settings.controlsTextEnabled || !rod) return;
            if (WoodBends.Making(rod)) { ShowBend(ui); return; }
            if (rod != WoodPoles.Pointed(WoodFields.LookPointer(ui))) return;
            if (rod != fixedFor || Time.unscaledTime >= fixedUntil) { fixedFor = rod; fixedUntil = Time.unscaledTime + 1; fixedOn = PoleCarry.ThingsOn(rod); }
            if (fixedOn) return;
            bool pole = WoodPoles.IsPole(rod), cut = WoodShape.IsCut(rod), bends = WoodBends.Bendable(rod);
            if (cut && !bends) return;
            var text = WoodFields.ControlsText(ui); if (!text || !Make(ui)) return;
            string game = text.text, bendKey = RodKeys.ThrowName(); int keys = RodKeys.Stamp();
            if (pole != pointedPole || cut != pointedCut || bends != pointedBends || keys != pointedStamp || !ReferenceEquals(bendKey, pointedBendKey) || pointedSizes == null || !string.Equals(game, pointedGame, StringComparison.Ordinal))
            {
                pointedPole = pole; pointedCut = cut; pointedBends = bends; pointedStamp = keys; pointedBendKey = bendKey; pointedGame = game;
                pointedSizes = cut ? new List<(string key, string what)>() : Rules.RodSizeLines(pole, RodKeys.LengthPair(pole), RodKeys.WidthPair(pole), RodKeys.ThickPair());
                if (bends) pointedSizes.Add((bendKey, "bend"));
                var lines = Rules.PointedControlLines(game, pointedSizes, out pointedCount);
                pointedText = string.Join("\n", lines); pointedLines = lines.Count;
            }
            text.text = pointedText;
            for (int i = 0; i < boxes.Length; i++)
            {
                bool on = i < pointedCount; if (on) Key(i, pointedSizes[i].key);
                if (on) boxes[i].transform.localPosition = lastLine - lineStep * (pointedLines - 1 - i);
                if (boxes[i].gameObject.activeSelf != on) boxes[i].gameObject.SetActive(on);
            }
            covered = pointedCount > 0 && TakesLeft(game) ? 1 : 0;
        }
        private static bool pointedPole, pointedCut, pointedBends; private static int pointedStamp = -1, pointedCount, pointedLines; private static string pointedGame, pointedText, pointedBendKey;
        private static List<(string key, string what)> pointedSizes, bendLines; private static string bendText;
        private static void ShowBend(LookUI ui)
        {
            var text = WoodFields.ControlsText(ui); if (!text || !Make(ui)) return;
            var lines = WoodBends.Lines();
            if (!ReferenceEquals(lines, bendLines)) { bendLines = lines; bendText = string.Join("\n", lines.Select(l => l.what)); }
            var l0 = WoodFields.TextLicon(ui); var r0 = WoodFields.TextRIcon(ui);
            if (l0 && l0.gameObject.activeSelf) l0.gameObject.SetActive(false);
            if (r0 && r0.gameObject.activeSelf) r0.gameObject.SetActive(false);
            if (!string.Equals(text.text, bendText, StringComparison.Ordinal)) text.text = bendText;
            for (int i = 0; i < boxes.Length; i++)
            {
                bool on = i < lines.Count; if (on) Key(i, lines[i].key);
                if (on) boxes[i].transform.localPosition = lastLine - lineStep * (lines.Count - 1 - i);
                if (boxes[i].gameObject.activeSelf != on) boxes[i].gameObject.SetActive(on);
            }
            covered = 2;
        }
        internal const string NudgeGuid = "com.dizzy.sailwind.nudge";
        private static int covered;
        private static bool TakesLeft(string game) => game != null && game.Length > 0 && game[0] == '\n' && game.IndexOf('\n', 1) < 0;
        internal static void Guard(LookUI ui)
        {
            if (covered == 0 || ui != owner) return;
            var l = WoodFields.TextLicon(ui); if (l && l.gameObject.activeSelf) l.gameObject.SetActive(false);
            if (covered < 2) return;
            var r = WoodFields.TextRIcon(ui); if (r && r.gameObject.activeSelf) r.gameObject.SetActive(false);
        }
        internal static void Hide(LookUI ui)
        {
            if (ui != owner || boxes == null) return;
            covered = 0;
            foreach (var b in boxes) if (b && b.gameObject.activeSelf) b.gameObject.SetActive(false);
        }
        private static void Key(int i, string key) { if (boxKeys[i] != key) { boxKeys[i] = key; boxes[i].text = key; } }
        private static bool Alive() { for (int i = 0; i < boxes.Length; i++) if (!boxes[i]) return false; return true; }
        private static bool Make(LookUI ui)
        {
            if (owner == ui && boxes != null && Alive()) return true;
            var l = WoodFields.TextLicon(ui); var r = WoodFields.TextRIcon(ui); if (!l || !r) return false;
            lastLine = r.transform.localPosition; lineStep = r.transform.localPosition - l.transform.localPosition;
            var mouse = WoodFields.MouseRIcon(ui); string mousePath = mouse && mouse.transform != r.transform && mouse.transform.IsChildOf(r.transform) ? PathIn(r.transform, mouse.transform) : null;
            boxes = new TextMesh[5]; boxKeys = new string[5];
            for (int i = 0; i < boxes.Length; i++)
            {
                var o = UnityEngine.Object.Instantiate(r.gameObject, r.transform.parent, false); o.name = "EconomyOverhaul key box " + i;
                o.transform.localRotation = r.transform.localRotation; o.transform.localScale = r.transform.localScale;
                var m = mousePath != null ? o.transform.Find(mousePath) : null; if (m && m.GetComponent<Renderer>()) m.GetComponent<Renderer>().enabled = false;
                o.SetActive(false); boxes[i] = o.GetComponent<TextMesh>();
            }
            owner = ui;
            return true;
        }
        private static string PathIn(Transform root, Transform t) { var parts = new List<string>(); for (var x = t; x && x != root; x = x.parent) parts.Insert(0, x.name); return string.Join("/", parts); }
    }
    [HarmonyPatch(typeof(LookUI), "ShowHoldText")] internal static class RodHintShowPatch
    { static void Postfix(LookUI __instance, PickupableItem item) { if (WoodPoles.Registered) RodHints.Show(__instance, item); } }
    [HarmonyPatch(typeof(LookUI), "HideIcons")] internal static class RodHintHidePatch
    { static void Postfix(LookUI __instance) => RodHints.Hide(__instance); }
    internal static class RodPointedHintPatch
    { internal static void Postfix(LookUI __instance, GoPointerButton button) { if (WoodPoles.Registered) RodHints.ShowPointed(__instance, button); } }
    internal static class RodHintIconGuardPatch
    { internal static void Postfix(LookUI __instance) => RodHints.Guard(__instance); }
    [HarmonyPatch(typeof(LookUI), "SetAltIcons")] internal static class RodHintAltIconsPatch
    { [HarmonyPriority(Priority.Last), HarmonyAfter(RodHints.NudgeGuid)] static void Postfix(LookUI __instance) => RodHints.Guard(__instance); }

    internal static class WoodVendors
    {
        internal enum Layout { Rows, Apart }
        internal sealed class Place
        {
            internal string port, keeper; internal int scene; internal Layout layout;
            internal bool shared;
            internal Vector3 block; internal float blockYaw;
            internal Vector3 vendor; internal float vendorYaw;
            internal Vector3 planks; internal float planksYaw;
            internal Vector3 poles; internal float polesYaw;
        }
        internal static readonly Place[] Places = {
            new Place { port = "Gold Rock City", scene = 1, keeper = "shipyardkeeper (11)", layout = Layout.Rows, block = new Vector3(1561.023f, 5.496f, -322.986f), blockYaw = 56.90f, vendor = new Vector3(1564.179f, 5.492f, -324.767f), vendorYaw = 56.9f },
            new Place { port = "Dragon Cliffs", scene = 9, keeper = "shipyardkeeper", layout = Layout.Rows, block = new Vector3(-157.266f, 1.534f, -547.594f), blockYaw = 337.07f, vendor = new Vector3(-156.391f, 1.557f, -546.527f), vendorYaw = 313.7f },
            new Place { port = "Fort Aestrin", scene = 15, keeper = "shopkeeper (shipyard)", layout = Layout.Apart, block = new Vector3(12.435f, 2.305f, 85.557f), blockYaw = 25.05f, planks = new Vector3(12.871f, 2.264f, 86.492f), planksYaw = 25.05f, poles = new Vector3(13.184f, 2.264f, 87.156f), polesYaw = 25.05f, vendor = new Vector3(10.156f, 2.263f, 87.797f), vendorYaw = 38.2f },
            new Place { port = "Kicia Bay", scene = 27, keeper = "shipyardkeeper (12)", layout = Layout.Apart, shared = true, block = new Vector3(-27.633f, 1.324f, 106.543f), blockYaw = 293.65f, poles = new Vector3(-29.547f, 1.360f, 112.627f), polesYaw = 24.02f },
        };
        internal const string VendorName = Plugin.Namespace + " wood vendor", AreaName = Plugin.Namespace + " wood stock", SlotName = Plugin.Namespace + " wood stock item";
        internal const string KiciaStall = "shop area (15)";

        internal static void Build(ShopArea any)
        {
            if (!any || Uninstall.Prepared || !WoodPallets.Registered || !WoodPlanks.Registered || !WoodPoles.BundleTemplate) return;
            var scene = any.gameObject.scene; var place = Places.FirstOrDefault(p => p.scene == scene.buildIndex); if (place == null) return;
            var keeper = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == place.keeper && t.parent && t.parent.GetComponent<IslandSceneryScene>());
            var root = keeper ? keeper.parent : null;
            if (!root || root.Find(AreaName)) return;
            Quaternion Yaw(float y) => root.rotation * Quaternion.Euler(0, y, 0);
            var groups = new List<(string what, Pose at)>();
            if (place.layout == Layout.Apart)
            {
                groups.Add(("stack", new Pose(root.TransformPoint(place.block), Yaw(place.blockYaw))));
                if (!place.shared) groups.Add(("planks", new Pose(root.TransformPoint(place.planks), Yaw(place.planksYaw))));
                groups.Add(("poles", new Pose(root.TransformPoint(place.poles), Yaw(place.polesYaw))));
            }
            else
            {
                var b = new Pose(root.TransformPoint(place.block), Yaw(place.blockYaw));
                Pose At(Vector3 local) => new Pose(b.position + b.rotation * local, b.rotation);
                groups.Add(("stack", At(new Vector3(0, 0, .64f)))); groups.Add(("planks", At(new Vector3(0, 0, Rules.PlankRowsZ)))); groups.Add(("poles", At(new Vector3(0, 0, Rules.PoleRowsZ))));
            }
            int poles = Rules.PoleBundlesAt(place.shared), poleCols = Rules.PoleColumnsAt(place.shared), poleLayers = poles / poleCols;
            var areaObject = new GameObject(AreaName); areaObject.transform.SetParent(root, false); WoodPlanks.ScaleOne(areaObject.transform);
            areaObject.transform.SetPositionAndRotation(groups[0].at.position, groups[0].at.rotation);
            foreach (var g in groups)
            {
                var box = new GameObject(AreaName + " " + g.what) { layer = 2 }; box.transform.SetParent(areaObject.transform, false);
                box.transform.SetPositionAndRotation(g.at.position, g.at.rotation);
                var c = box.AddComponent<BoxCollider>(); c.isTrigger = true;
                var size = g.what == "stack" ? new Vector3(Rules.PalletWidth, Rules.VendorPallets * Rules.PalletStep, Rules.PalletDepth) : g.what == "planks" ? new Vector3(1.75f, Rules.VendorPlankBundles / 2 * Rules.PlankBundleStep, 2 * Rules.PlankBundleAcross) : new Vector3(2f, poleLayers * Rules.PoleBundleStep, poleCols * Rules.PoleBundleStep);
                c.size = size + new Vector3(.3f, .3f, .3f); c.center = new Vector3(0, size.y / 2, 0);
            }
            var area = areaObject.AddComponent<ShopArea>();
            if (area.itemsForSale == null) area.itemsForSale = new List<ShipItem>();
            if (place.shared) areaObject.AddComponent<SharedKeeper>().source = root.GetComponentsInChildren<ShopArea>(true).FirstOrDefault(a => a.name == KiciaStall);
            else
            {
                var source = root.GetComponentsInChildren<Shopkeeper>(true).Where(s => s.transform != keeper && s.transform.parent == root && !s.name.ToLowerInvariant().Contains("shipyard") && !s.name.StartsWith(VendorName))
                    .OrderBy(s => (s.transform.position - keeper.position).sqrMagnitude).FirstOrDefault();
                if (!source) { Plugin.Log?.LogWarning("Wood vendor at " + place.port + ": no shopkeeper to copy; the stock is not sold there."); UnityEngine.Object.Destroy(areaObject); return; }
                var vendor = UnityEngine.Object.Instantiate(source.gameObject, root).GetComponent<Shopkeeper>(); vendor.name = VendorName;
                vendor.transform.SetPositionAndRotation(root.TransformPoint(place.vendor), Yaw(place.vendorYaw));
                vendor.RegisterShop(area); WoodFields.Keeper(area) = vendor;
            }
            foreach (var g in groups)
                if (g.what == "stack") for (int i = 0; i < Rules.VendorPallets; i++) Slot(root, WoodPallets.Template, new Pose(g.at.position + g.at.rotation * new Vector3(0, i * Rules.PalletStep, 0), g.at.rotation));
                else if (g.what == "planks")
                {
                    var rot = g.at.rotation * Quaternion.LookRotation(Vector3.up, Vector3.right);
                    var mesh = WoodPlanks.StockMesh; float half = mesh.bounds.size.z / 2;
                    for (int j = 0; j < Rules.VendorPlankBundles / 2; j++) for (int i = 0; i < 2; i++)
                        Slot(root, WoodPlanks.BundleTemplate, new Pose(g.at.position + g.at.rotation * new Vector3(0, half + j * Rules.PlankBundleStep, (i - .5f) * Rules.PlankBundleAcross) - rot * mesh.bounds.center, rot));
                }
                else
                {
                    var rot = g.at.rotation * Quaternion.LookRotation(Vector3.right, Vector3.up);
                    var mesh = WoodPoles.BundleMesh(); float half = mesh.bounds.size.y / 2;
                    for (int j = 0; j < poleLayers; j++) for (int i = 0; i < poleCols; i++)
                        Slot(root, WoodPoles.BundleTemplate, new Pose(g.at.position + g.at.rotation * new Vector3(0, half + j * Rules.PoleBundleStep, (i - (poleCols - 1) / 2f) * Rules.PoleBundleStep) - rot * mesh.bounds.center, rot));
                }
            Plugin.Log?.LogInfo("Wood vendor at " + place.port + ": " + Rules.VendorPallets + " pallets, " + (place.shared ? "the stall's own plank bundles, " : Rules.VendorPlankBundles + " plank bundles, ") + poles + " pole bundles" + (place.shared ? " (the furniture stall's keeper)." : "."));
        }
        private static void Slot(Transform root, GameObject prefab, Pose at)
        {
            var slot = new GameObject(SlotName); slot.transform.SetParent(root, false); WoodPlanks.ScaleOne(slot.transform); slot.transform.SetPositionAndRotation(at.position, at.rotation);
            var spawner = slot.AddComponent<ShopItemSpawner>(); spawner.itemPrefab = prefab; spawner.availableAtNight = false; spawner.priceMult = 1;
        }
    }
    internal sealed class SharedKeeper : MonoBehaviour
    {
        internal ShopArea source;
        void Update()
        {
            var area = GetComponent<ShopArea>(); if (!area || !source || area.GetShopkeeper()) return;
            var keeper = source.GetShopkeeper(); if (keeper) WoodFields.Keeper(area) = keeper;
        }
    }
}
