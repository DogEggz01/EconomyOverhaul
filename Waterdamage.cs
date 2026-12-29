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
    using CargoConditionShared = CargoCondition;
    using CoverEventsShared = CoverEvents;
    using CoverDropWatcherShared = CoverDropWatcher;
    using TarpsShared = Tarps;
    using TarpClothShared = TarpCloth;
    using ConfigListShared = ConfigList;
    public static partial class Rules
    {
        private static readonly float[] CrackCuts = { .8471f, .5725f, .4824f, .3804f, .2941f, .2275f, .1647f, .1098f, .0745f, .0471f, .0353f };
        public static float CrackCut(int damagePercent)
        {
            if (damagePercent <= 0) return 2;
            float d = Math.Min(100, damagePercent) / 100f;
            if (d <= .1f) return CrackCuts[0] + (CrackCuts[1] - CrackCuts[0]) * (d - .01f) / .09f;
            float i = d * 10; int k = Math.Min(9, (int)i);
            return CrackCuts[k] + (CrackCuts[k + 1] - CrackCuts[k]) * (i - k);
        }
        public static int CrackGrain(string mesh) => mesh == "crate" ? 0 : mesh == "huge_crate" || mesh == "very_big_crate" ? 51 : -1;
        public static double ConditionFactor(double health, bool alcohol, bool exempt = false)
        {
            health = Clamp(health, 0, 100);
            return exempt || (alcohol ? health > 0 : health >= 90) ? 1 : alcohol ? .1 : .1 + health / 100;
        }
        public const double ImmersionPerHour = 12.5;
        public const double RainAtImmersionRate = 8;
        public const float RainThreshold = .1f;
        public const float RuinedCondition = 19.5f;
        public static bool Ruined(double health) => health < RuinedCondition;
        public const float DryingCeiling = 80, LuxuryDryingCeiling = 50;
        public static float Ceiling(int good) => Content.Good(good)?.Profile == PriceProfile.Luxury ? LuxuryDryingCeiling : DryingCeiling;
        public static bool CargoGood(int good) => Content.Good(good)?.Cargo == true;
        public const double ClearDayDryingPerHour = 30 / (11 + 13 * .75);
        public static float EffectiveRain(float raw) => float.IsNaN(raw) || float.IsInfinity(raw) || raw < RainThreshold ? 0 : raw;
        public const double ImmersionStart = .14;
        public static bool DamagingImmersion(double depth, double cargoHeight) => cargoHeight > 0 && depth > 0 && depth >= cargoHeight * ImmersionStart;
        public static double RainDamagePerHour(double rain, double exposed) =>
            ImmersionPerHour * Math.Max(0, rain) / RainAtImmersionRate * Clamp(exposed, 0, 1);
        public static double OpenDryingPerHour(double clouds, double hour)
        {
            bool day = hour >= 6 && hour < 17, cloudy = clouds > 2;
            return ClearDayDryingPerHour * (day ? (cloudy ? .75 : 1) : (cloudy ? .5 : .75));
        }
        public static double DryingPerHour(double exposed, double clouds, double hour) => Clamp(exposed, 0, 1) * OpenDryingPerHour(clouds, hour);
        public const double HalfLight = .2;
        public const int LanternCoverLeast = 20, LanternCoverMost = 90, LanternCoverDefault = 70, BigLanternCoverLess = 20, BigLanternPrefab = 133;
        public static int LanternCover(int option, bool big) => Math.Min(LanternCoverMost, Math.Max(LanternCoverLeast, option)) - (big ? BigLanternCoverLess : 0);
        public static double LanternDrying(int cover, double distance, double range) =>
            range > 0 && distance <= HalfLight * range ? 1 - Clamp(cover, 0, 100) / 100.0 : 0;
        public static readonly double[] WaterDamageSpeeds = { .25, .5, .75, 1 };
        public static readonly double[] DryingSpeeds = { 0, 1, 1.5, 2, 2.5, 3 };
        public static double WaterDamageSpeed(int choice) => WaterDamageSpeeds[Math.Max(0, Math.Min(WaterDamageSpeeds.Length - 1, choice))];
        public static double DryingSpeed(int choice, double waterDamageSpeed)
        {
            double speed = DryingSpeeds[Math.Max(0, Math.Min(DryingSpeeds.Length - 1, choice))];
            return speed > 0 ? speed : waterDamageSpeed;
        }
        public static float AdvanceCondition(float health, double gameHours, bool noDry, bool waterContact,
            bool damagingWater, double rain, bool coverKnown, double exposed, double clouds, double hour, float ceiling = DryingCeiling,
            double damageSpeed = 1, double dryingSpeed = 1, double lantern = 0)
        {
            gameHours = Math.Max(0, gameHours);
            double damage = ((damagingWater ? ImmersionPerHour : 0) + (coverKnown ? RainDamagePerHour(rain, exposed) : 0)) * Math.Max(0, damageSpeed);
            if (damage > 0) return (float)Math.Max(0, health - gameHours * damage);
            if (damagingWater || coverKnown && RainDamagePerHour(rain, exposed) > 0) return health;
            if (waterContact || rain > 0 || noDry || !coverKnown || Ruined(health) || health >= ceiling) return health;
            return (float)Math.Min(ceiling, health + gameHours * DryingPerHour(Math.Max(exposed, lantern), clouds, hour) * Math.Max(0, dryingSpeed));
        }
        public static bool WettingNow(bool damagingWater, double rain, bool coverKnown, double exposed) => damagingWater || coverKnown && rain > 0 && exposed > 0;
        public const float WaterHoldSeconds = 10;
        public static bool Opened(float units, float full) => full > 0 && units < full;
        public static bool OutOfTrade(bool opened, float health) => opened && health <= 0;
        public const int OpenedBarrelPrice = 25;
        public static readonly Color WetOutlineColor = new Color(.05f, .15f, .75f);
        public static readonly Color DryingOutlineColor = new Color(1, .75f, .1f);
        public static string HintSuffix(string description, string lookText, int percent, bool loan, int cover = -1, int damage = -1)
        {
            var lines = new List<string>(3);
            if (percent >= 0) lines.Add("Water Damage: " + percent.ToString(CultureInfo.InvariantCulture) + "%");
            if (cover >= 0) lines.Add("Cover: " + cover.ToString(CultureInfo.InvariantCulture) + "%");
            if (damage >= 0) lines.Add("Cargo Damage: " + damage.ToString(CultureInfo.InvariantCulture) + "%");
            if (loan) lines.Add("Respondentia");
            if (lines.Count == 0) return "";
            int look = TextLines(lookText), own = TextLines(description);
            int padding = Math.Max(1, look - own + 1) + Math.Max(0, lines.Count - 2);
            if (look >= 2) padding = Math.Max(padding, 3 + (lines.Count - 1) + ((look - 2) * 10 + 2) / 3 - Math.Max(1, own) + 1);
            return new string('\n', padding) + string.Join("\n", lines);
        }
        private static int TextLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int lines = 1; foreach (char c in text) if (c == '\n') lines++;
            return lines;
        }

        public const float TarpFullHealth = 100, TarpWearPerDay = 10;
        public static float RepairedHealth(float tarp, float pack) =>
            Math.Min(TarpFullHealth, Math.Max(0, Finite(tarp)) + Math.Max(0, Finite(pack)));
        public static float TarpHealth(float startHealth, double startClock, double now, bool wearing) =>
            (float)Clamp(wearing ? Finite(startHealth) - TarpWearPerDay * Math.Max(0, now - startClock) : Finite(startHealth), 0, TarpFullHealth);
        private static float Finite(float x) => float.IsNaN(x) || float.IsInfinity(x) ? 0 : x;
        public const float TarpRainPerArea = .2f / 31.84f, TarpRainShipCap = .2f;
        public static float TarpRain(float topArea, float sky) => TarpRainPerArea * Math.Max(0, Finite(topArea)) * Math.Max(0, Math.Min(1, Finite(sky)));
        public static float ShipTarpRain(IEnumerable<float> cuts) => Math.Min(TarpRainShipCap, cuts.Sum(c => Math.Max(0, Finite(c))));
        public const string TarpDefault = "Default gray", TarpCustom = "Custom Color", TarpWeathered = "Weathered grey", TarpCode = "Colour code";
        public static readonly string[] SailColourNames = { "Grey", "Brick red", "Terracotta", "Umber", "Plum", "Dark red", "Ochre", "Sand", "Light blue", "Blue",
            "Navy", "Light grey", "Pale rose", "Sage", "Slate", "Dusty brown", "Charcoal", "White", "Grey teal", "Sky blue", "Turquoise", "Green", "Pink", "Lavender" };
        public static readonly string[] TarpColourChoices = new[] { TarpDefault }.Concat(SailColourNames.Select((n, i) => "Sail colour " + (i + 1) + ": " + n)).Concat(new[] { TarpCustom }).ToArray();
        public static string TarpChoice(string value) => value == TarpWeathered ? TarpDefault : value == TarpCode ? TarpCustom : Array.IndexOf(TarpColourChoices, value) > 0 ? value : TarpDefault;
        public static int TarpSailColour(string choice)
        {
            int i = Array.IndexOf(TarpColourChoices, TarpChoice(choice));
            return i <= 0 ? -1 : i == TarpColourChoices.Length - 1 ? -2 : i - 1;
        }
        public static string TarpCodeText(string code) { var s = (code ?? "").Trim(); return s.StartsWith("#", StringComparison.Ordinal) ? s : "#" + s; }
        public static string TarpColourOf(string choice, string code)
        {
            int i = TarpSailColour(choice);
            return i == -1 ? "" : i == -2 ? TarpCodeText(code).ToUpperInvariant() : (i + 1).ToString(CultureInfo.InvariantCulture);
        }
        public static string NextTarpColour(string colour, string choice, string code, out string nextChoice)
        {
            nextChoice = TarpChoice(choice);
            string now = TarpColourOf(nextChoice, code);
            if (colour != now) return now;
            nextChoice = TarpColourChoices[(Array.IndexOf(TarpColourChoices, nextChoice) + 1) % TarpColourChoices.Length];
            return TarpColourOf(nextChoice, code);
        }
        public static int TearSeed(float[] sides)
        {
            int seed = 17;
            foreach (int s in sides.Select(x => (int)Math.Round((double)(x * 10))).OrderBy(x => x)) seed = unchecked(seed * 31 + s);
            return seed;
        }
        public const float TarpTie = .01f;
        public static int TarpClaim(IList<(float h, bool end, float dist)> c)
        {
            if (c == null || c.Count == 0) return -1;
            float top = c.Max(x => x.h); int best = -1;
            for (int i = 0; i < c.Count; i++)
            {
                if (c[i].h < top - TarpTie) continue;
                if (best < 0 || c[i].end && !c[best].end || c[i].end == c[best].end && c[i].dist < c[best].dist) best = i;
            }
            return best;
        }

        public static int WaterHintPercent(float health) => Mathf.RoundToInt(100 - Mathf.Clamp(health, 0, 100));
        public static bool FragileGood(int good) => Content.Good(good)?.Fragile == true;
        public static float FragileDamage(float impact, float hullAdded) => Math.Min(100, Math.Max(0, impact) + Math.Max(0, hullAdded) * 250);
        public static int DamagePercent(float impact) => Mathf.RoundToInt(Mathf.Clamp(impact, 0, 100));
        public static float IntactFactor(float impact) => (100 - Mathf.Clamp(impact, 0, 100)) / 100f;
    }

    internal static class WaterEntry
    {
        internal static class CargoCondition
        {
            internal static List<CargoConditionShared> Active => CargoConditionShared.Active;
            internal static HashSet<int> LiquidCargo => CargoConditionShared.LiquidCargo;
            internal static CargoState Track(ShipItem item) => CargoConditionShared.Track(item);
            internal static bool WaterProof(int good) => CargoConditionShared.WaterProof(good);
            internal static float Health(ShipItem item) => CargoConditionShared.Health(item);
            internal static float Factor(ShipItem item) => CargoConditionShared.Factor(item);
            internal static void Factors(ShipItem item, out float water, out float intact) => CargoConditionShared.Factors(item, out water, out intact);
            internal static float Impact(ShipItem item) => CargoConditionShared.Impact(item);
        }
        internal static class CoverEvents
        {
            internal static void RecheckBeneath(ShipItem top, Bounds topBounds) => CoverEventsShared.RecheckBeneath(top, topBounds);
            internal static Bounds WorldBounds(ShipItem item) => CoverEventsShared.WorldBounds(item);
        }
        internal static class CoverDropWatcher
        {
            internal static void Attach(ShipItem item) => CoverDropWatcherShared.Attach(item);
        }
        internal static class Tarps
        {
            internal static GameObject PackTemplate => TarpsShared.PackTemplate;
            internal static bool Registered => TarpsShared.Registered;
            internal static void Register(PrefabsDirectory directory) => TarpsShared.Register(directory);
            internal static BoatEmbarkCollider Link(Transform frame) => TarpsShared.Link(frame);
            internal static int UntieFrom(ShipItem item) => TarpsShared.UntieFrom(item);
            internal static void AddStock(ShopArea area) => TarpsShared.AddStock(area);
        }
        internal static class TarpCloth
        {
            internal static int PoleMoved(ShipItem pole, bool leaving) => TarpClothShared.PoleMoved(pole, leaving);
        }
        internal static class ConfigList
        {
            internal static void Draw(BepInEx.Configuration.ConfigEntry<string> entry, string[] choices, string was, ref bool open, BepInEx.Configuration.ConfigEntry<string> code, string custom) =>
                ConfigListShared.Draw(entry, choices, was, ref open, code, custom);
        }
    }

    public sealed class WaterHoldClock
    {
        private float left; private bool wasWoken;
        public bool Holding => left > 0;
        public void Step(float seconds, bool starting, bool justWoke)
        {
            if (starting || justWoke && !wasWoken) left = Rules.WaterHoldSeconds;
            else if (left > 0) left = Math.Max(0, left - Math.Max(0, seconds));
            wasWoken = justWoke;
        }
    }
    internal static class WaterHold
    {
        private static readonly WaterHoldClock clock = new WaterHoldClock();
        private static int frame = -1; private static float last;
        internal static bool Active => clock.Holding;
        internal static void Step()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            clock.Step(Time.time - last, GameState.currentlyLoading || GameState.justStarted, GameState.justWokeUp); last = Time.time;
        }
    }

    [Serializable] public sealed partial class CargoState
    {
        public int id, prefab, good, parent;
        public string name;
        public float health = 100;
        [NonSerialized] public int exposure;
        public byte[] stainHistory;
        public bool goldLoan;
        public bool loan;
        public int region, principal, interest;
        public double reservation, rate;
        public int fxCurrency;
        public double fxPressure;
        [System.Runtime.Serialization.OptionalField] public float impact;
        [System.Runtime.Serialization.OptionalField] public bool fragile;
        [System.Runtime.Serialization.OptionalField] public bool opened;
    }
    internal sealed class CargoManager : MonoBehaviour
    {
        private const float TurnSeconds = 2, NearSeconds = .5f;
        private const int PaintsAFrame = 4;
        private static int paints;
        private static CargoManager instance;
        private static readonly List<CargoCondition> busy = new List<CargoCondition>();
        private int next; private float due, nearAt;
        internal static double Hours { get; private set; }
        internal static void Ensure()
        {
            if (instance) return;
            var o = new GameObject(Plugin.Namespace + " cargo manager"); DontDestroyOnLoad(o); instance = o.AddComponent<CargoManager>();
        }
        internal static bool Paint() => paints-- > 0;
        internal static void Watch(CargoCondition cargo) => busy.Add(cargo);
        internal static void Unwatch(CargoCondition cargo) => busy.Remove(cargo);
        private void LateUpdate()
        {
            WaterHold.Step();
            if (!World.Ready || World.Loading || Startup.BlocksGameplay || GameState.currentlyLoading) return;
            if (Time.unscaledTime >= nearAt) { nearAt = Time.unscaledTime + NearSeconds; Near(); }
            bool water = Settings.WaterEnabled && !GameState.loadingBoatLocalItems && GameState.loadingScenes == 0, sun = water && Sun.sun && !Sun.SunPaused();
            if (sun && !WaterHold.Active) Hours += (double)Time.deltaTime * Mathf.Max(0, Sun.sun.timescale);
            paints = PaintsAFrame;
            if (water)
                for (int i = busy.Count - 1; i >= 0; i--)
                {
                    var cargo = busy[i]; bool stay = false;
                    try { stay = cargo.Step(sun); }
                    finally { if (!stay) { cargo.Watched = false; busy.RemoveAt(i); } }
                }
            var all = CargoCondition.Active;
            for (due = Mathf.Min(all.Count, due + all.Count * Time.deltaTime / TurnSeconds); due >= 1; due--)
            {
                if (next >= all.Count) next = 0;
                all[next++].Turn(sun);
            }
        }
        private static void Near()
        {
            CargoCondition looked = null; var all = CargoCondition.Active;
            for (int i = 0; i < all.Count; i++)
            {
                var item = all[i].Item; if (!item.IsLookedAt() && !item.held) continue;
                all[i].CheckOpened(); all[i].RefreshHint();
                if (item.IsLookedAt()) looked = all[i];
            }
            WetOutline.Show(looked);
        }
    }
    public sealed partial class CargoCondition : MonoBehaviour
    {
        internal static readonly List<CargoCondition> Active = new List<CargoCondition>();
        private int place = -1;
        internal bool Watched;
        private static readonly HashSet<int> Immune = Content.GoodSet(g => g.WaterProof);
        internal static readonly HashSet<int> LiquidCargo = Content.GoodSet(g => g.Liquid);
        private const int CoverGrid = 5;
        private static readonly int[] CoverFirst = { 0, 4, 20, 24, 12 };
        private const float CoverRayHeight = 15;
        private const int PlayerOnlyLayers = 1 << 12;
        private const float MoveRecheck = 100;
        private bool moveRecheck;
        private Vector3 moveFrom;
        private float coveredFraction;
        private bool[] coveredCells;
        private int coverRecheckAt;
        private bool settled, resting, moved, leftRechecked;
        private List<CargoCondition> beneath, left;
        private float leftAt;
        private ShipItem item;
        private SaveablePrefab save;
        private CargoState state;
        private Renderer[] geometry;
        private CargoStainHistory history;
        private readonly List<CargoWetVolume> wetVolumes = new List<CargoWetVolume>(8);
        private float sampledSeaHeight;
        private bool seaSampleValid;
        private readonly List<AppearanceBinding> appearance = new List<AppearanceBinding>();
        private float visualHealth = -1;
        private int partsCount = -1, seaFrames;
        private const int SeaFrames = 5, SeaFramesMost = 15;
        private Vector3 seaAt;
        private MeshRenderer look;
        private bool unpainted, paint;
        private MeshRenderer[] sourceParts;
        private readonly List<MeshRenderer> partsFound = new List<MeshRenderer>(), partsKept = new List<MeshRenderer>();
        private readonly List<Material> partMaterials = new List<Material>();
        private Dictionary<MeshRenderer, bool> ownCache;
        private double hoursAt;
        private readonly SampleHeightHelper seaHeight = new SampleHeightHelper();
        private Transform exposureBoat;
        private Vector3 exposurePosition;
        private Quaternion exposureRotation;
        private float exposureSettling;
        private bool exposurePoseKnown;
        private string suffix;
        internal bool Wetting { get; private set; }
        internal bool Drying { get; private set; }
        private double lanternShare; private int lanternsSeen = -1;
        private Bounds? localBox;
        private double LanternShare()
        {
            if (lanternsSeen == Lanterns.Version) return lanternShare;
            if (localBox == null) localBox = LocalMeshBounds();
            lanternShare = Lanterns.Drying(transform, localBox.Value); lanternsSeen = Lanterns.Version;
            return lanternShare;
        }
        private string hintBase, hintDescription;
        private string hintLookText;
        private int hintPercent = -2, hintCover = -2, hintDamage = -2;
        private bool hintLoan;
        private sealed class AppearanceBinding
        {
            internal MeshRenderer renderer;
            internal Mesh mesh;
            internal Material[] originals, owned;
        }
        private void Awake() { item = GetComponent<ShipItem>(); save = GetComponent<SaveablePrefab>(); bottle = item as ShipItemBottle; crate = item as ShipItemCrate; look = GetComponent<MeshRenderer>(); }
        internal ShipItem Item => item;
        private ShipItemBottle bottle;
        private ShipItemCrate crate;
        private float fullUnits = -1;
        private bool WaterOff => state != null && (Immune.Contains(state.good) || state.opened);
        private float FullUnits()
        {
            var directory = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null;
            var prefab = save && directory != null && save.prefabIndex >= 0 && save.prefabIndex < directory.Length ? directory[save.prefabIndex] : null;
            if (!prefab) return 0;
            if (bottle) { var p = prefab.GetComponent<ShipItemBottle>(); return p ? p.health : 0; }
            if (crate) { var p = prefab.GetComponent<ShipItemCrate>(); return p ? p.amount : 0; }
            return 0;
        }
        internal void CheckOpened()
        {
            if (state == null || state.opened || !bottle && !crate) return;
            if (fullUnits < 0) fullUnits = FullUnits();
            if (!Rules.Opened(bottle ? bottle.health : crate.amount, fullUnits)) return;
            state.opened = true; coverRecheckAt = 0; Wetting = Drying = false; RefreshAppearance(); RefreshHint();
        }
        internal Bounds WorldBounds => Bounds();
        internal float CoveredFraction => coveredFraction;
        internal bool CoverRecheckPending => coverRecheckAt != 0;
        private void OnEnable()
        {
            CargoManager.Ensure();
            if (place < 0) { place = Active.Count; Active.Add(this); }
            hoursAt = CargoManager.Hours; Watch();
        }
        private void Leave()
        {
            if (Watched) { Watched = false; CargoManager.Unwatch(this); }
            if (place < 0) return;
            var last = Active[Active.Count - 1]; Active[place] = last; last.place = place; Active.RemoveAt(Active.Count - 1); place = -1;
        }
        internal void Watch() { if (Watched || place < 0) return; Watched = true; CargoManager.Watch(this); }
        private void OnBecameVisible() { if (!unpainted) return; unpainted = false; paint = true; Watch(); }
        private static Vector3 Real(Vector3 p) => FloatingOriginManager.instance ? FloatingOriginManager.instance.ShiftingPosToRealPos(p) : p;
        private void OnDisable() { history?.Flush(); Leave(); RecheckLeft(); }
        private void Start() { Restore(); }
        internal static CargoState Track(ShipItem item)
        {
            if (!item || !item.GetComponent<Good>()) return null;
            var save = item.GetComponent<SaveablePrefab>();
            if (!save || save.instanceId == 0) return null;
            int g = PrefabsDirectory.ItemToGoodIndex(save.prefabIndex);
            if (!Rules.CargoGood(g)) return null;
            var component = item.GetComponent<CargoCondition>() ?? item.gameObject.AddComponent<CargoCondition>();
            if (!World.Ready || World.Loading || World.Removed.Contains(save.instanceId)) return null;
            if (!World.Cargo.TryGetValue(save.instanceId, out var record))
            {
                record = new CargoState { id = save.instanceId, prefab = save.prefabIndex, good = g,
                    parent = save.GetParentObject(), name = item.name };
                World.Cargo.Add(record.id, record); World.State.cargo.Add(record);
            }
            component.state = record; return record;
        }
        internal void Restore()
        {
            if (!World.Ready || World.Loading) return;
            var restored = Track(item); if (restored == null) return;
            if (history != null && !history.BelongsTo(restored)) { history.Dispose(); history = null; }
#pragma warning disable SW059
            state = restored;
#pragma warning restore SW059
            state.health = Mathf.Clamp(state.health, 0, 100); ClearExposure();
            CaptureParent(); CheckOpened(); RefreshAppearance();
        }
        internal void CaptureParent()
        {
            if (state == null || !save) return;
            int p = save.GetParentObject();
            if (p != -2 && p != -3) state.parent = p;
        }
        internal void PrepareSave() { history?.Flush(); CaptureParent(); }
        private Bounds LocalMeshBounds()
        {
            if (geometry == null) geometry = SourceRenderers();
            Bounds local = new Bounds(Vector3.zero, Vector3.zero); bool found = false;
            foreach (var renderer in geometry)
            {
                if (!renderer) continue;
                var filter = renderer.GetComponent<MeshFilter>(); if (!filter || !filter.sharedMesh) continue;
                var b = filter.sharedMesh.bounds; var matrix = transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(x,y,z)));
                    if (!found) { local = new Bounds(p, Vector3.zero); found = true; } else local.Encapsulate(p);
                }
            }
            return found ? local : new Bounds(Vector3.zero, Vector3.one);
        }
        private void EnsureHistory() { if (history == null) history = new CargoStainHistory(state, LocalMeshBounds()); }
        internal static bool WaterProof(int good) => Immune.Contains(good);
        internal static float Health(ShipItem item)
        {
            if (!Settings.WaterEnabled || !item) return 100;
            var save = item.GetComponent<SaveablePrefab>();
            return save && World.Cargo.TryGetValue(save.instanceId, out var c) ? c.health : 100;
        }
        internal static float Factor(ShipItem item) { Factors(item, out float water, out float intact); return water * intact; }
        internal static void Factors(ShipItem item, out float water, out float intact)
        {
            water = intact = 1;
            if (!item) return;
            var save = item.GetComponent<SaveablePrefab>();
            if (!save || !World.Cargo.TryGetValue(save.instanceId, out var c)) return;
            if (Settings.WaterEnabled) water = (float)Rules.ConditionFactor(c.health, LiquidCargo.Contains(c.good), Immune.Contains(c.good) || c.opened);
            if (Fragile(item, c)) intact = Rules.IntactFactor(c.impact);
        }
        internal static bool OutOfTrade(ShipItem item)
        {
            if (!Settings.WaterEnabled || !item) return false;
            var save = item.GetComponent<SaveablePrefab>();
            return save && World.Cargo.TryGetValue(save.instanceId, out var c) && Rules.OutOfTrade(c.opened, c.health);
        }
        internal static bool Fragile(ShipItem item, CargoState c)
        {
            if (c == null || !Settings.FragileEnabled) return false;
            if (Rules.FragileGood(c.good) || c.fragile) return true;
            return FragileMission(c, item ? item.GetComponent<Good>() : null);
        }
        private bool FragileNow()
        {
            if (state == null || !Settings.FragileEnabled) return false;
            if (Rules.FragileGood(state.good) || state.fragile) return true;
            if (!item) return FragileMission(state, null);
            if (!good) good = item.GetComponent<Good>();
            return FragileMission(state, good);
        }
        private Good good;
        private static partial bool FragileMission(CargoState c, Good g);
        internal static partial bool Delivered(int id);
        internal static float Impact(ShipItem item)
        {
            var save = item ? item.GetComponent<SaveablePrefab>() : null;
            return save && World.Cargo.TryGetValue(save.instanceId, out var c) && Fragile(item, c) ? c.impact : 0;
        }
        internal static void HullHit(BoatDamage hull, float added)
        {
            foreach (var c in Active)
            {
                if (!c || !c.item || c.state == null || !c.item.currentActualBoat || c.item.currentActualBoat.GetComponentInParent<BoatDamage>() != hull) continue;
                if (!Fragile(c.item, c.state)) continue;
                c.state.impact = Rules.FragileDamage(c.state.impact, added); c.RefreshHint(); c.RefreshAppearance();
            }
        }
        private bool Placed => item && save && item.sold && !item.held && save.currentCrateId == 0 &&
            item.GetCurrentInventorySlot() < 0 && item.itemRigidbodyC && save.GetParentObject() != -2 && save.GetParentObject() != -3;
        private Bounds Bounds()
        {
            if (geometry == null) geometry = SourceRenderers();
            var b = new Bounds(transform.position, Vector3.zero); bool found = false;
            foreach (var r in geometry)
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy || r.GetComponentInParent<ShipItem>() != item) continue;
                if (!found) { b = r.bounds; found = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }
        internal void ClearExposure()
        {
            if (state != null) state.exposure = 0;
            exposurePoseKnown = false; exposureSettling = seaFrames = 0; hoursAt = CargoManager.Hours;
            coveredFraction = 0; coveredCells = null; coverRecheckAt = 0; moveRecheck = false;
            RecheckLeft(); settled = resting = false; beneath = null; Watch();
        }
        private void RecheckLeft() { if (moved) CoverEvents.Recheck(left); moved = false; left = null; }
        private void UpdateExposure()
        {
            if (moved && !leftRechecked && Time.time - leftAt > 2) { leftRechecked = true; CoverEvents.Recheck(left); }
            var boat = item.currentActualBoat;
            var position = boat ? boat.InverseTransformPoint(transform.position) : Real(transform.position);
            var rotation = boat ? Quaternion.Inverse(boat.rotation) * transform.rotation : transform.rotation;
            if (!exposurePoseKnown || boat != exposureBoat || (position - exposurePosition).sqrMagnitude > .0025f ||
                Quaternion.Angle(rotation, exposureRotation) > 2)
            {
                state.exposure = 0; exposureSettling = 0; exposurePoseKnown = true; settled = false;
                exposureBoat = boat; exposurePosition = position; exposureRotation = rotation;
                if (resting) { resting = false; moved = true; leftRechecked = false; left = beneath; beneath = null; leftAt = Time.time; }
                return;
            }
            if (settled || (exposureSettling += Time.deltaTime) < .35f) return;
            settled = resting = true; lanternsSeen = -1;
            beneath = CoverEvents.Beneath(item, Bounds());
            if (moved) { RecheckLeft(); CoverEvents.Recheck(beneath); }
            Placement();
        }
        internal void RefreshSettings() { ClearExposure(); RefreshAppearance(); RefreshHint(); }
        internal void Placement()
        {
            if (!Settings.WaterEnabled || state == null || WaterOff || !Placed) return;
            ScanCover(full: false);
        }
        internal void RequestCoverRecheck() { if (state != null && state.exposure != 0) { coverRecheckAt = Time.frameCount + 1; Watch(); } }
        private void ScanCover(bool full, bool afterMove = false)
        {
            TarpCover.BeginScan();
            try { ScanCoverOnce(full, afterMove); }
            finally { TarpCover.EndScan(); }
        }
        private void ScanCoverOnce(bool full, bool afterMove)
        {
            var boat = item.currentActualBoat; var walk = item.currentWalkCol;
            Vector3 up = boat && boat.up.y > .7f ? boat.up : Vector3.up;
            moveRecheck = boat && !afterMove; if (moveRecheck) moveFrom = Real(boat.position);
            Bounds local = LocalMeshBounds();
            Matrix4x4 m = transform.localToWorldMatrix;
            var frame = CoverFrame.Of(m, local, up);
            const int excluded = PlayerOnlyLayers | (1 << 2) | (1 << 4) | (1 << 5) | (1 << 8) | (1 << 11) | (1 << 13) |
                (1 << 14) | (1 << 16) | (1 << 21) | (1 << 22) | (1 << 23) | (1 << 24) | (1 << 26) | (1 << 27);
            Physics.SyncTransforms();
            Vector3 walkUp = boat && walk ? walk.TransformDirection(boat.InverseTransformDirection(up)).normalized : up;
            var ends = OwnTops(frame, up, boat, walk, walkUp);
            bool Blocked(int n)
            {
                Vector3 p = ends[n].Value;
                return Covered(p, up, ~excluded, null) || Covered(p, up, 1 << 2, null, itemsOnly: true) ||
                    boat && walk && Covered(walk.TransformPoint(boat.InverseTransformPoint(p)), walkUp, ~PlayerOnlyLayers, walk) ||
                    TarpCover.CoverAbove(p, up, CoverRayHeight);
            }
            var rays = new bool[CoverGrid * CoverGrid];
            var first = CoverFirst.Where(n => ends[n].HasValue).ToArray();
            foreach (int n in first) rays[n] = Blocked(n);
            bool uniform = first.Length >= 2 && first.All(n => rays[n] == rays[first[0]]);
            int on = 0, covered = 0;
            for (int n = 0; n < rays.Length; n++)
            {
                if (!ends[n].HasValue) continue;
                if (Array.IndexOf(first, n) < 0) rays[n] = full || !uniform ? Blocked(n) : rays[first[0]];
                on++; if (rays[n]) covered++;
            }
            coveredFraction = covered / (float)Mathf.Max(1, on);
            bool offValue = ends[12].HasValue ? rays[12] : coveredFraction >= 1;
            for (int n = 0; n < rays.Length; n++) if (!ends[n].HasValue) rays[n] = offValue;
            coveredCells = frame.MapCells(rays, CoverGrid, local, m);
            state.exposure = coveredFraction >= 1 ? 1 : 2;
        }
        private Vector3?[] OwnTops(CoverFrame frame, Vector3 up, Transform boat, Transform walk, Vector3 walkUp)
        {
            var ends = new Vector3?[CoverGrid * CoverGrid];
            var copy = item.itemRigidbodyC;
            var shapes = copy ? copy.GetComponentsInChildren<Collider>().Where(c => c && c.enabled && !c.isTrigger).ToArray() : new Collider[0];
            bool aboard = boat && walk; bool any = false;
            for (int n = 0; n < ends.Length; n++)
            {
                Vector3 p = frame.Point(n % CoverGrid, n / CoverGrid, CoverGrid);
                if (shapes.Length == 0) { ends[n] = p; continue; }
                Vector3 from = aboard ? walk.TransformPoint(boat.InverseTransformPoint(p)) : p, dir = aboard ? walkUp : up;
                var ray = new Ray(from + dir * CoverRayHeight, -dir); float nearest = float.MaxValue; Vector3 hitPoint = default;
                foreach (var shape in shapes)
                    if (shape.Raycast(ray, out var hit, CoverRayHeight * 2) && hit.distance < nearest) { nearest = hit.distance; hitPoint = hit.point; }
                if (nearest == float.MaxValue) continue;
                ends[n] = (aboard ? boat.TransformPoint(walk.InverseTransformPoint(hitPoint)) : hitPoint) + up * .01f; any = true;
            }
            if (shapes.Length > 0 && !any)
                for (int n = 0; n < ends.Length; n++) ends[n] = frame.Point(n % CoverGrid, n / CoverGrid, CoverGrid);
            return ends;
        }
        private struct CoverFrame
        {
            internal Vector3 a, b, up;
            internal float minA, maxA, minB, maxB, top;
            internal static CoverFrame Of(Matrix4x4 m, Bounds local, Vector3 up)
            {
                var f = new CoverFrame { up = up, minA = float.MaxValue, maxA = float.MinValue,
                    minB = float.MaxValue, maxB = float.MinValue, top = float.MinValue };
                int vertical = 0;
                for (int i = 1; i < 3; i++)
                    if (Mathf.Abs(Vector3.Dot(((Vector3)m.GetColumn(i)).normalized, up)) >
                        Mathf.Abs(Vector3.Dot(((Vector3)m.GetColumn(vertical)).normalized, up))) vertical = i;
                f.a = Vector3.ProjectOnPlane(m.GetColumn((vertical + 1) % 3), up).normalized;
                f.b = Vector3.Cross(up, f.a);
                for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 w = m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z)));
                    float da = Vector3.Dot(w, f.a), db = Vector3.Dot(w, f.b);
                    f.minA = Mathf.Min(f.minA, da); f.maxA = Mathf.Max(f.maxA, da);
                    f.minB = Mathf.Min(f.minB, db); f.maxB = Mathf.Max(f.maxB, db);
                    f.top = Mathf.Max(f.top, Vector3.Dot(w, up));
                }
                return f;
            }
            internal Vector3 Point(int i, int j, int grid) =>
                a * Mathf.Lerp(minA, maxA, (i + .5f) / grid) + b * Mathf.Lerp(minB, maxB, (j + .5f) / grid) + up * (top + .01f);
            internal bool[] MapCells(bool[] rays, int grid, Bounds local, Matrix4x4 m)
            {
                var cells = new bool[CargoStainHistory.Cells];
                for (int n = 0; n < cells.Length; n++)
                {
                    Vector3 w = m.MultiplyPoint3x4(CargoStainHistory.CellPoint(local, n));
                    int i = Mathf.Clamp((int)((Vector3.Dot(w, a) - minA) / Mathf.Max(1e-4f, maxA - minA) * grid), 0, grid - 1);
                    int j = Mathf.Clamp((int)((Vector3.Dot(w, b) - minB) / Mathf.Max(1e-4f, maxB - minB) * grid), 0, grid - 1);
                    cells[n] = rays[i + grid * j];
                }
                return cells;
            }
        }
        private bool Covered(Vector3 target, Vector3 up, int mask, Transform required, bool itemsOnly = false)
        {
            foreach (var hit in Physics.RaycastAll(target + up * CoverRayHeight, -up, CoverRayHeight, mask, QueryTriggerInteraction.Ignore))
            {
                if (required && !hit.transform.IsChildOf(required)) continue;
                var copy = hit.collider.GetComponentInParent<ItemRigidbody>();
                if (itemsOnly && !copy) continue;
                if (hit.transform.IsChildOf(transform) || copy == item.itemRigidbodyC) continue;
                if (CoverEvents.NotCover(hit.collider)) continue;
                if (Refs.charController && hit.collider.transform.IsChildOf(Refs.charController.transform)) continue;
                return true;
            }
            return false;
        }
        internal void Turn(bool sun)
        {
            if (state == null || !World.Cargo.TryGetValue(save.instanceId, out var current) || current != state) Restore();
            if (state == null) return;
            CheckOpened();
            bool placed = Settings.WaterEnabled && Placed;
            if (sun && placed && !Watched) { UpdateExposure(); if (!settled || coverRecheckAt != 0) Watch(); }
            if (!placed || sun && (WaterOff || WaterHold.Active)) Wetting = Drying = false;
            if (!sun || !placed || WaterOff || WaterHold.Active) hoursAt = CargoManager.Hours;
            else
            {
                var b = Bounds();
                if (!item.currentActualBoat && NearSea(b)) { if (seaFrames == 0) { seaFrames = 1; seaAt = b.center; SampleSea(); } Watch(); return; }
                Advance(b, 0);
            }
            Show();
        }
        internal bool Step(bool sun)
        {
            if (paint && CargoManager.Paint()) { paint = false; history?.Flush(); RefreshAppearance(); }
            if (state == null || !Placed) { seaFrames = 0; return paint; }
            if (coverRecheckAt != 0 && Time.frameCount >= coverRecheckAt && state.exposure != 0) { coverRecheckAt = 0; ScanCover(full: true); }
            if (!sun) return true;
            UpdateExposure();
            if (seaFrames > 0)
            {
                if (item.currentActualBoat || WaterOff || WaterHold.Active) seaFrames = 0;
                else
                {
                    bool known = SampleSea(); seaFrames++;
                    if (known && seaFrames > SeaFrames || seaFrames >= SeaFramesMost)
                    {
                        var b = Bounds(); seaFrames = 0;
                        Advance(b, known ? Mathf.Max(0, sampledSeaHeight - b.min.y) : 0); Show();
                    }
                }
            }
            return paint || !settled || coverRecheckAt != 0 || seaFrames > 0;
        }
        private void Show()
        {
            bool seen = !look || !look.enabled || look.isVisible;
            if (history != null && (history.Full || seen && history.Shows)) history.Flush();
            if (seen) RefreshAppearance(); else unpainted = true;
            RefreshHint();
        }
        private void Advance(Bounds b, float depth)
        {
            double elapsedHours = CargoManager.Hours - hoursAt; hoursAt = CargoManager.Hours;
            var boat = item.currentActualBoat;
            if (moveRecheck && boat && state.exposure != 0 && (Real(boat.position) - moveFrom).sqrMagnitude > MoveRecheck * MoveRecheck)
                ScanCover(full: false, afterMove: true);
            wetVolumes.Clear();
            if (boat) depth = BoatWater.Depth(boat, b, wetVolumes, transform.localToWorldMatrix);
            else if (depth > 0) wetVolumes.Add(CargoWetVolume.Sea(sampledSeaHeight, transform.localToWorldMatrix));
            bool near = CargoWeather.Near(transform.position);
            float clouds = CargoWeather.Clouds, rain = near ? CargoWeather.Rain : 0;
            bool damagingWater = Rules.DamagingImmersion(depth, b.size.y);
            double hour = Sun.sun.localTime;
            bool coverKnown = state.exposure != 0;
            double exposed = coverKnown ? 1 - coveredFraction : 0;
            Wetting = Rules.WettingNow(damagingWater, rain, coverKnown, exposed);
            double damageSpeed = Settings.WaterDamageSpeed, dryingSpeed = Settings.DryingSpeed;
            double waterDamage = damagingWater ? elapsedHours * Rules.ImmersionPerHour * damageSpeed : 0;
            double rainDamage = coverKnown && exposed > 0 ? elapsedHours * Rules.RainDamagePerHour(rain, 1) * damageSpeed : 0;
            bool mayDry = near && !LiquidCargo.Contains(state.good) && !Rules.Ruined(state.health) && depth <= 0 && coverKnown && rain == 0;
            double lantern = mayDry ? LanternShare() : 0;
            bool canDry = mayDry && exposed > 0;
            double openRate = Rules.OpenDryingPerHour(clouds, hour) * dryingSpeed;
            double dryOpen = canDry ? elapsedHours * openRate : 0, dryLantern = elapsedHours * openRate * lantern;
            if (waterDamage > 0 || rainDamage > 0 || history != null && (canDry || dryLantern > 0))
            {
                EnsureHistory();
                history.Accumulate(wetVolumes, waterDamage, rainDamage, dryOpen, coveredCells, transform.localToWorldMatrix, b, dryLantern);
            }
            float before = state.health;
            state.health = Rules.AdvanceCondition(state.health, elapsedHours, LiquidCargo.Contains(state.good) || !near, depth > 0,
                damagingWater, rain, coverKnown, exposed, clouds, hour, Rules.Ceiling(state.good), damageSpeed, dryingSpeed, lantern);
            Drying = state.health > before;
            CaptureParent();
        }
        private static bool NearSea(Bounds bounds) => OceanRenderer.Instance && bounds.min.y <= OceanRenderer.Instance.transform.position.y + 5;
        private bool SampleSea() { seaHeight.Init(seaAt, .2f); return seaSampleValid = seaHeight.Sample(out sampledSeaHeight); }
        internal void RefreshHint()
        {
            if (!item || state == null) return;
            int percent = Settings.WaterEnabled && Settings.WaterHintEnabled && !WaterOff
                ? Rules.WaterHintPercent(state.health) : -1;
            int cover = Settings.WaterEnabled && Settings.CoverHintEnabled && !WaterOff && state.exposure != 0
                ? Mathf.RoundToInt(100 * Mathf.Clamp01(coveredFraction)) : -1;
            int damage = Settings.CargoDamageHintEnabled && FragileNow() ? Rules.DamagePercent(state.impact) : -1;
            if (hintPercent == percent && hintCover == cover && hintDamage == damage && hintLoan == state.loan && item.description == hintDescription && hintLookText == item.lookText) return;
            if (!string.IsNullOrEmpty(suffix) && item.description != null && item.description.EndsWith(suffix, StringComparison.Ordinal))
                item.description = item.description.Substring(0, item.description.Length - suffix.Length);
            hintBase = item.description;
            suffix = Rules.HintSuffix(hintBase, item.lookText, percent, state.loan, cover, damage);
            hintDescription = item.description = (hintBase ?? "") + suffix;
            hintLookText = item.lookText;
            hintPercent = percent; hintCover = cover; hintDamage = damage; hintLoan = state.loan;
        }
        internal void KeepHint()
        {
            if (string.IsNullOrEmpty(suffix) || item.description == hintDescription) return;
            if (item.description == hintBase) item.description = hintDescription; else RefreshHint();
        }
        internal void RefreshAppearance()
        {
            if (state == null) return;
            float health = Settings.WaterEnabled && !WaterOff ? state.health : 100;
            if (health >= 100 && appearance.Count == 0 && sourceParts != null && partsCount == transform.hierarchyCount && !(state.impact > 0 && FragileNow()))
            { visualHealth = 100; return; }
            var sources = SourceRenderers();
            int grain = state.impact > 0 && FragileNow() ? CargoStainMaterial.CrackGrain(sources) : -1;
            var cracks = grain >= 0 ? CargoStainMaterial.CrackTexture() : null;
            bool looked = health < 100 || cracks;
            bool stale = !BindingsMatch(sources);
#pragma warning disable SW059
            if (stale)
            {
                ReleaseBindings(); geometry = sources;
                if (looked) BindSources(sources);
            }
            else geometry = sources;
            if (!looked)
            {
                ReleaseBindings(); geometry = sources;
                visualHealth = 100; return;
            }
#pragma warning restore SW059
            if (appearance.Count == 0 || !AnyOwnedMaterial())
            { visualHealth = -1; return; }
            EnsureHistory();
            if (!history.Texture || history.Dirty && AnyVisible()) history.Upload();
            Vector3 size = history.LocalBounds.size;
            foreach (var binding in appearance)
            {
                for (int i = 0; i < binding.owned.Length; i++)
                {
                    var material = binding.owned[i]; if (!material) continue;
                    material.SetTexture(CargoStainMaterial.HistoryId,history.Texture);
                    material.SetTexture(CargoStainMaterial.NoiseId,CargoStainMaterial.Noise);
                    material.SetMatrix(CargoStainMaterial.MatrixId,transform.worldToLocalMatrix * binding.renderer.transform.localToWorldMatrix);
                    material.SetVector(CargoStainMaterial.MinId,history.LocalBounds.min);
                    material.SetVector(CargoStainMaterial.SizeId,new Vector4(1/Mathf.Max(.001f,size.x),1/Mathf.Max(.001f,size.y),1/Mathf.Max(.001f,size.z),0));
                    material.SetFloat(CargoStainMaterial.VisibleId,health <= 90 ? 1 : 0);
                    material.SetTexture(CargoStainMaterial.CrackId,cracks ? cracks : Texture2D.blackTexture);
                    material.SetFloat(CargoStainMaterial.CrackCutId,cracks ? Rules.CrackCut(Rules.DamagePercent(state.impact)) : 2);
                    material.SetFloat(CargoStainMaterial.CrackGrainId,Mathf.Max(0,grain));
                    material.SetFloat(CargoStainMaterial.CrackSeedId,Mathf.Repeat(state.id * .618034f,1));
                    material.SetColor(CargoStainMaterial.CrackColorId,CargoStainMaterial.CrackColor());
                }
            }
            visualHealth = health;
        }
        private bool AnyOwnedMaterial()
        {
            for (int n = 0; n < appearance.Count; n++)
            {
                var owned = appearance[n].owned; if (owned == null) continue;
                for (int i = 0; i < owned.Length; i++) if (owned[i]) return true;
            }
            return false;
        }
        private bool AnyVisible()
        {
            for (int n = 0; n < appearance.Count; n++) { var r = appearance[n].renderer; if (r && r.isVisible) return true; }
            return false;
        }
        private MeshRenderer[] SourceRenderers()
        {
            GetComponentsInChildren(true, partsFound); partsKept.Clear();
            for (int i = 0; i < partsFound.Count; i++) { var r = partsFound[i]; if (r && r.GetComponentInParent<ShipItem>() == item && Own(r) && Opaque(r)) partsKept.Add(r); }
            partsCount = transform.hierarchyCount;
            if (sourceParts != null && sourceParts.Length == partsKept.Count)
            {
                bool same = true;
                for (int i = 0; i < partsKept.Count && same; i++) same = sourceParts[i] == partsKept[i];
                if (same) return sourceParts;
            }
            return sourceParts = partsKept.ToArray();
        }
        private HashSet<string> ownParts;
        internal const int WetQueue = 1999;
        private bool Own(MeshRenderer r)
        {
            if (ownParts == null)
            {
                ownParts = new HashSet<string>();
                var directory = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null;
                var prefab = save && directory != null && save.prefabIndex >= 0 && save.prefabIndex < directory.Length ? directory[save.prefabIndex] : null;
                if (prefab) foreach (var part in prefab.GetComponentsInChildren<MeshRenderer>(true)) ownParts.Add(PartPath(prefab.transform, part.transform));
            }
            if (ownParts.Count == 0) return true;
            if (ownCache == null) ownCache = new Dictionary<MeshRenderer, bool>();
            if (!ownCache.TryGetValue(r, out bool own)) ownCache[r] = own = ownParts.Contains(PartPath(transform, r.transform));
            return own;
        }
        private static string PartPath(Transform root, Transform part)
        {
            var path = ""; for (; part && part != root; part = part.parent) path = "/" + part.name + path;
            return path;
        }
        private bool Opaque(MeshRenderer r)
        {
            for (int n = 0; n < appearance.Count; n++)
            {
                if (appearance[n].renderer != r) continue;
                var originals = appearance[n].originals;
                for (int i = 0; i < originals.Length; i++) if (originals[i] && originals[i].renderQueue > 2000) return false;
                return true;
            }
            r.GetSharedMaterials(partMaterials);
            for (int i = 0; i < partMaterials.Count; i++) if (partMaterials[i] && partMaterials[i].renderQueue > 2000) return false;
            return true;
        }
        private bool BindingsMatch(MeshRenderer[] sources)
        {
            if (appearance.Count != sources.Length) return false;
            for (int n = 0; n < sources.Length; n++)
            {
                var binding = appearance[n]; var r = sources[n];
                if (!binding.renderer || binding.renderer != r) return false;
                var filter = r.GetComponent<MeshFilter>(); Mesh mesh = filter ? filter.sharedMesh : null;
                if (binding.mesh != mesh) return false;
                r.GetSharedMaterials(partMaterials);
                if (partMaterials.Count != binding.owned.Length) return false;
                for (int i = 0; i < partMaterials.Count; i++) if (partMaterials[i] != binding.owned[i]) return false;
            }
            return true;
        }
        private void BindSources(MeshRenderer[] sources)
        {
            foreach (var r in sources)
            {
                var filter = r.GetComponent<MeshFilter>(); var mesh = filter ? filter.sharedMesh : null;
                var original = r.sharedMaterials; var owned = new Material[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    var source = original[i];
                    if (source) { owned[i] = new Material(source) { shader = CargoStainMaterial.Shader, name = source.name + (" (" + Plugin.Namespace + " instance)") }; owned[i].renderQueue = WetQueue; }
                }
                var binding = new AppearanceBinding { renderer = r, mesh = mesh, originals = original, owned = owned };
                r.sharedMaterials = owned;
                var installed = r.materials;
                for (int i = 0; i < owned.Length; i++)
                    if (owned[i] && (i >= installed.Length || owned[i] != installed[i])) Destroy(owned[i]);
                binding.owned = installed;
                appearance.Add(binding);
            }
            geometry = sources;
        }
        private void ReleaseBindings()
        {
            foreach (var binding in appearance)
            {
                var r = binding.renderer;
                if (r)
                {
                    var current = r.sharedMaterials; bool changed = false;
                    int count = Math.Min(current.Length, Math.Min(binding.owned?.Length ?? 0, binding.originals?.Length ?? 0));
                    for (int i = 0; i < count; i++)
                        if (current[i] == binding.owned[i]) { current[i] = binding.originals[i]; changed = true; }
                    if (changed) r.sharedMaterials = current;
                }
                if (binding.owned != null) foreach (var material in binding.owned) if (material) Destroy(material);
            }
            appearance.Clear();
        }
        private void OnDestroy()
        {
            Leave();
            ReleaseBindings();
            history?.Dispose(); history = null;
        }
    }
    internal static class BoatWater
    {
        private static readonly List<BoatDamageWater> waters = new List<BoatDamageWater>();
        private static readonly Dictionary<Mesh, Tuple<Vector3[], int[]>> meshes = new Dictionary<Mesh, Tuple<Vector3[], int[]>>();
        internal static void Register(BoatDamageWater water) { if (!waters.Contains(water)) waters.Add(water); }
        private static Vector3[] clip = new Vector3[8], clipped = new Vector3[8];
        internal static float Depth(Transform boat, Bounds cargo, List<CargoWetVolume> contacts = null, Matrix4x4 cargoToWorld = default)
        {
            if (!boat) return 0;
            var damage = boat.GetComponentInParent<BoatDamage>();
            if (!damage) return 0;
            float depth = 0;
            for (int i = waters.Count - 1; i >= 0; i--)
            {
                var w = waters[i]; if (!w) { waters.RemoveAt(i); continue; }
                if (w.damage != damage) continue;
                var r = w.GetComponent<MeshRenderer>(); var f = w.GetComponent<MeshFilter>();
                if (!r || !r.enabled || !w.gameObject.activeInHierarchy || !f || !f.sharedMesh) continue;
                Bounds wb = r.bounds;
                if (cargo.max.x < wb.min.x || cargo.min.x > wb.max.x || cargo.max.z < wb.min.z || cargo.min.z > wb.max.z) continue;
                if (!meshes.TryGetValue(f.sharedMesh, out var data)) meshes.Add(f.sharedMesh, data = WaterGeometry.Read(f.sharedMesh));
                for (int n = 0; n < data.Item2.Length; n += 3)
                {
                    Vector3 a = w.transform.TransformPoint(data.Item1[data.Item2[n]]), b = w.transform.TransformPoint(data.Item1[data.Item2[n + 1]]), c = w.transform.TransformPoint(data.Item1[data.Item2[n + 2]]);
                    if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < cargo.min.x || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > cargo.max.x ||
                        Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < cargo.min.z || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > cargo.max.z) continue;
                    clip[0] = a; clip[1] = b; clip[2] = c;
                    int count = Clip(Clip(Clip(Clip(3, 0, cargo.min.x, true), 0, cargo.max.x, false), 2, cargo.min.z, true), 2, cargo.max.z, false);
                    bool above = false;
                    for (int k = 0; k < count; k++) { depth = Mathf.Max(depth, clip[k].y - cargo.min.y); above |= clip[k].y > cargo.min.y; }
                    if (contacts != null && above && Mathf.Abs(Vector3.Cross(b-a,c-a).y) > .000001f)
                        contacts.Add(CargoWetVolume.Triangle(a,b,c,cargoToWorld));
                }
            }
            return depth;
        }
        private static int Clip(int count, int axis, float bound, bool lower)
        {
            if (count == 0) return 0;
            int n = 0; Vector3 a = clip[count - 1];
            bool insideA = lower ? a[axis] >= bound : a[axis] <= bound;
            for (int i = 0; i < count; i++)
            {
                var b = clip[i]; bool insideB = lower ? b[axis] >= bound : b[axis] <= bound;
                if (insideA != insideB) clipped[n++] = Vector3.LerpUnclamped(a, b, (bound - a[axis]) / (b[axis] - a[axis]));
                if (insideB) clipped[n++] = b; a = b; insideA = insideB;
            }
            var swap = clip; clip = clipped; clipped = swap;
            return n;
        }
    }
    internal static class CargoWeather
    {
        private const float Reach = 1000;
        private static int frame = -1; private static float clouds, rain; private static Vector3 player; private static bool hasPlayer;
        private static void Read()
        {
            if (frame == Time.frameCount) return; frame = Time.frameCount;
            clouds = Weather.instance ? Fields.Get<WeatherParticlesSettings>(Weather.instance, "finalParticles").cloudDensity : 0;
            rain = Rules.EffectiveRain(GameState.rainIntensity);
            var t = Refs.observerMirror ? Refs.observerMirror.transform : null; hasPlayer = t; if (t) player = t.position;
        }
        internal static float Clouds { get { Read(); return clouds; } }
        internal static float Rain { get { Read(); return rain; } }
        internal static bool Near(Vector3 p) { Read(); return !hasPlayer || (p - player).sqrMagnitude <= Reach * Reach; }
    }
    internal static class Lanterns
    {
        private sealed class Lit { internal ShipItemLight item; internal Light light; internal bool big; }
        private static readonly List<Lit> lit = new List<Lit>();
        private static readonly AccessTools.FieldRef<ShipItemLight, Light> lightOf = AccessTools.FieldRefAccess<ShipItemLight, Light>("light");
        internal static int Version { get; private set; }
        internal static void Changed() => Version++;
        internal static void Switched(ShipItemLight item)
        {
            int at = lit.FindIndex(l => l.item == item);
            bool on = item && item.amount >= 1;
            if (!on) { if (at >= 0) { lit.RemoveAt(at); Version++; } return; }
            if (at >= 0) return;
            var light = lightOf(item); if (!light) return;
            var save = item.GetComponent<SaveablePrefab>();
            lit.Add(new Lit { item = item, light = light, big = save && save.prefabIndex == Rules.BigLanternPrefab }); Version++;
        }
        internal static void Moved(ShipItemLight item) { if (item && item.amount >= 1) Version++; }
        internal static double Drying(Transform cargo, Bounds local)
        {
            if (lit.Count == 0) return 0;
            double best = 0; int option = Settings.LanternCover; bool gone = false;
            for (int n = lit.Count - 1; n >= 0; n--)
            {
                var l = lit[n];
                if (!l.item || !l.light) { lit.RemoveAt(n); gone = true; continue; }
                if (!l.item.sold || !l.light.isActiveAndEnabled) continue;
                Vector3 p = l.light.transform.position, nearest = cargo.TransformPoint(local.ClosestPoint(cargo.InverseTransformPoint(p)));
                best = Math.Max(best, Rules.LanternDrying(Rules.LanternCover(option, l.big), Vector3.Distance(p, nearest), l.light.range));
            }
            if (gone) Version++;
            return best;
        }
    }
    [HarmonyPatch(typeof(ShipItemLight), "SetLight")] internal static class LanternLitPatch
    {
        static void Postfix(ShipItemLight __instance) => Lanterns.Switched(__instance);
    }
    [HarmonyPatch(typeof(ShipItemLight), "OnDrop")] internal static class LanternDropPatch
    {
        static void Postfix(ShipItemLight __instance) => Lanterns.Moved(__instance);
    }
    internal static class WetOutline
    {
        private static CargoCondition shown;
        private static cakeslice.OutlineEffect effect;
        private static Color scene;
        private static bool recoloured, hooked;
        internal static void Show(CargoCondition cargo) => shown = cargo;
        private static bool Wanted => shown && World.Ready && shown.Item.IsLookedAt() && (shown.Wetting ? Settings.WetOutlineEnabled : shown.Drying && Settings.DryingOutlineEnabled);
        internal static void Hook() { if (!hooked) { Camera.onPreCull += PreCull; hooked = true; } }
        internal static void Unhook() { if (hooked) { Camera.onPreCull -= PreCull; hooked = false; } Restore(); }
        private static void PreCull(Camera camera)
        {
            if (!camera || !camera.CompareTag("MainCamera")) return;
            var fx = camera.GetComponent<cakeslice.OutlineEffect>(); if (!fx) return;
            if (fx != effect) { Restore(); effect = fx; }
            if (Wanted)
            {
                var colour = shown.Wetting ? Rules.WetOutlineColor : Rules.DryingOutlineColor;
                if (!recoloured) { scene = fx.lineColor1; recoloured = true; }
                if (fx.lineColor1 != colour) fx.lineColor1 = colour;
            }
            else if (recoloured) Restore();
        }
        internal static void Restore()
        {
            if (recoloured && effect) effect.lineColor1 = scene;
            recoloured = false;
        }
    }
    [HarmonyPatch(typeof(BoatDamageWater), "Start")] internal static class WaterRegisterPatch { static void Postfix(BoatDamageWater __instance) => BoatWater.Register(__instance); }
    [HarmonyPatch(typeof(SaveablePrefab), "RegisterToSave")] internal static class CargoRegisterPatch
    { static void Postfix(SaveablePrefab __instance) { CargoCondition.Track(__instance.GetComponent<ShipItem>()); } }
    internal static class CargoLoadPatch
    { internal static void Postfix(SaveablePrefab __instance) { CargoCondition.Track(__instance.GetComponent<ShipItem>()); } }
    [HarmonyPatch(typeof(SaveablePrefab), "AssignRandomInstanceId")] internal static class CargoIdentityPatch
    {
        static void Postfix(SaveablePrefab __instance)
        {
            while (World.Cargo.ContainsKey(__instance.instanceId) || World.Removed.Contains(__instance.instanceId) || CargoCondition.Delivered(__instance.instanceId) || WoodEntry.WoodCuts.Recorded(__instance.instanceId))
            {
                int id = UnityEngine.Random.Range(1, int.MaxValue);
                if (SaveablePrefab.existingInstanceIds == null || !SaveablePrefab.existingInstanceIds.Contains(id)) __instance.instanceId = id;
            }
        }
    }
    internal static class CoverEvents
    {
        internal static List<CargoCondition> Beneath(ShipItem top, Bounds topBounds)
        {
            List<CargoCondition> found = null;
            if (!top) return found;
            var boat = top.currentActualBoat;
            var footprint = Local(topBounds, boat);
            float reach = footprint.extents.x + footprint.extents.z + 3;
            foreach (var c in CargoCondition.Active)
            {
                var other = c.Item;
                if (!other || other == top || other.currentActualBoat != boat) continue;
                Vector3 near = boat ? boat.InverseTransformPoint(other.transform.position) : other.transform.position;
                if (Mathf.Abs(near.x - footprint.center.x) > reach || Mathf.Abs(near.z - footprint.center.z) > reach) continue;
                Bounds o = Local(c.WorldBounds, boat);
                if (o.max.x > footprint.min.x && o.min.x < footprint.max.x && o.max.z > footprint.min.z && o.min.z < footprint.max.z && o.max.y <= footprint.center.y)
                    (found ?? (found = new List<CargoCondition>())).Add(c);
            }
            return found;
        }
        internal static void Recheck(List<CargoCondition> cargo) { if (cargo != null) foreach (var c in cargo) if (c) c.RequestCoverRecheck(); }
        internal static Bounds HatchBounds(GPButtonTrapdoor hatch)
        {
            var c = hatch.GetComponent<Collider>(); return c && c.enabled ? c.bounds : new Bounds(hatch.transform.position, Vector3.one);
        }
        internal static IEnumerator AfterHatch(GPButtonTrapdoor hatch, Bounds before)
        {
            yield return null;
            for (float waited = 0; hatch && waited < 3 && Fields.Get<bool>(hatch, "inMotion"); waited += Time.deltaTime) yield return null;
            if (!hatch || !hatch.importedActualBoat) yield break;
            var area = HatchBounds(hatch); area.Encapsulate(before);
            RecheckUnder(hatch.importedActualBoat, area);
        }
        internal static void RecheckUnder(Transform boat, Bounds area)
        {
            var hull = boat.GetComponentInParent<BoatDamage>();
            var footprint = Local(area, boat); footprint.Expand(new Vector3(.5f, 0, .5f));
            foreach (var c in CargoCondition.Active)
            {
                var on = c.Item ? c.Item.currentActualBoat : null;
                if (!on || on.GetComponentInParent<BoatDamage>() != hull) continue;
                var o = Local(c.WorldBounds, boat);
                if (o.max.x > footprint.min.x && o.min.x < footprint.max.x && o.max.z > footprint.min.z && o.min.z < footprint.max.z && o.min.y < footprint.max.y)
                    c.RequestCoverRecheck();
            }
        }
        internal static void RecheckBeneath(ShipItem top, Bounds topBounds) => Recheck(Beneath(top, topBounds));
        internal static Bounds Local(Bounds world, Transform boat)
        {
            if (!boat) return world;
            var b = new Bounds(boat.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(boat.InverseTransformPoint(world.center + Vector3.Scale(world.extents,
                    new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            return b;
        }
        internal static Bounds WorldBounds(ShipItem item)
        {
            var b = new Bounds(item.transform.position, Vector3.zero); bool found = false;
#pragma warning disable SW058
            foreach (var r in item.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.GetComponentInParent<ShipItem>() != item) continue;
                if (!found) { b = r.bounds; found = true; } else b.Encapsulate(r.bounds);
            }
#pragma warning restore SW058
            return b;
        }
        internal static bool NotCover(Collider c)
        {
            var s = c.GetComponentInParent<ShipItem>();
            if (!s) { var rb = c.GetComponentInParent<ItemRigidbody>(); s = rb ? rb.GetShipItem() : null; }
            return s && (s.held || s.itemRigidbodyC && s.itemRigidbodyC.GetCurrentInventorySlot());
        }
    }
    internal sealed class CoverDropWatcher : MonoBehaviour
    {
        private ShipItem item; private Transform boat; private Vector3 pos; private Quaternion rot;
        private float still, life; private bool known;
        internal static void Attach(ShipItem item) { if (item && !item.GetComponent<CoverDropWatcher>()) item.gameObject.AddComponent<CoverDropWatcher>(); }
        private void Awake() => item = GetComponent<ShipItem>();
        private void LateUpdate()
        {
            life += Time.deltaTime;
            if (!item || item.held || item.GetCurrentInventorySlot() >= 0 || life > 15) { Destroy(this); return; }
            var b = item.currentActualBoat;
            var p = b ? b.InverseTransformPoint(transform.position) : transform.position;
            var r = b ? Quaternion.Inverse(b.rotation) * transform.rotation : transform.rotation;
            if (!known || b != boat || (p - pos).sqrMagnitude > .0025f || Quaternion.Angle(r, rot) > 2)
            { known = true; boat = b; pos = p; rot = r; still = 0; return; }
            if ((still += Time.deltaTime) < .35f) return;
            CoverEvents.RecheckBeneath(item, CoverEvents.WorldBounds(item));
            Destroy(this);
        }
    }
    internal static class CargoPlacementPatch
    {
        internal static void Prefix(GoPointer __instance, out ShipItem __state) { var held = __instance.GetHeldItem(); __state = held ? held.GetComponent<ShipItem>() : null; }
        internal static void Postfix(ShipItem __state)
        {
            if (!__state) return;
            __state.GetComponent<CargoCondition>()?.ClearExposure();
            CoverDropWatcher.Attach(__state);
        }
    }
    internal static class CoverPickupPatch
    {
        internal static void Prefix(PickupableItem item)
        { var ship = item ? item.GetComponent<ShipItem>() : null; if (ship) CoverEvents.RecheckBeneath(ship, CoverEvents.WorldBounds(ship)); }
    }
    internal static class CoverRemovePatch
    {
        internal static void Prefix(ShipItem __instance) => CoverEvents.RecheckBeneath(__instance, CoverEvents.WorldBounds(__instance));
    }
    [HarmonyPatch(typeof(GPButtonTrapdoor), "OnActivate")] internal static class CoverHatchPatch
    {
        static void Prefix(GPButtonTrapdoor __instance, out Bounds __state) => __state = CoverEvents.HatchBounds(__instance);
        static void Postfix(GPButtonTrapdoor __instance, Bounds __state) { if (World.Ready && Plugin.Instance) Plugin.Instance.StartCoroutine(CoverEvents.AfterHatch(__instance, __state)); }
    }
    [HarmonyPatch(typeof(CargoCarrier), "InsertItem")] internal static class CoverCartPatch
    {
        static void Prefix(ShipItem item) { if (item) CoverEvents.RecheckBeneath(item, CoverEvents.WorldBounds(item)); }
    }
    internal static class CargoPickupPatch { internal static void Postfix(ShipItem __instance) => __instance.GetComponent<CargoCondition>()?.ClearExposure(); }
    [HarmonyPatch(typeof(ShipItem), "OnEnterInventory")] internal static class CargoInventoryPatch { static void Postfix(ShipItem __instance) => __instance.GetComponent<CargoCondition>()?.ClearExposure(); }
    [HarmonyPatch(typeof(GoPointer), "DoRaycast")] internal static class NailedCargoPointPatch
    {
        internal static bool NailedHidden(ShipItem item) => item.nailed && !item.GetComponent<CargoCondition>();
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var nailed = AccessTools.Field(typeof(ShipItem), nameof(ShipItem.nailed));
            var list = instructions.ToList();
            var reads = list.Where(c => c.LoadsField(nailed)).ToList();
            if (reads.Count != 1) { Plugin.Log?.LogWarning("Pointer's nailed test not found; nailed cargo other than crates and barrels shows no hint lines."); return list; }
            reads[0].opcode = System.Reflection.Emit.OpCodes.Call; reads[0].operand = AccessTools.Method(typeof(NailedCargoPointPatch), nameof(NailedHidden));
            return list;
        }
    }
    internal static class HintKeepPatch
    { internal static void Prefix(GoPointerButton button) { if (button is ShipItem item) item.GetComponent<CargoCondition>()?.KeepHint(); } }
    internal static class NailedCargoControlsPatch
    {
        private static readonly Action<LookUI> HideIcons = AccessTools.MethodDelegate<Action<LookUI>>(AccessTools.Method(typeof(LookUI), "HideIcons"));
        internal static void Postfix(LookUI __instance, GoPointerButton button, TextMesh ___controlsText)
        {
            if (!(button is ShipItem item) || !item.nailed || !___controlsText || ___controlsText.text != "pick up\n" || !item.GetComponent<CargoCondition>()) return;
            ___controlsText.text = ""; HideIcons(__instance);
        }
    }
    internal static class OpenedCargoMarketPatch
    { internal static void Postfix(Good good, ref bool __result) { if (__result && good && CargoCondition.OutOfTrade(good.GetComponent<ShipItem>())) __result = false; } }
    internal static class OpenedCargoShopPatch
    { internal static void Postfix(ShipItem item, ref int __result) { if (item && item.sold && item is ShipItemBottle && CargoCondition.OutOfTrade(item)) __result = Rules.OpenedBarrelPrice; } }

    internal struct CargoWetVolume
    {
        internal Vector4 top, a, b, c;
        internal bool ocean;
        private static float Side(Vector4 plane, Vector3 p) => plane.x*p.x+plane.y*p.y+plane.z*p.z+plane.w;
        internal bool Contains(Vector3 p) => Side(top,p) <= .0001f &&
            (ocean || Side(a,p) <= .0001f && Side(b,p) <= .0001f && Side(c,p) <= .0001f);
        private static Vector4 LocalPlane(Vector3 normal, Vector3 origin, Matrix4x4 cargoToWorld)
        {
            var n = cargoToWorld.transpose.MultiplyVector(normal);
            return new Vector4(n.x,n.y,n.z,Vector3.Dot(normal,cargoToWorld.MultiplyPoint3x4(Vector3.zero)-origin));
        }
        internal static CargoWetVolume Sea(float height, Matrix4x4 matrix) => new CargoWetVolume {
            top=LocalPlane(Vector3.up,new Vector3(0,height,0),matrix),ocean=true };
        internal static CargoWetVolume Triangle(Vector3 a, Vector3 b, Vector3 c, Matrix4x4 matrix)
        {
            Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
            if(normal.y<0) normal=-normal;
            return new CargoWetVolume { top=LocalPlane(normal,a,matrix),
                a=Edge(a,b,c,matrix),b=Edge(b,c,a,matrix),c=Edge(c,a,b,matrix) };
        }
        private static Vector4 Edge(Vector3 from,Vector3 to,Vector3 inside,Matrix4x4 matrix)
        {
            Vector3 d=to-from,n=new Vector3(d.z,0,-d.x);
            if(Vector3.Dot(n,inside-from)>0)n=-n;
            return LocalPlane(n,from,matrix);
        }
    }

    internal sealed class CargoStainHistory : IDisposable
    {
        internal const int Resolution=10, Cells=1000, Bytes=Cells*4;
        internal readonly Bounds LocalBounds;
        internal Texture3D Texture { get; private set; }
        internal bool Dirty { get; private set; } = true;
        private readonly CargoState state;
        internal bool BelongsTo(CargoState record) => state == record;
        private readonly Vector3[] points=new Vector3[Cells];
        private readonly Color32[] pixels=new Color32[Cells];
        private readonly List<Exposure> pending=new List<Exposure>(PendingMost);
        private const int PendingMost=8;
        private double owed;
        internal bool Shows => owed>=1/255d;
        internal bool Full => pending.Count>=PendingMost;
        private sealed class Exposure
        {
            internal CargoWetVolume[] water;
            internal double immersion,rain,dryOpen,dryLantern;
            internal bool[] cover;
            internal Vector3 heightDirection;
            internal float heightOffset,heightScale;
        }
        internal static Vector3 CellPoint(Bounds b,int i) =>
            b.min+Vector3.Scale(b.size,new Vector3(i%Resolution/9f,i/Resolution%Resolution/9f,i/(Resolution*Resolution)/9f));
        internal CargoStainHistory(CargoState state, Bounds bounds)
        {
            this.state=state; LocalBounds=bounds;
            if(state.stainHistory==null) state.stainHistory=new byte[Bytes];
            for(int i=0;i<Cells;i++) points[i]=CellPoint(bounds,i);
        }
        internal static double Read(byte[] data,int offset) => (data[offset] | data[offset+1]<<8)/65535d;
        private static void Write(byte[] data,int offset,double value)
        {
            int v=(int)(value*65535+.5);
            data[offset]=(byte)(v&255);data[offset+1]=(byte)(v>>8);
        }
        internal void Accumulate(List<CargoWetVolume> water,double immersion,double rain,double dryOpen,
            bool[] cover,Matrix4x4 matrix,Bounds worldBounds,double dryLantern=0)
        {
            if(immersion<=0 && rain<=0 && dryOpen<=0 && dryLantern<=0)return;
            owed+=Math.Max((immersion+rain)/25,Math.Max(dryOpen,dryLantern)/20);
            var up=new Vector3(matrix.m10,matrix.m11,matrix.m12);
            var sample=new Exposure { water=immersion>0 ? water.ToArray() : null,immersion=immersion,rain=rain,
                dryOpen=dryOpen,dryLantern=dryLantern,cover=cover,
                heightDirection=up,heightOffset=matrix.m13-worldBounds.min.y,heightScale=1/Math.Max(.001f,worldBounds.size.y) };
            if(pending.Count>0 && Equivalent(pending[pending.Count-1],sample))
            {
                var previous=pending[pending.Count-1];previous.immersion+=immersion;previous.rain+=rain;
                previous.dryOpen+=dryOpen;previous.dryLantern+=dryLantern;
            }
            else pending.Add(sample);
        }
        private static bool Equivalent(Exposure a,Exposure b)
        {
            if((a.dryOpen>0)!=(b.dryOpen>0) || (a.dryLantern>0)!=(b.dryLantern>0) || a.cover!=b.cover ||
                (a.rain>0)!=(b.rain>0) || (a.immersion>0)!=(b.immersion>0) ||
                a.rain>0 && ((a.heightDirection-b.heightDirection).sqrMagnitude>.000001f || Math.Abs(a.heightOffset-b.heightOffset)>.001f ||
                Math.Abs(a.heightScale-b.heightScale)>.001f) || (a.water?.Length ?? 0)!=(b.water?.Length ?? 0)) return false;
            if(a.water!=null) for(int i=0;i<a.water.Length;i++)
                if((a.water[i].top-b.water[i].top).sqrMagnitude>.000001f || (a.water[i].a-b.water[i].a).sqrMagnitude>.000001f ||
                    (a.water[i].b-b.water[i].b).sqrMagnitude>.000001f || (a.water[i].c-b.water[i].c).sqrMagnitude>.000001f)return false;
            return true;
        }
        internal bool Flush()
        {
            if(pending.Count==0)return false;
            bool changed=false;var data=state.stainHistory;owed=0;
            for(int i=0;i<Cells;i++)
            {
                int offset=i*4;double stain=Read(data,offset),wet=Read(data,offset+2);
                double oldStain=stain,oldWet=wet;Vector3 p=points[i];
                for(int n=0;n<pending.Count;n++)
                {
                    var sample=pending[n];
                    bool sheltered=sample.cover!=null && sample.cover[i];
                    double amount=0;
                    if(sample.water!=null) for(int k=0;k<sample.water.Length;k++) if(sample.water[k].Contains(p)) { amount=sample.immersion;break; }
                    if(sample.rain>0 && !sheltered)
                    {
                        var d=sample.heightDirection;
                        double exposure=((d.x*p.x+d.y*p.y+d.z*p.z+sample.heightOffset)*sample.heightScale-.15)/.7;
                        if(exposure>=1) amount+=sample.rain;
                        else if(exposure>0) amount+=sample.rain*(exposure*exposure*(3-2*exposure));
                    }
                    double dry=sheltered || sample.dryOpen<sample.dryLantern ? sample.dryLantern : sample.dryOpen;
                    if(amount>0)
                    {
                        stain+=amount/40;if(stain>1)stain=1;
                        wet+=amount/25;if(wet>1)wet=1;
                    }
                    if(dry>0) { wet-=dry/20;if(wet<0)wet=0; }
                }
                if(stain!=oldStain) {Write(data,offset,stain);changed=true;}
                if(wet!=oldWet) {Write(data,offset+2,wet);changed=true;}
            }
            pending.Clear();Dirty|=changed;return changed;
        }
        internal void Upload()
        {
            if(!Dirty && Texture)return;
            if(!Texture) Texture=new Texture3D(Resolution,Resolution,Resolution,TextureFormat.RGBA32,false) {
                name="Cargo contact history 10x10x10",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
            for(int i=0;i<Cells;i++)pixels[i]=new Color32(state.stainHistory[i*4+1],state.stainHistory[i*4+3],0,255);
            Texture.SetPixels32(pixels);Texture.Apply(false,false);Dirty=false;
        }
        public void Dispose() { Flush();if(Texture)UnityEngine.Object.Destroy(Texture);Texture=null; }
    }

    internal static class CargoStainMaterial
    {
        internal static Shader Shader;
        internal static Texture3D Noise;
        internal static readonly int HistoryId = UnityEngine.Shader.PropertyToID("_CargoHistory");
        internal static readonly int NoiseId = UnityEngine.Shader.PropertyToID("_StainNoise");
        internal static readonly int MatrixId = UnityEngine.Shader.PropertyToID("_RendererToCargo");
        internal static readonly int MinId = UnityEngine.Shader.PropertyToID("_CargoMin");
        internal static readonly int SizeId = UnityEngine.Shader.PropertyToID("_CargoInvSize");
        internal static readonly int VisibleId = UnityEngine.Shader.PropertyToID("_StainVisible");
        internal static readonly int CrackId = UnityEngine.Shader.PropertyToID("_CrackMask");
        internal static readonly int CrackCutId = UnityEngine.Shader.PropertyToID("_CrackCut");
        internal static readonly int CrackGrainId = UnityEngine.Shader.PropertyToID("_CrackGrain");
        internal static readonly int CrackSeedId = UnityEngine.Shader.PropertyToID("_CrackSeed");
        internal static readonly int CrackColorId = UnityEngine.Shader.PropertyToID("_CrackColor");
        internal static int CrackGrain(MeshRenderer[] sources)
        {
            foreach (var r in sources)
            {
                var mesh = r ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
                int grain = mesh ? Rules.CrackGrain(mesh.name) : -1;
                if (grain >= 0) return grain;
            }
            return -1;
        }
        private static Texture crackTexture; private static float crackSearched = -10;
        internal static Texture CrackTexture()
        {
            if (crackTexture || Time.unscaledTime - crackSearched < 5) return crackTexture;
            crackSearched = Time.unscaledTime;
            foreach (var overlay in Resources.FindObjectsOfTypeAll<HullDamageTexture>())
            {
                var renderer = overlay ? overlay.GetComponent<Renderer>() : null;
                var texture = renderer && renderer.sharedMaterial ? renderer.sharedMaterial.mainTexture : null;
                if (texture) return crackTexture = texture;
            }
            return null;
        }
        internal static Color CrackColor() => RefsDirectory.instance ? RefsDirectory.instance.damageColor : new Color(.177f, .204f, .208f);
        internal static void Load()
        {
            if (Shader) return;
            using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream(Plugin.Namespace + ".Data.cargo-stain.bundle"))
            using (var memory = new MemoryStream())
            {
                if (stream == null) throw new InvalidDataException("Missing embedded cargo stain shader");
                stream.CopyTo(memory);
                var bundle = AssetBundle.LoadFromMemory(memory.ToArray());
                if (!bundle) throw new InvalidDataException("Cannot load cargo stain shader bundle");
                Shader = bundle.LoadAsset<Shader>("Assets/CargoStain.shader");
                bundle.Unload(false);
                if (!Shader || !Shader.isSupported) throw new NotSupportedException("Cargo stain shader unsupported on this graphics device");
            }
            Noise = new Texture3D(24,24,24,TextureFormat.RGBA32,false) {
                name="Shared soft cargo stain detail",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear };
            var pixels = new Color32[24*24*24];
            for (int z=0;z<24;z++) for (int y=0;y<24;y++) for (int x=0;x<24;x++)
            {
                float n = (Mathf.PerlinNoise(x*.18f,y*.18f)+Mathf.PerlinNoise(y*.18f,z*.18f)+Mathf.PerlinNoise(z*.18f,x*.18f))/3;
                byte v=(byte)Mathf.RoundToInt(n*255); pixels[x+24*(y+24*z)]=new Color32(v,v,v,255);
            }
            Noise.SetPixels32(pixels); Noise.Apply(false,true);
        }
    }

    internal static class WaterGeometry
    {
        private sealed class Entry { internal int count; internal Bounds bounds; internal Tuple<Vector3[], int[]> triangles; }
        private static readonly List<Entry> entries = new List<Entry>();
        internal static Tuple<Vector3[], int[]> Read(Mesh mesh)
        {
            if (mesh.isReadable) return Tuple.Create(mesh.vertices, mesh.triangles);
            if (entries.Count == 0)
                foreach (var c in Embedded.Csv("water.csv", header: false))
                {
                    Func<int,float> f = i => float.Parse(c[i], CultureInfo.InvariantCulture);
                    var entry = new Entry { count = int.Parse(c[1]), bounds = new Bounds(new Vector3(f(2),f(3),f(4)), new Vector3(f(5),f(6),f(7))*2) };
                    var vertices = new Vector3[(c.Length-8)/3]; var indices = new int[vertices.Length];
                    for(int i=0;i<vertices.Length;i++) { vertices[i]=new Vector3(f(8+i*3),f(9+i*3),f(10+i*3)); indices[i]=i; }
                    entry.triangles=Tuple.Create(vertices,indices); entries.Add(entry);
                }
            foreach(var e in entries) if(e.count==mesh.vertexCount && (e.bounds.center-mesh.bounds.center).sqrMagnitude < .00001f && (e.bounds.extents-mesh.bounds.extents).sqrMagnitude < .00001f) return e.triangles;
            Plugin.Log.LogWarning("Unrecognized unreadable boat-water mesh: " + mesh.name + ". This surface cannot be sampled.");
            return Tuple.Create(new Vector3[0],new int[0]);
        }
    }

    internal static class Tarps
    {
        internal const int PackIndex = 642, MailGood = 51;
        internal const int PackValue = 500; internal const float PackMass = 30;
        internal const float PackScale = .7f; internal const string LookName = "canvas pack look";
        internal const float FullHealth = Rules.TarpFullHealth;
        internal static double Now => GameState.day + (Sun.sun ? Sun.sun.globalTime / 24.0 : 0);
        internal static GameObject PackTemplate;
        internal static bool Registered => PackTemplate;
        internal static bool IsPack(ShipItem item) => Registered && WoodEntry.WoodPlanks.Index(item) == PackIndex;

        internal static void Register(PrefabsDirectory directory)
        {
            if (Registered || !directory || directory.directory == null) return;
            var dir = directory.directory; int mail = PrefabsDirectory.GoodToItemIndex(MailGood);
            if (dir.Length > PackIndex && dir[PackIndex])
            { Plugin.Log?.LogError("Prefab slot 642 is used by another mod; canvas packs are disabled."); return; }
            if (dir.Length <= mail || !dir[mail] || !dir[mail].GetComponent<ShipItem>())
            { Plugin.Log?.LogError("Mail parcel prefab missing; canvas packs are disabled."); return; }
            try
            {
                var holder = new GameObject(Plugin.Namespace + " canvas template"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
                var o = UnityEngine.Object.Instantiate(dir[mail], holder.transform, false); o.name = "642 canvas pack";
                o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; o.transform.localScale = Vector3.one;
                UnityEngine.Object.DestroyImmediate(o.GetComponent<Good>());
                var label = o.transform.Find("label"); if (label) UnityEngine.Object.DestroyImmediate(label.gameObject);
                var rootLook = o.GetComponent<MeshRenderer>();
                var look = new GameObject(LookName); look.transform.SetParent(o.transform, false); look.transform.localScale = Vector3.one * PackScale;
                look.AddComponent<MeshFilter>().sharedMesh = o.GetComponent<MeshFilter>().sharedMesh;
                var lookRenderer = look.AddComponent<MeshRenderer>(); lookRenderer.sharedMaterials = rootLook.sharedMaterials;
                lookRenderer.shadowCastingMode = rootLook.shadowCastingMode; lookRenderer.receiveShadows = rootLook.receiveShadows;
                rootLook.enabled = false;
                var box = o.GetComponent<BoxCollider>(); box.center *= PackScale; box.size *= PackScale;
                o.AddComponent<PackLook>();
                var item = o.GetComponent<ShipItem>();
                item.name = "canvas pack"; item.value = PackValue; item.mass = PackMass; item.big = true; item.wallAttachment = false; item.health = FullHealth; WoodEntry.WoodPlanks.Float(item);
                item.category = TransactionCategory.toolsAndSupplies; item.sold = false; item.lookText = ""; item.description = "";
                o.GetComponent<SaveablePrefab>().prefabIndex = PackIndex;
                if (dir.Length <= PackIndex) { var resized = new GameObject[PackIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[PackIndex] = o; PackTemplate = o;
                Plugin.Log?.LogInfo("Registered canvas pack (642).");
                if (!TarpCloth.FindTornShader()) Plugin.Log?.LogInfo("Canvas: " + TarpCloth.TornShaderName + " not loaded yet; torn tarps show no holes until it is.");
            }
            catch (Exception e) { PackTemplate = null; Plugin.Log?.LogError("Canvas pack registration failed; canvas packs are disabled. " + e); }
        }

        internal sealed class Corner
        {
            internal Transform frame; internal bool onShip; internal Vector3 local; internal Quaternion rotation; internal Collider part; internal GameObject knot;
            internal bool Land => !onShip;
            internal Vector3 Position => onShip ? frame.TransformPoint(local) : FloatingOriginManager.instance.RealPosToShiftingPos(local);
            internal Quaternion Turn => onShip ? frame.rotation * rotation : rotation;
        }
        internal const float Reach = 2.55f, Nearest = .1f, MaxSide = 50, MinApart = .3f, MinArea = .05f;
        internal const string NotFixed = "Tie it to a fixed part", Mixed = "All tie spots on one ship, or all on land",
            TooLong = "Tarp sides are 50 m at most", TooClose = "Too close to another tie spot", Cleared = "Tarp tie spots cleared",
            TooFew = "At least 3 tie spots", InLine = "Tie spots in a line", ConfirmHint = ": E ties the tarp";
        internal static readonly List<Corner> Pending = new List<Corner>();
        internal static ShipItem PendingPack;

        internal static void Aboard(out Transform frame, out Transform walk)
        {
            frame = GameState.currentBoat; walk = null;
            if (!frame) return;
            var link = Link(frame); walk = link ? link.walkCollider : null;
            if (!walk) frame = null;
        }
        internal static BoatEmbarkCollider Link(Transform frame) => frame && frame.parent ? frame.parent.GetComponentsInChildren<BoatEmbarkCollider>(true)
            .Where(c => c.walkCollider && c.transform.parent == frame).OrderBy(c => c.CompareTag("EmbarkColPlayer") ? 0 : 1).FirstOrDefault() : null;

        internal static Corner Find(Ray eye, Transform frame, Transform walk, ShipItem held, out string refusal)
        {
            refusal = NotFixed;
            var world = Physics.RaycastAll(eye, Reach, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.distance >= Nearest && !Own(h.collider, held) && !OnWalkCopy(h.collider.transform) && !(SailPart(h.collider) && !Visible(h.collider))).OrderBy(h => h.distance).ToArray();
            RaycastHit? real = world.Length > 0 ? world[0] : (RaycastHit?)null, onShip = null; var ray = eye;
            if (frame && walk)
            {
                ray = new Ray(walk.TransformPoint(frame.InverseTransformPoint(eye.origin)), walk.TransformDirection(frame.InverseTransformDirection(eye.direction)));
                var hits = Physics.RaycastAll(ray, Reach, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.distance >= Nearest && h.collider.transform.IsChildOf(walk) && !Own(h.collider, held)).OrderBy(h => h.distance).ToArray();
                if (hits.Length > 0) onShip = hits[0];
            }
            if (real != null && Moving(real.Value.collider) && !LandPole(real.Value.collider) && (onShip == null || real.Value.distance < onShip.Value.distance - .05f))
            { Why = "moving part in front: " + Path(real.Value.collider.transform) + " at " + real.Value.distance.ToString("F2") + " m" + (onShip != null ? " (ship part at " + onShip.Value.distance.ToString("F2") + " m)" : ""); return null; }
            if (frame && walk && real != null && OwnStay(real.Value.collider, frame) && (onShip == null || real.Value.distance < onShip.Value.distance - .3f))
            {
                var h = real.Value; var at = h.collider is CapsuleCollider c ? OnAxis(c, eye) : h.point;
                Why = null;
                return new Corner { frame = frame, onShip = true, local = frame.InverseTransformPoint(at),
                    rotation = Quaternion.LookRotation(-frame.InverseTransformDirection(h.normal), Vector3.up), part = h.collider };
            }
            if (onShip != null)
            {
                var h = onShip.Value;
                if (!NailedItem(h.collider, held) && (h.collider.GetComponentInParent<ItemRigidbody>() || h.collider.GetComponentInParent<ShipItem>()) || MovingWalk(frame, h.collider.transform))
                { Why = "item, hatch or door on the walk copy: " + Path(h.collider.transform); return null; }
                Why = null;
                var at = h.collider is CapsuleCollider c && WalkStay(frame, h.collider.transform) ? OnAxis(c, ray) : h.point;
                return new Corner { frame = frame, onShip = true, local = walk.InverseTransformPoint(at),
                    rotation = Quaternion.LookRotation(-walk.InverseTransformDirection(h.normal), Vector3.up), part = h.collider };
            }
            if (real == null || real.Value.collider.attachedRigidbody && !LandPole(real.Value.collider))
            { Why = real == null ? "nothing in reach" : "not fixed (has a rigidbody): " + Path(real.Value.collider.transform); return null; }
            Why = null;
            var land = real.Value;
            return new Corner { local = FloatingOriginManager.instance.ShiftingPosToRealPos(land.point), rotation = Quaternion.LookRotation(-land.normal, Vector3.up), part = land.collider };
        }
        internal static string Why;
        private static string Path(Transform t) => t.parent ? t.parent.name + "/" + t.name : t.name;
        private static bool Own(Collider c, ShipItem held) => held && (c.transform.IsChildOf(held.transform) || held.itemRigidbodyC && c.transform.IsChildOf(held.itemRigidbodyC.transform));
        internal static ShipItem Nailed(Collider c) { var body = c ? c.GetComponentInParent<ItemRigidbody>() : null; var item = body ? body.GetShipItem() : null; return item && item.sold && item.nailed ? item : null; }
        private static bool NailedItem(Collider c, ShipItem held) { var item = Nailed(c); return item && item != held; }
        private static bool LandPole(Collider c) { var item = Nailed(c); return item && WoodEntry.WoodPoles.IsPole(item) && !item.currentActualBoat; }
        private static bool Floor(Collider c, ShipItem also)
        {
            var body = c.GetComponentInParent<ItemRigidbody>();
            return !body || Nailed(c) || also && body.GetShipItem() == also;
        }
        private static bool OnWalkCopy(Transform t) { for (; t; t = t.parent) if (t.CompareTag("WalkColBoat")) return true; return false; }
        private static bool Visible(Collider c) { var r = c.GetComponent<Renderer>(); return r && r.enabled; }
        private static bool SailPart(Collider c) => c.GetComponentInParent<Sail>() || c.GetComponentInParent<SailConnections>();
        private static bool Moving(Collider c) => c.GetComponentInParent<GoPointerButton>() || c.GetComponentInParent<ItemRigidbody>() || SailPart(c);
        private static bool MovingWalk(Transform frame, Transform t)
        {
            var ship = frame.parent ? frame.parent : frame;
            foreach (var hatch in ship.GetComponentsInChildren<GPButtonTrapdoor>(true)) { var w = Fields.Get<Transform>(hatch, "walkCol"); if (w && t.IsChildOf(w)) return true; }
            foreach (var door in ship.GetComponentsInChildren<GPButtonHouseDoor>(true)) if (door.walkCol && t.IsChildOf(door.walkCol)) return true;
            return false;
        }
        internal static bool IsStay(Mast mast)
        {
            if (!mast || !mast.onlyStaysails) return false;
            var option = mast.GetComponent<BoatPartOption>();
            var id = (option && !string.IsNullOrEmpty(option.optionName) ? option.optionName : mast.name).ToLowerInvariant().Replace('_', ' ');
            return !(id.Contains("bermuda") && id.Contains("mast") && !id.Contains("stay"));
        }
        private static bool OwnStay(Collider c, Transform frame)
        {
            var mast = TarpRecords.Up<Mast>(c.transform); var body = TarpRecords.Up<Rigidbody>(frame);
            return IsStay(mast) && body && c.attachedRigidbody == body;
        }
        private static bool WalkStay(Transform frame, Transform t)
        {
            var ship = TarpRecords.Up<PurchasableBoat>(frame); if (!ship) return false;
            foreach (var mast in ship.GetComponentsInChildren<Mast>(true)) if (mast.walkColMast && t.IsChildOf(mast.walkColMast) && IsStay(mast)) return true;
            return false;
        }
        internal static Vector3 OnAxis(CapsuleCollider c, Ray ray)
        {
            var t = c.transform; var axis = c.direction == 0 ? Vector3.right : c.direction == 1 ? Vector3.up : Vector3.forward;
            float half = Mathf.Max(0, c.height / 2 - c.radius);
            Vector3 a = t.TransformPoint(c.center - axis * half), b = t.TransformPoint(c.center + axis * half), u = b - a, v = ray.direction, w = a - ray.origin;
            float uu = Vector3.Dot(u, u), uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w), den = uu * vv - uv * uv;
            float s = uu < 1e-8f ? 0 : den < 1e-8f ? Mathf.Clamp01(-uw / uu) : Mathf.Clamp01((uv * vw - vv * uw) / den);
            return a + u * s;
        }

        internal static string Tie(ShipItem pack, Ray eye, Transform frame, Transform walk)
        {
            if (PendingPack != pack) Cancel(false);
            var corner = Find(eye, frame, walk, pack, out var refusal);
            if (corner == null) return refusal;
            if (Pending.Count > 0 && (Pending[0].onShip != corner.onShip || Pending[0].frame != corner.frame)) return Mixed;
            var at = corner.Position;
            if (Pending.Any(c => Vector3.Distance(c.Position, at) < MinApart)) return TooClose;
            corner.knot = Knot(corner); Pending.Add(corner); PendingPack = pack;
            return "Tie spot " + Pending.Count + (Pending.Count >= 3 ? ConfirmHint : "");
        }
        internal static string Confirm(ShipItem pack)
        {
            if (!pack || PendingPack != pack || Pending.Count == 0) return null;
            if (Pending.Count < 3) return TooFew;
            var at = Pending.Select(c => c.Position).ToArray(); var order = TarpShapes.Order(at); var outline = order.Select(i => at[i]).ToArray();
            if (Sides(outline).Any(s => s > MaxSide)) return TooLong;
            if (TarpShapes.Area(outline) < MinArea) return InLine;
            var spots = order.Select(i => Pending[i]).ToList(); Pending.Clear(); PendingPack = null;
            return Make(pack, spots);
        }
        internal static List<Corner> LastMade; internal static Tarp LastTarp;
        private static string Make(ShipItem pack, List<Corner> corners)
        {
            foreach (var c in corners) if (c.knot) UnityEngine.Object.Destroy(c.knot);
            LastMade = corners;
            var parent = corners[0].Land ? FloatingOriginManager.instance.transform : corners[0].frame;
            var locals = corners.Select(c => parent.InverseTransformPoint(c.Position)).ToArray();
            var turns = corners.Select(c => Quaternion.Inverse(parent.rotation) * c.Turn).ToArray();
            LastTarp = TarpCloth.Build(parent, !corners[0].Land, locals, turns, pack.health);
            var hand = pack.held; if (hand) hand.DropItem();
            pack.DestroyItem();
            return LastTarp && LastTarp.layout.tallTops.Count > 0 ? TarpCloth.TooTall : null;
        }

        internal const string Repaired = "Canvas repaired";
        internal static Tarp LastRepaired;
        internal static string Repair(Tarp old, ShipItem pack)
        {
            if (!old || !pack || !Registered) return null;
            float was = old.Health, added = pack.health, health = Rules.RepairedHealth(was, added);
            Cancel(false);
            Tarp.All.Remove(old);
            var fresh = TarpCloth.Build(old.transform.parent, old.onShip, old.corners, old.turns, health, old.transform, null, old.colour, old.nailed);
            if (LastTarp == old) LastTarp = fresh;
            LastRepaired = fresh;
            UnityEngine.Object.Destroy(old.gameObject);
            var hand = pack.held; if (hand) hand.DropItem();
            pack.DestroyItem();
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.itemPickup, .55f, 1);
            Plugin.Log?.LogInfo("Canvas tarp repaired: health " + was.ToString("F1") + " + pack " + added.ToString("F1") + " = " + health.ToString("F1") + ".");
            return Repaired;
        }
        internal static TarpKnot PointedKnot(GoPointer pointer)
        {
            if (!pointer) return null;
            try { return Fields.Get<GoPointerButton>(pointer, "pointedAtButton") as TarpKnot; }
            catch (Exception e) { Plugin.Log?.LogWarning("Canvas: the pointed knot not read; repair is off. " + e.Message); return null; }
        }
        internal static ShipItem LastPack;
        internal static void Untie(Tarp tarp, int corner, GoPointer pointer, ShipItem floor = null)
        {
            if (!tarp || !Registered) return;
            float health = tarp.Health; LastPack = null;
            var knot = tarp.knots[corner].transform; var frame = tarp.onShip ? tarp.transform.parent : null;
            bool hand = pointer && !pointer.GetHeldItem();
            Vector3 at; Quaternion turn;
            var flat = Vector3.ProjectOnPlane(pointer ? pointer.transform.forward : -knot.forward, Vector3.up); if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            if (hand) { at = pointer.transform.position + pointer.transform.forward * 1.3f - pointer.transform.up * .5f; turn = Quaternion.LookRotation(flat.normalized); }
            else { at = Under(knot, frame, floor) + Vector3.up * .6f; turn = Quaternion.LookRotation(flat.normalized); }
            TarpCover.RecheckUnder(tarp);
            Tarp.All.Remove(tarp);
            if (frame) TarpRain.ShipRain(frame);
            UnityEngine.Object.Destroy(tarp.gameObject);
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.itemPickup, .55f, 1);
            if (health > 0 && Plugin.Instance) Plugin.Instance.StartCoroutine(Give(at, turn, frame, hand ? pointer : null, health));
        }
        internal const float OnItem = .05f, Behind = .01f, OnEdge = .003f;
        private static bool TiedTo(Collider c, Vector3 knot, Vector3 facing) =>
            c.Raycast(new Ray(knot - facing * OnItem, facing), out _, OnItem + Behind) || (Closest(c, knot) - knot).sqrMagnitude <= OnEdge * OnEdge;
        internal static bool Unloading(ShipItem item)
        {
            var save = item ? item.GetComponent<SaveablePrefab>() : null;
            return save && (save.GetParentObject() == -2 || save.GetParentObject() == -3);
        }
        internal static int UntieFrom(ShipItem item)
        {
            if (!item || !item.itemRigidbodyC || Unloading(item)) return 0;
            var colliders = item.itemRigidbodyC.GetComponentsInChildren<Collider>(true).Where(Solid).ToArray();
            if (colliders.Length == 0) return 0;
            if (Pending.Any(c => c.part && colliders.Contains(c.part))) Cancel(true);
            int untied = 0;
            foreach (var tarp in Tarp.All.ToList())
            {
                if (!tarp || tarp.knots == null) continue;
                Transform frame = null, walk = null;
                if (tarp.onShip) { frame = tarp.transform.parent; walk = frame ? Link(frame)?.walkCollider : null; if (!walk) continue; }
                for (int i = 0; i < tarp.knots.Length; i++)
                {
                    if (!tarp.knots[i]) continue;
                    var knot = tarp.knots[i].transform;
                    var p = tarp.onShip ? walk.TransformPoint(frame.InverseTransformPoint(knot.position)) : knot.position;
                    var facing = tarp.onShip ? walk.TransformDirection(frame.InverseTransformDirection(knot.forward)) : knot.forward;
                    if (!colliders.Any(c => TiedTo(c, p, facing))) continue;
                    Plugin.Log?.LogInfo("Canvas tarp untied: " + item.name + " was un-nailed or removed under corner " + i + ".");
                    Untie(tarp, i, null, item); untied++; break;
                }
            }
            return untied;
        }
        internal static bool Solid(Collider c) => c && c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger && !(c is MeshCollider m && !m.sharedMesh);
        internal static Vector3 Closest(Collider c, Vector3 p) => c is MeshCollider m && !m.convex ? c.bounds.ClosestPoint(p) : c.ClosestPoint(p);
        private static Vector3 Under(Transform knot, Transform frame, ShipItem floor = null)
        {
            var from = knot.position - knot.forward * .3f + Vector3.up * .1f;
            var walk = frame ? Link(frame)?.walkCollider : null;
            if (frame && walk)
            {
                var p = walk.TransformPoint(frame.InverseTransformPoint(from));
                var hit = Physics.RaycastAll(p, -walk.up, 30, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.transform.IsChildOf(walk) && Floor(h.collider, floor)).OrderBy(h => h.distance).FirstOrDefault();
                if (hit.collider) return frame.TransformPoint(walk.InverseTransformPoint(hit.point));
                var ship = TarpRecords.Up<PurchasableBoat>(frame);
                return ship ? ForcedMove.DropPoint(ship) - Vector3.up * 1.5f : knot.position;
            }
            var ground = Physics.RaycastAll(from, Vector3.down, 30, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.GetComponentInParent<ItemRigidbody>() && !h.collider.GetComponentInParent<ShipItem>()).OrderBy(h => h.distance).FirstOrDefault();
            return ground.collider ? ground.point : knot.position;
        }
        private static readonly System.Reflection.MethodInfo enterBoat = AccessTools.Method(typeof(ShipItem), "EnterBoat");
        private static System.Collections.IEnumerator Give(Vector3 at, Quaternion turn, Transform frame, GoPointer hand, float health)
        {
            var pack = UnityEngine.Object.Instantiate(PackTemplate, at, turn, FloatingOriginManager.instance.transform).GetComponent<ShipItem>();
            pack.sold = true; pack.health = health; pack.GetComponent<SaveablePrefab>().RegisterToSave(); LastPack = pack;
            var local = frame ? new Pose(frame.InverseTransformPoint(at), Quaternion.Inverse(frame.rotation) * turn) : default;
            for (float waited = 0; pack && (!pack.itemRigidbodyC || !pack.colChecker) && waited < 2; waited += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForFixedUpdate();
            if (!pack) yield break;
            var link = frame ? Link(frame) : null; var embark = link ? link.GetComponent<Collider>() : null;
            if (frame && embark && pack.itemRigidbodyC)
            {
                if (!pack.currentActualBoat)
                    try { enterBoat.Invoke(pack, new object[] { embark }); }
                    catch (Exception e) { Plugin.Log?.LogWarning("A canvas pack could not board its ship: " + (e.InnerException ?? e).Message); }
                if (pack.currentActualBoat == frame)
                { pack.transform.SetPositionAndRotation(frame.TransformPoint(local.position), frame.rotation * local.rotation); pack.itemRigidbodyC.ForceRigidbodyToWalkCol(); }
            }
            yield return null;
            if (hand && pack && !hand.GetHeldItem() && pack.colChecker) hand.PickUpItem(pack);
        }

        internal struct Stock { internal string port; internal int scene; internal string area; internal Vector3 areaInRoot, local; internal Quaternion turn; }
        internal static readonly Stock[] Stocks = {
            new Stock { port = "Gold Rock City", scene = 1, area = "shop (13)", areaInRoot = new Vector3(1539.370f, 8.400f, -383.810f), local = new Vector3(-0.32444f, -0.2114058f, -0.0764008f), turn = new Quaternion(-0.09504408f, -0.6795426f, -0.0894634947f, 0.7219314f) },
            new Stock { port = "Al'Nilem", scene = 2, area = "shop area (3)", areaInRoot = new Vector3(269.461f, 15.300f, 54.128f), local = new Vector3(-0.1670038f, -0.2798886f, -0.367811561f), turn = new Quaternion(0.08897021f, 0.725439847f, 0.09550597f, -0.675795853f) },
            new Stock { port = "Neverdin", scene = 3, area = "shop area (2)", areaInRoot = new Vector3(1.060f, 15.350f, 7.100f), local = new Vector3(-0.0324442275f, -0.3643311f, -0.199857071f), turn = new Quaternion(0.479126215f, -0.520036638f, -0.520036638f, -0.479126215f) },
            new Stock { port = "Dragon Cliffs", scene = 9, area = "shop area (4)", areaInRoot = new Vector3(-83.711f, 4.650f, -550.090f), local = new Vector3(0.4848143f, -0.1413865f, 0.158377022f), turn = new Quaternion(-0.0821990445f, 0.770151258f, 0.101392329f, 0.6243638f) },
            new Stock { port = "New Port", scene = 12, area = "shop  supplies", areaInRoot = new Vector3(280.923f, 3.949f, -308.519f), local = new Vector3(0.0298999548f, -0.309635848f, 0.3119994f), turn = new Quaternion(-0.0999682f, 0.08461268f, 0.700004637f, 0.7020262f) },
            new Stock { port = "Sage Hills", scene = 13, area = "shop area", areaInRoot = new Vector3(-47.422f, 4.360f, 24.670f), local = new Vector3(-0.28263104f, -0.1685237f, 0.06307918f), turn = new Quaternion(-0.5652245f, -0.4359985f, 0.424877942f, 0.5566914f) },
            new Stock { port = "Fort Aestrin", scene = 15, area = "shop area (1)", areaInRoot = new Vector3(-74.840f, 4.150f, 43.781f), local = new Vector3(-0.01783118f, -0.200141758f, 0.0917044654f), turn = new Quaternion(-0.13052541f, 0.00342229521f, 0.0004505537f, 0.991439f) },
            new Stock { port = "Sunspire", scene = 16, area = "shop area (2)", areaInRoot = new Vector3(-332.379f, 2.530f, -379.117f), local = new Vector3(-0.0225794148f, -0.141178161f, 0.042308677f), turn = new Quaternion(-0.00194590562f, 0.9913347f, 0.1305117f, 0.0147806108f) },
            new Stock { port = "Oasis", scene = 20, area = "shop area (3)", areaInRoot = new Vector3(72.260f, 18.000f, -141.949f), local = new Vector3(0.1334403f, -0.1547255f, 0.1221445f), turn = new Quaternion(-0.1736383f, 0.0105025321f, 0.0018518822f, 0.9847517f) },
            new Stock { port = "Siren Song", scene = 21, area = "shop area (4)", areaInRoot = new Vector3(27.930f, 3.420f, 31.820f), local = new Vector3(-0.118838891f, -0.218512654f, 0.07966131f), turn = new Quaternion(0.09367367f, 0.6904341f, 0.09089737f, -0.711522162f) },
            new Stock { port = "Chronos", scene = 25, area = "shop area", areaInRoot = new Vector3(552.125f, 8.078f, 439.258f), local = new Vector3(0.0179261826f, -0.218050033f, -0.08878778f), turn = new Quaternion(0.700995147f, 0.7011194f, 0.09276806f, -0.09182382f) },
            new Stock { port = "Kicia Bay", scene = 27, area = "shop area (13)", areaInRoot = new Vector3(-29.547f, 2.790f, 153.430f), local = new Vector3(-0.162967876f, -0.238130927f, -0.37696436f), turn = new Quaternion(0.6861876f, 0.7069929f, 0.170724f, -0.0126916608f) },
            new Stock { port = "Firefly Grotto", scene = 33, area = "shop area (2)", areaInRoot = new Vector3(-105.531f, 3.270f, -1042.711f), local = new Vector3(0.008862548f, -0.366745532f, -0.104049332f), turn = new Quaternion(-0.0938405544f, 0.689125538f, 0.09072512f, 0.7127896f) },
            new Stock { port = "Fey Valley", scene = 35, area = "shop area (2)", areaInRoot = new Vector3(114.309f, 57.370f, -155.547f), local = new Vector3(0.136717424f, -0.188405186f, -0.0418390781f), turn = new Quaternion(0.089505814f, 0.7216287f, 0.09500424f, -0.679864f) },
            new Stock { port = "Dead Cove", scene = 37, area = "shop area (1)", areaInRoot = new Vector3(-52.859f, 2.020f, 10.980f), local = new Vector3(-0.07870445f, -0.109501205f, 0.172861472f), turn = new Quaternion(0.13052541f, 0.003439378f, 0.0004528009f, -0.9914389f) },
            new Stock { port = "Old Ankh Town", scene = 40, area = "shop area", areaInRoot = new Vector3(28.729f, 15.262f, 8.484f), local = new Vector3(0.0924444348f, -0.129416883f, 0.0935314149f), turn = new Quaternion(0.000131709792f, 0.9914444f, 0.13052614f, -0.00100042112f) },
            new Stock { port = "Crab Beach", scene = 11, area = "shop area (1)", areaInRoot = new Vector3(384.922f, 14.010f, -217.920f), local = new Vector3(0.0482834578f, -0.327959627f, -0.134715319f), turn = new Quaternion(-0.5760863f, 0.410030037f, 0.410030037f, 0.5760863f) },
        };
        internal const string StockName = Plugin.Namespace + " canvas pack stock";
        internal static readonly Stock[] PoleStocks = {
            new Stock { port = "Al'Nilem", scene = 2, area = "shop area (3)", areaInRoot = new Vector3(269.461f, 15.300f, 54.128f), local = new Vector3(-0.176211089f, -0.353755534f, -0.316438049f), turn = new Quaternion(-0.438141555f, 0.56051445f, -0.470327467f, -0.5221568f) },
            new Stock { port = "Neverdin", scene = 3, area = "shop area (2)", areaInRoot = new Vector3(1.060f, 15.350f, 7.100f), local = new Vector3(0.0790600851f, -0.385084838f, -0.313387871f), turn = new Quaternion(-0.0148007022f, -0.73526746f, 0.016064465f, -0.6774252f) },
            new Stock { port = "New Port", scene = 12, area = "shop  supplies", areaInRoot = new Vector3(280.923f, 3.949f, -308.519f), local = new Vector3(-0.1638691f, -0.447944134f, 0.335214168f), turn = new Quaternion(0.608724952f, -0.008688566f, 0.00666696f, 0.7933059f) },
            new Stock { port = "Sage Hills", scene = 13, area = "shop area", areaInRoot = new Vector3(-47.422f, 4.360f, 24.670f), local = new Vector3(-0.2353538f, -0.291307747f, 0.154015735f), turn = new Quaternion(0.608746052f, -0.005651837f, 0.00433681626f, 0.7933333f) },
            new Stock { port = "Sunspire", scene = 16, area = "shop area (2)", areaInRoot = new Vector3(-332.379f, 2.530f, -379.117f), local = new Vector3(0.09982989f, -0.181111723f, 0.00611003442f), turn = new Quaternion(-0.000875937869f, 0.696486056f, 0.0008502014f, 0.7175693f) },
            new Stock { port = "Oasis", scene = 20, area = "shop area (3)", areaInRoot = new Vector3(72.260f, 18.000f, -141.949f), local = new Vector3(0.0424064137f, -0.219553858f, 0.120945156f), turn = new Quaternion(0.642751038f, 0.008169531f, -0.006855039f, 0.7660009f) },
            new Stock { port = "Siren Song", scene = 21, area = "shop area (4)", areaInRoot = new Vector3(27.930f, 3.420f, 31.820f), local = new Vector3(-0.16582343f, -0.249237821f, -0.0236135013f), turn = new Quaternion(0f, 0.99988693f, 0f, -0.0150402347f) },
            new Stock { port = "Chronos", scene = 25, area = "shop area", areaInRoot = new Vector3(552.125f, 8.078f, 439.258f), local = new Vector3(0.181523189f, -0.299461573f, -0.163973868f), turn = new Quaternion(0.00138198957f, 0.7066293f, -0.00138013f, 0.7075814f) },
            new Stock { port = "Firefly Grotto", scene = 33, area = "shop area (2)", areaInRoot = new Vector3(-105.531f, 3.270f, -1042.711f), local = new Vector3(0.0602152944f, -0.423622936f, 0.0265933946f), turn = new Quaternion(0f, -0.01687739f, 0f, 0.999857664f) },
            new Stock { port = "Fey Valley", scene = 35, area = "shop area (2)", areaInRoot = new Vector3(114.309f, 57.370f, -155.547f), local = new Vector3(0.07102031f, -0.245766982f, 0.0201575384f), turn = new Quaternion(-0.417446256f, 0.57744664f, -0.4430904f, -0.5440266f) },
            new Stock { port = "Dead Cove", scene = 37, area = "shop area (1)", areaInRoot = new Vector3(-52.859f, 2.020f, 10.980f), local = new Vector3(0.156767413f, -0.1931217f, 0.209706709f), turn = new Quaternion(-0.573556542f, 0.00682601752f, -0.00477964524f, -0.8191237f) },
            new Stock { port = "Old Ankh Town", scene = 40, area = "shop area", areaInRoot = new Vector3(28.729f, 15.262f, 8.484f), local = new Vector3(-0.139207661f, -0.194941863f, 0.176224738f), turn = new Quaternion(-0.008938359f, 0.8190526f, -0.573506832f, -0.0127653144f) },
            new Stock { port = "Crab Beach", scene = 11, area = "shop area (1)", areaInRoot = new Vector3(384.922f, 14.010f, -217.920f), local = new Vector3(-0.193760812f, -0.37430945f, -0.0322473757f), turn = new Quaternion(0.458284229f, -0.5371512f, 0.450723439f, 0.5461618f) },
        };
        internal const string PoleStockName = Plugin.Namespace + " wood pole stock";
        internal static void AddStock(ShopArea area)
        {
            if (!area) return;
            if (Registered) AddSlots(area, Stocks, StockName, PackTemplate);
            if (WoodEntry.WoodPoles.BundleTemplate) AddSlots(area, PoleStocks, PoleStockName, WoodEntry.WoodPoles.BundleTemplate);
        }
        private static void AddSlots(ShopArea area, Stock[] table, string name, GameObject prefab)
        {
            if (Uninstall.Prepared) return;
            int scene = area.gameObject.scene.buildIndex; var root = area.transform.root;
            foreach (var s in table)
            {
                if (s.scene != scene || area.name != s.area || Vector3.Distance(root.InverseTransformPoint(area.transform.position), s.areaInRoot) > .5f) continue;
                var parent = area.transform.parent && Mathf.Abs(area.transform.parent.lossyScale.x - 1) < 1e-3f && Mathf.Abs(area.transform.parent.lossyScale.y - 1) < 1e-3f ? area.transform.parent : root;
                var slot = new GameObject(name); slot.transform.SetParent(parent, false); WoodEntry.WoodPlanks.ScaleOne(slot.transform);
                slot.transform.SetPositionAndRotation(area.transform.TransformPoint(s.local), area.transform.rotation * s.turn);
                var spawner = slot.AddComponent<ShopItemSpawner>(); spawner.itemPrefab = prefab; spawner.availableAtNight = false; spawner.priceMult = 1;
            }
        }
        internal static float[] Sides(Vector3[] o) => Enumerable.Range(0, o.Length).Select(i => Vector3.Distance(o[i], o[(i + 1) % o.Length])).ToArray();
        internal static void Cancel(bool notify)
        {
            bool any = Pending.Count > 0;
            foreach (var c in Pending) if (c.knot) UnityEngine.Object.Destroy(c.knot);
            Pending.Clear(); PendingPack = null;
            if (notify && any) Notice.Show(Cleared);
        }
        internal static bool HoldingPack;
        internal static bool HoldsPack(GoPointer pointer) { var held = pointer ? pointer.GetHeldItem() as ShipItem : null; return held && held.sold && IsPack(held); }
        private static bool FrameLost()
        {
            for (int i = 0; i < Pending.Count; i++) if (Pending[i].onShip && !Pending[i].frame) return true;
            return false;
        }
        internal static void Watch(GoPointer pointer)
        {
            if (Pending.Count > 0 && (!PendingPack || !PendingPack.held || FrameLost())) Cancel(true);
            var pack = pointer.GetHeldItem() as ShipItem;
            HoldingPack = HoldsPack(pointer);
            if (!HoldingPack) { ShowGhost(null); return; }
            if (PointedKnot(pointer)) { ShowGhost(null); return; }
            if (Pending.Count > 0 && PendingPack == pack && GameState.playing && !GameState.inCursorMenu && Input.GetKeyDown(KeyCode.E))
            { var notice = Confirm(pack); if (notice != null) Notice.Show(notice); if (!pack) { ShowGhost(null); return; } }
            Aboard(out var frame, out var walk);
            ShowGhost(Find(new Ray(pointer.transform.position, pointer.transform.forward), frame, walk, pack, out _));
        }

        private static GameObject Knot(Corner c)
        {
            var o = new GameObject("canvas corner"); o.transform.SetParent(c.onShip ? c.frame : FloatingOriginManager.instance.transform, false);
            o.transform.SetPositionAndRotation(c.Position, c.Turn);
            KnotLook(o.transform, GhostSize, GhostMaterial, KnotLookName);
            return o;
        }
        internal const float KnotSize = .15f, GhostSize = KnotSize; internal const string KnotLookName = "canvas knot look";
        private static Mesh knotMesh; private static Material knotMaterial; private static float knotLooked = -10;
        internal static Mesh KnotMesh { get { FindKnot(); return knotMesh ? knotMesh : RingMesh; } }
        internal static Material KnotMaterial { get { FindKnot(); return knotMesh && knotMaterial ? knotMaterial : TarpCloth.RopeMaterial; } }
        private static void FindKnot()
        {
            if (knotMesh || Time.realtimeSinceStartup - knotLooked < 5) return;
            knotLooked = Time.realtimeSinceStartup;
#pragma warning disable SW014
            var filter = Resources.FindObjectsOfTypeAll<MeshFilter>().FirstOrDefault(f => f && f.sharedMesh && f.sharedMesh.name == "paint_att_Rope_Att" && f.GetComponent<MeshRenderer>() && f.GetComponent<MeshRenderer>().sharedMaterial);
#pragma warning restore SW014
            if (!filter) return;
            knotMesh = filter.sharedMesh; knotMaterial = filter.GetComponent<MeshRenderer>().sharedMaterial;
            Plugin.Log?.LogInfo("Canvas: corner knots are the game's " + knotMesh.name + " in " + knotMaterial.name + ".");
        }
        internal static GameObject KnotLook(Transform parent, float size, Material material, string name)
        {
            var mesh = KnotMesh; var b = mesh.bounds; float s = size / Mathf.Max(b.size.x, b.size.y, b.size.z, 1e-3f);
            var o = new GameObject(name); o.transform.SetParent(parent, false); o.transform.localScale = Vector3.one * s;
            o.transform.localPosition = -b.center * s - new Vector3(0, 0, b.extents.z * s);
            o.AddComponent<MeshFilter>().sharedMesh = mesh; o.AddComponent<MeshRenderer>().sharedMaterial = material;
            return o;
        }
        private static Material targeterMaterial;
        internal static Material GhostMaterial
        {
            get
            {
                if (targeterMaterial) return targeterMaterial;
                var targeter = UnityEngine.Object.FindObjectOfType<GoPointerTargeter>();
                targeterMaterial = targeter ? Fields.Get<Material>(targeter, "targeterMaterial") : null;
                return targeterMaterial ? targeterMaterial : PackTemplate.GetComponent<MeshRenderer>().sharedMaterial;
            }
        }
        private static GameObject ghost; private static Mesh ghostMesh;
        private static void ShowGhost(Corner corner)
        {
            if (corner == null) { if (ghost) ghost.SetActive(false); return; }
            if (!ghost || ghostMesh != KnotMesh)
            {
                if (ghost) UnityEngine.Object.Destroy(ghost);
                ghost = new GameObject("canvas corner ghost"); ghostMesh = KnotMesh; KnotLook(ghost.transform, GhostSize, GhostMaterial, KnotLookName);
            }
            ghost.transform.SetPositionAndRotation(corner.Position, corner.Turn); ghost.SetActive(true);
        }
        private static Mesh ringMesh;
        internal static Mesh RingMesh
        {
            get
            {
                if (ringMesh) return ringMesh;
                const int a = 16, b = 8; const float R = .05f, r = .02f;
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                for (int i = 0; i <= a; i++) for (int j = 0; j <= b; j++)
                {
                    float u = 2 * Mathf.PI * i / a, w = 2 * Mathf.PI * j / b;
                    v.Add(new Vector3((R + r * Mathf.Cos(w)) * Mathf.Cos(u), (R + r * Mathf.Cos(w)) * Mathf.Sin(u), -r - r * Mathf.Sin(w)));
                    uv.Add(new Vector2(4f * i / a, (float)j / b));
                }
                for (int i = 0; i < a; i++) for (int j = 0; j < b; j++)
                {
                    int p = i * (b + 1) + j, q = p + b + 1;
                    t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                }
                ringMesh = new Mesh { name = "canvas knot" }; ringMesh.SetVertices(v); ringMesh.SetUVs(0, uv); ringMesh.SetTriangles(t, 0); ringMesh.RecalculateNormals(); ringMesh.RecalculateBounds();
                return ringMesh;
            }
        }
    }
    internal static class TarpShapes
    {
        internal static int[] Order(Vector3[] p)
        {
            var tied = Enumerable.Range(0, p.Length).ToArray(); if (p.Length < 3) return tied;
            var q = Flat(p, out _);
            if (Simple(q)) return tied;
            var mid = q.Aggregate(Vector2.zero, (a, b) => a + b) / q.Length;
            return tied.OrderBy(i => Mathf.Atan2(q[i].y - mid.y, q[i].x - mid.x)).ToArray();
        }
        internal static Vector3[] Ordered(Vector3[] p) => Order(p).Select(i => p[i]).ToArray();
        private static Vector2[] Flat(Vector3[] p, out Vector3 normal)
        {
            normal = Fit(p); var mid = p.Aggregate(Vector3.zero, (a, b) => a + b) / p.Length;
            var axis = Vector3.ProjectOnPlane(p[0] - mid, normal); if (axis.sqrMagnitude < 1e-8f) axis = Vector3.ProjectOnPlane(Vector3.right, normal); if (axis.sqrMagnitude < 1e-8f) axis = Vector3.ProjectOnPlane(Vector3.forward, normal);
            axis.Normalize(); var other = Vector3.Cross(normal, axis);
            return p.Select(x => new Vector2(Vector3.Dot(x - mid, axis), Vector3.Dot(x - mid, other))).ToArray();
        }
        internal static Vector3 Fit(Vector3[] p)
        {
            var mid = p.Aggregate(Vector3.zero, (a, b) => a + b) / p.Length; double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var v in p) { var r = v - mid; xx += r.x * r.x; xy += r.x * r.y; xz += r.x * r.z; yy += r.y * r.y; yz += r.y * r.z; zz += r.z * r.z; }
            double dx = yy * zz - yz * yz, dy = xx * zz - xz * xz, dz = xx * yy - xy * xy, best = Math.Max(dx, Math.Max(dy, dz));
            if (best <= 1e-12) return Vector3.up;
            var n = best == dx ? new Vector3((float)dx, (float)(xz * yz - xy * zz), (float)(xy * yz - xz * yy))
                : best == dy ? new Vector3((float)(xz * yz - xy * zz), (float)dy, (float)(xy * xz - yz * xx))
                : new Vector3((float)(xy * yz - xz * yy), (float)(xy * xz - yz * xx), (float)dz);
            if (n.sqrMagnitude < 1e-20f) return Vector3.up;
            n.Normalize(); return n.y < 0 ? -n : n;
        }
        internal static bool Simple(Vector2[] q)
        {
            int n = q.Length;
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
            {
                if (j == i + 1 || i == 0 && j == n - 1) continue;
                if (Crossing(q[i], q[(i + 1) % n], q[j], q[(j + 1) % n], out _, out _)) return false;
            }
            return true;
        }
        internal static float Area(Vector3[] outline) => Mathf.Abs(Area(Flat(outline, out _)));
        internal static float Area(Vector2[] q) { float a = 0; for (int i = 0; i < q.Length; i++) { var u = q[i]; var v = q[(i + 1) % q.Length]; a += u.x * v.y - v.x * u.y; } return a / 2; }

        internal const float Spacing = .5f, CellMax = 6, Lacing = 1, Drop = .09f, Cap = .16f, RopeWidth = .03f;
        internal const int MinPoints = 8, MaxPoints = 32;
        internal sealed class Layout
        {
            internal Vector3[] points; internal bool[] pinned; internal float[] cap; internal Vector2[] uv; internal int[] triangles;
            internal List<Vector3[]> ropes = new List<Vector3[]>();
            internal List<Vector3> heldTops = new List<Vector3>(), tallTops = new List<Vector3>();
            internal Vector3 middle, axisU, axisV, normal; internal Vector2[] outline, flat; internal float[] heights; internal int[] side;
            internal List<(float f, int k)>[] sides;
            internal float lu, lv, cu, cv, depth; internal Vector2 low; internal int cellsU, cellsV;
        }
        private sealed class Sheet
        {
            internal Layout shape; internal Vector3[] flats; internal float[] sag; internal bool[] laced; internal List<int[]> ropeLines;
        }
        private static readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>(); private static readonly List<string> sheetsKept = new List<string>();

        internal static Layout Plan(Vector3[] c, Vector3 down, IList<(Vector3 a, Vector3 b)> poles = null)
        {
            var sheet = SheetOf(c, down); var s = sheet.shape; int count = s.flat.Length;
            var L = new Layout { middle = s.middle, axisU = s.axisU, axisV = s.axisV, normal = s.normal, outline = s.outline, flat = s.flat, heights = s.heights,
                side = s.side, sides = s.sides, lu = s.lu, lv = s.lv, cu = s.cu, cv = s.cv, depth = s.depth, low = s.low, cellsU = s.cellsU, cellsV = s.cellsV,
                triangles = s.triangles, uv = s.uv };
            L.points = new Vector3[count]; L.pinned = (bool[])sheet.laced.Clone(); L.cap = new float[count];
            for (int k = 0; k < count; k++) L.points[k] = sheet.flats[k] + down * sheet.sag[k];
            if (poles != null && poles.Count > 0) Raise(L, c, down, sheet.flats, sheet.sag, poles);
            var pins = Enumerable.Range(0, count).Where(k => L.pinned[k]).Select(k => L.points[k]).ToArray();
            for (int k = 0; k < count; k++) L.cap[k] = L.pinned[k] ? 0 : Cap * 1.41f * pins.Min(p => Vector3.Distance(p, L.points[k]));
            foreach (var line in sheet.ropeLines) L.ropes.Add(Rope(L, line));
            return L;
        }
        private static Sheet SheetOf(Vector3[] c, Vector3 down)
        {
            var key = string.Join(";", c.Select(x => x.x.ToString("F3") + "," + x.y.ToString("F3") + "," + x.z.ToString("F3")).Concat(new[] { down.x.ToString("F4") + "," + down.y.ToString("F4") + "," + down.z.ToString("F4") }).ToArray());
            if (sheets.TryGetValue(key, out var kept)) return kept;
            var made = MakeSheet(c, down);
            sheets[key] = made; sheetsKept.Add(key);
            if (sheetsKept.Count > 32) { sheets.Remove(sheetsKept[0]); sheetsKept.RemoveAt(0); }
            return made;
        }
        private const int Plain = int.MinValue;
        private static Sheet MakeSheet(Vector3[] c, Vector3 down)
        {
            int n = c.Length; var L = new Layout(); var up = -down.normalized;
            var mid = c.Aggregate(Vector3.zero, (a, b) => a + b) / n;
            var normal = Vector3.zero; for (int k = 0; k < n; k++) normal += Vector3.Cross(c[k] - mid, c[(k + 1) % n] - mid);
            normal = normal.sqrMagnitude > 1e-10f ? normal.normalized : Fit(c); if (Vector3.Dot(normal, up) < 0) normal = -normal;
            int longest = Enumerable.Range(0, n).OrderByDescending(k => (c[(k + 1) % n] - c[k]).sqrMagnitude).First();
            var eu = Vector3.ProjectOnPlane(c[(longest + 1) % n] - c[longest], normal); if (eu.sqrMagnitude < 1e-10f) eu = Vector3.ProjectOnPlane(Vector3.right, normal);
            eu.Normalize(); var ev = Vector3.Cross(normal, eu);
            L.middle = mid; L.axisU = eu; L.axisV = ev; L.normal = normal;
            var q = c.Select(x => new Vector2(Vector3.Dot(x - mid, eu), Vector3.Dot(x - mid, ev))).ToArray(); L.outline = q;
            L.heights = c.Select(x => Vector3.Dot(x - mid, normal)).ToArray();
            Vector2 lo = new Vector2(q.Min(p => p.x), q.Min(p => p.y)), hi = new Vector2(q.Max(p => p.x), q.Max(p => p.y)); L.low = lo;
            float lu = Mathf.Max(hi.x - lo.x, .01f), lv = Mathf.Max(hi.y - lo.y, .01f); L.lu = lu; L.lv = lv;
            int nu = Cells(lu), nv = Cells(lv), mu = PerCell(lu, nu), mv = PerCell(lv, nv), su = nu * mu, sv = nv * mv; L.cellsU = nu; L.cellsV = nv;
            float du = lu / su, dv = lv / sv; L.cu = lu / nu; L.cv = lv / nv; L.depth = Drop * (L.cu + L.cv) / 2;
            int ku = Mathf.Max(1, Mathf.RoundToInt(Lacing / du)), kv = Mathf.Max(1, Mathf.RoundToInt(Lacing / dv));

            var flat = new List<Vector2>(); var where = new List<int>(); var laced = new List<bool>(); var sag = new List<float>();
            var lines = new Dictionary<int, List<(float at, int k)>>();
            int Add(Vector2 x, int w, bool lace, float drop) { flat.Add(x); where.Add(w); laced.Add(lace); sag.Add(drop); return flat.Count - 1; }
            float Along(Vector2 x, int key) => key >= 0 ? x.y : x.x;
            void OnLine(int key, int k) { if (!lines.TryGetValue(key, out var l)) lines[key] = l = new List<(float at, int k)>(); l.Add((Along(flat[k], key), k)); }
            for (int k = 0; k < n; k++) Add(q[k], -2, true, 0);
            L.sides = new List<(float f, int k)>[n];
            for (int k = 0; k < n; k++)
            {
                Vector2 a = q[k], b = q[(k + 1) % n], ab = b - a; float len = Mathf.Max(ab.magnitude, 1e-4f); var dir = ab / len;
                float step = 1 / Mathf.Sqrt(dir.x * dir.x / (du * du) + dir.y * dir.y / (dv * dv)); int m = Mathf.Max(1, Mathf.RoundToInt(len / step));
                var cross = new List<(float f, int key)>();
                for (int i = mu; i < su; i += mu)
                {
                    float x = lo.x + i * du;
                    if (Mathf.Abs(a.x - x) < 1e-4f) OnLine(i, k); else if ((a.x - x) * (b.x - x) < 0) cross.Add(((x - a.x) / ab.x, i));
                }
                for (int j = mv; j < sv; j += mv)
                {
                    float y = lo.y + j * dv;
                    if (Mathf.Abs(a.y - y) < 1e-4f) OnLine(-1 - j, k); else if ((a.y - y) * (b.y - y) < 0) cross.Add(((y - a.y) / ab.y, -1 - j));
                }
                int lace = Mathf.Max(1, Mathf.RoundToInt(Lacing / (len / m)));
                var at = new List<(float f, int key, bool lace)>();
                for (int t = 1; t < m; t++) { float f = (float)t / m; if (!cross.Any(x => Mathf.Abs(x.f - f) < .35f / m)) at.Add((f, Plain, t % lace == 0)); }
                foreach (var x in cross)
                {
                    if (x.f < .35f / m) { OnLine(x.key, k); continue; }
                    if (x.f > 1 - .35f / m) { OnLine(x.key, (k + 1) % n); continue; }
                    at.Add((x.f, x.key, true));
                }
                L.sides[k] = new List<(float f, int k)> { (0, k) };
                foreach (var x in at.OrderBy(x => x.f))
                {
                    int p = Add(Vector2.Lerp(a, b, x.f), k, x.lace, 0); L.sides[k].Add((x.f, p));
                    if (x.key != Plain) OnLine(x.key, p);
                }
            }
            var half = Enumerable.Range(0, n).Select(k => .5f * (q[(k + 1) % n] - q[k]).magnitude * Enumerable.Range(0, L.sides[k].Count)
                .Max(i => (i + 1 < L.sides[k].Count ? L.sides[k][i + 1].f : 1) - L.sides[k][i].f)).ToArray();
            for (int j = 1; j < sv; j++) for (int i = 1; i < su; i++)
            {
                var x = lo + new Vector2(i * du, j * dv);
                if (!Inside(q, x)) continue;
                bool clear = true; for (int k = 0; k < n && clear; k++) clear = ToSegment(x, q[k], q[(k + 1) % n]) > half[k] + 1e-4f;
                if (!clear) continue;
                bool alongV = i % mu == 0, alongU = j % mv == 0;
                int p = Add(x, -1, alongV && (j % kv == 0 || alongU) || alongU && (i % ku == 0 || alongV), SagAt(L, x, (float)(i % mu) / mu, (float)(j % mv) / mv));
                if (alongV) OnLine(i, p); if (alongU) OnLine(-1 - j, p);
            }
            List<int> tris;
            for (int pass = 0; ; pass++)
            {
                tris = Delaunay(flat, where);
                var edges = new HashSet<long>(); for (int t = 0; t < tris.Count; t += 3) for (int e = 0; e < 3; e++) edges.Add(EdgeKey(tris[t + e], tris[t + (e + 1) % 3]));
                bool split = false;
                for (int k = 0; k < n; k++)
                {
                    var s = L.sides[k]; int next = (k + 1) % n;
                    for (int i = 0; i < s.Count; i++)
                    {
                        int a = s[i].k, b = i + 1 < s.Count ? s[i + 1].k : next;
                        if (edges.Contains(EdgeKey(a, b)) || pass >= 5) continue;
                        float f = (s[i].f + (i + 1 < s.Count ? s[i + 1].f : 1)) / 2; int p = Add(Vector2.Lerp(q[k], q[next], f), k, false, 0);
                        s.Insert(i + 1, (f, p)); i++; split = true;
                    }
                }
                if (!split) break;
            }
            var kept = new List<int>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], d = tris[t + 2]; Vector2 pa = flat[a], pb = flat[b], pd = flat[d];
                float turn = (pb.x - pa.x) * (pd.y - pa.y) - (pb.y - pa.y) * (pd.x - pa.x);
                if (Mathf.Abs(turn) < 1e-9f || !Inside(q, (pa + pb + pd) / 3)) continue;
                if (turn < 0) kept.AddRange(new[] { a, b, d }); else kept.AddRange(new[] { a, d, b });
            }
            int count = flat.Count;
            L.flat = flat.ToArray(); L.side = where.ToArray(); L.triangles = kept.ToArray(); L.uv = new Vector2[count];
            var sheet = new Sheet { shape = L, flats = new Vector3[count], sag = sag.ToArray(), laced = laced.ToArray(), ropeLines = new List<int[]>() };
            for (int k = 0; k < count; k++)
            {
                sheet.flats[k] = where[k] == -2 ? c[k] : where[k] >= 0 ? Vector3.Lerp(c[where[k]], c[(where[k] + 1) % n], Along2(q, L.flat[k], where[k])) : Surface(L, c, L.flat[k]);
                L.uv[k] = StripUV((L.flat[k].x - lo.x) / lu, (L.flat[k].y - lo.y) / lv, lu, lv);
            }
            for (int k = 0; k < n; k++) sheet.ropeLines.Add(L.sides[k].Select(x => x.k).Concat(new[] { (k + 1) % n }).ToArray());
            foreach (var line in lines.Values)
            {
                var on = line.GroupBy(x => x.k).Select(g => g.First()).OrderBy(x => x.at).ToList(); var run = new List<int>();
                for (int i = 0; i + 1 < on.Count; i++)
                {
                    var middle = (L.flat[on[i].k] + L.flat[on[i + 1].k]) / 2;
                    if (Inside(q, middle) && Edge(q, middle) > 1e-3f) { if (run.Count == 0) run.Add(on[i].k); run.Add(on[i + 1].k); }
                    else { if (run.Count > 1) sheet.ropeLines.Add(run.ToArray()); run = new List<int>(); }
                }
                if (run.Count > 1) sheet.ropeLines.Add(run.ToArray());
            }
            return sheet;
        }
        private static float SagAt(Layout L, Vector2 x, float a, float b)
        {
            float cell = Mathf.Min(Mathf.Min(a, 1 - a) * L.cu, Mathf.Min(b, 1 - b) * L.cv);
            float fade = cell < 1e-6f ? 1 : Mathf.Clamp01(Edge(L.outline, x) / cell);
            return L.depth * 16 * a * (1 - a) * b * (1 - b) * fade;
        }
        private static float SagAt(Layout L, Vector2 x) => SagAt(L, x, Mathf.Repeat((x.x - L.low.x) / L.cu, 1), Mathf.Repeat((x.y - L.low.y) / L.cv, 1));
        private static Vector3 Surface(Layout L, Vector3[] c, Vector2 x)
        {
            var q = L.outline; int n = q.Length;
            if (Inside(q, x)) return L.middle + L.axisU * x.x + L.axisV * x.y + L.normal * Blend(q, L.heights, x);
            int s = NearestSide(q, x); return Vector3.Lerp(c[s], c[(s + 1) % n], Along2(q, x, s));
        }
        internal static float Blend(Vector2[] q, float[] h, Vector2 x)
        {
            int n = q.Length; var d = new Vector2[n]; var r = new double[n]; var t = new double[n];
            for (int i = 0; i < n; i++) { d[i] = q[i] - x; r[i] = d[i].magnitude; if (r[i] < 1e-6) return h[i]; }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; double cross = (double)d[i].x * d[j].y - (double)d[i].y * d[j].x, dot = (double)d[i].x * d[j].x + (double)d[i].y * d[j].y;
                if (Math.Abs(cross) < 1e-9 * r[i] * r[j] && dot < 0) return (float)((h[i] * r[j] + h[j] * r[i]) / (r[i] + r[j]));
                t[i] = cross / (r[i] * r[j] + dot);
            }
            double sw = 0, sh = 0;
            for (int i = 0; i < n; i++) { double w = (t[(i + n - 1) % n] + t[i]) / r[i]; sw += w; sh += w * h[i]; }
            return Math.Abs(sw) < 1e-12 ? h.Average() : (float)(sh / sw);
        }
        internal static bool Inside(Vector2[] q, Vector2 x)
        {
            bool inside = false;
            for (int i = 0, j = q.Length - 1; i < q.Length; j = i++)
                if (q[i].y > x.y != q[j].y > x.y && x.x < (q[j].x - q[i].x) * (x.y - q[i].y) / (q[j].y - q[i].y) + q[i].x) inside = !inside;
            return inside;
        }
        internal static float Edge(Vector2[] q, Vector2 x) { float m = float.MaxValue; for (int k = 0; k < q.Length; k++) m = Mathf.Min(m, ToSegment(x, q[k], q[(k + 1) % q.Length])); return m; }
        private static int NearestSide(Vector2[] q, Vector2 x) { int s = 0; float best = float.MaxValue; for (int k = 0; k < q.Length; k++) { float d = ToSegment(x, q[k], q[(k + 1) % q.Length]); if (d < best) { best = d; s = k; } } return s; }
        private static float Along2(Vector2[] q, Vector2 x, int k) { var ab = q[(k + 1) % q.Length] - q[k]; return Mathf.Clamp01(Vector2.Dot(x - q[k], ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f)); }
        private static float ToSegment(Vector2 x, Vector2 a, Vector2 b) { var ab = b - a; float f = Mathf.Clamp01(Vector2.Dot(x - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f)); return (a + ab * f - x).magnitude; }
        private static long EdgeKey(int a, int b) => a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
        internal static List<int> Delaunay(IList<Vector2> pts, IList<int> where)
        {
            int n = pts.Count; var x = new double[n + 3]; var y = new double[n + 3];
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                bool jitter = where[i] == -1; x[i] = pts[i].x + (jitter ? 1e-5 * Math.Sin(i * 12.9898) : 0); y[i] = pts[i].y + (jitter ? 1e-5 * Math.Sin(i * 78.233) : 0);
                x0 = Math.Min(x0, x[i]); y0 = Math.Min(y0, y[i]); x1 = Math.Max(x1, x[i]); y1 = Math.Max(y1, y[i]);
            }
            double span = Math.Max(x1 - x0, y1 - y0) + 1, cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            x[n] = cx - 20 * span; y[n] = cy - span; x[n + 1] = cx + 20 * span; y[n + 1] = cy - span; x[n + 2] = cx; y[n + 2] = cy + 20 * span;
            (int a, int b, int c, double ox, double oy, double r2) Circle(int a, int b, int c)
            {
                double ax = x[a], ay = y[a], bx = x[b], by = y[b], qx = x[c], qy = y[c], d = 2 * (ax * (by - qy) + bx * (qy - ay) + qx * (ay - by));
                if (Math.Abs(d) < 1e-18) return (a, b, c, cx, cy, double.MaxValue);
                double a2 = ax * ax + ay * ay, b2 = bx * bx + by * by, c2 = qx * qx + qy * qy;
                double ox = (a2 * (by - qy) + b2 * (qy - ay) + c2 * (ay - by)) / d, oy = (a2 * (qx - bx) + b2 * (ax - qx) + c2 * (bx - ax)) / d;
                return (a, b, c, ox, oy, (ax - ox) * (ax - ox) + (ay - oy) * (ay - oy));
            }
            var tri = new List<(int a, int b, int c, double ox, double oy, double r2)> { Circle(n, n + 1, n + 2) };
            var open = new Dictionary<long, int>(); long M = n + 3;
            void Count(int a, int b) { long k = a < b ? a * M + b : b * M + a; open[k] = open.TryGetValue(k, out var v) ? v + 1 : 1; }
            for (int p = 0; p < n; p++)
            {
                open.Clear(); var keep = new List<(int a, int b, int c, double ox, double oy, double r2)>(tri.Count + 4);
                foreach (var t in tri)
                {
                    double dx = x[p] - t.ox, dy = y[p] - t.oy;
                    if (dx * dx + dy * dy < t.r2) { Count(t.a, t.b); Count(t.b, t.c); Count(t.c, t.a); } else keep.Add(t);
                }
                foreach (var e in open) if (e.Value == 1) keep.Add(Circle((int)(e.Key / M), (int)(e.Key % M), p));
                tri = keep;
            }
            var list = new List<int>(tri.Count * 3);
            foreach (var t in tri) if (t.a < n && t.b < n && t.c < n) { list.Add(t.a); list.Add(t.b); list.Add(t.c); }
            return list;
        }
        private static Vector3[] Rope(Layout L, IEnumerable<int> line)
        {
            var p = line.Select(k => L.points[k]).ToList(); var kept = new List<Vector3> { p[0] };
            for (int n = 1; n < p.Count - 1; n++) if (Vector3.Angle(p[n] - kept[kept.Count - 1], p[n + 1] - p[n]) > .5f) kept.Add(p[n]);
            kept.Add(p[p.Count - 1]); return kept.ToArray();
        }
        internal const float EdgeBand = .5f, EdgeOutside = .15f, PoleCap = .07f, PoleStep = .1f, RopeOn = .05f, SlopeTan = 1.7320508f;
        private static void Raise(Layout L, Vector3[] c, Vector3 down, Vector3[] flats, float[] sag, IList<(Vector3 a, Vector3 b)> poles)
        {
            var up = L.normal; var q = L.outline; int n = q.Length;
            Vector2 P2(Vector3 x) => new Vector2(Vector3.Dot(x - L.middle, L.axisU), Vector3.Dot(x - L.middle, L.axisV));
            Vector2 OnLine(int k, float f) => Vector2.LerpUnclamped(q[k], q[(k + 1) % n], f);
            float[] ToSides(Vector2 x) => Enumerable.Range(0, n).Select(k => ToSegment(x, q[k], q[(k + 1) % n])).ToArray();
            float Off(int k, float f) { int m = L.sides[k].Count; return m < 2 ? f : Mathf.Clamp(f, 1f / m, 1 - 1f / m); }
            int OnSideVertex(int k, float f) { var s = L.sides[k]; int best = -1; float d = float.MaxValue; for (int i = 1; i < s.Count; i++) if (Mathf.Abs(s[i].f - f) < d) { d = Mathf.Abs(s[i].f - f); best = s[i].k; } return best; }
            int NearestPoint(Vector2 x, bool inside) { int best = -1; float d = float.MaxValue; for (int k = 0; k < L.flat.Length; k++) if ((!inside || L.side[k] == -1) && (L.flat[k] - x).sqrMagnitude < d) { d = (L.flat[k] - x).sqrMagnitude; best = k; } return best; }
            var laced = Enumerable.Range(0, L.points.Length).Where(k => L.pinned[k]).Select(k => L.points[k]).ToArray();
            var held = new List<(Vector2 x, float h, Vector3 at, int side)>();
            var fixes = new List<(float h, Vector3 at, int k, bool end)>();
            foreach (var pole in poles)
            {
                var points = new List<(Vector2 x, float h, Vector3 at, int side)>(); var pins = new List<(float h, Vector3 at, int k, bool end)>(); bool steep = false;
                var raised = new bool[n];
                for (int k = 0; k < n; k++)
                {
                    Vector2 a2 = P2(pole.a), r = P2(pole.b) - a2, s = q[(k + 1) % n] - q[k];
                    if (!Crossing(a2, a2 + r, q[k], q[(k + 1) % n], out float t, out _)) continue;
                    float slope = Mathf.Abs(r.x * s.y - r.y * s.x) / s.magnitude, dt = slope > 1e-6f ? RopeOn / slope : 1;
                    float t0 = Mathf.Clamp01(t - dt), t1 = Mathf.Clamp01(t + dt);
                    var p = Vector3.Lerp(pole.a, pole.b, Vector3.Dot(pole.b - pole.a, up) >= 0 ? t1 : t0);
                    float f = Along2(q, P2(p), k); var line = Vector3.Lerp(c[k], c[(k + 1) % n], f);
                    float lift = Vector3.Dot(p - line, up);
                    if (lift < 0) continue;
                    raised[k] = true; var on = line + up * lift;
                    points.Add((OnLine(k, Off(k, f)), lift + PoleCap, on, k));
                    int v = OnSideVertex(k, f); if (v >= 0) pins.Add((lift + PoleCap, on, v, false));
                }
                float Room(Vector2 x, float[] to, int own) { float m = q.Min(z => (z - x).magnitude); for (int k = 0; k < n; k++) if (k != own && !raised[k]) m = Mathf.Min(m, to[k]); return m * SlopeTan; }
                foreach (var z in points) { var x = P2(z.at); if (z.h - PoleCap > Room(x, ToSides(x), z.side)) steep = true; }
                var byEdge = new List<(float h, Vector3 at, int k, float outward, bool end)>();
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(pole.a, pole.b) / PoleStep));
                for (int st = 0; st <= steps; st++)
                {
                    bool end = st == 0 || st == steps;
                    var p = Vector3.Lerp(pole.a, pole.b, (float)st / steps); var x = P2(p);
                    var to = ToSides(x); int side = 0; for (int k = 1; k < n; k++) if (to[k] < to[side]) side = k;
                    bool inside = Inside(q, x);
                    if (!inside && to[side] > EdgeOutside) continue;
                    var spot = inside ? x : OnLine(side, Along2(q, x, side));
                    var sheet = Surface(L, c, spot); float sagHere = SagAt(L, spot), lift = Vector3.Dot(p - sheet, up);
                    var model = sheet + down * sagHere; float hang = Cap * 1.41f * laced.Min(z => Vector3.Distance(z, model));
                    if (lift + PoleCap < -sagHere - hang) continue;
                    if (raised[side] && to[side] < EdgeBand)
                    {
                        if (!inside) continue;
                        if (lift > Room(x, to, -1)) steep = true;
                        points.Add((x, lift + PoleCap, p, -1));
                        int any = NearestPoint(x, false), v = NearestPoint(x, true);
                        if (any >= 0 && L.side[any] == -1 && v >= 0) pins.Add((lift + PoleCap, p, v, end));
                        continue;
                    }
                    if (inside && to[side] >= EdgeBand) { if (lift > Room(x, to, -1)) steep = true; points.Add((x, lift + PoleCap, p, -1)); int v = NearestPoint(x, true); if (v >= 0) pins.Add((lift + PoleCap, p, v, end)); continue; }
                    if (lift < 0) continue;
                    if (lift > Room(x, to, side)) steep = true;
                    float fo = Off(side, Along2(q, x, side));
                    points.Add((OnLine(side, fo), lift + PoleCap, p, side));
                    int w = OnSideVertex(side, fo); if (w >= 0) byEdge.Add((lift + PoleCap, p, w, inside ? -to[side] : to[side], end));
                }
                foreach (var g in byEdge.GroupBy(z => z.k))
                {
                    float most = g.Max(z => z.outward);
                    var on = g.Where(z => z.outward >= most - PoleStep).OrderByDescending(z => z.h).ThenByDescending(z => z.outward).First();
                    pins.Add((on.h, on.at, g.Key, on.end));
                }
                if (steep) { L.tallTops.Add(pole.b); continue; }
                if (points.Count == 0) continue;
                held.AddRange(points); fixes.AddRange(pins); L.heldTops.Add(pole.b);
            }
            if (held.Count == 0) return;
            for (int k = 0; k < L.points.Length; k++)
            {
                var x = L.flat[k]; float lift = 0, near = 0;
                foreach (var h in held)
                {
                    if (h.h <= 0) continue;
                    var d = x - h.x; float dist = d.magnitude, share;
                    if (dist < 1e-5f) share = 1;
                    else { float exit = Exit(q, h.x, d / dist); share = exit < 1e-5f ? 0 : Mathf.Clamp01(1 - dist / exit); }
                    lift = Mathf.Max(lift, h.h * share); near = Mathf.Max(near, share);
                }
                L.points[k] = flats[k] + up * lift + down * sag[k] * (1 - near);
            }
            foreach (var g in fixes.GroupBy(x => x.k))
            {
                var by = g.ToList(); var spot = L.flat[g.Key];
                int w = Rules.TarpClaim(by.Select(x => (x.h, x.end, (P2(x.at) - spot).magnitude)).ToList());
                if (w < 0) continue;
                L.points[g.Key] = by[w].at + up * PoleCap; L.pinned[g.Key] = true;
            }
        }
        private static float Exit(Vector2[] q, Vector2 o, Vector2 dir)
        {
            float best = float.MaxValue;
            for (int k = 0; k < q.Length; k++)
            {
                Vector2 a = q[k], s = q[(k + 1) % q.Length] - a, w = a - o; float den = dir.x * s.y - dir.y * s.x;
                if (Mathf.Abs(den) < 1e-6f * s.magnitude) continue;
                float t = (w.x * s.y - w.y * s.x) / den, f = (w.x * dir.y - w.y * dir.x) / den;
                if (t > 1e-4f && f >= -1e-5f && f <= 1 + 1e-5f) best = Mathf.Min(best, t);
            }
            return best == float.MaxValue ? 0 : best;
        }
        private static bool Crossing(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t, out float f)
        {
            Vector2 r = b - a, s = d - c, w = c - a; float den = r.x * s.y - r.y * s.x; t = f = 0;
            if (Mathf.Abs(den) < 1e-8f) return false;
            t = (w.x * s.y - w.y * s.x) / den; f = (w.x * r.y - w.y * r.x) / den;
            return t >= 0 && t <= 1 && f >= 0 && f <= 1;
        }
        internal static Vector2 StripUV(float a, float b, float lu, float lv) => lu > lv ? new Vector2(b, a) : new Vector2(a, b);
        private static int Cells(float length) => Mathf.Clamp(Mathf.CeilToInt(length / CellMax - 1e-4f), 1, MaxPoints - 1);
        private static int PerCell(float length, int cells) => Mathf.Clamp(Mathf.RoundToInt(length / Spacing / cells), Mathf.CeilToInt((MinPoints - 1) / (float)cells), Mathf.Max(1, (MaxPoints - 1) / cells));
    }
    internal static class TarpCloth
    {
        internal static Tarp Build(Transform parent, bool onShip, Vector3[] corners, Quaternion[] turns, float health = Tarps.FullHealth, Transform placedLike = null, ShipItem leaving = null, string colour = null, bool nailed = false)
        {
            var root = new GameObject("canvas tarp"); root.transform.SetParent(parent, false);
            if (placedLike) { root.transform.localPosition = placedLike.localPosition; root.transform.localRotation = placedLike.localRotation; }
            var tarp = root.AddComponent<Tarp>(); Tarp.Made.Add(tarp); tarp.onShip = onShip; tarp.corners = corners; tarp.turns = turns; tarp.colour = colour ?? ConfigColour; tarp.nailed = nailed;
            tarp.startHealth = Mathf.Clamp(float.IsNaN(health) ? Tarps.FullHealth : health, 0, Tarps.FullHealth); tarp.startClock = Tarps.Now; tarp.torn = tarp.startHealth <= 0;
            bool cutout = tarp.torn && FindTornShader();
            var layout = TarpShapes.Plan(corners, parent.InverseTransformDirection(Vector3.down), PoleLines(root.transform, onShip, corners, leaving)); tarp.layout = layout;
            if (cutout) { layout.uv = new Vector2[layout.flat.Length]; for (int k = 0; k < layout.uv.Length; k++) layout.uv[k] = new Vector2((layout.flat[k].x - layout.low.x) / layout.lu, (layout.flat[k].y - layout.low.y) / layout.lv); }
            var sheet = new GameObject("canvas"); sheet.transform.SetParent(root.transform, false);
            var mesh = new Mesh { name = "canvas tarp" };
            mesh.vertices = layout.points; mesh.uv = layout.uv; mesh.triangles = layout.triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            tarp.material = cutout ? TornMaterial(layout, Tarps.Sides(corners), out tarp.texture) : WholeMaterial(); Fade(tarp, tarp.Health);
            var skin = sheet.AddComponent<SkinnedMeshRenderer>(); skin.sharedMesh = mesh; skin.sharedMaterial = tarp.material;
            var cloth = sheet.AddComponent<Cloth>(); tarp.cloth = cloth;
            cloth.damping = .25f; cloth.stretchingStiffness = 1; cloth.bendingStiffness = 1; cloth.useTethers = false; cloth.useGravity = true;
            cloth.clothSolverFrequency = 60; cloth.worldVelocityScale = 0; cloth.worldAccelerationScale = 0;
            tarp.Caps();
            var wind = sheet.AddComponent<WindClothSimple>(); wind.staticMultiplier = 1; wind.shipRigidbody = onShip ? TarpRecords.Up<Rigidbody>(parent) : null;
            foreach (var r in layout.ropes.SelectMany(l => Enumerable.Range(0, l.Length - 1).Select(n => new[] { l[n], l[n + 1] })))
            {
                var o = new GameObject("canvas rope"); o.transform.SetParent(root.transform, false); o.transform.localPosition = r[0];
                var end = new GameObject("canvas rope end"); end.transform.SetParent(root.transform, false); end.transform.localPosition = r[1];
                var line = o.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.positionCount = 2; line.SetPositions(new[] { o.transform.position, end.transform.position });
                line.startWidth = line.endWidth = TarpShapes.RopeWidth; line.sharedMaterial = RopeMaterial; line.textureMode = LineTextureMode.Tile;
                var rope = o.AddComponent<RopeEffect>(); rope.attachment = end.transform; rope.ropeWidth = TarpShapes.RopeWidth; rope.currentRopeLength = 0;
            }
            tarp.knots = new GameObject[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                var k = new GameObject("canvas knot"); k.transform.SetParent(root.transform, false); k.transform.localPosition = corners[i]; k.transform.localRotation = turns[i];
                k.AddComponent<MeshFilter>().sharedMesh = Tarps.KnotMesh; var unseen = k.AddComponent<MeshRenderer>(); unseen.sharedMaterial = Tarps.KnotMaterial; unseen.enabled = false;
                Tarps.KnotLook(k.transform, Tarps.KnotSize, Tarps.KnotMaterial, Tarps.KnotLookName); k.AddComponent<PackLook>().child = Tarps.KnotLookName; tarp.knots[i] = k;
                var touch = k.AddComponent<SphereCollider>(); touch.isTrigger = true; touch.radius = .15f; touch.center = new Vector3(0, 0, -Tarps.KnotSize / 2);
                var button = k.AddComponent<TarpKnot>(); button.tarp = tarp; button.corner = i; button.lookText = ""; button.description = "";
            }
            tarp.SetCover(layout.points); TarpCover.RecheckUnder(tarp);
            var was = placedLike ? placedLike.GetComponent<Tarp>() : null;
            if (onShip && was && was.skyKnown) { tarp.sky = was.sky; tarp.skyKnown = true; }
            if (onShip) { TarpRain.CastSky(tarp); TarpRain.ShipRain(parent); }
            Plugin.Log?.LogInfo("Canvas tarp " + (tarp.torn ? "torn" : "tied") + " " + (onShip ? "on " + parent.name : "on land") + ": sides " + string.Join(" ", Tarps.Sides(corners).Select(s => s.ToString("F1"))) + " m, "
                + layout.points.Length + " points, " + layout.pinned.Count(p => p) + " laced, " + layout.ropes.Count + " ropes" + (layout.heldTops.Count > 0 ? ", held up by " + layout.heldTops.Count + " pole(s)" : "") + ", health " + tarp.startHealth.ToString("F1")
                + (onShip ? tarp.skyKnown ? ", " + TarpRain.TopArea(corners).ToString("F1") + " m² from above, " + (tarp.sky * 100).ToString("F0") + "% open to the sky" : ", sky not cast yet (ship switched off)" : "") + ".");
            return tarp;
        }

        internal static Tarp Tear(Tarp old)
        {
            Tarp.All.Remove(old);
            var torn = Build(old.transform.parent, old.onShip, old.corners, old.turns, 0, old.transform, null, old.colour, old.nailed);
            if (Tarps.LastTarp == old) Tarps.LastTarp = torn;
            UnityEngine.Object.Destroy(old.gameObject);
            return torn;
        }

        internal const string TooTall = "Pole too tall for this tarp";
        internal static List<(Vector3 a, Vector3 b)> PoleLines(Transform root, bool onShip, Vector3[] corners, ShipItem leaving = null)
        {
            var lines = new List<(Vector3 a, Vector3 b)>(); if (!root || !WoodEntry.WoodPoles.Registered) return lines;
            var frame = onShip ? root.parent : null; var walk = frame ? Tarps.Link(frame)?.walkCollider : null;
            if (onShip && !walk) return lines;
            WoodEntry.WoodPoles.Live.RemoveWhere(x => !x);
            foreach (var pole in WoodEntry.WoodPoles.Live) { if (pole == leaving) continue; PoleLine(pole, root, frame, walk, corners, lines); }
            return lines;
        }
        private static readonly List<Vector3> bentLine = new List<Vector3>();
        private static int PoleLine(ShipItem pole, Transform root, Transform frame, Transform walk, Vector3[] corners, List<(Vector3 a, Vector3 b)> into)
        {
            bool onShip = frame;
            if (!pole || !pole.sold || !pole.nailed || WoodEntry.PoleCarry.Riding(pole) || !pole.itemRigidbodyC || (onShip ? pole.currentActualBoat != frame : pole.currentActualBoat)) return 0;
            var body = pole.itemRigidbodyC.transform;
            if (corners != null)
            {
                var colliders = body.GetComponentsInChildren<Collider>(true).Where(Tarps.Solid).ToArray();
                foreach (var k in corners)
                {
                    var p = root.TransformPoint(k); if (onShip) p = walk.TransformPoint(frame.InverseTransformPoint(p));
                    if (colliders.Any(x => (Tarps.Closest(x, p) - p).sqrMagnitude <= Tarps.OnItem * Tarps.OnItem)) return 0;
                }
            }
            Vector3 Mapped(Vector3 p) => root.InverseTransformPoint(onShip ? frame.TransformPoint(walk.InverseTransformPoint(p)) : p);
            float length = WoodEntry.WoodPoles.Length(pole);
            if (!WoodEntry.WoodCuts.PoleCurve(pole, length, bentLine)) { into.Add((Mapped(body.position), Mapped(body.position - body.forward * length))); return 1; }
            for (int i = 0; i + 1 < bentLine.Count; i++) into.Add((Mapped(body.TransformPoint(bentLine[i])), Mapped(body.TransformPoint(bentLine[i + 1]))));
            return bentLine.Count - 1;
        }
        internal static Tarp Reshape(Tarp old, ShipItem leaving = null)
        {
            Tarp.All.Remove(old);
            var fresh = Build(old.transform.parent, old.onShip, old.corners, old.turns, old.Health, old.transform, leaving, old.colour, old.nailed);
            if (Tarps.LastTarp == old) Tarps.LastTarp = fresh;
            UnityEngine.Object.Destroy(old.gameObject);
            return fresh;
        }
        private static readonly List<(Vector3 a, Vector3 b)> mineLines = new List<(Vector3 a, Vector3 b)>();
        internal static int PoleMoved(ShipItem pole, bool leaving)
        {
            if (!Tarps.Registered || !WoodEntry.WoodPoles.Registered || !pole || Tarps.Unloading(pole)) return 0;
            int reshaped = 0; bool tall = false;
            foreach (var tarp in Tarp.All.ToList())
            {
                if (!tarp || tarp.corners == null || tarp.layout == null || !tarp.transform.parent) continue;
                var frame = tarp.onShip ? tarp.transform.parent : null; var walk = frame ? Tarps.Link(frame)?.walkCollider : null;
                if (tarp.onShip ? !walk || pole.currentActualBoat != frame : pole.currentActualBoat) continue;
                var plan = TarpShapes.Plan(tarp.corners, tarp.transform.parent.InverseTransformDirection(Vector3.down), PoleLines(tarp.transform, tarp.onShip, tarp.corners, leaving ? pole : null));
                mineLines.Clear(); if (!leaving) PoleLine(pole, tarp.transform, frame, walk, null, mineLines);
                if (mineLines.Any(m => plan.tallTops.Any(t => (t - m.b).sqrMagnitude < 1e-4f))) tall = true;
                if (plan.heldTops.Count == tarp.layout.heldTops.Count && plan.heldTops.All(t => tarp.layout.heldTops.Any(o => (o - t).sqrMagnitude < 1e-4f))) continue;
                Reshape(tarp, leaving ? pole : null); reshaped++;
            }
            if (tall) Notice.Show(TooTall);
            if (reshaped > 0 || tall) Plugin.Log?.LogInfo("Wood pole " + (leaving ? "removed" : pole.nailed ? "nailed" : "un-nailed") + ": " + reshaped + " canvas tarp(s) reshaped" + (tall ? "; too tall for a tarp over it" : "") + ".");
            return reshaped;
        }
        internal sealed class Tears
        {
            internal readonly List<(Vector2 at, float r, float p1, float p2, float p3)> holes = new List<(Vector2 at, float r, float p1, float p2, float p3)>();
            internal readonly List<Vector2[]> rips = new List<Vector2[]>(); internal System.Random rnd;
            internal static float Outline((Vector2 at, float r, float p1, float p2, float p3) h, float a) => h.r * (1 + .3f * Mathf.Sin(3 * a + h.p1) + .18f * Mathf.Sin(5 * a + h.p2) + .1f * Mathf.Sin(9 * a + h.p3));
        }
        internal static Tears PlanTears(TarpShapes.Layout L, float[] sides)
        {
            float lu = L.lu, lv = L.lv;
            var T = new Tears { rnd = new System.Random(Rules.TearSeed(sides)) }; var rnd = T.rnd; float R() => (float)rnd.NextDouble();
            float Room(Vector2 p) { var x = p + L.low; return TarpShapes.Inside(L.outline, x) ? TarpShapes.Edge(L.outline, x) : -1; }
            float area = Mathf.Abs(TarpShapes.Area(L.outline)), grow = Mathf.Clamp(Mathf.Sqrt(area) / 3.5f, 1, 1.5f);
            for (int n = Mathf.Clamp(Mathf.RoundToInt(area / 3), 2, 12); n > 0; n--)
            {
                float r = Mathf.Clamp((.15f + .15f * R()) * grow, .02f, (Mathf.Min(lu, lv) / 2 - .15f) / 2.1f), clear = 2.1f * r + .15f;
                float U(float side) => side > 2 * clear ? Mathf.Clamp(side * (.2f + .6f * R()), clear, side - clear) : side / 2;
                var at = new Vector2(U(lu), U(lv)); float need = Mathf.Min(clear, Mathf.Min(lu, lv) / 2) - 1e-4f;
                for (int tries = 1; tries < 8 && (Room(at) < need || T.holes.Any(o => (o.at - at).magnitude < 1.3f * (o.r + r))); tries++) at = new Vector2(U(lu), U(lv));
                if (Room(at) < need) continue;
                T.holes.Add((at, r, 6.283f * R(), 6.283f * R(), 6.283f * R()));
            }
            for (int n = T.holes.Count > 0 ? rnd.Next(3) : 0; n > 0; n--)
            {
                var p = T.holes[rnd.Next(T.holes.Count)].at; float dir = 6.283f * R(); var line = new List<Vector2> { p };
                for (int s = 2 + rnd.Next(2); s > 0; s--)
                {
                    dir += (R() - .5f) * 1.2f; var next = p + new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * (.12f + .08f * R());
                    if (Room(next) < .25f) break;
                    line.Add(p = next);
                }
                if (line.Count > 1) T.rips.Add(line.ToArray());
            }
            return T;
        }
        internal const string TornShaderName = "Ciconia Studio/Double Sided/Transparent/Diffuse Bump Cutout";
        internal const float TornPixelsPerMetre = 128; internal const int TornTextureMax = 1024;
        internal static Shader TornShader; private static Material tornKeeper;
        internal const int RoofQueue = 2000;
        internal static bool FindTornShader()
        {
            if (TornShader) return true;
#pragma warning disable SW014
            TornShader = Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(s => s && s.name == TornShaderName) ?? Shader.Find(TornShaderName);
#pragma warning restore SW014
            if (!TornShader) return false;
            tornKeeper = new Material(TornShader) { name = "canvas torn cloth" };
            tornKeeper.SetFloat("_Glossiness", 0); tornKeeper.SetFloat("_SpecularIntensity", 0); tornKeeper.SetColor("_SpecColor", Color.black);
            tornKeeper.renderQueue = RoofQueue;
            Plugin.Log?.LogInfo("Canvas: torn tarps show their holes with " + TornShaderName + ".");
            return true;
        }
        internal static Material TornMaterial(TarpShapes.Layout L, float[] sides, out Texture2D texture)
        {
            texture = TornTexture(L, sides);
            var m = new Material(tornKeeper) { name = "canvas tarp torn cloth", mainTexture = texture };
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", .5f);
            return m;
        }
        internal static Material WholeMaterial()
        {
            if (FindTornShader())
            {
                var t = new Material(tornKeeper) { name = "canvas tarp cloth", mainTexture = Canvas };
                if (t.HasProperty("_Cutoff")) t.SetFloat("_Cutoff", .5f);
                return t;
            }
            return new Material(ClothMaterial) { name = "canvas tarp cloth", mainTexture = Canvas, mainTextureScale = Vector2.one, mainTextureOffset = Vector2.zero };
        }

        internal static readonly Rect RoofBox039 = Rect.MinMaxRect(.6413f, .0022f, .9967f, .4071f);
        internal const float StripLeft = .10f, StripRight = .44f, StripTop = .14f, StripBottom = .86f;
        internal static Rect StripBox(Rect roof) => Rect.MinMaxRect(roof.xMin + StripLeft * roof.width, roof.yMax - StripBottom * roof.height,
            roof.xMin + StripRight * roof.width, roof.yMax - StripTop * roof.height);
        internal static Rect RoofBox(out string from)
        {
            from = "0.39.2's box";
            try
            {
#pragma warning disable SW014
                var mesh = Resources.FindObjectsOfTypeAll<Mesh>().FirstOrDefault(m => m && m.name == "roof_cloth" && m.isReadable && m.vertexCount > 0);
#pragma warning restore SW014
                if (!mesh) return RoofBox039;
                var uv = mesh.uv; if (uv == null || uv.Length == 0) return RoofBox039;
                var box = Rect.MinMaxRect(uv.Min(p => p.x), uv.Min(p => p.y), uv.Max(p => p.x), uv.Max(p => p.y));
                if (box.xMin < 0 || box.yMin < 0 || box.xMax > 1 || box.yMax > 1 || box.width < .05f || box.height < .05f) return RoofBox039;
                from = "the roof's mesh"; return box;
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Canvas: the roof's box not read (" + e.Message + "); 0.39.2's is used."); return RoofBox039; }
        }
        private static Texture2D canvas;
        internal static Texture2D Canvas
        {
            get
            {
                if (canvas) return canvas;
                var src = ClothMaterial.mainTexture; var box = StripBox(RoofBox(out var from));
                int w = src ? Mathf.Clamp(Mathf.RoundToInt(box.width * src.width), 16, 2048) : 16, h = src ? Mathf.Clamp(Mathf.RoundToInt(box.height * src.height), 16, 2048) : 16;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "canvas tarp strip", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32); var was = RenderTexture.active;
                try
                {
                    if (src) Graphics.Blit(src, rt, box.size, box.position);
                    RenderTexture.active = rt; if (!src) GL.Clear(false, true, Color.white);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                    var px = tex.GetPixels32(); for (int i = 0; i < px.Length; i++) px[i].a = 255;
                    tex.SetPixels32(px); tex.Apply(true, true);
                }
                finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); }
                Plugin.Log?.LogInfo("Canvas: the strip " + box.xMin.ToString("F4") + "-" + box.xMax.ToString("F4") + " x " + box.yMin.ToString("F4") + "-" + box.yMax.ToString("F4")
                    + " of " + (src ? src.name : "no texture") + " (" + w + " x " + h + " px), from " + from + ".");
                return canvas = tex;
            }
        }
        internal static Texture2D TornTexture(TarpShapes.Layout L, float[] sides)
        {
            float lu = L.lu, lv = L.lv;
            int w = Mathf.Clamp(Mathf.RoundToInt(lu * TornPixelsPerMetre), 64, TornTextureMax), h = Mathf.Clamp(Mathf.RoundToInt(lv * TornPixelsPerMetre), 64, TornTextureMax);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "canvas torn", wrapMode = TextureWrapMode.Clamp };
            bool turned = lu > lv; int bw = turned ? h : w, bh = turned ? w : h;
            var rt = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.ARGB32); var was = RenderTexture.active;
            var read = new Texture2D(bw, bh, TextureFormat.RGBA32, false); Color32[] strip;
            try
            {
                Graphics.Blit(Canvas, rt); RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, bw, bh), 0, 0, false); strip = read.GetPixels32();
            }
            finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(read); }
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = turned ? strip[x * bw + y] : strip[y * w + x]; c.a = 255; px[y * w + x] = c; }
            var T = PlanTears(L, sides); var rnd = T.rnd; float R() => (float)rnd.NextDouble();
            float mx = lu / w, my = lv / h; int salt = rnd.Next();
            float Grain(int x, int y) { unchecked { uint k = (uint)(x * 73856093 ^ y * 19349663 ^ salt); k ^= k >> 13; k *= 0x5bd1e995; k ^= k >> 15; return (k & 0xffffff) / 16777216f; } }
            IEnumerable<(int x, int y, Vector2 p)> Box(Vector2 lo, Vector2 hi)
            {
                for (int y = Mathf.Max(0, (int)(lo.y / my)); y <= Mathf.Min(h - 1, (int)(hi.y / my)); y++)
                    for (int x = Mathf.Max(0, (int)(lo.x / mx)); x <= Mathf.Min(w - 1, (int)(hi.x / mx)); x++) yield return (x, y, new Vector2((x + .5f) * mx, (y + .5f) * my));
            }
            foreach (var hole in T.holes)
            {
                float q4 = 6.283f * R(), q5 = 6.283f * R();
                var threads = Enumerable.Range(0, rnd.Next(3)).Select(_ => (o: hole.at + new Vector2(R() - .5f, R() - .5f) * hole.r, a: 3.1416f * R(), q: 6.283f * R())).ToList();
                float reach = 1.9f * hole.r;
                foreach (var (x, y, p) in Box(hole.at - Vector2.one * reach, hole.at + Vector2.one * reach))
                {
                    var d = p - hole.at; float a = Mathf.Atan2(d.y, d.x);
                    float s = d.magnitude / (Tears.Outline(hole, a) * (1 + .06f * Mathf.Sin(23 * a + q4) + .04f * Mathf.Sin(41 * a + q5)));
                    if (s > .9f + .18f * Grain(x, y)) continue;
                    if (threads.Any(t => { var along = new Vector2(Mathf.Cos(t.a), Mathf.Sin(t.a)); var off = p - t.o;
                        return Mathf.Abs(Vector2.Dot(off, new Vector2(-along.y, along.x)) + .01f * Mathf.Sin(40 * Vector2.Dot(off, along) + t.q)) < .005f; })) continue;
                    px[y * w + x].a = 0;
                }
            }
            foreach (var line in T.rips)
            {
                float total = 0; for (int s = 0; s + 1 < line.Length; s++) total += (line[s + 1] - line[s]).magnitude;
                var lo = line.Aggregate(Vector2.Min) - Vector2.one * .03f; var hi = line.Aggregate(Vector2.Max) + Vector2.one * .03f;
                foreach (var (x, y, p) in Box(lo, hi))
                {
                    float best = float.MaxValue, at = 0, from = 0;
                    for (int s = 0; s + 1 < line.Length; s++)
                    {
                        Vector2 a = line[s], ab = line[s + 1] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                        float dist = (p - (a + ab * t)).magnitude; if (dist < best) { best = dist; at = from + t * ab.magnitude; }
                        from += ab.magnitude;
                    }
                    if (best < .015f * (1 - at / Mathf.Max(total, 1e-4f)) * (.6f + .8f * Grain(x, y))) px[y * w + x].a = 0;
                }
            }
            for (int n = rnd.Next(4); n > 0; n--)
            {
                int side = rnd.Next(L.outline.Length); Vector2 a = L.outline[side] - L.low, ab = L.outline[(side + 1) % L.outline.Length] - L.outline[side];
                float length = ab.magnitude, along = .2f + (length - .4f) * R(), r = .02f + .02f * R();
                if (length < .6f) continue;
                var c = a + ab / length * along;
                foreach (var (x, y, p) in Box(c - Vector2.one * r * 1.2f, c + Vector2.one * r * 1.2f)) if ((p - c).magnitude < r * (.8f + .4f * Grain(x, y))) px[y * w + x].a = 0;
            }
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }
        internal const float WornDarker = .25f;
        internal static Color Worn(Color c) { var w = c * (1 - WornDarker); w.a = c.a; return w; }
        internal static string ConfigColour => Rules.TarpColourOf(Settings.TarpColour?.Value, Settings.TarpColourCode?.Value);
        internal static Color ColorOf(string colour)
        {
            Color c = FadedColor; if (string.IsNullOrEmpty(colour)) return c;
            if (colour[0] == '#') return ColorUtility.TryParseHtmlString(colour, out var code) ? new Color(code.r, code.g, code.b, c.a) : c;
            var sail = PrefabsDirectory.instance ? PrefabsDirectory.instance.sailColors : null;
            return sail != null && int.TryParse(colour, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= sail.Length ? new Color(sail[n - 1].r, sail[n - 1].g, sail[n - 1].b, c.a) : c;
        }
        internal static void Fade(Tarp t, float health)
        {
            t.shown = health;
            if (t.material && t.material.HasProperty("_Color")) { var n = ColorOf(t.colour); t.material.color = Color.Lerp(n, Worn(n), 1 - health / Tarps.FullHealth); }
        }
        internal static bool Rebase(bool wasWearing)
        {
            var tarps = Tarp.All.Concat(Resources.FindObjectsOfTypeAll<Tarp>()).Where(t => t).Distinct().ToList();
            foreach (var tarp in tarps) tarp.Rebase(wasWearing);
            Plugin.Log?.LogInfo("Tarp wearing " + (Settings.TarpWearing ? "on" : "off") + ": " + tarps.Count + " tarp(s) re-based.");
            return Settings.TarpWearing;
        }
        internal static Color ClothColor => ClothMaterial.HasProperty("_Color") ? ClothMaterial.color : Color.white;
        private static Color? fadedColor;
        internal static Color FadedColor
        {
            get
            {
                if (fadedColor.HasValue) return fadedColor.Value;
                Color b = ClothColor, m = Mean(Canvas), seen = new Color(m.r * b.r, m.g * b.g, m.b * b.b);
                float l = .299f * seen.r + .587f * seen.g + .114f * seen.b;
                var target = new Color(l, l, l) * .85f;
                float Tint(float want, float has) => has > .01f ? Mathf.Clamp(want / has, 0, 2) : 1;
                fadedColor = new Color(b.r * Tint(target.r, seen.r), b.g * Tint(target.g, seen.g), b.b * Tint(target.b, seen.b), b.a);
                Plugin.Log?.LogInfo("Canvas cloth: colour " + b + ", texture mean " + m + ", faded " + fadedColor.Value + ".");
                return fadedColor.Value;
            }
        }
        private static Color Mean(Texture tex)
        {
            if (!tex) return Color.white;
            var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32); var was = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt); RenderTexture.active = rt;
                var read = new Texture2D(8, 8, TextureFormat.RGBA32, false); read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                var px = read.GetPixels(); UnityEngine.Object.Destroy(read);
                var sum = px.Aggregate(Color.clear, (s, c) => s + c); return sum / px.Length;
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Canvas cloth colour not read; fading assumes a white texture. " + e.Message); return Color.white; }
            finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); }
        }

        private static Material clothMaterial, ropeMaterial;
        internal static Material ClothMaterial
        {
            get
            {
                if (clothMaterial) return clothMaterial;
#pragma warning disable SW014
                clothMaterial = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "dhow small cloth paint")
                    ?? Resources.FindObjectsOfTypeAll<WindClothSimple>().Select(w => w.GetComponent<SkinnedMeshRenderer>()).Where(r => r && r.sharedMaterial).Select(r => r.sharedMaterial).FirstOrDefault();
#pragma warning restore SW014
                return clothMaterial ? clothMaterial : Tarps.PackTemplate.GetComponent<MeshRenderer>().sharedMaterial;
            }
        }
        internal static Material RopeMaterial
        {
            get
            {
                if (ropeMaterial) return ropeMaterial;
                ropeMaterial = Resources.FindObjectsOfTypeAll<RopeEffect>().Select(r => r.GetComponent<LineRenderer>()).Where(l => l && l.sharedMaterial).Select(l => l.sharedMaterial).FirstOrDefault()
                    ?? Resources.FindObjectsOfTypeAll<LineRenderer>().Where(l => l.sharedMaterial && l.sharedMaterial.name.ToLowerInvariant().Contains("rope")).Select(l => l.sharedMaterial).FirstOrDefault();
                return ropeMaterial ? ropeMaterial : ClothMaterial;
            }
        }
    }
    internal static class TarpCover
    {
        internal static readonly string[] RoofNames = { "roof_cloth", "canopy", "canopy_001", "cabin_cloth_only", "canvas_roof_001" };
        private static readonly List<Cloth> roofs = new List<Cloth>(); private static int roofsAt = -1;
        private static readonly Dictionary<Mesh, int[]> roofTriangles = new Dictionary<Mesh, int[]>();
        internal static List<Cloth> CountedRoofs()
        {
            if (roofsAt == Time.frameCount) return roofs;
            roofsAt = Time.frameCount; roofs.Clear();
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Cloth>()) if (Array.IndexOf(RoofNames, c.name) >= 0 && c.GetComponentInParent<PurchasableBoat>()) roofs.Add(c);
            return roofs;
        }
        internal static bool CoverAbove(Vector3 p, float reach) => CoverAbove(p, Vector3.up, reach);
        internal static bool CoverAbove(Vector3 p, Vector3 up, float reach) => CoverAbove(p, up, reach, null);
        internal static bool CoverAbove(Vector3 p, Vector3 up, float reach, Tarp except)
        {
            foreach (var t in Tarp.All)
                if (t && t != except && t.cloth && t.isActiveAndEnabled && t.coverShape != null && t.Health > 0 && Crosses(t.cloth.transform, t.coverShape, t.layout.triangles, t.coverBounds, p, up * reach)) return true;
            foreach (var c in CountedRoofs())
            {
                if (scanDepth > 0 && scanRoofs.TryGetValue(c, out var kept))
                {
                    if (kept.tris != null && Crosses(c.transform, kept.v, kept.tris, kept.b, p, up * reach)) return true;
                    continue;
                }
                var skin = c.GetComponent<SkinnedMeshRenderer>(); var mesh = skin ? skin.sharedMesh : null;
                if (!mesh) { if (scanDepth > 0) scanRoofs[c] = (null, null, default); continue; }
                if (!roofTriangles.TryGetValue(mesh, out var tris)) roofTriangles[mesh] = tris = mesh.isReadable ? mesh.triangles : null;
                if (tris == null) { if (scanDepth > 0) scanRoofs[c] = (null, null, default); continue; }
                var v = c.vertices; if (v.Length != mesh.vertexCount) v = mesh.vertices;
                var b = new Bounds(v[0], Vector3.zero); foreach (var x in v) b.Encapsulate(x);
                if (scanDepth > 0) scanRoofs[c] = (tris, v, b);
                if (Crosses(c.transform, v, tris, b, p, up * reach)) return true;
            }
            return false;
        }
        private static int scanDepth;
        private static readonly Dictionary<Cloth, (int[] tris, Vector3[] v, Bounds b)> scanRoofs = new Dictionary<Cloth, (int[] tris, Vector3[] v, Bounds b)>();
        internal static void BeginScan() => scanDepth++;
        internal static void EndScan() { if (--scanDepth <= 0) { scanDepth = 0; scanRoofs.Clear(); } }
        private static bool Crosses(Transform t, Vector3[] v, int[] tri, Bounds b, Vector3 p, Vector3 ray)
        {
            Vector3 o = t.InverseTransformPoint(p), d = t.InverseTransformVector(ray);
            var seg = new Bounds(o, Vector3.zero); seg.Encapsulate(o + d); if (!seg.Intersects(b)) return false;
            for (int i = 0; i + 2 < tri.Length; i += 3) if (Hits(o, d, v[tri[i]], v[tri[i + 1]], v[tri[i + 2]])) return true;
            return false;
        }
        internal static bool Hits(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float inv = 1 / det; var s = o - a; float u = inv * Vector3.Dot(s, h); if (u < 0 || u > 1) return false;
            var q = Vector3.Cross(s, e1); float w = inv * Vector3.Dot(d, q); if (w < 0 || u + w > 1) return false;
            float t = inv * Vector3.Dot(e2, q); return t > 0 && t <= 1;
        }
        internal static void RecheckUnder(Tarp t)
        {
            if (!t || t.coverShape == null) return;
            var sheet = t.cloth ? t.cloth.transform : t.transform;
            var area = new Bounds(sheet.TransformPoint(t.coverShape[0]), Vector3.zero); foreach (var v in t.coverShape) area.Encapsulate(sheet.TransformPoint(v));
            if (t.onShip) { if (t.transform.parent) CoverEvents.RecheckUnder(t.transform.parent, area); return; }
            foreach (var c in CargoCondition.Active)
            {
                if (!c || !c.Item || c.Item.currentActualBoat) continue;
                var o = c.WorldBounds;
                if (o.max.x > area.min.x - .25f && o.min.x < area.max.x + .25f && o.max.z > area.min.z - .25f && o.min.z < area.max.z + .25f && o.min.y < area.max.y) c.RequestCoverRecheck();
            }
        }
    }
    internal static class TarpRain
    {
        internal const int SkyRays = 25; internal const float SkyReach = 15, SkyLift = .01f;
        private const int PlayerOnlyLayer = 1 << 12;
        private static readonly Dictionary<BoatDamage, float> rainCut = new Dictionary<BoatDamage, float>();
        internal static Vector2[] TopOutline(Vector3[] corners) => TarpShapes.Ordered(corners).Select(c => new Vector2(c.x, c.z)).ToArray();
        internal static float TopArea(Vector3[] corners) => Mathf.Abs(TarpShapes.Area(TopOutline(corners)));
        internal static List<Vector2> SkyPoints(Vector2[] q, int rays)
        {
            var points = new List<Vector2>(); if (q.Length < 3) return points;
            float x0 = q.Min(p => p.x), x1 = q.Max(p => p.x), z0 = q.Min(p => p.y), z1 = q.Max(p => p.y), area = Mathf.Abs(TarpShapes.Area(q)), box = (x1 - x0) * (z1 - z0);
            if (area < 1e-4f || box < 1e-4f) return points;
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(rays * box / area) - .01f), 1, 25);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++) { var p = new Vector2(x0 + (x1 - x0) * (i + .5f) / n, z0 + (z1 - z0) * (j + .5f) / n); if (TarpShapes.Inside(q, p)) points.Add(p); }
            return points;
        }
        internal static float? SheetTop(Vector3[] v, int[] tri, float x, float z)
        {
            float? top = null;
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, w = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                if (u < 0 || w < 0 || u + w > 1) continue;
                float y = u * a.y + w * b.y + (1 - u - w) * c.y; if (top == null || y > top) top = y;
            }
            return top;
        }
        internal static void CastSky(Tarp t)
        {
            if (!t || t.skyKnown || !t.onShip || t.layout == null || !t.isActiveAndEnabled) return;
            var frame = t.transform.parent; var walk = frame ? Tarps.Link(frame)?.walkCollider : null;
            if (!walk || !walk.gameObject.activeInHierarchy) return;
            Physics.SyncTransforms();
            var ship = TarpRecords.Up<PurchasableBoat>(frame);
            var rigging = ship ? ship.GetComponentsInChildren<Mast>(true).Select(m => m.walkColMast).Where(m => m).ToArray() : new Transform[0];
            var toFrame = frame.worldToLocalMatrix * (t.cloth ? t.cloth.transform : t.transform).localToWorldMatrix;
            var sheet = t.layout.points.Select(p => toFrame.MultiplyPoint3x4(p)).ToArray();
            int on = 0, open = 0;
            foreach (var g in SkyPoints(TopOutline(t.corners), SkyRays))
            {
                var y = SheetTop(sheet, t.layout.triangles, g.x, g.y); if (y == null) continue;
                var p = new Vector3(g.x, y.Value + SkyLift, g.y); on++;
                if (!WalkAbove(walk.TransformPoint(p), walk.up, walk, rigging) && !TarpCover.CoverAbove(frame.TransformPoint(p), frame.up, SkyReach, t)) open++;
            }
            t.sky = on > 0 ? open / (float)on : 0; t.skyKnown = true;
        }
        internal static bool WalkAbove(Vector3 p, Vector3 up, Transform walk, Transform[] rigging)
        {
            foreach (var h in Physics.RaycastAll(p + up * SkyReach, -up, SkyReach, ~PlayerOnlyLayer, QueryTriggerInteraction.Ignore))
            {
                var c = h.collider.transform;
                if (c.IsChildOf(walk) && !Array.Exists(rigging, m => c.IsChildOf(m)) && !h.collider.GetComponentInParent<ItemRigidbody>() && !(Refs.charController && c.IsChildOf(Refs.charController.transform))) return true;
            }
            return false;
        }
        internal static void ShipRain(Transform frame)
        {
            var damage = frame ? frame.GetComponentInParent<BoatDamage>() : null; if (!damage) return;
            float cut = Rules.ShipTarpRain(Tarp.All.Where(t => t && t.onShip && t.skyKnown && t.Health > 0 && t.transform.parent && t.transform.parent.GetComponentInParent<BoatDamage>() == damage)
                .Select(t => Rules.TarpRain(TopArea(t.corners), t.sky)));
            rainCut.TryGetValue(damage, out var had);
            if (cut == had) return;
            damage.rainIntakeReduction += cut - had; rainCut[damage] = cut;
            Plugin.Log?.LogInfo("Canvas tarps on " + damage.name + " cut the rain into its hull by " + (cut * 100).ToString("F1") + "%; " + (damage.rainIntakeReduction * 100).ToString("F1") + "% with its parts.");
        }
        internal static void PartsRefreshed(BoatDamage damage) { if (damage && rainCut.TryGetValue(damage, out var cut)) damage.rainIntakeReduction += cut; }
        internal static void ClearRain()
        {
            foreach (var kv in rainCut) if (kv.Key) kv.Key.rainIntakeReduction -= kv.Value;
            rainCut.Clear();
        }
    }
    internal static class TarpRecords
    {
        private static List<TarpState> waiting;
        internal static List<TarpState> Records()
        {
            var list = waiting != null ? new List<TarpState>(waiting) : new List<TarpState>();
            Tarp.Made.RemoveAll(x => !x);
            var tarps = Tarp.All.Concat(Tarp.Made.Where(x => x.gameObject.scene.IsValid() && !x.gameObject.activeInHierarchy)).Where(x => x).Distinct();
            foreach (var t in tarps)
            {
                var parent = t ? t.transform.parent : null; if (!parent || t.corners == null) continue;
                Vector3[] at = t.corners.Select(t.transform.TransformPoint).ToArray(); Quaternion[] turn = t.turns.Select(q => t.transform.rotation * q).ToArray();
                int ship = -1;
                if (t.onShip)
                {
                    var boat = Up<PurchasableBoat>(parent); var frame = boat ? FrameOf(boat) : null;
                    ship = boat ? Pledges.Index(boat) : -1; if (!frame || ship < 0) continue;
                    at = at.Select(frame.InverseTransformPoint).ToArray(); turn = turn.Select(q => Quaternion.Inverse(frame.rotation) * q).ToArray();
                }
                else at = at.Select(FloatingOriginManager.instance.ShiftingPosToRealPos).ToArray();
                list.Add(new TarpState { ship = ship, corners = at.SelectMany(v => new[] { v.x, v.y, v.z }).ToArray(), turns = turn.SelectMany(q => new[] { q.x, q.y, q.z, q.w }).ToArray(),
                    wear = Tarps.FullHealth - t.Health, colour = t.colour, nailed = t.nailed });
            }
            return list;
        }
        internal static T Up<T>(Transform t) where T : Component { for (; t; t = t.parent) { var c = t.GetComponent<T>(); if (c) return c; } return null; }
        internal static bool ValidRecord(TarpState s) => s != null && s.ship >= -1 && s.corners != null && s.corners.Length >= 9 && s.corners.Length % 3 == 0 &&
            s.turns != null && s.turns.Length == s.corners.Length / 3 * 4 && s.corners.Concat(s.turns).Concat(new[] { s.wear }).All(x => !float.IsNaN(x) && !float.IsInfinity(x));
        internal static bool FourSpots(TarpState s) => s != null && s.corners != null && s.corners.Length == 12;
        internal static Transform FrameOf(PurchasableBoat ship)
        {
            var link = ship ? ship.GetComponentsInChildren<BoatEmbarkCollider>(true).Where(c => c.walkCollider).OrderBy(c => c.CompareTag("EmbarkColPlayer") ? 0 : 1).FirstOrDefault() : null;
            return link ? link.transform.parent : null;
        }
        internal static void Clear()
        {
            Tarps.Cancel(false); waiting = null; TarpRain.ClearRain();
            foreach (var t in Tarp.All.Concat(Resources.FindObjectsOfTypeAll<Tarp>().Where(x => x && x.gameObject.scene.IsValid())).Distinct().ToList())
                if (t) UnityEngine.Object.Destroy(t.gameObject);
        }
        internal static void Loaded()
        {
            var saved = (World.State.tarps ?? new List<TarpState>()).Concat(World.State.otherTarps ?? new List<TarpState>()).ToList(); if (saved.Count == 0 || !Plugin.Instance) return;
            waiting = saved.ToList(); Plugin.Instance.StartCoroutine(Rebuild(waiting));
        }
        private static System.Collections.IEnumerator Rebuild(List<TarpState> saved)
        {
            while (World.Loading || GameState.currentlyLoading) yield return null;
            yield return null; yield return null;
            if (waiting != saved) yield break;
            foreach (var s in saved)
            {
                int spots = s.corners.Length / 3;
                var at = Enumerable.Range(0, spots).Select(i => new Vector3(s.corners[3 * i], s.corners[3 * i + 1], s.corners[3 * i + 2])).ToArray();
                var turn = Enumerable.Range(0, spots).Select(i => new Quaternion(s.turns[4 * i], s.turns[4 * i + 1], s.turns[4 * i + 2], s.turns[4 * i + 3])).ToArray();
                float health = Tarps.FullHealth - Mathf.Clamp(s.wear, 0, Tarps.FullHealth);
                try
                {
                    if (s.ship >= 0)
                    {
                        var frame = FrameOf(Pledges.Find(s.ship));
                        if (!frame) { Plugin.Log?.LogWarning("A canvas tarp's ship (" + s.ship + ") is gone; the tarp is dropped."); continue; }
                        TarpCloth.Build(frame, true, at, turn, health, null, null, s.colour, s.nailed);
                    }
                    else
                    {
                        var root = FloatingOriginManager.instance.transform;
                        TarpCloth.Build(root, false, at.Select(p => root.InverseTransformPoint(FloatingOriginManager.instance.RealPosToShiftingPos(p))).ToArray(), turn.Select(q => Quaternion.Inverse(root.rotation) * q).ToArray(), health, null, null, s.colour, s.nailed);
                    }
                }
                catch (Exception e) { Plugin.Log?.LogError("A canvas tarp could not be rebuilt; it is dropped. " + e); }
            }
            waiting = null;
        }
    }

    internal sealed class Tarp : MonoBehaviour
    {
        internal static readonly List<Tarp> All = new List<Tarp>();
        internal static readonly List<Tarp> Made = new List<Tarp>();
        internal bool onShip; internal Vector3[] corners; internal Quaternion[] turns; internal TarpShapes.Layout layout; internal Cloth cloth; internal GameObject[] knots;
        internal float startHealth = Tarps.FullHealth; internal double startClock; internal bool torn; internal Material material; internal Texture2D texture; internal float shown = -1;
        internal string colour = "";
        internal bool nailed;
        internal float Health => torn ? 0 : Rules.TarpHealth(startHealth, startClock, Tarps.Now, Settings.TarpWearing);
        internal void Rebase(bool wasWearing)
        {
            if (!torn) startHealth = Rules.TarpHealth(startHealth, startClock, Tarps.Now, wasWearing);
            startClock = Tarps.Now;
        }
        internal Vector3[] coverShape; internal Bounds coverBounds;
        internal float sky; internal bool skyKnown;
        private bool capped;
        internal void Caps()
        {
            if (capped || !cloth || cloth.coefficients.Length != layout.cap.Length) return;
            cloth.coefficients = layout.cap.Select(m => new ClothSkinningCoefficient { maxDistance = m, collisionSphereDistance = 0 }).ToArray(); capped = true;
        }
        private void Update()
        {
            if (!capped) Caps();
            float health = Health;
            if (health <= 0 && !torn) { TarpCloth.Tear(this); return; }
            if (Mathf.Abs(health - shown) >= .25f) TarpCloth.Fade(this, health);
        }
        internal void SetCover(Vector3[] shape) { coverShape = shape; coverBounds = new Bounds(shape[0], Vector3.zero); foreach (var v in shape) coverBounds.Encapsulate(v); }
        private System.Collections.IEnumerator Start()
        {
            if (onShip && !skyKnown) { TarpRain.CastSky(this); if (skyKnown) TarpRain.ShipRain(transform.parent); }
            yield return new WaitForSeconds(2);
            if (!torn && cloth && cloth.vertices.Length == layout.points.Length) { SetCover(cloth.vertices); TarpCover.RecheckUnder(this); }
        }
        private void Awake() => All.Add(this);
        private void OnDestroy() { All.Remove(this); if (material) Destroy(material); if (texture) Destroy(texture); }
    }

    internal sealed class PackLook : MonoBehaviour
    {
        internal string child = Tarps.LookName;
        private void Update()
        {
            var outline = GetComponent<cakeslice.Outline>(); var look = transform.Find(child); if (!outline || !look) return;
            outline.meshFilter = look.GetComponent<MeshFilter>(); outline.meshRenderer = look.GetComponent<MeshRenderer>(); enabled = false;
        }
    }

    internal sealed class TarpKnot : GoPointerButton
    {
        internal Tarp tarp; internal int corner;
        internal GoPointer By => isLookedAt ? pointedAtBy : null;
        internal bool Nailed => tarp && tarp.nailed;
        internal void Unlook() { isLookedAt = false; pointedAtBy = null; }
        public override void OnActivate(GoPointer activatingPointer) { if (!Nailed) Tarps.Untie(tarp, corner, activatingPointer); }
        public override void OnAltActivate(GoPointer activatingPointer) { if (!Nailed) TarpColours.Step(tarp); }
    }

    internal static class KnotNails
    {
        internal const string Lock = "\nlock", Unlock = "\nunlock";
        private static ShipItemHammer hammer; private static Tarp tarp; private static float timer, startOffset; private static bool back; private static int frame;
        private static TarpKnot Pointed(ShipItemHammer h) => h && h.sold && h.held ? Tarps.PointedKnot(h.held) : null;
        internal static bool Start(ShipItemHammer h)
        {
            var knot = Pointed(h); if (!knot || !knot.tarp) return true;
            if (knot.tarp.nailed)
            {
                End(); knot.tarp.nailed = false;
                if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, .7f);
                Plugin.Log?.LogInfo("Canvas tarp un-nailed: its knots can be untied again.");
                return false;
            }
            if (!ReferenceEquals(tarp, knot.tarp) || !ReferenceEquals(hammer, h)) { End(); hammer = h; tarp = knot.tarp; startOffset = h.heldRotationOffset; timer = 0; back = false; }
            frame = Time.frameCount;
            return false;
        }
        internal static bool Held(ShipItemHammer h)
        {
            if ((object)tarp == null || !ReferenceEquals(hammer, h)) return true;
            var knot = Pointed(h);
            if (!tarp || !knot || !ReferenceEquals(knot.tarp, tarp) || tarp.nailed) { End(); return true; }
            frame = Time.frameCount;
            timer += Time.deltaTime;
            if (h.heldRotationOffset < -95f) { back = true; if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchClick, 1f, .7f); }
            if (h.heldRotationOffset > -35f) back = false;
            h.heldRotationOffset += Time.deltaTime * Rules.KnotSwingSpeed * (back ? 1 : -1);
            if (timer < Rules.KnotNailSeconds) return false;
            tarp.nailed = true;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, .6f);
            Plugin.Log?.LogInfo("Canvas tarp nailed: all " + (tarp.knots != null ? tarp.knots.Length : 0) + " knots.");
            End();
            return false;
        }
        internal static void Tick() { if ((object)tarp != null && Time.frameCount - frame > 1) End(); }
        private static void End() { if (hammer) hammer.heldRotationOffset = startOffset; hammer = null; tarp = null; timer = 0; back = false; }
    }
    internal static class KnotNailPatch { internal static bool Prefix(ShipItemHammer __instance) => !Tarps.Registered || KnotNails.Start(__instance); }
    internal static class KnotNailHeldPatch { internal static bool Prefix(ShipItemHammer __instance) => !Tarps.Registered || KnotNails.Held(__instance); }
    [HarmonyPatch(typeof(GoPointer), "DoRaycast")] internal static class NailedKnotPointPatch
    {
        static void Postfix(ref GoPointerButton ___pointedAtButton, PickupableItem ___heldItem, ref float ___currentLookDistance)
        {
            if (!(___pointedAtButton is TarpKnot knot) || ___heldItem || !knot.Nailed) return;
            knot.Unlook(); ___pointedAtButton = null; ___currentLookDistance = 0;
        }
    }

    internal static class TarpColours
    {
        internal static void Step(Tarp tarp)
        {
            if (!tarp || Settings.TarpColour == null || Settings.TarpColourCode == null) return;
            tarp.colour = Rules.NextTarpColour(tarp.colour, Settings.TarpColour.Value, Settings.TarpColourCode.Value, out string choice);
            TarpCloth.Fade(tarp, tarp.Health);
            if (Settings.TarpColour.Value != choice) Settings.TarpColour.Value = choice;
            Plugin.Log?.LogInfo("Canvas tarp recoloured: " + choice + (tarp.colour.StartsWith("#", StringComparison.Ordinal) ? " " + tarp.colour : "") + ".");
        }
        internal static void ReadOld()
        {
            string was = Settings.TarpColour.Value, now = Rules.TarpChoice(was);
            if (now != was) Settings.TarpColour.Value = now;
        }
        private static bool open;
        internal static void Draw(BepInEx.Configuration.ConfigEntryBase entry) =>
            ConfigList.Draw(Settings.TarpColour, Rules.TarpColourChoices, Rules.TarpChoice(Settings.TarpColour.Value), ref open, Settings.TarpColourCode, Rules.TarpCustom);
    }

    internal static class ConfigList
    {
        internal static void Draw(BepInEx.Configuration.ConfigEntry<string> entry, string[] choices, string was, ref bool open, BepInEx.Configuration.ConfigEntry<string> code, string custom)
        {
            GUILayout.BeginVertical();
            if (GUILayout.Button(was, GUILayout.ExpandWidth(true))) open = !open;
            if (open)
                foreach (var name in choices)
                    if (GUILayout.Button(name, GUILayout.ExpandWidth(true))) { open = false; if (name != was) entry.Value = name; }
            if (code != null && was == custom)
            {
                string text = GUILayout.TextField(code.Value ?? "", 7, GUILayout.ExpandWidth(true));
                if (text != code.Value) code.Value = text;
            }
            GUILayout.EndVertical();
        }
    }

    internal static class TarpKnotHint
    {
        internal const string Change = "untie tarp\nchange color", Repair = "untie tarp\nrepair canvas", NailedRepair = "\nrepair canvas";
        private static readonly Action<LookUI> showL = AccessTools.MethodDelegate<Action<LookUI>>(AccessTools.Method(typeof(LookUI), "ShowLicon")),
            showR = AccessTools.MethodDelegate<Action<LookUI>>(AccessTools.Method(typeof(LookUI), "ShowRicon"));
        internal static void Postfix(LookUI __instance, GoPointerButton button, TextMesh ___controlsText)
        {
            if (!(button is TarpKnot knot) || !global::Settings.controlsTextEnabled || !___controlsText) return;
            var by = knot.By; var held = by ? by.GetHeldItem() : null;
            if (held is ShipItemHammer hammer) { if (!hammer.sold) return; showR(__instance); ___controlsText.text = knot.Nailed ? KnotNails.Unlock : KnotNails.Lock; return; }
            bool pack = by ? Tarps.HoldsPack(by) : Tarps.HoldingPack;
            if (held && !pack) return;
            if (knot.Nailed) { if (!pack) return; showR(__instance); ___controlsText.text = NailedRepair; return; }
            showL(__instance); showR(__instance);
            ___controlsText.text = pack ? Repair : Change;
        }
    }

    [HarmonyPatch(typeof(BoatCustomParts), nameof(BoatCustomParts.RefreshParts))] internal static class TarpRainPartsPatch
    { static void Postfix(BoatCustomParts __instance) => TarpRain.PartsRefreshed(__instance.GetComponent<BoatDamage>()); }
    internal static class TarpTiePatch
    {
        internal static bool Prefix(GoPointerButton __instance, GoPointer activatingPointer)
        {
            if (!(__instance is ShipItem pack) || !activatingPointer || activatingPointer.GetHeldItem() != pack || !pack.sold || !Tarps.IsPack(pack)) return true;
            var knot = Tarps.PointedKnot(activatingPointer);
            if (knot && knot.tarp) { var repaired = Tarps.Repair(knot.tarp, pack); if (repaired != null) Notice.Show(repaired); return false; }
            Tarps.Aboard(out var frame, out var walk);
            var notice = Tarps.Tie(pack, new Ray(activatingPointer.transform.position, activatingPointer.transform.forward), frame, walk);
            if (notice != null) Notice.Show(notice);
            return false;
        }
    }
    internal static class TarpUnnailPatch
    {
        internal static void Prefix(ShipItemHammer __instance, out ShipItem __state)
        {
            var item = __instance && __instance.sold && __instance.held ? __instance.held.GetPointedAtItem() : null;
            __state = item && item.nailed ? item : null;
        }
        internal static void Postfix(ShipItem __state)
        {
            if (!__state || __state.nailed || !Tarps.Registered) return;
            int untied = Tarps.UntieFrom(__state);
            Plugin.Log?.LogInfo("Hammer un-nailed " + __state.name + ": " + untied + " canvas tarp(s) untied from it.");
            if (WoodEntry.WoodPoles.IsPole(__state)) TarpCloth.PoleMoved(__state, false);
        }
    }
    internal static class TarpAimPatch
    { internal static void Postfix(GoPointer __instance) { if (Tarps.Registered) Tarps.Watch(__instance); } }
    internal static class PackHoldPatch
    {
        internal static readonly Vector3 Hold = new Vector3(0, -.6f, 1);
        internal static void Postfix(GoPointer __instance, PickupableItem item)
        {
            if (!item || !item.big || !(item is ShipItem pack) || !Tarps.IsPack(pack)) return;
            try { Fields.Set(__instance, "bigItemLocalPos", Hold); Fields.Set(__instance, "decolLocalPos", Hold); Fields.Set(__instance, "bigItemLocalRot", Quaternion.identity); }
            catch (Exception e) { Plugin.Log?.LogWarning("Canvas: the pack's hold point not set; it is held where it was picked up. " + e.Message); }
        }
    }

    [Serializable] public sealed class TarpState
    {
        public int ship = -1;
        public float[] corners;
        public float[] turns;
        [System.Runtime.Serialization.OptionalField] public float wear;
        [System.Runtime.Serialization.OptionalField] public string colour;
        [System.Runtime.Serialization.OptionalField] public bool nailed;
    }
}

namespace EconomyOverhaul
{
    [HarmonyLib.HarmonyPatch(typeof(BoatDamage), "Impact")] internal static class FragileImpactPatch
    {
        static void Prefix(BoatDamage __instance, out float __state) => __state = __instance.hullDamage;
        static void Postfix(BoatDamage __instance, float __state) { float added = __instance.hullDamage - __state; if (added > 0) CargoCondition.HullHit(__instance, added); }
    }
}