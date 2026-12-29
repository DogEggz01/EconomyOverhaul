using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public const double TraderShow = 3000, TraderHide = 3200, TraderNear = 1000;
        public static bool[] PickDrawn(IList<double> distance, IList<bool> drawn, IList<bool> inSight, int pool)
        {
            int n = distance.Count, drawnIn = 0, drawnAll = 0; var keep = new bool[n];
            for (int i = 0; i < n; i++) { if (!drawn[i]) continue; drawnAll++; if (inSight[i]) { keep[i] = true; drawnIn++; } }
            int slots = Math.Max(0, pool - drawnIn), free = Math.Max(0, pool - drawnAll);
            foreach (int i in Enumerable.Range(0, n).Where(i => !(drawn[i] && inSight[i])).OrderBy(i => distance[i]).ThenBy(i => i))
            {
                if (slots == 0) break;
                if (drawn[i]) { keep[i] = true; slots--; }
                else if (free > 0) { keep[i] = true; slots--; free--; }
                else if (!inSight[i]) { keep[i] = true; slots--; }
            }
            return keep;
        }
        public static int TraderPool(string key)
        {
            if (key == null) return 0;
            if (key.StartsWith(StockKey)) { int.TryParse(key.Substring(StockKey.Length), out int hull); return HullData.Pool(hull); }
            return Content.PlanPool(key);
        }
        public const int FleetEmblemSide = 512;
        public const float FleetEmblemWait = 10f;
        public const float PennantAside = 3f, PennantUnder = 3f;
        public static bool PennantReplaced(Vector3 masthead, Vector3 pennant)
        {
            float x = pennant.x - masthead.x, z = pennant.z - masthead.z;
            return x * x + z * z <= PennantAside * PennantAside && masthead.y - pennant.y <= PennantUnder;
        }
        public static Dictionary<string, string> SavedEmblems(string saved, int ship)
        {
            var found = new Dictionary<string, string>(); string own = ship.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":";
            foreach (var e in (saved ?? "").Split(';'))
            {
                int at = e.IndexOf('=');
                if (at > own.Length && at < e.Length - 1 && e.StartsWith(own, StringComparison.Ordinal)) found[e.Substring(own.Length, at - own.Length)] = e.Substring(at + 1);
            }
            return found;
        }
        public static string EmblemLines(string rig, Func<int, int, int, int, string> of)
        {
            if (string.IsNullOrEmpty(rig) || rig.IndexOf("\nemblem ", StringComparison.Ordinal) >= 0) return rig;
            var text = new System.Text.StringBuilder(); var onMast = new Dictionary<int, int>(); var ofKind = new Dictionary<string, int>(); var lines = rig.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) text.Append('\n');
                text.Append(lines[i]);
                var f = lines[i].Split(' ');
                if (f[0] != "sail" || f.Length < 9 || !int.TryParse(f[1], out int prefab) || !int.TryParse(f[2], out int mast)) continue;
                string kind = mast + ":" + prefab; onMast.TryGetValue(mast, out int k); ofKind.TryGetValue(kind, out int n); onMast[mast] = k + 1; ofKind[kind] = n + 1;
                string state = of(mast, k, prefab, n);
                if (!string.IsNullOrEmpty(state) && state.IndexOf('\n') < 0) text.Append("\nemblem ").Append(state);
            }
            return text.ToString();
        }
        public const string StockKey = "stock-";
        public const int LaneLimit = 16;
        public static string TraderKey(string plan, int hull) => plan ?? StockKey + hull;
        public static int TraderLantern(int hull) => HullData.LanternItem(hull);
        public static int TraderLantern(string plan, int hull) { int own = TraderRigs.Lantern(plan); return own >= 0 ? own : TraderLantern(hull); }
        public static IEnumerable<int> TraderLanterns() => HullData.Hulls.Select(TraderLantern).Concat(TraderRigs.Lanterns()).Distinct();
        public const int OutfitAlAnkh = 0, OutfitEmerald = 1, OutfitAestrin = 2, OutfitLagoon = 3, OutfitSenna = 4, OutfitGeneric = 5;
        public static readonly string[] OutfitNames = TraderTables.LookStyles;
        public static int OutfitKind(string material)
        {
            if (material == null) return -1;
            bool Has(string s) => material.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
            return Has("AlAnkh") ? OutfitAlAnkh : Has("East Swamp") ? OutfitLagoon : Has("East") ? OutfitEmerald : Has("Medi") ? OutfitAestrin : Has("Senna") ? OutfitSenna : Has("Generic") ? OutfitGeneric : -1;
        }
        public static int OutfitKind(IEnumerable<string> partMaterials)
        {
            var counts = new int[6];
            foreach (var m in partMaterials) { int k = OutfitKind(m); if (k >= 0) counts[k]++; }
            int best = -1; for (int k = 0; k < counts.Length; k++) if (counts[k] > 0 && (best < 0 || counts[k] > counts[best])) best = k;
            return best;
        }
        public static int HelmsmanStyle(string group, int home, bool ffl)
        {
            var d = TraderEntry.FleetDefinitions.Look(group, home, ffl);
            return d == null ? -1 : Array.IndexOf(OutfitNames, d.OutfitName);
        }
        public static string EvenRows(string line, Func<string, float> width)
        {
            var words = line.Split(' ');
            if (words.Length < 2) return line;
            string best = line; float bestWidth = float.MaxValue;
            for (int k = 1; k < words.Length; k++)
            {
                string a = string.Join(" ", words, 0, k), b = string.Join(" ", words, k, words.Length - k);
                float w = Math.Max(width(a), width(b));
                if (w < bestWidth) { bestWidth = w; best = a + "\n" + b; }
            }
            return best;
        }
        public static int PickLine(int count, int last, double roll)
        {
            if (count <= 0) return -1;
            if (count == 1 || last < 0 || last >= count) return Math.Max(0, Math.Min(count - 1, (int)(roll * count)));
            int k = Math.Max(0, Math.Min(count - 2, (int)(roll * (count - 1))));
            return k >= last ? k + 1 : k;
        }
        public static int PickOutfit(int style, IList<int> kinds, ICollection<int> worn, double roll)
        {
            var all = Enumerable.Range(0, kinds.Count).ToList();
            List<int> Free(Func<int, bool> fits) => all.Where(i => fits(i) && !worn.Contains(i)).ToList();
            var pool = style >= 0 ? Free(i => kinds[i] == style) : new List<int>();
            if (pool.Count == 0 && style >= 0) pool = Free(i => kinds[i] == OutfitGeneric);
            if (pool.Count == 0) pool = Free(i => true);
            if (pool.Count == 0) pool = all;
            if (pool.Count == 0) return -1;
            return pool[Math.Max(0, Math.Min(pool.Count - 1, (int)(roll * pool.Count)))];
        }
        public const int LookFirst = 100000000;
        public static int LookCode(int row) => row < 0 ? 0 : LookFirst + row;
        public static int LookRow(int look) => look >= LookFirst ? look - LookFirst : -1;
        public static int PickLook(IList<int> options, ICollection<int> worn, double roll, Func<int, int> rank)
        {
            if (options == null || options.Count == 0) return 0;
            var free = options.Where(o => !worn.Contains(o)).ToList(); if (free.Count == 0) free = options.ToList();
            int first = free.Min(rank); var pool = free.Where(o => rank(o) == first).ToList();
            return pool[Math.Max(0, Math.Min(pool.Count - 1, (int)(roll * pool.Count)))];
        }
        public static readonly string[] RegionNames = Content.Lanes();
        public static string TraderPlan(string group, int home, bool ffl, int place)
        {
            var d = TraderEntry.FleetDefinitions.Look(group, home, ffl);
            if (d == null || d.Plans.Length == 0) return null;
            if (d.Plans.Length == 1) return d.Plans[0];
            return place >= 0 && place < d.Plans.Length ? d.Plans[place] : null;
        }
        public const double StormRainBorder = .33;
        public static bool InStormRain(double distance, double radius, double range, double border = StormRainBorder) => distance <= radius + border * Math.Max(0, range);
        public static double TiltEase(int hullClass, bool held) => !held ? .25 : hullClass == 0 ? 1 : hullClass == 1 ? 1.5 : 2;
        public static double HeightEase(bool held) => held ? 1 : 0;
        public const double CargoSinkEase = 10;
        public static double CargoSink(double mass, double forceMultiplier) =>
            mass > 0 && forceMultiplier > 0 ? mass / (1000 * forceMultiplier) : 0;
        public static bool WaitHeld(bool waitingInPort, bool atItsPlace) => waitingInPort && !atItsPlace;
        public const double TrimMost = 80;
        public static double TrimOut(double awa, double sheetedIn) => Clamp(Math.Abs(awa) / 2, sheetedIn, TrimMost);
        public static bool JunkSquare(int prefab) => prefab >= 27 && prefab <= 29 || prefab >= 100 && prefab <= 103;
        public const double PushLeast = .3;
        public static double PushShare(double attack) => Math.Max(PushLeast, Math.Sin(Clamp(attack, -90, 90) * Math.PI / 180));
        public const double TrimHold = 7, GooseOn = 170, GooseOff = 165;
        public static bool GooseTurns(bool on, double awa) => on ? Math.Abs(awa) < GooseOff : Math.Abs(awa) >= GooseOn;
        public static bool GooseHeld(bool on, double awa, double heldFor, bool atSea) => atSea && (GooseTurns(on, awa) && heldFor >= TrimHold ? !on : on);
        public static int GooseSide(int order, int side) => order % 2 == 0 ? side : -side;
        public const double BraceMost = 70, SquareSetAt = 36, SquareFurlUnder = 33;
        public const double AllSquareBraceMost = 80;
        public static double SquareBraceMost(bool allSquare) => allSquare ? AllSquareBraceMost : BraceMost;
        public static double SquareBrace(double awa, bool allSquare = false) => Clamp(106 - Math.Abs(awa), 0, SquareBraceMost(allSquare));
        public static double SquareAttack(double awa, double brace) => Math.Abs(awa) + brace - 90;
        public static bool SquareTurns(bool set, double awa) => set ? Math.Abs(awa) < SquareFurlUnder : Math.Abs(awa) >= SquareSetAt;
        public static bool SquareSet(bool set, double awa, double heldFor, bool atSea) => atSea && (SquareTurns(set, awa) && heldFor >= TrimHold ? !set : set);
        public static bool SquareAtApproach(double awa) => Math.Abs(awa) >= SquareSetAt;
        public static bool SquareSet(bool set, double awa, double heldFor, bool atSea, bool allSquare) => allSquare || SquareSet(set, awa, heldFor, atSea);
        public static bool AllSquare(IEnumerable<int> kinds) => kinds.Any() && kinds.All(k => k == 3);
        public static bool SquaresKept(IEnumerable<int> kinds) => kinds.Contains(3) && !kinds.Contains(2);
        public static bool SailsOut(bool allSquare, bool underWay, bool berthed) => underWay || allSquare && !berthed;
        public static bool FleetSailRefused(string sailName) => sailName != null && sailName.StartsWith("Fisherman's ", StringComparison.Ordinal);
        public const string FleetSailRefusal = "Fisherman's sails can't\njoin the trade fleet.";
        public const double SidePastBy = 5;
        public static bool SidePast(int side, double wind, double line) { double onItsSide = -side * wind; return side != 0 && onItsSide >= line + SidePastBy && onItsSide <= 180 - SidePastBy; }
        public static int SailSideHeld(int side, double wind, double line, double heldFor) => SidePast(side, wind, line) && heldFor >= TrimHold ? -side : side;
        public static int Leeward(double wind) => wind >= 0 ? 1 : -1;
        public const double TraderWindLow = 7, TraderWindHigh = 21, TraderStrengthLow = .75, TraderStrengthHigh = 1.25;
        private static readonly double[] TraderCourseFactor = { 1.10, 1.20, 1.00, .86, .80 };
        public static double TraderStrength(double strength) =>
            TraderStrengthLow + (TraderStrengthHigh - TraderStrengthLow) * Clamp((strength - TraderWindLow) / (TraderWindHigh - TraderWindLow), 0, 1);
        public static double TraderCourse(double courseCos)
        {
            double angle = Math.Acos(Clamp(courseCos, -1, 1)) * 180 / Math.PI;
            int i = Math.Min((int)(angle / 45), TraderCourseFactor.Length - 2);
            return TraderCourseFactor[i] + (TraderCourseFactor[i + 1] - TraderCourseFactor[i]) * (angle - 45 * i) / 45;
        }
        public static double TraderSpeed(double speed, double strength, double courseCos) => speed * TraderStrength(strength) * TraderCourse(courseCos);
        public static double TripPlace(double trip, double remaining, double length) => trip > 0 && length > 0 ? length * Clamp(1 - remaining / trip, 0, 1) : 0;
        public static double TripRemaining(double trip, double place, double length) => length > 0 ? trip * Clamp(1 - place / length, 0, 1) : 0;
        public static int TraderHull(string group, int home, int place)
        {
            var d = TraderEntry.FleetDefinitions.Look(group, home, false) ?? TraderEntry.FleetDefinitions.Look(group, home, true);
            if (d == null || d.Hulls.Length == 0) return -1;
            return d.Hulls[Math.Max(0, Math.Min(d.Hulls.Length - 1, place))];
        }
        public static int HullClass(int hull) => HullData.Class(hull);
        public const double HullFar = 100, LanternHeight = 4.3;
        public static double FloatHeight(double mass, double force, IList<double> y, IList<double> weight, double centreY, double scaleY)
        {
            double total = weight.Sum();
            if (!(force > 0) || !(total > 0) || y.Count == 0 || y.Count != weight.Count) return double.NaN;
            double Lift(double h) { double sum = 0; for (int i = 0; i < y.Count; i++) sum += weight[i] * Math.Max(0, -(h + scaleY * (y[i] + centreY))); return 1000 * force * sum / total; }
            double lo = -60, hi = 60;
            for (int i = 0; i < 80; i++) { double mid = (lo + hi) * .5; if (Lift(mid) > mass) lo = mid; else hi = mid; }
            return (lo + hi) * .5;
        }
        public static int BerthClass(string size) => size == "small" ? 0 : size == "large" ? 2 : 1;
        public const double CabinWall = 6.62, CabinBack = 2.1, CabinFloor = .87, CabinDoorEnd = 8.4;
        private static readonly double[] stairZ = { 6.62, 6.8, 7.2, 7.6, 8.0, 8.4 }, stairY = { .85, 1.04, 1.28, 1.47, 1.69, 1.93 };
        public static double StairsAt(double z)
        {
            if (z <= stairZ[0]) return stairY[0];
            for (int i = 1; i < stairZ.Length; i++)
                if (z <= stairZ[i]) return stairY[i - 1] + (stairY[i] - stairY[i - 1]) * (z - stairZ[i - 1]) / (stairZ[i] - stairZ[i - 1]);
            return stairY[stairY.Length - 1];
        }
        public static double CabinFront(double height)
        {
            double limit = CabinFloor + height / 2;
            if (limit <= stairY[0]) return CabinWall;
            for (int i = 1; i < stairZ.Length; i++)
                if (limit <= stairY[i]) return stairZ[i - 1] + (stairZ[i] - stairZ[i - 1]) * (limit - stairY[i - 1]) / (stairY[i] - stairY[i - 1]);
            return CabinDoorEnd;
        }
        public static double CabinCargoZ(double length, double height) => Math.Max(CabinFront(height) - length / 2, CabinBack + length / 2);
        public const double FrontDeckY = 1.93, FrontDeckBack = 8.8;
        private const double FrontDeckRow0 = 8.96, FrontDeckCell = .2;
        private static readonly double[] frontDeckHalf = { 1.8, 1.6, 1.8, 1.6, 1.6, 1.6, 1.4, 1.4, 1.4, 1.2, 1.2, 1.0, 1.0, .8 };
        public static bool FrontDeckFits(double across, double along)
        {
            double front = FrontDeckBack + along, need = Math.Floor((across / 2 + 1e-3) / FrontDeckCell) * FrontDeckCell;
            for (int k = 0; FrontDeckRow0 + k * FrontDeckCell <= front + 1e-3; k++)
                if (k >= frontDeckHalf.Length || frontDeckHalf[k] < need - 1e-6) return false;
            return true;
        }
        public static bool FrontDeckPlace(double across, double along, out bool turned, out double z)
        {
            turned = false; z = 0;
            if (FrontDeckFits(across, along)) { z = FrontDeckBack + along / 2; return true; }
            if (FrontDeckFits(along, across)) { turned = true; z = FrontDeckBack + across / 2; return true; }
            return false;
        }
        public static bool BerthFits(double berthLength, double berthBeam, double hullLength, double hullBeam) =>
            hullLength <= berthLength + .05 && hullBeam <= berthBeam + .05;
        public static bool SameBerth(double x, double z, double heading, double atX, double atZ, double atHeading) =>
            Math.Abs(x - atX) < .5 && Math.Abs(z - atZ) < .5 && Math.Abs(heading - atHeading) < .5;
        public static int PickBerth(IList<int> classes, IList<bool> taken, int hullClass)
        {
            int best = -1;
            for (int i = 0; i < classes.Count; i++)
            {
                if (taken[i] || classes[i] < hullClass) continue;
                if (best < 0 || classes[i] < classes[best]) best = i;
            }
            return best < 0 && hullClass > 1 ? PickBerth(classes, taken, 1) : best;
        }
        public static double LaneShare(int id)
        {
            double f = (id * 0.6180339887498949 + .5) % 1.0;
            return (f * 2 - 1) * .9;
        }
        public static double OceanLerp(double distance) => distance >= 999999 ? 0 : Clamp((distance - 1500) / 2500, 0, 1);
        public static double HorizonDrop(double distance, double cameraHeight, double emerged = 1500)
        {
            double drop = distance * distance / (2 * 515662.0) - 2 * cameraHeight;
            drop *= Clamp((distance - emerged) / (emerged * 1.25), 0, 1);
            return Math.Max(drop, -20);
        }
        public static bool LanternsLit(double localHour) => localHour > 16.5 || localHour < 7.5;
        public static bool LanternsLit(double localHour, bool inStorm) => inStorm || LanternsLit(localHour);
        public const double CopySolidSpeed = 15;
        public static bool CopySolid(double speed) => speed <= CopySolidSpeed;
        public static double SailingSpeed(double realSpeed, double clock) => clock > 0 ? realSpeed / clock : 0;
        public static double ClothWorldScale(double original, double clock) => clock > 1 ? original / clock : original;
        public static double TurnRate(int hullClass) => (hullClass == 0 ? 8 : hullClass == 1 ? 5 : 4) * 1.2;
        public const double FurlRate = .15;
        public const double LegSpread = 20, LegRoomSpare = 3;
        public static double LegHalfWidth(double fromBerth, double room, double beam) =>
            Math.Max(0, Math.Min(LegSpread * Clamp((fromBerth - 10) / 40, 0, 1), room - beam / 2 - LegRoomSpare));
        public const double SternwayShare = .5, SternFirstOver = 90, KeepHeadingOver = 10;
        public static double TurnNeed(double length, double beam) => Math.Sqrt(length * length + beam * beam) / 2 + LegRoomSpare;
        public static bool TurnRoom(double room, double left, double right, double length, double beam)
        {
            double need = TurnNeed(length, beam);
            return room >= need && left >= need && right >= need;
        }
        public const double TurnFullUnder = 10, TurnStopOver = 60;
        public static double TurnSlow(double angle) => Clamp((TurnStopOver - Math.Abs(angle)) / (TurnStopOver - TurnFullUnder), 0, 1);
        public const double LaneEaseStretch = 300;
        public static double LaneEase(double fromEnd) => Clamp(fromEnd / LaneEaseStretch, 0, 1);
        public static double LaneEase(double along, double length) => LaneEase(Math.Min(along, length - along));
        public const double StraightMin = 5, StraightMax = 50.5, StraightAxis = 2, StraightFullUnder = 2, StraightStopOver = 6;
        public static double StraightEnd(double dx, double dz, double heading, out bool square)
        {
            square = false;
            double len = Math.Sqrt(dx * dx + dz * dz);
            if (len < StraightMin || len > StraightMax) return 0;
            double m = (Math.Atan2(dx, dz) * 180 / Math.PI - heading + 90) % 180; if (m < 0) m += 180;
            double dev = Math.Abs(m - 90);
            if (dev <= StraightAxis) return len;
            if (dev >= 90 - StraightAxis) { square = true; return len; }
            return 0;
        }
        public static double SlideLength(double dx, double dz)
        {
            double len = Math.Sqrt(dx * dx + dz * dz);
            return len < StraightMin || len > StraightMax ? 0 : len;
        }
        public static double StraightSlow(double angle) => Clamp((StraightStopOver - Math.Abs(angle)) / (StraightStopOver - StraightFullUnder), 0, 1);

        public static double PortEase(double fromBerth) => Clamp((fromBerth - 10) / 40, 0, 1);
        public const double StopShort = 8, StopEase = 20;
        public static double InPortSpeed(double speed, double gap) => speed * Clamp((gap - StopShort) / StopEase, 0, 1);
        public const double WayMargin = 2;
        public static void PortOffsets(double fromBerth, double left, double right, double halfBeam, out double min, out double max)
        {
            min = -(left - halfBeam - WayMargin); max = right - halfBeam - WayMargin;
            if (min > max) min = max = (right - left) / 2;
            double k = PortEase(fromBerth); min *= k; max *= k;
        }
        public static double PassOffset(double min, double max, double lo, double hi, double halfBeam, double at)
        {
            double a = lo - halfBeam - WayMargin, b = hi + halfBeam + WayMargin, best = double.NaN;
            if (min <= Math.Min(max, a)) best = Clamp(at, min, Math.Min(max, a));
            if (Math.Max(min, b) <= max) { double r = Clamp(at, Math.Max(min, b), max); if (double.IsNaN(best) || Math.Abs(r - at) < Math.Abs(best - at)) best = r; }
            return best;
        }
        public const double SingleFileSpare = 6;
        public static bool SingleFile(double width, double beamA, double beamB) => width < beamA + beamB + SingleFileSpare;
        public const double KeepRightUnder = 40, KeepRightEdge = 2;
        public const double KeepRightAhead = 20;
        public static bool KeepsRight(double left, double right) => left + right < KeepRightUnder;
        public static double KeepRight(double fromBerth, double left, double right, double beam)
        {
            double o = right - KeepRightEdge - beam / 2, least = -(left - KeepRightEdge - beam / 2);
            if (least > o) o = (right - left) / 2;
            return o * PortEase(fromBerth);
        }
        public const double BesideGap = 3;
        public static void WithoutToward(ref double mx, ref double mz, double tx, double tz)
        {
            double d = mx * tx + mz * tz;
            if (d > 0) { mx -= d * tx; mz -= d * tz; }
        }
        public static void StepToward(double x, double z, double tx, double tz, double step, out double rx, out double rz)
        {
            double dx = tx - x, dz = tz - z, d = Math.Sqrt(dx * dx + dz * dz);
            if (d <= step || d == 0) { rx = tx; rz = tz; return; }
            rx = x + dx / d * step; rz = z + dz / d * step;
        }
        public static bool SlotHeld(double slotX, double slotZ, HullBox ship, double traderLength) => BoxDistance(ship, slotX, slotZ) <= traderLength / 2 + 2;
        public const double AnchorGap = 4, AnchorTolerance = .1;
        public static bool AnchorPlace(double radius, IList<double[]> placed, double length, double beam, Func<double, double, bool> blocked, out double x, out double y)
        {
            double hl = length / 2, hb = beam / 2, r2 = (radius + AnchorTolerance) * (radius + AnchorTolerance);
            var xs = new HashSet<double> { 0 }; var ys = new HashSet<double> { 0 };
            foreach (var p in placed)
            {
                xs.Add(p[0]); xs.Add(p[0] + p[3] + hb + AnchorGap); xs.Add(p[0] - p[3] - hb - AnchorGap);
                ys.Add(p[1]); ys.Add(p[1] + p[2] + hl + AnchorGap); ys.Add(p[1] - p[2] - hl - AnchorGap); ys.Add(p[1] + p[2] - hl); ys.Add(p[1] - p[2] + hl);
            }
            foreach (double v in ys.ToList()) { double s = r2 - (Math.Abs(v) + hl) * (Math.Abs(v) + hl); if (s > 0 && Math.Sqrt(s) >= hb) { xs.Add(Math.Sqrt(s) - hb); xs.Add(hb - Math.Sqrt(s)); } }
            foreach (double v in xs.ToList()) { double s = r2 - (Math.Abs(v) + hb) * (Math.Abs(v) + hb); if (s > 0 && Math.Sqrt(s) >= hl) { ys.Add(Math.Sqrt(s) - hl); ys.Add(hl - Math.Sqrt(s)); } }
            bool found = false; double bx = 0, by = 0, bw = 0;
            foreach (double cx in xs)
                foreach (double cy in ys)
                {
                    if ((Math.Abs(cx) + hb) * (Math.Abs(cx) + hb) + (Math.Abs(cy) + hl) * (Math.Abs(cy) + hl) > r2) continue;
                    bool clear = true;
                    foreach (var p in placed) if (Math.Abs(cx - p[0]) < hb + p[3] + AnchorGap - 1e-6 && Math.Abs(cy - p[1]) < hl + p[2] + AnchorGap - 1e-6) { clear = false; break; }
                    if (!clear) continue;
                    double w = Math.Round(Math.Abs(cx) + hb, 3);
                    bool better = !found || w > bw || w == bw && (cx < bx || cx == bx && (Math.Abs(cy) > Math.Abs(by) || Math.Abs(cy) == Math.Abs(by) && cy < by));
                    if (!better || blocked != null && blocked(cx, cy)) continue;
                    found = true; bx = cx; by = cy; bw = w;
                }
            x = bx; y = by; return found;
        }
        public static bool AnchorFits(double radius, IList<double[]> placed, double length, double beam, double x, double y)
        {
            double hl = length / 2, hb = beam / 2, r = radius + AnchorTolerance;
            if ((Math.Abs(x) + hb) * (Math.Abs(x) + hb) + (Math.Abs(y) + hl) * (Math.Abs(y) + hl) > r * r) return false;
            foreach (var p in placed) if (Math.Abs(x - p[0]) < hb + p[3] + AnchorGap - 1e-6 && Math.Abs(y - p[1]) < hl + p[2] + AnchorGap - 1e-6) return false;
            return true;
        }
        public static int PickBerthWay(IList<int> classes, IList<bool> taken, int hullClass, IList<double[]> ways, out int way)
        {
            var t = new bool[classes.Count];
            for (int i = 0; i < t.Length; i++) t[i] = taken[i] || ShorterWay(ways[i]) == 0;
            int k = PickBerth(classes, t, hullClass);
            way = k >= 0 ? ShorterWay(ways[k]) : 0;
            return k;
        }
        public static int PickBerthWayFirst(IList<int> classes, IList<bool> taken, int hullClass, IList<double[]> ways, int first, out int way)
        {
            if (first >= 0 && !taken[first] && ShorterWay(ways[first]) > 0) { way = ShorterWay(ways[first]); return first; }
            return PickBerthWay(classes, taken, hullClass, ways, out way);
        }
        public static int PickBerthFirst(IList<int> classes, IList<bool> taken, int hullClass, int first) =>
            first >= 0 && !taken[first] ? first : PickBerth(classes, taken, hullClass);
        public static int ShorterWay(double[] lengths)
        {
            int best = 0;
            for (int w = 0; w < lengths.Length; w++) if (!double.IsNaN(lengths[w]) && (best == 0 || lengths[w] < lengths[best - 1])) best = w + 1;
            return best;
        }
        public static bool BoxesOverlap(HullBox p, HullBox q, double margin) =>
            !(Apart(p, q, p.Fx, p.Fz, margin) || Apart(p, q, p.Rx, p.Rz, margin) || Apart(p, q, q.Fx, q.Fz, margin) || Apart(p, q, q.Rx, q.Rz, margin));
        private static bool Apart(HullBox p, HullBox q, double x, double z, double margin)
        {
            double rp = p.A * Math.Abs(p.Fx * x + p.Fz * z) + p.B * Math.Abs(p.Rx * x + p.Rz * z);
            double rq = q.A * Math.Abs(q.Fx * x + q.Fz * z) + q.B * Math.Abs(q.Rx * x + q.Rz * z);
            return Math.Abs((q.X - p.X) * x + (q.Z - p.Z) * z) > rp + rq + margin;
        }
        public static double BoxDistance(HullBox h, double x, double z)
        {
            double dx = x - h.X, dz = z - h.Z;
            double u = Math.Max(0, Math.Abs(dx * h.Fx + dz * h.Fz) - h.A), v = Math.Max(0, Math.Abs(dx * h.Rx + dz * h.Rz) - h.B);
            return Math.Sqrt(u * u + v * v);
        }
        public static void BoxNearest(HullBox h, double x, double z, out double nx, out double nz)
        {
            double dx = x - h.X, dz = z - h.Z;
            double u = Clamp(dx * h.Fx + dz * h.Fz, -h.A, h.A), v = Clamp(dx * h.Rx + dz * h.Rz, -h.B, h.B);
            nx = h.X + u * h.Fx + v * h.Rx; nz = h.Z + u * h.Fz + v * h.Rz;
        }
        public static double BoxApart(HullBox p, HullBox q, out double tx, out double tz)
        {
            double best = double.NegativeInfinity; tx = 0; tz = 0;
            for (int i = 0; i < 4; i++)
            {
                double x = i == 0 ? p.Fx : i == 1 ? p.Rx : i == 2 ? q.Fx : q.Rx, z = i == 0 ? p.Fz : i == 1 ? p.Rz : i == 2 ? q.Fz : q.Rz;
                double d = (q.X - p.X) * x + (q.Z - p.Z) * z;
                double rp = p.A * Math.Abs(p.Fx * x + p.Fz * z) + p.B * Math.Abs(p.Rx * x + p.Rz * z);
                double rq = q.A * Math.Abs(q.Fx * x + q.Fz * z) + q.B * Math.Abs(q.Rx * x + q.Rz * z);
                double gap = Math.Abs(d) - rp - rq;
                if (gap > best) { best = gap; double s = d < 0 ? -1 : 1; tx = x * s; tz = z * s; }
            }
            return best;
        }
        public static bool BoxAcross(HullBox h, double px, double pz, double dx, double dz, double band, out double lo, out double hi)
        {
            lo = double.PositiveInfinity; hi = double.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                h.Corner(i, out double ax, out double az); h.Corner((i + 1) % 4, out double bx, out double bz);
                double a0 = (ax - px) * dx + (az - pz) * dz, a1 = (ax - px) * dz - (az - pz) * dx;
                double b0 = (bx - px) * dx + (bz - pz) * dz, b1 = (bx - px) * dz - (bz - pz) * dx;
                double t0 = 0, t1 = 1;
                if (Math.Abs(b0 - a0) < 1e-9) { if (Math.Abs(a0) > band) continue; }
                else
                {
                    double ta = (-band - a0) / (b0 - a0), tb = (band - a0) / (b0 - a0);
                    t0 = Math.Max(0, Math.Min(ta, tb)); t1 = Math.Min(1, Math.Max(ta, tb));
                    if (t0 > t1) continue;
                }
                double c0 = a1 + (b1 - a1) * t0, c1 = a1 + (b1 - a1) * t1;
                lo = Math.Min(lo, Math.Min(c0, c1)); hi = Math.Max(hi, Math.Max(c0, c1));
            }
            return lo <= hi;
        }
        public const double LanternMastNear = 1.0, LanternMastOff = .4;
        public static List<double[]> LanternsOnMasts(IList<double[]> places, IList<double[]> masts, double height = double.NaN)
        {
            double[] Axis(double[] m, double y) { double t = (y - m[1]) / m[4]; return new[] { m[0] + m[3] * t, y, m[2] + m[5] * t }; }
            double Across(double[] m, double[] p) { var a = Axis(m, p[1]); return Math.Sqrt((a[0] - p[0]) * (a[0] - p[0]) + (a[2] - p[2]) * (a[2] - p[2])); }
            int Nearest(double[] p, bool[] skip) { int best = -1; for (int k = 0; k < masts.Count; k++) if (!skip[k] && (best < 0 || Across(masts[k], p) < Across(masts[best], p))) best = k; return best; }
            var held = new bool[masts.Count]; var none = new bool[masts.Count]; var result = new List<double[]>(); var moved = new List<double[]>();
            foreach (var p in places)
            {
                int k = Nearest(p, none);
                if (k >= 0 && Across(masts[k], p) <= LanternMastNear) { result.Add(p); held[k] = true; } else moved.Add(p);
            }
            foreach (var p in moved)
            {
                int k = Nearest(p, held); if (k < 0) continue;
                var a = Axis(masts[k], p[1]); double dx = p[0] - a[0], dz = p[2] - a[2], d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 1e-6) { dx = 0; dz = a[2] > 0 ? -1 : 1; d = 1; }
                result.Add(new[] { a[0] + dx / d * LanternMastOff, p[1], a[2] + dz / d * LanternMastOff }); held[k] = true;
            }
            for (int k = 0; k < masts.Count; k++)
            {
                if (held[k] || places.Count == 0 && double.IsNaN(height)) continue;
                var from = result.Count > 0 ? result : places.ToList();
                double y = from.Count > 0 ? from.OrderBy(p => Math.Abs(p[2] - Axis(masts[k], p[1])[2])).First()[1] : height;
                var a = Axis(masts[k], y);
                result.Add(new[] { a[0], y, a[2] + (a[2] > 0 ? -LanternMastOff : LanternMastOff) }); held[k] = true;
            }
            return result;
        }
        public static int DeckGood(int mainGood, bool inPort, bool settled, int lastGood) => mainGood > 0 ? mainGood : inPort && !settled ? lastGood : 0;
        private static readonly Dictionary<int, int> mainCount = new Dictionary<int, int>();
        public static int MainGood(IList<int> goods)
        {
            if (goods == null || goods.Count == 0) return 0;
            var count = mainCount; count.Clear(); int best = 0, most = 0;
            for (int i = 0; i < goods.Count; i++) { int g = goods[i]; count[g] = count.TryGetValue(g, out int n) ? n + 1 : 1; }
            for (int i = 0; i < goods.Count; i++) { int g = goods[i]; if (count[g] > most) { most = count[g]; best = g; } }
            return best;
        }
        public static int PickLane(int id, double time, int choices)
        {
            if (choices <= 1) return 0;
            unchecked
            {
                long h = (long)Math.Floor(time) * 2654435761L + id * 40503L + 977;
                h ^= h >> 13; h *= 1274126177L; h ^= h >> 16;
                return (int)(((h % choices) + choices) % choices);
            }
        }
    }

    internal static class VisibleTraderEntry
    {
        internal static class LaneMap
        {
            internal static IReadOnlyDictionary<int, TraderHarbour> VanillaHarbours => global::EconomyOverhaul.LaneMap.VanillaHarbours;
            internal static void SetStraights(TraderBerth b) => global::EconomyOverhaul.LaneMap.SetStraights(b);
            internal static string GroupOf(int port) => global::EconomyOverhaul.LaneMap.GroupOf(port);
            internal static string[] Groups => global::EconomyOverhaul.LaneMap.Groups;
            internal static bool InLagoon(Vector2 p) => global::EconomyOverhaul.LaneMap.InLagoon(p);
        }
        internal static class TraderRigs
        {
            internal const int FirstModSail = global::EconomyOverhaul.TraderRigs.FirstModSail;
            internal static List<RigPlan> Read(IEnumerable<string> lines) => global::EconomyOverhaul.TraderRigs.Read(lines);
            internal static string ModSailLine(int index) => global::EconomyOverhaul.TraderRigs.ModSailLine(index);
            internal const string ShipyardExpansionGuid = global::EconomyOverhaul.TraderRigs.ShipyardExpansionGuid;
            internal static List<string> Missing(string rig) => global::EconomyOverhaul.TraderRigs.Missing(rig);
            internal static bool ShipyardExpansionChanged(BoatCustomParts parts) => global::EconomyOverhaul.TraderRigs.ShipyardExpansionChanged(parts);
            internal static float MastAdded(Mast m) => global::EconomyOverhaul.TraderRigs.MastAdded(m);
        }
        internal static class TraderOutfits
        {
            internal static global::System.Collections.Generic.IList<global::EconomyOverhaul.TraderOutfits.Outfit> Outfits => global::EconomyOverhaul.TraderOutfits.Outfits;
            internal static bool DressWhole(Transform modelRoot, int outfit) => global::EconomyOverhaul.TraderOutfits.DressWhole(modelRoot, outfit);
            internal static void OwnClothes(Transform model) => global::EconomyOverhaul.TraderOutfits.OwnClothes(model);
            internal static Mesh Merge(Transform model) => global::EconomyOverhaul.TraderOutfits.Merge(model);
        }
        internal static class TraderPortraits
        {
            internal static Texture Of(TraderState t) => global::EconomyOverhaul.TraderPortraits.Of(t);
        }
        internal static class FleetCompat
        {
            internal static Type TypeOf(string name) => global::EconomyOverhaul.FleetCompat.TypeOf(name);
            internal static void SailShape(GameObject sail, out float angle, out bool flipped) => global::EconomyOverhaul.FleetCompat.SailShape(sail, out angle, out flipped);
            internal static GameObject SailOf(BoatRefs refs, int mast, int k, int prefab) => global::EconomyOverhaul.FleetCompat.SailOf(refs, mast, k, prefab);
            internal static string SailTexture(GameObject sail, int prefab) => global::EconomyOverhaul.FleetCompat.SailTexture(sail, prefab);
            internal static string WithEmblems(string rig, int ship, BoatRefs refs) => global::EconomyOverhaul.FleetCompat.WithEmblems(rig, ship, refs);
        }
        internal static class FleetFlags
        {
            internal static bool Ready => global::EconomyOverhaul.FleetFlags.Ready;
            internal static Texture Picture => global::EconomyOverhaul.FleetFlags.Picture;
            internal static bool Choose(Action closed) => global::EconomyOverhaul.FleetFlags.Choose(closed);
            internal static bool Close() => global::EconomyOverhaul.FleetFlags.Close();
        }
        internal static class VisibleTraders
        {
            internal static void OnDepart(BoatState b, double time) => global::EconomyOverhaul.VisibleTraders.OnDepart(b, time);
            internal static bool Clocked(BoatState b, double dt) => global::EconomyOverhaul.VisibleTraders.Clocked(b, dt);
            internal static void Redress(int ship) => global::EconomyOverhaul.VisibleTraders.Redress(ship);
        }
    }

    public sealed class HullBox
    {
        public readonly double X, Z, Fx, Fz, A, B;
        public HullBox(double x, double z, double fx, double fz, double halfLength, double halfBeam)
        {
            double n = Math.Sqrt(fx * fx + fz * fz); if (n < 1e-9) { fx = 0; fz = 1; n = 1; }
            X = x; Z = z; Fx = fx / n; Fz = fz / n; A = halfLength; B = halfBeam;
        }
        public double Rx => Fz;
        public double Rz => -Fx;
        public void Corner(int i, out double x, out double z)
        {
            double u = i < 2 ? A : -A, v = i == 0 || i == 3 ? B : -B;
            x = X + u * Fx + v * Rx; z = Z + u * Fz + v * Rz;
        }
    }

    internal sealed class LanePath
    {
        internal readonly Vector2[] Points;
        internal readonly float[] Along;
        internal readonly float Length;
        internal LanePath(IEnumerable<Vector2> points)
        {
            var list = new List<Vector2>();
            foreach (var p in points) if (list.Count == 0 || (p - list[list.Count - 1]).sqrMagnitude > 1e-4f) list.Add(p);
            if (list.Count == 1) list.Add(list[0]);
            Points = list.ToArray(); Along = new float[Points.Length];
            for (int i = 1; i < Points.Length; i++) Along[i] = Along[i - 1] + Vector2.Distance(Points[i - 1], Points[i]);
            Length = Along[Along.Length - 1];
            Min = Max = Points[0];
            foreach (var p in Points) { Min = Vector2.Min(Min, p); Max = Vector2.Max(Max, p); }
        }
        internal Vector2 Start => Points[0];
        internal Vector2 End => Points[Points.Length - 1];
        internal readonly Vector2 Min, Max;
        internal LanePath Reversed() => new LanePath(Points.Reverse()) { room = room, roomStep = roomStep, roomFromEnd = !roomFromEnd, left = left, right = right, widthStep = widthStep, widthFromEnd = !widthFromEnd,
            StraightLength = StraightLength, StraightHeading = StraightHeading, StraightSquare = StraightSquare, StraightAtEnd = !StraightAtEnd };
        internal LanePath Moved(Vector2 by) => new LanePath(Points.Select(p => p + by)) { room = room, roomStep = roomStep, roomFromEnd = roomFromEnd, left = left, right = right, widthStep = widthStep, widthFromEnd = widthFromEnd,
            StraightLength = StraightLength, StraightHeading = StraightHeading, StraightSquare = StraightSquare, StraightAtEnd = StraightAtEnd };
        internal float StraightLength, StraightHeading;
        internal bool StraightSquare, StraightAtEnd;
        internal void SetStraight(TraderBerth b, bool atEnd, bool slide = false)
        {
            StraightLength = 0;
            if (b == null || Points.Length < 2) return;
            Vector2 near = atEnd ? Points[Points.Length - 1] : Points[0], next = atEnd ? Points[Points.Length - 2] : Points[1];
            if ((near - b.Centre).sqrMagnitude > 1f) return;
            double len = Rules.StraightEnd(next.x - near.x, next.y - near.y, b.Heading, out bool square);
            if (len <= 0 && slide) { len = Rules.SlideLength(next.x - near.x, next.y - near.y); square = true; }
            if (len <= 0) return;
            StraightLength = (float)len; StraightSquare = square; StraightHeading = b.Heading; StraightAtEnd = atEnd;
        }
        internal Vector2 StraightDir => (StraightAtEnd ? Points[Points.Length - 1] - Points[Points.Length - 2] : Points[1] - Points[0]).normalized;
        internal bool OnStraight(float s) => StraightLength > 0 && (StraightAtEnd ? Length - s <= StraightLength + .001f : s <= StraightLength - .001f);
        internal const float WideRoom = 999f;
        internal LanePath Part(float s0, float s1, IList<Vector2> more)
        {
            var pts = new List<Vector2> { At(s0) };
            if (s1 >= s0) { for (int i = 0; i < Points.Length; i++) if (Along[i] > s0 && Along[i] < s1) pts.Add(Points[i]); }
            else for (int i = Points.Length - 1; i >= 0; i--) if (Along[i] < s0 && Along[i] > s1) pts.Add(Points[i]);
            pts.Add(At(s1));
            if (more != null) pts.AddRange(more);
            var p = new LanePath(pts); float kept = Math.Abs(s1 - s0), dir = s1 >= s0 ? 1f : -1f;
            if (room != null && roomStep > 0)
            {
                var r = new float[Mathf.FloorToInt(p.Length / roomStep) + 1];
                for (int k = 0; k < r.Length; k++) r[k] = k * roomStep <= kept ? RoomAt(s0 + dir * k * roomStep) : WideRoom;
                p.SetRoom(roomStep, r);
            }
            if (left != null && widthStep > 0)
            {
                int n = Mathf.FloorToInt(p.Length / widthStep) + 1; var l = new float[n]; var rr = new float[n];
                for (int k = 0; k < n; k++)
                {
                    if (k * widthStep > kept) { l[k] = rr[k] = WideWater; continue; }
                    WidthAt(s0 + dir * k * widthStep, out float a, out float b);
                    if (dir > 0) { l[k] = a; rr[k] = b; } else { l[k] = b; rr[k] = a; }
                }
                p.SetWidth(widthStep, l, rr);
            }
            return p;
        }
        private float[] left, right; private float widthStep; private bool widthFromEnd;
        internal const float WideWater = 60f;
        internal bool HasWidth => left != null;
        internal void SetWidth(float step, float[] l, float[] r) { widthStep = step; left = l; right = r; widthFromEnd = false; }
        internal void WidthAt(float s, out float l, out float r)
        {
            if (left == null || left.Length == 0 || widthStep <= 0) { l = r = WideWater; return; }
            float t = Mathf.Clamp(widthFromEnd ? Length - s : s, 0, Length) / widthStep; int i = Mathf.Min((int)t, left.Length - 1);
            float a = i + 1 < left.Length ? Mathf.Lerp(left[i], left[i + 1], t - i) : left[i], b = i + 1 < right.Length ? Mathf.Lerp(right[i], right[i + 1], t - i) : right[i];
            if (widthFromEnd) { l = b; r = a; } else { l = a; r = b; }
        }
        internal void WidthOver(float s0, float s1, out float l, out float r)
        {
            if (s1 < s0) { float t = s0; s0 = s1; s1 = t; }
            s0 = Mathf.Clamp(s0, 0, Length); s1 = Mathf.Clamp(s1, 0, Length);
            WidthAt(s0, out l, out r); WidthAt(s1, out float a, out float b); l = Mathf.Min(l, a); r = Mathf.Min(r, b);
            if (left == null || left.Length == 0 || widthStep <= 0) return;
            float f0 = widthFromEnd ? Length - s1 : s0, f1 = widthFromEnd ? Length - s0 : s1; int n = Mathf.Min(left.Length, right.Length);
            for (int k = Mathf.CeilToInt(f0 / widthStep - 1e-4f); k < n && k * widthStep <= f1 + 1e-4f; k++)
            {
                if (widthFromEnd) { l = Mathf.Min(l, right[k]); r = Mathf.Min(r, left[k]); }
                else { l = Mathf.Min(l, left[k]); r = Mathf.Min(r, right[k]); }
            }
        }
        internal bool Near(HullBox h, float margin)
        {
            float reach = (float)(h.A + h.B) + margin;
            return h.X >= Min.x - reach && h.X <= Max.x + reach && h.Z >= Min.y - reach && h.Z <= Max.y + reach;
        }
        private float[] room; private float roomStep; private bool roomFromEnd;
        internal void SetRoom(float step, float[] samples) { roomStep = step; room = samples; roomFromEnd = false; }
        internal float RoomAt(float s)
        {
            if (room == null || room.Length == 0 || roomStep <= 0) return float.PositiveInfinity;
            float t = Mathf.Clamp(roomFromEnd ? Length - s : s, 0, Length) / roomStep; int i = Mathf.Min((int)t, room.Length - 1);
            return i + 1 < room.Length ? Mathf.Lerp(room[i], room[i + 1], t - i) : room[i];
        }
        private int Segment(float s)
        {
            int lo = 0, hi = Along.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (Along[m] <= s) lo = m; else hi = m; }
            return lo;
        }
        internal Vector2 At(float s)
        {
            if (s <= 0) return Points[0];
            if (s >= Length) return Points[Points.Length - 1];
            int i = Segment(s); float span = Along[i + 1] - Along[i];
            return span <= 0 ? Points[i] : Vector2.Lerp(Points[i], Points[i + 1], (s - Along[i]) / span);
        }
        internal void AtExact(double s, out double x, out double z)
        {
            if (s <= 0) { x = Points[0].x; z = Points[0].y; return; }
            if (s >= Length) { var e = Points[Points.Length - 1]; x = e.x; z = e.y; return; }
            int i = Math.Min(Segment((float)s), Points.Length - 2); double span = (double)Along[i + 1] - Along[i];
            if (span <= 0) { x = Points[i].x; z = Points[i].y; return; }
            double t = Math.Max(0, Math.Min(1, (s - Along[i]) / span));
            x = Points[i].x + ((double)Points[i + 1].x - Points[i].x) * t; z = Points[i].y + ((double)Points[i + 1].y - Points[i].y) * t;
        }
        internal Vector2 Direction(float s, float span)
        {
            var a = At(s - span); var b = At(s + span);
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) { int i = Math.Min(Segment(Mathf.Clamp(s, 0, Length)), Points.Length - 2); d = Points[i + 1] - Points[i]; }
            return d.sqrMagnitude < 1e-8f ? Vector2.up : d.normalized;
        }
    }

    internal sealed class TraderBerth
    {
        internal int Port, Number, Class, Side;
        internal Vector2 Centre;
        internal float Heading, Length, Beam, WayOut;
        internal LanePath Leg;
        private LanePath inLeg;
        internal LanePath InLeg => inLeg ?? (inLeg = Leg.Reversed());
        internal LanePath Second;
        private LanePath secondIn;
        internal LanePath Direct;
        internal LanePath Out(int way) => way == 2 ? Second : Leg;
        internal LanePath In(int way) => way == 3 ? Direct : way == 2 ? (Second == null ? null : secondIn ?? (secondIn = Second.Reversed())) : InLeg;
        internal bool FleetOnly;
        internal int[] Takes = new int[0];
        internal int Slides;
    }
    internal sealed class TraderHarbour
    {
        internal int Port;
        internal Vector2 Approach, PortPoint;
        internal readonly List<TraderBerth> Berths = new List<TraderBerth>();
        internal Vector2 Anchorage;
        internal float AnchorRadius;
        internal LanePath AnchorLeg;
        internal LanePath AnchorSecond;
        private LanePath anchorOut, anchorOut2;
        internal LanePath AnchorIn(int way) => way == 2 ? AnchorSecond : AnchorLeg;
        internal LanePath AnchorOut(int way) => way == 2 ? (AnchorSecond == null ? null : anchorOut2 ?? (anchorOut2 = AnchorSecond.Reversed())) : AnchorLeg == null ? null : anchorOut ?? (anchorOut = AnchorLeg.Reversed());
    }

    internal struct WayLook { internal bool Blocked, SingleFile; internal float At, Aside, StretchStart; }
    internal static class TraderWays
    {
        internal const float Step = 5f, Band = 2.5f, PlaceSkip = 30f;
        internal static WayLook Look(LanePath leg, float from, bool placeAtEnd, IList<HullBox> ships, float length, float beam, float offset, double margin = Rules.WayMargin, double spare = Rules.SingleFileSpare)
        {
            var w = new WayLook { At = float.PositiveInfinity, Aside = float.NaN, StretchStart = -1 };
            if (leg == null || ships == null || ships.Count == 0) return w;
            float bow = from + length / 2, asideAt = float.PositiveInfinity;
            foreach (var h in ships)
            {
                if (!leg.Near(h, LanePath.WideWater + Band)) continue;
                float reach = (float)(h.A + h.B) + Band + LanePath.WideWater;
                bool[] single = null;
                for (int i = Mathf.Max(0, Mathf.CeilToInt(bow / Step)); i * Step <= leg.Length + .01f; i++)
                {
                    float s = Mathf.Min(i * Step, leg.Length); var p = leg.At(s);
                    if ((new Vector2((float)h.X, (float)h.Z) - p).sqrMagnitude > reach * reach) continue;
                    var d = leg.Direction(s, Step);
                    if (!Rules.BoxAcross(h, p.x, p.y, d.x, d.y, Band, out double lo, out double hi)) continue;
                    leg.WidthAt(s, out float l, out float r);
                    if (hi < -l - 1 || lo > r + 1) continue;
                    if (single == null) single = SingleFileNear(leg, placeAtEnd, length, beam, (float)(2 * h.B), spare);
                    bool inSingle = single[Mathf.Min(i, single.Length - 1)];
                    double off = double.NaN;
                    if (!inSingle)
                    {
                        Rules.PortOffsets(placeAtEnd ? leg.Length - s : s, l, r, beam / 2, out double min, out double max);
                        off = Rules.PassOffset(min, max, lo, hi, beam / 2, offset, margin);
                    }
                    if (inSingle || double.IsNaN(off))
                    {
                        if (s < w.At) { w.At = s; w.Blocked = true; w.SingleFile = inSingle; w.StretchStart = inSingle ? StretchStart(leg, placeAtEnd, beam, (float)(2 * h.B), s, length, spare) : -1; }
                        break;
                    }
                    if (s < asideAt) { asideAt = s; w.Aside = (float)off; }
                }
            }
            if (w.Blocked && asideAt > w.At) w.Aside = float.NaN;
            return w;
        }
        private static bool[] SingleFileNear(LanePath leg, bool placeAtEnd, float length, float beam, float shipBeam, double spare = Rules.SingleFileSpare)
        {
            int n = Mathf.FloorToInt(leg.Length / Step) + 2; var raw = new bool[n]; var near = new bool[n];
            for (int i = 0; i < n; i++) raw[i] = Narrow(leg, placeAtEnd, Mathf.Min(i * Step, leg.Length), beam, shipBeam, spare);
            int k = Mathf.CeilToInt(length / Step);
            for (int i = 0; i < n; i++) if (raw[i]) for (int j = Mathf.Max(0, i - k); j <= Mathf.Min(n - 1, i + k); j++) near[j] = true;
            return near;
        }
        private static bool Narrow(LanePath leg, bool placeAtEnd, float s, float beam, float shipBeam, double spare = Rules.SingleFileSpare)
        {
            if ((placeAtEnd ? leg.Length - s : s) < PlaceSkip) return false;
            leg.WidthAt(s, out float l, out float r);
            return Rules.SingleFile(l + r, beam, shipBeam, spare);
        }
        internal static float StretchStart(LanePath leg, bool placeAtEnd, float beam, float shipBeam, float s, float length, double spare = Rules.SingleFileSpare)
        {
            int i0 = Mathf.RoundToInt(s / Step), k = Mathf.CeilToInt(length / Step), last = Mathf.FloorToInt(leg.Length / Step) + 1, found = -1;
            for (int d = 0; d <= k && found < 0; d++)
                foreach (int j in new[] { i0 - d, i0 + d })
                    if (j >= 0 && j <= last && Narrow(leg, placeAtEnd, Mathf.Min(j * Step, leg.Length), beam, shipBeam, spare)) { found = j; break; }
            if (found < 0) return s;
            while (found - 1 >= 0 && Narrow(leg, placeAtEnd, (found - 1) * Step, beam, shipBeam, spare)) found--;
            return found * Step;
        }
        internal static bool BackAstern(LanePath leg, float s) { leg.WidthAt(s, out float l, out float r); return l + r < Rules.KeepRightUnder; }
    }

    internal static class LaneMap
    {
        private sealed class Graph
        {
            internal readonly Dictionary<string, int> Index = new Dictionary<string, int>();
            internal readonly List<string> Names = new List<string>();
            internal readonly List<List<KeyValuePair<int, int>>> Out = new List<List<KeyValuePair<int, int>>>();
            internal readonly List<Vector2[]> Edges = new List<Vector2[]>();
            internal readonly List<float> EdgeLength = new List<float>();
            internal int Node(string id, string name)
            {
                if (!Index.TryGetValue(id, out int i)) { i = Names.Count; Index[id] = i; Names.Add(name); Out.Add(new List<KeyValuePair<int, int>>()); }
                if (name != "-") Index[name] = i;
                return i;
            }
            internal List<Vector2> Path(string from, string to)
            {
                if (!Index.TryGetValue(from, out int a) || !Index.TryGetValue(to, out int b)) return null;
                if (a == b) return new List<Vector2>();
                int n = Names.Count; var dist = Enumerable.Repeat(double.PositiveInfinity, n).ToArray(); var via = new int[n]; var prev = new int[n]; var done = new bool[n];
                dist[a] = 0;
                for (int k = 0; k < n; k++)
                {
                    int u = -1; for (int i = 0; i < n; i++) if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i;
                    if (u < 0 || double.IsInfinity(dist[u])) break;
                    done[u] = true; if (u == b) break;
                    foreach (var e in Out[u])
                    {
                        double d = dist[u] + EdgeLength[Math.Abs(e.Value) - 1];
                        if (d < dist[e.Key]) { dist[e.Key] = d; prev[e.Key] = u; via[e.Key] = e.Value; }
                    }
                }
                if (double.IsInfinity(dist[b])) return null;
                var chain = new List<int>(); for (int v = b; v != a; v = prev[v]) chain.Add(via[v]);
                chain.Reverse();
                var pts = new List<Vector2>();
                foreach (int e in chain)
                {
                    var p = Edges[Math.Abs(e) - 1];
                    if (e > 0) pts.AddRange(p); else for (int i = p.Length - 1; i >= 0; i--) pts.Add(p[i]);
                }
                return pts;
            }
        }
        private static readonly Dictionary<int, string> group = new Dictionary<int, string>();
        private static readonly Dictionary<string, string> regionOf = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> exit = new Dictionary<string, string>();
        private static readonly Dictionary<string, Graph> graphs = new Dictionary<string, Graph>();
        private static readonly Dictionary<string, List<Vector2[]>> inter = new Dictionary<string, List<Vector2[]>>();
        private static readonly Dictionary<int, TraderHarbour> harbours = new Dictionary<int, TraderHarbour>();
        private static readonly Dictionary<long, LanePath> trips = new Dictionary<long, LanePath>();
        private static Vector2[] lagoon = new Vector2[0];
        internal static bool Loaded { get; private set; }
        private static ScrambledMap scrambled;
        internal static ScrambledMap Scrambled => scrambled;
        internal static void Use(ScrambledMap map) => scrambled = map;
        internal static IReadOnlyDictionary<int, TraderHarbour> VanillaHarbours => harbours;
        internal static IEnumerable<TraderHarbour> Harbours => scrambled != null ? scrambled.Harbours.Values : harbours.Values;
        internal static int InterLanes => inter.Values.Sum(l => l.Count);
        internal static void Load()
        {
            if (Loaded) return;
            Parse(Lines());
        }
        internal static List<string> Lines()
        {
            Content.Load();
            var lines = new List<string>();
            foreach (string name in new[] { "lanes.txt" }.Concat(Content.Packs.Select(p => "packs." + p.Name + ".lanes.txt")))
            {
                var stream = typeof(LaneMap).Assembly.GetManifestResourceStream("EconomyOverhaul.Data." + name);
                if (stream == null) continue;
                using (var reader = new System.IO.StreamReader(stream)) lines.AddRange(reader.ReadToEnd().Split('\n'));
            }
            return lines;
        }
        internal static string GroupOf(int port) => group.TryGetValue(port, out var g) ? g : null;
        internal static string[] Groups => group.Values.Distinct().OrderBy(g => g, StringComparer.Ordinal).ToArray();
        private static Vector2[] Points(string[] f, int from)
        {
            var list = new List<Vector2>();
            for (int i = from; i + 1 < f.Length; i += 2) list.Add(new Vector2(F(f[i]), F(f[i + 1])));
            return list.ToArray();
        }
        private static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        internal static void Parse(IEnumerable<string> lines)
        {
            group.Clear(); regionOf.Clear(); exit.Clear(); graphs.Clear(); inter.Clear(); harbours.Clear(); trips.Clear();
            foreach (string raw in lines)
            {
                string line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split(' ');
                switch (f[0])
                {
                    case "L": lagoon = Points(f, 1); break;
                    case "G": group[int.Parse(f[1])] = f[2]; break;
                    case "RG": regionOf[f[1]] = f[2]; break;
                    case "X": exit[f[1] + ">" + f[2]] = f[3]; break;
                    case "N": Region(f[1]).Node(f[2], f[3]); break;
                    case "E":
                        {
                            var g = Region(f[1]); int a = g.Node(f[2], "-"), b = g.Node(f[3], "-"); var p = Points(f, 4);
                            g.Edges.Add(p); g.EdgeLength.Add(new LanePath(p).Length); int e = g.Edges.Count;
                            g.Out[a].Add(new KeyValuePair<int, int>(b, e)); g.Out[b].Add(new KeyValuePair<int, int>(a, -e));
                            break;
                        }
                    case "I":
                        {
                            string key = f[1] + "|" + f[2];
                            if (!inter.TryGetValue(key, out var list)) inter[key] = list = new List<Vector2[]>();
                            list.Add(Points(f, 3)); break;
                        }
                    case "P": { var h = Harbour(int.Parse(f[1])); h.Approach = new Vector2(F(f[2]), F(f[3])); if (f.Length >= 6) h.PortPoint = new Vector2(F(f[4]), F(f[5])); break; }
                    case "B":
                        {
                            var h = Harbour(int.Parse(f[1]));
                            h.Berths.Add(new TraderBerth { Port = h.Port, Number = int.Parse(f[2]), Class = Rules.BerthClass(f[3]), Centre = new Vector2(F(f[4]), F(f[5])),
                                Heading = F(f[6]), Side = int.Parse(f[7]), Length = F(f[8]), Beam = F(f[9]), WayOut = F(f[10]), Leg = new LanePath(Points(f, 11)) });
                            break;
                        }
                    case "A":
                        {
                            var h = Harbour(int.Parse(f[1]));
                            h.Anchorage = new Vector2(F(f[2]), F(f[3])); h.AnchorRadius = F(f[4]); h.AnchorLeg = new LanePath(Points(f, 5));
                            break;
                        }
                    case "R": case "RS": case "RD":
                        {
                            var leg = LegOf(f[1], f[2], f[0] == "RS" ? 2 : f[0] == "RD" ? 3 : 1);
                            var room = new float[f.Length - 4]; for (int k = 4; k < f.Length; k++) room[k - 4] = F(f[k]);
                            leg?.SetRoom(F(f[3]), room);
                            break;
                        }
                    case "S":
                        {
                            var h = Harbour(int.Parse(f[1])); var p = new LanePath(Points(f, 3));
                            if (f[2] == "A") h.AnchorSecond = p;
                            else { var b = h.Berths.FirstOrDefault(x => x.Number == int.Parse(f[2])); if (b != null) b.Second = p; }
                            break;
                        }
                    case "F":
                        {
                            var b = Harbour(int.Parse(f[1])).Berths.FirstOrDefault(x => x.Number == int.Parse(f[2]));
                            if (b != null) b.FleetOnly = true;
                            break;
                        }
                    case "D":
                        {
                            var b = Harbour(int.Parse(f[1])).Berths.FirstOrDefault(x => x.Number == int.Parse(f[2]));
                            if (b != null) b.Direct = new LanePath(Points(f, 3));
                            break;
                        }
                    case "SL":
                        {
                            var b = Harbour(int.Parse(f[1])).Berths.FirstOrDefault(x => x.Number == int.Parse(f[2]));
                            if (b != null) b.Slides |= 1 << (int.Parse(f[3]) - 1);
                            break;
                        }
                    case "W":
                        {
                            var leg = LegOf(f[1], f[2], int.Parse(f[3]));
                            int n = (f.Length - 5) / 2; var l = new float[n]; var r = new float[n];
                            for (int k = 0; k < n; k++) { l[k] = F(f[5 + 2 * k]); r[k] = F(f[6 + 2 * k]); }
                            leg?.SetWidth(F(f[4]), l, r);
                            break;
                        }
                }
            }
            foreach (var h in harbours.Values) foreach (var b in h.Berths) SetStraights(b);
            foreach (var c in Embedded.Csv("medium_berths.csv")) if (c[5].Length > 0) Measured(c);
            Loaded = true;
        }
        private static void Measured(string[] c)
        {
            var b = harbours.TryGetValue(int.Parse(c[0]), out var h) ? h.Berths.FirstOrDefault(x => x.Number == int.Parse(c[1])) : null;
            if (b != null && b.Class == 1 && Rules.SameBerth(b.Centre.x, b.Centre.y, b.Heading, F(c[2]), F(c[3]), F(c[4]))) b.Takes = c[5].Split(' ').Select(k => Content.HullNumber(k, "medium_berths.csv")).ToArray();
        }
        internal static void SetStraights(TraderBerth b)
        {
            b.Leg?.SetStraight(b, false, (b.Slides & 1) != 0); b.Second?.SetStraight(b, false, (b.Slides & 2) != 0); b.Direct?.SetStraight(b, true, (b.Slides & 4) != 0);
        }
        private static LanePath LegOf(string port, string place, int way)
        {
            var h = Harbour(int.Parse(port));
            if (place == "A") return way == 2 ? h.AnchorSecond : h.AnchorLeg;
            var b = h.Berths.FirstOrDefault(x => x.Number == int.Parse(place));
            return b == null ? null : way == 3 ? b.Direct : way == 2 ? b.Second : b.Leg;
        }
        private static Graph Region(string name) { if (!graphs.TryGetValue(name, out var g)) graphs[name] = g = new Graph(); return g; }
        private static TraderHarbour Harbour(int port) { if (!harbours.TryGetValue(port, out var h)) harbours[port] = h = new TraderHarbour { Port = port }; return h; }
        internal static TraderHarbour HarbourOf(int port) => scrambled != null ? scrambled.HarbourOf(port) : harbours.TryGetValue(port, out var h) ? h : null;
        internal static float HalfWidth(Vector2 p) => scrambled != null ? scrambled.HalfWidth(p) : InLagoon(p) ? 20f : 60f;
        internal static bool InLagoon(Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = lagoon.Length - 1; i < lagoon.Length; j = i++)
                if ((lagoon[i].y > p.y) != (lagoon[j].y > p.y) && p.x < (lagoon[j].x - lagoon[i].x) * (p.y - lagoon[i].y) / (lagoon[j].y - lagoon[i].y) + lagoon[i].x) inside = !inside;
            return inside;
        }
        private static List<Vector2[]> InterBetween(string a, string b, out bool reversed)
        {
            reversed = false;
            if (inter.TryGetValue(a + "|" + b, out var list)) return list;
            if (inter.TryGetValue(b + "|" + a, out list)) { reversed = true; return list; }
            return null;
        }
        internal static int Choices(int from, int to)
        {
            if (scrambled != null) return scrambled.Choices(from, to);
            if (!group.TryGetValue(from, out string gf) || !group.TryGetValue(to, out string gt) || !harbours.ContainsKey(from) || !harbours.ContainsKey(to)) return 0;
            if (regionOf[gf] == regionOf[gt]) return 1;
            if (!exit.TryGetValue(gf + ">" + gt, out string nf) || !exit.TryGetValue(gt + ">" + gf, out string nt)) return 0;
            return InterBetween(nf, nt, out _)?.Count ?? 0;
        }
        internal static LanePath Trip(int from, int to, int lane)
        {
            if (scrambled != null) return scrambled.Trip(from, to);
            int choices = Choices(from, to); if (choices == 0 || from == to) return null;
            lane = ((lane % choices) + choices) % choices;
            long key = ((long)from * 1000 + to) * Rules.LaneLimit + lane;
            if (trips.TryGetValue(key, out var cached)) return cached;
            string gf = group[from], gt = group[to], rf = regionOf[gf], rt = regionOf[gt];
            List<Vector2> pts;
            if (rf == rt) pts = graphs[rf].Path("p" + from, "p" + to);
            else
            {
                string nf = exit[gf + ">" + gt], nt = exit[gt + ">" + gf];
                var a = graphs[rf].Path("p" + from, nf); var b = graphs[rt].Path(nt, "p" + to);
                var lanes = InterBetween(nf, nt, out bool reversed);
                if (a == null || b == null || lanes == null) pts = null;
                else
                {
                    pts = new List<Vector2>(a); var l = lanes[lane];
                    if (reversed) for (int i = l.Length - 1; i >= 0; i--) pts.Add(l[i]); else pts.AddRange(l);
                    pts.AddRange(b);
                }
            }
            LanePath path = null;
            if (pts != null)
            {
                pts.Insert(0, harbours[from].Approach); pts.Add(harbours[to].Approach);
                path = new LanePath(pts);
            }
            trips[key] = path;
            return path;
        }
    }

    internal sealed class RigSail { internal int Prefab, Mast, Color; internal float Height, Min, Max, ScaleY, ScaleZ; internal string Texture, Emblem; internal float Angle = float.NaN; internal bool Flipped; }
    internal sealed class RigModSail { internal int Index; internal string SailName, Object; }
    internal sealed class RigPlan { internal string Name; internal int Hull, Lantern = -1; internal int[] Options = new int[0]; internal int[] Locked = new int[0]; internal readonly List<RigSail> Sails = new List<RigSail>(); internal readonly List<string> Needs = new List<string>(); internal readonly List<RigModSail> ModSails = new List<RigModSail>(); internal int[] Colors; }
    internal static class TraderRigs
    {
        internal const int FirstModSail = 131;
        private static readonly Dictionary<string, RigPlan> plans = new Dictionary<string, RigPlan>();
        internal static IEnumerable<RigPlan> Plans => plans.Values;
        internal static RigPlan Of(string name) => name != null && plans.TryGetValue(name, out var p) ? p : null;
        internal static int Lantern(string plan) { if (!Loaded) Load(); return Of(plan)?.Lantern ?? -1; }
        internal static IEnumerable<int> Lanterns() { if (!Loaded) Load(); return plans.Values.Where(p => p.Lantern >= 0).Select(p => p.Lantern); }
        internal static bool Loaded { get; private set; }
        internal static void Load()
        {
            if (Loaded) return;
            using (var reader = new System.IO.StreamReader(typeof(TraderRigs).Assembly.GetManifestResourceStream("EconomyOverhaul.Data.trader_rigs.txt")))
                Parse(reader.ReadToEnd().Split('\n'));
        }
        private static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        internal static void Parse(IEnumerable<string> lines)
        {
            plans.Clear();
            foreach (var p in Read(lines)) plans[p.Name] = p;
            Loaded = true;
        }
        internal static List<RigPlan> Read(IEnumerable<string> lines)
        {
            var list = new List<RigPlan>(); RigPlan cur = null;
            foreach (string raw in lines)
            {
                string line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split(' ');
                if (f[0] == "plan" && f.Length >= 3)
                {
                    cur = new RigPlan { Name = f[1], Hull = Content.HullNumber(f[2], "trader_rigs.txt"), Options = f.Length > 3 && f[3].Length > 0 ? f[3].Split(',').Select(int.Parse).ToArray() : new int[0],
                        Locked = f.Length > 4 && f[4] != "-" ? f[4].Split(',').Select(int.Parse).ToArray() : new int[0], Lantern = f.Length > 5 && int.TryParse(f[5], out int lantern) ? lantern : -1 };
                    list.Add(cur);
                }
                else if (f[0] == "sail" && f.Length >= 9 && cur != null)
                    cur.Sails.Add(new RigSail { Prefab = int.Parse(f[1]), Mast = int.Parse(f[2]), Height = F(f[3]), Min = F(f[4]), Max = F(f[5]), Color = int.Parse(f[6]), ScaleY = F(f[7]), ScaleZ = F(f[8]) });
                else if (f[0] == "needs" && f.Length >= 2 && cur != null) cur.Needs.Add(f[1]);
                else if (f[0] == "colors" && f.Length >= 6 && cur != null) cur.Colors = f.Skip(1).Take(5).Select(int.Parse).ToArray();
                else if (f[0] == "texture" && f.Length >= 2 && cur != null && cur.Sails.Count > 0) cur.Sails[cur.Sails.Count - 1].Texture = line.Substring("texture".Length).Trim();
                else if (f[0] == "emblem" && f.Length >= 2 && cur != null && cur.Sails.Count > 0) cur.Sails[cur.Sails.Count - 1].Emblem = line.Substring("emblem".Length).Trim();
                else if (f[0] == "angle" && f.Length >= 2 && cur != null && cur.Sails.Count > 0) cur.Sails[cur.Sails.Count - 1].Angle = F(f[1]);
                else if (f[0] == "flipped" && cur != null && cur.Sails.Count > 0) cur.Sails[cur.Sails.Count - 1].Flipped = true;
                else if (f[0] == "modsail" && f.Length >= 3 && cur != null)
                {
                    string rest = line.Substring("modsail".Length).Trim(); int sp = rest.IndexOf(' '); var names = rest.Substring(sp + 1).Split('|');
                    cur.ModSails.Add(new RigModSail { Index = int.Parse(rest.Substring(0, sp)), SailName = names[0].Trim(), Object = names.Length > 1 ? names[1].Trim() : "" });
                }
            }
            return list;
        }
        internal static string ModSailLine(int index)
        {
            if (index < FirstModSail) return null;
            var sails = PrefabsDirectory.instance ? PrefabsDirectory.instance.sails : null;
            var go = sails != null && index < sails.Length ? sails[index] : null; var sail = go ? go.GetComponent<Sail>() : null;
            return sail ? "modsail " + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + (sail.sailName ?? "").Replace('|', ' ').Trim() + "|" + go.name : null;
        }
        internal static string ModSailMissing(RigModSail m)
        {
            var sails = PrefabsDirectory.instance ? PrefabsDirectory.instance.sails : null;
            var go = sails != null && m.Index >= 0 && m.Index < sails.Length ? sails[m.Index] : null; var sail = go ? go.GetComponent<Sail>() : null;
            return sail && sail.prefabIndex == m.Index && go.name == m.Object ? null : "the sail " + (string.IsNullOrEmpty(m.SailName) ? m.Index.ToString() : m.SailName);
        }
        internal const string ShipyardExpansionGuid = "com.nandbrew.shipyardexpansion";
#pragma warning disable SW016
        internal static bool HasPlugin(string guid) => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(guid);
#pragma warning restore SW016
        internal static List<string> Missing(string rig)
        {
            var missing = new List<string>();
            try
            {
                foreach (var p in Read((rig ?? "").Split('\n')))
                {
                    foreach (var g in p.Needs) if (!HasPlugin(g) && !missing.Contains(g)) missing.Add(g);
                    foreach (var m in p.ModSails) { string gone = ModSailMissing(m); if (gone != null && !missing.Contains(gone)) missing.Add(gone); }
                }
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Trade office: a fleet rig not read (" + e.Message + ")."); }
            return missing;
        }
        internal static bool ShipyardExpansionChanged(BoatCustomParts parts)
        {
            if (!parts || !HasPlugin(ShipyardExpansionGuid)) return false;
            try { return AccessTools.Field(FleetCompat.TypeOf("ShipyardExpansion.Plugin"), "moddedBoats")?.GetValue(null) is List<BoatCustomParts> modded && modded.Contains(parts); }
            catch (Exception e) { Plugin.Log?.LogWarning("Trade office: Shipyard Expansion's ship list not read (" + e.Message + ")."); return false; }
        }
        internal static string Check(RigPlan p, BoatCustomParts parts, BoatRefs refs, bool fleet = false)
        {
            if (!parts || !refs) return "the ship has no parts or masts";
            if (p.Options.Length > parts.availableParts.Count) return p.Options.Length + " part options for " + parts.availableParts.Count + " parts";
            for (int i = 0; i < p.Options.Length; i++)
                if (p.Options[i] < 0 || p.Options[i] >= parts.availableParts[i].partOptions.Count) return "part " + i + " has no option " + p.Options[i];
            var sails = PrefabsDirectory.instance ? PrefabsDirectory.instance.sails : null;
            foreach (var s in p.Sails)
            {
                if (s.Prefab < 0 || sails == null || s.Prefab >= sails.Length || !sails[s.Prefab] || !sails[s.Prefab].GetComponent<Sail>()) return "sail " + s.Prefab + " is not in the game";
                if (s.Prefab >= FirstModSail && !fleet) return "sail " + s.Prefab + " is not a vanilla sail";
                if (s.Prefab >= FirstModSail && Rules.FleetSailRefused(sails[s.Prefab].GetComponent<Sail>().sailName)) return "sail " + s.Prefab + " (" + sails[s.Prefab].GetComponent<Sail>().sailName + ") can't be drawn on a trader";
                var mod = s.Prefab >= FirstModSail ? p.ModSails.FirstOrDefault(m => m.Index == s.Prefab) : null;
                if (mod != null && ModSailMissing(mod) != null) return "sail " + s.Prefab + " is not " + mod.Object + " as when the ship joined";
                if (s.Mast < 0 || s.Mast >= refs.masts.Length || !refs.masts[s.Mast]) return "no mast " + s.Mast;
            }
            return null;
        }
        internal static int[] MastParts(RigPlan p, BoatCustomParts parts, BoatRefs refs, out string names)
        {
            var options = p.Options.ToArray(); var changed = new List<string>(); var locked = new HashSet<int>(p.Locked);
            foreach (var s in p.Sails)
            {
                var mast = s.Mast >= 0 && s.Mast < refs.masts.Length ? refs.masts[s.Mast] : null; if (!mast) continue;
                for (int i = 0; i < parts.availableParts.Count && i < options.Length; i++)
                {
                    var part = parts.availableParts[i]; int found = -1;
                    for (int j = 0; j < part.partOptions.Count && found < 0; j++)
                    {
                        var o = part.partOptions[j]; if (!o) continue;
                        if (mast.transform.IsChildOf(o.transform) || (o.childOptions != null && o.childOptions.Any(c => c && mast.transform.IsChildOf(c.transform)))) found = j;
                    }
                    if (found >= 0 && options[i] != found) { changed.Add(i + ": " + part.partOptions[found].optionName + (locked.Contains(i) ? " (the picture said " + part.partOptions[options[i]].optionName + ")" : "")); options[i] = found; }
                    if (found >= 0) locked.Add(i);
                }
            }
            int passes = 0;
            for (bool more = true; more;)
            {
                if (++passes > parts.availableParts.Count + 1) { changed.Add("requirements still changing after " + (passes - 1) + " passes (a clash): options kept as they are"); break; }
                more = false;
                for (int i = 0; i < parts.availableParts.Count && i < options.Length; i++)
                {
                    var chosen = parts.availableParts[i].partOptions[options[i]]; if (!chosen || chosen.requires == null) continue;
                    foreach (var need in chosen.requires)
                        for (int k = 0; k < parts.availableParts.Count && k < options.Length; k++)
                        {
                            int j = parts.availableParts[k].partOptions.IndexOf(need);
                            if (j < 0 || options[k] == j || parts.availableParts[k].partOptions.Any(o => o && chosen.requires.Contains(o) && parts.availableParts[k].partOptions.IndexOf(o) == options[k])) continue;
                            if (locked.Contains(k)) { changed.Add(i + ": " + chosen.optionName + " needs " + need.optionName + " (not changed: " + parts.availableParts[k].partOptions[options[k]].optionName + " kept)"); continue; }
                            options[k] = j; changed.Add(k + ": " + need.optionName + " (required by " + chosen.optionName + ")"); more = true;
                        }
                }
            }
            names = changed.Count > 0 ? string.Join(", ", changed.Distinct().ToArray()) : "none";
            return options;
        }
        internal static SaveBoatCustomizationData Data(RigPlan p) => Data(p, p.Options);
        internal static SaveBoatCustomizationData Data(RigPlan p, int[] options)
        {
            var d = new SaveBoatCustomizationData { partActiveOptions = options.ToList(), customColors = p.Colors != null ? (int[])p.Colors.Clone() : null };
            foreach (var s in p.Sails)
                d.sails.Add(new SaveSailData { prefabIndex = s.Prefab, mastIndex = s.Mast, installHeight = s.Height, minAngle = s.Min, maxAngle = s.Max, health = 100f, sailColor = s.Color, scaleY = s.ScaleY, scaleZ = s.ScaleZ });
            return d;
        }
        internal static void PutOn(SaveableBoatCustomization custom, RigPlan p, int[] options, BoatRefs heights = null)
        {
            var refs = heights ? heights : custom.GetComponent<BoatRefs>(); var so = custom.GetComponent<SaveableObject>();
            if (so && GameState.modData != null) GameState.modData.Remove("SEboatSails." + so.sceneIndex);
            var d = Data(p, options);
            if (refs && !p.Needs.Contains(ShipyardExpansionGuid)) foreach (var s in d.sails) if (s.mastIndex >= 0 && s.mastIndex < refs.masts.Length) s.installHeight += MastAdded(refs.masts[s.mastIndex]);
            custom.LoadData(d);
        }
        private static Dictionary<Mast, float> seMastHeights; private static bool seLooked;
        internal static float MastAdded(Mast m)
        {
            if (!m) return 0f;
            if (!seLooked)
            {
                seLooked = true;
                try { seMastHeights = AccessTools.Field(FleetCompat.TypeOf("ShipyardExpansion.Plugin"), "mastHeights")?.GetValue(null) as Dictionary<Mast, float>; }
                catch (Exception e) { Plugin.Log?.LogWarning("Visible traders: Shipyard Expansion's mast heights not read (" + e.Message + "); the plans' heights as captured."); }
            }
            return seMastHeights != null && seMastHeights.TryGetValue(m, out float own) ? m.mastHeight - own : 0f;
        }
        internal static SaveBoatCustomizationData Clone(SaveBoatCustomizationData d)
        {
            var c = new SaveBoatCustomizationData { partActiveOptions = new List<int>(d.partActiveOptions ?? new List<int>()) };
            if (d.masts != null && d.masts.Length > c.masts.Length) c.masts = new bool[d.masts.Length];
            foreach (var s in d.sails ?? new List<SaveSailData>())
                c.sails.Add(new SaveSailData { prefabIndex = s.prefabIndex, mastIndex = s.mastIndex, installHeight = s.installHeight, minAngle = s.minAngle, maxAngle = s.maxAngle, health = s.health, sailColor = s.sailColor, scaleY = s.scaleY, scaleZ = s.scaleZ });
            return c;
        }
    }

    internal static class HullData
    {
        private static Dictionary<int, HullRow> rows;
        private static int[] hulls;
        private static readonly Dictionary<int, Vector3[]> lanterns = new Dictionary<int, Vector3[]>();
        private static readonly Dictionary<int, Fit[]> fits = new Dictionary<int, Fit[]>();
        private static readonly Dictionary<string, Vector2> ranges = new Dictionary<string, Vector2>();
        private static Dictionary<int, HullRow> Rows()
        {
            if (rows != null) return rows;
            var all = new Dictionary<int, HullRow>(); lanterns.Clear(); fits.Clear(); ranges.Clear();
            foreach (var h in Content.Hulls())
            {
                all[h.Number] = h;
                lanterns[h.Number] = h.Places.Where(p => p.Kind == "lantern").Select(p => new Vector3(p.V[0], p.V[1], p.V[2])).ToArray();
                var f = h.Places.Where(p => p.Kind == "fit").Select(p => F(p.Name, p.V[0], p.V[1], p.V[2] != 0, p.V[3], p.V[4])).ToArray();
                if (f.Length > 0) fits[h.Number] = f;
                foreach (var p in h.Places.Where(p => p.Kind == "range")) ranges[h.Number + " " + p.Name] = new Vector2(p.V[0], p.V[1]);
            }
            return rows = all;
        }
        internal static HullRow Row(int hull) => Rows().TryGetValue(hull, out var h) ? h : null;
        internal static int[] Hulls => hulls ?? (hulls = Content.Hulls().Where(h => h.Mod.Length == 0 || Content.Live(h) && TraderEntry.FleetDefinitions.Current.Any(d => d.Hulls.Contains(h.Number))).Select(h => h.Number).ToArray());
        private static float Value(float v) => float.IsNaN(v) ? 0f : v;
        internal static float Draft(int hull) { var h = Row(hull); return h == null ? 0f : Value(h.Draft); }
        internal static float ForceMultiplier(int hull) { var h = Row(hull); return h == null ? 0f : Value(h.Force); }
        internal static Vector2 Size(int hull) { var h = Row(hull); return h == null ? Vector2.zero : new Vector2(Value(h.Length), Value(h.Beam)); }
        internal static Vector3[] Lanterns(int hull) { Rows(); return lanterns.TryGetValue(hull, out var l) ? (Vector3[])l.Clone() : new Vector3[0]; }
        internal static bool HasCargo(int hull) { var h = Row(hull); return h != null && h.Places.Any(p => p.Kind == "cargo"); }
        internal static Vector3 Cargo(int hull) { var p = Row(hull)?.Places.FirstOrDefault(x => x.Kind == "cargo"); return p == null ? Vector3.zero : new Vector3(p.V[0], p.V[1], p.V[2]); }
        internal static bool Cabin(int hull) { var h = Row(hull); return h != null && h.Cabin; }
        internal static int Class(int hull) { var h = Row(hull); return h == null ? 1 : h.Class; }
        internal static int Pool(int hull) { var h = Row(hull); return h == null ? 2 : h.Pool; }
        internal static int LanternItem(int hull) { var h = Row(hull); return h == null ? 110 : h.Lantern; }
        internal static Vector3? Helm(int hull) { var h = Row(hull)?.Helm; return h == null ? (Vector3?)null : new Vector3(h[0], h[1], h[2]); }
        internal sealed class Fit { internal string Mesh; internal float W, L; internal bool Across; internal float X, Z; }
        private static Fit F(string mesh, float w, float l, bool across, float x, float z) => new Fit { Mesh = mesh, W = w, L = l, Across = across, X = x, Z = z };
        internal static bool Range(int hull, string mast, out Vector2 range) { Rows(); return ranges.TryGetValue(hull + " " + mast, out range); }
        internal static Fit FitOf(int hull, string mesh, float w, float l)
        {
            Rows(); return fits.TryGetValue(hull, out var list) ? list.FirstOrDefault(f => f.Mesh == mesh && Math.Abs(f.W - w) < .03f && Math.Abs(f.L - l) < .03f) : null;
        }
        internal static bool ReadFromShip(int hull, PurchasableBoat boat)
        {
            var h = Row(hull); if (h == null) return false;
            if (!float.IsNaN(h.Length) && !float.IsNaN(h.Beam) && !float.IsNaN(h.Draft) && !float.IsNaN(h.Force)) return true;
            if (!boat) { Plugin.Log?.LogWarning("Visible traders: hull " + h.Key + " not found in the scene."); return false; }
            var root = boat.transform; var body = boat.GetComponent<Rigidbody>(); var probes = boat.GetComponent<Crest.BoatProbes>();
            if (!body || !probes || probes._forcePoints == null || probes._forcePoints.Length == 0)
            {
                Plugin.Log?.LogWarning("Visible traders: hull " + h.Key + " not drawn: its ship has no body or buoyancy on its root to read its size from.");
                return false;
            }
            int far = 0;
            if (float.IsNaN(h.Length) || float.IsNaN(h.Beam))
            {
                var sails = root.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToArray();
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                var points = new List<Vector3>();
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger || !c.enabled || !TraderHulls.ActiveUnder(c.transform, root) || c.GetComponentInParent<Rigidbody>() != body || sails.Any(s => c.transform.IsChildOf(s))) continue;
                    points.Clear(); Corners(c, root, points);
                    if (points.Count == 0) continue;
                    if (points.Any(p => p.magnitude > Rules.HullFar)) { far++; continue; }
                    foreach (var p in points) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
                }
                if (maxZ < minZ) { Plugin.Log?.LogWarning("Visible traders: hull " + h.Key + " not drawn: no solid collider on its ship to read its size from."); return false; }
                if (float.IsNaN(h.Length)) h.Length = maxZ - minZ;
                if (float.IsNaN(h.Beam)) h.Beam = maxX - minX;
            }
            if (float.IsNaN(h.Force)) h.Force = probes._forceMultiplier;
            if (float.IsNaN(h.Draft))
                h.Draft = (float)Rules.FloatHeight(body.mass, probes._forceMultiplier, probes._forcePoints.Select(p => (double)p._offsetPosition.y).ToList(),
                    probes._forcePoints.Select(p => (double)p._weight).ToList(), Fields.Get<Vector3>(probes, "_centerOfMass").y, probes.transform.lossyScale.y);
            Plugin.Log?.LogInfo("Visible traders: hull " + h.Key + " read from its ship: " + h.Length.ToString("F2") + " x " + h.Beam.ToString("F2") + " m, root " + h.Draft.ToString("F2") + " m over the water, buoyancy " +
                h.Force.ToString("F2") + " (colliders farther than " + Rules.HullFar + " m skipped: " + far + ").");
            return !float.IsNaN(h.Draft);
        }
        private static void Corners(Collider c, Transform root, List<Vector3> into)
        {
            Vector3 centre, e;
            if (c is BoxCollider b) { centre = b.center; e = b.size * .5f; }
            else if (c is CapsuleCollider k) { centre = k.center; e = new Vector3(k.radius, k.radius, k.radius); e[k.direction] = Mathf.Max(k.radius, k.height * .5f); }
            else if (c is SphereCollider s) { centre = s.center; e = Vector3.one * s.radius; }
            else if (c is MeshCollider m && m.sharedMesh)
            {
                if (m.sharedMesh.isReadable) { foreach (var v in m.sharedMesh.vertices) into.Add(root.InverseTransformPoint(c.transform.TransformPoint(v))); return; }
                centre = m.sharedMesh.bounds.center; e = m.sharedMesh.bounds.extents;
            }
            else return;
            for (int i = 0; i < 8; i++)
                into.Add(root.InverseTransformPoint(c.transform.TransformPoint(centre + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z))));
        }
    }

    internal sealed class SailRig
    {
        internal int[] Path; internal Transform T; internal Quaternion Rest, Base; internal Vector3 Axis = Vector3.forward, Face = Vector3.up;
        internal int Kind, Order = -1; internal float Zero, Star = 1, Closest, Lo = -89, Hi = 89; internal bool Yard; internal Material Front;
        internal Quaternion At(int side, float angle) => Kind == 0 ? Rest : Base * Quaternion.AngleAxis(Zero + Star * side * angle, Axis);
    }
    internal sealed class FlagRig { internal Transform T; internal int[] Path; internal float Mult = 1; internal int Drive, Sail = -1; }
    internal sealed class HullTemplate
    {
        internal int Hull;
        internal readonly List<FlagRig> Flags = new List<FlagRig>();
        internal string Plan, Key;
        internal bool Fleet;
        internal Vector4 Masthead;
        internal int[] Options;
        internal GameObject Root;
        internal int Lanterns;
        internal readonly List<SailRig> Sails = new List<SailRig>();
        internal readonly List<Texture2D> Emblems = new List<Texture2D>();
        internal bool AllSquare;
        internal bool SquaresKept;
        internal bool[] RendererOn;
        internal string Report;
        internal List<int[]> MergedPaths = new List<int[]>();
        internal bool Flagged => Fleet && Masthead.w > 0f;
        internal HullTemplate ForFleet(string key) { var t = (HullTemplate)MemberwiseClone(); t.Key = key; t.Fleet = true; return t; }
    }
    internal sealed class Pennant { internal int LookAt, ClothAt, FlagAt; internal Renderer Look; internal Cloth Cloth; }
    internal sealed class TraderCopy
    {
        internal HullTemplate Template;
        internal GameObject Go;
        internal Rigidbody Body;
        internal Renderer[] Renderers;
        internal Behaviour[] Toggled;
        internal Cloth[] Cloths;
        internal float[] ClothVelocity, ClothAcceleration;
        internal float ClothClockSet = 1;
        internal Light[] Lights;
        internal ParticleSystem[] Flames;
        internal ReefEffectAnimUniversal[] Reefs; internal Animator[] ReefAnimators = new Animator[0];
        internal Sail[] Sails;
        internal Transform[] SailT;
        internal Cloth[] SailCloths; internal Renderer[] SailClothLooks;
        internal Cloth[] FlagCloths = new Cloth[0];
        internal GameObject Flag; internal Cloth FlagCloth; internal float FlagMult; internal int FlagStamp;
        internal Pennant[] Pennants = new Pennant[0];
        internal Collider[] Colliders;
        internal RopeEffect[] Ropes = new RopeEffect[0];
        internal MeshFilter HelmLook; internal MeshRenderer HelmRenderer; internal int Outfit = -1;
        internal GameObject Bubble; internal float BubbleGone; internal int BubbleLine = -1;
        internal int BubbleKind; internal float BubbleTill;
        internal GameObject Cargo;
        internal int CargoGood;
        internal bool Shown, Lit;
        internal BoatState Boat;
        internal readonly Dictionary<int, float> Ignored = new Dictionary<int, float>();
        internal readonly Crest.SampleHeightHelper[] Water = { new Crest.SampleHeightHelper(), new Crest.SampleHeightHelper(), new Crest.SampleHeightHelper(), new Crest.SampleHeightHelper() };
    }

    internal static class TraderHulls
    {
        internal static GameObject holder, helmsman;
        private static readonly Dictionary<int, GameObject> lanterns = new Dictionary<int, GameObject>();
        private static readonly Dictionary<int, Bounds> lanternBoxes = new Dictionary<int, Bounds>();
        internal static Texture2D cleanDirt;
        private const int PlayerHullLayer = 12;
        internal static readonly Dictionary<string, HullTemplate> templates = new Dictionary<string, HullTemplate>();
        internal static readonly Dictionary<string, List<TraderCopy>> pool = new Dictionary<string, List<TraderCopy>>();
        internal static readonly Dictionary<int, GameObject> goodLooks = new Dictionary<int, GameObject>();
        internal static readonly Dictionary<int, KeyValuePair<Quaternion, Bounds>> goodShapes = new Dictionary<int, KeyValuePair<Quaternion, Bounds>>();
        internal static readonly System.Reflection.FieldInfo reefFurled = AccessTools.Field(typeof(ReefEffectAnimUniversal), "isFurled"),
            reefMaterial = AccessTools.Field(typeof(ReefEffectAnimUniversal), "unfurledMaterial");
        private static int frames;
        internal static bool Captured { get; private set; }
        internal static int Built => pool.Values.Sum(l => l.Count);
        internal static int Total => templates.Keys.Sum(Rules.TraderPool);
        internal static HullTemplate Template(int hull) => Template(Rules.TraderKey(null, hull));
        internal static HullTemplate Template(string key) => key != null && templates.TryGetValue(key, out var t) ? t : null;
        internal static IEnumerable<HullTemplate> Templates => templates.Values;
        internal static IEnumerable<TraderCopy> Copies => pool.Values.SelectMany(l => l);
        internal static readonly HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();
        internal static bool IsCopy(Rigidbody body) => body && bodies.Contains(body);
        internal static readonly HashSet<WindCloth> copyWinds = new HashSet<WindCloth>();
        internal static readonly HashSet<ReefEffectAnimUniversal> copyReefs = new HashSet<ReefEffectAnimUniversal>();
        internal static bool IsCopy(WindCloth w) => copyWinds.Contains(w);
        internal static bool IsCopy(ReefEffectAnimUniversal r) => copyReefs.Contains(r);
        internal static readonly Dictionary<ReefEffectAnimUniversal, KeyValuePair<Renderer, Material>> copyFronts = new Dictionary<ReefEffectAnimUniversal, KeyValuePair<Renderer, Material>>();
        internal static void FrontLayer(ReefEffectAnimUniversal reef, bool on)
        {
            if (copyFronts.Count == 0 || !copyFronts.TryGetValue(reef, out var f) || !f.Key) return;
            f.Key.sharedMaterials = on ? new[] { f.Key.sharedMaterial, f.Value } : new[] { f.Key.sharedMaterial };
        }
        internal static readonly HashSet<string> Keep = new HashSet<string> {
            "MeshFilter", "MeshRenderer", "SkinnedMeshRenderer", "Cloth", "Animator", "LODGroup", "Sail", "SailConnections",
            "WindCloth", "ReefEffectAnimUniversal", "ReefEffectScaleUniversal", "ReefEffectJib", "ReefEffectJunkSail", "ReefEffectSquareBoom",
            "RopeEffect", "LineRenderer" };

        internal static void Poll()
        {
            if (Captured) { if (!PlansDone) PlanStep(); return; }
            if (!SaveLoadManager.instance || !Refs.shiftingWorld) return;
            if (++frames >= 5 && !GameState.playing && !GameState.currentlyLoading) Capture(true);
        }
        internal static void Capture() { if (Captured) { if (!PlansDone) StopPlans("the game started before every plan was taken"); return; } Capture(false); }
        private static void Capture(bool atMenu)
        {
            if (Captured) return;
            Captured = true;
            var sw = Stopwatch.StartNew();
            try
            {
                LaneMap.Load();
                TraderSailing.LookForChaoticWind();
                holder = new GameObject("EconomyOverhaul trader templates"); holder.SetActive(false); Object.DontDestroyOnLoad(holder);
                helmsman = TraderOutfits.HelmsmanTemplate();
                foreach (int prefab in Rules.TraderLanterns())
                {
                    var lanternPrefab = PrefabsDirectory.instance && PrefabsDirectory.instance.directory.Length > prefab ? PrefabsDirectory.instance.directory[prefab] : null;
                    if (!lanternPrefab) continue;
                    var look = TraderOutfits.Visual(lanternPrefab); lanterns[prefab] = look; lanternBoxes[prefab] = TraderOutfits.ItemBounds(look);
                    foreach (var l in look.GetComponentsInChildren<Light>(true)) { l.shadows = LightShadows.None; l.enabled = false; }
                }
                cleanDirt = new Texture2D(1, 1); cleanDirt.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f)); cleanDirt.Apply();
                foreach (int hull in HullData.Hulls)
                {
                    try { FleetCopies.NoteParts(Original(hull)); if (!HullData.ReadFromShip(hull, Original(hull))) continue; var t = MakeTemplate(hull, null); if (t != null) { t.Masthead = FleetFlags.Masthead(Original(hull).transform); templates[t.Key] = t; Plugin.Log?.LogInfo("Visible traders: hull " + hull + " template " + t.Report); } }
                    catch (Exception e) { Plugin.Log?.LogError("Visible traders: the template of hull " + hull + " failed: " + e); }
                }
                try
                {
                    TraderRigs.Load();
                    if (TakePlans) foreach (var p in TraderRigs.Plans.OrderBy(p => p.Hull).ThenBy(p => p.Name, StringComparer.Ordinal))
                        if (templates.ContainsKey(Rules.TraderKey(null, p.Hull))) planQueue.Enqueue(p.Name);
                        else Plugin.Log?.LogWarning("Visible traders: plan " + p.Name + " not taken: no stock template of hull " + p.Hull + ".");
                    if (!atMenu && planQueue.Count > 0) { Plugin.Log?.LogWarning("Visible traders: the game started before the start menu's templates: no sail plans this session (" + planQueue.Count + "); their traders keep the stock rig."); planQueue.Clear(); }
                }
                catch (Exception e) { planQueue.Clear(); Plugin.Log?.LogError("Visible traders: reading the sail plans failed: " + e); }
            }
            catch (Exception e) { Plugin.Log?.LogError("Visible traders: taking the hull templates failed: " + e); }
            Plugin.Log?.LogInfo("Visible traders: " + templates.Count + " of " + HullData.Hulls.Length + " hull templates taken in " + sw.ElapsedMilliseconds + " ms (helmsman " + (helmsman ? "yes, " + TraderOutfits.outfitReport : "none") + ", lanterns " + (lanterns.Count > 0 ? string.Join(", ", lanterns.Keys.Select(k => k.ToString()).ToArray()) : "none") + "); " + planQueue.Count + " sail plans to take.");
            planWatch.Reset();
        }

        private static readonly Queue<string> planQueue = new Queue<string>();
        private static int planHull = -1, planWait;
        private static string planLoaded;
        private static SaveBoatCustomizationData planStock;
        private static Dictionary<string, string> planModData;
        private static readonly Stopwatch planWatch = new Stopwatch();
        internal static readonly Dictionary<string, int[]> planOptions = new Dictionary<string, int[]>();
        internal static readonly Dictionary<int, SaveBoatCustomizationData> StockRigs = new Dictionary<int, SaveBoatCustomizationData>();
        private static readonly System.Reflection.MethodInfo checkInitialAngles = AccessTools.Method(typeof(Mast), "CheckInitialAngles");
        internal static bool PlansDone => planQueue.Count == 0 && planHull < 0;
        internal static bool TakePlans = true;
        internal static int PlanTemplates => templates.Values.Count(t => t.Plan != null && !t.Fleet);
        internal static double PlanMs => planWatch.Elapsed.TotalMilliseconds;
        private static void PlanStep()
        {
            if (GameState.playing || GameState.currentlyLoading) { StopPlans("the game started before every plan was taken"); return; }
            planWatch.Start();
            try
            {
                if (planLoaded != null)
                {
                    if (--planWait > 0) return;
                    string name = planLoaded; planLoaded = null;
                    var t = MakeTemplate(planHull, name);
                    int want = TraderRigs.Of(name)?.Sails.Count ?? 0;
                    if (t != null && t.Sails.Count < want)
                    {
                        var off = Original(planHull)?.GetComponent<BoatRefs>()?.masts.Where(m => m && m.sails.Count > 0 && !m.gameObject.activeInHierarchy).Select(m => m.name + " under " + FirstOff(m.transform)).ToArray() ?? new string[0];
                        Plugin.Log?.LogWarning("Visible traders: plan " + name + " not used: " + t.Sails.Count + " of its " + want + " sails on" + (off.Length > 0 ? " (masts switched off: " + string.Join(", ", off) + ")" : "") + "; its traders keep the stock rig. " + t.Report);
                        Object.Destroy(t.Root);
                    }
                    else if (t != null) { templates[t.Key] = t; Plugin.Log?.LogInfo("Visible traders: plan " + name + " template " + t.Report); }
                    return;
                }
                if (planQueue.Count == 0 || planHull >= 0 && TraderRigs.Of(planQueue.Peek())?.Hull != planHull) { PutStockBack(); return; }
                var plan = TraderRigs.Of(planQueue.Dequeue()); if (plan == null) return;
                var boat = Original(plan.Hull);
                var custom = boat ? boat.GetComponent<SaveableBoatCustomization>() : null;
                if (!custom) { Plugin.Log?.LogWarning("Visible traders: plan " + plan.Name + " not taken: hull " + plan.Hull + " has no rig."); return; }
                string why = TraderRigs.Check(plan, boat.GetComponent<BoatCustomParts>(), boat.GetComponent<BoatRefs>());
                if (why != null) { Plugin.Log?.LogWarning("Visible traders: plan " + plan.Name + " not used (" + why + "): its traders keep the stock rig."); return; }
                if (planHull < 0)
                {
                    planHull = plan.Hull;
                    planModData = GameState.modData != null ? new Dictionary<string, string>(GameState.modData) : null;
                    foreach (var m in boat.GetComponent<BoatRefs>().masts) if (m) m.StopAllCoroutines();
                    planStock = TraderRigs.Clone(custom.GetData()); StockRigs[plan.Hull] = TraderRigs.Clone(planStock);
                }
                var options = TraderRigs.MastParts(plan, boat.GetComponent<BoatCustomParts>(), boat.GetComponent<BoatRefs>(), out string mastParts);
                planOptions[plan.Name] = options;
                Plugin.Log?.LogInfo("Visible traders: plan " + plan.Name + "'s hull parts from its sails' masts: " + mastParts + " (options " + string.Join(",", options.Select(o => o.ToString()).ToArray()) + ")");
                TraderRigs.PutOn(custom, plan, options);
                var offNow = boat.GetComponent<BoatRefs>().masts.Where(m => m && m.sails.Count > 0 && !m.gameObject.activeInHierarchy).Select(m => m.name + " under " + FirstOff(m.transform)).ToArray();
                if (offNow.Length > 0) Plugin.Log?.LogWarning("Visible traders: plan " + plan.Name + " loaded with masts switched off: " + string.Join(", ", offNow));
                planLoaded = plan.Name; planWait = 2;
            }
            catch (Exception e) { Plugin.Log?.LogError("Visible traders: a sail plan failed: " + e); planLoaded = null; PutStockBack(); }
            finally { planWatch.Stop(); }
        }
        private static void PutStockBack()
        {
            int hull = planHull; planHull = -1; planLoaded = null;
            if (hull < 0 || planStock == null) return;
            try
            {
                var boat = Original(hull);
                var custom = boat ? boat.GetComponent<SaveableBoatCustomization>() : null;
                if (custom)
                {
                    if (planModData != null && GameState.modData != null) { GameState.modData.Clear(); foreach (var kv in planModData) GameState.modData[kv.Key] = kv.Value; }
                    custom.LoadData(TraderRigs.Clone(planStock));
                    int checks = 0;
                    if (checkInitialAngles != null)
                        foreach (var m in boat.GetComponent<BoatRefs>().masts)
                            if (m) foreach (var s in m.sails.ToList()) if (s) { m.StartCoroutine((System.Collections.IEnumerator)checkInitialAngles.Invoke(m, new object[] { s })); checks++; }
                    Plugin.Log?.LogInfo("Visible traders: hull " + hull + "'s own rig put back (" + planStock.sails.Count + " sails, " + checks + " swing checks started).");
                }
            }
            catch (Exception e) { Plugin.Log?.LogError("Visible traders: putting hull " + hull + "'s own rig back failed: " + e); }
            finally
            {
                if (planModData != null && GameState.modData != null) { GameState.modData.Clear(); foreach (var kv in planModData) GameState.modData[kv.Key] = kv.Value; }
                planModData = null; planStock = null;
            }
        }
        private static string FirstOff(Transform t) { string off = null; for (var x = t; x; x = x.parent) { if (!x.gameObject.activeSelf) off = x.name; if (x.GetComponent<BoatRefs>()) break; } return off ?? "none"; }
        private static void StopPlans(string why)
        {
            int left = planQueue.Count + (planLoaded != null ? 1 : 0);
            planQueue.Clear(); PutStockBack();
            if (left > 0) Plugin.Log?.LogWarning("Visible traders: " + left + " sail plans not taken (" + why + "); their traders keep the stock rig.");
        }

        internal static PurchasableBoat Original(int hull)
        {
            var objects = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentObjects() : null;
            var row = HullData.Row(hull);
            if (row != null && row.Object.Length > 0)
            {
                if (objects != null) foreach (var o in objects) if (o && o.name == row.Object && o.GetComponent<PurchasableBoat>() && o.GetComponent<BoatRefs>()) return o.GetComponent<PurchasableBoat>();
                return null;
            }
            var registered = objects != null && hull < objects.Length && objects[hull] ? objects[hull].GetComponent<PurchasableBoat>() : null;
            if (registered && registered.GetComponent<BoatRefs>()) return registered;
            foreach (var s in Resources.FindObjectsOfTypeAll<SaveableObject>())
                if (s && s.sceneIndex == hull && s.gameObject.scene.IsValid() && s.transform.root.gameObject.activeSelf && s.GetComponent<PurchasableBoat>() && s.GetComponent<BoatRefs>()) return s.GetComponent<PurchasableBoat>();
            return null;
        }
        internal static bool ActiveUnder(Transform t, Transform root) { for (var c = t; c && c != root; c = c.parent) if (!c.gameObject.activeSelf) return false; return true; }
        internal static int[] IndexPath(Transform t, Transform root) { var l = new List<int>(); for (var c = t; c && c != root; c = c.parent) l.Insert(0, c.GetSiblingIndex()); return l.ToArray(); }
        internal static Transform FindIndex(Transform root, int[] path) { var c = root; foreach (int i in path) { if (i >= c.childCount) return null; c = c.GetChild(i); } return c; }

        private sealed class SailData
        {
            internal int[] Path; internal string Kind = "none"; internal float Min, Max, Closest, CloseL = float.NaN; internal Vector3 Axis, InitEuler; internal Quaternion InitRot;
            internal bool Furled, Junk; internal Material Unfurled; internal int[] ClothPath;
        }
        private static List<SailData> ReadSails(PurchasableBoat boat, int hull, bool plan)
        {
            var list = new List<SailData>(); var root = boat.transform;
            var angles = root.GetComponentsInChildren<RopeControllerSailAngle>(true); var jibs = root.GetComponentsInChildren<RopeControllerSailAngleJib>(true);
            foreach (var s in root.GetComponentsInChildren<Sail>(true))
            {
                if (!ActiveUnder(s.transform, root)) continue;
                var h = s.GetComponent<HingeJoint>();
                var d = new SailData { Path = IndexPath(s.transform, root), Min = s.minAngle, Max = s.maxAngle };
                if (h) d.Axis = h.axis;
                var a = h ? angles.FirstOrDefault(c => c && c.sailHinge == h) : null;
                var j = h ? jibs.Where(c => c && c.jibAngleMaster && c.jibAngleMaster.sailHinge == h).ToArray() : new RopeControllerSailAngleJib[0];
                if (a)
                {
                    d.Kind = "angle"; d.Closest = a.limitBothClosestAngle; d.InitEuler = Fields.Get<Vector3>(a, "initialEulerAngles");
                    if (!plan && s.transform.parent && HullData.Range(hull, s.transform.parent.name, out var range)) { d.Min = range.x; d.Max = range.y; }
                }
                else if (j.Length > 0)
                {
                    d.Kind = "jib";
                    foreach (var c in j) if (c.side == RopeControllerSailAngleJib.JibWinch.left) d.CloseL = c.closestAngle;
                    d.InitRot = Fields.Get<Quaternion>(j[0].jibAngleMaster, "initialLocalRot");
                }
                else if (s.GetComponent<SquareAngleMaster>()) { d.Kind = "square"; d.Junk = Rules.JunkSquare(s.prefabIndex) || s.name.IndexOf("square junk", StringComparison.OrdinalIgnoreCase) >= 0; }
                var reef = s.GetComponent<ReefEffectAnimUniversal>();
                if (reef && s.cloth && reefFurled != null && (bool)reefFurled.GetValue(reef))
                {
                    d.Furled = true; d.Unfurled = reefMaterial?.GetValue(reef) as Material; d.ClothPath = IndexPath(s.cloth.transform, root);
                }
                list.Add(d);
            }
            return list;
        }

        private static SailRig Rig(Transform t, SailData d, Vector3 fwd, Vector3 right, bool allSquare)
        {
            var keep = t.localRotation;
            var rig = new SailRig { T = t, Rest = keep, Base = keep };
            if (d.Max > d.Min) { rig.Lo = d.Min; rig.Hi = d.Max; }
            if (d.Kind == "square") { var e = t.localEulerAngles; rig.Kind = d.Junk ? 1 : 3; rig.Yard = true; rig.Base = Quaternion.Euler(e.x, e.y, 0f); }
            else if (d.Kind == "angle")
            {
                var cur = t.localEulerAngles; float baseZ = d.InitEuler.sqrMagnitude < 1e-6f ? cur.z : d.InitEuler.z;
                rig.Kind = 1; rig.Base = Quaternion.Euler(cur.x, cur.y, baseZ); rig.Closest = Mathf.Abs(d.Closest);
            }
            else if (d.Kind == "jib")
            {
                rig.Kind = 2; rig.Base = d.InitRot.x == 0 && d.InitRot.y == 0 && d.InitRot.z == 0 && d.InitRot.w == 0 ? keep : d.InitRot; rig.Axis = d.Axis;
                rig.Closest = float.IsNaN(d.CloseL) ? 16f : Mathf.Abs(d.CloseL);
            }
            rig.Face = rig.Yard ? Vector3.right : Vector3.up;
            if (rig.Kind == 0) return rig;
            Vector3 Force() => rig.Yard ? t.right : t.up;
            if (rig.Kind != 3)
            {
                float across = -1f, from = rig.Yard ? -90f : rig.Lo, to = rig.Yard ? 90f : rig.Hi;
                for (float a = from; a <= to; a += .5f)
                {
                    t.localRotation = rig.Base * Quaternion.AngleAxis(a, rig.Axis);
                    var n = Force(); n.y = 0; if (n.magnitude < .3f) continue;
                    float x = Mathf.Abs(Vector3.Dot(n.normalized, right));
                    if (x > across) { across = x; rig.Zero = a; }
                }
            }
            float bestDrive = float.MinValue;
            foreach (float s in new[] { 1f, -1f })
            {
                t.localRotation = rig.Base * Quaternion.AngleAxis(rig.Zero + s * 30f, rig.Axis);
                var n = Force(); n.y = 0; n = n.normalized; if (Vector3.Dot(n, right) < 0) n = -n;
                float drive = Vector3.Dot(n, fwd);
                if (drive > bestDrive) { bestDrive = drive; rig.Star = s; }
            }
            t.localRotation = keep;
            float most = (float)(rig.Kind == 3 ? Rules.SquareBraceMost(allSquare) : Rules.TrimMost);
            foreach (int side in new[] { 1, -1 })
            {
                float a = rig.Zero + rig.Star * side * most;
                if (a < rig.Lo - .01f || a > rig.Hi + .01f) pastLimit.Add(d.Kind + " " + (side > 0 ? "starboard" : "port") + " " + most.ToString("F0") + " (range " + rig.Lo.ToString("F0") + ".." + rig.Hi.ToString("F0") + " about " + rig.Zero.ToString("F0") + ")");
            }
            return rig;
        }
        private static void ReadFace(SailRig rig, System.Text.StringBuilder why)
        {
            var cl = rig.T.GetComponentInChildren<Cloth>(true); var r = cl ? cl.GetComponent<SkinnedMeshRenderer>() : null; var m = r ? r.sharedMesh : null;
            string fail = !cl ? "no cloth" : !m ? "no mesh" : !m.isReadable ? "mesh not readable" : null;
            if (fail == null)
            {
                var p = m.vertices; var tris = m.triangles;
                Vector3 Tri(int i) => Vector3.Cross(p[tris[i + 1]] - p[tris[i]], p[tris[i + 2]] - p[tris[i]]);
                var refN = Vector3.zero; for (int i = 0; i + 2 < tris.Length; i += 3) { var c = Tri(i); if (c.sqrMagnitude > refN.sqrMagnitude) refN = c; }
                Vector3 sum = Vector3.zero; float area = 0;
                for (int i = 0; i + 2 < tris.Length; i += 3) { var c = Tri(i); if (Vector3.Dot(c, refN) > 0) { sum += c; area += c.magnitude; } }
                float flat = area > 1e-6f ? sum.magnitude / area : 0f;
                if (flat < .5f) fail = "flat " + flat.ToString("F2");
                else
                {
                    var bones = r.bones; var binds = m.bindposes; int b = r.rootBone ? Array.IndexOf(bones, r.rootBone) : -1;
                    if (b < 0 || b >= binds.Length) b = binds.Length > 0 && bones.Length > 0 && bones[0] ? 0 : -1;
                    var toWorld = b >= 0 ? bones[b].localToWorldMatrix * binds[b] : r.transform.localToWorldMatrix;
                    var world = toWorld.inverse.transpose.MultiplyVector(sum).normalized;
                    rig.Face = (Quaternion.Inverse(rig.T.rotation) * world).normalized;
                    var axis = rig.Yard ? rig.T.right : rig.T.up;
                    why.Append(rig.T.name + " " + (Mathf.Acos(Mathf.Min(1f, Mathf.Abs(Vector3.Dot(world, axis)))) * Mathf.Rad2Deg).ToString("F0") + " off its force axis (flat " + flat.ToString("F2") + ", " + (b >= 0 ? "bone " + bones[b].name : "its own transform") + ")");
                    return;
                }
            }
            why.Append(rig.T.name + " its force axis (" + fail + ")");
        }

        private static readonly List<string> pastLimit = new List<string>();
        private static Vector3[] LanternsOnMasts(PurchasableBoat boat, int hull, out string why)
        {
            var root = boat.transform; var refs = boat.GetComponent<BoatRefs>();
            var masts = (refs ? refs.masts : new Mast[0]).Where(m => m && m.gameObject.activeInHierarchy && !m.onlyStaysails &&
                m.name.IndexOf("stay", StringComparison.OrdinalIgnoreCase) < 0 && m.name.IndexOf("bowsprit", StringComparison.OrdinalIgnoreCase) < 0 &&
                m.name.IndexOf("extension", StringComparison.OrdinalIgnoreCase) < 0).ToList();
            var axes = masts.Select(m =>
            {
                Vector3 p = root.InverseTransformPoint(m.transform.position), u = root.InverseTransformDirection(m.transform.up);
                if (u.y < .7f) u = Vector3.up;
                return new double[] { p.x, p.y, p.z, u.x, u.y, u.z };
            }).ToList();
            var stock = HullData.Lanterns(hull).Select(v => new double[] { v.x, v.y, v.z }).ToList();
            var placed = Rules.LanternsOnMasts(stock, axes, stock.Count == 0 ? Rules.LanternHeight : double.NaN).Select(a => new Vector3((float)a[0], (float)a[1], (float)a[2])).ToArray();
            why = " on " + string.Join(", ", masts.Select(m => m.name).ToArray()) + " at " + string.Join(" ", placed.Select(v => v.ToString("F2")).ToArray());
            return placed;
        }

        private static HullTemplate MakeTemplate(int hull, string plan) => MakeTemplate(Original(hull), hull, plan, Rules.TraderKey(plan, hull), null);
        internal static HullTemplate MakeTemplate(PurchasableBoat boat, int hull, string plan, string key, IList<Transform> wheels)
        {
            if (!boat) { Plugin.Log?.LogWarning("Visible traders: hull " + hull + " not found in the scene."); return null; }
            var root = boat.transform;
            var sails = ReadSails(boat, hull, plan != null);
            pastLimit.Clear();
            string partsDiffer = "";
            if (plan != null && planOptions.TryGetValue(plan, out var used) && planStock != null)
                partsDiffer = string.Join(" ", Enumerable.Range(0, used.Length).Where(i => i >= planStock.partActiveOptions.Count || planStock.partActiveOptions[i] != used[i])
                    .Select(i => i + ":" + (i < planStock.partActiveOptions.Count ? planStock.partActiveOptions[i].ToString() : "-") + ">" + used[i]).ToArray());
            var wheel = wheels != null ? wheels.FirstOrDefault(w => w && ActiveUnder(w, root))
                : boat.GetComponentsInChildren<GPButtonSteeringWheel>(true).Where(w => ActiveUnder(w.transform, root)).Select(w => w.transform).FirstOrDefault();
            Vector3 wheelAt = wheel ? root.InverseTransformPoint(wheel.position) : HullData.Helm(hull) ?? new Vector3(0, 2, -HullData.Size(hull).x * .3f);
            var lanternAt = HullData.Lanterns(hull); string lanternWhy = "";
            if (plan != null || lanternAt.Length == 0) lanternAt = LanternsOnMasts(boat, hull, out lanternWhy);
            var copy = Object.Instantiate(boat.gameObject, holder.transform, true);
            copy.name = boat.gameObject.name + " (trader)";
            var t = new HullTemplate { Hull = hull, Plan = plan, Key = key, Root = copy };
            string build = plan ?? "stock";
            Vector3 fwd = copy.transform.forward, right = copy.transform.right; fwd.y = 0; right.y = 0; fwd.Normalize(); right.Normalize();
            var faces = new System.Text.StringBuilder();
            bool allSquare = Rules.AllSquare(sails.Select(d => d.Kind == "square" && !d.Junk ? 3 : 0));
            foreach (var d in sails)
            {
                var st = FindIndex(copy.transform, d.Path); if (!st) continue;
                var rig = Rig(st, d, fwd, right, allSquare); t.Sails.Add(rig);
                if (faces.Length > 0) faces.Append(", ");
                ReadFace(rig, faces);
                if (d.Furled && d.Unfurled && d.ClothPath != null)
                {
                    var cloth = FindIndex(copy.transform, d.ClothPath); var r = cloth ? cloth.GetComponent<Renderer>() : null;
                    if (r) r.sharedMaterial = d.Unfurled;
                    var reef = st.GetComponent<ReefEffectAnimUniversal>(); if (reef && reef.furledSail) reef.furledSail.enabled = false;
                }
            }
            int materials = HullStrip.OwnMaterials(copy, !FleetCopies.IsFleetClone(boat));
            var paper = AccessTools.Field(typeof(PurchasableBoat), "purchaseUI")?.GetValue(boat) as GameObject;
            bool paperOff = HullStrip.DropPaper(copy, root, paper);
            int ropes = HullStrip.DropMooring(copy);
            var hullForPlayer = copy.GetComponentsInChildren<HullPlayerCollider>(true).Select(p => p.GetComponent<MeshCollider>()).FirstOrDefault(m => m && m.sharedMesh);
            if (!hullForPlayer)
            {
                var sailRoots = copy.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToArray();
                hullForPlayer = copy.GetComponentsInChildren<MeshCollider>(true).Where(m => m.sharedMesh && !m.isTrigger && !m.name.Contains("walk") && !m.name.Contains("embark") && !sailRoots.Any(s => m.transform.IsChildOf(s)))
                    .OrderByDescending(HullStrip.Volume).FirstOrDefault();
            }
            var hullT = hullForPlayer ? hullForPlayer.transform : null;
            var playerHullMesh = hullForPlayer ? hullForPlayer.sharedMesh : null;
            int frozenRopes = HullStrip.DropClothRopes(copy);
            var notDrawn = HullStrip.ReefAndAnchorRopes(copy);
            {
                var sailRoots = copy.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToArray();
                foreach (var w in copy.GetComponentsInChildren<WindClothSimple>(true))
                {
                    if (!w.GetComponent<Cloth>() || sailRoots.Any(s => w.transform.IsChildOf(s))) continue;
                    int sail = w.sail ? t.Sails.FindIndex(s => s.T == w.sail.transform) : -1;
                    t.Flags.Add(new FlagRig { T = w.transform, Mult = w.staticMultiplier, Drive = w.shipRigidbody ? 0 : sail >= 0 ? 1 : 2, Sail = sail });
                }
            }
            int removed = HullStrip.Strip(copy);
            int dropped = HullStrip.DropParts(copy);
            int ropeLines = HullStrip.TrimRopes(copy, notDrawn, out int ropesOff, out int reefAnchor);
            int colliders = HullStrip.TrimColliders(copy);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true).Where(c => c.gameObject.layer == 8).ToList()) { Object.DestroyImmediate(c); colliders--; }
            int unbound = HullStrip.DropUnbound(copy);
            bool forPlayer = false;
            if (hullT && playerHullMesh)
            {
                var pc = new GameObject("player collider") { layer = PlayerHullLayer };
                pc.transform.SetParent(hullT, false);
                pc.AddComponent<MeshCollider>().sharedMesh = playerHullMesh;
                forPlayer = true;
            }
            else
            {
                var sailRoots = copy.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToArray();
                foreach (var c in copy.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && !sailRoots.Any(s => c.transform.IsChildOf(s))).ToList())
                {
                    var pc = new GameObject("player collider") { layer = PlayerHullLayer };
                    pc.transform.SetParent(c.transform, false);
                    if (c is BoxCollider b) { var n = pc.AddComponent<BoxCollider>(); n.center = b.center; n.size = b.size; }
                    else if (c is CapsuleCollider k) { var n = pc.AddComponent<CapsuleCollider>(); n.center = k.center; n.radius = k.radius; n.height = k.height; n.direction = k.direction; }
                    else if (c is SphereCollider s) { var n = pc.AddComponent<SphereCollider>(); n.center = s.center; n.radius = s.radius; }
                    else if (c is MeshCollider m && m.sharedMesh) { var n = pc.AddComponent<MeshCollider>(); n.sharedMesh = m.sharedMesh; n.convex = m.convex; }
                    else { Object.DestroyImmediate(pc); continue; }
                    forPlayer = true;
                }
            }
            t.Sails.RemoveAll(s => !s.T);
            t.AllSquare = Rules.AllSquare(t.Sails.Select(s => s.Kind));
            t.SquaresKept = Rules.SquaresKept(t.Sails.Select(s => s.Kind));
            foreach (var s in t.Sails) s.Path = IndexPath(s.T, copy.transform);
            t.Flags.RemoveAll(f => !f.T);
            foreach (var f in t.Flags) f.Path = IndexPath(f.T, copy.transform);
            var trimmed = t.Sails.Where(s => s.Kind == 1 || s.Kind == 2).OrderBy(s => s.Kind).ThenBy(s => copy.transform.InverseTransformPoint(s.T.position).z).ToList();
            for (int i = 0; i < trimmed.Count; i++) trimmed[i].Order = i;
            string trim = string.Join(", ", t.Sails.Select(s => s.T.name + " " + (s.Kind == 1 ? (s.Yard ? "fore-and-aft (junk square)" : "fore-and-aft") : s.Kind == 2 ? "jib" : s.Kind == 3 ? "square" : "none") +
                                                               (s.Order >= 0 ? " " + s.Order + ", in to " + s.Closest.ToString("F0") : "")).ToArray());
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) if (c.CompareTag("Boat")) c.tag = "Untagged";
            foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb.collisionDetectionMode == CollisionDetectionMode.Continuous || rb.collisionDetectionMode == CollisionDetectionMode.ContinuousDynamic)
                    rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None; rb.detectCollisions = true;
            }
            foreach (var s in copy.GetComponentsInChildren<Sail>(true)) s.enabled = false;
            foreach (var a in copy.GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.CullCompletely;
            if (helmsman)
            {
                var h = Object.Instantiate(helmsman, copy.transform, false); h.name = "helmsman"; h.SetActive(true);
                h.transform.localPosition = wheelAt + new Vector3(0f, -1f, -.7f); h.transform.localRotation = Quaternion.identity;
            }
            int lanternKind = Rules.TraderLantern(plan, hull);
            if (lanterns.TryGetValue(lanternKind, out var lantern) && lantern)
                foreach (var at in lanternAt)
                {
                    var l = Object.Instantiate(lantern, copy.transform, false); l.name = "lantern"; l.SetActive(true);
                    l.transform.localPosition = at - lanternBoxes[lanternKind].center; t.Lanterns++;
                }
            int merged = HullStrip.MergeStatic(copy, t);
            int undrawnOff = HullStrip.DropUndrawn(copy, out int undrawnEmpty);
            foreach (var s in t.Sails) s.Path = IndexPath(s.T, copy.transform);
            foreach (var f in t.Flags) f.Path = IndexPath(f.T, copy.transform);
            t.MergedPaths = HullStrip.mergedParts.Where(x => x).Select(x => IndexPath(x, copy.transform)).ToList();
            t.RendererOn = copy.GetComponentsInChildren<Renderer>(true).Select(r => r.enabled).ToArray();
            copy.SetActive(false);
            t.Report = "(" + build + ", from " + boat.name + (boat.gameObject.activeInHierarchy ? ", active" : ", inactive") + "): " + t.Sails.Count + " sails, " + removed + " components removed, " + dropped + " parts dropped, " + colliders + " solid colliders kept, " +
                       t.RendererOn.Length + " renderers (" + merged + " static parts merged: " + HullStrip.mergeWhy + "; never drawn taken off: " + undrawnOff + " renderers, " + undrawnEmpty + " empty objects), wheel at " + wheelAt.ToString("F2") + "; sail ranges " + string.Join(", ", sails.Select(s => s.Kind + " " + s.Min.ToString("F0") + ".." + s.Max.ToString("F0")).ToArray()) +
                       "; " + materials + " materials its own, " + ropes + " mooring parts and " + unbound + " meshes bound outside it taken off, ropes drawn " + ropeLines +
                       " (" + reefAnchor + " reef and anchor ropes and " + ropesOff + " not drawn on it taken off, " + frozenRopes + " cloth ropes as captured taken off), purchase paper " + (paperOff ? "taken off" : "none") +
                       ", player collider " + (forPlayer ? "yes" : "none") + ", lantern " + lanternKind + lanternWhy + "; drawn outside the hull: " + HullStrip.Outside(copy, hull) +
                       "; sails trimmed (kind, goosewing order from aft, sheeted in): " + trim + (t.AllSquare ? " (square sails only: never furled under way, furled at a berth or the anchorage, braced to " + Rules.AllSquareBraceMost.ToString("F0") + ")" : t.SquaresKept ? " (no jib: square sails set on the harbour legs)" : "") + "; their faces: " + faces +
                       "; trimmed past the range: " + (pastLimit.Count > 0 ? string.Join(", ", pastLimit.ToArray()) : "none") +
                       "; flags driven: " + (t.Flags.Count > 0 ? string.Join(", ", t.Flags.Select(f => f.T.name + " " + (f.Drive == 0 ? "its apparent wind" : f.Drive == 1 ? "sail " + f.Sail : "the wind") + " x" + f.Mult.ToString("F2")).ToArray()) : "none") + (plan != null ? "; parts unlike the stock rig: " + (partsDiffer.Length > 0 ? partsDiffer : "none") : "");
            return t;
        }
    }
    internal static class HullStrip
    {
        internal static bool MergeParts = true;
        internal static string mergeWhy = "";
        internal static List<Transform> mergedParts = new List<Transform>();
        internal static int MergeStatic(GameObject copy, HullTemplate t)
        {
            var root = copy.transform; mergeWhy = ""; mergedParts = new List<Transform>();
            if (copy.GetComponent<Animator>()) { mergeWhy = "an animator on the root"; return 0; }
            var moving = new HashSet<Transform>(t.Sails.Where(s => s.T).Select(s => s.T));
            foreach (var c in copy.GetComponentsInChildren<Sail>(true)) moving.Add(c.transform);
            foreach (var c in copy.GetComponentsInChildren<Cloth>(true)) moving.Add(c.transform);
            var sailTs = copy.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToList();
            foreach (var c in copy.GetComponentsInChildren<Animator>(true))
                if (sailTs.Count == 0 || !sailTs.All(s => s.IsChildOf(c.transform))) moving.Add(c.transform);
            foreach (var c in copy.GetComponentsInChildren<LODGroup>(true)) moving.Add(c.transform);
            foreach (var c in copy.GetComponentsInChildren<RopeEffect>(true)) { moving.Add(c.transform); if (c.attachment) moving.Add(c.attachment); }
            foreach (var c in copy.GetComponentsInChildren<ReefEffectAnimUniversal>(true)) if (c.furledSail) moving.Add(c.furledSail.transform);
            var culprits = new Dictionary<string, int>();
            bool Moves(Transform x)
            {
                for (; x && x != root; x = x.parent)
                    if (moving.Contains(x) || x.name == "lantern" || x.name == "helmsman")
                    {
                        string why = x.name + (x.GetComponent<Animator>() ? " (animator)" : x.GetComponent<LODGroup>() ? " (LOD group)" : x.GetComponent<Sail>() ? " (sail)" : x.GetComponent<Cloth>() ? " (cloth)" : "");
                        culprits[why] = culprits.TryGetValue(why, out int n) ? n + 1 : 1; return true;
                    }
                return false;
            }
            bool Plain(GameObject g) { foreach (var k in g.GetComponents<Component>()) if (!(k is Transform || k is MeshFilter || k is MeshRenderer || k is Collider)) return false; return true; }
            var toRoot = root.worldToLocalMatrix;
            var groups = new Dictionary<string, List<CombineInstance>>(); var looks = new Dictionary<string, MeshRenderer>(); var parts = new List<MeshRenderer>();
            int off = 0, notPlain = 0, moves = 0, unreadable = 0, odd = 0, mirrored = 0;
            foreach (var r in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetType() != typeof(MeshRenderer) || !r.enabled || !TraderHulls.ActiveUnder(r.transform, root)) { off++; continue; }
                if (!Plain(r.gameObject)) { notPlain++; continue; }
                if (Moves(r.transform)) { moves++; continue; }
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh; var mats = r.sharedMaterials;
                if (mesh && !mesh.isReadable) { unreadable++; continue; }
                if (!mesh || mesh.subMeshCount != mats.Length || mats.Any(m => !m)) { odd++; continue; }
                var m4 = toRoot * r.transform.localToWorldMatrix;
                if (m4.determinant <= 0) { mirrored++; continue; }
                for (int s = 0; s < mats.Length; s++)
                {
                    string key = mats[s].GetInstanceID() + "|" + (int)r.shadowCastingMode + "|" + r.receiveShadows + "|" + (int)r.lightProbeUsage + "|" + (int)r.reflectionProbeUsage + "|" + r.gameObject.layer;
                    if (!groups.TryGetValue(key, out var list)) { groups[key] = list = new List<CombineInstance>(); looks[key] = r; }
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = m4 });
                }
                parts.Add(r);
            }
            mergeWhy = parts.Count + " mergeable; left apart: " + off + " off, " + notPlain + " with scripts or other parts, " + moves + " moving or switched, " + unreadable +
                       " meshes not readable, " + odd + " without a mesh or a material per sub-mesh, " + mirrored + " mirrored; moving under " +
                       string.Join(", ", culprits.OrderByDescending(k => k.Value).Take(6).Select(k => k.Key + " x" + k.Value).ToArray());
            if (!MergeParts || parts.Count < 2) return 0;
            foreach (var g in groups)
            {
                var look = looks[g.Key]; var mat = look.sharedMaterials[g.Value[0].subMeshIndex];
                var mesh = new Mesh { name = "merged " + mat.name };
                if (g.Value.Sum(c => (long)c.mesh.vertexCount) > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
#pragma warning disable SW043
                mesh.CombineMeshes(g.Value.ToArray(), true, true);
#pragma warning restore SW043
                var go = new GameObject(mesh.name) { layer = look.gameObject.layer };
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = look.shadowCastingMode; mr.receiveShadows = look.receiveShadows; mr.lightProbeUsage = look.lightProbeUsage; mr.reflectionProbeUsage = look.reflectionProbeUsage;
            }
            mergedParts = parts.Select(r => r.transform).ToList();
            foreach (var r in parts) Object.DestroyImmediate(r);
            return parts.Count;
        }
        internal static int DropUndrawn(GameObject copy, out int empty)
        {
            var root = copy.transform; int off = 0; empty = 0;
            var read = new HashSet<Object>();
            foreach (var c in copy.GetComponentsInChildren<Component>(true)) if (c) MarkReads(c, read);
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (r.enabled && TraderHulls.ActiveUnder(r.transform, root)) continue;
                if (read.Contains(r) || read.Contains(r.gameObject)) continue;
                bool plain = true;
                foreach (var k in r.GetComponents<Component>()) if (!(k is Transform || k is MeshFilter || k is MeshRenderer || k is SkinnedMeshRenderer)) { plain = false; break; }
                if (!plain) continue;
                Object.DestroyImmediate(r); off++;
            }
            foreach (var f in copy.GetComponentsInChildren<MeshFilter>(true)) if (!f.GetComponent<Renderer>() && !read.Contains(f)) Object.DestroyImmediate(f);
            read.Clear();
            foreach (var c in copy.GetComponentsInChildren<Component>(true)) if (c) MarkReads(c, read);
            var all = copy.GetComponentsInChildren<Transform>(true);
            for (int i = all.Length - 1; i >= 0; i--)
            {
                var t = all[i];
                if (t == root || t.childCount > 0 || t.GetComponents<Component>().Length > 1 || read.Contains(t) || read.Contains(t.gameObject)) continue;
                Object.DestroyImmediate(t.gameObject); empty++;
            }
            return off;
        }
        private static readonly Dictionary<Type, System.Reflection.FieldInfo[]> scriptFields = new Dictionary<Type, System.Reflection.FieldInfo[]>();
        private static System.Reflection.FieldInfo[] ScriptFields(Type type)
        {
            if (scriptFields.TryGetValue(type, out var known)) return known;
            var list = new List<System.Reflection.FieldInfo>();
            for (var t = type; t != null && t != typeof(MonoBehaviour) && t != typeof(object); t = t.BaseType)
                list.AddRange(t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly));
            return scriptFields[type] = list.Where(f => !f.FieldType.IsPrimitive && !f.FieldType.IsEnum && f.FieldType != typeof(string)).ToArray();
        }
        private static void MarkRead(Object o, HashSet<Object> read)
        {
            if (!o) return;
            read.Add(o);
            if (o is Component c) { read.Add(c.gameObject); read.Add(c.transform); }
            else if (o is GameObject g) read.Add(g.transform);
        }
        private static void MarkValue(object value, HashSet<Object> read, int depth)
        {
            if (value == null) return;
            if (value is Object o) { MarkRead(o, read); return; }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is string || value is Delegate) return;
            if (value is System.Collections.IEnumerable list)
            {
                var element = type.GetElementType();
                if (element != null && element.IsValueType && (element.IsPrimitive || element.Namespace == "UnityEngine")) return;
                foreach (var x in list) MarkValue(x, read, depth);
                return;
            }
            if (depth < 3 && type.IsSerializable && type.Namespace != "UnityEngine")
                foreach (var f in ScriptFields(type)) { object v; try { v = f.GetValue(value); } catch { continue; } MarkValue(v, read, depth + 1); }
        }
        private static void MarkReads(Component c, HashSet<Object> read)
        {
            if (c is SkinnedMeshRenderer s) { foreach (var b in s.bones) MarkRead(b, read); MarkRead(s.rootBone, read); return; }
            if (c is Cloth k)
            {
                if (k.capsuleColliders != null) foreach (var x in k.capsuleColliders) MarkRead(x, read);
                if (k.sphereColliders != null) foreach (var p in k.sphereColliders) { MarkRead(p.first, read); MarkRead(p.second, read); }
                return;
            }
            if (c is LODGroup l) { foreach (var lod in l.GetLODs()) if (lod.renderers != null) foreach (var r in lod.renderers) MarkRead(r, read); return; }
            if (c is Joint j) { MarkRead(j.connectedBody, read); return; }
            if (!(c is MonoBehaviour)) return;
            foreach (var f in ScriptFields(c.GetType())) { object v; try { v = f.GetValue(c); } catch { continue; } MarkValue(v, read, 0); }
        }
        internal static int OwnMaterials(GameObject copy, bool stock)
        {
            var own = new Dictionary<Material, Material>();
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i]) continue;
                    if (!own.TryGetValue(mats[i], out var m))
                    {
                        m = new Material(mats[i]); m.name = mats[i].name + " (trader)"; own[mats[i]] = m;
                        if (stock) WoodEntry.CustomShipPaintCompat.Unswap(m);
                    }
                    mats[i] = m; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            foreach (var c in copy.GetComponentsInChildren<CleanableObject>(true))
            {
                var r = c.GetComponent<Renderer>(); if (!r || !r.sharedMaterial) continue;
                r.sharedMaterial.mainTexture = TraderHulls.cleanDirt;
            }
            foreach (var d in copy.GetComponentsInChildren<HullDamageTexture>(true))
            {
                var r = d.GetComponent<Renderer>(); if (!r || !r.sharedMaterial || !RefsDirectory.instance) continue;
                var colour = RefsDirectory.instance.caulkColor;
                colour.a = (d.alphaCurve != null ? d.alphaCurve.Evaluate(0f) : 0f) * .75f;
                r.sharedMaterial.SetColor("_Color", colour);
            }
            return own.Count;
        }
        internal static void Unpaint()
        {
            var before = WoodEntry.CustomShipPaintCompat.Before; HashSet<Transform> roots = null;
            foreach (var t in TraderHulls.templates.Values)
            {
                if (t.Fleet || !t.Root) continue;
                WoodEntry.CustomShipPaintCompat.Unswap(t.Root);
                if (before != null && before.Count > 0) (roots ?? (roots = new HashSet<Transform>())).Add(t.Root.transform);
            }
            if (roots == null) return;
            foreach (var list in TraderHulls.pool.Values) foreach (var c in list) if (c.Go && c.Template != null && !c.Template.Fleet) roots.Add(c.Go.transform);
            foreach (var kv in before)
            {
                var r = kv.Key; if (!r || kv.Value == null) continue;
                var x = r.transform; while (x && !roots.Contains(x)) x = x.parent;
                if (!x) continue;
                foreach (var m in r.sharedMaterials) if (m && m.name.EndsWith(" (override)", StringComparison.Ordinal) && Array.IndexOf(kv.Value, m) < 0) Object.Destroy(m);
                r.sharedMaterials = kv.Value;
            }
        }
        internal static int DropMooring(GameObject copy)
        {
            var parts = new HashSet<GameObject>();
            foreach (var s in copy.GetComponentsInChildren<MooringSet>(true))
            {
                var top = s.transform; while (top.parent && top.parent != copy.transform) top = top.parent;
                parts.Add(top.parent == copy.transform && top.name.IndexOf("mooring", StringComparison.OrdinalIgnoreCase) >= 0 ? top.gameObject : s.gameObject);
            }
            foreach (var r in copy.GetComponentsInChildren<PickupableBoatMooringRope>(true)) parts.Add(r.gameObject);
            foreach (var a in copy.GetComponentsInChildren<MooringRopeLengthAdjuster>(true)) parts.Add(a.gameObject);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("mooring_rope")) parts.Add(t.gameObject);
            int n = 0;
            foreach (var g in parts) if (g && g != copy && !parts.Any(p => p && p != g && g.transform.IsChildOf(p.transform))) { Object.DestroyImmediate(g); n++; }
            return n;
        }
        internal static bool DropPaper(GameObject copy, Transform original, GameObject paper)
        {
            var signs = new List<Transform>();
            if (paper && paper.transform.IsChildOf(original)) { var t = TraderHulls.FindIndex(copy.transform, TraderHulls.IndexPath(paper.transform, original)); if (t) signs.Add(t); }
            signs.AddRange(copy.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("purchase boat UI")));
            int n = 0;
            foreach (var t in signs.Distinct().ToList()) if (t && t != copy.transform) { Object.DestroyImmediate(t.gameObject); n++; }
            return n > 0;
        }
        internal static int DropUnbound(GameObject copy)
        {
            int n = 0;
            foreach (var s in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool outside = s.rootBone && !s.rootBone.IsChildOf(copy.transform);
                if (!outside && s.bones != null) foreach (var b in s.bones) if (b && !b.IsChildOf(copy.transform)) { outside = true; break; }
                if (outside) { Object.DestroyImmediate(s); n++; }
            }
            return n;
        }
        internal static int DropClothRopes(GameObject copy)
        {
            int n = 0;
            foreach (var c in copy.GetComponentsInChildren<ClothRope>(true).ToList()) if (c && c.gameObject != copy) { Object.DestroyImmediate(c.gameObject); n++; }
            return n;
        }
        private static readonly System.Reflection.FieldInfo anchorRopeField = AccessTools.Field(typeof(RopeControllerAnchor), "anchorRope");
        internal static HashSet<RopeEffect> ReefAndAnchorRopes(GameObject copy)
        {
            var set = new HashSet<RopeEffect>();
            void Add(Component c) { var r = c ? c.GetComponent<RopeEffect>() : null; if (r) set.Add(r); }
            foreach (var c in copy.GetComponentsInChildren<RopeControllerSailReef>(true)) Add(c);
            foreach (var c in copy.GetComponentsInChildren<RopeControllerAnchor>(true)) { Add(c); if (anchorRopeField?.GetValue(c) is RopeEffect a && a) set.Add(a); }
            foreach (var s in copy.GetComponentsInChildren<SailConnections>(true)) { Add(s.reefController); Add(s.mastReefAttachment); Add(s.mastReefAttExtension); }
            return set;
        }
        internal static int TrimRopes(GameObject copy, HashSet<RopeEffect> notDrawn, out int off, out int reefAnchor)
        {
            off = 0; reefAnchor = 0; int kept = 0; var root = copy.transform;
            foreach (var r in copy.GetComponentsInChildren<RopeEffect>(true))
            {
                var a = r.attachment;
                if (notDrawn.Contains(r))
                {
                    var line = r.GetComponent<LineRenderer>();
                    Object.DestroyImmediate(r); if (line) Object.DestroyImmediate(line);
                    reefAnchor++; continue;
                }
                if (!TraderHulls.ActiveUnder(r.transform, root) || !a || !a.IsChildOf(root) || !TraderHulls.ActiveUnder(a, root))
                {
                    var line = r.GetComponent<LineRenderer>();
                    Object.DestroyImmediate(r); if (line) Object.DestroyImmediate(line);
                    off++; continue;
                }
                r.currentRopeLength = 1f; r.totalRopeLength = 1f;
                kept++;
            }
            foreach (var l in copy.GetComponentsInChildren<LineRenderer>(true)) if (!l.GetComponent<RopeEffect>()) { Object.DestroyImmediate(l); off++; }
            return kept;
        }
        internal static string Outside(GameObject copy, int hull)
        {
            var size = HullData.Size(hull); var sails = copy.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToArray();
            var names = new List<string>();
            foreach (var mf in copy.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || sails.Any(s => mf.transform.IsChildOf(s))) continue;
                var b = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var p = copy.transform.InverseTransformPoint(mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
                    if (Mathf.Abs(p.x) > size.y / 2 + 3f || Mathf.Abs(p.z) > size.x / 2 + 3f) { names.Add(mf.name); break; }
                }
            }
            return names.Count == 0 ? "none" : names.Count + " (" + string.Join(", ", names.Take(8).ToArray()) + ")";
        }

        internal static int Strip(GameObject root)
        {
            int destroyed = 0;
            for (int pass = 0; pass < 6; pass++)
            {
                int now = 0;
                foreach (var c in root.GetComponentsInChildren<Component>(true))
                {
                    if (!c || c is Transform || Wanted(c, root) || Required(c)) continue;
                    try { Object.DestroyImmediate(c); if (!c) now++; } catch { }
                }
                destroyed += now; if (now == 0) break;
            }
            return destroyed;
        }
        private static readonly Dictionary<Type, Type[]> requires = new Dictionary<Type, Type[]>();
        private static Type[] Requires(Type t)
        {
            if (requires.TryGetValue(t, out var r)) return r;
            var list = new List<Type>();
            foreach (var a in t.GetCustomAttributes(typeof(RequireComponent), true))
            {
                var q = (RequireComponent)a;
                if (q.m_Type0 != null) list.Add(q.m_Type0); if (q.m_Type1 != null) list.Add(q.m_Type1); if (q.m_Type2 != null) list.Add(q.m_Type2);
            }
            return requires[t] = list.ToArray();
        }
        private static readonly List<Component> siblings = new List<Component>();
        internal static bool Required(Component c)
        {
            var type = c.GetType();
            c.GetComponents(siblings);
            foreach (var other in siblings)
            {
                if (!other || other == c) continue;
                foreach (var need in Requires(other.GetType())) if (need.IsAssignableFrom(type)) return true;
            }
            return false;
        }
        private static bool Wanted(Component c, GameObject root)
        {
            string n = c.GetType().Name;
            if (c is Collider col) return !col.isTrigger;
            if (c is Rigidbody) return c.gameObject == root || c.GetComponent<Sail>();
            if (c is HingeJoint) return c.GetComponent<Sail>();
            if (c is Joint) return false;
            if (TraderHulls.Keep.Contains(n)) return true;
            return c.GetType().Assembly.GetName().Name == "Crest" && n.StartsWith("Register");
        }
        internal static int DropParts(GameObject root)
        {
            var sailRoots = root.GetComponentsInChildren<Sail>(true).Select(s => s.transform).ToArray();
            var off = root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform && !t.gameObject.activeSelf && TraderHulls.ActiveUnder(t.parent, root.transform) &&
                !sailRoots.Any(s => t.IsChildOf(s))).ToList();
            foreach (var t in off) if (t) Object.DestroyImmediate(t.gameObject);
            int huge = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf || !mf.sharedMesh) continue;
                var b = mf.sharedMesh.bounds; var s = mf.transform.lossyScale;
                var size = Vector3.Scale(b.size, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
                if (size.magnitude > 200f || (root.transform.InverseTransformPoint(mf.transform.TransformPoint(b.center))).magnitude > 200f) { Object.DestroyImmediate(mf.gameObject); huge++; }
            }
            return off.Count + huge;
        }
        internal static int TrimColliders(GameObject root)
        {
            var body = root.GetComponent<Rigidbody>();
            var all = root.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToList();
            var keep = new HashSet<Collider>();
            var capsule = root.GetComponents<CapsuleCollider>().FirstOrDefault(c => !c.isTrigger); if (capsule) keep.Add(capsule);
            foreach (var cl in root.GetComponentsInChildren<Cloth>(true))
            {
                if (cl.capsuleColliders != null) foreach (var c in cl.capsuleColliders) if (c) keep.Add(c);
                if (cl.sphereColliders != null) foreach (var p in cl.sphereColliders) { if (p.first) keep.Add(p.first); if (p.second) keep.Add(p.second); }
            }
            foreach (var c in all.Where(c => !keep.Contains(c) && !Parent<Sail>(c.transform, root.transform) && Parent<Rigidbody>(c.transform, root.transform) == body)
                                 .OrderByDescending(Volume).Take(15)) keep.Add(c);
            foreach (var c in all) if (!keep.Contains(c)) Object.DestroyImmediate(c);
            return keep.Count;
        }
        private static T Parent<T>(Transform t, Transform root) where T : Component
        {
            for (var c = t; c; c = c.parent) { var k = c.GetComponent<T>(); if (k) return k; if (c == root) break; }
            return null;
        }
        internal static float Volume(Collider c)
        {
            var s = c.transform.lossyScale; float k = Mathf.Abs(s.x * s.y * s.z);
            if (c is BoxCollider b) return b.size.x * b.size.y * b.size.z * k;
            if (c is CapsuleCollider cp) return Mathf.PI * cp.radius * cp.radius * cp.height * k;
            if (c is SphereCollider sp) return 4.2f * sp.radius * sp.radius * sp.radius * k;
            if (c is MeshCollider m && m.sharedMesh) { var z = m.sharedMesh.bounds.size; return z.x * z.y * z.z * k; }
            return 0;
        }
    }
    internal static class TraderOutfits
    {
        internal sealed class Outfit { internal int Kind; internal int[] Parts; internal Material[][] Materials; internal Mesh[] Meshes; internal string From; internal Mesh Mesh; internal Material[] MeshMaterials; internal bool Woman; }
        private static readonly List<Outfit> outfits = new List<Outfit>();
        private static readonly Dictionary<string, int> lookPieces = new Dictionary<string, int>();
        private static readonly Dictionary<int, Outfit> looks = new Dictionary<int, Outfit>();
        private static string[] helmParts = new string[0];
        private static Mesh[] helmMeshes = new Mesh[0];
        internal static GameObject helmRig;
        internal static string outfitReport = "no outfits read";
        internal static IList<Outfit> Outfits => outfits;
        private static Transform NpcRoot(Transform t) { for (var c = t; c; c = c.parent) if (c.Find("Modular_Characters")) return c; return null; }
        private static string PathUnder(Transform t, Transform root) { var l = new List<string>(); for (var c = t; c && c != root; c = c.parent) l.Insert(0, c.name); return string.Join("/", l.ToArray()); }
        private static IEnumerable<SkinnedMeshRenderer> Clothes(Transform root) { var mc = root.Find("Modular_Characters"); return mc ? mc.GetComponentsInChildren<SkinnedMeshRenderer>(true) : Enumerable.Empty<SkinnedMeshRenderer>(); }
        internal static GameObject HelmsmanTemplate()
        {
            NPCAnimations source = null;
            foreach (var b in Resources.FindObjectsOfTypeAll<NPCBoatController>())
            {
                if (!b || !b.gameObject.scene.IsValid()) continue;
                source = b.GetComponentsInChildren<NPCAnimations>(true).FirstOrDefault(); if (source) break;
            }
            if (!source) return null;
            outfits.Clear(); helmParts = new string[0]; lookPieces.Clear(); looks.Clear();
            Transform rootT = NpcRoot(source.transform);
            if (!rootT) { rootT = source.transform; for (var c = source.transform; c; c = c.parent) if (c.name == "Modular NPC") { rootT = c; break; } }
            var read = new List<KeyValuePair<string[], Material[][]>>(); var froms = new List<string>(); var meshes = new List<Mesh[]>(); var boneCounts = new List<int[]>(); var keys = new HashSet<string>(); int npcs = 0;
            if (NpcRoot(source.transform))
                foreach (var npc in Resources.FindObjectsOfTypeAll<NPCAnimations>())
                {
                    if (!npc || npc.gameObject.scene != rootT.gameObject.scene) continue;
                    var root = NpcRoot(npc.transform); if (!root) continue;
                    var worn = Clothes(root).Where(r => r.sharedMesh && TraderHulls.ActiveUnder(r.transform, root)).Select(r => new KeyValuePair<string, SkinnedMeshRenderer>(PathUnder(r.transform, root), r)).OrderBy(p => p.Key, StringComparer.Ordinal).ToList();
                    if (worn.Count == 0) continue;
                    npcs++;
                    string key = string.Join("|", worn.Select(p => p.Key + "=" + string.Join(",", p.Value.sharedMaterials.Select(m => m ? m.GetInstanceID().ToString() : "-").ToArray())).ToArray());
                    if (!keys.Add(key)) continue;
                    read.Add(new KeyValuePair<string[], Material[][]>(worn.Select(p => p.Key).ToArray(), worn.Select(p => p.Value.sharedMaterials).ToArray()));
                    meshes.Add(worn.Select(p => p.Value.sharedMesh).ToArray()); boneCounts.Add(worn.Select(p => p.Value.bones.Length).ToArray());
                    froms.Add(root.parent ? root.parent.name : root.name);
                }
            var go = Object.Instantiate(rootT.gameObject, TraderHulls.holder.transform, false); go.name = "helmsman template";
            bool modular = go.transform.Find("Modular_Characters");
            if (modular) foreach (var child in go.transform.Cast<Transform>().ToList()) if (child.name != "Modular_Characters" && child.name != "Root") Object.DestroyImmediate(child.gameObject);
            foreach (var c in go.GetComponentsInChildren<Component>(true))
                if (c && !(c is Transform) && !(c is Renderer) && !(c is MeshFilter) && !HullStrip.Required(c)) { try { Object.DestroyImmediate(c); } catch { } }
            if (modular && read.Count > 0)
            {
                var mine = new Dictionary<string, SkinnedMeshRenderer>(); int twins = 0;
                foreach (var r in Clothes(go.transform)) { string p = PathUnder(r.transform, go.transform); if (mine.ContainsKey(p)) twins++; else mine[p] = r; }
                var wanted = new HashSet<string>(read.SelectMany(o => o.Key));
                var pathOf = new Dictionary<string, string>(); foreach (var p in mine.Keys) pathOf[Piece(p)] = p;
                var forLooks = new HashSet<string>(Content.Traders.Looks.SelectMany(l => l.Pieces)); int worn = wanted.Count(mine.ContainsKey);
                foreach (string piece in forLooks) if (pathOf.TryGetValue(piece, out string at)) wanted.Add(at);
                foreach (var p in mine) if (!wanted.Contains(p.Key) && p.Value && p.Value.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(r => r == p.Value)) Object.DestroyImmediate(p.Value.gameObject);
                helmParts = wanted.Where(mine.ContainsKey).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                var index = new Dictionary<string, int>(); for (int i = 0; i < helmParts.Length; i++) index[helmParts[i]] = i;
                foreach (string piece in forLooks) if (pathOf.TryGetValue(piece, out string at)) lookPieces[piece] = index[at];
                int unlike = 0, missing = 0, unfit = 0;
                for (int o = 0; o < read.Count; o++)
                {
                    var paths = read[o].Key;
                    if (paths.Any(p => !index.ContainsKey(p))) { missing++; continue; }
                    var own = new Mesh[paths.Length];
                    for (int k = 0; k < paths.Length; k++)
                        if (meshes[o][k] != mine[paths[k]].sharedMesh) { unlike++; if (boneCounts[o][k] == mine[paths[k]].bones.Length) own[k] = meshes[o][k]; else unfit++; }
                    var mats = read[o].Value;
                    outfits.Add(new Outfit { Parts = paths.Select(p => index[p]).ToArray(), Materials = mats, Meshes = own, From = froms[o], Woman = paths.Any(WomanPath),
                                             Kind = Rules.OutfitKind(mats.Select(m => m.Length > 0 && m[0] ? m[0].name : null)) });
                }
                helmMeshes = helmParts.Select(p => mine[p].sharedMesh).ToArray();
                foreach (var p in helmParts)
                {
                    var r = mine[p];
                    for (var c = r.transform.parent; c && c != go.transform; c = c.parent) if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);
                    r.gameObject.SetActive(false); r.enabled = true;
                }
                outfitReport = outfits.Count + " outfits from " + npcs + " NPCs (" + string.Join(", ", Enumerable.Range(-1, 7).Select(k => (k < 0 ? "unknown" : Rules.OutfitNames[k]) + " " + outfits.Count(x => x.Kind == k)).ToArray()) +
                               "), women " + outfits.Count(x => x.Woman) + ", " + helmParts.Length + " of " + mine.Count + " parts kept (" + (helmParts.Length - worn) + " of them for the traders' looks alone)" + (lookPieces.Count < forLooks.Count ? ", " + (forLooks.Count - lookPieces.Count) + " pieces of the traders' looks not in the model" : "") + (missing > 0 ? ", " + missing + " outfits with parts the helmsman lacks dropped" : "") + ", meshes unlike the helmsman's " + unlike + " (worn as the NPC's own but " + unfit + " of another rig)" + (twins > 0 ? ", " + twins + " parts named alike" : "");
            }
            else
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && !t.gameObject.activeSelf && TraderHulls.ActiveUnder(t.parent, go.transform)).ToList())
                    if (t) Object.DestroyImmediate(t.gameObject);
                outfitReport = "no outfits read (his own clothes)";
            }
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            if (outfits.Count == 0) return go;
            var first = go.transform.Find(helmParts[0]).GetComponent<Renderer>();
            var rigHolder = new GameObject("EconomyOverhaul helmsman rig"); Object.DontDestroyOnLoad(rigHolder);
            go.transform.SetParent(rigHolder.transform, false); go.SetActive(true); helmRig = go;
            var plain = new GameObject("helmsman template") { layer = first.gameObject.layer };
            plain.transform.SetParent(TraderHulls.holder.transform, false);
            plain.AddComponent<MeshFilter>();
            var look = plain.AddComponent<MeshRenderer>();
            look.shadowCastingMode = first.shadowCastingMode; look.receiveShadows = first.receiveShadows; look.lightProbeUsage = first.lightProbeUsage; look.reflectionProbeUsage = first.reflectionProbeUsage;
            return plain;
        }
        internal static void Dress(TraderCopy c, int outfit)
        {
            if (!c.HelmLook || outfit < 0 || outfit >= outfits.Count) return;
            var o = outfits[outfit];
            if (!o.Mesh) BakeOutfit(o, outfit);
            c.HelmLook.sharedMesh = o.Mesh; c.HelmRenderer.sharedMaterials = o.MeshMaterials;
            c.Outfit = outfit;
        }
        private static bool WomanPath(string path) => path.Contains("/Female_Parts/");
        private static string Piece(string path)
        {
            int end = path.Length, start = end; while (start > 0 && char.IsDigit(path[start - 1])) start--;
            var bits = path.Split('/'); return (bits.Length > 1 ? bits[bits.Length - 2] : "") + " " + (start < end && int.TryParse(path.Substring(start), out int number) ? number : -1);
        }
        internal static Outfit LookOutfit(int look)
        {
            var row = Content.Traders.Look(look); if (row == null || outfits.Count == 0) return null;
            if (looks.TryGetValue(look, out var made)) return made;
            var parts = row.Pieces.Where(lookPieces.ContainsKey).Select(p => lookPieces[p]).ToArray(); if (parts.Length == 0) return null;
            var cloth = (outfits.FirstOrDefault(o => o.Kind == row.Style) ?? outfits[0]).Materials[0];
            made = new Outfit { Kind = row.Style, Woman = row.Woman, Parts = parts, Materials = parts.Select(p => cloth).ToArray(), From = LookText(look) };
            looks[look] = made; return made;
        }
        internal static bool DressLook(TraderCopy c, int look)
        {
            if (c == null || !c.HelmLook) return false;
            var o = LookOutfit(look); if (o == null) return false;
            if (!o.Mesh) BakeOutfit(o, look);
            c.HelmLook.sharedMesh = o.Mesh; c.HelmRenderer.sharedMaterials = o.MeshMaterials;
            c.Outfit = -1; return true;
        }
        internal static int LooksHeld => looks.Count;
        internal static void KeepLooks(ICollection<int> live)
        {
            if (looks.Count == 0) return;
            foreach (int look in looks.Keys.Where(k => !live.Contains(k)).ToList())
            {
                var mesh = looks[look].Mesh; if (mesh && TraderHulls.Copies.Any(c => c.HelmLook && c.HelmLook.sharedMesh == mesh)) continue;
                if (mesh) Object.Destroy(mesh);
                looks.Remove(look);
            }
        }
        internal static string LookText(int look)
        {
            var row = Content.Traders.Look(look); if (row == null) return "none";
            return "region " + row.Region + " " + (row.Woman ? "W" : "M") + (Array.IndexOf(Content.Traders.LooksOf(row.Region, row.Woman), look) + 1) + " (" + Rules.OutfitNames[row.Style] + ")";
        }
        internal static bool DressWhole(Transform modelRoot, int outfit)
        {
            if (!modelRoot || outfit < 0 || outfit >= outfits.Count || helmParts.Length == 0) return false;
            var o = outfits[outfit];
            foreach (var s in Clothes(modelRoot)) s.gameObject.SetActive(false);
            for (int k = 0; k < o.Parts.Length; k++)
            {
                var part = modelRoot.Find(helmParts[o.Parts[k]]); var s = part ? part.GetComponent<SkinnedMeshRenderer>() : null; if (!s) continue;
                if (o.Meshes != null && k < o.Meshes.Length && o.Meshes[k]) s.sharedMesh = o.Meshes[k];
                s.sharedMaterials = o.Materials[k]; part.gameObject.SetActive(true);
            }
            return true;
        }
        internal static void OwnClothes(Transform model)
        {
            foreach (var g in model.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
            var clothes = model.Find("Modular_Characters"); if (!clothes) return;
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.transform.IsChildOf(clothes)) s.enabled = true; else Object.DestroyImmediate(s.gameObject);
        }
        private const float BoneApart = 10f, LeanRoom = .2f;
        internal static Mesh Merge(Transform model)
        {
            var clothes = model.Find("Modular_Characters"); var person = model.GetComponent<NPCAnimations>(); if (!clothes || !person) return null;
            var worn = clothes.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(s => s.sharedMesh).ToList(); if (worn.Count < 2) return null;
            var turning = person.breatheParts.Concat(person.lockParts).Concat(new[] { person.head }).Where(t => t).Distinct().OrderBy(t => t.GetComponentsInParent<Transform>(true).Length).ToArray();
            var first = worn[0]; var cloth = first.sharedMaterial;
            if (!cloth || turning.Length != 3 || !turning[1].IsChildOf(turning[0]) || !turning[2].IsChildOf(turning[1]) ||
                worn.Any(s => s.sharedMaterials.Length != 1 || s.sharedMaterial != cloth || s.sharedMesh.subMeshCount != 1 || s.HasPropertyBlock())) return null;
            var sw = Stopwatch.StartNew();
            var toWorld = Matrix4x4.TRS(model.position, model.rotation, Vector3.one); var toModel = toWorld.inverse;
            var places = worn.Select(s => toModel * Matrix4x4.TRS(s.transform.position, s.transform.rotation, Vector3.one)).ToArray();
            var joined = new Joined(); joined.Material(); var baked = new Mesh();
            bool Bake(System.Action<int> each)
            {
                for (int k = 0; k < worn.Count; k++)
                {
                    baked.Clear(); worn[k].BakeMesh(baked);
                    if (baked.vertexCount != worn[k].sharedMesh.vertexCount) { Plugin.Log?.LogWarning("Visible traders: " + model.name + " left in " + worn.Count + " parts: " + worn[k].name + " gave " + baked.vertexCount + " of " + worn[k].sharedMesh.vertexCount + " vertices."); return false; }
                    each(k);
                }
                return true;
            }
            if (!Bake(k => joined.Add(baked, 0, places[k]))) { Object.Destroy(baked); return null; }
            var bones = new[] { model, turning[0], turning[1], turning[2] }; var binds = bones.Select(b => b.worldToLocalMatrix * toWorld).ToArray();
            var rest = turning.Select(t => t.localPosition).ToArray(); var weights = new BoneWeight[joined.Vertices.Count]; var moved = new List<Vector3>(); int n = 0;
            bool all;
            try
            {
                for (int i = 0; i < 3; i++) turning[i].position += model.rotation * new Vector3(i == 0 ? BoneApart : 0f, i == 1 ? BoneApart : 0f, i == 2 ? BoneApart : 0f);
                all = Bake(k => { baked.GetVertices(moved); foreach (var p in moved) { weights[n] = Weight((places[k].MultiplyPoint3x4(p) - joined.Vertices[n]) / BoneApart); n++; } });
            }
            finally { for (int i = 0; i < 3; i++) turning[i].localPosition = rest[i]; }
            if (!all) { Object.Destroy(baked); return null; }
            var whole = joined.Make("one person"); whole.boneWeights = weights; whole.bindposes = binds; whole.UploadMeshData(true);
            var size = model.lossyScale; var less = new Vector3(1f / size.x, 1f / size.y, 1f / size.z); var box = new Bounds(Vector3.Scale(whole.bounds.center, less), Vector3.Scale(whole.bounds.size + Vector3.one * 2f * LeanRoom, less));
            var body = new GameObject("clothes") { layer = first.gameObject.layer }; body.transform.SetParent(model, false);
            var skin = body.AddComponent<SkinnedMeshRenderer>(); skin.sharedMesh = whole; skin.bones = bones; skin.rootBone = model; skin.sharedMaterial = cloth; skin.localBounds = box; skin.quality = first.quality;
            skin.shadowCastingMode = first.shadowCastingMode; skin.receiveShadows = first.receiveShadows; skin.lightProbeUsage = first.lightProbeUsage; skin.reflectionProbeUsage = first.reflectionProbeUsage;
            clothes.gameObject.SetActive(false); Object.Destroy(clothes.gameObject); Object.Destroy(baked);
            Plugin.Log?.LogInfo("Visible traders: " + model.name + " of " + (model.parent ? model.parent.name : "nobody") + " made one mesh in " + sw.Elapsed.TotalMilliseconds.ToString("F2") + " ms: " + worn.Count + " parts, " + n + " vertices.");
            return whole;
        }
        private static BoneWeight Weight(Vector3 share)
        {
            float a = Mathf.Clamp01(share.x), b = Mathf.Clamp(share.y, 0f, a), c = Mathf.Clamp(share.z, 0f, b); var left = new Vector4(1f - a, a - b, b - c, c);
            return new BoneWeight { boneIndex0 = Most(ref left, out float w0), weight0 = w0, boneIndex1 = Most(ref left, out float w1), weight1 = w1, boneIndex2 = Most(ref left, out float w2), weight2 = w2, boneIndex3 = Most(ref left, out float w3), weight3 = w3 };
        }
        private static int Most(ref Vector4 left, out float share)
        {
            int at = 0; for (int i = 1; i < 4; i++) if (left[i] > left[at]) at = i;
            share = left[at]; left[at] = -1f; return at;
        }
        private sealed class Joined
        {
            internal readonly List<Vector3> Vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>(), points = new List<Vector3>();
            private readonly List<Vector4> tangents = new List<Vector4>(), fours = new List<Vector4>();
            private readonly List<Vector2>[] uvs = { new List<Vector2>(), new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
            private readonly List<Vector2> twos = new List<Vector2>(); private readonly List<int> indices = new List<int>();
            private readonly List<List<int>> triangles = new List<List<int>>();
            internal void Material() => triangles.Add(new List<int>());
            internal void Add(Mesh from, int sub, Matrix4x4 place)
            {
                int start = Vertices.Count, count = from.vertexCount; var tris = triangles[triangles.Count - 1];
                from.GetVertices(points); foreach (var p in points) Vertices.Add(place.MultiplyPoint3x4(p));
                from.GetNormals(points); for (int i = 0; i < count; i++) normals.Add(i < points.Count ? place.MultiplyVector(points[i]) : Vector3.up);
                from.GetTangents(fours);
                for (int i = 0; i < count; i++) { if (i < fours.Count) { var t = place.MultiplyVector(fours[i]); tangents.Add(new Vector4(t.x, t.y, t.z, fours[i].w)); } else tangents.Add(new Vector4(1f, 0f, 0f, 1f)); }
                for (int channel = 0; channel < uvs.Length; channel++) { from.GetUVs(channel, twos); for (int i = 0; i < count; i++) uvs[channel].Add(i < twos.Count ? twos[i] : Vector2.zero); }
                from.GetTriangles(indices, sub); foreach (int i in indices) tris.Add(start + i);
            }
            internal Mesh Make(string name)
            {
                var whole = new Mesh { name = name };
                if (Vertices.Count > 65000) whole.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                whole.SetVertices(Vertices); whole.SetNormals(normals); whole.SetTangents(tangents);
                for (int channel = 0; channel < uvs.Length; channel++) if (uvs[channel].Any(u => u != Vector2.zero)) whole.SetUVs(channel, uvs[channel]);
                whole.subMeshCount = triangles.Count;
                for (int i = 0; i < triangles.Count; i++) whole.SetTriangles(triangles[i], i, true);
                return whole;
            }
        }
        internal static double BakeMsMax;
        private static void BakeOutfit(Outfit o, int index)
        {
            var sw = Stopwatch.StartNew();
            var rig = helmRig.transform;
            var toHelmsman = Matrix4x4.TRS(rig.position, rig.rotation, Vector3.one).inverse;
            var groups = new Dictionary<Material, List<CombineInstance>>(); var order = new List<Material>(); var made = new List<Mesh>();
            for (int k = 0; k < o.Parts.Length; k++)
            {
                var part = rig.Find(helmParts[o.Parts[k]]); var s = part ? part.GetComponent<SkinnedMeshRenderer>() : null; if (!s) continue;
                s.sharedMesh = o.Meshes != null && o.Meshes[k] ? o.Meshes[k] : helmMeshes[o.Parts[k]];
                part.gameObject.SetActive(true);
                var baked = new Mesh(); s.BakeMesh(baked);
                part.gameObject.SetActive(false);
                made.Add(baked);
                var place = toHelmsman * Matrix4x4.TRS(part.position, part.rotation, Vector3.one);
                var materials = o.Materials[k];
                for (int sub = 0; sub < baked.subMeshCount && sub < materials.Length; sub++)
                {
                    if (!materials[sub]) continue;
                    if (!groups.TryGetValue(materials[sub], out var list)) { groups[materials[sub]] = list = new List<CombineInstance>(); order.Add(materials[sub]); }
                    list.Add(new CombineInstance { mesh = baked, subMeshIndex = sub, transform = place });
                }
            }
            var joined = new Joined();
            foreach (var material in order) { joined.Material(); foreach (var c in groups[material]) joined.Add(c.mesh, c.subMeshIndex, c.transform); }
            var whole = joined.Make("helmsman outfit " + index);
            foreach (var m in made) Object.DestroyImmediate(m);
            o.Mesh = whole; o.MeshMaterials = order.ToArray();
            BakeMsMax = Math.Max(BakeMsMax, sw.Elapsed.TotalMilliseconds);
            Plugin.Log?.LogInfo("Visible traders: outfit " + index + " (from " + o.From + ") made one mesh in " + sw.Elapsed.TotalMilliseconds.ToString("F2") + " ms: " + o.Parts.Length + " parts, " + whole.vertexCount + " vertices, " + order.Count + " materials.");
        }

        internal static GameObject Visual(GameObject prefab)
        {
            var go = Object.Instantiate(prefab, TraderHulls.holder.transform, false);
            for (int pass = 0; pass < 6; pass++)
            {
                int now = 0;
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (!c || c is Transform || c is MeshFilter || c is Renderer || c is Light || c is ParticleSystem || c is LODGroup || HullStrip.Required(c)) continue;
                    try { Object.DestroyImmediate(c); if (!c) now++; } catch { }
                }
                if (now == 0) break;
            }
            go.transform.localPosition = Vector3.zero;
            return go;
        }
        internal static Bounds ItemBounds(GameObject g)
        {
            var m = Matrix4x4.TRS(Vector3.zero, g.transform.localRotation, g.transform.localScale) * g.transform.worldToLocalMatrix;
            var b = new Bounds(); bool any = false;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<Renderer>(); if (!mf.sharedMesh || !r || !r.enabled || !TraderHulls.ActiveUnder(mf.transform, g.transform)) continue;
                var mb = mf.sharedMesh.bounds; var mm = m * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var p = mm.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }
        internal static Bounds Turned(Bounds b, Quaternion r)
        {
            var o = new Bounds(); bool any = false;
            for (int k = 0; k < 8; k++)
            {
                var p = r * (b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                if (!any) { o = new Bounds(p, Vector3.zero); any = true; } else o.Encapsulate(p);
            }
            return o;
        }
    }
    internal static class TraderPortraits
    {
        private const int Layer = 31, Size = 256, Samples = 8;
        private static readonly Vector3 Eye = new Vector3(0f, 1.62f, 0f), At = new Vector3(0f, 1.56f, 1.75f), Stand = new Vector3(0f, 0f, 1.75f);
        private static readonly Color Top = new Color32(176, 146, 116, 255), Low = new Color32(190, 162, 132, 255), Sun = new Color32(255, 244, 224, 255), Air = new Color32(255, 252, 246, 255);
        private static readonly Dictionary<long, RenderTexture> pictures = new Dictionary<long, RenderTexture>();
        private static readonly TraderState[] one = new TraderState[1];
        private static GameObject rig; private static Camera cam; private static Light key; private static TraderCopy person;
        private static bool pending;
        internal static int Count => pictures.Count;
        internal static int Drawn; internal static double LastMs, MostMs;
        private static long Key(int region, int origin, int name, int look) => ((long)(region & 0xff) << 56) | ((long)(origin & 0xff) << 48) | ((long)(name & 0xffff) << 32) | (uint)look;
        private static long Key(TraderState t) => Key(t.region, t.origin, t.name, t.look);
        private static bool Ready => TraderHulls.Captured && TraderOutfits.Outfits.Count > 0;
        internal static Texture Of(TraderState t)
        {
            if (t == null || t.look <= 0) return null;
            if (pictures.TryGetValue(Key(t), out var rt) && rt && rt.IsCreated()) return rt;
            if (!Ready) return null;
            one[0] = t; Draw(one); one[0] = null;
            return pictures.TryGetValue(Key(t), out rt) ? rt : null;
        }
        internal static void Loaded() => pending = true;
        internal static void Reset() { pending = false; foreach (var p in pictures.Values) Free(p); pictures.Clear(); TraderOutfits.KeepLooks(new int[0]); }
        internal static void Tick()
        {
            if (!pending || !Ready) return;
            pending = false;
            var s = World.State?.office; if (s == null) return;
            var all = new List<TraderState>();
            if (s.fleetTrader != null) all.AddRange(s.fleetTrader);
            if (s.fleetSwap != null) all.AddRange(s.fleetSwap);
            if (s.council != null) foreach (var c in s.council) if (c?.members != null) all.AddRange(c.members);
            Draw(all);
        }
        private static void Free(RenderTexture rt) { if (rt) { rt.Release(); Object.Destroy(rt); } }
        private static void Sweep()
        {
            var s = World.State?.office; if (pictures.Count == 0 && TraderOutfits.LooksHeld == 0) return;
            var live = new HashSet<long>();
            void Keep(TraderState t) { if (t != null && t.look > 0) live.Add(Key(t)); }
            if (s?.fleetTrader != null) foreach (var t in s.fleetTrader) Keep(t);
            if (s?.fleetSwap != null) foreach (var t in s.fleetSwap) Keep(t);
            if (s?.council != null) foreach (var c in s.council) if (c?.members != null) foreach (var m in c.members) Keep(m);
            if (s?.traderPool != null)
                foreach (var p in s.traderPool)
                    if (p?.waiting != null && p.look != null)
                        for (int o = 0; o < p.waiting.Length && o < p.look.Length; o++) if (p.waiting[o] >= 0 && p.look[o] > 0) live.Add(Key(p.region, o, p.waiting[o], p.look[o]));
            foreach (var k in pictures.Keys.Where(k => !live.Contains(k)).ToList()) { Free(pictures[k]); pictures.Remove(k); }
            TraderOutfits.KeepLooks(new HashSet<int>(live.Select(k => (int)k)));
        }
        private static void Build()
        {
            if (rig) return;
            rig = new GameObject("EconomyOverhaul trader portraits"); Object.DontDestroyOnLoad(rig); rig.SetActive(false);
            rig.transform.position = new Vector3(0f, -2000f, 0f);
            cam = new GameObject("portrait camera").AddComponent<Camera>(); cam.transform.SetParent(rig.transform, false); cam.enabled = false;
            cam.transform.localPosition = Eye; cam.transform.localRotation = Quaternion.LookRotation(At - Eye);
            cam.renderingPath = RenderingPath.Forward; cam.allowHDR = false; cam.allowMSAA = true; cam.fieldOfView = 24f; cam.aspect = .837f; cam.nearClipPlane = .1f; cam.farClipPlane = 900f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Top; cam.cullingMask = 1 << Layer; cam.useOcclusionCulling = false;
            var sky = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "trader portrait backdrop" };
            for (int y = 0; y < 64; y++) sky.SetPixel(0, y, Color.Lerp(Low, Top, Mathf.Clamp01((y - 32) / 10f)));
            sky.Apply(false, true);
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(back.GetComponent<Collider>()); back.name = "portrait backdrop"; back.layer = Layer;
            back.transform.SetParent(rig.transform, false);
            var flat = Vector3.ProjectOnPlane(At - Eye, Vector3.up).normalized;
            back.transform.localPosition = Eye + flat * 840f; back.transform.localRotation = Quaternion.LookRotation(flat); back.transform.localScale = new Vector3(1500f, 1200f, 1f);
            var r = back.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(Shader.Find("Unlit/Texture")) { mainTexture = sky };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            key = new GameObject("portrait light").AddComponent<Light>(); key.transform.SetParent(rig.transform, false);
            key.type = LightType.Directional; key.cullingMask = 1 << Layer; key.color = Sun; key.intensity = 1.15f;
            key.transform.rotation = cam.transform.rotation * Quaternion.Euler(35f, -30f, 0f); key.shadows = LightShadows.Soft; key.shadowStrength = .7f; key.shadowBias = .05f;
            var who = new GameObject("portrait person") { layer = Layer }; who.transform.SetParent(rig.transform, false);
            who.transform.localPosition = Stand; who.transform.localRotation = Quaternion.Euler(0f, 195f, 0f);
            person = new TraderCopy { HelmLook = who.AddComponent<MeshFilter>(), HelmRenderer = who.AddComponent<MeshRenderer>() };
        }
        private static void Draw(IList<TraderState> list)
        {
            List<TraderState> todo = null; HashSet<long> seen = null;
            foreach (var t in list)
            {
                if (t == null || t.look <= 0) continue;
                long k = Key(t); if (pictures.TryGetValue(k, out var had) && had && had.IsCreated()) continue;
                if (seen == null) { seen = new HashSet<long>(); todo = new List<TraderState>(); }
                if (seen.Add(k)) todo.Add(t);
            }
            if (todo == null) return;
            Sweep();
            var sw = Stopwatch.StartNew(); int made = 0;
            var keepActive = RenderTexture.active; bool fog = RenderSettings.fog; var mode = RenderSettings.ambientMode; var ambient = RenderSettings.ambientLight; var probe = RenderSettings.ambientProbe;
            float strength = RenderSettings.ambientIntensity, reflection = RenderSettings.reflectionIntensity, shadowFar = QualitySettings.shadowDistance;
            var lit = new List<KeyValuePair<Light, int>>(); RenderTexture target = null;
            try
            {
                Build(); rig.SetActive(true);
                foreach (var l in Light.GetLights(LightType.Directional, Layer)) if (l && l != key) { lit.Add(new KeyValuePair<Light, int>(l, l.cullingMask)); l.cullingMask &= ~(1 << Layer); }
                var air = Air * .66f; var sh = new UnityEngine.Rendering.SphericalHarmonicsL2(); sh.AddAmbientLight(air);
                RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = air; RenderSettings.ambientIntensity = 1f;
                RenderSettings.ambientProbe = sh; RenderSettings.reflectionIntensity = .3f; QualitySettings.shadowDistance = 6f;
                target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, Samples);
                cam.targetTexture = target;
                foreach (var t in todo)
                {
                    if (!TraderOutfits.DressLook(person, t.look)) continue;
                    cam.Render();
                    var kept = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = true, name = "trader portrait", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                    kept.Create(); Graphics.Blit(target, kept);
                    long k = Key(t); if (pictures.TryGetValue(k, out var old)) Free(old);
                    pictures[k] = kept; made++;
                }
            }
            catch (Exception e) { Plugin.Log?.LogError("Trader portraits: drawing failed: " + e); }
            finally
            {
                if (cam) cam.targetTexture = null;
                if (target) RenderTexture.ReleaseTemporary(target);
                RenderTexture.active = keepActive; foreach (var l in lit) if (l.Key) l.Key.cullingMask = l.Value;
                QualitySettings.shadowDistance = shadowFar; RenderSettings.fog = fog; RenderSettings.ambientMode = mode; RenderSettings.ambientLight = ambient;
                RenderSettings.ambientIntensity = strength; RenderSettings.ambientProbe = probe; RenderSettings.reflectionIntensity = reflection;
                if (rig) rig.SetActive(false);
            }
            double ms = sw.Elapsed.TotalMilliseconds; Drawn += made; LastMs = ms; MostMs = Math.Max(MostMs, ms);
            Plugin.Log?.LogInfo("Trader portraits: " + made + " drawn in " + ms.ToString("F1") + " ms (" + pictures.Count + " kept).");
        }
    }
    internal static class TraderPool
    {
        private static bool poolDone;
        internal static bool PoolDone => poolDone;
        internal static bool HasPool => TraderHulls.pool.Count > 0;
        private static readonly List<TraderCopy> made = new List<TraderCopy>();
        internal static bool BuildStep()
        {
            if (!TraderHulls.PlansDone) return false;
            foreach (var c in made) Sleep(c);
            made.Clear();
            foreach (var t in TraderHulls.templates.Values.OrderBy(x => x.Plan != null).ThenBy(x => x.Hull).ThenBy(x => x.Key, StringComparer.Ordinal).ToList())
            {
                if (!TraderHulls.pool.TryGetValue(t.Key, out var list)) TraderHulls.pool[t.Key] = list = new List<TraderCopy>();
                if (list.Count >= Rules.TraderPool(t.Key)) continue;
                try { var c = MakeCopy(t); list.Add(c); made.Add(c); }
                catch (Exception e) { Plugin.Log?.LogError("Visible traders: a copy of " + t.Key + " failed: " + e); TraderHulls.templates.Remove(t.Key); }
                return true;
            }
            poolDone = true;
            return false;
        }
        internal static TraderCopy MakeCopy(HullTemplate t)
        {
            var go = Object.Instantiate(t.Root, Refs.shiftingWorld, false);
            go.name = t.Root.name;
            var c = new TraderCopy { Template = t, Go = go, Body = go.GetComponent<Rigidbody>(), CargoGood = -1 };
            c.Renderers = go.GetComponentsInChildren<Renderer>(true);
            c.Cloths = go.GetComponentsInChildren<Cloth>(true);
            if (t.Flagged) { Array.Resize(ref c.Renderers, c.Renderers.Length + 1); Array.Resize(ref c.Cloths, c.Cloths.Length + 1); }
            c.ClothVelocity = c.Cloths.Select(x => x ? x.worldVelocityScale : 0).ToArray(); c.ClothAcceleration = c.Cloths.Select(x => x ? x.worldAccelerationScale : 0).ToArray();
            c.Lights = go.GetComponentsInChildren<Light>(true);
            c.Flames = go.GetComponentsInChildren<ParticleSystem>(true);
            c.Reefs = go.GetComponentsInChildren<ReefEffectAnimUniversal>(true);
            c.ReefAnimators = c.Reefs.Select(r => r ? (r.overrideAnimator ? r.overrideAnimator : r.transform.parent ? r.transform.parent.GetComponent<Animator>() : null) : null)
                                     .Where(a => a).Distinct().ToArray();
            var toggled = new List<Behaviour>();
            foreach (var comp in go.GetComponentsInChildren<Component>(true)) if (comp is Behaviour b && !(b is Sail) && !(b is SailConnections) && !(b is Light) && !(b is Animator)) toggled.Add(b);
            c.Toggled = toggled.ToArray();
            foreach (var b in c.Toggled) { if (b is WindCloth w) TraderHulls.copyWinds.Add(w); else if (b is ReefEffectAnimUniversal r) TraderHulls.copyReefs.Add(r); }
            c.Colliders = go.GetComponentsInChildren<Collider>(true);
            c.Ropes = go.GetComponentsInChildren<RopeEffect>(true);
            c.SailT = t.Sails.Select(s => TraderHulls.FindIndex(go.transform, s.Path)).ToArray();
            c.Sails = c.SailT.Select(s => s ? s.GetComponent<Sail>() : null).ToArray();
            c.SailCloths = c.SailT.Select(s => s ? s.GetComponentInChildren<Cloth>(true) : null).ToArray();
            c.SailClothLooks = c.SailCloths.Select(k => k ? k.GetComponent<Renderer>() : null).ToArray();
            for (int i = 0; i < c.Sails.Length; i++)
            {
                var reef = t.Sails[i].Front && c.Sails[i] && c.SailClothLooks[i] ? c.Sails[i].GetComponent<ReefEffectAnimUniversal>() : null;
                if (reef) TraderHulls.copyFronts[reef] = new KeyValuePair<Renderer, Material>(c.SailClothLooks[i], t.Sails[i].Front);
            }
            c.FlagCloths = t.Flags.Select(f => { var x = TraderHulls.FindIndex(go.transform, f.Path); return x ? x.GetComponent<Cloth>() : null; }).ToArray();
            if (t.Flagged)
                c.Pennants = Enumerable.Range(0, c.FlagCloths.Length).Where(i => c.FlagCloths[i] && Rules.PennantReplaced(t.Masthead, go.transform.InverseTransformPoint(c.FlagCloths[i].transform.position)))
                    .Select(i => { var k = c.FlagCloths[i]; var r = k.GetComponent<Renderer>(); return new Pennant { FlagAt = i, Cloth = k, ClothAt = Array.IndexOf(c.Cloths, k), Look = r, LookAt = Array.IndexOf(c.Renderers, r) }; }).ToArray();
            var helm = go.transform.Find("helmsman");
            if (helm && TraderOutfits.helmRig) { c.HelmLook = helm.GetComponent<MeshFilter>(); c.HelmRenderer = helm.GetComponent<MeshRenderer>(); }
            if (c.Body) TraderHulls.bodies.Add(c.Body);
            Park(c);
            go.SetActive(true);
            Hide(c); Fit(c);
            return c;
        }
        internal static bool Fit(TraderCopy c)
        {
            if (!c.Go || !c.Template.Flagged) return false;
            int stamp = FleetFlags.Stamp; if (c.FlagStamp == stamp) return false;
            c.FlagStamp = stamp; if (c.Flag) Object.Destroy(c.Flag);
            c.Flag = FleetFlags.Hang(c.Go.transform, c.Template.Masthead); bool flown = c.Flag;
            var look = flown ? c.Flag.GetComponent<Renderer>() : null; var wind = flown ? c.Flag.GetComponent<WindClothSimple>() : null;
            c.FlagCloth = flown ? c.Flag.GetComponent<Cloth>() : null; c.FlagMult = wind ? wind.staticMultiplier : 1f; if (wind) Object.Destroy(wind);
            c.Renderers[c.Renderers.Length - 1] = look; c.Cloths[c.Cloths.Length - 1] = c.FlagCloth;
            SwitchFlag(look, c.FlagCloth, c.Shown);
            var on = c.Template.RendererOn;
            foreach (var p in c.Pennants)
            {
                c.Renderers[p.LookAt] = flown ? null : p.Look; c.Cloths[p.ClothAt] = c.FlagCloths[p.FlagAt] = flown ? null : p.Cloth;
                SwitchFlag(p.Look, p.Cloth, c.Shown && !flown && on[p.LookAt]);
            }
            if (c.Shown) clothFrame = Time.frameCount;
            return true;
        }
        private static void SwitchFlag(Renderer look, Cloth cloth, bool on)
        {
            if (look) look.enabled = on;
            if (!cloth || cloth.enabled == on) return;
            cloth.enabled = on; if (on) cloth.ClearTransformMotion();
        }
        internal static void Park(TraderCopy c)
        {
            var p = Refs.observerMirror ? Refs.observerMirror.transform.position : Vector3.zero;
            var at = new Vector3(p.x, -2000f, p.z);
            c.Go.transform.SetPositionAndRotation(at, Quaternion.identity);
            if (c.Body) { c.Body.position = at; c.Body.rotation = Quaternion.identity; }
        }
        internal static void Hide(TraderCopy c)
        {
            foreach (var r in c.Renderers) if (r) r.enabled = false;
            foreach (var b in c.Toggled) if (b) b.enabled = false;
            foreach (var a in c.ReefAnimators) if (a) a.cullingMode = AnimatorCullingMode.CullCompletely;
            foreach (var cl in c.Cloths) if (cl) { if (ClothsKeptOn && !cl.enabled) QueueCloth(cl); else cl.enabled = ClothsKeptOn; }
            if (c.Ropes.Length > 0) foreach (var cr in c.Go.GetComponentsInChildren<ClothRope>(true)) cr.gameObject.SetActive(false);
            SetLit(c, false); c.Shown = false;
        }

        private static readonly System.Reflection.FieldInfo ropeDistanceTimer = AccessTools.Field(typeof(RopeEffect), "distanceCheckTimer");
        private static void ShowRopes(TraderCopy c) { foreach (var r in c.Ropes) if (r) ropeDistanceTimer?.SetValue(r, 0f); }

        internal static bool ClothsKeptOn { get; private set; }
        internal static void KeepClothsOn(bool on)
        {
            ClothsKeptOn = on;
            foreach (var c in TraderHulls.Copies) if (c.Go && !c.Shown) foreach (var cl in c.Cloths) if (cl) cl.enabled = on;
        }
        private static readonly List<Cloth> clothQueue = new List<Cloth>();
        private static void QueueCloth(Cloth cl) { if (!clothQueue.Contains(cl)) clothQueue.Add(cl); }
        internal static void ParkSails(TraderCopy c) { foreach (var a in c.ReefAnimators) if (a) a.cullingMode = AnimatorCullingMode.CullCompletely; }
        internal static void UnparkSails(TraderCopy c) { foreach (var a in c.ReefAnimators) if (a) a.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        internal static void EnableQueued()
        {
            while (clothQueue.Count > 0)
            {
                var cl = clothQueue[0]; clothQueue.RemoveAt(0);
                if (!cl || cl.enabled) continue;
                cl.enabled = true; cl.ClearTransformMotion(); return;
            }
        }
        internal static int ClothQueued => clothQueue.Count;
        private static int ClothSteps(TraderCopy c) => ClothsKeptOn ? 0 : c.Cloths.Length;
        internal static int ShowSteps(TraderCopy c) => 2 + ClothSteps(c);
        internal static int StepKind(TraderCopy c, int step) => step == 0 ? 0 : step <= ClothSteps(c) ? 1 : 2;
        private static int clothFrame = -1;
        internal static bool MayStep(TraderCopy c, int step) => StepKind(c, step) != 1 || clothFrame != Time.frameCount;
        internal static void ShowStep(TraderCopy c, int step)
        {
            if (StepKind(c, step) == 1) clothFrame = Time.frameCount;
            if (step == 0)
            {
                if (!c.Go.activeSelf) c.Go.SetActive(true);
                Fit(c);
                foreach (var cl in c.Cloths) if (cl && cl.enabled) cl.ClearTransformMotion();
                foreach (var b in c.Toggled) if (b) b.enabled = true;
                ShowRopes(c);
                return;
            }
            if (step <= ClothSteps(c)) { var cl = c.Cloths[step - 1]; if (cl && !cl.enabled) { cl.enabled = true; cl.ClearTransformMotion(); } return; }
            var on = c.Template.RendererOn;
            for (int i = 0; i < c.Renderers.Length; i++) if (c.Renderers[i]) c.Renderers[i].enabled = i >= on.Length || on[i];
            foreach (var r in c.Reefs) if (r && r.furledSail) r.furledSail.enabled = TraderHulls.reefFurled != null && (bool)TraderHulls.reefFurled.GetValue(r);
            foreach (var a in c.ReefAnimators) if (a) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (c.Cargo) foreach (var r in c.Cargo.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            c.Shown = true;
        }
        internal static void SetLit(TraderCopy c, bool lit)
        {
            foreach (var l in c.Lights) if (l) l.enabled = lit;
            foreach (var f in c.Flames) if (f) { var e = f.emission; e.enabled = lit; }
            c.Lit = lit;
        }
        internal static TraderCopy Take(string key)
        {
            if (key == null || !TraderHulls.pool.TryGetValue(key, out var list)) return null;
            return list.FirstOrDefault(c => c.Go && !c.Shown && c.Boat == null);
        }
        private static int nextLook = 1;
        internal static bool LooksReady => nextLook >= Content.GoodCount;
        internal static void LookStep()
        {
            while (nextLook < Content.GoodCount && Rules.GamePriced(nextLook)) nextLook++;
            if (nextLook >= Content.GoodCount) return;
            try { GoodLook(nextLook); } catch (Exception e) { Plugin.Log?.LogWarning("Visible traders: good " + nextLook + "'s looks: " + e.Message); TraderHulls.goodLooks[nextLook] = null; }
            nextLook++;
        }
        internal static int FreeCount(string key) => key != null && TraderHulls.pool.TryGetValue(key, out var list) ? list.Count(c => c.Go && c.Boat == null) : 0;
        internal static void Give(TraderCopy c)
        {
            if (c == null) return;
            c.Boat = null; c.Outfit = -1;
            if (c.Bubble) Object.Destroy(c.Bubble);
            c.Bubble = null; c.BubbleGone = 0;
            if (!c.Go) return;
            Hide(c); Park(c);
            if (c.Body) c.Body.detectCollisions = true;
            SetCargo(c, 0);
            Sleep(c);
        }
        internal static double MaxSleepMs;
        internal static void Sleep(TraderCopy c)
        {
            if (!c.Go || !c.Go.activeSelf || c.Shown || c.Boat != null) return;
            var sw = Stopwatch.StartNew(); c.Go.SetActive(false);
            MaxSleepMs = Math.Max(MaxSleepMs, sw.Elapsed.TotalMilliseconds);
        }
        internal static void SetCargo(TraderCopy c, int good)
        {
            if (c.CargoGood == good) return;
            if (c.Cargo) Object.Destroy(c.Cargo);
            c.Cargo = null; c.CargoGood = good;
            if (good <= 0 || !HullData.HasCargo(c.Template.Hull)) return;
            var look = GoodLook(good); if (!look) return;
            var shape = TraderHulls.goodShapes[good]; var box0 = shape.Value; var rot = shape.Key;
            var turned = TraderOutfits.Turned(box0, rot);
            string mesh = string.Join(" ", look.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh).Select(m => m.sharedMesh.name).Distinct().ToArray());
            int hull = c.Template.Hull; var place = HullData.Cargo(hull);
            bool cabin = HullData.Cabin(hull);
            var fit = cabin ? null : HullData.FitOf(hull, mesh, turned.size.x, turned.size.z);
            bool front = false, frontTurned = false; double frontZ = 0;
            if (cabin) front = Rules.FrontDeckPlace(turned.size.x, turned.size.z, out frontTurned, out frontZ);
            var across = (fit != null && fit.Across) || frontTurned ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            var box = TraderOutfits.Turned(box0, across * rot);
            var go = Object.Instantiate(look, c.Go.transform, false); go.name = "deck cargo";
            go.transform.localRotation = across * rot * look.transform.localRotation;
            float x = fit != null ? fit.X : place.x, y = place.y, z = fit != null ? fit.Z : place.z;
            if (front) { x = 0f; y = (float)Rules.FrontDeckY; z = (float)frontZ; }
            else if (cabin) z = (float)Rules.CabinCargoZ(box.size.z, box.size.y);
            go.transform.localPosition = new Vector3(x, y + .02f, z) - new Vector3(box.center.x, box.min.y, box.center.z);
            go.SetActive(true);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = c.Shown;
            c.Cargo = go;
        }
        private static GameObject GoodLook(int good)
        {
            if (TraderHulls.goodLooks.TryGetValue(good, out var look)) return look;
            ShipItem item = null;
            try { item = PrefabsDirectory.instance.GetGood(good); } catch { }
            look = item ? TraderOutfits.Visual(item.gameObject) : null;
            if (look)
            {
                foreach (var l in look.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
                var b0 = TraderOutfits.ItemBounds(look);
                var lay = b0.size.y > 1.6f * Mathf.Max(b0.size.x, b0.size.z) ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
                var b1 = TraderOutfits.Turned(b0, lay);
                var rot = (b1.size.x > b1.size.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity) * lay;
                TraderHulls.goodShapes[good] = new KeyValuePair<Quaternion, Bounds>(rot, b0);
            }
            TraderHulls.goodLooks[good] = look;
            return look;
        }
        internal static void ClothClock(TraderCopy c, float clock)
        {
            float k = clock > 1f ? clock : 1f;
            if (Mathf.Abs(k - c.ClothClockSet) <= .01f * k) return;
            c.ClothClockSet = k;
            for (int i = 0; i < c.Cloths.Length; i++)
            {
                var cl = c.Cloths[i]; if (!cl) continue;
                cl.worldVelocityScale = (float)Rules.ClothWorldScale(c.ClothVelocity[i], k); cl.worldAccelerationScale = (float)Rules.ClothWorldScale(c.ClothAcceleration[i], k);
            }
        }
        internal static float PoseSails(TraderCopy c, int side, float awa, float blend, int[] sides = null, bool holdUnseen = false)
        {
            var rigs = c.Template.Sails; float left = 0;
            for (int i = 0; i < rigs.Count && i < c.SailT.Length; i++)
            {
                var t = c.SailT[i]; if (!t) continue;
                if (holdUnseen && c.SailCloths != null && i < c.SailCloths.Length) { var k = c.SailCloths[i]; var r = c.SailClothLooks[i]; if (k && k.enabled && r && r.enabled && !r.isVisible) continue; }
                var rig = rigs[i]; int s = side == 0 ? 0 : sides != null && i < sides.Length && sides[i] != 0 ? sides[i] : side;
                var target = s == 0 ? rig.Rest : rig.At(s, (float)(rig.Kind == 3 ? Rules.SquareBrace(awa, c.Template.AllSquare) : Rules.TrimOut(awa, rig.Closest)));
                left = Mathf.Max(left, Quaternion.Angle(t.localRotation, target));
                t.localRotation = blend >= 1 ? target : Quaternion.Slerp(t.localRotation, target, blend);
            }
            return left;
        }
        internal static void ClearPool()
        {
            foreach (var c in TraderHulls.Copies) if (c.Go) Object.Destroy(c.Go);
            TraderHulls.pool.Clear(); made.Clear(); FleetCopies.fleetMade.Clear(); TraderHulls.bodies.Clear(); TraderHulls.copyWinds.Clear(); TraderHulls.copyReefs.Clear(); TraderHulls.copyFronts.Clear(); poolDone = false;
            FleetCopies.FleetAbort();
        }
    }
    internal static class FleetCopies
    {
        internal const string FleetPrefix = "fleet-";
        internal static string FleetKey(int id) => FleetPrefix + id;
        private sealed class FleetJob
        {
            internal string Key, Rig, Report; internal int Hull, Step, Wait; internal RigPlan Plan; internal GameObject Clone; internal PurchasableBoat Original;
            internal readonly List<Transform> Wheels = new List<Transform>(); internal double Ms;
            internal readonly List<Material> Paint = new List<Material>();
            internal List<Component> Emblems; internal float Painted; internal int Dry;
        }
        private static FleetJob fleetJob;
        internal static bool Painting(Component sail) => sail && fleetJob?.Emblems != null && fleetJob.Clone && sail.transform.IsChildOf(fleetJob.Clone.transform);
        private static readonly Dictionary<string, string> fleetRigs = new Dictionary<string, string>();
        private static readonly HashSet<string> fleetStock = new HashSet<string>();
        internal static readonly List<TraderCopy> fleetMade = new List<TraderCopy>();
        private static float nextFleetLook;
        internal static bool FlagPicked;
        internal static double FleetMaxStepMs;
        internal static bool FleetBusy => fleetJob != null;
        internal static string FleetDrawKey(int id) { string key = FleetKey(id); return TraderHulls.pool.TryGetValue(key, out var l) && l.Count > 0 ? key : null; }
        internal static string FleetReport(int id) => fleetStock.Contains(FleetKey(id)) ? "stock" : fleetRigs.ContainsKey(FleetKey(id)) ? "own" : fleetJob != null && fleetJob.Key == FleetKey(id) ? "making" : "none";
        internal static bool FleetStep()
        {
            foreach (var c in fleetMade) TraderPool.Sleep(c);
            fleetMade.Clear();
            if (fleetJob != null) { FleetJobStep(); return true; }
            if (Clock.Real < nextFleetLook) return false;
            nextFleetLook = Clock.Real + .5f;
            var ships = World.State?.playerFleet; var s = World.State?.office;
            var want = new Dictionary<string, KeyValuePair<int, string>>();
            if (ships != null && s?.fleetHull != null && s.fleetRig != null)
                for (int i = 0; i < ships.Count && i < s.fleetHull.Length && i < s.fleetRig.Length; i++) want[FleetKey(ships[i].id)] = new KeyValuePair<int, string>(s.fleetHull[i], s.fleetRig[i] ?? "");
            foreach (var had in fleetRigs.ToList()) if (!want.TryGetValue(had.Key, out var w) || w.Value != had.Value) DropFleet(had.Key);
            foreach (var key in fleetRigs.Keys)
                if ((!TraderHulls.pool.TryGetValue(key, out var l) || l.Count == 0) && TraderHulls.templates.TryGetValue(key, out var t))
                {
                    var c = TraderPool.MakeCopy(t); TraderHulls.pool[key] = new List<TraderCopy> { c }; fleetMade.Add(c);
                    return true;
                }
            if (FlagPicked)
            {
                FlagPicked = false; int stamp = FleetFlags.Stamp;
                foreach (var key in fleetRigs.Keys)
                    if (TraderHulls.pool.TryGetValue(key, out var flying))
                        foreach (var c in flying)
                            if (c.Boat != null && c.FlagStamp != stamp && c.Template.Flagged) { FlagPicked = true; if (c.Shown && TraderPool.Fit(c)) return true; }
            }
            foreach (var kv in want)
                if (!fleetRigs.ContainsKey(kv.Key)) { StartFleet(kv.Key, kv.Value.Key, kv.Value.Value); return true; }
            return false;
        }
        private static void StartFleet(string key, int hull, string rig)
        {
            var sw = Stopwatch.StartNew();
            RigPlan plan = null; PurchasableBoat boat = null; string why;
            try
            {
                plan = TraderRigs.Read((rig ?? "").Split('\n')).FirstOrDefault();
                if (plan != null && plan.Colors == null) plan.Colors = new[] { -1, -1, -1, -1, -1 };
                boat = HullData.Hulls.Contains(hull) ? TraderHulls.Original(hull) : null;
                why = plan == null ? "no rig" : !boat ? "the game's ship of hull " + hull + " not found" : TraderRigs.Check(plan, boat.GetComponent<BoatCustomParts>(), boat.GetComponent<BoatRefs>(), fleet: true);
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            var job = new FleetJob { Key = key, Hull = hull, Rig = rig, Plan = plan, Original = boat };
            if (why != null) { FleetFail(job, why); return; }
            plan.Name = key;
            try { job.Clone = FleetClone(boat, job.Wheels, job.Paint, out job.Report); }
            catch (Exception e) { FleetFail(job, "its clone failed: " + e); return; }
            job.Ms = sw.Elapsed.TotalMilliseconds; FleetMaxStepMs = Math.Max(FleetMaxStepMs, job.Ms);
            fleetJob = job;
        }
        private static void FleetJobStep()
        {
            var job = fleetJob; var sw = Stopwatch.StartNew();
            try
            {
                if (job.Step < 3 && !job.Clone) { FleetFail(job, "its clone is gone"); return; }
                switch (job.Step)
                {
                    case 0:
                        var p = Refs.observerMirror ? Refs.observerMirror.transform.position : Vector3.zero;
                        job.Clone.transform.position = new Vector3(p.x, -2000f, p.z);
                        job.Clone.transform.SetParent(Refs.shiftingWorld, true);
                        FleetCompat.Forget(job.Clone);
                        job.Step = 1; break;
                    case 1:
                        var keep = GameState.modData != null ? new Dictionary<string, string>(GameState.modData) : null;
                        FleetPaintBase(job.Clone.GetComponent<BoatCustomColors>(), job.Original ? job.Original.GetComponent<BoatCustomColors>() : null);
                        try { TraderRigs.PutOn(job.Clone.GetComponent<SaveableBoatCustomization>(), job.Plan, job.Plan.Options, job.Original ? job.Original.GetComponent<BoatRefs>() : null); }
                        finally { if (keep != null && GameState.modData != null) { GameState.modData.Clear(); foreach (var kv in keep) GameState.modData[kv.Key] = kv.Value; } }
                        string sePut = FleetCompat.PutSails(job.Clone.GetComponent<BoatRefs>(), job.Plan, out var seMissed);
                        if (sePut != null || seMissed != null) job.Report += "; Shipyard Expansion's sail settings put on: " + (sePut ?? "none") + (seMissed != null ? "; not put: " + seMissed : "");
                        job.Emblems = FleetCompat.PutEmblems(job.Clone.GetComponent<BoatRefs>(), job.Plan, out var emMissed); job.Painted = Clock.Real;
                        if (emMissed != null) job.Report += "; Sail Emblems' paint not put: " + emMissed;
                        foreach (var rb in job.Clone.GetComponentsInChildren<Rigidbody>(true)) FleetHold(rb);
                        job.Step = 2; job.Wait = 2; break;
                    case 2:
                        if (--job.Wait > 0) break;
                        if (job.Emblems != null)
                        {
                            job.Dry = FleetCompat.EmblemsDry(job.Emblems) ? job.Dry + 1 : 0;
                            if (job.Dry < 3 && Clock.Real - job.Painted < Rules.FleetEmblemWait) { job.Wait = 1; break; }
                        }
                        var cloneParts = job.Clone.GetComponent<BoatCustomParts>();
                        var applied = cloneParts ? cloneParts.availableParts.Select(x => x.activeOption).ToArray() : new int[0];
                        var masthead = FleetFlags.Masthead(job.Clone.transform);
                        var t = TraderHulls.MakeTemplate(job.Clone.GetComponent<PurchasableBoat>(), job.Hull, job.Key, job.Key, job.Wheels);
                        if (t == null) { FleetFail(job, "no template made"); return; }
                        if (t.Sails.Count < job.Plan.Sails.Count) { DestroyTemplate(t); FleetFail(job, t.Sails.Count + " of its " + job.Plan.Sails.Count + " sails on"); return; }
                        if (job.Emblems != null) job.Report += "; Sail Emblems' paint on " + job.Emblems.Count + " sails in " + (Clock.Real - job.Painted).ToString("F1") + " s, kept: " + FleetCompat.KeepEmblems(t, job.Emblems);
                        t.Fleet = true; t.Masthead = masthead; t.Options = applied; TraderHulls.templates[job.Key] = t; fleetRigs[job.Key] = job.Rig; fleetStock.Remove(job.Key);
                        Object.Destroy(job.Clone); job.Clone = null; DropPaint(job);
                        Plugin.Log?.LogInfo("Visible traders: fleet ship " + job.Key + " (hull " + job.Hull + ") template " + t.Report + "; its clone: " + job.Report + "; its part options " + string.Join(",", applied.Select(o => o.ToString()).ToArray()));
                        job.Step = 3; break;
                    default:
                        var c = TraderPool.MakeCopy(TraderHulls.templates[job.Key]); TraderHulls.pool[job.Key] = new List<TraderCopy> { c }; fleetMade.Add(c);
                        fleetJob = null;
                        Plugin.Log?.LogInfo("Visible traders: fleet ship " + job.Key + " drawn as rigged from now (" + (job.Ms + sw.Elapsed.TotalMilliseconds).ToString("F1") + " ms in its steps, the largest step " + Math.Max(FleetMaxStepMs, sw.Elapsed.TotalMilliseconds).ToString("F1") + " ms).");
                        break;
                }
            }
            catch (Exception e) { FleetFail(job, e.ToString()); }
            finally { double ms = sw.Elapsed.TotalMilliseconds; job.Ms += ms; FleetMaxStepMs = Math.Max(FleetMaxStepMs, ms); }
        }
        private static void FleetFail(FleetJob job, string why)
        {
            if (job.Clone) Object.Destroy(job.Clone);
            job.Clone = null; DropPaint(job); fleetRigs[job.Key] = job.Rig ?? ""; fleetStock.Add(job.Key); if (fleetJob == job) fleetJob = null;
            if (TraderHulls.templates.TryGetValue(job.Key, out var own)) DestroyTemplate(own);
            var stock = TraderHulls.Template(job.Hull); if (stock != null) TraderHulls.templates[job.Key] = stock.ForFleet(job.Key); else TraderHulls.templates.Remove(job.Key);
            Plugin.Log?.LogWarning("Visible traders: fleet ship " + job.Key + "'s own template not made (" + why + "): it is drawn on its hull's stock rig.");
        }
        internal static void FleetAbort()
        {
            if (fleetJob == null) return;
            if (fleetJob.Clone) Object.Destroy(fleetJob.Clone);
            DropPaint(fleetJob); fleetJob = null;
        }
        private static void DropFleet(string key)
        {
            TraderHulls.pool.TryGetValue(key, out var list);
            if (list != null && list.Any(c => c.Boat != null)) return;
            if (list != null)
                foreach (var c in list)
                {
                    if (c.Body) TraderHulls.bodies.Remove(c.Body);
                    foreach (var b in c.Toggled) { if (b is WindCloth w) TraderHulls.copyWinds.Remove(w); else if (b is ReefEffectAnimUniversal r) { TraderHulls.copyReefs.Remove(r); TraderHulls.copyFronts.Remove(r); } }
                    if (c.Go) Object.Destroy(c.Go);
                    fleetMade.Remove(c);
                }
            TraderHulls.pool.Remove(key);
            if (TraderHulls.templates.TryGetValue(key, out var t)) { DestroyTemplate(t); TraderHulls.templates.Remove(key); }
            fleetRigs.Remove(key); fleetStock.Remove(key);
            Plugin.Log?.LogInfo("Visible traders: fleet ship " + key + "'s template and copy dropped (it left the fleet or this game).");
        }
        private static void DestroyTemplate(HullTemplate t)
        {
            if (!t.Root || TraderHulls.Template(t.Hull)?.Root == t.Root) return;
            foreach (var f in t.Root.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh && f.sharedMesh.name.StartsWith("merged ", StringComparison.Ordinal)) Object.Destroy(f.sharedMesh);
            var mats = new HashSet<Material>();
            foreach (var r in t.Root.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m && m.name.EndsWith(" (trader)", StringComparison.Ordinal)) mats.Add(m);
            foreach (var m in mats) Object.Destroy(m);
            foreach (var x in t.Emblems) if (x) Object.Destroy(x);
            Object.Destroy(t.Root);
        }
        private static void FleetHold(Rigidbody rb)
        {
            if (rb.collisionDetectionMode != CollisionDetectionMode.Discrete) rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.isKinematic = true; rb.detectCollisions = false; rb.interpolation = RigidbodyInterpolation.None;
        }

        private static readonly string[] FleetKeepNames = { "SaveableBoatCustomization", "BoatRefs", "BoatCustomParts", "BoatPartOption", "Mast", "GPButtonRopeWinch", "PurchasableBoat",
            "RopeEffect", "WindCloth", "WindClothSimple", "HullPlayerCollider", "CleanableObject", "HullDamageTexture", "Sail", "SailConnections", "ShipyardSailColChecker",
            "JibAngleMaster", "SquareAngleMaster", "SquareTopsailAngleMirror", "BoatDamage", "BoatCustomColors" };
        private static readonly string[] FleetLiveNames = { "SaveableBoatCustomization", "BoatRefs", "BoatCustomParts", "BoatPartOption", "Mast", "PurchasableBoat" };
        private static bool FleetKept(Type t) => FleetKeepNames.Contains(t.Name) || t.Name.StartsWith("RopeController", StringComparison.Ordinal) || t.Name.StartsWith("ReefEffect", StringComparison.Ordinal) ||
            t.Assembly.GetName().Name == "Crest" && t.Name.StartsWith("Register", StringComparison.Ordinal);
        internal static readonly HashSet<GameObject> FleetClones = new HashSet<GameObject>();
        internal static bool IsFleetClone(Component c) => c && FleetClones.Contains(c.gameObject);
        internal static void MarkFleetClone(GameObject c) { FleetCompat.Ensure(); FleetClones.RemoveWhere(g => !g); FleetClones.Add(c); }
        private static readonly string[] PaintBase = { "initialTrimMat", "initialMainHullMat", "initialUpperHullMat", "initialRoofMat", "initialMastMat", "initialMainHullExtraMat" };
        private static readonly string[] PaintTint = { "paintedTrimMat", "paintedMainHullMat", "paintedUpperHullMat", "paintedRoofMat", "paintedMastMat", "paintedMainHullExtraMat" };
        private static readonly string[] PaintParts = { "trims", "mainHulls", "upperHulls", "roofs", "masts", "mainHullsExtra" };
        private static void FleetPaintBase(BoatCustomColors clone, BoatCustomColors original)
        {
            if (!clone || !original) return;
            foreach (var f in PaintBase) { var m = Fields.Get<Material>(original, f); if (m) Fields.Set(clone, f, m); }
        }
        private static void DropPaint(FleetJob job) { foreach (var m in job.Paint) if (m) Object.Destroy(m); job.Paint.Clear(); }
        private static readonly HashSet<int> atLoad = new HashSet<int>();
        internal static void NoteParts(PurchasableBoat ship)
        {
            if (!ship) return;
            foreach (var r in ship.GetComponentsInChildren<MeshRenderer>(true)) if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On) atLoad.Add(r.GetInstanceID());
            foreach (var g in ship.GetComponentsInChildren<LODGroup>(true)) atLoad.Add(g.GetInstanceID());
        }
        private static string AsAtLoad(PurchasableBoat original, GameObject clone)
        {
            var from = original.GetComponentsInChildren<MeshRenderer>(true); var to = clone.GetComponentsInChildren<MeshRenderer>(true); int shadows = 0, groups = 0;
            for (int i = 0; i < to.Length; i++)
                if (to[i].shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off && atLoad.Contains(from[i].GetInstanceID())) { to[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; shadows++; }
            var had = original.GetComponentsInChildren<LODGroup>(true); var has = clone.GetComponentsInChildren<LODGroup>(true);
            for (int i = 0; i < has.Length; i++) if (!atLoad.Contains(had[i].GetInstanceID())) { Object.DestroyImmediate(has[i]); groups++; }
            return "shadows given back " + shadows + ", LOD groups added since the load taken off " + groups;
        }
        private static GameObject FleetClone(PurchasableBoat original, List<Transform> wheels, List<Material> paint, out string report)
        {
            var c = Object.Instantiate(original.gameObject, TraderHulls.holder.transform, true); c.name = original.gameObject.name + Rules.FleetCloneMark; MarkFleetClone(c); c.SetActive(true);
            var root = c.transform; var done = new List<string>(); done.Add(AsAtLoad(original, c));
            var paper = AccessTools.Field(typeof(PurchasableBoat), "purchaseUI")?.GetValue(original) as GameObject;
            done.Add("signs " + (HullStrip.DropPaper(c, original.transform, paper) ? "off" : "none"));
            int player = 0; foreach (var p in c.GetComponentsInChildren<PlayerControllerMirror>(true)) if (p && p.gameObject != c) { Object.DestroyImmediate(p.gameObject); player++; }
            done.Add("the player aboard " + (player > 0 ? "off" : "none"));
            int rental = 0;
            foreach (var rs in c.GetComponentsInChildren<RentalSign>(true)) if (rs.scroll && rs.scroll.transform.IsChildOf(root)) { Object.DestroyImmediate(rs.scroll); rental++; }
            foreach (var x in c.GetComponentsInChildren<Transform>(true).Where(x => x.name == "boat rental UI").ToList()) if (x && x != root) { Object.DestroyImmediate(x.gameObject); rental++; }
            done.Add("rental scrolls " + rental);
            int hoists = 0; var hoist = FleetCompat.TypeOf("FlyingColors.Hoist");
            if (hoist != null) foreach (var x in c.GetComponentsInChildren(hoist, true)) if (x) { Object.DestroyImmediate(x.gameObject); hoists++; }
            done.Add("flag ropes " + hoists);
            done.Add("mooring parts " + HullStrip.DropMooring(c) + ", cloth ropes " + HullStrip.DropClothRopes(c));
            int items = 0;
            foreach (var go in c.GetComponentsInChildren<Transform>(true).Select(x => x.gameObject).Where(g => g.GetComponent<ShipItem>() || g.GetComponent<SaveablePrefab>()).ToList())
                if (go && go != c) { Object.DestroyImmediate(go); items++; }
            int sails = 0, stale = 0;
            foreach (var s in c.GetComponentsInChildren<Sail>(true).ToList())
            {
                if (!s) continue;
                var sc = s.GetComponent<SailConnections>();
                if (sc) foreach (var part in new Component[] { sc.colChecker, sc.reefController, sc.angleControllerMid, sc.angleControllerLeft, sc.angleControllerRight, sc.midRopeAttachment, sc.mastReefAttachment, sc.mastReefAttExtension })
                        if (part && part.transform.IsChildOf(root) && part.transform != root) Object.DestroyImmediate(part.gameObject);
                if (s) { Object.DestroyImmediate(s.gameObject); sails++; }
            }
            foreach (var rc in c.GetComponentsInChildren<RopeController>(true).ToList())
                if (rc && (rc is RopeControllerSailAngle || rc is RopeControllerSailAngleJib || rc is RopeControllerSailAngleSquare || rc is RopeControllerSailReef) && rc.gameObject != c) { Object.DestroyImmediate(rc.gameObject); stale++; }
            done.Add("items " + items + ", sails " + sails + ", sail rope controllers left " + stale);
            foreach (var w in c.GetComponentsInChildren<GPButtonSteeringWheel>(true)) wheels.Add(w.transform);
            int scripts = 0;
            for (int pass = 0; pass < 6; pass++)
            {
                int now = 0;
                foreach (var m in c.GetComponentsInChildren<MonoBehaviour>(true)) if (m && !FleetKept(m.GetType()) && !HullStrip.Required(m)) { Object.DestroyImmediate(m); now++; }
                scripts += now; if (now == 0) break;
            }
            int dummies = 0, nulled = 0;
            foreach (var r in PointingOut(c))
            {
                object value = null;
                if (r.Comp is BoatPartOption && (r.Field.Name == "walkColObject" || r.Field.Name == "childOptions") && r.Target is GameObject walk)
                {
                    var d = new GameObject("walk dummy " + r.Comp.name); d.transform.SetParent(root, false); d.SetActive(walk.activeSelf); value = d; dummies++;
                }
                else nulled++;
                if (r.Index < 0) r.Field.SetValue(r.Owner, value); else ((IList)r.Field.GetValue(r.Owner))[r.Index] = value;
            }
            int joints = 0;
            foreach (var j in c.GetComponentsInChildren<Joint>(true)) if (j.connectedBody && !j.connectedBody.transform.IsChildOf(root)) { Object.DestroyImmediate(j); joints++; }
            foreach (var cl in c.GetComponentsInChildren<Cloth>(true)) if (cl.capsuleColliders != null && cl.capsuleColliders.Any(k => k && !k.transform.IsChildOf(root))) cl.capsuleColliders = cl.capsuleColliders.Where(k => k && k.transform.IsChildOf(root)).ToArray();
            done.Add("scripts removed " + scripts + ", deck dummies " + dummies + ", references out nulled " + nulled + ", joints out " + joints + " (unbound meshes: the template's DropUnbound)");
            foreach (var m in c.GetComponentsInChildren<Mast>(true)) { m.sails = new List<GameObject>(); m.startSailPrefab = null; m.startSailPrefabs = new GameObject[0]; m.startSailsHeightOffsets = new float[0]; }
            var colors = c.GetComponent<BoatCustomColors>();
            if (colors) foreach (var f in PaintTint) { var m = Fields.Get<Material>(colors, f); if (m) { var own = new Material(m); paint.Add(own); Fields.Set(colors, f, own); } }
            if (colors) foreach (var f in PaintParts) { var list = Fields.Get<MeshRenderer[]>(colors, f); if (list != null && list.Any(r => !r)) Fields.Set(colors, f, list.Where(r => r).ToArray()); }
            done.Add("paint materials " + paint.Count);
            var refs = c.GetComponent<BoatRefs>(); var originalRefs = original.GetComponent<BoatRefs>();
            if (refs) refs.masts = new Mast[originalRefs && originalRefs.masts != null ? originalRefs.masts.Length : 0];
            foreach (var m in c.GetComponentsInChildren<MonoBehaviour>(true)) if (m && m.enabled && !FleetLiveNames.Contains(m.GetType().Name)) m.enabled = false;
            foreach (var b in c.GetComponentsInChildren<Behaviour>(true)) if (b && (b is Light || b.GetType().Name == "AudioSource")) b.enabled = false;
            foreach (var rb in c.GetComponentsInChildren<Rigidbody>(true)) FleetHold(rb);
            report = string.Join("; ", done.ToArray()) + ", wheels " + wheels.Count;
            return c;
        }
        private sealed class OutRef { internal Component Comp; internal object Owner; internal System.Reflection.FieldInfo Field; internal int Index = -1; internal Object Target; }
        private static readonly Dictionary<Type, System.Reflection.FieldInfo[]> serializedFields = new Dictionary<Type, System.Reflection.FieldInfo[]>();
        private static System.Reflection.FieldInfo[] SerializedFields(Type type)
        {
            if (serializedFields.TryGetValue(type, out var known)) return known;
            var list = new List<System.Reflection.FieldInfo>();
            for (var t = type; t != null && t != typeof(MonoBehaviour) && t != typeof(Behaviour) && t != typeof(Component) && t != typeof(Object) && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                    if (!f.IsNotSerialized && (f.IsPublic || f.IsDefined(typeof(SerializeField), true)) && !typeof(Delegate).IsAssignableFrom(f.FieldType)) list.Add(f);
            return serializedFields[type] = list.ToArray();
        }
        private static List<OutRef> PointingOut(GameObject root)
        {
            var found = new List<OutRef>();
            foreach (var m in root.GetComponentsInChildren<MonoBehaviour>(true)) if (m) PointingOut(m, m, root.transform, found, 0);
            return found;
        }
        private static bool OutOf(Object o, Transform root)
        {
            var t = o is GameObject g ? g.transform : o is Component k ? k.transform : null;
            return t && t.gameObject.scene.IsValid() && !t.IsChildOf(root);
        }
        private static void PointingOut(object owner, Component comp, Transform root, List<OutRef> found, int depth)
        {
            foreach (var f in SerializedFields(owner.GetType()))
            {
                object v; try { v = f.GetValue(owner); } catch { continue; }
                if (v == null) continue;
                var ft = f.FieldType;
                if (typeof(Object).IsAssignableFrom(ft)) { if (v is Object o && o && OutOf(o, root)) found.Add(new OutRef { Comp = comp, Owner = owner, Field = f, Target = o }); continue; }
                var elem = ft.IsArray ? ft.GetElementType() : ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(List<>) ? ft.GetGenericArguments()[0] : null;
                if (elem != null)
                {
                    if (!(v is IList list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var e = list[i]; if (e == null) continue;
                        if (typeof(Object).IsAssignableFrom(elem)) { if (e is Object o && o && OutOf(o, root)) found.Add(new OutRef { Comp = comp, Owner = owner, Field = f, Index = i, Target = o }); }
                        else if (depth < 3 && elem.IsClass && elem != typeof(string) && elem.IsSerializable) PointingOut(e, comp, root, found, depth + 1);
                    }
                    continue;
                }
                if (depth < 3 && ft.IsClass && ft != typeof(string) && ft.IsSerializable) PointingOut(v, comp, root, found, depth + 1);
            }
        }
    }

    internal static class FleetCompat
    {
        private static bool done;
        private static readonly string[][] Hooks =
        {
            new[] { "ShipyardExpansion.Patches.Patch+PartsPatch", "Adder" },
            new[] { "ShipyardExpansion.SailDataManager", "LoadSailConfig" },
            new[] { "ShipyardExpansion.SailDataManager", "SaveSailConfig" },
            new[] { "MoreSailwindSails.Stays.FishermansStay.FishermansStayRegistry", "Register" },
        };
        internal static readonly List<string> Hooked = new List<string>();
        internal static void Ensure()
        {
            if (done) return; done = true;
            var harmony = new Harmony(Plugin.Guid + ".fleetclone");
            foreach (var h in Hooks)
            {
                try
                {
                    var type = TypeOf(h[0]); var method = type != null ? AccessTools.Method(type, h[1]) : null;
                    if (method == null) continue;
                    harmony.Patch(method, prefix: new HarmonyMethod(typeof(FleetCompat), nameof(Skip)));
                    Hooked.Add(h[0] + "." + h[1]);
                }
                catch (Exception e) { Plugin.Log?.LogWarning("Visible traders: " + h[0] + "." + h[1] + " not skipped for the fleet's clones (" + e.Message + "); a fleet ship may be drawn on its stock rig."); }
            }
            Plugin.Log?.LogInfo("Visible traders: the fleet's clones skip " + (Hooked.Count > 0 ? string.Join(", ", Hooked.ToArray()) : "no other mod's hook (none loaded)") + ".");
        }
        private static bool Skip(object[] __args) => !(__args != null && __args.Length > 0 && __args[0] is Component c && FleetCopies.IsFleetClone(c));

        private static readonly string[][] Lists = { new[] { "NANDTweaks.Patches.BoatListCreator", "boatList" } };
        private static List<System.Reflection.FieldInfo> lists;
        private static List<System.Reflection.FieldInfo> ListFields()
        {
            if (lists != null) return lists;
            lists = new List<System.Reflection.FieldInfo>();
            foreach (var l in Lists) { var t = TypeOf(l[0]); var f = t != null ? AccessTools.Field(t, l[1]) : null; if (f != null && f.IsStatic && typeof(System.Collections.IList).IsAssignableFrom(f.FieldType)) lists.Add(f); }
            return lists;
        }
        internal static Type TypeOf(string name)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                try { var t = a.GetType(name, false); if (t != null) return t; } catch (Exception) { }
            return null;
        }
        internal static void Forget(GameObject clone)
        {
            if (!clone) return;
            foreach (var f in ListFields())
                try
                {
                    if (!(f.GetValue(null) is System.Collections.IList list)) continue;
                    for (int i = list.Count - 1; i >= 0; i--) if (list[i] is Component c && c && c.transform.IsChildOf(clone.transform)) list.RemoveAt(i);
                }
                catch (Exception e) { Plugin.Log?.LogWarning("Visible traders: a fleet clone not taken off " + f.DeclaringType?.FullName + "." + f.Name + " (" + e.Message + ")."); }
        }
        internal static int Listed(GameObject clone)
        {
            int n = 0; if (!clone) return 0;
            foreach (var f in ListFields()) if (f.GetValue(null) is System.Collections.IList list) foreach (var e in list) if (e is Component c && c && c.transform.IsChildOf(clone.transform)) n++;
            return n;
        }

        private static bool texLooked; private static Type texType, scalerType; private static System.Reflection.FieldInfo texName, texAll; private static System.Reflection.MethodInfo texSet, angleGet, flippedGet, angleSet, flipSet;
        private static bool Textures()
        {
            if (!texLooked)
            {
                texLooked = true;
                if (TraderRigs.HasPlugin(TraderRigs.ShipyardExpansionGuid))
                    try
                    {
                        texType = TypeOf("ShipyardExpansion.Scripts.SailTextureChanger");
                        if (texType != null) { texName = AccessTools.Field(texType, "textureIndex"); texAll = AccessTools.Field(texType, "textures"); texSet = AccessTools.Method(texType, "SetTexture", new[] { typeof(string) }); }
                        scalerType = TypeOf("ShipyardExpansion.SailScaler");
                        if (scalerType != null)
                        {
                            angleGet = AccessTools.PropertyGetter(scalerType, "Angle"); flippedGet = AccessTools.PropertyGetter(scalerType, "Flipped");
                            angleSet = AccessTools.Method(scalerType, "SetAngle", new[] { typeof(float) }); flipSet = AccessTools.Method(scalerType, "FlipJib", new[] { typeof(bool) });
                        }
                    }
                    catch (Exception e) { Plugin.Log?.LogWarning("Visible traders: Shipyard Expansion's sail settings not read (" + e.Message + "); fleet ships show their sails' own."); }
            }
            return texType != null && texName != null && texSet != null;
        }
        private static bool Scalers() => Textures() && scalerType != null && angleGet != null && flippedGet != null && angleSet != null && flipSet != null;
        internal static void SailShape(GameObject sail, out float angle, out bool flipped)
        {
            angle = float.NaN; flipped = false;
            if (!sail || !Scalers()) return;
            var c = sail.GetComponent(scalerType); if (!c) return;
            float a = angleGet.Invoke(c, null) is float f ? f : 0f; a = Mathf.Repeat(a, 360f);
            if (a > .01f && a < 359.99f) angle = a;
            flipped = flippedGet.Invoke(c, null) is bool b && b;
        }
        internal static GameObject SailOf(BoatRefs refs, int mast, int k, int prefab)
        {
            var m = refs && refs.masts != null && mast >= 0 && mast < refs.masts.Length ? refs.masts[mast] : null;
            var g = m && m.sails != null && k >= 0 && k < m.sails.Count ? m.sails[k] : null; var s = g ? g.GetComponent<Sail>() : null;
            return s && s.prefabIndex == prefab ? g : null;
        }
        internal static string SailTexture(GameObject sail, int prefab)
        {
            if (!sail || !Textures()) return null;
            var c = sail.GetComponent(texType); var name = c ? texName.GetValue(c) as string : null;
            if (string.IsNullOrEmpty(name) || name.IndexOf('\n') >= 0) return null;
            var prefabs = PrefabsDirectory.instance ? PrefabsDirectory.instance.sails : null;
            var own = prefabs != null && prefab >= 0 && prefab < prefabs.Length && prefabs[prefab] ? prefabs[prefab].GetComponent(texType) : null;
            return own && texName.GetValue(own) as string == name ? null : name;
        }
        internal const string EmblemsKey = "fluffyjesus.sailwind.sailemblems";
        private static bool emLooked, emReady; private static Type emType; private static System.Reflection.MethodInfo emSet, emDecode, emEncode;
        private static System.Reflection.FieldInfo emState, emCanvas, emJob, emRepaint, emStalled, emLimitValue; private static System.Reflection.FieldInfo[] emTextures;
        private static BepInEx.Configuration.ConfigEntry<int> emLimit;
        private static bool Emblems()
        {
            if (emLooked) return emReady;
            emLooked = true;
            if (!TraderRigs.HasPlugin(EmblemsKey)) return false;
            try
            {
                emType = TypeOf("SailEmblems.SailEmblem"); var state = TypeOf("SailEmblems.EmblemState"); var canvas = TypeOf("SailEmblems.PaintedCanvas");
                if (emType != null && state != null && canvas != null)
                {
                    emSet = AccessTools.Method(emType, "Set"); emDecode = AccessTools.Method(state, "TryDecode"); emEncode = AccessTools.Method(state, "Encode");
                    emState = AccessTools.Field(emType, "State"); emCanvas = AccessTools.Field(emType, "pc"); emJob = AccessTools.Field(emType, "job"); emRepaint = AccessTools.Field(emType, "repaint"); emStalled = AccessTools.Field(emType, "stalled");
                    emTextures = new[] { "Painted", "Clean", "Bump" }.Select(n => AccessTools.Field(canvas, n)).ToArray();
                    emReady = emSet != null && emDecode != null && emEncode != null && emState != null && emCanvas != null && emJob != null && emRepaint != null && emStalled != null && emTextures.All(f => f != null);
                }
                if (!emReady) { Plugin.Log?.LogWarning("Visible traders: Sail Emblems' painter not as known; fleet ships show plain sails."); return false; }
                emLimit = AccessTools.Field(TypeOf("SailEmblems.Plugin"), "Resolution")?.GetValue(null) as BepInEx.Configuration.ConfigEntry<int>;
                emLimitValue = AccessTools.Field(typeof(BepInEx.Configuration.ConfigEntry<int>), "_typedValue");
                var start = AccessTools.Method(TypeOf("SailEmblems.PaintJob"), "Start");
                if (emLimit != null && emLimitValue != null && start != null)
                    new Harmony(Plugin.Guid + ".fleetclone").Patch(start, prefix: new HarmonyMethod(typeof(FleetCompat), nameof(SmallPaint)), finalizer: new HarmonyMethod(typeof(FleetCompat), nameof(SmallPaintDone)));
                else Plugin.Log?.LogWarning("Visible traders: Sail Emblems' size limit not found; fleet ships are painted at its own size.");
            }
            catch (Exception e) { emReady = false; Plugin.Log?.LogWarning("Visible traders: Sail Emblems not read (" + e.Message + "); fleet ships show plain sails."); }
            return emReady;
        }
        private static void SmallPaint(Sail __0, out int __state)
        {
            __state = 0;
            if (!FleetCopies.Painting(__0) || emLimit.Value <= Rules.FleetEmblemSide) return;
            __state = emLimit.Value; emLimitValue.SetValue(emLimit, Rules.FleetEmblemSide);
        }
        private static void SmallPaintDone(int __state) { if (__state > 0) emLimitValue.SetValue(emLimit, __state); }
        internal static string WithEmblems(string rig, int ship, BoatRefs refs)
        {
            if (!Emblems()) return rig;
            try
            {
                string text = null; GameState.modData?.TryGetValue(EmblemsKey, out text); var saved = Rules.SavedEmblems(text, ship);
                return Rules.EmblemLines(rig, (mast, k, prefab, n) =>
                {
                    var sail = SailOf(refs, mast, k, prefab); var c = sail ? sail.GetComponent(emType) : null;
                    return c ? emEncode.Invoke(emState.GetValue(c), null) as string : saved.TryGetValue(mast + ":" + prefab + ":" + n, out var kept) ? kept : null;
                });
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Visible traders: Sail Emblems' paint not read (" + (e.InnerException ?? e).Message + "); the ship shows plain sails in the fleet."); return rig; }
        }
        internal static List<Component> PutEmblems(BoatRefs refs, RigPlan p, out string missed)
        {
            missed = null;
            if (p.Sails.All(s => string.IsNullOrEmpty(s.Emblem))) return null;
            if (!Emblems()) { missed = "Sail Emblems not loaded"; return null; }
            var put = new List<Component>(); var miss = new List<string>(); var onMast = new Dictionary<int, int>();
            foreach (var s in p.Sails)
            {
                int k = onMast.TryGetValue(s.Mast, out var n) ? n : 0; onMast[s.Mast] = k + 1;
                if (string.IsNullOrEmpty(s.Emblem)) continue;
                string which = "sail " + s.Prefab + " on mast " + s.Mast;
                var sail = SailOf(refs, s.Mast, k, s.Prefab); if (!sail) { miss.Add(which + " (not found)"); continue; }
                try
                {
                    var state = new object[] { s.Emblem, null };
                    if (!(bool)emDecode.Invoke(null, state)) { miss.Add(which + " (" + s.Emblem + ")"); continue; }
                    emSet.Invoke(null, new[] { sail.GetComponent<Sail>(), state[1], false });
                    var c = sail.GetComponent(emType); if (c) put.Add(c);
                }
                catch (Exception e) { miss.Add(which + " (" + (e.InnerException ?? e).Message + ")"); }
            }
            if (miss.Count > 0) missed = string.Join(", ", miss.ToArray());
            return put.Count > 0 ? put : null;
        }
        internal static bool EmblemsDry(List<Component> emblems)
        {
            bool dry = true;
            foreach (var c in emblems)
            {
                if (!c) continue;
                c.GetComponent<Sail>().currentUnroll = 1f;
                if (!(bool)emStalled.GetValue(c) && ((bool)emRepaint.GetValue(c) || emJob.GetValue(c) != null)) dry = false;
            }
            return dry;
        }
        private static readonly string[] EmblemMaps = { "_MainTex", "_BumpMap" };
        internal static string KeepEmblems(HullTemplate t, List<Component> emblems)
        {
            var painted = new Dictionary<Texture, KeyValuePair<object, System.Reflection.FieldInfo>>(); long bytes = 0;
            foreach (var c in emblems)
            {
                var canvas = c ? emCanvas.GetValue(c) : null; if (canvas == null) continue;
                foreach (var f in emTextures) { var x = f.GetValue(canvas) as Texture2D; if (x) painted[x] = new KeyValuePair<object, System.Reflection.FieldInfo>(canvas, f); }
            }
            foreach (var s in t.Sails)
            {
                var cloth = s.T ? s.T.GetComponentInChildren<Cloth>(true) : null; var r = cloth ? cloth.GetComponent<Renderer>() : null; if (!r) continue;
                var mats = r.sharedMaterials;
                foreach (var m in mats)
                    foreach (var map in EmblemMaps)
                    {
                        var x = m && m.HasProperty(map) ? m.GetTexture(map) as Texture2D : null; if (!x || t.Emblems.Contains(x) || !painted.TryGetValue(x, out var from)) continue;
                        from.Value.SetValue(from.Key, null); x.Apply(false, true); t.Emblems.Add(x); bytes += (long)x.width * x.height * 16 / 3;
                    }
                if (mats.Length == 2 && mats[1] && t.Emblems.Contains(mats[1].mainTexture as Texture2D)) s.Front = mats[1];
            }
            return t.Emblems.Count + " textures, " + (bytes / 1048576.0).ToString("F1") + " MB, " + t.Sails.Count(s => s.Front) + " front side only";
        }
        internal static string PutSails(BoatRefs refs, RigPlan p, out string missed)
        {
            int textures = 0, angles = 0, flips = 0; var miss = new List<string>(); var onMast = new Dictionary<int, int>();
            foreach (var s in p.Sails)
            {
                int k = onMast.TryGetValue(s.Mast, out var n) ? n : 0; onMast[s.Mast] = k + 1;
                bool shape = !float.IsNaN(s.Angle) || s.Flipped;
                if (string.IsNullOrEmpty(s.Texture) && !shape) continue;
                string which = "sail " + s.Prefab + " on mast " + s.Mast;
                if (!Textures()) { miss.Add(which + " (Shipyard Expansion not loaded)"); continue; }
                var sail = SailOf(refs, s.Mast, k, s.Prefab);
                if (!sail) { miss.Add(which + " (not found)"); continue; }
                if (shape)
                {
                    var sc = Scalers() ? sail.GetComponent(scalerType) : null;
                    if (!sc) miss.Add(which + "'s angle and jib side (no SailScaler)");
                    else
                        try
                        {
                            if (!float.IsNaN(s.Angle)) { angleSet.Invoke(sc, new object[] { s.Angle }); angles++; }
                            if (s.Flipped) { flipSet.Invoke(sc, new object[] { true }); flips++; }
                        }
                        catch (Exception e) { miss.Add(which + "'s angle or jib side (" + (e.InnerException ?? e).Message + ")"); }
                }
                if (string.IsNullOrEmpty(s.Texture)) continue;
                var c = sail.GetComponent(texType);
                if (!c) { miss.Add(which + "'s texture " + s.Texture + " (no texture changer)"); continue; }
                if (texAll?.GetValue(null) is System.Collections.IDictionary all && !all.Contains(s.Texture)) { miss.Add(which + "'s texture " + s.Texture + " (not among its textures)"); continue; }
                try { texSet.Invoke(c, new object[] { s.Texture }); textures++; }
                catch (Exception e) { miss.Add(which + "'s texture " + s.Texture + " (" + (e.InnerException ?? e).Message + ")"); }
            }
            missed = miss.Count > 0 ? string.Join(", ", miss.ToArray()) : null;
            var put = new List<string>();
            if (textures > 0) put.Add(textures + (textures == 1 ? " texture" : " textures"));
            if (angles > 0) put.Add(angles + (angles == 1 ? " angle" : " angles"));
            if (flips > 0) put.Add(flips + (flips == 1 ? " jib side" : " jib sides"));
            return put.Count > 0 ? string.Join(", ", put.ToArray()) : null;
        }
    }

    internal static class FleetFlags
    {
        private static bool looked, ready;
        private static Func<int> stamp; private static Func<Texture> picture; private static Func<Action, bool> choose; private static Func<bool> close;
        private static Func<Transform, Vector4> masthead; private static Func<Transform, Vector4, GameObject> hang;
        internal static bool Ready { get { if (!looked) Look(); return ready; } }
        private static void Look()
        {
            looked = true; var type = FleetCompat.TypeOf("FlyingColors.FleetFlag"); if (type == null) return;
            try
            {
                stamp = Bind<Func<int>>(type, "get_Stamp"); picture = Bind<Func<Texture>>(type, "get_Picture"); choose = Bind<Func<Action, bool>>(type, "Choose"); close = Bind<Func<bool>>(type, "Close");
                masthead = Bind<Func<Transform, Vector4>>(type, "Masthead"); hang = Bind<Func<Transform, Vector4, GameObject>>(type, "Hang");
                Bind<Action<Action>>(type, "set_Changed")(Changed);
                ready = true; Plugin.Log?.LogInfo("Visible traders: Flying Colors found; the fleet can fly a flag.");
            }
            catch (Exception e) { Off(e); }
        }
        private static T Bind<T>(Type type, string name) where T : class => Delegate.CreateDelegate(typeof(T), type, name) as T;
        private static void Changed() => FleetCopies.FlagPicked = true;
        private static void Off(Exception e) { ready = false; Plugin.Log?.LogWarning("Visible traders: Flying Colors' fleet flag not as known (" + e + "); the fleet's ships are drawn without it."); }
        internal static int Stamp { get { if (!Ready) return 0; try { return stamp(); } catch (Exception e) { Off(e); return 0; } } }
        internal static Texture Picture { get { if (!Ready) return null; try { return picture(); } catch (Exception e) { Off(e); return null; } } }
        internal static bool Choose(Action closed) { if (!Ready) return false; try { return choose(closed); } catch (Exception e) { Off(e); return false; } }
        internal static bool Close() { if (!Ready) return false; try { return close(); } catch (Exception e) { Off(e); return false; } }
        internal static Vector4 Masthead(Transform ship) { if (!Ready) return Vector4.zero; try { return masthead(ship); } catch (Exception e) { Off(e); return Vector4.zero; } }
        internal static GameObject Hang(Transform ship, Vector4 at) { if (!Ready) return null; try { return hang(ship, at); } catch (Exception e) { Off(e); return null; } }
    }

    internal static class VisibleTraders
    {
        internal enum Phase { Sail, LegOut, Wait, LegIn, Moored, Anchored }
        internal sealed class Visual
        {
            internal BoatState Boat; internal TraderCopy Copy; internal int Hull, Class; internal string Key; internal Vector2 Size; internal float Draft;
            internal int[] SinkGoods; internal float SinkTarget, Sink = float.NaN;
            internal Phase Phase;
            internal LanePath Path; internal int From = -1, To = -1; internal float S;
            internal double SExact; internal float SKept = float.NaN;
            internal LanePath Leg; internal float U; internal TraderBerth Berth; internal int Slot = -1, Port = -1;
            internal Vector2 AnchorAt; internal bool Shares;
            internal double PX, PZ;
            internal Vector2 Pos { get => new Vector2((float)PX, (float)PZ); set { PX = value.x; PZ = value.y; } }
            internal float Yaw, Pitch, Roll, Offset, Avoid, AvoidTill, Unroll, Speed, Wind, NextWind = -1, NextContact, NextCheck;
            internal Vector2 Velocity; internal int Side;
            internal bool Placed;
            internal bool Settled;
            internal int LastGood;
            internal float Heave = float.NaN, NextShips;
            internal float FurledSince = -1; internal bool SailsParked;
            internal int ShowStep;
            internal Vector3 TargetReal; internal Quaternion TargetRot;
            internal double TX, TZ;
            internal Vector3 Apparent; internal float Awa, SideFor; internal int[] SailSides; internal float[] SailSideFor;
            internal bool Goose; internal float GooseFor; internal int GooseSide;
            internal bool SquareSet; internal float SquareFor, SquareUnroll; internal Phase TrimPhase;
            internal bool KeepHeading, Sternway; internal float KeepFrom, AimOff;
            internal int Way = 1;
            internal bool Back, Astern;
            internal float BackTo = -1, HoldAt = -1, StopGap = -1, Aside = float.NaN, AsideTill, NextWays, NextAlt, NextLeave;
            internal int BesideCount; internal readonly Vector2[] Beside = new Vector2[4]; internal float BesideTill;
            internal bool OffBerth; internal float BerthBehind;
            internal readonly float[] Water = { float.NaN, float.NaN, float.NaN, float.NaN };
            internal readonly TraderRep.State Rep = new TraderRep.State();
        }
        internal static double TrafficDt;
        private static readonly Dictionary<int, Visual> shown = new Dictionary<int, Visual>();
        internal static readonly Dictionary<int, int> berthHolders = new Dictionary<int, int>();
        internal static readonly Dictionary<int, List<Visual>> anchorPlaces = new Dictionary<int, List<Visual>>();
        internal static readonly Dictionary<int, IslandHorizon> islandOf = new Dictionary<int, IslandHorizon>();
        internal static readonly Collider[] found = new Collider[256];
        private static float nextScan;
        private static bool? scrambled;
        private static bool askedEarly; private static float nextEarly;
        private static bool failedOnce;
        internal static System.Reflection.FieldInfo windTarget;
        internal static System.Reflection.MethodInfo chaoticLerp; internal static bool chaoticLooked;
        internal static IEnumerable<Visual> Shown => shown.Values;
        internal static Visual Of(int id) => shown.TryGetValue(id, out var v) ? v : null;
        internal static double LastShowMs, MaxShowMs, MaxFrameMs, LastFrameMs, BeginMs;
        internal static int ShowStepsRun;
        internal static readonly double[] ShowStepMs = new double[3];
        internal static readonly List<string> ClothMs = new List<string>();
        private static readonly Stopwatch watch = new Stopwatch();

        private static object rankFleet; private static int rankFleetCount;
        private static readonly Dictionary<int, int> rankCache = new Dictionary<int, int>();
        internal static int HullOf(BoatState b)
        {
            int mine = OfficeEntry.OfficeFleet.IndexOf(b);
            if (mine >= 0) { var s = World.State.office; return s?.fleetHull != null && mine < s.fleetHull.Length && HullData.Hulls.Contains(s.fleetHull[mine]) ? s.fleetHull[mine] : -1; }
            int rank = -1;
            var row = TraderEntry.FleetDefinitions.Look(b.group, b.home, false) ?? TraderEntry.FleetDefinitions.Look(b.group, b.home, true);
            if (row != null && row.Hulls.Length > 1)
            {
                var fleet = World.State.fleet;
                if (!ReferenceEquals(rankFleet, fleet) || rankFleetCount != fleet.Count) { rankCache.Clear(); rankFleet = fleet; rankFleetCount = fleet.Count; }
                if (!rankCache.TryGetValue(b.id, out rank))
                    rankCache[b.id] = rank = TraderEntry.FleetDefinitions.Place(b, fleet);
            }
            return Rules.TraderHull(b.group, b.home, rank);
        }
        private static object planFleet; private static int planFleetCount;
        private static readonly Dictionary<int, string> planCache = new Dictionary<int, string>();
        internal static string PlanOf(BoatState b)
        {
            var fleet = World.State.fleet;
            if (!ReferenceEquals(planFleet, fleet) || planFleetCount != fleet.Count) { planCache.Clear(); planFleet = fleet; planFleetCount = fleet.Count; }
            if (planCache.TryGetValue(b.id, out var known)) return known;
            return planCache[b.id] = FindPlan(b, fleet);
        }
        private static string FindPlan(BoatState b, List<BoatState> fleet)
        {
            bool ffl = Lagoon(b);
            var row = TraderEntry.FleetDefinitions.Look(b.group, b.home, ffl);
            int place = row != null && row.Plans.Length > 1 ? TraderEntry.FleetDefinitions.Place(b, fleet) : -1;
            return Rules.TraderPlan(b.group, b.home, ffl, place);
        }
        private static bool Lagoon(BoatState b) => TraderEntry.FleetDefinitions.HasLagoonRow(b.group) && b.network != null && b.network.Any(p => Rules.LagoonPort(p));
        internal static string KeyOf(BoatState b)
        {
            int hull = HullOf(b); if (hull < 0) return null;
            if (OfficeEntry.OfficeFleet.IndexOf(b) >= 0) return FleetCopies.FleetDrawKey(b.id);
            string plan = PlanOf(b);
            return plan != null && TraderHulls.Template(plan) != null ? plan : Rules.TraderKey(null, hull);
        }
        private static void Wear(BoatState b, TraderCopy copy)
        {
            var all = TraderOutfits.Outfits; if (all.Count == 0 || !copy.HelmLook) return;
            int ship = OfficeEntry.OfficeFleet.IndexOf(b); var trader = ship >= 0 ? FleetTraderEntry.FleetTraders.Of(ship) : null;
            if (trader != null && trader.look > 0 && TraderOutfits.DressLook(copy, trader.look))
            {
                Plugin.Log?.LogInfo("Visible traders: fleet ship " + b.id + " wears its trader's look " + TraderOutfits.LookText(trader.look) + ".");
                return;
            }
            int style = Rules.HelmsmanStyle(b.group, b.home, Lagoon(b));
            var worn = new HashSet<int>(TraderHulls.Copies.Where(c => c != copy && c.Boat != null && c.Outfit >= 0).Select(c => c.Outfit));
            int pick = Rules.PickOutfit(style, all.Select(o => o.Kind).ToList(), worn, UnityEngine.Random.value * .999999);
            TraderOutfits.Dress(copy, pick);
            if (pick >= 0) Plugin.Log?.LogInfo("Visible traders: trader " + b.id + " (" + b.group + ", style " + (style >= 0 ? Rules.OutfitNames[style] : "any") + ") wears outfit " + pick + " (" + (all[pick].Kind >= 0 ? Rules.OutfitNames[all[pick].Kind] : "unknown") + ", from " + all[pick].From + "); outfits worn by the other drawn: " + worn.Count + ".");
        }
        internal static void Redress(int ship)
        {
            var ships = OfficeEntry.OfficeFleet.Ships; if (ship < 0 || ship >= ships.Count || ships[ship] == null) return;
            if (shown.TryGetValue(ships[ship].id, out var v) && v.Copy != null) Wear(ships[ship], v.Copy);
        }
        internal static LanePath TripOf(BoatState b) => b.destination >= 0 ? LaneMap.Trip(b.origin, b.destination, b.lane) : null;
        internal static bool PlaceOf(BoatState b, out Vector2 at)
        {
            at = default;
            if (b.destination >= 0)
            {
                var p = TripOf(b); if (p == null) return false;
                at = p.At((float)Rules.TripPlace(b.trip, b.remaining, p.Length)); return true;
            }
            var h = LaneMap.HarbourOf(b.origin); if (h == null) return false;
            var kept = KeptBerth(b); if (kept != null) { at = kept.Centre; return true; }
            at = h.AnchorLeg != null && Refs.observerMirror && !TraderPlaces.PortLoaded(b.origin) ? h.Anchorage : h.Approach; return true;
        }
        internal static void OnDepart(BoatState b, double time)
        {
            int choices = LaneMap.Loaded ? LaneMap.Choices(b.origin, b.destination) : 0;
            b.lane = Rules.PickLane(b.id, time, choices);
        }

        private static Transform marker;
        private static int lagSteps;
        private static bool framed; private static Vector3 frameLag; private static Vector2 framePlayer;
        private static void Frame(bool on)
        {
            framed = false;
            if (on) { frameLag = WorldLag(); framePlayer = PlayerReal(); framed = true; }
        }
        internal static Vector3 WorldLag() => framed ? frameLag : MeasureLag();
        private static Vector3 MeasureLag()
        {
            var fom = FloatingOriginManager.instance; if (!fom || !Refs.shiftingWorld) return Vector3.zero;
            var origin = fom.RealPosToShiftingPos(Vector3.zero);
            if (!marker)
            {
                marker = new GameObject("EconomyOverhaul world marker").transform;
                marker.SetParent(Refs.shiftingWorld, false); marker.position = origin; lagSteps = 0;
                return Vector3.zero;
            }
            var lag = marker.position - origin; lag.y = 0;
            return lag.sqrMagnitude < 1e-4f ? Vector3.zero : lag;
        }
        private static void CheckMarker()
        {
            if (WorldLag() == Vector3.zero) { lagSteps = 0; return; }
            if (++lagSteps > 5) { marker.position = FloatingOriginManager.instance.RealPosToShiftingPos(Vector3.zero); lagSteps = 0; }
        }
        internal static Vector2 PlayerReal()
        {
            if (framed) return framePlayer;
            var p = FloatingOriginManager.instance.ShiftingPosToRealPos(Refs.observerMirror.transform.position - WorldLag());
            return new Vector2(p.x, p.z);
        }
        internal static Vector3 Shift(Vector2 real, float y = 0) => Shifted(new Vector3(real.x, y, real.y));
        internal static Vector3 Shifted(Vector3 real) => FloatingOriginManager.instance.RealPosToShiftingPos(real) + WorldLag();
        private static Vector3 ShiftedTarget(Visual v)
        {
            var o = FloatingOriginManager.instance.outCurrentOffset; var lag = WorldLag();
            return new Vector3((float)(v.TX + o.x) + lag.x, v.TargetReal.y + o.y + lag.y, (float)(v.TZ + o.z) + lag.z);
        }
        internal static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        internal static Vector2 DirOf(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        internal static Vector2 WindBlows()
        {
            var w = new Vector2(global::Wind.currentWind.x, global::Wind.currentWind.z);
            return w.sqrMagnitude > 1e-4f ? w.normalized : Vector2.up;
        }

        internal static void SettingChanged()
        {
            if (!Settings.VisibleTradersEnabled) Off();
        }
        internal static void Off() { ReleaseAll(); TraderPool.ClearPool(); TraderContacts.NpcBoats(false); }
        internal static void Reset()
        {
            ReleaseAll(); FleetCopies.FleetAbort(); TraderRep.Reset(); keptBerth.Clear(); scrambled = null; askedEarly = false; islandOf.Clear(); TraderPlaces.islandMiss.Clear(); failedOnce = false; TraderContacts.nextRegistered = 0; TraderContacts.nextHulls = -1; TraderContacts.hullPartOf.Clear(); TraderContacts.npcBoatOf.Clear();
            TraderEntry.ScrambledLanes.Cancel(); LaneMap.Use(null);
        }
        private static void ReleaseAll() { foreach (var v in shown.Values.ToList()) Release(v); berthHolders.Clear(); anchorPlaces.Clear(); toBegin.Clear(); }
        private static readonly List<BoatState> toBegin = new List<BoatState>();
        private static readonly List<Visual> stepping = new List<Visual>();

        internal static void Update()
        {
            long t0 = FrameParts.Now;
            try { UpdateParts(); TraderRep.Tick(); TraderBubble.Step(); }
            finally { FrameParts.End(t0, shown.Count); }
        }
        private static void AskEarly()
        {
            if (askedEarly || scrambled != null || !(Startup.IsPreparing || GameState.currentlyLoading || World.Loading)) return;
            if (!FloatingOriginManager.instance || !LaneMap.Loaded || Refs.islands == null || Clock.Real < nextEarly) return;
            nextEarly = Clock.Real + .5f;
            if (!ScrambledSeasCompatibility.Scrambled) return;
            askedEarly = true;
            Plugin.Log?.LogInfo("Visible traders: Scrambled Seas has scrambled this game while it " + (Startup.IsPreparing ? "prepares its economy" : "loads") + ": the routes for this map are asked for now.");
            try { TraderEntry.ScrambledLanes.Request(TraderEntry.ScrambledInput.Read()); }
            catch (Exception e) { Plugin.Log?.LogError("Visible traders: the routes for this map could not be started early (they are asked for again once play begins): " + e); }
        }
        private static void UpdateParts()
        {
            long tp = FrameParts.Now; TraderHulls.Poll(); FrameParts.Add(FrameParts.Templates, tp);
            double dt = TrafficDt; TrafficDt = 0;
            if (!Settings.VisibleTradersEnabled || Uninstall.Prepared)
            {
                if (shown.Count > 0 || TraderPool.HasPool || TraderContacts.npcOff.Count > 0 || TraderContacts.NpcBoatsHidden) { long r = FrameParts.Now; Off(); FrameParts.Add(FrameParts.Release, r); }
                return;
            }
            if (!TraderHulls.Captured) return;
            long t = FrameParts.Now;
            if (!TraderPool.PoolDone && !GameState.currentlyLoading) { TraderPool.BuildStep(); FrameParts.Add(FrameParts.Build, t); }
            else if (!TraderPool.LooksReady && !GameState.currentlyLoading) { TraderPool.LookStep(); FrameParts.Add(FrameParts.Looks, t); }
            if (!World.Ready || World.Loading || Startup.BlocksGameplay || GameState.currentlyLoading || !Refs.observerMirror || !FloatingOriginManager.instance || !LaneMap.Loaded)
            { if (shown.Count > 0) ReleaseAll(); AskEarly(); return; }
            if (scrambled == null)
            {
                scrambled = ScrambledSeasCompatibility.Scrambled;
                if (scrambled.Value)
                {
                    Plugin.Log?.LogInfo("Visible traders: Scrambled Seas has scrambled this game: the routes for this map are being made; no trader is drawn until they are ready.");
                    try { TraderEntry.ScrambledLanes.Request(TraderEntry.ScrambledInput.Read()); }
                    catch (Exception e) { Plugin.Log?.LogError("Visible traders: the routes for this map could not be started: " + e); }
                }
                else { if (askedEarly) TraderEntry.ScrambledLanes.Cancel(); LaneMap.Use(null); Plugin.Log?.LogInfo("Visible traders: on."); }
            }
            if (scrambled.Value)
            {
                var map = TraderEntry.ScrambledLanes.Ready;
                if (map != null && LaneMap.Scrambled != map)
                {
                    LaneMap.Use(map);
                    Plugin.Log?.LogInfo("Visible traders: the routes for this map are ready (" + (Clock.Real - TraderEntry.ScrambledLanes.RequestedAt).ToString("F1") + " s after they were asked for): traders are drawn.");
                }
                if (map == null)
                {
                    if (TraderEntry.ScrambledLanes.Failure != null && !failedOnce) { failedOnce = true; Plugin.Log?.LogError("Visible traders: the routes for this map failed; no trader is drawn in this game: " + TraderEntry.ScrambledLanes.Failure); }
                    if (TraderContacts.npcOff.Count > 0 || TraderContacts.NpcBoatsHidden) TraderContacts.NpcBoats(false);
                    if (shown.Count > 0) ReleaseAll();
                    return;
                }
            }
            if (TraderPool.PoolDone && TraderPool.LooksReady && toBegin.Count == 0) { t = FrameParts.Now; if (FleetCopies.FleetStep()) FrameParts.Add(FrameParts.Build, t); }
            t = FrameParts.Now; bool searched = TraderContacts.NpcBoats(true); FrameParts.Add(FrameParts.Npc, t);
            watch.Restart();
            try
            {
                Frame(true);
                t = FrameParts.Now; bool scanned = false;
                if (!searched && Clock.Real >= nextScan) { nextScan = Clock.Real + .5f; Scan(); scanned = true; FrameParts.Add(FrameParts.Scan, t); }
                t = FrameParts.Now;
                while (!scanned && !searched && toBegin.Count > 0) { var b = toBegin[0]; toBegin.RemoveAt(0); if (!shown.ContainsKey(b.id)) { Begin(b); FrameParts.Add(FrameParts.Begin, t); break; } }
                t = FrameParts.Now;
                TraderPool.EnableQueued();
                FrameParts.Add(FrameParts.Cloth, t);
                float fdt = Time.deltaTime;
                stepping.Clear(); stepping.AddRange(shown.Values);
                foreach (var v in stepping)
                {
                    try { Step(v, (float)dt, fdt); if (shown.ContainsKey(v.Boat.id)) Place(v); }
                    catch (Exception e) { if (!failedOnce) { failedOnce = true; Plugin.Log?.LogError("Visible traders: trader " + v.Boat.id + " failed: " + e); } Release(v); }
                }
            }
            catch (Exception e) { if (!failedOnce) { failedOnce = true; Plugin.Log?.LogError("Visible traders: " + e); } }
            finally { Frame(false); }
            LastFrameMs = watch.Elapsed.TotalMilliseconds; if (LastFrameMs > MaxFrameMs) MaxFrameMs = LastFrameMs;
        }

        private static void Place(Visual v)
        {
            var c = v.Copy; if (!c.Go) return;
            var at = ShiftedTarget(v);
            c.Go.transform.SetPositionAndRotation(at, v.TargetRot);
            if (!v.Placed && c.Body) { c.Body.position = at; c.Body.rotation = v.TargetRot; }
            v.Placed = true;
        }
        internal static void FixedUpdate()
        {
            if (!Settings.VisibleTradersEnabled || !FloatingOriginManager.instance) return;
            CheckMarker();
            if (shown.Count == 0) return;
            float ahead = Time.fixedDeltaTime;
            foreach (var v in shown.Values)
            {
                var c = v.Copy; if (!c.Go || !c.Body || !v.Placed) continue;
                bool solid = Rules.CopySolid(v.Velocity.magnitude);
                if (c.Body.detectCollisions != solid) c.Body.detectCollisions = solid;
                c.Body.MovePosition(ShiftedTarget(v) + new Vector3(v.Velocity.x, 0f, v.Velocity.y) * ahead);
                c.Body.MoveRotation(v.TargetRot);
            }
        }

        private sealed class Want { internal BoatState B; internal float D; internal int Hull; internal string Key; internal bool Drawn, Sight; }
        private static void Scan()
        {
            var player = PlayerReal();
            var cam = Camera.main; bool seeing = cam; if (seeing) GeometryUtility.CalculateFrustumPlanes(cam, frustum);
            var want = new List<Want>();
            long t = FrameParts.Now;
            void Consider(BoatState b)
            {
                Vector2 at;
                if (shown.TryGetValue(b.id, out var v)) at = v.Pos; else if (!PlaceOf(b, out at)) return;
                float d = (at - player).magnitude;
                if (d > (v != null ? Rules.TraderHide : Rules.TraderShow)) return;
                int hull = HullOf(b); string key = v != null ? v.Key : KeyOf(b); if (hull < 0 || TraderHulls.Template(key) == null) return;
                want.Add(new Want { B = b, D = d, Hull = hull, Key = key, Drawn = v != null, Sight = seeing && (v != null ? InSight(v) : PlaceInSight(b, hull, at)) });
            }
            foreach (var b in World.State.fleet) if (!TraderEntry.Fleet.LaidUp(b)) Consider(b);
            var mine = World.State.playerFleet;
            if (mine != null) foreach (var b in mine) Consider(b);
            FrameParts.Add(FrameParts.ScanPlaces, t);
            var keep = new HashSet<int>();
            foreach (var g in want.GroupBy(w => w.Key))
            {
                var list = g.ToList();
                var pick = Rules.PickDrawn(list.Select(w => (double)w.D).ToList(), list.Select(w => w.Drawn).ToList(), list.Select(w => w.Sight).ToList(), Rules.TraderPool(g.Key));
                for (int i = 0; i < list.Count; i++) if (pick[i]) keep.Add(list[i].B.id);
            }
            t = FrameParts.Now;
            foreach (var v in shown.Values.Where(x => !keep.Contains(x.Boat.id)).ToList()) Release(v);
            FrameParts.Add(FrameParts.Release, t);
            toBegin.Clear();
            foreach (var w in want.OrderBy(w => w.D)) if (keep.Contains(w.B.id) && !shown.ContainsKey(w.B.id)) toBegin.Add(w.B);
            t = FrameParts.Now;
            TraderSailing.ReadStorms();
            foreach (var v in shown.Values)
            {
                bool lit = TraderSailing.Lit(v.Pos);
                if (v.Copy.Lit != lit) TraderPool.SetLit(v.Copy, lit);
                SetDeck(v);
            }
            FrameParts.Add(FrameParts.LitCargo, t);
        }

        private static void SetDeck(Visual v)
        {
            var b = v.Boat; int main = b.goods != null && b.goods.Length > 0 ? Rules.MainGood(b.goods) : 0;
            if (b.destination >= 0) v.LastGood = main;
            TraderPool.SetCargo(v.Copy, Rules.DeckGood(main, b.destination < 0, v.Settled, v.LastGood));
        }

        private static readonly Plane[] frustum = new Plane[6];
        private static bool InSight(Visual v)
        {
            if (!v.Copy.Go || !v.Copy.Shown) return false;
            float len = Mathf.Max(v.Size.x, v.Size.y);
            var box = new Bounds(v.Copy.Go.transform.position + Vector3.up * 12f, new Vector3(len, 30f, len));
            return GeometryUtility.TestPlanesAABB(frustum, box);
        }
        private static bool PlaceInSight(BoatState b, int hull, Vector2 at)
        {
            var size = HullData.Size(hull); float len = Mathf.Max(size.x, size.y);
            var h = b.destination < 0 ? LaneMap.HarbourOf(b.origin) : null;
            Bounds box;
            if (h != null)
            {
                box = new Bounds(Shift(h.Approach, 12f), new Vector3(len, 30f, len));
                float r = len + 2f * h.AnchorRadius;
                box.Encapsulate(new Bounds(Shift(h.Anchorage, 12f), new Vector3(r, 30f, r)));
                foreach (var berth in h.Berths) box.Encapsulate(new Bounds(Shift(berth.Centre, 12f), new Vector3(len, 30f, len)));
            }
            else box = new Bounds(Shift(at, 12f), new Vector3(len + 120f, 30f, len + 120f));
            return GeometryUtility.TestPlanesAABB(frustum, box);
        }

        private static bool SetTrip(Visual v)
        {
            var b = v.Boat; var p = TripOf(b); if (p == null) return false;
            v.Path = p; v.From = b.origin; v.To = b.destination;
            return true;
        }

        private static void Begin(BoatState b)
        {
            var sw = Stopwatch.StartNew();
            int hull = HullOf(b); string key = KeyOf(b); var copy = TraderPool.Take(key); if (copy == null) return;
            var v = new Visual { Boat = b, Copy = copy, Hull = hull, Key = key, Class = Rules.HullClass(hull), Size = HullData.Size(hull), Draft = HullData.Draft(hull) };
            if (b.destination >= 0)
            {
                if (!SetTrip(v)) return;
                v.Phase = Phase.Sail; v.S = (float)Rules.TripPlace(b.trip, b.remaining, v.Path.Length);
                var dir = v.Path.Direction(v.S, v.Size.x * .5f);
                v.Offset = (float)Rules.LaneShare(b.id) * SeaHalf(v);
                v.Pos = v.Path.At(v.S) + new Vector2(dir.y, -dir.x) * v.Offset; v.Yaw = YawOf(dir); v.Unroll = 1;
            }
            else
            {
                var h = LaneMap.HarbourOf(b.origin); if (h == null) return;
                v.Port = b.origin;
                var kept = KeptBerth(b);
                if (kept != null && !(berthHolders.TryGetValue(kept.Port * 1000 + kept.Number, out int holder) && holder != b.id) && !TraderPlaces.ShipIn(kept) && !TraderRep.KeptFor(v, kept) &&
                    !(kept.FleetOnly && !OfficeEntry.OfficeFleet.WharfBerth(b, kept.Port)))
                {
                    TraderPlaces.FreePlace(v); v.Berth = kept; berthHolders[kept.Port * 1000 + kept.Number] = b.id;
                    v.Phase = Phase.Moored; v.Pos = kept.Centre; v.Yaw = TraderPlaces.BerthYaw(kept, YawOf(kept.InLeg.Direction(kept.InLeg.Length, 10)));
                }
                else if (TraderPlaces.TakePlace(v, h, TraderPlaces.PortLoaded(b.origin), false))
                {
                    if (v.Berth != null) { v.Phase = Phase.Moored; v.Pos = v.Berth.Centre; v.Yaw = TraderPlaces.BerthYaw(v.Berth, YawOf(v.Berth.InLeg.Direction(v.Berth.InLeg.Length, 10))); }
                    else { v.Phase = Phase.Anchored; v.Yaw = YawOf(-WindBlows()); v.Pos = TraderPlaces.AnchorPoint(v, h); }
                }
                else { v.Phase = Phase.Wait; v.Yaw = YawOf(-WindBlows()); v.Pos = TraderPlaces.WaitPoint(v, h); }
                v.Unroll = Rules.SailsOut(copy.Template.AllSquare, false, v.Phase == Phase.Moored || v.Phase == Phase.Anchored) ? 1 : 0;
            }
            copy.Boat = b; shown[b.id] = v;
            Wear(b, copy);
            v.Placed = false; v.ShowStep = 0;
            TraderSailing.Pose(v, 0, 0, true);
            if (b.destination < 0) v.Settled = true;
            TraderSailing.ReadStorms(); TraderPool.SetLit(copy, TraderSailing.Lit(v.Pos));
            SetDeck(v);
            TraderSailing.Trim(v, v.Unroll > .5f, 0f, 1f, true);
            Place(v);
            BeginMs = Math.Max(BeginMs, sw.Elapsed.TotalMilliseconds);
        }

        private sealed class Kept { internal TraderBerth Berth; internal double Remaining; }
        private static readonly Dictionary<int, Kept> keptBerth = new Dictionary<int, Kept>();
        private static TraderBerth KeptBerth(BoatState b)
        {
            if (b.destination >= 0 || !keptBerth.TryGetValue(b.id, out var k)) return null;
            if (k.Berth.Port != b.origin || b.remaining > k.Remaining + 1e-6) { keptBerth.Remove(b.id); return null; }
            return k.Berth;
        }
        private static void Release(Visual v)
        {
            if (v.Phase == Phase.Moored && v.Berth != null && v.Boat.destination < 0) keptBerth[v.Boat.id] = new Kept { Berth = v.Berth, Remaining = v.Boat.remaining };
            else keptBerth.Remove(v.Boat.id);
            TraderPlaces.FreePlace(v);
            shown.Remove(v.Boat.id);
            TraderPool.Give(v.Copy);
        }

        internal static bool Clocked(BoatState b, double dt)
        {
            if (shown.Count == 0 || !shown.TryGetValue(b.id, out var v)) return false;
            try
            {
                float d = (float)(v.Speed * dt);
                switch (v.Phase)
                {
                    case Phase.Sail:
                        if (b.destination < 0 || v.Path == null || b.origin != v.From || b.destination != v.To) return false;
                        {
                            double s = Math.Max(0, Math.Min((v.S == v.SKept ? v.SExact : v.S) + d, v.Path.Length));
                            v.SExact = s; v.S = v.SKept = (float)s;
                            b.remaining = Rules.TripRemaining(b.trip, s, v.Path.Length);
                        }
                        return true;
                    case Phase.LegOut:
                        if (v.Back) v.U = Mathf.Max(v.BackTo, v.U - d);
                        else if (!TraderRep.BerthHeld(v)) v.U = Mathf.Clamp(v.U + d, 0f, v.Leg.Length);
                        if (b.destination >= 0) { b.remaining = b.trip; return true; }
                        return Rules.WaitHeld(true, v.Settled);
                    case Phase.LegIn:
                        if (v.Back) { if (!TraderRep.BerthHeld(v)) v.U = Mathf.Max(v.BackTo, v.U - d); }
                        else v.U = Mathf.Clamp(v.U + d * Mathf.Clamp((v.Leg.Length - v.U) / 30f, .25f, 1f), 0f, v.Leg.Length);
                        return Rules.WaitHeld(b.destination < 0, v.Settled);
                    case Phase.Wait: return Rules.WaitHeld(b.destination < 0, v.Settled);
                    case Phase.Moored: case Phase.Anchored:
                        if (b.destination >= 0) { b.remaining = b.trip; return true; }
                        return false;
                    default: return false;
                }
            }
            catch { return false; }
        }

        private static void Step(Visual v, float dt, float fdt)
        {
            var b = v.Boat;
            long t = FrameParts.Now;
            if (v.ShowStep < TraderPool.ShowSteps(v.Copy) && TraderPool.MayStep(v.Copy, v.ShowStep))
            {
                var sw = Stopwatch.StartNew(); TraderPool.ShowStep(v.Copy, v.ShowStep);
                double ms = sw.Elapsed.TotalMilliseconds; int kind = TraderPool.StepKind(v.Copy, v.ShowStep);
                ShowStepMs[kind] = Math.Max(ShowStepMs[kind], ms); LastShowMs = ms; if (ms > MaxShowMs) MaxShowMs = ms;
                if (kind == 1 && ClothMs.Count < 60) ClothMs.Add("hull " + v.Hull + " trader " + b.id + " cloth " + v.ShowStep + " of " + v.Copy.Cloths.Length + ": " + ms.ToString("F2") + " ms");
                v.ShowStep++; ShowStepsRun++;
                FrameParts.Add(FrameParts.Show, t);
            }
            t = FrameParts.Now;
            if (Clock.Now >= v.NextWind) { v.NextWind = Clock.Now + 2f; v.Wind = TraderSailing.Strength(v.Pos); }
            FrameParts.Add(FrameParts.Wind, t); t = FrameParts.Now;
            if (v.Phase == Phase.Sail && b.destination < 0) Arrived(v);
            else if (v.Phase == Phase.Sail && (b.origin != v.From || b.destination != v.To))
            {
                if (!SetTrip(v)) { Release(v); return; }
                v.S = (float)Rules.TripPlace(b.trip, b.remaining, v.Path.Length);
            }
            if (b.destination >= 0 && Clock.Now >= v.NextLeave && (v.Phase == Phase.Wait || v.Phase == Phase.LegIn || v.Phase == Phase.Moored || v.Phase == Phase.Anchored)) { if (!Leave(v)) { Release(v); return; } }
            if (v.Back && v.U <= v.BackTo + .01f) TraderPlaces.EndBack(v);
            if (v.Phase == Phase.LegOut && !v.Back && v.U >= v.Leg.Length - .01f)
            {
                if (b.destination >= 0) { TraderPlaces.FreePlace(v); v.Rep.ToAnchor = false; if (!SetTrip(v)) { Release(v); return; } v.Phase = Phase.Sail; v.S = 0; }
                else { TraderPlaces.FreePlace(v); v.Phase = Phase.Wait; v.NextCheck = 0; }
            }
            FrameParts.Add(FrameParts.Trips, t); t = FrameParts.Now;
            if (v.Phase == Phase.Wait && b.destination < 0 && Clock.Now >= v.NextCheck)
            {
                v.NextCheck = Clock.Now + 1f;
                var h = LaneMap.HarbourOf(v.Port);
                if (h != null && TraderPlaces.TakePlace(v, h, TraderPlaces.PortLoaded(v.Port) && !v.Rep.ToAnchor, true)) { v.Rep.ToAnchor = false; StartLeg(v, v.Berth != null ? v.Berth.In(v.Way) : h.AnchorIn(v.Way), v.Way, Phase.LegIn); }
                else if (h == null || h.AnchorLeg == null && (h.Berths.Count == 0 || !TraderPlaces.PortLoaded(v.Port))) v.Settled = true;
            }
            if (v.Phase == Phase.LegIn && !v.Back && v.U >= v.Leg.Length - .01f) { v.Phase = v.Berth != null ? Phase.Moored : Phase.Anchored; v.Settled = true; v.HoldAt = -1; }
            if ((v.Phase == Phase.LegIn || v.Phase == Phase.LegOut) && Clock.Now >= v.NextWays) TraderPlaces.Ways(v);
            if (v.Phase == Phase.LegIn && !v.Back && b.destination < 0 && Clock.Now >= v.NextCheck)
            {
                v.NextCheck = Clock.Now + 2f;
                var h = LaneMap.HarbourOf(v.Port);
                if (v.Berth != null && (TraderPlaces.ShipIn(v.Berth) || TraderRep.KeptFor(v, v.Berth))) TraderPlaces.GoBack(v, 0f);
                else if (v.Berth == null && v.Slot >= 0 && h != null && TraderPlaces.PlaceHeld(v, h, v.AnchorAt)) { if (!TraderPlaces.MovePlace(v, h)) TraderPlaces.GoBack(v, 0f); }
            }
            if (v.Phase == Phase.Moored && b.destination < 0 && Clock.Now >= v.NextCheck)
            {
                v.NextCheck = Clock.Now + 2f;
                int way = TraderPlaces.ShipIn(v.Berth) ? TraderContacts.OutWay(v, 0) : 0;
                if (way > 0) { var leg = v.Berth.Out(way); TraderPlaces.FreePlace(v); StartLeg(v, leg, way, Phase.LegOut); }
            }
            if (v.Phase == Phase.Moored && TraderRep.YieldDue(v)) YieldBerth(v);
            if (v.Phase == Phase.Anchored && b.destination < 0 && Clock.Now >= v.NextCheck)
            {
                v.NextCheck = Clock.Now + 2f;
                var h = LaneMap.HarbourOf(v.Port); int way = 0;
                int k = h != null && h.AnchorLeg != null && TraderPlaces.PortLoaded(v.Port) ? TraderPlaces.FreeBerthWay(v, h, out way, null, 0, true) : -1;
                if (k >= 0 && way == 3)
                {
                    TraderPlaces.FreePlace(v); v.Berth = h.Berths[k]; berthHolders[h.Port * 1000 + v.Berth.Number] = v.Boat.id;
                    StartLeg(v, v.Berth.Direct, 3, Phase.LegIn);
                }
                else if (k >= 0) { int outWay = TraderContacts.OutWay(v, 0); if (outWay > 0) StartLeg(v, h.AnchorOut(outWay), outWay, Phase.LegOut); }
                else if (v.Shares && h != null)
                {
                    if (TraderPlaces.FindPlace(v, h, out var freed, out _, false)) { v.AnchorAt = freed; v.Shares = false; }
                    else if (!anchorPlaces[v.Port].Any(o => !o.Shares && (o.AnchorAt - v.AnchorAt).sqrMagnitude < .01f) && TraderPlaces.FindPlace(v, h, out var other, out bool still)) { v.AnchorAt = other; v.Shares = still; }
                }
            }
            FrameParts.Add(FrameParts.Berths, t); t = FrameParts.Now;
            v.Speed = (float)Rules.TraderSpeed(b.speed, v.Wind, Vector2.Dot(DirOf(v.Yaw), WindBlows()));
            float own = v.Speed;
            if (v.Phase != Phase.Sail && v.Phase != Phase.LegOut && v.Phase != Phase.LegIn) v.Speed = 0;
            else if (v.Phase != Phase.Sail && !v.Back)
            {
                if (v.HoldAt >= 0) v.Speed = 0;
                else if (v.StopGap >= 0) v.Speed = (float)Rules.InPortSpeed(v.Speed, v.StopGap);
            }
            v.Speed = TraderRep.Speed(v, v.Speed, own, dt);
            if (v.Phase == Phase.LegIn || v.Phase == Phase.LegOut)
            {
                if (v.Leg.OnStraight(v.U)) v.Speed *= (float)(Rules.StraightSlow(v.AimOff) * TraderPlaces.StraightShare(v));
                else v.Speed *= (float)(Rules.TurnSlow(v.AimOff) * (v.KeepHeading || v.Sternway ? Rules.SternwayShare : 1));
            }
            if (Clock.Now >= v.NextShips) { TraderContacts.SaleShips(v); FrameParts.Add(FrameParts.SaleShips, t); t = FrameParts.Now; }
            if (Clock.Now >= v.NextContact) { TraderContacts.Contacts(v, v.Phase == Phase.Sail || v.Phase == Phase.LegOut || v.Phase == Phase.LegIn); FrameParts.Add(FrameParts.Contacts, t); t = FrameParts.Now; }
            TraderSailing.Pose(v, dt, fdt, false);
            FrameParts.Add(FrameParts.Pose, t); t = FrameParts.Now;
            TraderSailing.Sails(v, dt, fdt);
            FrameParts.Add(FrameParts.Sails, t);
        }

        private static void Arrived(Visual v)
        {
            v.Phase = Phase.Wait; v.Port = v.Boat.origin; v.Path = null; v.Leg = null; v.NextCheck = 0; v.Settled = false;
        }
        private static bool Leave(Visual v)
        {
            var h = LaneMap.HarbourOf(v.Port);
            switch (v.Phase)
            {
                case Phase.Wait:
                    TraderPlaces.FreePlace(v);
                    if (!SetTrip(v)) return false;
                    v.Phase = Phase.Sail; v.S = 0; return true;
                case Phase.Moored: case Phase.Anchored:
                    {
                        if (v.Phase == Phase.Anchored && h?.AnchorLeg == null) { TraderPlaces.FreePlace(v); return false; }
                        int way = TraderContacts.OutWay(v, 0);
                        if (way == 0) { v.NextLeave = Clock.Now + 1f; return true; }
                        StartLeg(v, v.Phase == Phase.Moored ? v.Berth.Out(way) : h.AnchorOut(way), way, Phase.LegOut);
                        break;
                    }
                case Phase.LegIn when v.Way == 3: { if (!v.Back) TraderPlaces.GoBack(v, 0f); v.NextLeave = Clock.Now + 1f; break; }
                case Phase.LegIn: { var leg = v.Leg; float u = v.U; TraderPlaces.FreePlace(v); StartLeg(v, leg.Reversed(), v.Way, Phase.LegOut, Mathf.Max(0, leg.Length - u)); break; }
            }
            return true;
        }
        private static void StartLeg(Visual v, LanePath leg, int way, Phase phase, float u = 0)
        {
            v.OffBerth = v.Phase == Phase.Moored; v.BerthBehind = 0f;
            v.Leg = leg; v.Way = way; v.U = u; v.Phase = phase;
            v.Back = v.Astern = false; v.BackTo = v.HoldAt = v.StopGap = -1; v.Aside = float.NaN; v.NextWays = 0;
            float off = Mathf.Abs(Mathf.DeltaAngle(v.Yaw, leg.OnStraight(u) ? TraderPlaces.StraightYaw(v) : YawOf(leg.Direction(u, Span(v)))));
            bool room = TurnRoomAt(v, leg, u);
            v.KeepHeading = !room && off > Rules.KeepHeadingOver; v.KeepFrom = u;
            v.Sternway = !room && off > Rules.SternFirstOver;
            v.AimOff = 0;
        }
        internal static float Span(Visual v) => Mathf.Max(8f, v.Size.x * .6f);
        internal static bool TurnRoomAt(Visual v, LanePath leg, float u)
        {
            leg.WidthAt(u, out float l, out float r);
            return Rules.TurnRoom(leg.RoomAt(u), l, r, v.Size.x, v.Size.y);
        }
        internal static float SeaHalf(Visual v) => LaneMap.HalfWidth(v.Path.At(v.S)) * (float)Rules.LaneEase(v.S, v.Path.Length);
        private static void YieldBerth(Visual v)
        {
            var h = LaneMap.HarbourOf(v.Port); var berth = v.Berth; if (h == null || berth == null || h.AnchorLeg == null) return;
            string how;
            if (berth.Direct != null && TraderContacts.WayClear(v, berth.Direct.Reversed(), true))
            {
                TraderPlaces.FreePlace(v); StartLeg(v, berth.Direct, 3, Phase.LegIn, berth.Direct.Length); TraderPlaces.GoBack(v, 0f);
                how = "back along its direct way to the anchorage";
            }
            else
            {
                int way = TraderContacts.OutWay(v, 0); if (way == 0) return;
                var leg = berth.Out(way); TraderPlaces.FreePlace(v); StartLeg(v, leg, way, Phase.LegOut); v.Rep.ToAnchor = true;
                how = "out by its way " + way + ", then to the anchorage";
            }
            TraderBubble.Say(v, TraderBubble.KindBerth);
            Plugin.Log?.LogInfo("Trader reputation: trader " + v.Boat.id + " (" + v.Boat.group + ", hull " + v.Hull + ") yields berth " + berth.Number + " at port " + v.Port + " to the player: " + how + ".");
        }
    }
    internal static class TraderPlaces
    {
        private static Vector2 AnchorWorld(TraderHarbour h, Vector2 at) { var into = -VisibleTraders.WindBlows(); return h.Anchorage + Across(into) * at.x + into * at.y; }
        internal static bool PlaceHeld(VisibleTraders.Visual v, TraderHarbour h, Vector2 at)
        {
            var p = AnchorWorld(h, at);
            foreach (var s in TraderContacts.PlayerHulls()) if (Rules.SlotHeld(p.x, p.y, s, v.Size.x)) return true;
            return false;
        }
        internal static bool FindPlace(VisibleTraders.Visual v, TraderHarbour h, out Vector2 at, out bool shares, bool share = true)
        {
            at = Vector2.zero; shares = false;
            var holders = VisibleTraders.anchorPlaces.TryGetValue(h.Port, out var list) ? list.Where(o => o != v && !o.Shares).ToList() : new List<VisibleTraders.Visual>();
            var placed = holders.Select(o => new double[] { o.AnchorAt.x, o.AnchorAt.y, o.Size.x / 2, o.Size.y / 2 }).ToList();
            if (Rules.AnchorPlace(h.AnchorRadius, placed, v.Size.x, v.Size.y, (x, y) => PlaceHeld(v, h, new Vector2((float)x, (float)y)), out double px, out double py))
            { at = new Vector2((float)px, (float)py); return true; }
            if (!share) return false;
            var open = holders.Where(o => !PlaceHeld(v, h, o.AnchorAt)).ToList();
            if (open.Count == 0) return false;
            at = open[(v.Boat.id % open.Count + open.Count) % open.Count].AnchorAt; shares = true; return true;
        }
        private static void HoldPlace(VisibleTraders.Visual v, int port, Vector2 at, bool shares)
        {
            if (!VisibleTraders.anchorPlaces.TryGetValue(port, out var list)) VisibleTraders.anchorPlaces[port] = list = new List<VisibleTraders.Visual>();
            int n = 0; while (list.Any(o => o.Slot == n)) n++;
            list.Add(v); v.Slot = n; v.AnchorAt = at; v.Shares = shares;
        }
        internal static bool MovePlace(VisibleTraders.Visual v, TraderHarbour h)
        {
            FreePlace(v);
            if (!FindPlace(v, h, out var at, out bool shares)) return false;
            HoldPlace(v, h.Port, at, shares); return true;
        }

        internal static void Ways(VisibleTraders.Visual v)
        {
            v.NextWays = Clock.Now + .25f;
            if (v.Back) return;
            if (TraderRep.PortGiveWay(v)) return;
            var look = TraderWays.Look(v.Leg, v.U, v.Phase == VisibleTraders.Phase.LegIn, TraderContacts.PlayerHulls(), v.Size.x, v.Size.y, v.Offset, TraderRep.PassMargin(v), TraderRep.Spare(v));
            if (!look.Blocked)
            {
                v.StopGap = -1; v.HoldAt = -1;
                if (!float.IsNaN(look.Aside)) { v.Aside = look.Aside; v.AsideTill = Clock.Now + 2f; }
                return;
            }
            v.StopGap = Mathf.Max(0, look.At - (v.U + v.Size.x / 2));
            if (v.StopGap > Rules.StopShort + 1f && v.HoldAt < 0) return;
            if (Clock.Now < v.NextAlt) return;
            v.NextAlt = Clock.Now + 1f;
            if (Alternative(v)) GoBack(v, 0f);
            else if (look.SingleFile && v.U + v.Size.x / 2 > look.StretchStart) GoBack(v, Mathf.Max(0f, look.StretchStart - v.Size.x / 2 - (float)Rules.WayMargin));
            else v.HoldAt = v.U;
        }
        private static bool Alternative(VisibleTraders.Visual v)
        {
            var h = LaneMap.HarbourOf(v.Port); if (h == null) return false;
            if (v.Phase == VisibleTraders.Phase.LegIn && v.Way == 3) return true;
            if (v.Phase == VisibleTraders.Phase.LegOut) return (v.Berth != null || v.Slot >= 0) && TraderContacts.OutWay(v, v.Way) > 0;
            if (PortLoaded(v.Port) && FreeBerthWay(v, h, out _, v.Berth, v.Way) >= 0) return true;
            if (h.AnchorLeg == null) return false;
            if (v.Berth == null) return TraderContacts.WayClear(v, h.AnchorIn(v.Way == 2 ? 1 : 2), true);
            return FindPlace(v, h, out _, out _) && (TraderContacts.WayClear(v, h.AnchorIn(1), true) || TraderContacts.WayClear(v, h.AnchorIn(2), true));
        }
        internal static void GoBack(VisibleTraders.Visual v, float to)
        {
            v.Back = true; v.BackTo = Mathf.Min(to, v.U); v.HoldAt = -1; v.StopGap = -1; v.Aside = float.NaN;
            v.Astern = !v.Sternway && TraderWays.BackAstern(v.Leg, v.U);
        }
        internal static void EndBack(VisibleTraders.Visual v)
        {
            v.Back = false; v.StopGap = -1;
            if (v.BackTo > .01f) { v.HoldAt = v.U; return; }
            if (v.Phase == VisibleTraders.Phase.LegIn && v.Way == 3) BackToAnchorage(v);
            else if (v.Phase == VisibleTraders.Phase.LegIn) { FreePlace(v); v.Phase = VisibleTraders.Phase.Wait; v.NextCheck = 0; v.Leg = null; }
            else if (v.Berth != null || v.Slot >= 0) { v.Phase = v.Berth != null ? VisibleTraders.Phase.Moored : VisibleTraders.Phase.Anchored; v.NextLeave = 0; v.NextCheck = Clock.Now + 2f; }
            else v.HoldAt = v.U;
        }
        private static void BackToAnchorage(VisibleTraders.Visual v)
        {
            var h = LaneMap.HarbourOf(v.Port); var berth = v.Berth;
            if (h != null && h.AnchorLeg != null && TakePlace(v, h, false, false))
            {
                v.Phase = VisibleTraders.Phase.Anchored; v.Leg = null; v.NextLeave = 0; v.NextCheck = Clock.Now + 2f;
                return;
            }
            if (berth != null) { v.Berth = berth; VisibleTraders.berthHolders[berth.Port * 1000 + berth.Number] = v.Boat.id; }
            v.HoldAt = v.U;
        }

        internal static bool PortLoaded(int port)
        {
            var island = Island(port);
#pragma warning disable SW012
            if (!island) { var p = Port.ports != null && port >= 0 && port < Port.ports.Length ? Port.ports[port] : null; return p && Vector3.Distance(p.transform.position, Refs.observerMirror.transform.position) < 1500; }
#pragma warning restore SW012
            if (island.islandIndex > 0 && island.islandIndex < SceneManager.sceneCountInBuildSettings && !SceneManager.GetSceneByBuildIndex(island.islandIndex).isLoaded) return false;
            var c = island.GetPosition(); var me = Refs.observerMirror.transform.position;
            return new Vector2(c.x - me.x, c.z - me.z).magnitude <= island.fullyEmergedDistance;
        }
        internal static readonly Dictionary<int, float> islandMiss = new Dictionary<int, float>();
        internal static IslandHorizon Island(int port)
        {
            if (VisibleTraders.islandOf.TryGetValue(port, out var h) && h) return h;
            if (islandMiss.TryGetValue(port, out float retry) && Clock.Real < retry) return null;
            var p = Port.ports != null && port >= 0 && port < Port.ports.Length ? Port.ports[port] : null;
            if (!p || !IslandDistanceTracker.instance) return null;
            h = IslandDistanceTracker.instance.islands.FirstOrDefault(i => i && p.island && i.economy == p.island);
            if (h) { VisibleTraders.islandOf[port] = h; islandMiss.Remove(port); } else islandMiss[port] = Clock.Real + 5f;
            return h;
        }
        private static bool Fits(VisibleTraders.Visual v, TraderBerth x) => Rules.BerthFits(x.Length, x.Beam, v.Size.x, v.Size.y) || Array.IndexOf(x.Takes, v.Hull) >= 0 && OfficeEntry.OfficeFleet.Is(v.Boat);
        private static bool BerthTaken(VisibleTraders.Visual v, TraderBerth x) =>
            x.FleetOnly && !OfficeEntry.OfficeFleet.WharfBerth(v.Boat, x.Port) ||
            VisibleTraders.berthHolders.TryGetValue(x.Port * 1000 + x.Number, out int id) && id != v.Boat.id || !Fits(v, x) || ShipIn(x) || TraderRep.KeptFor(v, x);
        private static int WharfFirst(VisibleTraders.Visual v, TraderHarbour h)
        {
            for (int i = 0; i < h.Berths.Count; i++) if (h.Berths[i].FleetOnly && OfficeEntry.OfficeFleet.WharfBerth(v.Boat, h.Port)) return i;
            return -1;
        }
        private static int FreeBerth(VisibleTraders.Visual v, TraderHarbour h) => FreeBerthWay(v, h, out _, null, 0);
        internal static int FreeBerthWay(VisibleTraders.Visual v, TraderHarbour h, out int way, TraderBerth skipBerth, int skipWay, bool anchored = false)
        {
            var classes = h.Berths.Select(x => x.Class).ToList();
            var taken = h.Berths.Select(x => BerthTaken(v, x)).ToList();
            var ways = new List<double[]>();
            double outLen = double.NaN;
            if (anchored) { int o = TraderContacts.OutWay(v, 0); if (o > 0) outLen = h.AnchorOut(o).Length; }
            for (int i = 0; i < h.Berths.Count; i++)
            {
                var len = new[] { double.NaN, double.NaN, double.NaN };
                if (!taken[i])
                    for (int w = 1; w <= (anchored ? 3 : 2); w++)
                    {
                        var leg = h.Berths[i].In(w);
                        if (leg == null || h.Berths[i] == skipBerth && w == skipWay || anchored && w < 3 && double.IsNaN(outLen) || !TraderContacts.WayClear(v, leg, true)) continue;
                        len[w - 1] = (anchored && w < 3 ? outLen : 0) + leg.Length;
                    }
                ways.Add(len);
            }
            return Rules.PickBerthWayFirst(classes, taken, v.Class, ways, WharfFirst(v, h), out way);
        }
        internal static bool TakePlace(VisibleTraders.Visual v, TraderHarbour h, bool berth, bool ways)
        {
            FreePlace(v);
            int way = 1, k = !berth ? -1 : ways ? FreeBerthWay(v, h, out way, null, 0) : Rules.PickBerthFirst(h.Berths.Select(x => x.Class).ToList(), h.Berths.Select(x => BerthTaken(v, x)).ToList(), v.Class, WharfFirst(v, h));
            if (k >= 0) { v.Berth = h.Berths[k]; VisibleTraders.berthHolders[h.Port * 1000 + v.Berth.Number] = v.Boat.id; v.Port = h.Port; v.Way = Math.Max(1, way); return true; }
            if (h.AnchorLeg == null) return false;
            if (ways) way = Rules.ShorterWay(new[] { TraderContacts.WayClear(v, h.AnchorIn(1), true) ? h.AnchorLeg.Length : double.NaN, TraderContacts.WayClear(v, h.AnchorIn(2), true) ? h.AnchorSecond.Length : double.NaN });
            if (way == 0) return false;
            if (!FindPlace(v, h, out var at, out bool shares)) return false;
            HoldPlace(v, h.Port, at, shares);
            v.Berth = null; v.Port = h.Port; v.Way = way;
            return true;
        }
        internal static void FreePlace(VisibleTraders.Visual v)
        {
            if (v.Berth != null && VisibleTraders.berthHolders.TryGetValue(v.Berth.Port * 1000 + v.Berth.Number, out int id) && id == v.Boat.id) VisibleTraders.berthHolders.Remove(v.Berth.Port * 1000 + v.Berth.Number);
            if (v.Slot >= 0 && v.Port >= 0 && VisibleTraders.anchorPlaces.TryGetValue(v.Port, out var list) && list.Remove(v) && !v.Shares)
            {
                var h = LaneMap.HarbourOf(v.Port);
                var placed = list.Where(o => !o.Shares).Select(o => new double[] { o.AnchorAt.x, o.AnchorAt.y, o.Size.x / 2, o.Size.y / 2 }).ToList();
                var heir = h == null ? null : list.FirstOrDefault(o => o.Shares && (o.AnchorAt - v.AnchorAt).sqrMagnitude < .01f && Rules.AnchorFits(h.AnchorRadius, placed, o.Size.x, o.Size.y, o.AnchorAt.x, o.AnchorAt.y));
                if (heir != null) heir.Shares = false;
            }
            v.Berth = null; v.Slot = -1; v.Shares = false;
        }
        internal static bool ShipIn(TraderBerth berth)
        {
            if (berth == null) return false;
            var box = new HullBox(berth.Centre.x, berth.Centre.y, VisibleTraders.DirOf(berth.Heading).x, VisibleTraders.DirOf(berth.Heading).y, berth.Length / 2, berth.Beam / 2);
            foreach (var s in TraderContacts.PlayerHulls()) if (Rules.BoxesOverlap(box, s, 2)) return true;
            var centre = VisibleTraders.Shift(berth.Centre, 1f); var turn = Quaternion.Euler(0, berth.Heading, 0);
            int n = TraderContacts.Overlap(centre, new Vector3(berth.Beam / 2 + 2, 4f, berth.Length / 2 + 2), turn);
            for (int i = 0; i < n; i++) if (VisibleTraders.found[i] && VisibleTraders.found[i].CompareTag("Boat")) return true;
            var inv = Quaternion.Inverse(turn);
            foreach (var p in TraderContacts.RegisteredShips())
            {
                if (!p) continue;
                var d = inv * (p.transform.position - centre);
                if (Mathf.Abs(d.x) <= berth.Beam / 2 + 2 && Mathf.Abs(d.z) <= berth.Length / 2 + 2) return true;
            }
            return false;
        }
        internal static float PortWeight(VisibleTraders.Visual v)
        {
            switch (v.Phase)
            {
                case VisibleTraders.Phase.Moored: case VisibleTraders.Phase.Anchored: return 1f;
                case VisibleTraders.Phase.LegIn when v.Way == 3: return 1f;
                case VisibleTraders.Phase.LegIn: return v.Leg != null && v.Leg.Length > 0 ? Mathf.Clamp01(v.U / v.Leg.Length) : 0f;
                case VisibleTraders.Phase.LegOut: return v.Leg != null && v.Leg.Length > 0 ? 1f - Mathf.Clamp01(v.U / v.Leg.Length) : 0f;
                default: return 0f;
            }
        }
        internal static float BerthYaw(TraderBerth berth, float arriving) => BerthYaw(berth.Heading, arriving);
        private static float BerthYaw(float heading, float arriving) => Mathf.Abs(Mathf.DeltaAngle(arriving, heading)) <= 90 ? heading : heading + 180;
        internal static float StraightYaw(VisibleTraders.Visual v) =>
            v.Leg.StraightAtEnd && !v.Back && !v.Leg.StraightSquare ? VisibleTraders.YawOf(v.Leg.StraightDir) : BerthYaw(v.Leg.StraightHeading, v.Yaw);
        internal static double StraightShare(VisibleTraders.Visual v)
        {
            var moving = v.Back ? -v.Leg.StraightDir : v.Leg.StraightDir;
            return Mathf.Abs(Mathf.DeltaAngle(StraightYaw(v), VisibleTraders.YawOf(moving))) <= Rules.KeepHeadingOver ? 1 : Rules.SternwayShare;
        }
        internal static Vector2 Across(Vector2 d) => new Vector2(d.y, -d.x);
        internal static Vector2 AnchorPoint(VisibleTraders.Visual v, TraderHarbour h) => AnchorWorld(h, v.AnchorAt);
        internal static Vector2 WaitPoint(VisibleTraders.Visual v, TraderHarbour h) => h.Approach + Across(-VisibleTraders.WindBlows()) * (float)Rules.LaneShare(v.Boat.id) * 20f;
    }
    internal static class TraderSailing
    {
        internal static void Pose(VisibleTraders.Visual v, float dt, float fdt, bool snap)
        {
            Vector2 at, dir; float half = 0, yawTarget, legTarget = float.NaN; bool held = false;
            var h = v.Port >= 0 ? LaneMap.HarbourOf(v.Port) : null;
            float span = VisibleTraders.Span(v);
            bool onLeg = v.Phase == VisibleTraders.Phase.LegOut || v.Phase == VisibleTraders.Phase.LegIn;
            bool straight = onLeg && v.Leg.OnStraight(v.U);
            switch (v.Phase)
            {
                case VisibleTraders.Phase.Sail: at = v.Path.At(v.S); dir = v.Path.Direction(v.S, span); half = VisibleTraders.SeaHalf(v); legTarget = TraderRep.SeaTarget(v); break;
                case VisibleTraders.Phase.LegOut: case VisibleTraders.Phase.LegIn:
                    {
                        at = v.Leg.At(v.U); dir = straight ? v.Leg.StraightDir : v.Leg.Direction(v.U, span);
                        if (v.KeepHeading || v.Sternway)
                        {
                            bool turnRoom = VisibleTraders.TurnRoomAt(v, v.Leg, v.U), atEnd = v.Back ? v.U <= .01f : v.U >= v.Leg.Length - .01f;
                            if (v.KeepHeading && (turnRoom || atEnd || Mathf.Abs(v.U - v.KeepFrom) >= Rules.TurnNeed(v.Size.x, v.Size.y))) v.KeepHeading = false;
                            if (v.Sternway && !v.KeepHeading && (turnRoom || atEnd)) v.Sternway = false;
                        }
                        float fromBerth = v.Phase == VisibleTraders.Phase.LegIn && (v.Berth != null || v.Slot >= 0) ? v.Leg.Length - v.U : v.Phase == VisibleTraders.Phase.LegOut ? v.U : 999f;
                        if (v.Leg.StraightLength > 0 && fromBerth < 999f) fromBerth = Mathf.Max(0f, fromBerth - v.Leg.StraightLength);
                        float room = v.Leg.RoomAt(v.U);
                        half = (float)Rules.LegHalfWidth(fromBerth, room, v.Size.y);
                        v.Leg.WidthAt(v.U, out float wl, out float wr);
                        if (!float.IsNaN(v.Aside) && Clock.Now < v.AsideTill)
                        {
                            Rules.PortOffsets(fromBerth, wl, wr, v.Size.y / 2, out double min, out double max);
                            float lim = float.IsPositiveInfinity(room) ? float.PositiveInfinity : Mathf.Max(0f, room - v.Size.y / 2 - (float)Rules.LegRoomSpare);
                            legTarget = Mathf.Clamp(Mathf.Clamp(v.Aside, (float)min, (float)max), -lim, lim);
                        }
                        else if (v.KeepHeading || v.Sternway) legTarget = 0f;
                        else if (Rules.KeepsRight(wl, wr))
                        {
                            float hl = v.Size.x / 2; v.Leg.WidthOver(v.U - hl, v.U + hl + (float)Rules.KeepRightAhead, out float kl, out float kr);
                            legTarget = (float)Rules.KeepRight(fromBerth, kl, kr, v.Size.y);
                        }
                        break;
                    }
                case VisibleTraders.Phase.Moored: at = v.Berth.Centre; dir = VisibleTraders.DirOf(TraderPlaces.BerthYaw(v.Berth, v.Yaw)); held = true; break;
                case VisibleTraders.Phase.Anchored: at = h != null ? TraderPlaces.AnchorPoint(v, h) : v.Pos; dir = -VisibleTraders.WindBlows(); held = true; break;
                default: at = h != null ? TraderPlaces.WaitPoint(v, h) : v.Pos; dir = -VisibleTraders.WindBlows(); held = true; break;
            }
            yawTarget = VisibleTraders.YawOf(dir);
            if (straight) yawTarget = TraderPlaces.StraightYaw(v);
            else if (onLeg && v.KeepHeading) yawTarget = v.Yaw;
            else if (onLeg && v.Sternway) yawTarget = VisibleTraders.YawOf(-dir);
            else if (v.Back)
            {
                if (v.Astern && !TraderWays.BackAstern(v.Leg, v.U)) v.Astern = false;
                if (!v.Astern) yawTarget = VisibleTraders.YawOf(-dir);
            }
            else if (v.Phase == VisibleTraders.Phase.LegIn && v.Berth != null)
            {
                float left = v.Leg.Length - v.U;
                if (left < 30f) yawTarget = Mathf.LerpAngle(TraderPlaces.BerthYaw(v.Berth, yawTarget), yawTarget, left / 30f);
            }
            double px, pz, goX = 0, goZ = 0; bool bent = false;
            if (held) { if (snap) { px = at.x; pz = at.y; } else Rules.StepToward(v.PX, v.PZ, at.x, at.y, 1.5 * dt, out px, out pz); }
            else
            {
                float target = !float.IsNaN(legTarget) ? legTarget : Mathf.Clamp((float)Rules.LaneShare(v.Boat.id) * half + v.Avoid, -half, half);
                if (v.Back) target = v.Offset;
                float acrossEase = !onLeg ? 1f : (float)(straight ? Rules.StraightSlow(v.AimOff) : Rules.TurnSlow(v.AimOff));
                v.Offset = snap ? target : Mathf.MoveTowards(v.Offset, target, (1.5f + .2f * Mathf.Abs(v.Speed)) * dt * acrossEase);
                double ax = at.x, az = at.y;
                if (v.Phase == VisibleTraders.Phase.Sail && v.S == v.SKept) v.Path.AtExact(v.SExact, out ax, out az);
                var across = TraderPlaces.Across(dir) * v.Offset; ax += across.x; az += across.y;
                float toEnd = v.Leg != null ? v.Leg.Length - v.U : 999f, bend = h != null ? Mathf.Clamp(h.AnchorRadius, 1f, 30f) : 0f;
                if (v.Phase == VisibleTraders.Phase.LegIn && v.Berth == null && v.Slot >= 0 && !v.Back && h != null && toEnd < bend)
                {
                    var place = TraderPlaces.AnchorPoint(v, h); double ease = toEnd / bend, legW = ease * ease * (3 - 2 * ease), legDw = 6 * ease * (1 - ease);
                    double wx = (place.x - ax) * legDw / bend + dir.x * legW, wz = (place.y - az) * legDw / bend + dir.y * legW;
                    ax = place.x + (ax - place.x) * legW; az = place.y + (az - place.y) * legW; bent = true;
                    if (!v.KeepHeading && !v.Sternway)
                    {
                        if (wx * wx + wz * wz > 1e-9) yawTarget = VisibleTraders.YawOf(new Vector2((float)wx, (float)wz));
                        if (toEnd < 10f) yawTarget = Mathf.LerpAngle(VisibleTraders.YawOf(-VisibleTraders.WindBlows()), yawTarget, toEnd / 10f);
                    }
                }
                goX = ax; goZ = az;
                if (snap) { px = ax; pz = az; } else Rules.StepToward(v.PX, v.PZ, ax, az, (Mathf.Abs(v.Speed) + 3f) * dt, out px, out pz);
            }
            var pos = new Vector2((float)px, (float)pz);
            v.BerthBehind = 0f;
            if (!snap && v.BesideCount > 0 && Clock.Now < v.BesideTill)
            {
                bool whole = held || TraderRep.BerthGuard(v);
                double mx = px - v.PX, mz = pz - v.PZ; var rb = TraderPlaces.Across(VisibleTraders.DirOf(v.Yaw));
                Vector2 Toward(Vector2 to) { if (whole) return to; float side = Vector2.Dot(to, rb); return Mathf.Abs(side) > .3f ? rb * Mathf.Sign(side) : Vector2.zero; }
                for (int i = 0; i < v.BesideCount; i++)
                {
                    var t = Toward(v.Beside[i]);
                    if (t != Vector2.zero) Rules.WithoutToward(ref mx, ref mz, t.x, t.y);
                }
                bool off = true;
                for (int i = 0; i < v.BesideCount; i++) { var t = Toward(v.Beside[i]); if (t != Vector2.zero && mx * t.x + mz * t.y > 1e-9) off = false; }
                if (off) { px = v.PX + mx; pz = v.PZ + mz; } else { px = v.PX; pz = v.PZ; }
                pos = new Vector2((float)px, (float)pz);
                yawTarget = v.Yaw;
                if (whole && !held) v.BerthBehind = (float)Math.Sqrt((goX - px) * (goX - px) + (goZ - pz) * (goZ - pz));
                if (!held && !bent) v.Offset = Vector2.Dot(pos - at, TraderPlaces.Across(dir));
            }
            if (!snap && fdt > 0) v.Velocity = new Vector2((float)((px - v.PX) / fdt), (float)((pz - v.PZ) / fdt));
            v.PX = px; v.PZ = pz;
            v.Yaw = snap ? yawTarget : Mathf.MoveTowardsAngle(v.Yaw, yawTarget, (float)Rules.TurnRate(v.Class) * dt);
            v.AimOff = Mathf.Abs(Mathf.DeltaAngle(v.Yaw, yawTarget));
            var player = VisibleTraders.PlayerReal(); float dist = (pos - player).magnitude;
            var f2 = VisibleTraders.DirOf(v.Yaw); var r2 = TraderPlaces.Across(f2);
            float sea = Crest.OceanRenderer.Instance ? Crest.OceanRenderer.Instance.SeaLevel : 0f;
            float hb = sea, hs = sea, hp = sea, hr = sea;
            if (dist < 1500f && Crest.OceanRenderer.Instance)
            {
                float lx = v.Size.x * .4f, bx = v.Size.y * .4f; var w = v.Copy.Water;
                hb = Sample(w[0], pos + f2 * lx, v.Water, 0, sea); hs = Sample(w[1], pos - f2 * lx, v.Water, 1, sea);
                hp = Sample(w[2], pos - r2 * bx, v.Water, 2, sea); hr = Sample(w[3], pos + r2 * bx, v.Water, 3, sea);
            }
            else for (int i = 0; i < 4; i++) v.Water[i] = float.NaN;
            float mean = (hb + hs + hp + hr) / 4f;
            float pitchT = -Mathf.Atan2(hb - hs, v.Size.x * .8f) * Mathf.Rad2Deg, rollT = Mathf.Atan2(hr - hp, v.Size.y * .8f) * Mathf.Rad2Deg;
            bool still = v.Phase == VisibleTraders.Phase.Moored || v.Phase == VisibleTraders.Phase.Anchored;
            float k = snap ? 1f : 1f - Mathf.Exp(-fdt / (float)Rules.TiltEase(v.Class, still));
            v.Pitch += (pitchT - v.Pitch) * k; v.Roll += (rollT - v.Roll) * k;
            float heaveEase = (float)Rules.HeightEase(still);
            if (snap || heaveEase <= 0f || float.IsNaN(v.Heave)) v.Heave = mean;
            else v.Heave += (mean - v.Heave) * (1f - Mathf.Exp(-fdt / heaveEase));
            mean = v.Heave;
            float camY = Refs.ovrCameraRig ? Refs.ovrCameraRig.position.y : 2f;
            float drop = (float)Rules.HorizonDrop(dist, camY), weight = TraderPlaces.PortWeight(v);
            if (weight > 0f)
            {
                var island = TraderPlaces.Island(v.Port);
                if (island)
                {
                    var c = island.GetPosition(); var me = Refs.observerMirror.transform.position;
                    float fromIsland = new Vector2(c.x - me.x, c.z - me.z).magnitude;
                    drop = Mathf.Lerp(drop, (float)Rules.HorizonDrop(fromIsland, camY, island.fullyEmergedDistance), weight);
                }
            }
            var goods = v.Boat.goods;
            if (!ReferenceEquals(goods, v.SinkGoods) && PrefabsDirectory.instance) { v.SinkGoods = goods; v.SinkTarget = (float)Rules.CargoSink(CargoMass(goods), HullData.ForceMultiplier(v.Hull)); }
            v.Sink = snap || float.IsNaN(v.Sink) ? v.SinkTarget : v.Sink + (v.SinkTarget - v.Sink) * (1f - Mathf.Exp(-fdt / (float)Rules.CargoSinkEase));
            float y = mean + v.Draft - v.Sink - drop;
            v.TargetReal = new Vector3(pos.x, y, pos.y); v.TX = px; v.TZ = pz;
            v.TargetRot = Quaternion.Euler(v.Pitch, v.Yaw, v.Roll);
            if (snap) v.Placed = false;
        }
        private static double CargoMass(int[] goods)
        {
            var directory = PrefabsDirectory.instance; if (goods == null || !directory) return 0;
            double mass = 0;
            foreach (int g in goods) { var item = directory.GetGood(g); if (item) mass += item.mass; }
            return mass;
        }
        private static float Sample(Crest.SampleHeightHelper helper, Vector2 real, float[] last, int i, float sea)
        {
            helper.Init(VisibleTraders.Shift(real), .5f, false, null);
            if (helper.Sample(out float h)) { last[i] = h; return h; }
            return float.IsNaN(last[i]) ? sea : last[i];
        }

        internal static void Sails(VisibleTraders.Visual v, float dt, float fdt)
        {
            bool moving = Rules.SailsOut(v.Copy.Template.AllSquare, v.Phase == VisibleTraders.Phase.Sail || (v.Phase == VisibleTraders.Phase.LegOut || v.Phase == VisibleTraders.Phase.LegIn) && v.HoldAt < 0,
                v.Phase == VisibleTraders.Phase.Moored || v.Phase == VisibleTraders.Phase.Anchored);
            moving = TraderRep.SailsSet(v, moving);
            v.Unroll = Mathf.MoveTowards(v.Unroll, moving ? 1f : 0f, (float)Rules.FurlRate * dt);
            if (!moving && v.Unroll < .04f)
            {
                if (v.FurledSince < 0) v.FurledSince = Clock.Now;
                else if (!v.SailsParked && Clock.Now - v.FurledSince > 1f && v.ShowStep >= TraderPool.ShowSteps(v.Copy)) { TraderPool.ParkSails(v.Copy); v.SailsParked = true; }
            }
            else
            {
                v.FurledSince = -1;
                if (v.SailsParked) { TraderPool.UnparkSails(v.Copy); v.SailsParked = false; }
            }
            float clock = fdt > 0 ? dt / fdt : 0f;
            TraderPool.ClothClock(v.Copy, clock);
            Trim(v, moving, dt, clock, false);
        }

        internal static void Trim(VisibleTraders.Visual v, bool moving, float dt, float clock, bool snap)
        {
            var c = v.Copy; var rigs = c.Template.Sails; int n = c.SailT.Length;
            var through = v.Velocity * (float)Rules.SailingSpeed(1, clock);
            var blows = VisibleTraders.WindBlows();
            var wind = new Vector3(blows.x, 0, blows.y) * v.Wind - new Vector3(through.x, 0, through.y);
            v.Apparent = wind;
            Vector2 f = VisibleTraders.DirOf(v.Yaw), from = wind.sqrMagnitude > .0001f ? new Vector2(-wind.x, -wind.z) : -blows;
            if (from.sqrMagnitude > 1e-8f) v.Awa = Vector2.Angle(f, from) * (Vector2.Dot(from, TraderPlaces.Across(f)) <= 0 ? 1f : -1f);
            float awa = Mathf.Abs(v.Awa); bool atSea = v.Phase == VisibleTraders.Phase.Sail;
            if (v.SailSides == null || v.SailSides.Length != n) { v.SailSides = new int[n]; v.SailSideFor = new float[n]; }
            int pose;
            if (moving && (v.Unroll > .02f || snap))
            {
                if (v.Side == 0 || snap) { v.Side = Rules.Leeward(v.Awa); v.SideFor = 0; }
                v.SideFor = Rules.SidePast(v.Side, v.Awa, 0) ? v.SideFor + dt : 0;
                int was = v.Side; v.Side = Rules.SailSideHeld(v.Side, v.Awa, 0, v.SideFor); if (v.Side != was) v.SideFor = 0;
                v.GooseFor = Rules.GooseTurns(v.Goose, awa) ? v.GooseFor + dt : 0;
                bool goose = !snap && Rules.GooseHeld(v.Goose, awa, v.GooseFor, atSea);
                if (goose != v.Goose)
                {
                    v.Goose = goose; v.GooseFor = 0;
                    if (goose) { v.GooseSide = v.Side; for (int i = 0; i < n && i < rigs.Count; i++) if (rigs[i].Order == 0 && v.SailSides[i] != 0) v.GooseSide = v.SailSides[i]; }
                    else { v.Side = Rules.Leeward(v.Awa); v.SideFor = 0; for (int i = 0; i < n; i++) { v.SailSides[i] = v.Side; v.SailSideFor[i] = 0; } }
                }
                for (int i = 0; i < n && i < rigs.Count; i++)
                {
                    var rig = rigs[i];
                    if (v.Goose && rig.Order >= 0) { v.SailSides[i] = Rules.GooseSide(rig.Order, v.GooseSide); v.SailSideFor[i] = 0; continue; }
                    if (v.SailSides[i] == 0 || snap) { v.SailSides[i] = Rules.Leeward(v.Awa); v.SailSideFor[i] = 0; }
                    double line = rig.Kind == 1 || rig.Kind == 2 ? rig.Closest : 0;
                    v.SailSideFor[i] = Rules.SidePast(v.SailSides[i], v.Awa, line) ? v.SailSideFor[i] + dt : 0;
                    int s0 = v.SailSides[i]; v.SailSides[i] = Rules.SailSideHeld(s0, v.Awa, line, v.SailSideFor[i]); if (v.SailSides[i] != s0) v.SailSideFor[i] = 0;
                }
                pose = v.Side;
            }
            else if (v.Unroll > .5f && v.Side != 0) pose = v.Side;
            else
            {
                pose = 0; v.Side = 0; v.Goose = false; v.GooseFor = 0;
                for (int i = 0; i < n; i++) { v.SailSides[i] = 0; v.SailSideFor[i] = 0; }
            }
            bool keptSet = c.Template.AllSquare || c.Template.SquaresKept && (v.Phase == VisibleTraders.Phase.LegOut || v.Phase == VisibleTraders.Phase.LegIn);
            if (snap || (atSea && v.TrimPhase != VisibleTraders.Phase.Sail)) { v.SquareSet = keptSet || atSea && Rules.SquareAtApproach(awa); v.SquareFor = 0; }
            else
            {
                v.SquareFor = Rules.SquareTurns(v.SquareSet, awa) ? v.SquareFor + dt : 0;
                bool set = Rules.SquareSet(v.SquareSet, awa, v.SquareFor, atSea, keptSet); if (set != v.SquareSet) { v.SquareSet = set; v.SquareFor = 0; }
            }
            v.TrimPhase = v.Phase;
            v.SquareUnroll = snap ? (v.SquareSet ? 1f : 0f) : Mathf.MoveTowards(v.SquareUnroll, v.SquareSet ? 1f : 0f, (float)Rules.FurlRate * dt);
            TraderPool.PoseSails(c, pose, awa, snap ? 1f : 1f - Mathf.Exp(-dt / .8f), v.SailSides, !snap);
            var hull = c.Go.transform; Vector3 hullFwd = hull.forward, hullRight = hull.right;
            float strength = wind.magnitude; var blow = strength > 1e-4f ? wind / strength : Vector3.zero;
            for (int i = 0; i < c.Sails.Length && i < rigs.Count; i++)
            {
                var s = c.Sails[i]; if (!s) continue;
                var rig = rigs[i];
                s.currentUnroll = rig.Kind == 3 ? Mathf.Min(v.Unroll, v.SquareUnroll) : v.Unroll;
                int side = pose == 0 ? 0 : v.SailSides[i] != 0 ? v.SailSides[i] : pose;
                if (side == 0 || strength <= 1e-4f || !c.SailT[i]) { s.apparentWind = wind; continue; }
                var face = c.SailT[i].rotation * rig.Face;
                if (Vector3.Dot(face, rig.Kind == 3 ? hullFwd : hullRight * side) < 0) face = -face;
                float attack = Mathf.Asin(Mathf.Clamp(Vector3.Dot(blow, face), -1f, 1f)) * Mathf.Rad2Deg;
                s.apparentWind = face * (strength * (float)Rules.PushShare(attack));
            }
            var flags = c.Template.Flags; var trueWind = new Vector3(blows.x, 0, blows.y) * v.Wind;
            for (int i = 0; i < c.FlagCloths.Length && i < flags.Count; i++)
            {
                var k = c.FlagCloths[i]; if (!k) continue; var flag = flags[i];
                var by = flag.Drive == 0 ? wind : flag.Drive == 1 && flag.Sail < c.Sails.Length && c.Sails[flag.Sail] ? c.Sails[flag.Sail].apparentWind : trueWind;
                k.externalAcceleration = by * flag.Mult;
            }
            if (c.FlagCloth) c.FlagCloth.externalAcceleration = wind * c.FlagMult;
        }

        private static readonly List<Vector3> stormAt = new List<Vector3>();
        private static readonly List<float> stormRadius = new List<float>();
        private static float stormRange;
        private static System.Reflection.FieldInfo stormsField;
        internal static void ReadStorms()
        {
            stormAt.Clear(); stormRadius.Clear();
            var ws = WeatherStorms.instance; if (!ws) return;
            if (stormsField == null) stormsField = AccessTools.Field(typeof(WeatherStorms), "storms");
            var storms = stormsField?.GetValue(ws) as WanderingStorm[]; if (storms == null) return;
            stormRange = Weather.instance && Weather.instance.currentRegion ? Weather.instance.currentRegion.stormRange : 0f;
            foreach (var s in storms)
            {
                if (!s || !s.active) continue;
                stormAt.Add(s.transform.position); stormRadius.Add(s.GetRadius());
            }
        }
        internal static bool Lit(Vector2 real)
        {
            bool storm = false;
            if (stormAt.Count > 0)
            {
                var at = VisibleTraders.Shift(real);
                for (int i = 0; i < stormAt.Count && !storm; i++) storm = Rules.InStormRain(new Vector2(stormAt[i].x - at.x, stormAt[i].z - at.z).magnitude, stormRadius[i], stormRange);
            }
            return Rules.LanternsLit(Sun.sun ? Sun.sun.localTime : 12f, storm);
        }

        internal static float Strength(Vector2 at)
        {
            float wind = global::Wind.currentWind.magnitude;
            if (!global::Wind.instance) return wind;
            if (VisibleTraders.windTarget == null) VisibleTraders.windTarget = AccessTools.Field(typeof(global::Wind), "currentWindTarget");
            float target = VisibleTraders.windTarget != null ? ((Vector3)VisibleTraders.windTarget.GetValue(global::Wind.instance)).magnitude : 0f;
            float dp = GameState.distanceToLand;
            if (target <= .01f || dp >= 999999f) return wind;
            float baseWind = global::Wind.currentBaseWind.magnitude, dt = LandDistance(at);
            float mine = target - baseWind * .66f * Ocean(dp) + baseWind * .66f * Ocean(dt);
            return Mathf.Max(0f, mine) * wind / target;
        }
        private static float Ocean(float distance)
        {
            LookForChaoticWind();
            if (VisibleTraders.chaoticLerp != null)
            {
                try { return (float)VisibleTraders.chaoticLerp.Invoke(null, new object[] { 1500f, 4000f, distance }); }
                catch (Exception e)
                {
                    VisibleTraders.chaoticLerp = null;
                    Plugin.Log?.LogWarning("Visible traders: Chaotic Wind's GetConfiguredOceanLerp failed (" + (e.InnerException ?? e).Message + "); the traders' wind uses the game's ocean rule from now on.");
                }
            }
            return (float)Rules.OceanLerp(distance);
        }
        internal static void LookForChaoticWind()
        {
            if (VisibleTraders.chaoticLooked) return;
            VisibleTraders.chaoticLooked = true;
            var type = FleetCompat.TypeOf("ChaoticWind.ChaoticWindPlugin");
            VisibleTraders.chaoticLerp = type != null ? AccessTools.Method(type, "GetConfiguredOceanLerp", new[] { typeof(float), typeof(float), typeof(float) }) : null;
        }
        private static float LandDistance(Vector2 at)
        {
            if (!IslandDistanceTracker.instance) return 999999f;
            var s = VisibleTraders.Shift(at); float best = 999999f;
            foreach (var i in IslandDistanceTracker.instance.islands)
            {
                if (!i) continue; var c = i.GetPosition();
                float d = new Vector2(c.x - s.x, c.z - s.z).magnitude; if (d < best) best = d;
            }
            return best;
        }
    }
    internal static class TraderContacts
    {
        internal static readonly List<GameObject> npcOff = new List<GameObject>(), npcBoats = new List<GameObject>();
        private static float nextNpc;
        private static System.Reflection.FieldInfo npcField;
        internal static int NpcBoatsOff => npcOff.Count(g => g && !g.activeSelf);
        internal static bool NpcBoatsHidden { get; private set; }
        internal static bool NpcBoats(bool off)
        {
            NpcBoatsHidden = off;
            if (!off)
            {
                foreach (var g in npcOff) if (g) g.SetActive(true);
                npcOff.Clear(); nextNpc = 0; return false;
            }
            if (Clock.Real < nextNpc) return false;
            nextNpc = Clock.Real + 5f;
            if (npcField == null) npcField = AccessTools.Field(typeof(SaveLoadManager), "npcBoats");
            npcBoats.Clear();
            if (SaveLoadManager.instance && npcField?.GetValue(SaveLoadManager.instance) is NPCBoatController[] registered)
                foreach (var b in registered) if (b) npcBoats.Add(b.gameObject);
            var world = Refs.shiftingWorld;
            if (world)
                for (int i = 0; i < world.childCount; i++)
                {
                    var c = world.GetChild(i);
                    if (c.gameObject.activeSelf && (c.GetComponent<NPCFishingBoat>() || c.GetComponent<NPCBoatController>())) npcBoats.Add(c.gameObject);
                }
            foreach (var g in npcBoats)
            {
                if (!g || !g.activeSelf || OtherModsBoat(g.transform)) continue;
                g.SetActive(false);
                if (!npcOff.Contains(g)) npcOff.Add(g);
            }
            return true;
        }
        internal static bool OtherModsBoat(Transform boat) => boat && boat.GetComponent("BetterNPCFishingBoat");
        internal static readonly Dictionary<int, bool> npcBoatOf = new Dictionary<int, bool>();
        internal static bool GameNpcBoat(Transform boat)
        {
            int id = boat.GetInstanceID();
            if (npcBoatOf.TryGetValue(id, out bool known)) return known;
            if (npcBoatOf.Count > 4096) npcBoatOf.Clear();
            return npcBoatOf[id] = (boat.GetComponent<NPCBoatController>() || boat.GetComponent<NPCFishingBoat>()) && !OtherModsBoat(boat);
        }

        private static readonly List<HullBox> playerHulls = new List<HullBox>();
        private static readonly List<Vector2> playerVelocities = new List<Vector2>();
        private static readonly List<Transform> playerShips = new List<Transform>();
        internal static float nextHulls = -1;
        internal static readonly Dictionary<int, Component> hullPartOf = new Dictionary<int, Component>();
        private static readonly Dictionary<int, Rigidbody> bodyOfShip = new Dictionary<int, Rigidbody>();
        private static Transform lastAboard;
        internal static float HullsEvery = .5f;
        internal static IList<Vector2> PlayerVelocities => playerVelocities;
        internal static float HullsAt { get; private set; }
        internal static HullBox Aboard { get; private set; }
        internal static HullBox LastShip { get; private set; }
        internal static Vector2 LastShipVelocity { get; private set; }
        internal static List<HullBox> PlayerHulls()
        {
            if (Clock.Now < nextHulls) return playerHulls;
            nextHulls = Clock.Now + HullsEvery; HullsAt = Clock.Now; playerHulls.Clear(); playerVelocities.Clear(); playerShips.Clear(); Aboard = LastShip = null; LastShipVelocity = Vector2.zero;
            if (!FloatingOriginManager.instance) return playerHulls;
            foreach (var p in RegisteredShips()) if (p && PlayersShip(p.transform)) playerShips.Add(p.transform);
            var on = GameState.currentBoat; Transform aboard = null;
            if (on)
            {
                for (var x = on; x && x != Refs.shiftingWorld && !aboard; x = x.parent) if (x.GetComponent<PurchasableBoat>() || x.GetComponent<BoatRefs>()) aboard = x;
                if (aboard && !playerShips.Contains(aboard)) playerShips.Add(aboard);
                if (aboard) lastAboard = aboard;
            }
            foreach (var s in playerShips)
            {
                var box = HullOf(s); if (box == null) continue;
                var vel = VelocityOf(s); playerHulls.Add(box); playerVelocities.Add(vel);
                if (s == aboard) Aboard = box;
                if (s == lastAboard) { LastShip = box; LastShipVelocity = vel; }
            }
            return playerHulls;
        }
        private static Vector2 VelocityOf(Transform ship)
        {
            int id = ship.GetInstanceID();
            if (!bodyOfShip.TryGetValue(id, out var body) || !body)
            {
                body = ship.GetComponent<Rigidbody>();
                if (!body) { var ropes = ship.GetComponent<BoatMooringRopes>(); body = ropes && ropes.ropes != null && ropes.ropes.Length > 0 && ropes.ropes[0] ? ropes.ropes[0].GetBoatRigidbody() : ship.GetComponentInChildren<Rigidbody>(); }
                if (bodyOfShip.Count > 256) bodyOfShip.Clear();
                bodyOfShip[id] = body;
            }
            return body ? new Vector2(body.velocity.x, body.velocity.z) : Vector2.zero;
        }
        internal static HullBox HullOf(Transform ship)
        {
            int id = ship.GetInstanceID();
            if (!hullPartOf.TryGetValue(id, out var part) || !part)
            {
                part = ship.GetComponentInChildren<HullPlayerCollider>(true);
                if (!part) foreach (var c in ship.GetComponentsInChildren<CapsuleCollider>(true)) if (c.CompareTag("Boat")) { part = c; break; }
                if (hullPartOf.Count > 256) hullPartOf.Clear();
                hullPartOf[id] = part;
            }
            Bounds local; Transform t;
            if (part is HullPlayerCollider hp)
            {
                var mesh = hp.GetComponent<MeshCollider>() ? hp.GetComponent<MeshCollider>().sharedMesh : null; if (!mesh) return null;
                local = mesh.bounds; t = hp.transform;
            }
            else if (part is CapsuleCollider cap)
            {
                var size = Vector3.one * cap.radius * 2; size[cap.direction] = Mathf.Max(cap.height, cap.radius * 2);
                local = new Bounds(cap.center, size); t = cap.transform;
            }
            else return null;
            return Box(t, local);
        }
        private static HullBox Box(Transform t, Bounds local)
        {
            var c = Real(t.TransformPoint(local.center));
            var e = local.extents; var axes = new[] { t.TransformVector(new Vector3(e.x, 0, 0)), t.TransformVector(new Vector3(0, e.y, 0)), t.TransformVector(new Vector3(0, 0, e.z)) };
            var f = new Vector2(axes[0].x, axes[0].z);
            foreach (var a in axes) if (new Vector2(a.x, a.z).sqrMagnitude > f.sqrMagnitude) f = new Vector2(a.x, a.z);
            f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector2.up; var r = TraderPlaces.Across(f);
            float ha = 0, hb = 0; foreach (var a in axes) { var h = new Vector2(a.x, a.z); ha += Mathf.Abs(Vector2.Dot(h, f)); hb += Mathf.Abs(Vector2.Dot(h, r)); }
            return new HullBox(c.x, c.y, f.x, f.y, ha, hb);
        }
        private static Vector2 Real(Vector3 shifted) { var p = FloatingOriginManager.instance.ShiftingPosToRealPos(shifted - VisibleTraders.WorldLag()); return new Vector2(p.x, p.z); }
        internal static double HullDistance(VisibleTraders.Visual v, Vector2 p) => Rules.BoxDistance(BoxOf(v), p.x, p.y);
        private static HullBox BoxOf(VisibleTraders.Visual v) => new HullBox(v.Pos.x, v.Pos.y, VisibleTraders.DirOf(v.Yaw).x, VisibleTraders.DirOf(v.Yaw).y, v.Size.x / 2, v.Size.y / 2);

        internal static bool WayClear(VisibleTraders.Visual v, LanePath leg, bool placeAtEnd) =>
            leg != null && !TraderWays.Look(leg, 0f, placeAtEnd, PlayerHulls(), v.Size.x, v.Size.y, 0f, TraderRep.PassMargin(v), TraderRep.Spare(v)).Blocked;
        internal static int OutWay(VisibleTraders.Visual v, int skip)
        {
            var h = LaneMap.HarbourOf(v.Port); if (h == null) return 0;
            var len = new double[2];
            for (int w = 1; w <= 2; w++)
            {
                var leg = v.Berth != null ? v.Berth.Out(w) : h.AnchorOut(w);
                len[w - 1] = w != skip && WayClear(v, leg, false) ? leg.Length : double.NaN;
            }
            return Rules.ShorterWay(len);
        }

        internal static int Overlap(Vector3 centre, Vector3 half, Quaternion turn)
        {
            bool sync = Physics.autoSyncTransforms; Physics.autoSyncTransforms = false;
            int n = Physics.OverlapBoxNonAlloc(centre, half, VisibleTraders.found, turn, ~0, QueryTriggerInteraction.Ignore);
            Physics.autoSyncTransforms = sync; return n;
        }
        internal static void Contacts(VisibleTraders.Visual v, bool ahead)
        {
            v.NextContact = Clock.Now + .25f; met.Clear();
            TraderRep.Read(v);
            Beside(v);
            TraderRep.Look(v);
            var player = VisibleTraders.PlayerReal();
            if ((v.Pos - player).magnitude > Rules.TraderNear) { if (ahead && Clock.Now > v.AvoidTill) v.Avoid = Mathf.MoveTowards(v.Avoid, 0f, 1f); return; }
            var f2 = VisibleTraders.DirOf(v.Yaw); var turn = Quaternion.Euler(0, v.Yaw, 0);
            if (ahead)
            {
                float look = Mathf.Max(20f, v.Speed * 8f);
                var centre = VisibleTraders.Shift(v.Pos + f2 * (v.Size.x * .5f + look * .5f), 2f);
                int n = Overlap(centre, new Vector3(v.Size.y / 2 + 3f, 8f, look / 2), turn);
                float side = 0; bool any = false; var me = VisibleTraders.Shift(v.Pos); var right = new Vector3(TraderPlaces.Across(f2).x, 0, TraderPlaces.Across(f2).y);
                for (int i = 0; i < n; i++)
                {
                    var c = VisibleTraders.found[i]; if (!c) continue;
                    var body = c.attachedRigidbody;
                    if (body && body == v.Copy.Body) continue;
                    bool trader = body && TraderHulls.IsCopy(body);
                    var ship = trader ? null : ShipOf(c);
                    if (!trader && !ship) continue;
                    if (ship && met.Add(ship.GetInstanceID())) Meet(v, ship);
                    if (ship && PlayersShip(ship)) continue;
                    float s = Vector3.Dot(c.bounds.center - me, right);
                    if (!any || Mathf.Abs(s) < Mathf.Abs(side)) side = s;
                    any = true;
                }
                if (any)
                {
                    float away = Mathf.Abs(side) < 1f ? 1f : -Mathf.Sign(side);
                    v.Avoid = away * Mathf.Max(v.Size.y * 2f, 12f);
                    v.AvoidTill = Clock.Now + 6f;
                }
                else if (Clock.Now > v.AvoidTill) v.Avoid = Mathf.MoveTowards(v.Avoid, 0f, 1f);
            }
            int m = Overlap(VisibleTraders.Shift(v.Pos, 2f), new Vector3(v.Size.y / 2 + 3f, 8f, v.Size.x / 2 + 3f), turn);
            for (int i = 0; i < m; i++)
            {
                var c = VisibleTraders.found[i]; if (!c) continue;
                var body = c.attachedRigidbody;
                if (body && (body == v.Copy.Body || TraderHulls.IsCopy(body))) continue;
                var ship = ShipOf(c); if (ship && met.Add(ship.GetInstanceID())) Meet(v, ship);
            }
        }
        private static readonly HashSet<int> met = new HashSet<int>();
        private static void Beside(VisibleTraders.Visual v)
        {
            v.BesideCount = 0; v.BesideTill = Clock.Now + .5f;
            double gap = TraderRep.BesideGap(v); if (double.IsNaN(gap)) return;
            var hulls = PlayerHulls(); if (hulls.Count == 0) return;
            var me = BoxOf(v);
            foreach (var s in hulls)
            {
                if (v.BesideCount >= v.Beside.Length || !Rules.BoxesOverlap(me, s, gap)) continue;
                Rules.BoxApart(me, s, out double tx, out double tz);
                v.Beside[v.BesideCount++] = new Vector2((float)tx, (float)tz);
            }
        }
        private static readonly Dictionary<int, Transform> shipOfBody = new Dictionary<int, Transform>();
        private static Transform ShipOf(Collider c)
        {
            var body = c.attachedRigidbody; if (!body) return null;
            int id = body.GetInstanceID();
            if (shipOfBody.TryGetValue(id, out var known) && (known || (object)known == null)) return known;
            Transform ship = null;
            for (var t = body.transform; t && t != Refs.shiftingWorld && !ship; t = t.parent)
                if (t.GetComponent<PurchasableBoat>() || t.GetComponent<BoatRefs>() || t.GetComponent<NPCBoatController>()) ship = t;
            if (!ship && c.CompareTag("Boat")) ship = body.transform;
            if (shipOfBody.Count > 4096) shipOfBody.Clear();
            shipOfBody[id] = ship;
            return ship;
        }
        private static void Meet(VisibleTraders.Visual v, Transform ship)
        {
            if (!PlayersShip(ship)) IgnoreWith(v.Copy, ship);
            else if (v.Copy.Ignored.Remove(ship.GetInstanceID()))
            {
                var theirs = theirColliders; theirs.Clear(); ship.GetComponentsInChildren(false, theirs);
                foreach (var a in v.Copy.Colliders)
                    if (a && a.enabled && a.gameObject.activeInHierarchy)
                        foreach (var t in theirs) if (t && t.enabled && !t.isTrigger) Physics.IgnoreCollision(a, t, false);
            }
        }
        internal static bool PlayersShip(Transform ship)
        {
            var boat = ship.GetComponent<PurchasableBoat>();
            if (boat && boat.isPurchased()) return true;
            var on = GameState.currentBoat;
            return on && (on == ship || on.IsChildOf(ship) || ship.IsChildOf(on));
        }
        private static readonly List<Collider> theirColliders = new List<Collider>();
        private static void IgnoreWith(TraderCopy copy, Transform ship)
        {
            copy.Ignored[ship.GetInstanceID()] = Clock.Now;
            var theirs = theirColliders; theirs.Clear(); ship.GetComponentsInChildren(false, theirs);
            foreach (var a in copy.Colliders)
                if (a && a.enabled && a.gameObject.activeInHierarchy)
                    foreach (var t in theirs) if (t && t.enabled && !t.isTrigger) Physics.IgnoreCollision(a, t, true);
        }
        private static readonly List<PurchasableBoat> saleShips = new List<PurchasableBoat>();
        internal static float nextRegistered;
        internal static List<PurchasableBoat> RegisteredShips()
        {
            var objects = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentObjects() : null;
            if (objects == null) { saleShips.Clear(); nextRegistered = 0; return saleShips; }
            if (Clock.Real >= nextRegistered)
            {
                nextRegistered = Clock.Real + 2f; saleShips.Clear();
                foreach (var o in objects) { var p = o ? o.GetComponent<PurchasableBoat>() : null; if (p && !p.isHouse) saleShips.Add(p); }
            }
            return saleShips;
        }
        internal static void SaleShips(VisibleTraders.Visual v)
        {
            v.NextShips = Clock.Now + 2f;
            if (!SaveLoadManager.instance || SaveLoadManager.instance.GetCurrentObjects() == null) return;
            var me = VisibleTraders.Shift(v.Pos);
            foreach (var p in RegisteredShips())
            {
                if (!p || !p.gameObject.activeInHierarchy || PlayersShip(p.transform)) continue;
                var d = p.transform.position - me; d.y = 0;
                if (d.sqrMagnitude < 300f * 300f) IgnoreWith(v.Copy, p.transform);
            }
        }
    }

    internal static class FrameParts
    {
        internal const int Build = 0, Looks = 1, Npc = 2, Scan = 3, ScanPlaces = 4, Release = 5, LitCargo = 6, Begin = 7, Cloth = 8,
            Show = 9, Wind = 10, Trips = 11, Berths = 12, SaleShips = 13, Contacts = 14, Pose = 15, Sails = 16, Templates = 17;
        private static readonly string[] names = { "build", "looks", "npc boats", "scan", "scan places", "release", "lanterns and cargo", "begin", "cloth",
            "show steps", "wind", "trips", "berths", "sale ships", "contacts", "pose", "sails", "templates" };
        private static readonly double[] cur = new double[names.Length];
        internal const double SlowMs = 8;
        internal static double LargestMs; internal static string Largest = ""; internal static int SlowCount;
        private static readonly List<KeyValuePair<double, string>> slow = new List<KeyValuePair<double, string>>();
        internal static IEnumerable<string> Slow => slow.OrderByDescending(x => x.Key).Select(x => x.Value);
        internal static long Now => Stopwatch.GetTimestamp();
        internal static void Add(int part, long since) => cur[part] += (Stopwatch.GetTimestamp() - since) * 1000.0 / Stopwatch.Frequency;
        internal static void End(long since, int drawn)
        {
            double whole = (Stopwatch.GetTimestamp() - since) * 1000.0 / Stopwatch.Frequency;
            if (whole > SlowMs) SlowCount++;
            double rank = whole - cur[Build] - cur[Templates], least = SlowMs;
            if (rank > SlowMs && slow.Count >= 20) { least = slow[0].Key; foreach (var x in slow) if (x.Key < least) least = x.Key; }
            if (whole > LargestMs || rank > least)
            {
                var s = new System.Text.StringBuilder();
                s.Append(whole.ToString("F2")).Append(" ms at ").Append(Clock.Real.ToString("F1")).Append(" s, ").Append(drawn).Append(" drawn:");
                for (int i = 0; i < cur.Length; i++) if (cur[i] >= .05) s.Append(' ').Append(names[i]).Append(' ').Append(cur[i].ToString("F2")).Append(',');
                string line = s.ToString().TrimEnd(',');
                if (whole > LargestMs) { LargestMs = whole; Largest = line; }
                if (rank > least)
                {
                    if (slow.Count >= 20) slow.RemoveAt(slow.FindIndex(x => x.Key == least));
                    slow.Add(new KeyValuePair<double, string>(rank, line));
                }
            }
            Array.Clear(cur, 0, cur.Length);
        }
    }

    [HarmonyPatch(typeof(BoatHorizonPerformanceSwitcher), "SetHidden")] internal static class NpcBoatHiddenPatch
    {
        static void Prefix(BoatHorizon horizon, ref bool newState)
        {
            if (!newState || !TraderContacts.NpcBoatsHidden || !horizon || !horizon.transform.parent) return;
            var boat = horizon.transform.parent;
            if (boat.parent == Refs.shiftingWorld && TraderContacts.GameNpcBoat(boat)) newState = false;
        }
    }
    [HarmonyPatch(typeof(WindCloth), "Update")] internal static class WindClothResetPatch
    {
        static void Prefix(WindCloth __instance, ref bool ___refreshed, ref float ___refreshTimer)
        {
            if (TraderHulls.IsCopy(__instance)) { ___refreshed = true; ___refreshTimer = 0f; }
        }
    }
    [HarmonyPatch(typeof(ReefEffectAnimUniversal), "RefreshCloth")] internal static class ReefClothResetPatch
    {
        static bool Prefix(ReefEffectAnimUniversal __instance) => !TraderHulls.IsCopy(__instance);
    }
    [HarmonyPatch(typeof(ReefEffectAnimUniversal), "Furl")] internal static class ReefFurlFrontPatch
    {
        static void Postfix(ReefEffectAnimUniversal __instance) => TraderHulls.FrontLayer(__instance, false);
    }
    [HarmonyPatch(typeof(ReefEffectAnimUniversal), "Unfurl")] internal static class ReefUnfurlFrontPatch
    {
        static void Postfix(ReefEffectAnimUniversal __instance) => TraderHulls.FrontLayer(__instance, true);
    }
    internal static class TraderTemplatesNewGamePatch { internal static void Prefix() => TraderHulls.Capture(); }
    internal static class TraderTemplatesLoadPatch { internal static void Prefix() => TraderHulls.Capture(); }

    internal static class TraderBubble
    {
        internal static readonly string[] Lines = {
            "I shouldn't skip that insurance...",
            "OI! WHAT YE DOING?!",
            "EVEN ME GRANDMA SAIL BETTER THAN YE!",
            "GET OUT OF THE DAMN WAY!",
            "(Staring at you menacingly)",
            "BY POSEIDON'S BARNACLED BALLS!!",
            "YOU DRANK TOO MUCH BILGE??",
            "Shiver me timber! A Landlubber!",
            "YE 'AVE OAKUM IN YE EYE??",
            "Your approach lacks... subtlety.",
            "Remarkable! All this water, and yet here you are...",
            "... I see you\u2019ve chosen the direct route.",
            "... A most intimate maneuver.",
            "Do you generally navigate by impact?",
            "An ambitious approach.",
            "A bold maneuver. Not a good one, but certainly bold.",
            "YE BLIND SWINE! KEEP OFF!" };
        internal const float Times = 12f, LowerEdge = 2.3f, Away = 60f, ShrinkTime = .25f;
        internal const float TextTimes = 1.2f, HeightShare = .71f;
        internal const float TavernWidth = 1.10f, TavernHeight = .38f;
        private static bool taken; private static Mesh backMesh; private static Color backColour = new Color(.95f, .93f, .86f), textColour = Color.black;
        private static Font font; private static int fontSize; private static float characterSize = 1f, lineSpacing = 1f;
        private static TextAnchor anchor = TextAnchor.MiddleCenter; private static TextAlignment alignment = TextAlignment.Center;
        private static Vector3 backAt, textAt, backScale = Vector3.one, textScale = Vector3.one;
        private static Quaternion backTurn = Quaternion.identity, textTurn = Quaternion.identity;
        private static float halfHeight = .19f, halfWidth = .55f;
        private static Material backMaterial, textMaterial; private static Texture2D white, rounded;
        internal static string Look { get; private set; } = "none yet";
        internal static bool KeepForTest;
        private static readonly Dictionary<int, int> lastLine = new Dictionary<int, int>();
        private static readonly HashSet<int> noted = new HashSet<int>();
        internal static void TakeLook(TavernRumorsDude dude)
        {
            if (taken || !dude || !dude.speechUI || !dude.text || !dude.text.font) return;
            var su = dude.speechUI.transform; var inv = Quaternion.Inverse(su.rotation);
            var text = dude.text; var textR = text.GetComponent<Renderer>();
            var back = su.GetComponentsInChildren<MeshRenderer>(true).Where(r => r != textR && !r.GetComponent<TextMesh>() && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh)
                         .OrderByDescending(r => r.GetComponent<MeshFilter>().sharedMesh.name.IndexOf("bubble", StringComparison.OrdinalIgnoreCase) >= 0).ThenByDescending(r => r.GetComponent<MeshFilter>().sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (!back) return;
            taken = true;
            var mesh = back.GetComponent<MeshFilter>().sharedMesh;
            if (mesh.isReadable) { backMesh = Object.Instantiate(mesh); backMesh.colors = Enumerable.Repeat(Color.white, backMesh.vertexCount).ToArray(); }
            if (back.sharedMaterial && back.sharedMaterial.HasProperty("_Color")) backColour = back.sharedMaterial.color;
            backColour.a = 1f;
            font = text.font; fontSize = text.fontSize; characterSize = text.characterSize; lineSpacing = text.lineSpacing; anchor = text.anchor; alignment = text.alignment; textColour = text.color;
            var centre = inv * (back.transform.TransformPoint(mesh.bounds.center) - su.position);
            backAt = inv * (back.transform.position - su.position) - centre; backTurn = inv * back.transform.rotation; backScale = back.transform.lossyScale;
            textAt = inv * (text.transform.position - su.position) - centre; textTurn = inv * text.transform.rotation; textScale = text.transform.lossyScale;
            var m4 = back.transform.localToWorldMatrix; var bs = mesh.bounds.size;
            var dims = new[] { m4.MultiplyVector(new Vector3(bs.x, 0, 0)).magnitude, m4.MultiplyVector(new Vector3(0, bs.y, 0)).magnitude, m4.MultiplyVector(new Vector3(0, 0, bs.z)).magnitude }.OrderByDescending(d => d).ToArray();
            float k = dims[1] > 1e-4f ? TavernHeight / dims[1] : 1f;
            backAt *= k; backScale *= k;
            halfWidth = TavernWidth / 2f; halfHeight = TavernHeight / 2f;
            backMaterial = textMaterial = null;
            Look = "the tavern's (port " + dude.portIndex + ": backing " + mesh.name + (mesh.isReadable ? "" : " not readable, a plain shape instead") + " read " + dims[0].ToString("F2") + " x " + dims[1].ToString("F2") + " m on waking (x" + k.ToString("F2") + "), drawn " + (2 * halfWidth).ToString("F2") + " x " + (2 * halfHeight).ToString("F2") +
                   " m, colour " + backColour + "; font " + font.name + " size " + fontSize + " x " + characterSize + ", text scale " + textScale.x.ToString("F3") + ", text colour " + textColour + ")";
            Plugin.Log?.LogInfo("Trader bubble: the look taken, " + Look + ".");
        }
        private static void Materials()
        {
            if (backMaterial && textMaterial) return;
            if (!font)
            {
#pragma warning disable SW014
                var notice = NotificationUi.instance ? NotificationUi.instance.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => t.font) : null;
#pragma warning restore SW014
                font = notice ? notice.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
                fontSize = 64; characterSize = .0115f; textScale = Vector3.one; textColour = Color.black; anchor = TextAnchor.MiddleCenter; alignment = TextAlignment.Center;
                Look = "plain (no tavern loaded yet; font " + (font ? font.name : "none") + ")";
            }
            var shader = font && font.material ? font.material.shader : Shader.Find("GUI/Text Shader");
            if (!white) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            if (!rounded) rounded = RoundedMask(128, 48, 20);
            backMaterial = new Material(shader) { name = "trader bubble backing", mainTexture = backMesh ? (Texture)white : rounded, color = backColour, renderQueue = 3100 };
            textMaterial = new Material(font.material) { name = "trader bubble text", renderQueue = 3101 };
        }
        private static Texture2D RoundedMask(int w, int h, int r)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x - .5f, x + .5f - (w - r))), dy = Mathf.Max(0, Mathf.Max(r - y - .5f, y + .5f - (h - r)));
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r + .5f - Mathf.Sqrt(dx * dx + dy * dy))));
            }
            t.Apply(); return t;
        }
        private static Mesh quad;
        private static Mesh Quad()
        {
            if (quad) return quad;
            quad = new Mesh { name = "trader bubble plain", vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(-1, 1), new Vector3(1, 1) },
                              uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }, colors = Enumerable.Repeat(Color.white, 4).ToArray(), triangles = new[] { 0, 2, 1, 1, 2, 3 } };
            quad.RecalculateBounds(); return quad;
        }
        internal const int KindCollision = 0, KindApology = 1, KindGreet = 2, KindClose = 3, KindBerth = 4, KindFleetGreet = 5, KindFleetApology = 6, KindFleetBerth = 7;
        internal static string[] LinesOf(int kind) => kind == KindApology ? TraderLines.ApologyLines : kind == KindGreet ? TraderLines.GreetLines : kind == KindClose ? TraderLines.CloseLines : kind == KindBerth ? TraderLines.BerthLines : Lines;
        internal static int FleetKind(int kind) => kind == KindGreet || kind == KindClose ? KindFleetGreet : kind == KindCollision || kind == KindApology ? KindFleetApology : kind == KindBerth ? KindFleetBerth : kind;
        internal static int KindFor(VisibleTraders.Visual v, int kind)
        {
            int i = OfficeEntry.OfficeFleet.IndexOf(v.Boat);
            return i < 0 ? kind : TraderLines.Occasion(FleetTraderEntry.FleetTraders.Of(i), FleetKind(kind)) < 0 ? -1 : FleetKind(kind);
        }
        internal static bool IsFleetKind(int kind) => kind >= KindFleetGreet;
        private static bool Shows(VisibleTraders.Visual o, int kind) => o.Copy != null && o.Copy.Bubble && o.Copy.BubbleGone == 0 && o.Copy.BubbleKind == kind;
        internal static bool IsBerthKind(int kind) => kind == KindBerth || kind == KindFleetBerth;
        internal static bool IsGreetKind(int kind) => kind == KindGreet || kind == KindClose || kind == KindFleetGreet;
        internal static bool IsApologyKind(int kind) => kind == KindApology || kind == KindFleetApology;
        internal static void Say(VisibleTraders.Visual v, int kind)
        {
            if (v == null || v.Copy == null) return;
            kind = KindFor(v, kind);
            if (kind < 0) return;
            int line = -1; string text = null; bool berth = IsBerthKind(kind);
            if (IsFleetKind(kind))
            {
                var t = FleetTraderEntry.FleetTraders.Of(OfficeEntry.OfficeFleet.IndexOf(v.Boat));
                line = TraderLines.Pick(t, TraderLines.Occasion(t, kind), UnityEngine.Random.value * .999999, n => berth && VisibleTraders.Shown.Any(o => o != v && Shows(o, kind) && o.Copy.BubbleLine == n));
                if (line < 0) return;
                text = TraderLines.Text(t, line);
            }
            else if (berth)
            {
                var taken = new HashSet<int>(VisibleTraders.Shown.Where(o => o != v && Shows(o, kind)).Select(o => o.Copy.BubbleLine));
                line = Rules.PickLineFree(LinesOf(kind).Length, lastLine.TryGetValue(v.Boat.id * 8 + kind, out int was) ? was : -1, UnityEngine.Random.value * .999999, taken);
            }
            Show(v.Copy, v.Boat.id, line, kind, berth ? (float)Rules.BerthLineShow : IsGreetKind(kind) ? (float)Rules.GreetShow : 0f, text);
        }
        internal static void Show(TraderCopy c, int boatId, int line = -1, int kind = KindCollision, float hold = 0f, string text = null)
        {
            if (c == null || !c.Go) return;
            if (c.Bubble) Object.Destroy(c.Bubble);
            Materials();
            if (text == null)
            {
                var list = LinesOf(kind); int key = boatId * 8 + kind;
                if (line < 0) line = Rules.PickLine(list.Length, lastLine.TryGetValue(key, out int last) ? last : -1, UnityEngine.Random.value * .999999);
                lastLine[key] = line; text = list[line];
            }
            var root = new GameObject("trader bubble"); root.transform.SetParent(c.Go.transform, false);
            var helm = c.Go.transform.Find("helmsman");
            var feet = helm ? helm.localPosition : Vector3.up * 3f;
            root.transform.localPosition = feet + Vector3.up * (LowerEdge + halfHeight * Times * HeightShare);
            var back = new GameObject("backing"); back.transform.SetParent(root.transform, false);
            back.AddComponent<MeshFilter>().sharedMesh = backMesh ? backMesh : Quad();
            if (backMesh) { back.transform.localPosition = backAt * Times; back.transform.localRotation = backTurn; back.transform.localScale = Vector3.Scale(backScale * Times, new Vector3(TextTimes, HeightShare, 1f)); }
            else back.transform.localScale = new Vector3(halfWidth * Times * TextTimes, halfHeight * Times * HeightShare, 1f);
            var br = back.AddComponent<MeshRenderer>(); br.sharedMaterial = backMaterial;
            var words = new GameObject("text"); words.transform.SetParent(root.transform, false);
            if (backMesh) { words.transform.localPosition = textAt * Times; words.transform.localRotation = textTurn; }
            else { anchor = TextAnchor.MiddleCenter; alignment = TextAlignment.Center; }
            words.transform.localScale = textScale * Times * TextTimes;
            var tm = words.AddComponent<TextMesh>(); tm.font = font; tm.fontSize = fontSize; tm.characterSize = characterSize; tm.lineSpacing = lineSpacing; tm.anchor = anchor; tm.alignment = alignment; tm.color = textColour; tm.richText = false;
            tm.text = Layout(text, out float width);
            if (!backMesh) back.transform.localScale = new Vector3(width / 2f, halfHeight * Times * HeightShare, 1f);
            var tr = words.GetComponent<MeshRenderer>(); tr.sharedMaterial = textMaterial;
            foreach (var r in new Renderer[] { br, tr }) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
            root.layer = back.layer = words.layer = 0;
            if (Refs.observerMirror) root.transform.rotation = Refs.observerMirror.transform.rotation;
            c.Bubble = root; c.BubbleGone = 0; c.BubbleLine = line; c.BubbleKind = kind; c.BubbleTill = hold > 0 ? Clock.Now + hold : 0f;
            if (Juicebox.juice) { root.transform.localScale = Vector3.one * .9f; Juicebox.juice.TweenScale(root, Vector3.one, .1f); }
            Plugin.Log?.LogInfo("Trader bubble: trader " + boatId + " says " + (kind == KindApology ? "apology" : kind == KindGreet ? "greeting" : kind == KindClose ? "close-by line" : kind == KindBerth ? "berth line" :
                kind == KindFleetGreet ? "fleet greeting" : kind == KindFleetApology ? "fleet apology" : kind == KindFleetBerth ? "fleet berth line" : "line") + (IsFleetKind(kind) ? ", " + Content.Traders.LineName(line) : " " + (line + 1)) + (hold > 0 ? " (" + hold.ToString("F0") + " s)" : "") + ".");
        }
        internal static float TextMetres(string text, float times)
        {
            Materials();
            if (!font || string.IsNullOrEmpty(text)) return 0f;
            font.RequestCharactersInTexture(text, fontSize, FontStyle.Normal);
            float widest = 0;
            foreach (var row in text.Split('\n'))
            {
                float w = 0;
                foreach (char ch in row) if (font.GetCharacterInfo(ch, out var ci, fontSize, FontStyle.Normal)) w += ci.advance;
                widest = Mathf.Max(widest, w);
            }
            return widest * characterSize * .1f * textScale.x * times;
        }
        internal const float TextShare = .85f, MostWidth = 2f;
        internal static string Layout(string line, out float width)
        {
            float times = Times * TextTimes, baseWidth = 2f * halfWidth * times;
            string text = line;
            if (TextMetres(line, times) > MostWidth * baseWidth * TextShare) text = Rules.EvenRows(line, t => TextMetres(t, times));
            width = Mathf.Max(baseWidth, TextMetres(text, times) / TextShare);
            return text;
        }
        internal static void Contact(Transform at, Rigidbody body)
        {
            Transform ship = null;
            for (var t = at; t && t != Refs.shiftingWorld && !ship; t = t.parent) if (t.GetComponent<PurchasableBoat>() || t.GetComponent<BoatRefs>()) ship = t;
            if (!ship || !TraderContacts.PlayersShip(ship)) { if (noted.Add(at.GetInstanceID())) Plugin.Log?.LogInfo("Trader bubble: a trader met by " + at.name + (ship ? ", not the player's ship" : ", no ship") + ": no bubble."); return; }
            var v = VisibleTraders.Shown.FirstOrDefault(x => x.Copy != null && x.Copy.Body == body);
            if (v == null || (v.Copy.Bubble && v.Copy.BubbleGone == 0 && (v.Copy.BubbleKind == KindCollision || IsApologyKind(v.Copy.BubbleKind)))) return;
            Say(v, TraderRep.BandOf(v) >= 2 ? KindApology : KindCollision);
        }
        internal static void Step()
        {
            if (!Refs.observerMirror) return;
            Vector2 player = Vector2.zero; bool known = false;
            foreach (var v in VisibleTraders.Shown)
            {
                var c = v.Copy; if (c == null || !c.Bubble) continue;
                if (c.BubbleGone > 0) { if (Clock.Now >= c.BubbleGone) { Object.Destroy(c.Bubble); c.Bubble = null; c.BubbleGone = 0; } continue; }
                c.Bubble.transform.rotation = Refs.observerMirror.transform.rotation;
                if (!known) { player = VisibleTraders.PlayerReal(); known = true; }
                if (!KeepForTest && (TraderContacts.HullDistance(v, player) > Away || c.BubbleTill > 0 && Clock.Now >= c.BubbleTill))
                {
                    c.BubbleGone = Clock.Now + ShrinkTime;
                    if (Juicebox.juice) Juicebox.juice.TweenScale(c.Bubble, Vector3.zero, ShrinkTime); else c.BubbleGone = Clock.Now;
                }
            }
        }
    }
    internal static class TraderBubbleLookPatch
    { internal static void Postfix(TavernRumorsDude __instance) { try { TraderBubble.TakeLook(__instance); } catch (Exception e) { Plugin.Log?.LogWarning("Trader bubble: the tavern's look not taken: " + e.Message); } } }
    [HarmonyPatch(typeof(BoatImpactSoundsCollider), "OnCollisionEnter")] internal static class TraderBubbleContactPatch
    {
        private static bool warned;
        static void Prefix(BoatImpactSoundsCollider __instance, Collision collision)
        {
            try { var body = collision != null ? collision.rigidbody : null; if (body && TraderHulls.IsCopy(body)) TraderBubble.Contact(__instance.transform, body); }
            catch (Exception e) { if (!warned) { warned = true; Plugin.Log?.LogWarning("Trader bubble: a contact failed: " + e); } }
        }
    }

    public static partial class Rules
    {
        public static int RepBand(int level) => level >= 7 ? 2 : level >= 4 ? 1 : 0;
        public static int FleetBand(TraderState t)
        {
            if (t == null) return 2;
            int stage = StageOf(t.opinion, t.angry);
            return stage >= StageHappy ? 2 : stage == StageNeutral ? 1 : 0;
        }
        public static bool FleetSilent(TraderState t) => t == null || StageOf(t.opinion, t.angry) == StageAngry;
        public static int PlaceAccount(bool inPort, int port, int origin, int destination, double trip, double remaining, Func<int, int> portAccount)
        {
            int at = inPort ? port : trip > 0 && remaining > trip / 2 ? origin : destination;
            return at >= 0 && portAccount != null ? portAccount(at) : -1;
        }
        public const double RepLookSeconds = 8, RepLookLeast = 60, RepLookMost = 300, RepCorridorMid = 3, RepCorridorHigh = 10;
        public static double RepLookAhead(double speed) => Clamp(speed * RepLookSeconds, RepLookLeast, RepLookMost);
        public static double RepCorridor(int band) => band >= 2 ? RepCorridorHigh : RepCorridorMid;
        public const double StillUnder = .3;
        public static HullBox Stretched(HullBox h, double vx, double vz, double seconds)
        {
            double sx = vx * seconds, sz = vz * seconds, along = sx * h.Fx + sz * h.Fz, across = sx * h.Rx + sz * h.Rz;
            return new HullBox(h.X + sx / 2, h.Z + sz / 2, h.Fx, h.Fz, h.A + Math.Abs(along) / 2, h.B + Math.Abs(across) / 2);
        }
        public const double RepAsideSpare = 3;
        public static double RepAsideMost(double halfWidth, double beam, bool scrambled) => Math.Max(0, (scrambled ? halfWidth : 2 * halfWidth) - beam / 2 - RepAsideSpare);
        public const double RepClearHigh = 10;
        public static double RepPassMargin(int band) => band >= 2 ? RepClearHigh : WayMargin;
        public const double SingleFileSpareHigh = 10;
        public static double RepSingleFileSpare(int band) => band >= 2 ? SingleFileSpareHigh : SingleFileSpare;
        public static bool SingleFile(double width, double beamA, double beamB, double spare) => width < beamA + beamB + spare;
        public static double PassOffset(double min, double max, double lo, double hi, double halfBeam, double at, double margin)
        {
            double best = PassOffsetBy(min, max, lo, hi, halfBeam, at, margin);
            return double.IsNaN(best) && margin > WayMargin ? PassOffsetBy(min, max, lo, hi, halfBeam, at, WayMargin) : best;
        }
        private static double PassOffsetBy(double min, double max, double lo, double hi, double halfBeam, double at, double margin)
        {
            double a = lo - halfBeam - margin, b = hi + halfBeam + margin, best = double.NaN;
            if (min <= Math.Min(max, a)) best = Clamp(at, min, Math.Min(max, a));
            if (Math.Max(min, b) <= max) { double r = Clamp(at, Math.Max(min, b), max); if (double.IsNaN(best) || Math.Abs(r - at) < Math.Abs(best - at)) best = r; }
            return best;
        }
        public const double BesideGapSea = 15;
        public const double BerthHeldLag = 2;
        public static bool BerthGuard(int band, double fromBerth, double length) => band >= 1 && fromBerth >= 0 && fromBerth <= length;
        public static bool BerthHeld(double behind, double speed) => behind > BerthHeldLag && speed >= 0;
        public static double RepBesideGap(int band, bool atSea) => !atSea ? BesideGap : band == 0 ? double.NaN : BesideGapSea;
        public static double GoRound(double min, double max, double lo, double hi, double halfBeam, double at, double margin)
        {
            double a = lo - halfBeam - margin, b = hi + halfBeam + margin;
            if ((at <= a || at >= b) && at >= min && at <= max) return at;
            bool leftOk = min <= Math.Min(max, a), rightOk = Math.Max(min, b) <= max;
            double left = Math.Min(max, a), right = Math.Max(min, b), middle = (lo + hi) / 2;
            bool starboard = Math.Abs(middle - at) < 1 || middle < at;
            if (starboard) return rightOk ? right : leftOk ? left : double.NaN;
            return leftOk ? left : rightOk ? right : double.NaN;
        }
        public const double GiveSlowFrom = 60, GiveStop = 20, GiveBackUnder = 12, GiveBackFastUnder = 8, GiveBackShare = .25, GiveBackMost = 1, GiveBackFast = .75, GiveClear = 3, StillWait = 60;
        public static double GiveSpeed(double speed, double gap) => speed * Clamp((gap - GiveStop) / (GiveSlowFrom - GiveStop), 0, 1);
        public static bool BackStarts(double gap) => gap < GiveBackUnder;
        public static bool BackEnds(double gap, double backed, double length) => gap >= GiveStop || backed >= length;
        public static double BackSpeed(double speed, double gap) => gap < GiveBackFastUnder ? speed * GiveBackFast : Math.Min(GiveBackMost, speed * GiveBackShare);
        public const double GreetWithin = 40, GreetAgain = 300, GreetShow = 15, BerthLineShow = 30; public const int GreetMost = 2;
        public static List<int> OfficeBerths(IList<int> classes, IList<double> distance)
        {
            var order = Enumerable.Range(0, classes.Count).OrderBy(i => distance[i]).ThenBy(i => i).ToList();
            int n = order.Count >= 2 && classes[order[0]] >= 1 && classes[order[1]] >= 1 ? 2 : 3;
            return order.Take(n).ToList();
        }
        public const double HarbourSpare = 50, ComingIn = .5, YieldWithin = 60, KeptStill = 600;
        public static bool InHarbour(double shipToPort, double approachToPort) => shipToPort < approachToPort + HarbourSpare;
        public static int PickLineFree(int count, int last, double roll, ICollection<int> taken)
        {
            var free = Enumerable.Range(0, Math.Max(0, count)).Where(i => i != last && (taken == null || !taken.Contains(i))).ToList();
            if (free.Count == 0) free = Enumerable.Range(0, Math.Max(0, count)).Where(i => taken == null || !taken.Contains(i)).ToList();
            if (free.Count == 0) return PickLine(count, last, roll);
            return free[Math.Max(0, Math.Min(free.Count - 1, (int)(roll * free.Count)))];
        }
        public const int LinesRound = 8;
        public static int PickRound(int round, int have, int shown, double roll, out int next)
        {
            next = round;
            int last = (round >> LinesRound) - 1, said = round & have, open = have & ~said;
            if (open == 0) { said = 0; open = last >= 0 && (have & ~(1 << last)) != 0 ? have & ~(1 << last) : have; }
            if ((open & ~shown) != 0) open &= ~shown;
            int count = 0;
            for (int k = 0; k < LinesRound; k++) count += open >> k & 1;
            int at = Math.Max(0, Math.Min(count - 1, (int)(roll * count)));
            for (int k = 0; k < LinesRound; k++)
                if ((open >> k & 1) != 0 && at-- == 0) { next = said | 1 << k | k + 1 << LinesRound; return k; }
            return -1;
        }
    }

    internal static class TraderLines
    {
        internal static readonly string[] GreetLines = {
            "Ahoy, captain! Fair winds to you!",
            "Well met on the water, friend!",
            "Ho there! Calm seas and full holds!",
            "A familiar sail! Safe passage, captain.",
            "Ahoy! May your cargo arrive dry.",
            "Good trading to you, captain!",
            "Ahoy! Good wind on your sails today!",
            "Hail, captain! May the sea treat you kindly.",
            "Good to see a friendly sail out here!",
            "OI! Nice day fer it, eh?!",
            "AHOY THERE! Ye look shipshape today!",
            "Oi oi, cap'n! Fair winds, savvy?",
            "HEY! Don't go rammin' me now, eh!",
            "Ahoy, matey! Grog's on me next port!",
            "YO HO! Look who's sailin' about!" };
        internal static readonly string[] AdmireLines = {
            "Now THAT is a captain worth following!",
            "Look at that trim! Fine sailing, captain!",
            "Every port from here to Chronos speaks of you.",
            "Fine ship, finer captain!",
            "I'd sail under your flag any day, captain.",
            "They say your cargo never arrives late!",
            "BLIMEY! That's a proper fine vessel, that is!",
            "HO HO! Now THAT'S how ye sail a ship!",
            "Wish me old tub sailed like yours, cap'n!" };
        internal static readonly string[] SurpriseLines = {
            "By the winds... is that really you?!",
            "Wait... THE captain? Out here?!",
            "Blow me down! It's the famous captain!",
            "Never thought I'd cross your wake!",
            "Crew! Look who it is! No, really, LOOK!",
            "Is that... it is! Wait till the tavern hears!",
            "OI! Is that... it IS ye! Blimey!",
            "WELL I'LL BE! The famous cap'n, in me waters!",
            "Pinch me, lads! Am I seein' things?!" };
        internal static readonly string[] HonorLines = {
            "An honor to share the water with you.",
            "Make way, lads! An honored captain passes.",
            "You honor these waters, captain.",
            "Our humble boat salutes you, captain!",
            "My grandchildren will hear of this day.",
            "Please, captain, the water is yours.",
            "Hats off, lads! Proper legend comin' through!",
            "Make way, ye dogs! Respect the cap'n!",
            "'Tis an honor, cap'n! Truly it is!" };
        internal static readonly string[] ApologyLines = {
            "My deepest apologies, captain!",
            "Forgive me, captain! Is your hull alright?",
            "A thousand pardons! That was all my fault.",
            "So sorry! I was admiring your rig.",
            "Terribly sorry! I'll pay for the paint.",
            "Pardon me, captain! I should have kept clear.",
            "Oh no, captain! Please forgive my clumsiness!",
            "My fault, captain! I'll keep a better watch.",
            "Sorry! A gust took us. It won't happen again!",
            "Beg pardon, captain! Clumsy hands at the helm!",
            "OI, sorry! Me hand slipped on the wheel!",
            "Whoops! That's on me, cap'n! Sorry!",
            "Blimey, sorry! Didn't see ye there!",
            "ARGH! Me fault! Don't tell the harbormaster!",
            "Sorry, cap'n! Too much grog this mornin'..." };
        internal static readonly string[] BerthLines = {
            "Berth's all yours, captain!",
            "Making room for you, captain. Moor well!",
            "We'll wait at anchor. The berth is yours!",
            "Clearing the dock for you, captain!",
            "After you, captain. We'll lie at anchor.",
            "Take our berth, captain. We're off to anchor.",
            "The best berth for the best captain!",
            "We'll make way. Welcome to port, captain!",
            "All clear by the office, captain. Moor away!",
            "Your berth awaits, captain. We'll anchor out.",
            "Room by the office for you, captain!",
            "You made it in! The dock is yours, captain.",
            "Oi, cap'n! Berth's all yers! Off I go!",
            "Shove off, lads! Cap'n needs the spot!",
            "Right then! Movin' me tub fer ye!",
            "All yers, cap'n! We'll bob about at anchor.",
            "Clear the dock, ye lubbers! Cap'n's comin'!",
            "Here, have me spot! I owe ye one!" };
        internal static readonly string[] CloseLines = AdmireLines.Concat(SurpriseLines).Concat(HonorLines).ToArray();
        private static readonly Dictionary<int, int> rounds = new Dictionary<int, int>();
        private static readonly Regex address = new Regex(@"\b(boss|chief|guildmaster)\b", RegexOptions.IgnoreCase);
        internal static int Occasion(TraderState t, int kind)
        {
            if (Rules.FleetSilent(t)) return -1;
            int mood = Math.Max(0, Rules.StageHappy - Rules.StageOf(t.opinion, t.angry));
            return kind == TraderBubble.KindFleetGreet ? mood : kind == TraderBubble.KindFleetApology ? 3 + mood : kind == TraderBubble.KindFleetBerth && mood == 0 ? 6 : -1;
        }
        internal static int Pick(TraderState t, int occasion, double roll, Func<int, bool> shown)
        {
            var tables = Content.Traders; int have = 0, barred = 0, key = Rules.TraderId(t) * 8 + occasion;
            for (int k = 0; k < Rules.LinesRound; k++)
            {
                int line = tables.LineAt(t.origin, t.personality, occasion, k); if (line < 0) continue;
                have |= 1 << k; if (shown != null && shown(line)) barred |= 1 << k;
            }
            rounds.TryGetValue(key, out int round);
            int slot = Rules.PickRound(round, have, barred, roll, out round); if (slot < 0) return -1;
            rounds[key] = round;
            return tables.LineAt(t.origin, t.personality, occasion, slot);
        }
        internal static string Text(TraderState t, int line)
        {
            var tables = Content.Traders; string text = tables.Lines[line]; var ranks = t.origin >= 0 && t.origin < tables.Origins.Count ? tables.Origins[t.origin].Ranks : null;
            int stage = Rules.StageOf(t.opinion, t.angry);
            return ranks == null || stage < Rules.StageNeutral ? text : address.Replace(text, ranks[(tables.Sailor(t.origin, t.personality) ? 2 : 0) + (stage == Rules.StageNeutral ? 1 : 0)]);
        }
    }

    internal static class TraderRep
    {
        internal sealed class State
        {
            internal int Band;
            internal float Aside = float.NaN, AsideTill, BlockGap = -1;
            internal bool Giving, Hold, Backing, AsternBlocked, Resume;
            internal float GiveGap = -1, Gap = 999f, LastInWay = -999f, LastNear = -999f, Backed, StillFor, LastLook = -1;
            internal bool Rounding, Greeted, ToAnchor;
            internal float RoundGap = -1;
            internal float NextYield;
        }
        internal static int TestLevel = -1;
        internal static float TestKeptStill = -1;
        private static int PortRegion(int port) => Port.ports != null && port >= 0 && port < Port.ports.Length && Port.ports[port] ? (int)Port.ports[port].region : -1;
        private static int PortAccount(int port) => Port.ports != null && port >= 0 && port < Port.ports.Length && Port.ports[port] ? MarketEntry.Reputations.Account(Port.ports[port]) : -1;
        internal static int BandOf(VisibleTraders.Visual v)
        {
            var b = v.Boat; int fleet = OfficeEntry.OfficeFleet.IndexOf(b);
            if (fleet >= 0) return Rules.FleetBand(FleetTraderEntry.FleetTraders.Of(fleet));
            if (TestLevel >= 0) return Rules.RepBand(TestLevel);
            int account = Rules.HomeAccount(b.group, b.home, PortRegion);
            if (account < 0) account = Rules.PlaceAccount(v.Phase != VisibleTraders.Phase.Sail || b.destination < 0, v.Port >= 0 ? v.Port : b.origin, b.origin, b.destination, b.trip, b.remaining, PortAccount);
            return account < 0 ? 0 : Rules.RepBand(MarketEntry.Reputations.Level(account));
        }
        private static HullBox BoxOf(VisibleTraders.Visual v) => new HullBox(v.PX, v.PZ, Mathf.Sin(v.Yaw * Mathf.Deg2Rad), Mathf.Cos(v.Yaw * Mathf.Deg2Rad), v.Size.x / 2, v.Size.y / 2);
        internal static double Gap(HullBox p, HullBox q) => Rules.BoxApart(p, q, out _, out _);
        private static string Name(VisibleTraders.Visual v) => "trader " + v.Boat.id + " (" + v.Boat.group + ", hull " + v.Hull + ", rep band " + (v.Rep.Band == 2 ? "7-10" : v.Rep.Band == 1 ? "4-6" : "0-3") + ")";

        internal static void Read(VisibleTraders.Visual v) { v.Rep.Band = BandOf(v); }
        internal static double BesideGap(VisibleTraders.Visual v) => Rules.RepBesideGap(v.Rep.Band, v.Phase == VisibleTraders.Phase.Sail);
        internal static bool BerthGuard(VisibleTraders.Visual v) => v.OffBerth && v.Leg != null && Rules.BerthGuard(v.Rep.Band, v.Phase == VisibleTraders.Phase.LegOut ? v.U : v.Phase == VisibleTraders.Phase.LegIn && v.Back ? v.Leg.Length - v.U : -1, v.Size.x);
        internal static bool BerthHeld(VisibleTraders.Visual v) => Rules.BerthHeld(v.BerthBehind, v.Speed) && BerthGuard(v);
        internal static double PassMargin(VisibleTraders.Visual v) => Rules.RepPassMargin(v.Rep.Band);
        internal static double Spare(VisibleTraders.Visual v) => Rules.RepSingleFileSpare(v.Rep.Band);

        private struct Span { internal double Lo, Hi, Gap; internal float First; internal bool InWay, Moving; }
        private static readonly List<Span> spans = new List<Span>();
        private static void Scan(VisibleTraders.Visual v, LanePath way, float place, double corridor, float ahead)
        {
            spans.Clear(); v.Rep.AsternBlocked = false;
            var hulls = TraderContacts.PlayerHulls(); var vels = TraderContacts.PlayerVelocities;
            if (hulls.Count == 0 || way == null) return;
            float L = v.Size.x, B = v.Size.y, bow = place + L / 2, stern = Mathf.Max(0f, place - L / 2), end = Mathf.Min(way.Length, bow + ahead);
            var me = BoxOf(v); float age = Mathf.Max(0f, Clock.Now - TraderContacts.HullsAt);
            var bowDir = way.Direction(Mathf.Min(bow, way.Length), TraderWays.Step); var bowAt = way.At(Mathf.Min(bow, way.Length)) + new Vector2(bowDir.y, -bowDir.x) * v.Offset;
            for (int i = 0; i < hulls.Count; i++)
            {
                var vel = i < vels.Count ? vels[i] : Vector2.zero; bool moving = vel.magnitude >= Rules.StillUnder; var h0 = hulls[i];
                var h = moving && age > 0 ? new HullBox(h0.X + vel.x * age, h0.Z + vel.y * age, h0.Fx, h0.Fz, h0.A, h0.B) : h0;
                var box = moving ? Rules.Stretched(h, vel.x, vel.y, Rules.RepLookSeconds) : h;
                double dx = box.X - v.PX, dz = box.Z - v.PZ;
                if (Math.Sqrt(dx * dx + dz * dz) > ahead + L + box.A + box.B + 160) continue;
                var sp = new Span { Lo = double.PositiveInfinity, Hi = double.NegativeInfinity, First = float.PositiveInfinity, Moving = moving, Gap = Gap(me, h) };
                for (float k = stern; k <= end + .01f; k += TraderWays.Step)
                {
                    float s = Mathf.Min(k, way.Length); var p = way.At(s); var d = way.Direction(s, TraderWays.Step);
                    if (!Rules.BoxAcross(box, p.x, p.y, d.x, d.y, TraderWays.Band, out double lo, out double hi)) continue;
                    sp.Lo = Math.Min(sp.Lo, lo); sp.Hi = Math.Max(sp.Hi, hi);
                    if (hi >= v.Offset - B / 2 - corridor && lo <= v.Offset + B / 2 + corridor) { sp.InWay = true; if (s >= bow - TraderWays.Band) sp.First = Mathf.Min(sp.First, (float)Rules.BoxDistance(box, bowAt.x, bowAt.y)); }
                }
                for (float k = Mathf.Max(0f, stern - 20f); k < stern; k += TraderWays.Step)
                {
                    var p = way.At(k); var d = way.Direction(k, TraderWays.Step);
                    if (Rules.BoxAcross(h, p.x, p.y, d.x, d.y, TraderWays.Band, out double lo, out double hi) && hi >= v.Offset - B / 2 - 3 && lo <= v.Offset + B / 2 + 3) v.Rep.AsternBlocked = true;
                }
                if (sp.Lo <= sp.Hi) spans.Add(sp);
            }
        }

        internal static void Look(VisibleTraders.Visual v)
        {
            var st = v.Rep;
            if (v.Phase != VisibleTraders.Phase.Sail || st.Band == 0 || v.Path == null) { EndSea(v); return; }
            float now = Clock.Now, step = st.LastLook < 0 ? .25f : Mathf.Clamp(now - st.LastLook, 0f, 1f); st.LastLook = now;
            Scan(v, v.Path, v.S, Rules.RepCorridor(st.Band), (float)Rules.RepLookAhead(Mathf.Max(0f, v.Speed)));
            if (st.Band >= 2 && Give(v, step)) { st.Aside = float.NaN; st.BlockGap = -1; st.Rounding = false; return; }
            if (st.Giving) { st.Giving = st.Hold = st.Backing = false; st.Resume = true; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " stops giving way: its band is no longer 7-10."); }
            Round(v, Rules.RepAsideMost(LaneMap.HalfWidth(v.Path.At(v.S)), v.Size.y, LaneMap.Scrambled != null));
        }
        private static bool Give(VisibleTraders.Visual v, float step)
        {
            var st = v.Rep; float now = Clock.Now; bool any = false, near = false, still = true; float first = float.PositiveInfinity; double gap = 999;
            foreach (var sp in spans)
            {
                if (!sp.InWay) continue;
                near = true; gap = Math.Min(gap, sp.Gap); if (sp.Moving) still = false;
                if (float.IsPositiveInfinity(sp.First)) continue;
                any = true; first = Mathf.Min(first, sp.First);
            }
            st.Gap = (float)gap;
            if (near) st.LastNear = now;
            if (!still) st.StillFor = 0f; else if (any && st.Giving && first <= Rules.GiveStop + 1) st.StillFor += step; else if (!any && now - st.LastNear >= Rules.GiveClear) st.StillFor = 0f;
            if (any)
            {
                st.LastInWay = now; st.Hold = false;
                if (still && st.StillFor >= Rules.StillWait)
                {
                    if (st.Giving) { st.Giving = st.Backing = false; st.Resume = true; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " goes round the player's ship lying still in its way (" + st.StillFor.ToString("F0") + " s)."); }
                    return false;
                }
                st.GiveGap = first;
                if (!st.Giving) { st.Giving = true; st.Backed = 0; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " gives way to the player's ship " + first.ToString("F1") + " m ahead (" + (still ? "lying still" : "moving") + ")."); }
                return true;
            }
            if (!st.Giving) return false;
            if (now - st.LastInWay < Rules.GiveClear) { st.Hold = true; return true; }
            st.Giving = st.Hold = st.Backing = false; st.StillFor = 0f; st.Resume = true;
            Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " goes on, its way clear for " + Rules.GiveClear + " s (backed " + st.Backed.ToString("F1") + " m).");
            return false;
        }
        private static void Round(VisibleTraders.Visual v, double most)
        {
            var st = v.Rep; double hb = v.Size.y / 2, margin = Rules.RepPassMargin(st.Band);
            float half = VisibleTraders.SeaHalf(v);
            double home = Mathf.Clamp((float)Rules.LaneShare(v.Boat.id) * half + v.Avoid, -half, half);
            bool Clear(double at, double m) { foreach (var sp in spans) if (!(at <= sp.Lo - hb - m || at >= sp.Hi + hb + m)) return false; return true; }
            st.BlockGap = -1;
            if (spans.Count == 0 || Clear(home, margin)) { if (st.Rounding) { st.Rounding = false; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " is past the player's ship, back to its place in the lane."); } st.Aside = float.NaN; return; }
            double target = v.Offset; float blocked = float.PositiveInfinity; bool none = false;
            for (int pass = 0; pass < 2; pass++)
                foreach (var sp in spans.OrderBy(x => x.First))
                {
                    if (target <= sp.Lo - hb - margin || target >= sp.Hi + hb + margin) continue;
                    double t = Rules.GoRound(-most, most, sp.Lo, sp.Hi, hb, target, margin);
                    if (double.IsNaN(t) && margin > Rules.WayMargin) t = Rules.GoRound(-most, most, sp.Lo, sp.Hi, hb, target, Rules.WayMargin);
                    if (double.IsNaN(t)) { none = true; blocked = Mathf.Min(blocked, sp.First); continue; }
                    target = t;
                }
            if (!none && !Clear(target, Rules.WayMargin)) { none = true; foreach (var sp in spans) if (!(target <= sp.Lo - hb - Rules.WayMargin || target >= sp.Hi + hb + Rules.WayMargin)) blocked = Mathf.Min(blocked, sp.First); }
            if (none)
            {
                st.Aside = float.NaN;
                if (!float.IsPositiveInfinity(blocked)) { if (st.BlockGap < 0) Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " can't get round the player's ship at sea: it stops 8 m short (" + blocked.ToString("F1") + " m ahead)."); st.BlockGap = blocked; }
                return;
            }
            if (!st.Rounding) { st.Rounding = true; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " goes round the player's ship at sea, to " + target.ToString("F1") + " m across its lane (from " + v.Offset.ToString("F1") + ")."); }
            st.Aside = (float)target; st.AsideTill = Clock.Now + .6f;
            st.RoundGap = -1;
            foreach (var sp in spans)
                if (!float.IsPositiveInfinity(sp.First) && !(v.Offset <= sp.Lo - hb - margin + .5 || v.Offset >= sp.Hi + hb + margin - .5) && (st.RoundGap < 0 || sp.First < st.RoundGap)) st.RoundGap = sp.First;
        }
        private static void EndSea(VisibleTraders.Visual v)
        {
            var st = v.Rep; st.Aside = float.NaN; st.BlockGap = -1; st.Rounding = false;
            if (v.Phase == VisibleTraders.Phase.Sail && st.Giving) { st.Giving = st.Hold = st.Backing = false; st.Resume = true; }
        }
        internal static bool PortGiveWay(VisibleTraders.Visual v)
        {
            var st = v.Rep; float now = Clock.Now, step = st.LastLook < 0 ? .25f : Mathf.Clamp(now - st.LastLook, 0f, 1f); st.LastLook = now;
            if (st.Band < 2 || v.Leg == null) { if (st.Giving) { st.Giving = st.Hold = st.Backing = false; st.Resume = true; } return false; }
            Scan(v, v.Leg, v.U, Rules.RepCorridorHigh, (float)Rules.RepLookAhead(Mathf.Max(0f, v.Speed)));
            if (!Give(v, step)) return false;
            v.StopGap = -1; v.HoldAt = -1; v.Aside = float.NaN;
            return true;
        }
        internal static float SeaTarget(VisibleTraders.Visual v) => v.Phase == VisibleTraders.Phase.Sail && !float.IsNaN(v.Rep.Aside) && Clock.Now < v.Rep.AsideTill ? v.Rep.Aside : float.NaN;
        internal static float Speed(VisibleTraders.Visual v, float speed, float own, float dt)
        {
            var st = v.Rep; bool sea = v.Phase == VisibleTraders.Phase.Sail, leg = v.Phase == VisibleTraders.Phase.LegIn || v.Phase == VisibleTraders.Phase.LegOut;
            if (!sea && !leg) { st.Backing = st.Resume = false; return speed; }
            if (v.Back) { st.Backing = false; return speed; }
            if (st.Giving)
            {
                float place = sea ? v.S : v.U;
                if (!st.Backing && !st.Hold && st.GiveGap <= Rules.GiveStop + 1 && Rules.BackStarts(st.Gap) && !st.AsternBlocked && place > 1f && st.Backed < v.Size.x)
                { st.Backing = true; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " backs away from the player's ship (" + st.Gap.ToString("F1") + " m)."); }
                if (st.Backing && (Rules.BackEnds(st.Gap, st.Backed, v.Size.x) || st.AsternBlocked || place <= .5f))
                { st.Backing = false; Plugin.Log?.LogInfo("Trader reputation: " + Name(v) + " stops backing (gap " + st.Gap.ToString("F1") + " m, backed " + st.Backed.ToString("F1") + " m" + (st.AsternBlocked ? ", a ship astern" : "") + ")."); }
                if (st.Backing) { double back = Rules.BackSpeed(own, st.Gap); st.Backed += (float)(back * dt); return (float)-back; }
                return st.Hold ? 0f : (float)Rules.GiveSpeed(own, st.GiveGap);
            }
            if (sea && st.BlockGap >= 0) return (float)Rules.InPortSpeed(speed, st.BlockGap);
            if (sea && st.Rounding && !float.IsNaN(st.Aside) && st.RoundGap >= 0 && Mathf.Abs(v.Offset - st.Aside) > 1f) return (float)Rules.InPortSpeed(speed, st.RoundGap);
            if (st.Resume) { if (v.Unroll >= .99f) st.Resume = false; else return speed * Mathf.Max(.1f, v.Unroll); }
            return speed;
        }
        internal static bool SailsSet(VisibleTraders.Visual v, bool moving)
        {
            var st = v.Rep;
            if (st.Giving && (st.Backing || st.Hold || st.GiveGap <= Rules.GiveStop + 1)) return false;
            if (v.Phase == VisibleTraders.Phase.Sail && st.BlockGap >= 0 && st.BlockGap <= Rules.StopShort + 1) return false;
            return moving;
        }

        private static int keptPort = -1, visitPort = -1; private static bool doneThisVisit; private static float stillFor, nextTick, lastTick;
        private static readonly Dictionary<TraderHarbour, List<TraderBerth>> officeBerths = new Dictionary<TraderHarbour, List<TraderBerth>>();
        internal static int KeptPort => keptPort;
        internal static void Reset() { keptPort = visitPort = -1; doneThisVisit = false; stillFor = 0; officeBerths.Clear(); }
        internal static List<TraderBerth> OfficeBerths(TraderHarbour h)
        {
            if (h == null) return null;
            if (officeBerths.TryGetValue(h, out var known)) return known;
            var port = Port.ports != null && h.Port >= 0 && h.Port < Port.ports.Length ? Port.ports[h.Port] : null;
            var dude = port ? port.GetDude() : null;
            if (!dude || !FloatingOriginManager.instance) return null;
            var at = FloatingOriginManager.instance.ShiftingPosToRealPos(dude.transform.position - VisibleTraders.WorldLag());
            var open = h.Berths.Where(b => !b.FleetOnly).ToList();
            var picked = Rules.OfficeBerths(open.Select(b => b.Class).ToList(), open.Select(b => (double)Vector2.Distance(b.Centre, new Vector2(at.x, at.z))).ToList()).Select(i => open[i]).ToList();
            officeBerths[h] = picked;
            Plugin.Log?.LogInfo("Trader reputation: " + port.GetPortName() + "'s berths nearest its trade office (" + dude.name + "): " + string.Join(", ", picked.Select(b => b.Number + " (" + (b.Class == 0 ? "small" : b.Class == 1 ? "medium" : "large") + ", " + Vector2.Distance(b.Centre, new Vector2(at.x, at.z)).ToString("F0") + " m)").ToArray()) + ".");
            return picked;
        }
        internal static bool KeptFor(VisibleTraders.Visual v, TraderBerth x)
        {
            if (keptPort < 0 || x == null || x.Port != keptPort) return false;
            var list = OfficeBerths(LaneMap.HarbourOf(keptPort));
            return list != null && list.Contains(x) && BandOf(v) >= 2;
        }
        internal static bool YieldDue(VisibleTraders.Visual v)
        {
            var st = v.Rep;
            if (v.Phase != VisibleTraders.Phase.Moored || v.Berth == null || v.Boat.destination >= 0 || Clock.Now < st.NextYield) return false;
            st.NextYield = Clock.Now + .5f;
            var ship = TraderContacts.LastShip;
            return ship != null && KeptFor(v, v.Berth) && Gap(ship, BoxOf(v)) <= Rules.YieldWithin;
        }
        private static int HarbourAt(double x, double z)
        {
            int best = -1; double bestD = double.MaxValue;
            foreach (var h in LaneMap.Harbours)
            {
                double d = Math.Sqrt((x - h.PortPoint.x) * (x - h.PortPoint.x) + (z - h.PortPoint.y) * (z - h.PortPoint.y));
                if (Rules.InHarbour(d, Vector2.Distance(h.Approach, h.PortPoint)) && d < bestD) { bestD = d; best = h.Port; }
            }
            return best;
        }
        private static void Kept(float dt)
        {
            var ship = TraderContacts.LastShip; if (ship == null) return;
            int port = HarbourAt(ship.X, ship.Z);
            if (port < 0)
            {
                if (keptPort >= 0) Plugin.Log?.LogInfo("Trader reputation: the player's ship left port " + keptPort + "'s harbour: its berths by the office are free again.");
                keptPort = visitPort = -1; doneThisVisit = false; stillFor = 0; return;
            }
            if (port != visitPort) { visitPort = port; doneThisVisit = false; stillFor = 0; if (keptPort >= 0 && keptPort != port) keptPort = -1; }
            float speed = TraderContacts.LastShipVelocity.magnitude;
            if (keptPort < 0 && !doneThisVisit && speed >= Rules.ComingIn && TraderPlaces.PortLoaded(port))
            {
                var list = OfficeBerths(LaneMap.HarbourOf(port));
                if (list == null || list.Count == 0) return;
                keptPort = port; stillFor = 0;
                Plugin.Log?.LogInfo("Trader reputation: the player's ship comes into " + Port.ports[port].GetPortName() + "'s harbour (" + speed.ToString("F1") + " m/s): berths " + string.Join(", ", list.Select(b => b.Number.ToString()).ToArray()) + " kept from its 7-10 traders.");
            }
            if (keptPort != port) return;
            if (speed < Rules.StillUnder) stillFor += dt; else if (speed >= Rules.ComingIn) stillFor = 0;
            float wait = TestKeptStill >= 0 ? TestKeptStill : (float)Rules.KeptStill;
            if (stillFor >= wait) { keptPort = -1; doneThisVisit = true; Plugin.Log?.LogInfo("Trader reputation: the player's ship has lain still " + wait + " s in port " + port + "'s harbour: its berths by the office are free again."); }
        }

        internal static void Tick()
        {
            if (!Settings.VisibleTradersEnabled || Clock.Now < nextTick) return;
            float dt = lastTick > 0 ? Mathf.Clamp(Clock.Now - lastTick, 0f, 2f) : 0f; lastTick = Clock.Now; nextTick = Clock.Now + .25f;
            if (!FloatingOriginManager.instance || !Refs.observerMirror || !LaneMap.Loaded) return;
            TraderContacts.PlayerHulls();
            Kept(dt);
            Greet();
        }
        private static readonly List<KeyValuePair<VisibleTraders.Visual, double>> mid = new List<KeyValuePair<VisibleTraders.Visual, double>>();
        private static void Greet()
        {
            var aboard = TraderContacts.Aboard; if (aboard == null) return;
            mid.Clear();
            foreach (var v in VisibleTraders.Shown)
            {
                if (v.Copy == null || !v.Copy.Go) continue;
                double gap = Gap(aboard, BoxOf(v));
                if (gap > Rules.GreetAgain) v.Rep.Greeted = false;
                if (v.Rep.Greeted || gap > Rules.GreetWithin || v.Copy.Bubble && v.Copy.BubbleGone == 0) continue;
                if (v.Rep.Band >= 2 || TraderBubble.KindFor(v, TraderBubble.KindGreet) == TraderBubble.KindFleetGreet) { TraderBubble.Say(v, TraderBubble.KindClose); v.Rep.Greeted = true; }
                else if (v.Rep.Band == 1) mid.Add(new KeyValuePair<VisibleTraders.Visual, double>(v, gap));
            }
            if (mid.Count == 0) return;
            int showing = VisibleTraders.Shown.Count(x => x.Copy != null && x.Copy.Bubble && x.Copy.BubbleGone == 0 && x.Copy.BubbleKind == TraderBubble.KindGreet);
            foreach (var kv in mid.OrderBy(k => k.Value).Take(Math.Max(0, Rules.GreetMost - showing))) { TraderBubble.Say(kv.Key, TraderBubble.KindGreet); kv.Key.Rep.Greeted = true; }
        }
    }
}
