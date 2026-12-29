using System;
using System.Collections.Generic;
using System.Linq;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public const int TraderShown = 3, TraderTopLevel = 10, OfficeDrawnVersion = 2, OfficeTradersVersion = 3, OfficeDealsVersion = 4;
        public static int TraderSeed(int region, int day, int hires) => unchecked((region + 1) * 73856093 ^ (day + 1) * 19349663 ^ (hires + 1) * 83492791);
        public static void TraderShuffle(int[] items, Random random)
        {
            for (int k = items.Length - 1; k > 0; k--) { int j = random.Next(k + 1); int x = items[k]; items[k] = items[j]; items[j] = x; }
        }
        public static int[] TraderOrder(int names, Random random)
        {
            var order = Enumerable.Range(0, names).ToArray();
            TraderShuffle(order, random);
            return order;
        }
        public static int TraderPersonality(int count, int[] refused, Random random)
        {
            var open = Enumerable.Range(0, count).Where(p => refused == null || Array.IndexOf(refused, p) < 0).ToArray();
            return open.Length == 0 ? -1 : open[random.Next(open.Length)];
        }
        public static int TraderNextName(int[] order, int at, int names, int from, Func<int, bool> taken)
        {
            for (int step = 1; step <= names; step++)
            {
                int pos = ((from + step) % names + names) % names;
                if (!taken(order[at + pos])) return pos;
            }
            return -1;
        }
        public static int[] TraderPick(int[] origins, int[] personalities, int shown, Random random)
        {
            var order = Enumerable.Range(0, origins.Length).ToArray();
            TraderShuffle(order, random);
            var picked = new List<int>(); var moods = new List<int>();
            foreach (int k in order)
            {
                if (picked.Count >= shown) break;
                if (moods.Contains(personalities[k])) continue;
                picked.Add(origins[k]); moods.Add(personalities[k]);
            }
            return picked.ToArray();
        }
        public static double TraderOriginValue(float step, float most, float start, int level)
        {
            double value = start + step * (double)level;
            return most > 0 ? Math.Min(most, value) : value;
        }
        public static string TraderNumber(double value, int digits) =>
            Math.Round(value, digits).ToString(digits > 0 ? "0." + new string('#', digits) : "0", System.Globalization.CultureInfo.InvariantCulture);
        public static string TraderOriginText(string text, float[] step, float[] most, float start, int digits, int level, int top, string coin, int label = -1)
        {
            string s = text ?? "";
            for (int k = step.Length - 1; k >= 0; k--)
            {
                string tag = "{" + k + "}"; int at = s.IndexOf(tag, StringComparison.Ordinal); if (at < 0) continue;
                int after = at + tag.Length, unitEnd = after;
                while (unitEnd < s.Length && s[unitEnd] != ' ' && s[unitEnd] != '.') unitEnd++;
                string unit = s.Substring(after, unitEnd - after);
                float cap = most != null && k < most.Length ? most[k] : 0f;
                string now = TraderNumber(TraderOriginValue(step[k], cap, start, level), digits), best = TraderNumber(TraderOriginValue(step[k], cap, start, top), digits);
                string bracket = level >= top || best == now ? "" : " (" + best + unit + " at level " + (label < 0 ? top : label) + ")";
                int end = s.IndexOf('.', after);
                s = end < 0 ? s + bracket : s.Insert(end, bracket);
                s = s.Substring(0, at) + now + s.Substring(after);
            }
            return s.Replace("{coin}", coin ?? "");
        }
        public static string TraderRaisedText(int raise) => "(+" + raise + " from Wise trader)";
        public static string TraderExperienceText(int experience, int need, bool top) => top ? "Max level" : Math.Max(0, experience).ToString("N0") + " / " + Math.Max(0, need).ToString("N0") + " experience";
        public static float TraderExperiencePart(int experience, int need, bool top) => top ? 1f : need > 0 ? (float)Math.Max(0, Math.Min(1, experience / (double)need)) : 0f;
        public static string TraderPersonalityText(string text, float step, int level, bool woman) =>
            (text ?? "").Replace("{0}", TraderNumber(step * (double)Math.Max(0, level - 1), 1)).Replace("{self}", woman ? "herself" : "himself").Replace("{his}", woman ? "her" : "his").Replace("{him}", woman ? "her" : "him");
        public const int LeverSpeed = 0, LeverPortTime = 1, LeverSlots = 2, LeverWeight = 3, LeverCrew = 4, LeverSupplies = 5, LeverUpkeep = 6, LeverDues = 7, LeverBuy = 8, LeverSell = 9,
            LeverShare = 10, LeverGoodEvents = 11, LeverBadEvents = 12, LeverExperience = 13, LeverLevelCost = 14, LeverTripUp = 15, LeverDealDown = 16, LeverTimesCount = 17,
            LeverRep = 17, LeverRepWin = 18, LeverMiles = 19, LeverNoCapacity = 20, LeverRaise = 21, LeverRaiseMost = 22, LeverWant = 23, LeverTripDown = 24, LeverAccept = 25,
            LeverOthers = 26, LeverOthersMost = 27, LeverChatty = 28, LeverChattyMost = 29, LeverJoin = 30, LeverCalm = 31, LeverAnyRoute = 32, LeverSmallSpeed = 33, LeverQuiet = 34,
            LeverFullPorts = 35, LeverByCrate = 36, LeverFixedPrice = 37, LeverKeep = 38, LeverBook = 39, LeverGoldShare = 40, LeverEnvy = 41, LeverNoSeat = 42, LeverSeatTop = 43, LeverSeatUp = 44,
            LeverSeatDown = 45, LeverSeatChat = 46, LeverSeatGift = 47, LeverSeatKeep = 48, LeverSeatChange = 49, LeverSeatOthers = 50, LeverSeatLow = 51, LeverSeatHigh = 52, LeverSeatRough = 53, LeverSeatEnvy = 54,
            LeverSeatSelf = 55, LeverSeatPlus = 56, LeverSeatPay = 57, LeverSeatWise = 58, LeverSmallHold = 59, LeverDealZero = 60, LeverSmallHome = LeverDealZero + 1;
        public static string[] LeverNames => TraderTables.LeverNames;
        public static int LeverIndex(string name) => TraderTables.LeverIndex(name);
        public static bool LeverTimes(int lever) => lever >= 0 && lever < LeverTimesCount;
        public static double LeverDefault(int lever) => LeverTimes(lever) ? 1 : 0;
        public static double LeverForm(char form, double value) => form == '+' ? 1 + value / 100 : form == '-' ? 1 - value / 100 : value;
        internal static double TraderLever(TraderOriginRow o, TraderPersonalityRow p, int level, int lever)
        {
            bool times = LeverTimes(lever); double v = LeverDefault(lever);
            if (o?.Levers != null)
                for (int k = 0; k < o.Levers.Length; k++)
                {
                    if (Array.IndexOf(o.Levers[k], lever) < 0) continue;
                    double n = TraderOriginValue(o.Step[k], k < o.Most.Length ? o.Most[k] : 0f, o.Base, Math.Max(0, level));
                    v = times ? v * Math.Max(0, LeverForm(o.Forms[k], n)) : v + n;
                }
            if (p?.Levers != null && lever >= 0 && lever < p.Levers.Length) v = times ? v * p.Levers[lever] : v + p.Levers[lever];
            return v;
        }
        public const double ExperienceDay = 50, ExperienceDaySmall = 90, ExperienceDayMost = 150, LevelBase = 150, LevelStep = 100;
        public static double TraderExperience(double profit, double cost, double days, bool small, double times) =>
            profit > 0 && cost > 0 && days > 0 ? Math.Min(ExperienceDayMost, (small ? ExperienceDaySmall : ExperienceDay) + 100 * profit / cost) * days * Math.Max(0, times) : 0;
        public const double PayRise = .5, PayLeast = .5, PayMost = 2;
        public static double TraderPayTimes(double cover, double zero) => cover > zero ? Math.Min(PayMost, 1 + PayRise * (cover - zero)) : Math.Max(PayLeast, 1 + (cover - zero));
        public static string TraderPayText(double times, bool learns, bool famed) => learns || famed ? "Trader's " + (learns && famed ? "experience and reputation" : learns ? "experience" : "reputation") + " gain: " + (int)Math.Round(100 * times) + "%." : null;
        public static int TraderLevelCost(int level, double times) => (int)Math.Round((LevelBase + LevelStep * Math.Max(1, level)) * Math.Max(0, times));
        public static int TraderGain(ref int level, ref int experience, double gained, int top, double times)
        {
            int from = level = Math.Max(1, level); double e = Math.Max(0, experience) + Math.Max(0, gained);
            while (level < top) { int need = TraderLevelCost(level, times); if (need <= 0 || e < need) break; e -= need; level++; }
            experience = level >= top ? 0 : (int)Math.Min(int.MaxValue, Math.Floor(e + 1e-9));
            return level - from;
        }
        public static int TraderWorksAt(int level, double raise, double raiseMost) =>
            raise > 0 ? Math.Max(level, Math.Min(level + (int)Math.Round(raise), (int)Math.Round(raiseMost))) : level;
        public static int TraderHold(int amount, double factor) => amount <= 0 ? amount : (int)Math.Min(int.MaxValue, Math.Round(amount * Math.Max(0, factor), MidpointRounding.AwayFromZero));
        public static void RouteDays(double arrivals, double hours, out double port, out double sea)
        {
            port = Math.Max(0, hours) / 24; sea = arrivals > 0 ? Math.Max(0, 1 / arrivals - port) : 0;
        }
        public static double TraderTrips(double port, double sea, double portTimes, double speedTimes)
        {
            double now = Math.Max(0, port) * Math.Max(0, portTimes) + (speedTimes > 0 ? Math.Max(0, sea) / speedTimes : 0);
            return now > 0 ? (Math.Max(0, port) + Math.Max(0, sea)) / now : 1;
        }
        public static double TraderPrices(double sales, double sell, double buy) => sales > 0 ? Math.Max(0, 1 + (sell - 1) * sales - (buy - 1) * (sales - 1)) : 1;
        public static double TraderEstimate(double alone, double gain) => alone > 0 ? alone * Math.Max(0, gain) : alone;
        public const double TraderCrewPerHand = 4, TraderSuppliesPerHand = 2, TraderSupplyRise = .1, TraderUpkeepTimes = 4, TraderDeckPerHand = 25;
        public const int RouteSlotsUnit = 130;
        private static readonly int[] TraderClassHands = { 1, 5, 8 }, TraderClassDues = { 8, 25, 40 };
        private static readonly double[] TraderClassWear = { .092, .842, 4.004 };
        private static int ClassAt(int hullClass) => Math.Max(0, Math.Min(TraderClassHands.Length - 1, hullClass));
        public static int TraderHands(int hands, int hullClass, float length, float beam) =>
            hands > 0 ? hands : ClassAt(hullClass) == 0 ? TraderClassHands[0] : length > 0 && beam > 0 ? Math.Max(1, (int)Math.Round(length * beam / TraderDeckPerHand)) : TraderClassHands[ClassAt(hullClass)];
        public static int TraderDues(int dues, int hullClass) => dues > 0 ? dues : TraderClassDues[ClassAt(hullClass)];
        public static double TraderWear(float wear, int hullClass) => wear > 0 ? wear : TraderClassWear[ClassAt(hullClass)];
        public static double TraderSupplyDays(double sea) => sea <= 0 ? 0 : sea + TraderSupplyRise * sea * sea / 2;
        public static double TraderCrew(int hands, double days) => TraderCrewPerHand * hands * Math.Max(0, days);
        public static double TraderSupplies(int hands, double sea) => TraderSuppliesPerHand * hands * TraderSupplyDays(sea);
        public static double TraderUpkeep(double wear, double days) => TraderUpkeepTimes * wear * Math.Max(0, days);
        public static double TraderRunningDay(int hands, double wear, int dues, double supplyDays, double arrivals) =>
            TraderCrewPerHand * hands + TraderUpkeepTimes * wear + TraderSuppliesPerHand * hands * supplyDays + dues * arrivals;
        public static double TraderRunningDay(int hands, double wear, int dues, double supplyDays, double arrivals, double crew, double supplies, double upkeep, double duesTimes) =>
            TraderCrewPerHand * hands * crew + TraderUpkeepTimes * wear * upkeep + TraderSuppliesPerHand * hands * supplyDays * supplies + dues * arrivals * duesTimes;
        internal static RouteProfitRow RouteRow(RouteProfitRow[] rows, int kind, int region, bool big)
        {
            if (rows != null) foreach (var r in rows) if (r.Kind == kind && (r.Region < 0 || r.Region == region) && (r.Big < 0 || r.Big == (big ? 1 : 0))) return r;
            return null;
        }
        internal static double RouteDivisor(RouteProfitRow r, int small, int medium, double slots, int chronos, int abroad) =>
            r == null ? 1 : (1 + r.Small * Math.Max(0, small) + r.Medium * Math.Max(0, medium) + r.Slots * Math.Max(0, slots) / RouteSlotsUnit + r.Chronos * Math.Max(0, chronos)) / (1 + r.Abroad * Math.Max(0, abroad));
        internal static double RouteProfit(RouteProfitRow r, int small, int medium, double slots, int chronos, int abroad) =>
            r == null ? 0 : r.Alone / RouteDivisor(r, small, medium, slots, chronos, abroad);
        public const int OwnDays = 90;
        public static double RouteOwnAlone(double tableAlone, double ownAlone, double ownDays) =>
            ownDays <= 0 ? tableAlone : (ownAlone + tableAlone * Math.Max(0, OwnDays - ownDays)) / Math.Max(OwnDays, ownDays);
        public static double TraderOldShare(double oldShare, double oldFee, double costsDay, double profitDay) =>
            profitDay > 0 ? Math.Max(0, Math.Min(1, oldShare + (costsDay - oldFee) / profitDay)) : Math.Max(0, Math.Min(1, oldShare));
        public const double TraderPush = .05;
        public static int TraderCoins(double coins) => coins <= 0 || double.IsNaN(coins) ? 0 : (int)Math.Min(int.MaxValue, Math.Round(coins));
        private static void TraderAdd(int[] pool, int coin, int coins) => pool[coin] = (int)Math.Min(int.MaxValue, (long)pool[coin] + Math.Max(0, coins));
        private static int TraderTake(int[] pool, int coin, int need) { int taken = Math.Max(0, Math.Min(pool[coin], need)); pool[coin] -= taken; return taken; }
        private static int TraderLargest(int[] pool, double[] smooth, int not, int tried)
        {
            int best = -1; double most = 0;
            for (int c = 0; c < pool.Length && c < smooth.Length; c++)
            {
                if (c == not || (tried & 1 << c) != 0 || pool[c] <= 0 || !(smooth[c] > 0)) continue;
                double worth = pool[c] / smooth[c]; if (worth > most) { most = worth; best = c; }
            }
            return best;
        }
        public static int TraderExchange(int[] purse, double[] smooth, double[] rates, int coin, int need)
        {
            int got = 0; double k = MarketEntry.FxRules.K * TraderPush;
            for (int tried = 0; got < need;)
            {
                int o = TraderLargest(purse, smooth, coin, tried); if (o < 0) break; tried |= 1 << o;
                var q = MarketEntry.FxRules.Exchange(rates, o, coin, need - got, true, 0, k);
                if (!q.Valid || q.Sold > purse[o]) q = MarketEntry.FxRules.Exchange(rates, o, coin, purse[o], false, 0, k);
                if (!q.Valid) continue;
                purse[o] -= q.Sold; got += q.Received; rates[o] = q.SellRate; rates[coin] = q.BuyRate;
            }
            return got;
        }
        public static int TraderFromTreasury(int[] treasury, double[] smooth, double[] rates, int coin, int need, int[] paid, ref double worth)
        {
            int got = TraderTake(treasury, coin, need); paid[coin] += got; worth += got / smooth[coin];
            for (int tried = 0; got < need;)
            {
                int o = TraderLargest(treasury, smooth, coin, tried); if (o < 0) break; tried |= 1 << o;
                var q = FlatExchange(smooth, rates, o, coin, need - got, true);
                if (!q.Valid || q.Sold > treasury[o]) q = FlatExchange(smooth, rates, o, coin, treasury[o], false);
                if (!q.Valid) continue;
                treasury[o] -= q.Sold; paid[o] += q.Sold; worth += q.Sold / smooth[o]; got += q.Received;
            }
            return got;
        }
        public static int ClerkPay(int[] treasury, double[] smooth, double[] rates, int coin, int due, int[] paid)
        {
            if (due <= 0) return 0;
            double worth = 0; int got = TraderFromTreasury(treasury, smooth, rates, coin, due, paid, ref worth);
            if (got <= due) return got;
            TraderAdd(treasury, coin, got - due); paid[coin] -= got - due;
            return due;
        }
        public static bool TraderPay(int[] purse, int[] treasury, double[] smooth, double[] rates, int coin, int coins, int[] lent, ref double loan)
        {
            int need = coins - TraderTake(purse, coin, coins);
            if (need > 0) { int got = TraderExchange(purse, smooth, rates, coin, need); TraderAdd(purse, coin, got - need); need = Math.Max(0, need - got); }
            if (need > 0) { int got = TraderFromTreasury(treasury, smooth, rates, coin, need, lent, ref loan); TraderAdd(purse, coin, got - need); need = Math.Max(0, need - got); }
            return need <= 0;
        }
        public static int TraderKept(int cut, double keep) => keep > 0 && cut > 0 ? (int)Math.Floor(cut * Math.Min(1, keep) + 1e-9) : 0;
        public static int TraderShareIn(int coins, double times, double from, double to) => times == 1 && from == to ? coins : from > 0 ? TraderCoins(coins / from * times * to) : 0;
        public static double TraderRepGain(double percent, int level, int required, int first) => percent > 0 ? percent / 100 * (level < 1 ? first : required) : 0;
        public static void TraderSettle(int[] purse, int[] treasury, double[] smooth, double[] rates, int sale, int home, double loan, double profit, double share, double wage, double costs,
            ref double debt, ref double arrears, ref int wageOwed, int[] repaid, int[] shared, int[] wages, int[] lent, double keep = 0, double times = 1, int to = -1, double missing = 0, double gift = 0)
        {
            double ss = smooth[sale], hs = smooth[home], ignored = 0;
            int owe = TraderCoins(loan * ss), paid = TraderTake(purse, sale, owe);
            TraderAdd(treasury, sale, paid); repaid[sale] += paid; debt += (owe - paid) / ss;
            if (profit > 0)
            {
                int cut = TraderCut(share, profit, ss), kept = TraderKept(cut, keep), owed = cut - kept - TraderKept(cut - kept, missing), office = to < 0 ? sale : to; paid = TraderTake(purse, sale, owed);
                int gifted = paid < owed ? 0 : TraderTake(purse, sale, TraderKept(cut - kept, gift));
                int put = TraderShareIn(paid + gifted, times, ss, smooth[office]);
                TraderAdd(treasury, office, put); shared[office] += put; debt += (owed - paid) / ss;
            }
            int due = (int)Math.Min(int.MaxValue, (long)TraderCoins(wage * hs) + Math.Max(0, wageOwed));
            int given = TraderFromTreasury(treasury, smooth, rates, home, due, wages, ref ignored);
            TraderAdd(purse, home, given); wageOwed = Math.Max(0, due - given);
            int need = TraderCoins((costs + arrears) * hs); arrears = 0;
            need -= TraderTake(purse, home, need);
            if (need > 0) { int got = TraderExchange(purse, smooth, rates, home, need); TraderAdd(purse, home, got - need); need = Math.Max(0, need - got); }
            if (need > 0)
            {
                double put = 0; int got = TraderFromTreasury(treasury, smooth, rates, home, need, lent, ref put);
                debt += put; TraderAdd(purse, home, got - need); need = Math.Max(0, need - got); arrears = need / hs;
            }
            for (int tried = 0; debt > 1e-9;)
            {
                int c = TraderLargest(purse, smooth, -1, tried); if (c < 0) break; tried |= 1 << c;
                int owed = (int)Math.Min(int.MaxValue, Math.Ceiling(debt * smooth[c] - 1e-9)), pay = TraderTake(purse, c, owed);
                TraderAdd(treasury, c, pay); repaid[c] += pay; debt = pay >= owed ? 0 : Math.Max(0, debt - pay / smooth[c]);
            }
            if (debt < 1e-9) debt = 0;
        }
        public static double TraderBilledDays(double hour, double since, double stopped) => Math.Max(0, (hour - since - Math.Max(0, stopped)) / 24);
        public static int TraderCut(double share, double profit, double rate) => profit > 0 ? (int)Math.Min(int.MaxValue, Math.Floor(share * profit * rate + 1e-9)) : 0;
        public static void TraderSums(TraderState t, int day)
        {
            int n = SumDays;
            if (t.profits != null && t.profits.Length == n && t.parts?.Length == n && t.wages?.Length == n && t.costs?.Length == n) return;
            t.profits = new int[n]; t.parts = new int[n]; t.wages = new int[n]; t.costs = new int[n]; t.sumsFrom = t.sumsDay = day;
        }
        public const int DealPeriod = 30, DealEarlyMost = 15, DealMoneyMost = 5, DealReputation = 6, DealAngryAt = -70, NoPeriod = -1;
        public const double DealLine = -30, DealNeutralCover = 1.8, DealFloorCover = 1, DealRivalFall = 10, DealWageMost = 2;
        public static double DealIncome(double estimate, double share, double wageGold) => (estimate > 0 ? (1 - share) * estimate : estimate) + Math.Max(0, wageGold);
        public static double DealCover(double income, double costs) => costs > 0 ? income / costs : 0;
        public static bool DealAngry(int opinion) => opinion <= DealAngryAt;
        public static int DealEarly(int day, int period, bool angry, bool better) =>
            angry || better || period < 0 || day - period >= DealPeriod ? 0 : -Math.Min(DealEarlyMost, DealPeriod - Math.Max(0, day - period));
        public static double DealMoney(double money, double start) =>
            start <= 0 ? 0 : money <= 0 ? -DealMoneyMost : money >= start ? Math.Min(DealMoneyMost, money / start - 1) : DealMoneyMost * (money / start - 1);
        public static DealScore DealScoreOf(double opinionAfter, double money, double start, int reputation, int early) => new DealScore
        {
            Opinion = opinionAfter, Money = DealMoney(money, start), Reputation = reputation - DealReputation, Early = early
        };
        public static bool DealAccepted(DealScore score, bool better, bool angry) => better && !angry || score.Sum >= DealLine - 1e-9;
        public static double DealStartOf(double cover, double zero) => 100 * (cover - zero);
        private static int Opinion(double value) => (int)Math.Max(-100, Math.Min(100, Math.Floor(value + 1e-9)));
        public static int DealOpinion(bool first, int opinion, double cover, double was, double zero) =>
            first ? Opinion(DealStartOf(cover, zero)) : Opinion(opinion + 100 * (cover - was));
        public static double DealZero(int level, double want, double add = 0) => DealNeutralCover + add + Math.Max(0, want) * Math.Max(0, level - 1);
        public static double DealLevelFall(double want, int gained) => gained > 0 ? 100 * Math.Max(0, want) * gained : 0;
        public static double DealFloorOf(double accept) => accept > 0 ? accept : DealFloorCover;
        public static bool DealFloor(double cover, double accept) => cover >= DealFloorOf(accept) - 1e-9;
        public static double DealGain(double now, double after, int daysLeft) => after > now ? 100 * (after - now) * Math.Max(0, daysLeft) / DealPeriod : 0;
        public static double ChangeWaitCost(double net, double idle, double days) => Math.Max(0, (net - idle) * Math.Max(0, days));
        public static double DealWait(double net, double idle, double costs, double days) => costs > 0 && days > 0 ? Math.Min(0, -100 * (net - idle) / costs * days / DealPeriod) : 0;
        public static double ChangeLoss(double now, double after) => after < now ? 100 * (after - now) : 0;
        public static double ChangeWaitDays(double mine, double other) => Math.Max(0, Math.Max(0, other) - Math.Max(0, mine));
        public static double TraderIdleDay(int hands, double wear, double crew, double upkeep) => TraderCrewPerHand * hands * crew + TraderUpkeepTimes * wear * upkeep;
        public static DealScore ChangeScoreOf(double opinionAfter, double money, double start, int reputation, double wait)
        {
            var s = DealScoreOf(opinionAfter, money, start, reputation, 0); s.Wait = wait;
            return s;
        }
        public static bool ChangeBetter(double now, double after, int daysLeft, double wait) => after > now + 1e-9 && (wait >= 0 || DealGain(now, after, daysLeft) + wait > 0);
        public static bool ChangeAccepted(DealScore score, bool better, bool floor) => !floor && (better || score.Sum >= DealLine - 1e-9);
        public static int ChangeKey(TraderState t) => t == null ? 0 : TraderId(t) + 1;
        public const string ChangeAngry = "an angry trader can't change ships", ChangeNoTrader = "no trader", ChangeNoContract = "no contract yet", ChangeSwapWaits = "a new trader takes over after its sale",
            ChangeWaits = "already changing ships", ChangeDealWaits = "a new contract starts at its next departure";
        public static string ChangeRouteRefused(string name, bool own) => name + (own ? " can't sail its route" : " can't sail this ship's route");
        public static string ChangeAfterSales(string name) => name + " changes ships after both sales";
        public static string ChangeWaiting(string ship) => "waiting for " + ship;
        public const string MoveWaits = "already moving to a stored ship";
        public static string MoveAfterSale(string name, string ship) => name + " moves to " + ship + " after the sale";
        public static double TraderCapped(double given, double add, double most) => most > 0 ? Math.Max(0, Math.Min(add, most - Math.Max(0, given))) : Math.Max(0, add);
        public static double DealShareFor(double cover, double estimate, double costs, double wageGold) =>
            estimate > 0 ? Math.Max(0, Math.Min(1, 1 - (cover * costs - Math.Max(0, wageGold)) / estimate)) : 0;
        public static double DealWage(double carry, double carryDays, double wage, double days) => Math.Max(0, carry) + wage * Math.Max(0, days - Math.Max(0, carryDays));
        public const int OpinionLeaveAt = -100, OpinionWarnAt = -90, OpinionStoppedDay = 5, OpinionAngryDay = 2, OpinionUnpaid = 10, ReplaceHappy = 5, ReplaceLoyal = 15, GiftWindow = 30;
        public const double OpinionRichDay = 4.2, OpinionPoorDay = 2.8, OpinionStepsMost = 2, OpinionCostsDay = 5, OpinionDebtDay = .25, OpinionFadeFloor = 20, OpinionFadeDay = .5, OpinionBackDay = .5, FleetDay = .2, FleetMost = 20, FleetFadeDay = .5, GiftPerDay = 2, GiftMost = 20, GiftFadeDay = 1;
        public const double LoadFull = 80, LoadMost = 30, LoadDay = 2, LoadDealCut = 5, LoadDealCutMost = .75, LoadWageCut = 1.0 / 3, LoadBackDay = 1;
        public const int StageAngry = 0, StageUnsatisfied = 1, StageNeutral = 2, StageHappy = 3, StageLoyal = 4;
        public static int StageOf(int opinion, bool angry) =>
            angry || DealAngry(opinion) ? StageAngry : opinion <= OpinionUnsatisfied ? StageUnsatisfied : opinion < OpinionHappy ? StageNeutral : opinion < OpinionLoyal ? StageHappy : StageLoyal;
        public static double OpinionExact(TraderState t) => t == null ? 0 : t.opinion + t.feel;
        public static void OpinionSet(TraderState t, double exact)
        {
            double x = Math.Round(Math.Max(-100, Math.Min(100, exact)), 9);
            t.opinion = (int)Math.Truncate(x); t.feel = x - t.opinion;
        }
        public static double OpinionAdd(TraderState t, double by)
        {
            double was = OpinionExact(t); OpinionSet(t, was + by);
            return OpinionExact(t) - was;
        }
        public static double OpinionStopped(double exact) => Math.Max(DealAngryAt, exact);
        public static bool OpinionAngered(TraderState t)
        {
            if (t == null || t.angry || OpinionExact(t) > DealAngryAt) return false;
            t.opinion = DealAngryAt; t.feel = 0; t.angry = true; t.fleetBoost = 0;
            return true;
        }
        public static double TripSteps(double profit, double typical)
        {
            if (!(typical > 0)) return 0;
            if (!(profit > 0)) return -OpinionStepsMost;
            double doublings = Math.Log(profit / typical, 2);
            return doublings > 1 ? Math.Min(OpinionStepsMost, doublings - 1) : doublings < -1 ? Math.Max(-OpinionStepsMost, doublings + 1) : 0;
        }
        public static double OpinionLean(double income, double wage) => income > 0 ? 1 - 2 * Math.Max(0, Math.Min(1, wage / income)) : 0;
        public static double OpinionTrip(double steps, double lean, double days) => Math.Max(0, days) * lean * steps * (lean > 0 && steps < 0 ? OpinionPoorDay : OpinionRichDay);
        public static double FleetBoost(double opinion, double held, double days) =>
            opinion >= 0 ? Math.Max(0, Math.Min(FleetMost - held, FleetDay * Math.Max(0, days))) : -Math.Min(Math.Max(0, held), FleetFadeDay * Math.Max(0, days));
        public static double OpinionLift(TraderState t) => t.omenLeft + t.giftLeft - (t.angry ? 0 : t.envyBack);
        public static OpinionSale OpinionAtSale(double opinion, double waiting, double cover, double days, double steps, double lean, double usualCosts, bool inDebt, bool unpaid, bool under = false,
            double fall = 1, double zero = DealNeutralCover, double others = 0, double lift = 0, double extra = 0, bool gained = false, double boost = 0, double rise = 1)
        {
            if (gained && extra > 0) extra = 0;
            var r = new OpinionSale { Waited = waiting, Others = others, Steps = steps };
            double worse = fall > 0 ? fall : 1, pay = OpinionTrip(steps, lean, days), costs = usualCosts > 0 ? -OpinionCostsDay * extra / usualCosts : 0;
            pay *= pay < 0 ? worse : rise;
            costs *= costs < 0 ? worse : rise;
            if (!under || pay + costs < 0) { r.Trip = pay + costs; r.Costs = costs; }
            r.Debt = inDebt ? -OpinionDebtDay * Math.Max(0, days) : 0;
            r.Unpaid = unpaid ? -OpinionUnpaid : 0;
            r.Want = r.Move = r.Waited + r.Others + r.Trip + r.Debt + r.Unpaid;
            double o = Math.Max(-100, Math.Min(100, opinion + r.Move)), held = Math.Max(0, boost), low = Math.Min(100, DealStartOf(cover, zero) + held), high = Math.Max(OpinionFadeFloor + held, low) + lift;
            low += lift;
            r.After = o > high ? Math.Max(high, o - OpinionFadeDay * Math.Max(0, days)) : o < low ? Math.Min(low, o + OpinionBackDay * Math.Max(0, days)) : o;
            return r;
        }
        public static void OpinionRows(OpinionSale r, double total, out double trip, out double debt, out double unpaid)
        {
            double scale = Math.Abs(r.Want) > 1e-12 ? r.Move / r.Want : 0;
            debt = r.Debt * scale; unpaid = r.Unpaid * scale; trip = total - debt - unpaid;
        }
        public static void OpinionRows(OpinionSale r, double total, double company, double talk, out double trip, out double debt, out double unpaid, out double companyRow, out double talkRow)
        {
            double scale = Math.Abs(r.Want) > 1e-12 ? r.Move / r.Want : 0;
            OpinionRows(r, total, out trip, out debt, out unpaid);
            companyRow = company * scale; talkRow = talk * scale; trip -= companyRow + talkRow;
        }
        public static string DealFloorRefused(string name, double accept) => name + " takes no contract under a " + OfficeMargin(accept) + "% margin";
        public static double HoldLoad(int crates, int units, double mass, double weight) =>
            units <= 0 ? 100 : 100 * Math.Max((double)Math.Max(0, crates) / units, weight > 0 ? Math.Max(0, mass) / weight : 0);
        public static double LoadPenalty(double load, double cover, double wageShare, double days, double zero = DealNeutralCover, double held = 0) =>
            !(load < LoadFull) ? 0 : Math.Min(Math.Max(0, LoadMost - Math.Max(0, held)), LoadDay * Math.Max(0, days) * (LoadFull - Math.Max(0, load)) / LoadFull *
                (1 - Math.Min(LoadDealCutMost, Math.Max(0, LoadDealCut * (cover - zero)))) * (1 - LoadWageCut * Math.Max(0, Math.Min(1, wageShare))));
        public static double[] LoadHold(double[] held, double penalty)
        {
            if (!(penalty > 0)) return held;
            double sum = LoadHeld(held) + penalty;
            if (held == null || held.Length != 1) held = new double[1];
            held[0] = sum;
            return held;
        }
        public static double LoadBack(double[] held, int days)
        {
            double back = 0, left = LoadBackDay * Math.Max(0, days);
            if (held == null) return back;
            for (int k = 0; k < held.Length && left > 0; k++)
                if (held[k] > 0) { double b = Math.Min(held[k], left); held[k] -= b; back += b; left -= b; }
            return back;
        }
        public static double LoadHeld(double[] held)
        {
            double sum = 0;
            if (held != null) for (int k = 0; k < held.Length; k++) if (held[k] > 0) sum += held[k];
            return sum;
        }
        public static double OpinionAtMidnight(int days, bool stopped, bool angryInPort) =>
            days <= 0 ? 0 : angryInPort ? -OpinionAngryDay * days : stopped ? -OpinionStoppedDay * days : 0;
        public static int DealDaysLeft(int day, int period) => period < 0 || day - period >= DealPeriod ? 0 : DealPeriod - Math.Max(0, day - period);
        public static double ReplaceLoss(int daysLeft, int leavingStage) =>
            -Math.Min(DealPeriod, Math.Max(0, daysLeft)) - (leavingStage == StageLoyal ? ReplaceLoyal : leavingStage == StageHappy ? ReplaceHappy : 0);
        public static double Severance(double wage, int daysLeft) => Math.Max(0, wage) * Math.Max(0, daysLeft);
        public static double GiftPoints(double gold, double usualCosts) => usualCosts > 0 && gold > 0 ? GiftPerDay * gold / usualCosts : 0;
        public static double GiftLeft(int day, int giftFrom, double given) => giftFrom <= 0 || day - (giftFrom - 1) >= GiftWindow ? GiftMost : Math.Max(0, GiftMost - given);
        public static int GiftCoins(double points, double usualCosts, double rate) =>
            points <= 0 || usualCosts <= 0 || !(rate > 0) ? 0 : (int)Math.Min(int.MaxValue, Math.Ceiling(points * usualCosts / GiftPerDay / Gold() * rate - 1e-9));
        private static double Gold() => MarketEntry.FxRules.Gold;
        public static void GiftSplit(int coins, double rate, double debt, double loan, out int toDebt, out int toLoan, out int toPurse)
        {
            int left = Math.Max(0, coins);
            toDebt = Math.Min(left, Owed(debt, rate)); left -= toDebt;
            toLoan = Math.Min(left, Owed(loan, rate)); left -= toLoan;
            toPurse = left;
        }
        private static int Owed(double value, double rate) => value <= 0 || !(rate > 0) ? 0 : (int)Math.Min(int.MaxValue, Math.Ceiling(value * rate - 1e-9));
        public const int MoodRows = 7, MoodWidth = 4;
        public const int MoodTrip = 0, MoodDebt = 1, MoodUnpaid = 2, MoodGift = 3, MoodReplaced = 4, MoodLetGo = 5, MoodContract = 6, MoodAngry = 7, MoodNoMoney = 8, MoodLoad = 9, MoodLoadBack = 10, MoodCompany = 11, MoodTalk = 12, MoodRival = 13, MoodOmen = 14, MoodOmenFade = 15, MoodChange = 16, MoodEnvy = 17, MoodEnvyBack = 18, MoodCouncil = 19, MoodGiftFade = 20, MoodLevelWant = 21, MoodLowPay = 22, MoodGoodPay = 23, MoodHighCosts = 24, MoodLowCosts = 25, MoodRichTrip = 26, MoodPoorTrip = 27, MoodEvent = 28, MoodEventFade = 29;
        public static int MoodOfTrip(double trip, double costs, double row, double steps)
        {
            if (Math.Abs(trip) < .05 || Math.Sign(row) != Math.Sign(trip)) return MoodTrip;
            return Math.Abs(trip - costs) >= Math.Abs(costs) ? steps > 0 ? MoodRichTrip : MoodPoorTrip : trip > 0 ? MoodLowCosts : MoodHighCosts;
        }
        public const double OmenFadeDay = 1;
        public static double EventFade(double left, double days) => Math.Sign(left) * Math.Min(Math.Abs(left), OmenFadeDay * Math.Max(0, days));
        private static int MoodPool(int kind) => kind == MoodGift ? 1 : kind == MoodEvent || kind == MoodOmen ? 2 : kind == MoodEnvy ? 3 : 0;
        public static double MoodDaily(int[] rows, int k, double gift, double events, double envy)
        {
            int at = k * MoodWidth, pool = MoodPool(rows[at + 1]); if (pool == 0) return 0;
            int side = Math.Sign(pool == 1 ? gift : pool == 2 ? events : -envy); if (side == 0 || Math.Sign(rows[at + 2]) != side) return 0;
            for (int j = 0; j < at; j += MoodWidth) if (MoodPool(rows[j + 1]) == pool && Math.Sign(rows[j + 2]) == side) return 0;
            return -side * (pool == 1 ? GiftFadeDay : pool == 2 ? OmenFadeDay : CouncilEnvyBack);
        }
        internal static string EventWords(TraderEventRow e) => string.IsNullOrEmpty(e?.Name) ? "an event at sea" : char.ToLowerInvariant(e.Name[0]) + e.Name.Substring(1);
        public static int[] MoodPush(int[] rows, int day, int kind, double value, int arg, bool merge)
        {
            int n = MoodRows * MoodWidth;
            if (rows == null || rows.Length != n)
            {
                rows = new int[n];
                for (int k = 1; k < n; k += MoodWidth) rows[k] = -1;
            }
            int tenths = (int)Math.Round(value * 10);
            if (merge && rows[1] == kind) { rows[0] = day; rows[2] += tenths; rows[3] = arg; return rows; }
            Array.Copy(rows, 0, rows, MoodWidth, n - MoodWidth);
            rows[0] = day; rows[1] = kind; rows[2] = tenths; rows[3] = arg;
            return rows;
        }
        public static int MoodCount(int[] rows)
        {
            int c = 0;
            if (rows != null) for (int k = 1; k < rows.Length; k += MoodWidth) if (rows[k] >= 0) c++;
            return c;
        }
        public static int TraderId(TraderState t) => t == null ? -1 : (t.region & 0xFFFF) << 16 | (t.origin & 0xFF) << 8 | t.name & 0xFF;
        public static double DealCoverKept(double estimate, float share, double wageGold, double costs) => costs > 0 ? DealCover(DealIncome(estimate, share, wageGold), costs) : DealNeutralCover;
        public static bool DealPeriodEnded(int period, int from, int to) => period >= 0 && to - period >= DealPeriod && from - period < DealPeriod;
        public static string TraderHe(bool woman) => woman ? "she" : "he";
        public static string TraderHim(bool woman) => woman ? "her" : "him";
        public static string TraderHis(bool woman) => woman ? "her" : "his";
        public static string SwapRefused(bool woman) => "You cannot swap " + TraderHim(woman) + " or else " + TraderHe(woman) + " will take your ship";
        public static string SellRefused(bool woman) => "You cannot sell the ship or else " + TraderHe(woman) + " will take it";
        public static string FleetLost(string trader, string ship, bool original) => original ? trader + " left the trade fleet: " + ship + " is for sale again where it was first sold" : trader + " left the trade fleet and took " + ship;
        public const int EventFaces = 400, EventSupplies = 0, EventOpinion = 1, EventSpeed = 2, EventNews = 3, EventReward = 4, EventRep = 5, EventFind = 6, EventStay = 7, EventHealer = 8,
            EventSoaked = 9, EventSoakedPrice = 10, EventRepair = 11, EventLost = 12, EventWage = 13, EventCrew = 14, EventDemand = 15, EventBooks = 16, EventHoliday = 17, EventGift = 18,
            WhenDebt = 1, WhenUnsatisfied = 2, WhenHappy = 4, WhenLoyal = 8;
        public static int EventBits(int when) { int n = 0; for (int x = when; x != 0; x &= x - 1) n++; return n; }
        public static int EventMoods(bool debt, int stage) =>
            (debt ? WhenDebt : 0) | (stage == StageUnsatisfied ? WhenUnsatisfied : 0) | (stage == StageHappy ? WhenHappy : 0) | (stage == StageLoyal ? WhenLoyal : 0);
        internal static double EventWeight(TraderEventRow e, double good, double bad, int moods)
        {
            int held = e == null ? 0 : e.When == 0 ? 1 : EventBits(e.When & moods);
            return held <= 0 ? 0 : e.Faces * held * Math.Max(0, e.Good ? good : bad);
        }
        internal static int EventAt(List<TraderEventRow> rows, double face, double good, double bad, int moods)
        {
            if (rows == null || !(face >= 0)) return -1;
            double at = 0;
            for (int k = 0; k < rows.Count; k++) { at += EventWeight(rows[k], good, bad, moods); if (face < at) return k; }
            return -1;
        }
        public static double EventFace(int id, int day)
        {
            unchecked
            {
                uint h = (uint)id * 0x9E3779B1u ^ ((uint)day + 0x7F4A7C15u) * 0x85EBCA77u;
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return (h >> 8) * (EventFaces / 16777216.0);
            }
        }
        public static double EventSupplyDays(double sea, double eventSea, double times)
        {
            if (times == 1 || sea <= 0) return TraderSupplyDays(sea);
            double before = TraderSupplyDays(Math.Max(0, Math.Min(sea, eventSea)));
            return before + Math.Max(0, times) * (TraderSupplyDays(sea) - before);
        }
        public static double EventDays(double from, double to, double start, double end) => Math.Max(0, Math.Min(to, end) - Math.Max(from, start)) / 24;
        public static int EventCrates(int crates, double part) => crates <= 0 || !(part > 0) ? 0 : (int)Math.Min(crates, Math.Ceiling(crates * Math.Min(1, part) - 1e-9));
        public static bool EventHit(int k, int crates, int hit)
        {
            if (hit <= 0 || k < 0 || k >= crates) return false;
            if (hit >= crates) return true;
            long j = ((long)k * hit + crates - 1) / crates;
            return j < hit && j * crates / hit == k;
        }
        public const int CouncilPosts = 5, CouncilPrice = 500, CouncilFirePrice = 600, CouncilBanDays = 10, CouncilKeepDays = 30, CouncilLevelsLost = 1, CouncilChatMany = 2, CouncilFireDays = 15;
        public const int OnceGiven = 0, OnceOthers = 1, OnceGift = 2, OnceUnpaid = 3, OnceChange = 4, OnceEnvy = 5, CouncilOnces = 6;
        public const double CouncilSalary = 20, CouncilCut = .01, CouncilGiven = 15, CouncilSwapped = 30, CouncilOthersOut = 10, CouncilAngryOut = 5, CouncilUnpaidDay = 5, CouncilFadeDay = 1, CouncilStepDay = 1, CouncilAngryDay = 2,
            CouncilGiftGold = 20, CouncilExperienceDay = 50, CouncilTreasuryTaken = .5, CouncilCapacityCut = .2, CouncilEnvyBack = 1, CouncilCutExpected = 3, CouncilCutStep = 3, CouncilCutLeast = -9, CouncilCutMost = 20,
            CouncilRepStep = 5, CouncilRepLeast = -30, CouncilRepMost = 20, CouncilFleetDivide = 4, CouncilFleetMost = 25;
        public const int PostChancellor = 0, PostTreasurer = 1, PostSpeaker = 2, PostShipwright = 3, PostWarden = 4;
        public static readonly string[] CouncilPostNames = { "Chancellor of Trade", "Grand Treasurer", "Office Speaker", "Master Shipwright", "Port Warden" };
        private static readonly string[] CouncilRevenges = { ", and you can't sell cargo in {0} for {1}", " and takes half of the treasury of {0}", ", and you lose a reputation level in {0}",
            ", and no shipyard in {0} serves your ship for {1}", ", and every port in {0} loses {2}% of its capacity" };
        private static readonly string[] CouncilFlavors = { "The merchants side with the old Chancellor, {3}.", "{3} quit the Council in anger and took the ledger with {4}.", "{3} quit the Council and {5} slander is everywhere on the street.",
            "Yard workers back Master Shipwright {3} and threaten your ship.", "Dock workers riot with {3}, the angry Port Warden." };
        private static readonly string[] CouncilLosses = { "No selling in {0}, {1}.", "You lost half of the treasury of {0}.", "You lost a reputation level in {0}.", "Cannot enter shipyard, {1}.", "{0}'s port lost {2}% of its capacity." };
        public const string CouncilAngryOnly = "An angry councilor can only be fired";
        public static string CouncilAfterSale(string name, string post) => name + " takes the post of " + post + " after the sale";
        public static string CouncilShipWaits(string name) => name + " takes over a ship after its sale";
        public static string CouncilEffectText(int worksAt, double opinion) =>
            "Effect at " + Math.Round(100.0 * Math.Max(0, worksAt) / TraderTopLevel) + "% by level, " + Math.Round(100 * CouncilFactor(opinion)) + "% by opinion";
        public static double CouncilFireLoss(int leavingStage) => leavingStage == StageAngry ? -CouncilAngryOut : ReplaceLoss(0, leavingStage) - CouncilOthersOut;
        public static string CouncilWouldAnger(IList<string> names) =>
            names == null || names.Count == 0 ? "" : (names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1]) + " would turn Angry";
        public static string CouncilWages(double wage, double cut) => "Total council wage: " + Math.Round(wage).ToString("N0") + " gold, share from trading: " + Math.Round(cut).ToString("N0") + " gold per day";
        public const string CouncilNobody = "Nobody yet: click to give the post";
        public static string CouncilLeaving => "then " + (-CouncilSwapped).ToString("0") + " for leaving the post";
        public static string CouncilPostName(int post) => post >= 0 && post < CouncilPostNames.Length ? CouncilPostNames[post] : "";
        private static string CouncilWords(string[] words, int post, string region) =>
            post >= 0 && post < words.Length ? string.Format(words[post], region, OfficeDays(CouncilBanDays), (int)Math.Round(CouncilCapacityCut * 100)) : "";
        public static string CouncilRevengeText(int post, string region) => "At " + OpinionLeaveAt + " opinion the councilor quits" + CouncilWords(CouncilRevenges, post, region) + ".";
        public static string CouncilRevengeNotice(int post, string name, bool woman, string region, string left)
        {
            if (post < 0 || post >= CouncilFlavors.Length) return "";
            object[] a = { region, left, (int)Math.Round(CouncilCapacityCut * 100), name, TraderHim(woman), TraderHis(woman) };
            return string.Format(CouncilFlavors[post], a) + "\n" + string.Format(CouncilLosses[post], a);
        }
        public static bool CouncilHouse(int house) { var row = Content.House(house); return row != null && row.Port >= 0 && row.Port == Content.Capital(row.Region); }
        public static double CouncilRepPart(int level) => Math.Max(CouncilRepLeast, Math.Min(CouncilRepMost, CouncilRepStep * (level - DealReputation)));
        public static double CouncilTreasuryPart(double days) => days < 10 ? -15 : days < 30 ? 0 : days < 100 ? 10 : 20;
        public static double CouncilFleetPart(double mean, int traders) => traders <= 0 ? 0 : Math.Max(-CouncilFleetMost, Math.Min(CouncilFleetMost, mean / CouncilFleetDivide));
        public static double CouncilCutPart(double gold) => Math.Max(CouncilCutLeast, Math.Min(CouncilCutMost, CouncilCutStep * (gold - CouncilCutExpected)));
        public static double CouncilScaled(double part, double up, double down) => part * (part < 0 ? down : up);
        public static double CouncilSettle(int level, double days, double fleetMean, int traders, double cut, double persons, double up, double down) =>
            CouncilScaled(CouncilRepPart(level), up, down) + CouncilScaled(CouncilTreasuryPart(days), up, down) + CouncilScaled(CouncilFleetPart(fleetMean, traders), up, down) +
            CouncilScaled(CouncilCutPart(cut), up, down) + CouncilScaled(persons, up, down);
        public static double CouncilCalm(double settle, double low, double high) => low == 0 && high == 0 ? settle : Math.Max(low, Math.Min(high, settle));
        public static double CouncilFactor(double opinion) =>
            opinion <= DealAngryAt ? -1 : opinion < -20 ? .8 * (opinion - DealAngryAt) / 50 : opinion <= 20 ? .8 + .2 * (opinion + 20) / 40 : opinion < OpinionLoyal ? 1 : 1 + .2 * (opinion - OpinionLoyal) / (100 - OpinionLoyal);
        public const float StormRange = 44000f, CaulkDay = .88f;
        public static double CouncilStrength(int worksAt, double opinion) => Math.Max(0, worksAt) / (double)TraderTopLevel * CouncilFactor(opinion);
        public const int SeatMerchant = 0, SeatQuartermaster = 1, SeatSteward = 2, SeatNavigator = 3, SeatDockmaster = 4, SeatSmuggler = 5, SeatCarpenter = 6, SeatNavy = 7, SeatEnvoy = 8,
            SeatAlchemist = 9, SeatShaman = 10, SeatExplorer = 11;
        public static readonly string[] SeatKeys = { "merchant", "quartermaster", "steward", "navigator", "dockmaster", "smuggler", "carpenter", "navy", "envoy", "alchemist", "shaman", "explorer" };
        public static readonly double[] CouncilFull = { 5, 5, 10, 50, 50 };
        public const double WardenDevelop = 10;
        private static readonly string[] CouncilMore = { "Your cargo sells for {0}% more", "Your cargo costs {0}% less", "You gain {0}% more reputation", "The ship you sail wears {0}% slower", "Ports grow {0}% faster" };
        private static readonly string[] CouncilLess = { "Your cargo sells for {0}% less", "Your cargo costs {0}% more", "You gain {0}% less reputation", "The ship you sail wears {0}% faster", "Ports grow {0}% slower" };
        public const int SeatDaysLevel = 5;
        public static int SeatDays(int days, double percent, int worksAt) =>
            days < 0 || !(percent > 0) ? days : Math.Max((int)Math.Round(days * (1 + percent / 100)), worksAt >= SeatDaysLevel ? days + 1 : days);
        public static double CouncilBoon(double step, double most, int worksAt, double opinion)
        {
            double f = CouncilFactor(opinion); if (!(f > 0)) return 0;
            double v = step * Math.Max(0, worksAt) * f;
            return most > 0 ? Math.Min(most, v) : v;
        }
        public static string CouncilNumber(double value) => TraderNumber(value, Math.Abs(value) < 9.95 ? 1 : 0);
        public static string CouncilBonusLine(int post, double strength) =>
            post < 0 || post >= CouncilFull.Length ? "" : string.Format((strength < 0 ? CouncilLess : CouncilMore)[post], CouncilNumber(Math.Abs(strength) * CouncilFull[post]));
        public static string CouncilNote(int post, double strength) { string s = CouncilBonusLine(post, strength); return s.Length == 0 ? "" : "Council: " + char.ToLowerInvariant(s[0]) + s.Substring(1); }
        public static string CouncilBonusText(int post, double strength, double best, int top, string region)
        {
            string s = CouncilBonusLine(post, strength); if (s.Length == 0) return "";
            string now = CouncilNumber(Math.Abs(strength) * CouncilFull[post]), more = CouncilNumber(Math.Abs(best) * CouncilFull[post]);
            return (strength < 0 ? "- " : "+ ") + s + " in " + region + (strength < 0 || now == more ? "" : " (" + more + "% at level " + top + ")");
        }
        private static string WardenCosts(double strength) => "development costs " + CouncilNumber(Math.Abs(strength) * WardenDevelop) + (strength < 0 ? "% more" : "% less");
        public static string CouncilPostLine(int post, double strength) => CouncilBonusLine(post, strength) + (post == PostWarden ? ", " + WardenCosts(strength) : "");
        public static string WardenDevelopText(double strength, double best, int top, string region)
        {
            string now = CouncilNumber(Math.Abs(strength) * WardenDevelop), more = CouncilNumber(Math.Abs(best) * WardenDevelop);
            return (strength < 0 ? "- Port " : "+ Port ") + WardenCosts(strength) + (strength < 0 || now == more ? " in " + region : " (" + more + "% at level " + top + ")");
        }
        public static string CouncilChoiceText(int post, double strength, double best, int top, string region)
        {
            if (post != PostWarden) return CouncilBonusText(post, strength, best, top, region);
            string now = CouncilNumber(Math.Abs(strength) * CouncilFull[post]), more = CouncilNumber(Math.Abs(best) * CouncilFull[post]);
            return (strength < 0 ? "- " : "+ ") + CouncilPostLine(post, strength) + " in " + region +
                (strength < 0 || now == more ? "" : " (" + more + "% and " + CouncilNumber(Math.Abs(best) * WardenDevelop) + "% at level " + top + ")");
        }
        public static string WardenPrice(double strength) =>
            strength == 0 ? "" : (strength < 0 ? "Angry Port Warden: " : "Port Warden: ") + CouncilNumber(Math.Abs(strength) * WardenDevelop) + (strength < 0 ? "% more expensive" : "% cheaper");
        private static string CouncilSays(string council, double amount, string coin) => (council ?? "").TrimEnd('.').Replace("{0}", CouncilNumber(amount)).Replace("{coin}", coin ?? "");
        public static string CouncilBoonText(string council, string origin, double amount, bool angry, string coin) =>
            angry ? "- No " + origin + " effect while angry" : "+ " + CouncilSays(council, amount, coin) + " (" + origin + ")";
        public static string CouncilBoonAs(string council, double amount, double best, int top, string coin, string beside)
        {
            string now = CouncilNumber(amount), more = CouncilNumber(best), unit = (council ?? "").Contains("{0}%") ? "%" : "";
            return "+ " + CouncilSays(council, amount, coin) + (now == more ? "" : " (" + more + unit + " at level " + top + ")") + (string.IsNullOrEmpty(beside) ? "" : ", beside another " + beside) + ".";
        }
        private static readonly string[] CouncilRanks = { "", "2nd ", "3rd ", "4th ", "5th " };
        public static double CouncilShare(int rank) => Math.Pow(.5, Math.Max(0, rank));
        public static string CouncilRank(string origin, int rank) =>
            rank <= 0 ? origin : CouncilRanks[Math.Min(rank, CouncilRanks.Length - 1)] + origin + ", " + Math.Round(CouncilShare(rank) * 100, MidpointRounding.AwayFromZero).ToString("0") + "%";
        public static string CouncilWhole(string origin) => "Another " + origin + " already gives the whole effect here";
        public const string CouncilReverses = "Councilor bonus reverses.";
        public static double CouncilFade(double once, double days) => once > 0 ? Math.Max(0, once - CouncilFadeDay * days) : Math.Min(0, once + CouncilFadeDay * days);
        public static double CouncilOnceDay(double once, int kind, bool unpaid) => kind == OnceUnpaid && unpaid ? once - CouncilUnpaidDay : CouncilFade(once, 1);
        public static double CouncilMove(double opinion, double settle, double onceWas, double onceNow, double unpaid, double low, double high, ref bool angry)
        {
            double o;
            if (angry)
            {
                double target = settle + onceNow;
                o = target <= DealAngryAt ? opinion - CouncilAngryDay : Math.Min(target, opinion + CouncilStepDay);
                if (o > DealAngryAt) angry = false;
            }
            else
            {
                double calm = opinion - onceWas;
                calm = calm < settle ? Math.Min(settle, calm + CouncilStepDay) : Math.Max(settle, calm - CouncilStepDay);
                o = calm + onceNow;
                if (low != 0 || high != 0) o = Math.Max(low, Math.Min(high, o - unpaid)) + unpaid;
                if (o <= DealAngryAt) { angry = true; o = DealAngryAt; }
            }
            return Math.Max(-100, Math.Min(100, o));
        }
        public static double CouncilJolt(double opinion, double by, double low, double high, double unpaid, ref bool angry)
        {
            double o = Math.Max(-100, Math.Min(100, opinion + by));
            if (low != 0 || high != 0) o = Math.Max(low, Math.Min(high, o - unpaid)) + unpaid;
            if (!angry && o <= DealAngryAt) { angry = true; o = DealAngryAt; }
            return o;
        }
        public static int CouncilCoins(double gold, double rate) => gold > 0 && rate > 0 ? TraderCoins(gold / Gold() * rate) : 0;
        public static int CouncilCuts(int members, double profit, double rate, int paid, int[] each)
        {
            if (each != null) Array.Clear(each, 0, each.Length);
            if (members <= 0 || each == null || !(profit > 0) || !(rate > 0) || paid <= 0) return 0;
            int one = TraderCoins(CouncilCut * profit * rate), n = Math.Min(members, each.Length);
            int total = (int)Math.Min((long)one * n, paid);
            for (int k = 0; k < n; k++) each[k] = total / n + (k < total % n ? 1 : 0);
            return total;
        }
        public static double CouncilCutValue(double profit, double paid, int members) => profit > 0 ? Math.Max(0, Math.Min(CouncilCut * profit, members > 0 ? paid / members : paid)) : 0;
        public static double CouncilGiftPoints(double gold) => gold > 0 ? GiftPerDay * gold / CouncilGiftGold : 0;
        public static int CouncilGiftCoins(double points, double rate) => points <= 0 || !(rate > 0) ? 0 : (int)Math.Min(int.MaxValue, Math.Ceiling(points * CouncilGiftGold / GiftPerDay / Gold() * rate - 1e-9));
        public static int CouncilTaken(int coins) => coins > 0 ? (int)Math.Floor(coins * CouncilTreasuryTaken) : 0;
        public static float CouncilCapacityBonus(float cap, float baseCap) => Math.Max(0f, (float)(1 - CouncilCapacityCut) * cap - baseCap);
        public static int CouncilLevelAfter(int level) => Math.Max(0, level - CouncilLevelsLost);
        public static bool CouncilBanned(int until, int day) => until > day;
        public static string CouncilBanText(int until, int day) => until > day ? OfficeDays(until - day) + " left" : "";
        public static double CouncilDays(double treasuryGold, double salariesGold) => salariesGold > 0 ? Math.Max(0, treasuryGold) / salariesGold : 0;
    }

    public struct OpinionSale
    {
        public double Trip, Costs, Debt, Unpaid, Waited, Others, Want, Move, After, Steps;
    }

    public struct DealScore
    {
        public double Opinion, Money, Reputation, Early, Wait;
        public double Sum => Opinion + Money + Reputation + Early + Wait;
    }

    public sealed class ChangeSide
    {
        public int Ship = -1, DaysNow = Rules.NoPeriod, DaysAfter = Rules.NoPeriod;
        public double EstimateNow, EstimateAfter, IncomeNow, IncomeAfter, CostsNow, CostsAfter, CoverNow, CoverAfter, Idle, WaitDays, WaitCost, Start, Purse, Accept, OpinionNow, OpinionAfter, Loss;
        public bool Better, Floor, Accepted;
        public DealScore Score;
    }

    public sealed class ChangeOffer
    {
        public ChangeSide A, B;
        public string Refusal;
        public bool Accepted => Refusal == null && A != null && B != null && A.Accepted && B.Accepted;
    }

    public sealed class DealOffer
    {
        public int Kind, Opinion, DaysLeft = Rules.NoPeriod;
        public float Share;
        public double Wage, Estimate, Costs, Income, Cover, Present = double.NaN, Rivals, Start, Purse, Keep, Accept, Zero = Rules.DealNeutralCover;
        public bool Hired, First, Angry, Better, Accepted, Floor;
        public DealScore Score;
        public string Refusal;
        public double OfficeDay => (Estimate > 0 ? Share * (1 - Math.Max(0, Math.Min(1, Keep))) * Estimate : 0) - Wage;
        public double WageCover => Costs > 0 ? Wage / Costs : 0;
    }

    internal static class FleetTraderEntry
    {
        internal static class FleetTraders
        {
            internal static bool Has(int i) => global::EconomyOverhaul.FleetTraders.Has(i);
            internal static string Pending(int i) => global::EconomyOverhaul.FleetTraders.Pending(i);
            internal static int[] Shown(int region) => global::EconomyOverhaul.FleetTraders.Shown(region);
            internal static string NameOf(int region, int origin) => global::EconomyOverhaul.FleetTraders.NameOf(region, origin);
            internal static string Sign(int i, int origin, int kind, float share, double wage, int post = -1) => global::EconomyOverhaul.FleetTraders.Sign(i, origin, kind, share, wage, post);
            internal static void Contracted(int i, TraderState t, DealOffer offer, int kind) => global::EconomyOverhaul.FleetTraders.Contracted(i, t, offer, kind);
            internal static void TakeOver(int i, double hour) => global::EconomyOverhaul.FleetTraders.TakeOver(i, hour);
            internal static TraderState Of(int i) => global::EconomyOverhaul.FleetTraders.Of(i);
            internal static TraderState SwapOf(int i) => global::EconomyOverhaul.FleetTraders.SwapOf(i);
            internal static TraderState Preview(int region, int origin) => global::EconomyOverhaul.FleetTraders.Preview(region, origin);
            internal static string Busy(TraderState t) => global::EconomyOverhaul.FleetTraders.Busy(t);
            internal static string NameOf(TraderState t) => global::EconomyOverhaul.FleetTraders.NameOf(t);
            internal static string OriginText(TraderState t) => global::EconomyOverhaul.FleetTraders.OriginText(t);
            internal static string OriginCouncil(TraderState t) => global::EconomyOverhaul.FleetTraders.OriginCouncil(t);
            internal static string OriginNow(TraderState t) => global::EconomyOverhaul.FleetTraders.OriginNow(t);
            internal static int Top(TraderState t) => global::EconomyOverhaul.FleetTraders.Top(t);
            internal static bool Woman(TraderState t) => global::EconomyOverhaul.FleetTraders.Woman(t);
            internal static double Lever(TraderState t, int lever) => global::EconomyOverhaul.FleetTraders.Lever(t, lever);
            internal static double Sure(TraderState t, int lever) => global::EconomyOverhaul.FleetTraders.Sure(t, lever);
            internal static int Gain(int i, TraderState t, double experience) => global::EconomyOverhaul.FleetTraders.Gain(i, t, experience);
            internal static int Throw(TraderState t, int id, int day) => global::EconomyOverhaul.FleetTraders.Throw(t, id, day);
            internal static TraderEventRow EventOf(int k) => global::EconomyOverhaul.FleetTraders.EventOf(k);
            internal static TraderEventRow EventOf(TraderState t) => global::EconomyOverhaul.FleetTraders.EventOf(t);
        }
        internal static class CouncilSea
        {
            internal static float Wear() => global::EconomyOverhaul.CouncilSea.Wear();
        }
        internal static class Council
        {
            internal static void PayOwed(int region) => global::EconomyOverhaul.Council.PayOwed(region);
            internal static void Bankruptcy(int region) => global::EconomyOverhaul.Council.Bankruptcy(region);
            internal static void Share(int region, int house, int coin, double profit, int paid) => global::EconomyOverhaul.Council.Share(region, house, coin, profit, paid);
            internal static void ShipGone(int ship) => global::EconomyOverhaul.Council.ShipGone(ship);
            internal static double Bonus(int region, int post) => global::EconomyOverhaul.Council.Bonus(region, post);
            internal static float Grown(int region) => global::EconomyOverhaul.Council.Grown(region);
            internal static int MoreDays(int region, int days) => global::EconomyOverhaul.Council.MoreDays(region, days);
            internal static double Boon(int region, int origin) => global::EconomyOverhaul.Council.Boon(region, origin);
            internal static bool SaleBanned(int region) => global::EconomyOverhaul.Council.SaleBanned(region);
            internal static string SaleBan(int region) => global::EconomyOverhaul.Council.SaleBan(region);
            internal static TraderState Member(int region, int post) => global::EconomyOverhaul.Council.Member(region, post);
            internal static bool Bought(int region) => global::EconomyOverhaul.Council.Bought(region);
            internal static double WageGold(int region) => global::EconomyOverhaul.Council.WageGold(region);
            internal static double SharesGold(int region) => global::EconomyOverhaul.Council.SharesGold(region);
            internal static double SalaryGold(TraderState t) => global::EconomyOverhaul.Council.SalaryGold(t);
            internal static int WorksIn(int region, int post, TraderState t) => global::EconomyOverhaul.Council.WorksIn(region, post, t);
            internal static double Settles(int region, int post, List<KeyValuePair<string, double>> parts) => global::EconomyOverhaul.Council.Settles(region, post, parts);
            internal static int Reserved(int region, int post) => global::EconomyOverhaul.Council.Reserved(region, post);
            internal static double Joining(TraderState t) => global::EconomyOverhaul.Council.Joining(t);
            internal static string BonusText(int region, int post, TraderState t, double opinion) => global::EconomyOverhaul.Council.BonusText(region, post, t, opinion);
            internal static string ChoiceText(int region, int post, TraderState t, double opinion) => global::EconomyOverhaul.Council.ChoiceText(region, post, t, opinion);
            internal static string DevelopText(int region, TraderState t, double opinion) => global::EconomyOverhaul.Council.DevelopText(region, t, opinion);
            internal static string BonusLine(int region, int post) => global::EconomyOverhaul.Council.BonusLine(region, post);
            internal static string BoonText(int region, int post, out bool counts) => global::EconomyOverhaul.Council.BoonText(region, post, out counts);
            internal static string BoonAs(int region, int post, TraderState t, double opinion, out bool counts) => global::EconomyOverhaul.Council.BoonAs(region, post, t, opinion, out counts);
            internal static double GiftOpinion(int region, int post, int coin, int coins) => global::EconomyOverhaul.Council.GiftOpinion(region, post, coin, coins);
            internal static int GiftMost(int region, int post, int coin) => global::EconomyOverhaul.Council.GiftMost(region, post, coin);
            internal static string Give(int region, int post, int coin, int coins) => global::EconomyOverhaul.Council.Give(region, post, coin, coins);
            internal static string GiveRefusal(int region, int post, int i) => global::EconomyOverhaul.Council.GiveRefusal(region, post, i);
            internal static string SwapRefusal(int region, int post, int ship) => global::EconomyOverhaul.Council.SwapRefusal(region, post, ship);
            internal static DealOffer Offer(int region, int post, int ship, int kind, float share, double wage) => global::EconomyOverhaul.Council.Offer(region, post, ship, kind, share, wage);
            internal static string Swap(int region, int post, int ship, int kind, float share, double wage, double hour) => global::EconomyOverhaul.Council.Swap(region, post, ship, kind, share, wage, hour);
            internal static string Move(int region, int from, int to) => global::EconomyOverhaul.Council.Move(region, from, to);
            internal static string FireRefusal(int region, int post) => global::EconomyOverhaul.Council.FireRefusal(region, post);
            internal static string Fire(int region, int post) => global::EconomyOverhaul.Council.Fire(region, post);
            internal static int FireCoins(int region, int post) => global::EconomyOverhaul.Council.FireCoins(region, post);
            internal static List<string> WouldAnger(int region, int post, double others) => global::EconomyOverhaul.Council.WouldAnger(region, post, others);
            internal static int Stamp(int h, int region) => global::EconomyOverhaul.Council.Stamp(h, region);
        }
    }

    [Serializable] public sealed class TraderState
    {
        public int region, origin, name, personality, level, experience, opinion, joined;
        [System.Runtime.Serialization.OptionalField] public int[] purse;
        [System.Runtime.Serialization.OptionalField] public double debt, arrears, loan, wage, since, left, stoppedAt, stoppedHours;
        [System.Runtime.Serialization.OptionalField] public float share;
        [System.Runtime.Serialization.OptionalField] public int wageOwed;
        [System.Runtime.Serialization.OptionalField] public bool terms, stopped;
        [System.Runtime.Serialization.OptionalField] public int trips, losses, miles, sumsFrom, sumsDay;
        [System.Runtime.Serialization.OptionalField] public int[] profits, parts, wages, costs;
        [System.Runtime.Serialization.OptionalField] public double life, lifePart;
        [System.Runtime.Serialization.OptionalField] public int lastPort, lastCoin, lastProfit, lastPart, lastValue, bestPort, bestCoin, bestProfit, bestPart, bestValue;
        [System.Runtime.Serialization.OptionalField] public string ports, goods, routes, ships;
        [System.Runtime.Serialization.OptionalField] public int period = Rules.NoPeriod;
        [System.Runtime.Serialization.OptionalField] public int contracts, nextKind;
        [System.Runtime.Serialization.OptionalField] public double dealEstimate, dealCosts, divisor, carry, carryDays, nextWage, nextEstimate, nextCosts;
        [System.Runtime.Serialization.OptionalField] public float nextShare;
        [System.Runtime.Serialization.OptionalField] public bool next;
        [System.Runtime.Serialization.OptionalField] public double feel, waiting, giftPoints, giftLeft;
        [System.Runtime.Serialization.OptionalField] public bool angry, warned;
        [System.Runtime.Serialization.OptionalField] public int giftFrom;
        [System.Runtime.Serialization.OptionalField] public int[] moods;
        [System.Runtime.Serialization.OptionalField] public double[] loads;
        [System.Runtime.Serialization.OptionalField] public bool loadBack;
        [System.Runtime.Serialization.OptionalField] public double companyGiven, companyOwed, talkGiven, talkOwed;
        [System.Runtime.Serialization.OptionalField] public double angryHours;
        [System.Runtime.Serialization.OptionalField] public bool stopAngry;
        [System.Runtime.Serialization.OptionalField] public int tripEvent, eventDay;
        [System.Runtime.Serialization.OptionalField] public double eventHour, holidayFrom, holidayTo, omenLeft, eventLift, fleetBoost;
        [System.Runtime.Serialization.OptionalField] public bool news;
        [System.Runtime.Serialization.OptionalField] public int changeWith;
        [System.Runtime.Serialization.OptionalField] public int moveTo, moveHull;
        [System.Runtime.Serialization.OptionalField] public bool moveKept;
        [System.Runtime.Serialization.OptionalField] public string moveName, moveRig;
        [System.Runtime.Serialization.OptionalField] public int postTo, shipTo;
        [System.Runtime.Serialization.OptionalField] public string posts;
        [System.Runtime.Serialization.OptionalField] public double envyBack, shipMove;
        [System.Runtime.Serialization.OptionalField] public int look;
    }

    [Serializable] public sealed class TraderPoolState
    {
        public int region, hires;
        public int[] order, waiting, personality, last;
        [System.Runtime.Serialization.OptionalField] public int[] look;
    }

    [Serializable] public sealed class CouncilState
    {
        public int region, night, changed, sumDay, saleBan, yardBan;
        [System.Runtime.Serialization.OptionalField] public string saleBy, yardBy;
        public TraderState[] members;
        public double[] once;
        public int[] owed, since, sums, cuts;
    }

    internal static class FleetTraders
    {
        internal static Random Dice = new Random();
        internal static int EventForced;
        private static TraderTables Tables => Content.Traders;
        internal static TraderState Of(int i) { var s = World.State?.office; return s?.fleetTrader != null && i >= 0 && i < s.fleetTrader.Length ? s.fleetTrader[i] : null; }
        internal static TraderState SwapOf(int i) { var s = World.State?.office; return s?.fleetSwap != null && i >= 0 && i < s.fleetSwap.Length ? s.fleetSwap[i] : null; }
        internal static bool Has(int i) => Of(i) != null;
        private static void Size(OfficeState s, int n)
        {
            if (s.fleetTrader == null) s.fleetTrader = new TraderState[n]; else if (s.fleetTrader.Length < n) Array.Resize(ref s.fleetTrader, n);
            if (s.fleetSwap == null) s.fleetSwap = new TraderState[n]; else if (s.fleetSwap.Length < n) Array.Resize(ref s.fleetSwap, n);
        }
        private static int[] Grown(int[] a, int n, int fill)
        {
            if (a != null && a.Length >= n) return a;
            var r = new int[n]; int had = a == null ? 0 : a.Length;
            if (a != null) Array.Copy(a, r, had);
            for (int k = had; k < n; k++) r[k] = fill;
            return r;
        }
        private static bool Same(TraderState t, int region, int origin, int name) => t != null && t.region == region && t.origin == origin && t.name == name;
        internal static bool Taken(OfficeState s, int region, int origin, int name)
        {
            int n = OfficeEntry.OfficeFleet.Ships.Count;
            for (int i = 0; i < n; i++)
            {
                if (s.fleetTrader != null && i < s.fleetTrader.Length && Same(s.fleetTrader[i], region, origin, name)) return true;
                if (s.fleetSwap != null && i < s.fleetSwap.Length && Same(s.fleetSwap[i], region, origin, name)) return true;
            }
            var c = Council.Of(region);
            if (c?.members != null) foreach (var m in c.members) if (Same(m, region, origin, name)) return true;
            return false;
        }
        private static int[] Refused(TraderTables t, int origin) =>
            Enumerable.Range(0, t.Personalities.Count).Where(p => Array.IndexOf(t.Personalities[p].Never, origin) >= 0).ToArray();
        internal static TraderPoolState Pool(int region)
        {
            var t = Tables; if (t == null || !t.HasNames(region)) return null;
            var s = OfficeEntry.Office.State;
            if (s.traderPool == null || s.traderPool.Length <= region)
            {
                var grown = new TraderPoolState[Math.Max(region + 1, t.RegionCount)];
                if (s.traderPool != null) Array.Copy(s.traderPool, grown, s.traderPool.Length);
                s.traderPool = grown;
            }
            var p = s.traderPool[region];
            if (p == null) s.traderPool[region] = p = new TraderPoolState { region = region };
            Refill(s, p, t);
            return p;
        }
        private static void Refill(OfficeState s, TraderPoolState p, TraderTables t)
        {
            int origins = t.Origins.Count, per = t.NamesPer;
            if (p.order == null || p.order.Length < origins * per)
            {
                int had = p.order == null ? 0 : p.order.Length / Math.Max(1, per);
                var order = new int[origins * per];
                if (p.order != null) Array.Copy(p.order, order, had * per);
                for (int o = had; o < origins; o++) Array.Copy(Rules.TraderOrder(per, Dice), 0, order, o * per, per);
                p.order = order;
            }
            p.waiting = Grown(p.waiting, origins, -1); p.personality = Grown(p.personality, origins, -1); p.last = Grown(p.last, origins, per - 1); p.look = Grown(p.look, origins, 0);
            for (int o = 0; o < origins; o++)
            {
                if (!t.Serves(o, p.region)) { p.waiting[o] = -1; p.look[o] = 0; continue; }
                if (p.waiting[o] >= 0 && !Taken(s, p.region, o, p.waiting[o]))
                {
                    if (p.personality[o] < 0 || p.personality[o] >= t.Personalities.Count) p.personality[o] = Rules.TraderPersonality(t.Personalities.Count, Refused(t, o), Dice);
                    if (t.Look(p.look[o]) == null) p.look[o] = DrawLook(s, p, o);
                    continue;
                }
                int origin = o, pos = Rules.TraderNextName(p.order, o * per, per, p.last[o], name => Taken(s, p.region, origin, name));
                if (pos < 0) { p.waiting[o] = -1; p.look[o] = 0; continue; }
                p.last[o] = pos; p.waiting[o] = p.order[o * per + pos];
                p.personality[o] = Rules.TraderPersonality(t.Personalities.Count, Refused(t, o), Dice);
                p.look[o] = DrawLook(s, p, o);
            }
        }
        private static int DrawLook(OfficeState s, TraderPoolState p, int origin)
        {
            var row = Tables?.Name(p.region, origin, p.waiting[origin]); if (row == null) return 0;
            return Rules.PickLook(Tables.LooksOf(p.region, row.Woman), LooksWorn(s, p.region, p, origin), Dice.NextDouble(), look => Tables.LookRank(look, origin));
        }
        private static HashSet<int> LooksWorn(OfficeState s, int region, TraderPoolState p, int origin)
        {
            var worn = new HashSet<int>(); int n = OfficeEntry.OfficeFleet.Ships.Count;
            void Add(TraderState t) { if (t != null && t.region == region && t.look > 0) worn.Add(t.look); }
            for (int i = 0; i < n; i++) { if (s.fleetTrader != null && i < s.fleetTrader.Length) Add(s.fleetTrader[i]); if (s.fleetSwap != null && i < s.fleetSwap.Length) Add(s.fleetSwap[i]); }
            var c = Council.Of(region); if (c?.members != null) foreach (var m in c.members) Add(m);
            if (p?.look != null && p.waiting != null) for (int o = 0; o < p.look.Length && o < p.waiting.Length; o++) if (o != origin && p.waiting[o] >= 0 && p.look[o] > 0) worn.Add(p.look[o]);
            return worn;
        }
        private static void GiveLooks(OfficeState s)
        {
            var all = new List<TraderState>(); int n = OfficeEntry.OfficeFleet.Ships.Count;
            for (int i = 0; i < n; i++) { if (s.fleetTrader != null && i < s.fleetTrader.Length) all.Add(s.fleetTrader[i]); if (s.fleetSwap != null && i < s.fleetSwap.Length) all.Add(s.fleetSwap[i]); }
            if (s.council != null) foreach (var c in s.council) if (c?.members != null) all.AddRange(c.members);
            int given = 0;
            foreach (var t in all)
            {
                if (t == null || Tables?.Look(t.look) != null) continue;
                var row = NameRow(t); if (row == null) continue;
                var pool = s.traderPool != null && t.region >= 0 && t.region < s.traderPool.Length ? s.traderPool[t.region] : null;
                t.look = Rules.PickLook(Tables.LooksOf(t.region, row.Woman), LooksWorn(s, t.region, pool, -1), Dice.NextDouble(), look => Tables.LookRank(look, t.origin)); given++;
            }
            if (given > 0) Plugin.Log?.LogInfo("Trade office: " + given + " traders without a look of the table given one.");
        }
        private static int[] Waiting(TraderPoolState p) => Enumerable.Range(0, p.waiting.Length).Where(o => p.waiting[o] >= 0 && p.personality[o] >= 0).ToArray();
        private static TraderState Take(TraderPoolState p, int origin)
        {
            var hired = new TraderState { region = p.region, origin = origin, name = p.waiting[origin], personality = p.personality[origin], level = 1, joined = GameState.day, look = LookOf(p, origin) };
            p.waiting[origin] = -1; if (p.look != null && origin < p.look.Length) p.look[origin] = 0; p.hires++;
            return hired;
        }
        internal static int[] Shown(int region)
        {
            var p = Pool(region); if (p == null) return new int[0];
            var open = Waiting(p);
            return Rules.TraderPick(open, open.Select(o => p.personality[o]).ToArray(), Rules.TraderShown, new Random(Rules.TraderSeed(region, GameState.day, p.hires)));
        }
        private static string ShipName(OfficeState s, int i) => s.fleetName != null && i >= 0 && i < s.fleetName.Length && !string.IsNullOrEmpty(s.fleetName[i]) ? s.fleetName[i] : "the ship";
        internal static string Hire(int i, int origin)
        {
            var ships = OfficeEntry.OfficeFleet.Ships; var s = OfficeEntry.Office.State;
            if (i < 0 || i >= ships.Count || s.fleetHouse == null || i >= s.fleetHouse.Length) return "No ship";
            string busy = Busy(Of(i)); if (busy != null) return busy;
            var p = Pool(OfficeEntry.Office.Region(s.fleetHouse[i]));
            if (p == null || origin < 0 || origin >= p.waiting.Length || p.waiting[origin] < 0 || p.personality[origin] < 0) return "That trader is no longer waiting";
            var hired = Take(p, origin);
            Size(s, ships.Count);
            var was = s.fleetTrader[i]; bool now = was == null || ships[i].destination < 0;
            if (now) { s.fleetTrader[i] = hired; s.fleetSwap[i] = null; VisibleTraderEntry.VisibleTraders.Redress(i); } else s.fleetSwap[i] = hired;
            Refill(s, p, Tables);
            if (now) OfficeEntry.OfficeFleet.Terms(i);
            string ship = ShipName(s, i);
            Notice.Show(now ? NameOf(hired) + " is now the trader of " + ship : NameOf(hired) + " takes over " + ship + " after its next sale");
            Plugin.Log?.LogInfo("Trade office: " + Describe(hired) + " hired for " + ship + (was == null ? "" : now ? ", in place of " + Describe(was) : ", taking over from " + Describe(was) + " after its next sale") + ".");
            return null;
        }
        internal static void TakeOver(int i, double hour)
        {
            var next = SwapOf(i); if (next == null) { if (Of(i)?.postTo > 0) Council.AtSale(i, hour); return; }
            var s = OfficeEntry.Office.State; var was = Of(i);
            s.fleetTrader[i] = next; s.fleetSwap[i] = null; VisibleTraderEntry.VisibleTraders.Redress(i);
            if (next.next) OfficeEntry.OfficeFleet.Effect(i, next, hour); else OfficeEntry.OfficeFleet.Terms(i);
            if (was != null && !(was.postTo > 0 && Council.Seat(was, OfficeEntry.Office.Region(s.fleetHouse[i]), was.postTo - 1))) OfficeEntry.OfficeFleet.LetGo(i, was, Rules.MoodReplaced);
            Notice.Show(NameOf(next) + " took over " + ShipName(s, i));
            Plugin.Log?.LogInfo("Trade office: " + Describe(next) + " took over " + ShipName(s, i) + (was != null ? " from " + Describe(was) : "") + " after its sale.");
        }
        internal static void Loaded()
        {
            var s = World.State?.office; if (s == null) return;
            var ships = OfficeEntry.OfficeFleet.Ships;
            Size(s, ships.Count);
            for (int i = 0; i < ships.Count; i++) { Leveled(s.fleetTrader[i]); Leveled(s.fleetSwap[i]); }
            OfficeEntry.OfficeFleet.ChangeCheck();
            GiveLooks(s);
            if (s.version >= Rules.OfficeDealsVersion) return;
            if (s.version < Rules.OfficeTradersVersion)
            {
                bool drawn = s.version >= Rules.OfficeDrawnVersion;
                for (int i = 0; i < ships.Count && s.fleetHouse != null && i < s.fleetHouse.Length; i++)
                {
                    if (drawn || s.fleetTrader[i] != null) { OfficeEntry.OfficeFleet.Migrate(i); continue; }
                    int region = OfficeEntry.Office.Region(s.fleetHouse[i]); var p = Pool(region); if (p == null) continue;
                    var open = Waiting(p); if (open.Length == 0) continue;
                    var hired = Take(p, open[new Random(Rules.TraderSeed(region, GameState.day, p.hires)).Next(open.Length)]);
                    s.fleetTrader[i] = hired;
                    Refill(s, p, Tables);
                    OfficeEntry.OfficeFleet.Migrate(i);
                    Plugin.Log?.LogInfo("Trade office: " + ShipName(s, i) + " given the trader " + Describe(hired) + " at the load of a save from before the traders.");
                }
            }
            for (int i = 0; i < ships.Count; i++)
            {
                var t = s.fleetTrader[i];
                if (t != null)
                {
                    t.period = Rules.NoPeriod; t.next = false;
                    if (t.terms && OfficeEntry.OfficeFleet.Assigned(i)) { int kind = s.fleetKind[i]; t.dealEstimate = OfficeEntry.OfficeFleet.RouteEstimate(i, kind); t.dealCosts = OfficeEntry.OfficeFleet.CostsDay(i, kind); }
                }
                if (s.fleetSwap[i] != null) { s.fleetSwap[i].period = Rules.NoPeriod; s.fleetSwap[i].next = false; }
            }
            s.version = Rules.OfficeDealsVersion;
        }
        private static void Leveled(TraderState t) { if (t != null && t.level < 1) t.level = 1; if (t != null && t.stopped && t.angry) t.stopAngry = true; }
        internal static string Sign(int i, int origin, int kind, float share, double wage, int post = -1)
        {
            var ships = OfficeEntry.OfficeFleet.Ships; var s = OfficeEntry.Office.State;
            if (i < 0 || i >= ships.Count || s.fleetHouse == null || i >= s.fleetHouse.Length) return "No ship";
            Size(s, ships.Count);
            if (SwapOf(i) != null) return Pending(i);
            bool hire = origin >= 0; TraderPoolState p = null; TraderState t;
            var present = Of(i);
            string busy = Busy(present); if (busy != null) return busy;
            if (hire && present != null && present.angry) return Rules.SwapRefused(Woman(present));
            int region = OfficeEntry.Office.Region(s.fleetHouse[i]);
            if (post >= 0) { string no = !hire ? "No trader" : Council.GiveRefusal(region, post, i); if (no != null) return no; }
            if (hire)
            {
                p = Pool(OfficeEntry.Office.Region(s.fleetHouse[i]));
                if (p == null || origin >= p.waiting.Length || p.waiting[origin] < 0 || p.personality[origin] < 0) return "That trader is no longer waiting";
                t = Preview(p.region, origin);
            }
            else
            {
                t = Of(i); if (t == null) return "No trader";
            }
            var offer = OfficeEntry.OfficeFleet.Offer(i, t, !hire, kind, share, wage);
            if (offer.Refusal != null) return offer.Refusal;
            if (!offer.Accepted) return offer.Floor ? Rules.DealFloorRefused(NameOf(t), offer.Accept) : NameOf(t) + " refuses the contract";
            if (hire) t = Take(p, origin);
            Contracted(i, t, offer, kind);
            if (offer.First) OfficeEntry.OfficeFleet.Rivals(i, t);
            string ship = ShipName(s, i), terms = OfficeEntry.OfficeFleet.RouteName(kind, OfficeEntry.Office.Region(s.fleetHouse[i])) + ", the office's share " + Rules.PercentText(offer.Share * 100) + "%, a wage of " +
                Rules.TraderNumber(offer.Wage, 1) + " gold a day (cover " + Rules.TraderNumber(offer.Cover, 3) + ", score " + Rules.TraderNumber(offer.Score.Sum, 2) + ", opinion " + offer.Opinion + ")";
            if (hire)
            {
                var was = s.fleetTrader[i]; bool now = was == null || ships[i].destination < 0;
                if (now)
                {
                    s.fleetTrader[i] = t; s.fleetSwap[i] = null; OfficeEntry.OfficeFleet.Effect(i, t); VisibleTraderEntry.VisibleTraders.Redress(i);
                    if (was != null && !(post >= 0 && Council.Seat(was, region, post))) OfficeEntry.OfficeFleet.LetGo(i, was, Rules.MoodReplaced);
                }
                else { s.fleetSwap[i] = t; if (was != null && post >= 0) was.postTo = post + 1; }
                Refill(s, p, Tables);
                Notice.Show(now ? NameOf(t) + " is now the trader of " + ship : NameOf(t) + " takes over " + ship + " after its next sale");
                Plugin.Log?.LogInfo("Trade office: " + Describe(t) + " signed for " + ship + ": " + terms + (was == null ? "" : now ? ", in place of " + Describe(was) : ", taking over from " + Describe(was) + " after its next sale") + ".");
                return null;
            }
            if (offer.First) OfficeEntry.OfficeFleet.Effect(i, t);
            if (!t.angry) Notice.Show(offer.First ? NameOf(t) + " signed: " + ship + " sails after its time in port" : NameOf(t) + " signed: the new contract starts when " + ship + " next leaves port");
            Plugin.Log?.LogInfo("Trade office: " + Describe(t) + " signed a " + (offer.First ? "first" : "new") + " contract for " + ship + ": " + terms + (offer.First ? ", at once." : ", from its next departure."));
            return null;
        }
        internal static string Busy(TraderState t) =>
            t == null ? null : t.changeWith != 0 ? Rules.ChangeAfterSales(NameOf(t)) : t.moveTo != 0 ? Rules.MoveAfterSale(NameOf(t), t.moveName) :
            t.postTo > 0 ? Rules.CouncilAfterSale(NameOf(t), Rules.CouncilPostName(t.postTo - 1)) : null;
        internal static void Contracted(int i, TraderState t, DealOffer offer, int kind)
        {
            double before = Rules.OpinionExact(t);
            Rules.OpinionSet(t, offer.Opinion); t.contracts++;
            if (offer.Angry)
            {
                t.angry = false; t.warned = false; t.waiting = 0; t.loads = null; t.loadBack = false; t.omenLeft = t.eventLift = 0; t.envyBack = 0;
                if (t.stopped) { OfficeEntry.OfficeFleet.EndStop(t, Startup.CalendarHour); }
            }
            else if (!offer.First) OfficeEntry.OfficeFleet.Angered(i, t);
            if (!offer.First && Math.Abs(t.opinion - before) > 1e-9) t.moods = Rules.MoodPush(t.moods, GameState.day, Rules.MoodContract, t.opinion - before, 0, false);
            t.next = true; t.nextKind = kind; t.nextShare = offer.Share; t.nextWage = offer.Wage / MarketEntry.FxRules.Gold; t.nextEstimate = offer.Estimate; t.nextCosts = offer.Costs;
        }
        private static TraderNameRow NameRow(TraderState t) => t == null ? null : Tables?.Name(t.region, t.origin, t.name);
        internal static string NameOf(TraderState t) => NameRow(t)?.Name ?? "A trader";
        internal static bool Woman(TraderState t) => NameRow(t)?.Woman ?? false;
        private static TraderOriginRow OriginOf(int origin) { var t = Tables; return t != null && origin >= 0 && origin < t.Origins.Count ? t.Origins[origin] : null; }
        private static TraderPersonalityRow MoodOf(int personality) { var t = Tables; return t != null && personality >= 0 && personality < t.Personalities.Count ? t.Personalities[personality] : null; }
        private static string Describe(TraderState t) => NameOf(t) + " (" + (OriginOf(t.origin)?.Name ?? "?") + ", " + (MoodOf(t.personality)?.Name ?? "?") + ")";
        internal static string Pending(int i) { var next = SwapOf(i); return next == null ? "" : NameOf(next) + " takes over after its next sale"; }
        internal static TraderState Preview(int region, int origin)
        {
            var p = Pool(region);
            return p != null && origin >= 0 && origin < p.waiting.Length && p.waiting[origin] >= 0
                ? new TraderState { region = region, origin = origin, name = p.waiting[origin], personality = p.personality[origin], level = 1, look = LookOf(p, origin) } : null;
        }
        private static int LookOf(TraderPoolState p, int origin) => p.look != null && origin >= 0 && origin < p.look.Length ? p.look[origin] : 0;
        internal static string NameOf(int region, int origin) => NameOf(Preview(region, origin));
        internal static int Top(TraderState t) => MoodOf(t?.personality ?? -1)?.Top ?? Rules.TraderTopLevel;
        internal static int WorksAt(TraderState t)
        {
            if (t == null) return 0;
            Raised(t, out double raise, out double most);
            return Rules.TraderWorksAt(t.level, raise, most);
        }
        private static void Raised(TraderState t, out double raise, out double most)
        {
            var s = World.State?.office; raise = 0; most = 0; int n = OfficeEntry.OfficeFleet.Ships.Count;
            for (int i = 0; s?.fleetTrader != null && s.fleetHouse != null && i < n && i < s.fleetTrader.Length && i < s.fleetHouse.Length; i++)
            {
                var o = s.fleetTrader[i]; if (o == null || o == t || o.region != t.region) continue;
                var m = MoodOf(o.personality); if (m?.Levers == null || !(m.Levers[Rules.LeverRaise] > 0)) continue;
                raise = Math.Max(raise, m.Levers[Rules.LeverRaise]); most = Math.Max(most, m.Levers[Rules.LeverRaiseMost]);
            }
        }
        internal static double Lever(TraderState t, int lever) => t == null ? Rules.LeverDefault(lever) : Rules.TraderLever(OriginOf(t.origin), MoodOf(t.personality), WorksAt(t), lever);
        internal static double Sure(TraderState t, int lever) => t == null ? Rules.LeverDefault(lever) : Rules.TraderLever(null, MoodOf(t.personality), 0, lever);
        internal static int Gain(int i, TraderState t, double experience)
        {
            if (t == null) return 0;
            int was = t.level, before = t.experience, gained = Rules.TraderGain(ref t.level, ref t.experience, experience, Top(t), Lever(t, Rules.LeverLevelCost));
            if (experience > 0) Plugin.Log?.LogInfo("Trade office: " + NameOf(t) + " of " + ShipName(OfficeEntry.Office.State, i) + " gained " + Rules.TraderNumber(experience, 1) + " experience: level " + was + ", " + before + " to level " + t.level + ", " + t.experience +
                (t.level >= Top(t) ? " (the top level)." : " of " + Rules.TraderLevelCost(t.level, Lever(t, Rules.LeverLevelCost)) + "."));
            return gained;
        }
        internal static int Throw(TraderState t, int id, int day)
        {
            var rows = Tables?.Events; if (t == null || rows == null || rows.Count == 0 || EventForced < 0) return -1;
            if (EventForced > 0) return EventForced <= rows.Count ? EventForced - 1 : -1;
            return Rules.EventAt(rows, Rules.EventFace(id, day), Lever(t, Rules.LeverGoodEvents), Lever(t, Rules.LeverBadEvents), Rules.EventMoods(t.debt > 0, Rules.StageOf(t.opinion, t.angry)));
        }
        internal static TraderEventRow EventOf(int k) { var rows = Tables?.Events; return rows != null && k >= 0 && k < rows.Count ? rows[k] : null; }
        internal static TraderEventRow EventOf(TraderState t) => t == null ? null : EventOf(t.tripEvent - 1);
        internal static string OriginText(TraderState t)
        {
            var o = OriginOf(t.origin); var m = MoodOf(t.personality); if (o == null) return "";
            int top = m != null ? m.Top : Rules.TraderTopLevel;
            return Rules.TraderOriginText(o.Text, o.Step, o.Most, o.Base, o.Digits, Math.Max(1, t.level), Math.Max(top, t.level), PlayerGold.GetCurrencyName(Content.Gold.Currency));
        }
        internal static string OriginCouncil(TraderState t)
        {
            var o = t == null ? null : OriginOf(t.origin); if (o == null) return "";
            string s = Rules.TraderOriginText(o.Council, new[] { o.CouncilStep }, new[] { o.CouncilMost }, 0f, 0, Math.Max(1, t.level), Math.Max(Top(t), t.level), PlayerGold.GetCurrencyName(Content.Gold.Currency));
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }
        internal static string OriginNow(TraderState t)
        {
            var o = t == null ? null : OriginOf(t.origin); if (o == null) return "";
            Raised(t, out double raise, out double most);
            int own = Math.Max(1, t.level), top = Math.Max(Top(t), own), works = Rules.TraderWorksAt(own, raise, most), next = own >= top ? works : Rules.TraderWorksAt(own + 1, raise, most);
            string text = Rules.TraderOriginText(o.Text, o.Step, o.Most, o.Base, o.Digits, works, next, PlayerGold.GetCurrencyName(Content.Gold.Currency), own + 1);
            return works > own ? text + " " + Rules.TraderRaisedText(works - own) : text;
        }
    }

    internal static class Council
    {
        private static TraderTables Tables => Content.Traders;
        private static double Gold => MarketEntry.FxRules.Gold;
        internal static CouncilState Of(int region) { var s = World.State?.office; return s?.council != null && region >= 0 && region < s.council.Length ? s.council[region] : null; }
        internal static CouncilState Get(int region)
        {
            var s = OfficeEntry.Office.State; int n = Math.Max(region + 1, OfficeEntry.Office.TreasuryRegions);
            if (s.council == null || s.council.Length < n) { var grown = new CouncilState[n]; if (s.council != null) Array.Copy(s.council, grown, s.council.Length); s.council = grown; }
            var c = s.council[region];
            if (c == null) s.council[region] = c = new CouncilState { region = region, night = GameState.day, sumDay = GameState.day, changed = GameState.day };
            Sized(c);
            return c;
        }
        private static void Sized(CouncilState c)
        {
            int n = Rules.CouncilPosts;
            if (c.members == null || c.members.Length < n) Array.Resize(ref c.members, n);
            if (c.once == null || c.once.Length < n * Rules.CouncilOnces) Array.Resize(ref c.once, n * Rules.CouncilOnces);
            if (c.owed == null || c.owed.Length < n) Array.Resize(ref c.owed, n);
            if (c.since == null || c.since.Length < n) Array.Resize(ref c.since, n);
            if (c.sums == null || c.sums.Length < Rules.SumDays) Array.Resize(ref c.sums, Rules.SumDays);
            if (c.cuts == null || c.cuts.Length < Rules.SumDays) Array.Resize(ref c.cuts, Rules.SumDays);
        }
        internal static int House(int region)
        {
            foreach (int h in OfficeEntry.Office.Houses) if (OfficeEntry.Office.Region(h) == region && OfficeEntry.Office.Has(h, OfficeUpgrade.Council)) return h;
            return 0;
        }
        internal static bool Bought(int region) => House(region) != 0;
        internal static TraderState Member(int region, int post) { var c = Of(region); return c?.members != null && post >= 0 && post < c.members.Length ? c.members[post] : null; }
        internal static int Members(CouncilState c) { int n = 0; if (c?.members != null) foreach (var m in c.members) if (m != null) n++; return n; }
        private static double Lever(TraderState t, int lever) => FleetTraders.Sure(t, lever);
        private static string MoodName(TraderState t) { var p = Tables?.Personalities; return t != null && p != null && t.personality >= 0 && t.personality < p.Count ? p[t.personality].Name : ""; }
        internal static double SalaryGold(TraderState t) => t == null ? 0 : Rules.CouncilSalary * (1 - Math.Min(100, Boon(t.region, Rules.SeatSteward)) / 100) + Math.Max(0, Lever(t, Rules.LeverSeatPay));
        internal static double Salaries(CouncilState c) { double sum = 0; if (c?.members != null) foreach (var m in c.members) sum += SalaryGold(m); return sum; }
        internal static double TreasuryGold(int region)
        {
            var smooth = MarketEntry.Fx.State.smooth; double sum = 0;
            for (int coin = 0; coin < Content.RegionCount && coin < smooth.Length; coin++) if (smooth[coin] > 0) sum += Math.Max(0, OfficeEntry.Office.Treasury(region, coin)) / smooth[coin];
            return sum * Gold;
        }
        private static void Roll(CouncilState c, int day)
        {
            Sized(c); if (day <= c.sumDay) return;
            Rules.SumRoll(c.sums, 0, c.sumDay, day); Rules.SumRoll(c.cuts, 0, c.sumDay, day); c.sumDay = day;
        }
        internal static double CutGold(CouncilState c) => c?.sums == null ? 0 : Rules.SumRead(c.sums, 0, c.sumDay, GameState.day) / (double)Rules.SumDays * Gold;
        internal static double CutsGold(CouncilState c) => c?.cuts == null ? 0 : Rules.SumRead(c.cuts, 0, c.sumDay, GameState.day) / (double)Rules.SumDays * Gold;
        internal static int WorksAt(CouncilState c, int post) => Works(c, post, c?.members != null && post >= 0 && post < c.members.Length ? c.members[post] : null);
        internal static int WorksIn(int region, int post, TraderState t) => Works(Of(region), post, t);
        private static int Works(CouncilState c, int post, TraderState t)
        {
            if (t == null) return 0; if (c?.members == null) return Rules.TraderWorksAt(t.level, 0, 0);
            double raise = 0, most = 0; var p = Tables?.Personalities;
            for (int k = 0; k < c.members.Length; k++)
            {
                var o = c.members[k]; if (o == null || k == post || p == null || o.personality < 0 || o.personality >= p.Count) continue;
                var lv = p[o.personality].Levers; if (!(lv[Rules.LeverRaise] > 0)) continue;
                raise = Math.Max(raise, lv[Rules.LeverRaise]); most = Math.Max(most, lv[Rules.LeverRaiseMost]);
            }
            return Rules.TraderWorksAt(t.level, raise, most);
        }
        internal static double Strength(CouncilState c, int post) { var t = c?.members != null && post >= 0 && post < c.members.Length ? c.members[post] : null; return t == null ? 0 : Rules.CouncilStrength(WorksAt(c, post), Rules.OpinionExact(t)); }

        internal static Func<int, bool> OfficeServes = h => OfficeEntry.Office.Working(h, OfficeUpgrade.Council);
        internal static bool Serving(int region) { int h = House(region); return h != 0 && OfficeServes(h); }
        internal static double Bonus(int region, int post) => Member(region, post) != null && Serving(region) ? Strength(Of(region), post) : 0;
        internal static double Boon(int region, int origin) { double v = BoonOf(Of(region), origin); return v > 0 && Serving(region) ? v : 0; }
        private static float[] grown = new float[0], wear = new float[0];
        internal static float StormReach { get; private set; } = 1f;
        internal static int StormRegion => Tables != null && Tables.Origins.Count > Rules.SeatShaman ? Tables.Origins[Rules.SeatShaman].Region : -1;
        internal static float Grown(int region) => region >= 0 && region < grown.Length ? grown[region] : 0f;
        internal static float Worn(int region) => region >= 0 && region < wear.Length ? 1 - wear[region] : 1f;
        internal static void Refresh(int region)
        {
            int n = Content.RegionCount; if (grown.Length != n) { grown = new float[n]; wear = new float[n]; } if (region < 0 || region >= n) return;
            float was = grown[region]; grown[region] = (float)(Boon(region, Rules.SeatExplorer) / 100); wear[region] = (float)(Bonus(region, Rules.PostShipwright) * Rules.CouncilFull[Rules.PostShipwright] / 100);
            StormReach = (float)(1 + Boon(StormRegion, Rules.SeatShaman) / 100);
            if (grown[region] != was) MarketEntry.Economy.Limits(region);
        }
        internal static void Loaded() { grown = new float[0]; for (int r = 0; r < Content.RegionCount; r++) Refresh(r); }
        internal static double BoonOf(CouncilState c, int origin) => BoonOf(c, origin, out _);
        internal static int MoreDays(int region, int days)
        {
            double more = BoonOf(Of(region), Rules.SeatNavigator, out int works); return more > 0 && Serving(region) ? Rules.SeatDays(days, more, works) : days;
        }
        private static double BoonOf(CouncilState c, int origin, out int works) => Total(c, origin, -1, 0, Rules.CouncilPosts, out works);
        private static double Own(CouncilState c, int k, int origin)
        {
            var t = c.members[k]; return t == null || t.origin != origin ? 0 : Boon(Tables.Origins[origin], WorksAt(c, k), Rules.OpinionExact(t));
        }
        private static int Rank(CouncilState c, int origin, int seat, int post, double own)
        {
            double v = seat == post ? own : Own(c, seat, origin); int rank = 0;
            for (int k = 0; k < c.members.Length; k++) { if (k == seat) continue; double w = k == post ? own : Own(c, k, origin); if (w > v || w == v && k < seat) rank++; }
            return rank;
        }
        private static double Total(CouncilState c, int origin, int post, double own, int ranks, out int works)
        {
            works = 0; var rows = Tables?.Origins; if (c?.members == null || rows == null || origin < 0 || origin >= rows.Count) return 0;
            double sum = 0, most = rows[origin].CouncilMost;
            for (int k = 0; k < c.members.Length; k++)
            {
                double v = k == post ? own : Own(c, k, origin); if (!(v > 0)) continue;
                int rank = Rank(c, origin, k, post, own); if (rank >= ranks) continue;
                sum += v * Rules.CouncilShare(rank); if (rank == 0) works = WorksAt(c, k);
            }
            return most > 0 ? Math.Min(most, sum) : sum;
        }

        internal static string BonusLine(int region, int post) { var c = Of(region); return Member(region, post) == null ? "" : Rules.CouncilPostLine(post, Strength(c, post)); }
        private static double Strengths(int region, int post, TraderState t, double opinion, out double best, out int top)
        {
            int works = WorksIn(region, post, t); top = Math.Max(FleetTraders.Top(t), t.level);
            best = Rules.CouncilStrength(Math.Max(top, works), opinion); return Rules.CouncilStrength(works, opinion);
        }
        internal static string BonusText(int region, int post, TraderState t, double opinion) =>
            t == null ? "" : Rules.CouncilBonusText(post, Strengths(region, post, t, opinion, out double best, out int top), best, top, BookUI.RegionName(region));
        internal static string ChoiceText(int region, int post, TraderState t, double opinion) =>
            t == null ? "" : Rules.CouncilChoiceText(post, Strengths(region, post, t, opinion, out double best, out int top), best, top, BookUI.RegionName(region));
        internal static string DevelopText(int region, TraderState t, double opinion) =>
            t == null ? "" : Rules.WardenDevelopText(Strengths(region, Rules.PostWarden, t, opinion, out double best, out int top), best, top, BookUI.RegionName(region));
        private static double Boon(TraderOriginRow o, int works, double opinion) => o == null ? 0 : Rules.CouncilBoon(o.CouncilStep, o.CouncilMost, works, opinion);
        internal static string BoonText(int region, int post, out bool counts)
        {
            counts = true; var c = Of(region); var t = Member(region, post); var o = t == null || Tables == null || t.origin < 0 || t.origin >= Tables.Origins.Count ? null : Tables.Origins[t.origin]; if (o == null) return "";
            int rank = t.angry ? 0 : Rank(c, t.origin, post, -1, 0); double gives = Total(c, t.origin, -1, 0, rank + 1, out _) - Total(c, t.origin, -1, 0, rank, out _);
            if (rank > 0 && !(gives > 1e-9)) { counts = false; return Rules.CouncilWhole(o.Name); }
            return Rules.CouncilBoonText(o.Council, Rules.CouncilRank(o.Name, rank), gives, t.angry, PlayerGold.GetCurrencyName(Content.Gold.Currency));
        }
        internal static string BoonAs(int region, int post, TraderState t, double opinion, out bool counts)
        {
            counts = true; var o = t == null || Tables == null || t.origin < 0 || t.origin >= Tables.Origins.Count ? null : Tables.Origins[t.origin]; if (o == null) return "";
            int works = WorksIn(region, post, t), top = Math.Max(FleetTraders.Top(t), t.level);
            var c = Of(region); double now = Boon(o, works, opinion), best = Boon(o, Math.Max(top, works), opinion), others = Total(c, t.origin, post, 0, Rules.CouncilPosts, out _);
            if (others > 0)
            {
                now = Total(c, t.origin, post, now, Rules.CouncilPosts, out _) - others; best = Total(c, t.origin, post, best, Rules.CouncilPosts, out _) - others;
                if (!(best > 1e-9)) { counts = false; return Rules.CouncilWhole(o.Name) + "."; }
            }
            return Rules.CouncilBoonAs(o.Council, now, best, top, PlayerGold.GetCurrencyName(Content.Gold.Currency), others > 0 ? o.Name : "");
        }

        internal struct Night { internal int Level, Traders; internal double Days, Mean, Cut; }
        internal static Night Read(CouncilState c)
        {
            var n = new Night { Level = MarketEntry.Reputations.Level(c.region), Cut = CutGold(c) };
            n.Days = Rules.CouncilDays(TreasuryGold(c.region), Salaries(c));
            var s = World.State?.office; var ships = OfficeEntry.OfficeFleet.Ships; double sum = 0;
            for (int i = 0; s?.fleetHouse != null && i < ships.Count && i < s.fleetHouse.Length; i++)
            {
                var t = FleetTraders.Of(i); if (t == null || OfficeEntry.Office.Region(s.fleetHouse[i]) != c.region) continue;
                sum += Rules.OpinionExact(t); n.Traders++;
            }
            n.Mean = n.Traders > 0 ? sum / n.Traders : 0;
            return n;
        }
        internal static double Settle(CouncilState c, int post, Night n, int day, List<KeyValuePair<string, double>> parts)
        {
            var t = c.members[post]; if (t == null) return 0;
            double up = 1 + Lever(t, Rules.LeverSeatUp), down = 1 + Lever(t, Rules.LeverSeatDown), wise = 0, sum = 0; bool self = Lever(t, Rules.LeverSeatSelf) > 0, higher = false; int others = 0;
            for (int k = 0; k < c.members.Length; k++)
            {
                var o = c.members[k]; if (o == null || k == post) continue;
                others++; if (o.level > t.level) higher = true; wise = Math.Max(wise, Lever(o, Rules.LeverSeatWise));
            }
            down *= 1 - Math.Min(1, wise);
            void Add(string label, double raw) { double v = Rules.CouncilScaled(raw, up, down); sum += v; parts?.Add(new KeyValuePair<string, double>(label, v)); }
            Add("Your reputation, " + n.Level, Rules.CouncilRepPart(n.Level));
            Add("The treasury, " + Math.Floor(n.Days).ToString("N0") + " days of salaries", Rules.CouncilTreasuryPart(n.Days));
            if (!self) Add("How content the region's traders are", Rules.CouncilFleetPart(n.Mean, n.Traders));
            Add("Councilor share, " + Math.Round(n.Cut).ToString("N0") + " gold a day", Rules.CouncilCutPart(n.Cut));
            string mood = MoodName(t);
            double top = Lever(t, Rules.LeverSeatTop), chat = Lever(t, Rules.LeverSeatChat), keep = Lever(t, Rules.LeverSeatKeep), rough = Lever(t, Rules.LeverSeatRough), plus = Lever(t, Rules.LeverSeatPlus);
            if (top > 0) Add(mood + ": " + (higher ? "somebody of a higher level here" : "nobody of a higher level here"), higher ? -top : top);
            if (chat > 0 && others != 1) Add(mood + ": " + (others == 0 ? "alone here" : others + " others here"), others >= Rules.CouncilChatMany ? chat : -chat);
            if (keep > 0 && day - c.changed >= Rules.CouncilKeepDays) Add(mood + ": no change for " + Rules.CouncilKeepDays + " days", keep);
            if (rough > 0 && others > 0) Add(mood + ": " + others + (others == 1 ? " other here" : " others here"), rough * others);
            if (plus > 0) Add(mood, plus);
            if (!self)
                for (int k = 0; k < c.members.Length; k++)
                {
                    var o = c.members[k]; if (o == null || k == post) continue;
                    double pop = Lever(o, Rules.LeverSeatOthers), theirs = Lever(o, Rules.LeverSeatRough);
                    if (pop > 0) Add(FleetTraders.NameOf(o) + " is " + MoodName(o), pop);
                    if (theirs > 0) Add(FleetTraders.NameOf(o) + " is " + MoodName(o), -theirs);
                }
            return Rules.CouncilCalm(sum, Lever(t, Rules.LeverSeatLow), Lever(t, Rules.LeverSeatHigh));
        }
        private static readonly string[] OnceNames = { "Given a post", "A councilor taken out or fired", "Gift received", "Salary not paid", "Changes in the chamber", "Money given to another" };
        internal static void Onces(CouncilState c, int post, List<KeyValuePair<string, double>> parts)
        {
            int at = post * Rules.CouncilOnces;
            for (int q = 0; q < Rules.CouncilOnces; q++)
            {
                double v = c.once[at + q]; if (Math.Abs(v) < .05) continue;
                string label = q == Rules.OnceUnpaid && c.owed[post] > 0 ? OnceNames[q] + " (" + Rules.OfficeDays(Math.Max(1, (int)Math.Round(-v / Rules.CouncilUnpaidDay))) + ")" : OnceNames[q] + " (fades by 1 a day)";
                parts.Add(new KeyValuePair<string, double>(label, v));
            }
        }
        private static double OnceSum(CouncilState c, int post) { double sum = 0; int at = post * Rules.CouncilOnces; for (int q = 0; q < Rules.CouncilOnces; q++) sum += c.once[at + q]; return sum; }
        internal static double Settles(CouncilState c, int post) => c?.members == null || post < 0 || post >= c.members.Length || c.members[post] == null ? 0 : Settle(c, post, Read(c), GameState.day, null) + OnceSum(c, post);
        internal static double Settles(int region, int post, List<KeyValuePair<string, double>> parts)
        {
            var c = Of(region); if (c?.members == null || post < 0 || post >= c.members.Length || c.members[post] == null) return 0;
            double calm = Settle(c, post, Read(c), GameState.day, parts); if (parts != null) Onces(c, post, parts);
            return calm + OnceSum(c, post);
        }
        internal static double WageGold(int region) => Salaries(Of(region));
        internal static double SharesGold(int region) => CutsGold(Of(region));
        internal static double Joining(TraderState t)
        {
            if (t == null) return 0; bool angry = t.angry;
            return Rules.CouncilJolt(Rules.OpinionExact(t), Rules.CouncilGiven, Lever(t, Rules.LeverSeatLow), Lever(t, Rules.LeverSeatHigh), 0, ref angry);
        }
        internal static double GiftOpinion(int region, int post, int coin, int coins)
        {
            var c = Of(region); var t = Member(region, post); if (c == null || t == null) return 0;
            double exact = Rules.OpinionExact(t), rate = Rules.RegionIndex(coin) ? MarketEntry.Fx.State.smooth[coin] : 0; if (coins <= 0 || !(rate > 0)) return exact;
            double add = Math.Min(Rules.CouncilGiftPoints(coins / rate * Gold), Rules.GiftLeft(GameState.day, t.giftFrom, t.giftPoints)); if (!(add > 0)) return exact;
            bool angry = t.angry;
            return Rules.CouncilJolt(exact, add, Lever(t, Rules.LeverSeatLow), Lever(t, Rules.LeverSeatHigh), c.once[post * Rules.CouncilOnces + Rules.OnceUnpaid], ref angry);
        }
        internal static int Stamp(int h, int region)
        {
            unchecked
            {
                var c = Of(region); if (c?.members == null) return h * 31 + 7;
                h = h * 31 + c.saleBan; h = h * 31 + c.yardBan; h = h * 31 + c.changed;
                for (int k = 0; k < c.members.Length; k++)
                {
                    var t = c.members[k]; h = h * 31 + (t == null ? -1 : t.origin * 31 + t.name);
                    if (t == null) { h = h * 31 + Reserved(region, k); continue; }
                    h = h * 31 + t.opinion; h = h * 31 + (t.angry ? 1 : 0); h = h * 31 + t.level; h = h * 31 + t.experience; h = h * 31 + t.shipTo; h = h * 31 + c.owed[k];
                    h = h * 31 + (int)Math.Round(t.debt * 100); h = h * 31 + (int)Math.Round(t.giftPoints * 10);
                    for (int q = 0; q < Rules.CouncilOnces; q++) h = h * 31 + (int)Math.Round(c.once[k * Rules.CouncilOnces + q] * 10);
                    if (t.purse != null) for (int coin = 0; coin < t.purse.Length; coin++) h = h * 31 + t.purse[coin];
                }
                return h;
            }
        }

        internal static void Midnight(int day)
        {
            var s = World.State?.office; if (s?.council == null) return;
            for (int r = 0; r < s.council.Length; r++)
            {
                var c = s.council[r]; if (c == null) continue;
                Roll(c, day);
                int days = Math.Min(Rules.SumDays, day - c.night); if (days <= 0) continue;
                c.night = day; if (Members(c) == 0) continue;
                int house = House(r);
                if (house == 0) { Dissolve(c, "the Council Chamber is gone"); continue; }
                Brew(c, house, days); Pay(c, house, days, true);
                for (int k = 0; k < c.members.Length; k++) { var t = c.members[k]; if (t == null) continue; Learn(t, days); t.posts = Rules.Tally(t.posts, k, days); }
                for (int d = days - 1; d >= 0; d--) Mood(c, house, day - d);
            }
            for (int r = 0; r < Content.RegionCount; r++) { Refresh(r); if (Grown(r) == 0) MarketEntry.Economy.Trim(r); }
        }
        private static void Brew(CouncilState c, int house, int days)
        {
            int gold = (int)Math.Round(Boon(c.region, Rules.SeatAlchemist) * days), coin = MarketEntry.FxRules.GoldCurrency; if (gold <= 0) return;
            var s = OfficeEntry.Office.State; int at = OfficeEntry.Office.TreasuryAt(s.treasury, c.region, coin); s.treasury[at] = (int)Math.Min(int.MaxValue, (long)s.treasury[at] + gold);
            OfficeEntry.OfficeRecords.Add(house, RecordKind.CouncilGold, coin, gold);
        }
        private static void Learn(TraderState t, int days)
        {
            double gained = Rules.CouncilExperienceDay * days * FleetTraders.Lever(t, Rules.LeverExperience); int was = t.level;
            Rules.TraderGain(ref t.level, ref t.experience, gained, FleetTraders.Top(t), FleetTraders.Lever(t, Rules.LeverLevelCost));
            if (t.level != was) Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(t) + " of the Council Chamber reached level " + t.level + ".");
        }
        private static int[] pot = new int[0], taken = new int[0];
        private static void Scratch() { int n = Content.RegionCount; if (pot.Length != n) { pot = new int[n]; taken = new int[n]; } }
        private static void Pay(CouncilState c, int house, int days, bool told)
        {
            var s = OfficeEntry.Office.State; int region = c.region, coin = OfficeEntry.Office.Coin(house); var fx = MarketEntry.Fx.State; Scratch(); bool shortOf = false;
            for (int k = 0; k < c.members.Length; k++)
            {
                var t = c.members[k]; if (t == null) continue;
                int due = (int)Math.Min(int.MaxValue, (long)Rules.CouncilCoins(SalaryGold(t), fx.smooth[coin]) * days + Math.Max(0, c.owed[k])); if (due <= 0) continue;
                for (int cc = 0; cc < pot.Length; cc++) { pot[cc] = s.treasury[OfficeEntry.Office.TreasuryAt(s.treasury, region, cc)]; taken[cc] = 0; }
                int got = Rules.ClerkPay(pot, fx.smooth, fx.rates, coin, due, taken);
                for (int cc = 0; cc < pot.Length; cc++) { s.treasury[OfficeEntry.Office.TreasuryAt(s.treasury, region, cc)] = pot[cc]; OfficeEntry.OfficeRecords.Add(house, RecordKind.Council, cc, -(long)taken[cc]); }
                OfficeEntry.OfficeFleet.Purse(t); t.purse[coin] = (int)Math.Min(int.MaxValue, (long)t.purse[coin] + got);
                c.owed[k] = due - got; if (c.owed[k] > 0) shortOf = true;
            }
            if (shortOf && told) Notice.Show("The treasury of " + BookUI.RegionName(region) + " could not pay the council's salaries");
        }
        internal static void PayOwed(int region)
        {
            var c = Of(region); if (c?.members == null) return;
            bool owed = false; for (int k = 0; k < c.members.Length; k++) if (c.members[k] != null && c.owed[k] > 0) owed = true;
            int house = House(region); if (owed && house != 0) Pay(c, house, 0, false);
        }
        private static void Mood(CouncilState c, int house, int day)
        {
            var n = Read(c); int posts = c.members.Length; var settle = new double[posts];
            for (int k = 0; k < posts; k++) settle[k] = Settle(c, k, n, day, null);
            for (int k = 0; k < posts; k++)
            {
                var t = c.members[k]; if (t == null) continue;
                int at = k * Rules.CouncilOnces; double was = OnceSum(c, k);
                for (int q = 0; q < Rules.CouncilOnces; q++) c.once[at + q] = Rules.CouncilOnceDay(c.once[at + q], q, c.owed[k] > 0);
                int stage = Rules.StageOf(t.opinion, t.angry); bool angry = t.angry;
                double o = Rules.CouncilMove(Rules.OpinionExact(t), settle[k], was, OnceSum(c, k), c.once[at + Rules.OnceUnpaid], Lever(t, Rules.LeverSeatLow), Lever(t, Rules.LeverSeatHigh), ref angry);
                Rules.OpinionSet(t, o); t.angry = angry;
                Told(t, stage, k, c.region);
                if (t.angry && Rules.OpinionExact(t) <= Rules.OpinionLeaveAt) Leave(c, k, house);
            }
        }
        private static void Told(TraderState t, int stage, int post, int region)
        {
            int now = Rules.StageOf(t.opinion, t.angry); if (now >= stage) return;
            string who = FleetTraders.NameOf(t) + ", the " + Rules.CouncilPostName(post) + " of " + BookUI.RegionName(region);
            if (now == Rules.StageAngry) Notice.Show(who + ", is Angry: the post works against you, and at " + Rules.OpinionLeaveAt + " " + Rules.TraderHe(FleetTraders.Woman(t)) + " quits");
            else if (now == Rules.StageUnsatisfied && stage > Rules.StageUnsatisfied) Notice.Show(who + ", is Unsatisfied");
            else return;
            Plugin.Log?.LogInfo("Trade office: " + who + " turned " + Rules.OpinionStage(t.opinion, t.angry) + " at " + Rules.TraderNumber(Rules.OpinionExact(t), 2) + " on day " + GameState.day + ".");
        }
        private static void Jolt(CouncilState c, int post, int kind, double by)
        {
            var t = c.members[post]; if (t == null || by == 0) return;
            int at = post * Rules.CouncilOnces, stage = Rules.StageOf(t.opinion, t.angry); bool angry = t.angry; double before = Rules.OpinionExact(t);
            double o = Rules.CouncilJolt(before, by, Lever(t, Rules.LeverSeatLow), Lever(t, Rules.LeverSeatHigh), c.once[at + Rules.OnceUnpaid], ref angry);
            c.once[at + kind] += o - before; Rules.OpinionSet(t, o); t.angry = angry; Refresh(c.region);
            Told(t, stage, post, c.region);
        }
        private static void Changed(CouncilState c, int except)
        {
            c.changed = GameState.day;
            for (int k = 0; k < c.members.Length; k++) { var o = c.members[k]; double v = o == null || k == except ? 0 : Lever(o, Rules.LeverSeatChange); if (v > 0) Jolt(c, k, Rules.OnceChange, -v); }
        }
        private static void Clear(CouncilState c, int post)
        {
            c.members[post] = null; c.owed[post] = 0; c.since[post] = 0;
            for (int q = 0; q < Rules.CouncilOnces; q++) c.once[post * Rules.CouncilOnces + q] = 0;
            Refresh(c.region);
        }
        private static void Quiet(TraderState t)
        {
            t.stopped = t.stopAngry = false; t.loads = null; t.loadBack = false; t.waiting = 0; t.omenLeft = t.eventLift = 0; t.fleetBoost = 0; t.tripEvent = 0; t.news = false;
            t.companyOwed = t.talkOwed = 0; t.envyBack = 0; t.next = false; t.postTo = 0; t.shipTo = 0; t.shipMove = 0; t.holidayFrom = t.holidayTo = 0;
        }
        internal static int Reserved(int region, int post)
        {
            var s = World.State?.office; var ships = OfficeEntry.OfficeFleet.Ships;
            for (int i = 0; s?.fleetHouse != null && i < ships.Count && i < s.fleetHouse.Length; i++)
            {
                var t = FleetTraders.Of(i);
                if (t != null && t.postTo == post + 1 && OfficeEntry.Office.Region(s.fleetHouse[i]) == region) return i;
            }
            return -1;
        }
        internal static string SeatRefusal(TraderState t)
        {
            if (t == null) return "No trader";
            string name = FleetTraders.NameOf(t);
            if (t.angry || Rules.DealAngry(t.opinion)) return name + ": an angry trader can't be given a post";
            if (Lever(t, Rules.LeverNoSeat) > 0) return name + ": an " + MoodName(t) + " trader can't be given a post";
            return FleetTraders.Busy(t);
        }
        internal static string GiveRefusal(int region, int post, int i)
        {
            if (!Bought(region)) return "No Council Chamber in " + BookUI.RegionName(region);
            if (post < 0 || post >= Rules.CouncilPosts) return "No such post";
            if (Member(region, post) != null) return "The post is taken";
            if (Reserved(region, post) >= 0) return "The post is given already";
            string no = SeatRefusal(FleetTraders.Of(i)); if (no != null) return no;
            if (FleetTraders.SwapOf(i) != null) return FleetTraders.Pending(i);
            if (FleetTraders.Shown(region).Length == 0) return "No trader is waiting to take over the ship";
            return null;
        }
        internal static bool Seat(TraderState t, int region, int post)
        {
            var c = Of(region) ?? (Bought(region) ? Get(region) : null);
            if (t == null || c == null || !Bought(region) || post < 0 || post >= c.members.Length || c.members[post] != null) { if (t != null) t.postTo = 0; return false; }
            Quiet(t); c.members[post] = t; c.owed[post] = 0; c.since[post] = GameState.day;
            for (int q = 0; q < Rules.CouncilOnces; q++) c.once[post * Rules.CouncilOnces + q] = 0;
            Jolt(c, post, Rules.OnceGiven, Rules.CouncilGiven);
            Changed(c, post); Refresh(region);
            Envy(t, region);
            Notice.Show(FleetTraders.NameOf(t) + " is now the " + Rules.CouncilPostName(post) + " of " + BookUI.RegionName(region));
            Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(t) + " took the post of " + Rules.CouncilPostName(post) + " in " + BookUI.RegionName(region) + "'s Council Chamber on day " + GameState.day + ", opinion " +
                Rules.TraderNumber(Rules.OpinionExact(t), 2) + ".");
            return true;
        }
        private static void Envy(TraderState t, int region)
        {
            var s = OfficeEntry.Office.State; var ships = OfficeEntry.OfficeFleet.Ships; int day = GameState.day;
            for (int i = 0; s.fleetHouse != null && i < ships.Count && i < s.fleetHouse.Length; i++)
            {
                var o = FleetTraders.Of(i); if (o == null || o == t || OfficeEntry.Office.Region(s.fleetHouse[i]) != region || o.level <= t.level) continue;
                double envy = Lever(o, Rules.LeverEnvy); if (!(envy > 0)) continue;
                double before = Rules.OpinionExact(o); Rules.OpinionAdd(o, -envy); OfficeEntry.OfficeFleet.Angered(i, o);
                double moved = Rules.OpinionExact(o) - before;
                if (!o.angry) o.envyBack += -moved;
                o.moods = Rules.MoodPush(o.moods, day, Rules.MoodEnvy, moved, Rules.TraderId(t), false);
                Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(o) + "'s opinion " + Rules.TraderNumber(moved, 1) + " for " + FleetTraders.NameOf(t) + ", of a lower level, given a post (Ambitious).");
            }
        }
        internal static string MoveRefusal(int region, int from, int to)
        {
            var c = Of(region); var t = Member(region, from);
            if (c == null || t == null) return "Nobody in that post";
            if (from == to || to < 0 || to >= Rules.CouncilPosts) return "Choose another post";
            if (t.angry) return Rules.CouncilAngryOnly;
            if (t.shipTo != 0) return Rules.CouncilShipWaits(FleetTraders.NameOf(t));
            var o = c.members[to]; if (o != null && (o.angry || o.shipTo != 0)) return FleetTraders.NameOf(o) + " can't change posts now";
            if (o == null && Reserved(region, to) >= 0) return "The post is given already";
            return null;
        }
        internal static string Move(int region, int from, int to)
        {
            string no = MoveRefusal(region, from, to); if (no != null) return no;
            var c = Of(region); int n = Rules.CouncilOnces;
            var a = c.members[from]; var b = c.members[to]; c.members[from] = b; c.members[to] = a;
            int owed = c.owed[from]; c.owed[from] = c.owed[to]; c.owed[to] = owed; int since = c.since[from]; c.since[from] = c.since[to]; c.since[to] = since;
            for (int q = 0; q < n; q++) { double x = c.once[from * n + q]; c.once[from * n + q] = c.once[to * n + q]; c.once[to * n + q] = x; }
            Changed(c, -1); Refresh(region);
            Notice.Show(FleetTraders.NameOf(a) + " is now the " + Rules.CouncilPostName(to) + (b != null ? ", " + FleetTraders.NameOf(b) + " the " + Rules.CouncilPostName(from) : ""));
            Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(a) + " moved from " + Rules.CouncilPostName(from) + " to " + Rules.CouncilPostName(to) + " in " + BookUI.RegionName(region) + (b != null ? ", changing places with " + FleetTraders.NameOf(b) : "") + ".");
            return null;
        }
        internal static int FireCoins(int region, int post)
        {
            var t = Member(region, post); int house = House(region); if (t == null || house == 0) return 0;
            double rate = MarketEntry.Fx.State.smooth[OfficeEntry.Office.Coin(house)];
            return Rules.CouncilCoins(SalaryGold(t), rate) * Rules.CouncilFireDays + (t.angry ? Rules.CouncilCoins(Rules.CouncilFirePrice, rate) : 0);
        }
        private static bool TreasuryHas(int region, int coins)
        {
            var s = OfficeEntry.Office.State; var fx = MarketEntry.Fx.State; Scratch();
            for (int cc = 0; cc < pot.Length; cc++) { pot[cc] = s.treasury[OfficeEntry.Office.TreasuryAt(s.treasury, region, cc)]; taken[cc] = 0; }
            return Rules.ClerkPay(pot, fx.smooth, fx.rates, OfficeEntry.Office.Coin(House(region)), coins, taken) >= coins;
        }
        internal static string FireRefusal(int region, int post)
        {
            var t = Member(region, post); if (t == null) return "Nobody in that post";
            if (t.shipTo != 0) return Rules.CouncilShipWaits(FleetTraders.NameOf(t));
            if (t.angry && House(region) != 0 && !TreasuryHas(region, FireCoins(region, post))) return "Not enough in the treasury";
            return null;
        }
        internal static string Fire(int region, int post)
        {
            string no = FireRefusal(region, post); if (no != null) return no;
            var c = Of(region); var t = c.members[post]; int house = House(region), stage = Rules.StageOf(t.opinion, t.angry), due = FireCoins(region, post);
            Clear(c, post);
            if (house != 0) OfficeEntry.OfficeFleet.Released(house, t, Rules.MoodLetGo, -1, "the Council Chamber", due, 0);
            for (int k = 0; k < c.members.Length; k++) if (c.members[k] != null) Jolt(c, k, Rules.OnceOthers, Rules.CouncilFireLoss(stage));
            Changed(c, -1);
            Notice.Show(FleetTraders.NameOf(t) + " was fired from the Council Chamber");
            Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(t) + " fired from the post of " + Rules.CouncilPostName(post) + " in " + BookUI.RegionName(region) + (stage == Rules.StageAngry ? ", Angry" : "") + "; " +
                Rules.TraderNumber(Math.Max(0, t.debt) * Gold, 1) + " gold of debt lost.");
            return null;
        }
        internal static List<string> WouldAnger(int region, int post, double others)
        {
            var list = new List<string>(); var c = Of(region); if (c == null) return list;
            for (int k = 0; k < c.members.Length; k++)
            {
                var o = c.members[k]; if (o == null || k == post || o.angry) continue;
                bool angry = false; Rules.CouncilJolt(Rules.OpinionExact(o), others, Lever(o, Rules.LeverSeatLow), Lever(o, Rules.LeverSeatHigh), c.once[k * Rules.CouncilOnces + Rules.OnceUnpaid], ref angry);
                if (angry) list.Add(FleetTraders.NameOf(o));
            }
            return list;
        }
        internal static double Present(TraderState t) => t == null ? double.NaN : Rules.DealCoverKept(t.dealEstimate, t.share, t.wage * Gold, t.dealCosts);
        internal static string SwapRefusal(int region, int post, int ship)
        {
            var t = Member(region, post); if (t == null) return "Nobody in that post";
            if (t.angry) return Rules.CouncilAngryOnly;
            if (t.shipTo != 0) return Rules.CouncilShipWaits(FleetTraders.NameOf(t));
            var s = World.State?.office; if (s?.fleetHouse == null || ship < 0 || ship >= OfficeEntry.OfficeFleet.Ships.Count || ship >= s.fleetHouse.Length) return "No ship";
            if (OfficeEntry.Office.Region(s.fleetHouse[ship]) != region) return "Not a ship of " + BookUI.RegionName(region);
            var y = FleetTraders.Of(ship);
            if (y != null) { string no = SeatRefusal(y); if (no != null) return no; }
            if (FleetTraders.SwapOf(ship) != null) return FleetTraders.Pending(ship);
            if (OfficeEntry.OfficeFleet.Allowed(s.fleetHull[ship], t).Length == 0) return Rules.ChangeRouteRefused(FleetTraders.NameOf(t), false);
            return null;
        }
        internal static DealOffer Offer(int region, int post, int ship, int kind, float share, double wage)
        {
            var t = Member(region, post);
            return OfficeEntry.OfficeFleet.OfferAt(OfficeEntry.OfficeFleet.SeatOf(ship), t, true, kind, share, wage, Present(t));
        }
        internal static string Swap(int region, int post, int ship, int kind, float share, double wage, double hour)
        {
            string no = SwapRefusal(region, post, ship); if (no != null) return no;
            var t = Member(region, post); var o = Offer(region, post, ship, kind, share, wage);
            if (o.Refusal != null) return o.Refusal;
            if (!o.Accepted) return o.Floor ? Rules.DealFloorRefused(FleetTraders.NameOf(t), o.Accept) : FleetTraders.NameOf(t) + " refuses the contract";
            var ships = OfficeEntry.OfficeFleet.Ships; var y = FleetTraders.Of(ship); string name = World.State.office.fleetName[ship];
            t.shipTo = ships[ship].id; t.nextKind = kind; t.nextShare = o.Share; t.nextWage = o.Wage / Gold; t.nextEstimate = o.Estimate; t.nextCosts = o.Costs; t.shipMove = o.Opinion - t.opinion;
            if (y != null) y.postTo = post + 1;
            Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(t) + ", the " + Rules.CouncilPostName(post) + ", signed for " + name + ": " + OfficeEntry.OfficeFleet.RouteName(kind, region) + ", the office's share " +
                Rules.PercentText(o.Share * 100) + "%, a wage of " + Rules.TraderNumber(o.Wage, 1) + " gold a day (cover " + Rules.TraderNumber(o.Cover, 3) + ", score " + Rules.TraderNumber(o.Score.Sum, 2) + ", opinion " + o.Opinion + ")" +
                (y != null ? "; " + FleetTraders.NameOf(y) + " takes the post." : "."));
            if (y == null || ships[ship].destination < 0) SwapNow(ship, hour);
            else Notice.Show(FleetTraders.NameOf(t) + " takes over " + name + " and " + FleetTraders.NameOf(y) + " the post after its next sale");
            return null;
        }
        private static int BoundTo(int region, int id, out CouncilState c)
        {
            c = Of(region); if (c?.members == null || id == 0) return -1;
            for (int k = 0; k < c.members.Length; k++) if (c.members[k] != null && c.members[k].shipTo == id) return k;
            return -1;
        }
        internal static void AtSale(int ship, double hour) => SwapNow(ship, hour);
        private static void SwapNow(int ship, double hour)
        {
            var s = OfficeEntry.Office.State; var ships = OfficeEntry.OfficeFleet.Ships; if (ship < 0 || ship >= ships.Count || s.fleetHouse == null) return;
            int region = OfficeEntry.Office.Region(s.fleetHouse[ship]), post = BoundTo(region, ships[ship].id, out var c);
            var y = FleetTraders.Of(ship);
            if (post < 0) { if (y != null && y.postTo > 0) { y.postTo = 0; Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(y) + "'s post called off: no councilor waits for " + s.fleetName[ship] + "."); } return; }
            var t = c.members[post];
            if (t.angry || y != null && (y.angry || y.postTo != post + 1))
            {
                t.shipTo = 0; t.shipMove = 0; if (y != null) y.postTo = 0;
                string angry = FleetTraders.NameOf(t.angry || y == null ? t : y), pair = FleetTraders.NameOf(t) + (y != null ? " and " + FleetTraders.NameOf(y) : "");
                Notice.Show("The swap of " + pair + " is called off: " + angry + " is Angry");
                Plugin.Log?.LogInfo("Trade office: the swap of " + pair + " for " + s.fleetName[ship] + " called off at the sale: " + angry + " is Angry.");
                return;
            }
            Clear(c, post);
            for (int k = 0; k < c.members.Length; k++) if (c.members[k] != null) Jolt(c, k, Rules.OnceOthers, -Rules.CouncilOthersOut);
            double move = t.shipMove; int kind = t.nextKind; float share = t.nextShare; double wage = t.nextWage, estimate = t.nextEstimate, costs = t.nextCosts;
            Quiet(t);
            t.next = true; t.nextKind = kind; t.nextShare = share; t.nextWage = wage; t.nextEstimate = estimate; t.nextCosts = costs;
            t.since = t.left = hour; t.stoppedHours = t.angryHours = 0; t.carry = t.carryDays = 0; t.angry = false; t.warned = false;
            s.fleetTrader[ship] = t; s.fleetSwap[ship] = null; VisibleTraderEntry.VisibleTraders.Redress(ship);
            int day = GameState.day; double before = Rules.OpinionExact(t);
            Rules.OpinionSet(t, Math.Max(Rules.DealAngryAt, Math.Max(-100, Math.Min(100, before + move)))); t.contracts++;
            if (Math.Abs(Rules.OpinionExact(t) - before) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodContract, Rules.OpinionExact(t) - before, 0, false);
            OfficeEntry.OfficeFleet.Effect(ship, t, hour);
            before = Rules.OpinionExact(t); Rules.OpinionAdd(t, -Rules.CouncilSwapped); OfficeEntry.OfficeFleet.Angered(ship, t);
            t.moods = Rules.MoodPush(t.moods, day, Rules.MoodCouncil, Rules.OpinionExact(t) - before, post, false);
            if (y == null || !Seat(y, region, post)) Changed(c, -1);
            Notice.Show(FleetTraders.NameOf(t) + " left the Council Chamber for " + s.fleetName[ship]);
            Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(t) + " left the post of " + Rules.CouncilPostName(post) + " for " + s.fleetName[ship] + " on day " + day + ", opinion " + Rules.TraderNumber(Rules.OpinionExact(t), 2) +
                (t.angry ? ", Angry" : "") + (y != null ? "; " + FleetTraders.NameOf(y) + " took the post." : "; the post is empty."));
        }
        internal static void ShipGone(int ship)
        {
            var s = World.State?.office; var ships = OfficeEntry.OfficeFleet.Ships; if (s?.fleetHouse == null || ship < 0 || ship >= ships.Count || ship >= s.fleetHouse.Length) return;
            var y = FleetTraders.Of(ship); if (y != null) y.postTo = 0;
            int post = BoundTo(OfficeEntry.Office.Region(s.fleetHouse[ship]), ships[ship].id, out var c); if (post < 0) return;
            var t = c.members[post]; t.shipTo = 0; t.shipMove = 0;
            Notice.Show(FleetTraders.NameOf(t) + "'s move to " + s.fleetName[ship] + " is called off: the ship left the fleet");
        }
        internal static string Give(int region, int post, int coin, int coins)
        {
            var c = Of(region); var t = Member(region, post); var s = World.State?.office;
            if (c == null || t == null || s == null) return "Nobody in that post";
            if (!Rules.RegionIndex(coin)) return "No such coin";
            if (coins <= 0) return "Type an amount";
            int at = OfficeEntry.Office.TreasuryAt(s.treasury, region, coin), day = GameState.day, house = House(region); double rate = MarketEntry.Fx.State.smooth[coin];
            if (!(rate > 0)) return "No such coin";
            if (s.treasury[at] < coins) return "Not enough in the treasury";
            Rules.GiftSplit(coins, rate, t.debt, 0, out int toDebt, out _, out int toPurse);
            s.treasury[at] -= coins - toDebt; t.debt = Math.Max(0, t.debt - toDebt / rate); if (t.debt < 1e-9) t.debt = 0;
            OfficeEntry.OfficeFleet.Purse(t); t.purse[coin] = (int)Math.Min(int.MaxValue, (long)t.purse[coin] + toPurse);
            if (house != 0) { OfficeEntry.OfficeRecords.Add(house, RecordKind.Given, coin, -coins); OfficeEntry.OfficeRecords.Add(house, RecordKind.Repaid, coin, toDebt); }
            if (t.giftFrom <= 0 || day - (t.giftFrom - 1) >= Rules.GiftWindow) { t.giftFrom = day + 1; t.giftPoints = 0; }
            double add = Math.Min(Rules.CouncilGiftPoints(coins / rate * Gold), Rules.GiftLeft(day, t.giftFrom, t.giftPoints)), before = Rules.OpinionExact(t);
            if (add > 0) { t.giftPoints += add; Jolt(c, post, Rules.OnceGift, add); }
            for (int k = 0; k < c.members.Length; k++)
            {
                var o = c.members[k]; if (o == null || k == post) continue;
                double half = Lever(o, Rules.LeverSeatGift), envy = Lever(o, Rules.LeverSeatEnvy);
                if (half > 0 && add > 0) Jolt(c, k, Rules.OnceGift, add * half);
                if (envy > 0) Jolt(c, k, Rules.OnceEnvy, -envy);
            }
            Notice.Show("You gave " + FleetTraders.NameOf(t) + " " + coins.ToString("N0") + " " + PlayerGold.GetCurrencyName(coin));
            Plugin.Log?.LogInfo("Trade office: " + coins + " " + PlayerGold.GetCurrencyName(coin) + " given to " + FleetTraders.NameOf(t) + ", the " + Rules.CouncilPostName(post) + " (" + toDebt + " to the debt); opinion +" +
                Rules.TraderNumber(Rules.OpinionExact(t) - before, 2) + ".");
            return null;
        }
        internal static int GiftMost(int region, int post, int coin)
        {
            var t = Member(region, post); if (t == null || !Rules.RegionIndex(coin)) return 0;
            return Math.Min(Math.Max(0, OfficeEntry.Office.Treasury(region, coin)), Rules.CouncilGiftCoins(Rules.GiftLeft(GameState.day, t.giftFrom, t.giftPoints), MarketEntry.Fx.State.smooth[coin]));
        }
        internal static void Share(int region, int house, int coin, double profit, int paid)
        {
            if (region < 0 || !Rules.RegionIndex(coin)) return;
            double rate = MarketEntry.Fx.State.smooth[coin]; if (!(rate > 0)) return;
            var c = Get(region); int day = GameState.day; Roll(c, day);
            int members = Members(c), took = 0; var s = OfficeEntry.Office.State; int at = OfficeEntry.Office.TreasuryAt(s.treasury, region, coin);
            if (members > 0 && profit > 0 && paid > 0)
            {
                var each = new int[members]; took = Rules.CouncilCuts(members, profit, rate, Math.Min(paid, Math.Max(0, s.treasury[at])), each);
                s.treasury[at] -= took; int n = 0;
                for (int k = 0; k < c.members.Length; k++)
                {
                    var t = c.members[k]; if (t == null) continue;
                    OfficeEntry.OfficeFleet.Purse(t); t.purse[coin] = (int)Math.Min(int.MaxValue, (long)t.purse[coin] + each[n++]);
                }
                OfficeEntry.OfficeRecords.Add(house, RecordKind.CouncilShare, coin, -took);
            }
            Rules.SumAdd(c.sums, 0, day, Rules.CouncilCutValue(profit, paid / rate, members));
            Rules.SumAdd(c.cuts, 0, day, took / rate);
            if (took > 0) Plugin.Log?.LogInfo("Trade office: " + members + " councilors of " + BookUI.RegionName(region) + " took " + took + " " + PlayerGold.GetCurrencyName(coin) + " of the office's share of a trip of " +
                Rules.TraderNumber(profit * Gold, 1) + " gold profit.");
        }
        private static void Leave(CouncilState c, int post, int house)
        {
            var t = c.members[post]; int region = c.region; string where = BookUI.RegionName(region), name = FleetTraders.NameOf(t);
            Clear(c, post); Changed(c, -1);
            Revenge(c, post, house, name);
            Notice.Show(Rules.CouncilRevengeNotice(post, name, FleetTraders.Woman(t), where, Rules.CouncilBanText(post == Rules.PostShipwright ? c.yardBan : c.saleBan, GameState.day)));
            Plugin.Log?.LogInfo("Trade office: " + name + ", the " + Rules.CouncilPostName(post) + " of " + where + ", left at " + Rules.OpinionLeaveAt + " on day " + GameState.day + ", " +
                Rules.TraderNumber(Math.Max(0, t.debt) * Gold, 1) + " gold of debt lost.");
        }
        private static void Revenge(CouncilState c, int post, int house, string name)
        {
            int region = c.region, day = GameState.day;
            if (post == Rules.PostChancellor) { c.saleBan = day + Rules.CouncilBanDays; c.saleBy = name; }
            else if (post == Rules.PostShipwright) { c.yardBan = day + Rules.CouncilBanDays; c.yardBy = name; }
            else if (post == Rules.PostSpeaker)
            {
                int level = MarketEntry.Reputations.Level(region);
                MarketEntry.Reputations.Change(MarketEntry.Reputations.Required(region, Rules.CouncilLevelAfter(level)) - MarketEntry.Reputations.Points(region), region);
            }
            else if (post == Rules.PostTreasurer)
            {
                var s = OfficeEntry.Office.State;
                for (int coin = 0; coin < Content.RegionCount; coin++)
                {
                    int at = OfficeEntry.Office.TreasuryAt(s.treasury, region, coin), gone = Rules.CouncilTaken(s.treasury[at]); if (gone <= 0) continue;
                    s.treasury[at] -= gone; OfficeEntry.OfficeRecords.Add(house, RecordKind.CouncilTaken, coin, -gone);
                }
            }
            else if (post == Rules.PostWarden)
                foreach (var row in MarketEntry.Supply.ManagedRows()) if (Rules.Account(row.Port, row.Region) == region) MarketEntry.Economy.Cut(row.Port);
        }
        private static void Dissolve(CouncilState c, string why)
        {
            for (int k = 0; k < c.members.Length; k++)
            {
                var t = c.members[k]; if (t == null) continue;
                Clear(c, k);
                Plugin.Log?.LogInfo("Trade office: " + FleetTraders.NameOf(t) + " left the post of " + Rules.CouncilPostName(k) + " in " + BookUI.RegionName(c.region) + ": " + why + ".");
            }
            Notice.Show("The council of " + BookUI.RegionName(c.region) + " broke up: " + why);
        }
        internal static void Bankruptcy(int region)
        {
            var s = World.State?.office; if (s?.council == null) return;
            for (int r = 0; r < s.council.Length; r++) if ((region < 0 || r == region) && s.council[r] != null && Members(s.council[r]) > 0) Dissolve(s.council[r], "the offices closed");
        }
        internal static bool SaleBanned(int region) { var c = Of(region); return c != null && Rules.CouncilBanned(c.saleBan, GameState.day); }
        internal static bool YardBanned(int region) { var c = Of(region); return c != null && Rules.CouncilBanned(c.yardBan, GameState.day); }
        internal static string SaleBan(int region) { var c = Of(region); return Rules.CouncilRevengeNotice(Rules.PostChancellor, c?.saleBy, false, BookUI.RegionName(region), Rules.CouncilBanText(c?.saleBan ?? 0, GameState.day)); }
        internal static string YardBan(int region) { var c = Of(region); return Rules.CouncilRevengeNotice(Rules.PostShipwright, c?.yardBy, false, BookUI.RegionName(region), Rules.CouncilBanText(c?.yardBan ?? 0, GameState.day)); }
    }

    internal static class CouncilSea
    {
        private static readonly HarmonyLib.AccessTools.FieldRef<RegionBlender, Region> target = HarmonyLib.AccessTools.FieldRefAccess<RegionBlender, Region>("currentTargetRegion");
        internal static int Sea() { var b = RegionBlender.instance; var r = b ? target(b) : null; return r ? (int)r.portRegion : -1; }
        internal static float Wear() => Council.Worn(Sea());
        internal static float WearDay() => Wear();
        internal static float CaulkDay() { float w = Wear(); return w == 1f ? Rules.CaulkDay : (float)Math.Pow(Rules.CaulkDay, w); }
    }
    [HarmonyLib.HarmonyPatch(typeof(BoatDamage), nameof(BoatDamage.DailyDamage))] internal static class CouncilWearPatch
    {
        internal static IEnumerable<HarmonyLib.CodeInstruction> Transpiler(IEnumerable<HarmonyLib.CodeInstruction> instructions)
        {
            var code = instructions.ToList(); int day = -1, caulk = -1, found = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode != System.Reflection.Emit.OpCodes.Ldc_R4) continue; float v = (float)code[i].operand;
                if (v == 1f && i + 2 < code.Count && code[i + 1].opcode == System.Reflection.Emit.OpCodes.Add && code[i + 2].opcode.Name.StartsWith("stloc", StringComparison.Ordinal)) { day = i; found++; }
                else if (v == Rules.CaulkDay) { caulk = i; found++; }
            }
            if (found != 2 || day < 0 || caulk < 0) { Plugin.Log?.LogWarning("The Master Shipwright can't change the ship's wear: the game's daily wear isn't the one this mod knows."); return code; }
            Swap(code[day], nameof(CouncilSea.WearDay)); Swap(code[caulk], nameof(CouncilSea.CaulkDay)); return code;
        }
        private static void Swap(HarmonyLib.CodeInstruction c, string call) { c.opcode = System.Reflection.Emit.OpCodes.Call; c.operand = HarmonyLib.AccessTools.Method(typeof(CouncilSea), call); }
    }
    internal static class CouncilStorms
    {
        internal const string BetterStorm = "DogEggz.BetterStorm";
        internal static float Factor() => CouncilSea.Sea() == Council.StormRegion ? Council.StormReach : 1f;
        internal static float Scaled(float range) => range * Factor();
        internal static void Install(HarmonyLib.Harmony harmony)
        {
#pragma warning disable SW016
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(BetterStorm, out var info) || info.Instance == null) { harmony.Patch(HarmonyLib.AccessTools.Method(typeof(WanderingStorm), "Update"), transpiler: new HarmonyLib.HarmonyMethod(typeof(CouncilStorms), nameof(Range))); return; }
#pragma warning restore SW016
            var field = HarmonyLib.AccessTools.Field(info.Instance.GetType().Assembly.GetType("BetterStorm.BetterStormPlugin"), "ResetRangeFactor");
            if (field == null || !field.IsStatic || field.FieldType != typeof(Func<float>)) { Plugin.Log?.LogInfo("Better Storm: a Shaman councilor can't keep the storms farther away; this Better Storm has no range factor."); return; }
            field.SetValue(null, (Func<float>)Factor); Plugin.Log?.LogInfo("Better Storm: a Shaman councilor keeps the storms farther away in Emerald's sea.");
        }
        internal static IEnumerable<HarmonyLib.CodeInstruction> Range(IEnumerable<HarmonyLib.CodeInstruction> instructions)
        {
            int count = 0;
            foreach (var c in instructions)
            {
                yield return c; if (c.opcode != System.Reflection.Emit.OpCodes.Ldc_R4 || (float)c.operand != Rules.StormRange) continue;
                count++; yield return new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Call, HarmonyLib.AccessTools.Method(typeof(CouncilStorms), nameof(Scaled)));
            }
            if (count != 1) throw new InvalidOperationException("The storms' range changed");
        }
    }
    [HarmonyLib.HarmonyPatch(typeof(ShipyardDocuments), nameof(ShipyardDocuments.OnActivate))] internal static class CouncilYardPatch
    {
        static bool Prefix(ShipyardDocuments __instance, bool __runOriginal)
        {
            if (!__runOriginal || !World.Ready || !__instance || !__instance.shipyard || GameState.currentShipyard || __instance.shipyard.GetBoatsInTriggerCount() != 1) return true;
            int region = MarketEntry.Reputations.Location(__instance.shipyard, __instance.shipyard.region);
            if (!Council.YardBanned(region)) return true;
            Notice.Show(Council.YardBan(region));
            return false;
        }
    }
}
