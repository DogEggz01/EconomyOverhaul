using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public static int PortRegionClamp(int region) => Math.Max(0, Math.Min(Content.PortRegions - 1, region));
        public static int AccountClamp(int region) => Math.Max(0, Math.Min(Content.RegionCount - 1, region));
        public static bool RegionIndex(int index) => index >= 0 && index < Content.RegionCount;
        public static bool NeverSold(int good) => Content.Good(good)?.NoSale == true;
        public static bool EnsureOwnReport(PriceReport[] known, int self)
        {
            if (known == null || self < 0 || self >= known.Length || known[self] != null) return false;
            known[self] = new PriceReport(); return true;
        }
        public static int PurchaseDeficit(double cap, int tier)
        {
            if (tier < 1 || tier > 4) return 0;
            double fraction = tier == 1 ? .1 : tier == 2 ? .05 : .02;
            return checked((int)Math.Round(cap * fraction, MidpointRounding.AwayFromZero));
        }
        public static bool PurchaseOriginAllowed(int port, int good)
        {
            var row = Content.Good(good);
            return row == null || row.BuyFrom < 0 || port == row.BuyFrom;
        }
        public static bool CapFlow(int good) => Content.Good(good)?.CapFlow == true;
        public static float FlowCap(int good, bool capital)
        {
            var row = Content.Good(good);
            return row == null ? 0 : capital && row.CapitalCap > 0 ? row.CapitalCap : row.Cap;
        }
        public static float PriceCap(int good) => Content.Good(good)?.PriceCap ?? 0;
        public static bool CapitalPort(int port) => Content.Port(port)?.Has("capital") == true;
        public static bool DestinationPort(int port) => !Content.PortHas(port, "nodestination");
        public static bool NetworkPort(int port) => !Content.PortHas(port, "nonetwork");
        public static bool HubPort(int port) => Content.PortHas(port, "hub");
        public static int Hub() => Content.Hub;
        public static int BookCurrency(int port) => HubPort(port) ? FxRules.GoldCurrency : -1;
        public static bool LagoonPort(int port) => Content.PortHas(port, "lagoon");
        public static bool RoughPort(int port) => Content.PortHas(port, "rough");
        public static bool LiesFlat(int good) => Content.Good(good)?.Lie == true;
        public static (int Along, int Up) LieAxes(Vector3 size)
        {
            int along = 0; for (int k = 1; k < 3; k++) if (size[k] > size[along]) along = k;
            int up = along == 0 ? 1 : 0; for (int k = 0; k < 3; k++) if (k != along && size[k] < size[up]) up = k;
            return (along, up);
        }
        public static bool AwardPort(int port) => !Content.PortHas(port, "noaward");
        public const int DevelopLevels = 5, DevelopParts = 5, DevelopPlace = 10;
        public static float PortMostBonus(float baseCap, int level, float grown)
        {
            float limit = baseCap * (2 * DevelopParts + level) / DevelopParts; return limit - baseCap + limit * grown;
        }
        public static int DevelopPrice(float baseCap, int level, double strength) =>
            Math.Max(1, (int)Math.Round(baseCap / DevelopParts * DevelopPlace * level * (1 - WardenDevelop * strength / 100), MidpointRounding.AwayFromZero));
        public static bool MissionsFrom(int port) => !Content.PortHas(port, "nomission");
        public static bool ModStock(int port) => Content.PortHas(port, "modrun");
        public static bool LookupPort(int port) => !Content.PortHas(port, "nolookup");
        public static int Account(int port, int region)
        {
            var row = Content.Port(port);
            return row != null && row.Account >= 0 ? row.Account : region;
        }
        public static int IslandAccount(int island, int fallback) => Content.IslandAccount(island, fallback);
        public static int RegionCurrency(int region) => Content.Region(region)?.Currency ?? region;
        public static int PortCurrency(int port, int region) => RegionCurrency(Account(port, region));
        public const float ChronosPrice = 2;
        public static float PriceFactor(int port, int region, int good) =>
            Account(port, region) == Reputations.Chronos && Content.Priced(good) && Supply.TryGet(port, out var row) && good < row.Production.Length && row.Production[good] <= 0 ? ChronosPrice : 1;
        public static bool GamePriced(int good)
        {
            var row = Content.Good(good);
            return row != null && !row.Profile.HasValue;
        }
        public static bool GameCycled(int good) => Content.Good(good) == null;
        public static float GameFlow(float supply, float production, float softCap, float productionMult, float roll) =>
            production * roll * Mathf.InverseLerp(softCap * .33f, 0f, Mathf.Abs(supply)) * (production > 0f ? productionMult : 1f);
        public static bool TradedGood(int good) => Content.Priced(good);
        public static double FlowFactor(double supply, double production, double cap, bool saffron, double productionDeficitLimit)
        {
            double remaining = Clamp(1 - Math.Abs(supply) / cap, 0, 1);
            if (saffron) return remaining * remaining;
            if (production > 0)
                return supply >= 0 ? remaining * remaining :
                    1 + (productionDeficitLimit > 0 ? Clamp(-supply / productionDeficitLimit, 0, 1) : 1);
            return supply >= 0 ? 1 : remaining * remaining;
        }
        public static double Price(double value, double supply, double cap, double surplus, double deficit, int good = 0)
        {
            double response = PriceCurves.Response(supply, cap, good);
            if (PriceCurves.TryProfile(good, out _))
            {
                surplus = PriceCurves.SurplusMultiplier((float)surplus, good);
                deficit = PriceCurves.DeficitMultiplier((float)deficit, good);
                float inverse = (float)Math.Sqrt(1-response), r = 1-inverse*inverse;
                float signed = supply >= 0 ? r : -r;
                float original = (float)value;
                return Round((float)(original-original*(float)(supply >= 0 ? surplus : deficit)*signed));
            }
            return Math.Round(value * (supply >= 0 ? 1 - surplus * response : 1 + deficit * response), MidpointRounding.ToEven);
        }
        public static int CarryMore(ref double carry, int amount, double factor)
        {
            if (amount <= 0 || factor == 1) return amount;
            carry += amount * (factor - 1); int whole = (int)Math.Truncate(carry + (carry < 0 ? -1e-8 : 1e-8)); carry -= whole;
            return Math.Max(0, amount + whole);
        }
        public static int ResaleRaw(int offer, int market, double paid, double cut) =>
            (int)Math.Min(offer, Math.Max(Math.Floor(Math.Max(0, paid) + 1e-6), Math.Floor(Math.Max(0, market) * (cut > 0 && cut < 1 ? cut : 1) + 1e-6)));
        public static int ShopHeld(int pay, double discount, double mult, double rate) => rate > 0 ? Math.Min(pay, (int)Math.Floor(pay * Math.Max(0, 1 - discount) * mult / rate + 1e-6)) : pay;
        public static double Spread(double price) => .005 + (.0001 - .005) * Clamp((price - 1000) / 29000, 0, 1);
        public static int Quote(double value, double supply, double cap, double surplus, double deficit, bool buy, int good = 0)
        {
            double raw = Price(value, supply, cap, surplus, deficit, good);
            return Round(raw * (1 + (buy ? 1 : -1) * Spread(raw)));
        }
        internal static Dictionary<int, decimal[]> PackShares(IEnumerable<SupplyRow> main, IEnumerable<SupplyRow> packs, ICollection<int> left, Func<int, bool> priced, int goods, List<string> unshared)
        {
            var shares = new Dictionary<int, decimal[]>();
            var takers = main.Where(r => !left.Contains(r.Port)).OrderBy(r => r.Port).ToArray();
            foreach (var pack in packs.OrderBy(r => r.Port))
                for (int good = 0; good < goods && good < pack.Production.Length; good++)
                {
                    float value = pack.Production[good];
                    if (!priced(good) || value == 0) continue;
                    if (float.IsNaN(value) || float.IsInfinity(value)) { unshared.Add("port " + pack.Port + "'s number for good " + good + " is not finite: not shared"); continue; }
                    long cents = (long)Math.Round(Math.Abs((decimal)value) * 100, MidpointRounding.AwayFromZero);
                    if (cents == 0) continue;
                    bool makes = value > 0;
                    var to = takers.Where(r => makes ? r.Production[good] <= 0 : r.Production[good] > 0).ToArray();
                    if (to.Length == 0)
                    {
                        unshared.Add("port " + pack.Port + (makes ? " makes " : " uses ") + (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " of good " + good + ", which " +
                            (makes ? "every main port makes" : "no main port makes") + ": not shared");
                        continue;
                    }
                    var weight = to.Select(r => makes ? 1m : (decimal)r.Production[good]).ToArray();
                    decimal total = weight.Sum();
                    var part = new long[to.Length]; long given = 0;
                    for (int i = 0; i < to.Length; i++) { part[i] = (long)Math.Round(cents * weight[i] / total, MidpointRounding.AwayFromZero); given += part[i]; }
                    part[0] += cents - given;
                    for (int i = 0; i < to.Length; i++)
                    {
                        if (!shares.TryGetValue(to[i].Port, out var row)) shares.Add(to[i].Port, row = new decimal[goods]);
                        row[good] += (makes ? -part[i] : part[i]) / 100m;
                    }
                }
            return shares;
        }
    }

    internal static class MarketEntry
    {
        internal static class Supply
        {
            internal static bool Contains(int port) => global::EconomyOverhaul.Supply.Contains(port);
            internal static bool TryGet(int port, out SupplyRow row) => global::EconomyOverhaul.Supply.TryGet(port, out row);
            internal static SupplyRow[] ManagedRows() => global::EconomyOverhaul.Supply.ManagedRows();
        }
        internal static class Economy
        {
            internal static int BatchDepth { get => global::EconomyOverhaul.Economy.BatchDepth; set => global::EconomyOverhaul.Economy.BatchDepth = value; }
            internal static float Cap(int port) => global::EconomyOverhaul.Economy.Cap(port);
            internal static float BaseCap(int port) => global::EconomyOverhaul.Economy.BaseCap(port);
            internal static float Earned(int port) => global::EconomyOverhaul.Economy.Earned(port);
            internal static float PricingCap(IslandMarket m, int good) => global::EconomyOverhaul.Economy.PricingCap(m, good);
            internal static void Award(int port, float amount) => global::EconomyOverhaul.Economy.Award(port, amount);
            internal static void Cut(int port) => global::EconomyOverhaul.Economy.Cut(port);
            internal static float MostBonus(int port) => global::EconomyOverhaul.Economy.MostBonus(port);
            internal static float LimitAt(int port, int level) => global::EconomyOverhaul.Economy.LimitAt(port, level);
            internal static bool Develops(int port, int region) => global::EconomyOverhaul.Economy.Develops(port, region);
            internal static void DevelopPorts(int region, List<int> into) => global::EconomyOverhaul.Economy.DevelopPorts(region, into);
            internal static void Develop(int port) => global::EconomyOverhaul.Economy.Develop(port);
            internal static void Limits(int region) => global::EconomyOverhaul.Economy.Limits(region);
            internal static void Trim(int region) => global::EconomyOverhaul.Economy.Trim(region);
            internal static void Refresh(IslandMarket m) => global::EconomyOverhaul.Economy.Refresh(m);
            internal static void EnsureKnownPrices(IslandMarket market, int minimumLength = 0, bool clear = false) => global::EconomyOverhaul.Economy.EnsureKnownPrices(market, minimumLength, clear);
        }
        internal static class PriceCurves
        {
            internal static bool TryProfile(int good, out PriceProfile profile) => global::EconomyOverhaul.PriceCurves.TryProfile(good, out profile);
        }
        internal static class FxRules
        {
            internal static double Gold => global::EconomyOverhaul.FxRules.Gold;
            internal static int GoldCurrency => global::EconomyOverhaul.FxRules.GoldCurrency;
            internal static double BoothFee(int sold, int bought, int reputation, bool chronos = false) => global::EconomyOverhaul.FxRules.BoothFee(sold, bought, reputation, chronos);
            internal const double K = global::EconomyOverhaul.FxRules.K;
            internal static FxExchange Exchange(double[] rates, int sold, int bought, int amount, bool requestBuy, double fee, double k = K) => global::EconomyOverhaul.FxRules.Exchange(rates, sold, bought, amount, requestBuy, fee, k);
        }
        internal static class Fx
        {
            internal static FxState State => global::EconomyOverhaul.Fx.State;
            internal static void AdvanceDay(int day) => global::EconomyOverhaul.Fx.AdvanceDay(day);
            internal static double FeeAt(double fee, int region) => global::EconomyOverhaul.Fx.FeeAt(fee, region);
            internal static int Currency(IslandMarket m) => global::EconomyOverhaul.Fx.Currency(m);
            internal static double NpcQuote(IslandMarket port, int good, bool buying) => global::EconomyOverhaul.Fx.NpcQuote(port, good, buying);
            internal static double Record(int currency, double coins, bool buying, TradeSource source) => global::EconomyOverhaul.Fx.Record(currency, coins, buying, source);
            internal static bool TryBookQuote(EconomyUI ui, int port, int good, bool buy, out MoneyQuote quote) => global::EconomyOverhaul.Fx.TryBookQuote(ui, port, good, buy, out quote);
        }
        internal static class CouncilTrade
        {
            internal static int Sale(IslandMarket m, ShipItem item, int market, double part, double rate = 1) => global::EconomyOverhaul.CouncilTrade.Sale(m, item, market, part, rate);
            internal static double Part(int region, bool buying) => global::EconomyOverhaul.CouncilTrade.Part(region, buying);
        }
        internal static class FxBooth
        {
            internal static global::EconomyOverhaul.FxBooth For(CurrencyExchangeUI ui) => global::EconomyOverhaul.FxBooth.For(ui);
        }
        internal static class FxQuantityButton
        {
            internal static bool IsAmountButton(CurrencyExchangeUIButton button) => global::EconomyOverhaul.FxQuantityButton.IsAmountButton(button);
        }
        internal static class BulkTrade
        {
            internal static int Quantity(GoPointerButton button) => global::EconomyOverhaul.BulkTrade.Quantity(button);
            internal static IEnumerable<Good> SaleGoods(IslandMarket market, int goodIndex, CargoCarrier carrier = null) => global::EconomyOverhaul.BulkTrade.SaleGoods(market, goodIndex, carrier);
            internal static IEnumerable<Good> Sellable(IEnumerable<Good> source, IslandMarket market, int goodIndex, IslandMarketWarehouseArea area, bool anyPlace) => global::EconomyOverhaul.BulkTrade.Sellable(source, market, goodIndex, area, anyPlace);
            internal static TradeBatch Quote(EconomyUI ui, TradeAction action, int count) => global::EconomyOverhaul.BulkTrade.Quote(ui, action, count);
            internal static void Execute(EconomyUI ui, TradeAction action, int count) => global::EconomyOverhaul.BulkTrade.Execute(ui, action, count);
        }
        internal static class BulkTradeUI
        {
            internal static void Attach(EconomyUI ui, LoanAction loan, TextMesh text) => global::EconomyOverhaul.BulkTradeUI.Attach(ui, loan, text);
        }
        internal static class CartDelivery
        {
            internal static CargoCarrier Hired(IslandMarket market, out string error) => global::EconomyOverhaul.CartDelivery.Hired(market, out error);
            internal static void Detach(ShipItem item) => global::EconomyOverhaul.CartDelivery.Detach(item);
        }
        internal static class CargoPlacement
        {
            internal static bool Place(IslandMarket market, List<Good> goods, out int found) => global::EconomyOverhaul.CargoPlacement.Place(market, goods, out found);
            internal static bool PlaceOnWharf(IslandMarket market, List<Good> goods, BoxCollider[] areas, Vector3[] origins, out int found) => global::EconomyOverhaul.CargoPlacement.PlaceOnWharf(market, goods, areas, origins, out found);
        }
        internal static class Reputations
        {
            internal static int Chronos => global::EconomyOverhaul.Reputations.Chronos;
            internal static int Account(Port port) => global::EconomyOverhaul.Reputations.Account(port);
            internal static int Account(IslandMarket market) => global::EconomyOverhaul.Reputations.Account(market);
            internal static int Points(int account) => global::EconomyOverhaul.Reputations.Points(account);
            internal static int Required(int account, int level) => global::EconomyOverhaul.Reputations.Required(account, level);
            internal static int Level(int account) => global::EconomyOverhaul.Reputations.Level(account);
            internal static double Fame(int account) => global::EconomyOverhaul.Reputations.Fame(account);
            internal static int PenaltyLeft(int amount, int account) => global::EconomyOverhaul.Reputations.PenaltyLeft(amount, account);
            internal static int Gain(int amount, double factor, int account) => global::EconomyOverhaul.Reputations.Gain(amount, factor, account);
            internal static Dictionary<int, int> Levels(IEnumerable<int> regions) => global::EconomyOverhaul.Reputations.Levels(regions);
            internal static void Sink(Dictionary<int, int> levels) => global::EconomyOverhaul.Reputations.Sink(levels);
            internal static int PortLevel(Port port) => global::EconomyOverhaul.Reputations.PortLevel(port);
            internal static int MaxMissions(Port port) => global::EconomyOverhaul.Reputations.MaxMissions(port);
            internal static float MaxDistance(int account) => global::EconomyOverhaul.Reputations.MaxDistance(account);
            internal static void Change(int amount, int account) => global::EconomyOverhaul.Reputations.Change(amount, account);
            internal static int Location(Component component, int fallback) => global::EconomyOverhaul.Reputations.Location(component, fallback);
            internal static void DeliveryReward(int amount, PortRegion ignored, Mission mission) => global::EconomyOverhaul.Reputations.DeliveryReward(amount, ignored, mission);
            internal static void SkipDuplicateReward(int amount, PortRegion ignored) => global::EconomyOverhaul.Reputations.SkipDuplicateReward(amount, ignored);
            internal static void MissionPenalty(int amount, PortRegion ignored, Mission mission) => global::EconomyOverhaul.Reputations.MissionPenalty(amount, ignored, mission);
        }
    }

    internal sealed class SupplyRow { public int Port, Tier, Region; public float[] Production; }
    internal static class Supply
    {
        internal static readonly Dictionary<int, SupplyRow> Rows = new Dictionary<int, SupplyRow>();
        private static Dictionary<int, SupplyRow> effectiveRows;
        internal static float ParseCoefficient(string value) =>
            (float)Math.Round(decimal.Parse(value, CultureInfo.InvariantCulture), 2, MidpointRounding.AwayFromZero);
        internal static void Load()
        {
            Content.Load();
            foreach (var port in Content.Ports.Values.Where(p => !p.Vanilla))
                Rows.Add(port.Port, new SupplyRow { Port = port.Port, Tier = port.Tier, Region = port.Region, Production = (float[])Content.Production[port.Port].Clone() });
            SetPacks(new ContentPack[0]);
        }
        internal static bool Contains(int port) => effectiveRows != null && effectiveRows.ContainsKey(port);
        internal static bool TryGet(int port, out SupplyRow row)
        {
            row = null; return effectiveRows != null && effectiveRows.TryGetValue(port, out row);
        }
        internal static SupplyRow[] ManagedRows() => effectiveRows.Values.OrderBy(r => r.Port).ToArray();
        internal static List<string> SetPacks(ICollection<ContentPack> on, IDictionary<int, float[]> live = null)
        {
            var rebuilt = new Dictionary<int, SupplyRow>();
            foreach (var original in Rows.Values)
                rebuilt.Add(original.Port, new SupplyRow { Port = original.Port, Tier = original.Tier, Region = original.Region, Production = (float[])original.Production.Clone() });
            var packRows = new List<SupplyRow>();
            foreach (var pack in Content.Packs)
                if (on.Contains(pack))
                    foreach (var port in pack.Ports)
                    {
                        float[] numbers = pack.Production.TryGetValue(port.Port, out var file) ? file : live != null && live.TryGetValue(port.Port, out var read) ? read : null;
                        if (numbers == null) throw new InvalidDataException("Pack " + pack.Name + " has no numbers for port " + port.Port + ": no supply.csv row and no market read");
                        packRows.Add(new SupplyRow { Port = port.Port, Tier = port.Tier, Region = port.Region, Production = (float[])numbers.Clone() });
                    }
            var lines = new List<string>();
            if (packRows.Count > 0)
            {
                var unshared = new List<string>();
                var shares = Rules.PackShares(Rows.Values, packRows, Content.PortsWith("noshare"), Content.Priced, Content.GoodCount, unshared);
                foreach (var pair in shares)
                {
                    var row = rebuilt[pair.Key];
                    for (int good = 0; good < pair.Value.Length; good++)
                        if (pair.Value[good] != 0) row.Production[good] = (float)Math.Round((decimal)row.Production[good] + pair.Value[good], 2, MidpointRounding.AwayFromZero);
                }
                foreach (var row in packRows)
                {
                    rebuilt.Add(row.Port, row);
                    decimal made = 0, used = 0;
                    for (int good = 0; good < row.Production.Length; good++)
                        if (Content.Priced(good) && !float.IsNaN(row.Production[good]) && !float.IsInfinity(row.Production[good])) { if (row.Production[good] > 0) made += (decimal)row.Production[good]; else used -= (decimal)row.Production[good]; }
                    var portRow = Content.PackRow(row.Port);
                    lines.Add("EconomyOverhaul's pack port " + row.Port + " makes " + made.ToString("0.00", CultureInfo.InvariantCulture) + " and uses " + used.ToString("0.00", CultureInfo.InvariantCulture) + " a cycle" +
                        (portRow != null && portRow.ModRun ? "; its stock is left to its mod " + portRow.Mod + "." : "."));
                }
                lines.Add("EconomyOverhaul shares the packs' make as use over the main ports that don't make each good and their use as make over the ports that do, " +
                    "ports flagged noshare left out: " + shares.Count + " main ports take a share.");
                foreach (string line in unshared) lines.Add("EconomyOverhaul's pack " + line + ".");
            }
            effectiveRows = rebuilt;
            Content.SetLive(on);
            return lines;
        }
        internal static void Apply(IslandMarket m)
        {
            if (!TryGet(m.GetPortIndex(), out var row)) return;
            Array.Copy(row.Production, m.production, Math.Min(m.production.Length, row.Production.Length));
            m.goodsSoftCapOverride = Economy.Cap(m.GetPortIndex());
            Economy.ApplyPurchaseLimit(m);
            m.econCycleDuration = .72f;
        }
    }
    [Serializable] public sealed class MarketState
    {
        public int port;
        public float bonus;
        public double timer = 1, warehouseTimer = 2;
        public int slot, pending;
        public bool blocked;
        public List<ReportState> reports = new List<ReportState>();
        public DepartureState lastDeparture;
        public List<ReportState> incoming = new List<ReportState>();
        public List<BookEntry> book = new List<BookEntry>();
        public List<int> released = new List<int>();
        public List<BookEntry> bookIncoming = new List<BookEntry>();
        [System.Runtime.Serialization.OptionalField] public int[] reportIds, incomingIds;
        [System.Runtime.Serialization.OptionalField] public int modifierDay, modifierLevel, modifierTabs;
        [System.Runtime.Serialization.OptionalField] public int[] modifierPicks;
        [System.Runtime.Serialization.OptionalField] public int developed;
        [System.Runtime.Serialization.OptionalField] public float kept;
        internal MarketState Copy() => (MarketState)MemberwiseClone();
    }
    internal static partial class Economy
    {
        internal static int BatchDepth;
        internal static float BaseCap(int port)
        {
            if (!Supply.TryGet(port, out var r)) return 100;
            return r.Tier == 0 ? 50 : 250 - 50 * r.Tier;
        }
        private static float Grown(int port) => FleetTraderEntry.Council.Grown(Supply.TryGet(port, out var r) ? Rules.Account(port, r.Region) : -1);
        private static float MostBonus(int port, MarketState s) => Rules.PortMostBonus(BaseCap(port), s.developed, Grown(port));
        private static float OwnBonus(int port, MarketState s) => Rules.PortMostBonus(BaseCap(port), s.developed, 0);
        internal static float MostBonus(int port) => MostBonus(port, World.MarketData(port));
        internal static float Cap(int port) { var s = World.MarketData(port); return BaseCap(port) + Mathf.Min(MostBonus(port, s), s.bonus); }
        internal static float Earned(int port) => Mathf.Max(Cap(port), BaseCap(port) + World.MarketData(port).kept);
        internal static float LimitAt(int port, int level) => BaseCap(port) + Rules.PortMostBonus(BaseCap(port), level, Grown(port));
        internal static bool Vanilla(IslandMarket m) { var port = m.GetPort(); return !Content.Claims(port) && !Content.ModRun(port); }
        internal static int FactorPrice(IslandMarket m, int good, int price)
        {
            var port = m.GetPort();
            if (!port) return price;
            float factor = Rules.PriceFactor(port.portIndex, (int)port.region, good);
            return factor == 1 || Vanilla(m) ? price : Mathf.RoundToInt(price * factor);
        }
        internal static float PricingCap(IslandMarket m, int good)
        {
            if (Rules.GameCycled(good)) return DebugMarketTracker.goodsAmountSoftCap;
            float own = Rules.PriceCap(good);
            return own > 0 ? own : Cap(m.GetPortIndex());
        }
        internal static void ApplyPurchaseLimit(IslandMarket market)
        {
            int port = market.GetPortIndex();
            if (!Supply.TryGet(port, out var row) || row.Tier < 1 || row.Tier > 4) return;
            market.supplyPurchaseLimit = 1 - Rules.PurchaseDeficit(Cap(port), row.Tier);
        }
        internal static void Award(int port, float amount)
        {
            if (!Rules.AwardPort(port) || !Supply.Contains(port)) return;
            var s = World.MarketData(port); s.bonus = Mathf.Min(MostBonus(port, s), s.bonus + amount);
            Recap(port);
        }
        private static void Recap(int port)
        {
            var m = World.Market(port); if (!m) return; m.goodsSoftCapOverride = Cap(port); ApplyPurchaseLimit(m); Refresh(m); MissionEntry.PortCapacityUI.RefreshVisible(port);
        }
        internal static void Limits(int region)
        {
            foreach (var row in Supply.ManagedRows())
            {
                if (Rules.Account(row.Port, row.Region) != region) continue; var s = World.MarketData(row.Port);
                if (s.bonus > OwnBonus(row.Port, s)) Recap(row.Port);
            }
        }
        internal static void Trim(int region)
        {
            foreach (var row in Supply.ManagedRows())
            {
                if (Rules.Account(row.Port, row.Region) != region) continue; var s = World.MarketData(row.Port); float most = OwnBonus(row.Port, s);
                if (s.bonus > most) { s.bonus = most; Recap(row.Port); }
            }
        }
        internal static void Cut(int port)
        {
            if (!Supply.Contains(port)) return;
            var s = World.MarketData(port); s.kept = Earned(port) - BaseCap(port); s.bonus = Rules.CouncilCapacityBonus(Cap(port), BaseCap(port));
            Recap(port);
        }
        internal static bool Develops(int port, int region) => Rules.AwardPort(port) && Supply.TryGet(port, out var row) && Rules.Account(port, row.Region) == region;
        internal static void DevelopPorts(int region, List<int> into)
        {
            into.Clear();
            foreach (var row in Supply.ManagedRows().OrderByDescending(r => BaseCap(r.Port))) if (Develops(row.Port, region)) into.Add(row.Port);
        }
        internal static void Develop(int port) { World.MarketData(port).developed++; Recap(port); }
        internal static void Configure()
        {
            var d = DebugMarketTracker.instance; if (!d) return;
            d.finalMarketSpeed = .0003f; d.missionProfitShareLocal = Rules.LocalProfitShare; d.missionProfitShareWorld = Rules.WorldProfitShare;
            d.missionDistanceFee = Rules.DistanceFee; d.missionFinalMult = Rules.RewardMult;
            MissionEntry.Missions.ApplyRepGates();
            DebugMarketTracker.marketSpeedMult = SimulationClock.NormalSpeed;
            DebugMarketTracker.marketProductionMult = 1.05f;
            DebugMarketTracker.goodsAmountSoftCap = 100;
        }
        internal static void Refresh(IslandMarket m)
        {
            EnsureKnownPrices(m);
            m.UpdateSelfPriceReportForPlayer();
        }
        internal static void EnsureKnownPrices(IslandMarket market, int minimumLength = 0, bool clear = false)
        {
            if (!market) return;
            PriceReport[] current = market.knownPrices;
            int length = Math.Max(minimumLength, Math.Max(100, Math.Max(current?.Length ?? 0, Math.Max(Port.ports?.Length ?? 0, market.GetPortIndex() + 1))));
            if (current == null || current.Length < length)
            {
                var expanded = new PriceReport[length];
                if (current != null) Array.Copy(current, expanded, current.Length);
                market.knownPrices = expanded; current = expanded;
            }
            if (clear) Array.Clear(current, 0, current.Length);
            if (Rules.EnsureOwnReport(current, market.GetPortIndex()) && !clear)
                Plugin.Log.LogWarning("The market of port " + market.GetPortIndex() + " (" + market.GetPortName() + ") had no price report of its own; an empty one made, as the game's market does at its start.");
        }
        internal static void Cycle(IslandMarket m)
        {
            int port = m.GetPortIndex(); if (!World.Ready || !Supply.TryGet(port, out var row)) return;
            float portCap = Cap(port);
            int deficitLimit = Rules.PurchaseDeficit(portCap, row.Tier);
            bool capital = Rules.CapitalPort(port);
            for (int i = 1, end = Rules.ModStock(port) ? 0 : Math.Min(m.currentSupply.Length, m.production.Length); i < end; i++)
            {
                if (Rules.GamePriced(i)) continue;
                if (Rules.GameCycled(i))
                {
                    m.currentSupply[i] += Rules.GameFlow(m.currentSupply[i], m.production[i], m.goodsSoftCapOverride != 0f ? m.goodsSoftCapOverride : DebugMarketTracker.goodsAmountSoftCap,
                        DebugMarketTracker.marketProductionMult, UnityEngine.Random.Range(0f, .42f));
                    continue;
                }
                float own = Rules.FlowCap(i, capital), cap = own > 0 ? own : portCap;
                m.currentSupply[i] += m.production[i] * UnityEngine.Random.Range(.1f, .4f) *
                    (float)Rules.FlowFactor(m.currentSupply[i], m.production[i], cap, Rules.CapFlow(i), deficitLimit) * (m.production[i] > 0 ? 1.05f : 1);
            }
            Refresh(m);
            DemandEntry.Demand.CheckAll();
            var s = World.MarketData(port);
            if (s.blocked) { s.blocked = false; MissionEntry.Missions.DrainWarehouse(m, s); }
            if (EconomyUI.instance) EconomyUI.instance.RefreshPage();
        }
        internal static void UpdateMarket(IslandMarket m)
        {
            if (!World.Running) return;
            AdvanceMarket(m, Time.deltaTime * Sun.sun.timescale * 100);
            if (m.debugOpenUI && EconomyUI.instance) { EconomyUI.instance.OpenUI(m); m.debugOpenUI = false; }
        }
        internal static void AdvanceMarket(IslandMarket m, double elapsed)
        {
            if (!Supply.Contains(m.GetPortIndex())) return;
            var s = World.MarketData(m.GetPortIndex());
            SimulationClock.Advance(ref s.timer, elapsed,
                m.econCycleDuration / (double)SimulationClock.NormalSpeed, SimulationClock.CycleBudget, m, static x => Cycle(x));
        }
    }
    [HarmonyPatch(typeof(IslandMarket), "Awake")] internal static class MarketAwakePatch
    {
        static void Postfix(IslandMarket __instance)
        {
            if (Content.PackRow(__instance.GetPortIndex()) != null) Packs.Refresh();
            else Supply.Apply(__instance);
        }
    }
    [HarmonyPatch(typeof(IslandMarket), "Start")] internal static class NoVanillaPreheatPatch { static bool Prefix(IslandMarket __instance) => Economy.Vanilla(__instance); }
    [HarmonyPatch(typeof(IslandMarket), "Update")] internal static class MarketUpdatePatch { static bool Prefix(IslandMarket __instance) { if (Economy.Vanilla(__instance)) return true; Economy.UpdateMarket(__instance); return false; } }
    [HarmonyPatch(typeof(IslandMarket), "EconCycle")] internal static class CyclePatch { static bool Prefix(IslandMarket __instance) { if (Economy.Vanilla(__instance)) return true; Economy.Cycle(__instance); return false; } }
    [HarmonyPatch(typeof(DebugMarketTracker), "Update")] internal static class TrackerPatch { static bool Prefix() { Economy.Configure(); return false; } }
    [HarmonyPatch(typeof(EconomyUI), "RefreshPage")] internal static class BatchedPagePatch { static bool Prefix() => Economy.BatchDepth == 0 && !Startup.BlocksGameplay; }
    [HarmonyPatch(typeof(IslandMarket), "HasGood")] internal static class PurchaseAvailabilityPatch
    {
        static bool Prefix(IslandMarket __instance, int goodIndex, ref bool __result)
        {
            if (Economy.Vanilla(__instance)) return true;
            __result = false;
            if (goodIndex <= 0 || Rules.NeverSold(goodIndex) || __instance.currentSupply == null || goodIndex >= __instance.currentSupply.Length ||
                !Rules.PurchaseOriginAllowed(__instance.GetPortIndex(), goodIndex)) return false;
            var directory = PrefabsDirectory.instance;
            if (!directory || !directory.GetGood(goodIndex)) return false;
            __result = __instance.currentSupply[goodIndex] >= __instance.supplyPurchaseLimit;
            return false;
        }
    }
    [HarmonyPatch(typeof(IslandMarket), "GetGoodPriceAtSupply")] internal static class CapPricePatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, object generator)
        {
            var code = instructions.ToList();
            var defineLabel = generator.GetType().GetMethod("DefineLabel", Type.EmptyTypes);
            var game = GameCopy(code, () => defineLabel.Invoke(generator, null), defineLabel.ReturnType);
            object start = defineLabel.Invoke(generator, null); Labels(game[0]).Add(start);
            var result = new List<CodeInstruction> { new CodeInstruction(OpCodes.Ldarg_0), CodeInstruction.Call(typeof(Economy), nameof(Economy.Vanilla)), new CodeInstruction(OpCodes.Brtrue, start) };
            result.AddRange(Managed(code));
            result.AddRange(game);
            return result;
        }
        static void Postfix(IslandMarket __instance, int goodIndex, ref int __result) { if (__result != 0) __result = Economy.FactorPrice(__instance, goodIndex, __result); }
        private static System.Collections.IList Labels(CodeInstruction c) => Fields.Get<System.Collections.IList>(c, "labels");
        internal static List<CodeInstruction> GameCopy(List<CodeInstruction> code, Func<object> define, Type label)
        {
            var renamed = new Dictionary<object, object>();
            object Rename(object old) { if (!renamed.TryGetValue(old, out var copy)) renamed[old] = copy = define(); return copy; }
            var result = new List<CodeInstruction>(code.Count);
            foreach (var c in code)
            {
                object operand = c.operand;
                if (operand != null && operand.GetType() == label) operand = Rename(operand);
                else if (operand is Array many && many.GetType().GetElementType() == label)
                {
                    var copy = Array.CreateInstance(label, many.Length);
                    for (int i = 0; i < many.Length; i++) copy.SetValue(Rename(many.GetValue(i)), i);
                    operand = copy;
                }
                var x = new CodeInstruction(c.opcode, operand);
                var labels = Labels(x); foreach (object old in Labels(c)) labels.Add(Rename(old));
                x.blocks.AddRange(c.blocks);
                result.Add(x);
            }
            return result;
        }
        private static IEnumerable<CodeInstruction> Managed(List<CodeInstruction> code)
        {
            var deficitField = AccessTools.Field(typeof(DebugMarketTracker), "negativePriceMult");
            int deficitIndex = code.FindIndex(c => c.LoadsField(deficitField));
            if (deficitIndex < 0 || code.Count(c => c.LoadsField(deficitField)) != 1)
                throw new InvalidOperationException("Expected one native shortage margin");
            bool hasVariation = code.Any(c => c.operand is FieldInfo field && field.DeclaringType == typeof(Good) && field.Name == "priceVariationMult");
            if (hasVariation)
            {
                foreach (string name in new[] { "positivePriceMult", "negativePriceMult" })
                {
                    var marginField = AccessTools.Field(typeof(DebugMarketTracker), name);
                    int margin = code.FindIndex(c => c.LoadsField(marginField));
                    if (margin < 0 || code.Count(c => c.LoadsField(marginField)) != 1 || margin + 6 >= code.Count ||
                        !code[margin + 1].opcode.Name.StartsWith("ldloc") ||
                        !(code[margin + 2].operand is FieldInfo variation) || variation.DeclaringType != typeof(Good) || variation.Name != "priceVariationMult" ||
                        code[margin + 3].opcode != OpCodes.Mul || code[margin + 4].opcode != OpCodes.Ldc_R4 ||
                        !Equals(code[margin + 4].operand, 1.15f) || code[margin + 5].opcode != OpCodes.Mul ||
                        !code[margin + 6].opcode.Name.StartsWith("stloc") ||
                        code.Skip(margin + 1).Take(5).Any(c => Fields.Get<System.Collections.ICollection>(c, "labels").Count != 0 || c.blocks.Count != 0))
                        throw new InvalidOperationException("Native " + name + " does not match the reviewed 0.39 calculation");
                    code.RemoveRange(margin + 1, 5);
                }
                if (code.Any(c => c.operand is FieldInfo field && field.DeclaringType == typeof(Good) && field.Name == "priceVariationMult"))
                    throw new InvalidOperationException("Unrecognized native price variation remains");
            }
            int count = 0, curves = 0;
            for (int i = 0; i < code.Count; i++)
            {
                var c = code[i];
                if (c.LoadsField(AccessTools.Field(typeof(DebugMarketTracker), "goodsAmountSoftCap")))
                {
                    var first = new CodeInstruction(OpCodes.Ldarg_0); first.MoveLabelsFrom(c); first.MoveBlocksFrom(c);
                    yield return first; yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return CodeInstruction.Call(typeof(Economy), nameof(Economy.PricingCap)); count++;
                }
                else if (c.Calls(AccessTools.Method(typeof(Mathf), nameof(Mathf.InverseLerp))))
                {
                    var good = new CodeInstruction(OpCodes.Ldarg_1); good.MoveLabelsFrom(c); good.MoveBlocksFrom(c);
                    yield return good; yield return CodeInstruction.Call(typeof(PriceCurves), nameof(PriceCurves.NativeInverseResponse)); curves++;
                }
                else yield return c;
                if (c.LoadsField(AccessTools.Field(typeof(DebugMarketTracker), "positivePriceMult"))) {
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return CodeInstruction.Call(typeof(PriceCurves), nameof(PriceCurves.SurplusMultiplier));
                }
                if (c.LoadsField(deficitField))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return CodeInstruction.Call(typeof(PriceCurves), nameof(PriceCurves.DeficitMultiplier));
                }
            }
            if (count != 1 || curves != 2) throw new InvalidOperationException("Price curve integration does not match this game version");
        }
    }

    public static class PriceCurves
    {
        private static readonly double[] knots = { 0, .2, .5, .7, 1 };
        private static readonly double[][] values = {
            Anchors(.5, .65, .85), Anchors(.6, .8, 1), null,
            null, null
        };
        private static readonly double[][] slopes = MakeSlopes();
        private static readonly double[] consumerDeficitKnots = { 0, .15, .50, 1 };
        private static readonly double[] consumerDeficitValues = { 0, .30, .50, 1 };
        private static readonly double[] consumerDeficitSlopes = MakeSlopes(consumerDeficitKnots, consumerDeficitValues);
        private static readonly double[] stapleDeficitKnots = { 0, .2, .7, 1 };
        private static readonly double[] stapleDeficitValues = { 0, .15 / .8, .25 / .8, 1 };
        private static readonly double[] stapleDeficitSlopes = MakeSlopes(stapleDeficitKnots, stapleDeficitValues);
        public static bool TryProfile(int good, out PriceProfile profile)
        {
            var row = Content.Good(good);
            profile = row?.Profile ?? PriceProfile.Luxury;
            return row?.Profile != null;
        }
        private static double[] Anchors(double a, double b, double c) =>
            new[] { 0, a / (2.06 + .38 * a), b / (2.06 + .38 * b), c / (2.06 + .38 * c), 1 };
        private static double[][] MakeSlopes()
        {
            var result = new double[5][];
            for (int p = 0; p < 5; p++)
            {
                if (values[p] == null) continue;
                result[p] = MakeSlopes(knots, values[p]);
            }
            result[0][4] = result[1][4] = Math.Min(result[0][4], result[1][4]);
            return result;
        }
        private static double[] MakeSlopes(double[] x, double[] v)
        {
            int last = x.Length - 1;
            var h = new double[last]; var d = new double[last]; var m = new double[x.Length];
            for (int i = 0; i < last; i++) { h[i] = x[i + 1] - x[i]; d[i] = (v[i + 1] - v[i]) / h[i]; }
            for (int i = 1; i < last; i++)
            {
                double w1 = 2 * h[i] + h[i - 1], w2 = h[i] + 2 * h[i - 1];
                m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i]);
            }
            int k = last - 1;
            m[last] = Rules.Clamp(((2 * h[k] + h[k - 1]) * d[k] - h[k] * d[k - 1]) / (h[k] + h[k - 1]), 0, 3 * d[k]);
            return m;
        }
        private static double Interpolate(double y, double[] x, double[] v, double[] m)
        {
            int i = 0;
            while (i < x.Length - 2 && y > x[i + 1]) i++;
            double h = x[i + 1] - x[i], t = (y - x[i]) / h, t2 = t * t, t3 = t2 * t;
            return Rules.Clamp((2 * t3 - 3 * t2 + 1) * v[i] + (t3 - 2 * t2 + t) * h * m[i]
                + (-2 * t3 + 3 * t2) * v[i + 1] + (t3 - t2) * h * m[i + 1], 0, 1);
        }
        public static double Shape(double fraction, PriceProfile profile)
        {
            double y = Rules.Clamp(fraction, 0, 1);
            if (profile == PriceProfile.Industrial) return y;
            if (profile == PriceProfile.Precious || profile == PriceProfile.Luxury)
                return 2 * y - y * y;
            int p = (int)profile;
            if (p < 0 || p >= values.Length) throw new ArgumentOutOfRangeException(nameof(profile));
            return Interpolate(y, knots, values[p], slopes[p]);
        }
        public static double Response(double supply, double cap, int good)
        {
            if (!(cap > 0) || double.IsInfinity(cap) || double.IsNaN(supply) || double.IsInfinity(supply))
                throw new ArgumentOutOfRangeException(nameof(cap), "Pricing requires finite supply and a positive finite cap");
            double y = Rules.Clamp(Math.Abs(supply) / cap, 0, 1);
            if (!TryProfile(good, out var profile)) return 1 - (1 - y) * (1 - y);
            if (supply < 0 && (profile == PriceProfile.Luxury || profile == PriceProfile.Precious)) {
                const double crossing = .15, premium = .30, width = .10, slope = 4;
                if (y <= crossing) return Hermite(y / crossing, 0, premium, 0, slope, crossing) / 1.4;
                if (y < crossing + width) {
                    double u1 = width / (1 - crossing);
                    double end = premium + (1.4 - premium) * (2 * u1 - u1 * u1);
                    double endSlope = 2 * (1.4 - premium) * (1 - u1) / (1 - crossing);
                    return Hermite((y - crossing) / width, premium, end, slope, endSlope, width) / 1.4;
                }
                double u = (y - crossing) / (1 - crossing);
                return (premium + (1.4 - premium) * (2 * u - u * u)) / 1.4;
            }
            if (supply < 0 && profile == PriceProfile.ConsumerGoods) return Interpolate(y, consumerDeficitKnots, consumerDeficitValues, consumerDeficitSlopes);
            if (supply < 0 && profile == PriceProfile.Staple) return Interpolate(y, stapleDeficitKnots, stapleDeficitValues, stapleDeficitSlopes);
            return Shape(y, profile);
        }
        private static double Hermite(double t, double a, double b, double ma, double mb, double h) =>
            (2*t*t*t-3*t*t+1)*a+(t*t*t-2*t*t+t)*h*ma+(-2*t*t*t+3*t*t)*b+(t*t*t-t*t)*h*mb;
        internal static float SurplusMultiplier(float vanilla, int good) {
            if (!TryProfile(good, out var p)) return vanilla;
            return p == PriceProfile.Staple ? .2f : p == PriceProfile.ConsumerGoods ? .25f : p == PriceProfile.Industrial ? .3f : .4f;
        }
        internal static float DeficitMultiplier(float vanilla, int good)
        {
            if (!TryProfile(good, out var profile)) return vanilla;
            switch (profile)
            {
                case PriceProfile.Staple: return .8f;
                case PriceProfile.ConsumerGoods: return 1f;
                case PriceProfile.Industrial: return 1.2f;
                default: return 1.4f;
            }
        }
        internal static float NativeInverseResponse(float cap, float zero, float supply, int good) =>
            (float)Math.Sqrt(1 - Response(supply, Math.Abs(cap), good));
    }

    [HarmonyPatch(typeof(PlayerReputation), "UpdateReputation")] internal static class DiscountPatch
    {
        static void Postfix()
        {
            for (int r = 0; r < PlayerReputation.retailDiscounts.Length && r < PlayerReputation.bulkDiscounts.Length; r++)
            { PlayerReputation.retailDiscounts[r] = .02f * Mathf.Clamp(PlayerReputation.GetRepLevel(r), 0, 10); PlayerReputation.bulkDiscounts[r] = 0; }
        }
    }
    internal static class BulkDiscountPatch
    {
        internal static bool Prefix(Shopkeeper __instance, ShipItem item, ref int __result)
        {
            if (item.sold || !item.IsBulk()) return true;
            
            __result = Mathf.RoundToInt((int)Fields.Call(__instance, "GetBulkBuyPrice", item) * (1 - Reputations.ShopDiscount(__instance)));
            return false;
        }
    }
    [HarmonyPatch(typeof(ShopItemSpawner), "Update")] internal static class RestockPatch
    {
        internal static float Delay(ShopItemSpawner spawner) => spawner.itemPrefab && spawner.itemPrefab.GetComponent<Good>() ? 600 : 120;
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int count = 0;
            foreach (var c in instructions)
            {
                if (c.opcode == OpCodes.Ldc_R4 && (float)c.operand == 120f)
                {
                    var load = new CodeInstruction(OpCodes.Ldarg_0); load.MoveLabelsFrom(c); load.MoveBlocksFrom(c);
                    yield return load; yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RestockPatch), nameof(Delay))); count++;
                }
                else yield return c;
            }
            if (count != 1) throw new InvalidOperationException("Shop restock hook does not match this game version");
        }
    }

    [Serializable] public sealed class FxState
    {
        public int version = 1, day;
        public double[] rates = Content.Rates();
        public double[] basis = Content.Rates();
        public double[] smooth = Content.Rates();
        public double[] cargo = new double[Content.RegionCount], shops = new double[Content.RegionCount], npc = new double[Content.RegionCount];
        public double[] closes = new double[0];
    }
    public struct FxExchange
    {
        public bool Valid;
        public string Error;
        public int Sold, Received;
        public double GrossReceived, Fee, SellRate, BuyRate;
    }
    public static class FxRules
    {
        public const double K = .000002, CargoImpact = K * .10, ShopImpact = CargoImpact * .5,
            NpcImpact = CargoImpact * .05, Recovery = .03;
        public static readonly double Gold = Content.Gold.Rate;
        public static readonly int GoldCurrency = Content.Gold.Currency;
        public static readonly double[] Initial = Content.Rates();
        public static readonly double Alpha = 1 - Math.Pow(2, -1.0 / 10);
        public static bool Positive(double value) => value > 0 && !double.IsInfinity(value) && !double.IsNaN(value) && (float)value > 0 && !float.IsInfinity((float)value);
        public static bool Floats(int currency) => Content.Floating(currency);
        public static double Fee(int reputation) { int level = Math.Max(0, Math.Min(10, reputation)); return level == 10 ? .001 : .05 - .005 * level; }
        public static double BoothFee(int sold, int bought, int reputation, bool chronos = false) => sold == bought ? 0 : chronos ? Fee(reputation) * .5 : sold == GoldCurrency ? 0 : Fee(reputation) * (bought == GoldCurrency ? 2 : 1);
        public static double GoodsFee(int native, int paid, bool buying, int reputation, bool chronos = false) => chronos ? (paid == GoldCurrency ? 0 : .5 * Fee(reputation)) : paid == GoldCurrency ? (buying ? 0 : 2 * Fee(reputation)) : native == paid ? 0 : Fee(reputation);
        public static double Quote(double raw, int paid, double[] smooth) => raw * smooth[paid];
        public static int Coins(double amount, bool buying, double fee)
        {
            double value = fee == 0 ? Math.Round(amount, MidpointRounding.ToEven) : buying ? Math.Ceiling(amount * (1 + fee)) : Math.Floor(amount * (1 - fee));
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || value > int.MaxValue) throw new OverflowException("Price exceeds wallet limit");
            return (int)value;
        }
        public static int CoinsUp(double amount)
        {
            double value = Math.Ceiling(amount - 1e-6);
            if (double.IsNaN(value) || double.IsInfinity(value) || value > int.MaxValue) throw new OverflowException("Price exceeds wallet limit");
            return (int)Math.Max(0, value);
        }
        public static int CoinsUp(double amount, bool buying, double fee) => CoinsUp(amount * (buying ? 1 + fee : 1 - fee));
        public const int CloseDays = 5;
        public static void RecordClose(FxState state)
        {
            var floats = Content.FloatingCurrencies; int n = floats.Length;
            var old = state.closes ?? new double[0];
            int keep = Math.Min(old.Length, (CloseDays - 1) * n);
            var closes = new double[keep + n];
            Array.Copy(old, old.Length - keep, closes, 0, keep);
            for (int k = 0; k < n; k++) closes[keep + k] = state.rates[floats[k]];
            state.closes = closes;
        }
        public static double TableValue(FxState state, int daysAgo, int currency)
        {
            double rate;
            if (daysAgo == 0) rate = state.rates[currency];
            else
            {
                var closes = state.closes ?? new double[0];
                int index = closes.Length - Content.FloatingCurrencies.Length * daysAgo + Content.FloatIndex(currency);
                if (daysAgo > CloseDays || index < 0) return double.NaN;
                rate = closes[index];
            }
            return Significant(1000 * Gold / rate);
        }
        public static int Trend(FxState state, int daysAgo, int currency)
        {
            double now = TableValue(state, daysAgo, currency), before = TableValue(state, daysAgo + 1, currency);
            return double.IsNaN(now) || double.IsNaN(before) || now == before ? 0 : now > before ? 1 : -1;
        }
        private static int Decimals(double value) => value > 0 ? Math.Max(0, 3 - (int)Math.Floor(Math.Log10(value))) : 0;
        public static double Significant(double value) => value > 0 ? Math.Round(value, Decimals(value), MidpointRounding.AwayFromZero) : value;
        public static string TableText(double value) => double.IsNaN(value) ? "-" : value.ToString("F" + Decimals(value), System.Globalization.CultureInfo.InvariantCulture);
        internal static double Queue(FxState s, int currency, double coins, bool buying, TradeSource source)
        {
            if (!Floats(currency) || !(coins > 0)) return 0;
            var queue = source == TradeSource.Shop ? s.shops : source == TradeSource.Npc ? s.npc : s.cargo;
            double coefficient = source == TradeSource.Shop ? ShopImpact : source == TradeSource.Npc ? NpcImpact : CargoImpact;
            double pressure = coins * coefficient, value = queue[currency] + pressure * (buying ? -1 : 1);
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new OverflowException("Currency pressure overflow");
            queue[currency] = value;
            return pressure;
        }
        internal static void QueueSale(FxState s, int currency, double coins, TradeSource source, bool remembered, int purchaseCurrency, double purchasePressure)
        {
            if (!remembered || purchaseCurrency != currency) { Queue(s, currency, coins, false, source); return; }
            if (!Floats(currency) || !(purchasePressure > 0)) return;
            double value = s.cargo[currency] + purchasePressure;
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new OverflowException("Currency pressure overflow");
            s.cargo[currency] = value;
        }
        public static void SettleDay(FxState state)
        {
            RecordClose(state);
            for (int c = 0; c < state.rates.Length; c++)
            {
                if (!Floats(c)) continue;
                double pressure = state.cargo[c] + state.shops[c] + state.npc[c];
                if (Positive(state.rates[c] + pressure)) state.rates[c] += pressure;
                if (Positive(state.basis[c] + pressure)) state.basis[c] += pressure;
                state.rates[c] += Recovery * (Initial[c] - state.rates[c]);
                state.basis[c] += Recovery * (Initial[c] - state.basis[c]);
                state.smooth[c] += Alpha * (state.basis[c] - state.smooth[c]);
            }
            state.rates[GoldCurrency] = state.basis[GoldCurrency] = state.smooth[GoldCurrency] = Gold;
            Array.Clear(state.cargo, 0, state.cargo.Length); Array.Clear(state.shops, 0, state.shops.Length); Array.Clear(state.npc, 0, state.npc.Length);
        }
        private static double Log1P(double x) => Math.Abs(x) < 1e-6 ? x * (1 - x * (.5 - x / 3)) : Math.Log(1 + x);
        private static double ExpM1(double x) => Math.Abs(x) < 1e-6 ? x * (1 + x * (.5 + x / 6)) : Math.Exp(x) - 1;
        public static FxExchange Exchange(double[] rates, int sold, int bought, int amount, bool requestBuy, double fee, double k = K)
        {
            var q = new FxExchange { Error = "Currency runs out!" };
            if (rates == null || rates.Length < Content.RegionCount || !Content.HasCurrency(sold) || !Content.HasCurrency(bought) || sold == bought || amount <= 0 || fee < 0 || fee >= 1) { q.Error = "Choose currencies and an amount"; return q; }
            double a = rates[sold], b = rates[bought];
            if (!Positive(a) || !Positive(b)) return q;
            double x = amount;
            if (requestBuy)
            {
                double y = amount / (1 - fee);
                if (sold == GoldCurrency)
                {
                    if (k * y >= b) return q;
                    x = -a / k * Log1P(-k * y / b);
                }
                else if (bought == GoldCurrency) x = a / k * ExpM1(k * y / b);
                else
                {
                    if (k * y >= b) return q;
                    x = a * y / (b - k * y);
                }
                x = Math.Ceiling(x);
            }
            if (double.IsInfinity(x) || double.IsNaN(x) || x > int.MaxValue) { q.Error = "Amount exceeds wallet limit"; return q; }
            if (requestBuy)
            {
                int hi = (int)x;
                var top = Exchange(rates, sold, bought, hi, false, fee, k);
                if (top.Valid && top.Received < amount && hi < int.MaxValue) top = Exchange(rates, sold, bought, ++hi, false, fee, k);
                if (!top.Valid || top.Received < amount) return top.Valid ? q : top;
                int lo = 1;
                while (lo < hi) {
                    int mid = lo + (hi - lo) / 2;
                    var candidate = Exchange(rates, sold, bought, mid, false, fee, k);
                    if (candidate.Valid && candidate.Received >= amount) hi = mid; else lo = mid + 1;
                }
                return Exchange(rates, sold, bought, lo, false, fee, k);
            }
            double gross, nextA = a, nextB = b;
            if (sold == GoldCurrency) { nextB = b * Math.Exp(-k * x / a); gross = -b / k * ExpM1(-k * x / a); }
            else if (bought == GoldCurrency) { nextA = a + k * x; gross = b / k * Log1P(k * x / a); }
            else { nextA = a + k * x; nextB = b * (a / nextA); gross = b * x / nextA; }
            if (!Positive(nextA) || !Positive(nextB) || bought != GoldCurrency && k * gross >= b) return q;
            double receipt = Math.Floor(gross * (1 - fee));
            if (receipt < 1) { q.Error = "Amount too small"; return q; }
            if (receipt > int.MaxValue) { q.Error = "Amount exceeds wallet limit"; return q; }
            q.Valid = true; q.Error = null; q.Sold = (int)x; q.Received = (int)receipt;
            q.GrossReceived = gross; q.Fee = gross * fee; q.SellRate = nextA; q.BuyRate = nextB;
            return q;
        }
    }

    internal enum TradeSource { Cargo, Shop, Npc }
    internal struct MoneyQuote { internal int Gross, Total; internal double Fee; }
    internal static class Fx
    {
        internal static FxState State => Ensure();
        internal static FxState Ensure()
        {
            if (World.State.fx == null) World.State.fx = new FxState { day = GameState.day };
            return World.State.fx;
        }
        internal static void ResetInitial() { World.State.fx = new FxState { day = GameState.day }; Sync(); }
        internal static void Sync()
        {
            if (!CurrencyMarket.instance) return;
            var s = Ensure();
            var prices = CurrencyMarket.instance.currentPrices;
            for (int i = 0; i < prices.Length && i < s.smooth.Length; i++) if (Content.HasCurrency(i)) prices[i] = (float)s.smooth[i];
        }
        internal static void Validate(FxState s)
        {
            bool valid = s.version == 1 && s.day >= 0 && new[] { s.rates, s.basis, s.smooth, s.cargo, s.shops, s.npc }.All(a => a != null && a.Length >= Content.RegionCount && a.All(v => !double.IsNaN(v) && !double.IsInfinity(v))) &&
                s.rates.All(FxRules.Positive) && s.basis.All(FxRules.Positive) && s.smooth.All(FxRules.Positive) && s.rates[FxRules.GoldCurrency] == FxRules.Gold && s.basis[FxRules.GoldCurrency] == FxRules.Gold && s.smooth[FxRules.GoldCurrency] == FxRules.Gold &&
                s.cargo[FxRules.GoldCurrency] == 0 && s.shops[FxRules.GoldCurrency] == 0 && s.npc[FxRules.GoldCurrency] == 0 &&
                (s.closes == null || s.closes.Length == 0 || Content.FloatingCurrencies.Length > 0 && s.closes.Length % Content.FloatingCurrencies.Length == 0 &&
                    s.closes.Length <= FxRules.CloseDays * Content.FloatingCurrencies.Length && s.closes.All(FxRules.Positive));
            if (!valid) throw new InvalidDataException("Invalid currency state");
        }
        internal static void AdvanceDay(int day)
        {
            if (!World.Ready || World.Loading || World.SaveBlocked || Startup.BlocksGameplay || GameState.currentlyLoading) return;
            var s = Ensure();
            if (day <= s.day) return;
            while (s.day < day) { FxRules.SettleDay(s); s.day++; }
            Sync();
            if (CurrencyExchangeUI.instance && CurrencyExchangeUI.instance.uiActive) CurrencyExchangeUI.instance.RefreshUI();
            if (EconomyUI.instance && EconomyUI.instance.uiActive) EconomyUI.instance.RefreshPage();
        }
        internal static int Currency(IslandMarket m) => Rules.PortCurrency(m.GetPortIndex(), m.GetPortRegion());
        internal static int LocalRegion()
        {
            if (FxBooth.OpeningAccount.HasValue) return FxBooth.OpeningAccount.Value;
            if (CurrencyExchangeUI.instance && CurrencyExchangeUI.instance.uiActive) {
                var booth=CurrencyExchangeUI.instance.GetComponent<FxBooth>(); if(booth)return booth.region;
            }
            if (RegionBlender.instance) {
                var r = Fields.Get<Region>(RegionBlender.instance, "currentTargetRegion");
                if (r) return Rules.PortRegionClamp((int)r.portRegion);
            }
            return Rules.PortRegionClamp(GameState.currentCurrency);
        }
        internal static int Reputation(int region) => Reputations.Level(Rules.AccountClamp(region));
        internal static double FeeAt(double fee, int region) => fee <= 0 ? fee : fee * Math.Max(0, 1 - FleetTraderEntry.Council.Boon(region, Rules.SeatSmuggler) / 100);
        internal static MoneyQuote Quote(double raw, IslandMarket port, int payment, bool buying, double condition = 1, bool atChronos = false)
        {
            var s = Ensure(); int native = Currency(port);
            bool chronos = Reputations.Account(port) == Reputations.Chronos, up = payment == FxRules.GoldCurrency && (chronos || atChronos);
            double value = FxRules.Quote(raw, payment, s.smooth);
            int gross = up ? FxRules.CoinsUp(value) : FxRules.Coins(value, buying, 0);
            if (!buying) gross = up ? FxRules.CoinsUp(gross * condition) : (int)Math.Floor(gross * condition);
            double fee = FeeAt(FxRules.GoodsFee(native, payment, buying, Reputation(Reputations.Account(port)), chronos), Reputations.Account(port));
            return new MoneyQuote { Gross = gross, Total = up ? FxRules.CoinsUp(gross, buying, fee) : FxRules.Coins(gross, buying, fee), Fee = fee };
        }
        internal static double NpcQuote(IslandMarket port, int good, bool buying)
        {
            if (Startup.BlocksGameplay) return 0;
            int currency = Currency(port);
            return Math.Round(FxRules.Quote(buying ? port.GetBuyPrice(good) : port.GetSellPrice(good), currency, State.smooth));
        }
        private static bool Recording => World.Ready && !World.Loading && !World.SaveBlocked && !Startup.BlocksGameplay && !GameState.currentlyLoading;
        internal static double Record(int currency, double coins, bool buying, TradeSource source)
        {
            if (!Recording || currency == FxRules.GoldCurrency || coins <= 0) return 0;
            AdvanceDay(GameState.day);
            return FxRules.Queue(Ensure(), currency, coins, buying, source);
        }
        internal static void RememberPurchase(ShipItem item, int currency, double pressure)
        {
            var record = CargoRecords.Of(item);
            if (record == null) return;
            record.fxCurrency = currency; record.fxPressure = pressure > 0 && FxRules.Floats(currency) ? pressure : 0;
        }
        internal static bool PurchasePressure(ShipItem item, out int currency, out double pressure)
        {
            var record = CargoRecords.Of(item);
            currency = record?.fxCurrency ?? -1; pressure = record?.fxPressure ?? 0;
            return pressure > 0 && FxRules.Floats(currency);
        }
        internal static void RecordSale(int currency, double coins, TradeSource source, bool remembered, int purchaseCurrency, double purchasePressure)
        {
            if (!Recording || currency == FxRules.GoldCurrency) return;
            AdvanceDay(GameState.day);
            FxRules.QueueSale(Ensure(), currency, coins, source, remembered, purchaseCurrency, purchasePressure);
        }
        internal static MoneyQuote BookQuote(EconomyUI ui, int portIndex, int good, bool buying)
        {
            var current = Fields.Get<IslandMarket>(ui, "currentIsland"); var port = World.Market(portIndex);
            int payment = (int)Fields.Get<Currency>(ui, "currentPlayerCurrency");
            int raw = buying ? current.knownPrices[portIndex].buyPrices[good] : current.knownPrices[portIndex].sellPrices[good];
            if (buying && current == port && OfficeEntry.OfficeBook.Active(ui) != 0)
            {
                bool absent = OfficeEntry.OfficeBook.Absent(port, good);
                if (port.HasGood(good) || absent && OfficeEntry.OfficeBook.Offered(good)) raw = OfficeEntry.OfficeBook.BuyRaw(port, good, port.currentSupply[good], absent);
            }
            double condition = 1, part = CouncilTrade.Part(Reputations.Account(port), buying); ShipItem next = null;
            if (!buying && current == port) { var cargo = LoanEntry.Loans.Next(port, good); next = cargo ? cargo.GetComponent<ShipItem>() : null; if (next) condition = WaterEntry.CargoCondition.Factor(next); }
            raw = buying ? CouncilTrade.Raw(raw, part) : CouncilTrade.Sale(port, next, raw, part);
            return Quote(raw, port, payment, buying, condition, current && Rules.HubPort(current.GetPortIndex()));
        }
        internal static bool TryBookQuote(EconomyUI ui, int port, int good, bool buy, out MoneyQuote quote)
        {
            try { quote = BookQuote(ui, port, good, buy); return true; }
            catch (OverflowException) { quote = default; return false; }
        }
    }
    [HarmonyPatch(typeof(CurrencyMarket), "MarketCycle")] internal static class FxDayPatch
    { static bool Prefix() { Fx.AdvanceDay(GameState.day); return false; } }
    [HarmonyPatch(typeof(CurrencyMarket), "GetExchangeFee")] internal static class FxFeePatch
    { static bool Prefix(ref float __result) { int at = Fx.LocalRegion(); __result = (float)Fx.FeeAt(FxRules.Fee(Fx.Reputation(at)), at); return false; } }
    [HarmonyPatch(typeof(CurrencyMarket), "GetExchangeRate")] internal static class FxPairPatch
    {
        static bool Prefix(int sellCurrency, int buyCurrency, bool withConversionFee, ref float __result)
        {
            var r = Fx.State.rates;
            __result = sellCurrency == buyCurrency ? 1 : (float)(r[buyCurrency] / r[sellCurrency] * (withConversionFee ? 1 - Fx.FeeAt(FxRules.BoothFee(sellCurrency,buyCurrency,Fx.Reputation(Fx.LocalRegion()), Fx.LocalRegion() == Reputations.Chronos), Fx.LocalRegion()) : 1));
            return false;
        }
    }
    [HarmonyPatch(typeof(EconomyUI), "GetBuyPrice")] internal static class FxBookBuyQuotePatch
    { static bool Prefix(EconomyUI __instance, int portIndex, int goodIndex, ref int __result) { __result = Fx.TryBookQuote(__instance,portIndex,goodIndex,true,out var q) ? q.Total : int.MaxValue; return false; } }
    [HarmonyPatch(typeof(EconomyUI), "GetSellPrice")] internal static class FxBookSellQuotePatch
    { static bool Prefix(EconomyUI __instance, int portIndex, int goodIndex, ref int __result) { __result = Fx.TryBookQuote(__instance,portIndex,goodIndex,false,out var q) ? q.Total : int.MaxValue; return false; } }
    [HarmonyPatch(typeof(EconomyUI), "GetBuyPriceString")] internal static class FxBookBuyLabelPatch
    { static bool Prefix(EconomyUI __instance, int portIndex, int goodIndex, ref string __result) { if(Fx.TryBookQuote(__instance,portIndex,goodIndex,true,out _))return true; __result="Unavailable";return false; } }
    [HarmonyPatch(typeof(EconomyUI), "GetSellPriceString")] internal static class FxBookSellLabelPatch
    { static bool Prefix(EconomyUI __instance, int portIndex, int goodIndex, ref string __result) { if(Fx.TryBookQuote(__instance,portIndex,goodIndex,false,out _))return true; __result="Unavailable";return false; } }
    [HarmonyPatch] internal static class FxBookProfitLabelPatch
    {
        static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(EconomyUI),"GetProfitString");
            var percentage=AccessTools.Method(typeof(EconomyUI),"GetProfitPecentString");
            if(percentage!=null)yield return percentage;
        }
        static bool Prefix(EconomyUI __instance, int portIndex, int goodIndex, ref string __result) { var m=Fields.Get<IslandMarket>(__instance,"currentIsland"); if(Fx.TryBookQuote(__instance,m.GetPortIndex(),goodIndex,true,out _)&&Fx.TryBookQuote(__instance,portIndex,goodIndex,false,out _))return true; __result="-";return false; }
    }
    internal static class FxChronosBookPatch
    {
        internal static void Postfix(EconomyUI __instance)
        {
            var m=Fields.Get<IslandMarket>(__instance,"currentIsland");
            int currency=m?Rules.BookCurrency(m.GetPortIndex()):-1;
            if(currency>=0) { Fields.Set(__instance,"currentPlayerCurrency",(Currency)currency); Fields.Call(__instance,"RefreshCurrencyButtons"); __instance.RefreshPage(); }
        }
    }

    internal static class FxBoothLocationPatch
    {
        internal static void Prefix(CurrencyExchangeUIButton __instance, out int? __state)
        {
            __state=FxBooth.OpeningAccount;
            if(Convert.ToInt32(Fields.Find(typeof(CurrencyExchangeUIButton),"function").GetValue(__instance))==6)
                FxBooth.OpeningAccount=Reputations.Location(__instance,Fx.LocalRegion());
        }
        internal static void Finalizer(int? __state){FxBooth.OpeningAccount=__state;}
    }
    public sealed class FxBooth : MonoBehaviour
    {
        private CurrencyExchangeUI ui;
        internal bool requestBuy;
        internal int requested, region;
        private FxExchange quote;
        private double lastA, lastB, lastFee;
        internal static FxBooth For(CurrencyExchangeUI ui)
        { var b=ui.GetComponent<FxBooth>(); if(!b){b=ui.gameObject.AddComponent<FxBooth>(); b.ui=ui;} return b; }
        internal static int? OpeningAccount;
        internal int office;
        internal void Open() { region=OpeningAccount ?? Fx.LocalRegion(); office=OfficeEntry.OfficeBox.HouseOf(OfficeEntry.OfficeBox.Opening); requested=0; requestBuy=false; Refresh(); }
        private double Fee(int a,int b) => office!=0 ? 0 : Fx.FeeAt(FxRules.BoothFee(a,b,Fx.Reputation(region),region==Reputations.Chronos),region);
        private double[] Rates => office!=0 ? Fx.State.smooth : Fx.State.rates;
        internal void Change(int change,bool buy)
        {
            long before=buy ? Fields.Get<int>(ui,"currentBuyAmount") : Fields.Get<int>(ui,"currentSellAmount");
            requested=(int)Math.Max(0,Math.Min(int.MaxValue,before+change)); requestBuy=buy; Refresh();
        }
        private FxExchange Calculate()
        {
            int a=Fields.Get<int>(ui,"currentSellCurrency"),b=Fields.Get<int>(ui,"currentBuyCurrency");
            lastA=Rates[a]; lastB=Rates[b]; lastFee=Fee(a,b);
            if(office!=0)return Rules.FlatExchange(Fx.State.smooth,Fx.State.rates,a,b,requested,requestBuy);
            return FxRules.Exchange(Fx.State.rates,a,b,requested,requestBuy,lastFee);
        }
        internal void Refresh()
        {
            quote=Calculate();
#pragma warning disable SW058
            Fields.Set(ui,"currentSellAmount",quote.Valid?quote.Sold:requestBuy?0:requested);
            Fields.Set(ui,"currentBuyAmount",quote.Valid?quote.Received:requestBuy?requested:0);
            Fields.Set(ui,"currentExchangeRate",quote.Valid?(float)((double)quote.Received/quote.Sold):0f);
#pragma warning restore SW058
            Fields.Call(ui,"UpdateTexts");
            FxRateTable.For(ui).Refresh(Fx.State);
        }
        internal void Text()
        {
            var label=Fields.Get<TextMesh>(ui,"textPricePanel"); if(!label)return;
            if(office!=0&&quote.Valid){label.text="Average rate\n"+((double)quote.Received/quote.Sold).ToString("0.######")+"\nOffice: daily rate\nno fee";return;}
            label.text=quote.Valid ? "Average rate\n"+((double)quote.Received/quote.Sold).ToString("0.######")+"\nFX fee "+(lastFee*100).ToString("0.##")+"%\n"+quote.Fee.ToString("0.##")+" "+PlayerGold.GetCurrencyName(Fields.Get<int>(ui,"currentBuyCurrency"),true) : requested>0 ? quote.Error : "Choose amount";
        }
        private void Update()
        {
            if(!ui || !ui.uiActive)return;
            int a=Currencies.Sell(ui),b=Currencies.Buy(ui);
            if(lastA!=Rates[a]||lastB!=Rates[b]||lastFee!=Fee(a,b))Refresh();
        }
        private static class Currencies
        {
            internal static readonly AccessTools.FieldRef<CurrencyExchangeUI,int> Sell=AccessTools.FieldRefAccess<CurrencyExchangeUI,int>("currentSellCurrency"),
                Buy=AccessTools.FieldRefAccess<CurrencyExchangeUI,int>("currentBuyCurrency");
            static Currencies() { }
        }
        internal void Confirm()
        {
            if(!World.Ready||World.SaveBlocked||Startup.BlocksGameplay)return;
            var old=quote;
            Fx.AdvanceDay(GameState.day);
            var current=Calculate();
            if(!current.Valid){ Refresh(); Notice.Show(current.Error); return; }
            if(!old.Valid || old.Sold!=current.Sold || old.Received!=current.Received || old.Fee!=current.Fee) { Refresh(); Notice.Show("Exchange quote updated. Check the amounts and confirm again."); return; }
            int a=Fields.Get<int>(ui,"currentSellCurrency"),b=Fields.Get<int>(ui,"currentBuyCurrency");
            if(PlayerGold.currency[a]<current.Sold){Notice.Show("Not enough money");return;}
            if((long)PlayerGold.currency[b]+current.Received>int.MaxValue){Notice.Show("Amount exceeds wallet limit");return;}
            PlayerGold.currency[a]-=current.Sold;PlayerGold.currency[b]+=current.Received;
            Fx.State.rates[a]=current.SellRate;Fx.State.rates[b]=current.BuyRate;Fx.Sync();
            if(DayLogs.instance){DayLogs.instance.dayLogs[a].LogTransaction(-current.Sold,TransactionCategory.currencyExchange);DayLogs.instance.dayLogs[b].LogTransaction(current.Received,TransactionCategory.currencyExchange);}
            if(UISoundPlayer.instance)UISoundPlayer.instance.PlayGoldSound();
            requested=0;Refresh();
        }
    }
    internal static class FxBoothOpenPatch {internal static void Postfix(CurrencyExchangeUI __instance)=>FxBooth.For(__instance).Open();}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"ChangeBuyAmount")] internal static class FxBoothBuyPatch {static bool Prefix(CurrencyExchangeUI __instance,int change){FxBooth.For(__instance).Change(change,true);return false;}}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"ChangeSellAmount")] internal static class FxBoothSellPatch {static bool Prefix(CurrencyExchangeUI __instance,int change){FxBooth.For(__instance).Change(change,false);return false;}}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"RecalculateBuyAmount")] internal static class FxBoothRebuyPatch {static bool Prefix(CurrencyExchangeUI __instance){FxBooth.For(__instance).Refresh();return false;}}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"RecalculateSellAmount")] internal static class FxBoothResellPatch {static bool Prefix(CurrencyExchangeUI __instance){FxBooth.For(__instance).Refresh();return false;}}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"RefreshUI")] internal static class FxBoothRefreshPatch {static bool Prefix(CurrencyExchangeUI __instance){FxBooth.For(__instance).Refresh();return false;}}
    internal static class FxBoothTextPatch {internal static void Postfix(CurrencyExchangeUI __instance)=>FxBooth.For(__instance).Text();}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"ConfirmExchange")] internal static class FxBoothConfirmPatch {static bool Prefix(CurrencyExchangeUI __instance){FxBooth.For(__instance).Confirm();return false;}}
    [HarmonyPatch(typeof(CurrencyExchangeUI),"ResetExchange")] internal static class FxBoothResetPatch {static void Postfix(CurrencyExchangeUI __instance){var booth=FxBooth.For(__instance);booth.requested=0;booth.Refresh();}}

    [DefaultExecutionOrder(1000)]
    public sealed class FxQuantityButton : MonoBehaviour
    {
        private CurrencyExchangeUIButton button;
        private TextMesh label;
        private string original;
        private int step, shown;
        internal static bool ShiftHeld() => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        internal static bool IsAmountButton(CurrencyExchangeUIButton button)
        {
            string function = Fields.Get<object>(button,"function").ToString();
            return function == "changeBuyAmount" || function == "changeSellAmount";
        }
        internal static int Change(CurrencyExchangeUIButton button) => checked(Fields.Get<int>(button,"index") * (ShiftHeld() && ButtonHover.IsOver(button) ? 1000 : 1));
        internal static void Attach(CurrencyExchangeUI ui)
        {
            var rows=ui.GetComponentsInChildren<TextMesh>(true)
                .Where(t=>t.text.Contains("-100")&&t.text.Contains("+100")).ToArray();
            foreach(var b in ui.GetComponentsInChildren<CurrencyExchangeUIButton>(true))
                if(IsAmountButton(b) && !b.GetComponent<FxQuantityButton>()){
                    var plate=b.GetComponent<MeshRenderer>();
                    var row=rows.OrderBy(t=>(t.GetComponent<Renderer>().bounds.center-plate.bounds.center).sqrMagnitude).FirstOrDefault();
                    if(!row)continue;
                    var v=b.gameObject.AddComponent<FxQuantityButton>();v.button=b;
                    int step=Fields.Get<int>(b,"index");string text=(step>0?"+":"")+step;v.step=step;
                    v.label=Instantiate(row,row.transform.parent);v.label.name="Exchange amount "+text;
                    v.label.GetComponent<Renderer>().enabled=true;
                    var p=row.transform.InverseTransformPoint(plate.bounds.center);p.z=0;
                    v.label.transform.position=row.transform.TransformPoint(p);
                    v.label.anchor=TextAnchor.MiddleCenter;v.label.alignment=TextAlignment.Center;
                    v.label.text=v.original=text;
                    var fit=v.label.gameObject.AddComponent<LoanTextFit>();fit.originalScale=v.label.transform.localScale;
                    fit.maxWidth=BookUI.InFrameBounds(plate,v.label.transform.parent).size.x*.9f;
                }
            foreach(var row in rows)row.GetComponent<Renderer>().enabled=false;
        }
        internal void Refresh()
        {
            if(!label)return;
            if(ShiftHeld() && ButtonHover.IsOver(button)){int change=checked(step*1000);if(change!=shown){shown=change;label.text=(change>0?"+":"")+change.ToString();}}
            else if(shown!=0){shown=0;label.text=original;}
        }
        private void LateUpdate() => Refresh();
        private void OnDisable(){shown=0;if(label)label.text=original;}
    }
    internal static class FxQuantityOpenPatch
    {internal static void Postfix(CurrencyExchangeUI __instance)=>FxQuantityButton.Attach(__instance);}
    internal static class FxQuantityClickPatch
    {
        internal static bool Prefix(CurrencyExchangeUIButton __instance)
        {
            if(!FxQuantityButton.IsAmountButton(__instance))return true;
            if(__instance.unclickable || !CurrencyExchangeUI.instance.uiActive)return false;
            int change=FxQuantityButton.Change(__instance);
            bool buy=Fields.Get<object>(__instance,"function").ToString()=="changeBuyAmount";
            FxBooth.For(CurrencyExchangeUI.instance).Change(change,buy);return false;
        }
    }

    internal sealed class FxRateTable : MonoBehaviour
    {
        private const float BoardCentre = -.021f, ScrollShift = .0306f, ScrollWiden = 1.34f, ScrollLength = .75f, TextOffset = .03f, TextDown = .045f;
        private static readonly float[] ColumnRight = { -3, 16.5f, 36 };
        private const float LabelLeft = -36, TitleY = 28, SubtitleY = 20.5f, HeaderY = 13, FirstRowY = 4.5f, RowStep = 7.4f, LegendStep = 5.6f;
        private static readonly string[] Days = { "Today", "Yesterday", "2 days ago", "3 days ago", "4 days ago" };
        private static readonly Color Stronger = new Color(.13f, .52f, .2f), Weaker = new Color(.72f, .1f, .08f), Rule = new Color(.35f, .22f, .16f);
        private static Material marks;
        private static bool warned;
        private readonly TextMesh[,] cells = new TextMesh[5, 3];
        private readonly GameObject[,] ups = new GameObject[5, 3], downs = new GameObject[5, 3];
        private GameObject table;
        private string shown;
        internal GameObject Table => table;
        internal static FxRateTable For(CurrencyExchangeUI ui)
        {
            var t = ui.GetComponent<FxRateTable>();
            if (!t) { t = ui.gameObject.AddComponent<FxRateTable>(); t.Build(ui.transform); }
            return t;
        }
        internal void Refresh(FxState state)
        {
            if (!table) return;
            var values = new double[5, 3];
            for (int d = 0; d < 5; d++) for (int c = 0; c < 3; c++) values[d, c] = FxRules.TableValue(state, d, c);
            string key = string.Join(",", values.Cast<double>());
            if (key == shown) return;
            shown = key;
            for (int d = 0; d < 5; d++)
                for (int c = 0; c < 3; c++)
                {
                    cells[d, c].text = FxRules.TableText(values[d, c]);
                    int trend = FxRules.Trend(state, d, c);
                    if (ups[d, c]) ups[d, c].SetActive(trend > 0);
                    if (downs[d, c]) downs[d, c].SetActive(trend < 0);
                }
        }
        private void Build(Transform root)
        {
            var textSource = root.Find("text price info");
            var scrollSource = root.Find("panel  top (SELL)/bg (1)");
            if (!textSource || !textSource.GetComponent<TextMesh>() || !scrollSource || !scrollSource.GetComponent<MeshFilter>()?.sharedMesh)
            {
                if (!warned) Plugin.Log?.LogWarning("Exchange booth layout not recognised; the five-day rate table is not shown.");
                warned = true; return;
            }
            if (!marks)
            {
                var font = textSource.GetComponent<MeshRenderer>() ? textSource.GetComponent<MeshRenderer>().sharedMaterial : null;
                var shader = font ? font.shader : Shader.Find("GUI/Text Shader") ?? Shader.Find("Sprites/Default");
                if (shader) marks = new Material(shader) { color = Color.white, mainTexture = Texture2D.whiteTexture, name = "EconomyOverhaul rate marks", renderQueue = font ? font.renderQueue : 3000 };
            }
            table = new GameObject("EconomyOverhaul rate table") { layer = root.gameObject.layer };
            table.transform.SetParent(root, false);
            var frame = new GameObject("text") { layer = table.layer }.transform;
            frame.SetParent(table.transform, false); frame.localScale = textSource.localScale;
            Mirror(root, frame, textSource, TextOffset, false);
            frame.localPosition += new Vector3(0, 0, TextDown);
            TextMesh Text(string text, float x, float y, float size, TextAnchor anchor)
            {
                var o = Instantiate(textSource.gameObject, frame, false); o.name = text;
                o.transform.localPosition = new Vector3(x, y, 0); o.transform.localRotation = Quaternion.identity; o.transform.localScale = Vector3.one;
                var m = o.GetComponent<TextMesh>(); m.text = text; m.characterSize = size; m.anchor = anchor; m.lineSpacing = 1; m.color = Color.black;
                m.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : anchor == TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Center;
                return m;
            }
            GameObject Shape(Vector3[] v, Color colour)
            {
                if (!marks) return null;
                var o = new GameObject("mark") { layer = table.layer }; o.transform.SetParent(frame, false);
                var triangles = new List<int>();
                for (int i = 1; i + 1 < v.Length; i++) triangles.AddRange(new[] { 0, i, i + 1, 0, i + 1, i });
                var mesh = new Mesh { vertices = v, colors = v.Select(_ => colour).ToArray(), uv = new Vector2[v.Length], triangles = triangles.ToArray() };
                mesh.RecalculateBounds();
                o.AddComponent<MeshFilter>().sharedMesh = mesh; o.AddComponent<MeshRenderer>().sharedMaterial = marks;
                return o;
            }
            GameObject Arrow(float x, float y, bool up)
            {
                float w = 3.4f, h = 2.3f, s = up ? 1 : -1;
                return Shape(new[] { new Vector3(x - w / 2, y - s * h / 2, -.2f), new Vector3(x + w / 2, y - s * h / 2, -.2f), new Vector3(x, y + s * h / 2, -.2f) }, up ? Stronger : Weaker);
            }
            float right = ColumnRight[2] + 5;
            void Line(float y) => Shape(new[] { new Vector3(LabelLeft, y - .15f, -.1f), new Vector3(right, y - .15f, -.1f), new Vector3(right, y + .15f, -.1f), new Vector3(LabelLeft, y + .15f, -.1f) }, Rule);
            float mid = (LabelLeft + right) / 2;
            Text("Gold Lion rates", mid, TitleY, .95f, TextAnchor.MiddleCenter);
            Text("Gold Lions for 1000 coins", mid, SubtitleY, .62f, TextAnchor.MiddleCenter);
            string[] names = { "Lions", "Dragons", "Crowns" };
            for (int c = 0; c < 3; c++) Text(names[c], ColumnRight[c] - 5.5f, HeaderY, .64f, TextAnchor.MiddleCenter);
            Line(HeaderY - 3.6f);
            for (int r = 0; r < 5; r++)
            {
                int daysAgo = 4 - r;
                float y = FirstRowY - RowStep * r - (daysAgo == 0 ? 1.2f : 0);
                if (daysAgo == 0) Line(y + RowStep / 2 + .3f);
                Text(Days[daysAgo], LabelLeft, y, .58f, TextAnchor.MiddleLeft);
                for (int c = 0; c < 3; c++)
                {
                    cells[daysAgo, c] = Text("-", ColumnRight[c], y, .68f, TextAnchor.MiddleRight);
                    ups[daysAgo, c] = Arrow(ColumnRight[c] + 3.2f, y + .2f, true);
                    downs[daysAgo, c] = Arrow(ColumnRight[c] + 3.2f, y + .2f, false);
                }
            }
            float legend = FirstRowY - RowStep * 5 - 2.6f;
            Arrow(LabelLeft + 2, legend, true); Text("stronger than the day before", LabelLeft + 5, legend, .58f, TextAnchor.MiddleLeft);
            Arrow(LabelLeft + 2, legend - LegendStep, false); Text("weaker than the day before", LabelLeft + 5, legend - LegendStep, .58f, TextAnchor.MiddleLeft);
            var scroll = Instantiate(scrollSource.gameObject, table.transform, false); scroll.name = "scroll";
            foreach (var c in scroll.GetComponentsInChildren<Collider>(true)) Destroy(c);
            Mirror(root, scroll.transform, scrollSource, ScrollShift, true);
            BoothPose(root, scrollSource, out _, out _, out var scrollScale);
            scroll.transform.localScale = Vector3.Scale(scrollScale, new Vector3(1, ScrollLength, ScrollWiden));
            float centre = InTable(frame, new Vector3(0, (TitleY + 3.3f + legend - LegendStep - 2) / 2, 0)).z;
            var shape = scroll.GetComponent<MeshFilter>().sharedMesh;
            scroll.transform.localPosition += new Vector3(0, 0, centre - InTable(scroll.transform, shape.bounds.center).z);
        }
        private static void BoothPose(Transform root, Transform source, out Vector3 position, out Quaternion rotation, out Vector3 scale)
        {
            position = source.localPosition; rotation = source.localRotation; scale = source.localScale;
            for (var p = source.parent; p && p != root; p = p.parent)
            {
                position = p.localPosition + p.localRotation * Vector3.Scale(p.localScale, position);
                rotation = p.localRotation * rotation; scale = Vector3.Scale(p.localScale, scale);
            }
        }
        private static Vector3 InTable(Transform t, Vector3 point) => t.localPosition + t.localRotation * Vector3.Scale(t.localScale, point);
        private static void Mirror(Transform root, Transform target, Transform source, float outward, bool flip)
        {
            BoothPose(root, source, out var p, out var q, out _);
            target.localPosition = new Vector3(2 * BoardCentre - p.x + outward, p.y, p.z);
            target.localRotation = new Quaternion(q.x, -q.y, -q.z, q.w) * (flip ? Quaternion.Euler(0, 180, 0) : Quaternion.identity);
        }
    }

    internal static class CouncilTrade
    {
        internal static double Step(int region) => Math.Max(.1, 1 - FleetTraderEntry.Council.Boon(region, Rules.SeatMerchant) / 100);
        internal static void Moved(IslandMarket m, int g, bool bought, double step) { if (step != 1 && g > 0) m.currentSupply[g] += (float)(bought ? 1 - step : step - 1); }
        internal static double Part(int region, bool buying)
        {
            int post = buying ? Rules.PostTreasurer : Rules.PostChancellor; double s = FleetTraderEntry.Council.Bonus(region, post);
            return s == 0 ? 1 : 1 + (buying ? -s : s) * Rules.CouncilFull[post] / 100;
        }
        internal static int Raw(int raw, double part) => part == 1 ? raw : Math.Max(0, (int)Math.Round(raw * part));
        internal static int Sale(IslandMarket m, ShipItem item, int market, double part, double rate = 1)
        {
            int offer = Raw(market, part); var r = item ? CargoRecords.Of(item) : null;
            if (r == null || !m || r.paidPort != m.GetPortIndex() + 1 || !Rules.RegionIndex(r.paidCurrency)) return offer;
            double paid = r.paid / LoanEntry.Loans.Rate(r.paidCurrency) + (r.principal > 0 ? r.principal / LoanEntry.Loans.Rate(LoanEntry.Loans.Currency(r)) : 0);
            return Rules.ResaleRaw(offer, market, paid * rate, r.paidCut);
        }
        internal static void Bought(ShipItem item, int coins, int currency, IslandMarket m, int raw, int market)
        {
            var r = CargoRecords.Of(item); if (r == null) return;
            r.paid = coins; r.paidCurrency = currency; r.paidPort = m.GetPortIndex() + 1; r.paidCut = market > 0 && raw < market ? (float)(raw / (double)market) : 0f;
        }
    }

    internal static class FxShops
    {
        internal static IslandMarket Market(Shopkeeper shop)
        { var economy=Fields.Get<IslandEconomy>(shop,"economy");return economy?economy.GetComponent<IslandMarket>():null; }
        internal static MoneyQuote Quote(Shopkeeper shop,ShipItem item)
        {
            var m=Market(shop);
            if(!item.sold&&(WoodEntry.WoodPlanks.IsBundle(item)||WoodEntry.WoodPallets.IsPallet(item)))return WoodPrices.Quote(m,WoodEntry.WoodPallets.IsPallet(item));
            int raw=(int)Fields.Call(shop,"GetPrice",item);
            if(item.sold)raw=item.GetComponent<Good>()?CouncilTrade.Sale(m,item,raw,CouncilTrade.Part(Reputations.Account(m),false)):Rules.ShopHeld(raw,Reputations.ShopDiscount(shop),Mult(shop,item),PayRate(item));
            return Fx.Quote(raw,m,Fx.Currency(m),!item.sold,item.sold?WaterEntry.CargoCondition.Factor(item):1);
        }
        private static void Step(IslandMarket m,int g,bool bought){double step=CouncilTrade.Step(Reputations.Account(m));if(step==1)return;CouncilTrade.Moved(m,g,bought,step);Economy.Refresh(m);}
        internal static double PayRate(ShipItem item) => item.GetComponent<ShipItemCrate>()||item.GetComponent<ShipItemSalt>()||item.GetComponent<ShipItemOakum>()||item.IsBulk()?.8:item.GetComponent<CookableFood>()?.5/.75:.5;
        private static double Mult(Shopkeeper shop,ShipItem item)
        {
            var area=Fields.Get<ShopArea>(shop,"shop");var save=item.GetComponent<SaveablePrefab>();if(!area||!save||area.itemsForSale==null)return 1;
            for(int i=0;i<area.itemsForSale.Count;i++){var other=area.itemsForSale[i];if(!other||other.sold)continue;var its=other.GetComponent<SaveablePrefab>();var spawner=other.transform.parent?other.transform.parent.GetComponent<ShopItemSpawner>():null;if(its&&spawner&&its.prefabIndex==save.prefabIndex)return spawner.priceMult;}
            return 1;
        }
        internal static bool TryQuote(Shopkeeper shop, ShipItem item, out MoneyQuote quote)
        { try { quote=Quote(shop,item);return true; } catch(OverflowException) { quote=default;return false; } }
        internal static bool LeaveToGame(Shopkeeper shop,ShipItem item)=>World.Ready&&!World.SaveBlocked&&!Startup.BlocksGameplay&&item&&!item.GetComponent<Good>()&&!Market(shop);
        internal static void Trade(Shopkeeper shop,ShipItem item,bool playerBuy)
        {
            if(!World.Ready||World.SaveBlocked||Startup.BlocksGameplay||!item||item.sold==playerBuy)return;
            Fx.AdvanceDay(GameState.day);
            var m=Market(shop);if(!m)return;int currency=Fx.Currency(m);
            if(!playerBuy&&FleetTraderEntry.Council.SaleBanned(Reputations.Account(m))){Notice.Show(FleetTraderEntry.Council.SaleBan(Reputations.Account(m)));return;}
            var inventory=item.GetComponent<CrateInventory>();
            if(!playerBuy&&inventory&&inventory.containedItems.Count>0){Notice.Show("Cannot sell with items inside");return;}
            MoneyQuote quote;
            try{quote=Quote(shop,item);}catch(OverflowException){Notice.Show("Price exceeds wallet limit");return;}
            int price=quote.Total;
            if(playerBuy&&PlayerGold.currency[currency]<price){Notice.Show("Not enough money");return;}
            if(!playerBuy){
                var c=LoanEntry.Loans.Find(item);int net=price;
                if(c!=null){var settlement=Rules.Settle((double)c.principal+c.interest,price,LoanEntry.Loans.Rate(LoanEntry.Loans.Currency(c)),LoanEntry.Loans.Rate(currency));net=settlement.Payout;
                    if((long)PlayerGold.currency[LoanEntry.Loans.Currency(c)]-settlement.Shortfall<int.MinValue){Notice.Show("Wallet limit exceeded");return;}}
                if((long)PlayerGold.currency[currency]+net>int.MaxValue){Notice.Show("Wallet limit exceeded");return;}
                price=LoanEntry.Loans.SettleSale(item,price,currency,m);
            }
            var good=item.GetComponent<Good>();int g=good?PrefabsDirectory.ItemToGoodIndex(item.GetComponent<SaveablePrefab>().prefabIndex):-1;
            int purchaseCurrency=-1;double purchasePressure=0;
            bool remembered=!playerBuy&&Fx.PurchasePressure(item,out purchaseCurrency,out purchasePressure);
            if(playerBuy){(Fields.Get<ShopArea>(item,"shopArea")??Fields.Get<ShopArea>(shop,"shop")).itemsForSale.Remove(item);bool bundle=WoodEntry.WoodPlanks.IsBundle(item),pallet=WoodEntry.WoodPallets.IsPallet(item);item.Sell();PlayerGold.currency[currency]-=price;if(g>0&&WaterEntry.CargoCondition.Track(item)!=null)CouncilTrade.Bought(item,price,currency,m,price,Fx.Quote(m.GetBuyPrice(g),m,currency,true).Total);if(g>0){m.PurchaseGood(g);Step(m,g,true);}if(bundle||pallet)WoodPrices.Sold(m,pallet);}
            else{if(g>0){m.SellGood(g);Step(m,g,false);}PlayerGold.currency[currency]+=price;item.DestroyItem();}
            if(playerBuy)Fx.Record(currency,quote.Gross,true,TradeSource.Shop);
            else Fx.RecordSale(currency,quote.Gross,TradeSource.Shop,remembered,purchaseCurrency,purchasePressure);
            if(BuyItemUI.instance){BuyItemUI.instance.DeactivateUI();if(playerBuy)BuyItemUI.instance.recentlyBoughtItem=item;}
            if(DayLogs.instance)DayLogs.instance.dayLogs[currency].LogTransaction(playerBuy?-price:price,item);
            if(MoneyNotification.instance)MoneyNotification.instance.PlayNotif(playerBuy?-price:price,currency);
            if(UISoundPlayer.instance)UISoundPlayer.instance.PlayGoldSound();
        }
    }
    [HarmonyPatch(typeof(Shopkeeper),"GetLocalPrice")] internal static class FxShopQuotePatch
    {static bool Prefix(Shopkeeper __instance,ShipItem item,ref int __result){if(!FxShops.Market(__instance))return true;__result=FxShops.TryQuote(__instance,item,out var q)?q.Total:int.MaxValue;return false;}}
    [HarmonyPatch(typeof(Shopkeeper),"GetLocalPriceString")] internal static class FxShopLabelPatch
    {static bool Prefix(Shopkeeper __instance,ShipItem item,ref string __result){var m=FxShops.Market(__instance);if(!m)return true;__result=FxShops.TryQuote(__instance,item,out var q)?q.Total.ToString()+" "+PlayerGold.GetCurrencyName(Fx.Currency(m)):"Unavailable";return false;}}
    [HarmonyPatch(typeof(Shopkeeper),"TryToSellItem")] internal static class FxShopPurchasePatch
    {static bool Prefix(Shopkeeper __instance,ShipItem item){if(FxShops.LeaveToGame(__instance,item))return true;FxShops.Trade(__instance,item,true);return false;}}
    [HarmonyPatch(typeof(Shopkeeper),"TryToBuyItem")] internal static class FxShopSalePatch
    {static bool Prefix(Shopkeeper __instance,ShipItem item){if(FxShops.LeaveToGame(__instance,item))return true;FxShops.Trade(__instance,item,false);return false;}}

    [HarmonyPatch(typeof(BuyItemUI), "Update")] internal static class ActiveShopQuotePatch
    {
        private static float timer;
        static void Postfix(BuyItemUI __instance)
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0) return;
            timer = .15f;
            if (!__instance || !__instance.menu || !__instance.menu.activeInHierarchy || !__instance.activeItem) return;
            var shopkeeper = Fields.Get<Shopkeeper>(__instance, "activeShopkeeper");
            if (!shopkeeper || !__instance.buttonText || !FxShops.Market(shopkeeper)) return;
            string action = Fields.Get<bool>(__instance,"playerIsSelling") ? "Sell" : "Buy";
            string current = FxShops.TryQuote(shopkeeper,__instance.activeItem,out var quote) ? action+" (" + quote.Total + ")" : action+" unavailable";
            if (__instance.buttonText.text != current) __instance.buttonText.text = current;
        }
    }

    internal enum TradeAction { Buy, Loan, Sell }
    internal sealed class TradeUnit
    {
        internal Good Cargo;
        internal MoneyQuote Quote;
        internal int Raw, Market, Principal, Interest, Payout, Shortfall, DebtCurrency;
    }
    internal sealed class TradeBatch
    {
        internal TradeAction Action;
        internal IslandMarket Market;
        internal int Good, Currency, Count, Region;
        internal string Error;
        internal CargoCarrier Carrier;
        internal int CartCurrency, CartUnitFee;
        internal int Office; internal bool Absent;
        internal double Bonus, Step = 1; internal int Resold;
        internal long SaleCartFee, StorageFee;
        internal long CartFee => Action == TradeAction.Sell ? SaleCartFee : (long)CartUnitFee * Count;
        internal long CartCharge => CartFee + StorageFee;
        internal List<TradeUnit> Units = new List<TradeUnit>();
        internal bool Valid => Error == null && Units.Count == Count;
        internal long Total => Units.Sum(u => (long)u.Quote.Total);
        internal long Gross => Units.Sum(u => (long)u.Quote.Gross);
        internal long Payout => Units.Sum(u => (long)u.Payout);
        internal long NetPayout => Payout - (Carrier && CartCurrency == Currency ? CartCharge : 0);
        internal string Breakdown()
        {
            if(!Valid)return Error ?? "Cargo unavailable";
            string coin=PlayerGold.GetCurrencyName(Currency);
            if(Action==TradeAction.Sell) {
                string text="Sale value: "+Gross.ToString("N0")+" "+coin+(Bonus!=0?"\n"+Rules.CouncilNote(Rules.PostChancellor,Bonus):"")+(Resold>0?"\nBought here: "+Resold+" sold less the discount they were bought with":"")+"\nFX fee: "+(Gross-Total).ToString("N0")+"\nLoan repayment: "+(Total-Payout).ToString("N0");
                foreach(var group in Units.Where(u=>u.Shortfall>0).GroupBy(u=>u.DebtCurrency))text+="\nAdditional debit: "+group.Sum(u=>(long)u.Shortfall).ToString("N0")+" "+PlayerGold.GetCurrencyName(group.Key);
                if(Carrier) {
                    string cartCoin=PlayerGold.GetCurrencyName(CartCurrency);
                    text+="\nCart selling (20x): "+CartFee.ToString("N0")+" "+cartCoin+"\nStorage: "+StorageFee.ToString("N0")+" "+cartCoin;
                    text+="\nCart cash required upfront: "+CartCharge.ToString("N0")+" "+cartCoin;
                }
                text+="\nReceive: "+NetPayout.ToString("N0")+" "+coin;
                if(Carrier&&CartCurrency!=Currency)text+="\nSeparate cart debit: "+CartCharge.ToString("N0")+" "+PlayerGold.GetCurrencyName(CartCurrency);
                return text;
            }
            long principal=Units.Sum(u=>(long)u.Principal);
            string result="Cargo cost: "+Total.ToString("N0")+" "+coin+(Bonus!=0?"\n"+Rules.CouncilNote(Rules.PostTreasurer,Bonus):"")+(Action==TradeAction.Loan?"\nBorrow: "+principal.ToString("N0")+" "+coin:"");
            long cash=Total-principal;
            if(Carrier)result+="\nCart loading (10x): "+CartFee.ToString("N0")+" "+PlayerGold.GetCurrencyName(CartCurrency);
            result+="\nCash required: "+(cash+(Carrier&&CartCurrency==Currency?CartFee:0)).ToString("N0")+" "+coin;
            if(Carrier&&CartCurrency!=Currency)result+=" + "+CartFee.ToString("N0")+" "+PlayerGold.GetCurrencyName(CartCurrency);
            return result;
        }
    }
    internal static class BulkTrade
    {
        internal static int KeyQuantity(bool alt, bool ctrl, bool shift) => shift ? 20 : ctrl ? 10 : alt ? 5 : 1;
        internal static int HeldQuantity() => KeyQuantity(Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt),
            Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl), Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
        internal static int Quantity(GoPointerButton button) => ButtonHover.IsOver(button)?HeldQuantity():1;
        internal static IEnumerable<Good> SaleGoods(IslandMarket market,int goodIndex,CargoCarrier carrier=null)
        {
            var area=market.GetWarehouseArea();
            if(!area)return Enumerable.Empty<Good>();
            if(carrier)return Sellable(carrier.cargo.Where(item=>item&&item.GetCurrentInventorySlot()==carrier.portIndex+100).Select(item=>item.GetComponent<Good>()),market,goodIndex,area,true);
            return Sellable(Fields.Get<List<Good>>(area,"goodsInArea").Where(g=>g&&g.GetComponent<ShipItem>().GetCurrentInventorySlot()<100),market,goodIndex,area,false)
                .Concat(Sellable(OfficeEntry.WharfGoods.AtPort(market),market,goodIndex,area,true)).Distinct();
        }
        internal static IEnumerable<Good> Sellable(IEnumerable<Good> source,IslandMarket market,int goodIndex,IslandMarketWarehouseArea area,bool anyPlace)
        {
            return source.Where(g=>g&&g.GetComponent<ShipItem>().sold&&g.GetMissionIndex()==-1&&
                PrefabsDirectory.ItemToGoodIndex(g.GetComponent<SaveablePrefab>().prefabIndex)==goodIndex&&!OfficeEntry.OfficeBook.Marked(g,market)&&WarehouseReach.Valid(area,g,anyPlace)).Distinct();
        }
        internal static TradeBatch Quote(EconomyUI ui, TradeAction action, int count)
        {
            var batch=new TradeBatch { Action=action,Count=count,Market=Fields.Get<IslandMarket>(ui,"currentIsland"),Good=ui.currentSelectedGood };
            var m=batch.Market;
            if(!World.Ready||World.SaveBlocked||Startup.BlocksGameplay||!m||count<1||count>20) {batch.Error="Economy unavailable";return batch;}
            batch.Region=Reputations.Account(m); batch.Currency=action==TradeAction.Loan?Fx.Currency(m):(int)Fields.Get<Currency>(ui,"currentPlayerCurrency");
            if(action==TradeAction.Sell&&FleetTraderEntry.Council.SaleBanned(batch.Region)){batch.Error=FleetTraderEntry.Council.SaleBan(batch.Region);return batch;}
            if(batch.Currency!=Fx.Currency(m)&&!m.allowCurrencyConversion){batch.Error="Wrong currency";return batch;}
            int g=batch.Good;
            var prefab=PrefabsDirectory.instance.GetGood(g);
            if(!prefab||g<=0||g==45||g==51){batch.Error="Cargo unavailable";return batch;}
            if(action!=TradeAction.Sell&&!Rules.PurchaseOriginAllowed(m.GetPortIndex(),g)){batch.Error="Saffron can only be purchased at Saffron Island";return batch;}
            batch.Office=OfficeEntry.OfficeBook.Active(ui); batch.Absent=batch.Office!=0&&action!=TradeAction.Sell&&OfficeEntry.OfficeBook.Absent(m,g);
            batch.Step=CouncilTrade.Step(batch.Region);batch.Bonus=FleetTraderEntry.Council.Bonus(batch.Region,action==TradeAction.Sell?Rules.PostChancellor:Rules.PostTreasurer);double part=CouncilTrade.Part(batch.Region,action!=TradeAction.Sell);
            if(batch.Office!=0&&action==TradeAction.Loan){batch.Error="No loans at the office's book";return batch;}
            if(batch.Absent&&!OfficeEntry.OfficeBook.Offered(g)){batch.Error="The office can't get this cargo";return batch;}
            if(batch.Absent&&OfficeEntry.OfficeBook.Left(batch.Office)<count){batch.Error=OfficeEntry.OfficeBook.Left(batch.Office)==0?"No more today: 10 a day from other sources":"Only "+OfficeEntry.OfficeBook.Left(batch.Office)+" more today from other sources";return batch;}
            if(action==TradeAction.Loan){batch.Error=LoanEntry.Loans.BlockReason(batch.Region,batch.Currency);if(batch.Error!=null)return batch;}
            long[] wallets=PlayerGold.currency.Select(x=>(long)x).ToArray();
            double credit=LoanEntry.Loans.Available(batch.Region),stock=m.currentSupply[g];
            var eligible=new List<Good>();
            try {
                if(ui.GetComponent<BulkTradeUI>() && ui.GetComponent<BulkTradeUI>().CartSelected){
                    batch.Carrier=CartDelivery.Hired(m,out batch.Error);if(!batch.Carrier)return batch;
                    batch.CartCurrency=(int)batch.Carrier.currency;
                }
                if(action==TradeAction.Sell){
                    eligible=SaleGoods(m,g,batch.Carrier).Take(count).ToList();
                    if(eligible.Count<count){batch.Error="Not enough "+(batch.Carrier?"cart":"warehouse")+" cargo for the full batch";return batch;}
                }
                if(batch.Carrier){
                    if(action==TradeAction.Sell) foreach(var good in eligible) {
                        var item=good.GetComponent<ShipItem>();
                        batch.SaleCartFee+=CartDelivery.Fee(batch.Carrier,item,20);
                        int storage=batch.Carrier.GetWithdrawPrice(batch.Carrier.cargo.IndexOf(item));
                        if(storage<0)throw new OverflowException("Storage fee exceeds wallet limit");
                        batch.StorageFee+=storage;
                    }
                    else batch.CartUnitFee=CartDelivery.Fee(batch.Carrier,prefab.GetComponent<ShipItem>());
                    if(batch.CartCharge>int.MaxValue)throw new OverflowException("Cart fee exceeds wallet limit");
                    wallets[batch.CartCurrency]-=batch.CartCharge;
                    if(wallets[batch.CartCurrency]<0){batch.Error="Not enough cash for cart fees of the full order";return batch;}
                }
                for(int i=0;i<count;i++){
                    bool buy=action!=TradeAction.Sell;
                    if(buy&&!batch.Absent&&stock<m.supplyPurchaseLimit){batch.Error="Not enough stock for the full batch";return batch;}
                    float basePrice=m.GetGoodPriceAtSupply(g,(float)(stock+(buy?0:1)));
                    int market=Mathf.RoundToInt(basePrice*(1+(buy?1:-1)*(float)Rules.Spread(basePrice))),raw=buy&&batch.Office!=0?OfficeEntry.OfficeBook.BuyRaw(m,g,stock,batch.Absent):market;
                    if(batch.Absent)market=raw;
                    var cargo=buy?null:eligible[i];
                    if(buy)raw=CouncilTrade.Raw(raw,part);else{raw=CouncilTrade.Sale(m,cargo.GetComponent<ShipItem>(),market,part);if(raw<CouncilTrade.Raw(market,part))batch.Resold++;}
                    var u=new TradeUnit {Cargo=cargo,Raw=raw,Market=market,Quote=Fx.Quote(raw,m,batch.Currency,buy,cargo?WaterEntry.CargoCondition.Factor(cargo.GetComponent<ShipItem>()):1)};
                    if(action==TradeAction.Loan){
                        u.Principal=(int)Math.Min(u.Quote.Total,Math.Floor(credit*LoanEntry.Loans.Rate(batch.Currency)));
                        if(u.Principal<=0){batch.Error="Not enough credit for the full batch";return batch;}
                        u.Interest=checked((int)Math.Ceiling(u.Principal*Rules.Interest(Reputations.Level(batch.Region))-1e-8));
                        if((long)u.Principal+u.Interest>int.MaxValue)throw new OverflowException("Loan repayment exceeds wallet limit");
                        credit-=u.Principal/LoanEntry.Loans.Rate(batch.Currency);
                    }
                    if(buy){wallets[batch.Currency]-=u.Quote.Total-u.Principal;if(wallets[batch.Currency]<0){batch.Error="Not enough money for the full batch";return batch;}}
                    else{
                        u.Payout=u.Quote.Total;
                        var loan=LoanEntry.Loans.Find(cargo.GetComponent<ShipItem>());
                        if(loan!=null){
                            u.DebtCurrency=LoanEntry.Loans.Currency(loan);
                            var settle=Rules.Settle((double)loan.principal+loan.interest,u.Quote.Total,LoanEntry.Loans.Rate(u.DebtCurrency),LoanEntry.Loans.Rate(batch.Currency));
                            u.Payout=settle.Payout;u.Shortfall=settle.Shortfall;
                            wallets[u.DebtCurrency]-=u.Shortfall;
                        }
                        wallets[batch.Currency]+=u.Payout;
                    }
                    if(wallets.Any(v=>v<int.MinValue||v>int.MaxValue)){batch.Error="Wallet limit exceeded";return batch;}
                    batch.Units.Add(u);stock+=(buy?(batch.Absent?0:batch.Office!=0?-.5:-1):1)*batch.Step;
                }
            } catch(OverflowException){batch.Error="Price or wallet limit exceeded";}
            return batch;
        }
        internal static void Execute(EconomyUI ui,TradeAction action,int count)
        {
            Fx.AdvanceDay(GameState.day);
            VirtualCrewCompatibility.ClearPending();
            var batch=Quote(ui,action,count);
            if(!batch.Valid){Notice.Show(batch.Error??"Cargo unavailable");ui.RefreshPage();return;}
            var m=batch.Market;int g=batch.Good,currency=batch.Currency;
            var staged=new List<Good>();
            if(action!=TradeAction.Sell){
                try{
                    for(int i=0;i<count;i++){
                        var obj=UnityEngine.Object.Instantiate(PrefabsDirectory.instance.GetGood(g).gameObject,m.transform.position+Vector3.up,CargoPlacement.Frame(m));
                        var good=obj.GetComponent<Good>();staged.Add(good);
                        var item=obj.GetComponent<ShipItem>();item.sold=true;
                        obj.GetComponent<SaveablePrefab>().RegisterToSave();good.RegisterAsMissionless();
                        if(WaterEntry.CargoCondition.Track(item)==null)throw new InvalidOperationException("Cargo registration failed");
                    }
                    if(batch.Carrier)CartDelivery.Stage(batch,staged);
                    else if(batch.Office!=0&&OfficeEntry.WharfGoods.Delivers(batch.Office)){
                        if(!OfficeEntry.WharfGoods.Place(batch.Office,m,staged,out int onPier)){
                            if(count>1)throw new CargoPlacement.NoRoom(onPier,count);
                            if(!CargoPlacement.Place(m,staged,out _))CargoPlacement.Drop(m,staged[0]);
                        }
                    }
                    else if(!CargoPlacement.Place(m,staged,out int found)){
                        if(count>1)throw new CargoPlacement.NoRoom(found,count);
                        CargoPlacement.Drop(m,staged[0]);
                    }
                }catch(Exception e){
                    foreach(var good in staged)if(good)good.GetComponent<ShipItem>().DestroyItem();
                    Plugin.Log?.LogWarning(e);Notice.Show(e is CargoPlacement.NoRoom?CargoPlacement.NoRoom.Notice:e.Message+"; no trade was charged.");return;
                }
            }
            var receiptUnits=TradeReceipts.Units(batch);
            int[] walletBefore=(int[])PlayerGold.currency.Clone();
            float stockBefore=m.currentSupply[g];
            float tradedBefore=m.debugTotalGoodsTraded;
            double[] pressureBefore=(double[])Fx.State.cargo.Clone();
            Economy.BatchDepth++;
            try{
                if(batch.Carrier)PlayerGold.currency[batch.CartCurrency]=checked(PlayerGold.currency[batch.CartCurrency]-(int)batch.CartCharge);
                for(int i=0;i<count;i++){
                    var u=batch.Units[i];ShipItem item;
                    if(action==TradeAction.Sell){
                        item=u.Cargo.GetComponent<ShipItem>();
                        bool remembered=Fx.PurchasePressure(item,out int purchaseCurrency,out double purchasePressure);
                        int net=LoanEntry.Loans.SettleSale(item,u.Quote.Total,currency,m);
                        if(Fields.Get<List<Good>>(m.GetWarehouseArea(),"goodsInArea").Remove(u.Cargo))
                            m.currentPlayerGoods[g]=Math.Max(0,m.currentPlayerGoods[g]-1);
                        if(batch.Carrier)CartDelivery.Detach(item);
                        item.DestroyItem();m.SellGood(g);CouncilTrade.Moved(m,g,false,batch.Step);PlayerGold.currency[currency]=checked(PlayerGold.currency[currency]+net);
                        Fx.RecordSale(currency,u.Quote.Gross,TradeSource.Cargo,remembered,purchaseCurrency,purchasePressure);
                    }else{
                        item=staged[i].GetComponent<ShipItem>();
                        if(action==TradeAction.Loan){var loan=WaterEntry.CargoCondition.Track(item);loan.loan=true;loan.region=batch.Region;loan.goldLoan=currency==FxRules.GoldCurrency;loan.principal=u.Principal;loan.interest=u.Interest;loan.rate=Rules.Interest(Reputations.Level(batch.Region));loan.reservation=u.Principal/LoanEntry.Loans.Rate(currency);loan.financedPort=m.GetPortIndex()+1;}
                        float supplyBefore=m.currentSupply[g];
                        PlayerGold.currency[currency]-=u.Quote.Total-u.Principal;m.PurchaseGood(g);CouncilTrade.Moved(m,g,true,batch.Step);
                        if(batch.Office!=0){m.currentSupply[g]=batch.Absent?supplyBefore:supplyBefore-.5f*(float)batch.Step;var record=CargoRecords.Of(item);if(record!=null)record.officePort=m.GetPortIndex()+1;}
                        Fx.RememberPurchase(item,currency,Fx.Record(currency,u.Quote.Gross,true,TradeSource.Cargo));
                        CouncilTrade.Bought(item,u.Quote.Total-u.Principal,currency,m,u.Raw,u.Market);
                    }
                }
            }catch(Exception e){
                if(action!=TradeAction.Sell){
                    Array.Copy(walletBefore,PlayerGold.currency,4);m.currentSupply[g]=stockBefore;m.debugTotalGoodsTraded=tradedBefore;Array.Copy(pressureBefore,Fx.State.cargo,4);
                    foreach(var good in staged)if(good){var item=good.GetComponent<ShipItem>();var record=LoanEntry.Loans.Find(item);if(record!=null)record.loan=false;item.DestroyItem();}
                    Plugin.Log?.LogError(e);Notice.Show("Order cancelled; no trade was charged.");return;
                }
                throw;
            }finally{Economy.BatchDepth--;}
            if(batch.Absent)OfficeEntry.OfficeBook.Count(batch.Office,count);
            VirtualCrewCompatibility.Traded(batch,staged);
            try{
                for(int i=0;i<count;i++){
                    var u=batch.Units[i];bool sale=action==TradeAction.Sell;
                    var item=(sale?u.Cargo:staged[i]).GetComponent<ShipItem>();
                    if(DayLogs.instance)DayLogs.instance.dayLogs[currency].LogTransaction(sale?u.Payout:-(u.Quote.Total-u.Principal),item);
                    if(receiptUnits!=null)TradeReceipts.Add(g,sale,currency,receiptUnits[i]);
                    else if(EconomyUIReceiptScribe.instance)EconomyUIReceiptScribe.instance.AddTransaction(g,sale?-1:1,sale?u.Payout-(u.DebtCurrency==currency?u.Shortfall:0):u.Quote.Total-u.Principal,currency);
                }
            }catch(Exception e){Plugin.Log?.LogError("Trade completed, but receipt display failed: "+e);}
            if(batch.Carrier){
                if(action!=TradeAction.Sell)GameState.loadedCargoIntoCart=true;
                if(DayLogs.instance)DayLogs.instance.dayLogs[batch.CartCurrency].LogTransaction(-(int)batch.CartCharge,TransactionCategory.other);
            }
            Economy.Refresh(m); if(UISoundPlayer.instance)UISoundPlayer.instance.PlayGoldSound();ui.RefreshPage();
        }
    }
    internal static class WarehouseReach
    {
        internal static bool AnyPlace;
        internal static bool Valid(IslandMarketWarehouseArea area,Good good,bool anyPlace)
        {
            AnyPlace=anyPlace;
            try{return (bool)Fields.Call(area,"IsGoodValid",good);}
            finally{AnyPlace=false;}
        }
        internal static bool Accept(IslandMarketWarehouseArea area,Good good)=>good&&Full(good)&&(AnyPlace||InBox(area,good.transform.position));
        internal static bool Full(Good good)
        {
            var save=good.GetComponent<SaveablePrefab>();var item=good.GetComponent<ShipItem>();var dir=PrefabsDirectory.instance;
            if(!save||!item||!dir||save.prefabIndex<0||save.prefabIndex>=dir.directory.Length||!dir.directory[save.prefabIndex])return false;
            var prefab=dir.directory[save.prefabIndex];
            if(good.GetComponent<ShipItemCrate>()){var p=prefab.GetComponent<ShipItemCrate>();if(p&&item.amount<p.amount)return false;}
            if(good.GetComponent<ShipItemBottle>()){var p=prefab.GetComponent<ShipItemBottle>();if(p&&item.health<p.health)return false;}
            if(good.GetComponent<ShipItemSalt>()){var p=prefab.GetComponent<ShipItemSalt>();if(p&&item.amount<p.amount)return false;}
            return true;
        }
        internal static bool InBox(IslandMarketWarehouseArea area,Vector3 point)
        {
            var box=area?area.GetComponent<BoxCollider>():null;
            if(!box)return false;
            var p=box.transform.InverseTransformPoint(point)-box.center;var half=box.size*.5f;
            return Mathf.Abs(p.x)<=half.x&&Mathf.Abs(p.y)<=half.y&&Mathf.Abs(p.z)<=half.z;
        }
    }
    internal static class WarehouseReachPatch
    {
        internal static void Postfix(IslandMarketWarehouseArea __instance,Good good,ref bool __result){if(!__result&&WarehouseReach.Accept(__instance,good))__result=true;}
    }
    [Serializable] public sealed class ReceiptState
    {
        public string port;
        public int day;
        public int[] goods, amounts, totals, currencies;
        public ReceiptRowState[] rows;
    }
    [Serializable] public sealed class ReceiptRowState
    {
        public bool financed, sale;
        public int price;
        public int water, cargo, loan, interest;
        public int[] shortfall;
        public int paid;
        public bool paidKnown;
        public int[] boughtPort, boughtPaid, boughtCount;
    }
    internal struct ReceiptUnit
    {
        internal bool Financed, PaidKnown;
        internal int Wallet, Price, Water, Cargo, Loan, Interest, Shortfall, ShortfallCurrency, Paid, PaidPort;
    }
    internal enum ReceiptLineKind { Plain, Shortfall, Rule, Profit }
    internal struct ReceiptLine
    {
        internal string Label; internal ReceiptLineKind Kind; internal long Value; internal int Currency, Port; internal double Each;
    }
    internal static class TradeReceipts
    {
        internal const int Kept = 12, PageLines = 14;
        private static TradeReceipt current; private static ReceiptRowState[] rows;
        internal static ReceiptUnit[] Units(TradeBatch batch)
        {
            try
            {
                var units = new ReceiptUnit[batch.Units.Count]; bool sale = batch.Action == TradeAction.Sell; int coin = batch.Currency; double rate = LoanEntry.Loans.Rate(coin);
                for (int i = 0; i < units.Length; i++)
                {
                    var u = batch.Units[i]; var r = new ReceiptUnit();
                    if (!sale) { r.Financed = u.Principal > 0; r.Price = u.Quote.Total; r.Wallet = u.Quote.Total - u.Principal; units[i] = r; continue; }
                    var item = u.Cargo.GetComponent<ShipItem>();
                    r.Wallet = u.Payout - (u.DebtCurrency == coin ? u.Shortfall : 0);
                    WaterEntry.CargoCondition.Factors(item, out float water, out float intact);
                    int full = Fx.Quote(u.Raw, batch.Market, coin, false).Total, wet = intact < 1 ? Fx.Quote(u.Raw, batch.Market, coin, false, water).Total : u.Quote.Total;
                    r.Price = full; r.Water = full - wet; r.Cargo = wet - u.Quote.Total;
                    var loan = LoanEntry.Loans.Find(item);
                    if (loan != null)
                    {
                        double k = rate / LoanEntry.Loans.Rate(LoanEntry.Loans.Currency(loan));
                        r.Financed = true; r.Loan = (int)Math.Round(loan.principal * k); r.Interest = (int)Math.Round(loan.interest * k);
                        if (u.DebtCurrency != coin) { r.Shortfall = u.Shortfall; r.ShortfallCurrency = u.DebtCurrency; }
                    }
                    var record = CargoRecords.Of(item);
                    r.PaidKnown = record != null && record.paidPort > 0 && Rules.RegionIndex(record.paidCurrency);
                    if (r.PaidKnown) { r.Paid = (int)Math.Round(record.paid * rate / LoanEntry.Loans.Rate(record.paidCurrency)); r.PaidPort = record.paidPort; }
                    units[i] = r;
                }
                return units;
            }
            catch (Exception e) { Plugin.Log?.LogError("Trade receipt details unavailable; this trade's receipt rows hold only the wallet's amounts. " + e); return null; }
        }
        internal static void Add(int good, bool sale, int currency, ReceiptUnit u)
        {
            var scribe = EconomyUIReceiptScribe.instance; var ui = EconomyUI.instance;
            if (!scribe || !ui || scribe.currentReceipt == null) return;
            if (scribe.currentReceipt != current) { current = scribe.currentReceipt; rows = new ReceiptRowState[current.goods.Length]; }
            string port = ui.GetCurrentPortName();
            if (AddUnit(current, rows, good, sale, currency, u, port, GameState.day)) return;
            scribe.RequestCurrentReceipt();
            current = scribe.currentReceipt; rows = new ReceiptRowState[current.goods.Length];
            AddUnit(current, rows, good, sale, currency, u, port, GameState.day);
        }
        internal static void Printed(TradeReceipt receipt)
        {
            if (receipt == null || receipt != current || rows == null || !World.Ready) return;
            if (World.State.receipts == null) World.State.receipts = new List<ReceiptState>();
            Keep(World.State.receipts, Record(receipt, rows));
            current = null; rows = null;
        }
        internal static bool AddUnit(TradeReceipt r, ReceiptRowState[] details, int good, bool sale, int currency, ReceiptUnit u, string port, int day)
        {
            int at = -1;
            for (int i = 0; i < r.goods.Length && at < 0; i++)
                if (details[i] != null && r.goods[i] == good && r.tradeCurrencies[i] == currency && details[i].sale == sale && details[i].financed == u.Financed) at = i;
            if (at < 0)
            {
                for (int i = 0; i < r.goods.Length && at < 0; i++) if (r.goods[i] <= 0) at = i;
                if (at < 0) return false;
                r.goods[at] = good; r.tradeAmounts[at] = 0; r.tradeTotals[at] = 0; r.tradeCurrencies[at] = currency; r.portName = port;
                details[at] = new ReceiptRowState { financed = u.Financed, sale = sale, paidKnown = true };
            }
            var row = details[at];
            r.tradeAmounts[at] += sale ? -1 : 1; r.tradeTotals[at] += u.Wallet; r.day = day;
            row.price += u.Price; row.water += u.Water; row.cargo += u.Cargo; row.loan += u.Loan; row.interest += u.Interest; row.paid += u.Paid;
            row.paidKnown &= u.PaidKnown;
            if (sale && u.PaidKnown)
            {
                int k = row.boughtPort == null ? -1 : Array.IndexOf(row.boughtPort, u.PaidPort);
                if (k < 0)
                {
                    k = row.boughtPort?.Length ?? 0;
                    Array.Resize(ref row.boughtPort, k + 1); Array.Resize(ref row.boughtPaid, k + 1); Array.Resize(ref row.boughtCount, k + 1);
                    row.boughtPort[k] = u.PaidPort;
                }
                row.boughtPaid[k] += u.Paid; row.boughtCount[k]++;
            }
            if (u.Shortfall > 0 && u.ShortfallCurrency != currency) { if (row.shortfall == null) row.shortfall = new int[Content.RegionCount]; row.shortfall[u.ShortfallCurrency] += u.Shortfall; }
            return true;
        }
        internal static ReceiptState Record(TradeReceipt r, ReceiptRowState[] details) => new ReceiptState { port = r.portName, day = r.day, goods = (int[])r.goods.Clone(),
            amounts = (int[])r.tradeAmounts.Clone(), totals = (int[])r.tradeTotals.Clone(), currencies = (int[])r.tradeCurrencies.Clone(), rows = details };
        internal static void Keep(List<ReceiptState> list, ReceiptState s) { list.Insert(0, s); if (list.Count > Kept) list.RemoveRange(Kept, list.Count - Kept); }
        internal static List<ReceiptState> Clean(List<ReceiptState> list)
        {
            if (list == null) return new List<ReceiptState>();
            list.RemoveAll(s => s == null || s.goods == null || s.amounts?.Length != s.goods.Length || s.totals?.Length != s.goods.Length ||
                s.currencies?.Length != s.goods.Length || s.rows?.Length != s.goods.Length || s.currencies.Any(c => c < 0 || c >= Content.RegionCount) ||
                s.rows.Any(x => x != null && (x.shortfall != null && x.shortfall.Length < Content.RegionCount || (x.boughtPort?.Length ?? 0) != (x.boughtPaid?.Length ?? 0) ||
                    (x.boughtPort?.Length ?? 0) != (x.boughtCount?.Length ?? 0))));
            if (list.Count > Kept) list.RemoveRange(Kept, list.Count - Kept);
            return list;
        }
        internal static bool Matches(ReceiptState s, TradeReceipt r) => s != null && r != null && s.day == r.day && s.port == r.portName &&
            Same(s.goods, r.goods) && Same(s.amounts, r.tradeAmounts) && Same(s.totals, r.tradeTotals) && Same(s.currencies, r.tradeCurrencies);
        private static bool Same(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
        internal static ReceiptState Find(List<ReceiptState> list, TradeReceipt r, int index)
        {
            if (list == null || r == null) return null;
            if (index >= 0 && index < list.Count && Matches(list[index], r)) return list[index];
            foreach (var s in list) if (Matches(s, r)) return s;
            return null;
        }
        internal static List<ReceiptLine> Lines(ReceiptRowState row, int count, int currency)
        {
            var lines = new List<ReceiptLine>();
            if (row == null || !row.sale) return lines;
            void Add(string label, long value, ReceiptLineKind kind = ReceiptLineKind.Plain, int coin = -1, int port = 0, double each = 0) =>
                lines.Add(new ReceiptLine { Label = label, Value = value, Kind = kind, Currency = coin < 0 ? currency : coin, Port = port, Each = each });
            Add("sold", row.price);
            if (row.water > 0) Add("water damage", -row.water);
            if (row.cargo > 0) Add("cargo damage", -row.cargo);
            if (row.financed) { Add("loan", -row.loan); Add("interest", -row.interest); }
            if (row.shortfall != null) for (int c = 0; c < row.shortfall.Length; c++) if (row.shortfall[c] > 0) Add("shortfall", -row.shortfall[c], ReceiptLineKind.Shortfall, c);
            if (row.paidKnown && row.boughtPort != null)
                for (int k = 0; k < row.boughtPort.Length; k++)
                    if (row.boughtPaid[k] > 0) Add("bought", -row.boughtPaid[k], port: row.boughtPort[k], each: (double)row.boughtPaid[k] / Math.Max(1, row.boughtCount[k]));
            if (row.paidKnown) { Add("", 0, ReceiptLineKind.Rule); Add("profit", Profit(row), ReceiptLineKind.Profit); }
            return lines;
        }
        internal static long Profit(ReceiptRowState row) => (long)row.price - row.water - row.cargo - (row.financed ? (long)row.loan + row.interest : 0) - row.paid;
        internal static long[] Totals(TradeReceipt r, ReceiptState s)
        {
            var sums = new long[Content.RegionCount];
            for (int i = 0; i < r.goods.Length; i++)
            {
                int c = r.tradeCurrencies[i]; if (r.goods[i] == 0 || c < 0 || c >= sums.Length) continue;
                sums[c] += r.tradeAmounts[i] > 0 ? -(long)r.tradeTotals[i] : r.tradeTotals[i];
                var owed = s?.rows != null && i < s.rows.Length ? s.rows[i]?.shortfall : null;
                if (owed != null) for (int k = 0; k < owed.Length && k < sums.Length; k++) sums[k] -= owed[k];
            }
            return sums;
        }
        internal static bool[] Shown(int count, int open, int extra)
        {
            var shown = new bool[count]; for (int i = 0; i < count; i++) shown[i] = true;
            int lines = count + (open >= 0 ? extra : 0);
            for (int i = count - 1; i > open && lines > PageLines; i--) { shown[i] = false; lines--; }
            for (int i = 0; i < open && lines > PageLines; i++) { shown[i] = false; lines--; }
            return shown;
        }
    }
    internal static class ReceiptPage
    {
        internal const string Detail = "<color=#030303>", Green = "<color=#003000>", Red = "<color=#B00000>", End = "</color>", Mark = " <size=40>(R)</size>",
            Closed = " ▸", Opened = " ▾", Rule = "────────";
        internal const float Pitch = .0247f, NameReach = .16f, BoxDepth = .02f;
        private static readonly AccessTools.FieldRef<TradeReceiptsUI, GameObject> Background = AccessTools.FieldRefAccess<TradeReceiptsUI, GameObject>("background");
        private static readonly AccessTools.FieldRef<TradeReceiptsUI, TextMesh> NameText = AccessTools.FieldRefAccess<TradeReceiptsUI, TextMesh>("goodNameText"),
            AmountText = AccessTools.FieldRefAccess<TradeReceiptsUI, TextMesh>("amountText"), PriceText = AccessTools.FieldRefAccess<TradeReceiptsUI, TextMesh>("priceText"),
            TotalText = AccessTools.FieldRefAccess<TradeReceiptsUI, TextMesh>("totalText"), CoinText = AccessTools.FieldRefAccess<TradeReceiptsUI, TextMesh>("currencyText"),
            FinalText = AccessTools.FieldRefAccess<TradeReceiptsUI, TextMesh>("finalTotalText");
        private static readonly AccessTools.FieldRef<TradeReceiptsUI, TradeReceipt[]> Receipts = AccessTools.FieldRefAccess<TradeReceiptsUI, TradeReceipt[]>("receipts");
        private static TradeReceiptsUI page; private static int shownIndex = -1, open = -1; private static bool redrawing;
        private static LoanAction[] boxes; private static readonly int[] boxRow = new int[TradeReceipts.Kept];
        internal static int OpenRow => open;
        internal static LoanAction BoxOf(int row)
        {
            if (boxes == null) return null;
            for (int k = 0; k < boxes.Length; k++) if (boxes[k] && boxes[k].gameObject.activeSelf && boxRow[k] == row) return boxes[k];
            return null;
        }
        private static string Signed(long v) => v >= 0 ? "+" + v : v.ToString(CultureInfo.InvariantCulture);
        private static string Ink(string s) => Detail + s + End;
        private static string PortName(int port) => Port.ports != null && port >= 0 && port < Port.ports.Length && Port.ports[port] ? Port.ports[port].GetPortName() : "";
        internal static void Show(TradeReceiptsUI ui, int index)
        {
            try
            {
                if (!redrawing || ui != page || index != shownIndex) open = -1;
                page = ui; shownIndex = index;
                if (boxes != null) foreach (var b in boxes) if (b && b.gameObject.activeSelf) b.gameObject.SetActive(false);
                var all = Receipts(ui); var r = all != null && index >= 0 && index < all.Length ? all[index] : null;
                var record = r != null && World.Ready ? TradeReceipts.Find(World.State.receipts, r, index) : null;
                if (record == null) { open = -1; return; }
                var drawn = new List<int>(); for (int i = 0; i < r.goods.Length; i++) if (r.goods[i] != 0) drawn.Add(i);
                int openAt = drawn.IndexOf(open); if (openAt < 0) open = -1;
                var lines = open >= 0 ? TradeReceipts.Lines(record.rows[open], Math.Abs(r.tradeAmounts[open]), r.tradeCurrencies[open]) : null;
                var shown = TradeReceipts.Shown(drawn.Count, openAt, lines?.Count ?? 0);
                System.Text.StringBuilder names = new System.Text.StringBuilder(), amounts = new System.Text.StringBuilder(), prices = new System.Text.StringBuilder(),
                    totals = new System.Text.StringBuilder(), coins = new System.Text.StringBuilder();
                bool boxed = Boxes(ui); int line = 0, used = 0;
                for (int k = 0; k < drawn.Count; k++)
                {
                    if (!shown[k]) continue;
                    int i = drawn[k], n = r.tradeAmounts[i], t = r.tradeTotals[i]; var row = record.rows[i]; bool opens = row != null && row.sale;
                    names.Append(PrefabsDirectory.instance.GetGood(r.goods[i]).name).Append(row != null && row.financed ? Mark : "").Append(opens ? i == open ? Opened : Closed : "").Append('\n');
                    amounts.Append(n > 0 ? "+" : "").Append(n).Append('\n');
                    prices.Append(((float)(row != null ? row.price : t) / Math.Max(1, Math.Abs(n))).ToString("0.0")).Append('\n');
                    totals.Append(n < 0 ? Signed(t) : t == 0 ? "0" : "-" + t).Append('\n');
                    coins.Append(PlayerGold.GetCurrencyName(r.tradeCurrencies[i])).Append('\n');
                    if (opens && boxed && used < boxes.Length) Place(ui, boxes[used], line, i, used++);
                    line++;
                    if (i != open) continue;
                    foreach (var l in lines)
                    {
                        string label = l.Kind == ReceiptLineKind.Rule ? "" : l.Port > 0 ? l.Label + " <size=40>(" + PortName(l.Port - 1) + ")</size>" : l.Label;
                        names.Append(label == "" ? "" : Ink(label)).Append('\n');
                        amounts.Append('\n');
                        prices.Append(l.Each > 0 ? Ink(l.Each.ToString("0.0")) : "").Append('\n');
                        totals.Append(l.Kind == ReceiptLineKind.Rule ? Ink(Rule) : l.Kind == ReceiptLineKind.Profit ? (l.Value >= 0 ? Green : Red) + Signed(l.Value) + End :
                            l.Kind == ReceiptLineKind.Shortfall ? Red + Signed(l.Value) + End : Ink(Signed(l.Value))).Append('\n');
                        coins.Append(l.Kind == ReceiptLineKind.Rule ? "" : Ink(PlayerGold.GetCurrencyName(l.Currency))).Append('\n');
                        line++;
                    }
                }
                var sums = TradeReceipts.Totals(r, record); var final = new System.Text.StringBuilder();
                for (int j = 0; j < sums.Length; j++) if (sums[j] != 0) final.Append(sums[j] > 0 ? "+" : "").Append(sums[j]).Append(' ').Append(PlayerGold.GetCurrencyName(j)).Append('\n');
                NameText(ui).text = names.ToString(); AmountText(ui).text = amounts.ToString(); PriceText(ui).text = prices.ToString();
                TotalText(ui).text = totals.ToString(); CoinText(ui).text = coins.ToString(); FinalText(ui).text = final.ToString();
            }
            catch (Exception e)
            {
                if (boxes != null) foreach (var b in boxes) if (b) b.gameObject.SetActive(false);
                open = -1; Plugin.Log?.LogError("Trade receipt page: the receipt is drawn as the game draws it. " + e);
            }
        }
        private static bool Boxes(TradeReceiptsUI ui)
        {
            var bg = Background(ui); if (!bg) return false;
            if (boxes != null && boxes[0] && boxes[0].transform.parent == bg.transform) return true;
            boxes = new LoanAction[TradeReceipts.Kept];
            for (int k = 0; k < boxes.Length; k++)
            {
                var go = new GameObject("EconomyOverhaul receipt row " + k); go.layer = bg.layer; go.transform.SetParent(bg.transform, false);
                var hidden = go.AddComponent<MeshRenderer>(); hidden.sharedMaterials = new Material[0]; hidden.enabled = false;
                go.AddComponent<BoxCollider>().isTrigger = true;
                int slot = k; boxes[k] = OfficeUiParts.Action(go, () => Toggle(slot), ""); go.SetActive(false);
            }
            return true;
        }
        private static void Place(TradeReceiptsUI ui, LoanAction box, int line, int row, int slot)
        {
            var frame = box.transform.parent;
            Vector3 name = frame.InverseTransformPoint(NameText(ui).transform.position), coin = frame.InverseTransformPoint(CoinText(ui).transform.position);
            float a = coin.x, b = name.x + NameReach;
            box.transform.localPosition = new Vector3((a + b) / 2, name.y - (line + .5f) * Pitch, name.z);
            box.GetComponent<BoxCollider>().size = new Vector3(Math.Abs(b - a), Pitch, BoxDepth);
            boxRow[slot] = row; box.gameObject.SetActive(true);
        }
        private static void Toggle(int slot)
        {
            if (!page || slot < 0 || slot >= boxRow.Length) return;
            int row = boxRow[slot]; open = open == row ? -1 : row;
            redrawing = true;
            try { page.ShowReceipt(shownIndex); } finally { redrawing = false; }
        }
    }
    [HarmonyPatch(typeof(TradeReceiptsUI), "ShowReceipt")] internal static class ReceiptShowPatch
    { static void Postfix(TradeReceiptsUI __instance, int receipt) => ReceiptPage.Show(__instance, receipt); }
    [HarmonyPatch(typeof(TradeReceiptsUI), "ReceiveReceipt")] internal static class ReceiptPrintPatch
    { static void Postfix(TradeReceipt receipt) => TradeReceipts.Printed(receipt); }

    [HarmonyPatch(typeof(EconomyUI),"BuyGood")] internal static class BulkBuyPatch
    { static bool Prefix(EconomyUI __instance){BulkTrade.Execute(__instance,TradeAction.Buy,BulkTrade.Quantity(Fields.Get<EconomyUIButton>(__instance,"buyButton")));return false;} }
    [HarmonyPatch(typeof(PlayerCrouching),"Update")] internal static class BookCrouchPatch
    {
        internal static bool NotInBook(bool pressed) => pressed && !(EconomyUI.instance && EconomyUI.instance.uiActive);
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var keyDown = AccessTools.Method(typeof(GameInput), nameof(GameInput.GetKeyDown));
            var list = instructions.ToList();
            int at = keyDown == null ? -1 : list.FindIndex(c => c.Calls(keyDown));
            if (at < 0 || list.Count(c => c.Calls(keyDown)) != 1) { Plugin.Log?.LogWarning("Crouch key check not found; Ctrl in the trade book may still crouch."); return list; }
            list.Insert(at + 1, new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(BookCrouchPatch), nameof(NotInBook))));
            return list;
        }
    }

    [DefaultExecutionOrder(1000)]
    public sealed class BulkTradeUI : MonoBehaviour
    {
        private EconomyUI ui;
        private EconomyUIButton buy, sell;
        private LoanAction loan;
        private TextMesh loanText;
        private float timer;
        private int previousKey=-1, previousHover=-1;
        private LoanAction cart;
        private TextMesh cartMark, cartLabel;
        private GameObject cartRoot;
        private IslandMarket cartMarket;
        private bool cartSelected;
        private float buyTextSize, loanTextSize, sellTextSize;
        private TextMesh storageLabel;
        private string storageLabelText;
        internal bool CartSelected => cartSelected && ui && ui.uiActive && !World.Loading && cartMarket == Fields.Get<IslandMarket>(ui,"currentIsland");
        internal static void Attach(EconomyUI ui,LoanAction loan,TextMesh text)
        {
            var v=ui.GetComponent<BulkTradeUI>();if(!v)v=ui.gameObject.AddComponent<BulkTradeUI>();
            v.ui=ui;v.loan=loan;v.loanText=text;v.buy=Fields.Get<EconomyUIButton>(ui,"buyButton");v.sell=Fields.Get<EconomyUIButton>(ui,"sellButton");
            v.buyTextSize=Fields.Get<TextMesh>(v.buy,"text").characterSize;v.loanTextSize=text.characterSize;
            v.sellTextSize=Fields.Get<TextMesh>(v.sell,"text").characterSize;
#pragma warning disable SW014
            v.storageLabel=ui.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t=>t.text.Contains("storage area"));
#pragma warning restore SW014
            if(v.storageLabel)v.storageLabelText=v.storageLabel.text;
            if(!v.cartRoot)v.CreateCartControl();
            foreach(var button in new[]{v.buy,v.sell}){
                var label=Fields.Get<TextMesh>(button,"text");
                if(label&&!label.GetComponent<LoanTextFit>()){
                    var fit=label.gameObject.AddComponent<LoanTextFit>();fit.originalScale=label.transform.localScale;
                    var plate=button.GetComponent<MeshRenderer>();fit.maxWidth=BookUI.InFrameBounds(plate,label.transform.parent).size.x * .92f;
                }
            }
        }
        internal IEnumerable<string> Missing()
        {
            if(!ui)yield return "bulk controls' book link";
            if(!cartRoot)yield return "cart box";
            if(!cart)yield return "cart box button";
            if(!buy||!sell)yield return "Buy/Sell buttons the bulk labels use";
        }
        private void LateUpdate()
        {
            try{Tick();}catch(Exception e){BookLog.Error("updating the bulk and cart controls",e);}
        }
        private void Tick()
        {
            if(cartRoot)cartRoot.SetActive(ui&&ui.uiActive);
            if(!ui||!ui.uiActive||World.Loading){cartSelected=false;return;}
            if(!ui||!ui.uiActive||!World.Ready||Startup.BlocksGameplay)return;
            int key=BulkTrade.HeldQuantity(),hover=ButtonHover.Which(buy,sell,loan);
            timer-=Time.unscaledDeltaTime;
            if(key!=previousKey||hover!=previousHover||timer<=0){previousKey=key;previousHover=hover;timer=.15f;Refresh();}
        }
        internal void Refresh()
        {
            try{RefreshLabels();}catch(Exception e){BookLog.Error("refreshing the bulk labels",e);}
        }
        private void RefreshLabels()
        {
            if(!ui||!ui.uiActive||!World.Ready||Startup.BlocksGameplay)return;
            var current=Fields.Get<IslandMarket>(ui,"currentIsland");
            if(cartMarket!=current){cartMarket=current;cartSelected=false;}
            var carrier=CartDelivery.Hired(current,out string cartError);
            cart.unclickable=false;
            cart.description=cartSelected?"Use warehouse cargo for purchases and sales instead":cartError??"Buy/Loan: load into your hired cart (10x normal transport fee). Sell: sell from that cart (20x normal transport fee plus storage). Cart fees require cash upfront.";
            cartMark.text=cartSelected?"x":"";
            cartLabel.color=Color.black;
            if(current) {
                var amounts=Fields.Get<TextMesh>(ui,"textGoodAmounts");
                int stock=Mathf.FloorToInt(Mathf.Max(0,current.currentSupply[ui.currentSelectedGood]-current.supplyPurchaseLimit+1));
                if(!Rules.PurchaseOriginAllowed(current.GetPortIndex(),ui.currentSelectedGood))stock=0;
                var area=CartSelected?null:current.GetWarehouseArea();
                int available=CartSelected ? (carrier?BulkTrade.SaleGoods(current,ui.currentSelectedGood,carrier).Count():0) : current.currentPlayerGoods[ui.currentSelectedGood]+
                    (area?BulkTrade.Sellable(OfficeEntry.WharfGoods.AtPort(current),current,ui.currentSelectedGood,area,true).Count():0);
                bool other=OfficeEntry.OfficeBook.FromOtherSources(ui,current,ui.currentSelectedGood,out int office);
                amounts.text=(other?"<color="+OfficeEntry.OfficeBook.LeftColor+">"+OfficeEntry.OfficeBook.Left(office)+"</color>":stock.ToString())+"\n"+available;
                if(storageLabel)storageLabel.text=CartSelected?storageLabelText.Replace("storage area","hired cart"):storageLabelText;
            }
            Apply(buy,TradeAction.Buy,BulkTrade.Quantity(buy));Apply(sell,TradeAction.Sell,BulkTrade.Quantity(sell));Apply(loan,TradeAction.Loan,BulkTrade.Quantity(loan));
            var m=Fields.Get<IslandMarket>(ui,"currentIsland");
            var note=Fields.Get<TextMesh>(ui,"textConversionInfo");
            if(m) {
                int selected=(int)Fields.Get<Currency>(ui,"currentPlayerCurrency");
                note.text=selected!=Fx.Currency(m)?"FX fees included":Rules.HubPort(m.GetPortIndex())?PlayerGold.GetCurrencyName(selected):"";
            }
        }
        internal void ResetCart() { cartSelected=false;cartMarket=ui?Fields.Get<IslandMarket>(ui,"currentIsland"):null; }
        internal void ToggleCart() {
            if(!CartSelected && !CartDelivery.Hired(Fields.Get<IslandMarket>(ui,"currentIsland"),out string error)){
                Notice.Show(error);Refresh();return;
            }
            cartSelected=!CartSelected;ui.RefreshPage();
        }
        private void CreateCartControl()
        {
            var source=buy.GetComponent<MeshRenderer>();var frame=source.transform.parent.parent.parent;
            cartRoot=new GameObject("Trade book cart delivery");cartRoot.layer=source.gameObject.layer;cartRoot.transform.SetParent(frame,false);
            var font=Fields.Get<TextMesh>(ui,"textBuyPrice").font;
            cartLabel=BookUI.Text(cartRoot.transform,font,"Load to/sell from cart",.311f,-.032f,.012f,.122f,TextAnchor.MiddleLeft);
            cartMark=BookUI.Text(cartRoot.transform,font,"",.299f,-.032f,.014f,.009f,TextAnchor.MiddleCenter);
            var box=new GameObject("Cart delivery checkbox");box.layer=cartRoot.layer;box.transform.SetParent(cartRoot.transform,false);
            box.transform.localPosition=BookUI.Position(.299f,-.032f);
            var vertices=new System.Collections.Generic.List<Vector3>();var triangles=new System.Collections.Generic.List<int>();
            const float h=.0055f,t=.0006f;
            AddRect(vertices,triangles,-h,-h,h,-h+t);AddRect(vertices,triangles,-h,h-t,h,h);
            AddRect(vertices,triangles,-h,-h,-h+t,h);AddRect(vertices,triangles,h-t,-h,h,h);
            var mesh=new Mesh();mesh.vertices=vertices.ToArray();mesh.triangles=triangles.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
            box.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=new Material(source.sharedMaterial);material.color=Color.black;box.AddComponent<MeshRenderer>().sharedMaterial=material;
            cart=box.AddComponent<LoanAction>();cart.action=ToggleCart;cart.ownedMesh=mesh;cart.ownedMaterial=material;
            var hit=box.AddComponent<BoxCollider>();hit.center=new Vector3(-.064f,0,0);hit.size=new Vector3(.142f,.008f,.019f);
            var oldNote=Fields.Get<TextMesh>(ui,"textConversionInfo");oldNote.gameObject.SetActive(false);
            var note=BookUI.Text(cartRoot.transform,oldNote.font,"",.205f,-.032f,.011f,.083f,TextAnchor.MiddleLeft);
            note.fontStyle=FontStyle.Italic;Fields.Set(ui,"textConversionInfo",note);
        }
        private static void AddRect(System.Collections.Generic.List<Vector3> v,System.Collections.Generic.List<int> t,float x1,float z1,float x2,float z2)
        {
            int n=v.Count;v.Add(new Vector3(x1,0,z1));v.Add(new Vector3(x2,0,z1));v.Add(new Vector3(x2,0,z2));v.Add(new Vector3(x1,0,z2));
            t.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
        }
        private void Apply(GoPointerButton button,TradeAction action,int count)
        {
            var q=BulkTrade.Quote(ui,action,count);button.unclickable=!q.Valid&&!(action==TradeAction.Sell&&FleetTraderEntry.Council.SaleBanned(q.Region));button.description=q.Breakdown();
            string name=action.ToString()+(count>1?" "+count:"");
            string label=!q.Valid ? (action==TradeAction.Loan&&q.Error==LoanEntry.LoanGate.RepReason ? LoanEntry.LoanGate.RepButton : name+" unavailable") : name+" ("+(action==TradeAction.Sell?q.NetPayout:q.Total).ToString("N0")+")";
            if(q.Valid&&q.Carrier)label+="\nCart: "+q.CartCharge.ToString("N0")+" "+PlayerGold.GetCurrencyName(q.CartCurrency);
            if(button==loan){loanText.characterSize=loanTextSize*(q.Carrier ? .78f : 1);loanText.text=label;return;}
            var native=(EconomyUIButton)button;native.SetButtonText(label);
            if(button==buy)Fields.Get<TextMesh>(buy,"text").characterSize=buyTextSize*(q.Carrier ? .78f : 1);
            if(button==sell)Fields.Get<TextMesh>(sell,"text").characterSize=sellTextSize*(label.Contains("\n") ? .78f : 1);
            native.SetButtonMaterial(Fields.Get<Material[]>(ui,"buttonMaterials")[q.Valid?0:1]);
        }
    }
    [HarmonyPatch(typeof(EconomyUI),"RefreshPage")] internal static class BulkRefreshPatch
    {static void Postfix(EconomyUI __instance){if(Economy.BatchDepth!=0)return;var v=__instance.GetComponent<BulkTradeUI>();if(v)v.Refresh();}}
    internal static class CartSessionPatch
    {internal static void Prefix(EconomyUI __instance){var v=__instance.GetComponent<BulkTradeUI>();if(v)v.ResetCart();}}

    internal static class ButtonHover
    {
        internal static bool IsOver(GoPointerButton button)
        {
            if (!button || !button.gameObject.activeInHierarchy) return false;
            if (!GameState.inCursorMenu) return button.IsLookedAt();
            return UnderCursor() == button;
        }
        internal static int Which(GoPointerButton a, GoPointerButton b, GoPointerButton c)
        {
            bool cursor = GameState.inCursorMenu, cast = false; GoPointerButton under = null;
            bool Over(GoPointerButton x)
            {
                if (!x || !x.gameObject.activeInHierarchy) return false;
                if (!cursor) return x.IsLookedAt();
                if (!cast) { under = UnderCursor(); cast = true; }
                return under == x;
            }
            return Over(a) ? 1 : Over(b) ? 2 : Over(c) ? 3 : 0;
        }
        private static GoPointerButton UnderCursor()
        {
            var pointer = MouseButtonPointer.instance;
            if (!pointer) return null;
            var uiCamera = Fields.Get<Camera>(pointer, "uiCam");
            var worldCamera = Camera.main;
            if (!uiCamera || !worldCamera) return null;
            bool mouse = Fields.Get<bool>(pointer, "trackMouse");
            Vector3 uiScreen = mouse ? Input.mousePosition : uiCamera.WorldToScreenPoint(pointer.controllerPointer.position);
            Vector3 worldScreen = mouse ? Input.mousePosition : worldCamera.WorldToScreenPoint(pointer.controllerPointer.position);
            RaycastHit hit;
            if (!Physics.Raycast(uiCamera.ScreenPointToRay(uiScreen), out hit, 160f, 32) &&
                !Physics.Raycast(worldCamera.ScreenPointToRay(worldScreen), out hit, 160f, 8388608)) return null;
            return hit.collider.GetComponent<GoPointerButton>();
        }
    }

    internal static class CartDelivery
    {
        internal static CargoCarrier Hired(IslandMarket market, out string error)
        {
            error = "Hire this port's cargo transport first";
            var storage = CargoStorageUI.instance;
            if (!market || !storage) return null;
            var carrier = Fields.Get<CargoCarrier>(storage, "currentCarrier");
            var dude = Fields.Get<Transform>(storage, "currentDude");
            var port = market.GetComponent<Port>();
            var island = port && port.island ? port.island.GetComponentInParent<IslandHorizon>() : market.GetComponentInParent<IslandHorizon>();
            if (!island) { error = "Cargo transport unavailable at this port"; return null; }
            var npc = dude ? dude.GetComponent<CargoTransportDude>() : null;
            var scenery = dude ? dude.GetComponentInParent<IslandSceneryScene>() : null;
            int service = scenery && scenery.parentIslandIndex == island.islandIndex && npc ? npc.carrierIndex : island.islandIndex;
            if (!carrier || CargoCarrier.carriers == null || service < 0 || service >= CargoCarrier.carriers.Length ||
                carrier != CargoCarrier.carriers[service] || carrier.portIndex != service || !dude ||
                (scenery && scenery.parentIslandIndex != island.islandIndex) || (npc && npc.carrierIndex != service) ||
                !Refs.observerMirror || Vector3.Distance(Refs.observerMirror.transform.position, dude.position) > 180) return null;
            error = null; return carrier;
        }
        internal static int Fee(CargoCarrier carrier, ShipItem item, int multiplier = 10)
        {
            int normal = carrier.GetTransportPrice(item);
            if (normal < 0) throw new OverflowException("Cart fee exceeds wallet limit");
            return checked(normal * multiplier);
        }
        internal static void Stage(TradeBatch batch, List<Good> goods)
        {
            var carrier = Hired(batch.Market, out string error);
            if (!carrier || carrier != batch.Carrier) throw new InvalidOperationException(error ?? "Cart service changed");
            foreach (var good in goods)
            {
                var item = good.GetComponent<ShipItem>();
                if (!item.GetItemRigidbody() || !item.GetComponent<Collider>() || item is ShipItemCrate && item.amount <= 0 || Fee(carrier,item) != batch.CartUnitFee)
                    throw new InvalidOperationException("Cargo cannot be loaded into the cart");
            }
            foreach (var good in goods)
            {
                var item = good.GetComponent<ShipItem>();
                item.GetItemRigidbody().EnterInventorySlot(carrier.transform);
                item.InsertIntoCargoCarrier(carrier);
                item.transform.localScale = Vector3.zero;
                item.daysInStorage = 0;
                carrier.cargo.Add(item);
                item.StartCoroutine(MeasureLod(item));
            }
        }
        private static System.Collections.IEnumerator MeasureLod(ShipItem item)
        {
            var end = new WaitForEndOfFrame(); LODGroup lod = null;
            for (int i = 0; i < 4 && !lod; i++) { yield return end; lod = item.GetComponent<LODGroup>(); }
            if (!lod) yield break;
            var scale = item.transform.localScale;
            item.transform.localScale = Vector3.one;
            lod.RecalculateBounds();
            item.transform.localScale = scale;
        }
        internal static void Detach(ShipItem item)
        {
            if (CargoCarrier.carriers == null) return;
            bool removed=false;
            foreach (var carrier in CargoCarrier.carriers) if (carrier) removed |= carrier.cargo.Remove(item);
            if(removed && item.GetItemRigidbody())item.GetItemRigidbody().StopAllCoroutines();
        }
    }

    internal static class CargoPlacement
    {
        internal const float Gap = .03f;
        internal static Bounds Footprint(Good good, Quaternion rotation)
        {
            bool initialized=false;var bounds=new Bounds();var inverse=Quaternion.Inverse(rotation);
            foreach(var collider in good.GetComponentsInChildren<Collider>()){
                Bounds local;
                if(collider is BoxCollider box)local=new Bounds(box.center,box.size);
                else if(collider is MeshCollider mesh && mesh.sharedMesh)local=mesh.sharedMesh.bounds;
                else if(collider is SphereCollider sphere)local=new Bounds(sphere.center,Vector3.one*sphere.radius*2);
                else if(collider is CapsuleCollider capsule){var size=Vector3.one*capsule.radius*2;size[capsule.direction]=Mathf.Max(capsule.height,size[capsule.direction]);local=new Bounds(capsule.center,size);}
                else throw new InvalidOperationException("Unsupported cargo shape");
                for(int i=0;i<8;i++){
                    var p=local.center+Vector3.Scale(local.extents,Corner(i));
                    p=inverse*(collider.transform.TransformPoint(p)-good.transform.position);
                    if(!initialized){bounds=new Bounds(p,Vector3.zero);initialized=true;}else bounds.Encapsulate(p);
                }
            }
            if(!initialized)throw new InvalidOperationException("Cargo shape unavailable");
            return bounds;
        }
        private static Vector3 Corner(int i)=>new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
        private static readonly Dictionary<int, Quaternion> lays = new Dictionary<int, Quaternion>();
        internal static Quaternion Lay(Good good)
        {
            var saved = good.GetComponent<SaveablePrefab>(); if (!saved) return Quaternion.identity;
            int prefab = saved.prefabIndex;
            if (lays.TryGetValue(prefab, out var lay)) return lay;
            lay = Quaternion.identity;
            if (Rules.LiesFlat(PrefabsDirectory.ItemToGoodIndex(prefab)))
            {
                var axes = Rules.LieAxes(Footprint(good, good.transform.rotation).size);
                lay = Quaternion.Inverse(Quaternion.LookRotation(Axis(axes.Along), Axis(axes.Up)));
            }
            lays[prefab] = lay; return lay;
        }
        private static Vector3 Axis(int k) => new Vector3(k == 0 ? 1 : 0, k == 1 ? 1 : 0, k == 2 ? 1 : 0);
        internal static bool Inside(BoxCollider area,Vector3 center,Vector3 half,Quaternion rotation)
        {
            for(int i=0;i<8;i++){
                Vector3 p=area.transform.InverseTransformPoint(center+rotation*Vector3.Scale(half,Corner(i)))-area.center;
                if(Mathf.Abs(p.x)>area.size.x*.5f || Mathf.Abs(p.y)>area.size.y*.5f || Mathf.Abs(p.z)>area.size.z*.5f)return false;
            }
            return true;
        }
        private static bool Cargo(Collider c)=>c.GetComponentInParent<ShipItem>() || c.GetComponentInParent<ItemRigidbody>();
        private sealed class Candidate
        {
            internal Vector3 Center;
            internal bool ReservedSupport, Stack;
            internal int Layer;
        }
        private static float AboveGround(Vector3 center, float halfHeight, HashSet<Collider> own)
        {
            var bottom = center - Vector3.up * (halfHeight + Gap);
            foreach (var hit in Physics.RaycastAll(bottom + Vector3.up * .01f, Vector3.down, 30, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!own.Contains(hit.collider) && !Cargo(hit.collider)) return bottom.y - hit.point.y;
            return float.PositiveInfinity;
        }
        private static bool Ignored(Collider c, HashSet<Collider> own) => own.Contains(c) || (c.isTrigger && !Cargo(c));
        private static bool StableCargo(Collider c)
        {
            if (!Cargo(c)) return false;
            var item = c.GetComponentInParent<ShipItem>();
            var rigid = item ? item.GetItemRigidbody() : c.GetComponentInParent<ItemRigidbody>();
            if (!item && rigid) item = rigid.GetShipItem();
            if (item && (item.held || item.GetCurrentInventorySlot() >= 100)) return false;
            var body = rigid ? rigid.GetBody() : c.attachedRigidbody;
            return !body || body.isKinematic || (body.velocity.sqrMagnitude < .04f && body.angularVelocity.sqrMagnitude < .04f);
        }
        private static bool Supported(Vector3 center, Vector3 half, Quaternion rotation, HashSet<Collider> own)
        {
            float top = center.y - half.y - Gap;
            for (int i = 0; i < 5; i++) {
                var offset = i == 4 ? Vector3.zero : new Vector3((i & 1) == 0 ? -half.x + .005f : half.x - .005f, 0,
                    (i & 2) == 0 ? -half.z + .005f : half.z - .005f);
                var start = center + rotation * offset; start.y = top + .06f;
                var hits = Physics.RaycastAll(start, Vector3.down, .12f, ~0, QueryTriggerInteraction.Collide)
                    .Where(h => !Ignored(h.collider, own)).OrderBy(h => h.distance).ToArray();
                if (hits.Length == 0) return false;
                var hit = hits[0];
                if (hit.normal.y < .98f || Mathf.Abs(hit.point.y - top) > .025f ||
                    (Cargo(hit.collider) ? !StableCargo(hit.collider) : hit.collider.attachedRigidbody != null)) return false;
            }
            return true;
        }
        internal static readonly Dictionary<int, Rect[]> Hidden = new Dictionary<int, Rect[]> {
            { 1, new[] { Rect.MinMaxRect(7.75f, 7.75f, 1000, 1000), Rect.MinMaxRect(4.75f, 8.75f, 1000, 1000), Rect.MinMaxRect(9.25f, 1f, 1000, 7.75f) } } };
        internal static bool InHidden(IslandMarket market, Vector3 center)
        {
            if (!Hidden.TryGetValue(market.GetPortIndex(), out var areas)) return false;
            var local = Quaternion.Inverse(Frame(market)) * (center - market.transform.position);
            return areas.Any(a => a.Contains(new Vector2(local.x, local.z)));
        }
        internal static float MaxTilt = 30f, TipMargin = 4f, MaxStack = float.PositiveInfinity, MaxDip = 1f;
        private static float FloorNormal => Mathf.Cos(MaxTilt * Mathf.Deg2Rad);
        internal static float TiltLimit(Vector3 size) => Mathf.Min(MaxTilt, Mathf.Atan2(Mathf.Min(size.x, size.z), size.y) * Mathf.Rad2Deg - TipMargin);
        internal const float LieTilt = 3f;
        internal const int LieLayers = 4;
        internal static float RestTilt(bool rough, bool lie) => rough ? MaxTilt : lie ? LieTilt : 0f;
        private static bool Rest(ref Vector3 center, ref Quaternion rotation, Vector3 half, HashSet<Collider> own, float tilt, out bool level)
        {
            level = Supported(center, half, rotation, own); if (level || tilt <= 0) return level;
            float limit = Mathf.Min(tilt, TiltLimit(half * 2)); if (limit <= 0) return false;
            float floorY = center.y - half.y - Gap, rise = .1f + .55f * Mathf.Max(half.x, half.z);
            int nx = half.x > 1.2f ? 5 : 4, nz = half.z > 1.2f ? 5 : 4;
            var points = new List<Vector3>();
            for (int ix = 0; ix < nx; ix++) for (int iz = 0; iz < nz; iz++)
            {
                var local = new Vector3(Mathf.Lerp(-half.x + .02f, half.x - .02f, ix / (nx - 1f)), 0, Mathf.Lerp(-half.z + .02f, half.z - .02f, iz / (nz - 1f)));
                var world = center + rotation * local; var start = new Vector3(world.x, floorY + rise, world.z);
                var hit = Physics.RaycastAll(start, Vector3.down, rise * 2, ~0, QueryTriggerInteraction.Collide).Where(h => !Ignored(h.collider, own)).OrderBy(h => h.distance).Select(h => (RaycastHit?)h).FirstOrDefault();
                if (!hit.HasValue) return false;
                var c = hit.Value.collider;
                if (Cargo(c) || c.attachedRigidbody != null) return false;
                points.Add(new Vector3(local.x, hit.Value.point.y, local.z));
            }
            if (points.Count < 3) return false;
            for (int i = 0; i < points.Count; i++) for (int j = i + 1; j < points.Count; j++) for (int k = j + 1; k < points.Count; k++)
            {
                Vector3 a = points[i], b = points[j], c = points[k];
                var n = Vector3.Cross(b - a, c - a); if (Mathf.Abs(n.y) < 1e-5f) continue; if (n.y < 0) n = -n;
                float area2 = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
                if (Mathf.Abs(area2) < 1e-6f) continue;
                float u = (b.x * c.z - c.x * b.z) / area2, v = (c.x * a.z - a.x * c.z) / area2, w = 1 - u - v;
                if (u < .1f || v < .1f || w < .1f) continue;
                n.Normalize(); bool below = true;
                foreach (var q in points) { float off = Vector3.Dot(q - a, n); if (off > .002f || off < -MaxDip) { below = false; break; } }
                if (!below) continue;
                if (Vector3.Angle(n, Vector3.up) > limit) return false;
                float y0 = a.y - (n.x * (0 - a.x) + n.z * (0 - a.z)) / n.y;
                var normal = (rotation * new Vector3(n.x, 0, n.z) + Vector3.up * n.y).normalized;
                rotation = Quaternion.FromToRotation(Vector3.up, normal) * rotation;
                center = new Vector3(center.x, y0, center.z) + normal * (Gap + half.y);
                return true;
            }
            return false;
        }
        private static Vector3 Extent(Quaternion rotation, Quaternion frame, Vector3 size)
        {
            var r = Quaternion.Inverse(frame) * rotation; Vector3 e = Vector3.zero;
            for (int k = 0; k < 3; k++) { var axis = r * new Vector3(k == 0 ? 1 : 0, k == 1 ? 1 : 0, k == 2 ? 1 : 0) * size[k] * .5f; e += new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)); }
            return e;
        }
        private sealed class FloorMap
        {
            private const float Step = .35f, Rise = 1.2f;
            private readonly float cell, baseHeight;
            private readonly Vector3 origin, min;
            private readonly Quaternion rotation;
            private readonly float[,] heights;
            private readonly HashSet<Collider> own;
            internal FloorMap(Vector3 origin, Quaternion rotation, Vector3 min, Vector3 max,
                Vector3 seed, HashSet<Collider> own)
            {
                this.origin=origin;this.rotation=rotation;this.min=min;this.own=own;baseHeight=seed.y;
                cell=Mathf.Max(.25f,Mathf.Max(max.x-min.x,max.z-min.z)/160);
                int nx=Mathf.CeilToInt((max.x-min.x)/cell)+1,nz=Mathf.CeilToInt((max.z-min.z)/cell)+1;
                heights=new float[nx,nz];
                for(int x=0;x<nx;x++)for(int z=0;z<nz;z++)heights[x,z]=float.NaN;
                var queue=new Queue<Vector2Int>();
                for(int x=0;x<nx;x++)for(int z=0;z<nz;z++)
                    if(Surface(Point(x,z),baseHeight,out float start)){heights[x,z]=start;queue.Enqueue(new Vector2Int(x,z));}
                int[] dx={-1,1,0,0},dz={0,0,-1,1};
                while(queue.Count>0){var p=queue.Dequeue();for(int i=0;i<4;i++){
                    int x=p.x+dx[i],z=p.y+dz[i];
                    if(x<0||z<0||x>=nx||z>=nz)continue;
                    if(Surface(Point(x,z),heights[p.x,p.y],out float h)&&
                        (float.IsNaN(heights[x,z])||h>heights[x,z]+.01f)){heights[x,z]=h;queue.Enqueue(new Vector2Int(x,z));}
                }}
            }
            private Vector3 Point(int x,int z)=>origin+rotation*new Vector3(min.x+x*cell,0,min.z+z*cell);
            private bool Surface(Vector3 point,float near,out float height)
            {
                point.y=near+Step+.01f;height=0;
                foreach(var hit in Physics.RaycastAll(point,Vector3.down,Step*2+.02f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance)){
                    if(Ignored(hit.collider,own)||Cargo(hit.collider)||hit.collider.attachedRigidbody||hit.normal.y<.98f||
                        hit.point.y>baseHeight+Rise||Mathf.Abs(hit.point.y-near)>Step)continue;
                    height=hit.point.y;return true;
                }
                return false;
            }
            internal bool Height(Vector3 point,out float height)
            {
                var local=Quaternion.Inverse(rotation)*(point-origin);
                int x=Mathf.Clamp(Mathf.RoundToInt((local.x-min.x)/cell),0,heights.GetLength(0)-1),z=Mathf.Clamp(Mathf.RoundToInt((local.z-min.z)/cell),0,heights.GetLength(1)-1);
                height=0;return !float.IsNaN(heights[x,z])&&Surface(point,heights[x,z],out height);
            }
        }
        internal sealed class WalkMap
        {
            internal const float Cell = .5f, Line = 1f, MaxRise = 1f;
            internal static readonly float WalkNormal = Mathf.Cos(50 * Mathf.Deg2Rad);
            internal readonly List<Vector3> Points = new List<Vector3>();
            internal readonly List<float> Heights = new List<float>();
            internal readonly List<bool> Reached = new List<bool>();
            internal string Sealed;
            internal int Start = -1, ReachedCount; internal double BuildMs;
            private readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            private static readonly RaycastHit[] hits = new RaycastHit[64];
            private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            private static bool Solid(Collider c) => !c.isTrigger && !Cargo(c) && !c.attachedRigidbody && !(c is CharacterController);
            internal static RaycastHit? First(Vector3 from, Vector3 direction, float distance)
            {
                int n = Physics.RaycastNonAlloc(from, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore); RaycastHit? best = null;
                for (int i = 0; i < n; i++) if (Solid(hits[i].collider) && (!best.HasValue || hits[i].distance < best.Value.distance)) best = hits[i];
                return best;
            }
            internal static bool Clear(Vector3 a, Vector3 b) { var d = b - a; float length = d.magnitude; return length < 1e-4f || !First(a, d / length, length).HasValue; }
            internal Vector3 World(int i, Vector3 origin, Quaternion frame) => origin + frame * Points[i];
            private WalkMap(string why) { Sealed = why; }
            internal static WalkMap Failed(string why) => new WalkMap(why);
            private void Add(int x, int z, float y)
            {
                if (!cells.TryGetValue(Key(x, z), out var list)) cells[Key(x, z)] = list = new List<int>();
                list.Add(Points.Count); Points.Add(new Vector3(x * Cell, y, z * Cell));
            }
            internal WalkMap(IslandMarket market, BoxCollider area)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var frame = Frame(market); var inverse = Quaternion.Inverse(frame); var origin = market.transform.position;
                var min = Vector3.zero; var max = Vector3.zero;
                for (int i = 0; i < 8; i++) {
                    var p = inverse * (area.transform.TransformPoint(area.center + Vector3.Scale(area.size * .5f, Corner(i))) - origin);
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                }
                float top = area.bounds.max.y + .1f, bottom = area.bounds.min.y - 1;
                bool backfaces = Physics.queriesHitBackfaces;
                try
                {
                    Physics.queriesHitBackfaces = false;
                    for (int x = Mathf.CeilToInt(min.x / Cell); x <= Mathf.FloorToInt(max.x / Cell); x++)
                        for (int z = Mathf.CeilToInt(min.z / Cell); z <= Mathf.FloorToInt(max.z / Cell); z++) {
                            var from = origin + frame * new Vector3(x * Cell, 0, z * Cell); from.y = top;
                            for (int k = 0; k < 16 && from.y > bottom; k++) {
                                var hit = First(from, Vector3.down, from.y - bottom); if (!hit.HasValue) break;
                                if (hit.Value.normal.y >= WalkNormal) Add(x, z, hit.Value.point.y - origin.y);
                                from.y = hit.Value.point.y - .02f;
                            }
                        }
                    var floor = First(origin + Vector3.up * .1f, Vector3.down, Mathf.Max(4, origin.y - area.bounds.min.y + 1));
                    if (!floor.HasValue || floor.Value.normal.y < WalkNormal) { Sealed = "no floor under the market's origin"; return; }
                    float startY = floor.Value.point.y - origin.y;
                    if (cells.TryGetValue(Key(0, 0), out var here)) foreach (int i in here) if (Mathf.Abs(Points[i].y - startY) < .05f) Start = i;
                    if (Start < 0) { Start = Points.Count; Add(0, 0, startY); }
                    Physics.queriesHitBackfaces = true;
                    for (int i = 0; i < Points.Count; i++) {
                        var up = First(World(i, origin, frame) + Vector3.up * .02f, Vector3.up, Line + .05f);
                        float h = up.HasValue ? Mathf.Min(Line, up.Value.distance - .03f) : Line;
                        Heights.Add(h < .1f ? 0 : h); Reached.Add(false);
                    }
                    var eye = World(Start, origin, frame) + Vector3.up * Heights[Start]; int backs = 0;
                    foreach (var way in new[] { Vector3.up, frame * Vector3.right, frame * Vector3.left, frame * Vector3.forward, frame * Vector3.back }) {
                        var hit = First(eye, way, 200); if (hit.HasValue && Vector3.Dot(hit.Value.normal, way) > 0) backs++;
                    }
                    if (Heights[Start] <= 0 || backs == 5) { Sealed = "the start is sealed inside a solid"; return; }
                    var queue = new Queue<int>(); Reached[Start] = true; queue.Enqueue(Start); ReachedCount = 1;
                    while (queue.Count > 0) {
                        int a = queue.Dequeue(); var pa = Points[a]; int ax = Mathf.RoundToInt(pa.x / Cell), az = Mathf.RoundToInt(pa.z / Cell);
                        var la = World(a, origin, frame) + Vector3.up * Heights[a];
                        for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) {
                            if ((dx == 0 && dz == 0) || !cells.TryGetValue(Key(ax + dx, az + dz), out var list)) continue;
                            foreach (int b in list)
                                if (!Reached[b] && Heights[b] > 0 && Mathf.Abs(Points[b].y - pa.y) <= MaxRise && Clear(la, World(b, origin, frame) + Vector3.up * Heights[b]))
                                { Reached[b] = true; ReachedCount++; queue.Enqueue(b); }
                        }
                    }
                    if (ReachedCount < 2) Sealed = "the walk reaches no neighbour of the start";
                }
                finally { Physics.queriesHitBackfaces = backfaces; BuildMs = clock.Elapsed.TotalMilliseconds; }
            }
            internal bool Steps(Vector3 floor, Vector3 origin, Quaternion frame)
            {
                var local = Quaternion.Inverse(frame) * (floor - origin); int x = Mathf.RoundToInt(local.x / Cell), z = Mathf.RoundToInt(local.z / Cell);
                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) {
                    if (!cells.TryGetValue(Key(x + dx, z + dz), out var list)) continue;
                    foreach (int b in list)
                        if (Reached[b] && Mathf.Abs(Points[b].y - local.y) <= MaxRise && Clear(floor + Vector3.up * Heights[b], World(b, origin, frame) + Vector3.up * Heights[b])) return true;
                }
                return false;
            }
        }
        internal static readonly Dictionary<IslandMarket, WalkMap> Walks = new Dictionary<IslandMarket, WalkMap>();
        internal static WalkMap Walk(IslandMarket market)
        {
            if (WharfArea) return null;
            if (!Walks.TryGetValue(market, out var walk))
            {
                string port = "port " + market.GetPortIndex() + (market.GetPort() ? " " + market.GetPort().GetPortName() : "");
                try { walk = new WalkMap(market, market.GetWarehouseArea().GetComponent<BoxCollider>()); }
                catch (Exception e) { walk = WalkMap.Failed("the walk map failed: " + e.Message); }
                Walks[market] = walk;
                if (walk.Sealed != null) Plugin.Log?.LogWarning("Warehouse walk map, " + port + ": " + walk.Sealed + "; cargo placed as before at this port");
                else Plugin.Log?.LogInfo("Warehouse walk map, " + port + ": " + walk.ReachedCount + " of " + walk.Points.Count + " floor points reached from the market's origin, made in " + walk.BuildMs.ToString("F0") + " ms");
            }
            return walk.Sealed == null ? walk : null;
        }
        internal static bool Reachable(IslandMarket market, WalkMap walk, Vector3 center)
        {
            bool backfaces = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            try
            {
                var floor = WalkMap.First(center, Vector3.down, 100);
                if (!floor.HasValue || Vector3.Dot(floor.Value.normal, Vector3.down) > 0 || floor.Value.normal.y < WalkMap.WalkNormal) return false;
                return walk.Steps(floor.Value.point, market.transform.position, Frame(market));
            }
            finally { Physics.queriesHitBackfaces = backfaces; }
        }
        internal static Quaternion Frame(IslandMarket market)
        {
            var t = market.transform;
            if (Vector3.Dot(t.up, Vector3.up) > .9999f) return t.rotation;
            var forward = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (forward.sqrMagnitude < .25f) forward = Vector3.ProjectOnPlane(t.up, Vector3.up);
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }
        internal sealed class NoRoom : InvalidOperationException
        {
            internal const string Notice = "Not enough space for Bulk Trading. Please buy one by one";
            internal NoRoom(int found, int count) : base("Found space for " + found + " of " + count + " cargo; full order needs more clear warehouse space") { }
        }
        internal static bool Place(IslandMarket market, List<Good> goods, out int found)
        {
            var frame = Frame(market); var left = new List<Good>(goods); found = 0; bool progress = true;
            var turns = new[] { frame, frame * Quaternion.Euler(0, 90, 0), frame * Quaternion.Euler(0, -90, 0) };
            var entry = goods.Select(g => g.transform.rotation).ToArray();
            bool rough = Rules.RoughPort(market.GetPortIndex());
            if (!rough)
            {
                foreach (var turn in turns)
                {
                    foreach (var good in goods) good.transform.rotation = turn * Lay(good);
                    int placed = Plan(market, goods, turn, false, false);
                    if (placed == goods.Count) { found = placed; return true; }
                    found = Math.Max(found, placed);
                }
                for (int i = 0; i < goods.Count; i++) goods[i].transform.rotation = entry[i];
                return false;
            }
            while (left.Count > 0 && progress)
            {
                progress = false;
                foreach (var turn in turns)
                {
                    if (left.Count == 0) break;
                    foreach (var good in left) good.transform.rotation = turn * Lay(good);
                    int placed = Plan(market, left, turn, rough, true);
                    if (placed > 0) { found += placed; left.RemoveRange(0, placed); progress = true; }
                }
            }
            for (int i = goods.Count - left.Count; i < goods.Count; i++) goods[i].transform.rotation = entry[i];
            return left.Count == 0;
        }
        internal static void Drop(IslandMarket market, Good good)
        {
            good.transform.SetPositionAndRotation(market.transform.position + Vector3.up, Frame(market) * Lay(good));
            Physics.SyncTransforms();
            WaterEntry.CoverDropWatcher.Attach(good.GetComponent<ShipItem>());
        }
        internal static BoxCollider WharfArea; internal static Vector3 WharfOrigin;
        internal static bool PlaceOnWharf(IslandMarket market, List<Good> goods, BoxCollider[] areas, Vector3[] origins, out int found)
        {
            found = 0; var start = goods.Select(g => g.transform.position).ToList();
            try
            {
                for (int k = 0; k < 3; k++)
                {
                    var left = new List<Good>(goods); int placed = 0;
                    for (int a = 0; a < areas.Length && left.Count > 0; a++)
                    {
                        var turn = areas[a].transform.rotation * Quaternion.Euler(0, k == 0 ? 0 : k == 1 ? 90 : -90, 0);
                        foreach (var good in left) good.transform.rotation = turn * Lay(good);
                        WharfArea = areas[a]; WharfOrigin = origins[a];
                        int n = Plan(market, left, turn, false, true);
                        placed += n; left.RemoveRange(0, n);
                    }
                    found = Math.Max(found, placed);
                    if (left.Count == 0) return true;
                    for (int i = 0; i < goods.Count; i++) goods[i].transform.position = start[i];
                    Physics.SyncTransforms();
                }
                return false;
            }
            finally { WharfArea = null; }
        }
        private static int Plan(IslandMarket market, List<Good> goods, Quaternion rotation, bool rough, bool partial)
        {
            float floorNormal = rough ? FloorNormal : .98f, stackTop = .98f, maxStack = rough ? MaxStack : float.PositiveInfinity;
            var area = market.GetWarehouseArea().GetComponent<BoxCollider>();
            if (WharfArea) area = WharfArea;
            if (!area) throw new InvalidOperationException("Warehouse placement area unavailable");
            Physics.SyncTransforms();
            var own = new HashSet<Collider>(goods.SelectMany(g => g.GetComponentsInChildren<Collider>()));
            var origin = market.transform.position;
            if (WharfArea) origin = WharfOrigin;
            var walk = Walk(market);
            float sea = Crest.OceanRenderer.Instance ? Crest.OceanRenderer.Instance.transform.position.y : float.NegativeInfinity;
            var bounds = Footprint(goods[0], rotation); var half = bounds.extents;
            var inverse = Quaternion.Inverse(rotation);
            var min = Vector3.one * float.PositiveInfinity; var max = Vector3.one * float.NegativeInfinity;
            for (int i = 0; i < 8; i++) {
                var p = inverse * (area.transform.TransformPoint(area.center + Vector3.Scale(area.size * .5f, Corner(i))) - origin);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            float width = Mathf.Max(.1f, bounds.size.x + Gap), depth = Mathf.Max(.1f, bounds.size.z + Gap);
            int x0 = Mathf.CeilToInt((min.x + half.x) / width), x1 = Mathf.FloorToInt((max.x - half.x) / width);
            int z0 = Mathf.CeilToInt((min.z + half.z) / depth), z1 = Mathf.FloorToInt((max.z - half.z) / depth);
            var floor = new List<Candidate>(); var stacks = new List<Candidate>();
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) {
                var p = origin + rotation * new Vector3(x * width, 0, z * depth);
                var start = new Vector3(p.x, origin.y + .1f, p.z);
                float distance = Mathf.Max(4, start.y - area.bounds.min.y + 1);
                foreach (var hit in Physics.RaycastAll(start, Vector3.down, distance, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance)) {
                    if (Ignored(hit.collider, own) || Cargo(hit.collider) || hit.collider.attachedRigidbody || hit.normal.y < floorNormal) continue;
                    floor.Add(new Candidate { Center = new Vector3(p.x, hit.point.y + Gap + half.y, p.z) }); break;
                }
                start.y = area.bounds.max.y + .1f;
                foreach (var hit in Physics.RaycastAll(start, Vector3.down, area.bounds.size.y + .2f, ~0, QueryTriggerInteraction.Collide)) {
                    if (!Ignored(hit.collider, own) && StableCargo(hit.collider) && hit.normal.y > stackTop)
                        stacks.Add(new Candidate { Center = new Vector3(p.x, hit.point.y + Gap + half.y, p.z), Stack = true });
                }
            }
#pragma warning disable SW012
            floor = floor.OrderBy(c => (c.Center - origin).sqrMagnitude).ToList();
#pragma warning restore SW012
            var positions = new List<Vector3>(); var turns = new List<Quaternion>();
            Vector3? seed=floor.Count>0?(Vector3?)(floor[0].Center-Vector3.up*(Gap+half.y)):null;
            if(!seed.HasValue)foreach(var hit in Physics.RaycastAll(origin+Vector3.up*.1f,Vector3.down,Mathf.Max(4,origin.y-area.bounds.min.y+1),~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance))
                if(!Ignored(hit.collider,own)&&!Cargo(hit.collider)&&!hit.collider.attachedRigidbody&&hit.normal.y>=floorNormal){seed=hit.point;break;}
            bool searchedGaps=false,stacksSorted=false,lie=Lay(goods[0])!=Quaternion.identity;
            int floorIndex=0;
            float tilt=RestTilt(rough,lie);

            while (floorIndex < floor.Count || stacks.Count > 0 || !searchedGaps) {
                if(floorIndex==floor.Count&&!searchedGaps&&!(lie&&stacks.Exists(c=>c.ReservedSupport&&c.Layer<LieLayers))){
                    searchedGaps=true;
                    floor.Clear();floorIndex=0;
                    var map=seed.HasValue?new FloorMap(origin,rotation,min,max,seed.Value,own):null;
                    float left=min.x+half.x+.006f,right=max.x-half.x-.006f;
                    float back=min.z+half.z+.006f,front=max.z-half.z-.006f;
                    int nx=Mathf.Max(1,Mathf.CeilToInt((right-left)/(width*.25f))),nz=Mathf.Max(1,Mathf.CeilToInt((front-back)/(depth*.25f)));
                    for(int z=0;z<=nz&&front>=back;z++)for(int x=0;x<=nx&&right>=left;x++){
                        var p=origin+rotation*new Vector3(Mathf.Lerp(left,right,(float)x/nx),0,Mathf.Lerp(back,front,(float)z/nz));
                        float h=0;bool found=map!=null&&map.Height(p,out h);
                        var lowStart=new Vector3(p.x,origin.y+.1f,p.z);
                        foreach(var hit in Physics.RaycastAll(lowStart,Vector3.down,Mathf.Max(4,lowStart.y-area.bounds.min.y+1),~0,QueryTriggerInteraction.Collide).OrderBy(hit=>hit.distance)){
                            if(Ignored(hit.collider,own)||Cargo(hit.collider)||hit.collider.attachedRigidbody||hit.normal.y<floorNormal)continue;
                            if(!found||hit.point.y>h)h=hit.point.y;found=true;break;
                        }
                        if(found)floor.Add(new Candidate{Center=new Vector3(p.x,h+Gap+half.y,p.z)});
                        var start=new Vector3(p.x,area.bounds.max.y+.1f,p.z);
                        foreach(var hit in Physics.RaycastAll(start,Vector3.down,area.bounds.size.y+.2f,~0,QueryTriggerInteraction.Collide))
                            if(!Ignored(hit.collider,own)&&StableCargo(hit.collider)&&hit.normal.y>stackTop)
                                stacks.Add(new Candidate{Center=new Vector3(p.x,hit.point.y+Gap+half.y,p.z),Stack=true});
                    }
#pragma warning disable SW012
                    floor=floor.OrderBy(c=>(c.Center-origin).sqrMagnitude).ToList();
#pragma warning restore SW012
                    if(floor.Count==0&&stacks.Count==0)break;
                }
                Candidate candidate;
                if (floorIndex < floor.Count) { candidate = floor[floorIndex++]; }
                else {
#pragma warning disable SW012
                    if(!stacksSorted){stacks=stacks.OrderByDescending(c=>c.Center.y).ThenByDescending(c=>(c.Center-origin).sqrMagnitude).ToList();stacksSorted=true;}
#pragma warning restore SW012
                    int k=lie&&!searchedGaps?stacks.FindLastIndex(c=>c.ReservedSupport&&c.Layer<LieLayers):stacks.Count-1;
                    candidate=stacks[k];stacks.RemoveAt(k);
                }
                var center = candidate.Center; var turn = rotation;
                if (candidate.Stack && maxStack < float.PositiveInfinity && AboveGround(center, half.y, own) > maxStack) continue;
                bool level = true;
                if (!candidate.ReservedSupport && !Rest(ref center, ref turn, half, own, tilt, out level)) continue;
                var extent = Extent(turn, rotation, bounds.size);
                if (center.y - extent.y - Gap < sea) continue;
                if (!Inside(area, center, half + Vector3.one * .005f, turn)) continue;
                if (InHidden(market, center)) continue;
                bool fits = true;
                for (int i = 0; i < positions.Count; i++) {
                    var d = inverse * (center - positions[i]); var e = extent + Extent(turns[i], rotation, bounds.size);
                    if (Mathf.Abs(d.x) < e.x + Gap-.0001f && Mathf.Abs(d.y) < e.y + Gap-.0001f && Mathf.Abs(d.z) < e.z + Gap-.0001f) { fits = false; break; }
                }
                if (!fits) continue;
                foreach (var hit in Physics.OverlapBox(center, half + new Vector3(Gap-.005f,.005f,Gap-.005f), turn, ~0, QueryTriggerInteraction.Collide)) {
                    if (own.Contains(hit) || hit == area || hit.isTrigger && !Cargo(hit)) continue;
                    fits = false; break;
                }
                if (!fits) continue;
                if (walk != null && !Reachable(market, walk, center)) continue;
                positions.Add(center); turns.Add(turn);
                if (positions.Count == goods.Count) break;
                if (level) { stacks.Add(new Candidate { Center = center + Vector3.up * (bounds.size.y + Gap), ReservedSupport = true, Stack = true, Layer = candidate.Layer + 1 }); stacksSorted=false; }
            }
            if (!partial && positions.Count < goods.Count) return positions.Count;
            for (int i = 0; i < positions.Count; i++) goods[i].transform.SetPositionAndRotation(positions[i] - turns[i] * bounds.center, turns[i] * Lay(goods[i]));
            Physics.SyncTransforms();
            for (int i = 0; i < positions.Count; i++) WaterEntry.CoverDropWatcher.Attach(goods[i].GetComponent<ShipItem>());
            return positions.Count;
        }
    }

    internal static class Reputations
    {
        internal static readonly int Chronos = Content.OwnAccount;
        internal const int Cap = 999999;
        internal static int Account(Port port) => Rules.Account(port.portIndex, (int)port.region);
        internal static int Account(IslandMarket market) => Account(market.GetPort());
        internal static int Points(int account) => account == Chronos ? World.State.chronosReputation : PlayerReputation.GetRep(account);
        internal static int Required(int account, int level) => account != Chronos ? PlayerReputation.GetRequiredRep(level) : level >= 10 ? Cap : 2 * PlayerReputation.GetRequiredRep(level);
        internal static int LevelAt(int account, int points)
        { if (account != Chronos) return PlayerReputation.GetLevel(points); for (int level = 10; level > 0; level--) if (points >= Required(account, level)) return level; return 0; }
        internal static int Level(int account) => LevelAt(account, Points(account));
        internal static Dictionary<int, int> Levels(IEnumerable<int> regions) => regions.Distinct().ToDictionary(r => r, Level);
        internal static void Sink(Dictionary<int, int> levels)
        {
            foreach (var pair in levels) Change(Required(pair.Key, Math.Max(0, pair.Value - Rules.SinkingLevels)) - Points(pair.Key), pair.Key);
        }
        internal static int PortLevel(Port port) => Level(Account(port));
        internal static int MaxMissions(Port port) => Rules.MaxMissions(Level(Account(port)));
        internal static int MaxGoods(int account) => Rules.CargoTable(Level(account));
        internal static float MaxDistance(int account)
        {
            double world = ScrambledSeasCompatibility.WorldScale;
            if (world > 0) return Rules.ScrambledRange(Distances[Math.Min(8, Level(account))], world);
            if (account != Chronos) return PlayerReputation.GetMaxDistance((PortRegion)account);
            return Distances[Math.Min(8, Level(account))] * MapFactor(r => PlayerReputation.GetMaxDistance((PortRegion)r), Level);
        }
        private static readonly float[] Distances = { 96.45f, 514.4f, 964.5f, 1286f, 1446.75f, 1768.25f, 1929f, 2250.5f, 999999f };
        internal static float MapFactor(Func<int, float> gameMax, Func<int, int> level)
        {
            int region = 0;
            while (region < Content.PortRegions - 1 && level(region) >= 8) region++;
            float factor = gameMax(region) / Distances[Math.Min(8, level(region))];
            return float.IsNaN(factor) || float.IsInfinity(factor) || factor <= 0 ? 1 : factor;
        }
        internal static float PortDistance(Port port) => MaxDistance(Account(port));
        internal static void Change(int amount, int account)
        {
            if (account != Chronos) { PlayerReputation.ChangeReputation(amount, (PortRegion)account); return; }
            World.State.chronosReputation = (int)Math.Max(0, Math.Min(Cap, (long)Points(Chronos) + amount));
        }
        internal static int Location(Component component, int fallback)
        {
            var scenery = component ? component.GetComponentInParent<IslandSceneryScene>() : null;
            int own = scenery ? Rules.IslandAccount(scenery.parentIslandIndex, -1) : -1;
            if (own >= 0) return own;
            var island = component ? component.GetComponentInParent<IslandHorizon>() : null;
            return island ? Rules.IslandAccount(island.islandIndex, fallback) : fallback;
        }
        internal static float ShopDiscount(Shopkeeper shop)
        { var market = FxShops.Market(shop); int account = market ? Account(market) : Location(shop, (int)Fields.Get<Region>(shop,"parentRegion").portRegion); return Less(.02f * Level(account), account); }
        internal static float TavernDiscount(Tavern tavern) { int account = Location(tavern, (int)tavern.region); return Less(.02f * Level(account), account); }
        private static float Less(float discount, int account) { double more = FleetTraderEntry.Council.Boon(account, Rules.SeatQuartermaster); return more > 0 ? (float)(1 - (1 - discount) * (1 - Math.Min(100, more) / 100)) : discount; }
        internal static double Fame(int account) => 1 + FleetTraderEntry.Council.Bonus(account, Rules.PostSpeaker) * Rules.CouncilFull[Rules.PostSpeaker] / 100;
        private static double MissionFame(int account) => Fame(account) * (1 + FleetTraderEntry.Council.Boon(account, Rules.SeatEnvoy) / 100);
        private static double[] gained = new double[0]; private static SaveState gainedState;
        internal static int Gain(int amount, double factor, int account)
        {
            if (amount <= 0 || factor == 1 || account < 0) return amount;
            if (gainedState != World.State || gained.Length <= account) { gained = new double[Math.Max(account + 1, Content.RegionCount + 1)]; gainedState = World.State; }
            return Rules.CarryMore(ref gained[account], amount, factor);
        }
        internal static void DeliveryReward(int amount, PortRegion ignored, Mission mission)
        {
            int origin = Account(mission.originPort), destination = Account(mission.destinationPort);
            Change(Gain(amount, MissionFame(origin), origin), origin); if (destination != origin) Change(Gain(amount, MissionFame(destination), destination), destination);
        }
        internal static void SkipDuplicateReward(int amount, PortRegion ignored) { }
        internal static int PenaltyLeft(int amount, int account) => amount >= 0 ? amount : -(int)Math.Round(-amount * (1 - Math.Min(100, FleetTraderEntry.Council.Boon(account, Rules.SeatNavy)) / 100));
        internal static void MissionPenalty(int amount, PortRegion ignored, Mission mission) { int account = Account(mission.originPort); Change(PenaltyLeft(amount, account), account); }

        internal static IEnumerable<CodeInstruction> PortQueries(IEnumerable<CodeInstruction> instructions, bool tradeBookFromZero = false)
        {
            var code = instructions.ToList(); int count = 0, thresholds = 0;
            for (int i = 0; i < code.Count; i++)
                if (i + 1 < code.Count && code[i].LoadsField(AccessTools.Field(typeof(Port),"region")))
                {
                    string helper = code[i+1].Calls(AccessTools.Method(typeof(PlayerReputation),"GetRepLevel",new[]{typeof(PortRegion)})) ? nameof(PortLevel) :
                        code[i+1].Calls(AccessTools.Method(typeof(PlayerReputation),"GetMaxDistance")) ? nameof(PortDistance) : null;
                    if (helper != null) { code[i].opcode = OpCodes.Nop; code[i].operand = null; code[i+1].opcode = OpCodes.Call; code[i+1].operand = AccessTools.Method(typeof(Reputations),helper); count++; }
                    if (tradeBookFromZero && helper == nameof(PortLevel) && i + 2 < code.Count && code[i+2].opcode == OpCodes.Ldc_I4_1) { code[i+2].opcode = OpCodes.Ldc_I4_0; thresholds++; }
                }
            if(count==0)throw new InvalidOperationException("Missing port reputation query hook");
            if(tradeBookFromZero&&thresholds!=1)throw new InvalidOperationException("Trade book reputation threshold hook changed");
            return code;
        }
    }
    internal static class PortReputationQueriesPatch
    {
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Reputations.PortQueries(instructions, __originalMethod.Name == "ActivateMissionListUI");
    }
    [HarmonyPatch] internal static class LocalRetailReputationPatch
    {
        static IEnumerable<MethodBase> TargetMethods() { yield return AccessTools.Method(typeof(Tavern),"UpdateTextAndPrice"); }
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code=instructions.ToList();int count=0;
            for(int i=0;i<code.Count;i++)if(code[i].LoadsField(AccessTools.Field(typeof(PlayerReputation),"retailDiscounts"))) {
                int end=i+1;while(end<code.Count&&code[end].opcode!=OpCodes.Ldelem_R4)end++;
                if(end==code.Count)throw new InvalidOperationException("Retail discount hook changed");
                code[i].opcode=OpCodes.Ldarg_0;code[i].operand=null;
                for(int n=i+1;n<end;n++){code[n].opcode=OpCodes.Nop;code[n].operand=null;}
                code[end].opcode=OpCodes.Call;code[end].operand=AccessTools.Method(typeof(Reputations),__originalMethod.DeclaringType==typeof(Tavern)?nameof(Reputations.TavernDiscount):nameof(Reputations.ShopDiscount));count++;
            }
            if(count==0)throw new InvalidOperationException("Missing retail discount hook");return code;
        }
    }
    [HarmonyPatch(typeof(PlayerReputation),"GetHighestLevel")] internal static class HighestAccountLevelPatch
    { static void Postfix(ref int __result) => __result=Math.Max(__result,Reputations.Level(Reputations.Chronos)); }

    [HarmonyPatch(typeof(ReputationUI),"UpdateTexts")] internal static class ReputationBookPatch
    {
        static bool Prefix(ReputationUI __instance)
        {
            var ui=__instance;
            if(ui.reputations.Length==Content.PortRegions){
                int last=Content.PortRegions-1;
                var rows=ui.reputations.Select(t=>t.transform.parent).ToList();var bars=ui.repBars.Select(t=>t.parent).ToList();
                var row=UnityEngine.Object.Instantiate(rows[last],rows[last].parent);row.name="Chronos reputation";rows.Add(row);
                var bar=UnityEngine.Object.Instantiate(bars[last],bars[last].parent);bars.Add(bar);
                Func<TextMesh,TextMesh> copy=t=>row.GetComponentsInChildren<TextMesh>(true).First(x=>x.name==t.name);
                ui.reputations=ui.reputations.Concat(new[]{copy(ui.reputations[last])}).ToArray();
                ui.levelTexts=ui.levelTexts.Concat(new[]{copy(ui.levelTexts[last])}).ToArray();
                ui.infoTexts=ui.infoTexts.Concat(new[]{copy(ui.infoTexts[last])}).ToArray();
                ui.repBars=ui.repBars.Concat(new[]{bar.GetComponentsInChildren<Transform>(true).First(t=>t.name==ui.repBars[last].name)}).ToArray();
                foreach(var text in row.GetComponentsInChildren<TextMesh>(true))if(text.text=="Aestrin")text.text="Chronos";
                for(int i=0;i<rows.Count;i++){
                    foreach(var text in rows[i].GetComponentsInChildren<TextMesh>(true))if(text.name=="rep number"||text.name=="level text"||text.name=="static text (5)"){var v=text.transform.localPosition;v.x/=.8f;text.transform.localPosition=v;}
                    var p=rows[i].localPosition;p.y=.24f-i*.14f;rows[i].localPosition=p;rows[i].localScale*=.8f;
                    p=bars[i].localPosition;p.y=.24f-i*.14f-.027f;bars[i].localPosition=p;var s=bars[i].localScale;s.y*=.8f;bars[i].localScale=s;
                }
                foreach(var text in ui.GetComponentsInChildren<TextMesh>(true))BlackBookText.Apply(text);
            }
            for(int i=0;i<ui.reputations.Length;i++){
                int level=Reputations.Level(i),points=Reputations.Points(i),start=Reputations.Required(i,level),target=level==10?0:Reputations.Required(i,level+1)-start;
                ui.reputations[i].text=target<=0?points.ToString("N0"):(points-start).ToString("N0")+" / "+target.ToString("N0");
                ui.repBars[i].localScale=new Vector3(target<=0?1:Mathf.Clamp01((float)(points-start)/target),1,1);
                ui.levelTexts[i].text=level.ToString();
                float distance=Reputations.MaxDistance(i);int goods=Reputations.MaxGoods(i);
                ui.infoTexts[i].text=(level*2)+"%\n"+Math.Min(5,level+2)+"\n"+(distance>50000?"no limit":(string)Fields.Call(ui,"GetDistanceText",distance))+"\n"+(goods>100?"no limit":goods.ToString());
            }
            return false;
        }
    }
    [HarmonyPatch(typeof(ReputationNotifUI),"Awake")] internal static class ReputationNoticeBuildPatch
    {
        static void Postfix(ReputationNotifUI __instance)
        {
            var ui=__instance;var original=ui.barParents[2];var clone=UnityEngine.Object.Instantiate(original,original.parent);clone.name="Chronos reputation notification";
            Func<Transform,Transform> copy=t=>clone.GetComponentsInChildren<Transform>(true).First(x=>x.name==t.name);
            ui.barParents=ui.barParents.Concat(new[]{clone}).ToArray();
            ui.repBars=ui.repBars.Concat(new[]{copy(ui.repBars[2])}).ToArray();
            ui.repTexts=ui.repTexts.Concat(new[]{copy(ui.repTexts[2].transform).GetComponent<TextMesh>()}).ToArray();
            ui.levelTexts=ui.levelTexts.Concat(new[]{copy(ui.levelTexts[2].transform).GetComponent<TextMesh>()}).ToArray();
            ui.levelupParticles=ui.levelupParticles.Concat(new[]{copy(ui.levelupParticles[2].transform).GetComponent<ParticleSystem>()}).ToArray();
            foreach(var t in clone.GetComponentsInChildren<TextMesh>(true)){if(t.text=="Aestrin")t.text="Chronos";t.color=Color.black;}
            Fields.Set(ui,"localReputations",new int[ui.barParents.Length]);Fields.Set(ui,"repBarOn",new bool[ui.barParents.Length]);
        }
    }
    [HarmonyPatch(typeof(ReputationNotifUI),"HardCopyReps")] internal static class ReputationNoticeCopyPatch
    { static bool Prefix(ReputationNotifUI __instance){Fields.Set(__instance,"localReputations",Enumerable.Range(0,4).Select(Reputations.Points).ToArray());return false;} }
    [HarmonyPatch(typeof(ReputationNotifUI),"FixedUpdate")] internal static class ReputationNoticeUpdatePatch
    {
        private static readonly Action<ReputationNotifUI,int,float> SetBarHeight=AccessTools.MethodDelegate<Action<ReputationNotifUI,int,float>>(AccessTools.Method(typeof(ReputationNotifUI),"SetBarHeight"));
        static bool Prefix(ReputationNotifUI __instance,int[] ___localReputations,bool[] ___repBarOn,ref float ___fadeTimer)
        {
            var ui=__instance;var points=___localReputations;var shown=___repBarOn;
            bool changed=false;for(int i=0;i<4;i++){shown[i]=points[i]!=Reputations.Points(i);changed|=shown[i];}
            if(changed){
                ___fadeTimer=3.43f;if(ui.transform.localScale==Vector3.zero)Juicebox.juice.TweenScale(ui.gameObject,Vector3.one,.25f,JuiceboxTween.overshootOut);
                int height=0;for(int i=3;i>=0;i--){
                    ui.barParents[i].gameObject.SetActive(shown[i]);if(!shown[i])continue;
                    SetBarHeight(ui,i,height++*ui.heightOffset);
                    int oldLevel=Reputations.LevelAt(i,points[i]);
                    int goal=Reputations.Points(i);int next=Mathf.RoundToInt(Mathf.Lerp(points[i],goal,ui.lerpSpeed));
                    points[i]=goal>points[i]?Math.Min(goal,next+ui.fixedGainSpeed*(oldLevel+1)):Math.Max(goal,next-ui.fixedGainSpeed*(oldLevel+1));
                    int level=Reputations.LevelAt(i,points[i]),start=Reputations.Required(i,level),target=level==10?0:Reputations.Required(i,level+1)-start;
#pragma warning disable SW058
                    ui.levelTexts[i].text=level.ToString();ui.repTexts[i].text=target<=0?points[i].ToString():(points[i]-start)+" / "+target;
#pragma warning restore SW058
                    ui.repBars[i].localScale=new Vector3(target<=0?1:Mathf.Clamp01((float)(points[i]-start)/target),1,1);
                    if(level>oldLevel)ui.levelupParticles[i].Play();
                }
            }else if(___fadeTimer>0){___fadeTimer-=Time.deltaTime;if(___fadeTimer<=0)Juicebox.juice.TweenScale(ui.gameObject,Vector3.zero,.6f,JuiceboxTween.overshootIn);}
            return false;
        }
    }
    internal static class WoodPrices
    {
        internal static MoneyQuote Quote(IslandMarket m, bool pallet = false)
        {
            var kicia = World.Market(Rules.KiciaPort) ?? m;
            float basePrice = kicia.GetGoodPriceAtSupply(WoodEntry.WoodPlanks.LumberGood, kicia.currentSupply[WoodEntry.WoodPlanks.LumberGood]);
            int raw = Mathf.RoundToInt(basePrice * (1 + (float)Rules.Spread(basePrice)) * (float)(1 - Math.Min(100, FleetTraderEntry.Council.Boon(Reputations.Account(m), Rules.SeatQuartermaster)) / 100));
            var lumber = Fx.Quote(raw, m, Fx.Currency(m), true); int share = Rules.WoodHundredths(pallet, m.GetPortIndex());
            return new MoneyQuote { Gross = Rules.WoodShare(lumber.Gross, share), Total = Rules.WoodShare(lumber.Total, share), Fee = lumber.Fee };
        }
        internal static void Sold(IslandMarket m, bool pallet = false) { if (!m) return; m.currentSupply[WoodEntry.WoodPlanks.LumberGood] -= pallet ? Rules.PalletLumber : WoodEntry.WoodPlanks.BundleLumber; Economy.Refresh(m); }
    }
    public sealed partial class CargoState
    {
        [System.Runtime.Serialization.OptionalField] public int paid;
        [System.Runtime.Serialization.OptionalField] public int paidCurrency;
        [System.Runtime.Serialization.OptionalField] public int paidPort;
        [System.Runtime.Serialization.OptionalField] public float paidCut;
    }
}
