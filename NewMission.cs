using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public static int[] MigrationSales(int[] warehouse, int stockLength) =>
            (warehouse ?? new int[0]).Where(g => g > 0 && g < stockLength).ToArray();
        public static bool MissionKept(int origin, int destination) => Content.MissionEnd(origin) && Content.MissionEnd(destination);
        public static MissionCategory Category(int good)
        {
            if (!MarketEntry.PriceCurves.TryProfile(good, out var profile)) return MissionCategory.None;
            switch (profile)
            {
                case PriceProfile.Staple: return MissionCategory.Staple;
                case PriceProfile.ConsumerGoods: return MissionCategory.ConsumerGoods;
                case PriceProfile.Industrial: return MissionCategory.Industrial;
                default: return MissionCategory.Luxury;
            }
        }
        public static string CategoryName(MissionCategory c) =>
            c == MissionCategory.Staple ? "Staple" : c == MissionCategory.ConsumerGoods ? "Consumer goods" : c == MissionCategory.Industrial ? "Industrial" : c == MissionCategory.Luxury ? "Luxury" : "";
        public static int CategoryRep(MissionCategory c) => c == MissionCategory.Industrial ? 1 : c == MissionCategory.Luxury ? 2 : 0;
        public static int GoodRep(int good)
        {
            var row = Content.Good(good);
            return row != null && row.Rep >= 0 ? row.Rep : CategoryRep(Category(good));
        }
        public static float CategoryGold(MissionCategory c) =>
            c == MissionCategory.Staple ? 1.1f : c == MissionCategory.ConsumerGoods ? 1.25f : c == MissionCategory.Industrial ? 1.5f : c == MissionCategory.Luxury ? 2 : 1;
        public static float CategoryReputation(MissionCategory c) =>
            c == MissionCategory.Staple ? 1.3f : c == MissionCategory.ConsumerGoods ? 1.1f : c == MissionCategory.Industrial ? .9f : c == MissionCategory.Luxury ? .7f : 1;
        public static float CategoryDistance(MissionCategory c) => c == MissionCategory.Staple ? 1.5f : c == MissionCategory.ConsumerGoods ? 1.1f : 1;
        public static float CategoryCargo(MissionCategory c) => c == MissionCategory.Staple || c == MissionCategory.ConsumerGoods ? 2 : 1;
        public static int CategoryCargoOffset(MissionCategory c) => c == MissionCategory.Staple ? -2 : c == MissionCategory.ConsumerGoods ? -3 : c == MissionCategory.Luxury ? -1 : 0;
        public static int CapacityAward(MissionCategory c, bool world, bool origin)
        {
            int local;
            switch (c)
            {
                case MissionCategory.Staple: local = 3; break;
                case MissionCategory.ConsumerGoods: local = 2; break;
                case MissionCategory.Industrial: local = origin ? 1 : 3; break;
                case MissionCategory.Luxury: local = origin ? 3 : 1; break;
                default: return origin ? (world ? 6 : 2) : (world ? 3 : 1);
            }
            return world ? 2 * local : local;
        }
        public const int NoCargoLimit = 999999;
        public static int CargoTable(int level) => level < 6 ? Math.Max(0, level) + 3 : level == 6 ? 9 : level == 7 ? 10 : level == 8 ? 11 : level == 9 ? 22 : NoCargoLimit;
        public static int MissionCargo(int level, MissionCategory c)
        {
            if (level == 9) return 2 * MissionCargo(8, c);
            int table = CargoTable(level);
            return table == NoCargoLimit ? NoCargoLimit : Math.Max(1, (int)Math.Floor(table * (double)CategoryCargo(c) + .5) + CategoryCargoOffset(c));
        }
        public const float LocalProfitShare = .02f, WorldProfitShare = .05f, DistanceFee = .5f, RewardMult = 2.5f;
        public static float MissionGold(float profit, float distance, bool ocean, MissionCategory c) =>
            (profit * (ocean ? WorldProfitShare : LocalProfitShare) + distance * DistanceFee * CategoryDistance(c)) * RewardMult * CategoryGold(c);
        public static bool MissionWorthwhile(float profit, float distance) => distance * DistanceFee <= profit;
        public static int MissionTotal(float unitProfit, int count, float distance, bool ocean, MissionCategory c) =>
            count <= 0 ? 0 : Mathf.RoundToInt(MissionGold(unitProfit * count, distance, ocean, c)) / count * count;
        public static double SaleWithout(int sell, float factor)
        {
            if (factor == 1) return sell;
            double raw = sell / (factor * (1 - Spread(sell)));
            return Round(raw * (1 - Spread(raw)));
        }
        public static float MissionUnit(int sell, int cost, float sellFactor, float costFactor) => (float)(SaleWithout(sell, sellFactor) - cost / (double)costFactor);
        public static int MaxMissions(int level) => Math.Min(5, Math.Max(0, level) + 2);
        public const double ScrambledReach = 1.25, WorldScaleUnit = 30000;
        public const int OtherRegionLevel = 2;
        public static double WorldScale(int separation) => separation > 0 ? separation / WorldScaleUnit : 0;
        public static float ScrambledRange(float vanillaRange, double worldScale) =>
            worldScale > 0 && !double.IsInfinity(worldScale) ? vanillaRange * (float)Math.Max(1, ScrambledReach * worldScale) : vanillaRange;
        public static bool RegionOpen(bool scrambled, int level, int originAccount, int destinationAccount) =>
            !scrambled || originAccount == destinationAccount || level >= OtherRegionLevel;
        public const int MissionListCap = 30;
        public static bool[] KeepOffers(bool[] mail, int cap)
        {
            int cargo = 0;
            return mail.Select(m => m || cargo++ < cap).ToArray();
        }
        public static bool[] KeepOffersByPay(float[] pay, bool[] mail, int cap)
        {
            var byPay = Enumerable.Range(0, pay.Length).OrderByDescending(i => pay[i]).ToArray();
            var kept = KeepOffers(byPay.Select(i => mail[i]).ToArray(), cap);
            var keep = new bool[pay.Length];
            for (int k = 0; k < byPay.Length; k++) keep[byPay[k]] = kept[k];
            return keep;
        }
        public static bool[] KeepAfterAccept(int[] counts, int stock) => counts.Select(c => c > 0 && c <= stock).ToArray();

        public enum BoardSort { PerMile, Gold, Reputation }
        public static readonly string[] BoardSortNames = { "Gold per mile", "Gold reward", "Reputation reward" };
        public static readonly string[] BoardRegionNames = new[] { "All regions" }.Concat(Content.Boards()).ToArray();
        public static double RealValue(int amount, float rate) => rate > 0 ? amount / (double)rate : amount;
        public static double BoardKey(BoardSort sort, double realTotal, float distance, int reputation) =>
            sort == BoardSort.Gold ? realTotal : sort == BoardSort.Reputation ? reputation : distance > 0 ? realTotal / distance : realTotal;
        public static int[] BoardOrder(double[] keys, int[] regions, int region) =>
            Enumerable.Range(0, keys.Length).Where(i => region < 0 || regions[i] == region).OrderByDescending(i => keys[i]).ToArray();
        public static bool QuantityLocked(MissionModifier m) => (m & (MissionModifier.Bulk | MissionModifier.Pristine | MissionModifier.Rush)) != 0;
        public static int ChosenCount(int chosen, int offered) => Math.Max(1, Math.Min(Math.Max(1, offered), chosen));
        public static int ChosenShare(int whole, int chosen, int offered) =>
            offered <= 0 || chosen >= offered ? whole : (int)Math.Round(whole * (double)Math.Max(0, chosen) / offered, MidpointRounding.AwayFromZero);
        public static float RepScale(int chosen, int offered) => offered <= 0 || chosen >= offered ? 1 : Math.Max(0, chosen) / (float)offered;

        public static string ModifierPrefix(MissionModifier m) =>
            ((m & MissionModifier.Bulk) != 0 ? "Bulk " : "") + ((m & MissionModifier.Pristine) != 0 ? "Pristine " : "") + ((m & MissionModifier.Rush) != 0 ? "Rush " : "");
        public static int BulkGold(int normalTotal, int normalCount, int bulkCount) => normalCount > 0 ? normalTotal / normalCount * bulkCount : normalTotal;
        public static int ModifierGold(MissionModifier m) =>
            ((m & MissionModifier.Bulk) != 0 ? 2 : 1) * ((m & MissionModifier.Pristine) != 0 ? 2 : 1) * ((m & MissionModifier.Rush) != 0 ? 2 : 1) * ((m & MissionModifier.Fragile) != 0 ? 2 : 1);
        public static int ModifierCapacity(MissionCategory c, MissionModifier m, bool origin) =>
            ((m & MissionModifier.Bulk) != 0 ? 3 : 0) +
            ((m & MissionModifier.Rush) != 0 && (c == MissionCategory.Industrial && !origin || c == MissionCategory.Luxury && origin) ? 4 : 0);
        public const int CapacityLevelPercent = 5;
        public static int MissionCapacity(MissionCategory c, MissionModifier m, bool world, bool origin, int level) =>
            ((CapacityAward(c, world, origin) + ModifierCapacity(c, m, origin)) * (100 + CapacityLevelPercent * Math.Max(0, level)) + 50) / 100;
        public static float RushKnots(MissionCategory c) => c == MissionCategory.Luxury ? 8 : 7.5f;
        public static int RushDays(float missionDistance, float knots, float realDaySeconds) =>
            Mathf.RoundToInt(missionDistance / 10f / (knots * 1.852f * realDaySeconds / 3600f));
        public const int PristineRuinedRep = -50;
        public static bool BulkDoubles(int normalCount, int stock) => normalCount > 0 && stock >= 2 * normalCount;
        public static MissionModifier[] RollModifiers(MissionCategory[] categories, bool[] damageable, int level, Func<double> roll, bool[] doublable = null)
        {
            var result = new MissionModifier[categories.Length];
            if (level < 3) return result;
            bool always = level >= 4;
            int[] Of(MissionCategory c, bool pristine) => Enumerable.Range(0, categories.Length).Where(i => categories[i] == c && (!pristine || damageable[i])).ToArray();
            int Pick(int[] from) => from[Math.Min(from.Length - 1, (int)(roll() * from.Length))];
            bool Chance() => always || roll() < .5;
            void Give(int[] from, MissionModifier m) { if (from.Length > 0 && Chance()) result[Pick(from)] |= m; }
            Give(Of(MissionCategory.Staple, false).Where(i => doublable == null || doublable[i]).ToArray(), MissionModifier.Bulk);
            Give(Of(MissionCategory.ConsumerGoods, true), MissionModifier.Pristine);
            Give(Of(MissionCategory.Industrial, false), MissionModifier.Rush);
            int[] luxury = Of(MissionCategory.Luxury, false), luxuryPristine = Of(MissionCategory.Luxury, true);
            if (!always) { Give(luxuryPristine, MissionModifier.Pristine); Give(luxury, MissionModifier.Rush); return result; }
            if (luxury.Length == 0) return result;
            if (luxuryPristine.Length == 0) { result[Pick(luxury)] |= MissionModifier.Rush; return result; }
            int pristine = Pick(luxuryPristine); result[pristine] |= MissionModifier.Pristine;
            var others = luxury.Where(i => i != pristine).ToArray();
            result[roll() < .5 || others.Length == 0 ? pristine : Pick(others)] |= MissionModifier.Rush;
            return result;
        }
        public const MissionModifier DayModifiers = MissionModifier.Bulk | MissionModifier.Pristine | MissionModifier.Rush;
        public const int PickTaken = 16;
        public static int ModifierSeed(int day, int port, int level, bool world) => unchecked((((527 + day) * 31 + port) * 31 + level) * 31 + (world ? 2 : 1));
        public static double DayChance(int day, int port, int destination, int good)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)day) * 16777619; h = (h ^ (uint)port) * 16777619; h = (h ^ (uint)destination) * 16777619; h = (h ^ (uint)good) * 16777619;
                h ^= h >> 15; h *= 2246822519; h ^= h >> 13; h *= 3266489917; h ^= h >> 16;
                return (h >> 8) / 16777216.0;
            }
        }
        public static int PickKey(int destination, bool world) => destination * 2 + (world ? 1 : 0);
        public static int[] AddPicks(int[] picks, bool world, int[] destinations, int[] goods, MissionModifier[] rolled)
        {
            var next = new List<int>(picks ?? new int[0]);
            for (int i = 0; i < rolled.Length; i++)
                if ((rolled[i] & DayModifiers) != 0) { next.Add(PickKey(destinations[i], world)); next.Add(goods[i]); next.Add((int)(rolled[i] & DayModifiers)); }
            return next.ToArray();
        }
        public static MissionModifier[] ApplyPicks(int[] picks, bool world, int[] destinations, int[] goods, bool[] doublable)
        {
            var result = new MissionModifier[destinations.Length];
            if (picks == null) return result;
            for (int p = 0; p + 2 < picks.Length; p += 3)
            {
                if ((picks[p + 2] & PickTaken) != 0) continue;
                for (int i = 0; i < destinations.Length; i++)
                {
                    if (picks[p] != PickKey(destinations[i], world) || picks[p + 1] != goods[i]) continue;
                    var m = (MissionModifier)picks[p + 2] & DayModifiers;
                    if (doublable != null && !doublable[i]) m &= ~MissionModifier.Bulk;
                    result[i] |= m;
                }
            }
            return result;
        }
        public static int[] TakePick(int[] picks, bool world, int destination, int good)
        {
            if (picks == null) return null;
            int key = PickKey(destination, world);
            for (int p = 0; p + 2 < picks.Length; p += 3)
                if (picks[p] == key && picks[p + 1] == good && (picks[p + 2] & PickTaken) == 0)
                {
                    var next = (int[])picks.Clone(); next[p + 2] |= PickTaken; return next;
                }
            return picks;
        }

        public static float FragileOdds(int good) => Content.Good(good)?.FragileOdds ?? 0f;
        public const int FragileRuinedRep = -100;
        public static int WarehouseCapacity(float portCapacity) => Math.Max(1, (int)Math.Round(portCapacity, MidpointRounding.AwayFromZero)) + 100;
        public static int PrefillSlots(int capacity) => (int)Math.Round(capacity * .8, MidpointRounding.AwayFromZero);
        public static bool WarehouseGood(int good, float[] production) => good > 0 && good < production.Length && production[good] > 0 && Category(good) != MissionCategory.None;
        public const double WarehouseBand = .15;
        public static int WarehousePick(int[] counts, float[] production, bool[] stocked, int capacity, double roll)
        {
            int size = Math.Min(production.Length, Math.Min(counts.Length, stocked.Length)); double total = 0;
            for (int g = 1; g < size; g++) if (WarehouseGood(g, production)) total += production[g];
            if (total <= 0) return 0;
            int under = 0, last = 0; double lowest = double.MaxValue, weights = 0; bool any = false;
            for (int g = 1; g < size; g++)
            {
                if (!WarehouseGood(g, production) || !stocked[g]) continue;
                any = true;
                double ratio = counts[g] / (production[g] / total * capacity);
                if (ratio < 1 - WarehouseBand && ratio < lowest) { under = g; lowest = ratio; }
                if (ratio < 1 + WarehouseBand) { weights += production[g]; last = g; }
            }
            if (!any) return 0;
            if (under > 0) return under;
            if (weights <= 0) return -1;
            double left = roll * weights;
            for (int g = 1; g < size; g++)
            {
                if (!WarehouseGood(g, production) || !stocked[g] || counts[g] / (production[g] / total * capacity) >= 1 + WarehouseBand) continue;
                left -= production[g]; if (left < 0) return g;
            }
            return last;
        }
    }

    internal static class MissionEntry
    {
        internal static class PortCapacityUI
        {
            internal static void RefreshVisible(int port) => global::EconomyOverhaul.PortCapacityUI.RefreshVisible(port);
        }
        internal static class Missions
        {
            internal static void ApplyRepGates() => global::EconomyOverhaul.Missions.ApplyRepGates();
            internal static void DrainWarehouse(IslandMarket m, MarketState s) => global::EconomyOverhaul.Missions.DrainWarehouse(m, s);
        }
    }

    public enum MissionCategory { None, Staple, ConsumerGoods, Industrial, Luxury }
    [Flags] public enum MissionModifier { None = 0, Bulk = 1, Pristine = 2, Rush = 4, Fragile = 8 }

    public sealed class PortCapacityUI : MonoBehaviour
    {
        private TextMesh label;
        private int port = -1, displayed = -1;

        internal static void Show(MissionListUI ui, PortDude dude)
        {
            if (Startup.BlocksGameplay) return;
            var display = ui.GetComponent<PortCapacityUI>() ?? ui.gameObject.AddComponent<PortCapacityUI>();
            display.port = dude && dude.GetPort() ? dude.GetPort().portIndex : -1;
            var title = Fields.Get<TextMesh>(ui, "portNameText");
            if (!title) return;
            if (!display.label)
            {
                display.label = Instantiate(title, title.transform.parent);
                display.label.name = "EconomyOverhaul Port Capacity";
                display.label.characterSize = title.characterSize * .52f;
                display.displayed = -1;
            }
            display.label.transform.localPosition = title.transform.localPosition + title.transform.localRotation * (Vector3.down * .127f);
            display.Refresh();
        }

        internal static void RefreshVisible(int port)
        {
            if (Startup.BlocksGameplay) return;
            var ui = MissionListUI.instance;
            var display = ui ? ui.GetComponent<PortCapacityUI>() : null;
            if (display && display.port == port && display.label && display.label.gameObject.activeInHierarchy)
                display.Refresh();
        }

        private void Refresh()
        {
            if (!label) return;
            var market = port >= 0 ? World.Market(port) : null;
            bool visible = World.Ready && market;
            label.gameObject.SetActive(visible);
            if (!visible) return;
            float cap = MarketEntry.Supply.Contains(port) ? MarketEntry.Economy.Cap(port) :
                market.goodsSoftCapOverride != 0 ? market.goodsSoftCapOverride : DebugMarketTracker.goodsAmountSoftCap;
            int rounded = Mathf.RoundToInt(cap);
            if (rounded == displayed) return;
            displayed = rounded;
            label.text = "Port Capacity: " + rounded.ToString(CultureInfo.InvariantCulture);
        }

        private void OnDestroy() { if (label) Destroy(label.gameObject); }
    }

    internal static class PortCapacityOpenPatch
    {
        internal static void Postfix(MissionListUI __instance, PortDude dude) => PortCapacityUI.Show(__instance, dude);
    }

    internal static class MissionPage
    {
        private const float Left = .676f, Indent = .646f, RewardX = -.306f, MapScale = .85f;
        private static MissionDetailsUI built; private static bool failed;
        private static TextMesh originLabel, origin, destinationLabel, destination, dueLabel, due, distance, perUnit, perMile, reward, gold;
        private static TextMesh categoryLabel, category, capacity, atOrigin, atDestination, reputation, note;
        private static readonly Func<Mission, int> DeliveryRep = AccessTools.MethodDelegate<Func<Mission, int>>(AccessTools.Method(typeof(Mission), "GetDeliveryRep"));

        internal static void Show(MissionDetailsUI page, Mission mission)
        {
            if (!page || mission == null || failed) return;
            if (built != page && !Build(page)) { failed = true; Plugin.Log.LogWarning("EconomyOverhaul: the mission page's texts were not found; the game's page is kept."); return; }
            Missions.Info(mission, out var c, out var mods);
            bool mail = Missions.Postal(mission);
            Y(originLabel, .748f); Y(origin, .674f); Y(destinationLabel, .572f); Y(destination, .501f);
            categoryLabel.gameObject.SetActive(c != MissionCategory.None); category.gameObject.SetActive(c != MissionCategory.None);
            category.text = Rules.CategoryName(c) + ((mods & MissionModifier.Fragile) != 0 ? " (FRAGILE)" : "");
            var location = Postal(destination, "postal_expansion_letter_location_label");
            if (location && location.gameObject.activeSelf)
            {
                bool there = destinationLabel.gameObject.activeSelf;
                Y(location, there ? .409f : .572f); Y(Postal(destination, "postal_expansion_letter_location_value"), there ? .333f : .501f);
            }
            var hours = Postal(distance, "postal_expansion_letter_delivery_hours_label");
            bool letter = hours && hours.gameObject.activeSelf;
            Y(dueLabel, -.235f); Y(due, -.238f);
            if (letter) { Y(hours, -.320f); Y(Postal(distance, "postal_expansion_letter_delivery_hours_value"), -.320f); }
            float drop = letter ? -.073f : 0;
            Y(distance, -.332f + drop); Y(perUnit, -.404f + drop); Y(perMile, -.475f + drop);
            bool originGrows = !mail && MarketEntry.Supply.Contains(mission.originPort.portIndex), destinationGrows = !mail && MarketEntry.Supply.Contains(mission.destinationPort.portIndex);
            capacity.gameObject.SetActive(originGrows || destinationGrows); atOrigin.gameObject.SetActive(originGrows); atDestination.gameObject.SetActive(destinationGrows);
            Y(atDestination, originGrows ? -.702f : -.633f);
            if (!mail)
            {
                bool world = Missions.IsWorld(mission); int offeredCount = Missions.OfferedCount(mission);
                atOrigin.text = "+" + Rules.ChosenShare(Rules.MissionCapacity(c, mods, world, true, MarketEntry.Reputations.PortLevel(mission.originPort)), mission.goodCount, offeredCount) + " at origin";
                atDestination.text = "+" + Rules.ChosenShare(Rules.MissionCapacity(c, mods, world, false, MarketEntry.Reputations.PortLevel(mission.destinationPort)), mission.goodCount, offeredCount) + " at destination";
            }
            reputation.text = DeliveryRep(mission) * mission.goodCount + " reputation";
            note.text = (mods & MissionModifier.Pristine) != 0 ? "Only get increased reward\nwhen fully dry" : (mods & MissionModifier.Fragile) != 0 ? "Only get increased reward\nwhen intact" : "";
            QuantityArrows.Show(page, mission);
        }

        private static bool Build(MissionDetailsUI page)
        {
            var root = Fields.Get<GameObject>(page, "UI"); if (!root) return false;
            TextMesh Field(string name) => Fields.Get<TextMesh>(page, name);
#pragma warning disable SW014
            TextMesh Static(string text) => root.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => (t.text ?? "").Trim() == text);
#pragma warning restore SW014
            originLabel = Static("Origin port:"); origin = Field("origin"); destinationLabel = Static("Destination:"); destination = Field("destination");
            dueLabel = Static("Due:"); due = Field("due"); distance = Field("distance"); perUnit = Field("goldPerUnit"); perMile = Field("goldPerMile");
            reward = Static("Reward:"); gold = Field("totalGold");
            var map = Fields.Get<Renderer>(page, "mapRenderer"); var locationText = Field("locationText");
            if (new Component[] { originLabel, origin, destinationLabel, destination, dueLabel, due, distance, perUnit, perMile, reward, gold, map }.Any(x => !x)) return false;
            TextMesh Clone(TextMesh source, string name, float size, float x, float y)
            {
                var t = UnityEngine.Object.Instantiate(source, source.transform.parent); t.name = "EconomyOverhaul " + name;
                t.characterSize = source.characterSize * size; t.transform.localPosition = new Vector3(x, y, source.transform.localPosition.z); return t;
            }
            categoryLabel = Clone(destinationLabel, "category label", 1, Left, .409f); categoryLabel.text = "Category:";
            category = Clone(destination, "category", 1, Left, .333f);
            capacity = Clone(distance, "capacity", .85f, Left, -.563f); capacity.text = "Port capacity:";
            atOrigin = Clone(distance, "capacity origin", .85f, Indent, -.633f);
            atDestination = Clone(distance, "capacity destination", .85f, Indent, -.702f);
            Y(reward, -.088f); gold.characterSize *= .8f; Y(gold, -.170f);
            reputation = Clone(gold, "reputation", 1, RewardX, -.252f);
            note = Clone(distance, "note", .6f, RewardX, -.354f); note.anchor = TextAnchor.MiddleCenter; note.alignment = TextAlignment.Center;
            var t0 = map.transform; var parent = t0.parent; var b = map.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 pivot = Enumerable.Range(0, 4).Select(i => parent.InverseTransformPoint(t0.TransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, b.center.z))))
                .OrderByDescending(p => p.y - p.x).First();
            Vector3 Scaled(Vector3 p) => pivot + (p - pivot) * MapScale;
            t0.localPosition = Scaled(t0.localPosition); t0.localScale *= MapScale; Fields.Set(page, "mapInitialPos", t0.localPosition);
            if (locationText && locationText.transform.parent == parent) { var p = Scaled(locationText.transform.localPosition); p.z = locationText.transform.localPosition.z; locationText.transform.localPosition = p; }
            built = page; return true;
        }
        private static void Y(Component t, float y) { if (!t) return; var p = t.transform.localPosition; p.y = y; t.transform.localPosition = p; }
        private static TextMesh Postal(TextMesh sibling, string name) { var t = sibling.transform.parent.Find(name); return t ? t.GetComponent<TextMesh>() : null; }
    }
    [HarmonyPatch(typeof(MissionDetailsUI), "InsertMissionData")] internal static class MissionPagePatch
    {
        [HarmonyAfter("com.DogEggz.postalexpansion")] static void Postfix(MissionDetailsUI __instance, Mission mission) => MissionPage.Show(__instance, mission);
    }

    [Serializable] public sealed class MissionState
    {
        public int slot, origin, destination, prefab, dueDay, totalPrice;
        public bool world, awarded;
        public int creditedDeliveries;
        [System.Runtime.Serialization.OptionalField] public int category;
        [System.Runtime.Serialization.OptionalField] public int modifiers;
        [System.Runtime.Serialization.OptionalField] public int offered;
    }
    internal static class Missions
    {
        private static readonly Dictionary<int, List<Mission>> offers = new Dictionary<int, List<Mission>>();
        private static readonly Dictionary<Mission, bool> sources = new Dictionary<Mission, bool>();
        private static readonly Dictionary<Mission, MissionModifier> offerModifiers = new Dictionary<Mission, MissionModifier>();
        private static readonly Dictionary<Mission, (int count, int total)> offered = new Dictionary<Mission, (int count, int total)>();
        internal static readonly HashSet<int> DeliveredItems = new HashSet<int>();
        [ThreadStatic] internal static Good Delivering;
        internal static void Reset() { offers.Clear(); sources.Clear(); offerModifiers.Clear(); offered.Clear(); Board.Changed(); Delivering = null; }
        internal static bool Vanilla(IslandMissionOffice office) => !Content.Claims(office.GetPort());
        internal static bool Tracked(Mission m) => Rules.MissionKept(m.originPort.portIndex, m.destinationPort.portIndex);
        internal static int OfferedCount(Mission m)
        {
            if (m == null) return 0;
            if (m.missionIndex < 0) return offered.TryGetValue(m, out var o) ? o.count : m.goodCount;
            var r = Record(m); return r != null && r.offered > 0 ? r.offered : m.goodCount;
        }
        internal static int OfferedTotal(Mission m) => m != null && m.missionIndex < 0 && offered.TryGetValue(m, out var o) ? o.total : m?.totalPrice ?? 0;
        internal static bool CanChoose(Mission m)
        {
            if (m == null || m.missionIndex >= 0 || Postal(m) || !offered.TryGetValue(m, out var o) || o.count <= 1) return false;
            Info(m, out _, out var mods); return !Rules.QuantityLocked(mods);
        }
        internal static bool Choose(Mission m, int delta)
        {
            if (!CanChoose(m)) return false;
            var o = offered[m]; int to = Rules.ChosenCount(m.goodCount + delta, o.count); if (to == m.goodCount) return false;
            m.goodCount = to; m.totalPrice = Rules.ChosenShare(o.total, to, o.count); m.pricePerKm = m.totalPrice / m.distance;
            return true;
        }
        internal static bool Postal(Mission m)
        {
            if (m?.goodPrefab == null) return false;
            var p = m.goodPrefab.GetComponent<SaveablePrefab>();
            return p && (p.prefabIndex == 221 || p.prefabIndex == 238 || p.prefabIndex == 239);
        }
        internal static MissionState Record(Mission m)
        {
            if (m == null || m.missionIndex < 0) return null;
            int prefab = m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex;
            return World.State.missions.Find(s => s.slot == m.missionIndex && s.origin == m.originPort.portIndex &&
                s.destination == m.destinationPort.portIndex && s.prefab == prefab && s.dueDay == m.dueDay && s.totalPrice == m.totalPrice);
        }
        internal static void Accepted(Mission m)
        {
            if (m.missionIndex < 0 || PlayerMissions.missions[m.missionIndex] != m) return;
            if (!Postal(m) && Tracked(m))
            {
                World.State.missions.RemoveAll(s => s.slot == m.missionIndex);
                World.State.missions.Add(new MissionState { slot = m.missionIndex, origin = m.originPort.portIndex,
                    destination = m.destinationPort.portIndex, prefab = m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex,
                    dueDay = m.dueDay, totalPrice = m.totalPrice, world = sources.TryGetValue(m, out bool world) ? world : m.distance >= 140,
                    creditedDeliveries = m.GetDeliveredCount(), category = (int)Category(m),
                    modifiers = offerModifiers.TryGetValue(m, out var modifiers) ? (int)modifiers : 0,
                    offered = offered.TryGetValue(m, out var whole) && whole.count != m.goodCount ? whole.count : 0 });
            }
            Board.Changed();
            int port = m.originPort.portIndex; bool worldTab = sources.TryGetValue(m, out bool fromWorld) ? fromWorld : m.distance >= 140;
            if (offerModifiers.TryGetValue(m, out var taken) && (taken & Rules.DayModifiers) != 0 && MarketEntry.Supply.Contains(port))
            {
                var s = World.MarketData(port);
                if (s.modifierDay == GameState.day) s.modifierPicks = Rules.TakePick(s.modifierPicks, worldTab, m.destinationPort.portIndex, GoodIndex(m));
            }
            var lists = new[] { port * 2 + (worldTab ? 1 : 0), port * 2 + (worldTab ? 0 : 1) }.Where(offers.ContainsKey).Select(k => offers[k]).ToArray();
            foreach (var list in lists)
                list.RemoveAll(x => x == null || x.originPort == m.originPort && x.destinationPort == m.destinationPort && x.goodPrefab == m.goodPrefab);
            if (Postal(m)) return;
            int good = GoodIndex(m); var office = m.originPort.GetComponent<IslandMissionOffice>(); var warehouse = office ? office.GetData() : null;
            var same = lists.SelectMany(l => l.Where(x => !Postal(x) && GoodIndex(x) == good)).ToArray();
            var keep = Rules.KeepAfterAccept(same.Select(OfferedCount).ToArray(), warehouse == null ? 0 : warehouse.Count(x => x == good));
            var gone = new HashSet<Mission>(same.Where((x, i) => !keep[i]));
            if (gone.Count > 0) foreach (var list in lists) list.RemoveAll(gone.Contains);
        }
        internal static void Delivered(Mission m)
        {
            if (!World.Ready || Postal(m) || !Tracked(m)) return;
            var r = Record(m);
            if (r == null)
            {
                r = new MissionState { slot = m.missionIndex, origin = m.originPort.portIndex, destination = m.destinationPort.portIndex,
                    prefab = m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex, dueDay = m.dueDay, totalPrice = m.totalPrice,
                    world = m.distance >= 140, creditedDeliveries = Math.Max(0, m.GetDeliveredCount() - 1) };
                World.State.missions.Add(r);
            }
            int delivered = m.GetDeliveredCount(), delta = delivered - r.creditedDeliveries;
            if (delta > 0)
            {
                int g = PrefabsDirectory.ItemToGoodIndex(r.prefab); var market = World.Market(r.destination);
                if (market && MarketEntry.Supply.Contains(r.destination) && Rules.TradedGood(g) && g < market.currentSupply.Length)
                {
                    market.currentSupply[g] += .5f * delta; MarketEntry.Economy.Refresh(market);
                    if (!Startup.Running) DemandEntry.Demand.Check(r.destination, g);
                }
                r.creditedDeliveries = delivered;
            }
            if (delivered >= m.goodCount && !r.awarded)
            {
                var c = (MissionCategory)r.category; var mods = (MissionModifier)r.modifiers;
                r.awarded = true;
                MarketEntry.Economy.Award(r.origin, Rules.ChosenShare(Rules.MissionCapacity(c, mods, r.world, true, MarketEntry.Reputations.PortLevel(m.originPort)), m.goodCount, r.offered));
                MarketEntry.Economy.Award(r.destination, Rules.ChosenShare(Rules.MissionCapacity(c, mods, r.world, false, MarketEntry.Reputations.PortLevel(m.destinationPort)), m.goodCount, r.offered));
            }
        }
        internal static MissionCategory Category(Mission m) =>
            m?.goodPrefab == null || Postal(m) ? MissionCategory.None : Rules.Category(PrefabsDirectory.ItemToGoodIndex(m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex));
        private static PrefabsDirectory gated;
        internal static void ApplyRepGates()
        {
            if (!PrefabsDirectory.instance || gated == PrefabsDirectory.instance) return;
            gated = PrefabsDirectory.instance;
            for (int g = 1; g < Content.GoodCount; g++)
            {
                var c = Rules.Category(g); if (c == MissionCategory.None) continue;
                var item = PrefabsDirectory.instance.GetGood(g); var good = item ? item.GetComponent<Good>() : null;
                if (good) good.requiredRepLevel = Rules.GoodRep(g);
            }
        }
        internal static bool IsWorld(Mission m)
        {
            var r = Record(m); if (r != null) return r.world;
            return sources.TryGetValue(m, out bool world) ? world : m.distance >= 140;
        }
        internal static void Info(Mission m, out MissionCategory category, out MissionModifier modifiers)
        {
            category = MissionCategory.None; modifiers = MissionModifier.None;
            if (m == null || Postal(m)) return;
            var r = Record(m);
            if (r != null) { category = (MissionCategory)r.category; modifiers = (MissionModifier)r.modifiers; return; }
            if (m.missionIndex >= 0) return;
            category = Category(m); offerModifiers.TryGetValue(m, out modifiers);
        }
        internal static int DeliveryGold(Mission m, int gold, ShipItem item)
        {
            Info(m, out _, out var mods);
            float condition = WaterEntry.CargoCondition.Factor(item);
            bool pristine = (mods & MissionModifier.Pristine) != 0, fragile = (mods & MissionModifier.Fragile) != 0;
            if (!pristine && !fragile) return Mathf.RoundToInt(gold * condition);
            return Kept(item, pristine) ? gold : Mathf.RoundToInt(gold / 2f * condition);
        }
        private static bool Kept(ShipItem item, bool pristine) =>
            pristine ? Rules.WaterHintPercent(WaterEntry.CargoCondition.Health(item)) == 0 : Rules.DamagePercent(WaterEntry.CargoCondition.Impact(item)) == 0;
        private static bool Ruined(ShipItem item, bool pristine) =>
            pristine ? Rules.WaterHintPercent(WaterEntry.CargoCondition.Health(item)) == 100 : Rules.DamagePercent(WaterEntry.CargoCondition.Impact(item)) == 100;
        internal static int DeliveryReputation(Mission m, int rep, ShipItem item)
        {
            Info(m, out var c, out var mods);
            bool pristine = (mods & MissionModifier.Pristine) != 0, fragile = (mods & MissionModifier.Fragile) != 0;
            if (item && pristine && Ruined(item, true)) return Rules.PristineRuinedRep;
            if (item && fragile && Ruined(item, false)) return Rules.FragileRuinedRep;
            if (rep <= 0) return rep;
            float factor = Rules.CategoryReputation(c) * ((mods & MissionModifier.Bulk) != 0 ? 2 : 1) * Rules.RepScale(m.goodCount, OfferedCount(m));
            if (!item) factor *= (pristine ? 2 : 1) * (fragile ? 2 : 1);
            else if ((pristine || fragile) && Kept(item, pristine)) factor *= 2;
            else factor *= WaterEntry.CargoCondition.Factor(item);
            return Mathf.RoundToInt(rep * factor);
        }
        internal static void DropFragile()
        {
            if (Settings.FragileEnabled || !World.Ready) return;
            if (PlayerMissions.missions != null)
                foreach (var m in PlayerMissions.missions)
                {
                    var r = Record(m); if (r == null || ((MissionModifier)r.modifiers & MissionModifier.Fragile) == 0) continue;
                    r.modifiers &= ~(int)MissionModifier.Fragile;
                    m.totalPrice = r.totalPrice = Mathf.RoundToInt(m.totalPrice / 2f); m.pricePerKm = m.totalPrice / m.distance;
                }
            foreach (var m in offerModifiers.Keys.ToList())
            {
                if (m.missionIndex >= 0 || (offerModifiers[m] & MissionModifier.Fragile) == 0) continue;
                offerModifiers[m] &= ~MissionModifier.Fragile;
                m.totalPrice = Mathf.RoundToInt(m.totalPrice / 2f); m.pricePerKm = m.totalPrice / m.distance;
                if (offered.TryGetValue(m, out var o)) offered[m] = (o.count, Mathf.RoundToInt(o.total / 2f));
            }
            Board.Changed();
            foreach (var c in World.Cargo.Values) c.fragile = false;
        }
        internal static void Loaded()
        {
            DropFragile();
            if (PlayerMissions.missions == null) return;
            foreach (var m in PlayerMissions.missions)
            {
                Info(m, out _, out var mods); string prefix = Rules.ModifierPrefix(mods);
                if (prefix.Length > 0 && !m.missionName.StartsWith(prefix)) m.missionName = prefix + m.missionName;
            }
        }
        internal static void Warehouse(IslandMissionOffice office)
        {
            if (!World.Running) return;
            AdvanceWarehouse(office, Time.deltaTime * Sun.sun.timescale * 125);
        }
        internal static void AdvanceWarehouse(IslandMissionOffice office, double elapsed)
        {
            var m = office.GetComponent<IslandMarket>(); if (!m || !MarketEntry.Supply.Contains(m.GetPortIndex())) return;
            var s = World.MarketData(m.GetPortIndex());
            if (s.blocked) return;
            if (office.debugRunCycle) { office.debugRunCycle = false; s.warehouseTimer = Math.Min(0, s.warehouseTimer); }
            SimulationClock.Advance(ref s.warehouseTimer, elapsed,
                .1 / SimulationClock.NormalSpeed, SimulationClock.CycleBudget,
                (m: m, s: s), static x => { x.s.pending = 3; DrainWarehouse(x.m, x.s); }, static x => x.s.blocked);
        }
        internal static void DrainWarehouse(IslandMarket m, MarketState s)
        {
            var office = m.GetComponent<IslandMissionOffice>(); if (!office || !office.enabled) return;
            int[] goods = Resize(m, office, s);
            s.slot %= goods.Length;
            int size = Math.Min(m.production.Length, m.currentSupply.Length);
#pragma warning disable SW058
            var stocked = new bool[size];
#pragma warning restore SW058
            while (s.pending > 0)
            {
                for (int g = 1; g < size; g++) stocked[g] = m.currentSupply[g] > 0 && m.HasGood(g);
                int selected = Rules.WarehousePick(Counts(goods, s.slot, size), m.production, stocked, goods.Length, UnityEngine.Random.value);
                if (selected == 0) { s.blocked = true; return; }
                if (selected > 0 && selected != goods[s.slot])
                {
                    if (goods[s.slot] != 0) m.SellGood(goods[s.slot]);
                    goods[s.slot] = selected; m.PurchaseGood(selected);
                }
                s.slot = (s.slot + 1) % goods.Length; s.pending--;
            }
        }
        private static int[] Counts(int[] goods, int skip, int size)
        {
            var counts = new int[size];
            for (int i = 0; i < goods.Length; i++) if (i != skip && goods[i] > 0 && goods[i] < size) counts[goods[i]]++;
            return counts;
        }
        internal static int[] Resize(IslandMarket m, IslandMissionOffice office, MarketState s)
        {
            int[] goods = office.GetData() ?? new int[0];
            int capacity = Rules.WarehouseCapacity(MarketEntry.Economy.Cap(m.GetPortIndex()));
            if (goods.Length == capacity) return goods;
            var next = new int[capacity]; int kept = 0;
            foreach (int g in goods) { if (g == 0) continue; if (kept < capacity) next[kept++] = g; else m.SellGood(g); }
            office.LoadData(next); s.slot = kept % capacity;
            return next;
        }
        internal static void Prefill(IslandMarket m, IslandMissionOffice office, MarketState s)
        {
            int capacity = Rules.WarehouseCapacity(MarketEntry.Economy.Cap(m.GetPortIndex())), filled = 0;
            var goods = new int[capacity]; var counts = new int[m.production.Length];
            var all = Enumerable.Repeat(true, m.production.Length).ToArray();
            for (; filled < Rules.PrefillSlots(capacity); filled++)
            {
                int g = Rules.WarehousePick(counts, m.production, all, capacity, UnityEngine.Random.value);
                if (g <= 0) break;
                goods[filled] = g; counts[g]++;
            }
            office.LoadData(goods); s.slot = filled % capacity; s.blocked = false;
        }
        internal static void Migrate(IslandMarket m, IslandMissionOffice office, MarketState s)
        {
            int[] goods = office.GetData() ?? new int[0];
            int[] sold = Rules.MigrationSales(goods, m.currentSupply?.Length ?? 0);
            int skipped = goods.Count(g => g > 0) - sold.Length;
            if (skipped > 0) Plugin.Log.LogWarning("Warehouse migration at port " + m.GetPortIndex() + ": " + skipped + " crate(s) of goods the market does not list were not sold back.");
            MarketEntry.Economy.BatchDepth++;
            try { foreach (int g in sold) m.SellGood(g); }
            finally { MarketEntry.Economy.BatchDepth--; }
            Prefill(m, office, s);
        }
        internal static Mission[] Generate(IslandMissionOffice office, int page, bool world)
        {
            var m = office.GetComponent<IslandMarket>();
            if (!m || !MarketEntry.Supply.Contains(m.GetPortIndex()) || Uninstall.Prepared) return new Mission[5];
            MarketEntry.Economy.EnsureKnownPrices(m); int key = m.GetPortIndex() * 2 + (world ? 1 : 0);
            if (!offers.TryGetValue(key, out var list))
            {
                list = Build(office, world); offers.Add(key, list);
                foreach (var mission in list) sources[mission] = world;
            }
            var view = Board.View(list);
            m.GetPort().SetMissonCount(view.Count);
            var result = new Mission[5];
            for (int i = 0; i < 5; i++) if (page * 5 + i >= 0 && page * 5 + i < view.Count) result[i] = view[page * 5 + i];
            return result;
        }
        private static int GoodIndex(Mission m) => PrefabsDirectory.ItemToGoodIndex(m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex);
        private static void ApplyModifiers(int[] warehouse, List<Mission> list, int level, bool world, int port)
        {
            var categories = list.Select(Category).ToArray();
            var damageable = list.Select(x => !Postal(x) && !WaterEntry.CargoCondition.WaterProof(GoodIndex(x))).ToArray();
            var doublable = list.Select(x => !Postal(x) && Rules.BulkDoubles(x.goodCount, warehouse.Count(w => w == GoodIndex(x)))).ToArray();
            var destinations = list.Select(x => x.destinationPort.portIndex).ToArray(); var goods = list.Select(GoodIndex).ToArray();
            var s = World.MarketData(port); int day = GameState.day, tab = world ? 2 : 1;
            if (s.modifierDay != day || s.modifierLevel != level) { s.modifierDay = day; s.modifierLevel = level; s.modifierTabs = 0; s.modifierPicks = null; }
            MissionModifier[] rolled;
            if ((s.modifierTabs & tab) == 0)
            {
                var random = new System.Random(Rules.ModifierSeed(day, port, level, world));
                rolled = Rules.RollModifiers(categories, damageable, level, random.NextDouble, doublable);
                s.modifierPicks = Rules.AddPicks(s.modifierPicks, world, destinations, goods, rolled); s.modifierTabs |= tab;
            }
            else rolled = Rules.ApplyPicks(s.modifierPicks, world, destinations, goods, doublable);
            for (int i = 0; i < list.Count; i++)
            {
                var mission = list[i]; var c = categories[i]; var mods = rolled[i];
                if (Settings.FragileEnabled && !Postal(mission) && Rules.FragileOdds(goods[i]) is var odds && (odds >= 1 || odds > 0 && Rules.DayChance(day, port, destinations[i], goods[i]) < odds))
                    mods |= MissionModifier.Fragile;
                if (mods == MissionModifier.None) continue;
                if ((mods & MissionModifier.Bulk) != 0)
                {
                    int count = 2 * mission.goodCount;
                    mission.totalPrice = Rules.BulkGold(mission.totalPrice, mission.goodCount, count); mission.goodCount = count;
                }
                mission.totalPrice *= Rules.ModifierGold(mods);
                if ((mods & MissionModifier.Rush) != 0) mission.dueDay = GameState.day + MissionDays.More(mission.originPort, Rules.RushDays(mission.distance, Rules.RushKnots(c), Sun.sun.GetRealtimeDayLength()));
                mission.missionName = Rules.ModifierPrefix(mods) + mission.missionName;
                offerModifiers[mission] = mods;
            }
        }
        private static bool Already(Port origin, Port dest, GameObject prefab) => PlayerMissions.missions != null && PlayerMissions.missions.Any(m => m != null && m.originPort == origin && m.destinationPort == dest && m.goodPrefab == prefab);
        private static PriceReport OwnReport(Port port) { var market = port.GetComponent<IslandMarket>(); return market && market.knownPrices != null ? market.GetSelfPriceReport() : null; }
        private static List<Mission> Build(IslandMissionOffice office, bool world)
        {
            var m = office.GetComponent<IslandMarket>(); if (!m) return new List<Mission>();
            MarketEntry.Economy.EnsureKnownPrices(m); var origin = m.GetPort();
            var list = new List<Mission>(); int[] warehouse = office.GetData();
            var pricing = new Dictionary<Mission, (float unit, bool ocean, MissionCategory category)>();
            if (!Rules.MissionsFrom(origin.portIndex)) return list;
            int level = MarketEntry.Reputations.PortLevel(origin);
            int account = MarketEntry.Reputations.Account(origin);
            float range = MarketEntry.Reputations.MaxDistance(account);
            bool scrambled = ScrambledSeasCompatibility.Scrambled;
            var stock = new int[m.currentSupply.Length];
            foreach (int x in warehouse) if (x > 0 && x < stock.Length) stock[x]++;
            foreach (var dest in Port.ports)
            {
                if (!dest || dest == origin || !Rules.DestinationPort(dest.portIndex)) continue;
                bool own = MarketEntry.Supply.Contains(dest.portIndex);
                if (!own && !Content.MissionPort(dest)) continue;
                var report = own ? m.knownPrices[dest.portIndex] : OwnReport(dest);
                if (report == null || !report.approved) continue;
                float distance = Mission.GetDistance(origin, dest);
                if ((distance >= 140) != world || distance > range) continue;
                if (!Rules.RegionOpen(scrambled, level, account, MarketEntry.Reputations.Account(dest))) continue;
                bool ocean = Mission.UseOceanMapFor(origin, dest);
                int other = 0;
                for (int g = 1; g < m.currentSupply.Length; g++)
                {
                    var category = Rules.Category(g); if (category == MissionCategory.None) continue;
                    int count = Math.Min(Rules.MissionCargo(level, category), stock[g]); if (count <= 0) continue;
                    var item = PrefabsDirectory.instance.GetGood(g); if (!item) continue;
                    var good = item.GetComponent<Good>();
                    if (!good || good.requiredRepLevel > level || Already(origin, dest, item.gameObject)) continue;
                    float unit = Rules.MissionUnit(report.sellPrices[g], m.GetGoodPrice(g), Rules.PriceFactor(dest.portIndex, (int)dest.region, g), Rules.PriceFactor(origin.portIndex, (int)origin.region, g));
                    if (!Rules.MissionWorthwhile(unit * count, distance)) continue;
                    var offer = new Mission(origin, dest, item.gameObject, count, Rules.MissionTotal(unit, count, distance, ocean, category), 1, 0, origin.GetDueDay(dest, good));
                    list.Add(offer); pricing[offer] = (unit, ocean, category); other++;
                }
                var mail = PrefabsDirectory.instance.GetGood(51);
                if (mail && !Already(origin, dest, mail.gameObject))
                {
                    list.Add((Mission)Fields.Call(office, "GenerateMailMission", mail.GetComponent<Good>(), dest, distance, other));
                }
            }
            list.Sort((a, b) => b.pricePerKm.CompareTo(a.pricePerKm));
            var before = list.ToDictionary(x => x, x => x.goodCount);
            list = (List<Mission>)Fields.Call(office, "PruneNoSupplyMissions", list);
            var unworthy = new HashSet<Mission>();
            foreach (var mission in list)
                if (pricing.TryGetValue(mission, out var p) && mission.goodCount < before[mission])
                {
                    if (!Rules.MissionWorthwhile(p.unit * mission.goodCount, mission.distance)) { unworthy.Add(mission); continue; }
                    mission.totalPrice = Rules.MissionTotal(p.unit, mission.goodCount, mission.distance, p.ocean, p.category);
                    mission.pricePerKm = mission.totalPrice / mission.distance;
                }
            if (unworthy.Count > 0) list = list.Where(x => !unworthy.Contains(x)).ToList();
            var keep = Rules.KeepOffersByPay(list.Select(x => x.pricePerKm).ToArray(), list.Select(Postal).ToArray(), Rules.MissionListCap);
            list = list.Where((x, i) => keep[i]).ToList();
            ApplyModifiers(warehouse, list, level, world, origin.portIndex);
            foreach (var mission in list)
            {
                mission.totalPrice = CurrencyMarket.instance.GetSellPriceInCurrency((Currency)mission.destinationPort.region, mission.totalPrice, false);
                mission.pricePerKm = mission.totalPrice / mission.distance;
                if (!Postal(mission)) offered[mission] = (mission.goodCount, mission.totalPrice);
            }
            return list;
        }
    }
    internal static class Board
    {
        internal static Rules.BoardSort Sort = Rules.BoardSort.PerMile;
        internal static int Region = -1;
        private static int stamp;
        private static readonly Dictionary<List<Mission>, (int stamp, int count, List<Mission> view)> views = new Dictionary<List<Mission>, (int, int, List<Mission>)>();
        internal static void Changed() { stamp++; views.Clear(); }
        internal static List<Mission> View(List<Mission> list)
        {
            if (list == null) return new List<Mission>();
            if (views.TryGetValue(list, out var v) && v.stamp == stamp && v.count == list.Count) return v.view;
            var view = Ordered(list); views[list] = (stamp, list.Count, view); return view;
        }
        internal static List<Mission> Ordered(List<Mission> list)
        {
            var items = list.Where(x => x != null && x.destinationPort).ToList();
            var keys = items.Select(Key).ToArray(); var regions = items.Select(x => MarketEntry.Reputations.Account(x.destinationPort)).ToArray();
            return Rules.BoardOrder(keys, regions, Region).Select(i => items[i]).ToList();
        }
        internal static void InPlace(List<Mission> list) { if (list == null) return; var ordered = Ordered(list); list.Clear(); list.AddRange(ordered); }
        internal static float Rate(int region) =>
            CurrencyMarket.instance && CurrencyMarket.instance.currentPrices != null && region >= 0 && region < CurrencyMarket.instance.currentPrices.Length && CurrencyMarket.instance.currentPrices[region] > 0 ? CurrencyMarket.instance.currentPrices[region] : 1;
        internal static double RealTotal(Mission m) => Rules.RealValue(Missions.OfferedTotal(m), Rate((int)m.destinationPort.region));
        internal static int Reputation(Mission m) => GameRep(m) * Missions.OfferedCount(m);
        private static readonly Func<Mission, int> GameRep = AccessTools.MethodDelegate<Func<Mission, int>>(AccessTools.Method(typeof(Mission), "GetDeliveryRep"));
        private static double Key(Mission m) => Rules.BoardKey(Sort, RealTotal(m), m.distance, Sort == Rules.BoardSort.Reputation ? Reputation(m) : 0);
    }
    internal sealed class BoardUI : MonoBehaviour
    {
        internal const float X = .40f, SortY = .19f, RegionY = .12f, Step = .049f, Width = .62f, Shade = .78f;
        internal const float ListGap = .016f, EdgeMargin = .02f, MinWidth = .3f;
        internal sealed class Drop
        {
            internal GameObject head; internal TextMesh headText; internal bool open;
            internal readonly List<(GameObject plate, TextMesh text, Material material, LoanAction button)> choices = new List<(GameObject, TextMesh, Material, LoanAction)>();
        }
        internal static BoardUI Instance;
        internal Drop SortDrop, RegionDrop;
        private MissionListUI ui; private bool failed, narrowLogged; private float builtRoom = float.NaN;
        private readonly List<GameObject> made = new List<GameObject>();
        internal static void Opened(MissionListUI ui)
        {
            if (Startup.BlocksGameplay || !ui) return;
            var b = ui.GetComponent<BoardUI>() ?? ui.gameObject.AddComponent<BoardUI>(); Instance = b;
            if (b.failed) return;
            float room = Room(ui, out float listLeft);
            if (b.SortDrop != null && !(float.IsNaN(room) && float.IsNaN(b.builtRoom)) && !(Mathf.Abs(room - b.builtRoom) < .002f)) b.Unmake();
            if (b.SortDrop == null && !b.Build(ui, room, listLeft)) { b.failed = true; Plugin.Log.LogWarning("EconomyOverhaul: the mission board's plates were not found; no sort or region dropdown."); return; }
            b.Close(); b.Refresh();
        }
        internal static float Room(MissionListUI list, out float listLeft)
        {
            listLeft = 0;
            var pages = Fields.Get<GameObject>(list, "pageButtons"); if (!pages || !pages.transform.parent) return float.NaN;
            var frame = pages.transform; var source = OfficeUiParts.Find(frame.parent, "mission button (back)");
            var bg = source ? source.Find("bg+trigger") : null; var r = bg ? bg.GetComponent<MeshRenderer>() : null;
            if (!r || !r.GetComponent<MeshFilter>()) return float.NaN;
            listLeft = BookUI.InFrameBounds(r, frame).max.x;
            var welcome = Fields.Get<GameObject>(list, "portWelcome");
            if (welcome) foreach (var w in welcome.GetComponentsInChildren<MeshRenderer>(true)) if (w.GetComponent<MeshFilter>()) listLeft = Mathf.Max(listLeft, BookUI.InFrameBounds(w, frame).max.x);
            var camObject = GameObject.Find("UI camera"); var cam = camObject ? camObject.GetComponent<Camera>() : null; if (!cam) cam = Camera.main; if (!cam) return float.NaN;
            var at = frame.TransformPoint(new Vector3(listLeft, SortY, source.localPosition.z));
            var ray = cam.ScreenPointToRay(new Vector3(cam.pixelRect.xMin + cam.pixelWidth * EdgeMargin, cam.WorldToScreenPoint(at).y, 0));
            if (!new Plane(frame.TransformDirection(Vector3.forward), at).Raycast(ray, out float d)) return float.NaN;
            float edge = frame.InverseTransformPoint(ray.GetPoint(d)).x;
            return edge - listLeft - ListGap;
        }
        private void Unmake()
        {
            foreach (var go in made) if (go) UnityEngine.Object.Destroy(go);
            made.Clear(); SortDrop = RegionDrop = null;
        }
        private bool Build(MissionListUI list, float room, float listLeft)
        {
            ui = list;
            var pages = Fields.Get<GameObject>(list, "pageButtons"); if (!pages || !pages.transform.parent) return false;
            var source = OfficeUiParts.Find(pages.transform.parent, "mission button (back)"); if (!source) return false;
            var sourceBg = source.Find("bg+trigger"); var sourceRenderer = sourceBg ? sourceBg.GetComponent<MeshRenderer>() : null;
            if (!sourceRenderer || !sourceRenderer.GetComponent<MeshFilter>()) return false;
            float full = BookUI.InFrameBounds(sourceRenderer, pages.transform).size.x, share = Width, x = X;
            if (!float.IsNaN(room) && full > 0)
            {
                share = Mathf.Clamp(room / full, MinWidth, Width); x = listLeft + ListGap + full * share / 2;
                if (room / full < MinWidth && !narrowLogged) { narrowLogged = true; Plugin.Log.LogWarning("EconomyOverhaul: little room left of the mission board on this screen (" + (room / full * 100).ToString("F0") + "% of a row): its dropdowns may run off the screen's edge."); }
            }
            builtRoom = room;
            SortDrop = Make(pages.transform, source, "sort", x, SortY, share, Rules.BoardSortNames.Length, i => Pick(true, i), () => Toggle(true));
            RegionDrop = Make(pages.transform, source, "region", x, RegionY, share, Rules.BoardRegionNames.Length, i => Pick(false, i), () => Toggle(false));
            return SortDrop != null && RegionDrop != null;
        }
        private Drop Make(Transform parent, Transform source, string name, float x, float y, float share, int count, Action<int> pick, Action toggle)
        {
            var d = new Drop();
            var head = Plate(parent, source, "EconomyOverhaul " + name, x, y, share, toggle); if (head.plate == null) return null;
            made.Add(head.plate); d.head = head.plate; d.headText = head.text;
            for (int i = 0; i < count; i++)
            {
                int k = i; var c = Plate(parent, source, "EconomyOverhaul " + name + " choice " + i, x, y - Step * (i + 1), share, () => pick(k)); if (c.plate == null) return null;
                made.Add(c.plate); c.plate.SetActive(false); d.choices.Add(c);
            }
            return d;
        }
        private static (GameObject plate, TextMesh text, Material material, LoanAction button) Plate(Transform parent, Transform source, string name, float x, float y, float share, Action action)
        {
            var go = OfficeUiParts.Clone(source.gameObject, parent, false); go.name = name;
            go.transform.localPosition = new Vector3(x, y, source.localPosition.z);
            var bg = go.transform.Find("bg+trigger"); var text = go.transform.Find("text") ? go.transform.Find("text").GetComponent<TextMesh>() : null;
            var renderer = bg ? bg.GetComponent<MeshRenderer>() : null;
            if (!bg || !text || !renderer || !bg.GetComponent<Collider>()) { UnityEngine.Object.Destroy(go); return default; }
            Vector3 s = bg.localScale; int axis = 0; float most = -1;
            for (int a = 0; a < 3; a++) { var dir = bg.localRotation * (a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward); if (Mathf.Abs(dir.x) > most) { most = Mathf.Abs(dir.x); axis = a; } }
            s[axis] *= share; bg.localScale = s;
            var mesh = bg.GetComponent<MeshFilter>() ? bg.GetComponent<MeshFilter>().sharedMesh : null;
            float width = mesh ? mesh.bounds.size[axis] * s[axis] : 0;
            if (mesh) { var p = go.transform.localPosition; p.x += x - BookUI.InFrameBounds(renderer, parent).center.x; go.transform.localPosition = p; }
            var material = new Material(renderer.sharedMaterial); renderer.sharedMaterial = material;
            var button = OfficeUiParts.Action(bg.gameObject, () => { OfficeUiParts.Click(); action(); }, ""); button.ownedMaterial = material;
            text.color = Color.black; text.text = "";
            if (width > 0) { var fit = text.GetComponent<LoanTextFit>() ?? text.gameObject.AddComponent<LoanTextFit>(); fit.originalScale = text.transform.localScale; fit.maxWidth = width * .9f; }
            return (go, text, material, button);
        }
        private void Toggle(bool sort)
        {
            var d = sort ? SortDrop : RegionDrop; bool open = !d.open;
            Close(); d.open = open; Refresh();
        }
        private void Pick(bool sort, int i)
        {
            if (sort) Board.Sort = (Rules.BoardSort)i; else Board.Region = i - 1;
            Board.Changed(); Close(); Refresh();
            if (ui && Fields.Get<PortDude>(ui, "currentPortDude")) ui.ResetPage();
        }
        internal void Close() { if (SortDrop != null) SortDrop.open = false; if (RegionDrop != null) RegionDrop.open = false; }
        internal void Refresh()
        {
            if (SortDrop == null || RegionDrop == null) return;
            SortDrop.headText.text = "Sort: " + Rules.BoardSortNames[(int)Board.Sort];
            RegionDrop.headText.text = "Region: " + Rules.BoardRegionNames[Board.Region + 1];
            Show(SortDrop, (int)Board.Sort, Rules.BoardSortNames); Show(RegionDrop, Board.Region + 1, Rules.BoardRegionNames);
            RegionDrop.head.SetActive(!SortDrop.open);
        }
        private static void Show(Drop d, int chosen, string[] names)
        {
            for (int i = 0; i < d.choices.Count; i++)
            {
                var c = d.choices[i]; c.text.text = names[i];
                if (c.material && c.material.HasProperty("_Color")) c.material.color = i == chosen ? Color.white : new Color(Shade, Shade, Shade, 1);
                if (c.plate.activeSelf != d.open) c.plate.SetActive(d.open);
            }
        }
        internal void Click(bool sort, int i) { Toggle(sort); (sort ? SortDrop : RegionDrop).choices[i].button.OnActivate(); }
    }
    internal static class BoardOpenPatch
    { internal static void Postfix(MissionListUI __instance) => BoardUI.Opened(__instance); }

    internal static class QuantityArrows
    {
        internal const float Size = .5f, Gap = .012f, LabelGap = .02f;
        private static MissionDetailsUI built; private static bool failed;
        private static GameObject less, more; private static TextMesh amount, label; private static float amountX; private static float half, lessCentre, moreCentre;
        private static Mission current;
        internal static GameObject Less => less; internal static GameObject More => more;
        internal static void Show(MissionDetailsUI page, Mission mission)
        {
            if (failed || !page) return;
            if (built != page && !Build(page)) { failed = true; Plugin.Log.LogWarning("EconomyOverhaul: the mission page's arrows were not made; the cargo count can't be chosen."); return; }
            current = mission; bool on = Missions.CanChoose(mission);
            var p = amount.transform.localPosition;
            if (!on) { p.x = amountX; amount.transform.localPosition = p; less.SetActive(false); more.SetActive(false); return; }
            float from = label ? Mathf.Min(amountX, LabelRight(label, amount.transform.parent) - LabelGap) : amountX;
            float start = from - 2 * half - Gap, width = BookUI.MeasureLine(amount, amount.text);
            p.x = start; amount.transform.localPosition = p;
            Place(less, from - half - lessCentre); Place(more, start - width - Gap - half - moreCentre);
            less.SetActive(true); more.SetActive(true);
        }
        private static void Place(GameObject arrow, float x) { var q = arrow.transform.localPosition; q.x = x; arrow.transform.localPosition = q; }
        private static float LabelRight(TextMesh text, Transform frame)
        {
            var a = text.anchor; float left = a == TextAnchor.UpperLeft || a == TextAnchor.MiddleLeft || a == TextAnchor.LowerLeft ? 1 : a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight ? 0 : .5f;
            var lp = text.transform.localPosition; lp.x -= BookUI.MeasureLine(text, (text.text ?? "").TrimEnd()) * left;
            return frame.InverseTransformPoint(text.transform.parent.TransformPoint(lp)).x;
        }
        private static bool Build(MissionDetailsUI page)
        {
            amount = Fields.Get<TextMesh>(page, "amount"); var list = MissionListUI.instance;
#pragma warning disable SW014
            var root = Fields.Get<GameObject>(page, "UI"); label = root ? root.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => (t.text ?? "").Trim() == "Amount:") : null;
#pragma warning restore SW014
            var pages = list ? Fields.Get<GameObject>(list, "pageButtons") : null;
            var previous = pages ? OfficeUiParts.FindStart(pages.transform, "mission button (previous") : null;
            var next = pages ? OfficeUiParts.FindStart(pages.transform, "mission button (next") : null;
            if (!amount || !previous || !next) return false;
            var parent = amount.transform.parent; amountX = amount.transform.localPosition.x;
            less = Arrow(previous, parent, "EconomyOverhaul fewer crates", -1, out lessCentre);
            more = Arrow(next, parent, "EconomyOverhaul more crates", 1, out moreCentre);
            if (!less || !more) return false;
            built = page; return true;
        }
        private static GameObject Arrow(Transform source, Transform parent, string name, int delta, out float centre)
        {
            centre = 0;
            var go = OfficeUiParts.Clone(source.gameObject, parent, true); go.name = name;
            go.transform.localScale *= Size;
            var bg = go.transform.Find("bg+trigger"); var renderer = bg ? bg.GetComponent<MeshRenderer>() : null;
            if (!bg || !renderer || !bg.GetComponent<Collider>()) { UnityEngine.Object.Destroy(go); return null; }
            var p = go.transform.localPosition; p.y = amount.transform.localPosition.y; p.z = amount.transform.localPosition.z - .002f; go.transform.localPosition = p;
            var box = BookUI.InFrameBounds(renderer, parent); half = box.extents.x; centre = box.center.x - p.x;
            OfficeUiParts.Action(bg.gameObject, () => Clicked(delta), delta < 0 ? "Fewer" : "More");
            go.SetActive(false);
            return go;
        }
        private static void Clicked(int delta)
        {
            var page = built; if (!page || current == null || !Missions.Choose(current, delta)) return;
            OfficeUiParts.Click();
            Fields.Call(page, "UpdateTexts"); Fields.Call(page, "UpdateMap"); MissionPage.Show(page, current);
        }
        internal static void Click(int delta) { var a = delta < 0 ? less : more; if (a) a.GetComponentInChildren<LoanAction>(true)?.OnActivate(); }
    }

    internal static class MissionDays
    {
        internal static int More(Port origin, int days) => origin ? FleetTraderEntry.Council.MoreDays(MarketEntry.Reputations.Account(origin), days) : days;
    }
    [HarmonyPatch(typeof(Port), nameof(Port.GetDueDay))] internal static class CouncilDueDayPatch
    { static void Postfix(Port __instance, ref int __result) { int days = __result - GameState.day; __result += MissionDays.More(__instance, days) - days; } }
    [HarmonyPatch(typeof(PlayerMissions), nameof(PlayerMissions.AbandonMission))] internal static class CouncilAbandonPatch
    {
        static void Prefix(int missionIndex, out Mission __state) => __state = PlayerMissions.missions != null && missionIndex >= 0 && missionIndex < PlayerMissions.missions.Length ? PlayerMissions.missions[missionIndex] : null;
        [HarmonyPriority(Priority.Last)] static void Postfix(Mission __state)
        {
            if (__state == null || !__state.originPort) return; int whole = -100 * Math.Max(0, __state.goodCount - __state.GetDeliveredCount()), left = MarketEntry.Reputations.PenaltyLeft(whole, MarketEntry.Reputations.Account(__state.originPort));
            if (left != whole) Notice.Show("Abandoning mission:\n" + __state.missionName + "\n" + (left == 0 ? "No reputation lost" : left + " reputation"));
        }
    }
    internal static class PostalBoardCompatibility
    {
        internal static void Install(Harmony harmony)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("PostalExpansion.PostalMissionUi", false)).FirstOrDefault(t => t != null);
            if (type == null) return;
            var adjust = AccessTools.Field(type.Assembly.GetType("PostalExpansion.MailDeliveryDays"), "Adjust");
            if (adjust != null && adjust.IsStatic && adjust.FieldType == typeof(Func<Port, int, int>)) adjust.SetValue(null, (Func<Port, int, int>)MissionDays.More);
            else Plugin.Log?.LogInfo("Postal Expansion: a Navigator councilor gives its mail no more days; this Postal Expansion has no hook for them.");
            var method = AccessTools.GetDeclaredMethods(type).FirstOrDefault(x => x.Name == "GetAvailableMissions" && x.ReturnType == typeof(List<Mission>));
            if (method == null) { Plugin.Log?.LogWarning("Postal Expansion board compatibility unavailable: its mission list changed; its list keeps its own order."); return; }
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(PostalBoardCompatibility), nameof(Ordered)));
            Plugin.Log?.LogInfo("Postal Expansion: its mission list takes the board's sort and region.");
        }
        private static void Ordered(List<Mission> __result) { if (__result != null && !Startup.BlocksGameplay) Board.InPlace(__result); }
    }
    internal static class TamarackMissionCompatibility
    {
        internal const string Guid = "com.dixiecapt.sailwind.martellotower";
        internal static System.Reflection.MethodInfo Rule(Type plugin)
        {
            var rule = AccessTools.GetDeclaredMethods(plugin).FirstOrDefault(x => x.Name == "BeforePortGenerateMissions");
            return rule != null && rule.IsStatic && rule.ReturnType == typeof(bool) && rule.GetParameters().FirstOrDefault()?.ParameterType == typeof(IslandMissionOffice) ? rule : null;
        }
        internal static void Install(Harmony harmony)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TamarackIsland.MartelloTowerPlugin", false)).FirstOrDefault(t => t != null);
            if (type == null) return;
            var rule = Rule(type);
            if (rule == null) { Plugin.Log?.LogInfo("Tamarack Island: no mission list rule of its own found in this version."); return; }
            harmony.Patch(rule, prefix: new HarmonyMethod(typeof(TamarackMissionCompatibility), nameof(OwnRule)));
            Plugin.Log?.LogInfo("Tamarack Island: its port's missions go by EconomyOverhaul's own destinations.");
        }
        private static bool OwnRule(IslandMissionOffice __0, ref bool __result) { if (Missions.Vanilla(__0)) return true; __result = true; return false; }
    }

    internal static class OfficeOpenPatch
    {
        internal static void Prefix(PortDude __instance, bool openEconomyUI)
        { if (openEconomyUI) return; Missions.Reset(); if (__instance.GetPort()) __instance.GetPort().GetMissions(0, false); }
    }
    [HarmonyPatch(typeof(IslandMissionOffice), "Update")] internal static class WarehousePatch { static bool Prefix(IslandMissionOffice __instance) { if (Missions.Vanilla(__instance)) return true; Missions.Warehouse(__instance); return false; } }
    [HarmonyPatch(typeof(IslandMissionOffice), "GenerateMissions")] internal static class GenerateMissionPatch
    { static bool Prefix(IslandMissionOffice __instance, int page, bool world, ref Mission[] __result) { if (Missions.Vanilla(__instance)) return true; __result = Missions.Generate(__instance, page, world); return false; } }
    [HarmonyPatch(typeof(PlayerMissions), "AcceptMission")] internal static class AcceptMissionPatch
    {
        static bool Prefix(Mission mission)
        {
            if(mission==null||mission.missionIndex>=0)return false;
            return PlayerMissions.missions==null||PlayerMissions.GetMissionCount()<MarketEntry.Reputations.MaxMissions(mission.originPort);
        }
        static void Postfix(Mission mission, bool __runOriginal) { if (__runOriginal && mission != null) Missions.Accepted(mission); }
    }
    [HarmonyPatch(typeof(Good), "Deliver")] internal static class DeliveryContextPatch
    {
        static bool Prefix(Good __instance, out Good __state)
        {
            __state = Missions.Delivering;
            if (__instance.GetAssignedMission() == null) return false;
            if (!Missions.DeliveredItems.Add(__instance.GetComponent<SaveablePrefab>().instanceId)) return false;
            Missions.Delivering = __instance; return true;
        }
        static void Finalizer(Good __state) { Missions.Delivering = __state; }
    }
    [HarmonyPatch(typeof(Mission), "GetDeliveryPrice")] internal static class MissionGoldPatch
    {
        static void Postfix(Mission __instance, ref int __result)
        { if (__result > 0 && Missions.Delivering && Missions.Delivering.GetAssignedMission() == __instance) __result = Missions.DeliveryGold(__instance, __result, Missions.Delivering.GetComponent<ShipItem>()); }
    }
    [HarmonyPatch(typeof(Mission), "GetDeliveryRep")] internal static class MissionRepPatch
    {
        [HarmonyPriority(Priority.Last)] [HarmonyAfter("com.DogEggz.postalexpansion")]
        static void Postfix(Mission __instance, ref int __result)
        {
            bool delivering = Missions.Delivering && Missions.Delivering.GetAssignedMission() == __instance;
            __result = Missions.DeliveryReputation(__instance, __result, delivering ? Missions.Delivering.GetComponent<ShipItem>() : null);
        }
    }
    [HarmonyPatch(typeof(Mission), "DeliverGood")] internal static class MissionDeliveredPatch { static void Postfix(Mission __instance) => Missions.Delivered(__instance); }

    [HarmonyPatch(typeof(Mission),"DeliverGood")] internal static class MissionAccountRewardPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int count = 0;
            foreach (var c in instructions) {
                if (c.Calls(AccessTools.Method(typeof(PlayerReputation),"ChangeReputation"))) {
                    if (count++ == 0) { var load = new CodeInstruction(OpCodes.Ldarg_0); load.MoveLabelsFrom(c); yield return load; c.operand = AccessTools.Method(typeof(MarketEntry.Reputations),nameof(MarketEntry.Reputations.DeliveryReward)); }
                    else c.operand = AccessTools.Method(typeof(MarketEntry.Reputations),nameof(MarketEntry.Reputations.SkipDuplicateReward));
                }
                yield return c;
            }
            if (count != 2) throw new InvalidOperationException("Mission reputation reward hook changed");
        }
    }
    [HarmonyPatch(typeof(Mission),"EndMission")] internal static class MissionAccountPenaltyPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int count = 0;
            foreach (var c in instructions) {
                if (c.Calls(AccessTools.Method(typeof(PlayerReputation),"ChangeReputation"))) { var load = new CodeInstruction(OpCodes.Ldarg_0); load.MoveLabelsFrom(c); yield return load; c.operand = AccessTools.Method(typeof(MarketEntry.Reputations),nameof(MarketEntry.Reputations.MissionPenalty)); count++; }
                yield return c;
            }
            if (count != 1) throw new InvalidOperationException("Mission reputation penalty hook changed");
        }
    }
    [HarmonyPatch(typeof(MissionDetailsUI),"UpdateTexts")] internal static class MissionAccountLimitPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList(); int count = 0;
            for (int i = 0; i + 5 < code.Count; i++) if (code[i].LoadsField(AccessTools.Field(typeof(PlayerReputation),"maxMissions")) && code[i+4].LoadsField(AccessTools.Field(typeof(Port),"region")) && code[i+5].opcode == OpCodes.Ldelem_I4) {
                code[i].opcode=OpCodes.Nop;code[i].operand=null;code[i+4].opcode=OpCodes.Nop;code[i+4].operand=null;
                code[i+5].opcode=OpCodes.Call;code[i+5].operand=AccessTools.Method(typeof(MarketEntry.Reputations),nameof(MarketEntry.Reputations.MaxMissions));count++;
            }
            if(count!=1)throw new InvalidOperationException("Mission acceptance limit hook changed"); return code;
        }
    }

    [HarmonyPatch(typeof(Port), "SpawnGoods")] internal static class MissionSpawnPatch
    {
        static bool Prefix(Port __instance, Mission mission)
        {
            var market = World.Ready ? World.Market(__instance.portIndex) : null;
            if (!market || mission == null || !mission.goodPrefab || mission.goodCount <= 0) return true;
            var t = __instance.transform; var goods = new List<Good>(); Vector3 offset = Vector3.zero; int count = 0;
            for (int i = 0; i < mission.goodCount; i++)
            {
                var item = UnityEngine.Object.Instantiate(mission.goodPrefab, t.position + offset, t.rotation);
                mission.RegisterGood(item);
                offset += t.forward;
                if (++count > 6) { offset += new Vector3(0, 1, -count); count = 0; }
                var good = item.GetComponent<Good>(); if (good) goods.Add(good);
            }
            try
            {
                if (!MarketEntry.CargoPlacement.Place(market, goods, out int found))
                    Plugin.Log?.LogWarning($"Mission crates at port {__instance.portIndex}: room for {found} of {goods.Count}; left at the game's spots.");
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Mission crates at port {__instance.portIndex}: placement failed, left at the game's spots. {e.Message}"); }
            return false;
        }
    }

    internal static class CargoManual
    {
        internal const int ManualIndex = 646, ScrollIndex = 91, Value = 30, PageSize = 2048;
        internal const string Name = "Cargo Damage Manual";
        internal static readonly string[][] Pages = {
            new[] { "Water Damage",
                "Rain wets cargo tops unless a roof, deck or canvas covers them. Bilge or sea water wets crates at about 14% of their height. Shallower water does nothing.",
                "Check “Water Damage: N%” when pointing at crates. Crates keep full price through 10% water damage. Higher damage lowers it. Above 80% is permanent ruin.",
                "Wet crates dry only uncovered, out of rain and water. They dry to 20% at best, or 50% for luxury-priced goods." },
            new[] { "Fragile Cargo",
                "Gems, sculptures and marble are always fragile. Tools are fragile only when a mission marks them FRAGILE.",
                "These goods take no water damage. Hard hull impacts damage every fragile crate aboard the ship you sail. Slow down near rocks, piers and ships. Come alongside gently.",
                "Check “Cargo Damage: N%” when pointing at crates. Damage lowers the price and cannot be repaired.",
                "A FRAGILE mission pays double gold only at 0% Cargo Damage. Damaged cargo pays much less. Ruined cargo also costs reputation in both mission regions." },
            new[] { "Canvas",
                "You spawn with an old pack that only has 2 days lifetime.",
                "Hold it. Aim at a rail, mast or nailed-down item. Press R for each tie spot. Set at least 3, then press E to set up the tarp. Dropping it first clears the spots.",
                "Canvas blocks rain and prevents drying. Bilge water still reaches cargo.",
                "Click a knot to recover the pack. To repair tarp, hold a new pack, aim at a knot and press R. This consumes the new pack.",
                "Buy packs where oakum is sold." } };
        internal static GameObject Template;
        internal static bool Registered => Template;
        internal static bool Is(ShipItem item) => Registered && item && WoodEntry.WoodPlanks.Index(item) == ManualIndex;
        private static Texture[] drawn;

        internal static void Register(PrefabsDirectory directory)
        {
            if (Registered || !directory || directory.directory == null) return;
            var dir = directory.directory;
            if (dir.Length > ManualIndex && dir[ManualIndex]) { Plugin.Log?.LogError("Prefab slot 646 is used by another mod; the Cargo Damage Manual is disabled."); return; }
            if (dir.Length <= ScrollIndex || !dir[ScrollIndex] || !dir[ScrollIndex].GetComponent<ShipItemScroll>()) { Plugin.Log?.LogError("Manual scroll prefab missing; the Cargo Damage Manual is disabled."); return; }
            try
            {
                var holder = new GameObject("EconomyOverhaul manual template"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
                var o = UnityEngine.Object.Instantiate(dir[ScrollIndex], holder.transform, false); o.name = "646 cargo damage manual";
                o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity;
                var item = o.GetComponent<ShipItem>(); item.amount = 3; item.name = Name; item.value = Value; item.sold = false;
                o.GetComponent<SaveablePrefab>().prefabIndex = ManualIndex;
                if (dir.Length <= ManualIndex) { var resized = new GameObject[ManualIndex + 1]; Array.Copy(dir, resized, dir.Length); directory.directory = dir = resized; }
                dir[ManualIndex] = o; Template = o;
                Plugin.Log?.LogInfo("Registered the Cargo Damage Manual (646).");
            }
            catch (Exception e) { Template = null; Plugin.Log?.LogError("Cargo Damage Manual registration failed; it is disabled. " + e); }
        }

        internal static void Loaded(ShipItemScroll scroll)
        {
            if (!Is(scroll)) return;
            var pages = Drawn(); if (pages == null) return;
            Fields.Set(scroll, "pages", pages); Fields.Set(scroll, "pageCount", pages.Length); Fields.Set(scroll, "currentPage", 0);
            var page = Fields.Get<Renderer>(scroll, "page"); if (page) page.material.mainTexture = pages[0];
            scroll.name = Name; scroll.value = Value;
        }

        private static Font BookFont()
        {
            var ui = EconomyUI.instance; var name = ui ? Fields.Get<TextMesh>(ui, "textGoodName") : null;
#pragma warning disable SW014
            return name && name.font ? name.font : Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f => f.name == "IMMORTAL");
#pragma warning restore SW014
        }

        internal const float Pitch = 68f / PageSize * 2f, TitleScale = 1.6f, Margin = .06f, TopMargin = .10f;
        private static Texture[] Drawn()
        {
            if (drawn != null) return drawn;
            var font = BookFont(); if (!font) { Plugin.Log?.LogWarning("Cargo Damage Manual: the book font is not loaded; pages not drawn."); return null; }
            const int layer = 31; const int size = 64;
            var root = new GameObject("EconomyOverhaul manual pages"); root.transform.position = new Vector3(0, -9000, 0);
            var rt = new RenderTexture(PageSize, PageSize, 0, RenderTextureFormat.ARGB32);
            var camGo = new GameObject("manual camera"); camGo.transform.SetParent(root.transform, false); camGo.transform.localPosition = new Vector3(0, 0, -10);
            var cam = camGo.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.orthographicSize = 1; cam.aspect = 1;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.cullingMask = 1 << layer;
            cam.nearClipPlane = .1f; cam.farClipPlane = 20; cam.targetTexture = rt; cam.allowHDR = false; cam.allowMSAA = false;
            var result = new List<Texture>();
            try
            {
                font.RequestCharactersInTexture(string.Concat(Pages.SelectMany(p => p).ToArray()), size, FontStyle.Normal);
                float linePx = font.lineHeight * (float)size / Mathf.Max(1, font.fontSize);
                float body = Pitch / (linePx * .1f);
                float width = 2f * (1 - 2 * Margin);
                foreach (var page in Pages)
                {
                    var made = new List<GameObject>();
                    TextMesh Line(string text, float x, float y, float charSize, TextAnchor anchor)
                    {
                        var go = new GameObject("line"); go.layer = layer; go.transform.SetParent(root.transform, false); go.transform.localPosition = new Vector3(x, y, 0);
                        var tm = go.AddComponent<TextMesh>(); tm.font = font; tm.fontSize = size; tm.characterSize = charSize; tm.anchor = anchor; tm.alignment = TextAlignment.Left;
                        tm.color = Color.black; tm.richText = false; tm.text = text; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; made.Add(go); return tm;
                    }
                    float top = 1 - TopMargin * 2;
                    Line(page[0], 0, top, body * TitleScale, TextAnchor.UpperCenter);
                    float y = top - Pitch * TitleScale * 1.6f;
                    for (int i = 1; i < page.Length; i++)
                    {
                        foreach (var row in Wrap(font, size, page[i], width / (body * .1f)))
                        { Line(row, -1 + 2 * Margin, y, body, TextAnchor.UpperLeft); y -= Pitch; }
                        y -= Pitch * .6f;
                    }
                    cam.Render();
                    var keep = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(PageSize, PageSize, TextureFormat.RGBA32, true) { name = "cargo manual page " + result.Count, wrapMode = TextureWrapMode.Clamp };
                    tex.ReadPixels(new Rect(0, 0, PageSize, PageSize), 0, 0); RenderTexture.active = keep;
                    tex.Apply(true); tex.Compress(true); tex.Apply(false, true);
                    result.Add(tex);
                    foreach (var go in made) UnityEngine.Object.DestroyImmediate(go);
                    if (y < -1) Plugin.Log?.LogWarning("Cargo Damage Manual: page " + result.Count + " runs past the parchment (" + y.ToString("F2") + ").");
                }
                drawn = result.ToArray();
                Plugin.Log?.LogInfo("Cargo Damage Manual: " + drawn.Length + " pages drawn in " + font.name + ".");
            }
            catch (Exception e) { Plugin.Log?.LogError("Cargo Damage Manual: the pages could not be drawn. " + e); }
            finally { cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(root); }
            return drawn;
        }
        internal static List<string> Wrap(Font font, int size, string text, float widthPx)
        {
            float Px(string s) { float w = 0; foreach (char ch in s) if (font.GetCharacterInfo(ch, out var ci, size, FontStyle.Normal)) w += ci.advance; return w; }
            var rows = new List<string>(); string row = "";
            foreach (var word in text.Split(' '))
            {
                string next = row.Length == 0 ? word : row + " " + word;
                if (row.Length > 0 && Px(next) > widthPx) { rows.Add(row); row = word; } else row = next;
            }
            if (row.Length > 0) rows.Add(row);
            return rows;
        }
    }
    [HarmonyPatch(typeof(ShipItemScroll), "OnLoad")] internal static class CargoManualLoadPatch
    { static void Postfix(ShipItemScroll __instance) { try { CargoManual.Loaded(__instance); } catch (Exception e) { Plugin.Log?.LogWarning("Cargo Damage Manual: its pages not set: " + e.Message); } } }

    internal static class StartItems
    {
        internal const float PackHealth = 20f;
        internal struct Spot { internal float x, z, deck; internal Spot(float x, float z, float deck) { this.x = x; this.z = z; this.deck = deck; } }
        internal static readonly Spot[][] Spots = {
            new[] { new Spot(-.55f, -2.55f, 1.07f), new Spot(-.45f, -3.55f, 1.16f) },
            new[] { new Spot(.55f, 1.0f, 1.10f), new Spot(.55f, 1.5f, 1.13f) },
            new[] { new Spot(-.8f, -3.7f, 1.32f), new Spot(-.8f, -3.1f, 1.32f) } };
        internal const float Lift = .005f;
        internal static void Add(StarterSet set)
        {
            int region = (int)GameState.newGameRegion; if (region < 0 || region >= Spots.Length || !set || set.region != GameState.newGameRegion) return;
            if (!set.starterBoat) { Plugin.Log?.LogWarning("Starting items: the starter set for " + GameState.newGameRegion + " has no start ship."); return; }
            var boat = set.starterBoat;
            GameObject Put(GameObject template, Spot spot, Quaternion turn, float bottom, string what)
            {
                if (!template) return null;
                var o = UnityEngine.Object.Instantiate(template, template.transform.parent, false); o.SetActive(false);
                o.transform.SetParent(set.transform, false);
                o.transform.rotation = boat.rotation * turn;
                o.transform.position = boat.TransformPoint(new Vector3(spot.x, spot.deck + Lift - bottom, spot.z)) + Vector3.up * 15f;
                Plugin.Log?.LogInfo("Starting items: " + what + " in " + set.name + " at set-local " + o.transform.localPosition + " (on " + boat.name + " at " + spot.x + ", " + spot.deck + ", " + spot.z + ").");
                return o;
            }
            var pack = WaterEntry.Tarps.PackTemplate;
            var box = pack ? pack.GetComponent<BoxCollider>() : null;
            int k = !box ? 1 : box.size.x <= box.size.y && box.size.x <= box.size.z ? 0 : box.size.y <= box.size.z ? 1 : 2;
            var lying = k == 0 ? Quaternion.Euler(0, 0, 90) : k == 2 ? Quaternion.Euler(270, 0, 0) : Quaternion.identity;
            var p = Put(pack, Spots[region][0], lying, box ? box.center[k] - box.size[k] / 2 : 0, "canvas pack (health " + PackHealth + ")");
            if (p) p.GetComponent<ShipItem>().health = PackHealth;
            var sbox = CargoManual.Template ? CargoManual.Template.GetComponent<BoxCollider>() : null;
            Put(CargoManual.Template, Spots[region][1], Quaternion.Euler(270, 0, 0), sbox ? sbox.center.z - sbox.size.z / 2 : -.05f, "Cargo Damage Manual");
        }
    }
    [HarmonyPatch(typeof(StarterSet), "InitiateStarterSet")] internal static class StartItemsPatch
    { static void Postfix(StarterSet __instance) { try { StartItems.Add(__instance); } catch (Exception e) { Plugin.Log?.LogWarning("Starting items not added: " + e); } } }
    internal static class CargoManualRegistrationPatch
    { internal static void Prefix(PrefabsDirectory __instance) => CargoManual.Register(__instance); }
    public sealed partial class CargoCondition
    {
        private static partial bool FragileMission(CargoState c, Good g)
        {
            var mission = g?.GetAssignedMission();
            if (mission == null) return false;
            Missions.Info(mission, out _, out var mods);
            return c.fragile = (mods & MissionModifier.Fragile) != 0;
        }
        internal static partial bool Delivered(int id) => Missions.DeliveredItems.Contains(id);
    }
}
