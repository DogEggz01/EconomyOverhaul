using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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

        public const int PlankLooks = 24, PlankLengthCodes = 37, PlankWidthCodes = 15, PlankMinWidthSteps = -2, PlankMaxWidthSteps = 12, PlankGridSizes = 20;
        public const float PlankLength0 = .872f, PlankWidth0 = .152f, PlankThickness = .045f, PlankMass0 = 5;
        public const int PlankBundleCount = 8;
        public const float PlankBundleMass = PlankBundleCount * PlankMass0;
        public const float FloatPerLb = 1.25f, SurfaceFloat = 2.15f;
        public const float PlankMinLength = .5f, PlankMaxLength = 4, PlankLengthStep = .1f, PlankWidthStep = .25f, PlankGridStep = .05f;
        public const int PlankMaxThickSteps = PlankGridSizes, PlankGridCodes = PlankGridSizes + 1, PlankCodeSpan = PlankLooks * PlankLengthCodes * PlankWidthCodes * 2;
        public struct PlankShape { public int look, length, width, grid, thick; public bool end; }
        public static bool PlankTable(bool sold, bool nailed, bool placement, bool wallItemHeld) => sold && nailed && placement && !wallItemHeld;
        public static float PlankCode(PlankShape s)
        {
            int grid = Clamp(s.grid, 0, PlankGridSizes), field = grid > 0 ? 0 : (Clamp(s.width, PlankMinWidthSteps, PlankMaxWidthSteps) + PlankWidthCodes) % PlankWidthCodes;
            return Clamp(s.look, 0, PlankLooks - 1) + PlankLooks * (Clamp(s.length, 0, PlankLengthCodes - 1) + PlankLengthCodes * (field + PlankWidthCodes * (s.end ? 1 : 0)))
                + (float)PlankCodeSpan * (Clamp(s.thick, 0, PlankMaxThickSteps) + PlankGridCodes * grid);
        }
        public const int PlankTopCode = PlankCodeSpan * PlankGridCodes * PlankGridCodes - 1;
        public static PlankShape PlankDecode(double health)
        {
            if (double.IsNaN(health) || double.IsInfinity(health) || health < 0 || health > PlankTopCode) return default;
            int c = (int)Math.Round(health), look = c % PlankLooks; c /= PlankLooks;
            int length = c % PlankLengthCodes; c /= PlankLengthCodes;
            int width = c % PlankWidthCodes; c /= PlankWidthCodes;
            int top = c / 2, grid = top / PlankGridCodes;
            return new PlankShape { look = look, length = length, width = grid > 0 ? 0 : width <= PlankMaxWidthSteps ? width : width - PlankWidthCodes, grid = grid, end = c % 2 == 1, thick = top % PlankGridCodes };
        }
        private static int Clamp(int x, int lo, int hi) => x < lo ? lo : x > hi ? hi : x;
        public static float PlankLength(int code) => code <= 0 || code >= PlankLengthCodes ? PlankLength0 : (float)Math.Round(PlankMinLength + (code - 1) * PlankLengthStep, 1);
        public static int PlankLengthStepped(int code, int step)
        {
            if (step == 0) return code;
            if (code <= 0 || code >= PlankLengthCodes) { double to = step > 0 ? Math.Ceiling(PlankLength0 * 10 + 1e-6) / 10 : Math.Floor(PlankLength0 * 10 - 1e-6) / 10; return (int)Math.Round((to - PlankMinLength) / PlankLengthStep) + 1; }
            return Clamp(code + step, 1, PlankLengthCodes - 1);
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
        public static float PlankMass(PlankShape s) => PlankMass0 * PlankLength(s.length) * PlankWidth(s) / (PlankLength0 * PlankWidth0) * PlankThickScale(s.thick);
        public static bool PlankPlain(PlankShape s) => s.length == 0 && s.width == 0 && s.grid == 0 && s.thick == 0 && !s.end;
        public static string WeightText(float lb) => ", " + (lb < 99.95f ? lb.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : Math.Round(lb).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)) + " lb";
        public static float RestLift(float side, float up, float halfSide, float halfUp, bool round) =>
            round ? halfSide * (float)Math.Sqrt(side * side + up * up) : halfSide * Math.Abs(side) + halfUp * Math.Abs(up);

        public const float PoleMin = .2f, PoleMax = 8, PoleStep = .1f, PoleShopLength = 2, PoleLbPerMetre = 2;
        public const float PolePush = 1.25f;
        public const float PoleFender = 1.908f;
        public const double PoleStrip = 3.4;
        public static double PoleGrain(double d) => Mirrored(d, PoleStrip);
        public static double Mirrored(double d, double strip) { double period = 2 * strip, m = (d % period + period) % period; return m <= strip ? m : period - m; }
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

        public static List<(string key, string what)> RodHintLines(bool pole, bool endMode, bool sizeFixed, string brace, string length = "Q/E", string width = "O/L", string thick = "I/K")
        {
            var lines = new List<(string, string)>();
            if (pole || endMode)
            {
                if (!sizeFixed) lines.AddRange(RodSizeLines(pole, length, width, thick));
                lines.Add((brace, pole ? "brace" : "repair mode"));
            }
            else lines.Add((brace, "placement mode"));
            return lines;
        }
        public static List<(string key, string what)> RodSizeLines(bool pole, string length = "Q/E", string width = "O/L", string thick = "I/K")
        {
            var lines = new List<(string, string)> { (length, "length"), (width, pole ? "diameter" : "width") };
            if (!pole) lines.Add((thick, "thickness"));
            return lines;
        }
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
        internal static class WoodPallets
        {
            internal static bool IsPallet(ShipItem item) => WoodPalletsShared.IsPallet(item);
        }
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
                var bundle = Template(dir[LumberIndex], holder.transform, "640 wood plank bundle", bundleMesh, wood, BundleIndex, "wood plank bundle", 375, Rules.PlankBundleMass, true);
                UnityEngine.Object.DestroyImmediate(bundle.GetComponent<Good>());
                var plank = Template(dir[PaintingIndex], holder.transform, "641 wood plank", looks[0], wood, PlankIndex, "wood plank", 46, Rules.PlankMass0, false);
                var plankItem = plank.GetComponent<ShipItem>(); plankItem.health = 0; plankItem.amount = 0;
                var rootLook = plank.GetComponent<MeshRenderer>();
                var held = new GameObject(WoodPoles.HeldLookName); held.transform.SetParent(plank.transform, false); held.SetActive(false);
                held.AddComponent<MeshFilter>().sharedMesh = looks[0];
                var heldRenderer = held.AddComponent<MeshRenderer>(); heldRenderer.sharedMaterials = rootLook.sharedMaterials;
                heldRenderer.shadowCastingMode = rootLook.shadowCastingMode; heldRenderer.receiveShadows = rootLook.receiveShadows;
                plank.AddComponent<PlankMark>();
                if (dir.Length <= PlankIndex) { var resized = new GameObject[PlankIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[BundleIndex] = bundle; dir[PlankIndex] = plank; BundleTemplate = bundle; PlankTemplate = plank; PlankMeshes = looks.ToArray();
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
        internal static float Length(ShipItem plank) => Rules.PlankLength(Shape(plank).length);
        internal static float Width(ShipItem plank) => Rules.PlankWidth(Shape(plank));
        internal static float Thick(ShipItem plank) => Rules.PlankThick(Shape(plank).thick);
        internal static string SizeText(ShipItem plank) =>
            Length(plank).ToString(Shape(plank).length == 0 ? "F2" : "F1", CultureInfo.InvariantCulture) + " m x " + Width(plank).ToString("F2", CultureInfo.InvariantCulture) + " m"
            + (Shape(plank).thick > 0 ? " x " + Thick(plank).ToString("F2", CultureInfo.InvariantCulture) + " m" : "");
        internal static void SetLook(ShipItem plank, int look) { var s = Shape(plank); s.look = look >= 0 && look < Looks ? look : 0; SetShape(plank, s); }
        internal static void SetShape(ShipItem plank, Rules.PlankShape s) { if (!plank) return; plank.health = Rules.PlankCode(s); ApplyLook(plank); }
        internal static void ApplyLook(ShipItem plank)
        {
            if (!plank || PlankMeshes == null) return;
            var s = Shape(plank); var mesh = Rules.PlankPlain(s) ? PlankMeshes[s.look] : MadeMesh(s);
            var filter = plank.GetComponent<MeshFilter>(); if (filter) filter.sharedMesh = mesh;
            var held = plank.transform.Find(WoodPoles.HeldLookName); if (held) { held.GetComponent<MeshFilter>().sharedMesh = mesh; WoodPoles.HeldPose(held, Length(plank), WoodPoles.Lean(plank)); }
            var box = plank.GetComponent<BoxCollider>(); if (box) { box.size = mesh.bounds.size; box.center = mesh.bounds.center; }
            var body = plank.itemRigidbodyC; var copy = body ? PoleBrace.boxCol(body) : null;
            if (copy) { copy.size = mesh.bounds.size; copy.center = mesh.bounds.center; }
            plank.mass = Rules.PlankMass(s); Float(plank);
            if (body && body.GetBody()) body.UpdateMass();
        }
        private static readonly Dictionary<float, Mesh> made = new Dictionary<float, Mesh>();
        internal static Mesh MadeMesh(Rules.PlankShape s)
        {
            float key = Rules.PlankCode(s);
            if (made.TryGetValue(key, out var cached) && cached) return cached;
            var map = MapOf(s.look);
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
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return made[key] = m;
        }
        internal sealed class WoodMap
        {
            internal Vector2 centre, start; internal Vector2 u, v;
            internal float u0, v0;
            internal Vector2 Uv(float along, float across) { float x = start.x + along, y = start.y + across; return new Vector2(u.x * x + u.y * y + u0, v.x * x + v.y * y + v0); }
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
            foreach (var plank in Live) if (plank) plank.allowPlacingItems = Rules.PlankTable(plank.sold, plank.nailed, Shape(plank).end, wall);
        }
        internal static string PlacementNotice => "Placement mode (" + RodKeys.LengthPair(false) + " length, " + RodKeys.WidthPair(false) + " width, " + RodKeys.ThickPair() + " thickness)";
        internal const string RepairNotice = "Repair mode";
        internal static void SwitchMode(ShipItem plank)
        {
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
            if (boat) try { embark = Fields.Get<Collider>(item, "currentBoatCollider"); } catch (MissingFieldException) { }
            var holder = item.transform.parent ? item.transform.parent : FloatingOriginManager.instance ? FloatingOriginManager.instance.transform : null;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.crateSealBreak, 1f, 1f);
            Retire(item);
            var planks = new List<ShipItem>(layout.Count); var onBoat = new List<Pose>(layout.Count);
            foreach (var entry in layout)
            {
                var o = UnityEngine.Object.Instantiate(poles ? WoodPoles.Template : PlankTemplate, entry.Key.position, entry.Key.rotation, holder);
                var plank = o.GetComponent<ShipItem>(); plank.sold = true; plank.amount = 0; if (poles) WoodPoles.SetLength(plank, Rules.PoleShopLength); else SetLook(plank, entry.Value);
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
        private static readonly MethodInfo enterBoat = AccessTools.Method(typeof(ShipItem), "EnterBoat");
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
                        try { enterBoat.Invoke(plank, new object[] { embark }); }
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
    [HarmonyPatch(typeof(ShipItemHammer), "OnAltHeld", new Type[0])] internal static class PlankHammerHeldPatch { static bool Prefix(ShipItemHammer __instance) => WoodPlanks.HammerHeld(__instance); }
    internal static class PlankPickupPatch
    { internal static void Postfix(ShipItem __instance) { if (WoodPlanks.IsPlank(__instance)) __instance.amount = 0; } }
    internal static class PlankLoadPatch
    { internal static void Postfix(SaveablePrefab __instance) { var item = __instance.GetComponent<ShipItem>(); if (WoodPlanks.IsPlank(item)) WoodPlanks.ApplyLook(item); else if (WoodPoles.IsPole(item)) WoodPoles.ApplyLength(item); else if (WoodPallets.IsHalf(item)) WoodPallets.ApplyHalf(item); } }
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
        private static readonly Action<LookUI> hideIcons = AccessTools.MethodDelegate<Action<LookUI>>(AccessTools.Method(typeof(LookUI), "HideIcons")),
            showL = AccessTools.MethodDelegate<Action<LookUI>>(AccessTools.Method(typeof(LookUI), "ShowLicon")),
            showR = AccessTools.MethodDelegate<Action<LookUI>>(AccessTools.Method(typeof(LookUI), "ShowRicon"));
        private static class LookPointer
        {
            internal static readonly AccessTools.FieldRef<LookUI, GoPointer> Of = AccessTools.FieldRefAccess<LookUI, GoPointer>("pointer");
            static LookPointer() { }
        }
        internal static void Postfix(LookUI __instance, GoPointerButton button, TextMesh ___controlsText, TextMesh ___hintText)
        {
            if (!(button is ShipItem item) || !WoodPlanks.Registered) return;
            if (WoodPlanks.IsPlank(item) && WoodPlanks.HullHint(item) != null)
            {
                ___controlsText.text = ""; ___hintText.text = "";
                hideIcons(__instance);
                return;
            }
            var pointer = LookPointer.Of(__instance);
            if (global::Settings.controlsTextEnabled && pointer && PalletCut.Hatchet(pointer.GetHeldItem() as ShipItem) && PalletCut.Cuttable(item) && PalletCut.BlockReason(item) == null)
            {
                hideIcons(__instance); showR(__instance);
                ___controlsText.text = "\ncut";
                return;
            }
            if (global::Settings.controlsTextEnabled && WoodPlanks.Unbundleable(item) && pointer && !pointer.GetHeldItem() && WoodPlanks.BlockReason(item) == null)
            {
                showL(__instance); showR(__instance);
                ___controlsText.text = item.nailed ? "\nunbundle" : "pick up\nunbundle";
            }
        }
    }

    internal static class WoodPoles
    {
        internal const int PoleIndex = 643, BundleIndex = 644;
        internal const float Thickness = .08f;
        private const int Sides = 8;
        private const float UvPerMetre = .0925f, U0 = .7645f, UWidth = .0120f, V0 = .26f;
        internal static GameObject Template, BundleTemplate;
        internal static bool Registered => Template;
        internal static readonly HashSet<ShipItem> Live = new HashSet<ShipItem>();
        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        internal static bool IsPole(ShipItem item) => Registered && WoodPlanks.Index(item) == PoleIndex;
        internal static bool IsBundle(ShipItem item) => BundleTemplate && WoodPlanks.Index(item) == BundleIndex;
        internal static float Length(ShipItem pole) => Rules.PoleLengthOf(pole.health);
        internal static int DiameterSteps(ShipItem pole) => Rules.PoleDiameterSteps(pole.health);
        internal static float Diameter(ShipItem pole) => Thickness * Rules.PoleDiameterScale(DiameterSteps(pole));
        internal static string SizeText(ShipItem pole) => Format(Length(pole)) + (DiameterSteps(pole) > 0 ? " x " + (Diameter(pole) * 100).ToString("F1", CultureInfo.InvariantCulture) + " cm" : "");
        internal static bool IsRod(ShipItem item) => IsPole(item) || WoodPlanks.EndMode(item);
        internal static float RodLength(ShipItem item) => IsPole(item) ? Length(item) : WoodPlanks.Length(item);
        internal static bool ShowsHeldLook(ShipItem item) => item && item.held && IsRod(item);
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
                    "wood pole", Rules.PoleValue, Rules.PoleMass(Rules.PoleShopLength), false);
                var item = o.GetComponent<ShipItem>(); item.wallAttachment = true; item.health = Rules.PoleShopLength; item.amount = 0;
                var rootLook = o.GetComponent<MeshRenderer>();
                var held = new GameObject(HeldLookName); held.transform.SetParent(o.transform, false); held.SetActive(false);
                held.AddComponent<MeshFilter>().sharedMesh = Mesh(Rules.PoleShopLength);
                var heldRenderer = held.AddComponent<MeshRenderer>(); heldRenderer.sharedMaterials = rootLook.sharedMaterials;
                heldRenderer.shadowCastingMode = rootLook.shadowCastingMode; heldRenderer.receiveShadows = rootLook.receiveShadows;
                HeldPose(held.transform, Rules.PoleShopLength); o.AddComponent<PoleHeldLook>();
                if (dir.Length <= BundleIndex) { var resized = new GameObject[BundleIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[PoleIndex] = o; Template = o;
                Plugin.Log?.LogInfo("Registered wood pole (643).");
                if (dir[BundleIndex]) Plugin.Log?.LogError("Prefab slot 644 is used by another mod; wood pole bundles are disabled (no poles in shops).");
                else
                {
                    var bundle = WoodPlanks.Template(dir[WoodPlanks.PaintingIndex], holder.transform, "644 wood pole bundle", BundleMesh(), wood, BundleIndex,
                        "wood pole bundle", Rules.PoleBundleValue, Rules.PoleBundleMass, true);
                    var bundled = bundle.GetComponent<ShipItem>(); bundled.wallAttachment = false; bundled.amount = 0;
                    dir[BundleIndex] = bundle; BundleTemplate = bundle;
                    Plugin.Log?.LogInfo("Registered wood pole bundle (644).");
                }
            }
            catch (Exception e) { Template = null; Plugin.Log?.LogError("Wood pole registration failed; wood poles are disabled. " + e); }
        }

        internal static Mesh Mesh(float metres, int steps = 0)
        {
            int tenths = Rules.PoleTenths(metres); steps = Mathf.Clamp(steps, 0, Rules.PoleMaxDiameterSteps); int key = tenths + 1000 * steps;
            if (meshes.TryGetValue(key, out var cached) && cached) return cached;
            float length = tenths / 10f, r = Thickness * Rules.PoleDiameterScale(steps) / 2;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var rings = new List<float> { 0 };
            for (double d = Rules.PoleStrip; d < length - .001; d += Rules.PoleStrip) rings.Add((float)d);
            rings.Add(length);
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * 2 * Mathf.PI / Sides; var out_ = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                float u = U0 + UWidth * (1 - Mathf.Abs(2f * i / Sides - 1));
                foreach (var d in rings) { v.Add(out_ * r + Vector3.back * d); n.Add(out_); uv.Add(new Vector2(u, V0 + (float)Rules.PoleGrain(d) * UvPerMetre)); }
            }
            int k = rings.Count;
            for (int i = 0; i < Sides; i++) for (int j = 0; j < k - 1; j++) { int p = i * k + j, q = p + k; t.AddRange(new[] { p, p + 1, q, q, p + 1, q + 1 }); }
            foreach (var (z, normal) in new[] { (0f, Vector3.forward), (-length, Vector3.back) })
            {
                int centre = v.Count; v.Add(new Vector3(0, 0, z)); n.Add(normal); uv.Add(new Vector2(U0 + UWidth / 2, V0 + r * UvPerMetre));
                for (int i = 0; i < Sides; i++)
                {
                    float a = i * 2 * Mathf.PI / Sides;
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); n.Add(normal);
                    uv.Add(new Vector2(U0 + (Mathf.Cos(a) + 1) / 2 * UWidth, V0 + (Mathf.Sin(a) + 1) * r * UvPerMetre));
                }
                for (int i = 0; i < Sides; i++)
                {
                    int a = centre + 1 + i, b = centre + 1 + (i + 1) % Sides;
                    if (z == 0) t.AddRange(new[] { centre, a, b }); else t.AddRange(new[] { centre, b, a });
                }
            }
            var m = new Mesh { name = "wood pole " + Format(length) + (steps > 0 ? " x" + Rules.PoleDiameterScale(steps).ToString("F1", CultureInfo.InvariantCulture) : "") };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            meshes[key] = m;
            return m;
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
                foreach (var (z, normal) in new[] { (z0, Vector3.forward), (z1, Vector3.back) })
                {
                    int centre = v.Count; v.Add((Vector3)at + Vector3.forward * z); n.Add(normal); uv.Add(new Vector2(U0 + UWidth / 2, V0 + r * UvPerMetre));
                    for (int i = 0; i < Sides; i++)
                    {
                        float a = i * 2 * Mathf.PI / Sides;
                        v.Add((Vector3)at + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z)); n.Add(normal);
                        uv.Add(new Vector2(U0 + (Mathf.Cos(a) + 1) / 2 * UWidth, V0 + (Mathf.Sin(a) + 1) * r * UvPerMetre));
                    }
                    for (int i = 0; i < Sides; i++)
                    {
                        int a = centre + 1 + i, b = centre + 1 + (i + 1) % Sides;
                        if (normal == Vector3.forward) t.AddRange(new[] { centre, a, b }); else t.AddRange(new[] { centre, b, a });
                    }
                }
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
            float length = Rules.PoleLength(metres); steps = Mathf.Clamp(steps, 0, Rules.PoleMaxDiameterSteps); pole.health = Rules.PoleCode(length, steps);
            var mesh = Mesh(length, steps);
            var filter = pole.GetComponent<MeshFilter>(); if (filter) filter.sharedMesh = mesh;
            var held = pole.transform.Find(HeldLookName); if (held) { held.GetComponent<MeshFilter>().sharedMesh = mesh; HeldPose(held, length, Lean(pole)); }
            var box = pole.GetComponent<BoxCollider>(); if (box) { box.size = mesh.bounds.size; box.center = mesh.bounds.center; }
            var body = pole.itemRigidbodyC; var copy = body ? Fields.Get<BoxCollider>(body, "boxCol") : null;
            if (copy) { copy.size = mesh.bounds.size; copy.center = mesh.bounds.center; }
            pole.mass = Rules.PoleMass(length, steps); WoodPlanks.Float(pole);
            if (body && body.GetBody()) body.UpdateMass();
        }
        internal static void ApplyLength(ShipItem pole) => SetShape(pole, Length(pole), DiameterSteps(pole));

        internal const string HeldLookName = "wood pole held look";
        private static readonly Vector3 HeldAxis = new Vector3(0, Mathf.Cos(15 * Mathf.Deg2Rad), Mathf.Sin(15 * Mathf.Deg2Rad));
        internal static void HeldLocal(float length, float lean, out Vector3 at, out Quaternion turn)
        {
            var roll = Quaternion.AngleAxis(-lean, Vector3.forward);
            turn = roll * Quaternion.FromToRotation(Vector3.back, HeldAxis); at = Vector3.right * .3f + roll * (-HeldAxis * (length / 3));
        }
        internal static void HeldPose(Transform look, float length, float lean = 0)
        { HeldLocal(length, lean, out var at, out var turn); look.localRotation = turn; look.localPosition = at; look.localScale = Vector3.one; }

        internal const float MaxLean = 90, DegreesPerInput = 1.2f;
        private static ShipItem leanPole; private static float lean; private static char changed;
        internal static float Lean(ShipItem pole) => pole && pole == leanPole ? lean : 0;
        internal const float NoTiltLimit = 180;
        internal static float TiltLimit(ShipItem pole) => pole && PoleBrace.Braced == pole ? PoleBrace.MaxTilt : DeftHands.Installed ? NoTiltLimit : MaxLean;
        internal static float Tilt(ShipItem pole) => pole ? Mathf.Clamp(Mathf.DeltaAngle(0, pole.heldRotationOffset), -TiltLimit(pole), TiltLimit(pole)) : 0;
        internal static void ResetLean(ShipItem pole)
        {
            if (!pole) return;
            if (pole == leanPole) { lean = 0; changed = default; }
            pole.heldRotationOffset = 0;
            var look = pole.transform.Find(HeldLookName); if (look) HeldPose(look, RodLength(pole));
        }
        private static void Own(ShipItem pole) { if (pole != leanPole) { leanPole = pole; lean = 0; changed = default; } }
        internal static bool Scroll(PickupableItem item, float input)
        {
            var pole = item as ShipItem;
            if (!IsRod(pole) || !pole.sold || !pole.held) return true;
            Own(pole); changed = 't';
            float limit = TiltLimit(pole), tilt = Tilt(pole) + input * DegreesPerInput;
            pole.heldRotationOffset = limit >= NoTiltLimit ? Mathf.DeltaAngle(0, tilt) : Mathf.Clamp(tilt, -limit, limit);
            return false;
        }
        internal static bool KeepScroll;
        private static int leanFrame = -1;
        internal static Func<bool> TestLeanKey;
        internal static float TestWheel;
        internal static void LeanScroll(GoPointer pointer)
        {
            KeepScroll = false; float test = TestWheel; TestWheel = 0;
            var pole = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (!IsRod(pole) || !pole.sold || !(TestLeanKey?.Invoke() ?? GameInput.GetKey(InputName.RotateH))) return;
            float input = test != 0 ? test : GameInput.GetScrollAxis() * 25;
            if (input == 0) return;
            KeepScroll = true;
            if (PoleBrace.Braced == pole) return;
            Own(pole); changed = 'l'; leanFrame = Time.frameCount;
            lean = LeanLimit >= NoTiltLimit ? Mathf.DeltaAngle(0, lean + input * DegreesPerInput) : Mathf.Clamp(lean + input * DegreesPerInput, -MaxLean, MaxLean);
            var look = pole.transform.Find(HeldLookName); if (look) HeldPose(look, RodLength(pole), lean);
        }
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
            return ", " + (kind == 't' ? "tilt " : "lean ") + (v > 0 ? "+" : "") + v + (degreeSign ? "\u00B0" : " deg");
        }
        internal static bool Angle(ShipItem pole, out char kind, out int v)
        {
            kind = default; v = 0;
            if (!pole || pole != leanPole || changed == default) return false;
            kind = changed; v = Mathf.RoundToInt(changed == 't' ? Tilt(pole) : lean);
            return true;
        }
        internal static Quaternion Tipped(Vector3 normal, Quaternion straight, float tilt, float lean, Vector3 right)
        {
            if (Mathf.Abs(tilt) < .01f && Mathf.Abs(lean) < .01f) return straight;
            Vector3 side;
            if (Mathf.Abs(normal.y) > .8f) side = Vector3.ProjectOnPlane(right, normal);
            else { side = Vector3.Cross(Vector3.up, normal); if (Vector3.Dot(side, right) < 0) side = -side; }
            if (side.sqrMagnitude < 1e-6f) return straight;
            var frame = Quaternion.LookRotation(Vector3.Cross(side.normalized, normal), normal);
            return frame * Quaternion.Euler(tilt, 0, 0) * Quaternion.AngleAxis(-lean, Vector3.forward) * Quaternion.Inverse(frame) * straight;
        }
        internal static float RestLift(ShipItem rod, Quaternion turn, Vector3 normal)
        {
            if (!IsRod(rod)) return 0;
            float side = Vector3.Dot(turn * Vector3.right, normal), up = Vector3.Dot(turn * Vector3.up, normal);
            return IsPole(rod) ? Rules.RestLift(side, up, Diameter(rod) / 2, Diameter(rod) / 2, true) : Rules.RestLift(side, up, WoodPlanks.Width(rod) / 2, WoodPlanks.Thick(rod) / 2, false);
        }
        private static readonly MethodInfo setUpTargeter = AccessTools.Method(typeof(ShipItem), "SetUpTargeter");
        private static class TargeterCall { internal static readonly Action<ShipItem, Vector3, Quaternion, Mesh> Run = setUpTargeter == null ? null : AccessTools.MethodDelegate<Action<ShipItem, Vector3, Quaternion, Mesh>>(setUpTargeter); }
        internal static void LeanOnWall(ShipItem held)
        {
            float l = SeenLean(held), t = Tilt(held);
            if (Mathf.Abs(l) < .01f && Mathf.Abs(t) < .01f || !IsRod(held) || !held.held || !held.itemRigidbodyC || AimedPole && aimedBy == held && aimedFrame == Time.frameCount) return;
            var copy = held.itemRigidbodyC.transform;
            var toCopy = copy.rotation * Quaternion.Inverse(held.transform.rotation);
            if (Mathf.Abs(t) >= .01f && !Untilted(held, copy, toCopy)) return;
            if (!inRangeOfWall(held)) return;
            var straight = attachRot(held); var normal = straight * Vector3.back;
            attachRot(held) = Tipped(normal, straight, t, l, toCopy * held.held.transform.right);
            attachPos(held) += normal * RestLift(held, attachRot(held), normal);
            SeeRest(held, normal);
            try { TargeterCall.Run(held, attachPos(held), attachRot(held), held.GetComponent<MeshFilter>().sharedMesh); }
            catch (Exception e) { Plugin.Log?.LogWarning("The tilted pole's ghost could not be drawn: " + (e.InnerException ?? e).Message); }
        }
        private static readonly AccessTools.FieldRef<GoPointerTargeter, bool> targeterActive = AccessTools.FieldRefAccess<GoPointerTargeter, bool>("targeterActive");
        private static bool Untilted(ShipItem held, Transform copy, Quaternion toCopy)
        {
            float offset = Mathf.DeltaAngle(0, held.heldRotationOffset); var side = held.held.transform.right;
            var forward = Quaternion.AngleAxis(-offset, toCopy * side) * copy.forward;
            if (Physics.Raycast(new Ray(copy.position, forward), out var hit, 1.3f) && hit.distance >= .1f)
            {
                attachPos(held) = hit.point;
                attachRot(held) = Quaternion.LookRotation(-hit.normal, hit.normal.y > .8f ? Quaternion.AngleAxis(-offset, side) * held.transform.up : Vector3.up);
                inRangeOfWall(held) = true; return true;
            }
            inRangeOfWall(held) = false;
            var targeter = held.held.GetTargeter(); if (targeter) targeterActive(targeter) = false;
            return false;
        }

        private static bool repeating; private static float repeatAt;
        internal const float TapSeconds = .4f;
        private static bool qHeld, qBraced, qRepeated; private static int qDownFrame; private static float qRepeatAt;
        internal static Func<bool> TestQKey;
        private static bool testQWas;
        private static readonly AccessTools.FieldRef<ShipItem, bool> inRangeOfWall = AccessTools.FieldRefAccess<ShipItem, bool>("inRangeOfWall");
        private static readonly AccessTools.FieldRef<ShipItem, Vector3> attachPos = AccessTools.FieldRefAccess<ShipItem, Vector3>("attachPos");
        private static readonly AccessTools.FieldRef<ShipItem, Quaternion> attachRot = AccessTools.FieldRefAccess<ShipItem, Quaternion>("attachRot");

        internal const float AttachReach = 2.55f;
        internal static ShipItem AimedPole;
        internal static Pose AimedAt;
        private static ShipItem aimedBy; private static int aimedFrame; private static Transform aimedShip; private static Pose aimedLocal;
        private static readonly MethodInfo enterBoat = AccessTools.Method(typeof(ShipItem), "EnterBoat");
        private static RaycastHit[] aimHits = new RaycastHit[32];
        private static void Consider(ShipItem pole, ShipItem held, Ray eye, ref ShipItem target, ref float near, ref Vector3 normal)
        {
            if (!pole || pole == held || !pole.sold || !pole.nailed || PoleCarry.Riding(pole)) return;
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
            if (!ReferenceEquals(AimedPole, null)) AimedPole = null; if (aimedBy == held) aimedBy = null;
            if (!held.held) return;
            ShipItem target = null; float near = AttachReach; Vector3 normal = default;
            foreach (var pole in Live) Consider(pole, held, eye, ref target, ref near, ref normal);
            foreach (var pole in WoodPlanks.Live) Consider(pole, held, eye, ref target, ref near, ref normal);
            if (!target) return;
            int hits = Physics.RaycastNonAlloc(eye, aimHits, near - .05f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == aimHits.Length) { aimHits = Physics.RaycastAll(eye, near - .05f, ~0, QueryTriggerInteraction.Ignore); hits = aimHits.Length; }
            for (int i = 0; i < hits; i++)
            {
                var h = aimHits[i]; var c = h.collider;
                if (h.distance < .1f || c.transform.IsChildOf(held.transform) || held.itemRigidbodyC && c.transform.IsChildOf(held.itemRigidbodyC.transform) || c.GetComponentInParent<ItemRigidbody>() || c.GetComponentInParent<ShipItem>()) continue;
                return;
            }
            var at = eye.GetPoint(near);
            var turn = Mathf.Abs(normal.y) > .8f ? Quaternion.LookRotation(-normal, held.transform.up) : Quaternion.LookRotation(-normal, Vector3.up);
            if (IsRod(held)) { turn = Tipped(normal, turn, Tilt(held), SeenLean(held), held.held.transform.right); at += normal * RestLift(held, turn, normal); SeeRest(held, normal); }
            inRangeOfWall(held) = true; attachPos(held) = at; attachRot(held) = turn; AimedPole = target; AimedAt = new Pose(at, turn);
            held.held.GetTargeter().DisplayTargeter(at, turn, held.GetComponent<MeshFilter>().sharedMesh);
            aimedBy = held; aimedFrame = Time.frameCount; aimedShip = target.currentActualBoat;
            if (aimedShip) aimedLocal = new Pose(aimedShip.InverseTransformPoint(at), Quaternion.Inverse(aimedShip.rotation) * turn);
        }
        internal static void OnPoleDrop(ShipItem pole)
        {
            if (pole != aimedBy || aimedFrame != Time.frameCount || !aimedShip || !pole.itemRigidbodyC) return;
            var ship = aimedShip; aimedBy = null;
            if (pole.currentActualBoat != ship)
            {
                var embark = WaterEntry.Tarps.Link(ship)?.GetComponent<Collider>();
                if (embark) try { enterBoat.Invoke(pole, new object[] { embark }); } catch (Exception e) { Plugin.Log?.LogWarning("A wood pole could not board the ship: " + (e.InnerException ?? e).Message); }
            }
            if (pole.currentActualBoat != ship) return;
            pole.transform.SetPositionAndRotation(ship.TransformPoint(aimedLocal.position), ship.rotation * aimedLocal.rotation);
#pragma warning disable SW052
            pole.itemRigidbodyC.ForceRigidbodyToWalkCol(); pole.itemRigidbodyC.attached = true;
#pragma warning restore SW052
        }

        private static readonly AccessTools.FieldRef<PickupableItemCollisionChecker, ShipItem> checkerItem = AccessTools.FieldRefAccess<PickupableItemCollisionChecker, ShipItem>("item");
        internal static bool AttachesAnyway(ShipItem item) => item && item.held && item.sold && (IsPole(item) || WoodPlanks.IsPlank(item)) && PoleBrace.Braced != item && inRangeOfWall(item);
        internal static void UnblockedLook(PickupableItemCollisionChecker checker)
        {
            if (checker.collisions <= 0) return;
            var item = checkerItem(checker); if (AttachesAnyway(item)) item.enableRedOutline = false;
        }
        internal static void UnblockedDrop(GoPointer pointer)
        {
            var item = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (AttachesAnyway(item) && item.colChecker) item.colChecker.allowObstructedDropping = true;
        }

        internal static string PickupNotice(ShipItem pole) => "Wood pole " + SizeText(pole) + (PoleCarry.Carries(pole) ? " (things on it: size fixed)" : " (" + RodKeys.LengthPair(true) + ": length, " + RodKeys.WidthPair(true) + ": diameter)");
        internal static void Keys(GoPointer pointer)
        {
            var held = pointer ? pointer.GetHeldItem() as ShipItem : null;
            PoleBrace.Keys(pointer, held);
            WoodPlanks.ModeKey(pointer, held);
            if (!GameState.playing || !IsRod(held) || !held.sold || held.nailed)
            {
                repeating = false; qHeld = false;
                if (!PointedKeys(pointer)) { widthRepeating = 0; thickRepeating = 0; lengthRepeating = 0; }
                return;
            }
            bool pole = IsPole(held);
            WidthKeys(held);
            if (WoodPlanks.IsPlank(held)) PlankThickKeys(held);
            int step = 0; float now = Time.unscaledTime;
            var shorter = RodKeys.Shorter(pole); var longer = RodKeys.Longer(pole);
            if (RodKeys.Down(shorter)) { step = -1; repeating = true; repeatAt = now + .4f; }
            else if (repeating && RodKeys.Held(shorter) && now >= repeatAt) { step = -1; repeatAt = now + .08f; }
            if (repeating && !RodKeys.Held(shorter)) repeating = false;
            bool q, qDown;
            if (TestQKey != null) { q = TestQKey(); qDown = q && !testQWas; testQWas = q; }
            else { q = RodKeys.Held(longer); qDown = RodKeys.Down(longer); testQWas = false; }
            if (qDown)
            {
                qHeld = true; qDownFrame = Time.frameCount; qBraced = PoleBrace.Braced == held; qRepeated = false; qRepeatAt = now + TapSeconds;
                if (qBraced) step = 1;
            }
            else if (qHeld && q && now >= qRepeatAt && (qBraced || leanFrame < qDownFrame)) { step = 1; qRepeated = true; qRepeatAt = now + .08f; }
            if (qHeld && !q) { if (!qBraced && !qRepeated && leanFrame < qDownFrame) step = 1; qHeld = false; }
            if (step == 0) return;
            if (PoleCarry.Carries(held)) { Notice.Show(IsPole(held) ? PoleCarry.LengthFixed : PoleCarry.PlankFixed); return; }
            StepLength(held, step);
        }
        private static void StepLength(ShipItem rod, int step)
        {
            if (WoodPlanks.IsPlank(rod))
            {
                var s = WoodPlanks.Shape(rod); int to = Rules.PlankLengthStepped(s.length, step);
                if (to != s.length) { s.length = to; WoodPlanks.SetShape(rod, s); }
                float metres = Rules.PlankLength(to);
                if (metres >= Rules.PlankMaxLength || metres <= Rules.PlankMinLength) Notice.Show("Wood plank " + Format(metres) + (metres >= Rules.PlankMaxLength ? " (longest)" : " (shortest)"));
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
            if (!item || item == pointer.GetHeldItem() || !IsRod(item) || !item.sold || item.nailed || item.held) return null;
            var copy = item.itemRigidbodyC;
            return copy && copy.attached && !copy.GetCurrentInventorySlot() && !copy.GetCurrentBox() && !copy.inStove ? item : null;
        }
        private static bool PointedKeys(GoPointer pointer)
        {
            var rod = GameState.playing && !GameState.inCursorMenu ? Pointed(pointer) : null;
            if (!rod) return false;
            bool pole = IsPole(rod);
            int length = TestLengthKey != null ? (TestLengthKey(LongerKey) ? 1 : TestLengthKey(ShorterKey) ? -1 : 0)
                : PairStep(RodKeys.Longer(pole), RodKeys.Shorter(pole), ref lengthRepeating, ref lengthRepeatAt);
            int width = WidthStep(pole), thick = pole ? 0 : ThickStep();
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
            float before = normal.HasValue ? RestLift(rod, turn, turn * normal.Value) : 0;
            step();
            if (normal.HasValue)
            {
                float lift = RestLift(rod, turn, turn * normal.Value) - before;
                if (Mathf.Abs(lift) > 1e-5f) MoveAttached(rod, turn * normal.Value * lift);
            }
            area.Encapsulate(WaterEntry.CoverEvents.WorldBounds(rod));
            WaterEntry.CoverEvents.RecheckBeneath(rod, area);
        }
        private static void MoveAttached(ShipItem rod, Vector3 by)
        {
            var at = rod.transform.position + by; rod.transform.position = at;
            var copy = rod.itemRigidbodyC; var boat = rod.currentActualBoat; var walk = rod.currentWalkCol;
            var p = PoleBrace.onBoat(copy) && boat && walk ? walk.TransformPoint(boat.InverseTransformPoint(at)) : at;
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
            var turn = attachRot(rod);
            restNormals[rod] = Quaternion.Inverse(turn) * (rod == restSeenBy && restSeenFrame == Time.frameCount ? restSeenNormal : turn * Vector3.back);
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
            if (IsPole(rod)) { DiameterKeys(rod); return; }
            if (WoodPlanks.IsPlank(rod)) PlankWidthKeys(rod);
        }
        private static void StepWidth(ShipItem rod, int step) { if (IsPole(rod)) StepDiameter(rod, step); else if (WoodPlanks.IsPlank(rod)) StepPlankWidth(rod, step); }
        private static void DiameterKeys(ShipItem pole)
        {
            int step = WidthStep(true); if (step == 0) return;
            if (PoleCarry.Carries(pole)) { Notice.Show(SizeFixed); return; }
            StepDiameter(pole, step);
        }
        private static void StepDiameter(ShipItem pole, int step)
        {
            int was = DiameterSteps(pole), to = Mathf.Clamp(was + step, 0, Rules.PoleMaxDiameterSteps);
            if (to != was) SetShape(pole, Length(pole), to);
            if (to >= Rules.PoleMaxDiameterSteps || to <= 0) Notice.Show("Wood pole " + (Diameter(pole) * 100).ToString("F1", CultureInfo.InvariantCulture) + " cm across" + (to >= Rules.PoleMaxDiameterSteps ? " (thickest)" : " (thinnest)"));
        }
        private static int WidthStep(bool pole) =>
            TestWidthKey != null ? (TestWidthKey(WiderKey) ? 1 : TestWidthKey(NarrowerKey) ? -1 : 0)
            : PairStep(pole ? RodKeys.PoleThicker : RodKeys.PlankWider, pole ? RodKeys.PoleThinner : RodKeys.PlankNarrower, ref widthRepeating, ref widthRepeatAt);
        private static int PairStep(BepInEx.Configuration.KeyboardShortcut up, BepInEx.Configuration.KeyboardShortcut down, ref int held, ref float at)
        {
            int step = 0; float now = Time.unscaledTime;
            foreach (var (key, dir) in new[] { (up, 1), (down, -1) })
            {
                if (RodKeys.Down(key)) { step = dir; held = dir; at = now + TapSeconds; }
                else if (held == dir && RodKeys.Held(key) && now >= at) { step = dir; at = now + .08f; }
                if (held == dir && !RodKeys.Held(key)) held = 0;
            }
            return step;
        }
        private static void PlankWidthKeys(ShipItem plank)
        {
            int step = WidthStep(false); if (step == 0) return;
            if (PoleCarry.Carries(plank)) { Notice.Show(PoleCarry.PlankFixed); return; }
            StepPlankWidth(plank, step);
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
            : PairStep(RodKeys.PlankThicker, RodKeys.PlankThinner, ref thickRepeating, ref thickRepeatAt);
        private static void PlankThickKeys(ShipItem plank)
        {
            int step = ThickStep();
            if (step == 0) return;
            if (PoleCarry.Carries(plank)) { Notice.Show(PoleCarry.PlankFixed); return; }
            StepThick(plank, step);
        }
        private static void StepThick(ShipItem plank, int step)
        {
            var s = WoodPlanks.Shape(plank); int to = Mathf.Clamp(s.thick + step, 0, Rules.PlankMaxThickSteps);
            if (to != s.thick) { s.thick = to; WoodPlanks.SetShape(plank, s); }
            if (to >= Rules.PlankMaxThickSteps || to <= 0) Notice.Show("Wood plank " + WoodPlanks.Thick(plank).ToString("F3", CultureInfo.InvariantCulture) + " m thick" + (to >= Rules.PlankMaxThickSteps ? " (thickest)" : " (thinnest)"));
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
        internal static BepInEx.Configuration.KeyboardShortcut Longer(bool pole) => pole ? PoleLonger : PlankLonger;
        internal static BepInEx.Configuration.KeyboardShortcut Shorter(bool pole) => pole ? PoleShorter : PlankShorter;
        internal static bool Down(BepInEx.Configuration.KeyboardShortcut k) => k.MainKey != KeyCode.None && Input.GetKeyDown(k.MainKey) && Mods(k);
        internal static bool Held(BepInEx.Configuration.KeyboardShortcut k) => k.MainKey != KeyCode.None && Input.GetKey(k.MainKey) && Mods(k);
        private static bool Mods(BepInEx.Configuration.KeyboardShortcut k) { foreach (var m in k.Modifiers) if (!Input.GetKey(m)) return false; return true; }
        internal static string Name(BepInEx.Configuration.KeyboardShortcut k) => k.MainKey == KeyCode.None ? "-" : k.ToString();
        internal static string LengthPair(bool pole) => !Kept() ? MakeLength(pole) : pole ? lengthPole ?? (lengthPole = MakeLength(true)) : lengthPlank ?? (lengthPlank = MakeLength(false));
        internal static string WidthPair(bool pole) => !Kept() ? MakeWidth(pole) : pole ? widthPole ?? (widthPole = MakeWidth(true)) : widthPlank ?? (widthPlank = MakeWidth(false));
        internal static string ThickPair() => !Kept() ? MakeThick() : thick ?? (thick = MakeThick());
        internal static string BraceName() => !Kept() ? MakeBrace() : brace ?? (brace = MakeBrace());
        private static string MakeLength(bool pole) => Name(Longer(pole)) + "/" + Name(Shorter(pole));
        private static string MakeWidth(bool pole) => pole ? Name(PoleThicker) + "/" + Name(PoleThinner) : Name(PlankWider) + "/" + Name(PlankNarrower);
        private static string MakeThick() => Name(PlankThicker) + "/" + Name(PlankThinner);
        private static string MakeBrace() => Name(Settings.BraceKey?.Value ?? new BepInEx.Configuration.KeyboardShortcut(KeyCode.H));
        private static string lengthPole, lengthPlank, widthPole, widthPlank, thick, brace;
        private static BepInEx.Configuration.ConfigEntry<BepInEx.Configuration.KeyboardShortcut> hookedTo;
        private static bool Kept()
        {
            if (hookedTo != null && hookedTo == Settings.PoleLongerKey) return true;
            var entries = new[] { Settings.BraceKey, Settings.PoleLongerKey, Settings.PoleShorterKey, Settings.PoleThickerKey, Settings.PoleThinnerKey,
                Settings.PlankLongerKey, Settings.PlankShorterKey, Settings.PlankWiderKey, Settings.PlankNarrowerKey, Settings.PlankThickerKey, Settings.PlankThinnerKey };
            if (entries.Any(e => e == null)) return false;
            foreach (var e in entries) e.SettingChanged += (s, a) => Forget();
            hookedTo = Settings.PoleLongerKey; Forget();
            return true;
        }
        private static void Forget() => lengthPole = lengthPlank = widthPole = widthPlank = thick = brace = null;
    }
    internal sealed class PoleHeldLook : MonoBehaviour
    {
        private ShipItem item; private MeshRenderer root; private GameObject look; private bool shown;
        private void Awake() { item = GetComponent<ShipItem>(); root = GetComponent<MeshRenderer>(); var t = transform.Find(WoodPoles.HeldLookName); look = t ? t.gameObject : null; if (item) WoodPoles.Live.Add(item); }
        private void OnDestroy() => WoodPoles.Live.Remove(item);
        private void LateUpdate()
        {
            bool held = item && item.held;
            if (held == shown) return;
            shown = held; if (look) look.SetActive(held); if (root) root.enabled = !held;
        }
    }
    internal sealed class PlankMark : MonoBehaviour
    {
        private ShipItem item; private MeshRenderer root; private GameObject look; private bool shown;
        private void Awake() { item = GetComponent<ShipItem>(); root = GetComponent<MeshRenderer>(); var t = transform.Find(WoodPoles.HeldLookName); look = t ? t.gameObject : null; if (item) WoodPlanks.Live.Add(item); }
        private void OnDestroy() => WoodPlanks.Live.Remove(item);
        private void LateUpdate()
        {
            bool staff = WoodPoles.ShowsHeldLook(item);
            if (staff == shown) return;
            shown = staff; if (look) look.SetActive(staff); if (root) root.enabled = !staff;
        }
    }
    internal static class PoleText
    {
        internal const float Ahead = .75f, Down = .25f, Below = .12f;
        internal static TextMesh Text;
        private static Transform root; private static GoPointer owner; private static bool degreeSign;
        private static readonly AccessTools.FieldRef<LookUI, TextMesh> hintText = AccessTools.FieldRefAccess<LookUI, TextMesh>("hintText");
        internal static void Update(GoPointer pointer)
        {
            var held = pointer ? pointer.GetHeldItem() as ShipItem : null; var cam = Camera.main;
            bool holds = held && WoodPoles.IsRod(held) && held.sold && cam && pointer.lookUI && GameState.playing && !GameState.inCursorMenu && !GameState.sleeping;
            if (!holds)
            {
                if (pointer == owner || !owner) { owner = null; if (root) root.gameObject.SetActive(false); }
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
            if (Text.text != lineText) Text.text = lineText;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }
        private static string lineText; private static ShipItem lineFor; private static float lineHealth, lineMass; private static char lineKind; private static int lineAngle;
        private static bool linePlank, lineWeight, lineAngled, lineDegree;
        internal static string WeightText(ShipItem rod) => !Settings.RodWeightShown || !rod ? "" : Rules.WeightText(rod.mass);
        private static bool Make(LookUI look)
        {
            var source = hintText(look); if (!source) return false;
            if (root) UnityEngine.Object.Destroy(root.gameObject);
            root = new GameObject(Plugin.Namespace + " pole length").transform; UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
            var copy = UnityEngine.Object.Instantiate(source.gameObject, root, false);
            foreach (Transform child in copy.transform) UnityEngine.Object.Destroy(child.gameObject);
            foreach (var c in copy.GetComponents<Component>()) if (!(c is Transform || c is TextMesh || c is MeshRenderer || c is MeshFilter)) UnityEngine.Object.Destroy(c);
            copy.transform.localPosition = Vector3.zero; copy.transform.localRotation = Quaternion.Inverse(look.transform.rotation) * source.transform.rotation;
            copy.transform.localScale = source.transform.lossyScale;
            Text = copy.GetComponent<TextMesh>();
            degreeSign = Text && Text.font && Text.font.HasCharacter('\u00B0');
            return Text;
        }
    }
    internal static class DeftHands
    {
        internal const string Guid = "com.keevi.defthands";
        private static bool looked; private static bool installed; private static MethodInfo setCurrent;
        internal static bool Installed { get { Look(); return installed; } }
        private static void Look()
        {
            if (looked) return; looked = true;
            try
            {
#pragma warning disable SW016
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info) || !info.Instance) return;
#pragma warning restore SW016
                installed = true;
                setCurrent = AccessTools.Method(info.Instance.GetType().Assembly.GetType("DeftHands.Patches.HeldItemTracker"), "SetCurrentItem", new[] { typeof(PickupableItem), typeof(bool) });
                if (setCurrent == null) Plugin.Log?.LogWarning("Deft Hands: its HeldItemTracker.SetCurrentItem is gone; the braced pole is not handed back to it after a push.");
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Deft Hands could not be looked up: " + e.Message); }
        }
        internal static void Hold(ShipItem pole)
        {
            if (!pole || !pole.held || !Installed || setCurrent == null) return;
            try { setCurrent.Invoke(null, new object[] { pole, false }); }
            catch (Exception e) { setCurrent = null; Plugin.Log?.LogWarning("The pole could not be handed to Deft Hands: " + (e.InnerException ?? e).Message); }
        }
    }
    internal static class PoleBrace
    {
        internal const float GripRight = .3f, GripDown = .45f, GripAhead = .35f, Behind = .4f, Radius = .02f, TipGap = .01f;
        internal const float FenderSpeed = .05f, LetGoAngle = 30;
        internal const float LaySeconds = 1, MaxTilt = 80, Jump = 2;
        internal const float GameDockPush = -.55f;
        internal static float DockPush { get; private set; } = GameDockPush;
        private static readonly AccessTools.FieldRef<DockPushCol, float> dockPushMult = AccessTools.FieldRefAccess<DockPushCol, float>("pushForceMult");
        internal static void DockSeen(DockPushCol col) { if (col) DockPush = dockPushMult(col); }
        internal static ShipItem Braced;
        internal static float Lay { get; private set; }
        internal static bool Raising { get; private set; }
        internal static Collider ContactCol; internal static Rigidbody ContactBoat; private static Vector3 contactLocal;
        internal static Vector3 ContactPoint => ContactCol ? ContactCol.transform.TransformPoint(contactLocal) : default;
        internal static Vector3 LastForce, LastAxis, LastButt; internal static float LastSpeed, LastClosing; internal static Rigidbody LastForceOn; internal static bool LastFender;
        internal static bool TestPush;
        internal static Func<Transform> TestEye;
        internal static readonly AccessTools.FieldRef<ItemRigidbody, BoxCollider> boxCol = AccessTools.FieldRefAccess<ItemRigidbody, BoxCollider>("boxCol");
        internal static readonly AccessTools.FieldRef<ItemRigidbody, bool> onBoat = AccessTools.FieldRefAccess<ItemRigidbody, bool>("onBoat");
        private static readonly AccessTools.FieldRef<ItemRigidbody, SimpleFloatingObject> floater = AccessTools.FieldRefAccess<ItemRigidbody, SimpleFloatingObject>("floater");
        internal static Behaviour Floater(ItemRigidbody copy) => copy ? floater(copy) : null;
        internal static readonly AccessTools.FieldRef<GoPointerButton, bool> isClicked = AccessTools.FieldRefAccess<GoPointerButton, bool>("isClicked");
        private static readonly AccessTools.FieldRef<GoPointer, float> throwPower = AccessTools.FieldRefAccess<GoPointer, float>("currentThrowPower");

        internal static void Keys(GoPointer pointer, ShipItem held)
        {
            if ((object)Braced != null && (!Braced || !Braced.held)) Release();
            if (!pointer || !WoodPoles.IsPole(held) || !held.sold || held.nailed || !GameState.playing || GameState.inCursorMenu) return;
            if (KeyDown()) { if (Braced == held) Raising = !Raising; else Brace(held); }
        }
        internal static Func<bool> TestKey;
        internal static bool KeyDown()
        {
            if (TestKey != null) return TestKey();
            var key = Settings.BraceKey?.Value ?? new BepInEx.Configuration.KeyboardShortcut(KeyCode.H);
            return key.MainKey != KeyCode.None && Input.GetKeyDown(key.MainKey) && key.Modifiers.All(k => Input.GetKey(k));
        }
        internal static void Laid() { if (Braced) { Lay = 1; Raising = false; } }
        internal static void Brace(ShipItem pole)
        {
            if ((object)Braced != null) Release();
            var copy = pole ? pole.itemRigidbodyC : null; var body = copy ? copy.GetBody() : null;
            if (!body || !pole.held || !pole.sold || pole.nailed) return;
            Braced = pole; pole.wallAttachment = false; hasLast = false; Lay = 0; Raising = false; HandedBack = false;
            worldBody = !Aboard(pole, copy); var (sp, sr) = Staff(pole); var (p, r) = ToBody(pole, copy, sp, sr);
            copy.transform.SetPositionAndRotation(p, r); body.position = p; body.rotation = r;
            PoleCarry.Hook();
        }
        internal static void Raise() { if (Braced) Raising = true; }
        internal static void Release()
        {
            var pole = Braced; Braced = null; ContactCol = null; ContactBoat = null; LastForce = Vector3.zero; LastForceOn = null; planted = false;
            Lay = 0; Raising = false; Unlight();
            if (!pole) return;
            ToWalkCopy(pole);
            pole.wallAttachment = true;
            if (HandedBack) { HandedBack = false; DeftHands.Hold(pole); }
            WoodPoles.SetLength(pole, WoodPoles.Length(pole));
        }
        internal static bool HandedBack;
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
            if (!worldBody || !copy || !onBoat(copy) || !pole.currentWalkCol || !pole.currentActualBoat) return;
            Transform ship = pole.currentActualBoat, walk = pole.currentWalkCol, t = copy.transform;
            var p = walk.TransformPoint(ship.InverseTransformPoint(t.position)); var r = walk.rotation * (Quaternion.Inverse(ship.rotation) * t.rotation);
            t.SetPositionAndRotation(p, r);
            var body = copy.GetBody(); if (body) { body.position = p; body.rotation = r; }
        }
        internal static float Tilt(ShipItem pole) => Mathf.Clamp(Mathf.DeltaAngle(0, pole.heldRotationOffset), -MaxTilt, MaxTilt);
        internal static (Vector3, Quaternion) Staff(ShipItem pole)
        {
            WoodPoles.HeldLocal(WoodPoles.Length(pole), WoodPoles.Lean(pole), out var at, out var turn);
            return (pole.transform.TransformPoint(at), pole.transform.rotation * turn);
        }

        internal static bool Step(ItemRigidbody copy)
        {
            var pole = Braced; var body = copy ? copy.GetBody() : null;
            if (!pole || !pole.held || pole.nailed || !body) { Release(); return false; }
            if (!GameState.playing || GameState.sleeping || GameState.recovering) { worldBody = false; return false; }
            var drift = floater(copy); if (drift && drift.enabled) drift.enabled = false;
            Lay = Mathf.Clamp01(Lay + (Raising ? -1 : 1) * Time.fixedDeltaTime / LaySeconds);
            if (Raising && Lay <= 0) { Release(); return false; }
            var eye = TestEye?.Invoke() ?? pole.held.transform;
            var box = boxCol(copy);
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
            if (braced) Push(eye, grip, axis); else { LastForce = Vector3.zero; if (!ReferenceEquals(LastForceOn, null)) LastForceOn = null; LastFender = false; }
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
        private static bool Aboard(ShipItem pole, ItemRigidbody copy) => pole.currentWalkCol && pole.currentActualBoat && onBoat(copy) && GameState.currentBoat == pole.currentActualBoat;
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
            foreach (var h in Physics.SphereCastAll(grip, Radius, axis, reach, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance > 0 && h.distance < near && !Skip(h.collider)) { near = h.distance; best = h; }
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
        private static void Push(Transform eye, Vector3 grip, Vector3 axis)
        {
            LastForce = Vector3.zero; LastForceOn = null; LastFender = false; planted = false;
            if (!ContactCol) return;
            var at = ContactPoint;
            var own = GameState.currentBoat ? GameState.currentBoat.parent.GetComponent<Rigidbody>() : null;
            var closing = Vector3.Dot((own ? own.GetPointVelocity(grip) : Vector3.zero) - (ContactBoat ? ContactBoat.GetPointVelocity(at) : Vector3.zero), axis);
            LastClosing = closing;
            bool pushing = TestPush || !GameState.inCursorMenu && GameInput.GetKey(InputName.PickUp), fending = closing > FenderSpeed;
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
                float mult = col ? Fields.Get<float>(col, "pushForceMult") : 3, up = col ? Fields.Get<float>(col, "upForceMult") : 1;
                float below = col ? Fields.Get<float>(col, "verticalOffset") : -2, mass = col ? Fields.Get<float>(col, "baseMass") : ContactBoat.mass;
                LastAxis = axis; LastSpeed = ContactBoat.velocity.magnitude;
                var f = Rules.PolePush * (mult * mass * axis + up * mass * Vector3.up) / Mathf.Max(1, ContactBoat.velocity.magnitude);
                ContactBoat.AddForceAtPosition(f, new Vector3(at.x, eye.position.y + below, at.z)); LastForce = f; LastForceOn = ContactBoat;
            }
        }
        private static readonly AccessTools.FieldRef<GoPointerButton, bool> outlined = AccessTools.FieldRefAccess<GoPointerButton, bool>("overrideEnableOutline");
        internal static GoPointerButton Lit { get; private set; }
        internal static void Highlight()
        {
            GoPointerButton part = null;
            if (Braced && ContactCol) part = ContactBoat ? (GoPointerButton)BoatPart(ContactBoat) : ContactCol.GetComponentInParent<DockPushCol>();
            if (Lit && Lit != part) outlined(Lit) = false;
            Lit = part; if (!part) return;
            if (planted) { outlined(part) = false; part.FlashOutline(.1f); } else outlined(part) = true;
        }
        private static void Unlight() { if (Lit) outlined(Lit) = false; Lit = null; }
        internal static void Draw()
        {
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
            if (Braced && Braced.held == pointer && !GameInput.GetKey(InputName.Throw)) throwPower(pointer) = 0;
        }
        internal static bool AllowsDrop(GoPointer pointer) => !(InPointer && Braced && Braced.held == pointer && !GameInput.GetKeyUp(InputName.Throw));
    }
    internal static class PoleBraceStepPatch
    { internal static bool Prefix(ItemRigidbody __instance) => !(PoleBrace.Braced && PoleBrace.Braced.itemRigidbodyC == __instance && PoleBrace.Step(__instance)); }
    [HarmonyPatch(typeof(ItemRigidbody), nameof(ItemRigidbody.UpdateMass))] internal static class RodFloatPatch
    {
        private static readonly AccessTools.FieldRef<ItemRigidbody, Crest.SimpleFloatingObject> floater = AccessTools.FieldRefAccess<ItemRigidbody, Crest.SimpleFloatingObject>("floater");
        private static readonly AccessTools.FieldRef<Crest.SimpleFloatingObject, float> dragUp = AccessTools.FieldRefAccess<Crest.SimpleFloatingObject, float>("_dragInWaterUp"),
            dragRight = AccessTools.FieldRefAccess<Crest.SimpleFloatingObject, float>("_dragInWaterRight"), dragForward = AccessTools.FieldRefAccess<Crest.SimpleFloatingObject, float>("_dragInWaterForward");
        static void Postfix(ItemRigidbody __instance)
        {
            var item = __instance.GetShipItem(); if (!WoodPoles.IsPole(item) && !WoodPoles.IsBundle(item)) return;
            var f = floater(__instance); if (!f) return;
            dragUp(f) = 0; dragRight(f) = 0; dragForward(f) = 0;
        }
    }
    internal static class PoleBracePointerPatch
    {
        internal static void Prefix(GoPointer __instance) => PoleBrace.BeforePointer(__instance);
        internal static void Postfix() => PoleBrace.InPointer = false;
        internal static Exception Finalizer(Exception __exception) { PoleBrace.InPointer = false; return __exception; }
    }
    internal static class PoleBraceDropPatch
    {
        internal static bool Prefix(GoPointer __instance, out bool __state) { __state = !PoleBrace.AllowsDrop(__instance); return !__state; }
        internal static void Postfix(bool __state) { if (__state && PoleBrace.Braced) { DeftHands.Hold(PoleBrace.Braced); PoleBrace.HandedBack = true; } }
    }
    [HarmonyPatch(typeof(GPButtonBoatPushCol), "ExtraFixedUpdate")] internal static class PoleBraceBoatPushPatch
    { static bool Prefix(GPButtonBoatPushCol __instance) => !(PoleBrace.Braced && PoleBrace.isClicked(__instance)); }
    [HarmonyPatch(typeof(DockPushCol), "ExtraFixedUpdate")] internal static class PoleBraceDockPushPatch
    {
        static bool Prefix(DockPushCol __instance) => !(PoleBrace.Braced && PoleBrace.isClicked(__instance));
        static void Postfix(DockPushCol __instance) => PoleBrace.DockSeen(__instance);
    }
    internal static class PoleKeysPatch
    { internal static void Postfix(GoPointer __instance) { if (!WoodPoles.Registered) return; WoodPoles.Keys(__instance); WoodPlanks.Tables(__instance); WoodPoles.SeeHeld(__instance); PoleBrace.HoldTilt(); PoleBrace.Highlight(); PoleText.Update(__instance); } }
    [HarmonyPatch(typeof(ShipItem), "OnDrop")] internal static class PoleDropPatch
    { static void Postfix(ShipItem __instance) { if (WoodPoles.Registered && __instance.wallAttachment) { WoodPoles.OnPoleDrop(__instance); WoodPoles.Attached(__instance); } } }
    [HarmonyPatch(typeof(ShipItem), "Update"), HarmonyAfter("com.keevi.defthands")] internal static class PoleOnPolePatch
    { static void Postfix(ShipItem __instance) { if (__instance.held && __instance.wallAttachment && WoodPoles.Registered && __instance.sold) { WoodPoles.AimAtPole(__instance, new Ray(__instance.held.transform.position, __instance.held.transform.forward)); WoodPoles.LeanOnWall(__instance); } } }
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
        internal static void Prefix(ShipItem __instance) { if (WoodPoles.Registered) PoleCarry.PickedUp(__instance); }
        internal static void Postfix(ShipItem __instance)
        {
            if (WoodPlanks.IsPlank(__instance)) { if (WoodPlanks.EndMode(__instance)) WoodPoles.ResetLean(__instance); return; }
            if (!WoodPoles.IsPole(__instance)) return;
            WoodPoles.ResetLean(__instance);
            if (__instance.sold) InventoryBrace.TakenOut(__instance);
            if (__instance.sold && !global::Settings.controlsTextEnabled) Notice.Show(WoodPoles.PickupNotice(__instance));
        } }
    internal static class PoleDeftPickupPatch
    {
        internal static void Postfix(PickupableItem item) { if (item is ShipItem pole && WoodPoles.IsRod(pole) && pole.sold) DeftHands.Hold(pole); }
    }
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

    internal static class PoleCarry
    {
        internal const float Near = .02f, Straight = .996f;
        internal const string LengthFixed = "Length fixed: things on the pole";
        internal const string PlankFixed = "Size fixed: things on the plank";
        internal sealed class Thing { internal ShipItem item, hook; internal Vector3 at; internal Quaternion turn; internal bool hung; }
        internal sealed class Load
        {
            internal ShipItem pole; internal float reach, mass;
            internal readonly List<Thing> things = new List<Thing>();
        }
        private static readonly Dictionary<ItemRigidbody, Load> loads = new Dictionary<ItemRigidbody, Load>();
        private static readonly Dictionary<ShipItem, Load> riding = new Dictionary<ShipItem, Load>();
        private static readonly HashSet<ItemRigidbody> ridingCopies = new HashSet<ItemRigidbody>();
        private static readonly MethodInfo exitBoat = AccessTools.Method(typeof(ShipItem), "ExitBoat"), enterBoat = AccessTools.Method(typeof(ShipItem), "EnterBoat");
        private static readonly MethodInfo hangLate = AccessTools.Method(typeof(HangableItem), "LateUpdate");
        private static readonly AccessTools.FieldRef<ShipItem, Collider> boatCollider = AccessTools.FieldRefAccess<ShipItem, Collider>("currentBoatCollider");
        private static readonly AccessTools.FieldRef<HangableItem, Collider> currentHook = AccessTools.FieldRefAccess<HangableItem, Collider>("currentHook");
        internal static bool Active => loads.Count > 0;
        internal static bool Riding(ShipItem item) => item && riding.ContainsKey(item);
        internal static Load Of(ShipItem pole) => pole && pole.itemRigidbodyC && loads.TryGetValue(pole.itemRigidbodyC, out var load) ? load : null;
        internal static bool Carries(ShipItem pole) => (Of(pole)?.things.Count ?? 0) > 0;
        internal static bool ThingsOn(ShipItem rod)
        {
            var all = rod && SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentPrefabs() : null; if (all == null) return false;
            foreach (var p in all) { var c = p ? p.GetComponent<ShipItem>() : null; if (c && c != rod && Fixed(c) && On(rod, c)) return true; }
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
        internal static bool On(ShipItem pole, ShipItem item)
        {
            if (WoodPlanks.IsPlank(pole)) return OnBox(pole, item);
            var t = pole.transform; float length = WoodPoles.Length(pole), half = WoodPoles.Diameter(pole) / 2 + Near;
            var q = t.InverseTransformPoint(item.transform.position); var into = t.InverseTransformDirection(item.transform.forward);
            if (Mathf.Abs(q.x) > half || Mathf.Abs(q.y) > half || q.z > Near || q.z < -length - Near) return false;
            if (q.z <= -length + .01f && into.z > .9f || q.z >= -.01f && into.z < -.9f) return true;
            var toLine = new Vector3(-q.x, -q.y, 0);
            return toLine.magnitude > .01f && Vector3.Dot(into, toLine.normalized) > .7f;
        }
        internal static bool OnBox(ShipItem plank, ShipItem item)
        {
            var box = plank.GetComponent<BoxCollider>(); if (!box) return false;
            var t = plank.transform; var q = t.InverseTransformPoint(item.transform.position) - box.center; var half = box.size / 2;
            var into = t.InverseTransformDirection(item.transform.forward);
            int face = -1; float gap = float.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                if (Mathf.Abs(q[k]) > half[k] + Near) return false;
                float g = Mathf.Abs(half[k] - Mathf.Abs(q[k])); if (g < gap) { gap = g; face = k; }
            }
            if (gap > Near) return false;
            var outward = Vector3.zero; outward[face] = q[face] >= 0 ? 1 : -1;
            return Vector3.Dot(into, -outward) > .9f;
        }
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
            if (!(WoodPoles.IsPole(item) || WoodPlanks.IsPlank(item)) || !item.sold || !item.itemRigidbodyC || Stored(item)) return;
            var pole = item; Prune(); Forget(Of(pole));
            var all = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentPrefabs() : null; if (all == null) return;
            var candidates = new List<ShipItem>();
            foreach (var p in all) { var c = p ? p.GetComponent<ShipItem>() : null; if (c != pole && Fixed(c)) candidates.Add(c); }
            var found = new List<ShipItem>(); var loose = new List<ShipItem>(); var open = new Queue<ShipItem>(); open.Enqueue(pole);
            while (open.Count > 0)
            {
                var on = open.Dequeue();
                foreach (var c in candidates)
                {
                    if (found.Contains(c) || loose.Contains(c) || !On(on, c)) continue;
                    if (c.nailed) { found.Add(c); if (WoodPoles.IsPole(c) || WoodPlanks.IsPlank(c)) open.Enqueue(c); }
                    else loose.Add(c);
                }
            }
            foreach (var c in loose) { Leave(c); c.itemRigidbodyC.attached = false; }
            if (found.Count == 0)
            {
                if (loose.Count > 0) Plugin.Log?.LogInfo("Wood pole picked up: " + loose.Count + " thing(s) on it not locked, let go.");
                return;
            }
            var load = new Load { pole = pole }; var frame = pole.transform;
            foreach (var c in found)
            {
                Leave(c);
                load.things.Add(new Thing { item = c, at = frame.InverseTransformPoint(c.transform.position), turn = Quaternion.Inverse(frame.rotation) * c.transform.rotation });
                riding[c] = load; ridingCopies.Add(c.itemRigidbodyC);
            }
            int hung = 0;
            foreach (var c in found)
            {
                var lantern = HungOn(c); if (!lantern || riding.TryGetValue(lantern, out var with) && with == load) continue;
                Leave(lantern); load.things.Add(new Thing { item = lantern, hook = c, hung = true }); riding[lantern] = load; hung++;
            }
            Chain(load); loads[pole.itemRigidbodyC] = load; Hook();
            int untied = 0;
            if (WaterEntry.Tarps.Registered) foreach (var c in found) { untied += WaterEntry.Tarps.UntieFrom(c); if (WoodPoles.IsPole(c)) WaterEntry.TarpCloth.PoleMoved(c, true); }
            Plugin.Log?.LogInfo((WoodPlanks.IsPlank(pole) ? "Wood plank" : "Wood pole") + " picked up with " + found.Count + " locked thing(s) on it" + (hung > 0 ? ", " + hung + " hung on its hooks" : "") + (loose.Count > 0 ? ", " + loose.Count + " not locked let go" : "") +
                ", reach " + WoodPoles.Format(load.reach) + (untied > 0 ? "; " + untied + " canvas tarp(s) untied" : "") + ".");
        }
        private static void Chain(Load load)
        {
            var pole = load.pole; float reach = pole ? WoodPoles.RodLength(pole) : 0, mass = pole ? pole.mass : 0;
            if (!WoodPoles.IsPole(pole)) { load.reach = reach; load.mass = mass; return; }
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
            load.reach = reach; load.mass = mass;
        }

        private static readonly List<Collider> copyColliders = new List<Collider>();
        internal static void AfterStep(ItemRigidbody copy)
        {
            if (ridingCopies.Contains(copy)) { copy.GetComponentsInChildren(true, copyColliders); foreach (var c in copyColliders) if (c) c.isTrigger = true; return; }
            if (loads.TryGetValue(copy, out var load)) Follow(load);
        }
        private static void Follow(Load load)
        {
            var pole = load.pole; var copy = pole ? pole.itemRigidbodyC : null;
            if (!copy || copy.GetCurrentInventorySlot() || copy.inStove || copy.GetCurrentBox() && !pole.held && !copy.attached) { LetGo(load); return; }
            if (load.things.RemoveAll(t => { bool gone = !t.item || !t.item.itemRigidbodyC || t.item.held || t.hung && !StillHung(t); if (gone) Unride(t.item); return gone; }) > 0) Chain(load);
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
                    if (PoleBrace.onBoat(c) && t.item.currentActualBoat && t.item.currentWalkCol)
                        c.transform.SetPositionAndRotation(t.item.currentWalkCol.TransformPoint(t.item.currentActualBoat.InverseTransformPoint(p)), t.item.currentWalkCol.rotation * (Quaternion.Inverse(t.item.currentActualBoat.rotation) * r));
                    else c.transform.SetPositionAndRotation(p, r);
                }
                else if (t.item.currentActualBoat != boat) Board(t.item, pole);
            }
            if (!pole.held && (pole.nailed || copy.attached)) { End(load); return; }
            if (PoleBrace.Braced == pole || !WoodPoles.IsPole(pole)) return;
            var box = PoleBrace.boxCol(copy); var body = copy.GetBody();
            if (box && Mathf.Abs(box.size.z - load.reach) > 1e-3f) { box.size = new Vector3(box.size.x, box.size.y, load.reach); box.center = new Vector3(box.center.x, box.center.y, -load.reach / 2); }
            if (body && Mathf.Abs(body.mass - load.mass) > 1e-3f) body.mass = load.mass;
        }
        private static void Board(ShipItem item, ShipItem pole) => ChangeShip(item, pole, "A thing on a wood pole");
        internal static void ChangeShip(ShipItem item, ShipItem carrier, string what)
        {
            var copy = item.itemRigidbodyC; bool attached = copy.attached;
            var hangs = item.GetComponent<HangableItem>(); var hook = hangs ? currentHook(hangs) : null;
            try
            {
                if (item.currentActualBoat) exitBoat.Invoke(item, null);
                var embark = carrier.currentActualBoat ? boatCollider(carrier) : null;
                if (embark) enterBoat.Invoke(item, new object[] { embark });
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
                    if (hangs) try { hangLate.Invoke(hangs, null); } catch (Exception) { }
                }
            }
        }

        private static void Unride(ShipItem item)
        {
            if ((object)item == null) return;
            riding.Remove(item);
            if (item && item.itemRigidbodyC) ridingCopies.Remove(item.itemRigidbodyC); else ridingCopies.RemoveWhere(c => !c);
        }
        private static void Prune()
        {
            foreach (var dead in loads.Where(x => !x.Key || !x.Value.pole).Select(x => x.Value).ToList()) { Remove(dead); dead.things.Clear(); }
            foreach (var dead in riding.Keys.Where(k => !k).ToList()) riding.Remove(dead);
            ridingCopies.RemoveWhere(c => !c);
        }
        private static void Leave(ShipItem item)
        {
            if (!item || !riding.TryGetValue(item, out var load)) return;
            Unride(item); load.things.RemoveAll(t => t.item == item); Chain(load);
            if (load.things.Count == 0) End(load);
        }
        private static void Remove(Load load)
        {
            if (load.pole && load.pole.itemRigidbodyC) loads.Remove(load.pole.itemRigidbodyC);
            foreach (var key in loads.Where(x => x.Value == load).Select(x => x.Key).ToList()) loads.Remove(key);
            foreach (var t in load.things) Unride(t.item);
        }
        private static void Forget(Load load) { if (load == null) return; Remove(load); load.things.Clear(); }
        private static void End(Load load)
        {
            var nailedPoles = load.things.Where(t => !t.hung && t.item && t.item.nailed && WoodPoles.IsPole(t.item)).Select(t => t.item).ToList();
            Remove(load); load.things.Clear();
            if (WoodPlanks.IsPlank(load.pole)) WoodPlanks.ApplyLook(load.pole);
            else if (load.pole && PoleBrace.Braced != load.pole) WoodPoles.SetLength(load.pole, WoodPoles.Length(load.pole));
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
    internal static class PoleGhost
    {
        private static readonly AccessTools.FieldRef<GoPointerTargeter, bool> active = AccessTools.FieldRefAccess<GoPointerTargeter, bool>("targeterActive");
        private static readonly AccessTools.FieldRef<GoPointerTargeter, Mesh> activeMesh = AccessTools.FieldRefAccess<GoPointerTargeter, Mesh>("activeMesh");
        private static readonly AccessTools.FieldRef<GoPointerTargeter, Vector3> activePos = AccessTools.FieldRefAccess<GoPointerTargeter, Vector3>("activePos");
        private static readonly AccessTools.FieldRef<GoPointerTargeter, Quaternion> activeRot = AccessTools.FieldRefAccess<GoPointerTargeter, Quaternion>("activeRot");
        private static readonly AccessTools.FieldRef<GoPointerTargeter, Material> material = AccessTools.FieldRefAccess<GoPointerTargeter, Material>("targeterMaterial");
        internal static readonly List<KeyValuePair<ShipItem, Pose>> Shown = new List<KeyValuePair<ShipItem, Pose>>();
        internal static int ShownFrame = -1, Parts;
        private static readonly List<Renderer> renderers = new List<Renderer>();
        internal static Pose Place(PoleCarry.Load load, PoleCarry.Thing t, Pose pole) =>
            t.hung ? Hung(load, t, pole) : new Pose(pole.position + pole.rotation * t.at, pole.rotation * t.turn);
        private static Pose Hung(PoleCarry.Load load, PoleCarry.Thing t, Pose pole)
        {
            var hook = load.things.Find(h => h.item == t.hook && !h.hung);
            var hookAt = hook != null ? pole.position + pole.rotation * hook.at : pole.position;
            return new Pose(hookAt + (t.item.transform.position - t.hook.transform.position), t.item.transform.rotation);
        }
        internal static void Draw(GoPointerTargeter targeter)
        {
            if (!PoleCarry.Active || !targeter || !active(targeter)) return;
            var pointer = targeter.GetComponent<GoPointer>(); var pole = pointer ? pointer.GetHeldItem() as ShipItem : null;
            var load = PoleCarry.Of(pole); if (load == null || load.things.Count == 0) return;
            var filter = pole.GetComponent<MeshFilter>(); var paint = material(targeter);
            if (!filter || activeMesh(targeter) != filter.sharedMesh || !paint) return;
            var at = new Pose(activePos(targeter), activeRot(targeter));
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
    [HarmonyPatch(typeof(GoPointerTargeter), "Update")] internal static class PoleGhostPatch
    { static void Prefix(GoPointerTargeter __instance) { if (WoodPoles.Registered) PoleGhost.Draw(__instance); } }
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
            var body = pallet.itemRigidbodyC; var copy = body ? PoleBrace.boxCol(body) : null;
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
                if (!p || !p.sold || !p.nailed || p.held) continue;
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

        private static readonly System.Reflection.MethodInfo enterBoat = AccessTools.Method(typeof(ShipItem), "EnterBoat"), exitBoat = AccessTools.Method(typeof(ShipItem), "ExitBoat");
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
                    if (crate.currentActualBoat) exitBoat.Invoke(crate, null);
                    var embark = pallet.currentActualBoat ? Fields.Get<Collider>(pallet, "currentBoatCollider") : null;
                    if (embark) enterBoat.Invoke(crate, new object[] { embark });
                }
                catch (Exception e) { Plugin.Log?.LogWarning("Wood pallet: " + crate.name + " could not change boat: " + (e.InnerException ?? e).Message); }
            }
            if (crate.itemRigidbodyC) crate.itemRigidbodyC.attached = true;
            Place(crate, pose);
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
        internal static void Rehold(ShipItem pallet)
        {
            if (!pallet || !pallet.nailed || pallet.held) return;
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
        private static readonly AccessTools.FieldRef<GoPointerTargeter, Material> targeterMaterial = AccessTools.FieldRefAccess<GoPointerTargeter, Material>("targeterMaterial");
        internal static ShipItem GhostPallet; internal static int GhostSlot = -1, GhostFrame = -1;
        private static readonly List<MeshRenderer> ghostRenderers = new List<MeshRenderer>();
        internal static void Ghost(GoPointer pointer)
        {
            var crate = pointer ? pointer.GetHeldItem() as ShipItem : null;
            if (!crate || LoadOf(crate) == Rules.PalletLoad.None) return;
            var pallet = Aimed(crate, out int slot); if (!pallet) return;
            var targeter = pointer.GetTargeter(); var paint = targeter ? targeterMaterial(targeter) : null; if (!paint) return;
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
            foreach (var p in Live) if (p && p.nailed && (p.transform.position - crate.transform.position).sqrMagnitude < 4 && SlotOf(p, crate, load) >= 0) return true;
            return false;
        }

        private static readonly Dictionary<(Rules.PalletLoad, bool), Mesh> ropeMeshes = new Dictionary<(Rules.PalletLoad, bool), Mesh>();
        internal static Rules.PalletLoad RopedLoad(ShipItem pallet)
        {
            var loaded = Loaded(pallet); if (loaded.Count == 0) return Rules.PalletLoad.None;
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

        internal sealed class Rider { internal ShipItem crate; internal Vector3 at; internal Quaternion turn; internal List<Collider> ignored; }
        private static readonly Dictionary<ShipItem, List<Rider>> carried = new Dictionary<ShipItem, List<Rider>>();
        private static readonly Dictionary<ItemRigidbody, ShipItem> riderCopies = new Dictionary<ItemRigidbody, ShipItem>();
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
                if (!crate.nailed) { crate.itemRigidbodyC.attached = false; dropped++; continue; }
                var pose = SlotPose(crate, load, slot, IsHalf(item));
                var rider = new Rider { crate = crate, at = pose.position, turn = pose.rotation, ignored = new List<Collider>() };
                foreach (var a in crate.itemRigidbodyC.GetComponentsInChildren<Collider>(true))
                    foreach (var b in item.itemRigidbodyC.GetComponentsInChildren<Collider>(true))
                        if (a && b) { Physics.IgnoreCollision(a, b, true); rider.ignored.Add(a); rider.ignored.Add(b); }
                list.Add(rider);
                riders.Add(crate); riderCopies[crate.itemRigidbodyC] = item;
            }
            if (list.Count > 0) { carried[item] = list; Hook(); }
            if (list.Count + dropped > 0) Plugin.Log?.LogInfo("Wood pallet picked up with " + list.Count + " nailed crate(s)" + (dropped > 0 ? "; " + dropped + " not nailed let go" : "") + ".");
        }
        internal static void TakenOff(ShipItem item)
        {
            var body = item ? item.itemRigidbodyC : null;
            if (!body || !body.attached || item.wallAttachment || body.inStove || LoadOf(item) == Rules.PalletLoad.None) return;
            body.attached = false;
            Plugin.Log?.LogInfo("Wood pallet: " + item.name + " taken off its slot.");
        }
        private static readonly List<Collider> copyColliders = new List<Collider>();
        internal static void AfterStep(ItemRigidbody copy)
        {
            if (riderCopies.TryGetValue(copy, out var on)) { bool held = !on || on.held; copy.GetComponentsInChildren(true, copyColliders); foreach (var c in copyColliders) if (c && c.isTrigger != held) c.isTrigger = held; return; }
            var pallet = copy.GetShipItem(); if (pallet && carried.ContainsKey(pallet)) Follow(pallet);
        }
        private static void Follow(ShipItem pallet)
        {
            var list = carried[pallet];
            list.RemoveAll(r =>
            {
                bool gone = !r.crate || !r.crate.itemRigidbodyC || r.crate.held || !r.crate.nailed; if (!gone) return false;
                if (r.crate && r.crate.itemRigidbodyC && !r.crate.held) r.crate.itemRigidbodyC.attached = false;
                Unride(r); return true;
            });
            if (list.Count == 0) { End(pallet); return; }
            var frame = pallet.transform; var boat = pallet.currentActualBoat;
            foreach (var r in list)
            {
                var p = frame.TransformPoint(r.at); var q = frame.rotation * r.turn;
                r.crate.transform.SetPositionAndRotation(p, q);
                if (r.crate.currentActualBoat != boat) Board(r.crate, pallet);
                var c = r.crate.itemRigidbodyC;
                if (PoleBrace.onBoat(c) && r.crate.currentActualBoat && r.crate.currentWalkCol)
                    c.transform.SetPositionAndRotation(r.crate.currentWalkCol.TransformPoint(r.crate.currentActualBoat.InverseTransformPoint(p)), r.crate.currentWalkCol.rotation * (Quaternion.Inverse(r.crate.currentActualBoat.rotation) * q));
                else c.transform.SetPositionAndRotation(p, q);
            }
            if (!pallet.held && pallet.nailed) End(pallet);
        }
        private static void Board(ShipItem crate, ShipItem pallet) => PoleCarry.ChangeShip(crate, pallet, "Wood pallet: " + crate.name);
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
            if (crate && crate.itemRigidbodyC) riderCopies.Remove(crate.itemRigidbodyC); else foreach (var gone in riderCopies.Keys.Where(k => !k).ToList()) riderCopies.Remove(gone);
            if (r.ignored != null) for (int i = 0; i + 1 < r.ignored.Count; i += 2) if (r.ignored[i] && r.ignored[i + 1]) Physics.IgnoreCollision(r.ignored[i], r.ignored[i + 1], false);
            r.ignored = null;
        }
        private static void End(ShipItem pallet)
        {
            if (!carried.TryGetValue(pallet, out var list)) return;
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
            foreach (var list in carried.Values) list.RemoveAll(r => { if (r.crate != item) return false; Unride(r); return true; });
        }
    }
    internal sealed class PalletMark : MonoBehaviour
    {
        private ShipItem item; private float next;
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
            WoodPallets.ShowRopes(item, WoodPallets.RopedLoad(item));
        }
    }
    [HarmonyPatch(typeof(ShipItemCrate), "OnAltActivate", new[] { typeof(GoPointer) })] internal static class PalletCrateSnapPatch
    { static bool Prefix(ShipItemCrate __instance, GoPointer activatingPointer) => !(WoodPallets.Registered && WoodPallets.Snap(__instance, activatingPointer)); }
    internal static class PalletItemSnapPatch
    { internal static void Postfix(GoPointerButton __instance, GoPointer activatingPointer) { if (WoodPallets.Registered && __instance is ShipItem item && !(item is ShipItemCrate)) WoodPallets.Snap(item, activatingPointer); } }
    internal static class PalletPointerPatch
    { internal static void Postfix(GoPointer __instance) { if (WoodPallets.Registered) WoodPallets.Ghost(__instance); } }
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
        internal const string NailedNotice = "Un-nail the pallet before cutting it", LoadedNotice = "Take the cargo off the pallet before cutting it";
        internal static bool Cuttable(ShipItem item) => WoodPallets.IsPallet(item) && item.sold && !item.held && item.GetCurrentInventorySlot() == -1
            && (!WoodPallets.IsHalf(item) || WoodPlanks.Registered);
        internal static bool Hatchet(ShipItem held) => held is ShipItemAxe && held.sold;
        internal static string BlockReason(ShipItem pallet) => pallet.nailed ? NailedNotice : WoodPallets.Loaded(pallet).Count > 0 ? LoadedNotice : null;
        private sealed class Pending { internal ShipItem old; internal List<ShipItem> pieces; internal Transform boat; internal Collider embark; }
        private static Pending pending;
        internal static ShipItem LastCut; internal static List<ShipItem> LastPieces;
        internal static readonly AccessTools.FieldRef<ShipItemAxe, ShipItem> Chopped = AccessTools.FieldRefAccess<ShipItemAxe, ShipItem>("currentlyChoppedItem");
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
            if (boat) try { embark = Fields.Get<Collider>(pallet, "currentBoatCollider"); } catch (MissingFieldException) { }
            var holder = pallet.transform.parent ? pallet.transform.parent : FloatingOriginManager.instance ? FloatingOriginManager.instance.transform : null;
            var poses = half ? PlankPoses(pallet) : HalfPoses(pallet);
            WoodPlanks.Retire(pallet);
            var pieces = new List<ShipItem>(poses.Count);
            foreach (var (pose, look) in poses)
            {
                var o = UnityEngine.Object.Instantiate(half ? WoodPlanks.PlankTemplate : WoodPallets.Template, pose.position, pose.rotation, holder);
                var piece = o.GetComponent<ShipItem>(); piece.sold = true; piece.amount = 0;
                if (half) WoodPlanks.SetLook(piece, look); else WoodPallets.SetHalf(piece);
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
        { if (!__result && WoodPallets.Registered && __instance.sold && PalletCut.Cuttable(lookedAtButton as ShipItem)) __result = true; }
    }
    [HarmonyPatch(typeof(ShipItemAxe), "OnAltActivate", new Type[0])] internal static class PalletHatchetStartPatch
    {
        static void Postfix(ShipItemAxe __instance) { if (WoodPallets.Registered) PalletCut.Begin(__instance); }
    }
    [HarmonyPatch(typeof(ShipItemAxe), "ChopItem")] internal static class PalletHatchetCutPatch
    {
        static bool Prefix(ShipItem item)
        {
            if (!WoodPallets.Registered || !WoodPallets.IsPallet(item) || PalletCut.Moving(item)) return true;
            PalletCut.Cut(item); return false;
        }
        [HarmonyPriority(Priority.Last)] static void Finalizer() => PalletCut.Finish();
    }

    internal static class RodHints
    {
        private static readonly AccessTools.FieldRef<LookUI, TextMesh> controlsText = AccessTools.FieldRefAccess<LookUI, TextMesh>("controlsText"),
            textLicon = AccessTools.FieldRefAccess<LookUI, TextMesh>("textLicon"), textRIcon = AccessTools.FieldRefAccess<LookUI, TextMesh>("textRIcon");
        private static readonly AccessTools.FieldRef<LookUI, Renderer> mouseRIcon = AccessTools.FieldRefAccess<LookUI, Renderer>("mouseRIcon");
        private static LookUI owner; private static TextMesh[] boxes; private static Vector3 lastLine, lineStep;
        internal static TextMesh[] Boxes => boxes;
        internal static string BraceKey() => RodKeys.BraceName();
        internal static void Show(LookUI ui, PickupableItem item)
        {
            var held = item as ShipItem;
            if (!global::Settings.controlsTextEnabled || !held || !held.sold || held.nailed || !(WoodPoles.IsPole(held) || WoodPlanks.IsPlank(held))) return;
            bool pole = WoodPoles.IsPole(held);
            var lines = Rules.RodHintLines(pole, WoodPlanks.EndMode(held), PoleCarry.Carries(held), BraceKey(), RodKeys.LengthPair(pole), RodKeys.WidthPair(pole), RodKeys.ThickPair());
            var text = controlsText(ui); if (!text || !Make(ui)) return;
            text.text = string.Join("\n", lines.Select(l => l.what));
            for (int i = 0; i < boxes.Length; i++)
            {
                bool on = i < lines.Count; if (on && boxes[i].text != lines[i].key) boxes[i].text = lines[i].key;
                if (on) boxes[i].transform.localPosition = lastLine - lineStep * (lines.Count - 1 - i);
                if (boxes[i].gameObject.activeSelf != on) boxes[i].gameObject.SetActive(on);
            }
        }
        private static readonly AccessTools.FieldRef<LookUI, GoPointer> uiPointer = AccessTools.FieldRefAccess<LookUI, GoPointer>("pointer");
        private static ShipItem fixedFor; private static float fixedUntil; private static bool fixedOn;
        internal static void ShowPointed(LookUI ui, GoPointerButton button)
        {
            var rod = button as ShipItem;
            if (!global::Settings.controlsTextEnabled || !rod || rod != WoodPoles.Pointed(uiPointer(ui))) return;
            if (rod != fixedFor || Time.unscaledTime >= fixedUntil) { fixedFor = rod; fixedUntil = Time.unscaledTime + 1; fixedOn = PoleCarry.ThingsOn(rod); }
            if (fixedOn) return;
            bool pole = WoodPoles.IsPole(rod);
            var sizes = Rules.RodSizeLines(pole, RodKeys.LengthPair(pole), RodKeys.WidthPair(pole), RodKeys.ThickPair());
            var text = controlsText(ui); if (!text || !Make(ui)) return;
            var lines = Rules.PointedControlLines(text.text, sizes, out int n);
            text.text = string.Join("\n", lines);
            for (int i = 0; i < boxes.Length; i++)
            {
                bool on = i < n; if (on && boxes[i].text != sizes[i].key) boxes[i].text = sizes[i].key;
                if (on) boxes[i].transform.localPosition = lastLine - lineStep * (lines.Count - 1 - i);
                if (boxes[i].gameObject.activeSelf != on) boxes[i].gameObject.SetActive(on);
            }
        }
        internal static void Hide(LookUI ui)
        {
            if (ui != owner || boxes == null) return;
            foreach (var b in boxes) if (b && b.gameObject.activeSelf) b.gameObject.SetActive(false);
        }
        private static bool Make(LookUI ui)
        {
            if (owner == ui && boxes != null && boxes.All(b => b)) return true;
            var l = textLicon(ui); var r = textRIcon(ui); if (!l || !r) return false;
            lastLine = r.transform.localPosition; lineStep = r.transform.localPosition - l.transform.localPosition;
            var mouse = mouseRIcon(ui); string mousePath = mouse && mouse.transform != r.transform && mouse.transform.IsChildOf(r.transform) ? PathIn(r.transform, mouse.transform) : null;
            boxes = new TextMesh[4];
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
                vendor.RegisterShop(area); Fields.Set(area, "keeper", vendor);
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
            var keeper = source.GetShopkeeper(); if (keeper) Fields.Set(area, "keeper", keeper);
        }
    }
}
