using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        internal static string RegionTitle(int region)
        {
            var row = Content.Region(region);
            return row == null ? "" : row.Title.Length > 0 ? row.Title : row.Name;
        }
        public static bool OfficeTutorialDue(bool seen, bool house, bool anyOffice, int reputation) => !seen && house && !anyOffice && reputation >= OfficeLevel;
        public static string[] OfficeTutorialLines(bool owned, bool wharf, bool fleet)
        {
            var gains = new List<string> { "carts at no charge", "goods at 10% below the market" };
            if (wharf) gains.Add("a wharf with its own shipyard");
            if (fleet) gains.Add("a trade fleet that earns for you while you sail elsewhere");
            return new[] {
                "Captain! Word of you reaches this port before your sails do. I have kept this desk a long while, and seldom have I seen a name so trusted in these waters. Tell me, why does a trader like you still stand on that side of the table?",
                "Behind a table of your own! " + (owned ?
                    "You own a house in this port already. Look for the new sign at its door: it will make the house your trade office, for a tenth of the house's price." :
                    "There is a house for sale in this port: look for the sign at its door. Buy it, and a second sign there will offer to make it your trade office, for a tenth of the house's price."),
                "A treasury for your gold, " + string.Join(", ", gains.Take(gains.Count - 1)) + ", and " + gains[gains.Count - 1] + ". The whole port would tip its hat to you, Captain, and I would be the first.",
                "You have found me out! An office needs a clerk, and I would be proud to keep your books. Open the papers on your office table: buy the treasury first, then hire me. I ask a small wage each day, paid from the treasury. With a clerk at your side, the rest can follow." };
        }
        internal static double NormalizePenaltyResidue(double value) => value < 0 && value >= -1e-8 ? 0 : value;
        internal static int SplitPenalty(double penalty, out double remainder)
        {
            int whole = checked((int)Math.Floor(penalty + 1e-8));
            remainder = NormalizePenaltyResidue(penalty - whole);
            return whole;
        }
        internal static int RepaymentPenalty(double penalty, int reputation, out double remainder)
        {
            if (double.IsNaN(penalty) || penalty < 0) throw new ArgumentOutOfRangeException(nameof(penalty));
            if (penalty >= reputation) { remainder = 0; return Math.Max(0, reputation); }
            return SplitPenalty(penalty, out remainder);
        }
        public static double CreditLimit(int level)
        {
            double[] limits = { 0, 10000, 20000, 40000, 60000, 80000, 100000, 200000, 400000 };
            return level >= 9 ? double.PositiveInfinity : limits[Math.Max(0, level)];
        }
        private static readonly double[] InterestByLevel = { .70, .70, .60, .50, .40, .30, .25, .20, .15, .10, .05 };
        public static double Interest(int level) => InterestByLevel[Math.Max(0, Math.Min(10, level))];
        public static double LoanCrateRep(int level, int required, double distance, double range)
        {
            if (level < 1 || required <= 0 || !(distance > 0)) return 0;
            bool unlimited = double.IsPositiveInfinity(CreditLimit(level));
            return Math.Min((unlimited ? .002 : .005) * required, (unlimited ? .04 : .1) * Math.Min(distance, Math.Max(0, range)));
        }
        public static int BottomryRep(int level, int required, double payoutUnits, int startDay, int dueDay, int day)
        {
            if (level < 1 || required <= 0 || !(payoutUnits > 0) || day > dueDay || day <= startDay) return 0;
            double limit = CreditLimit(level); bool unlimited = double.IsPositiveInfinity(limit);
            return Round((unlimited ? .05 : .10) * required * Math.Min(1, payoutUnits / (unlimited ? CreditLimit(8) : limit)));
        }
        public static Settlement Settle(double debt, int proceeds, double lenderRate, double saleRate)
        {
            if (!(lenderRate > 0) || !(saleRate > 0)) throw new ArgumentOutOfRangeException(nameof(lenderRate));
            if (lenderRate == saleRate) return new Settlement {
                Payout = (int)Math.Floor(Math.Max(0, proceeds - debt)), Shortfall = (int)Math.Ceiling(Math.Max(0, debt - proceeds)) };
            double debtInSaleCoins = debt * saleRate / lenderRate;
            return new Settlement {
                Payout = proceeds >= debtInSaleCoins ? (int)Math.Floor(proceeds - debtInSaleCoins + 1e-8) : 0,
                Shortfall = proceeds < debtInSaleCoins ? (int)Math.Ceiling(debt - proceeds * lenderRate / saleRate - 1e-8) : 0
            };
        }
        public static double NewlyUnpaid(int before, int after, double rate) => Math.Max(0, Math.Max(0, -(double)after) - Math.Max(0, -(double)before)) / rate;
        public const int SinkingLevels = 2;
        public static double BottomryRate(int level) => new[] { 0, .35, .35, .30, .25, .20, .17, .14, .10, .05, .03 }[Math.Max(0, Math.Min(10, level))];
        public static int BottomryTerm(int level) => level < 1 ? 0 : level <= 3 ? 20 : level <= 6 ? 25 : 30;
        public static double BottomryLateRate(double baseRate, int daysLate) => baseRate * (1 + .1 * Math.Max(0, Math.Min(10, daysLate)));
        public static int BottomryOwed(int principal, double rate) => Round(principal * (1 + rate));
        public static int BottomryRemote(int principal, double rate) => Round(principal * (1 + 2 * rate));
        public const double BottomryBoxExtra = .10;
        public static int BottomryBoxOwed(int principal, double rate) => Round(principal * (1 + rate + BottomryBoxExtra));

        public const int RentalLevel = 3, RentalPeriod = 20;
        public const double RentalCleanShare = .95;
        public static double RentalValue(int price, double goldRate, double localRate) => price / goldRate * localRate;
        public static int RentalDeposit(double value) => Round(.20 * value);
        public static int RentalDaily(double value) => Round(.05 * value);
        public static int RentalDays(int startDay, int day, int charges)
        {
            int days = day - startDay - RentalPeriod * charges;
            return charges == 0 ? Math.Max(1, days) : Math.Max(0, days);
        }
        public static int NextRentDay(int startDay, int charges) => startDay + RentalPeriod * (charges + 1);
        internal struct ShuffleRow { internal int Ship, Port; internal string Name, Front, Back; internal float X, Z, Yaw; }
        internal static bool ShuffleKnown(string text) => text != null && text.StartsWith("1|seed|", StringComparison.Ordinal);
        internal static List<ShuffleRow> ShuffleRows(string text)
        {
            var rows = new List<ShuffleRow>(); var lines = (text ?? "").Split('\n');
            if (!ShuffleKnown(text)) return rows;
            foreach (var line in lines.Skip(1))
            {
                var f = line.TrimEnd('\r').Split('|').Select(Uri.UnescapeDataString).ToArray(); bool moored = f[0] == "moored";
                if (f.Length != (moored ? 12 : 8) || !moored && f[0] != "held") continue;
                float Number(int fromEnd) => float.TryParse(f[f.Length - fromEnd], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) ? n : float.NaN;
                var row = new ShuffleRow { Name = f[4], Front = moored ? f[6] : null, Back = moored ? f[7] : null, X = Number(3), Z = Number(2), Yaw = Number(1) };
                if (int.TryParse(f[1], out row.Ship) && int.TryParse(f[3], out row.Port) && row.Port >= 0 && !float.IsNaN(row.X + row.Z + row.Yaw)) rows.Add(row);
            }
            return rows;
        }
        internal static bool ShuffleStep(string step, out string name, out int nth)
        {
            int at = step.LastIndexOf('#'); name = at > 0 ? Uri.UnescapeDataString(step.Substring(0, at)) : null; nth = 0;
            return at > 0 && int.TryParse(step.Substring(at + 1), out nth) && nth > 0;
        }
        public static int ShipyardBase(int price) => (int)Math.Round((float)price * 3.5f);
        public static int CleaningFee(int price, float rate) => (int)Math.Round((float)((float)ShipyardBase(price) * rate) * 2.25f);
        public static int RepairFee(int price, float rate, float hullDamage, float capacity) =>
            (int)Math.Round((float)((float)((float)((float)ShipyardBase(price) * rate) * hullDamage) * capacity) * .1f);
        public struct SailHoles { public float Price, Hole, Area, Full; }
        public static int SailRepairFee(IEnumerable<SailHoles> sails, float rate, float share)
        {
            float sum = 0f;
            if (sails != null) foreach (var s in sails) sum += s.Price * rate * share * s.Hole / (Math.Max(1f, s.Area) + s.Full);
            return (int)Math.Round((double)sum);
        }
    }

    internal static class LoanEntry
    {
        internal static class Loans
        {
            internal static int Currency(CargoState loan) => global::EconomyOverhaul.Loans.Currency(loan);
            internal static double Rate(int region) => global::EconomyOverhaul.Loans.Rate(region);
            internal static double Available(int region) => global::EconomyOverhaul.Loans.Available(region);
            internal static CargoState Find(ShipItem item) => global::EconomyOverhaul.Loans.Find(item);
            internal static string BlockReason(int region, int currency = -1) => global::EconomyOverhaul.Loans.BlockReason(region, currency);
            internal static int SettleSale(ShipItem item, int gross, int currency, IslandMarket market = null) => global::EconomyOverhaul.Loans.SettleSale(item, gross, currency, market);
            internal static Good Next(IslandMarket m, int g) => global::EconomyOverhaul.Loans.Next(m, g);
        }
        internal static class LoanGate
        {
            internal const string RepReason = global::EconomyOverhaul.LoanGate.RepReason;
            internal const string RepButton = global::EconomyOverhaul.LoanGate.RepButton;
        }
        internal static class Pledges
        {
            internal static PurchasableBoat[] All() => global::EconomyOverhaul.Pledges.All();
            internal static PurchasableBoat Find(int index) => global::EconomyOverhaul.Pledges.Find(index);
            internal static int Index(PurchasableBoat b) => global::EconomyOverhaul.Pledges.Index(b);
            internal static bool Owned(PurchasableBoat b) => global::EconomyOverhaul.Pledges.Owned(b);
            internal static int HouseRegion(int index) => global::EconomyOverhaul.Pledges.HouseRegion(index);
            internal static string Name(int index) => global::EconomyOverhaul.Pledges.Name(index);
            internal static Transform MooredTo(PickupableBoatMooringRope r) => global::EconomyOverhaul.Pledges.MooredTo(r);
            internal static bool CleatTaken(GPButtonDockMooring cleat) => global::EconomyOverhaul.Pledges.CleatTaken(cleat);
            internal static bool BackOnSale(int index) => global::EconomyOverhaul.Pledges.BackOnSale(index);
        }
        internal static class Bottomry
        {
            internal static void ForgetYards() => global::EconomyOverhaul.Bottomry.ForgetYards();
        }
        internal static class ForcedMove
        {
            internal static void Release(PurchasableBoat b) => global::EconomyOverhaul.ForcedMove.Release(b);
        }
        internal static class LoanTutorial
        {
            internal const int WrapWidth = global::EconomyOverhaul.LoanTutorial.WrapWidth;
            internal static bool HasTemplate => global::EconomyOverhaul.LoanTutorial.HasTemplate;
            internal static GameObject Template => global::EconomyOverhaul.LoanTutorial.Template;
            internal static Vector3 TemplatePos => global::EconomyOverhaul.LoanTutorial.TemplatePos;
            internal static Quaternion TemplateTurn => global::EconomyOverhaul.LoanTutorial.TemplateTurn;
            internal static Vector3 TemplateScale => global::EconomyOverhaul.LoanTutorial.TemplateScale;
        }
    }
    public struct Settlement { public int Payout, Shortfall; }
    public static partial class Rules
    {
        public static int CrewSalePrice(int price, double condition) => price <= 0 ? price : (int)Math.Floor(price * Math.Max(0, Math.Min(1, condition)));
    }

    internal static class Loans
    {
        internal static int Currency(CargoState loan) => loan.goldLoan ? MarketEntry.FxRules.GoldCurrency : Rules.RegionCurrency(loan.region);
        internal static double Rate(int region) => MarketEntry.Fx.State.smooth[region];
        internal static string Credit(double value, int r) => double.IsPositiveInfinity(value) ? "Unlimited" : Math.Floor(value * Loans.Rate(r)).ToString("N0");
        internal static double Reserved(int region) => World.State.cargo.Where(c => c.loan && c.region == region).Sum(c => c.reservation);
        internal static double Limit(int region) => Rules.CreditLimit(MarketEntry.Reputations.Level(region));
        internal static double Available(int region) => Math.Max(0, Limit(region) - Reserved(region));
        internal static CargoState Find(ShipItem item)
        {
            var save = item ? item.GetComponent<SaveablePrefab>() : null;
            return save && World.Cargo.TryGetValue(save.instanceId, out var c) && c.loan ? c : null;
        }
        internal static bool Financed(int id) => World.Cargo.TryGetValue(id, out var c) && c.loan;
        internal static string BlockReason(int region, int currency = -1)
        {
            if (!World.Ready || World.SaveBlocked) return "Economy unavailable";
            if (PlayerGold.currency[currency < 0 ? Rules.RegionCurrency(region) : currency] < 0) return "Negative balance";
            return LoanGate.Reason(region) ?? (Available(region) <= 0 ? "No available credit" : null);
        }
        internal static int DebtPenalty(double penalty, int region, out double remainder) =>
            Rules.RepaymentPenalty(penalty, Math.Max(0, MarketEntry.Reputations.Points(region)), out remainder);
        internal static void Debit(int region, int amount, int currency = -1, TransactionCategory category = TransactionCategory.other)
        {
            if (amount <= 0) return;
            if (currency < 0) currency = Rules.RegionCurrency(region);
            int before = PlayerGold.currency[currency];
            int after = checked(before - amount);
            double penalty = Rules.NewlyUnpaid(before, after, Rate(currency)) * .5 + World.State.fractionalPenalty[region];
            int whole = DebtPenalty(penalty, region, out double remainder);
            PlayerGold.currency[currency] = after;
            World.State.fractionalPenalty[region] = remainder;
            if (whole > 0) MarketEntry.Reputations.Change(-whole, region);
            if (MarketEntry.Reputations.Points(region) <= 0) World.State.fractionalPenalty[region] = 0;
            if (DayLogs.instance) DayLogs.instance.dayLogs[currency].LogTransaction(-amount, category);
            if (MoneyNotification.instance) MoneyNotification.instance.PlayNotif(-amount, currency);
        }
        internal static void Close(CargoState c)
        {
            if (c == null || !c.loan) return;
            c.loan = false;
            if (!World.State.cargo.Any(x => x.loan && x.region == c.region))
            {
                double remainder = World.State.fractionalPenalty[c.region];
                World.State.fractionalPenalty[c.region] = 0;
                int final = DebtPenalty(Math.Floor(remainder + .5 + 1e-8), c.region, out _);
                if (final > 0) MarketEntry.Reputations.Change(-final, c.region);
            }
        }
        internal static int SettleSale(ShipItem item, int gross, int currency, IslandMarket market = null)
        {
            var loan = Find(item); return loan == null ? gross : SettleLoan(loan, gross, currency, market);
        }
        internal static int SettleLoan(CargoState loan, int gross, int currency, IslandMarket market)
        {
            var result = Rules.Settle((double)loan.principal + loan.interest, gross, Rate(Currency(loan)), Rate(currency));
            Debit(loan.region, result.Shortfall, Currency(loan));
            if (result.Shortfall == 0 || PlayerGold.currency[Currency(loan)] >= 0) Reward(loan, market);
            Close(loan); return result.Payout;
        }
        internal static void SettleCrewSale(CargoState loan, int gross, int currency, IslandMarket market)
        {
            if (loan == null || !loan.loan || gross < 0) return;
            PlayerGold.currency[currency] = checked(PlayerGold.currency[currency] - gross);
            int net = SettleLoan(loan, gross, currency, market);
            PlayerGold.currency[currency] = checked(PlayerGold.currency[currency] + net);
            int repaid = gross - net;
            if (repaid <= 0) return;
            if (DayLogs.instance) DayLogs.instance.dayLogs[currency].LogTransaction(-repaid, TransactionCategory.other);
            if (MoneyNotification.instance) MoneyNotification.instance.PlayNotif(-repaid, currency);
        }
        private static CargoState crewSale;
        internal static void HoldForCrewSale(CargoState loan) { crewSale = loan; }
        private static double[] repCarry = new double[0];
        private static SaveState repCarryState;
        internal static void Reward(CargoState loan, IslandMarket market)
        {
            if (!market || loan.financedPort <= 0 || Port.ports == null || loan.financedPort > Port.ports.Length) return;
            Port from = Port.ports[loan.financedPort - 1], to = market.GetPort(); if (!from || !to) return;
            int region = loan.region, level = MarketEntry.Reputations.Level(region);
            double rep = Rules.LoanCrateRep(level, MarketEntry.Reputations.Required(region, level), Mission.GetDistance(from, to), MarketEntry.Reputations.MaxDistance(region));
            if (repCarryState != World.State) { repCarry = new double[Content.RegionCount]; repCarryState = World.State; }
            repCarry[region] += rep * MarketEntry.Reputations.Fame(region); int whole = (int)Math.Floor(repCarry[region] + 1e-8);
            if (whole > 0) { repCarry[region] -= whole; MarketEntry.Reputations.Change(whole, region); }
        }
        internal static bool Use(ShipItem item)
        {
            var loan = Find(item); if (loan == null) return true;
            if (PlayerGold.currency[Currency(loan)] < 0) { Notice.Show("Cannot use financed cargo while its lender-currency balance is negative."); return false; }
            Collect(loan); return true;
        }
        internal static void Collect(CargoState loan)
        { if (loan == null || !loan.loan) return; Debit(loan.region, checked(loan.principal + loan.interest), Currency(loan)); Close(loan); }
        internal static void Cleanup(ShipItem item) { Collect(Find(item)); item.DestroyItem(); }
        internal static void Sacrifice(ShipItem item) { Collect(Find(item)); item.DestroyItem(); }
        internal static void UnexpectedRemoval(ShipItem item, int parent)
        {
            MarketEntry.CartDelivery.Detach(item);
            var good = item.GetComponent<Good>();
            if (good && Port.ports != null)
            {
                var prefab = item.GetComponent<SaveablePrefab>();
                int g = prefab ? PrefabsDirectory.ItemToGoodIndex(prefab.prefabIndex) : -1;
                foreach (var port in Port.ports)
                {
                    if (!port) continue; var m = port.GetComponent<IslandMarket>(); if (!m) continue;
                    var area = m.GetWarehouseArea(); if (!area) continue;
                    var list = Fields.Get<List<Good>>(area, "goodsInArea");
                    if (list != null && list.Remove(good) && g >= 0 && g < m.currentPlayerGoods.Length) m.currentPlayerGoods[g] = Math.Max(0, m.currentPlayerGoods[g] - 1);
                }
            }
            if (!World.Ready || World.Loading || GameState.currentlyLoading) return;
            var save = item.GetComponent<SaveablePrefab>(); if (!save) return;
            if (parent == -2 || parent == -3) return;
            var loan = Find(item);
            if (plundered != null && loan != null && loan.loan) { plundered.Add(loan); return; }
            if (loan != null && ReferenceEquals(loan, crewSale)) return;
            Close(loan);
        }
        private static List<CargoState> plundered;
        internal static void BeginPlunder() { plundered = new List<CargoState>(); }
        internal static void EndPlunder()
        {
            var lost = plundered; plundered = null;
            if (lost != null && lost.Count > 0 && World.Ready) SinkLoans(lost.Distinct().ToArray());
        }
        private static void MarkRemoved(CargoState c)
        {
            Close(c);
            if (World.Removed.Add(c.id)) World.State.removedCargo.Add(c.id);
        }
        internal static string BankruptcyRefusal(int region)
        {
            var r = Rentals.Current;
            return r != null && (region < 0 || r.region == region) ? "Return the " + Rentals.Name(r.ship) + " first" : null;
        }
        internal static void Bankruptcy(int region)
        {
            if (!World.Ready || World.SaveBlocked) return;
            var refusal = BankruptcyRefusal(region); if (refusal != null) { Notice.Show(refusal); return; }
            bool rentalEnded = Rentals.Bankruptcy(region);
            Bottomry.Bankruptcy(region);
            OfficeEntry.Office.Bankruptcy(region);
            for (int r = 0; r < Content.RegionCount; r++) if (region < 0 || r == region) World.State.fractionalPenalty[r] = 0;
            foreach (var c in World.State.cargo.Where(c => c.loan && (region < 0 || c.region == region)).ToArray()) MarkRemoved(c);
            for (int r = 0; r < Content.RegionCount; r++) if (region < 0 || r == region)
            {
                PlayerGold.currency[r] = 0;
                MarketEntry.Reputations.Change(-MarketEntry.Reputations.Points(r), r);
                World.State.fractionalPenalty[r] = 0;
            }
            PurgeRemoved();
            if (!rentalEnded) Notice.Show(region < 0 ? "Declared bankruptcy in all regions." : "Declared bankruptcy in " + BookUI.RegionName(region) + ".");
            if (EconomyUI.instance) EconomyUI.instance.RefreshPage();
        }
        internal static void Sinking(BoatLocalItems boat)
        {
            if (!World.Ready) return;
            var so = boat.GetComponent<SaveableObject>(); if (!so) return;
            int parent = so.sceneIndex;
            foreach (var active in WaterEntry.CargoCondition.Active) active.CaptureParent();
            var affected = World.State.cargo.Where(c => c.loan && c.parent == parent).ToArray();
            SinkLoans(affected);
        }
        internal static void SinkLoans(CargoState[] affected)
        {
            if (affected.Length == 0) return;
            var levels = MarketEntry.Reputations.Levels(affected.Select(c => c.region));
            foreach (var c in affected) MarkRemoved(c);
            MarketEntry.Reputations.Sink(levels);
            LoanGate.StartPause();
        }
        internal static void PurgeRemoved()
        {
            if (!SaveLoadManager.instance) return;
            foreach (var save in SaveLoadManager.instance.GetCurrentPrefabs().ToArray())
                if (save && World.Removed.Contains(save.instanceId)) save.GetComponent<ShipItem>().DestroyItem();
            foreach (var obj in SaveLoadManager.instance.GetCurrentObjects())
                if (obj && obj.localItems && obj.localItems.GetCachedItems() != null)
                    obj.localItems.GetCachedItems().RemoveAll(d => World.Removed.Contains(d.instanceId));
            CargoRecords.Prune();
        }
        internal static Good Next(IslandMarket m, int g)
        {
            var ui=EconomyUI.instance;
            var controls=ui?ui.GetComponent<BulkTradeUI>():null;
            if(controls&&controls.CartSelected&&Fields.Get<IslandMarket>(ui,"currentIsland")==m) {
                var carrier=MarketEntry.CartDelivery.Hired(m,out _);
                return carrier?MarketEntry.BulkTrade.SaleGoods(m,g,carrier).FirstOrDefault():null;
            }
            return MarketEntry.BulkTrade.SaleGoods(m,g).FirstOrDefault();
        }
        internal static int SaleProceedsQuote(EconomyUI ui, IslandMarket market, int goodIndex) =>
            (int)Fields.Call(ui, "GetSellPrice", market.GetPortIndex(), goodIndex);
        internal static void Sell(EconomyUI ui) => MarketEntry.BulkTrade.Execute(ui, TradeAction.Sell, MarketEntry.BulkTrade.Quantity(Fields.Get<EconomyUIButton>(ui,"sellButton")));
        internal static IEnumerable<CodeInstruction> ReplaceDestroy(IEnumerable<CodeInstruction> code, string method)
        {
            int count = 0;
            foreach (var c in code)
            {
                if (c.Calls(AccessTools.Method(typeof(ShipItem), nameof(ShipItem.DestroyItem))))
                { c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(Loans), method); count++; }
                yield return c;
            }
            if (count != 1) throw new InvalidOperationException("Cargo removal hook does not match this game version: " + method);
        }
        internal static int PositiveFee(float value) => Mathf.RoundToInt(Mathf.Max(0, value));
    }
    [HarmonyPatch(typeof(EconomyUI), "SellGood")] internal static class WarehouseSalePatch { static bool Prefix(EconomyUI __instance) { Loans.Sell(__instance); return false; } }
    internal static class RemovalFallbackPatch
    {
        internal static void Prefix(ShipItem __instance, out int __state) { var save = __instance ? __instance.GetComponent<SaveablePrefab>() : null; __state = save ? save.GetParentObject() : 0; }
        internal static void Postfix(ShipItem __instance, int __state, bool __runOriginal) { if (__runOriginal) Loans.UnexpectedRemoval(__instance, __state); }
    }
    internal static class CleanupDebtPatch
    { internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => Loans.ReplaceDestroy(instructions, nameof(Loans.Cleanup)); }
    [HarmonyPatch(typeof(KiciaAltar), "OnTriggerEnter")] internal static class SacrificeDebtPatch
    {
        static bool Prefix(Collider other)
        {
            var item = other.GetComponent<ShipItem>(); var c = Loans.Find(item);
            if (c == null || PlayerGold.currency[Loans.Currency(c)] >= 0) return true;
            Notice.Show("Cannot sacrifice financed cargo while its lender-currency balance is negative."); return false;
        }
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => Loans.ReplaceDestroy(instructions, nameof(Loans.Sacrifice));
    }
    [HarmonyPatch(typeof(ShipItemCrate), "UnsealCrate")] internal static class UnsealDebtPatch
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(ShipItemCrate __instance, bool __runOriginal) =>
            !__runOriginal || __instance.amount <= 0 || !__instance.GetComponent<CrateInventory>() || Loans.Use(__instance);
    }
    [HarmonyPatch(typeof(ShipItemBottle), "Drink")] internal static class DrinkDebtPatch
    { [HarmonyPriority(Priority.Last)] static bool Prefix(ShipItemBottle __instance, bool __runOriginal) => !__runOriginal || __instance.health <= 0 || Loans.Use(__instance); }
    [HarmonyPatch(typeof(ShipItemSalt), "SaltFood")] internal static class SaltDebtPatch
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(ShipItemSalt __instance, FoodState food, bool __runOriginal) =>
            !__runOriginal || __instance.amount <= 0 || food.GetRequiredSalt() <= 0 || Loans.Use(__instance);
    }
    [HarmonyPatch(typeof(ShipItemBottle), "OnItemClick")] internal static class PourDebtPatch
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(ShipItemBottle __instance, PickupableItem heldItem, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            var other = heldItem as ShipItemBottle;
            var good = __instance.GetComponent<Good>();
            if (!__instance.sold || (good && good.GetMissionIndex() >= 0)) return true;
            ShipItemBottle source = __instance, target = other;
            if (other)
            {
                var otherGood = other.GetComponent<Good>();
                if (!other.sold || (otherGood && otherGood.GetMissionIndex() >= 0)) return true;
                if (other.GetCapacity() > __instance.GetCapacity()) { source = other; target = __instance; }
                if (source.health <= 0 || target.health >= target.GetCapacity() || (target.health > 0 && target.amount != source.amount)) return true;
            }
            else if (!(heldItem is ShipItemSoup) || __instance.amount != 1 || __instance.health <= 0) return true;
            if (Loans.Use(source)) return true;
            __result = false; return false;
        }
    }
    [HarmonyPatch(typeof(BoatLocalItems), "CacheItemsOnSinking")] internal static class SinkingDebtPatch
    { static void Prefix(BoatLocalItems __instance) => Loans.Sinking(__instance); static void Postfix() => Loans.PurgeRemoved(); }
    [HarmonyPatch(typeof(BoatLocalItems), "DestroySunkCargo")] internal static class RemoveFinancedSunkPatch
    { static bool Prefix(SaveablePrefab prefab, ref bool __result) { if (!World.Removed.Contains(prefab.instanceId)) return true; __result = true; return false; } }
    [HarmonyPatch] internal static class RecoveryFeePatch
    {
        static MethodBase TargetMethod() => AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(Recovery), "DoRecoverPlayer"));
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int count = 0;
            foreach (var c in instructions)
            {
                if (c.Calls(AccessTools.Method(typeof(Mathf), nameof(Mathf.RoundToInt)))) { c.operand = AccessTools.Method(typeof(Loans), nameof(Loans.PositiveFee)); count++; }
                yield return c;
            }
            if (count != 1) throw new InvalidOperationException("Recovery fee hook does not match this game version");
        }
    }

    [HarmonyPatch(typeof(ShipItemOakum), "OnAltActivate", new Type[0])] internal static class OakumLoanPatch
    {
        static bool Prefix(ShipItemOakum __instance)
        {
            if (!__instance.sold || !GameState.currentBoat || __instance.amount <= .01f) return true;
            var damage = GameState.currentBoat.parent.GetComponent<BoatDamage>();
            return !damage || damage.hullDamage * damage.waterUnitsCapacity - damage.oakum <= .01f || Loans.Use(__instance);
        }
    }
    internal static class SealPromptPatch
    {
        private static TextMesh prompt;
        internal static void Postfix(CrateSealUI __instance, ShipItemCrate crate)
        {
            if (!prompt)
            {
                var source = __instance.GetComponentInChildren<TextMesh>(true);
                if (!source) return;
                prompt = UnityEngine.Object.Instantiate(source, source.transform.parent);
                prompt.name = "Respondentia repayment prompt";
                prompt.transform.localPosition += Vector3.down * .085f;
                prompt.characterSize *= .8f;
            }
            var c = Loans.Find(crate);
            prompt.gameObject.SetActive(c != null);
            if (c != null) prompt.text = "Opening repays " + (c.principal + c.interest).ToString("N0") + " " + PlayerGold.GetCurrencyName(Loans.Currency(c));
        }
    }

    internal static class LoanGate
    {
        internal const double PauseHours = 7 * 24;
        internal static bool Paused => World.State.loanPauseUntil > World.CalendarHour;
        internal static int PauseDays => (int)Math.Ceiling((World.State.loanPauseUntil - World.CalendarHour) / 24 - 1e-9);
        internal static void StartPause() => World.State.loanPauseUntil = Math.Max(World.State.loanPauseUntil, World.CalendarHour + PauseHours);
        internal static void EndDefaults() { if (PlayerGold.currency != null) World.State.defaults.RemoveAll(d => PlayerGold.currency[d.currency] >= 0); }
        internal static DefaultBlock Default(int region) { EndDefaults(); return World.State.defaults.FirstOrDefault(d => d.region == region); }
        internal static string Reason(int region)
        {
            if (Paused) return "Loans paused: " + Days(PauseDays) + " left (a ship sank)";
            var block = Default(region); if (block != null) return "No loans while your " + PlayerGold.GetCurrencyName(block.currency) + " are negative";
            return MarketEntry.Reputations.Level(region) < 1 ? RepReason : null;
        }
        internal const string RepReason = "Requires reputation level 1", RepButton = "Require reputation 1", RepLine = "Interest repaid when sold cargo";
        internal static string Status(int region)
        {
            if (Paused) return "Paused " + Days(PauseDays);
            var block = Default(region); if (block != null) return Rentals.Coin(block.currency) + " negative";
            return MarketEntry.Reputations.Level(region) < 1 ? "Needs reputation 1" : null;
        }
        internal static string Days(int days) => days + (days == 1 ? " day" : " days");
    }

    [Serializable] public sealed class BottomryLoan
    {
        public int id, pledge, region, currency, principal, startDay, dueDay;
        public double baseRate;
    }
    [Serializable] public sealed class SeizedPledge
    {
        public int pledge;
    }
    [Serializable] public sealed class DefaultBlock
    {
        public int region, currency;
    }
    internal sealed class LoanBox
    {
        internal Port port; internal Transform island; internal int region;
        internal string PortName => port ? port.GetPortName() : "this port";
        internal static LoanBox Of(Component chest, int region)
        {
            var dude = chest ? chest.GetComponentInParent<PortDude>() : null;
            var port = dude && Port.ports != null ? Port.ports.FirstOrDefault(p => p && Rules.LookupPort(p.portIndex) && p.GetDude() == dude) : null;
            if (!port && chest) port = chest.GetComponentInParent<Port>();
            return port ? At(port) : new LoanBox { island = Pledges.Island(chest), region = region };
        }
        internal static LoanBox At(Port port) => new LoanBox { port = port, island = Pledges.Island(port), region = MarketEntry.Reputations.Account(port) };
    }

    internal static class Pledges
    {
        private sealed class BerthPose { internal Transform island; internal Vector3 offset, real; internal Quaternion rotation; }
        private static readonly Dictionary<PurchasableBoat, BerthPose> berths = new Dictionary<PurchasableBoat, BerthPose>();
        private static PurchasableBoat[] cache; private static int cacheFrame = -1;
        private static int[] cacheIndex = new int[0];
        private static readonly List<PurchasableBoat> found = new List<PurchasableBoat>(); private static readonly List<int> foundIndex = new List<int>();
        internal static PurchasableBoat[] All()
        {
            if (cache != null && cacheFrame == Time.frameCount) return cache;
            cacheFrame = Time.frameCount;
            var objects = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentObjects() : null;
            if (objects == null) return cache = new PurchasableBoat[0];
            found.Clear(); foundIndex.Clear();
            foreach (var o in objects)
            {
                if (!o || o.sceneIndex <= 0) continue;
                var b = o.GetComponent<PurchasableBoat>(); if (!b) continue;
                found.Add(b); foundIndex.Add(o.sceneIndex);
            }
            bool same = cache != null && cache.Length == found.Count && cacheIndex.Length == found.Count;
            for (int i = 0; same && i < found.Count; i++) same = ReferenceEquals(cache[i], found[i]) && cacheIndex[i] == foundIndex[i];
            if (!same) { cache = found.ToArray(); cacheIndex = foundIndex.ToArray(); }
            return cache;
        }
        internal static PurchasableBoat Find(int index) => All().FirstOrDefault(b => Index(b) == index);
        internal static int Index(PurchasableBoat b) => b.GetComponent<SaveableObject>().sceneIndex;
        internal static bool IsShip(PurchasableBoat b) => b && !b.isHouse && b.GetComponent<BoatRefs>();
        internal static bool Owned(PurchasableBoat b) => b && b.GetComponent<SaveableObject>().extraSetting;
        internal static bool Sunk(PurchasableBoat b) { var damage = b ? b.GetComponent<BoatDamage>() : null; return damage && damage.sunk; }
        internal static int RentedFrom(PurchasableBoat b) => Rentals.RegionOf(b);
        internal static IEnumerable<PurchasableBoat> OwnShips() => All().Where(b => IsShip(b) && Owned(b) && RentedFrom(b) < 0 && !Sunk(b));
        internal static int HouseRegion(int index) { var house = Content.House(index); return house != null ? house.Region : -1; }
        internal static string Name(int index)
        {
            var hull = Content.Hull(index); if (hull != null) return hull.Name;
            var house = Content.House(index); if (house != null) return house.Name;
            var boat = Find(index); return boat ? ShipName(boat.name, Content.HullList) : "ship " + index;
        }
        internal static string ShipName(string objectName, IReadOnlyList<HullRow> rows)
        {
            string bare = objectName.Replace("(Clone)", "").Trim();
            for (int i = 0; i < rows.Count; i++) if (rows[i].Object.Length > 0 && rows[i].Object == bare) return rows[i].Name;
            return ModdedName(objectName);
        }
        internal static string ModdedName(string name)
        {
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\(Clone\)|\(\d+\)", "").Replace("BOAT ", "").Trim();
            if (name == "happybayboat") return "Happy Bay boat";
            if (name == "DNG Cutter") return "Dinghy cutter";
            if (name == "Shroud Large") return "Clipper";
            if (name == "Shroud Small") return "Sh'ba";
            return name.Length > 1 && name.ToUpperInvariant() == name ? name.Substring(0, 1) + name.Substring(1).ToLowerInvariant() : name;
        }
        internal static Transform Island(Component c)
        {
            if (!c || Refs.islands == null) return null;
            var scenery = c.GetComponentInParent<IslandSceneryScene>(); var horizon = c.GetComponentInParent<IslandHorizon>();
            int index = scenery ? scenery.parentIslandIndex : horizon ? horizon.islandIndex : -1;
            return index >= 0 && index < Refs.islands.Length ? Refs.islands[index] : null;
        }
        internal static Port PortOf(Transform island) =>
            island && Port.ports != null ? Port.ports.FirstOrDefault(p => p && Rules.LookupPort(p.portIndex) && Island(p) == island) : null;
        internal static Transform MooredTo(PickupableBoatMooringRope r)
        {
            if (!r || !r.IsMoored()) return null;
            var spring = Fields.Get<SpringJoint>(r, "mooredToSpring");
            return spring ? spring.transform : null;
        }
        internal static bool CleatTaken(GPButtonDockMooring cleat)
        {
            var spring = cleat ? cleat.spring : null; if (!spring) return false;
            if (spring.connectedBody) return true;
            foreach (var b in All())
            {
                var ropes = b ? b.GetComponent<BoatMooringRopes>() : null; if (!ropes || ropes.ropes == null) continue;
                foreach (var r in ropes.ropes) if (r && r.IsMoored() && Fields.Get<SpringJoint>(r, "mooredToSpring") == spring) return true;
            }
            return false;
        }
        internal static bool TiedAt(PurchasableBoat b, Transform island)
        {
            var ropes = b ? b.GetComponent<BoatMooringRopes>() : null;
            return ropes && island && ropes.ropes.Any(r => { var cleat = MooredTo(r); return cleat && Island(cleat) == island; });
        }
        internal static Transform TiedPort(PurchasableBoat b)
        {
            var ropes = b ? b.GetComponent<BoatMooringRopes>() : null; if (!ropes) return null;
            foreach (var r in ropes.ropes)
            {
                var cleat = MooredTo(r);
                if (cleat) { var island = Island(cleat); if (island && PortOf(island)) return island; }
            }
            return null;
        }
        internal static bool TieTo(PurchasableBoat b, Transform cleat)
        {
            var ropes = b ? b.GetComponent<BoatMooringRopes>() : null; var button = cleat ? cleat.GetComponent<GPButtonDockMooring>() : null;
            if (!ropes || !button) return false;
            if (CleatTaken(button))
            {
                var island = Island(cleat);
                button = island ? island.GetComponentsInChildren<GPButtonDockMooring>().Where(c => c != button && (c.transform.position - cleat.position).sqrMagnitude < 900 && !CleatTaken(c))
                    .OrderBy(c => (c.transform.position - cleat.position).sqrMagnitude).FirstOrDefault() : null;
                if (!button) return false;
            }
            var rope = ropes.ropes.Where(r => r && !r.IsMoored()).OrderBy(r => (r.transform.position - button.transform.position).sqrMagnitude).FirstOrDefault();
            if (!rope) return false;
            rope.MoorTo(button); return true;
        }
        private static readonly HashSet<PurchasableBoat> waiting = new HashSet<PurchasableBoat>();
        internal static bool HomeCleats(PurchasableBoat b, out Transform front, out Transform back)
        {
            var spot = ShuffleSpots.Of(b); var r = spot == null && b ? b.GetComponent<BoatMooringRopes>() : null;
            front = spot != null ? spot.front : r ? r.mooringFront : null; back = spot != null ? spot.back : r ? r.mooringBack : null;
            return front && back;
        }
        internal static bool CleatsUp(PurchasableBoat b)
        {
            bool Up(Transform c) => c.gameObject.activeInHierarchy && Mathf.Abs(c.position.y - b.transform.position.y) < 15;
            return HomeCleats(b, out var front, out var back) && Up(front) && Up(back);
        }
        internal static void TieHome(PurchasableBoat b)
        {
            if (!HomeCleats(b, out var front, out var back)) return;
            if (!b.gameObject.activeInHierarchy || !CleatsUp(b)) { waiting.Add(b); return; }
            waiting.Remove(b); TieTo(b, front); TieTo(b, back);
        }
        internal static void TieWaiting()
        {
            foreach (var b in waiting.ToArray())
            {
                var r = b ? b.GetComponent<BoatMooringRopes>() : null;
                if (!r || Owned(b) || r.ropes.Any(x => x && x.IsMoored())) { waiting.Remove(b); continue; }
                if (CleatsUp(b)) TieHome(b);
            }
        }
        internal static bool BerthTaken(PurchasableBoat b, Vector3 berth) =>
            All().Any(s => s != b && IsShip(s) && (s.transform.position - berth).sqrMagnitude < 100);
        internal static void HomeLater(PurchasableBoat b) { if (b && !World.State.homeLater.Contains(Index(b))) World.State.homeLater.Add(Index(b)); }
        internal static bool GoingHomeLater(PurchasableBoat b) => b && World.State.homeLater.Contains(Index(b));
        internal static void SendHomeLater()
        {
            if (!World.Ready || World.Loading || GameState.currentlyLoading || World.State.homeLater.Count == 0) return;
            if (ForcedMove.Busy || GameState.recovering) return;
            var player = Refs.observerMirror ? Refs.observerMirror.transform.position : Vector3.zero;
            foreach (int index in World.State.homeLater.ToArray())
            {
                var b = Find(index);
                if (!b || Owned(b) || !Berth(b, out var berth, out _)) { World.State.homeLater.Remove(index); continue; }
                if (BerthTaken(b, berth) || (berth - player).sqrMagnitude < 1e6f || (b.transform.position - player).sqrMagnitude < 1e6f) continue;
                World.State.homeLater.Remove(index); ForcedMove.Home(b);
            }
        }
        internal static void RecordBerths()
        {
            var shift = FloatingOriginManager.instance ? FloatingOriginManager.instance.outCurrentOffset : Vector3.zero;
            foreach (var b in All())
                if (IsShip(b) && !Owned(b) && !berths.ContainsKey(b) && World.State.seized.All(s => s.pledge != Index(b)))
                {
                    var p = b.transform.position; var island = NearestIsland(p);
                    berths[b] = new BerthPose { island = island, offset = island ? p - island.position : Vector3.zero, real = p - shift, rotation = b.transform.rotation };
                }
        }
        internal static Transform NearestIsland(Vector3 p)
        {
            Transform best = null; float nearest = float.MaxValue;
            if (Refs.islands != null)
                for (int i = 1; i < Refs.islands.Length; i++)
                {
                    var t = Refs.islands[i]; if (!t) continue;
                    float dx = t.position.x - p.x, dz = t.position.z - p.z, d = dx * dx + dz * dz;
                    if (d < nearest) { nearest = d; best = t; }
                }
            return best;
        }
        internal static bool Berth(PurchasableBoat b, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero; rotation = Quaternion.identity;
            if (!b || !berths.TryGetValue(b, out var pose)) return false;
            position = pose.real + (FloatingOriginManager.instance ? FloatingOriginManager.instance.outCurrentOffset : Vector3.zero);
            if (pose.island) { position.x = pose.island.position.x + pose.offset.x; position.z = pose.island.position.z + pose.offset.z; }
            rotation = pose.rotation;
            var spot = ShuffleSpots.Of(b);
            if (spot != null)
            {
                var at = spot.island.TransformPoint(spot.at); position.x = at.x; position.z = at.z;
                rotation = Quaternion.Euler(0, spot.island.eulerAngles.y + spot.yaw, 0);
            }
            return true;
        }
        internal static GPButtonPurchaseBoat SaleButton(PurchasableBoat b)
        {
            var sign = b ? Fields.Get<GameObject>(b, "purchaseUI") : null;
            return sign ? sign.GetComponentInChildren<GPButtonPurchaseBoat>(true) : null;
        }
        internal static void ShowSale(PurchasableBoat b)
        {
            var sign = Fields.Get<GameObject>(b, "purchaseUI"); if (sign) sign.SetActive(!Owned(b));
            var button = SaleButton(b); if (button && button.priceText) button.priceText.text = "FOR SALE\n\n" + b.price + " gold";
        }
        internal static void Unown(PurchasableBoat b)
        {
            var ropes = b.GetComponent<BoatMooringRopes>();
            if (ropes && ropes.GetAnchorController()) ropes.GetAnchorController().ResetAnchor();
            b.GetComponent<SaveableObject>().extraSetting = false;
            ShowSale(b);
            if (GameState.lastOwnedBoat == b.transform) GameState.lastOwnedBoat = OwnShips().Select(s => s.transform).FirstOrDefault();
        }
        internal static bool BackOnSale(int index)
        {
            var b = Find(index); if (!IsShip(b) || !Owned(b)) return false;
            Unown(b); HomeLater(b);
            return true;
        }
    }

    internal static class Bottomry
    {
        internal static bool Valid(BottomryLoan l) => l != null && l.id > 0 && l.pledge > 0 && Rules.RegionIndex(l.region) && Rules.RegionIndex(l.currency) &&
            l.principal > 0 && l.baseRate > 0 && l.baseRate <= 1 && l.dueDay >= l.startDay;
        internal static string Name(int pledge) => Pledges.Name(pledge);
        internal static string Percent(double rate) => (rate * 100).ToString("0.#") + "%";
        internal static int DaysLate(BottomryLoan l) => Math.Max(0, GameState.day - l.dueDay);
        internal static double Rate(BottomryLoan l) => Rules.BottomryLateRate(l.baseRate, DaysLate(l));
        internal static int Owed(BottomryLoan l) => Rules.BottomryOwed(l.principal, Rate(l));
        internal static int RemoteCost(BottomryLoan l) => Rules.BottomryRemote(l.principal, Rate(l));
        internal static int BoxCost(BottomryLoan l, int boxRegion) => boxRegion == l.region ? Owed(l) : Rules.BottomryBoxOwed(l.principal, Rate(l));
        internal static IEnumerable<BottomryLoan> On(int pledge) => World.State.bottomry.Where(l => l.pledge == pledge);
        internal static bool Pledged(int pledge) => World.State.bottomry.Any(l => l.pledge == pledge);
        internal static SeizedPledge Seized(int pledge) => World.State.seized.FirstOrDefault(s => s.pledge == pledge);
        internal static int LocalCurrency(int region) => Rules.RegionCurrency(region);
        internal static int LocalPrincipal(PurchasableBoat b, int region) =>
            Rules.Round(2.0 * b.price / MarketEntry.Fx.State.smooth[MarketEntry.FxRules.GoldCurrency] * MarketEntry.Fx.State.smooth[LocalCurrency(region)]);
        internal static int Payout(int localPrincipal, int region, int currency)
        {
            int local = LocalCurrency(region); if (currency == local) return localPrincipal;
            double fee = MarketEntry.Fx.FeeAt(MarketEntry.FxRules.BoothFee(local, currency, MarketEntry.Reputations.Level(region), region == MarketEntry.Reputations.Chronos), region);
            double paid = Math.Floor(localPrincipal * MarketEntry.Fx.State.rates[currency] / MarketEntry.Fx.State.rates[local] * (1 - fee));
            return paid > int.MaxValue ? int.MaxValue : (int)paid;
        }

        internal static string FleetRefusal(int index, string name) => OfficeEntry.OfficeFleet.Kept(index) == 1 ? "The " + name + " trades in the fleet" : null;
        internal static string Refusal(PurchasableBoat b, LoanBox box, int currency)
        {
            if (!World.Ready || World.SaveBlocked) return "Economy unavailable";
            string region = BookUI.RegionName(box.region);
            if (MarketEntry.Reputations.Level(box.region) < 1) return "No loans: reputation 0 in " + region;
            if (LoanGate.Paused) return "Loans paused: " + LoanGate.Days(LoanGate.PauseDays) + " left (a ship sank)";
            var block = LoanGate.Default(box.region); if (block != null) return "No loans in " + region + " while your " + PlayerGold.GetCurrencyName(block.currency) + " are negative";
            if (PlayerGold.currency[currency] < 0) return "No loans while your " + PlayerGold.GetCurrencyName(currency) + " are negative";
            int index = Pledges.Index(b); string name = Name(index);
            if (World.State.burned.Contains(index)) return "The " + name + " can never be pledged again";
            if (World.State.bottomry.Any(l => l.pledge == index && l.region == box.region)) return "Already pledged in " + region;
            if (b.isHouse)
            {
                if (!Pledges.Owned(b)) return "Not your house";
                if (Pledges.HouseRegion(index) != box.region) return "A house is pledged in its own region only";
            }
            else
            {
                int rented = Pledges.RentedFrom(b);
                if (!Pledges.Owned(b)) return "Not your ship";
                var fleet = FleetRefusal(index, name); if (fleet != null) return fleet;
                if (Pledges.Sunk(b)) return "The " + name + " has sunk";
                if (!Pledges.TiedAt(b, box.island)) return "The " + name + " is not tied here";
                if (rented == box.region) return "Rented from " + region + ": can't be pledged here";
                if (!Pledged(index) && !Pledges.OwnShips().Any(s => s != b && !Pledged(Pledges.Index(s))))
                    return rented >= 0 ? "Keep one ship of your own unpledged" : "You need another free ship";
            }
            if (LocalPrincipal(b, box.region) <= 0) return "The " + name + " is worth nothing to lend on";
            return null;
        }
        internal static BottomryLoan Take(PurchasableBoat b, LoanBox box, int currency)
        {
            MarketEntry.Fx.AdvanceDay(GameState.day);
            var refusal = Refusal(b, box, currency); if (refusal != null) { Notice.Show(refusal); return null; }
            int level = MarketEntry.Reputations.Level(box.region), paid = Payout(LocalPrincipal(b, box.region), box.region, currency);
            if (paid <= 0) { Notice.Show("The " + Name(Pledges.Index(b)) + " is worth nothing to lend on"); return null; }
            if ((long)PlayerGold.currency[currency] + paid > int.MaxValue) { Notice.Show("Amount exceeds wallet limit"); return null; }
            var loan = new BottomryLoan { id = ++World.State.bottomryNextId, pledge = Pledges.Index(b), region = box.region, currency = currency, principal = paid,
                baseRate = Rules.BottomryRate(level), startDay = GameState.day, dueDay = GameState.day + Rules.BottomryTerm(level) };
            World.State.bottomry.Add(loan);
            Receive(currency, paid);
            return loan;
        }
        private static void Receive(int currency, int amount)
        {
            PlayerGold.currency[currency] += amount;
            if (DayLogs.instance) DayLogs.instance.dayLogs[currency].LogTransaction(amount, TransactionCategory.other);
            if (MoneyNotification.instance) MoneyNotification.instance.PlayNotif(amount, currency);
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            MarketEntry.Fx.Record(currency, amount, false, TradeSource.Cargo);
        }
        private static void Pay(int currency, int amount)
        {
            if (amount <= 0) return;
            PlayerGold.currency[currency] -= amount;
            if (DayLogs.instance) DayLogs.instance.dayLogs[currency].LogTransaction(-amount, TransactionCategory.other);
            if (MoneyNotification.instance) MoneyNotification.instance.PlayNotif(-amount, currency);
            MarketEntry.Fx.Record(currency, amount, true, TradeSource.Cargo);
        }

        internal static bool RepayRemote(BottomryLoan l)
        {
            if (l == null || !World.Ready || World.SaveBlocked || !World.State.bottomry.Contains(l)) return false;
            int cost = RemoteCost(l); string currency = PlayerGold.GetCurrencyName(l.currency);
            if (PlayerGold.currency[l.currency] < cost) { Notice.Show("Not enough " + currency + " to repay the " + Name(l.pledge)); return false; }
            Pay(l.currency, cost); World.State.bottomry.Remove(l); Reward(l);
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            return true;
        }
        private static void Reward(BottomryLoan l)
        {
            int level = MarketEntry.Reputations.Level(l.region);
            int rep = Rules.BottomryRep(level, MarketEntry.Reputations.Required(l.region, level), l.principal / Loans.Rate(l.currency), l.startDay, l.dueDay, GameState.day);
            if (rep > 0) MarketEntry.Reputations.Change(MarketEntry.Reputations.Gain(rep, MarketEntry.Reputations.Fame(l.region), l.region), l.region);
        }
        private static Shipyard[] yards;
        internal static void ForgetYards() => yards = null;
        internal static bool InShipyard(PurchasableBoat b)
        {
            if (!b || b.isHouse) return false;
            if (yards == null) yards = Resources.FindObjectsOfTypeAll<Shipyard>();
            foreach (var yard in yards)
            {
                if (!yard || !yard.gameObject.activeInHierarchy) continue;
                var inside = Fields.Get<List<GameObject>>(yard, "boatsInTrigger");
                if (inside != null && inside.Contains(b.gameObject)) return true;
            }
            return false;
        }
        internal static void RepayAtBox(BottomryLoan l, LoanBox box)
        {
            if (l == null || !World.Ready || World.SaveBlocked || !World.State.bottomry.Contains(l)) return;
            var pledge = Pledges.Find(l.pledge);
            if (InShipyard(pledge)) { Notice.Show("Move the " + Name(l.pledge) + " out of the shipyard first"); return; }
            int due = BoxCost(l, box.region), have = Math.Max(0, PlayerGold.currency[l.currency]);
            if (have >= due)
            {
                Pay(l.currency, due); World.State.bottomry.Remove(l); Reward(l);
                if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
                return;
            }
            int rest = Math.Max(0, Rules.Round(Owed(l) * (1 - (double)have / due)));
            Pay(l.currency, have); World.State.bottomry.Remove(l);
            Default(pledge, l, rest);
        }
        internal static int PriceIn(PurchasableBoat b, int currency) => Rules.Round(b.price / MarketEntry.Fx.State.smooth[MarketEntry.FxRules.GoldCurrency] * MarketEntry.Fx.State.smooth[currency]);
        internal static void Default(PurchasableBoat b, BottomryLoan l, int rest)
        {
            if (Rentals.Is(b)) { Rentals.TakenByLender(b, l, rest); return; }
            bool take = b && Pledges.Owned(b) && Seized(l.pledge) == null;
            int left = take ? rest - Math.Min(rest, PriceIn(b, l.currency)) : rest;
            if (take) Take(b, l.pledge);
            Charge(l, left);
            string owed = left > 0 ? left.ToString("N0") + " " + PlayerGold.GetCurrencyName(l.currency) : null;
            if (take) Notice.Show("The " + BookUI.RegionName(l.region) + " lender took the " + Name(l.pledge) + (owed != null ? ": " + owed + " still owed" : ""));
            else if (owed != null) Notice.Show("Bottomry on the " + Name(l.pledge) + ": " + owed + " charged");
        }
        internal static void Charge(BottomryLoan l, int amount)
        {
            if (amount <= 0) return;
            int paid = Math.Min(amount, Math.Max(0, PlayerGold.currency[l.currency]));
            if (paid > 0) MarketEntry.Fx.Record(l.currency, paid, true, TradeSource.Cargo);
            Loans.Debit(l.region, amount, l.currency);
            if (PlayerGold.currency[l.currency] < 0 && !World.State.defaults.Any(d => d.region == l.region && d.currency == l.currency))
                World.State.defaults.Add(new DefaultBlock { region = l.region, currency = l.currency });
        }
        private static void Take(PurchasableBoat b, int index)
        {
            if (Seized(index) == null) World.State.seized.Add(new SeizedPledge { pledge = index });
            ForcedMove.Release(b);
        }

        internal static void AdvanceDay(int day)
        {
            if (!World.Ready || World.Loading || World.SaveBlocked || Startup.BlocksGameplay || GameState.currentlyLoading) return;
            LoanGate.EndDefaults();
            if (World.State.bottomryDay == 0) World.State.bottomryDay = day;
            bool newDay = day > World.State.bottomryDay; World.State.bottomryDay = Math.Max(World.State.bottomryDay, day);
            if (newDay)
                foreach (var l in World.State.bottomry.OrderBy(x => x.dueDay))
                {
                    int left = l.dueDay - day, late = -left;
                    if (left == 1) Notice.Show("Bottomry: the " + Name(l.pledge) + " is due tomorrow (" + BookUI.RegionName(l.region) + ")");
                    else if (late >= 1 && late <= 9) Notice.Show("Bottomry: the " + Name(l.pledge) + " is " + LoanGate.Days(late) + " overdue, interest " + Percent(Rate(l)));
                    else if (late == 10) Notice.Show("Bottomry: last day before the " + Name(l.pledge) + " is seized");
                }
            if (!GameState.playing || GameState.recovering || ForcedMove.Moving || GameState.currentShipyard) return;
            bool due = false;
            foreach (var l in World.State.bottomry) if (day >= l.dueDay + 11) { due = true; break; }
            if (due) SeizeDue(day);
        }
        private static void SeizeDue(int day)
        {
            foreach (var l in World.State.bottomry.Where(x => day >= x.dueDay + 11).OrderBy(x => x.dueDay).ThenBy(x => x.id).ToArray())
            {
                if (!World.State.bottomry.Contains(l)) continue;
                int owed = Owed(l), paid = Math.Min(owed, Math.Max(0, PlayerGold.currency[l.currency]));
                Pay(l.currency, paid); World.State.bottomry.Remove(l);
                Default(Pledges.Find(l.pledge), l, owed - paid);
            }
        }
        internal static void Sinking(SaveableObject hull, List<ShipItem> ghosts = null)
        {
            if (!World.Ready || !hull) return;
            if (Rentals.IsIndex(hull.sceneIndex)) { Rentals.Sank(hull, ghosts); return; }
            int index = hull.sceneIndex; var loans = SunkLoans(index); if (loans.Length == 0) return;
            foreach (int region in loans.Select(l => l.region).Distinct())
            {
                int level = MarketEntry.Reputations.Level(region), rep = MarketEntry.Reputations.Required(region, Math.Max(0, level - Rules.SinkingLevels));
                MarketEntry.Reputations.Change(rep - MarketEntry.Reputations.Points(region), region);
            }
            foreach (var l in loans) World.State.bottomry.Remove(l);
            if (!World.State.burned.Contains(index)) World.State.burned.Add(index);
            LoanGate.StartPause();
            Notice.Show("The " + Name(index) + " sank: its Bottomry loans are cancelled");
        }
        internal static BottomryLoan[] SunkLoans(int index) => Seized(index) != null ? new BottomryLoan[0] : On(index).ToArray();
        internal static void Bankruptcy(int region)
        {
            foreach (var l in World.State.bottomry.Where(l => region < 0 || l.region == region).ToArray())
            {
                TakeBack(l); World.State.bottomry.Remove(l);
                if (!World.State.burned.Contains(l.pledge)) World.State.burned.Add(l.pledge);
                var b = Pledges.Find(l.pledge);
                if (b && Pledges.Owned(b) && Seized(l.pledge) == null) Take(b, l.pledge);
            }
        }
        internal static void TakeBack(BottomryLoan l) => Pay(l.currency, Math.Min(l.principal, Math.Max(0, PlayerGold.currency[l.currency])));
        internal static void BoughtBack(PurchasableBoat b)
        {
            var seized = Seized(Pledges.Index(b)); if (seized != null && Pledges.Owned(b)) World.State.seized.Remove(seized);
        }
        internal static void Loaded()
        {
            Pledges.RecordBerths();
            foreach (var seized in World.State.seized)
            {
                var b = Pledges.Find(seized.pledge); if (!b) continue;
                b.GetComponent<SaveableObject>().extraSetting = false;
                if (GameState.lastOwnedBoat == b.transform) GameState.lastOwnedBoat = null;
                Pledges.ShowSale(b);
                var ropes = b.GetComponent<BoatMooringRopes>();
                if (ropes && !ropes.ropes.Any(r => r && r.IsMoored()) && Rentals.NearBerth(b, 15)) Pledges.TieHome(b);
            }
        }
        internal static List<SaveableObject> MarkOwnedForSave()
        {
            var marked = new List<SaveableObject>();
            if (!World.Ready) return marked;
            foreach (var seized in World.State.seized)
            {
                var b = Pledges.Find(seized.pledge); var save = b ? b.GetComponent<SaveableObject>() : null;
                if (save && !save.extraSetting && !b.isHouse) { save.extraSetting = true; marked.Add(save); }
            }
            return marked;
        }
    }
    internal static class SeizedSavePatch
    {
        internal static void Prefix(out List<SaveableObject> __state) => __state = Bottomry.MarkOwnedForSave();
        internal static void Finalizer(List<SaveableObject> __state)
        { if (__state != null) foreach (var save in __state) if (save) save.extraSetting = false; }
    }
    [HarmonyPatch(typeof(GPButtonPurchaseBoat), "OnActivate")] internal static class BuyBackPatch
    {
        static void Finalizer(GPButtonPurchaseBoat __instance)
        {
            var b = __instance.boat;
            if (b && World.Ready && Pledges.Owned(b)) Bottomry.BoughtBack(b);
        }
    }
    [HarmonyPatch(typeof(BoatLocalItems), "CacheItemsOnSinking")] internal static class BottomrySinkingPatch
    {
        static void Prefix(BoatLocalItems __instance, out List<ShipItem> __state)
        {
            __state = null; var hull = __instance.GetComponent<SaveableObject>();
            if (!World.Ready || !hull || !Rentals.IsIndex(hull.sceneIndex) || !SaveLoadManager.instance) return;
            __state = SaveLoadManager.instance.GetCurrentPrefabs().Where(p => p && p.GetParentObject() == hull.sceneIndex).Select(p => p.GetComponent<ShipItem>()).Where(i => i).ToList();
        }
        static void Postfix(BoatLocalItems __instance, List<ShipItem> __state) => Bottomry.Sinking(__instance.GetComponent<SaveableObject>(), __state);
    }

    internal static class Steps
    {
        internal static IEnumerator Guarded(IEnumerator root, Action<Exception> failed)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(root);
            while (stack.Count > 0)
            {
                bool more; object current = null;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e)
                {
                    stack.Pop();
                    while (stack.Count > 0)
                        try { (stack.Pop() as IDisposable)?.Dispose(); } catch (Exception inner) { failed?.Invoke(inner); }
                    failed?.Invoke(e); yield break;
                }
                if (!more) stack.Pop();
                else if (current is IEnumerator nested) stack.Push(nested);
                else yield return current;
            }
        }
    }

    internal static class ForcedMove
    {
        internal static bool Busy, Moving;
        internal const string BlackScreen = "\n\n\nThey've come\nto take your debt";
        private sealed class Trip { internal PurchasableBoat ship; internal bool sunk, restore, dark; internal List<ShipItem> ghosts; }
        private static bool movePlayer;
        private static readonly List<Trip> trips = new List<Trip>();
        private static readonly MethodInfo disembark = AccessTools.Method(typeof(PlayerEmbarkerNew), "PlayerDisembark");
        internal static bool Aboard(PurchasableBoat b) => b && GameState.currentBoat && GameState.currentBoat.IsChildOf(b.transform);
        internal static void Release(PurchasableBoat b)
        {
            if (b.isHouse)
            {
                if (GameState.currentHouse && GameState.currentHouse.transform.IsChildOf(b.transform)) Plugin.Instance.StartCoroutine(Steps.Guarded(OutOfHouse(b), Failed));
                b.GetComponent<SaveableObject>().extraSetting = false; Pledges.ShowSale(b);
                return;
            }
            bool player = Aboard(b);
            Pledges.Unown(b);
            bool stays = Pledges.TiedPort(b) != null;
            Queue(player, stays ? null : b);
        }
        internal static void Queue(bool player, PurchasableBoat ship, bool sunk = false, bool restore = false, List<ShipItem> ghosts = null)
        {
            if (!player && !ship) return;
            movePlayer |= player;
            if (ship && trips.All(t => t.ship != ship)) trips.Add(new Trip { ship = ship, sunk = sunk, restore = restore, ghosts = ghosts, dark = true });
            if (!Busy) { Busy = true; Plugin.Instance.StartCoroutine(Steps.Guarded(Run(), Failed)); }
        }
        private static void Failed(Exception e) => Plugin.Log?.LogError("Forced move ended by an error: " + e);
        private static IEnumerator Run()
        {
            bool faded = false;
            try
            {
                yield return null;
                Moving = true;
                while (movePlayer || trips.Count > 0)
                {
                    bool player = movePlayer; var ships = trips.ToArray(); movePlayer = false; trips.Clear();
                    if (CurrencyExchangeUI.instance && CurrencyExchangeUI.instance.uiActive) CurrencyExchangeUI.instance.CloseUI();
                    RentalPanel.Close();
                    if (GameState.sleeping && Sleep.instance) Sleep.instance.WakeUp();
                    faded = true; SetText(BlackScreen); yield return Blackout.FadeTo(1f, .3f);
                    if (player) yield return ToNearestShip();
                    foreach (var trip in ships) if (trip.ship) yield return ToBerth(trip);
                    yield return Blackout.FadeTo(0f, .3f); faded = false; SetText("");
                }
            }
            finally
            {
                Busy = false; Moving = false; movePlayer = false; trips.Clear(); SetText("");
                if (faded && Plugin.Instance) Plugin.Instance.StartCoroutine(Blackout.FadeTo(0f, .3f));
            }
        }
        private static void SetText(string text) { if (Sleep.instance && Sleep.instance.recoveryText) Sleep.instance.recoveryText.text = text; }
        internal static IEnumerator ToNearestShip()
        {
            var view = Refs.observerMirror ? Refs.observerMirror.transform : null; var body = Refs.charController ? Refs.charController.transform : null;
            if (!view || !body) yield break;
#pragma warning disable SW058, SW003, SW005
            var ship = Pledges.OwnShips().Where(s => !(GameState.currentBoat && GameState.currentBoat.IsChildOf(s.transform)))
                .OrderBy(s => (s.transform.position - view.position).sqrMagnitude).FirstOrDefault();
            var port = ship ? null : NearestRecoveryPort(view.position);
            if (!ship && !port) yield break;
            Vector3 Target() => ship ? DropPoint(ship) : port.position;
            bool recovering = GameState.recovering; GameState.recovering = true;
            try
            {
                if (GameState.currentBoat)
                {
                    var embarker = UnityEngine.Object.FindObjectOfType<PlayerEmbarkerNew>();
                    if (embarker && disembark != null) disembark.Invoke(embarker, null);
                }
                PutBody(Target() + Vector3.up * 200);
                for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
                yield return new WaitForSecondsRealtime(.5f);
                for (float waited = 0; GameState.loadingScenes > 0 && waited < 30; waited += Time.unscaledDeltaTime) yield return null;
                for (int frame = 0; ship && frame < 60 && !ship.gameObject.activeInHierarchy; frame++) yield return null;
                if (ship && !ship.gameObject.activeInHierarchy)
                {
                    var horizon = ship.GetComponentInChildren<BoatHorizon>(true);
                    if (horizon) horizon.transform.parent.gameObject.SetActive(true);
                    yield return new WaitForFixedUpdate();
                }
                for (int i = 0; ship && i < 10 && DeckDrop(ship) == null; i++) yield return new WaitForFixedUpdate();
                PutBody(Target());
                if (!ship) body.rotation = port.rotation;
                yield return new WaitForSeconds(.5f);
                if (ship && GameState.playing)
                {
                    for (float waited = 0; waited < 1 && !Aboard(ship); waited += Time.deltaTime) yield return null;
                    if (!Aboard(ship)) { PutBody(Target()); yield return null; Board(ship); yield return new WaitForSeconds(.5f); }
                    if (!Aboard(ship)) { PutBody(ship.transform.position + Vector3.up * 10); yield return new WaitForSeconds(1f); }
                }
            }
            finally { GameState.recovering = recovering; }
#pragma warning restore SW058, SW003, SW005
        }
        private static void Board(PurchasableBoat ship)
        {
            var embarker = UnityEngine.Object.FindObjectOfType<PlayerEmbarkerNew>();
            var link = Link(ship); var trigger = link ? link.GetComponent<Collider>() : null;
            var deck = link ? link.walkCollider.GetComponentsInChildren<Collider>().FirstOrDefault(c => !c.isTrigger && c.transform != link.walkCollider) : null;
            if (!embarker || !trigger || !deck) return;
            embarker.ObserverTriggerEnter(trigger);
            embarker.OnTriggerEnter(deck);
        }
        private static void PutBody(Vector3 position)
        {
            var cc = Refs.charController; bool on = cc.enabled;
            cc.enabled = false; cc.transform.position = position; cc.enabled = on;
        }
        internal static Vector3 DropPoint(PurchasableBoat ship) => DeckDrop(ship) ?? ship.transform.position + Vector3.up * 10;
        private static Vector3? DeckDrop(PurchasableBoat ship)
        {
            var link = Link(ship);
            var walk = link ? link.walkCollider : null; var frame = link ? link.transform.parent : null;
#pragma warning disable SW058
            if (walk && frame)
                foreach (float d in new[] { 0f, 1.5f, 3f, 4.5f, 6f })
                    foreach (var at in d == 0 ? new[] { Vector2.zero } : new[] { new Vector2(d, 0), new Vector2(-d, 0), new Vector2(0, d), new Vector2(0, -d) })
                    {
                        var spot = Surface(walk, at.x, at.y); if (spot == null) continue;
                        var top = spot.Value; float y = walk.InverseTransformPoint(top.point).y;
                        bool flat = new[] { new Vector2(.4f, 0), new Vector2(-.4f, 0), new Vector2(0, .4f), new Vector2(0, -.4f) }
                            .All(o => { var s = Surface(walk, at.x + o.x, at.y + o.y); return s != null && s.Value.collider == top.collider && Mathf.Abs(walk.InverseTransformPoint(s.Value.point).y - y) <= .5f; });
                        if (flat) return frame.TransformPoint(walk.InverseTransformPoint(top.point)) + Vector3.up * 1.5f;
                    }
#pragma warning restore SW058
            return null;
        }
        private static BoatEmbarkCollider Link(PurchasableBoat ship) => ship.GetComponentsInChildren<BoatEmbarkCollider>(true)
            .Where(c => c.walkCollider).OrderBy(c => c.CompareTag("EmbarkColPlayer") ? 0 : 1).FirstOrDefault();
        private static RaycastHit? Surface(Transform walk, float x, float z)
        {
            var hits = Physics.RaycastAll(walk.TransformPoint(new Vector3(x, 15, z)), -walk.up, 40, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.transform.IsChildOf(walk)).OrderBy(h => h.distance).ToArray();
            return hits.Length > 0 ? hits[0] : (RaycastHit?)null;
        }
        internal static void Home(PurchasableBoat b) { if (b && Plugin.Instance) Plugin.Instance.StartCoroutine(ToBerth(new Trip { ship = b })); }
        private static Transform NearestRecoveryPort(Vector3 from)
        {
            var ports = Fields.Find(typeof(Recovery), "ports").GetValue(null) as List<RecoveryPort>;
            return ports?.Where(p => p).OrderBy(p => (p.transform.position - from).sqrMagnitude).Select(p => p.transform).FirstOrDefault();
        }
        private static IEnumerator OutOfHouse(PurchasableBoat house)
        {
            var spot = NearestRecoveryPort(house.transform.position); if (!spot) yield break;
            bool faded = true;
            try
            {
                yield return Blackout.FadeTo(1f, .3f);
                Refs.observerMirror.transform.position = spot.position; Refs.observerMirror.transform.rotation = spot.rotation;
                PutBody(spot.position); Refs.charController.transform.rotation = spot.rotation;
                yield return new WaitForFixedUpdate();
                yield return Blackout.FadeTo(0f, .3f); faded = false;
            }
            finally { if (faded && Plugin.Instance) Plugin.Instance.StartCoroutine(Blackout.FadeTo(0f, .3f)); }
        }
        private static IEnumerator ToBerth(Trip trip)
        {
            var b = trip.ship;
            if (trip.ghosts != null)
                foreach (var item in trip.ghosts)
                {
                    var save = item ? item.GetComponent<SaveablePrefab>() : null;
                    if (save && save.GetParentObject() == -3) item.DestroyItem();
                }
            var ropes = b.GetComponent<BoatMooringRopes>(); var damage = b.GetComponent<BoatDamage>();
            if (trip.restore && damage) damage.hullDamage = 0;
            bool known = Pledges.Berth(b, out var position, out var rotation);
            bool stay = !trip.sunk && (!known || trip.restore && Rentals.AtHomeCleats(b));
            if (!stay && known && !trip.sunk && Pledges.BerthTaken(b, position)) { Pledges.HomeLater(b); stay = true; }
            if (!stay)
            {
                bool recovering = GameState.recovering; if (trip.dark) GameState.recovering = true;
                try
                {
                    if (ropes) { ropes.UnmoorAllRopes(); if (ropes.GetAnchorController()) ropes.GetAnchorController().ResetAnchor(); }
                    if (damage) { damage.waterLevel = 0; damage.enabled = true; }
#pragma warning disable SW058
                    yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                    yield return new WaitForEndOfFrame(); yield return new WaitForEndOfFrame();
                    if (known && Pledges.Berth(b, out position, out rotation)) b.transform.position = position;
                    if (trip.sunk && damage)
                    {
                        var sinking = damage.GetSinkRotation();
                        if (sinking.x * sinking.x + sinking.y * sinking.y + sinking.z * sinking.z + sinking.w * sinking.w > .5f) b.transform.rotation = sinking;
                        var items = b.GetComponent<BoatLocalItems>(); if (items) items.SetItemsLoaded(false);
                    }
                    yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                    if (known) b.transform.rotation = rotation;
                    Pledges.TieHome(b); ShuffleSpots.Hold(b);
                    yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
#pragma warning restore SW058
                }
                finally { if (trip.dark) GameState.recovering = recovering; }
            }
            if (trip.restore) Rentals.Restore(b);
        }
    }

    public sealed class BottomryPage : MonoBehaviour
    {
        internal static Component OpenedFrom;
        private sealed class Row { internal PurchasableBoat pledge; internal BottomryLoan loan; }
        private CurrencyExchangeUI ui; private Transform root, top, bottom;
        private LoanAction tab; private TextMesh tabText, title, caption, note, terms, ribbon;
        private readonly LoanAction[] rowCards = new LoanAction[4]; private readonly MeshRenderer[] rowPlates = new MeshRenderer[4];
        private readonly TextMesh[,] rowTexts = new TextMesh[4, 3];
        private readonly TextMesh[] coins = new TextMesh[4];
        private LoanAction previous, next; private TextMesh previousLabel, nextLabel; private MeshRenderer ribbonPlate; private Material ribbonMaterial, ribbonShared; private Color ribbonColor;
        private readonly List<GameObject> hidden = new List<GameObject>(), shown = new List<GameObject>();
        private string ribbonOriginal; private Material normalRow, selectedRow;
        private List<Row> rows = new List<Row>(); private int selected, page, currency = -1;
        private int keptLoan = -1, keptPledge = -1;
        private bool paged;
        private int shownCost = -1;
        private float lockedUntil;
        private LoanBox box; private float timer; private bool ready;
        internal bool Open { get; private set; }
        internal static BottomryPage For(CurrencyExchangeUI ui) { var p = ui.GetComponent<BottomryPage>(); if (!p) { p = ui.gameObject.AddComponent<BottomryPage>(); p.ui = ui; } return p; }

        private void Build()
        {
            if (ready) return; ready = true;
            root = ui.transform; top = root.Find("panel  top (SELL)"); bottom = root.Find("panel bottom (BUY)");
            var exit = root.Find("button exit (1)");
            var tabObject = Instantiate(exit.gameObject, root); tabObject.name = "button bottomry tab";
            DestroyImmediate(tabObject.GetComponent<CurrencyExchangeUIButton>());
            tabObject.transform.localPosition = new Vector3(-.3521f, .0706f, -.3643f); tabObject.transform.localRotation = new Quaternion(-.706f, .038f, -.038f, .706f);
            tabObject.transform.localScale = new Vector3(1.8253f, 1.0116f, .9607f);
            tab = tabObject.AddComponent<LoanAction>(); tab.action = Toggle; tab.lookText = "Bottomry";
            tabText = tabObject.transform.Find("text").GetComponent<TextMesh>();
            tabText.transform.localPosition = new Vector3(.0376f, -.0069f, -.0196f); tabText.transform.localRotation = new Quaternion(0, 1, 0, 0);
            tabText.transform.localScale = new Vector3(.001658f, .00301f, .0051f); tabText.text = "Bottomry";

            var titleSource = top.Find("text currency name").GetComponent<TextMesh>();
            title = Clone(titleSource, top, "Bottomry ships title", new Vector3(.068f, 0, -.308f), titleSource.transform.localRotation, titleSource.transform.localScale);
            Hide(titleSource.gameObject);
            var card = top.Find("bg title").GetComponent<MeshRenderer>();
            normalRow = card.sharedMaterial; selectedRow = new Material(card.sharedMaterial) { color = new Color(.827f, .902f, .722f) };
            float[] rowZ = { -.10f, .04f, .18f, .32f };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var plate = Instantiate(card.gameObject, top); plate.name = "Bottomry row " + i;
                plate.transform.localPosition = new Vector3(.0879f, 0, rowZ[i]); plate.transform.localRotation = new Quaternion(-.5f, .5f, -.5f, .5f);
                plate.transform.localScale = new Vector3(15.5465f, 5.0425f, 5.1951f);
                if (!plate.GetComponent<Collider>()) plate.AddComponent<BoxCollider>();
                rowCards[i] = plate.AddComponent<LoanAction>(); rowCards[i].action = () => Select(page * 4 + index); rowCards[i].lookText = "Select";
                rowPlates[i] = plate.GetComponent<MeshRenderer>(); shown.Add(plate);
                var scale = new Vector3(.012972f, .014444f, .0157f);
                rowTexts[i, 0] = Clone(titleSource, top, "Bottomry row name", new Vector3(.068f, -.66f, rowZ[i]), titleSource.transform.localRotation, scale, TextAnchor.MiddleLeft, TextAlignment.Left);
                rowTexts[i, 1] = Clone(titleSource, top, "Bottomry row value", new Vector3(.068f, -.02f, rowZ[i]), titleSource.transform.localRotation, scale, TextAnchor.MiddleCenter, TextAlignment.Center);
                rowTexts[i, 2] = Clone(titleSource, top, "Bottomry row state", new Vector3(.068f, .66f, rowZ[i]), titleSource.transform.localRotation, scale, TextAnchor.MiddleRight, TextAlignment.Right);
                float[] widths = { .42f, .40f, .44f };
                for (int c = 0; c < 3; c++) { var fit = rowTexts[i, c].gameObject.AddComponent<LoanTextFit>(); fit.originalScale = rowTexts[i, c].transform.localScale; fit.maxWidth = widths[c]; }
            }
#pragma warning disable SW014
            var amount = top.GetComponentsInChildren<CurrencyExchangeUIButton>(true).First(MarketEntry.FxQuantityButton.IsAmountButton);
#pragma warning restore SW014
            previous = Arrow(amount, new Vector3(.119f, -.86f, -.24f), "<", () => { page = Math.Max(0, page - 1); paged = true; Refresh(); }, out previousLabel);
            next = Arrow(amount, new Vector3(.119f, .86f, -.24f), ">", () => { page++; paged = true; Refresh(); }, out nextLabel);

            var captionSource = bottom.Find("text currency name (1)").GetComponent<TextMesh>();
            caption = Clone(captionSource, bottom, "Bottomry caption", new Vector3(.067f, 0, .313f), captionSource.transform.localRotation, captionSource.transform.localScale);
            note = Clone(captionSource, bottom, "Bottomry note", new Vector3(.067f, 0, -.30f), captionSource.transform.localRotation, new Vector3(.010152f, .011304f, .0157f));
            Hide(captionSource.gameObject);
            for (int c = 0; c < 4; c++)
            {
                var source = top.Find("money icon (" + (c + 1) + ")").GetChild(0).GetComponent<TextMesh>();
                var coin = bottom.Find("money icon (" + (c + 1) + ")");
                coins[c] = Clone(source, coin, "Bottomry coin", source.transform.localPosition, source.transform.localRotation, source.transform.localScale);
                var fit = coins[c].gameObject.AddComponent<LoanTextFit>(); fit.originalScale = coins[c].transform.localScale;
                fit.maxWidth = BookUI.MeasureLine(coins[c], "88888");
            }
            var priceSource = root.Find("text price info").GetComponent<TextMesh>();
            terms = Clone(priceSource, root, "Bottomry terms", priceSource.transform.localPosition, priceSource.transform.localRotation, priceSource.transform.localScale);
            Hide(priceSource.gameObject);
            var confirm = root.Find("button confirm"); ribbon = confirm.Find("text").GetComponent<TextMesh>(); ribbonOriginal = ribbon.text;
            ribbonPlate = confirm.GetComponent<MeshRenderer>(); ribbonShared = ribbonPlate.sharedMaterial; ribbonMaterial = new Material(ribbonShared); ribbonColor = ribbonMaterial.HasProperty("_Color") ? ribbonMaterial.color : Color.white;
            foreach (var name in new[] { "money icon (1)", "money icon (2)", "money icon (3)", "money icon (4)", "text (buttons) (1)" }) Hide(top.Find(name).gameObject);
            Hide(bottom.Find("text (buttons)").gameObject);
            foreach (var panel in new[] { top, bottom })
                foreach (Transform child in panel)
                    if (child.name == "button amount" || child.name.StartsWith("Exchange amount", StringComparison.Ordinal)) Hide(child.gameObject);
            foreach (var name in new[] { "bg (center) alt", "text (amount)", "text (arrow" }) Hide(root.Find(name).gameObject);
            foreach (var go in shown) go.SetActive(false);
        }
        private TextMesh Clone(TextMesh source, Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale,
            TextAnchor? anchor = null, TextAlignment? alignment = null)
        {
            var copy = GameText.Bare(source.gameObject, parent, name);
            copy.transform.localPosition = position; copy.transform.localRotation = rotation; copy.transform.localScale = scale;
            var text = copy.GetComponent<TextMesh>(); if (anchor.HasValue) text.anchor = anchor.Value; if (alignment.HasValue) text.alignment = alignment.Value;
            text.text = ""; shown.Add(copy); return text;
        }
        private LoanAction Arrow(CurrencyExchangeUIButton source, Vector3 position, string label, Action action, out TextMesh text)
        {
            var copy = Instantiate(source.gameObject, top); copy.name = "Bottomry page " + label;
            foreach (var extra in copy.GetComponents<Component>()) if (extra is CurrencyExchangeUIButton || extra is FxQuantityButton) DestroyImmediate(extra);
            copy.transform.localPosition = position; copy.transform.localScale = source.transform.localScale * .8f;
            var button = copy.AddComponent<LoanAction>(); button.action = action; button.lookText = label == "<" ? "Previous" : "Next";
            text = Clone(rowTexts[0, 1], top, "Bottomry page label " + label, new Vector3(.05f, position.y, position.z), rowTexts[0, 1].transform.localRotation, rowTexts[0, 1].transform.localScale);
            text.text = label; shown.Add(copy); return button;
        }
        private void Hide(GameObject go) { if (go && !hidden.Contains(go)) hidden.Add(go); }

        internal void Opened(Component chest)
        {
            Build(); box = LoanBox.Of(chest, MarketEntry.FxBooth.For(ui).region);
            tab.gameObject.SetActive(World.Ready && OfficeEntry.OfficeBox.HouseOf(chest) == 0);
            if (Open) ShowExchange();
        }
        internal void Closed() { if (Open) ShowExchange(); }
        private void Toggle() { if (Open) ShowExchange(); else ShowPage(); }
        private void ShowPage()
        {
            if (!World.Ready || box == null) return;
            Bottomry.ForgetYards();
            Open = true; tabText.text = "Exchange"; tab.lookText = "Exchange";
            foreach (var panel in new[] { top, bottom }) foreach (Transform child in panel) if (child.name.StartsWith("Exchange amount", StringComparison.Ordinal)) Hide(child.gameObject);
            foreach (var go in hidden) if (go) go.SetActive(false);
            foreach (var go in shown) if (go) go.SetActive(true);
            ribbonPlate.sharedMaterial = ribbonMaterial; selected = 0; page = 0; currency = -1; keptLoan = keptPledge = -1;
            Refresh();
        }
        private void ShowExchange()
        {
            Open = false; tabText.text = "Bottomry"; tab.lookText = "Bottomry";
            foreach (var go in shown) if (go) go.SetActive(false);
            foreach (var go in hidden) if (go) go.SetActive(true);
            ribbon.text = ribbonOriginal; ribbonMaterial.color = ribbonColor; ribbonPlate.sharedMaterial = ribbonShared;
            Outline(Fields.Get<int>(ui, "currentBuyCurrency"));
            ui.RefreshUI();
        }
        private void Update()
        {
            if (!Open || !ui.uiActive) return;
            timer -= Time.unscaledDeltaTime; if (timer <= 0) { timer = .5f; Refresh(); }
        }
        private void Select(int index) { selected = index; currency = -1; keptLoan = keptPledge = -1; Refresh(); }
        internal void Coin(int index)
        {
            if (selected >= rows.Count || rows[selected].loan != null) return;
            currency = index; Refresh();
        }
        private void Outline(int c)
        {
            var outline = Fields.Get<Transform>(ui, "buttonOutlineBuy"); var coin = bottom.Find("money icon (" + (c + 1) + ")");
            if (!outline || !coin) return;
            outline.parent = coin; outline.localPosition = new Vector3(0, 0, outline.localPosition.z);
        }

        private bool Rows()
        {
            var list = new List<Row>();
            foreach (var b in Pledges.All().Where(b => Pledges.Owned(b) && !World.State.bottomry.Any(l => l.pledge == Pledges.Index(b) && l.region == box.region)))
            {
                if (b.isHouse ? Pledges.HouseRegion(Pledges.Index(b)) == box.region : Pledges.IsShip(b) && Pledges.TiedAt(b, box.island)) list.Add(new Row { pledge = b });
            }
            list = list.OrderBy(r => r.pledge.isHouse).ThenBy(r => Pledges.Name(Pledges.Index(r.pledge))).ToList();
            list.AddRange(World.State.bottomry.OrderBy(l => l.dueDay).ThenBy(l => l.id).Select(l => new Row { loan = l, pledge = Pledges.Find(l.pledge) }));
            rows = list;
            int found = keptLoan >= 0 ? rows.FindIndex(r => r.loan != null && r.loan.id == keptLoan) : -1;
            if (found < 0 && keptPledge >= 0) found = rows.FindIndex(r => r.loan == null && r.pledge && Pledges.Index(r.pledge) == keptPledge);
            if (found >= 0) selected = found;
            if (selected >= rows.Count) selected = Math.Max(0, rows.Count - 1);
            return found >= 0;
        }
        private void Remember()
        {
            var row = selected < rows.Count ? rows[selected] : null;
            keptLoan = row?.loan != null ? row.loan.id : -1;
            keptPledge = row == null ? -1 : row.loan != null ? row.loan.pledge : row.pledge ? Pledges.Index(row.pledge) : -1;
        }
        internal void Refresh()
        {
            if (!Open || box == null) return;
            bool kept = Rows();
            if (kept && !paged) page = selected / 4;
            paged = false;
            int pages = Math.Max(1, (rows.Count + 3) / 4); page = Mathf.Clamp(page, 0, pages - 1);
            if (selected / 4 != page && rows.Count > 0) selected = Math.Min(rows.Count - 1, page * 4);
            Remember();
            string region = BookUI.RegionName(box.region);
            for (int i = 0; i < 4; i++)
            {
                int n = page * 4 + i; bool exists = n < rows.Count;
                rowCards[i].gameObject.SetActive(exists); rowPlates[i].sharedMaterial = n == selected ? selectedRow : normalRow;
                for (int c = 0; c < 3; c++) rowTexts[i, c].text = "";
                if (!exists) continue;
                var row = rows[n]; int index = row.loan != null ? row.loan.pledge : Pledges.Index(row.pledge);
                rowTexts[i, 0].text = Pledges.Name(index);
                if (row.loan != null)
                {
                    int left = row.loan.dueDay - GameState.day;
                    rowTexts[i, 1].text = "pledged: " + BookUI.RegionName(row.loan.region);
                    rowTexts[i, 2].text = left >= 0 ? "due day " + row.loan.dueDay : LoanGate.Days(-left) + " late";
                }
                else
                {
                    var regions = World.State.bottomry.Where(l => l.pledge == index).Select(l => BookUI.RegionName(l.region)).ToArray();
                    rowTexts[i, 1].text = regions.Length > 0 ? "pledged: " + string.Join(", ", regions) : row.pledge.price + " gold";
                    rowTexts[i, 2].text = row.pledge.isHouse ? "house" : "tied here";
                }
            }
            previous.gameObject.SetActive(page > 0); next.gameObject.SetActive(page < pages - 1);
            previousLabel.gameObject.SetActive(page > 0); nextLabel.gameObject.SetActive(page < pages - 1);
            string status = null, header = box.PortName + " · " + region + " reputation " + MarketEntry.Reputations.Level(box.region);
            bool can = false;
            if (rows.Count == 0)
            {
                status = MarketEntry.Reputations.Level(box.region) < 1 ? "No loans: reputation 0 in " + region : "No ship of yours is tied here";
                caption.text = "\nLOAN"; note.text = ""; terms.text = ""; for (int c = 0; c < 4; c++) coins[c].text = ""; shownCost = -1;
                ribbon.text = "Take loan";
            }
            else if (rows[selected].loan == null)
            {
                var b = rows[selected].pledge; int index = Pledges.Index(b), local = Bottomry.LocalCurrency(box.region);
                if (currency < 0) currency = local;
                int principal = Bottomry.LocalPrincipal(b, box.region), level = MarketEntry.Reputations.Level(box.region);
                for (int c = 0; c < 4; c++) coins[c].text = Bottomry.Payout(principal, box.region, c).ToString();
                int paid = Bottomry.Payout(principal, box.region, currency); double rate = Rules.BottomryRate(level); int term = Rules.BottomryTerm(level);
                shownCost = paid;
                caption.text = "Loan paid in " + PlayerGold.GetCurrencyName(currency) + "\nLOAN";
                note.text = "own currency: no fee · others: exchange rate";
                terms.text = Pledges.Name(index) + "\nloan " + paid + "\n" + PlayerGold.GetCurrencyName(currency) + (level >= 1 ?
                    "\ninterest " + Bottomry.Percent(rate) + "\nrepay " + Rules.BottomryOwed(paid, rate) + "\nwithin " + term + " days\n(day " + (GameState.day + term) + ")" : "");
                status = Bottomry.Refusal(b, box, currency); can = status == null;
                ribbon.text = "Take loan"; Outline(currency);
            }
            else
            {
                var l = rows[selected].loan;
                int due = Bottomry.BoxCost(l, box.region), have = PlayerGold.currency[l.currency], left = l.dueDay - GameState.day;
                for (int c = 0; c < 4; c++) coins[c].text = PlayerGold.currency[c].ToString();
                caption.text = "Repay in " + PlayerGold.GetCurrencyName(l.currency) + "\nREPAY";
                note.text = l.region == box.region ? "a loan is repaid in the currency it was taken in" : "outside " + BookUI.RegionName(l.region) + ": 10% more interest";
                terms.text = Pledges.Name(l.pledge) + "\nowed " + due + "\n" + PlayerGold.GetCurrencyName(l.currency) + "\ndue day " + l.dueDay +
                    "\n" + (left >= 0 ? LoanGate.Days(left) + " left" : LoanGate.Days(-left) + " late") + "\ninterest " +
                    Bottomry.Percent(Bottomry.Rate(l) + (l.region == box.region ? 0 : Rules.BottomryBoxExtra)) + "\nyou have " + have;
                if (Bottomry.InShipyard(rows[selected].pledge)) status = "Move the " + Pledges.Name(l.pledge) + " out of the shipyard first";
                can = status == null;
                bool taken = rows[selected].pledge && !Pledges.Owned(rows[selected].pledge);
                ribbon.text = have >= due ? "Repay" : taken ? "Pay " + Math.Max(0, have) + ", owe the rest" : "Pay " + Math.Max(0, have) + " & lose " + (rows[selected].pledge && rows[selected].pledge.isHouse ? "house" : "ship");
                shownCost = due;
                Outline(l.currency);
            }
            title.text = "SHIPS\n" + (status ?? header);
            ribbonMaterial.color = can ? ribbonColor : ribbonColor * .55f + new Color(0, 0, 0, ribbonColor.a * .45f);
        }
        internal void Confirm()
        {
            if (!Open || box == null || selected >= rows.Count) return;
            if (Time.unscaledTime < lockedUntil) return;
            var row = rows[selected];
            MarketEntry.Fx.AdvanceDay(GameState.day);
            int now = row.loan == null ? (row.pledge ? Bottomry.Payout(Bottomry.LocalPrincipal(row.pledge, box.region), box.region, currency < 0 ? Bottomry.LocalCurrency(box.region) : currency) : -1)
                : Bottomry.BoxCost(row.loan, box.region);
            if (now != shownCost) { Notice.Show("Terms changed: check and confirm again"); Refresh(); return; }
            if (row.loan == null)
            {
                if (Bottomry.Take(row.pledge, box, currency < 0 ? Bottomry.LocalCurrency(box.region) : currency) != null)
                { selected = 0; currency = -1; keptLoan = keptPledge = -1; lockedUntil = Time.unscaledTime + BookUI.ClickLock; }
            }
            else if (Bottomry.InShipyard(row.pledge)) Notice.Show("Move the " + Pledges.Name(row.loan.pledge) + " out of the shipyard first");
            else { Bottomry.RepayAtBox(row.loan, box); lockedUntil = Time.unscaledTime + BookUI.ClickLock; }
            Refresh();
        }
    }
    internal static class BottomryPageClickPatch
    {
        internal static bool Prefix(CurrencyExchangeUIButton __instance)
        {
            string function = Fields.Get<object>(__instance, "function").ToString();
            if (function == "openUI") { BottomryPage.OpenedFrom = __instance; return true; }
            var ui = CurrencyExchangeUI.instance; var page = ui ? ui.GetComponent<BottomryPage>() : null;
            if (!page || !page.Open) return true;
            if (function == "selectBuyCurrency") page.Coin(Fields.Get<int>(__instance, "index"));
            else if (function == "confirm") page.Confirm();
            else if (function == "exit") return true;
            return false;
        }
    }
    internal static class BottomryPageOpenPatch
    { internal static void Postfix(CurrencyExchangeUI __instance) { BottomryPage.For(__instance).Opened(BottomryPage.OpenedFrom); BottomryPage.OpenedFrom = null; } }
    [HarmonyPatch(typeof(CurrencyExchangeUI), "CloseUI")] internal static class BottomryPageClosePatch
    { static void Postfix(CurrencyExchangeUI __instance) => __instance.GetComponent<BottomryPage>()?.Closed(); }
    internal static class BottomryPageTextPatch
    { internal static void Postfix(CurrencyExchangeUI __instance) { var page = __instance.GetComponent<BottomryPage>(); if (page && page.Open) page.Refresh(); } }

    internal sealed class BankruptcyPrompt
    {
        private readonly GameObject button, yes, no, buttonLabel, yesLabel, noLabel; private readonly Func<int> region; private float until, asked;
        internal bool Asking => yes && yes.activeSelf;
        internal BankruptcyPrompt(Transform parent, MeshRenderer native, Font font, string label, float x, float y, float width, float height,
            Func<int> region, Action after, out TextMesh text)
        {
            this.region = region; var tint = new Color(1, .55f, .22f);
            GameObject Plate(LoanAction a) => a.transform.parent != parent ? a.transform.parent.gameObject : a.gameObject;
            button = Plate(BookUI.Button(parent, native, font, label, x, y, width, height, Ask, tint, out text)); buttonLabel = text.gameObject;
            float half = (width - .012f) / 2, offset = (width - half) / 2;
            yes = Plate(BookUI.Button(parent, native, font, "Yes", x + offset, y, half, height, () => { if (Time.unscaledTime < asked + BookUI.ClickLock) return; Stop(); Loans.Bankruptcy(region()); after?.Invoke(); }, tint, out var yesText));
            no = Plate(BookUI.Button(parent, native, font, "No", x - offset, y, half, height, Stop, Color.white, out var noText));
            yesLabel = yesText.gameObject; noLabel = noText.gameObject;
            Stop();
        }
        private void Show(bool asking)
        {
            button.SetActive(!asking); buttonLabel.SetActive(!asking);
            yes.SetActive(asking); yesLabel.SetActive(asking); no.SetActive(asking); noLabel.SetActive(asking);
        }
        private void Ask()
        {
            var refusal = Loans.BankruptcyRefusal(region()); if (refusal != null) { Notice.Show(refusal); return; }
            Show(true); asked = Time.unscaledTime; until = asked + 15;
        }
        internal void Stop() { if (yes && !(button.activeSelf && buttonLabel.activeSelf && !yes.activeSelf && !yesLabel.activeSelf && !no.activeSelf && !noLabel.activeSelf)) Show(false); }
        internal void Tick() { if (Asking && Time.unscaledTime > until) Stop(); }
    }
    internal static class TradeBookHealthPatch { internal static void Postfix(EconomyUI __instance) => TradeLoanUI.Check(__instance); }
    public sealed class TradeLoanUI : MonoBehaviour
    {
        private EconomyUI ui; private GameObject root; private LoanAction loan; private BankruptcyPrompt bankrupt;
        private TextMesh loanText, info, warning, warningLabel, walletLabel, walletAfter, bankLabel, consequence;
        private float timer;
        private bool quoteInitialized, lastWaterEnabled;
        private int lastPort = -1, lastGood = -1, lastCargoId, lastCurrency = -1, lastGross;
        internal static void Attach(EconomyUI ui)
        {
            if (ui.GetComponent<TradeLoanUI>()) return;
            try { ui.gameObject.AddComponent<TradeLoanUI>().Build(ui); }
            catch (Exception e) { BookLog.Error("building the mod's controls (Loan, Bankruptcy, cart box, bulk labels); the book works without them", e); }
        }
        private static string lastMissing;
        internal static void Check(EconomyUI ui)
        {
            var loanUi = ui ? ui.GetComponent<TradeLoanUI>() : null; var bulk = ui ? ui.GetComponent<BulkTradeUI>() : null;
            var missing = new List<string>();
            if (!loanUi) missing.Add("loan controls (TradeLoanUI)");
            else { if (!loanUi.root) missing.Add("loan controls root"); if (!loanUi.loan) missing.Add("Loan button"); if (!loanUi.ui) missing.Add("loan controls' book link"); }
            if (!bulk) missing.Add("bulk and cart controls (BulkTradeUI)");
            else missing.AddRange(bulk.Missing());
            string text = string.Join(", ", missing.ToArray());
            if (text == lastMissing) return;
            lastMissing = text;
            if (missing.Count > 0) Plugin.Log?.LogWarning("Trade book opened without the mod's " + text + " (removed or never built; see any earlier 'Trade book' error).");
            else Plugin.Log?.LogInfo("Trade book controls present again.");
        }
        internal void InvalidateQuote() { quoteInitialized = false; timer = 0; }
        private void Build(EconomyUI target)
        {
            ui = target;
            foreach (var text in ui.GetComponentsInChildren<TextMesh>(true)) text.color = BookUI.Ink;
            var source = Fields.Get<EconomyUIButton>(ui, "buyButton").GetComponent<MeshRenderer>();
            var frame = source.transform.parent.parent.parent;
            root = new GameObject("Respondentia trade controls"); root.layer = source.gameObject.layer; root.transform.SetParent(frame, false);
            var nativeBuy = BookUI.InFrameBounds(source, frame);
            var nativeSell = BookUI.InFrameBounds(Fields.Get<EconomyUIButton>(ui, "sellButton").GetComponent<MeshRenderer>(), frame);
            const float buttonGap = .007f;
            float buyZ = nativeSell.min.z - buttonGap - nativeBuy.size.z * .5f;
            source.transform.position += frame.TransformVector(Vector3.forward * (buyZ - nativeBuy.center.z));
            nativeBuy = BookUI.InFrameBounds(source, frame);
            float loanY = -nativeBuy.center.z + nativeBuy.size.z + buttonGap;
            var font = Fields.Get<TextMesh>(ui, "textBuyPrice").font;
            loan = BookUI.Button(root.transform, source, font, "Loan", -nativeBuy.center.x, loanY, nativeBuy.size.x, nativeBuy.size.z,
                () => MarketEntry.BulkTrade.Execute(ui, TradeAction.Loan, MarketEntry.BulkTrade.Quantity(loan)), new Color(.38f, .8f, 1), out loanText, true);
            info = BookUI.Text(root.transform, font, "", .42f, .080f, .013f, .24f, TextAnchor.LowerRight); info.lineSpacing = 1.05f;
            warningLabel = BookUI.Text(root.transform, font, "", .205f, .043f, .012f, .20f, TextAnchor.UpperLeft, Color.red);
            warning = BookUI.Text(root.transform, font, "", .205f, .027f, .012f, .20f, TextAnchor.UpperLeft, Color.black);
            walletLabel = BookUI.Text(root.transform, font, "", .205f, .008f, .012f, .20f, TextAnchor.UpperLeft, Color.red);
            walletAfter = BookUI.Text(root.transform, font, "", .205f, -.008f, .012f, .20f, TextAnchor.UpperLeft, Color.black);
            bankrupt = new BankruptcyPrompt(root.transform, source, font, "Bankruptcy", -.111f, -.032f, .285f, .031f,
                () => { var m = Fields.Get<IslandMarket>(ui, "currentIsland"); return m ? MarketEntry.Reputations.Account(m) : 0; }, null, out bankLabel);
            consequence = BookUI.Text(root.transform, font, "", -.111f, -.052f, .012f, .3f, TextAnchor.UpperCenter, BookUI.Warning);
            foreach (var row in Fields.Get<EconomyUIButton[]>(ui, "goodsListButtons"))
            {
                var p = frame.InverseTransformPoint(row.transform.position); float frontY = -p.z;
                p.z = -(.431f + (frontY - .431f) * .88f); row.transform.position = frame.TransformPoint(p);
                var s = row.transform.localScale; s.y *= .88f; row.transform.localScale = s;
            }
            MarketEntry.BulkTradeUI.Attach(ui, loan, loanText);
            root.SetActive(false);
        }
        private void LateUpdate()
        {
            try { Tick(); } catch (Exception e) { BookLog.Error("updating the loan controls", e); }
        }
        private void Tick()
        {
            if (!root) return; root.SetActive(ui.uiActive);
            if (!ui.uiActive) bankrupt.Stop(); else bankrupt.Tick();
            bool officeBook = ui.uiActive && World.Ready && OfficeEntry.OfficeBook.Active(ui) != 0;
            if (loan && loan.gameObject.activeSelf == officeBook) loan.gameObject.SetActive(!officeBook);
            if (loanText && loanText.gameObject.activeSelf == officeBook) loanText.gameObject.SetActive(!officeBook);
            if (info && info.gameObject.activeSelf == officeBook) info.gameObject.SetActive(!officeBook);
            if (!ui.uiActive || !World.Ready || !CurrencyMarket.instance || PlayerGold.currency == null) return;
            timer -= Time.unscaledDeltaTime; if (timer > 0) return; timer = .15f;
            var m = Fields.Get<IslandMarket>(ui, "currentIsland"); if (!m) return;
            int good = ui.currentSelectedGood;
            var next = Loans.Next(m, good);
            int cargoId = next ? next.GetComponent<SaveablePrefab>().instanceId : 0;
            int saleCurrency = (int)Fields.Get<Currency>(ui, "currentPlayerCurrency");
            int grossQuote = Loans.SaleProceedsQuote(ui, m, good);
            bool waterEnabled = Settings.WaterEnabled;
            if (!quoteInitialized || lastPort != m.GetPortIndex() || lastGood != good || lastCargoId != cargoId ||
                lastCurrency != saleCurrency || lastGross != grossQuote || lastWaterEnabled != waterEnabled)
            {
                quoteInitialized = true; lastPort = m.GetPortIndex(); lastGood = good; lastCargoId = cargoId;
                lastCurrency = saleCurrency; lastGross = grossQuote; lastWaterEnabled = waterEnabled;
                ui.RefreshPage();
            }
            int r = MarketEntry.Reputations.Account(m);
            var quote = MarketEntry.BulkTrade.Quote(ui, TradeAction.Loan, MarketEntry.BulkTrade.Quantity(loan));
            bool can = quote.Valid; string reason = quote.Error;
            int payment = MarketEntry.Fx.Currency(m);
            info.text = "Respondentia loan\nCredit: " + Loans.Credit(Loans.Available(r), payment) + " / " + Loans.Credit(Loans.Limit(r), payment) + " " + PlayerGold.GetCurrencyName(payment) +
                "\n" + (can ? "Interest rate: " + (Rules.Interest(MarketEntry.Reputations.Level(r)) * 100).ToString("0") + "%" : reason == LoanGate.RepReason ? LoanGate.RepLine : reason);
            bankLabel.text = "Declare bankruptcy (" + BookUI.RegionName(r) + ")";
            var rental = Rentals.Current; bool lender = rental != null && Bottomry.On(rental.ship).Any(l => l.region == r);
            consequence.text = Loans.BankruptcyRefusal(r) ?? (bankrupt.Asking
                ? "Declare bankruptcy in " + BookUI.RegionName(r) + "?\n" + PlayerGold.GetCurrencyName(r) + " and reputation to 0, its loans cancelled"
                : PlayerGold.GetCurrencyName(r) + " and " + BookUI.RegionName(r) + " reputation to 0\nIts loans cancelled: financed cargo and pledges taken") +
                (lender ? "\nThe rented " + Rentals.Name(rental.ship) + " goes back" : "");
            warningLabel.text = warning.text = walletLabel.text = walletAfter.text = "";
            if (!next || !MarketEntry.Fx.TryBookQuote(ui,m.GetPortIndex(),good,false,out _)) return;
            var sale = MarketEntry.BulkTrade.Quote(ui, TradeAction.Sell, MarketEntry.BulkTrade.Quantity(Fields.Get<EconomyUIButton>(ui, "sellButton"))); if (!sale.Valid) return;
            var owed = sale.Units.Where(u => u.Shortfall > 0).GroupBy(u => u.DebtCurrency).Select(g => new KeyValuePair<int, long>(g.Key, g.Sum(u => (long)u.Shortfall))).ToArray();
            if (owed.Length == 0) return;
            warningLabel.text = "Loan Shortfall";
            warning.text = string.Join(" + ", owed.Select(o => BookUI.Money((int)Math.Min(int.MaxValue, o.Value), PlayerGold.GetCurrencyName(o.Key))).ToArray());
            walletLabel.text = "Wallet After";
            walletAfter.text = string.Join(" + ", owed.Select(o => o.Value <= int.MaxValue && BookUI.TryWalletAfterDebit(PlayerGold.currency[o.Key], (int)o.Value, out int after)
                ? BookUI.Money(after, PlayerGold.GetCurrencyName(o.Key)) : "Wallet limit exceeded").ToArray());
        }
    }
    public sealed class LedgerUI : MonoBehaviour
    {
        internal int mode; private GameObject page, bottomryPage; private bool showBottomry;
        private MissionListUI log; private GPButtonLogMode loanTab, tradersTab; private TextMesh loanText, tradersText; private int tradersMode, eventsMode, widthAxis, textAxis; private bool split, measured, ownEvents; private GameObject theirEvents;
        private Vector3 loanScale, loanTextScale, loanOn, loanOff, halfStep;
        private TextMesh title, total, pageLabel, allConsequence; private BankruptcyPrompt allBankrupt;
        private TextMesh[] names = new TextMesh[5], details = new TextMesh[5], owed = new TextMesh[5];
        private TextMesh[] creditAvailable = new TextMesh[4], creditLimits = new TextMesh[4], creditStatus = new TextMesh[4];
        private LoanAction[] regionActions = new LoanAction[4];
        private MeshRenderer[] regionPlates = new MeshRenderer[4];
        private TextMesh bottomryTitle, bottomryTotal, bottomryPageLabel;
        private TextMesh[] bottomryNames = new TextMesh[4], bottomryDetails = new TextMesh[4], bottomryOwed = new TextMesh[4], bottomryDays = new TextMesh[4], repayLabels = new TextMesh[4];
        private TextMesh[] termRates = new TextMesh[4], termDays = new TextMesh[4], termStatus = new TextMesh[4];
        private LoanAction[] repayActions = new LoanAction[4], bottomryRegionActions = new LoanAction[4];
        private MeshRenderer[] bottomryRegionPlates = new MeshRenderer[4];
        private readonly BottomryLoan[] shownLoans = new BottomryLoan[4];
        private Material regionNormal, regionSelected;
        private static readonly string[] RegionLabels = { "Al'Ankh", "Emerald + Fire Fish Lagoon", "Aestrin", "Chronos" };
        private static readonly Color RepayTint = new Color(.38f, .8f, 1), Disabled = new Color(.74f, .71f, .66f);
        private readonly Dictionary<Material, Texture> plateTextures = new Dictionary<Material, Texture>();
        private MeshRenderer[] separators = new MeshRenderer[4], bottomrySeparators = new MeshRenderer[3]; private Material dividerMaterial;
        private int selected, pageIndex, bottomryPageIndex;
        private float timer, repaidAt = -10;
        internal static void Attach(MissionListUI ui)
        { if (EconomyUI.instance && !ui.GetComponent<LedgerUI>()) ui.gameObject.AddComponent<LedgerUI>().Build(ui); }
        private void Build(MissionListUI ui)
        {
            var tabs = Fields.Get<GPButtonLogMode[]>(ui, "logModeButtons");
            mode = Math.Max(8, tabs.Max(t => (int)Fields.Get<MissionListMode>(t, "mode")) + 1);
            var original = tabs.First(t => Fields.Get<MissionListMode>(t, "mode") == MissionListMode.currentMissions);
            var tab = Instantiate(original, original.transform.parent);
            tab.name = "Respondentia Loan bookmark"; tab.transform.localPosition = new Vector3(-.34f, -.012f, .075f);
            Fields.Set(tab, "inactiveLocalPos", tab.transform.localPosition);
            var rest = Fields.Get<Vector3>(original, "inactiveLocalPos"); if (rest == Vector3.zero) rest = original.transform.localPosition;
            Fields.Set(tab, "activeLocalPos", tab.transform.localPosition + Fields.Get<Vector3>(original, "activeLocalPos") - rest);
            Fields.Set(tab, "mode", (MissionListMode)mode); Fields.Set(tab, "missionList", ui);
            tab.GetComponentInChildren<TextMesh>().text = "Loan"; tab.GetComponentInChildren<TextMesh>().color=Color.black;
            log = ui; loanTab = tab; loanText = tab.GetComponentInChildren<TextMesh>(); tradersMode = mode + 1;
            tradersTab = Instantiate(tab, tab.transform.parent); tradersTab.name = "Traders bookmark";
            Fields.Set(tradersTab, "mode", (MissionListMode)tradersMode); Fields.Set(tradersTab, "missionList", ui);
            tradersText = tradersTab.GetComponentInChildren<TextMesh>(); tradersText.text = "Traders"; tradersText.color = Color.black; tradersTab.gameObject.SetActive(false);
            var theirs = tabs.FirstOrDefault(t => t.name == "bookmark events"); ownEvents = !theirs;
            if (theirs) { eventsMode = (int)Fields.Get<MissionListMode>(theirs, "mode"); var home = Fields.Get<GameObject>(ui, "reputationUI").transform.parent.Find("events ui"); theirEvents = home ? home.gameObject : null; }
            else eventsMode = tradersMode + 1;
            Fields.Set(ui, "logModeButtons", tabs.Concat(ownEvents ? new[] { tab, tradersTab, EventsTab(ui, tab) } : new[] { tab, tradersTab }).ToArray());
            var frame = Fields.Get<GameObject>(ui, "book").transform.parent;
            var texts = ui.GetComponentsInChildren<TextMesh>(true);
            Font font = texts.Select(t => t.font).FirstOrDefault(f => f && f.name.IndexOf("Architect", StringComparison.OrdinalIgnoreCase) >= 0) ?? original.GetComponentInChildren<TextMesh>().font;
            var trade = EconomyUI.instance;
            var native = Fields.Get<EconomyUIButton>(trade, "buyButton").GetComponent<MeshRenderer>();
            var strip = Fields.Get<EconomyUIButton[]>(trade, "goodsListButtons").First(b => b && b.GetComponent<MeshFilter>()).GetComponent<MeshRenderer>();
            var materials = Fields.Get<Material[]>(trade, "buttonMaterials");
            regionNormal = materials[0]; regionSelected = materials[2];
            var reputation = Fields.Get<GameObject>(ui, "reputationUI");
            Font[] regionFonts = { RegionalFont(reputation, "Callimundial", font), RegionalFont(reputation, "Polo-SemiBold", font), RegionalFont(reputation, "IMMORTAL", font), RegionalFont(reputation, "IMMORTAL", font) };

            page = NewPage(frame, "Respondentia Loan Ledger", tab.gameObject.layer);
            var p = page.transform;
            BuildLeft(p, font, regionFonts, strip, native, "Respondentia", "Bottomry >", () => Turn(true), regionActions, regionPlates,
                "Available Regional Credit", "Available\ncredit", "Credit\nlimit", creditAvailable, creditLimits, creditStatus);
            allBankrupt = new BankruptcyPrompt(p, native, font, "Declare bankruptcy (All regions)", LeftMiddle, -.0017f, .304f, .027f, () => -1, Refresh, out _);
            allConsequence = BookUI.Text(p, font, "", LeftMiddle, -.0191f, .012f, PageWidth, TextAnchor.UpperCenter, BookUI.Warning); allConsequence.lineSpacing = TwoLines;
            title = BookUI.Text(p, font, "", RightEdge, .3868f, .025f, PageWidth);
            BookUI.Text(p, font, "Respondentia Loan", RightEdge, .3587f, .025f, PageWidth);
            total = BookUI.Text(p, font, "", RightEdge, .3417f, .0175f, PageWidth);
            LedgerOrnament.Create(p, "Respondentia ledger total ornament", .196f, RightEnd, RuleY);
            for (int i = 0; i < 5; i++)
            {
                float y = .2863f - i * .0664f;
                names[i] = BookUI.Text(p, font, "", RightEdge, y, .023f, PageWidth);
                details[i] = BookUI.Text(p, font, "", RightEdge, y - .0118f, .0132f, PageWidth);
                owed[i] = BookUI.Text(p, font, "", RightEdge, y - .0295f, .0165f, PageWidth);
                if (i < 4) separators[i] = BuildDivider(p, RightMiddle, y - .0325f, PageWidth);
            }
            pageLabel = Pager(p, native, font, by => { pageIndex = Math.Max(0, pageIndex + by); Refresh(); });
            Finish(page);

            bottomryPage = NewPage(frame, "Bottomry Loan Ledger", tab.gameObject.layer);
            var b = bottomryPage.transform;
            BuildLeft(b, font, regionFonts, strip, native, "Bottomry", "< Respondentia", () => Turn(false), bottomryRegionActions, bottomryRegionPlates,
                "Bottomry Terms", "Interest", "Repay\nwithin", termRates, termDays, termStatus);
            BookUI.Text(b, font, "Repay on loan interface will double the interest\nRepay at exchange box: Free at lending region, " + Math.Round(Rules.BottomryBoxExtra * 100) + "% more interest in others",
                LeftMiddle, -.0146f, .012f, PageWidth, TextAnchor.MiddleCenter, BookUI.Warning).lineSpacing = TwoLines;
            bottomryTitle = BookUI.Text(b, font, "", RightEdge, .3868f, .025f, PageWidth);
            BookUI.Text(b, font, "Bottomry Loans", RightEdge, .3587f, .025f, PageWidth);
            bottomryTotal = BookUI.Text(b, font, "", RightEdge, .3417f, .0175f, PageWidth);
            LedgerOrnament.Create(b, "Bottomry ledger total ornament", .196f, RightEnd, RuleY);
            for (int i = 0; i < 4; i++)
            {
                int row = i; float y = .2852f - i * .0788f;
                bottomryNames[i] = BookUI.Text(b, font, "", RightEdge, y, .023f, .24f);
                bottomryDays[i] = BookUI.Text(b, font, "", RightEnd, y + .0034f, .0145f, .1f, TextAnchor.LowerRight);
                bottomryDetails[i] = BookUI.Text(b, font, "", RightEdge, y - .013f, .0132f, .24f);
                bottomryOwed[i] = BookUI.Text(b, font, "", RightEdge, y - .0318f, .0165f, .24f);
                repayActions[i] = BookUI.Button(b, native, font, "Repay", .4982f, y - .0166f, .099f, .0326f, () => RepayRow(row), RepayTint, out repayLabels[i]);
                ScaleLabel(repayLabels[i], .72f); repayLabels[i].lineSpacing = TwoLines;
                repayActions[i].lookText = "Repay";
                if (i < 3) bottomrySeparators[i] = BuildDivider(b, RightMiddle, y - .0415f, PageWidth);
            }
            bottomryPageLabel = Pager(b, native, font, by => { bottomryPageIndex = Math.Max(0, bottomryPageIndex + by); Refresh(); });
            Finish(bottomryPage);
        }
        private GPButtonLogMode EventsTab(MissionListUI ui, GPButtonLogMode loan)
        {
            var t = Instantiate(loan, loan.transform.parent); t.name = "Events bookmark"; var at = new Vector3(-.515f, -.0032f, .074f);
            Fields.Set(t, "activeLocalPos", new Vector3(-.51f, .0072f, .066f)); Fields.Set(t, "inactiveLocalPos", at); t.transform.localPosition = at;
            Fields.Set(t, "mode", (MissionListMode)eventsMode); Fields.Set(t, "missionList", ui);
            t.transform.localScale = Scaled(t.transform.localScale, 0, .9f); var text = t.GetComponentInChildren<TextMesh>(); text.text = "Events"; text.color = Color.black;
            text.transform.localScale = Scaled(text.transform.localScale, 0, 1 / .9f); return t;
        }
        private static GameObject NewPage(Transform frame, string name, int layer)
        {
            var go = new GameObject(name); go.layer = layer; go.transform.SetParent(frame, false); return go;
        }
        private const float LeftEdge = -.2149f, LeftEnd = .134f, LeftMiddle = -.0404f, RightEdge = .1988f, RightEnd = .5477f, RightMiddle = .3732f, PageWidth = .3489f, RuleY = .3284f, TwoLines = .75f, ColumnEnd = .0299f;
        private static TextMesh Pager(Transform p, MeshRenderer native, Font font, Action<int> turn)
        {
            BookUI.Button(p, native, font, "<", RightMiddle - .0731f, -.0354f, .0293f, .0236f, () => turn(-1), Color.white, out _);
            BookUI.Button(p, native, font, ">", RightMiddle + .0731f, -.0354f, .0293f, .0236f, () => turn(1), Color.white, out _);
            return BookUI.Text(p, font, "", RightMiddle, -.0354f, .015f, .11f, TextAnchor.MiddleCenter);
        }
        private static void Finish(GameObject view)
        {
            foreach (var text in view.GetComponentsInChildren<TextMesh>(true)) { var at = text.transform.localPosition; text.transform.localPosition = new Vector3(at.x, BookUI.Flat, at.z); BlackBookText.Apply(text); }
            foreach (var rule in view.GetComponentsInChildren<LedgerOrnament>(true)) rule.transform.localPosition = new Vector3(0, BookUI.Flat - LedgerOrnament.Depth, 0);
            view.SetActive(false);
        }
        private static bool Named(Font font, string name) => font && font.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
        private static float FontLift(Font font, float size, bool middle) => Named(font, "Polo") ? (middle ? .18f : .43f) * size : middle && Named(font, "Callimundial") ? .18f * size : 0f;
        private void BuildLeft(Transform p, Font font, Font[] regionFonts, MeshRenderer strip, MeshRenderer native, string name, string turnLabel, Action turn,
            LoanAction[] actions, MeshRenderer[] plates, string tableTitle, string first, string second, TextMesh[] firstValues, TextMesh[] secondValues, TextMesh[] status)
        {
            BookUI.Text(p, font, name, LeftEdge, .3864f, .026f, .21f);
            BookUI.Text(p, font, "Loan Ledger", LeftEdge, .3582f, .026f, .21f);
            BookUI.Button(p, native, font, turnLabel, .0721f, .3833f, .1238f, .0259f, turn, Color.white, out _);
            LedgerOrnament.Create(p, name + " ledger title ornament", LeftEdge, LeftEnd, RuleY);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                actions[i] = BookUI.Button(p, strip, regionFonts[i], RegionLabels[i], LeftMiddle, .2994f - i * .027f, PageWidth, .0242f,
                    () => { selected = index; pageIndex = bottomryPageIndex = 0; Refresh(); }, Color.white, out var label);
                label.transform.localPosition += new Vector3(0, 0, -FontLift(regionFonts[i], .019f, true));
                plates[i] = actions[i].GetComponent<MeshRenderer>();
            }
            BookUI.Text(p, font, tableTitle, LeftEdge, .173f, .022f, PageWidth);
            BookUI.Text(p, font, "Region Name", LeftEdge, .1537f, .0126f, .17f);
            BookUI.Text(p, font, first, ColumnEnd, .1541f, .0115f, .10f, TextAnchor.LowerRight);
            BookUI.Text(p, font, second, LeftEnd, .1541f, .0115f, .10f, TextAnchor.LowerRight);
            BuildDivider(p, LeftMiddle, .1514f, PageWidth, .00055f);
            for (int i = 0; i < 4; i++)
            {
                float y = .1213f - i * .0321f;
                BookUI.Text(p, regionFonts[i], i == 1 ? "Emerald + FFL" : RegionLabels[i], LeftEdge, y + .0117f + FontLift(regionFonts[i], .0122f, false), .0122f, .17f);
                BookUI.Text(p, font, PlayerGold.GetCurrencyName(i), LeftEdge, y, .0105f, .17f);
                firstValues[i] = BookUI.Text(p, font, "", ColumnEnd, y + .0029f, .0145f, .10f, TextAnchor.LowerRight);
                secondValues[i] = BookUI.Text(p, font, "", LeftEnd, y + .0029f, .0145f, .10f, TextAnchor.LowerRight);
                status[i] = BookUI.Text(p, font, "", LeftEnd, y + .0037f, .0125f, .20f, TextAnchor.LowerRight);
                BuildDivider(p, LeftMiddle, y - .002f, PageWidth, .00055f);
            }
        }
        private static Font RegionalFont(GameObject reputation, string name, Font fallback)
        {
            var native = reputation ? reputation.GetComponentsInChildren<TextMesh>(true).Select(t => t.font)
                .FirstOrDefault(f => f && f.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) : null;
#pragma warning disable SW014
            return native ? native : Resources.FindObjectsOfTypeAll<Font>()
                .FirstOrDefault(f => f && f.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) ?? fallback;
#pragma warning restore SW014
        }
        private void OnDestroy() { if (dividerMaterial) Destroy(dividerMaterial); }
        private MeshRenderer BuildDivider(Transform parent, float x, float y, float width, float thickness = .0008f)
        {
            var shader = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if (!shader) return null;
            if (!dividerMaterial) { dividerMaterial = new Material(shader); dividerMaterial.color = Color.black; }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Respondentia loan row divider";
            go.layer = parent.gameObject.layer; go.transform.SetParent(parent, false);
            go.transform.localPosition = BookUI.Position(x, y, BookUI.Flat); go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);
            go.transform.localScale = new Vector3(width, thickness, .001f);
            var collider = go.GetComponent<Collider>(); if (collider) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = dividerMaterial;
            return renderer;
        }
        internal void Select(MissionListMode selectedMode)
        {
            if (!page) return;
            Split(OfficeBookEntry.OfficeLogPage.Fleet, selectedMode);
            bool open = (int)selectedMode == mode;
            page.SetActive(open && !showBottomry); bottomryPage.SetActive(open && showBottomry);
            if (open) Refresh();
            if (split && (int)selectedMode == tradersMode) OfficeBookEntry.OfficeLogPage.Show(log); else OfficeBookEntry.OfficeLogPage.Hide();
            if ((int)selectedMode == eventsMode) DemandEntry.EventsLogPage.Show(log, ownEvents, theirEvents); else DemandEntry.EventsLogPage.Hide();
        }
        internal void Hide() { if (page) page.SetActive(false); if (bottomryPage) bottomryPage.SetActive(false); OfficeBookEntry.OfficeLogPage.Hide(); DemandEntry.EventsLogPage.Hide(); }
        internal int TradersMode => tradersMode;
        internal int EventsMode => eventsMode;
        private void Split(bool on, MissionListMode current)
        {
            if (on == split || !loanTab || !tradersTab || on && !Measure()) return;
            split = on;
            var t = loanTab.transform; t.localScale = on ? Scaled(loanScale, widthAxis, .5f) : loanScale;
            loanText.transform.localScale = on ? Scaled(loanTextScale, textAxis, 2f) * .92f : loanTextScale;
            Fields.Set(loanTab, "inactiveLocalPos", on ? loanOff - halfStep : loanOff); Fields.Set(loanTab, "activeLocalPos", on ? loanOn - halfStep : loanOn);
            tradersTab.gameObject.SetActive(on);
            if (on)
            {
                tradersTab.transform.localScale = t.localScale; tradersText.transform.localScale = loanText.transform.localScale;
                Fields.Set(tradersTab, "inactiveLocalPos", loanOff + halfStep); Fields.Set(tradersTab, "activeLocalPos", loanOn + halfStep);
            }
            loanTab.UpdateMat(current); if (on) tradersTab.UpdateMat(current);
        }
        private static Vector3 Scaled(Vector3 v, int axis, float by) { v[axis] *= by; return v; }
        private bool Measure()
        {
            if (measured) return true;
            var pointer = MouseButtonPointer.instance; var cam = pointer ? Fields.Get<Camera>(pointer, "uiCam") : null;
            var mesh = loanTab.GetComponent<MeshFilter>(); if (!cam || !mesh || !mesh.sharedMesh || !loanText) return false;
            var t = loanTab.transform; var way = cam.transform.right;
            widthAxis = Axis(t, way); textAxis = Axis(loanText.transform, way);
            float half = mesh.sharedMesh.bounds.extents[widthAxis] * Mathf.Abs(t.lossyScale[widthAxis]);
            halfStep = t.parent.InverseTransformVector(way * half / 2);
            loanScale = t.localScale; loanTextScale = loanText.transform.localScale;
            loanOff = Fields.Get<Vector3>(loanTab, "inactiveLocalPos"); loanOn = Fields.Get<Vector3>(loanTab, "activeLocalPos");
            return measured = true;
        }
        private static int Axis(Transform t, Vector3 way)
        {
            var d = t.InverseTransformDirection(way);
            return Mathf.Abs(d.x) >= Mathf.Abs(d.y) && Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? 0 : Mathf.Abs(d.y) >= Mathf.Abs(d.z) ? 1 : 2;
        }
        internal void Turn(bool bottomry)
        {
            bool open = page.activeSelf || bottomryPage.activeSelf;
            showBottomry = bottomry;
            page.SetActive(open && !bottomry); bottomryPage.SetActive(open && bottomry);
            Refresh();
        }
        private void LateUpdate()
        {
            if (!page) return;
            if (!page.activeInHierarchy) allBankrupt.Stop(); else allBankrupt.Tick();
            if (!page.activeInHierarchy && !bottomryPage.activeInHierarchy) return;
            timer -= Time.unscaledDeltaTime; if (timer <= 0) { timer = .2f; Refresh(); }
        }
        private void Refresh()
        {
            if (!World.Ready || !CurrencyMarket.instance) return;
            allConsequence.text = Loans.BankruptcyRefusal(-1) ?? (allBankrupt.Asking ? "Declare bankruptcy in all regions?\nWallets and reputation to 0, loans cancelled."
                : "All wallets and reputation reset to 0.\nAll loans cancelled; financed cargo and pledges taken.");
            if (showBottomry) RefreshBottomry(); else RefreshRespondentia();
        }
        private void RefreshRespondentia()
        {
            int r = selected;
            var loans = World.State.cargo.Where(c => c.loan && c.region == r).OrderBy(c => c.id).ToArray();
            int pages = Math.Max(1, (loans.Length + 4) / 5); pageIndex = Mathf.Clamp(pageIndex, 0, pages - 1);
            for (int i = 0; i < 4; i++)
            {
                regionPlates[i].sharedMaterial = i == selected ? regionSelected : regionNormal;
                regionActions[i].description = Loans.BlockReason(i) ?? (i == 1 ? "Shared Emerald and Fire Fish Lagoon loans" : "View regional loans");
                string status = LoanGate.Status(i) ?? (PlayerGold.currency[i] < 0 ? "Negative balance" : null);
                creditStatus[i].text = status ?? "";
                creditAvailable[i].text = status == null ? Loans.Credit(Loans.Available(i), i) : "";
                creditLimits[i].text = status == null ? Loans.Credit(Loans.Limit(i), i) : "";
            }
            title.text = Rules.RegionTitle(r);
            total.text = "Total owed: " + string.Join(" + ", loans.GroupBy(c => Loans.Currency(c)).Select(group => group.Sum(c => (long)c.principal + c.interest).ToString("N0") + " " + PlayerGold.GetCurrencyName(group.Key)).ToArray());
            if(loans.Length==0)total.text="Total owed: 0 "+PlayerGold.GetCurrencyName(r);
            for (int i = 0; i < 5; i++)
            {
                int n = pageIndex * 5 + i; bool exists = n < loans.Length;
                var c = exists ? loans[n] : null;
                names[i].text = exists ? c.name : i == 0 ? "No outstanding loans" : "";
                details[i].text = exists ? "Principal " + c.principal.ToString("N0") + " + interest " + c.interest.ToString("N0") + " (" + (c.rate * 100).ToString("0") + "%)" : "";
                owed[i].text = exists ? "Total owed: " + ((long)c.principal + c.interest).ToString("N0") + " " + PlayerGold.GetCurrencyName(Loans.Currency(c)) : "";
                if (i < separators.Length && separators[i]) separators[i].enabled = exists && n + 1 < loans.Length;
            }
            pageLabel.text = "Page " + (pageIndex + 1) + " / " + pages;
        }
        private void RefreshBottomry()
        {
            int r = selected;
            for (int i = 0; i < 4; i++)
            {
                bottomryRegionPlates[i].sharedMaterial = i == selected ? regionSelected : regionNormal;
                bottomryRegionActions[i].description = LoanGate.Reason(i) ?? "View Bottomry loans";
                string status = LoanGate.Status(i); int level = MarketEntry.Reputations.Level(i);
                termStatus[i].text = status ?? "";
                termRates[i].text = status == null ? Bottomry.Percent(Rules.BottomryRate(level)) : "";
                termDays[i].text = status == null ? Rules.BottomryTerm(level) + " days" : "";
            }
            bottomryTitle.text = Rules.RegionTitle(r);
            var loans = World.State.bottomry.Where(l => l.region == r).OrderBy(l => l.dueDay).ThenBy(l => l.id).ToArray();
            int rows = loans.Length;
            bottomryTotal.text = "Total owed: " + (loans.Length == 0 ? "0 " + PlayerGold.GetCurrencyName(r) : string.Join(" + ",
                loans.GroupBy(l => l.currency).OrderBy(g => g.Key).Select(g => g.Sum(l => (long)Bottomry.Owed(l)).ToString("N0") + " " + PlayerGold.GetCurrencyName(g.Key)).ToArray()));
            int pages = Math.Max(1, (rows + 3) / 4); bottomryPageIndex = Mathf.Clamp(bottomryPageIndex, 0, pages - 1);
            for (int i = 0; i < 4; i++)
            {
                int n = bottomryPageIndex * 4 + i;
                var l = shownLoans[i] = n < loans.Length ? loans[n] : null;
                if (l != null)
                {
                    int owedNow = Bottomry.Owed(l), cost = Bottomry.RemoteCost(l), left = l.dueDay - GameState.day; string currency = PlayerGold.GetCurrencyName(l.currency);
                    bool afford = PlayerGold.currency[l.currency] >= cost;
                    bottomryNames[i].text = Bottomry.Name(l.pledge);
                    bottomryDetails[i].text = "Principal " + l.principal.ToString("N0") + " + interest " + (owedNow - l.principal).ToString("N0") + " (" + Bottomry.Percent(Bottomry.Rate(l)) + ")";
                    bottomryOwed[i].text = "Total owed: " + owedNow.ToString("N0") + " " + currency;
                    bottomryDays[i].text = left > 0 ? LoanGate.Days(left) + " left" : left == 0 ? "Due today" : LoanGate.Days(-left) + " late";
                    repayLabels[i].text = "Repay\n" + cost.ToString("N0");
                    SetEnabled(repayActions[i], afford);
                    repayActions[i].description = afford ? "Pay " + cost.ToString("N0") + " " + currency + " now (double interest)" : "Not enough " + currency;
                }
                else { bottomryNames[i].text = i == 0 && rows == 0 ? "No Bottomry loans" : ""; bottomryDetails[i].text = bottomryOwed[i].text = bottomryDays[i].text = ""; }
                repayActions[i].transform.parent.gameObject.SetActive(l != null); repayLabels[i].gameObject.SetActive(l != null);
                if (i < bottomrySeparators.Length && bottomrySeparators[i]) bottomrySeparators[i].enabled = n + 1 < rows;
            }
            bottomryPageLabel.text = "Page " + (bottomryPageIndex + 1) + " / " + pages;
        }
        private void RepayRow(int row)
        {
            if (Time.unscaledTime < repaidAt + BookUI.ClickLock) return;
            if (Bottomry.RepayRemote(shownLoans[row])) { repaidAt = Time.unscaledTime; Refresh(); }
        }
        private static void ScaleLabel(TextMesh label, float factor)
        {
            label.transform.localScale *= factor; var fit = label.GetComponent<LoanTextFit>();
            if (fit) { fit.originalScale = label.transform.localScale; fit.maxWidth *= factor; }
        }
        private void SetEnabled(LoanAction button, bool on)
        {
            button.unclickable = !on; var material = button.ownedMaterial; if (!material) return;
            if (!plateTextures.TryGetValue(material, out var texture)) plateTextures[material] = texture = material.mainTexture;
            material.mainTexture = on ? texture : null; button.SetTint(on ? RepayTint : Disabled);
        }
    }
    [HarmonyPatch(typeof(EconomyUI), "Awake")] internal static class TradeLoanAttachPatch { static void Postfix(EconomyUI __instance) => TradeLoanUI.Attach(__instance); }
    internal static class TradeQuoteOpenPatch
    { internal static void Postfix(EconomyUI __instance) => __instance.GetComponent<TradeLoanUI>()?.InvalidateQuote(); }
    internal static class TradeQuoteClosePatch
    { internal static void Postfix(EconomyUI __instance) => __instance.GetComponent<TradeLoanUI>()?.InvalidateQuote(); }
    [HarmonyPatch(typeof(MissionListUI), "Start")] internal static class LedgerAttachPatch
    { [HarmonyAfter("com.raddude.sailadex")] static void Postfix(MissionListUI __instance) => LedgerUI.Attach(__instance); }
    [HarmonyPatch(typeof(MissionListUI), "SwitchMode")] internal static class LedgerModePatch
    { [HarmonyAfter("com.raddude.sailadex", "com.raddude.economicevents")] static void Postfix(MissionListUI __instance, MissionListMode mode) => __instance.GetComponent<LedgerUI>()?.Select(mode); }
    [HarmonyPatch(typeof(MissionListUI), "HideUI")] internal static class LedgerHidePatch { static void Postfix(MissionListUI __instance) => __instance.GetComponent<LedgerUI>()?.Hide(); }
    internal static class LedgerOfficePatch { internal static void Postfix(MissionListUI __instance) => __instance.GetComponent<LedgerUI>()?.Hide(); }

    [Serializable] public sealed class RentalState
    {
        public int ship, region, currency, startDay, charges, deposit, daily, lastDay;
    }

    internal static class RentalDirt
    {
        internal const byte CleanPixel = 13;
        internal static Color32[] Pixels(Texture texture)
        {
            if (texture is Texture2D readable && readable.isReadable) return readable.GetPixels32();
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active; Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, target); RenderTexture.active = target;
                copy = new Texture2D(texture.width, texture.height, TextureFormat.ARGB32, false);
                copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); copy.Apply();
                return copy.GetPixels32();
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); if (copy) UnityEngine.Object.Destroy(copy); }
        }
        internal static double CleanShare(Texture texture)
        {
            if (!texture) return 1;
            var pixels = Pixels(texture); if (pixels.Length == 0) return 1;
            int clean = 0; foreach (var p in pixels) if (p.a <= CleanPixel) clean++;
            return (double)clean / pixels.Length;
        }
    }

    internal static class Rentals
    {
        internal enum Ending { Unpaid, Sank, Lender }
        internal struct Bill
        {
            internal int days, rent, repair, sails, clean, deposit;
            internal bool torn;
            internal int Total => rent + repair + sails + clean - deposit;
        }
        internal static RentalState Current => World.State.rental;
        internal static PurchasableBoat Ship() => Current != null ? Pledges.Find(Current.ship) : null;
        internal static bool Is(PurchasableBoat b) => b && Current != null && Pledges.Index(b) == Current.ship;
        internal static bool IsIndex(int index) => Current != null && Current.ship == index;
        internal static int RegionOf(PurchasableBoat b) => Is(b) ? Current.region : -1;
        internal static string Name(int index) => Pledges.Name(index);
        internal static string Coin(int currency) => Content.Coin(currency);
        internal static string Money(int amount, int currency) => amount.ToString("N0") + " " + Coin(currency);

        private static readonly Dictionary<PurchasableBoat, Port> homes = new Dictionary<PurchasableBoat, Port>();
        internal static Port HomePort(PurchasableBoat b)
        {
            if (!b || Port.ports == null) return null;
            var spot = ShuffleSpots.Of(b); if (spot != null) return spot.port;
            if (homes.TryGetValue(b, out var known) && known) return known;
            Port port = null; var ropes = b.GetComponent<BoatMooringRopes>();
            if (ropes) foreach (var cleat in new[] { ropes.mooringFront, ropes.mooringBack }) if (!port && cleat) port = Pledges.PortOf(Pledges.Island(cleat));
            if (!port) port = NearestPort(Pledges.Berth(b, out var berth, out _) ? berth : b.transform.position);
            if (port) homes[b] = port;
            return port;
        }
        internal static Port NearestPort(Vector3 at) => Port.ports.Where(p => p && Rules.LookupPort(p.portIndex)).OrderBy(p => { var d = p.transform.position - at; d.y = 0; return d.sqrMagnitude; }).FirstOrDefault();
        internal static int HomeRegion(PurchasableBoat b) { var port = HomePort(b); return port ? MarketEntry.Reputations.Account(port) : -1; }
        internal static int Currency(int region) => Bottomry.LocalCurrency(region);
        internal static double Value(PurchasableBoat b, int currency) => Rules.RentalValue(b.price, MarketEntry.Fx.State.smooth[MarketEntry.FxRules.GoldCurrency], MarketEntry.Fx.State.smooth[currency]);

        internal static bool HasCleats(PurchasableBoat b) => Pledges.HomeCleats(b, out _, out _);
        internal static bool Tied(PurchasableBoat b, Transform cleat)
        {
            var ropes = b ? b.GetComponent<BoatMooringRopes>() : null; var button = cleat ? cleat.GetComponent<GPButtonDockMooring>() : null;
            return ropes && button && button.spring && ropes.ropes.Any(r => r && r.IsMoored() && Fields.Get<SpringJoint>(r, "mooredToSpring") == button.spring);
        }
        internal static bool AtHomeCleats(PurchasableBoat b) => Pledges.HomeCleats(b, out var front, out var back) && Tied(b, front) && Tied(b, back);
        internal static bool NearBerth(PurchasableBoat b, float metres) => Pledges.Berth(b, out var p, out _) && (b.transform.position - p).sqrMagnitude < metres * metres;
        internal static bool Moored(PurchasableBoat b)
        {
            if (!b) return false;
            if (HasCleats(b)) return AtHomeCleats(b);
            var ropes = b.GetComponent<BoatMooringRopes>();
            return NearBerth(b, BerthRing.Radius) && ropes && (ropes.AnyRopeMoored() || ropes.anchor && ropes.anchor.IsSet());
        }
        internal static bool ForRent(PurchasableBoat b) => Pledges.IsShip(b) && !Pledges.Owned(b) && b.price > 0 && Bottomry.Seized(Pledges.Index(b)) == null &&
            !World.State.unrentable.Contains(Pledges.Index(b)) && !Pledges.Sunk(b) && NearBerth(b, HasCleats(b) ? 15 : 25) && Pledges.SaleButton(b) && HomeRegion(b) >= 0;

        internal static string Refusal(PurchasableBoat b)
        {
            if (!World.Ready || World.SaveBlocked) return "Economy unavailable";
            if (!ForRent(b)) return "Not for rent";
            int region = HomeRegion(b), level = MarketEntry.Reputations.Level(region);
            if (level < Rules.RentalLevel) return "Needs " + BookUI.RegionName(region) + " reputation " + Rules.RentalLevel + " (you have " + level + ")";
            if (Current != null) return "You already rent the " + Name(Current.ship);
            if (PlayerGold.currency.Any(c => c < 0)) return "No rentals while your money is negative";
            int currency = Currency(region); double value = Value(b, currency);
            if (Rules.RentalDaily(value) <= 0) return "The " + Name(Pledges.Index(b)) + " can't be rented";
            int deposit = Rules.RentalDeposit(value);
            if (PlayerGold.currency[currency] < deposit) return "Not enough " + Coin(currency) + " for the deposit (need " + deposit.ToString("N0") + ")";
            return null;
        }
        internal static bool Rent(PurchasableBoat b)
        {
            MarketEntry.Fx.AdvanceDay(GameState.day);
            var refusal = Refusal(b); if (refusal != null) { Notice.Show(refusal); return false; }
            int index = Pledges.Index(b), region = HomeRegion(b), currency = Currency(region); double value = Value(b, currency);
            int deposit = Rules.RentalDeposit(value), daily = Rules.RentalDaily(value);
            Spend(currency, deposit);
            b.GetComponent<SaveableObject>().extraSetting = true;
            var sign = Fields.Get<GameObject>(b, "purchaseUI"); if (sign) sign.SetActive(false);
            ResetJibs(b); Restore(b);
            World.State.rental = new RentalState { ship = index, region = region, currency = currency, startDay = GameState.day, deposit = deposit, daily = daily, lastDay = GameState.day };
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            return true;
        }
        private static void ResetJibs(PurchasableBoat b)
        {
            var refs = b.GetComponent<BoatRefs>(); if (!refs || refs.masts == null) return;
            foreach (var mast in refs.masts)
                if (mast && mast.sails != null)
                    foreach (var sail in mast.sails) { var jib = sail ? sail.GetComponent<JibAngleMaster>() : null; if (jib) jib.ResetHingeRestingRot(); }
        }
        internal static void Restore(PurchasableBoat b)
        {
            var damage = b.GetComponent<BoatDamage>(); if (damage) { damage.hullDamage = 0; damage.waterLevel = 0; }
            foreach (var dirt in Cleanables(b)) dirt.CleanFully();
            SailDamageCompatibility.Mend(b);
        }
        private static IEnumerable<CleanableObject> Cleanables(PurchasableBoat b)
        {
            var so = b.GetComponent<SaveableObject>(); var main = so ? so.GetCleanable() : null;
            if (!main) yield break;
            yield return main;
            if (so.extraCleanables != null) foreach (var extra in so.extraCleanables) if (extra) yield return extra;
        }

        internal static float Rate(int currency) => CurrencyMarket.instance ? CurrencyMarket.instance.currentPrices[currency] : (float)MarketEntry.Fx.State.rates[currency];
        internal static bool Repaired(PurchasableBoat b) { var d = b.GetComponent<BoatDamage>(); return !d || d.hullDamage <= 0; }
        internal static int RepairFee(PurchasableBoat b, int currency) { var d = b.GetComponent<BoatDamage>(); return d ? Rules.RepairFee(b.price, Rate(currency), d.hullDamage, d.waterUnitsCapacity) : 0; }
        internal static bool Dirtable(PurchasableBoat b) => b.GetComponent<SaveableObject>().GetCleanable();
        internal static bool Clean(PurchasableBoat b)
        {
            foreach (var dirt in Cleanables(b)) if (RentalDirt.CleanShare(dirt.GetCurrentDirtTex()) < Rules.RentalCleanShare) return false;
            return true;
        }
        internal static int CleaningFee(PurchasableBoat b, int currency) => Dirtable(b) ? Rules.CleaningFee(b.price, Rate(currency)) : 0;
        internal static int DaysDue => Rules.RentalDays(Current.startDay, GameState.day, Current.charges);
        internal static Bill BillFor(PurchasableBoat b, int days, bool panel = false)
        {
            var r = Current; int sails = SailDamageCompatibility.RepairFee(b, Rate(r.currency), out bool torn);
            return new Bill { days = days, rent = checked(days * r.daily), repair = Repaired(b) ? 0 : 2 * RepairFee(b, r.currency), sails = checked(2 * sails), torn = torn,
                clean = (panel ? PanelClean(b) : Clean(b)) ? 0 : 2 * CleaningFee(b, r.currency), deposit = r.deposit };
        }
        private const float PanelDirtSeconds = 5;
        private static PurchasableBoat panelBoat; private static float panelDirtAt; private static bool panelClean;
        internal static void ForgetPanelDirt() => panelBoat = null;
        internal static bool PanelClean(PurchasableBoat b)
        {
            if (b != panelBoat || Time.unscaledTime - panelDirtAt >= PanelDirtSeconds) { panelBoat = b; panelDirtAt = Time.unscaledTime; panelClean = Clean(b); }
            return panelClean;
        }

        private static void Spend(int currency, int amount)
        {
            if (amount <= 0) return;
            PlayerGold.currency[currency] -= amount;
            if (DayLogs.instance) DayLogs.instance.dayLogs[currency].LogTransaction(-amount, TransactionCategory.boat);
            if (MoneyNotification.instance) MoneyNotification.instance.PlayNotif(-amount, currency);
        }
        private static void Receive(int currency, int amount)
        {
            if (amount <= 0) return;
            PlayerGold.currency[currency] += amount;
            if (DayLogs.instance) DayLogs.instance.dayLogs[currency].LogTransaction(amount, TransactionCategory.boat);
            if (MoneyNotification.instance) MoneyNotification.instance.PlayNotif(amount, currency);
        }
        private static void Settle(RentalState r, int total)
        {
            if (total > 0) Loans.Debit(r.region, total, r.currency, TransactionCategory.boat);
            else Receive(r.currency, -total);
        }
        private static void ChargeLoans(int index)
        {
            foreach (var l in Bottomry.On(index).ToArray()) { World.State.bottomry.Remove(l); Bottomry.Charge(l, Bottomry.Owed(l)); }
        }

        internal static string ReturnRefusal(PurchasableBoat b)
        {
            if (!World.Ready || World.SaveBlocked) return "Economy unavailable";
            if (!Is(b)) return "Not your rental";
            var lenders = Bottomry.On(Current.ship).Select(l => BookUI.RegionName(l.region)).Distinct().ToArray();
            if (lenders.Length > 0) return "Pledged in " + string.Join(", ", lenders) + ": repay the loan first";
            if (!Moored(b)) return HasCleats(b) ? "Moor it at the two red cleats of its berth" : "Anchor or tie it up in the red circle";
            return null;
        }
        internal static bool Return(PurchasableBoat b)
        {
            MarketEntry.Fx.AdvanceDay(GameState.day);
            var refusal = ReturnRefusal(b); if (refusal != null) { Notice.Show(refusal); return false; }
            var r = Current; var bill = BillFor(b, DaysDue);
            Settle(r, bill.Total);
            Pledges.Unown(b); Restore(b);
            if (!HasCleats(b) && !NearBerth(b, 1)) Pledges.HomeLater(b);
            ShuffleSpots.Hold(b);
            World.State.rental = null;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            return true;
        }
        internal static void EndForUninstall()
        {
            var r = Current; if (r == null) return;
            ForcedEnd(Ship(), Ending.Unpaid, DaysDue, null, "Rental ended: the " + Name(r.ship) + " was handed back");
        }
        private static void ForcedEnd(PurchasableBoat b, Ending ending, int days, List<ShipItem> ghosts, string notice)
        {
            var r = Current; string after = "";
            if (b)
            {
                Settle(r, BillFor(b, days).Total);
                if (PlayerGold.currency[r.currency] < 0) after = ". " + Coin(r.currency) + ": " + PlayerGold.currency[r.currency].ToString("N0");
            }
            World.State.rental = null;
            RentalPanel.Close();
            if (b)
            {
                bool aboard = ForcedMove.Aboard(b);
                Pledges.Unown(b);
                ForcedMove.Queue(aboard, b, ending == Ending.Sank, true, ghosts);
            }
            Notice.Show(notice + after);
        }
        internal static void AdvanceDay(int day)
        {
            var r = Current;
            if (r == null || !World.Ready || World.Loading || World.SaveBlocked || Startup.BlocksGameplay || GameState.currentlyLoading) return;
            if (day > r.lastDay)
            {
                r.lastDay = day;
                if (day == Rules.NextRentDay(r.startDay, r.charges) - 1) Notice.Show("Rent due tomorrow: " + Money(Rules.RentalPeriod * r.daily, r.currency) + " (" + Name(r.ship) + ")");
            }
            if (!GameState.playing || GameState.recovering || ForcedMove.Moving || GameState.currentShipyard) return;
            if (day < Rules.NextRentDay(r.startDay, r.charges)) return;
            var b = Ship(); if (!b) return;
            while (Current != null && day >= Rules.NextRentDay(Current.startDay, Current.charges))
            {
                r = Current; int due = checked(Rules.RentalPeriod * r.daily);
                if (PlayerGold.currency[r.currency] >= due)
                {
                    Spend(r.currency, due); r.charges++;
                    Notice.Show("Rent paid: " + Money(due, r.currency) + " (" + Name(r.ship) + ")");
                    continue;
                }
                ChargeLoans(r.ship);
                ForcedEnd(b, Ending.Unpaid, Math.Max(Rules.RentalPeriod, DaysDue), null, "Couldn't pay the rent: the " + Name(r.ship) + " was taken back");
            }
        }
        internal static void Sank(SaveableObject hull, List<ShipItem> ghosts)
        {
            var b = hull.GetComponent<PurchasableBoat>(); int index = hull.sceneIndex;
            int percent = Recovery.GetRecoveryPercentageCost();
            for (int c = 0; c < 4; c++)
            {
                if (PlayerGold.currency[c] <= 0) continue;
                int fee = Mathf.RoundToInt(PlayerGold.currency[c] * (percent * .01f)); if (fee <= 0) continue;
                PlayerGold.currency[c] -= fee;
                if (DayLogs.instance) DayLogs.instance.dayLogs[c].LogRecovery(-fee);
            }
            if (SinkAndCharge(index))
            {
                if (!World.State.burned.Contains(index)) World.State.burned.Add(index);
                if (!World.State.unrentable.Contains(index)) World.State.unrentable.Add(index);
                LoanGate.StartPause();
            }
            PlayerNeeds.water = 100; PlayerNeeds.food = 100; PlayerNeeds.foodDebt = 100; PlayerNeeds.sleepDebt = 100;
            PlayerNeeds.sleep = 100; PlayerNeeds.vitamins = 100; PlayerNeeds.protein = 100;
            ForcedEnd(b, Ending.Sank, DaysDue, ghosts, "The " + Name(index) + " sank and was taken back");
        }
        internal static bool SinkAndCharge(int index)
        {
            var levels = MarketEntry.Reputations.Levels(Bottomry.On(index).Select(l => l.region));
            if (levels.Count == 0) return false;
            MarketEntry.Reputations.Sink(levels);
            ChargeLoans(index);
            return true;
        }
        internal static bool Bankruptcy(int region)
        {
            var r = Current; if (r == null) return false;
            var forgiven = Bottomry.On(r.ship).Where(l => l.region == region).ToArray(); if (forgiven.Length == 0) return false;
            foreach (var l in forgiven) { Bottomry.TakeBack(l); World.State.bottomry.Remove(l); }
            if (!World.State.burned.Contains(r.ship)) World.State.burned.Add(r.ship);
            ChargeLoans(r.ship);
            ForcedEnd(Ship(), Ending.Lender, DaysDue, null, "Bankruptcy in " + BookUI.RegionName(region) + ": the lender took the " + Name(r.ship) + " back");
            return true;
        }
        internal static void TakenByLender(PurchasableBoat b, BottomryLoan l, int rest)
        {
            int index = Pledges.Index(b);
            Bottomry.Charge(l, rest); ChargeLoans(index);
            ForcedEnd(b, Ending.Lender, DaysDue, null, "The " + BookUI.RegionName(l.region) + " lender took the " + Name(index) + " back");
        }
        internal static void Loaded()
        {
            homes.Clear();
            var r = Current; if (r == null) return;
            var b = Ship();
            if (!b) { World.State.rental = null; Plugin.Log.LogWarning("The rented ship " + r.ship + " is not in the scene; the rental ended."); return; }
            b.GetComponent<SaveableObject>().extraSetting = true;
            var sign = Fields.Get<GameObject>(b, "purchaseUI"); if (sign) sign.SetActive(false);
        }
    }

    public sealed class RentalSign : MonoBehaviour
    {
        private static readonly Dictionary<int, Vector3> places = new Dictionary<int, Vector3>
        {
            { 10, new Vector3(-.082f, 4.067f, 2.117f) }, { 20, new Vector3(-.067f, 4.498f, 4.387f) }, { 30, new Vector3(-.045f, 4.067f, 2.035f) },
            { 90, new Vector3(.104f, 3.681f, 3.248f) }, { 80, new Vector3(-.012f, 4.326f, 11.724f) }, { 70, new Vector3(0, 5.494f, -10.442f) },
            { 40, new Vector3(.7065f, 2.237f, -.2875f) }, { 50, new Vector3(-.7113f, 4.047f, 6.1093f) },
        };
        private static float poll;
        internal PurchasableBoat boat; internal GameObject scroll; internal TextMesh text, label; internal LoanAction button;
        private GPButtonDockMooring[] marked = new GPButtonDockMooring[0];
        private float timer; private bool occupiedNoted;

        internal static void Poll()
        {
            if ((poll -= Time.unscaledDeltaTime) > 0) return; poll = 1;
            Pledges.RecordBerths(); Pledges.TieWaiting(); Pledges.SendHomeLater();
            foreach (var b in Pledges.All())
                if (Pledges.IsShip(b) && !b.GetComponent<RentalSign>() && Fields.Get<GameObject>(b, "purchaseUI"))
                    b.gameObject.AddComponent<RentalSign>().Build(b);
        }
        private void Build(PurchasableBoat b)
        {
            boat = b; var sign = Fields.Get<GameObject>(b, "purchaseUI");
            bool was = sign.activeSelf; sign.SetActive(false);
            scroll = Instantiate(sign, sign.transform.parent);
            sign.SetActive(was);
            scroll.name = "boat rental UI";
            var buy = scroll.GetComponentInChildren<GPButtonPurchaseBoat>(true);
            if (!buy) { Destroy(scroll); scroll = null; return; }
            var plate = buy.gameObject; DestroyImmediate(buy);
            foreach (var extra in plate.GetComponents<Component>()) if (extra && extra.GetType().Name == "Outline") DestroyImmediate(extra);
            button = plate.AddComponent<LoanAction>(); button.action = Open; button.lookText = "";
            var texts = scroll.GetComponentsInChildren<TextMesh>(true);
            label = texts.FirstOrDefault(t => t.transform.parent == plate.transform.parent);
            text = texts.FirstOrDefault(t => t != label);
            if (!text || !label) { Destroy(scroll); scroll = null; return; }
            var fit = text.gameObject.AddComponent<LoanTextFit>(); fit.originalScale = text.transform.localScale; fit.maxWidth = .40f;
            var t0 = scroll.transform; t0.localRotation = sign.transform.localRotation; t0.localScale = sign.transform.localScale;
            if (places.TryGetValue(Pledges.Index(b), out var place) && sign.transform.parent == b.transform) t0.localPosition = place;
            else
            {
                var mesh = sign.GetComponent<MeshFilter>();
                float height = (mesh && mesh.sharedMesh ? mesh.sharedMesh.bounds.size.y : .418f) * sign.transform.localScale.y;
                t0.localPosition = sign.transform.localPosition + sign.transform.localRotation * Vector3.up * (height + .06f);
            }
            scroll.SetActive(false);
        }
        private void Open()
        {
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound();
            RentalPanel.Open(boat);
        }
        private void Update()
        {
            if (!boat) { Destroy(this); return; }
            if ((timer -= Time.unscaledDeltaTime) > 0) return; timer = .25f;
            if (!boat.GetComponent<SaveableObject>()) { if (scroll) Destroy(scroll); Destroy(this); return; }
            Cleats();
            if (!scroll) return;
            bool rented = World.Ready && Rentals.Is(boat);
            bool show = World.Ready && (rented ? Rentals.Moored(boat) : Rentals.ForRent(boat));
            if (scroll.activeSelf != show) scroll.SetActive(show);
            if (!show) return;
            if (rented) { text.text = "RETURN BOAT\n\nmoored at its berth"; label.text = "Return"; return; }
            int region = Rentals.HomeRegion(boat), currency = Rentals.Currency(region);
            text.text = MarketEntry.Reputations.Level(region) < Rules.RentalLevel ? "BOAT RENTAL\n\nneeds " + BookUI.RegionName(region) + " rep. " + Rules.RentalLevel
                : "BOAT RENTAL\n\n" + Rentals.Money(Rules.RentalDaily(Rentals.Value(boat, currency)), currency) + " a day";
            label.text = "Rent";
        }
        private void Cleats()
        {
            bool sailing = World.Ready && Rentals.Is(boat) && !GameState.currentlyLoading && GameState.currentBoat && GameState.currentBoat.IsChildOf(boat.transform);
            BerthRing.Follow(boat, sailing);
            Transform front = null, back = null; bool aboard = sailing && Pledges.HomeCleats(boat, out front, out back);
            var cleats = aboard ? new[] { front, back }.Select(c => c.GetComponent<GPButtonDockMooring>()).Where(c => c).ToArray() : NoCleats;
            foreach (var c in marked) if (c && !cleats.Contains(c)) c.enableRedOutline = false;
            marked = cleats;
            if (cleats.Length == 0) { occupiedNoted = false; return; }
            bool both = cleats.All(c => Rentals.Tied(boat, c.transform));
            foreach (var c in cleats)
            {
                bool tied = Rentals.Tied(boat, c.transform);
                c.enableRedOutline = !both && !tied;
                if (tied && !both) c.FlashOutline(.6f);
            }
            bool occupied = Rentals.NearBerth(boat, 80) && cleats.Any(c => !Rentals.Tied(boat, c.transform) && Pledges.CleatTaken(c));
            if (occupied) { if (!occupiedNoted) Notice.Show("Berth occupied: move the other ship"); occupiedNoted = true; }
            else if (!Rentals.NearBerth(boat, 120)) occupiedNoted = false;
        }
        private void OnDisable() { BerthRing.Hide(boat); foreach (var c in marked) if (c) c.enableRedOutline = false; marked = NoCleats; }
        private static readonly GPButtonDockMooring[] NoCleats = new GPButtonDockMooring[0];
    }

    internal static class BerthRing
    {
        internal const float Radius = 25;
        private const float Width = .7f, Rise = .35f, Seen = 300; private const int Parts = 64;
        private static GameObject ring; private static PurchasableBoat around;
        internal static void Follow(PurchasableBoat b, bool aboard)
        {
            if (!aboard || Rentals.HasCleats(b) || !Pledges.Berth(b, out var at, out _) || (b.transform.position - at).sqrMagnitude > Seen * Seen) { Hide(b); return; }
            if (!ring) ring = Make();
            around = b; at.y = (Crest.OceanRenderer.Instance ? Crest.OceanRenderer.Instance.SeaLevel : 0f) + Rise;
            ring.transform.position = at; if (!ring.activeSelf) ring.SetActive(true);
        }
        internal static void Hide(PurchasableBoat b) { if (around != b) return; around = null; if (ring) ring.SetActive(false); }
        private static GameObject Make()
        {
            var points = new Vector3[Parts * 2]; var faces = new int[Parts * 6];
            for (int i = 0; i < Parts; i++)
            {
                var way = Quaternion.Euler(0, 360f * i / Parts, 0) * Vector3.forward; int a = i * 2, next = (a + 2) % points.Length, at = i * 6;
                points[a] = way * (Radius - Width / 2); points[a + 1] = way * (Radius + Width / 2);
                faces[at] = a; faces[at + 1] = a + 1; faces[at + 2] = next + 1; faces[at + 3] = a; faces[at + 4] = next + 1; faces[at + 5] = next;
            }
            var made = new GameObject("boat rental ring"); made.transform.SetParent(Refs.shiftingWorld, false);
            made.AddComponent<MeshFilter>().sharedMesh = new Mesh { vertices = points, triangles = faces, normals = Enumerable.Repeat(Vector3.up, points.Length).ToArray() };
            var red = new Material(Shader.Find("Standard")) { color = new Color(.85f, .05f, .03f) };
            red.EnableKeyword("_EMISSION"); red.SetColor("_EmissionColor", new Color(.35f, .01f, .01f)); red.SetFloat("_Glossiness", .1f);
            var draw = made.AddComponent<MeshRenderer>(); draw.sharedMaterial = red; draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; draw.receiveShadows = false;
            return made;
        }
    }

    public sealed class RentalPanel : MonoBehaviour
    {
        internal static RentalPanel Instance;
        private GameObject root, rentPage, returnPage; private Transform details;
        private TextMesh title, info, status, note, totalLabel, totalAmount, rule;
        private readonly TextMesh[] leftLabels = new TextMesh[3], leftValues = new TextMesh[3], leftNotes = new TextMesh[3];
        private readonly TextMesh[] rightLabels = new TextMesh[2], rightValues = new TextMesh[2];
        private readonly TextMesh[] billLabels = new TextMesh[5], billAmounts = new TextMesh[5], walletLabels = new TextMesh[2], walletAmounts = new TextMesh[2];
        private LoanAction confirm, close; private TextMesh confirmText, closeText; private Material confirmMaterial; private Color confirmColor;
        private PurchasableBoat boat; private float timer;
        internal static bool IsOpen => Instance && Instance.root && Instance.root.activeSelf;
        internal static void Open(PurchasableBoat b)
        {
            if (!b || !World.Ready) return;
            if (!Instance || !Instance.root)
            {
                var anchor = CurrencyExchangeUI.instance ? CurrencyExchangeUI.instance.transform.parent : null; if (!anchor) return;
                var holder = new GameObject("ship rental UI"); holder.layer = anchor.gameObject.layer; holder.transform.SetParent(anchor, false);
                holder.SetActive(false);
                Instance = holder.AddComponent<RentalPanel>();
                if (!Instance.Build(holder)) { Destroy(holder); Instance = null; return; }
            }
            Instance.Show(b);
        }
        internal static void Close() { if (IsOpen) Instance.Hide(); }

        private bool Build(GameObject holder)
        {
            root = holder;
            var mission = root.transform.parent.Find("mission UI");
            var bgSource = mission ? mission.Find("mission_details_UI_bg") : null; var source = bgSource ? bgSource.Find("details UI") : null;
            var titleSource = source ? source.Find("text name") : null;
            var labelSource = source ? source.Cast<Transform>().FirstOrDefault(t => t.name == "static text") : null;
            var valueSource = source ? source.Find("text (destination)") : null; var buttonSource = source ? source.Cast<Transform>().FirstOrDefault(t => t.name == "accept/cancel button") : null;
            if (!titleSource || !labelSource || !valueSource || !buttonSource) { Plugin.Log.LogWarning("Rental scroll: mission screen parts not found"); return false; }
            var bg = Instantiate(bgSource.gameObject, root.transform); bg.name = "rental scroll bg";
            foreach (var child in bg.transform.Cast<Transform>().ToArray()) DestroyImmediate(child.gameObject);
            bg.transform.localPosition = new Vector3(-.22f, -.008f, -.167f); bg.transform.localRotation = new Quaternion(-.707107f, 0, 0, .707107f);
            bg.transform.localScale = new Vector3(.658913f, 1, 1); bg.SetActive(true);
            details = new GameObject("details UI").transform; details.gameObject.layer = bg.layer; details.SetParent(bg.transform, false);
            details.localPosition = new Vector3(-.167f, -.005f, -.182f); details.localScale = new Vector3(.409766f, .27f, .270002f);
            rentPage = Group("rent page"); returnPage = Group("return page");
            var small = new Vector3(.0068f, .0085f, .0085f);
            title = Text(titleSource, details, "title", 0, .851f, .621f, null, null, null, 1.5f);
            info = Text(labelSource, rentPage.transform, "info", 0, -.30f, .648f, null, TextAnchor.MiddleCenter, TextAlignment.Center, 1.55f);
            for (int i = 0; i < 3; i++)
            {
                leftLabels[i] = Text(labelSource, rentPage.transform, "label " + i, .676f, .70f - .28f * i, .648f, null, null, null, .62f);
                leftValues[i] = Text(valueSource, rentPage.transform, "value " + i, .676f, .624f - .28f * i, .648f, null, null, null, .62f);
                leftNotes[i] = Text(labelSource, rentPage.transform, "note " + i, .676f, .55f - .28f * i, .648f, small, null, null, .62f);
            }
            for (int j = 0; j < 2; j++)
            {
                rightLabels[j] = Text(labelSource, rentPage.transform, "right label " + j, .02f, .70f - .34f * j, .648f, null, null, null, .85f);
                rightValues[j] = Text(valueSource, rentPage.transform, "right value " + j, .02f, .661f - .34f * j, .648f, null, TextAnchor.UpperLeft, TextAlignment.Left, .85f);
            }
            bool sailRow = SailDamageCompatibility.Present; int[] slot = sailRow ? new[] { 0, 1, 3, 4, 2 } : new[] { 0, 1, 2, 3 }; float step = sailRow ? .08f : .10f;
            for (int i = 0; i < slot.Length; i++)
            {
                billLabels[i] = Text(labelSource, returnPage.transform, "bill " + i, .676f, .70f - step * slot[i], .648f, null, null, null, .90f);
                billAmounts[i] = Text(valueSource, returnPage.transform, "amount " + i, -.70f, .70f - step * slot[i], .648f, null, TextAnchor.MiddleRight, TextAlignment.Right, .40f);
            }
            rule = Text(labelSource, returnPage.transform, "rule", .676f, .33f, .648f, new Vector3(.0084f, .006f, .01f), null, null, 0);
            rule.text = new string('_', 32);
            totalLabel = Text(valueSource, returnPage.transform, "total", .676f, .25f, .648f, null, null, null, .90f);
            totalAmount = Text(valueSource, returnPage.transform, "total amount", -.70f, .25f, .648f, null, TextAnchor.MiddleRight, TextAlignment.Right, .50f);
            for (int i = 0; i < 2; i++)
            {
                walletLabels[i] = Text(labelSource, returnPage.transform, "wallet " + i, .676f, .08f - .10f * i, .648f, null, null, null, .90f);
                walletAmounts[i] = Text(valueSource, returnPage.transform, "wallet amount " + i, -.70f, .08f - .10f * i, .648f, null, TextAnchor.MiddleRight, TextAlignment.Right, .40f);
            }
            note = Text(labelSource, returnPage.transform, "note", .676f, -.16f, .648f, small, null, null, 1.4f);
            status = Text(valueSource, details, "status", 0, -.32f, .648f, null, TextAnchor.MiddleCenter, TextAlignment.Center, 1.55f);
            close = Button(buttonSource, "close", .30f, () => { Click(); Hide(); }, out closeText, out _);
            confirm = Button(buttonSource, "confirm", -.433f, Confirm, out confirmText, out confirmMaterial);
            confirmColor = confirmMaterial.HasProperty("_Color") ? confirmMaterial.color : Color.white;
            closeText.text = "Close"; close.lookText = "Close";
            return true;
        }
        private GameObject Group(string name)
        {
            var go = new GameObject(name); go.layer = details.gameObject.layer; go.transform.SetParent(details, false); return go;
        }
        private static TextMesh Text(Transform source, Transform parent, string name, float x, float y, float z, Vector3? scale, TextAnchor? anchor, TextAlignment? alignment, float width)
        {
            var copy = GameText.Bare(source.gameObject, parent, name);
            copy.transform.localPosition = new Vector3(x, y, z); copy.transform.localRotation = source.localRotation; copy.transform.localScale = scale ?? source.localScale;
            var text = copy.GetComponent<TextMesh>(); text.text = ""; text.color = Color.black;
            if (anchor.HasValue) text.anchor = anchor.Value; if (alignment.HasValue) text.alignment = alignment.Value;
            if (width > 0) { var fit = copy.AddComponent<LoanTextFit>(); fit.originalScale = copy.transform.localScale; fit.maxWidth = width; }
            copy.SetActive(true);
            return text;
        }
        private LoanAction Button(Transform source, string name, float x, Action action, out TextMesh text, out Material material)
        {
            var copy = Instantiate(source.gameObject, details); copy.name = name;
            copy.transform.localPosition = new Vector3(x, -.602f, .639f);
            foreach (var part in new[] { "bg ", "text (mission count)", "bg (mission count)" }) { var c = copy.transform.Find(part); if (c) DestroyImmediate(c.gameObject); }
            var trigger = copy.transform.Find("bg+trigger");
            foreach (var extra in trigger.GetComponents<Component>()) if (!(extra is Transform) && !(extra is MeshFilter) && !(extra is MeshRenderer) && !(extra is Collider)) DestroyImmediate(extra);
            var button = trigger.gameObject.AddComponent<LoanAction>(); button.action = action;
            var renderer = trigger.GetComponent<MeshRenderer>(); material = new Material(renderer.sharedMaterial); renderer.sharedMaterial = material; button.ownedMaterial = material;
            text = copy.transform.Find("text").GetComponent<TextMesh>(); text.color = Color.black;
            copy.SetActive(true);
            return button;
        }
        private static void Click() { if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound(); }

        private void Show(PurchasableBoat b)
        {
            boat = b; Rentals.ForgetPanelDirt();
            if (!root.activeSelf) { MouseLook.ToggleMouseLookAndCursor(false); root.SetActive(true); Refs.SetPlayerControl(false); }
            timer = 0; Refresh();
        }
        private void Hide()
        {
            if (!root.activeSelf) return;
#pragma warning disable SW059
            root.SetActive(false); MouseLook.ToggleMouseLookAndCursor(true); Refs.SetPlayerControl(true); boat = null;
#pragma warning restore SW059
        }
        private void Update()
        {
            if (!root || !root.activeSelf) return;
            if (!boat || !World.Ready) { Hide(); return; }
            if ((timer -= Time.unscaledDeltaTime) > 0) return; timer = .5f;
            Refresh();
        }
        private void Confirm()
        {
            if (!boat) return;
            Click();
            if (Rentals.Is(boat) ? Rentals.Return(boat) : Rentals.Rent(boat)) Hide(); else Refresh();
        }
        private void Enable(bool can)
        {
            confirm.unclickable = !can;
            if (confirmMaterial.HasProperty("_Color")) confirmMaterial.color = can ? confirmColor : new Color(.604f, .604f, .604f, confirmColor.a);
        }
        internal void Refresh()
        {
            if (!boat) return;
            int index = Pledges.Index(boat); string name = Pledges.Name(index);
            bool returning = Rentals.Is(boat);
            rentPage.SetActive(!returning); returnPage.SetActive(returning);
            if (!returning)
            {
                int region = Rentals.HomeRegion(boat), currency = Rentals.Currency(region), level = MarketEntry.Reputations.Level(region);
                double value = Rentals.Value(boat, currency);
                title.text = "Rent the " + name;
                leftLabels[0].text = "Deposit:"; leftValues[0].text = Rentals.Money(Rules.RentalDeposit(value), currency); leftNotes[0].text = "refunded on return";
                leftLabels[1].text = "Daily rent:"; leftValues[1].text = Rentals.Money(Rules.RentalDaily(value), currency); leftNotes[1].text = "taken every " + Rules.RentalPeriod + " days";
                leftLabels[2].text = "Needs:"; leftValues[2].text = BookUI.RegionName(region) + " reputation " + Rules.RentalLevel; leftNotes[2].text = "you have level " + level;
                rightLabels[0].text = "To return the ship:";
                rightValues[0].text = Rentals.HasCleats(boat) ? "moor it at the two\nred cleats of this berth" : "anchor or tie it up\nin the red circle here";
                rightLabels[1].text = "Not repaired or not clean?"; rightValues[1].text = "you pay double the repair\nand cleaning fee";
                var refusal = Rentals.Refusal(boat);
                info.text = refusal ?? "If you can't pay the rent when it is due, the ship will\nbe forced retrieved and you are sent to your own ship.";
                status.text = "";
                confirmText.text = "Confirm rent"; confirm.lookText = "Confirm rent"; Enable(refusal == null);
                return;
            }
            var r = Rentals.Current; var bill = Rentals.BillFor(boat, Rentals.DaysDue, panel: true);
            title.text = "Return the " + name;
            billLabels[0].text = "Rent, " + LoanGate.Days(bill.days) + " x " + r.daily.ToString("N0"); billAmounts[0].text = bill.rent.ToString("N0");
            billLabels[1].text = bill.repair > 0 ? "Repair not done, 2 x " + (bill.repair / 2).ToString("N0") : Rentals.Repaired(boat) ? "Repaired" : "Repair (almost nothing to do)";
            billAmounts[1].text = bill.repair.ToString("N0");
            billLabels[2].text = !Rentals.Dirtable(boat) ? "No hull cleaning needed" : bill.clean > 0 ? "Cleaning not done, 2 x " + (bill.clean / 2).ToString("N0") : "Clean";
            billAmounts[2].text = bill.clean.ToString("N0");
            billLabels[3].text = "Deposit refunded"; billAmounts[3].text = "-" + bill.deposit.ToString("N0");
            if (billLabels[4])
            {
                billLabels[4].text = bill.sails > 0 ? "Sails not patched, 2 x " + (bill.sails / 2).ToString("N0") : bill.torn ? "Sails (almost nothing to patch)" : "Sails patched";
                billAmounts[4].text = bill.sails.ToString("N0");
            }
            int total = bill.Total, have = PlayerGold.currency[r.currency];
            totalLabel.text = total >= 0 ? "Total to pay" : "You receive"; totalAmount.text = Rentals.Money(Math.Abs(total), r.currency);
            walletLabels[0].text = "Your " + PlayerGold.GetCurrencyName(r.currency); walletAmounts[0].text = have.ToString("N0");
            walletLabels[1].text = "After paying"; walletAmounts[1].text = ((long)have - total).ToString("N0");
            note.text = "Items left aboard stay on the boat.";
            var why = Rentals.ReturnRefusal(boat);
            status.text = why ?? "";
            confirmText.text = "Return"; confirm.lookText = "Return"; Enable(why == null);
        }
    }
    internal static class RentalPanelEscapePatch
    {
        internal static bool Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!RentalPanel.IsOpen || !GameState.playing || GameState.currentlyLoading || GameState.currentShipyard) return true;
            if (!Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.F10) && !Input.GetKeyDown(KeyCode.JoystickButton6)) return true;
            RentalPanel.Close(); return false;
        }
    }

    internal static class SailWearCompatibility
    {
        internal static void Install(Harmony harmony)
        {
#pragma warning disable SW016
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(SailDamageCompatibility.Guid, out var info) || info.Instance == null) return;
#pragma warning restore SW016
            var model = info.Instance.GetType().Assembly.GetType("SailDamage.DamageModel");
            var sail = model == null ? null : AccessTools.Method(model, "AddDamage", new[] { typeof(Sail), typeof(float) });
            var stud = model == null ? null : AccessTools.Method(model, "AddStuddingDamage", new[] { typeof(Sail), typeof(int), typeof(float) });
            if (sail == null || stud == null) { Plugin.Log?.LogWarning("Sail Damage: the Master Shipwright can't slow its tearing: its DamageModel changed."); return; }
            harmony.Patch(sail, prefix: new HarmonyMethod(typeof(SailWearCompatibility), nameof(Sails)));
            harmony.Patch(stud, prefix: new HarmonyMethod(typeof(SailWearCompatibility), nameof(Studs)));
            Plugin.Log?.LogInfo("Sail Damage: in the sea of a region with a Master Shipwright, sails tear slower.");
        }
        private static void Sails(ref float __1) { __1 *= FleetTraderEntry.CouncilSea.Wear(); }
        private static void Studs(ref float __2) { __2 *= FleetTraderEntry.CouncilSea.Wear(); }
    }
    internal static class SailDamageCompatibility
    {
        internal const string Guid = "kap.saildamage";
        internal const string PatchSails = "1000";
        private static bool looked, warned; private static FieldInfo model, share; private static MethodInfo boatSails, holeArea, damage, patched, marks, mend, fullArea;
        private static object Model()
        {
            if (!looked)
            {
                looked = true;
                try
                {
#pragma warning disable SW016
                    if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info.Instance == null) return null;
#pragma warning restore SW016
                    var asm = info.Instance.GetType().Assembly;
                    Type dm = asm.GetType("SailDamage.DamageModel"), stud = asm.GetType("SailDamage.StuddingCompat"), plugin = asm.GetType("SailDamage.Plugin");
                    model = dm == null ? null : AccessTools.Field(dm, "Instance"); share = plugin == null ? null : AccessTools.Field(plugin, "ShipyardRepairShare");
                    boatSails = dm == null ? null : AccessTools.Method(dm, "BoatSails", new[] { typeof(Transform) });
                    holeArea = dm == null ? null : AccessTools.Method(dm, "HoleArea", new[] { typeof(Sail) });
                    damage = dm == null ? null : AccessTools.Method(dm, "GetDamage", new[] { typeof(Sail) });
                    patched = dm == null ? null : AccessTools.Method(dm, "GetPatched", new[] { typeof(Sail) });
                    marks = dm == null ? null : AccessTools.Method(dm, "HasStuddingMarks", new[] { typeof(Sail) });
                    mend = dm == null ? null : AccessTools.Method(dm, "Mend", new[] { typeof(Sail) });
                    fullArea = stud == null ? null : AccessTools.Method(stud, "FullArea", new[] { typeof(Sail) });
                    if (model == null || !model.IsStatic || share == null || !share.IsStatic || share.FieldType != typeof(BepInEx.Configuration.ConfigEntry<float>) || boatSails == null ||
                        holeArea == null || damage == null || patched == null || marks == null || mend == null || fullArea == null)
                    { model = null; Warn("its DamageModel, StuddingCompat or ShipyardRepairShare changed"); return null; }
                    Plugin.Log.LogInfo("Sail Damage: a rented ship's sails may be patched at a shipyard; returned torn, they cost double the yard's price.");
                }
                catch (Exception e) { model = null; Warn(e.Message); return null; }
            }
            var instance = model?.GetValue(null) as UnityEngine.Object;
            return instance ? instance : null;
        }
        private static void Warn(string why) { if (warned) return; warned = true; Plugin.Log.LogWarning("Sail Damage rental compatibility unavailable: " + why + "."); }
        internal static bool Present => Content.ModLoaded(Guid);
        private static Sail[] Installed(PurchasableBoat b) =>
            b ? ((Sail[])boatSails.Invoke(null, new object[] { b.transform }) ?? new Sail[0]).Where(s => s && s.IsInstalled()).ToArray() : new Sail[0];
        internal static int RepairFee(PurchasableBoat b, float rate, out bool torn)
        {
            torn = false; var m = Model(); if (m == null || !b) return 0;
            try
            {
                var holes = new List<Rules.SailHoles>();
                foreach (var s in Installed(b))
                {
                    float hole = (float)holeArea.Invoke(m, new object[] { s }); if (hole > 0f) torn = true;
                    holes.Add(new Rules.SailHoles { Price = s.GetSailPrice(), Hole = hole, Area = s.sailArea, Full = (float)fullArea.Invoke(null, new object[] { s }) });
                }
                return Rules.SailRepairFee(holes, rate, ((BepInEx.Configuration.ConfigEntry<float>)share.GetValue(null)).Value);
            }
            catch (Exception e) { Warn((e.InnerException ?? e).Message); torn = false; return 0; }
        }
        internal static void Mend(PurchasableBoat b)
        {
            var m = Model(); if (m == null || !b) return;
            try
            {
                foreach (var s in Installed(b))
                    if ((float)damage.Invoke(m, new object[] { s }) > 0f || (float)patched.Invoke(m, new object[] { s }) > 0f || (bool)marks.Invoke(m, new object[] { s }))
                        mend.Invoke(m, new object[] { s });
            }
            catch (Exception e) { Warn((e.InnerException ?? e).Message); }
        }
    }

    internal static class ShuffleSpots
    {
        internal const string Guid = "com.skeptic043.sailwind.shipshuffle", Key = "ShipShuffle";
        internal sealed class Spot { internal Port port; internal Transform island, front, back; internal Vector3 at; internal float yaw; }
        private static readonly Dictionary<int, Spot> spots = new Dictionary<int, Spot>();
        private static string read; private static bool looked, strange; private static BepInEx.BaseUnityPlugin mod; private static BepInEx.Configuration.ConfigEntry<bool> on;
        internal static Spot Of(PurchasableBoat b)
        {
            if (!looked)
            {
                looked = true;
#pragma warning disable SW016
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info) && info.Instance) { mod = info.Instance; mod.Config.TryGetEntry("General", "Enabled", out on); }
#pragma warning restore SW016
                if (mod && on == null) Plugin.Log?.LogWarning("Rental: Ship Shuffle's option \"Enabled\" was not found; a ship it moved is not for rent.");
            }
            if (on == null || !on.Value || !b || Port.ports == null || Refs.islands == null || GameState.modData == null || !GameState.modData.TryGetValue(Key, out string text)) return null;
            if (!ReferenceEquals(text, read)) { read = text; Read(text); }
            return spots.TryGetValue(Pledges.Index(b), out var spot) && spot.island ? spot : null;
        }
        internal static void Hold(PurchasableBoat b)
        {
            var spot = Of(b); if (spot == null || spot.front && spot.back || Pledges.Owned(b) || !Pledges.Berth(b, out var berth, out _) || Pledges.BerthTaken(b, berth)) return;
            var keeper = mod.GetType().Assembly.GetType("ShipShuffle.StationKeeper"); if (keeper == null || b.GetComponent(keeper)) return;
            var values = new Dictionary<string, object> { { "island", spot.island }, { "localPosition", spot.at }, { "localYaw", spot.yaw }, { "body", b.GetComponent<Rigidbody>() }, { "boat", b } };
            if (values.Any(v => AccessTools.Field(keeper, v.Key) == null || !AccessTools.Field(keeper, v.Key).FieldType.IsInstanceOfType(v.Value))) return;
            var held = b.gameObject.AddComponent(keeper); foreach (var v in values) AccessTools.Field(keeper, v.Key).SetValue(held, v.Value);
        }
        private static void Read(string text)
        {
            spots.Clear();
            if (!strange && !string.IsNullOrEmpty(text) && !Rules.ShuffleKnown(text)) { strange = true; Plugin.Log?.LogWarning("Rental: Ship Shuffle's saved places are in a form this mod doesn't know; a ship it moved is not for rent."); }
            foreach (var row in Rules.ShuffleRows(text))
            {
                var port = row.Port < Port.ports.Length ? Port.ports[row.Port] : null; if (port && port.name != row.Name) port = null;
                var island = port ? Pledges.Island(port) : row.Port < Refs.islands.Length ? Refs.islands[row.Port] : null;
                if (!island || !port && island.name != row.Name) continue;
                spots[row.Ship] = new Spot { port = port ? port : Rentals.NearestPort(island.position), island = island, front = Cleat(island, row.Front), back = Cleat(island, row.Back), at = new Vector3(row.X, 0, row.Z), yaw = row.Yaw };
            }
        }
        private static Transform Cleat(Transform island, string path)
        {
            var at = path == null ? null : island;
            if (at) foreach (var step in path.Split('/'))
                {
                    if (!Rules.ShuffleStep(step, out string name, out int nth)) return null;
                    at = at.Cast<Transform>().Where(c => c.name == name).Skip(nth - 1).FirstOrDefault(); if (!at) return null;
                }
            return at;
        }
    }

    internal static class RentalYard
    {
        internal static readonly string[] Allowed = { "exitShipyard", "confirmOrder", "cancelOrder", "cleanHull", "repair", "scrollOrder", SailDamageCompatibility.PatchSails };
        private static readonly List<GameObject> hidden = new List<GameObject>();
        internal const string Notice = "A rented ship: only cleaning and repair";
        internal static bool Limited
        {
            get
            {
                var yard = GameState.currentShipyard; var ship = yard ? yard.GetCurrentBoat() : null;
                return World.Ready && ship && Rentals.Is(ship.GetComponent<PurchasableBoat>());
            }
        }
        internal static void Hide()
        {
            var ui = ShipyardUI.instance; if (!ui || !Limited) return;
            var panel = Fields.Get<GameObject>(ui, "ui");
            var targets = new List<GameObject> { Fields.Get<GameObject>(ui, "sailMenu"), Fields.Get<GameObject>(ui, "newPartsMenu") };
            if (panel) targets.AddRange(panel.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("mode button", StringComparison.Ordinal)).Select(t => t.gameObject));
            foreach (var go in targets) if (go && go.activeSelf) { go.SetActive(false); if (!hidden.Contains(go)) hidden.Add(go); }
        }
        internal static void Restore()
        {
            foreach (var go in hidden) if (go) go.SetActive(true);
            hidden.Clear();
        }
        internal static bool OnlyCleanAndRepair(Shipyard yard)
        {
            var refunds = Fields.Get<List<ShipyardRefund>>(yard, "currentRefunds"); if (refunds != null && refunds.Count > 0) return false;
            var parts = Fields.Get<ShipyardPartsInstaller>(yard, "partsInstaller"); var order = parts ? parts.GetCurrentOrder() : null;
            if (order != null && (order.orderTotal != 0 || order.partOrderLines != null && order.partOrderLines.Count > 0)) return false;
            var refs = yard.GetCurrentBoat().GetComponent<BoatRefs>();
            if (refs && refs.masts != null)
                foreach (var mast in refs.masts)
                    if (mast && mast.sails != null && mast.sails.Any(s => s && s.GetComponent<Sail>() && !s.GetComponent<Sail>().IsInstalled())) return false;
            return true;
        }
        internal static void PatchOtherYardButtons(Harmony harmony)
        {
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(RentalYard), nameof(BlockOtherButton)));
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly == typeof(GoPointerButton).Assembly || assembly == typeof(RentalYard).Assembly) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                catch (Exception) { continue; }
                foreach (var type in types)
                {
                    if (type == null || !type.IsSubclassOf(typeof(GoPointerButton)) || !(type.Namespace ?? "").StartsWith("ShipyardExpansion", StringComparison.Ordinal) ||
                        !type.Name.EndsWith("Button", StringComparison.Ordinal)) continue;
                    foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if ((method.Name == "OnActivate" || method.Name == "OnAltActivate") && method.ReturnType == typeof(void) && !method.IsAbstract)
                        {
                            try { harmony.Patch(method, prefix); Plugin.Log.LogInfo("Rental shipyard limit covers " + type.FullName + "." + method.Name); }
                            catch (Exception e) { Plugin.Log.LogWarning("Rental shipyard limit could not cover " + type.FullName + "." + method.Name + ": " + e.Message); }
                        }
                }
            }
        }
        private static bool BlockOtherButton()
        {
            if (!Limited) return true;
            global::EconomyOverhaul.Notice.Show(Notice); return false;
        }
    }
    [HarmonyPatch(typeof(ShipyardButton), "OnActivate")] internal static class RentalYardButtonPatch
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(ShipyardButton __instance)
        {
            if (!RentalYard.Limited) return true;
            if (RentalYard.Allowed.Contains(Fields.Get<object>(__instance, "function").ToString())) return true;
            Notice.Show(RentalYard.Notice); return false;
        }
    }
    [HarmonyPatch(typeof(ShipyardUI), "ShowUI")] internal static class RentalYardShowPatch { static void Postfix() { if (RentalYard.Limited) RentalYard.Hide(); else RentalYard.Restore(); } }
    [HarmonyPatch(typeof(ShipyardUI), "RefreshButtons")] internal static class RentalYardRefreshPatch { static void Postfix() { if (RentalYard.Limited) RentalYard.Hide(); } }
    internal static class RentalYardDischargePatch { internal static void Postfix(Shipyard __instance) { if (!__instance.GetCurrentBoat()) RentalYard.Restore(); } }
    [HarmonyPatch(typeof(Shipyard), "ConfirmOrder")] internal static class RentalYardConfirmPatch
    {
        private static bool refused;
        static bool Prefix(Shipyard __instance, bool __runOriginal)
        {
            refused = false;
            if (!__runOriginal || !RentalYard.Limited || RentalYard.OnlyCleanAndRepair(__instance)) return true;
            refused = true; Notice.Show(RentalYard.Notice); return false;
        }
        [HarmonyPriority(Priority.Last)]
        static void Postfix(Shipyard __instance) { if (!refused) return; refused = false; __instance.CancelOrder(); }
    }

    internal sealed class LoanTutorial : MonoBehaviour
    {
        internal enum Kind { None, Respondentia, Bottomry, Office }
        internal const int WrapWidth = 45;
        internal static readonly string[][] Lines = {
            new[] {
                "Well met, Captain! You have found your footing in these waters, and the Trade Office has taken note. Now that there is trust between us, this house is pleased to extend you Respondentia credit.",
                "A loan upon your cargo, sir. We grant you a line of credit, and within it you may take goods from our warehouses without paying a gold down. The interest falls due when you sell those goods. To begin, the premium stands at 70%.",
                "Not to a trader of your connections! Find the better market and the margin will bear it. Think on the turnover: the more you sell, the more you earn. As our trust grows, we shall lower the premium and raise your credit.",
                "Open the trade book: the Loan is now at your disposal. Your credit and debts stand entered in your log book. Now, shall we draw up your first consignment?" },
            new[] {
                "My compliments, Captain! A second ship to your name, I hear: you are rising in the world. Yet a fleet devours coin, and your purse must feel the strain. This house may be of service.",
                "We offer Bottomry: pledge us your ship as surety, and we lend you twice the ship's value in coin. And should a promising trader like you acquire a property in port, we would gladly take that in mortgage too, on the same terms. Our assessors are the fairest on any coast. The terms are posted at this exchange box.",
                "At any exchange box in the region that lent it, and not a penny beyond the interest. For your ease you may settle at another region's box, or even from your log book, but a remote settlement carries a fee, dearer by the book. You understand.",
                "I hope it never comes to that! But each day past due, the interest rises. Ten days past due and we must seize the ship, set its value against the debt, and take what remains from your purse. We would, of course, see you safely conveyed to your other vessel." } };
        internal static readonly string[][] Replies = {
            new[] { "Respondentia? Please elaborate.", "70%? This is outrageous!", "Very well. Where may I draw on it?", "Let's take a look" },
            new[] { "Go on, I am all ears.", "Hmm... and how is the debt repaid?", "And should I default?", "Very well... let us see the terms." },
            new[] { "Where else would I stand?", "And what would I gain by it?", "You sound eager. Do you want a place in it?", "Very well. I shall keep the post for you." } };

        private static GameObject template; private static Vector3 atPos, atScale; private static Quaternion atTurn;
        internal static bool HasTemplate => template;
        internal static GameObject Template => template;
        internal static Vector3 TemplatePos => atPos; internal static Quaternion TemplateTurn => atTurn; internal static Vector3 TemplateScale => atScale;
        internal static void TakeTemplate(TavernRumorsDude dude)
        {
            if (template || !dude || !dude.speechUI || !dude.text || !dude.drinkButton || !dude.drinkButton.transform.IsChildOf(dude.speechUI.transform)) return;
            var holder = new GameObject("EconomyOverhaul tutorial dialogue"); holder.SetActive(false); DontDestroyOnLoad(holder);
            var su = dude.speechUI.transform; atPos = su.localPosition; atTurn = su.localRotation; atScale = su.localScale;
            template = Instantiate(dude.speechUI, holder.transform, false); template.name = "loan tutorial speech ui";
            Plugin.Log?.LogInfo("Loan tutorials: the dialogue taken from the tavern of port " + dude.portIndex + ".");
        }

        internal static bool HasBox(PortDude dude) => dude && dude.GetComponentsInChildren<CurrencyExchangeUIButton>().Any(b => Fields.Get<object>(b, "function").ToString() == "openUI");
        internal static Kind Due(PortDude dude)
        {
            if (!World.Ready || World.SaveBlocked || Startup.BlocksGameplay || Uninstall.Prepared || !dude) return Kind.None;
            var port = dude.GetPort(); if (!port) return Kind.None;
            var s = World.State;
            if (!s.tutorialRespondentia && MarketEntry.Reputations.Level(MarketEntry.Reputations.Account(port)) >= 1) return Kind.Respondentia;
            if (!s.tutorialBottomry && HasBox(dude) && Pledges.OwnShips().Count() >= 2) return Kind.Bottomry;
            int house = s.tutorialOffice ? 0 : OfficeEntry.Office.HouseAt(port);
            if (Rules.OfficeTutorialDue(s.tutorialOffice, house > 0, OfficeEntry.Office.Any, house > 0 ? MarketEntry.Reputations.Level(OfficeEntry.Office.Region(house)) : 0)) return Kind.Office;
            return Kind.None;
        }
        internal static string[] LinesAt(Kind kind, PortDude dude)
        {
            if (kind != Kind.Office) return Lines[(int)kind - 1];
            int house = OfficeEntry.Office.HouseAt(dude.GetPort());
            return Rules.OfficeTutorialLines(Pledges.Owned(OfficeEntry.Office.HouseBoat(house)), Rules.WharfHouse(house), OfficeEntry.Office.Enabled);
        }
        internal const float ReachMetres = 3.5f;
        internal static void AddReach(PortDude dude)
        {
            var own = dude ? dude.GetComponent<SphereCollider>() : null; if (!own || dude.GetComponentInChildren<LoanTutorialReach>(true)) return;
            var go = new GameObject("loan tutorial reach"); go.layer = dude.gameObject.layer; go.transform.SetParent(dude.transform, false);
            go.transform.localPosition = own.center;
            var body = go.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
            var sphere = go.AddComponent<SphereCollider>(); sphere.isTrigger = true; sphere.radius = ReachMetres / Mathf.Max(go.transform.lossyScale.x, .01f);
            go.AddComponent<LoanTutorialReach>().dude = dude;
        }
        internal static SphereCollider Reach(PortDude dude) { var r = dude ? dude.GetComponentInChildren<LoanTutorialReach>(true) : null; return r ? r.GetComponent<SphereCollider>() : null; }
        internal static bool Inside(PortDude dude, Collider other)
        {
            var own = Reach(dude); if (!own || !other) return false;
            var centre = own.transform.TransformPoint(own.center); float radius = own.radius * own.transform.lossyScale.x;
            return (other.bounds.ClosestPoint(centre) - centre).magnitude <= radius + .05f;
        }
        internal static void Entered(PortDude dude, Collider other)
        {
            if (!other || !other.CompareTag("Player") || !Inside(dude, other)) return;
            var kind = Due(dude); if (kind == Kind.None) return;
            if (!template) { Plugin.Log?.LogInfo("Loan tutorials: " + kind + " due, no tavern dialogue taken yet; shown at a later visit."); return; }
            var t = dude.GetComponent<LoanTutorial>(); if (!t) t = dude.gameObject.AddComponent<LoanTutorial>(); t.dude = dude;
            if (t.kind == Kind.None) t.Begin(kind);
        }
        internal static void Left(PortDude dude, Collider other)
        {
            var t = dude ? dude.GetComponent<LoanTutorial>() : null;
            if (t && other && other.CompareTag("Player") && !Inside(dude, other)) t.Close();
        }

        internal PortDude dude; internal Kind kind; internal int line; internal string[] said;
        private GameObject ui; private TextMesh npcText, buttonText; private Transform bubble, bubbleGfx, buttonGfx;
        private Vector3 bubbleAt, bubbleScale, buttonScale; private float baseW, baseH, margin, buttonW;
        internal bool Showing => ui && ui.activeSelf && kind != Kind.None;
        internal string Text => npcText ? npcText.text : null;
        internal string Reply => buttonText ? buttonText.text : null;
        private void Build()
        {
            if (ui) return;
            ui = Instantiate(template, transform, false); ui.name = "loan tutorial";
            ui.transform.localPosition = atPos; ui.transform.localRotation = atTurn; ui.transform.localScale = atScale;
            var hook = ui.GetComponentInChildren<GPButtonInterface>(true);
            buttonGfx = hook ? hook.transform : null;
            var texts = ui.GetComponentsInChildren<TextMesh>(true);
            buttonText = buttonGfx ? texts.FirstOrDefault(t => t.transform.parent == buttonGfx.parent) : null;
            npcText = texts.FirstOrDefault(t => t != buttonText);
            bubble = npcText ? npcText.transform.parent : null;
            bubbleGfx = bubble ? bubble.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.GetComponent<TextMesh>()).Select(r => r.transform).FirstOrDefault() : null;
            if (hook) { hook.gameObject.AddComponent<LoanTutorialButton>().owner = this; hook.onActivateInterface = hook.gameObject; }
            if (buttonGfx) buttonGfx.parent.gameObject.SetActive(true);
            if (bubble) bubbleAt = bubble.localPosition;
            if (bubbleGfx) { bubbleScale = bubbleGfx.localScale; baseW = Across(bubbleGfx, Vector3.right) * 2; baseH = Across(bubbleGfx, Vector3.up) * 2; }
            if (buttonGfx) { buttonScale = buttonGfx.localScale; buttonW = Across(buttonGfx, Vector3.right) * 2; }
            margin = npcText ? Mathf.Max(.05f, baseH - Size(npcText, npcText.text).y) : .2f;
        }
        private float Across(Transform part, Vector3 axis) => ui.transform.InverseTransformVector(part.TransformVector(axis)).magnitude;
        private Vector2 Size(TextMesh tm, string text)
        {
            var font = tm.font; if (!font || string.IsNullOrEmpty(text)) return Vector2.zero;
            int size = tm.fontSize > 0 ? tm.fontSize : font.fontSize;
            font.RequestCharactersInTexture(text, size, tm.fontStyle);
            float widest = 0; var rows = text.Split('\n');
            foreach (var row in rows) { float w = 0; foreach (char ch in row) if (font.GetCharacterInfo(ch, out var ci, size, tm.fontStyle)) w += ci.advance; widest = Mathf.Max(widest, w); }
            float unit = tm.characterSize * .1f * Across(tm.transform, Vector3.right);
            float lineH = font.lineHeight * (float)size / Mathf.Max(1, font.fontSize) * tm.lineSpacing;
            return new Vector2(widest * unit, rows.Length * lineH * unit);
        }
        internal void Begin(Kind k)
        {
            Build(); if (!npcText || !buttonText) { Plugin.Log?.LogWarning("Loan tutorials: the copied dialogue lacks its texts."); return; }
            kind = k; line = 0; said = LinesAt(k, dude); Place(); ui.SetActive(true); Say();
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.smallPop, .75f, 1f);
            Plugin.Log?.LogInfo("Loan tutorials: " + k + " at " + (dude.GetPort() ? dude.GetPort().GetPortName() : name) + ".");
        }
        private void Place()
        {
            var player = Refs.charController ? Refs.charController.transform.position : transform.position + transform.forward;
            var flat = Vector3.ProjectOnPlane(player - transform.position, transform.up); float d = flat.magnitude;
            var at = transform.position + (d > .01f ? flat / d : transform.forward) * Mathf.Clamp(d - 1.5f, 0f, 1.6f);
            var local = transform.InverseTransformPoint(at);
            ui.transform.localPosition = placed = new Vector3(local.x, atPos.y, local.z);
        }
        private Vector3 placed; internal float shift, drop; internal bool clipped; internal string blocker;
        private static readonly Vector2[] Moves = Enumerable.Range(-10, 21).SelectMany(x => Enumerable.Range(0, 5).Select(y => new Vector2(x * .1f, -y * .1f)))
            .OrderBy(v => v.sqrMagnitude).ThenBy(v => -v.y).ToArray();
        private void Clear()
        {
            ui.transform.localPosition = placed; shift = drop = 0; clipped = false; blocker = null;
            var facing = Quaternion.LookRotation(ui.transform.position - Eye(), transform.up); var drawn = Drawn(facing);
            Vector3 start = ui.transform.position, across = facing * Vector3.right, up = transform.up; Vector2? found = null;
            foreach (var move in Moves)
            {
                ui.transform.position = start + across * move.x + up * move.y;
                ui.transform.rotation = facing; if (Blocked()) continue;
                if (!found.HasValue) found = move;
                ui.transform.rotation = drawn; if (Blocked()) continue;
                found = move; break;
            }
            ui.transform.rotation = drawn; clipped = !found.HasValue;
            var at = found ?? Vector2.zero; shift = at.x; drop = -at.y;
            ui.transform.position = start + across * at.x + up * at.y;
        }
        private Quaternion Drawn(Quaternion facing)
        {
            var cam = Camera.main; var player = Refs.charController ? Refs.charController.transform : null;
            return Refs.observerMirror && cam && player && (cam.transform.position - player.position).magnitude < 2.5f ? Refs.observerMirror.transform.rotation : facing;
        }
        private Vector3 Eye()
        {
            var cam = Camera.main; var player = Refs.charController ? Refs.charController.transform.position : transform.position + transform.forward * 2f;
            return cam && (cam.transform.position - player).magnitude < 2.5f ? cam.transform.position : player + transform.up * 1.5f;
        }
        internal bool Blocked()
        {
            foreach (var part in new[] { bubbleGfx, buttonGfx })
            {
                var mesh = part ? part.GetComponent<MeshFilter>() : null; if (!mesh || !mesh.sharedMesh) continue;
                var b = mesh.sharedMesh.bounds; var s = Vector3.Scale(b.extents, part.lossyScale);
                var half = new Vector3(Mathf.Max(Mathf.Abs(s.x), .03f), Mathf.Max(Mathf.Abs(s.y), .03f), Mathf.Max(Mathf.Abs(s.z), .03f));
                foreach (var c in Physics.OverlapBox(part.TransformPoint(b.center), half, part.rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(transform) && !(c.attachedRigidbody && !c.attachedRigidbody.isKinematic) && !c.CompareTag("Player") &&
                        !(Refs.charController && c.transform.IsChildOf(Refs.charController.transform))) { if (blocker == null) blocker = c.name + " (" + part.name + ")"; return true; }
            }
            return false;
        }
        private void Say()
        {
            npcText.text = Rules.Wrap(said[line], WrapWidth); buttonText.text = Replies[(int)kind - 1][line];
            Fit(); Clear();
            if (line < said.Length - 1) return;
            if (kind == Kind.Respondentia) World.State.tutorialRespondentia = true;
            else if (kind == Kind.Bottomry) World.State.tutorialBottomry = true;
            else World.State.tutorialOffice = true;
        }
        private void Fit()
        {
            if (bubbleGfx && baseW > 0 && baseH > 0)
            {
                var need = Size(npcText, npcText.text);
                float w = Mathf.Max(baseW, need.x / .85f), h = Mathf.Max(baseH, need.y + margin);
                bubbleGfx.localScale = new Vector3(bubbleScale.x * w / baseW, bubbleScale.y * h / baseH, bubbleScale.z);
                bubble.localPosition = bubbleAt + Vector3.up * (h - baseH) / 2f;
            }
            if (buttonGfx && buttonW > 0)
            {
                float w = Mathf.Max(buttonW, Size(buttonText, buttonText.text).x / .85f);
                buttonGfx.localScale = new Vector3(buttonScale.x * w / buttonW, buttonScale.y, buttonScale.z);
            }
        }
        internal void Click()
        {
            if (kind == Kind.None) return;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.smallPop, .75f, 1f);
            if (line >= said.Length - 1) { Close(); return; }
            if (Juicebox.juice) Juicebox.juice.TweenScale(ui, atScale * .9f, .1f, JuiceboxTween.bounceInOut, true);
            line++; Say();
        }
        internal void Close() { kind = Kind.None; line = 0; if (ui) ui.SetActive(false); }
        private void Update() { if (ui && ui.activeSelf && Refs.observerMirror) ui.transform.rotation = Refs.observerMirror.transform.rotation; }
    }
    internal sealed class LoanTutorialButton : MonoBehaviour, IGPButton
    {
        internal LoanTutorial owner;
        public void Activate() { if (owner) owner.Click(); }
    }
    internal static class LoanTutorialTemplatePatch
    { internal static void Postfix(TavernRumorsDude __instance) { try { LoanTutorial.TakeTemplate(__instance); } catch (Exception e) { Plugin.Log?.LogWarning("Loan tutorials: the tavern dialogue not taken: " + e.Message); } } }
    internal sealed class LoanTutorialReach : MonoBehaviour
    {
        internal PortDude dude;
        private void OnTriggerEnter(Collider other) { try { LoanTutorial.Entered(dude, other); } catch (Exception e) { Plugin.Log?.LogWarning("Loan tutorials: " + e.Message); } }
        private void OnTriggerExit(Collider other) { try { LoanTutorial.Left(dude, other); } catch (Exception e) { Plugin.Log?.LogWarning("Loan tutorials: " + e.Message); } }
    }
    [HarmonyPatch(typeof(PortDude), "Awake")] internal static class LoanTutorialReachPatch
    { static void Postfix(PortDude __instance) { try { LoanTutorial.AddReach(__instance); } catch (Exception e) { Plugin.Log?.LogWarning("Loan tutorials: the reach not added: " + e.Message); } } }
    public sealed partial class CargoState
    {
        [System.Runtime.Serialization.OptionalField] public int financedPort;
    }
}
