using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static EconomyOverhaul.TraderPages;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        internal static bool OfficeBookMarkShown(OfficeBookPage mark, bool treasury, bool fleet, bool council, bool crew, bool items, bool owed) =>
            mark == OfficeBookPage.Office || mark == OfficeBookPage.Close || mark == OfficeBookPage.Treasury && treasury ||
            !owed && (mark == OfficeBookPage.Fleet && fleet || mark == OfficeBookPage.Council && council || mark == OfficeBookPage.Crew && crew || mark == OfficeBookPage.Items && items);
        private static readonly int[] CrewUses = { 0, 1, 1, 3, 3, 2, 4, 5, 1, 4, 0, 4, 3, 5, 1, 4, 1, 4 };
        internal const int CrewPayCoin = 0;
        internal static bool OfficeCrewUses(int role, int ability) => role >= 0 && role * 2 + 1 < CrewUses.Length && (CrewUses[role * 2] == ability || CrewUses[role * 2 + 1] == ability);
        internal static int OfficeClerkPaidDays(int treasury, int salary) => salary > 0 ? Math.Max(0, treasury) / salary : 0;
        internal static int OfficeBookPages(int count, int per) => per <= 0 ? 1 : Math.Max(1, (Math.Max(0, count) + per - 1) / per);
        internal static string OfficeDays(int n) => n + (n == 1 ? " day" : " days");
        internal static string OfficeMiles(int miles) => Math.Max(0, miles).ToString("N0") + (miles == 1 ? " mile" : " miles");
        internal static string OfficeTripsMade(int trips, int losses) => Math.Max(0, trips).ToString("N0") + (losses > 0 ? ", " + losses.ToString("N0") + " at a loss" : "");
        internal static int OfficeCoins(double value, double rate) => double.IsNaN(value * rate) ? 0 : (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Math.Round(value * rate)));
        internal static int OfficeParts(double[] parts, double rate, int[] coins)
        {
            long sum = 0;
            for (int k = 0; parts != null && coins != null && k < parts.Length && k < coins.Length; k++) { coins[k] = OfficeCoins(parts[k], rate); sum += coins[k]; }
            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, sum));
        }
        internal static int OfficePurse(int[] purse, int home, int[] shown)
        {
            int n = 0; if (shown == null) return n;
            for (int c = 0; purse != null && c < purse.Length && n < shown.Length; c++) if (purse[c] > 0) shown[n++] = c;
            if (n == 0 && shown.Length > 0) shown[n++] = home;
            return n;
        }
        internal static string OfficeBookTyped(string typed, char ch)
        {
            typed = typed ?? "";
            if (ch >= '0' && ch <= '9') return typed.Length >= 10 ? typed : (typed == "0" ? "" : typed) + ch;
            if (ch == '\b') return typed.Length > 0 ? typed.Substring(0, typed.Length - 1) : typed;
            return typed;
        }
        internal static string OfficeBookClamp(string typed, int most) =>
            OfficeBookAmount(typed, int.MaxValue) <= Math.Max(0, most) ? typed ?? "" : most > 0 ? most.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        internal static int OfficeBookAmount(string typed, int most) =>
            string.IsNullOrEmpty(typed) || !long.TryParse(typed, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long v) ? 0 : (int)Math.Min(Math.Max(0, most), v);
        internal const int OpinionUnsatisfied = -21, OpinionHappy = 21, OpinionLoyal = 70;
        internal const double KnotsPerSpeed = 1.944;
        private static readonly string[] StageNames = { "Angry", "Unsatisfied", "Neutral", "Happy", "Loyal" };
        internal static string OpinionStage(int opinion) => StageNames[StageOf(opinion, false)];
        internal static string OpinionStage(int opinion, bool angry) => StageNames[StageOf(opinion, angry)];
        internal static string OfficeOpinion(int opinion, bool angry) => (opinion > 0 ? "+" : "") + opinion + " " + OpinionStage(opinion, angry);
        internal static string OfficeContractDays(int day, int period, bool waits) =>
            waits ? "new deal from the next departure" : period < 0 ? "no period" : day - period >= DealPeriod ? "the " + DealPeriod + " days are over" : DealPeriod - Math.Max(0, day - period) + " of " + DealPeriod + " days left";
        internal static string OfficeContractDays(int day, int period, bool waits, bool angry) => angry ? Demanding : OfficeContractDays(day, period, waits);
        internal const string Demanding = "demands a new deal";
        internal static string OfficeMoodText(int kind, int arg, string port, string name, int tenths = 0)
        {
            switch (kind)
            {
                case MoodTrip: return "trip to " + port;
                case MoodLowPay: return "low pay, trip to " + port;
                case MoodGoodPay: return "good pay, trip to " + port;
                case MoodHighCosts: return "high costs, trip to " + port;
                case MoodLowCosts: return "low costs, trip to " + port;
                case MoodRichTrip: return tenths < 0 ? "could have earned more" : "rich trip to " + port;
                case MoodPoorTrip: return (tenths > 0 ? "wage covered poor trip to " : "poor trip to ") + port;
                case MoodDebt: return "in debt for " + OfficeDays(arg);
                case MoodUnpaid: return "wage not paid in full";
                case MoodGift: return "gift received";
                case MoodReplaced: return name + " was replaced";
                case MoodLetGo: return name + " was let go";
                case MoodContract: return "new contract";
                case MoodAngry: return "angry, waits in port";
                case MoodNoMoney: return "no money, waits in port";
                case MoodLoad: return arg <= 0 ? "empty hold" : "hold " + arg + "% full";
                case MoodLoadBack: return "no wasted cargo space";
                case MoodCompany: return "good colleague";
                case MoodTalk: return "heard of better pay";
                case MoodRival: return "annoyed by " + name;
                case MoodOmen: return "a good omen";
                case MoodOmenFade: return "the good omen fades";
                case MoodEvent: return name;
                case MoodEventFade: return "events at sea fade";
                case MoodChange: return "changed ships with " + name;
                case MoodEnvy: return name + " was given a post";
                case MoodEnvyBack: return "the envy fades";
                case MoodGiftFade: return "the gift fades";
                case MoodLevelWant: return "wants more at level " + arg;
                case MoodCouncil: return "left the post of " + CouncilPostName(arg);
                default: return "";
            }
        }
        internal static string MoodFadeText(double daily) => daily == 0 ? "" : " (" + OfficePoints(daily) + " daily)";
        internal static bool MoodNamesPort(int kind) => kind == MoodTrip || kind >= MoodLowPay && kind <= MoodPoorTrip;
        internal static bool MoodNamesTrader(int kind) => kind == MoodReplaced || kind == MoodLetGo || kind == MoodRival || kind == MoodChange || kind == MoodEnvy;
        internal static void TraderIdOf(int id, out int region, out int origin, out int name) { region = id >> 16 & 0xFFFF; origin = id >> 8 & 0xFF; name = id & 0xFF; }
        internal static string OfficeWaiting(int noTrader, int demanding)
        {
            string a = noTrader <= 0 ? "" : noTrader == 1 ? "1 ship waits for a trader." : noTrader + " ships wait for a trader.";
            string b = demanding <= 0 ? "" : demanding == 1 ? "1 trader demands a new deal." : demanding + " traders demand a new deal.";
            return a.Length > 0 && b.Length > 0 ? a + " " + b : a + b;
        }
        internal static string OfficeReplaces(string name, int opinion, bool angry, int daysLeft) =>
            name + ", " + OfficeOpinion(opinion, angry) + (daysLeft > 0 ? ", " + OfficeDays(daysLeft) + " left" : "");
        internal static string OfficeEach(double loss) { string v = OfficePoints(loss); return v == "0" ? v : v + " each"; }
        internal static int OfficeSeverance(double wage, int daysLeft, double rate) => TraderCoins(Severance(wage, daysLeft) * rate);
        internal static double OfficeGiftOpinion(double exact, int coins, double rate, double usualCosts, int day, int giftFrom, double given) =>
            coins <= 0 || !(rate > 0) ? exact : Math.Max(-100, Math.Min(100, exact + Math.Max(0, Math.Min(GiftPoints(coins / rate * MarketEntry.FxRules.Gold, usualCosts), GiftLeft(day, giftFrom, given)))));
        internal static int OfficeWhole(double exact) => (int)Math.Truncate(Math.Round(Math.Max(-100, Math.Min(100, exact)), 9));
        internal static int OfficeGiftOwed(double debt, double loan, int coins, double rate)
        {
            if (!(rate > 0)) return 0;
            GiftSplit(coins, rate, debt, loan, out int toDebt, out int toLoan, out _);
            double d = Math.Max(0, debt - toDebt / rate), l = Math.Max(0, loan - toLoan / rate);
            return OfficeCoins((d < 1e-9 ? 0 : d) + (l < 1e-9 ? 0 : l), rate);
        }
        internal static string OfficePoints(double points)
        {
            double r = Math.Round(points, 1);
            return double.IsNaN(r) || r == 0 ? "0" : (r > 0 ? "+" : "") + TraderNumber(r, 1);
        }
        internal static int OfficeSum(double sum) => double.IsNaN(sum) ? 0 : (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Math.Floor(sum + 1e-9)));
        internal const double DealBase = 1 - DealLine;
        internal static int DealSum(double sum) => OfficeSum(sum + DealBase);
        internal static int OfficeMargin(double cover) => double.IsNaN(cover) ? 0 : (int)Math.Round((cover - 1) * 100);
        internal static float SliderPart(float x) => float.IsNaN(x) ? 0 : Math.Max(0, Math.Min(1, x + .5f));
        internal static int TripRow(int[] days, int[] ports, int[] coins, int first, int rows, int from, int day, int port, int sum)
        {
            if (days == null || ports == null || coins == null || first < 0) return -1;
            for (int r = Math.Max(0, from); r < rows && first + r < days.Length && first + r < ports.Length && first + r < coins.Length && ports[first + r] > 0; r++)
                if (days[first + r] == day && ports[first + r] == port && coins[first + r] == sum) return r;
            return -1;
        }
        internal static int OfficePercent(double part, int most) => double.IsNaN(part) ? 0 : (int)Math.Max(0, Math.Min(most, Math.Round(part * 100)));
        internal const string HomeGrowthHint = "On this route, each visit grows your home ports more than usual.";
        internal static string HomeGrowthLine(float grown) => "On this route, each visit grows your home ports by " + TraderNumber(grown, 1) + ", others by " + TraderNumber(TraderCapacity, 1) + ".";
        internal static string HomeGrowthText(float grown, string region) => "+" + TraderNumber(grown, 1) + " a visit in " + region + ", +" + TraderNumber(TraderCapacity, 1) + " elsewhere";
        internal static string OfficeKnots(double speed) => TraderNumber(speed * KnotsPerSpeed, 1) + " knots";
        internal static string OfficeHours(double hours) { string n = TraderNumber(hours, 1); return n + (n == "1" ? " hour" : " hours"); }
        internal const string ChangeUnder = "Each takes the other's ship and contract as it stands.", ChangeAfter = "They change ships after both their current trips end. First in port will wait for the other.",
            ChangeAtOnce = "Both ships are in port: they change at once.", ChangeBetterWords = "better contract";
        internal static string ChangePending(string name) => "Changes ships with " + name + " after both sales";
        internal static string MovePending(string ship) => "Moves to " + ship + " after the next sale";
        internal static string MoveUnder(string region) => "Ships in " + region + "'s yards that could join the fleet";
        internal static string MoveAsk(string name, string ship) => "Move " + name + " to " + ship + "?";
        internal static string MoveStored(string ship, string hull, string yard) => ship + ", " + hull + ", stored at " + yard + ". " + DealPeriod + " days contract";
        internal static string MoveJoins(string ship, string hull, string yard, string office) =>
            ship + ", " + (hull.Length > 0 && "AEIOU".IndexOf(hull[0]) >= 0 ? "an " : "a ") + hull + " stored at " + yard + ", joins " + (office == null ? "this office" : office) + "'s fleet.";
        internal static string MoveLeaves(string ship, string stored, string name, bool sea, bool kept, int gold) =>
            sea ? ship + " is at sea: the move waits for its sale, and the yard holds " + stored + " for " + name + " until then." :
            kept ? ship + " returns to Shipwright's storage once " + name + " signs." : ship + " is sold for " + gold.ToString("N0") + " gold once " + name + " signs.";
        internal static string MoveKeeps(string name, bool woman) => name + " keeps " + TraderHis(woman) + " level, opinion, purse and days in the fleet. Nobody else's opinion changes.";
        internal static string MoveStarts(string ship, string stored, bool sea, bool kept) =>
            sea ? "The contract starts after " + ship + "'s next sale, when " + stored + " joins." : "The contract starts at once: " + ship + (kept ? " returns to storage and " : " is sold and ") + stored + " joins.";
        internal static string ChangePeriodLeft(int days) => days < 0 ? "none" : OfficeDays(days);
        internal static string ChangeWaitWords(double days, double cost)
        {
            if (!(days > 0)) return "none";
            double hours = Math.Round(days * 24);
            return (hours < 24 ? OfficeHours(Math.Max(1, hours)) : OfficeDays((int)Math.Round(days))) + ", " + Math.Round(Math.Max(0, cost)).ToString("N0") + " gold";
        }
        internal static string ChangeNay(string a, bool yesA, string b, bool yesB) => yesA && yesB ? "" : (yesA ? b : yesB ? a : a + " and " + b) + ": Nay";
        internal static int OfficeActionsOff(bool ship, bool noRoute, bool noPool, bool swapWaits, bool angry, bool changing, bool canChange) =>
            (noRoute || swapWaits || changing ? 1 : 0) | ((ship ? !canChange : noPool || swapWaits || angry || changing) ? 2 : 0) | (angry || changing ? 8 : 0);
        internal const string FoundWords = "flotsam, found at sea", TripNext = " (see next page)";
        internal const int TripRowStep = 24, TripPartStep = 29, TripRoom = 422;
        internal static bool TripOpinionFits(int rows, int parts) => rows > 0 && parts >= 0 && rows * TripRowStep + parts * TripPartStep <= TripRoom;
        internal static int TripPercent(int part, int whole) => whole > 0 ? (int)Math.Round(100.0 * Math.Max(0, part) / whole) : 0;
        internal static string TripDays(int hours) => OfficeDays(Math.Max(1, (int)Math.Round(hours / 24.0)));
        internal static int TripLeft(int theirs, int kept, int missing, int gift, int wage, int reward, int costs) => theirs + kept + missing - gift + wage + reward - costs;
        internal static string TripPoints(int tenths) => OfficePoints(tenths / 10.0);
        internal static string TripGained(int experience) => (experience > 0 ? "+" : "") + experience.ToString("N0");
        internal static string TripOpinionLine(int tenths, int experience) => TripPoints(tenths) + " opinion" + TripNext + (experience != 0 ? ", " + TripGained(experience) + " experience" : "");
        internal static BookBit[] TripEventBits(string text, int coins, int coin, int crates)
        {
            text = (text ?? "").Replace("{1}", Math.Max(0, crates).ToString("N0")); int at = text.IndexOf("{0}", StringComparison.Ordinal);
            if (at < 0) return new[] { BookBit.Words(text) };
            string before = text.Substring(0, at).TrimEnd(), after = text.Substring(at + 3).Trim();
            var bits = new List<BookBit> { BookBit.Words(before), coins.ToString("N0"), BookBit.Of(coin) };
            if (after.Length > 0) bits.Add(BookBit.Words(after));
            return bits.ToArray();
        }
        internal static readonly int[] TripOpinionParts = { TripOpinionWaited, TripOpinionDeal, TripOpinionTrip, TripOpinionCosts, TripOpinionCompany, TripOpinionTalk, TripOpinionDebt, TripOpinionUnpaid, TripOpinionHeld,
            TripOpinionFade, TripOpinionLoad, TripOpinionOmen, TripOpinionRest };
        internal static string TripCostsName(TraderEventRow e, int value)
        {
            if (e == null || e.Good != value > 0) return "Trip costs";
            var x = e.Effects;
            if (!(x[EventSupplies] > 0 || x[EventHealer] > 0 || x[EventRepair] > 0 || x[EventCrew] > 0 || x[EventDemand] > 0 || x[EventHoliday] > 0)) return "Trip costs";
            int at = (e.Text ?? "").IndexOf(':');
            return at > 0 ? e.Text.Substring(0, at) : e.Name;
        }
        internal const string ContractWage = "Wage is a hedge for costs, bad trades and bad events, but will make the trader feel unfairly treated under a good run.";
        internal static string FleetBoostText(double boost) => boost < .05 ? "" : "time in your fleet " + OfficePoints(Math.Round(boost, 1));
        internal static int TripRich(int profit, int typical) => profit > typical ? 1 : -1;
        internal static string TripOpinionName(int k, int value, int load, int days, bool split = false, TraderEventRow met = null, int rich = 0, bool own = false)
        {
            switch (k)
            {
                case TripOpinionWaited: return "Carried from the last sale";
                case TripOpinionDeal: return "Contract";
                case TripOpinionTrip: return rich > 0 ? value < 0 ? "Could have earned more" : "Rich trip" : rich < 0 ? value > 0 ? "Wage covered poor trip" : "Poor trip" : !split ? "This trip" : value < 0 ? "Paid less than expected" : "Paid more than expected";
                case TripOpinionCosts: return TripCostsName(own ? null : met, value);
                case TripOpinionCompany: return "Good colleague";
                case TripOpinionTalk: return "Heard of better pay";
                case TripOpinionDebt: return "In debt for " + OfficeDays(days);
                case TripOpinionUnpaid: return "Wage not paid in full";
                case TripOpinionHeld: return "Over 35 at one sale, held for the next";
                case TripOpinionFade: return value > 0 ? "Recovering" : "Fading to neutral";
                case TripOpinionLoad: return load <= 0 ? "Empty hold" : "Hold " + load + "% full";
                case TripOpinionOmen: return met != null ? met.Name : "A good omen";
                case TripOpinionRest: return value > 0 ? "Stopped at " + DealAngryAt + ": Angry" : "Capped at +100";
                default: return "";
            }
        }
    }

    internal static class OfficeBookEntry
    {
        internal static class OfficeBookUI
        {
            internal static bool Open(int h, OfficeBookPage mark) => global::EconomyOverhaul.OfficeBookUI.Open(h, mark);
            internal static void Close() => global::EconomyOverhaul.OfficeBookUI.Close();
            internal static bool Escape() => global::EconomyOverhaul.OfficeBookUI.Escape();
            internal static bool IsOpenFor(int h) => global::EconomyOverhaul.OfficeBookUI.IsOpenFor(h);
            internal static bool Typing => global::EconomyOverhaul.OfficeBookUI.Typing;
        }
        internal static class OfficeLogPage
        {
            internal static bool Fleet => global::EconomyOverhaul.OfficeLogPage.Fleet;
            internal static void Show(MissionListUI log) => global::EconomyOverhaul.OfficeLogPage.Show(log);
            internal static void Hide() => global::EconomyOverhaul.OfficeLogPage.Hide();
        }
    }

    internal enum OfficeBookPage { Office, Fleet, Council, Treasury, Crew, Items, Close }

    public sealed class OfficeBookUI : MonoBehaviour
    {
        internal static OfficeBookUI Instance;
        private enum View { Main, Withdraw, Deposit, Choose, Contract, Give, Trip, Change, Move, Councilor, Post, Fire }
        private const int Marks = 7, RecordRows = 18, CrewLines = 4, MoveRows = 6, ShareMost = 100, WageMost = (int)(100 * Rules.DealWageMost), CloseRoutes = 4, PartRows = 6, WideUpgrades = 8;
        private static readonly string[] CouncilPlates = { "Councilor info", "Trader history" };
        private static readonly float[] CouncilWide = { 190, 190 };
        private const float L0 = BookPage.Left, L1 = BookPage.LeftEnd, R0 = BookPage.Right, R1 = BookPage.RightEnd;
        private static readonly float[] RightX = { -.26f, -.387f, -.515f }, RightOn = { .0137f, .0138f, .0082f }, RightOff = { .0032f, .0028f, -.0035f };
        private const float RightOnZ = -.4516f, RightOffZ = -.4566f, FiguresEvery = .1f;
        private const int HoldShare = 1, HoldWage = 2;
        private static readonly string[] Labels = { "Office", "Fleet", "Council", "Treasury", "Crew", "Items", "Close" };
        private const string NoShips = "No ships yet. Add one at Shipwright's storage in a yard of this region: up to 3 ships for each office.";
        private const string OwedText = "You don't have enough gold in the treasury to pay the clerk. You cannot use the trade office until you have paid off their salary.";
        private int house, region, row, tab, leaf, choice, stamp, crewPeriod = -1, beds = -1, salary = -1, shares = -1, dealOrigin = -1, dealKind = -1, dealShare, dealWage, giveCoin, trip, tripPage, lit, dealPost = -1, seatShip = -1, dealShip, held;
        private bool dealSwap, bribing, figuresOld;
        private TripKey tripKey;
        private BookSlider shareBar, wageBar; private BookText wageLine; private GameObject figures;
        private readonly List<KeyValuePair<string, double>> parts = new List<KeyValuePair<string, double>>();
        private float timer, lockedUntil, dismissAsked, figuresAt;
        private OfficeBookPage open; private View view, dealFrom; private string typed = "";
        private GameObject logBook, page; private BookPage kit; private BookRun typedRun;
        private readonly GameObject[] marks = new GameObject[Marks]; private readonly Renderer[] markLooks = new Renderer[Marks];
        private readonly Material[] markOn = new Material[Marks], markOff = new Material[Marks];
        private readonly Vector3[] markOnAt = new Vector3[Marks], markOffAt = new Vector3[Marks];
        private readonly bool[] shown = new bool[Marks];
        private GameObject[] coinButtons = new GameObject[0];
        private readonly List<int> ships = new List<int>(), others = new List<int>(), ports = new List<int>();
        private List<OfficeCrew.Candidate> candidates; private string[] aboard = new string[0];
        private List<StoredHull> stored = new List<StoredHull>(); private StoredHull dealMove; private int storedDay;

        internal static bool IsOpen => Instance && Instance.gameObject.activeSelf;
        internal static bool IsOpenFor(int h) => IsOpen && Instance.house == h;
        internal static OfficeBookPage Showing => IsOpen ? Instance.open : OfficeBookPage.Close;
        internal static BookPage Kit => IsOpen ? Instance.kit : null;
        internal static bool Typing => IsOpen && Instance.Typed;
        private bool Typed => view == View.Withdraw || view == View.Deposit || view == View.Give;
        internal static bool Open(int h, OfficeBookPage mark)
        {
            if (!OfficeEntry.Office.Live(h) || mark == OfficeBookPage.Close) return false;
            if (!Instance)
            {
                var log = MissionListUI.instance; if (!log || !EconomyUI.instance || !CurrencyExchangeUI.instance) return false;
                var go = new GameObject("trade office book"); go.layer = log.gameObject.layer; go.SetActive(false); go.transform.SetParent(log.transform, false);
                Instance = go.AddComponent<OfficeBookUI>();
                try { if (!Instance.Build(log)) throw new Exception("the log book's parts not found"); }
                catch (Exception e) { Plugin.Log.LogWarning("Trade office: the office book not built: " + e.Message); Destroy(go); Instance = null; return false; }
            }
            Instance.Show(h, mark); return true;
        }
        internal static void Close() { if (IsOpen) Instance.Hide(); }
        internal static bool Escape()
        {
            if (VisibleTraderEntry.FleetFlags.Close()) return true;
            if (!IsOpen) return false;
            if (Instance.view != View.Main) Instance.Up(); else Instance.Hide();
            return true;
        }

        private bool Build(MissionListUI log)
        {
            var book = Fields.Get<GameObject>(log, "book"); var modes = Fields.Get<GPButtonLogMode[]>(log, "logModeButtons");
            if (!book || modes == null) return false;
            logBook = book;
            var copy = OfficeUiParts.Clone(book, transform, false); copy.name = "office book";
            foreach (Transform child in copy.transform.Cast<Transform>().ToArray()) DestroyImmediate(child.gameObject);
            var src = modes.FirstOrDefault(m => m)?.transform.parent; if (!src) return false;
            var holder = new GameObject("office bookmarks"); holder.layer = gameObject.layer; holder.transform.SetParent(transform, false);
            holder.transform.localPosition = src.localPosition; holder.transform.localRotation = src.localRotation; holder.transform.localScale = src.localScale;
            var left = new[] { MissionListMode.reputation, MissionListMode.dailyLog, MissionListMode.tradeReceipts };
            for (int i = 0; i < Marks; i++)
            {
                var want = i == (int)OfficeBookPage.Close ? MissionListMode.currentMissions : i < left.Length ? left[i] : MissionListMode.tradeReceipts;
                var m = modes.FirstOrDefault(b => b && Fields.Get<MissionListMode>(b, "mode") == want); if (!m) return false;
                markOn[i] = Fields.Get<Material>(m, "activeMat"); markOff[i] = Fields.Get<Material>(m, "inactiveMat");
                markOnAt[i] = Fields.Get<Vector3>(m, "activeLocalPos"); markOffAt[i] = Fields.Get<Vector3>(m, "inactiveLocalPos");
                int r = i - left.Length;
                if (r >= 0 && r < RightX.Length) { markOnAt[i] = new Vector3(RightX[r], RightOn[r], RightOnZ); markOffAt[i] = new Vector3(RightX[r], RightOff[r], RightOffZ); }
                marks[i] = OfficeUiParts.Clone(m.gameObject, holder.transform, false); marks[i].name = "bookmark " + Labels[i]; markLooks[i] = marks[i].GetComponent<Renderer>(); shown[i] = true;
                var t = marks[i].GetComponentInChildren<TextMesh>(true); if (t) { t.text = Labels[i]; t.color = Color.black; }
                var k = (OfficeBookPage)i;
                OfficeUiParts.Action(marks[i], () => { OfficeUiParts.Click(); if (k == OfficeBookPage.Close) Hide(); else Pick(k); }, Labels[i]);
            }
            coinButtons = new GameObject[Content.RegionCount];
#pragma warning disable SW014
            foreach (var b in CurrencyExchangeUI.instance.GetComponentsInChildren<CurrencyExchangeUIButton>(true))
            {
                if (Fields.Get<object>(b, "function").ToString() != "selectSellCurrency") continue;
                int i = Fields.Get<int>(b, "index"); if (i >= 0 && i < coinButtons.Length && !coinButtons[i]) coinButtons[i] = b.gameObject;
            }
#pragma warning restore SW014
            return true;
        }
        private void Show(int h, OfficeBookPage mark)
        {
            house = h; region = OfficeEntry.Office.Region(h);
            OfficeEntry.OfficeItemsPage.Close();
            if (MissionListUI.instance) MissionListUI.instance.SetMenuActive(false);
            if (!gameObject.activeSelf) { gameObject.SetActive(true); OfficeUiParts.Take(); }
            timer = 0; Pick(mark);
        }
        private void Hide()
        {
            if (!gameObject.activeSelf) return;
            if (page) Destroy(page);
            view = View.Main; if (typed.Length > 0) typed = "";
            if (typedRun != null) typedRun = null;
            if (candidates != null) candidates = null;
            gameObject.SetActive(false); OfficeUiParts.Give(); house = 0;
        }
        private void Pick(OfficeBookPage mark)
        {
            Marked(); if (!shown[(int)mark]) mark = OfficeBookPage.Office;
            if (mark == OfficeBookPage.Items) { int h = house; Hide(); OfficeEntry.OfficeItemsPage.Open(h); return; }
            open = mark; view = View.Main; typed = ""; tab = leaf = choice = 0; dismissAsked = 0; dealPost = seatShip = -1; dealSwap = bribing = false;
            row = mark == OfficeBookPage.Treasury ? OfficeEntry.Office.Coin(house) : 0;
            if (mark == OfficeBookPage.Office) row = FirstToBuy();
            if (mark == OfficeBookPage.Crew) { candidates = null; beds = OfficeEntry.OfficeCrew.Beds(); aboard = OfficeEntry.OfficeCrew.Aboard(out salary, out shares); }
            for (int i = 0; i < Marks; i++)
            {
                bool on = i == (int)mark;
                marks[i].transform.localPosition = on ? markOnAt[i] : markOffAt[i];
                if (markLooks[i]) markLooks[i].sharedMaterial = on ? markOn[i] : markOff[i];
            }
            Draw();
        }
        private int FirstToBuy()
        {
            var listed = OfficeEntry.Office.ListedAt(house);
            for (int i = 0; i < listed.Length; i++) if (!OfficeEntry.Office.Has(house, listed[i].Bit)) return i;
            return 0;
        }
        private void Marked()
        {
            for (int i = 0; i < Marks; i++)
            {
                var m = (OfficeBookPage)i;
                bool show = Rules.OfficeBookMarkShown(m, OfficeEntry.Office.Has(house, OfficeUpgrade.Treasury), OfficeEntry.Office.Has(house, OfficeUpgrade.Fleet), OfficeEntry.Office.Has(house, OfficeUpgrade.Council),
                    OfficeEntry.Office.Working(house, OfficeUpgrade.Crew) && OfficeEntry.OfficeCrew.Available, OfficeEntry.Office.Working(house, OfficeUpgrade.Items), OfficeEntry.Office.Wages(house) > 0);
                if (shown[i] == show) continue; shown[i] = show; marks[i].SetActive(show);
            }
        }
        private void Draw()
        {
            Marked(); OfficeUiParts.Leave(page);
            page = new GameObject("office book page " + Labels[(int)open]); page.layer = gameObject.layer; page.transform.SetParent(transform, false);
            kit = BookPage.Open(page.transform); typedRun = null;
            if (kit != null)
                try
                {
                    if (open == OfficeBookPage.Office) DrawOffice();
                    else if (open == OfficeBookPage.Treasury) DrawTreasury();
                    else if (open == OfficeBookPage.Fleet) DrawFleet();
                    else if (open == OfficeBookPage.Council) DrawCouncil();
                    else if (open == OfficeBookPage.Crew) DrawCrew();
                }
                catch (Exception e) { BookLog.Error("drawing the office book's " + Labels[(int)open] + " page", e); }
            stamp = Stamp(); OfficeUiParts.LookAgain();
        }
        private void Update()
        {
            if (!OfficeEntry.Office.Live(house)) { Hide(); return; }
            if (logBook && logBook.activeInHierarchy) { Hide(); return; }
            if (Typed && Input.anyKeyDown) Type();
            if (held != 0) Drag();
            if ((timer -= Time.unscaledDeltaTime) > 0) return; timer = .5f;
            Marked(); if (!shown[(int)open]) { Pick(OfficeBookPage.Office); return; }
            if (Stamp() != stamp) Draw();
        }
        private int Stamp()
        {
            unchecked
            {
                int h = GameState.day * 7919 + (int)view * 31 + OfficeEntry.Office.Wages(house) * 17 + OfficeEntry.Office.Bits(house);
                if (open == OfficeBookPage.Office)
                {
                    int coin = OfficeEntry.Office.Coin(house);
                    h = h * 31 + PlayerGold.currency[MarketEntry.FxRules.GoldCurrency]; h = h * 31 + OfficeEntry.Office.Treasury(region, coin); h = h * 31 + OfficeEntry.Office.ClerkFunds(house); h = h * 31 + OfficeEntry.Office.Salary(house); h = h * 31 + PlayerGold.currency[coin];
                    if (ports.Count > 0) h = h * 31 + (int)Math.Round(1000 * FleetTraderEntry.Council.Bonus(region, Rules.PostWarden));
                    for (int i = 0; i < ports.Count; i++) { h = h * 31 + Capacity(ports[i]); h = h * 31 + Limit(ports[i], World.MarketData(ports[i]).developed); }
                }
                else if (open == OfficeBookPage.Treasury)
                {
                    for (int c = 0; c < coinButtons.Length; c++) { h = h * 31 + OfficeEntry.Office.Treasury(region, c); h = h * 31 + PlayerGold.currency[c]; }
                    var s = World.State?.office; int n = s?.recAmount?.Length ?? 0; h = h * 31 + n; if (n > 0) h = h * 31 + s.recAmount[n - 1];
                }
                else if (open == OfficeBookPage.Fleet)
                {
                    h = TraderPages.Stamp(h, tab == TraderPages.ShipTab && row < ships.Count ? ships[row] : -1);
                    h = h * 31 + (Time.unscaledTime < dismissAsked + 4f ? 1 : 0);
                    if (view == View.Give) { h = h * 31 + giveCoin; for (int c = 0; c < coinButtons.Length; c++) h = h * 31 + OfficeEntry.Office.Treasury(region, c); }
                    if (view == View.Change && row < ships.Count && choice < others.Count) h = h * 31 + (int)Math.Round(24 * (OfficeEntry.OfficeFleet.DaysToSale(ships[row]) - OfficeEntry.OfficeFleet.DaysToSale(others[choice])));
                }
                else if (open == OfficeBookPage.Council)
                {
                    h = TraderPages.Stamp(h, -1); h = FleetTraderEntry.Council.Stamp(h, region);
                    if (view == View.Give || view == View.Fire) { h = h * 31 + giveCoin; for (int c = 0; c < coinButtons.Length; c++) h = h * 31 + OfficeEntry.Office.Treasury(region, c); }
                }
                else if (open == OfficeBookPage.Crew) h = h * 31 + OfficeEntry.OfficeCrew.Period;
                return h;
            }
        }
        private bool Locked()
        {
            if (Time.unscaledTime < lockedUntil) return true;
            lockedUntil = Time.unscaledTime + BookUI.ClickLock; return false;
        }
        private void PickRow(int n)
        {
            OfficeUiParts.Click(); row = n; leaf = 0; lit = 0; dismissAsked = 0; typed = "";
            if (view != View.Withdraw && view != View.Deposit) view = View.Main;
            Draw();
        }
        private void PickTab(int t) { OfficeUiParts.Click(); tab = t; leaf = 0; lit = 0; dismissAsked = 0; if (view == View.Trip || view == View.Fire) view = View.Main; Draw(); }
        private void Leaf(int by) { OfficeUiParts.Click(); leaf += by; Draw(); }
        private void OpenTrip(int n) { OfficeUiParts.Click(); trip = lit = n; tripPage = 0; tripKey = row < ships.Count ? TraderPages.KeyOf(ships[row], n) : default; view = View.Trip; Draw(); }
        private void TurnTrip(int by) { OfficeUiParts.Click(); tripPage += by; Draw(); }
        private void Go(View v) { OfficeUiParts.Click(); view = v; typed = ""; choice = 0; Draw(); }
        private void Back() { OfficeUiParts.Click(); Up(); }
        private void Up()
        {
            var to = view == View.Contract ? dealFrom : view == View.Give && bribing ? View.Contract : view == View.Choose && open == OfficeBookPage.Council ? View.Councilor : View.Main;
            bribing = false;
            if (to == View.Councilor) choice = Math.Max(0, ships.IndexOf(seatShip));
            if (to == View.Main && open == OfficeBookPage.Council) { dealPost = seatShip = -1; dealSwap = false; }
            view = to; typed = ""; Draw();
        }

        private float Paragraphs(string text, float px, float py, float size, float width, float step)
        {
            foreach (var p in (text ?? "").Split('\n')) { if (p.Length == 0) { py += 14; continue; } py = kit.Wrap(p, px, py, size, width, step); }
            return py;
        }
        private BookRun Entry(string label, float y, params BookBit[] value) => TraderPages.Entry(kit, label, y, value);
        private void Portrait(TraderState t, float x0, float y0, float x1, float y1, float w, float size) => TraderPages.Portrait(kit, t, x0, y0, x1, y1, w, size);
        private void CoinIcon(int coin, float from, float y, Action pick)
        {
            var source = coin < coinButtons.Length ? coinButtons[coin] : null; if (!source) return;
            var p = page.transform; var icon = OfficeUiParts.Clone(source, p, true).transform; icon.name = "office book coin " + coin;
            foreach (Transform child in icon.Cast<Transform>().ToArray()) DestroyImmediate(child.gameObject);
            var mesh = icon.GetComponent<MeshFilter>(); if (!mesh || !mesh.sharedMesh) { Destroy(icon.gameObject); return; }
            float width = mesh.sharedMesh.bounds.size.x * icon.lossyScale.x / Mathf.Max(1e-5f, p.lossyScale.x);
            if (width > 1e-6f) icon.localScale *= 46f / BookPage.Unit / width;
            icon.position = p.TransformPoint(BookUI.Position(BookPage.X(from + 42), BookPage.Y(y + 28), .018f));
            OfficeUiParts.Action(icon.gameObject, pick, PlayerGold.GetCurrencyName(coin));
        }

        private void DrawOffice()
        {
            int coin = OfficeEntry.Office.Coin(house); ports.Clear();
            kit.Title("Trade office", OfficeEntry.Office.Name(house) + ", " + BookUI.RegionName(region), L0, L1);
            if (OfficeEntry.Office.Wages(house) > 0) { DrawWages(coin); return; }
            var listed = OfficeEntry.Office.ListedAt(house); if (listed.Length == 0) return;
            row = Mathf.Clamp(row, 0, listed.Length - 1); bool wide = listed.Length <= WideUpgrades; float every = wide ? 68 : 61, tall = wide ? 60 : 54;
            for (int i = 0; i < listed.Length; i++)
            {
                var u = listed[i]; float y = 230 + i * every; int n = i;
                bool has = OfficeEntry.Office.Has(house, u.Bit), paused = has && !OfficeEntry.Office.Working(house, u.Bit);
                kit.Row(L0, y, L1, y + tall, i == row, () => PickRow(n));
                kit.Text(u.Name, L0 + 26, wide ? y + 39 : BookPage.Middle(y, tall, .0168f), .0168f);
                kit.Text(paused ? "paused" : has ? "bought" : Gold(u.Price), L1 - 28, wide ? y + 39 : BookPage.Middle(y, tall, .0145f), .0145f, TextAnchor.LowerRight, has ? BookPage.Soft : BookPage.Plain, true);
            }
            if (OfficeEntry.Office.Has(house, OfficeUpgrade.Clerk))
            {
                int pay = OfficeEntry.Office.Salary(house), days = Rules.OfficeClerkPaidDays(OfficeEntry.Office.ClerkFunds(house), pay);
                kit.Text("The clerk", L0, 816, .0165f);
                kit.Run(L0 + 152, 816, .0146f, TextAnchor.LowerLeft, days > 0 ? (Color?)null : BookPage.Red, L1 - L0 - 152, pay.ToString("N0"), BookBit.Of(coin), days > 0 ? "a day, paid for the next " + Rules.OfficeDays(days) : "a day, the treasury can't pay it");
                kit.Plate("Move clerk", L0, 840, L0 + 200, 890, Color.white, .0145f, false, MoveClerk);
                if (OfficeEntry.ClerkLook.Available) kit.Plate("Clerk's look", L0 + 216, 840, L0 + 416, 890, Color.white, .0145f, false, () => Look(false));
            }
            var p = listed[row]; bool bought = OfficeEntry.Office.Has(house, p.Bit), halted = bought && !OfficeEntry.Office.Working(house, p.Bit);
            if (bought && p.Bit == OfficeUpgrade.Development) { DrawPorts(halted); return; }
            string refusal = bought ? null : OfficeEntry.Office.UpgradeRefusal(house, p.Bit);
            kit.Title(p.Name, halted ? "Paused until a clerk is hired again" : bought ? "Bought" : Gold(p.Price), R0, R1);
            Paragraphs(p.Bit == OfficeUpgrade.Clerk ? string.Format(p.Text, OfficeEntry.Office.Salary(house).ToString("N0"), PlayerGold.GetCurrencyName(coin)) : p.Text, R0, 254, .0155f, 620, 33);
            if (!bought)
            {
                kit.Text("You have " + Gold(PlayerGold.currency[MarketEntry.FxRules.GoldCurrency]), R0, 878, .0145f);
                if (refusal != null) kit.Text(refusal, R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Red, false, 620);
                var bit = p.Bit; kit.Plate("Buy", R0 + 400, 840, R1, 896, refusal == null ? BookPage.Blue : BookPage.Off, .019f, refusal != null, () => Buy(bit));
            }
            else if (p.Bit == OfficeUpgrade.Wharf && OfficeEntry.ClerkLook.Available) kit.Plate("Wharfmaster's look", R0, 840, R0 + 260, 896, Color.white, .0158f, false, () => Look(true));
        }
        private static int Capacity(int port) => Mathf.RoundToInt(MarketEntry.Economy.Cap(port));
        private static int Limit(int port, int level) => Mathf.RoundToInt(MarketEntry.Economy.LimitAt(port, level));
        private void DrawPorts(bool halted)
        {
            const float limits = R0 + 420;
            kit.Title("Port development", halted ? "Paused until a clerk is hired again" : "Raise the capacity limits of " + BookUI.RegionName(region) + "'s ports", R0, R1);
            kit.Text("Port", R0 + 22, 242, .0128f); kit.Text("Capacity / limit", limits, 242, .0128f, TextAnchor.LowerRight); kit.Text("Level", R1 - 22, 242, .0128f, TextAnchor.LowerRight); kit.Line(R0, R1, 252);
            MarketEntry.Economy.DevelopPorts(region, ports); if (ports.Count == 0) return;
            choice = Mathf.Clamp(choice, 0, ports.Count - 1); float every = Mathf.Min(52f, 504f / ports.Count), tall = every - 5;
            for (int i = 0; i < ports.Count; i++)
            {
                int n = i, level = World.MarketData(ports[i]).developed; float y = 259 + i * every, at = BookPage.Middle(y, tall, .015f);
                kit.Row(R0, y, R1, y + tall, i == choice, () => { OfficeUiParts.Click(); choice = n; Draw(); });
                kit.Text(OfficeEntry.OfficeFleet.PortName(ports[i]), R0 + 22, at, .015f, TextAnchor.LowerLeft, null, false, 270);
                kit.Text(Capacity(ports[i]) + " / " + Limit(ports[i], level), limits, at, .015f, TextAnchor.LowerRight, null, true);
                kit.Text(level + " / " + Rules.DevelopLevels, R1 - 22, at, .015f, TextAnchor.LowerRight, level == Rules.DevelopLevels ? BookPage.Soft : BookPage.Plain, true);
            }
            int port = ports[choice], has = World.MarketData(port).developed; bool top = has >= Rules.DevelopLevels; string refusal = OfficeEntry.Office.DevelopRefusal(house, port);
            kit.Text(OfficeEntry.OfficeFleet.PortName(port), R0, 798, .0175f, TextAnchor.LowerLeft, null, false, 300);
            kit.Text(top ? refusal : "Limit " + Limit(port, has) + " to " + Limit(port, has + 1), R1, 798, .0155f, TextAnchor.LowerRight);
            double warden = top ? 0 : FleetTraderEntry.Council.Bonus(region, Rules.PostWarden);
            if (warden != 0) kit.Text(Rules.WardenPrice(warden), R0, 829, .0135f, TextAnchor.LowerLeft, warden < 0 ? BookPage.Red : BookPage.Green, false, refusal == null ? 620 : 420);
            if (!top && refusal != null) kit.Text(refusal, R1, 829, .0135f, TextAnchor.LowerRight, BookPage.Red);
            kit.Text("You have " + Gold(PlayerGold.currency[MarketEntry.FxRules.GoldCurrency]), R0, 878, .0145f);
            kit.Plate(top ? "Develop" : "Develop for " + Gold(OfficeEntry.Office.DevelopPrice(house, port)), R0 + 270, 840, R1, 896, refusal == null ? BookPage.Blue : BookPage.Off, .0165f, refusal != null, () => Develop(port));
        }
        private void Develop(int port) { if (Locked()) return; OfficeUiParts.Click(); OfficeEntry.Office.Develop(house, port); Draw(); }
        private void DrawWages(int coin)
        {
            int owed = OfficeEntry.Office.Wages(house), left = Math.Max(1, Rules.ClerkOwedDays - OfficeEntry.Office.OwedDays(house));
            Paragraphs(OwedText, L0, 254, .0155f, 620, 33);
            kit.Title("The clerk's wages", "Paid from the treasury first, then from your money", R0, R1);
            Entry("Owed", 254, owed.ToString("N0"), BookBit.Of(coin));
            Entry("In the treasury", 283, OfficeEntry.Office.Treasury(region, coin).ToString("N0"), BookBit.Of(coin));
            Entry("Your money", 312, PlayerGold.currency[coin].ToString("N0"), BookBit.Of(coin));
            Entry("The clerk quits in", 341, Rules.OfficeDays(left));
            kit.Plate("Pay wages", R0 + 330, 840, R1, 896, BookPage.Blue, .018f, false, PayWages);
        }
        private void Buy(OfficeUpgrade bit) { if (Locked()) return; OfficeUiParts.Click(); OfficeEntry.Office.Buy(house, bit); Draw(); }
        private void PayWages()
        {
            if (Locked()) return; OfficeUiParts.Click();
            var why = OfficeEntry.Office.PayWages(house); if (why != null) Notice.Show(why);
            Draw();
        }
        private void MoveClerk()
        {
            OfficeUiParts.Click(); var site = OfficeEntry.OfficeSites.Site(house);
            if (!site || !site.Clerk) { Notice.Show("The clerk isn't here yet"); return; }
            Hide(); OfficeEntry.ClerkPlacer.Begin(site);
        }
        private void Look(bool keeper)
        {
            if (Locked()) return; OfficeUiParts.Click();
            var why = keeper ? OfficeEntry.ClerkLook.EditKeeper(house) : OfficeEntry.ClerkLook.Edit(OfficeEntry.OfficeSites.Site(house)); if (why != null) Notice.Show(why);
        }

        private void DrawTreasury()
        {
            row = Rules.CoinClamp(row); int offices = 0;
            foreach (int h in OfficeEntry.Office.Houses) if (OfficeEntry.Office.Region(h) == region && OfficeEntry.Office.Live(h)) offices++;
            kit.Title("Treasury", BookUI.RegionName(region) + ", shared by its " + (offices == 1 ? "office" : offices + " offices"), L0, L1);
            kit.Text("Currency", L0, 246, .0135f); kit.Text("Treasury", L0 + 430, 246, .0135f, TextAnchor.LowerRight); kit.Text("Your money", L1 - 26, 246, .0135f, TextAnchor.LowerRight); kit.Line(L0, L1, 256);
            for (int i = 0; i < coinButtons.Length; i++)
            {
                float y = 264 + i * 62; int n = i; Action pick = () => PickRow(n);
                kit.Row(L0, y, L1, y + 56, i == row, pick); CoinIcon(i, L0, y, pick);
                kit.Coin(PlayerGold.GetCurrencyName(i), i, L0 + 82, y + 35, .0165f);
                kit.Text(OfficeEntry.Office.Treasury(region, i).ToString("N0"), L0 + 430, y + 37, .018f, TextAnchor.LowerRight, null, true);
                kit.Text(PlayerGold.currency[i].ToString("N0"), L1 - 26, y + 37, .018f, TextAnchor.LowerRight, null, true);
            }
            bool canTake = OfficeEntry.Office.Treasury(region, row) > 0, canPut = PlayerGold.currency[row] > 0; float foot = 264 + coinButtons.Length * 62 + 18;
            kit.Plate("Withdraw", L0, foot, L0 + 295, foot + 56, canTake ? BookPage.Blue : BookPage.Off, .018f, !canTake, () => Go(View.Withdraw));
            kit.Plate("Deposit", L1 - 295, foot, L1, foot + 56, canPut ? BookPage.Blue : BookPage.Off, .018f, !canPut, () => Go(View.Deposit));
            if (!canTake && !canPut) kit.Text("No " + PlayerGold.GetCurrencyName(row) + " in the treasury or your money", (L0 + L1) / 2, foot + 78, .0135f, TextAnchor.LowerCenter, BookPage.Soft);
            DrawIncome(foot);
            if (view == View.Withdraw || view == View.Deposit) DrawAmount(); else DrawRecords();
        }
        private void DrawIncome(float foot)
        {
            kit.Ornament(L0, L1, foot + 106); kit.Text("30 days average daily income in gold", L0, foot + 153, .0175f, TextAnchor.LowerLeft, null, false, L1 - L0);
            double gold = MarketEntry.FxRules.Gold; float more = 0;
            if (OfficeEntry.OfficeRecords.Daily(region, out double shares, out double wages, out double clerk))
            {
                int a = Rules.OfficeCoins(shares, gold), b = Rules.OfficeCoins(wages, gold), c = Rules.OfficeCoins(clerk, gold), d = Rules.OfficeCoins(OfficeEntry.OfficeRecords.DailyCouncil(region), gold);
                IncomeRow("The fleet's shares", foot + 186, a); IncomeRow("Traders' wages", foot + 215, b); IncomeRow("The clerk", foot + 244, c);
                if (d != 0 || FleetTraderEntry.Council.Bought(region)) { IncomeRow("The council", foot + 273, d); more = 29; }
                kit.Line(L0 + 20, L1 - 24, foot + 262 + more); IncomeRow("Sum", foot + 289 + more, a + b + c + d);
            }
            else kit.Text(NoneYet, L0 + 20, foot + 186, .0145f, TextAnchor.LowerLeft, BookPage.Soft);
            kit.Text("Lent to your traders now: " + Gold(OfficeEntry.OfficeFleet.Lent(region) * gold), L0 + 20, foot + 324 + more, .0145f, TextAnchor.LowerLeft, null, false, L1 - L0 - 44);
        }
        private void IncomeRow(string label, float y, int value)
        {
            kit.Text(label, L0 + 20, y, .0155f);
            kit.Text(Signed(value), L1 - 24, y, .018f, TextAnchor.LowerRight, value > 0 ? BookPage.Green : value < 0 ? BookPage.Red : BookPage.Plain, true);
        }
        private void DrawRecords()
        {
            var records = OfficeEntry.OfficeRecords.Of(region); var names = OfficeEntry.OfficeRecords.Names;
            kit.Title("Records", "The offices of " + BookUI.RegionName(region), R0, R1);
            kit.Text("Day", R0, 246, .0128f); kit.Text("Office", R0 + 56, 246, .0128f); kit.Text("Event", R0 + 225, 246, .0128f); kit.Text("Amount", R1, 246, .0128f, TextAnchor.LowerRight); kit.Line(R0, R1, 256);
            int pages = Rules.OfficeBookPages(records.Count, RecordRows); leaf = Mathf.Clamp(leaf, 0, pages - 1);
            if (records.Count == 0) kit.Text("No records yet", (R0 + R1) / 2, 300, .0138f, TextAnchor.LowerCenter, BookPage.Soft);
            for (int i = 0; i < RecordRows; i++)
            {
                int n = leaf * RecordRows + i; if (n >= records.Count) break;
                var r = records[n]; float y = 287 + i * 31;
                kit.Text(r.Day.ToString(), R0, y, .0128f);
                kit.Text(OfficeEntry.Office.Name(r.House), R0 + 56, y, .0128f, TextAnchor.LowerLeft, null, false, 160);
                kit.Text(r.Kind >= 0 && r.Kind < names.Length ? names[r.Kind] : "", R0 + 225, y, .0128f, TextAnchor.LowerLeft, null, false, 235);
                kit.Run(R1, y, .0138f, TextAnchor.LowerRight, r.Amount < 0 ? BookPage.Red : r.Amount > 0 ? BookPage.Green : BookPage.Plain, 0, Signed(r.Amount), BookBit.Of(r.Coin));
            }
            kit.Pager("Page " + (leaf + 1) + " / " + pages, (R0 + R1) / 2, 872, () => Leaf(-1), () => Leaf(1));
        }
        private int TypedCoin => view == View.Give ? giveCoin : row;
        private int Available() => view == View.Deposit ? Math.Max(0, PlayerGold.currency[row]) : Math.Max(0, OfficeEntry.Office.Treasury(region, TypedCoin));
        private BookBit[] TypedBits() => new BookBit[] { Rules.OfficeBookAmount(typed, Available()).ToString("N0"), BookBit.Of(TypedCoin) };
        private void DrawAmount()
        {
            bool deposit = view == View.Deposit;
            kit.Title(deposit ? "Deposit into the treasury" : "Withdraw from the treasury", PlayerGold.GetCurrencyName(row), R0, R1);
            Entry("In the treasury", 246, OfficeEntry.Office.Treasury(region, row).ToString("N0"), BookBit.Of(row));
            Entry("Your money", 275, PlayerGold.currency[row].ToString("N0"), BookBit.Of(row));
            kit.Text("Amount", R0, 352, .0175f); kit.Text("Type the amount", R0, 380, .0118f, TextAnchor.LowerLeft, BookPage.Soft);
            kit.Row(R0 + 210, 320, R1, 374, true);
            typedRun = kit.Run((R0 + 210 + R1) / 2, 355, .0195f, TextAnchor.LowerCenter, null, R1 - R0 - 240, TypedBits());
            kit.Plate("All", R0 + 210, 384, R1, 428, Color.white, .0158f, false, All);
            kit.Text("Enter confirms, Esc goes back.", R0, 470, .0125f, TextAnchor.LowerLeft, BookPage.Soft);
            kit.Plate("Back", R0, 840, R0 + 200, 896, Color.white, .018f, false, Back);
            kit.Plate(deposit ? "Deposit" : "Withdraw", R0 + 330, 840, R1, 896, BookPage.Blue, .018f, false, ConfirmMove);
        }
        private void Type()
        {
            string keys = Input.inputString; if (string.IsNullOrEmpty(keys)) return;
            string next = typed;
            foreach (char ch in keys)
            {
                if (ch == '\n' || ch == '\r') { if (view == View.Give) ConfirmGive(); else ConfirmMove(); return; }
                next = Rules.OfficeBookTyped(next, ch);
            }
            next = Rules.OfficeBookClamp(next, Available());
            if (next == typed) return;
            typed = next;
            if (view == View.Give) Draw(); else if (typedRun != null) typedRun.Set(TypedBits());
        }
        private void All() { OfficeUiParts.Click(); typed = Available().ToString(System.Globalization.CultureInfo.InvariantCulture); if (typedRun != null) typedRun.Set(TypedBits()); }
        private void ConfirmMove()
        {
            if (Locked()) return;
            int most = Available(), value = Rules.OfficeBookAmount(typed, most);
            if (value <= 0) { Notice.Show(most <= 0 ? "There is none to move" : "Type an amount"); return; }
            var why = OfficeEntry.Office.Move(house, row, value, view == View.Deposit);
            if (why != null) { Notice.Show(why); return; }
            view = View.Main; typed = ""; Draw();
        }

        private void RegionShips() => TraderPages.RegionShips(region, ships);
        private void DrawFleet()
        {
            RegionShips();
            if (ships.Count == 0) { FleetTitle(); kit.Wrap(NoShips, L0, 240, .0155f, 620, 33); return; }
            row = Mathf.Clamp(row, 0, ships.Count - 1); int i = ships[row];
            if ((view == View.Move || view == View.Contract && dealMove != null) && OfficeEntry.OfficeFleet.MoveRefusal(i) != null) view = View.Main;
            if (view == View.Move && (storedDay == GameState.day || LoadStored(i)) && stored.Count > 0) { DrawMove(i); return; }
            if (view == View.Move) view = View.Main;
            if (view == View.Choose) { DrawChoose(i); return; }
            if (view == View.Contract) { DrawContract(i); return; }
            if (view == View.Change) { if (CanChange(i)) { DrawChange(i); return; } view = View.Main; }
            FleetTitle();
            for (int r = 0; r < ships.Count && r < TraderPages.ShipRows; r++) { int n = r; TraderPages.ShipRow(kit, ships[r], 192 + r * 111, 103, r == row, () => PickRow(n)); }
            TraderPages.Income(kit, region, 890);
            if (view == View.Give) { DrawGive(i); return; }
            TraderPages.Tabs(kit, tab, PickTab);
            if (view == View.Trip && (tab != TraderPages.TripsTab || !TraderPages.Follow(i, tripKey, ref trip, ref lit, ref leaf))) view = View.Main;
            if (tab == TraderPages.InfoTab) DrawTrader(i); else if (tab == TraderPages.HistoryTab) leaf = TraderPages.History(kit, i, leaf, Leaf);
            else if (tab == TraderPages.ShipTab) DrawShip(i); else if (view == View.Trip) tripPage = TraderPages.Trip(kit, i, trip, tripPage, TurnTrip, Back);
            else leaf = TraderPages.Trips(kit, i, leaf, Leaf, lit, OpenTrip);
        }
        private void FleetTitle()
        {
            kit.Title("Trade fleet", "", L0, L1, 158);
            if (!VisibleTraderEntry.FleetFlags.Ready) return;
            kit.Flag(VisibleTraderEntry.FleetFlags.Picture, L1 - 212, 79, 122); kit.Plate("Fleet flag", L1 - 200, 76, L1, 124, Color.white, .0145f, false, ChooseFlag);
        }
        private void ChooseFlag()
        {
            OfficeUiParts.Click(); gameObject.SetActive(false);
            if (!VisibleTraderEntry.FleetFlags.Choose(FlagChosen)) FlagChosen();
        }
        private void FlagChosen()
        {
            if (!this) return;
            gameObject.SetActive(true); if (OfficeEntry.Office.Live(house)) Draw(); else Hide();
        }
        private void FleetActions(int i)
        {
            var s = World.State.office; var t = FleetTraderEntry.FleetTraders.Of(i); bool ship = tab == TraderPages.ShipTab, sure = Time.unscaledTime < dismissAsked + 4f;
            int off = Rules.OfficeActionsOff(ship, OfficeEntry.OfficeFleet.Allowed(s.fleetHull[i], t).Length == 0, FleetTraderEntry.FleetTraders.Shown(region).Length == 0, FleetTraderEntry.FleetTraders.SwapOf(i) != null,
                t != null && t.angry, FleetTraderEntry.FleetTraders.Busy(t) != null, ship && CanChange(i));
            string sell = Leaves(i);
            kit.Actions(R0, new[] { "New deal", ship ? "Change ships" : "Swap trader", "Give money", sure ? "Sure? " + sell : sell }, 3, .0145f, off,
                () => Contract(i, -1, View.Main), ship ? (Action)(() => GoChange(i)) : () => Go(View.Choose), GoGive, () => Dismiss(i));
        }
        private bool CanChange(int i)
        {
            others.Clear(); foreach (int j in ships) if (j != i && FleetTraderEntry.FleetTraders.Has(j)) others.Add(j);
            return others.Count > 0 && OfficeEntry.OfficeFleet.ChangeRefusal(i) == null;
        }
        private void GoChange(int i)
        {
            OfficeUiParts.Click(); if (!CanChange(i)) return;
            choice = Math.Max(0, others.FindIndex(j => OfficeEntry.OfficeFleet.ChangeRefusal(i, j) == null)); view = View.Change; typed = ""; Draw();
        }
        private void Head(TraderState t, float x, float wide)
        {
            Portrait(t, x + 4, 92, x + 94, 200, 3f, .0108f); x += 112;
            kit.Text(Name(t), x, 122, .02f, TextAnchor.LowerLeft, null, false, wide); kit.Text(Mood(t) + " " + Origin(t), x, 152, .0128f, TextAnchor.LowerLeft, null, false, wide);
            kit.Text("Level " + t.level, x, 176, .0128f); kit.Text(Rules.OfficeOpinion(t.opinion, t.angry), x, 203f, .0135f, TextAnchor.LowerLeft, StageTone(t.opinion, t.angry), false, wide);
        }
        private void DrawChange(int i)
        {
            choice = Mathf.Clamp(choice, 0, others.Count - 1); int j = others[choice]; TraderState a = FleetTraderEntry.FleetTraders.Of(i), b = FleetTraderEntry.FleetTraders.Of(j);
            kit.Title("Change " + Name(a) + "'s ship", Rules.ChangeUnder, L0, L1);
            int n = Math.Min(others.Count, TraderPages.ShipRows); float why = 266 + n * 106;
            for (int r = 0; r < n; r++)
            {
                int at = r; TraderPages.ShipRow(kit, others[r], 230 + r * 106, 98, r == choice, () => { OfficeUiParts.Click(); choice = at; Draw(); });
                string no = OfficeEntry.OfficeFleet.ChangeRefusal(i, others[r]); if (no == null || why > 824) continue;
                kit.Text(ShipName(others[r]) + ": " + no, (L0 + L1) / 2, why, .0125f, TextAnchor.LowerCenter, BookPage.Red, false, L1 - L0); why += 26;
            }
            kit.Plate("Back", L0, 840, L0 + 200, 896, Color.white, .018f, false, Back);
            Head(a, R0, 200); Head(b, R0 + 325, 183); kit.Line(R0, R1, 228);
            var o = OfficeEntry.OfficeFleet.Change(i, j); bool can = o.Accepted;
            kit.Plate("Change ships", R0 + 330, 840, R1, 896, can ? BookPage.Blue : BookPage.Off, .018f, !can, () => SignChange(i, j));
            if (o.Refusal != null) { kit.Wrap(ShipName(j) + ": " + o.Refusal, R0, 276, .0155f, 620, 33, BookPage.Red); return; }
            Side(o.A, a, R0 + 312, R0 + 404); Side(o.B, b, R0 + 526, R1);
            string[] rows = { "Daily income", "Daily expense", "Margin", "Contract period left", "Opinion", "Waits in port" };
            for (int r = 0; r < rows.Length; r++) kit.Text(rows[r], R0, 325 + r * 33, .0135f, TextAnchor.LowerLeft, null, false, 225);
            kit.Line(R0, R1, 509); kit.Text("Sum", R0, 542, .0135f); kit.Text("Acceptance", R0, 579, .0155f); kit.Box(R0 + 423, 240, R0 + 425, 593, BookPage.Plain, BookPage.LineDepth);
            kit.Ornament(R0, R1, 639);
            bool now = OfficeEntry.OfficeFleet.Ships[i].destination < 0 && OfficeEntry.OfficeFleet.Ships[j].destination < 0; kit.Wrap(now ? Rules.ChangeAtOnce : Rules.ChangeAfter, R0, 693, .0138f, 620, 30);
            string floor = o.A.Floor ? Rules.DealFloorRefused(Name(a), o.A.Accept) : o.B.Floor ? Rules.DealFloorRefused(Name(b), o.B.Accept) : null;
            if (floor != null) kit.Text(floor, R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Red, false, 620);
            if (!can) kit.Text(Rules.ChangeNay(Name(a), o.A.Accepted, Name(b), o.B.Accepted), R0 + 310, 876, .0145f, TextAnchor.LowerRight, BookPage.Red, false, 300);
        }
        private void Side(ChangeSide c, TraderState t, float before, float after)
        {
            float middle = (before + after) / 2 - 26;
            kit.Text(Name(t), middle, 260, .0155f, TextAnchor.LowerCenter, null, false, 180); kit.Text("Before", before, 290, .0125f, TextAnchor.LowerRight); kit.Text("After", after, 290, .0125f, TextAnchor.LowerRight);
            Cells(325, before, after, Gold(c.IncomeNow), c.IncomeNow < 0, Gold(c.IncomeAfter), c.IncomeAfter < 0); Cells(358, before, after, Gold(c.CostsNow), false, Gold(c.CostsAfter), false);
            int was = Rules.OfficeMargin(c.CoverNow), then = Rules.OfficeMargin(c.CoverAfter); Cells(391, before, after, was + "%", was < 0, then + "%", then < 0);
            Cells(424, before, after, Rules.ChangePeriodLeft(c.DaysNow), false, Rules.ChangePeriodLeft(c.DaysAfter), false);
            Cells(457, before, after, Signed(Rules.OfficeWhole(c.OpinionNow)), false, Signed(Rules.OfficeWhole(c.OpinionAfter)), false);
            kit.Text(Rules.ChangeWaitWords(c.WaitDays, c.WaitCost), after, 490, .0146f, TextAnchor.LowerRight, null, true, 176);
            int sum = Rules.DealSum(c.Score.Sum); kit.Text(Signed(sum), after, 542, .0155f, TextAnchor.LowerRight, sum >= 1 ? BookPage.Green : BookPage.Red, true);
            kit.Text(c.Accepted ? "Yea" : "Nay", after, 579, .0195f, TextAnchor.LowerRight, c.Accepted ? BookPage.Green : BookPage.Red);
            if (c.Accepted && sum < 1) kit.Text(Rules.ChangeBetterWords, after, 604, .0115f, TextAnchor.LowerRight, BookPage.Green);
        }
        private void Cells(float y, float before, float after, string was, bool wasRed, string then, bool thenRed)
        {
            kit.Text(was, before, y, .0146f, TextAnchor.LowerRight, wasRed ? BookPage.Red : BookPage.Plain, true, 84); kit.Text(then, after, y, .0146f, TextAnchor.LowerRight, thenRed ? BookPage.Red : BookPage.Plain, true, 84);
        }
        private void SignChange(int i, int j)
        {
            if (Locked()) return; OfficeUiParts.Click();
            var why = OfficeEntry.OfficeFleet.ChangeSign(i, j); if (why != null) { Notice.Show(why); return; }
            view = View.Main; tab = TraderPages.InfoTab; Draw();
        }
        private void GoGive() { OfficeUiParts.Click(); giveCoin = OfficeEntry.Office.Coin(house); view = View.Give; typed = ""; Draw(); }
        private void Dismiss(int i)
        {
            OfficeUiParts.Click();
            if (Time.unscaledTime > dismissAsked + 4f) { if (LoadStored(i)) { view = View.Move; choice = leaf = 0; } else dismissAsked = Time.unscaledTime; Draw(); return; }
            if (Locked()) return;
            dismissAsked = 0; OfficeEntry.OfficeFleet.Dismiss(i); row = 0; Draw();
        }
        private bool LoadStored(int i) { stored = OfficeEntry.OfficeFleet.Stored(i); storedDay = GameState.day; return stored.Count > 0; }
        private void MoveNo() { OfficeUiParts.Click(); view = View.Main; leaf = 0; dismissAsked = Time.unscaledTime; Draw(); }
        private void DrawMove(int i)
        {
            choice = Mathf.Clamp(choice, 0, stored.Count - 1); var h = stored[choice]; var t = FleetTraderEntry.FleetTraders.Of(i); string name = Name(t), ship = ShipName(i);
            var s = World.State.office; bool sea = OfficeEntry.OfficeFleet.Ships[i].destination >= 0, kept = OfficeEntry.OfficeFleet.Keeps(i);
            kit.Title("Move " + name + " to a stored ship", Rules.MoveUnder(BookUI.RegionName(region)), L0, L1);
            int pages = Rules.OfficeBookPages(stored.Count, MoveRows); leaf = Mathf.Clamp(leaf, 0, pages - 1);
            for (int r = 0; r < MoveRows && leaf * MoveRows + r < stored.Count; r++)
            {
                int at = leaf * MoveRows + r; var x = stored[at]; float y = 230 + r * 98;
                kit.Row(L0, y, L1, y + 90, at == choice, () => { OfficeUiParts.Click(); choice = at; Draw(); });
                kit.Text(x.Name, L0 + 22, y + 38, .0195f, TextAnchor.LowerLeft, null, false, 400); kit.Text(LoanEntry.Pledges.Name(x.Hull), L1 - 22, y + 38, .0145f, TextAnchor.LowerRight, null, false, 160);
                kit.Text("stored at " + x.Yard, L0 + 22, y + 72, .0135f, TextAnchor.LowerLeft, null, false, 330);
                if (x.Fee > 0) kit.Run(L1 - 22, y + 72, .0145f, TextAnchor.LowerRight, null, 235, "storage fee " + x.Fee.ToString("N0"), BookBit.Of(x.Coin)); else kit.Text("no storage fee", L1 - 22, y + 72, .0145f, TextAnchor.LowerRight, null, true);
            }
            kit.Plate("Back", L0, 840, L0 + 200, 896, Color.white, .018f, false, Back);
            if (pages > 1) kit.Pager("Page " + (leaf + 1) + " / " + pages, L1 - 170, 868, () => Leaf(-1), () => Leaf(1));
            Head(t, R0, 480); kit.Line(R0, R1, 228); kit.Text(Rules.MoveAsk(name, h.Name), R0, 282, .022f, TextAnchor.LowerLeft, null, false, 620);
            float at0 = kit.Wrap(Rules.MoveJoins(h.Name, LoanEntry.Pledges.Name(h.Hull), h.Yard, s.fleetHouse[i] == house ? null : OfficeEntry.Office.Name(s.fleetHouse[i])), R0, 350, .0138f, 620, 30) + 40;
            at0 = kit.Wrap(Rules.MoveLeaves(ship, h.Name, name, sea, kept, OfficeEntry.OfficeFleet.LeavePay(i)), R0, at0, .0138f, 620, 30) + 40;
            at0 = kit.Wrap(Rules.MoveKeeps(name, FleetTraderEntry.FleetTraders.Woman(t)), R0, at0, .0138f, 620, 30) + 40;
            if (h.Fee > 0) kit.Run(R0, at0, .0138f, TextAnchor.LowerLeft, null, 620, BookBit.Words("You pay its storage fee, "), h.Fee.ToString("N0"), BookBit.Of(h.Coin), BookBit.Words(sea ? ", when " + name + " signs." : ", as it joins."));
            else kit.Text("No storage fee is due.", R0, at0, .0138f);
            string no = OfficeEntry.OfficeFleet.StoredCheck(h);
            kit.Text(no ?? "Yes opens the contract for " + h.Name + ".", R0, 790, .0125f, TextAnchor.LowerLeft, no != null ? BookPage.Red : BookPage.Soft, false, 620);
            kit.Plate(kept ? "No: return ship" : "No: sell ship", R0, 840, R0 + 260, 896, Color.white, .0165f, false, MoveNo);
            kit.Plate("Yes", R0 + 330, 840, R1, 896, no == null ? BookPage.Blue : BookPage.Off, .018f, no != null, () => Contract(i, -1, View.Move, h));
        }
        private void DrawTrader(int i)
        {
            if (TraderPages.Trader(kit, i, true) != null) { FleetActions(i); return; }
            LeaveFleet(i); bool none = FleetTraderEntry.FleetTraders.Shown(region).Length == 0;
            kit.Plate("Choose a trader", R0 + 330, 840, R1, 896, none ? BookPage.Off : BookPage.Blue, .018f, none, () => Go(View.Choose));
        }
        private void DrawShip(int i)
        {
            TraderPages.Ship(kit, i);
            if (FleetTraderEntry.FleetTraders.Has(i)) FleetActions(i); else LeaveFleet(i);
        }
        private void LeaveFleet(int i)
        {
            string leave = Leaves(i); kit.Plate(Time.unscaledTime < dismissAsked + 4f ? "Sure? " + leave : leave, R0, 840, R0 + 300, 896, BookPage.Warm, .018f, false, () => Dismiss(i));
        }
        private static string Leaves(int i) => OfficeEntry.OfficeFleet.Keeps(i) ? "Return ship" : "Sell ship";
        private void DrawGive(int i)
        {
            bool council = open == OfficeBookPage.Council;
            var t = council ? FleetTraderEntry.Council.Member(region, row) : FleetTraderEntry.FleetTraders.Of(i);
            kit.Plate("Back", R0, 840, R0 + 200, 896, Color.white, .018f, false, Back);
            if (t == null) { kit.Title("Give money", "No trader", R0, R1); return; }
            giveCoin = Rules.CoinClamp(giveCoin);
            kit.Title((bribing ? "Bribe " : "Give money to ") + Name(t), "From the treasury of " + BookUI.RegionName(region), R0, R1);
            kit.Text("Currency", R0, 246, .0135f); kit.Text("Treasury", R1 - 26, 246, .0135f, TextAnchor.LowerRight); kit.Line(R0, R1, 256);
            for (int c = 0; c < coinButtons.Length; c++)
            {
                float y = 264 + c * 60; int n = c; Action pick = () => PickCoin(n);
                kit.Row(R0, y, R1, y + 55, c == giveCoin, pick); CoinIcon(c, R0, y, pick);
                kit.Coin(PlayerGold.GetCurrencyName(c), c, R0 + 82, y + 35, .0165f);
                kit.Text(OfficeEntry.Office.Treasury(region, c).ToString("N0"), R1 - 26, y + 37, .018f, TextAnchor.LowerRight, null, true);
            }
            int amount = Rules.OfficeBookAmount(typed, Available()), most = council ? FleetTraderEntry.Council.GiftMost(region, row, giveCoin) : OfficeEntry.OfficeFleet.GiftMost(i, giveCoin);
            kit.Text("Amount", R0, 546, .0175f); kit.Text("Type the amount", R0, 574, .0118f, TextAnchor.LowerLeft, BookPage.Soft);
            kit.Row(R0 + 210, 514, R1, 568, true);
            typedRun = kit.Run((R0 + 210 + R1) / 2, 549, .0195f, TextAnchor.LowerCenter, null, R1 - R0 - 240, TypedBits());
            kit.Plate(bribing ? "Maximum bribe" : "Max opinion boost", R0 + 210, 578, R1, 622, most > 0 ? Color.white : BookPage.Off, .0158f, most <= 0, () => MaxGift(most));
            kit.Ornament(R0, R1, 656);
            float one = R0 + 430; double rate = TraderPages.Rate(giveCoin), loan = council ? 0 : t.loan;
            kit.Text("Before", one, 702, .0128f, TextAnchor.LowerRight); kit.Text("After", R1, 702, .0128f, TextAnchor.LowerRight);
            int after = Rules.OfficeWhole(council ? FleetTraderEntry.Council.GiftOpinion(region, row, giveCoin, amount) :
                Rules.OfficeGiftOpinion(Rules.OpinionExact(t), amount, rate, t.dealCosts, GameState.day, t.giftFrom, t.giftPoints));
            kit.Text("Trader's opinion", R0, 734, .0138f);
            kit.Text(Rules.OfficeOpinion(t.opinion, t.angry), one, 734, .0138f, TextAnchor.LowerRight, StageTone(t.opinion, t.angry), false, 200);
            kit.Text(Rules.OfficeOpinion(after, t.angry), R1, 734, .0138f, TextAnchor.LowerRight, StageTone(after, t.angry), false, 170);
            Rules.GiftSplit(amount, rate, t.debt, loan, out _, out _, out int toPurse);
            int purse = t.purse != null && giveCoin < t.purse.Length ? t.purse[giveCoin] : 0;
            kit.Text("Trader's purse", R0, 766, .0138f);
            kit.Run(one, 766, .0148f, TextAnchor.LowerRight, null, 150, purse.ToString("N0"), BookBit.Of(giveCoin));
            kit.Run(R1, 766, .0148f, TextAnchor.LowerRight, null, 150, ((long)purse + toPurse).ToString("N0"), BookBit.Of(giveCoin));
            int owed = Rules.OfficeCoins(council ? Math.Max(0, t.debt) : OfficeEntry.OfficeFleet.Borrowed(t), rate);
            if (owed > 0)
            {
                int left = Rules.OfficeGiftOwed(t.debt, loan, amount, rate);
                kit.Text("Borrowed from treasury", R0, 798, .0138f, TextAnchor.LowerLeft, null, false, 275);
                kit.Run(one, 798, .0148f, TextAnchor.LowerRight, BookPage.Red, 150, owed.ToString("N0"), BookBit.Of(giveCoin));
                kit.Run(R1, 798, .0148f, TextAnchor.LowerRight, left > 0 ? (Color?)BookPage.Red : null, 150, left.ToString("N0"), BookBit.Of(giveCoin));
            }
            kit.Plate(bribing ? "Bribe trader" : "Give money", R0 + 330, 840, R1, 896, amount > 0 ? BookPage.Blue : BookPage.Off, .018f, amount <= 0, ConfirmGive);
        }
        private void PickCoin(int c) { OfficeUiParts.Click(); if (c == giveCoin) return; giveCoin = c; typed = ""; Draw(); }
        private void MaxGift(int most)
        {
            OfficeUiParts.Click();
            typed = most > 0 ? most.ToString(System.Globalization.CultureInfo.InvariantCulture) : ""; Draw();
        }
        private void ConfirmGive()
        {
            bool council = open == OfficeBookPage.Council;
            if (Locked() || !council && row >= ships.Count) return;
            int value = Rules.OfficeBookAmount(typed, Available());
            var why = council ? FleetTraderEntry.Council.Give(region, row, giveCoin, value) : OfficeEntry.OfficeFleet.Give(ships[row], giveCoin, value);
            if (why != null) { Notice.Show(why); return; }
            if (bribing) { bribing = false; view = View.Contract; typed = ""; Draw(); return; }
            view = View.Main; typed = ""; tab = TraderPages.InfoTab; Draw();
        }
        private void DrawChoose(int i)
        {
            var shown = FleetTraderEntry.FleetTraders.Shown(region); var now = FleetTraderEntry.FleetTraders.Of(i);
            kit.Title("Choose a trader", "For " + ShipName(i) + ", " + Hull(i), L0, L1);
            kit.Plate("Back", R0, 840, R0 + 200, 896, Color.white, .018f, false, Back);
            if (shown.Length == 0) { kit.Text("No trader waiting", (L0 + L1) / 2, 300, .0155f, TextAnchor.LowerCenter, BookPage.Soft); return; }
            choice = Mathf.Clamp(choice, 0, shown.Length - 1);
            for (int r = 0; r < shown.Length; r++)
            {
                var t = FleetTraderEntry.FleetTraders.Preview(region, shown[r]); if (t == null) continue;
                float y = 232 + r * 212, x = L0 + 190; int n = r;
                kit.Row(L0, y, L1, y + 202f, r == choice, () => { OfficeUiParts.Click(); choice = n; Draw(); });
                Portrait(t, L0 + 14, y + 14, L0 + 158, y + 188, 2f, .016f);
                kit.Text(Name(t), x, y + 62, .026f); kit.Text("Origin: " + Origin(t), x, y + 110, .0168f); kit.Text("Personality: " + Mood(t), x, y + 148, .0168f);
            }
            int origin = shown[choice]; var h = FleetTraderEntry.FleetTraders.Preview(region, origin); if (h == null) return;
            Portrait(h, R0 + 4, 92, R0 + 126, 238, 3f, .015f);
            kit.Text(Name(h), R0 + 150, 128, .026f); kit.Text(Who(h), R0 + 150, 170, .0165f, TextAnchor.LowerLeft, null, false, 460);
            float hy = 288; kit.Text("Origin: " + Origin(h), R0, hy, .0175f); hy = kit.Wrap(FleetTraderEntry.FleetTraders.OriginText(h), R0, hy + 31, .0138f, 620, 27); hy = kit.Wrap("Council: " + FleetTraderEntry.FleetTraders.OriginCouncil(h), R0, hy, .0138f, 620, 27, BookPage.Soft);
            kit.Text("Personality: " + Mood(h), R0, hy + 16, .0175f); hy = kit.Wrap("+ " + Good(h), R0, hy + 47, .0138f, 620, 27, BookPage.Green); hy = kit.Wrap("- " + Bad(h), R0, hy, .0138f, 620, 27, BookPage.Red);
            string seat = TraderPages.CouncilWords(h); if (seat.Length > 0) kit.Wrap("Council: " + seat, R0, hy, .0138f, 620, 27, BookPage.Soft);
            bool refused = now != null && now.angry;
            if (now != null && dealPost >= 0)
            {
                float y = 698; bool atOnce = OfficeEntry.OfficeFleet.Ships[i].destination < 0;
                kit.Ornament(R0, R1, 618); kit.Text("What changes", R0, 664, .0175f);
                kit.Text("Replaces", R0, y, .0135f); kit.Text(Rules.OfficeReplaces(Name(now), now.opinion, now.angry, 0), R1 - 2, y, .0142f, TextAnchor.LowerRight, null, true, 440); y += 31;
                kit.Text(Name(now), R0, y, .0135f, TextAnchor.LowerLeft, null, false, 200); kit.Text("takes the post of " + Rules.CouncilPostName(dealPost), R1 - 2, y, .0142f, TextAnchor.LowerRight, null, true, 420); y += 31;
                kit.Text("Take effect", R0, y, .0135f); kit.Text(atOnce ? "at once, the ship is in port" : "after the sale of the present trip", R1 - 2, y, .0142f, TextAnchor.LowerRight, null, true);
            }
            else if (now != null)
            {
                bool atOnce = OfficeEntry.OfficeFleet.Ships[i].destination < 0; int home = TraderPages.Home(i), left = Rules.DealDaysLeft(GameState.day, now.period);
                double rate = TraderPages.Rate(home), loss = Rules.ReplaceLoss(left, Rules.StageOf(now.opinion, now.angry)); string each = Rules.OfficeEach(loss);
                int debt = Rules.OfficeCoins(Math.Max(0, now.debt), rate); float y = 698;
                kit.Ornament(R0, R1, 618); kit.Text("Swapping penalty", R0, 664, .0175f);
                kit.Text("Replaces", R0, y, .0135f); kit.Text(Rules.OfficeReplaces(Name(now), now.opinion, now.angry, left), R1 - 2, y, .0142f, TextAnchor.LowerRight, null, true, 440); y += 31;
                kit.Text("Severance pay", R0, y, .0135f);
                if (left > 0) kit.Run(R1 - 2, y, .0142f, TextAnchor.LowerRight, null, 420, Rules.OfficeSeverance(now.wage, left, rate).ToString("N0"), BookBit.Of(home), "(" + Rules.OfficeDays(left) + " of wage)");
                else kit.Text("none", R1 - 2, y, .0142f, TextAnchor.LowerRight, null, true);
                y += 31; kit.Text("Opinion change from other traders", R0, y, .0135f); kit.Text(each, R1 - 2, y, .0142f, TextAnchor.LowerRight, PointsTone(each), true); y += 31;
                if (debt > 0) { kit.Text("Trader's debt lost", R0, y, .0135f); kit.Run(R1 - 2, y, .0142f, TextAnchor.LowerRight, BookPage.Red, 300, debt.ToString("N0"), BookBit.Of(home)); y += 31; }
                if (refused) kit.Text(Rules.SwapRefused(FleetTraderEntry.FleetTraders.Woman(now)), R0, y, .0135f, TextAnchor.LowerLeft, BookPage.Red, false, 620);
                else { kit.Text("Take effect", R0, y, .0135f); kit.Text(atOnce ? "at once, the ship is in port" : "after the sale of the present trip", R1 - 2, y, .0142f, TextAnchor.LowerRight, null, true); }
            }
            kit.Plate("To the contract", R0 + 330, 840, R1, 896, refused ? BookPage.Off : BookPage.Blue, .018f, refused, () => Contract(i, origin, View.Choose));
        }

        private TraderState DealTrader(int i) => dealSwap ? FleetTraderEntry.Council.Member(region, dealPost) : dealOrigin < 0 ? FleetTraderEntry.FleetTraders.Of(i) : FleetTraderEntry.FleetTraders.Preview(region, dealOrigin);
        private DealOffer DealNow(int i, FleetSeat seat, TraderState t, bool hired) => dealSwap ? FleetTraderEntry.Council.Offer(region, dealPost, i, dealKind, dealShare / 100f, DealWageGold(i)) :
            OfficeEntry.OfficeFleet.Offer(seat, t, hired, dealKind, dealShare / 100f, DealWageGold(i));
        private FleetSeat DealSeat(int i) => dealMove == null ? OfficeEntry.OfficeFleet.SeatOf(i) : OfficeEntry.OfficeFleet.SeatFor(i, dealMove.Hull);
        private void Contract(int i, int origin, View from, StoredHull move = null)
        {
            OfficeUiParts.Click(); dealOrigin = origin; dealFrom = from; dealMove = move;
            var s = World.State.office; var t = DealTrader(i); var seat = DealSeat(i); var allowed = OfficeEntry.OfficeFleet.Allowed(seat.Hull, t);
            int kind = origin < 0 && t != null && t.next && move == null ? t.nextKind : OfficeEntry.OfficeFleet.Assigned(i) ? s.fleetKind[i] : -1;
            if (Array.IndexOf(allowed, kind) < 0 || OfficeEntry.OfficeFleet.KindRefusal(seat, kind, t) != null)
            {
                kind = allowed.Length > 0 ? allowed[0] : -1;
                foreach (int k in allowed) if (OfficeEntry.OfficeFleet.KindRefusal(seat, k, t) == null) { kind = k; break; }
            }
            Suggest(i, t, kind); view = View.Contract; Draw();
        }
        private void Suggest(int i, TraderState t, int kind)
        {
            dealKind = kind; if (kind < 0) return;
            var seat = DealSeat(i); OfficeEntry.OfficeFleet.Suggested(seat, t, dealOrigin < 0, kind, out float share, out double wage); double costs = OfficeEntry.OfficeFleet.CostsDay(seat, kind, t);
            dealShare = Rules.OfficePercent(share, ShareMost); dealWage = costs > 0 ? Rules.OfficePercent(wage / costs, WageMost) : ShareMost;
        }
        private double DealWageGold(int i) => dealKind < 0 ? 0 : dealWage / 100.0 * OfficeEntry.OfficeFleet.CostsDay(DealSeat(i), dealKind, DealTrader(i));
        private void PickKind(int i, int kind)
        {
            OfficeUiParts.Click();
            var why = OfficeEntry.OfficeFleet.KindRefusal(DealSeat(i), kind, DealTrader(i)); if (why != null) { Notice.Show(why); return; }
            if (kind == dealKind) return;
            Suggest(i, DealTrader(i), kind); Draw();
        }
        private void ShareBy(int by) { OfficeUiParts.Click(); dealShare = Mathf.Clamp(dealShare + by, 0, ShareMost); Draw(); }
        private void ShareAt(float part) { OfficeUiParts.Click(); held = HoldShare; Slide(part); }
        private void WageBy(int by) { OfficeUiParts.Click(); dealWage = Mathf.Clamp(dealWage + by, 0, WageMost); Draw(); }
        private void WageAt(float part) { OfficeUiParts.Click(); held = HoldWage; Slide(part); }
        private void Slide(float part)
        {
            if (held == HoldShare)
            {
                int share = Rules.OfficePercent(part, ShareMost); if (share == dealShare) return; dealShare = share;
                shareBar.Move(share / (float)ShareMost); shareBar.Value.Set(share + "%");
            }
            else
            {
                int wage = Rules.OfficePercent(part * Rules.DealWageMost, WageMost); if (wage == dealWage) return; dealWage = wage;
                wageBar.Move(wage / (float)WageMost); wageBar.Value.Set(WageBits(DealWageGold(dealShip))); wageLine.Set(WageWords());
            }
            figuresOld = true;
        }
        private string WageWords() => dealWage + "% of trader's expense";
        private BookBit[] WageBits(double gold)
        {
            int home = TraderPages.Home(dealShip); return new[] { Rules.OfficeCoins(gold / MarketEntry.FxRules.Gold, TraderPages.Rate(home)).ToString("N0"), BookBit.Of(home), "a day" };
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool Held() => Input.GetMouseButton(0) || GameInput.GetKey(InputName.PickUp);
        private void Drag()
        {
            var bar = held == HoldShare ? shareBar : wageBar; if (view != View.Contract || bar == null) { held = 0; return; }
            try
            {
                if (!Held()) held = 0; else if (CursorRay.At(out var ray) && bar.At(ray, out float part)) Slide(part);
                if (figuresOld && (held == 0 || Time.unscaledTime >= figuresAt)) Figures();
            }
            catch (Exception e) { held = 0; BookLog.Error("dragging a contract's slider", e); }
        }
        private void Figures()
        {
            var t = DealTrader(dealShip); if (t == null) { Draw(); return; }
            var o = DealNow(dealShip, DealSeat(dealShip), t, dealOrigin < 0); wageBar.Value.Set(WageBits(o.Wage)); Figures(dealShip, t, o);
        }
        private void Match() { OfficeUiParts.Click(); dealWage = ShareMost; Draw(); }
        private void DealBack() { OfficeUiParts.Click(); Up(); }
        private void SignDeal(int i)
        {
            if (Locked()) return; OfficeUiParts.Click();
            var mover = dealMove == null ? null : FleetTraderEntry.FleetTraders.Of(i);
            var why = dealSwap ? FleetTraderEntry.Council.Swap(region, dealPost, i, dealKind, dealShare / 100f, DealWageGold(i), Startup.CalendarHour) :
                mover != null ? OfficeEntry.OfficeFleet.MoveSign(i, dealMove, dealKind, dealShare / 100f, DealWageGold(i)) : FleetTraderEntry.FleetTraders.Sign(i, dealOrigin, dealKind, dealShare / 100f, DealWageGold(i), dealPost);
            if (why != null) { Notice.Show(why); return; }
            if (open == OfficeBookPage.Council) { view = View.Main; tab = TraderPages.InfoTab; dealPost = seatShip = -1; dealSwap = false; Draw(); return; }
            if (mover != null) { dealMove = null; RegionShips(); row = Math.Max(0, ships.FindIndex(k => FleetTraderEntry.FleetTraders.Of(k) == mover)); }
            view = View.Main; tab = TraderPages.InfoTab; Draw();
        }
        private void Figure(string label, float y, double gold)
        {
            kit.Text(label, R0, y, .015f); kit.Text(Gold(gold), R1 - 3, y, .0165f, TextAnchor.LowerRight, gold < 0 ? BookPage.Red : BookPage.Plain, true);
        }
        private void DrawContract(int i)
        {
            var t = DealTrader(i); bool hired = dealOrigin < 0; var seat = DealSeat(i); dealShip = i; shareBar = wageBar = null;
            if (t == null || dealKind < 0)
            {
                kit.Title("Contract", hired ? "No trader" : "That trader is no longer waiting", L0, L1);
                kit.Plate("Back", L0, 840, L0 + 200, 896, Color.white, .018f, false, DealBack); return;
            }
            var o = DealNow(i, seat, t, hired);
            kit.Title("Contract with " + Name(t), dealMove != null ? Rules.MoveStored(dealMove.Name, LoanEntry.Pledges.Name(dealMove.Hull), dealMove.Yard) : ShipName(i) + ", " + Hull(i) + ". " + Rules.DealPeriod + " days contract", L0, L1 - 134, 0);
            Portrait(t, L1 - 114, 88, L1 - 4, 220, 3f, .0125f);
            kit.Ornament(L0, L1, 248); kit.Text("Route", L0, 298, .0175f);
            var allowed = OfficeEntry.OfficeFleet.Allowed(seat.Hull, t); int n = Math.Min(allowed.Length, Content.OfficeRoutes); float step = n > CloseRoutes ? 42 : 48, shape = n > CloseRoutes ? 540 : 532;
            for (int r = 0; r < n; r++)
            {
                int kind = allowed[r]; float y = 310 + r * step, line = y + step * .6f; string refusal = OfficeEntry.OfficeFleet.KindRefusal(seat, kind, t); bool off = refusal != null; double estimate = off ? 0 : OfficeEntry.OfficeFleet.RouteEstimate(seat, kind, t);
                kit.Row(L0, y, L1, y + step - 5, kind == dealKind, () => PickKind(i, kind));
                kit.Text(OfficeEntry.OfficeFleet.RouteName(kind, region), L0 + 28, line, .015f, TextAnchor.LowerLeft, off ? BookPage.Soft : BookPage.Plain, false, off ? 280 : 400);
                if (off) kit.Text(refusal, L1 - 26, line, .0132f, TextAnchor.LowerRight, BookPage.Red, false, 290);
                else kit.Text(Gold(estimate) + " a day", L1 - 26, line, .0132f, TextAnchor.LowerRight, estimate < 0 ? BookPage.Red : BookPage.Plain, true);
            }
            if (OfficeEntry.OfficeFleet.RouteShape(seat, dealKind, t, out int units, out int weight, out double speed, out double hours))
            {
                float grown = FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverNoCapacity) > 0 ? 0 : OfficeEntry.OfficeFleet.HomeGrowth(dealKind, weight, seat.Hull, t), every = 30; bool grows = grown > Rules.TraderCapacity, beside = grows && n <= CloseRoutes;
                if (beside) { shape -= 10; every = 26; }
                kit.Pair("Cargo slots", units.ToString("N0"), L0, shape, 172, null, .0142f); kit.Pair("Speed", Rules.OfficeKnots(speed), L0 + 340, shape, 172, null, .0142f);
                kit.Pair("Cargo weight", weight.ToString("N0") + " lb", L0, shape + every, 172, null, .0142f); kit.Pair("Docking time", Rules.OfficeHours(hours), L0 + 340, shape + every, 172, null, .0142f);
                if (beside) kit.Pair("Port capacity", Rules.HomeGrowthText(grown, BookUI.RegionName(region)), L0, shape + 2 * every, 172, null, .0142f);
                if (grows) kit.Text(beside ? Rules.HomeGrowthHint : Rules.HomeGrowthLine(grown), R0, 786, .0125f, TextAnchor.LowerLeft, null, false, 620);
            }
            shareBar = kit.Slider("Your share of each trip's profit", L0, L1, 608, dealShare / (float)ShareMost, () => ShareBy(-1), () => ShareBy(1), ShareAt, dealShare + "%");
            wageBar = kit.Slider("Trader's wage", L0, L1, 699, dealWage / (float)WageMost, () => WageBy(-1), () => WageBy(1), WageAt, WageBits(o.Wage));
            wageLine = kit.Text(WageWords(), (L0 + L1) / 2, 783, .0125f, TextAnchor.LowerCenter);
            kit.Wrap(Rules.ContractWage, L0, 806, .0122f, 620, 21);
            kit.Plate("Match trader's expense", L1 - 350, 840, L1, 896, Color.white, .0158f, false, Match);
            kit.Plate("Back", L0, 840, L0 + 200, 896, Color.white, .018f, false, DealBack);
            Figures(i, t, o);
        }
        private void Figures(int i, TraderState t, DealOffer o)
        {
            var whole = kit; OfficeUiParts.Leave(figures); figuresOld = false; figuresAt = Time.unscaledTime + FiguresEvery;
            figures = new GameObject("contract figures"); figures.layer = page.layer; figures.transform.SetParent(page.transform, false);
            kit = whole.On(figures.transform); try { DrawFigures(i, t, o); } finally { kit = whole; }
        }
        private void DrawFigures(int i, TraderState t, DealOffer o)
        {
            bool hired = dealOrigin < 0; int home = TraderPages.Home(i); double rate = TraderPages.Rate(home), gold = MarketEntry.FxRules.Gold;
            kit.Title("Estimated profit per day", "", R0, R1, 0); kit.Line(R0, R1, 148);
            Figure("The route's profit", 180, o.Estimate); Figure("Your share after paying wage", 211, o.OfficeDay); Figure("Trader's share plus their wage", 242, o.Income);
            kit.Text("Trader's expense", R0, 273, .015f);
            kit.Run(R1 - 3, 273, .0165f, TextAnchor.LowerRight, null, 330, Gold(o.Costs) + " (" + Rules.OfficeCoins(o.Costs / gold, rate).ToString("N0"), BookBit.Of(home), ")");
            kit.Line(R0, R1, 288);
            kit.Text("Trader's margin: " + Rules.OfficeMargin(o.Cover) + "%. Trader's opinion " + (o.First ? "starts at " : "moves to ") + Signed(o.Opinion) + " " + Rules.OpinionStage(o.Opinion) + (dealSwap ? ", " + Rules.CouncilLeaving : "") + ".",
                R0, 316, .0132f, TextAnchor.LowerLeft, null, false, 620);
            string learns = Rules.TraderPayText(Rules.TraderPayTimes(o.Cover, o.Zero), t.level < FleetTraderEntry.FleetTraders.Top(t),
                FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverRep) + FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverRepWin) > 0);
            if (learns != null) kit.Text(learns, R0, 344, .0132f, TextAnchor.LowerLeft, null, false, 620);
            kit.Ornament(R0, R1, 384); kit.Text("Acceptance", R0, 432, .0175f);
            kit.Text(o.Accepted ? "Yea" : "Nay", R1, 432, .022f, TextAnchor.LowerRight, o.Accepted ? BookPage.Green : BookPage.Red);
            if (o.Better && !o.Angry) kit.Text("Better than the present deal", R1 - 84, 432, .0125f, TextAnchor.LowerRight, BookPage.Green, false, 330);
            var sc = o.Score; int level = (int)Math.Round(sc.Reputation) + Rules.DealReputation;
            Part("Base points", 466, Rules.DealBase); Part("Trader's opinion after this contract", 497, sc.Opinion); Part("Trader's purse", 528, sc.Money);
            Part("Your reputation in " + BookUI.RegionName(region) + ", " + level, 559, sc.Reputation);
            Part("A new deal before the " + Rules.DealPeriod + " days are over" + (!o.First && o.DaysLeft > 0 ? " (" + Rules.OfficeDays(o.DaysLeft) + " left)" : ""), 590, sc.Early);
            kit.Line(R0, R1, 607); kit.Text("Sum", R0 + 20, 639, .0148f);
            int sum = Rules.DealSum(sc.Sum); kit.Text(Signed(sum), R1 - 20, 639, .0175f, TextAnchor.LowerRight, sum >= 1 ? BookPage.Green : BookPage.Red, true);
            kit.Line(R0, R1, 655);
            if (o.First) { kit.Text("Starting fund", R0, 724, .0155f); kit.Run(R1, 724, .0155f, TextAnchor.LowerRight, null, 360, Rules.OfficeCoins(o.Start / gold, rate).ToString("N0"), BookBit.Of(home)); }
            else { kit.Text("Trader's purse", R0, 724, .0155f); kit.Run(R1, 724, .0155f, TextAnchor.LowerRight, null, 420, TraderPages.Coins(t, home)); }
            bool later = (!hired || dealSwap) && FleetTraderEntry.FleetTraders.Of(i) != null && OfficeEntry.OfficeFleet.Ships[i].destination >= 0;
            if (dealSwap) kit.Text(later ? "The contract starts when " + Name(t) + " takes over, after the ship's next sale." : "The contract starts at once: " + Name(t) + " takes over " + ShipName(i) + ".",
                R0, 758, .0125f, TextAnchor.LowerLeft, null, false, 620);
            else kit.Text(dealMove != null ? Rules.MoveStarts(ShipName(i), dealMove.Name, OfficeEntry.OfficeFleet.Ships[i].destination >= 0, OfficeEntry.OfficeFleet.Keeps(i)) : later ? "The contract starts when " + Name(t) + " takes over, after the ship's next sale." : hired && !o.First ? "The contract starts when the ship next leaves port." :
                "The contract starts at once, the ship sails after its time in port.", R0, 758, .0125f, TextAnchor.LowerLeft, null, false, 620);
            string no = o.Refusal ?? (o.Floor ? Rules.DealFloorRefused(Name(t), o.Accept) : null);
            if (no != null) kit.Text(no, R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Red, false, 620);
            bool can = o.Refusal == null && o.Accepted;
            kit.Plate("Sign the contract", R0 + 270, 840, R1, 896, can ? BookPage.Blue : BookPage.Off, .018f, !can, () => SignDeal(i));
            if (hired && !dealSwap && open != OfficeBookPage.Council && FleetTraderEntry.FleetTraders.Of(i) == t)
                kit.Plate("Bribe trader", R0, 840, R0 + 250, 896, Color.white, .018f, false, GoBribe);
        }
        private void GoBribe() { OfficeUiParts.Click(); giveCoin = OfficeEntry.Office.Coin(house); bribing = true; view = View.Give; typed = ""; Draw(); }
        private void Part(string label, float y, double points)
        {
            string v = Rules.OfficePoints(points);
            kit.Text(label, R0 + 20, y, .0138f, TextAnchor.LowerLeft, null, false, 500); kit.Text(v, R1 - 20, y, .015f, TextAnchor.LowerRight, PointsTone(v), true);
        }

        private void DrawCouncil()
        {
            RegionShips(); row = Mathf.Clamp(row, 0, Rules.CouncilPosts - 1);
            bool seated = seatShip >= 0 && seatShip < OfficeEntry.OfficeFleet.Ships.Count;
            if ((view == View.Choose || view == View.Contract) && !seated) view = View.Main;
            if (view == View.Choose) { DrawChoose(seatShip); return; }
            if (view == View.Contract) { DrawContract(seatShip); return; }
            if (view == View.Councilor) { DrawCouncilors(); return; }
            kit.Title("Council Chamber", Rules.CouncilWages(FleetTraderEntry.Council.WageGold(region), FleetTraderEntry.Council.SharesGold(region)), L0, L1);
            for (int k = 0; k < Rules.CouncilPosts; k++) { int n = k; PostRow(k, 230 + k * 124, 112, k == row, () => PickPost(n)); }
            var t = FleetTraderEntry.Council.Member(region, row);
            if (t == null) { if (view == View.Post || view == View.Give || view == View.Fire) view = View.Main; DrawEmptyPost(); return; }
            if (view == View.Give) { DrawGive(-1); return; }
            if (view == View.Post || view == View.Fire) tab = TraderPages.InfoTab;
            kit.Tabs(R0, CouncilPlates, CouncilWide, tab, PickTab);
            if (tab == TraderPages.HistoryTab) leaf = TraderPages.Record(kit, t, -1, leaf, Leaf); else DrawCouncilor(t);
        }
        private void PostRow(int k, float y, float height, bool on, Action pick)
        {
            var t = FleetTraderEntry.Council.Member(region, k); float face = height - 18;
            kit.Row(L0, y, L1, y + height, on, pick);
            float fx = L0 + 12 + face * .86f; Portrait(t, L0 + 12, y + 9, fx, y + 9 + face, 2f, .0108f);
            float x = fx + 18, line = L1 - 24 - x, mood = 0;
            if (t != null)
            {
                string o = Rules.OfficeOpinion(t.opinion, t.angry); mood = BookUI.Measure(kit.Writing, o, .0135f) * BookPage.Unit + 16;
                kit.Text(o, L1 - 24, y + 36, .0135f, TextAnchor.LowerRight, StageTone(t.opinion, t.angry));
                kit.Text(Name(t) + ", " + Who(t), x, y + 66, .0135f, TextAnchor.LowerLeft, null, false, line);
            }
            kit.Text(Rules.CouncilPostName(k), x, y + 36, .0175f, TextAnchor.LowerLeft, null, false, line - mood);
            int bound = t == null ? FleetTraderEntry.Council.Reserved(region, k) : -1;
            string below = t != null ? (t.shipTo != 0 ? Rules.CouncilShipWaits(Name(t)) : null) : bound >= 0 ? FleetTraderEntry.FleetTraders.Busy(FleetTraderEntry.FleetTraders.Of(bound)) : Rules.CouncilNobody;
            if (below != null) kit.Text(below, x, y + 95, .0128f, TextAnchor.LowerLeft, t == null && bound < 0 ? BookPage.Red : BookPage.Soft, false, line);
            else kit.Text(FleetTraderEntry.Council.BonusLine(region, k), x, y + 95, .0128f, TextAnchor.LowerLeft, t.angry ? BookPage.Red : BookPage.Green, false, line);
        }
        private void PickPost(int n)
        {
            if (view == View.Post) { MovePost(n); return; }
            OfficeUiParts.Click(); row = n; leaf = 0; typed = ""; view = View.Main;
            if (FleetTraderEntry.Council.Member(region, n) == null && FleetTraderEntry.Council.Reserved(region, n) < 0) { Councilors(false); return; }
            Draw();
        }
        private void MovePost(int n)
        {
            if (Locked()) return; OfficeUiParts.Click();
            if (n != row) { var why = FleetTraderEntry.Council.Move(region, row, n); if (why != null) { Notice.Show(why); return; } row = n; }
            view = View.Main; Draw();
        }
        private void GoPost() { OfficeUiParts.Click(); tab = TraderPages.InfoTab; view = View.Post; Draw(); }
        private void Councilors(bool swap)
        {
            dealSwap = swap; dealPost = row; seatShip = -1; RegionShips(); choice = 0;
            for (int r = 0; r < ships.Count; r++) if ((swap ? FleetTraderEntry.Council.SwapRefusal(region, row, ships[r]) : FleetTraderEntry.Council.GiveRefusal(region, row, ships[r])) == null) { choice = r; break; }
            view = View.Councilor; typed = ""; Draw();
        }
        private void GoSwap() { OfficeUiParts.Click(); Councilors(true); }
        private string SeatRefusal(int i) => dealSwap ? FleetTraderEntry.Council.SwapRefusal(region, row, i) : FleetTraderEntry.Council.GiveRefusal(region, row, i);
        private void SeatRow(string label, float y, string value, Color? colour)
        {
            kit.Text(label, R0, y, .0135f, TextAnchor.LowerLeft, null, false, 330); kit.Text(value, R1 - 2, y, .0142f, TextAnchor.LowerRight, colour, true, 290);
        }
        private void DrawCouncilors()
        {
            var t = FleetTraderEntry.Council.Member(region, row); bool swap = dealSwap && t != null;
            kit.Title("Choose a councilor", "For " + Rules.CouncilPostName(row) + (swap ? ", now " + Name(t) : ""), L0, L1);
            kit.Plate("Back", R0, 840, R0 + 200, 896, Color.white, .018f, false, Back);
            if (ships.Count == 0) { kit.Text(NoShips, (L0 + L1) / 2, 300, .0138f, TextAnchor.LowerCenter, BookPage.Soft, false, L1 - L0); return; }
            choice = Mathf.Clamp(choice, 0, ships.Count - 1);
            int n = Math.Min(ships.Count, TraderPages.ShipRows); float why = 266 + n * 106;
            for (int r = 0; r < n; r++)
            {
                int at = r; TraderPages.ShipRow(kit, ships[r], 230 + r * 106, 98, r == choice, () => { OfficeUiParts.Click(); choice = at; Draw(); });
                string no = SeatRefusal(ships[r]); if (no == null || why > 824) continue;
                kit.Text(no, (L0 + L1) / 2, why, .0125f, TextAnchor.LowerCenter, BookPage.Red, false, L1 - L0); why += 26;
            }
            int i = ships[choice]; var y = FleetTraderEntry.FleetTraders.Of(i); string refusal = SeatRefusal(i);
            bool atOnce = OfficeEntry.OfficeFleet.Ships[i].destination < 0 || swap && y == null; string when = atOnce ? "at once, the ship is in port" : "after the sale of the present trip";
            float rule = 560;
            if (y != null)
            {
                Portrait(y, R0 + 4, 92, R0 + 126, 238, 3f, .015f);
                kit.Text(Name(y), R0 + 150, 128, .026f); kit.Text(Who(y), R0 + 150, 170, .0165f, TextAnchor.LowerLeft, null, false, 460);
                kit.Text(Rules.OfficeOpinion(y.opinion, y.angry), R0 + 150, 208, .0165f, TextAnchor.LowerLeft, StageTone(y.opinion, y.angry));
                kit.Text("As " + Rules.CouncilPostName(row), R0, 274, .0175f);
                double joins = FleetTraderEntry.Council.Joining(y); float py = kit.Wrap(FleetTraderEntry.Council.ChoiceText(region, row, y, joins) + ".", R0, 306, .0138f, 620, 27, BookPage.Green);
                kit.Text("Origin: " + Origin(y), R0, py + 16, .0175f); py = kit.Wrap(FleetTraderEntry.Council.BoonAs(region, row, y, joins, out bool counts), R0, py + 47, .0138f, 620, 27, counts ? BookPage.Green : BookPage.Soft);
                kit.Text("Personality: " + Mood(y), R0, py + 16, .0175f);
                string seat = TraderPages.Seated(y); if (seat.Length > 0) rule = Mathf.Max(rule, kit.Wrap(seat, R0, py + 47, .0138f, 620, 27) + 10);
            }
            else
            {
                Portrait(null, R0 + 4, 92, R0 + 126, 238, 3f, .015f);
                kit.Text(ShipName(i), R0 + 150, 128, .026f, TextAnchor.LowerLeft, null, false, 460); kit.Text(Hull(i) + ", no trader", R0 + 150, 170, .0165f, TextAnchor.LowerLeft, BookPage.Red, false, 460);
            }
            kit.Ornament(R0, R1, rule); kit.Text(swap ? "Swapping penalty" : "What changes", R0, rule + 47, .0175f);
            float ry = rule + 81;
            if (swap)
            {
                SeatRow("Replaces", ry, Rules.OfficeReplaces(Name(t), t.opinion, t.angry, 0), null); ry += 29;
                SeatRow(Name(t) + "'s new ship", ry, ShipName(i) + ", " + Hull(i), null); ry += 29;
                SeatRow(Name(t) + "'s opinion", ry, Signed(-(int)Rules.CouncilSwapped), BookPage.Red); ry += 29;
                SeatRow("Opinion change from other councilors", ry, Rules.OfficeEach(-Rules.CouncilOthersOut), BookPage.Red); ry += 29;
                if (y != null) SeatRow(Name(y) + "'s opinion", ry, Signed((int)Rules.CouncilGiven), BookPage.Green); else SeatRow("The post", ry, "stays empty", null);
                ry += 29;
            }
            else
            {
                if (y != null) { SeatRow(Name(y) + "'s opinion", ry, Signed((int)Rules.CouncilGiven), BookPage.Green); ry += 29; }
                SeatRow(ShipName(i), ry, "needs a new trader", null); ry += 29;
            }
            SeatRow("Take effect", ry, when, null);
            string note = refusal ?? (swap ? Rules.CouncilWouldAnger(FleetTraderEntry.Council.WouldAnger(region, row, -Rules.CouncilOthersOut)) : "");
            if (note.Length > 0) kit.Text(note, R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Red, false, 620);
            kit.Plate(swap ? Name(t) + "'s contract" : "Choose a new trader", R0 + 300, 840, R1, 896, refusal == null ? BookPage.Blue : BookPage.Off, .0165f, refusal != null, () => SeatNext(i, swap));
        }
        private void SeatNext(int i, bool swap)
        {
            if (SeatRefusal(i) != null) return;
            seatShip = i; dealPost = row;
            if (swap) { Contract(i, -1, View.Councilor); return; }
            Go(View.Choose);
        }
        private void DrawEmptyPost()
        {
            int bound = FleetTraderEntry.Council.Reserved(region, row);
            kit.Title(Rules.CouncilPostName(row), "Nobody yet", R0, R1);
            if (bound >= 0) { kit.Wrap(FleetTraderEntry.FleetTraders.Busy(FleetTraderEntry.FleetTraders.Of(bound)) + ".", R0, 254, .0155f, 620, 33); return; }
            kit.Wrap("Give the post to a trader of the fleet: a new trader takes over the ship.", R0, 254, .0155f, 620, 33);
            kit.Plate("Give the post", R0 + 330, 840, R1, 896, BookPage.Blue, .018f, false, () => { OfficeUiParts.Click(); Councilors(false); });
        }
        private void DrawCouncilor(TraderState t)
        {
            bool angry = t.angry; Color? tone = angry ? (Color?)BookPage.Red : null;
            Portrait(t, R0 + 4, 132, R0 + 148, 304, 3f, .016f);
            kit.Text(Rules.CouncilPostName(row), R0 + 172, 164, .026f, TextAnchor.LowerLeft, null, false, 450);
            kit.Text(Name(t) + ", " + Who(t), R0 + 172, 199, .0155f, TextAnchor.LowerLeft, null, false, 450);
            kit.Text("Opinion of you", R0 + 172, 236, .0135f);
            kit.Text(Rules.OfficeOpinion(t.opinion, angry), R1, 236, .0165f, TextAnchor.LowerRight, StageTone(t.opinion, angry), false, 240);
            kit.Mood(R0 + 174, 250, R1 - 2, 266, t.opinion);
            parts.Clear(); double settles = FleetTraderEntry.Council.Settles(region, row, parts);
            kit.Text("settles at " + Signed(Rules.OfficeWhole(settles)), R1, 292, .0122f, TextAnchor.LowerRight);
            kit.Text(Rules.CouncilEffectText(FleetTraderEntry.Council.WorksIn(region, row, t), Rules.OpinionExact(t)), R0, 330, .0138f, TextAnchor.LowerLeft, tone, false, 620);
            kit.Text(FleetTraderEntry.Council.BonusText(region, row, t, Rules.OpinionExact(t)), R0, 356, .0138f, TextAnchor.LowerLeft, angry ? BookPage.Red : BookPage.Green, false, 620);
            bool warden = row == Rules.PostWarden; float down = warden ? 26 : 0;
            if (warden) kit.Text(FleetTraderEntry.Council.DevelopText(region, t, Rules.OpinionExact(t)), R0, 382, .0138f, TextAnchor.LowerLeft, angry ? BookPage.Red : BookPage.Green, false, 620);
            string boon = FleetTraderEntry.Council.BoonText(region, row, out bool counts); kit.Text(boon, R0, 382 + down, .0138f, TextAnchor.LowerLeft, !counts ? BookPage.Soft : angry ? BookPage.Red : BookPage.Green, false, 620);
            kit.Ornament(R0, R1, 414 + down); kit.Text("Councilor opinion", R0, 460 + down, .0175f);
            float y = 492 + down; int most = warden ? PartRows - 1 : PartRows, shown = parts.Count <= most ? parts.Count : most - 1; double rest = 0;
            for (int k = 0; k < parts.Count; k++) { if (k < shown) { Part(parts[k].Key, y, parts[k].Value); y += 26; } else rest += parts[k].Value; }
            if (shown < parts.Count) { Part("Other parts", y, rest); y += 26; }
            int home = OfficeEntry.Office.Coin(house); double rate = TraderPages.Rate(home);
            kit.Line(R0, R1, y - 8);
            kit.Text("Salary", R0, y + 22, .0135f);
            kit.Run(R0 + 92, y + 22, .0146f, TextAnchor.LowerLeft, null, 220, Rules.CouncilCoins(FleetTraderEntry.Council.SalaryGold(t), rate).ToString("N0"), BookBit.Of(home), "a day");
            kit.Text("Purse", R0, y + 48, .0135f); kit.Run(R0 + 92, y + 48, .0146f, TextAnchor.LowerLeft, null, R1 - R0 - 94, TraderPages.Coins(t, home));
            kit.Line(R0, R1, y + 60);
            if (view == View.Fire) { DrawFire(t, y, home); return; }
            kit.Text("Angry councilor penalty:", R0, y + 84, .0138f, TextAnchor.LowerLeft, tone);
            kit.Text(Rules.CouncilReverses, R0 + 20, y + 108, .0138f, TextAnchor.LowerLeft, tone);
            kit.Wrap(Rules.CouncilRevengeText(row, BookUI.RegionName(region)), R0 + 20, y + 132, .0138f, 600, 24, tone);
            if (view == View.Post)
            {
                kit.Text("Click a post on the left: a councilor there takes the " + Rules.CouncilPostName(row) + ".", R0, 826, .0128f, TextAnchor.LowerLeft, BookPage.Soft, false, 620);
                kit.Plate("Back", R0, 840, R0 + 200, 896, Color.white, .018f, false, Back); return;
            }
            bool waits = t.shipTo != 0;
            int off = (angry || waits ? 3 : 0) | (ships.Count == 0 ? 2 : 0) | (waits ? 4 : 0);
            kit.Actions(R0, new[] { "Move to post", "Swap", "Fire", "Give money" }, 2, .0145f, off, GoPost, GoSwap, GoFire, GoGive);
            if (waits) kit.Text(Rules.CouncilShipWaits(Name(t)), R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Soft, false, 620);
        }
        private void DrawFire(TraderState t, float y, int home)
        {
            int stage = Rules.StageOf(t.opinion, t.angry); double loss = Rules.CouncilFireLoss(stage); string no = FleetTraderEntry.Council.FireRefusal(region, row);
            string coins = FleetTraderEntry.Council.FireCoins(region, row).ToString("N0");
            kit.Text("Firing penalty", R0, y + 84, .0138f);
            kit.Text("Severance pay", R0, y + 108, .0135f);
            if (t.angry) kit.Run(R1 - 2, y + 108, .0142f, TextAnchor.LowerRight, null, 420, coins, BookBit.Of(home));
            else kit.Run(R1 - 2, y + 108, .0142f, TextAnchor.LowerRight, null, 420, coins, BookBit.Of(home), "(" + Rules.OfficeDays(Rules.CouncilFireDays) + " of salary)");
            FireRow("Opinion change from other councilors", y + 132, Rules.OfficeEach(loss)); FireRow("Opinion change from other traders", y + 156, Rules.OfficeEach(Rules.ReplaceLoss(0, stage)));
            string note = no ?? Rules.CouncilWouldAnger(FleetTraderEntry.Council.WouldAnger(region, row, loss));
            if (note.Length > 0) kit.Text(note, R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Red, false, 620);
            kit.Plate("Back", R0, 840, R0 + 200, 896, Color.white, .018f, false, Back);
            kit.Plate("Fire", R0 + 300, 840, R1, 896, no == null ? BookPage.Warm : BookPage.Off, .018f, no != null, FireCouncilor);
        }
        private void FireRow(string label, float y, string value)
        {
            kit.Text(label, R0, y, .0135f, TextAnchor.LowerLeft, null, false, 480); kit.Text(value, R1 - 2, y, .0142f, TextAnchor.LowerRight, TraderPages.PointsTone(value), true, 130);
        }
        private void GoFire() { if (Locked()) return; OfficeUiParts.Click(); tab = TraderPages.InfoTab; view = View.Fire; Draw(); }
        private void FireCouncilor()
        {
            if (Locked()) return;
            OfficeUiParts.Click(); var why = FleetTraderEntry.Council.Fire(region, row); if (why != null) Notice.Show(why); else view = View.Main;
            Draw();
        }

        private string RoleName(int r) { var names = OfficeEntry.OfficeCrew.RoleNames; return r >= 0 && r < names.Length ? names[r] : ""; }
        private void DrawCrew()
        {
            if (candidates == null || crewPeriod != OfficeEntry.OfficeCrew.Period) { candidates = OfficeEntry.OfficeCrew.Candidates(house); crewPeriod = OfficeEntry.OfficeCrew.Period; }
            kit.Title("Crew", "For the ship you sail. New candidates every 7 days", L0, L1);
            if (candidates.Count == 0) { kit.Text("No candidates", (L0 + L1) / 2, 300, .0155f, TextAnchor.LowerCenter, BookPage.Soft); return; }
            row = Mathf.Clamp(row, 0, candidates.Count - 1);
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i]; float y = 232 + i * 106; int n = i;
                kit.Row(L0, y, L1, y + 97, i == row, () => PickRow(n));
                kit.Text(c.Name, L0 + 28, y + 43, .0205f); kit.Text(RoleName(c.Role), L0 + 28, y + 77, .0148f);
                if (c.Hired) kit.Text("hired", L1 - 28, y + 57, .0145f, TextAnchor.LowerRight, BookPage.Soft, true);
            }
            var p = candidates[row]; string role = RoleName(p.Role); var abilities = OfficeEntry.OfficeCrew.AbilityNames;
            kit.Text(p.Name, R0, 124, .026f); kit.Text(role, R0, 162, .0158f); kit.Text("Green: used by a " + role, R1, 162, .0128f, TextAnchor.LowerRight, BookPage.Green);
            kit.Ornament(R0, R1, 196);
            for (int a = 0; a < abilities.Length; a++)
            {
                float y = 246 + a * 34; var colour = Rules.OfficeCrewUses(p.Role, a) ? BookPage.Green : BookPage.Plain;
                kit.Text(abilities[a], R0, y, .0155f, TextAnchor.LowerLeft, colour);
                kit.Text(p.Abilities != null && a < p.Abilities.Length && p.Abilities[a] >= 0 ? p.Abilities[a].ToString() : "?", R0 + 330, y, .0168f, TextAnchor.LowerRight, colour, true);
            }
            kit.Ornament(R0, R1, 462); kit.Text("Your crew", R0, 522, .0175f);
            Entry("Beds", 554, beds >= 0 ? beds.ToString() : "?");
            Entry("Crew on ship", 583, aboard.Length.ToString());
            if (salary >= 0) Entry("Pay - salary", 612, salary.ToString("N0"), BookBit.Of(Rules.CrewPayCoin), "a day"); else Entry("Pay - salary", 612, "?");
            Entry("Pay - shares", 641, shares >= 0 ? shares + "% of ship profits" : "?");
            kit.Text("On ship", R0, 682, .0155f);
            int names = aboard.Length <= CrewLines ? aboard.Length : CrewLines - 1;
            for (int n = 0; n < names; n++) kit.Text(aboard[n], R0 + 20, 710 + n * 26, .0135f, TextAnchor.LowerLeft, null, false, 600);
            if (aboard.Length > names) kit.Text("and " + (aboard.Length - names) + " more", R0 + 20, 710 + names * 26, .0135f, TextAnchor.LowerLeft, BookPage.Soft);
            if (aboard.Length == 0) kit.Text("nobody yet", R0 + 20, 710, .0135f, TextAnchor.LowerLeft, BookPage.Soft);
            string why = p.Hired ? null : OfficeEntry.OfficeCrew.Refusal(house, p); bool off = p.Hired || why != null;
            kit.Text("Hiring costs nothing", R0, 878, .0145f);
            if (why != null) kit.Text(why, R1, 826, .0135f, TextAnchor.LowerRight, BookPage.Red, false, 620);
            kit.Plate(p.Hired ? "Hired" : "Hire", R0 + 400, 840, R1, 896, off ? BookPage.Off : BookPage.Blue, .019f, off, () => HireCrew(p));
        }
        private void HireCrew(OfficeCrew.Candidate c)
        {
            if (Locked()) return; OfficeUiParts.Click();
            if (OfficeEntry.OfficeCrew.Hire(house, c)) aboard = OfficeEntry.OfficeCrew.Aboard(out salary, out shares);
            Draw();
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }
    }
    internal struct TripKey { internal int Day, Port, Coins; }

    internal static class TraderPages
    {
        internal const int ShipRows = 6, TripRows = 18, ShipsSailed = 6, InfoTab = 0, HistoryTab = 1, ShipTab = 2, TripsTab = 3;
        internal const string NoneYet = "none yet";
        private const float L0 = BookPage.Left, L1 = BookPage.LeftEnd, R0 = BookPage.Right, R1 = BookPage.RightEnd, TermsAt = 452, ValueX = 162, RightLabel = 340, Column = 168, Spacing = 8, TermsSize = .0125f;
        private static readonly string[] Plates = { "Trader info", "Trader history", "Ship", "Trips" };
        private static readonly float[] PlateWide = { 160, 186, 122, 122 };
        private static readonly string[] CostNames = { "Crew wages", "Supplies", "Ship upkeep", "Harbour dues" };
        private const float ButtonsTop = 846, LogBottom = 905, MoodStep = 25, CornerMost = .45f;
        private const int OfficeMoods = 4, LogMoods = Rules.MoodRows;
        private static Color? Tone(double value) => value < 0 ? (Color?)BookPage.Red : null;
        internal static Color PointsTone(string points) => points.Length > 0 && points[0] == '+' ? BookPage.Green : points.Length > 0 && points[0] == '-' ? BookPage.Red : BookPage.Plain;
        internal static Color StageTone(int opinion, bool angry)
        {
            int stage = Rules.StageOf(opinion, angry);
            return stage == Rules.StageAngry ? BookPage.Red : stage == Rules.StageUnsatisfied ? BookPage.Orange : stage >= Rules.StageHappy ? BookPage.Green : BookPage.Plain;
        }
        private static string NameOfId(int id)
        {
            Rules.TraderIdOf(id, out int region, out int origin, out int name);
            return Content.Traders?.Name(region, origin, name)?.Name ?? "A trader";
        }
        internal static double Rate(int coin) { var smooth = MarketEntry.Fx.State?.smooth; return smooth != null && coin >= 0 && coin < smooth.Length ? smooth[coin] : 0; }
        internal static int Home(int i) { var s = World.State?.office; return s?.fleetHouse != null && i >= 0 && i < s.fleetHouse.Length ? OfficeEntry.Office.Coin(s.fleetHouse[i]) : 0; }

        internal static string Gold(double value) => Math.Round(value).ToString("N0") + " gold";
        internal static string Signed(int value) => (value > 0 ? "+" : "") + value.ToString("N0");
        internal static BookRun Entry(BookPage kit, string label, float y, params BookBit[] value)
        {
            kit.Text(label, R0, y, .0135f);
            float room = R1 - R0 - BookUI.Measure(kit.Writing, label, .0135f) * BookPage.Unit - 24;
            return kit.Run(R1 - 2, y, .0146f, TextAnchor.LowerRight, null, room, value);
        }
        internal static void Portrait(BookPage kit, TraderState t, float x0, float y0, float x1, float y1, float w, float size)
        {
            var picture = VisibleTraderEntry.TraderPortraits.Of(t);
            kit.Face(picture, x0, y0, x1, y1, w);
            if (t != null && !picture) kit.Text(Origin(t), (x0 + x1) / 2, (y0 + y1) / 2 + .3f * size * BookPage.Unit, size, TextAnchor.LowerCenter, BookPage.Soft, false, x1 - x0 - 8);
        }
        private static TraderOriginRow OriginRow(TraderState t) { var o = Content.Traders?.Origins; return t != null && o != null && t.origin >= 0 && t.origin < o.Count ? o[t.origin] : null; }
        private static TraderPersonalityRow MoodRow(TraderState t) { var p = Content.Traders?.Personalities; return t != null && p != null && t.personality >= 0 && t.personality < p.Count ? p[t.personality] : null; }
        internal static string Origin(TraderState t) => OriginRow(t)?.Name ?? "";
        internal static string Mood(TraderState t) => MoodRow(t)?.Name ?? "";
        internal static string Name(TraderState t) => FleetTraderEntry.FleetTraders.NameOf(t);
        internal static string Who(TraderState t) => "Level " + t.level + " " + Mood(t) + " " + Origin(t);
        private static bool Woman(TraderState t) => Content.Traders?.Name(t.region, t.origin, t.name)?.Woman == true;
        internal static string Good(TraderState t) { var m = MoodRow(t); return m == null ? "" : Rules.TraderPersonalityText(m.Good, m.Step, t.level, Woman(t)); }
        internal static string Bad(TraderState t) { var m = MoodRow(t); return m == null ? "" : Rules.TraderPersonalityText(m.Bad, m.Step, t.level, Woman(t)); }
        internal static string Seated(TraderState t) { var m = MoodRow(t); return m == null || string.IsNullOrEmpty(m.Council) ? "" : Rules.TraderPersonalityText(m.Council, m.Step, t.level, Woman(t)); }
        internal static string CouncilWords(TraderState t) { string s = Seated(t); return s.Length > 0 ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s; }
        internal static string ShipName(int i) { var s = World.State?.office; return s?.fleetName != null && i >= 0 && i < s.fleetName.Length ? s.fleetName[i] : ""; }
        internal static string Hull(int i) { var s = World.State?.office; return s?.fleetHull != null && i >= 0 && i < s.fleetHull.Length ? LoanEntry.Pledges.Name(s.fleetHull[i]) : ""; }
        internal static void RegionShips(int region, List<int> into)
        {
            into.Clear(); var s = World.State?.office; var l = OfficeEntry.OfficeFleet.Ships;
            for (int i = 0; s?.fleetHouse != null && i < l.Count && i < s.fleetHouse.Length; i++) if (OfficeEntry.Office.Region(s.fleetHouse[i]) == region) into.Add(i);
        }
        internal static int Stamp(int h, int progress)
        {
            unchecked
            {
                var l = OfficeEntry.OfficeFleet.Ships; var s = World.State?.office; h = h * 31 + l.Count;
                for (int i = 0; i < l.Count; i++)
                {
                    var b = l[i]; h = h * 31 + b.destination; h = h * 31 + (OfficeEntry.OfficeFleet.Held(b) ? 1 : 0);
                    var t = FleetTraderEntry.FleetTraders.Of(i); h = h * 31 + (t == null ? -1 : t.origin * 31 + t.name); h = h * 31 + (FleetTraderEntry.FleetTraders.SwapOf(i) == null ? 0 : 1);
                    if (t != null)
                    {
                        h = h * 31 + (int)t.since; h = h * 31 + (int)t.left; h = h * 31 + t.trips; h = h * 31 + t.period; h = h * 31 + t.contracts; h = h * 31 + t.opinion;
                        h = h * 31 + t.level; h = h * 31 + t.experience;
                        h = h * 31 + (t.next ? t.nextKind + 1 : 0); h = h * 31 + (t.terms ? 1 : 0); h = h * 31 + (t.angry ? 1 : 0); h = h * 31 + t.changeWith; h = h * 31 + t.moveTo; h = h * 31 + t.postTo;
                        h = h * 31 + (int)Math.Round(t.debt * 100); h = h * 31 + (int)Math.Round(t.loan * 100); h = h * 31 + (int)Math.Round(t.giftPoints * 10); h = h * 31 + (int)Math.Round(t.fleetBoost * 10);
                        h = h * 31 + Math.Sign(t.giftLeft) * 9 + Math.Sign(t.omenLeft) * 3 + Math.Sign(t.envyBack);
                        if (t.moods != null && t.moods.Length >= Rules.MoodWidth) { h = h * 31 + t.moods[0]; h = h * 31 + t.moods[1]; h = h * 31 + t.moods[2]; }
                        if (t.purse != null) for (int c = 0; c < t.purse.Length; c++) h = h * 31 + t.purse[c];
                    }
                    if (s?.fleetKind != null && i < s.fleetKind.Length) h = h * 31 + s.fleetKind[i];
                    if (s?.fleetTripDay != null && i * OfficeEntry.OfficeFleet.TripLog < s.fleetTripDay.Length) h = h * 31 + s.fleetTripDay[i * OfficeEntry.OfficeFleet.TripLog];
                }
                if (progress >= 0 && progress < l.Count)
                {
                    var b = l[progress]; h = h * 31 + (b.destination >= 0 && b.trip > 0 ? (int)Math.Round(100 * (1 - b.remaining / b.trip)) : (int)Math.Round(b.remaining * .008));
                }
                return h;
            }
        }
        internal static void ShipRow(BookPage kit, int i, float y, float height, bool on, Action pick)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); float face = height - 18;
            kit.Row(L0, y, L1, y + height, on, pick);
            float fx = L0 + 12 + face * .86f; Portrait(kit, t, L0 + 12, y + 9, fx, y + 9 + face, 2f, .0108f);
            float x = fx + 18, line = L1 - 24 - x; string name = ShipName(i), corner = Hull(i) + ", " + (OfficeEntry.OfficeFleet.Assigned(i) ? OfficeEntry.OfficeFleet.KindShort(i) : "no route");
            float wide = BookUI.Measure(kit.Writing, corner, .0122f) * BookPage.Unit;
            if (BookUI.Measure(kit.Writing, name, .0168f) * BookPage.Unit + wide + 16 > line) wide = Math.Min(wide, line * CornerMost);
            kit.Text(name, x, y + 33, .0168f, TextAnchor.LowerLeft, null, false, line - wide - 16);
            kit.Text(corner, L1 - 24, y + 33, .0122f, TextAnchor.LowerRight, null, false, wide);
            kit.Text(t == null ? "No trader" : Name(t) + ", " + Who(t), x, y + 61, .0132f, TextAnchor.LowerLeft, t == null ? BookPage.Red : BookPage.Plain, false, line);
            float mood = 0;
            if (t != null)
            {
                string o = Rules.OfficeOpinion(t.opinion, t.angry); mood = BookUI.Measure(kit.Writing, o, .0132f) * BookPage.Unit + 16;
                kit.Text(o, L1 - 24, y + 86, .0132f, TextAnchor.LowerRight, StageTone(t.opinion, t.angry));
            }
            string where = OfficeEntry.OfficeFleet.Where(i, out bool waits);
            kit.Text(where, x, y + 86, .0118f, TextAnchor.LowerLeft, waits ? BookPage.Red : BookPage.Plain, false, line - mood);
        }
        internal static void Tabs(BookPage kit, int tab, Action<int> pick) => kit.Tabs(R0, Plates, PlateWide, tab, pick);
        internal static TraderState Trader(BookPage kit, int i, bool actions)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i);
            Portrait(kit, t, R0 + 4, 132, R0 + 148, 304, 3f, .016f);
            if (t == null)
            {
                kit.Text("No trader", R0 + 172, 164, .026f);
                kit.Wrap(ShipName(i) + " waits in port until a trader is hired.", R0 + 172, 199, .0155f, R1 - R0 - 172, 27);
                return null;
            }
            kit.Text(Name(t), R0 + 172, 164, .026f); kit.Text(Who(t), R0 + 172, 199, .0155f, TextAnchor.LowerLeft, null, false, 440);
            bool top = t.level >= FleetTraderEntry.FleetTraders.Top(t); int need = Rules.TraderLevelCost(t.level, FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverLevelCost));
            kit.Bar(R0 + 174, 214, R0 + 384, 228, Rules.TraderExperiencePart(t.experience, need, top), BookPage.Gold);
            kit.Text(Rules.TraderExperienceText(t.experience, need, top), R1, 229, .0118f, TextAnchor.LowerRight, null, false, 224);
            kit.Text("Opinion of you", R0 + 172, 266, .0135f);
            kit.Text(Rules.OfficeOpinion(t.opinion, t.angry), R1, 266, .0165f, TextAnchor.LowerRight, StageTone(t.opinion, t.angry), false, 240);
            kit.Mood(R0 + 174, 282, R1 - 2, 298, t.opinion);
            float y = 343;
            var partner = FleetTraderEntry.FleetTraders.Of(OfficeEntry.OfficeFleet.ChangePartner(i));
            string pending = FleetTraderEntry.FleetTraders.SwapOf(i) != null ? FleetTraderEntry.FleetTraders.Pending(i) : partner != null ? Rules.ChangePending(Name(partner)) : t.moveTo != 0 ? Rules.MovePending(t.moveName) : null;
            if (pending != null) { kit.Text(pending, R0, y, .0132f, TextAnchor.LowerLeft, BookPage.Soft, false, 620); y += 27; }
            if (t.postTo > 0) { kit.Text(FleetTraderEntry.FleetTraders.Busy(t), R0, y, .0132f, TextAnchor.LowerLeft, BookPage.Soft, false, 620); y += 27; }
            y = kit.Wrap(FleetTraderEntry.FleetTraders.OriginNow(t), R0, y, .0135f, 620, 27);
            y = kit.Wrap("+ " + Good(t), R0, y, .0135f, 620, 27, BookPage.Green); y = kit.Wrap("- " + Bad(t), R0, y, .0135f, 620, 27, BookPage.Red);
            float line = Terms(kit, i, t, Math.Max(TermsAt, y + 1));
            Moods(kit, t, line, actions ? OfficeMoods : LogMoods, actions ? ButtonsTop - 10 : LogBottom);
            return t;
        }
        private static float Terms(BookPage kit, int i, TraderState t, float o)
        {
            int home = Home(i); double rate = Rate(home), gold = MarketEntry.FxRules.Gold;
            bool sold = OfficeEntry.OfficeFleet.TraderDaily(t, out _, out double part, out double wage, out double cost);
            kit.Ornament(R0, R1, o);
            kit.Text("Contract", R0, o + 48, .0175f);
            kit.Text(Rules.OfficeContractDays(GameState.day, t.period, t.next && t.moveTo == 0, t.angry), R1, o + 48, .0135f, TextAnchor.LowerRight, t.angry ? (Color?)BookPage.Red : null, false, 380);
            float left = R0 + RightLabel - Spacing;
            Pair(kit, "Route", o + 78, R1, null, OfficeEntry.OfficeFleet.KindName(i));
            Pair(kit, "Your share", o + 105, left, null, t.terms ? Rules.PercentText(t.share * 100) + "%" : NoneYet);
            if (sold) Pair(kit, "Trader's share", o + 132, left, Tone(part), Gold(part * gold), "(" + Rules.OfficeCoins(part, rate).ToString("N0"), BookBit.Of(home), ")");
            else Pair(kit, "Trader's share", o + 132, left, null, NoneYet);
            Daily(kit, "Trader's wage", o + 105, sold, wage, rate, home);
            Daily(kit, "Trader's expense", o + 132, sold, cost, rate, home);
            kit.Text("per day, 30 days average", R1, o + 156, .0122f, TextAnchor.LowerRight, BookPage.Soft);
            kit.Line(R0, R1, o + 168);
            return Purse(kit, t, home, rate, o + 197) + 12;
        }
        private static void Moods(BookPage kit, TraderState t, float line, int most, float bottom)
        {
            kit.Line(R0, R1, line); kit.Text("Opinion history", R0, line + 29, .0155f);
            kit.Text(Rules.FleetBoostText(t.fleetBoost), R1, line + 29, .0132f, TextAnchor.LowerRight, BookPage.Green, false, 340);
            var rows = t.moods; float y = line + 58; int shown = 0;
            for (int k = 0; rows != null && k < Rules.MoodRows && shown < most && y <= bottom; k++)
            {
                int at = k * Rules.MoodWidth; if (at + 3 >= rows.Length || rows[at + 1] < 0) continue;
                int kind = rows[at + 1], arg = rows[at + 3]; string v = Rules.OfficePoints(rows[at + 2] / 10.0);
                string text = Rules.OfficeMoodText(kind, arg, Rules.MoodNamesPort(kind) ? OfficeEntry.OfficeFleet.PortName(arg) : "", kind == Rules.MoodEvent ? Rules.EventWords(FleetTraderEntry.FleetTraders.EventOf(arg - 1)) : Rules.MoodNamesTrader(kind) ? NameOfId(arg) : "", rows[at + 2]) +
                    Rules.MoodFadeText(Rules.MoodDaily(rows, k, t.giftLeft, t.omenLeft, t.angry ? 0 : t.envyBack));
                kit.Text(v, R0 + 44, y, .014f, TextAnchor.LowerRight, PointsTone(v), true);
                kit.Text(text, R0 + 62, y, .0132f, TextAnchor.LowerLeft, null, false, R1 - R0 - 62 - 96);
                kit.Text("day " + rows[at], R1, y, .0122f, TextAnchor.LowerRight);
                shown++; y += MoodStep;
            }
            if (shown == 0) kit.Text("nothing yet", R0 + 62, line + 58, .0132f, TextAnchor.LowerLeft, BookPage.Soft);
        }
        private static void Pair(BookPage kit, string label, float y, float end, Color? colour, params BookBit[] value)
        {
            float x = R0 + Math.Max(ValueX, BookUI.Measure(kit.Writing, label, TermsSize) * BookPage.Unit + Spacing);
            kit.Text(label, R0, y, TermsSize); kit.Run(x, y, .0146f, TextAnchor.LowerLeft, colour, end - x, value);
        }
        private static void Daily(BookPage kit, string label, float y, bool has, double value, double rate, int coin)
        {
            kit.Text(label, R0 + RightLabel, y, TermsSize);
            float most = Math.Min(126, R1 - 2 - R0 - RightLabel - BookUI.Measure(kit.Writing, label, TermsSize) * BookPage.Unit - Spacing);
            if (has) kit.Run(R1 - 2, y, .0146f, TextAnchor.LowerRight, null, most, Rules.OfficeCoins(value, rate).ToString("N0"), BookBit.Of(coin));
            else kit.Run(R1 - 2, y, .0146f, TextAnchor.LowerRight, null, most, NoneYet);
        }
        internal static BookBit[] Coins(TraderState t, int home)
        {
            var shown = new int[Math.Max(1, t?.purse?.Length ?? 0)]; int n = Rules.OfficePurse(t?.purse, home, shown);
            var bits = new List<BookBit>();
            for (int k = 0; k < n; k++)
            {
                int c = shown[k]; if (k > 0) bits.Add("");
                bits.Add((t?.purse != null && c < t.purse.Length ? t.purse[c] : 0).ToString("N0")); bits.Add(BookBit.Of(c));
            }
            return bits.ToArray();
        }
        private static float Purse(BookPage kit, TraderState t, int home, double rate, float y)
        {
            kit.Text("Trader's purse", R0, y, .0175f);
            var bits = Coins(t, home);
            int lent = Rules.OfficeCoins(OfficeEntry.OfficeFleet.Borrowed(t), rate); bool beside = bits.Length <= 2;
            kit.Run(R0 + 16, y + 32, .0155f, TextAnchor.LowerLeft, null, lent > 0 && beside ? 170 : R1 - R0 - 16, bits);
            if (lent <= 0) return y + 32;
            float by = beside ? y + 32 : y + 61;
            kit.Text("Borrowed from treasury", beside ? R0 + 190 : R0 + 16, by, .0135f, TextAnchor.LowerLeft, BookPage.Red);
            kit.Run(R1 - 2, by, .0146f, TextAnchor.LowerRight, BookPage.Red, 140, lent.ToString("N0"), BookBit.Of(home));
            return by;
        }
        internal static int History(BookPage kit, int i, int leaf, Action<int> turn) => Record(kit, FleetTraderEntry.FleetTraders.Of(i), i, leaf, turn);
        internal static int Record(BookPage kit, TraderState t, int i, int leaf, Action<int> turn)
        {
            if (t == null)
            {
                kit.Text("No trader", R0, 156, .0235f);
                kit.Wrap(ShipName(i) + " waits in port until a trader is hired.", R0, 199, .0155f, R1 - R0, 27);
                return 0;
            }
            kit.Text(Name(t), R0, 156, .0235f, TextAnchor.LowerLeft, null, false, 280); kit.Text(Who(t), R1, 156, .0145f, TextAnchor.LowerRight, null, false, 320);
            double gold = MarketEntry.FxRules.Gold;
            Entry(kit, "Days in fleet", 193, Math.Max(0, GameState.day - t.joined).ToString("N0") + ", since day " + t.joined);
            Entry(kit, "Contracts signed", 222, t.contracts.ToString("N0"));
            Entry(kit, "Trips made", 251, Rules.OfficeTripsMade(t.trips, t.losses));
            kit.Ornament(R0, R1, 280);
            kit.Text("Profit", R0, 326, .0175f); kit.Text("Before share", R1 - Column, 326, .013f, TextAnchor.LowerRight); kit.Text("Trader's share", R1, 326, .013f, TextAnchor.LowerRight);
            bool sold = OfficeEntry.OfficeFleet.TraderDaily(t, out double profit, out double part, out _, out _);
            Columns(kit, "Daily, 30 days average", 360, sold, Tone(profit), Tone(part), new BookBit[] { Gold(profit * gold) }, new BookBit[] { Gold(part * gold) });
            Marked(kit, "Last trip", 389, t.lastPort, t.lastCoin, t.lastProfit, t.lastPart);
            Marked(kit, "Biggest trip", 418, t.bestPort, t.bestCoin, t.bestProfit, t.bestPart);
            Columns(kit, "Lifetime", 447, t.trips > 0, Tone(t.life), Tone(t.lifePart), new BookBit[] { Gold(t.life * gold) }, new BookBit[] { Gold(t.lifePart * gold) });
            kit.Ornament(R0, R1, 476); kit.Text("Lifetime record", R0, 522, .0175f);
            Entry(kit, "Most visited port", 556, OfficeEntry.OfficeFleet.MostPort(t.ports)); Entry(kit, "Most sold goods", 585, OfficeEntry.OfficeFleet.MostGoods(t.goods));
            Entry(kit, "Most sailed route", 614, OfficeEntry.OfficeFleet.MostRoute(t.routes, t.region)); Entry(kit, "Sailing distance", 643, Rules.OfficeMiles(t.miles));
            kit.Ornament(R0, R1, 672);
            return Sailed(kit, i, t, leaf, turn, 718);
        }
        private static void Columns(BookPage kit, string label, float y, bool has, Color? left, Color? right, BookBit[] before, BookBit[] share)
        {
            kit.Text(label, R0, y, .0135f, TextAnchor.LowerLeft, null, false, R1 - R0 - 2 * Column + 2);
            kit.Run(R1 - Column, y, .0146f, TextAnchor.LowerRight, has ? left : null, Column - 14, has ? before : new BookBit[] { NoneYet });
            kit.Run(R1 - 2, y, .0146f, TextAnchor.LowerRight, has ? right : null, Column - 14, has ? share : new BookBit[] { NoneYet });
        }
        private static void Marked(BookPage kit, string label, float y, int port, int coin, int profit, int part)
        {
            bool has = port > 0; coin = Rules.CoinClamp(coin);
            Columns(kit, has ? label + ", " + OfficeEntry.OfficeFleet.PortName(port - 1) : label, y, has, Tone(profit), Tone(part),
                new BookBit[] { profit.ToString("N0"), BookBit.Of(coin) }, new BookBit[] { part.ToString("N0"), BookBit.Of(coin) });
        }
        private static int Sailed(BookPage kit, int i, TraderState t, int leaf, Action<int> turn, float y)
        {
            var l = OfficeEntry.OfficeFleet.Ships;
            var ids = Rules.ReadTally(t.ships).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).ToList();
            if (ids.Count == 0 && i >= 0 && i < l.Count) ids.Add(new KeyValuePair<int, int>(l[i].id, 0));
            var posts = Rules.ReadTally(t.posts).Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(Rules.CouncilPosts).ToList();
            float end = R1;
            if (posts.Count > 0)
            {
                float mid = (R0 + R1) / 2; end = mid - 16;
                kit.Box(mid - 1, y - 24, mid + 1, y + 38 + (Math.Max(Math.Min(ShipsSailed, ids.Count), posts.Count) - 1) * 28, BookPage.Plain, BookPage.LineDepth);
                kit.Listing("Councilor positions", posts.Select(kv => Rules.CouncilPostName(kv.Key)).ToArray(), posts.Select(kv => Rules.OfficeDays(kv.Value)).ToArray(), mid + 16, R1, y, null);
            }
            int pages = Rules.OfficeBookPages(ids.Count, ShipsSailed); leaf = Mathf.Clamp(leaf, 0, pages - 1);
            int from = leaf * ShipsSailed, n = Math.Max(0, Math.Min(ShipsSailed, ids.Count - from));
            var names = new string[n]; var values = new string[n];
            for (int k = 0; k < n; k++)
            {
                var kv = ids[from + k]; int at = l.FindIndex(b => b != null && b.id == kv.Key);
                names[k] = at >= 0 ? ShipName(at) + ", " + Hull(at) : "A ship no longer in the fleet"; values[k] = Rules.OfficeDays(kv.Value);
            }
            kit.Listing("Ships sailed", names, values, R0, end, y, pages > 1 ? (leaf + 1) + " / " + pages : null, () => turn(-1), () => turn(1));
            if (n == 0) kit.Text(NoneYet, R0, y + 32, .0128f, TextAnchor.LowerLeft, BookPage.Soft);
            return leaf;
        }
        internal static void Income(BookPage kit, int region, float y)
        {
            bool any = OfficeEntry.OfficeRecords.Daily(region, out double shares, out double wages, out _);
            int gold = Rules.OfficeCoins(shares + wages, MarketEntry.FxRules.Gold);
            kit.Text("Fleet's 30 days average daily income: " + (any ? gold.ToString("N0") + " gold" : NoneYet), (L0 + L1) / 2, y, .0142f, TextAnchor.LowerCenter, any ? Tone(gold) : null);
        }
        internal static void Ship(BookPage kit, int i)
        {
            var s = World.State.office; var b = OfficeEntry.OfficeFleet.Ships[i];
            kit.Text(ShipName(i), R0, 156, .0235f, TextAnchor.LowerLeft, null, false, 400); kit.Text(Hull(i) + ", " + b.units + " slots", R1, 156, .0145f, TextAnchor.LowerRight);
            Entry(kit, "Location", 193, OfficeEntry.OfficeFleet.Place(i));
            Entry(kit, "Office", 222, OfficeEntry.Office.Name(s.fleetHouse[i]));
            Entry(kit, "Route", 251, OfficeEntry.OfficeFleet.KindName(i));
            double daily = OfficeEntry.OfficeFleet.DailyProfit(i);
            Entry(kit, "Daily profit, 30 days average", 280, double.IsNaN(daily) ? "none yet" : Gold(daily));
            if (OfficeEntry.OfficeFleet.Trip(i, 0, out _, out int port, out _, out _, out int coin, out _, out int profit))
                Entry(kit, "Last trip", 309, Signed(profit), BookBit.Of(coin), "at " + OfficeEntry.OfficeFleet.PortName(port));
            else Entry(kit, "Last trip", 309, "none yet");
            Entry(kit, "Lifetime profit", 338, Gold(OfficeEntry.OfficeFleet.Gold(s.fleetLife[i])));
            Entry(kit, "Days in fleet", 367, OfficeEntry.OfficeFleet.DaysIn(i) + ", since day " + (s.fleetJoined != null && i < s.fleetJoined.Length ? s.fleetJoined[i] : 0));
            Expense(kit, i, 396);
            kit.Ornament(R0, R1, 590); kit.Text("Lifetime record", R0, 637, .0175f);
            var life = OfficeEntry.OfficeFleet.LifeRows(i);
            Entry(kit, "Most visited port", 669, life[0]); Entry(kit, "Most sold goods", 698, life[1]);
            if (OfficeEntry.OfficeFleet.Best(i, out int best, out int bestCoin, out int bestProfit))
                Entry(kit, "Biggest profit trip", 727, OfficeEntry.OfficeFleet.PortName(best) + ", " + Signed(bestProfit), BookBit.Of(bestCoin));
            else Entry(kit, "Biggest profit trip", 727, NoneYet);
            Entry(kit, "Most sailed route", 756, life[3]); Entry(kit, "Sailing distance", 785, life[4]);
        }
        private static void Expense(BookPage kit, int i, float o)
        {
            kit.Ornament(R0, R1, o);
            const string label = "Current daily expense, 30 days average";
            var parts = new double[OfficeEntry.OfficeFleet.CostParts]; int home = Home(i);
            if (!OfficeEntry.OfficeFleet.Expense(i, parts)) { Entry(kit, label, o + 47, NoneYet); return; }
            var coins = new int[parts.Length]; int sum = Rules.OfficeParts(parts, Rate(home), coins);
            Entry(kit, label, o + 47, sum.ToString("N0"), BookBit.Of(home));
            for (int k = 0; k < coins.Length && k < CostNames.Length; k++) Entry(kit, CostNames[k], o + 76 + k * 29, coins[k].ToString("N0"), BookBit.Of(home));
        }
        internal static int Trips(BookPage kit, int i, int leaf, Action<int> turn, int lit, Action<int> open)
        {
            kit.Text(ShipName(i) + "'s trips", R0, 154, .019f, TextAnchor.LowerLeft, null, false, 620);
            kit.Text("Day", R0, 194, .0118f); kit.Text("Sold at", R0 + 44, 194, .0118f); kit.Text("Main cargo", R0 + 204f, 194, .0118f); kit.Text("Profit", R0 + 478, 194, .0118f, TextAnchor.LowerRight); kit.Text("Your share", R1, 194, .0118f, TextAnchor.LowerRight);
            kit.Line(R0, R1, 202f);
            int count = 0; while (count < OfficeEntry.OfficeFleet.TripLog && OfficeEntry.OfficeFleet.Trip(i, count, out _, out _, out _, out _, out _, out _, out _)) count++;
            int pages = Rules.OfficeBookPages(count, TripRows); leaf = Mathf.Clamp(leaf, 0, pages - 1);
            if (count == 0) kit.Text(OfficeEntry.OfficeFleet.Assigned(i) ? "No trips yet" : "No trips yet: its route is not set", (R0 + R1) / 2, 260, .0138f, TextAnchor.LowerCenter, BookPage.Soft);
            for (int r = 0; r < TripRows; r++)
            {
                if (!OfficeEntry.OfficeFleet.Trip(i, leaf * TripRows + r, out int day, out int port, out int good, out int crates, out int coin, out int coins, out int whole)) break;
                float y = 232 + r * 32;
                kit.Text(day.ToString(), R0, y, .0125f);
                kit.Text(OfficeEntry.OfficeFleet.PortName(port), R0 + 44, y, .0125f, TextAnchor.LowerLeft, null, false, 150);
                kit.Text(good >= 0 ? OfficeEntry.OfficeFleet.GoodName(good) + " x" + crates : "", R0 + 204f, y, .0125f, TextAnchor.LowerLeft, null, false, 190);
                kit.Text(whole.ToString("N0"), R0 + 478, y, .0135f, TextAnchor.LowerRight, whole < 0 ? BookPage.Red : BookPage.Plain, true);
                kit.Run(R1 - 2, y, .0135f, TextAnchor.LowerRight, coins < 0 ? BookPage.Red : BookPage.Plain, 0, coins.ToString("N0"), BookBit.Of(coin));
            }
            if (count > 0)
            {
                kit.Text("Click trip to see trip details", (R0 + R1) / 2, 830, .0128f, TextAnchor.LowerCenter, BookPage.Soft);
                kit.Pager("Page " + (leaf + 1) + " / " + pages, (R0 + R1) / 2, 876, () => turn(-1), () => turn(1));
            }
            for (int r = 0; r < TripRows; r++)
            {
                int n = leaf * TripRows + r; if (n >= count) break;
                float y = 232 + r * 32; var line = kit.Row(R0 - 8, y - 23, R1 + 6, y + 8, n == lit, () => open(n));
                if (n != lit) line.Hide();
            }
            return leaf;
        }
        internal const int CargoRows = 11;
        private const float CargoTop = 244, CargoStep = Rules.TripRowStep, ShareStep = 26, ShareValue = 324, CostLabel = 372, OpinionTop = 236;
        internal static TripKey KeyOf(int i, int r)
        {
            var s = World.State?.office; int at = i * OfficeEntry.OfficeFleet.TripLog + r;
            if (s?.fleetTripDay == null || s.fleetTripPort == null || s.fleetTripCoins == null || at < 0 || at >= s.fleetTripDay.Length || at >= s.fleetTripPort.Length || at >= s.fleetTripCoins.Length) return default;
            return new TripKey { Day = s.fleetTripDay[at], Port = s.fleetTripPort[at], Coins = s.fleetTripCoins[at] };
        }
        internal static bool Follow(int i, TripKey key, ref int trip, ref int lit, ref int leaf)
        {
            var s = World.State?.office; int at = Rules.TripRow(s?.fleetTripDay, s?.fleetTripPort, s?.fleetTripCoins, i * OfficeEntry.OfficeFleet.TripLog, OfficeEntry.OfficeFleet.TripLog, trip, key.Day, key.Port, key.Coins);
            if (at < 0) return false;
            if (at != trip) { trip = lit = at; leaf = at / TripRows; }
            return true;
        }
        internal static int Trip(BookPage kit, int i, int r, int page, Action<int> turn, Action back)
        {
            kit.Plate("Back to trips", R0, 840, R0 + 230, 896, Color.white, .0165f, false, back);
            var s = World.State?.office; var log = s?.fleetTrips != null && i >= 0 && i < s.fleetTrips.Length ? s.fleetTrips[i] : null;
            if (!OfficeEntry.OfficeFleet.Trip(i, r, out int day, out int port, out _, out _, out int shareCoin, out int shareCoins, out int profit)) return 0;
            int n = Rules.TripNumberCount(log, r), from = Rules.TripNumber(log, r, Rules.TripFrom) - 1, soldIn = Rules.TripNumber(log, r, Rules.TripSoldIn) - 1;
            int coin = soldIn >= 0 ? Rules.CoinClamp(soldIn) : shareCoin, hours = Rules.TripNumber(log, r, Rules.TripHours);
            string to = OfficeEntry.OfficeFleet.PortName(port);
            kit.Text(from >= 0 ? OfficeEntry.OfficeFleet.PortName(from) + " to " + to : "Trip to " + to, R0, 152, .0185f, TextAnchor.LowerLeft, null, false, 500);
            kit.Text("Day " + day, R1, 152, .0145f, TextAnchor.LowerRight);
            if (hours >= 0) kit.Text("Passage time: " + Rules.TripDays(hours), R1, 180, .0125f, TextAnchor.LowerRight);
            var e = FleetTraderEntry.FleetTraders.EventOf(Rules.TripNumber(log, r, Rules.TripEvent) - 1); int money = e != null ? Rules.TripNumber(log, r, Rules.TripEventCoins) : 0;
            if (e != null) kit.Run(R0, 180, .0125f, TextAnchor.LowerLeft, e.Good ? BookPage.Green : BookPage.Red, R1 - R0 - 242, Rules.TripEventBits(e.Text, money, coin, Rules.TripNumber(log, r, Rules.TripEventCrates)));
            bool found = e != null && e.Effects[Rules.EventFind] > 0 && money > 0, judged = n > Rules.TripLoad && Judged(log, r);
            int goods = Rules.TripGoods(log, r), rows = goods + (found ? 1 : 0), cargoPages = Rules.OfficeBookPages(rows, CargoRows);
            bool beside = judged && cargoPages > 1 && Rules.TripOpinionFits(rows - (cargoPages - 1) * CargoRows, Parts(log, r));
            int pages = cargoPages + (judged && !beside ? 1 : 0);
            page = Mathf.Clamp(page, 0, pages - 1);
            if (pages > 1) kit.Pager("Page " + (page + 1) + " / " + pages, R1 - 158, 868, () => turn(-1), () => turn(1));
            if (page >= cargoPages) { Opinion(kit, log, r, OpinionTop); return page; }
            bool shared = beside && page == cargoPages - 1;
            float end = Cargo(kit, log, r, goods, page, found ? money : -1, profit, !shared);
            if (shared) { kit.Line(R0, R1, end + 10); Opinion(kit, log, r, end + 50); return page; }
            Shares(kit, log, r, n, e, money, profit, shareCoins, coin, judged);
            return page;
        }
        private static int Parts(byte[] log, int r)
        {
            int parts = 0;
            foreach (int k in Rules.TripOpinionParts) if (Rules.TripNumber(log, r, k) != 0) parts++;
            return parts;
        }
        private static bool Judged(byte[] log, int r)
        {
            foreach (int k in Rules.TripOpinionParts) if (Rules.TripNumber(log, r, k) != 0) return true;
            return Rules.TripNumber(log, r, Rules.TripOpinion) != 0 || Rules.TripNumber(log, r, Rules.TripExperience) != 0;
        }
        private static void CargoRow(BookPage kit, float y, string name, string crates, int sales, int cost, int? profit)
        {
            kit.Text(name, R0, y, .0124f, TextAnchor.LowerLeft, null, false, 225); kit.Text(crates, R0 + 296, y, .0134f, TextAnchor.LowerRight, null, true);
            kit.Text(sales.ToString("N0"), R0 + 404, y, .0134f, TextAnchor.LowerRight, null, true);
            if (cost >= 0) kit.Text(cost.ToString("N0"), R0 + 512, y, .0134f, TextAnchor.LowerRight, null, true);
            if (profit.HasValue) kit.Text(profit.Value.ToString("N0"), R1 - 2, y, .0134f, TextAnchor.LowerRight, profit.Value < 0 ? BookPage.Red : BookPage.Plain, true);
        }
        private static float Cargo(BookPage kit, byte[] log, int r, int goods, int page, int found, int profit, bool sum)
        {
            kit.Text("Cargo", R0, 212, .0122f); kit.Text("Crates", R0 + 296, 212, .0122f, TextAnchor.LowerRight); kit.Text("Sales", R0 + 404, 212, .0122f, TextAnchor.LowerRight);
            kit.Text("Cost", R0 + 512, 212, .0122f, TextAnchor.LowerRight); kit.Text("Profit", R1, 212, .0122f, TextAnchor.LowerRight); kit.Line(R0, R1, 220);
            int crates = 0, sales = 0, cost = 0; bool costs = true; float end = CargoTop - CargoStep;
            for (int g = 0; g < goods; g++)
            {
                if (!Rules.TripGood(log, r, g, out int good, out int c, out int k, out int v)) break;
                crates += c; sales += v; if (k < 0) costs = false; else cost += k;
                int at = g - page * CargoRows;
                if (at >= 0 && at < CargoRows) { end = CargoTop + at * CargoStep; CargoRow(kit, end, OfficeEntry.OfficeFleet.GoodName(good), c.ToString("N0"), v, k, k < 0 ? (int?)null : v - k); }
            }
            if (found >= 0) { sales += found; int at = goods - page * CargoRows; if (at >= 0 && at < CargoRows) { end = CargoTop + at * CargoStep; CargoRow(kit, end, Rules.FoundWords, "", found, -1, found); } }
            if (goods == 0 && found < 0) kit.Text("Its cargo was not kept", (R0 + R1) / 2, 268, .0138f, TextAnchor.LowerCenter, BookPage.Soft);
            if (!sum) return end;
            float last = CargoTop + (CargoRows - 1) * CargoStep; kit.Line(R0, R1, last + 10);
            kit.Text("Sum", R0, last + 35, .0132f); kit.Text(crates.ToString("N0"), R0 + 296, last + 35, .0142f, TextAnchor.LowerRight, null, true);
            kit.Text(sales.ToString("N0"), R0 + 404, last + 35, .0142f, TextAnchor.LowerRight, null, true);
            if (costs) kit.Text(cost.ToString("N0"), R0 + 512, last + 35, .0142f, TextAnchor.LowerRight, null, true);
            kit.Text(profit.ToString("N0"), R1 - 2, last + 35, .0142f, TextAnchor.LowerRight, profit < 0 ? BookPage.Red : BookPage.Plain, true);
            return end;
        }
        private static void ShareRow(BookPage kit, float y, string label, int value, Color? colour, bool signed)
        {
            kit.Text(label, R0, y, .0132f, TextAnchor.LowerLeft, colour, false, 250);
            kit.Text(signed ? Signed(value) : value.ToString("N0"), R0 + ShareValue, y, .0142f, TextAnchor.LowerRight, colour, true);
        }
        private static void Shares(BookPage kit, byte[] log, int r, int n, TraderEventRow e, int money, int profit, int shareCoins, int coin, bool judged)
        {
            float last = CargoTop + (CargoRows - 1) * CargoStep, top = last + 120, y = top;
            kit.Ornament(R0, R1, last + 70);
            bool full = n > Rules.TripCut;
            int cut = full ? Rules.TripNumber(log, r, Rules.TripCut) : Math.Max(0, shareCoins), kept = Rules.TripNumber(log, r, Rules.TripKept), theirs = profit > 0 ? profit - cut : profit;
            int missing = e != null && e.Effects[Rules.EventBooks] > 0 ? money : 0, gift = e != null && e.Effects[Rules.EventGift] > 0 ? money : 0, reward = e != null && e.Effects[Rules.EventReward] > 0 ? money : 0;
            int percent = Rules.TripPercent(cut, profit);
            ShareRow(kit, y, profit > 0 && full ? "Your share, " + percent + "%" : "Your share", cut, null, false); y += ShareStep;
            if (kept > 0) { ShareRow(kit, y, "Kept by trader, " + Rules.TripPercent(kept, cut) + "%", -kept, BookPage.Red, true); y += ShareStep; }
            if (missing > 0) { ShareRow(kit, y, "Missing from the books", -missing, BookPage.Red, true); y += ShareStep; }
            if (gift > 0) { ShareRow(kit, y, "Gift for the office", gift, BookPage.Green, true); y += ShareStep; }
            ShareRow(kit, y, profit > 0 && full ? "Trader's share, " + (100 - percent) + "%" : "Trader's share", theirs, theirs < 0 ? (Color?)BookPage.Red : null, false); y += ShareStep;
            if (n <= Rules.TripDues) { kit.Text("Kept before the trip pages: its costs are not known.", R0, y + 6, .0125f, TextAnchor.LowerLeft, BookPage.Soft, false, 620); return; }
            int wage = Rules.TripNumber(log, r, Rules.TripWage), days = (int)Math.Round(Rules.TripNumber(log, r, Rules.TripWageDays) / 10.0), costs = 0;
            ShareRow(kit, y, days > 0 ? "Trader's wage, " + Rules.OfficeDays(days) : "Trader's wage", wage, null, false); y += ShareStep;
            if (reward > 0) { ShareRow(kit, y, "Reward for castaways", reward, BookPage.Green, true); y += ShareStep; }
            if (n > Rules.TripTypical) ShareRow(kit, y, "Typical profit", Rules.TripNumber(log, r, Rules.TripTypical), BookPage.Soft, false);
            else if (n > Rules.TripPromised) ShareRow(kit, y, "Expected pay", Rules.TripNumber(log, r, Rules.TripPromised), BookPage.Soft, false);
            for (int k = 0; k < CostNames.Length; k++)
            {
                int v = Rules.TripNumber(log, r, Rules.TripCrew + k); costs += v;
                kit.Text(CostNames[k], R0 + CostLabel, top + k * ShareStep, .0132f); kit.Text(v.ToString("N0"), R1 - 2, top + k * ShareStep, .0142f, TextAnchor.LowerRight, null, true);
            }
            int left = Rules.TripLeft(theirs, kept, missing, gift, wage, reward, costs);
            kit.Line(R0, R1, 750); kit.Text("Left for trader", R0, 782, .0155f);
            kit.Text(Signed(left), R1 - 2, 782, .0172f, TextAnchor.LowerRight, left > 0 ? BookPage.Green : left < 0 ? BookPage.Red : BookPage.Plain, true);
            kit.Text("all in", R0 + 226, 782, .0118f, TextAnchor.LowerLeft, BookPage.Soft); kit.Run(R0 + 276, 782, .0118f, TextAnchor.LowerLeft, null, 0, BookBit.Of(coin));
            if (!judged) return;
            int total = Rules.TripNumber(log, r, Rules.TripOpinion);
            kit.Text(Rules.TripOpinionLine(total, Rules.TripNumber(log, r, Rules.TripExperience)), R0, 812, .0125f, TextAnchor.LowerLeft, total > 0 ? BookPage.Green : total < 0 ? BookPage.Red : BookPage.Plain, false, 620);
        }
        private static void Opinion(BookPage kit, byte[] log, int r, float title)
        {
            kit.Text("Trader's opinion", R0, title, .0175f); kit.Line(R0, R1, title + 12);
            int load = Rules.TripNumber(log, r, Rules.TripLoad), days = (int)Math.Round(Rules.TripNumber(log, r, Rules.TripWageDays) / 10.0); float y = title + 46;
            bool split = Rules.TripNumberCount(log, r) > Rules.TripOpinionCosts; var met = FleetTraderEntry.FleetTraders.EventOf(Rules.TripNumber(log, r, Rules.TripEvent) - 1);
            int rich = Rules.TripNumberCount(log, r) > Rules.TripTypical ? Rules.TripRich(Rules.TripNumber(log, r, Rules.TripProfit), Rules.TripNumber(log, r, Rules.TripTypical)) : 0;
            foreach (int k in Rules.TripOpinionParts)
            {
                int v = Rules.TripNumber(log, r, k); if (v == 0) continue;
                string points = Rules.TripPoints(v);
                kit.Text(Rules.TripOpinionName(k, v, load, days, split, met, rich, Rules.TripNumber(log, r, Rules.TripOpinionOmen) != 0), R0 + 20, y, .0138f, TextAnchor.LowerLeft, null, false, 480);
                kit.Text(points, R1 - 20, y, .015f, TextAnchor.LowerRight, PointsTone(points), true); y += Rules.TripPartStep;
            }
            kit.Line(R0, R1, y - 12); string sum = Rules.TripPoints(Rules.TripNumber(log, r, Rules.TripOpinion));
            kit.Text("Sum", R0 + 20, y + 20, .0148f); kit.Text(sum, R1 - 20, y + 20, .0175f, TextAnchor.LowerRight, PointsTone(sum), true);
            int gained = Rules.TripNumber(log, r, Rules.TripExperience); if (gained == 0) return;
            kit.Line(R0, R1, y + 36); kit.Text("Experience", R0 + 20, y + 72, .0148f); kit.Text(Rules.TripGained(gained), R1 - 20, y + 72, .0175f, TextAnchor.LowerRight, null, true);
        }
    }

    public sealed class OfficeLogPage : MonoBehaviour
    {
        internal static OfficeLogPage Instance;
        private const float L0 = BookPage.Left, L1 = BookPage.LeftEnd;
        private readonly List<int> regions = new List<int>(), ships = new List<int>();
        private GameObject page; private BookPage kit;
        private int region = -1, row, tab, leaf, stamp, trip = -1, tripPage, lit; private TripKey tripKey; private float timer;

        internal static bool Fleet => World.Ready && OfficeEntry.OfficeFleet.Ships.Count > 0;
        internal static bool Showing => Instance && Instance.gameObject.activeSelf;
        internal static BookPage Kit => Showing ? Instance.kit : null;
        internal static void Show(MissionListUI log)
        {
            if (!log) return;
            if (!Instance)
            {
                var go = new GameObject("trade office log traders"); go.layer = log.gameObject.layer; go.SetActive(false); go.transform.SetParent(log.transform, false);
                Instance = go.AddComponent<OfficeLogPage>();
            }
            Instance.gameObject.SetActive(true); Instance.timer = .5f; Instance.Draw();
        }
        internal static void Hide() { if (Showing) Instance.Close(); }
        private void Close()
        {
            if (page) Destroy(page);
            if (kit != null) kit = null;
            gameObject.SetActive(false);
        }
        private void Update()
        {
            if (!World.Ready) { Close(); return; }
            if ((timer -= Time.unscaledDeltaTime) > 0) return; timer = .5f;
            if (Stamp() != stamp) Draw();
        }
        private int Stamp() { unchecked { return TraderPages.Stamp(GameState.day * 7919, tab == TraderPages.ShipTab && row < ships.Count ? ships[row] : -1); } }
        private int Count(int r)
        {
            int n = 0; var s = World.State?.office; var l = OfficeEntry.OfficeFleet.Ships;
            for (int i = 0; s?.fleetHouse != null && i < l.Count && i < s.fleetHouse.Length; i++) if (OfficeEntry.Office.Region(s.fleetHouse[i]) == r) n++;
            return n;
        }
        private static int Waiting()
        {
            int n = 0; var l = OfficeEntry.OfficeFleet.Ships;
            for (int i = 0; i < l.Count; i++) if (!FleetTraderEntry.FleetTraders.Has(i)) n++;
            return n;
        }
        private static int Demanding()
        {
            int n = 0; var l = OfficeEntry.OfficeFleet.Ships;
            for (int i = 0; i < l.Count; i++) { var t = FleetTraderEntry.FleetTraders.Of(i); if (t != null && t.angry) n++; }
            return n;
        }
        private void Regions()
        {
            regions.Clear();
            foreach (int h in OfficeEntry.Office.Houses) { int r = OfficeEntry.Office.Region(h); if (r >= 0 && !regions.Contains(r)) regions.Add(r); }
            var s = World.State?.office; var l = OfficeEntry.OfficeFleet.Ships;
            for (int i = 0; s?.fleetHouse != null && i < l.Count && i < s.fleetHouse.Length; i++) { int r = OfficeEntry.Office.Region(s.fleetHouse[i]); if (r >= 0 && !regions.Contains(r)) regions.Add(r); }
            regions.Sort();
        }
        private void Draw()
        {
            OfficeUiParts.Leave(page);
            page = new GameObject("trade office log traders page"); page.layer = gameObject.layer; page.transform.SetParent(transform, false);
            kit = BookPage.Open(page.transform);
            if (kit != null)
                try { DrawPage(); }
                catch (Exception e) { BookLog.Error("drawing the log book's Traders page", e); }
            stamp = Stamp(); OfficeUiParts.LookAgain();
        }
        private void DrawPage()
        {
            Regions(); if (regions.Count == 0) return;
            if (!regions.Contains(region)) { region = regions[0]; foreach (int r in regions) if (Count(r) > 0) { region = r; break; } }
            kit.Title("Your traders", "", L0, L1, 156);
            int n = regions.Count; float w = (L1 - L0 - 10 * (n - 1)) / n;
            for (int k = 0; k < n; k++)
            {
                int r = regions[k], c = Count(r); float x = L0 + k * (w + 10);
                kit.Row(x, 188, x + w, 226, r == region, () => PickRegion(r));
                kit.Text(BookUI.RegionName(r) + ", " + (c == 0 ? "none" : c.ToString()), x + w / 2, 214, .0145f, TextAnchor.LowerCenter, null, false, w - 16);
            }
            string waiting = Rules.OfficeWaiting(Waiting(), Demanding());
            if (waiting.Length > 0) kit.Text(waiting, (L0 + L1) / 2, 900, .0128f, TextAnchor.LowerCenter, BookPage.Red, false, L1 - L0);
            TraderPages.RegionShips(region, ships);
            if (ships.Count == 0) { kit.Text("No ships in " + BookUI.RegionName(region) + "'s fleet", (L0 + L1) / 2, 290, .0145f, TextAnchor.LowerCenter, BookPage.Soft); return; }
            row = Mathf.Clamp(row, 0, ships.Count - 1); int i = ships[row];
            for (int r = 0; r < ships.Count && r < TraderPages.ShipRows; r++) { int m = r; TraderPages.ShipRow(kit, ships[r], 238 + r * 106, 98, r == row, () => PickRow(m)); }
            TraderPages.Tabs(kit, tab, PickTab);
            if (trip >= 0 && !TraderPages.Follow(i, tripKey, ref trip, ref lit, ref leaf)) trip = -1;
            if (tab == TraderPages.InfoTab) TraderPages.Trader(kit, i, false); else if (tab == TraderPages.HistoryTab) leaf = TraderPages.History(kit, i, leaf, Leaf);
            else if (tab == TraderPages.ShipTab) TraderPages.Ship(kit, i); else if (trip >= 0) tripPage = TraderPages.Trip(kit, i, trip, tripPage, TurnTrip, BackToTrips);
            else leaf = TraderPages.Trips(kit, i, leaf, Leaf, lit, OpenTrip);
        }
        private void PickRegion(int r) { OfficeUiParts.Click(); region = r; row = 0; leaf = 0; trip = -1; lit = 0; Draw(); }
        private void PickRow(int n) { OfficeUiParts.Click(); row = n; leaf = 0; trip = -1; lit = 0; Draw(); }
        private void PickTab(int t) { OfficeUiParts.Click(); tab = t; leaf = 0; trip = -1; lit = 0; Draw(); }
        private void OpenTrip(int n) { OfficeUiParts.Click(); trip = lit = n; tripPage = 0; tripKey = row < ships.Count ? TraderPages.KeyOf(ships[row], n) : default; Draw(); }
        private void TurnTrip(int by) { OfficeUiParts.Click(); tripPage += by; Draw(); }
        private void BackToTrips() { OfficeUiParts.Click(); trip = -1; Draw(); }
        private void Leaf(int by) { OfficeUiParts.Click(); leaf += by; Draw(); }
        private void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
