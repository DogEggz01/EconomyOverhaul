using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public static int CoinClamp(int coin) => Mathf.Clamp(coin, 0, Content.RegionCount - 1);
        public static bool OfficeLeavesOut(int good) => Content.Good(good)?.NoOffice == true;
        public const int OfficeLevel = 6;
        public static int OfficePrice(int housePrice) => Math.Max(1, (int)Math.Ceiling(housePrice * .1));
        public const float ClerkTurnRate = 60f;
        public static float ClerkTurn(float yaw, int dir, float seconds)
        {
            float y = (yaw + Math.Sign(dir) * ClerkTurnRate * Math.Max(0f, seconds)) % 360f;
            return y < 0f ? y + 360f : y;
        }
        public static Quaternion ClerkFacing(float yaw)
        {
            double h = yaw * Math.PI / 360.0;
            return new Quaternion(0f, (float)Math.Sin(h), 0f, (float)Math.Cos(h));
        }
        public const float ClerkMoveHintSeconds = 5f;
        public static string ClerkMoveHint(string place, string cancel, string turnLeft, string turnRight) =>
            "Aim at where clerk stand. Left click" + (place != null ? " or " + place : "") + " to place. " +
            (turnLeft != null && turnRight != null ? turnLeft + "/" + turnRight + " to rotate. " : turnLeft != null ? turnLeft + " to rotate. " : turnRight != null ? turnRight + " to rotate. " : "") +
            "Right click" + (cancel != null ? " or " + cancel : "") + " to cancel.";
        public static readonly string[][] ClerkGreetings = {
            new[] {
                "Boss, thank the winds you are here. The fleet is close to open revolt over its contracts. Will you hear the news?",
                "Boss. I will be plain: your traders are furious, and I fear for the ships. Shall I report?",
                "At last, Boss. The traders curse this office in every tavern, and I cannot calm them. Shall I report?",
                "Boss, the office is in trouble. The fleet's anger grows by the day, and letters will not mend it. Shall I go on?",
                "Welcome back, Boss, though the quay will not say the same. The traders want new terms, and soon. Shall I report?",
                "Boss. I have kept the books, but I cannot keep the peace. The traders have had enough. Shall I report?" },
            new[] {
                "Good day, Boss. The books are in order, but I hear grumbling on the quay about the contracts. Shall I report?",
                "Welcome back, Boss. I must tell you the traders are not happy with their terms. Shall I report the rest?",
                "Boss. Complaints about pay have reached my desk more than once this week. Would you hear the news?",
                "At your service, Boss. The fleet sails, though with long faces and light purses. Shall I report?",
                "Boss, a word of caution: the traders mutter that this office takes too much. Shall I go on?",
                "Good to see you, Boss. The traders' patience is wearing thin. I would look at their contracts soon. Shall I report?" },
            new[] {
                "Good day, Boss. The books are in order. The traders do their work and say little. Shall I report?",
                "Welcome back, Boss. Nothing to complain of, nothing to celebrate. The fleet sails. Shall I report?",
                "Boss. The traders are content enough, though none would call their terms generous. Would you hear the news?",
                "At your service, Boss. The fleet keeps to its routes and its contracts. Shall I report?",
                "Good to see you, Boss. The office runs, and the traders have no strong word either way. Shall I go on?",
                "Boss. All is in order. A better trader contract would improve the fleet's spirits. Shall I report?" },
            new[] {
                "Good day, Boss. The books are in order and the office is at your service. Shall I report?",
                "Welcome back, Boss. The ledgers are balanced and I have kept watch on the harbour. Shall I report?",
                "Ah, Boss! I have letters from the morning tide and news from the quay. Would you hear it?",
                "At your service, Boss. Nothing has left this harbour without me noting it. Shall I report?",
                "Good to see you, Boss. The office runs smoothly, and I have news of ships and markets. Shall I go on?",
                "Boss, a pleasure. The clerks of the other offices keep me well informed. Shall I report?" } };
        public static string[] ClerkGreetingsOf(int stage) => ClerkGreetings[stage < 0 || stage >= StageHappy ? StageHappy : stage];
        public static int ClerkStage(int sum, int count) => count > 0 ? StageOf(sum / count, false) : -1;
        public const string ClerkWarnReply = "I'll see to it.";
        public static string ClerkWarnOne(string trader, string ship, string port, bool woman) =>
            "Urgent news first, Boss: " + trader + " of the " + ship + " has stopped trading and lies at " + port + ". " + (woman ? "She" : "He") + " demands new terms, and " + (woman ? "her" : "his") +
            " temper grows worse by the day. See to " + TraderHim(woman) + " at the office's papers before " + TraderHe(woman) + " sails off with the ship.";
        public static string ClerkWarnMany(int count, string list) =>
            "Urgent news first, Boss: " + count + " of your traders have stopped trading and demand new terms: " + list + ". Their tempers grow worse by the day. See to them before a ship is lost.";
        public const int TreasuryPrice = 100, ClerkPrice = 50, CartPrice = 100, CooperationPrice = 500, CrewPrice = 100, FleetPrice = 500, ItemsPrice = 500;
        public const int WharfPrice = 1500, DevelopmentPrice = 1000;
        public static bool WharfHouse(int house) => Content.House(house)?.Wharf != null;
        public static int FleetLeavePay(int hullPrice, bool kept) => kept ? 0 : (int)Math.Floor(hullPrice * .8);
        public static readonly double ClerkSalaryValue = 1 / MarketEntry.FxRules.Gold;
        public static int ClerkSalary(double dailyRate) => Math.Max(1, (int)Math.Round(ClerkSalaryValue * dailyRate));
        public const int ClerkOwedDays = 30;
        public const int ClerkAnew = -1;
        public static bool ClerkAsDude(int saved) => saved >= 0;
        public static int ClerkSaved(int pick) => -2 - pick;
        public static int ClerkPicked(int saved) => saved <= -2 ? -2 - saved : -1;
        public static int ClerkKept(int saved) => saved > 0 ? saved - 1 : ClerkPicked(saved);
        public static bool OfficeAbsent(bool inStock, float production) => !inStock && !(production > 0f);
        public static string Tally(string tally, int index, int add)
        {
            var d = ReadTally(tally); d[index] = (d.TryGetValue(index, out var c) ? c : 0) + add;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            return string.Join(" ", d.Select(kv => kv.Key.ToString(ic) + ":" + kv.Value.ToString(ic)).ToArray());
        }
        public const double WharfUpkeep = .5;
        public static bool WharfBerthFor(bool fleetShip, int destination, int origin, int port, IEnumerable<int> wharfPorts) =>
            fleetShip && destination < 0 && origin == port && port >= 0 && wharfPorts != null && wharfPorts.Contains(port);
        internal static readonly string[] WharfFreeLines = { "hull cleaning", "hull repair", "sail repair", "shipyard fee", "paint frame", "paint hull", "paint cabin", "paint roof", "paint masts" };
        internal static readonly string[] CouncilYardLines = { "hull cleaning", "hull repair", "sail repair" };
        public static int FreeAtWharf(IList<string> lines, IList<string[]> changed = null) => CutLines(lines, WharfFreeLines, 1, changed, out _);
        public static int CutLines(IList<string> lines, IList<string> names, double part, IList<string[]> changed, out int whole)
        {
            int off = 0; whole = 0;
            for (int i = 0; lines != null && i < lines.Count; i++)
            {
                string line = lines[i]; int c = line != null ? line.IndexOf(": ", StringComparison.Ordinal) : -1;
                if (c <= 0 || !int.TryParse(line.Substring(0, c), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n)) continue;
                whole += n; if (n == 0 || names.IndexOf(line.Substring(c + 2)) < 0) continue;
                int left = n - (int)Math.Round(n * Math.Max(0, Math.Min(1, part))); if (left == n) continue;
                string free = left.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": " + line.Substring(c + 2);
                off += n - left; lines[i] = free; changed?.Add(new[] { line, free });
            }
            return off;
        }
        public static string OrderTotalLine(int total, string coin) => total < 0 ? "TOTAL: " + -total + " " + coin + " refund" : "TOTAL: " + total + " " + coin;
        public static Dictionary<int, int> ReadTally(string tally)
        {
            var d = new Dictionary<int, int>(); if (string.IsNullOrEmpty(tally)) return d;
            var ic = System.Globalization.CultureInfo.InvariantCulture; var style = System.Globalization.NumberStyles.Integer;
            foreach (var pair in tally.Split(' '))
            {
                int k = pair.IndexOf(':');
                if (k > 0 && int.TryParse(pair.Substring(0, k), style, ic, out int key) && int.TryParse(pair.Substring(k + 1), style, ic, out int n)) d[key] = (d.TryGetValue(key, out var c) ? c : 0) + n;
            }
            return d;
        }
        public static int Most(string tally, out int count)
        {
            count = 0; int best = -1;
            foreach (var kv in ReadTally(tally)) if (kv.Value > count) { count = kv.Value; best = kv.Key; }
            return best;
        }
        public const int SumDays = 30;
        private static int SumSlot(int day, int window) => (day % window + window) % window;
        private static int SumClamp(long v) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, v));
        public static void SumRoll(int[] sums, int at, int last, int day, int window = SumDays)
        {
            for (int d = last + 1; d <= day && d <= last + window; d++) sums[at + SumSlot(d, window)] = 0;
        }
        public static void SumAdd(int[] sums, int at, int day, double value, int window = SumDays) => sums[at + SumSlot(day, window)] = SumClamp(sums[at + SumSlot(day, window)] + (long)Math.Round(value));
        public static int SumRead(int[] sums, int at, int last, int today, int window = SumDays)
        {
            if (sums == null || at < 0 || at + window > sums.Length) return 0;
            long sum = 0;
            for (int d = Math.Max(today, last) - window + 1; d <= Math.Min(today, last); d++) sum += sums[at + SumSlot(d, window)];
            return SumClamp(sum);
        }
        public static int SumDaysFrom(int from, int today) => Math.Max(1, Math.Min(SumDays, today - from + 1));
        internal static int OfficeTripProfit(int coins, float share) => share > 0 ? (int)Math.Round(coins / (double)share) : coins;
        public const int TripNumbers = 33, TripProfit = 0, TripWage = 1, TripCrew = 2, TripSupplies = 3, TripUpkeep = 4, TripDues = 5, TripHours = 6, TripEvent = 7, TripEventCoins = 8, TripEventCrates = 9,
            TripFrom = 10, TripSoldIn = 11, TripCut = 12, TripKept = 13, TripWageDays = 14, TripPromised = 15, TripOpinion = 16, TripOpinionDeal = 17, TripOpinionLoad = 18, TripExperience = 19,
            TripOpinionTrip = 20, TripOpinionDebt = 21, TripOpinionUnpaid = 22, TripOpinionWaited = 23, TripOpinionCompany = 24, TripOpinionTalk = 25, TripOpinionHeld = 26, TripOpinionFade = 27,
            TripOpinionOmen = 28, TripOpinionRest = 29, TripLoad = 30, TripOpinionCosts = 31, TripTypical = 32, TripGoodFields = 4;
        private static bool TripSigned(int k) => k == TripProfit || k >= TripOpinion && k <= TripOpinionLoad || k >= TripOpinionTrip && k <= TripOpinionRest || k == TripOpinionCosts;
        private static uint TripCode(int k, int v) => TripSigned(k) ? (uint)((v << 1) ^ (v >> 31)) : k == TripHours ? (uint)(v + 1) : (uint)v;
        private static int TripValue(int k, uint u) => TripSigned(k) ? (int)(u >> 1) ^ -(int)(u & 1) : k == TripHours ? (int)u - 1 : (int)u;
        public static int TripDefault(int k) => k == TripHours ? -1 : 0;
        private static int VarSize(uint u) { int n = 1; while (u >= 0x80) { u >>= 7; n++; } return n; }
        private static int VarPut(byte[] b, int at, uint u) { while (u >= 0x80) { b[at++] = (byte)(u | 0x80); u >>= 7; } b[at++] = (byte)u; return at; }
        private static uint VarGet(byte[] b, ref int at)
        {
            uint u = 0;
            for (int shift = 0; at < b.Length && shift < 35; shift += 7) { byte x = b[at++]; u |= (uint)(x & 0x7F) << shift; if (x < 0x80) return u; }
            at = b.Length + 1; return 0;
        }
        private static int TripSkip(byte[] log, int at)
        {
            uint n = VarGet(log, ref at);
            for (uint k = 0; k < n && at <= log.Length; k++) VarGet(log, ref at);
            uint g = at <= log.Length ? VarGet(log, ref at) : 0;
            for (uint k = 0; k < g && at <= log.Length; k++) for (int f = 0; f < TripGoodFields; f++) VarGet(log, ref at);
            return at <= log.Length ? at : -1;
        }
        public static byte[] TripRecord(int[] numbers, int[] good, int[] crates, int[] cost, int[] sales)
        {
            int n = numbers?.Length ?? 0, g = good?.Length ?? 0;
            int[] order = g == 0 ? Array.Empty<int>() : Enumerable.Range(0, g).OrderByDescending(k => crates[k]).ThenByDescending(k => sales[k]).ThenBy(k => good[k]).ToArray();
            int size = VarSize((uint)n) + VarSize((uint)g);
            for (int k = 0; k < n; k++) size += VarSize(TripCode(k, numbers[k]));
            foreach (int k in order) size += VarSize((uint)good[k]) + VarSize((uint)crates[k]) + VarSize((uint)(cost[k] + 1)) + VarSize((uint)sales[k]);
            var r = new byte[size]; int at = VarPut(r, 0, (uint)n);
            for (int k = 0; k < n; k++) at = VarPut(r, at, TripCode(k, numbers[k]));
            at = VarPut(r, at, (uint)g);
            foreach (int k in order) { at = VarPut(r, at, (uint)good[k]); at = VarPut(r, at, (uint)crates[k]); at = VarPut(r, at, (uint)(cost[k] + 1)); at = VarPut(r, at, (uint)sales[k]); }
            return r;
        }
        public static byte[] TripLogged(byte[] log, byte[] record, int keep)
        {
            int end = 0;
            for (int kept = 0; log != null && kept < keep - 1 && end < log.Length; kept++) { int next = TripSkip(log, end); if (next < 0) break; end = next; }
            var r = new byte[record.Length + end];
            Array.Copy(record, r, record.Length); if (end > 0) Array.Copy(log, 0, r, record.Length, end);
            return r;
        }
        public static int TripAt(byte[] log, int r)
        {
            if (log == null || r < 0) return -1;
            int at = 0;
            for (int k = 0; k < r && at >= 0 && at < log.Length; k++) at = TripSkip(log, at);
            return at >= 0 && at < log.Length && TripSkip(log, at) >= 0 ? at : -1;
        }
        public static int TripCount(byte[] log)
        {
            int n = 0, at = 0;
            while (log != null && at >= 0 && at < log.Length) { at = TripSkip(log, at); if (at >= 0) n++; }
            return n;
        }
        public static int TripNumberCount(byte[] log, int r)
        {
            int at = TripAt(log, r); if (at < 0) return 0;
            uint n = VarGet(log, ref at); return at <= log.Length ? (int)Math.Min(n, int.MaxValue) : 0;
        }
        public static int TripNumber(byte[] log, int r, int k)
        {
            int at = TripAt(log, r); if (at < 0 || k < 0) return TripDefault(k);
            uint n = VarGet(log, ref at); if (at > log.Length || (uint)k >= n) return TripDefault(k);
            for (int j = 0; j < k; j++) VarGet(log, ref at);
            uint u = VarGet(log, ref at);
            return at <= log.Length ? TripValue(k, u) : TripDefault(k);
        }
        private static int TripGoodsAt(byte[] log, int r, out uint goods)
        {
            goods = 0; int at = TripAt(log, r); if (at < 0) return -1;
            uint n = VarGet(log, ref at);
            for (uint k = 0; k < n && at <= log.Length; k++) VarGet(log, ref at);
            if (at <= log.Length) goods = VarGet(log, ref at);
            if (at > log.Length) { goods = 0; return -1; }
            return at;
        }
        public static int TripGoods(byte[] log, int r) { TripGoodsAt(log, r, out uint goods); return (int)Math.Min(goods, int.MaxValue); }
        public static bool TripGood(byte[] log, int r, int g, out int good, out int crates, out int cost, out int sales)
        {
            good = -1; crates = 0; cost = -1; sales = 0;
            int at = TripGoodsAt(log, r, out uint goods); if (at < 0 || g < 0 || (uint)g >= goods) return false;
            for (int k = 0; k < g * TripGoodFields; k++) VarGet(log, ref at);
            uint a = VarGet(log, ref at), b = VarGet(log, ref at), c = VarGet(log, ref at), d = VarGet(log, ref at);
            if (at > log.Length) return false;
            good = (int)a; crates = (int)b; cost = (int)c - 1; sales = (int)d;
            return true;
        }
        public static FxExchange FlatExchange(double[] smooth, double[] live, int sold, int bought, int amount, bool requestBuy)
        {
            var q = new FxExchange { Error = "Choose currencies and an amount" };
            if (smooth == null || live == null || smooth.Length < Content.RegionCount || live.Length < Content.RegionCount || !Content.HasCurrency(sold) || !Content.HasCurrency(bought) || sold == bought || amount <= 0) return q;
            double a = smooth[sold], b = smooth[bought];
            if (!(a > 0) || !(b > 0)) { q.Error = "Currency runs out!"; return q; }
            double x = requestBuy ? Math.Ceiling(amount * a / b - 1e-9) : amount;
            if (x > int.MaxValue) { q.Error = "Amount exceeds wallet limit"; return q; }
            double gross = x * b / a, receipt = Math.Floor(gross + 1e-9);
            if (receipt < 1) { q.Error = "Amount too small"; return q; }
            if (receipt > int.MaxValue) { q.Error = "Amount exceeds wallet limit"; return q; }
            q.Valid = true; q.Error = null; q.Sold = (int)x; q.Received = (int)receipt; q.GrossReceived = gross; q.Fee = 0; q.SellRate = live[sold]; q.BuyRate = live[bought];
            return q;
        }

        public static readonly float[] OasisPathLine = { -26.628f, -93.229f, -21f, -101f, -20f, -127f, -6f, -157f, -6f, -191f, 18f, -230f, 29f, -241f, 41f, -262f, 43f, -266f,
            43f, -274f, 47f, -284f, 66.4647f, -320.456f };
        public const float OasisPathHalf = .9f, OasisPathSoft = .9f, OasisPathGrassOver = .45f, OasisPathStoneOver = .5f;
        public const float OasisPathJ = 32.4f;
        public const string OasisPathLayer = "Cobblestone Chaotic Red";
        public const int OasisPathGrid = 1024;
        public static float PathLength(IList<Vector2> p) { float s = 0f; for (int i = 1; i < p.Count; i++) s += (p[i] - p[i - 1]).magnitude; return s; }
        public static Vector2 PathAt(IList<Vector2> p, float s)
        {
            for (int i = 1; i < p.Count; i++) { float L = (p[i] - p[i - 1]).magnitude; if (s <= L || i == p.Count - 1) return Vector2.Lerp(p[i - 1], p[i], L > 0f ? Mathf.Clamp01(s / L) : 0f); s -= L; }
            return p.Count > 0 ? p[p.Count - 1] : Vector2.zero;
        }
        public static List<Vector2> PathFrom(IList<Vector2> p, float s0)
        {
            var r = new List<Vector2> { PathAt(p, s0) }; float s = 0f;
            for (int i = 1; i < p.Count; i++) { s += (p[i] - p[i - 1]).magnitude; if (s > s0 + .01f) r.Add(p[i]); }
            return r;
        }
        public static float PathAlong(IList<Vector2> p, float x, float z)
        {
            float best = float.MaxValue, along = 0f, s = 0f;
            for (int i = 1; i < p.Count; i++)
            {
                float x0 = p[i - 1].x, z0 = p[i - 1].y, dx = p[i].x - x0, dz = p[i].y - z0, L2 = dx * dx + dz * dz;
                float t = L2 > 0f ? Mathf.Clamp01(((x - x0) * dx + (z - z0) * dz) / L2) : 0f, ex = x0 + dx * t - x, ez = z0 + dz * t - z, d = ex * ex + ez * ez, L = (float)Math.Sqrt(L2);
                if (d < best) { best = d; along = s + t * L; }
                s += L;
            }
            return along;
        }
        public const float DoubledDistance = .05f, DoubledDegrees = 1f;
        public static List<int> Doubled(IList<int> kinds, IList<Vector3> places, IList<Quaternion> turns, IList<Vector3> scales)
        {
            var drop = new List<int>(); var kept = new List<int>();
            for (int i = 0; i < places.Count; i++)
            {
                bool twin = false;
                foreach (int k in kept)
                {
                    if (kinds[k] != kinds[i] || (places[k] - places[i]).magnitude > DoubledDistance || (scales[k] - scales[i]).magnitude > .005f) continue;
                    float dot = Math.Min(1f, Math.Abs(Quaternion.Dot(turns[k], turns[i])));
                    if (2f * (float)Math.Acos(dot) * Mathf.Rad2Deg <= DoubledDegrees) { twin = true; break; }
                }
                if (twin) drop.Add(i); else kept.Add(i);
            }
            return drop;
        }
        public static float PathDistance(IList<Vector2> p, float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 1; i < p.Count; i++)
            {
                float x0 = p[i - 1].x, z0 = p[i - 1].y, dx = p[i].x - x0, dz = p[i].y - z0, L2 = dx * dx + dz * dz;
                float t = L2 > 0f ? Mathf.Clamp01(((x - x0) * dx + (z - z0) * dz) / L2) : 0f, ex = x0 + dx * t - x, ez = z0 + dz * t - z;
                best = Math.Min(best, ex * ex + ez * ez);
            }
            return best == float.MaxValue ? best : (float)Math.Sqrt(best);
        }
        public static float PathWeight(float distance)
        {
            float d = distance - OasisPathHalf, w = d <= 0f ? 1f : Mathf.Clamp01(1f - d / OasisPathSoft);
            return w * w * (3f - 2f * w);
        }
        public static bool PaintCell(float[,,] a, int y, int x, int li, float w)
        {
            float was = a[y, x, li]; if (w <= was + .004f) return false;
            float k = was < .999f ? (1f - w) / (1f - was) : 0f; int L = a.GetLength(2);
            for (int l = 0; l < L; l++) a[y, x, l] = l == li ? w : a[y, x, l] * k;
            return true;
        }
        public static void TakeOff(float[,,] a, int y, int x, int li, float o, float[] mix)
        {
            int L = a.GetLength(2); float share = a[y, x, li] - o; if (share <= 0f) return;
            float s = 0f; for (int l = 0; l < L; l++) if (l != li) s += mix[l];
            for (int l = 0; l < L; l++) if (l != li) a[y, x, l] += s > 0f ? share * mix[l] / s : share / Math.Max(1, L - 1);
            a[y, x, li] = o;
        }
        public static float[,,] FinerGrid(float[,,] a)
        {
            int n = a.GetLength(0), L = a.GetLength(2), m = n * 2; var b = new float[m, m, L];
            for (int i = 0; i < m; i++)
            {
                float fi = (i + .5f) * .5f - .5f; int i0 = Math.Min(n - 1, Math.Max(0, (int)Math.Floor(fi))), i1 = Math.Min(n - 1, i0 + 1); float ti = Mathf.Clamp01(fi - i0);
                for (int j = 0; j < m; j++)
                {
                    float fj = (j + .5f) * .5f - .5f; int j0 = Math.Min(n - 1, Math.Max(0, (int)Math.Floor(fj))), j1 = Math.Min(n - 1, j0 + 1); float tj = Mathf.Clamp01(fj - j0);
                    float w00 = (1f - tj) * (1f - ti), w01 = tj * (1f - ti), w10 = (1f - tj) * ti, w11 = tj * ti;
                    for (int l = 0; l < L; l++) b[i, j, l] = a[i0, j0, l] * w00 + a[i0, j1, l] * w01 + a[i1, j0, l] * w10 + a[i1, j1, l] * w11;
                }
            }
            return b;
        }

        public const string WharfYardName = "trade office wharf yard", YardOwn = "this mod's own wharf yard", YardEmpty = "no sails or no colours";
        public static readonly string[] YardSources = { "shipyard Al'Ankh", "shipyard E DragonCliffs", "shipyard Aestrin" };
        public static string YardSkip(string name, int sails, int colours) =>
            name != null && name.StartsWith(WharfYardName, StringComparison.Ordinal) ? YardOwn : sails <= 0 || colours <= 0 ? YardEmpty : null;
        public static bool YardSource(int region, string name, string stored) =>
            region >= 0 && !string.IsNullOrEmpty(name) && (region < YardSources.Length ? name == YardSources[region] : stored == null || name == stored);
        public static bool SameSails<T>(IList<T> yard, IList<T> all, IList<int> slots, Func<T, T, bool> same)
        {
            if (yard == null || all == null || slots == null || same == null || yard.Count != slots.Count) return false;
            for (int i = 0; i < slots.Count; i++) if (slots[i] < 0 || slots[i] >= all.Count || !same(yard[i], all[slots[i]])) return false;
            return true;
        }
        public static bool SameNumbers(IList<int> a, IList<int> b) => a != null && b != null && a.SequenceEqual(b);
        private static string Numbers(IEnumerable<int> list) => string.Join(" ", list.Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        public static string YardLine(int region, string name, IList<int> sails, IList<int> colours)
        {
            if (region < 0 || string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '|', '\r', '\n' }) >= 0 || sails == null || sails.Count == 0 || colours == null || colours.Count == 0 || sails.Concat(colours).Any(n => n < 0)) return null;
            return region.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + name + "|" + Numbers(sails) + "|" + Numbers(colours);
        }
        public static bool ReadYardLine(string line, out int region, out string name, out int[] sails, out int[] colours)
        {
            region = -1; name = null; sails = colours = null;
            var parts = (line ?? "").TrimEnd('\r', '\n').Split('|');
            if (parts.Length != 4 || parts[1].Length == 0) return false;
            var ic = System.Globalization.CultureInfo.InvariantCulture; var style = System.Globalization.NumberStyles.Integer;
            int[] Read(string text)
            {
                var l = new List<int>();
                foreach (string p in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { if (!int.TryParse(p, style, ic, out int n) || n < 0) return null; l.Add(n); }
                return l.Count > 0 ? l.ToArray() : null;
            }
            if (!int.TryParse(parts[0], style, ic, out int r) || r < 0) return false;
            var s = Read(parts[2]); var c = Read(parts[3]);
            if (s == null || c == null) return false;
            region = r; name = parts[1]; sails = s; colours = c;
            return true;
        }
        public static string YardChange(IList<int> wasSails, IList<int> sails, IList<int> wasColours, IList<int> colours)
        {
            string text = sails.Count + " sails";
            if (wasSails == null) text += " (no list before)";
            else if (SameNumbers(wasSails, sails)) text += " (unchanged)";
            else
            {
                var added = sails.Except(wasSails).ToList(); var removed = wasSails.Except(sails).ToList();
                text += " (was " + wasSails.Count + (added.Count == 0 && removed.Count == 0 ? ", the same sails in another order" : "; added " + (added.Count > 0 ? Numbers(added) : "none") + "; removed " + (removed.Count > 0 ? Numbers(removed) : "none")) + ")";
            }
            return text + ", colours " + Numbers(colours) + (wasColours == null ? " (no list before)" : SameNumbers(wasColours, colours) ? " (unchanged)" : " (were " + Numbers(wasColours) + ")");
        }
    }

    internal static class OfficeEntry
    {
        internal static class Office
        {
            internal static void Bankruptcy(int region) => global::EconomyOverhaul.Office.Bankruptcy(region);
            internal static OfficeState State => global::EconomyOverhaul.Office.State;
            internal static int Region(int house) => global::EconomyOverhaul.Office.Region(house);
            internal static int HouseAt(Port port) => global::EconomyOverhaul.Office.HouseAt(port);
            internal static PurchasableBoat HouseBoat(int house) => global::EconomyOverhaul.Office.HouseBoat(house);
            internal static bool Any => global::EconomyOverhaul.Office.Any;
            internal static bool Enabled => global::EconomyOverhaul.Office.Enabled;
            internal static bool Live(int house) => global::EconomyOverhaul.Office.Live(house);
            internal static bool Has(int house, OfficeUpgrade u) => global::EconomyOverhaul.Office.Has(house, u);
            internal static bool Working(int house, OfficeUpgrade u) => global::EconomyOverhaul.Office.Working(house, u);
            internal static int Wages(int house) => global::EconomyOverhaul.Office.Wages(house);
            internal static int[] Houses => global::EconomyOverhaul.Office.Houses;
            internal static int Bits(int house) => global::EconomyOverhaul.Office.Bits(house);
            internal static int Coin(int house) => global::EconomyOverhaul.Office.Coin(house);
            internal static string Name(int house) => global::EconomyOverhaul.Office.Name(house);
            internal static global::EconomyOverhaul.Office.UpgradeInfo[] ListedAt(int house) => global::EconomyOverhaul.Office.ListedAt(house);
            internal static string UpgradeRefusal(int house, OfficeUpgrade u) => global::EconomyOverhaul.Office.UpgradeRefusal(house, u);
            internal static bool Buy(int house, OfficeUpgrade u) => global::EconomyOverhaul.Office.Buy(house, u);
            internal static int DevelopPrice(int house, int port) => global::EconomyOverhaul.Office.DevelopPrice(house, port);
            internal static string DevelopRefusal(int house, int port) => global::EconomyOverhaul.Office.DevelopRefusal(house, port);
            internal static bool Develop(int house, int port) => global::EconomyOverhaul.Office.Develop(house, port);
            internal static int Salary(int house) => global::EconomyOverhaul.Office.Salary(house);
            internal static int OwedDays(int house) => global::EconomyOverhaul.Office.OwedDays(house);
            internal static string PayWages(int house) => global::EconomyOverhaul.Office.PayWages(house);
            internal static int ClerkFunds(int house) => global::EconomyOverhaul.Office.ClerkFunds(house);
            internal static int Treasury(int region, int coin) => global::EconomyOverhaul.Office.Treasury(region, coin);
            internal static int TreasuryRegions => global::EconomyOverhaul.Office.TreasuryRegions;
            internal static int TreasuryAt(int[] a, int region, int coin) => global::EconomyOverhaul.Office.TreasuryAt(a, region, coin);
            internal static string Move(int house, int coin, int amount, bool deposit) => global::EconomyOverhaul.Office.Move(house, coin, amount, deposit);
        }
        internal static class OfficeCrew
        {
            internal static bool Available => global::EconomyOverhaul.OfficeCrew.Available;
            internal static string[] RoleNames => global::EconomyOverhaul.OfficeCrew.RoleNames;
            internal static string[] AbilityNames => global::EconomyOverhaul.OfficeCrew.AbilityNames;
            internal static int Period => global::EconomyOverhaul.OfficeCrew.Period;
            internal static List<global::EconomyOverhaul.OfficeCrew.Candidate> Candidates(int house) => global::EconomyOverhaul.OfficeCrew.Candidates(house);
            internal static string Refusal(int house, global::EconomyOverhaul.OfficeCrew.Candidate c) => global::EconomyOverhaul.OfficeCrew.Refusal(house, c);
            internal static bool Hire(int house, global::EconomyOverhaul.OfficeCrew.Candidate c) => global::EconomyOverhaul.OfficeCrew.Hire(house, c);
            internal static int Beds() => global::EconomyOverhaul.OfficeCrew.Beds();
            internal static string[] Aboard(out int salary, out int shares) => global::EconomyOverhaul.OfficeCrew.Aboard(out salary, out shares);
        }
        internal static class OfficeSites
        {
            internal static OfficeSite Site(int house) => global::EconomyOverhaul.OfficeSites.Site(house);
        }
        internal static class ClerkPlacer
        {
            internal static void Begin(OfficeSite s, GoPointerButton from = null) => global::EconomyOverhaul.ClerkPlacer.Begin(s, from);
        }
        internal static class ClerkLook
        {
            internal static bool Available => global::EconomyOverhaul.ClerkLook.Available;
            internal static string Edit(OfficeSite s) => global::EconomyOverhaul.ClerkLook.Edit(s);
            internal static string EditKeeper(int house) => global::EconomyOverhaul.ClerkLook.EditKeeper(house);
        }
        internal static class OfficeRecords
        {
            internal static string[] Names => global::EconomyOverhaul.OfficeRecords.Names;
            internal static List<global::EconomyOverhaul.OfficeRecords.Record> Of(int region) => global::EconomyOverhaul.OfficeRecords.Of(region);
            internal static bool Daily(int region, out double shares, out double wages, out double clerk) => global::EconomyOverhaul.OfficeRecords.Daily(region, out shares, out wages, out clerk);
            internal static double DailyCouncil(int region) => global::EconomyOverhaul.OfficeRecords.DailyCouncil(region);
            internal static void Add(int house, RecordKind kind, int coin, long amount) => global::EconomyOverhaul.OfficeRecords.Add(house, kind, coin, amount);
        }
        internal static class OfficeItemsPage
        {
            internal static void Open(int h, int k = 0) => global::EconomyOverhaul.OfficeItemsPage.Open(h, k);
            internal static void Close() => global::EconomyOverhaul.OfficeItemsPage.Close();
        }
        internal static class OfficeBook
        {
            internal static bool Offered(int g) => global::EconomyOverhaul.OfficeBook.Offered(g);
            internal const string LeftColor = global::EconomyOverhaul.OfficeBook.LeftColor;
            internal static bool FromOtherSources(EconomyUI ui, IslandMarket m, int g, out int office) => global::EconomyOverhaul.OfficeBook.FromOtherSources(ui, m, g, out office);
            internal static bool Absent(IslandMarket m, int g) => global::EconomyOverhaul.OfficeBook.Absent(m, g);
            internal static int Active(EconomyUI ui) => global::EconomyOverhaul.OfficeBook.Active(ui);
            internal static int Left(int house) => global::EconomyOverhaul.OfficeBook.Left(house);
            internal static void Count(int house, int n) => global::EconomyOverhaul.OfficeBook.Count(house, n);
            internal static int BuyRaw(IslandMarket m, int g, double stock, bool absent) => global::EconomyOverhaul.OfficeBook.BuyRaw(m, g, stock, absent);
            internal static bool Marked(Good good, IslandMarket m) => global::EconomyOverhaul.OfficeBook.Marked(good, m);
        }
        internal static class OfficeFleet
        {
            internal static int IndexOf(BoatState b) => global::EconomyOverhaul.OfficeFleet.IndexOf(b);
            internal static bool Is(BoatState b) => global::EconomyOverhaul.OfficeFleet.Is(b);
            internal static int Kept(int saveIndex) => global::EconomyOverhaul.OfficeFleet.Kept(saveIndex);
            internal static bool WharfBerth(BoatState b, int port) => global::EconomyOverhaul.OfficeFleet.WharfBerth(b, port);
            internal static bool Held(BoatState b) => global::EconomyOverhaul.OfficeFleet.Held(b);
            internal static void Trade(BoatState b, int currency, double coins, bool buying, int good = -1) => global::EconomyOverhaul.OfficeFleet.Trade(b, currency, coins, buying, good);
            internal static void Arrived(BoatState b, int saleCurrency, double hour) => global::EconomyOverhaul.OfficeFleet.Arrived(b, saleCurrency, hour);
            internal static double Budget(BoatState b) => global::EconomyOverhaul.OfficeFleet.Budget(b);
            internal static bool Pay(BoatState b, int currency, double coins) => global::EconomyOverhaul.OfficeFleet.Pay(b, currency, coins);
            internal static void Refused(BoatState b, double hour) => global::EconomyOverhaul.OfficeFleet.Refused(b, hour);
            internal static void Departed(BoatState b, double hour) => global::EconomyOverhaul.OfficeFleet.Departed(b, hour);
            internal static void Leaves(BoatState b, double hour) => global::EconomyOverhaul.OfficeFleet.Leaves(b, hour);
            internal static bool Demands(BoatState b, double hour) => global::EconomyOverhaul.OfficeFleet.Demands(b, hour);
            internal static void LetGo(int i, TraderState was, int kind) => global::EconomyOverhaul.OfficeFleet.LetGo(i, was, kind);
            internal static void Released(int house, TraderState was, int kind, int skip, string from, int due, int daysLeft) => global::EconomyOverhaul.OfficeFleet.Released(house, was, kind, skip, from, due, daysLeft);
            internal static void Purse(TraderState t) => global::EconomyOverhaul.OfficeFleet.Purse(t);
            internal static void Rivals(int i, TraderState t) => global::EconomyOverhaul.OfficeFleet.Rivals(i, t);
            internal static void Angered(int i, TraderState t) => global::EconomyOverhaul.OfficeFleet.Angered(i, t);
            internal static void EndStop(TraderState t, double hour) => global::EconomyOverhaul.OfficeFleet.EndStop(t, hour);
            internal static string Give(int i, int coin, int coins) => global::EconomyOverhaul.OfficeFleet.Give(i, coin, coins);
            internal static int GiftMost(int i, int coin) => global::EconomyOverhaul.OfficeFleet.GiftMost(i, coin);
            internal static bool Keeps(int i) => global::EconomyOverhaul.OfficeFleet.Keeps(i);
            internal static void Effect(int i, TraderState t) => global::EconomyOverhaul.OfficeFleet.Effect(i, t);
            internal static void Effect(int i, TraderState t, double hour) => global::EconomyOverhaul.OfficeFleet.Effect(i, t, hour);
            internal static DealOffer Offer(int i, TraderState t, bool hired, int kind, float share, double wage) => global::EconomyOverhaul.OfficeFleet.Offer(i, t, hired, kind, share, wage);
            internal static void Suggested(FleetSeat x, TraderState t, bool hired, int kind, out float share, out double wage) => global::EconomyOverhaul.OfficeFleet.Suggested(x, t, hired, kind, out share, out wage);
            internal static double RouteEstimate(int i, int kind) => global::EconomyOverhaul.OfficeFleet.RouteEstimate(i, kind);
            internal static double CostsDay(int i, int kind) => global::EconomyOverhaul.OfficeFleet.CostsDay(i, kind);
            internal static bool RouteShape(int i, int kind, out int units, out int weight, out double speed, out double hours) => global::EconomyOverhaul.OfficeFleet.RouteShape(i, kind, out units, out weight, out speed, out hours);
            internal static float HomeGrowth(int kind, int weight, int hull, TraderState t) => global::EconomyOverhaul.OfficeFleet.HomeGrowth(kind, weight, hull, t);
            internal static float HomeGrowth(int i, BoatState b, out int region) => global::EconomyOverhaul.OfficeFleet.HomeGrowth(i, b, out region);
            internal static double RouteEstimate(FleetSeat x, int kind, TraderState t) => global::EconomyOverhaul.OfficeFleet.RouteEstimate(x, kind, t);
            internal static double CostsDay(FleetSeat x, int kind, TraderState t) => global::EconomyOverhaul.OfficeFleet.CostsDay(x, kind, t);
            internal static bool RouteShape(FleetSeat x, int kind, TraderState t, out int units, out int weight, out double speed, out double hours) => global::EconomyOverhaul.OfficeFleet.RouteShape(x, kind, t, out units, out weight, out speed, out hours);
            internal static FleetSeat SeatOf(int i) => global::EconomyOverhaul.OfficeFleet.SeatOf(i);
            internal static FleetSeat SeatFor(int i, int hull) => global::EconomyOverhaul.OfficeFleet.SeatFor(i, hull);
            internal static DealOffer Offer(FleetSeat x, TraderState t, bool hired, int kind, float share, double wage) => global::EconomyOverhaul.OfficeFleet.Offer(x, t, hired, kind, share, wage);
            internal static DealOffer OfferAt(FleetSeat x, TraderState t, bool hired, int kind, float share, double wage, double present) => global::EconomyOverhaul.OfficeFleet.OfferAt(x, t, hired, kind, share, wage, present);
            internal static string MoveRefusal(int i) => global::EconomyOverhaul.OfficeFleet.MoveRefusal(i);
            internal static List<StoredHull> Stored(int i) => global::EconomyOverhaul.OfficeFleet.Stored(i);
            internal static string StoredCheck(StoredHull h) => global::EconomyOverhaul.OfficeFleet.StoredCheck(h);
            internal static string MoveSign(int i, StoredHull h, int kind, float share, double wage) => global::EconomyOverhaul.OfficeFleet.MoveSign(i, h, kind, share, wage);
            internal static int LeavePay(int i) => global::EconomyOverhaul.OfficeFleet.LeavePay(i);
            internal static void Terms(int i) => global::EconomyOverhaul.OfficeFleet.Terms(i);
            internal static void Migrate(int i) => global::EconomyOverhaul.OfficeFleet.Migrate(i);
            internal static List<BoatState> Ships => global::EconomyOverhaul.OfficeFleet.Ships;
            internal const int TripLog = global::EconomyOverhaul.OfficeFleet.TripLog;
            internal static bool Assigned(int i) => global::EconomyOverhaul.OfficeFleet.Assigned(i);
            internal static int[] Allowed(int hull) => global::EconomyOverhaul.OfficeFleet.Allowed(hull);
            internal static int[] Allowed(int hull, TraderState t) => global::EconomyOverhaul.OfficeFleet.Allowed(hull, t);
            internal static string RouteName(int kind, int region) => global::EconomyOverhaul.OfficeFleet.RouteName(kind, region);
            internal static string KindName(int i) => global::EconomyOverhaul.OfficeFleet.KindName(i);
            internal static string KindShort(int i) => global::EconomyOverhaul.OfficeFleet.KindShort(i);
            internal static string KindRefusal(int i, int kind) => global::EconomyOverhaul.OfficeFleet.KindRefusal(i, kind);
            internal static string KindRefusal(FleetSeat x, int kind, TraderState t) => global::EconomyOverhaul.OfficeFleet.KindRefusal(x, kind, t);
            internal static void Dismiss(int i) => global::EconomyOverhaul.OfficeFleet.Dismiss(i);
            internal static void ChangeCheck() => global::EconomyOverhaul.OfficeFleet.ChangeCheck();
            internal static string ChangeRefusal(int i) => global::EconomyOverhaul.OfficeFleet.ChangeRefusal(i);
            internal static string ChangeRefusal(int i, int j) => global::EconomyOverhaul.OfficeFleet.ChangeRefusal(i, j);
            internal static ChangeOffer Change(int i, int j) => global::EconomyOverhaul.OfficeFleet.Change(i, j);
            internal static string ChangeSign(int i, int j) => global::EconomyOverhaul.OfficeFleet.ChangeSign(i, j);
            internal static int ChangePartner(int i) => global::EconomyOverhaul.OfficeFleet.ChangePartner(i);
            internal static double DaysToSale(int i) => global::EconomyOverhaul.OfficeFleet.DaysToSale(i);
            internal static string Where(int i, out bool waits) => global::EconomyOverhaul.OfficeFleet.Where(i, out waits);
            internal static string Place(int i) => global::EconomyOverhaul.OfficeFleet.Place(i);
            internal static string PortName(int p) => global::EconomyOverhaul.OfficeFleet.PortName(p);
            internal static string GoodName(int g) => global::EconomyOverhaul.OfficeFleet.GoodName(g);
            internal static string[] LifeRows(int i) => global::EconomyOverhaul.OfficeFleet.LifeRows(i);
            internal const int CostParts = global::EconomyOverhaul.OfficeFleet.CostParts;
            internal static bool Expense(int i, double[] parts) => global::EconomyOverhaul.OfficeFleet.Expense(i, parts);
            internal static bool TraderDaily(TraderState t, out double profit, out double part, out double wage, out double cost) => global::EconomyOverhaul.OfficeFleet.TraderDaily(t, out profit, out part, out wage, out cost);
            internal static double Borrowed(TraderState t) => global::EconomyOverhaul.OfficeFleet.Borrowed(t);
            internal static double Lent(int region) => global::EconomyOverhaul.OfficeFleet.Lent(region);
            internal static string MostPort(string tally) => global::EconomyOverhaul.OfficeFleet.MostPort(tally);
            internal static string MostGoods(string tally) => global::EconomyOverhaul.OfficeFleet.MostGoods(tally);
            internal static string MostRoute(string tally, int region) => global::EconomyOverhaul.OfficeFleet.MostRoute(tally, region);
            internal static int DaysIn(int i) => global::EconomyOverhaul.OfficeFleet.DaysIn(i);
            internal static double Gold(int value) => global::EconomyOverhaul.OfficeFleet.Gold(value);
            internal static bool News(BoatState b) => global::EconomyOverhaul.OfficeFleet.News(b);
            internal static void LostCrate(BoatState b, int good) => global::EconomyOverhaul.OfficeFleet.LostCrate(b, good);
            internal static void Soaked(double coins) => global::EconomyOverhaul.OfficeFleet.Soaked(coins);
            internal static double DailyProfit(int i) => global::EconomyOverhaul.OfficeFleet.DailyProfit(i);
            internal static bool Best(int i, out int port, out int coin, out int profit) => global::EconomyOverhaul.OfficeFleet.Best(i, out port, out coin, out profit);
            internal static bool Trip(int i, int r, out int day, out int port, out int good, out int crates, out int coin, out int coins, out int profit) => global::EconomyOverhaul.OfficeFleet.Trip(i, r, out day, out port, out good, out crates, out coin, out coins, out profit);
        }
        internal static class WharfGoods
        {
            internal static bool Delivers(int house) => global::EconomyOverhaul.WharfGoods.Delivers(house);
            internal static bool Place(int house, IslandMarket market, List<Good> goods, out int found) => global::EconomyOverhaul.WharfGoods.Place(house, market, goods, out found);
            internal static IEnumerable<Good> AtPort(IslandMarket market) => global::EconomyOverhaul.WharfGoods.AtPort(market);
        }
        internal static class OfficeCarts
        {
            internal static CargoCarrier Carrier(int index) => global::EconomyOverhaul.OfficeCarts.Carrier(index);
            internal static UnityEngine.SceneManagement.Scene IslandScene(int index) => global::EconomyOverhaul.OfficeCarts.IslandScene(index);
        }
        internal static class OfficeSpots
        {
            internal static void Place(Transform t, Transform island, Vector3 position, Quaternion turn, Vector3 scale) => global::EconomyOverhaul.OfficeSpots.Place(t, island, position, turn, scale);
        }
        internal static class OfficeBox
        {
            internal static Component Opening => global::EconomyOverhaul.OfficeBox.Opening;
            internal static int HouseOf(Component c) => global::EconomyOverhaul.OfficeBox.HouseOf(c);
        }
    }

    [Serializable] public sealed class OfficeState
    {
        public int version = Rules.OfficeDealsVersion;
        public int[] upgrades = new int[6];
        public int[] treasury = new int[12];
        public int[] earned = new int[12];
        public int[] wages = new int[6];
        public int[] salaryDay = new int[6];
        public int[] owedSince;
        public int[] clerkOutfit = new int[6];
        public float[] clerkSpot;
        public string[] clerkLook;
        public string playerLook;
        [System.Runtime.Serialization.OptionalField] public string[] keeperLook;
        public int[] crewHired;
        public int[] crewPeriod;
        public int[] coopDay;
        public int[] coopCount;
        public int[] fleetHouse, fleetHull, fleetKind, fleetCost, fleetLast, fleetLife, fleetSums, fleetSumDay, fleetJoined, fleetHeld;
        public int[] fleetStart;
        public int[] fleetTripDay, fleetTripPort, fleetTripCoin, fleetTripCoins;
        [System.Runtime.Serialization.OptionalField] public int[] fleetTripGood, fleetTripCrates;
        [System.Runtime.Serialization.OptionalField] public string[] fleetPorts, fleetGoods;
        [System.Runtime.Serialization.OptionalField] public int[] fleetBestPort, fleetBestCoin, fleetBestCoins, fleetBestValue;
        public int[] fleetLastCoin, fleetLastCoins;
        public string[] fleetName, fleetRig;
        [System.Runtime.Serialization.OptionalField] public int[] fleetKept;
        [System.Runtime.Serialization.OptionalField] public float[] fleetShare, fleetTripShare;
        [System.Runtime.Serialization.OptionalField] public byte[][] fleetTrips;
        [System.Runtime.Serialization.OptionalField] public string[] fleetRoutes, fleetAboard;
        [System.Runtime.Serialization.OptionalField] public int[] fleetCosts, fleetFrom, fleetMiles;
        [System.Runtime.Serialization.OptionalField] public int[] fleetOwn, fleetOwnDays;
        [System.Runtime.Serialization.OptionalField] public int[] regionShares, regionWages, regionClerk, regionFrom, regionCouncil;
        [System.Runtime.Serialization.OptionalField] public int regionDay;
        public int fleetNextId;
        public int[] recDay, recHouse, recKind, recCoin, recAmount;
        [System.Runtime.Serialization.OptionalField] public int[] houses;
        [System.Runtime.Serialization.OptionalField] public int treasuryRegions;
        [System.Runtime.Serialization.OptionalField] public TraderState[] fleetTrader, fleetSwap;
        [System.Runtime.Serialization.OptionalField] public TraderPoolState[] traderPool;
        [System.Runtime.Serialization.OptionalField] public CouncilState[] council;
    }

    [Flags] internal enum OfficeUpgrade { None = 0, Office = 1, Treasury = 2, Clerk = 4, Cart = 8, Cooperation = 16, Crew = 32, Fleet = 64, Items = 128, Wharf = 256, Council = 512, Development = 1024 }

    internal static class Office
    {
        private static int[] houses;
        internal static int[] Houses => houses ?? (houses = Content.Houses().Select(h => h.House).ToArray());
        private static int treasuryRegions;
        internal static int TreasuryRegions => treasuryRegions > 0 ? treasuryRegions : treasuryRegions = Content.Houses().Max(h => h.Region) + 1;
        internal const int OldTreasuryRegions = 3, ClerkSpotValues = 7;
        internal static int TreasuryCoins(int[] a) => a.Length / TreasuryRegions;
        internal static int TreasuryAt(int[] a, int region, int coin) => region * TreasuryCoins(a) + coin;
        internal static bool InTreasury(int region, int coin) => region >= 0 && region < TreasuryRegions && coin >= 0 && coin < Content.RegionCount;
        internal static int[] TreasuryArray(int[] a) => TreasuryArray(a, TreasuryRegions);
        internal static int[] TreasuryArray(int[] a, int saved)
        {
            int regions = TreasuryRegions, coins = Content.RegionCount, n = regions * coins;
            if (saved <= 0) saved = OldTreasuryRegions;
            if (a == null || a.Length % saved != 0) return new int[n];
            if (saved == regions && a.Length >= n) return a;
            int was = a.Length / saved, keep = Math.Min(was, coins); var laid = new int[n];
            for (int r = 0; r < Math.Min(saved, regions); r++) Array.Copy(a, r * was, laid, r * coins, keep);
            return laid;
        }
        internal const string TransportGuid = "DogEggz.ShipwrightTransport";
        internal static bool Enabled => Content.ModLoaded(TransportGuid);
        internal static bool CrewInstalled => Content.ModLoaded("com.zorkinian.virtualcrew");
        internal static int Slot(int house) => Array.IndexOf(Slots(World.State?.office), house);
        internal static int[] Slots(OfficeState s) { if (s == null) return Houses; Normalize(s); return s.houses; }
        internal static int SlotCount(OfficeState s) => Slots(s).Length;
        private static OfficeState normalized;
        private static void Normalize(OfficeState s)
        {
            if (ReferenceEquals(s, normalized) && s.houses != null) return;
            var list = s.houses ?? new int[0]; var add = Houses.Where(h => Array.IndexOf(list, h) < 0).ToArray();
            if (s.houses == null || add.Length > 0) s.houses = list.Concat(add).ToArray();
            int n = s.houses.Length;
            Fit(ref s.upgrades, n); Fit(ref s.wages, n); Fit(ref s.salaryDay, n); Fit(ref s.clerkOutfit, n);
            Grow(ref s.owedSince, n); Grow(ref s.crewHired, n); Grow(ref s.crewPeriod, n); Grow(ref s.coopDay, n); Grow(ref s.coopCount, n);
            Grow(ref s.clerkLook, n); Grow(ref s.keeperLook, n); Grow(ref s.clerkSpot, n * ClerkSpotValues);
            s.treasury = TreasuryArray(s.treasury, s.treasuryRegions); s.earned = TreasuryArray(s.earned, s.treasuryRegions); s.treasuryRegions = TreasuryRegions;
            normalized = s;
        }
        internal static void Fit<T>(ref T[] a, int n) { if (a == null) a = new T[n]; else Grow(ref a, n); }
        private static void Grow<T>(ref T[] a, int n) { if (a != null && a.Length < n) Array.Resize(ref a, n); }
        internal static OfficeState State
        {
            get
            {
                var s = World.State.office;
                if (s == null) World.State.office = s = new OfficeState();
                int n = SlotCount(s);
                Fit(ref s.upgrades, n); Fit(ref s.wages, n); Fit(ref s.salaryDay, n); Fit(ref s.clerkOutfit, n);
                s.treasury = TreasuryArray(s.treasury, s.treasuryRegions);
                s.earned = TreasuryArray(s.earned, s.treasuryRegions);
                return s;
            }
        }
        internal static int Bits(int house) { var s = World.State?.office; int i = Slot(house); return s?.upgrades != null && i >= 0 && i < s.upgrades.Length ? s.upgrades[i] : 0; }
        internal static bool Has(int house, OfficeUpgrade u) => (Bits(house) & (int)u) == (int)u && u != OfficeUpgrade.None;
        internal static bool IsOffice(int house) => Has(house, OfficeUpgrade.Office);
        internal static int Region(int house) => LoanEntry.Pledges.HouseRegion(house);
        internal static int Coin(int house) => Math.Max(0, Rules.RegionCurrency(Region(house)));
        internal static bool Pledged(int house) => World.State.bottomry.Any(l => l.pledge == house);
        internal static string Name(int house) { var p = Office.PortOf(house); return p ? p.GetPortName() : LoanEntry.Pledges.Name(house); }
        internal static Port PortOf(int house)
        {
            var row = Content.House(house); var all = Port.ports;
            var p = row != null && all != null && row.Port >= 0 && row.Port < all.Length ? all[row.Port] : null;
            return p ? p : null;
        }
        internal static Transform IslandRoot(int house)
        {
            var t = PortOf(house) ? PortOf(house).transform : null;
            while (t && t.parent && t.parent.name != "_shifting world") t = t.parent;
            return t && t.parent ? t : null;
        }
        internal static bool Live(int house) { var b = HouseBoat(house); return World.Ready && b && LoanEntry.Pledges.Owned(b) && IsOffice(house); }
        private static PurchasableBoat[] housesFrom; private static readonly Dictionary<int, PurchasableBoat> houseBoats = new Dictionary<int, PurchasableBoat>();
        internal static PurchasableBoat HouseBoat(int house)
        {
            if (houseBoats.TryGetValue(house, out var b) && b) return b;
            var all = LoanEntry.Pledges.All();
            if (!ReferenceEquals(all, housesFrom)) { housesFrom = all; houseBoats.Clear(); }
            if (!houseBoats.TryGetValue(house, out b))
            {
                var row = Content.House(house); b = row != null && Content.Live(row) ? LoanEntry.Pledges.Find(house) : null;
                houseBoats[house] = b = b && b.isHouse && b.name == row.Object ? b : null;
            }
            return b ? b : null;
        }
        internal static int HouseAt(Port port)
        {
            if (port) foreach (int house in Houses) if (Content.House(house).Port == port.portIndex && HouseBoat(house)) return house;
            return 0;
        }
        internal static bool Any { get { foreach (int house in Houses) if (IsOffice(house)) return true; return false; } }
        private static bool housesChecked;
        internal static void CheckHouses()
        {
            if (housesChecked) return;
            housesChecked = true;
            try
            {
                var objects = SaveLoadManager.instance ? SaveLoadManager.instance.GetCurrentObjects() : null; if (objects == null) return;
                foreach (var row in Content.Houses())
                {
                    if (!Content.Live(row)) { Plugin.Log.LogWarning("Trade office: the " + row.Name + "'s mod " + row.Mod + " is not loaded; its office's records stay in the save."); continue; }
                    var o = row.House < objects.Length ? objects[row.House] : null; var b = o ? o.GetComponent<PurchasableBoat>() : null;
                    if (!o) Plugin.Log.LogWarning("Trade office: the " + row.Name + " (save number " + row.House + ") is not in the game; no office there.");
                    else if (!b || !b.isHouse || o.name != row.Object) Plugin.Log.LogWarning("Trade office: save number " + row.House + " holds '" + o.name + "', not the " + row.Name + " ('" + row.Object + "'); no office there.");
                }
                foreach (var b in LoanEntry.Pledges.All())
                    if (b && b.isHouse && Content.House(LoanEntry.Pledges.Index(b)) == null)
                        Plugin.Log.LogWarning("EconomyOverhaul has no table row for the house " + LoanEntry.Pledges.Index(b) + " ('" + b.name + "'); it stays as the game or its mod made it.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: the houses' check stopped: " + e.Message); }
        }

        internal sealed class UpgradeInfo { internal OfficeUpgrade Bit, Needs; internal string Name, Text; internal int Price; internal bool Built; }
        internal static readonly UpgradeInfo[] Upgrades =
        {
            new UpgradeInfo { Bit = OfficeUpgrade.Treasury, Needs = OfficeUpgrade.Office, Name = "Treasury", Price = Rules.TreasuryPrice, Built = true,
                Text = "Unlock a currency exchange chest on the table: you can exchange here without an FX fee.\n\nThis is the base of the operation: everything the trade office earns or spends will be taken from here. You can freely take and store gold here. It's shared within the region." },
            new UpgradeInfo { Bit = OfficeUpgrade.Clerk, Needs = OfficeUpgrade.Treasury, Name = "Clerk", Price = Rules.ClerkPrice, Built = true,
                Text = "A clerk to help you manage the office. You need to hire a clerk to unlock further upgrades.\n\n(Salary: {0} {1} a day)" },
            new UpgradeInfo { Bit = OfficeUpgrade.Cart, Needs = OfficeUpgrade.Clerk, Name = "Cart contract", Price = Rules.CartPrice, Built = true,
                Text = "Cart transport at this port becomes free. A cart service will be added beside the office entrance." },
            new UpgradeInfo { Bit = OfficeUpgrade.Fleet, Needs = OfficeUpgrade.Clerk, Name = "Trade fleet", Price = Rules.FleetPrice, Built = true,
                Text = "Start the trade fleet to earn gold for you. Add ships to the fleet in Shipwright's storage. The trader ship will look the same as how you rigged it.\n\nYou choose traders of different origins and personalities, agree on a contract, assign the route and put them on a ship. Traders buy cargo with their own money and pay the ship's upkeep themselves. Each trader has their own opinion, affected by how profitable they are.\n\nUnlocks the Fleet page in the office book and the Traders tab in the log book. Each office supports 3 traders." },
            new UpgradeInfo { Bit = OfficeUpgrade.Council, Needs = OfficeUpgrade.Fleet, Name = "Council Chamber", Price = Rules.CouncilPrice, Built = true,
                Text = "Five positions in council. You can assign your trader to work in the chamber. It will provide bonus while you're in this region: Better price, reputation bonus, reduce ship wear speed, port capacity grows faster.\n\nEach councilor takes 20 gold a day and 1% of the trade profit of the region's fleet." },
            new UpgradeInfo { Bit = OfficeUpgrade.Cooperation, Needs = OfficeUpgrade.Clerk, Name = "Local office cooperation", Price = Rules.CooperationPrice, Built = true,
                Text = "The office's own trade book, connected to the local market. You can buy goods here with 10% off. It also provides all the unsealable trade goods, even if the local port doesn't produce them. They will be at a higher price, with a limit of 10 crates per day." },
            new UpgradeInfo { Bit = OfficeUpgrade.Items, Needs = OfficeUpgrade.Cooperation, Name = "Unique item purchase", Price = Rules.ItemsPrice, Built = true,
                Text = "Buy unique items, regional variant items and modded items sold at other ports, at a 10% higher price." },
            new UpgradeInfo { Bit = OfficeUpgrade.Wharf, Needs = OfficeUpgrade.Cooperation, Name = "Office wharf", Price = Rules.WharfPrice, Built = true,
                Text = "A pier by the office with a shipyard. Cargo bought at the office's trade book is delivered there." },
            new UpgradeInfo { Bit = OfficeUpgrade.Crew, Needs = OfficeUpgrade.Clerk, Name = "Crew recruitment", Price = Rules.CrewPrice, Built = true,
                Text = "Requires the Virtual Crew mod. A separate pool to recruit crew from." },
            new UpgradeInfo { Bit = OfficeUpgrade.Development, Needs = OfficeUpgrade.Clerk, Name = "Port development", Price = Rules.DevelopmentPrice, Built = true,
                Text = "Invest in the ports of the region to increase their port capacity. A bigger port means more goods in the market, thus prices will be less sensitive.\n\nThis only raises the limit. You still need to use missions or your own traders to help increase the capacity.\nThe services unlocked will not be affected by the capacity limit increase." },
        };
        internal static UpgradeInfo Info(OfficeUpgrade u) => Upgrades.First(x => x.Bit == u);
        internal static UpgradeInfo[] ListedAt(int house) => ListedAt(house, CrewInstalled);
        internal static UpgradeInfo[] ListedAt(int house, bool crew) =>
            Upgrades.Where(u => (u.Bit != OfficeUpgrade.Crew || crew) && (u.Bit != OfficeUpgrade.Wharf || Rules.WharfHouse(house)) && (u.Bit != OfficeUpgrade.Council && u.Bit != OfficeUpgrade.Development || Rules.CouncilHouse(house))).ToArray();
        internal static bool OthersBought(int house, bool crew, bool fleet) =>
            ListedAt(house, crew).All(u => u.Bit == OfficeUpgrade.Development || Has(house, u.Bit) || !fleet && (u.Bit == OfficeUpgrade.Fleet || u.Bit == OfficeUpgrade.Council));
        internal static bool Working(int house, OfficeUpgrade u) => Live(house) && Has(house, u) && (u == OfficeUpgrade.Office || u == OfficeUpgrade.Treasury || u == OfficeUpgrade.Clerk || Has(house, OfficeUpgrade.Clerk));
        internal static string ConvertRefusal(int house)
        {
            var b = HouseBoat(house);
            if (!World.Ready || !b) return "Not available";
            if (!LoanEntry.Pledges.Owned(b)) return "Buy the house first";
            if (IsOffice(house)) return "Already an office";
            if (Pledged(house)) return "The house is pledged";
            int region = Region(house);
            if (MarketEntry.Reputations.Level(region) < Rules.OfficeLevel) return "Needs " + BookUI.RegionName(region) + " reputation " + Rules.OfficeLevel;
            if (PlayerGold.currency[MarketEntry.FxRules.GoldCurrency] < Rules.OfficePrice(b.price)) return "Not enough gold";
            return null;
        }
        private static void PayGold(int price)
        {
            PlayerGold.currency[MarketEntry.FxRules.GoldCurrency] -= price;
            if (DayLogs.instance) DayLogs.instance.dayLogs[MarketEntry.FxRules.GoldCurrency].LogTransaction(-price, TransactionCategory.other);
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
        }
        internal static bool Convert(int house)
        {
            var refusal = ConvertRefusal(house); if (refusal != null) { Notice.Show(refusal); return false; }
            var b = HouseBoat(house); int price = Rules.OfficePrice(b.price);
            PayGold(price);
            State.upgrades[Slot(house)] |= (int)OfficeUpgrade.Office;
            Notice.Show("The " + LoanEntry.Pledges.Name(house) + " is now a trade office");
            Plugin.Log.LogInfo("Trade office: " + LoanEntry.Pledges.Name(house) + " converted for " + price + " gold.");
            OfficeSites.Refresh(house);
            return true;
        }
        internal static string UpgradeRefusal(int house, OfficeUpgrade u)
        {
            var info = Info(u);
            if (!Live(house)) return "Not available";
            if (Has(house, u)) return "Bought";
            if (!info.Built) return "Not ready in this build";
            if (u == OfficeUpgrade.Wharf && !Rules.WharfHouse(house) || (u == OfficeUpgrade.Council || u == OfficeUpgrade.Development) && !Rules.CouncilHouse(house)) return "Not at this office";
            if (u == OfficeUpgrade.Fleet && !Enabled) return "Needs Shipwright and Transport";
            if (u == OfficeUpgrade.Development && !OthersBought(house, CrewInstalled, Enabled)) return "Buy all other upgrades first";
            if (!Has(house, info.Needs)) return "Needs " + Info(info.Needs == OfficeUpgrade.Office ? OfficeUpgrade.Treasury : info.Needs).Name.ToLowerInvariant().Insert(0, "the ");
            if (u == OfficeUpgrade.Crew && !CrewInstalled) return "Needs the Virtual Crew mod";
            if (Wages(house) > 0) return "Pay the clerk's wages first";
            if (PlayerGold.currency[MarketEntry.FxRules.GoldCurrency] < info.Price) return "Not enough gold";
            return null;
        }
        internal static bool Buy(int house, OfficeUpgrade u)
        {
            var refusal = UpgradeRefusal(house, u); if (refusal != null) { Notice.Show(refusal); return false; }
            var info = Info(u);
            PayGold(info.Price);
            State.upgrades[Slot(house)] |= (int)u;
            if (u == OfficeUpgrade.Clerk) State.salaryDay[Slot(house)] = GameState.day;
            Notice.Show(info.Name + " bought");
            Plugin.Log.LogInfo("Trade office: " + info.Name + " bought at the " + LoanEntry.Pledges.Name(house) + " for " + info.Price + " gold.");
            OfficeSites.Refresh(house);
            return true;
        }
        internal static int DevelopPrice(int house, int port) =>
            Rules.DevelopPrice(MarketEntry.Economy.BaseCap(port), World.MarketData(port).developed + 1, FleetTraderEntry.Council.Bonus(Region(house), Rules.PostWarden));
        internal static string DevelopRefusal(int house, int port)
        {
            if (!Live(house) || !Has(house, OfficeUpgrade.Development) || !MarketEntry.Economy.Develops(port, Region(house))) return "Not available";
            if (World.MarketData(port).developed >= Rules.DevelopLevels) return "Highest level";
            if (!Has(house, OfficeUpgrade.Clerk)) return "Needs the clerk";
            if (Wages(house) > 0) return "Pay the clerk's wages first";
            if (PlayerGold.currency[MarketEntry.FxRules.GoldCurrency] < DevelopPrice(house, port)) return "Not enough gold";
            return null;
        }
        internal static bool Develop(int house, int port)
        {
            var refusal = DevelopRefusal(house, port); if (refusal != null) { Notice.Show(refusal); return false; }
            Raise(port, DevelopPrice(house, port)); return true;
        }
        internal static void Raise(int port, int price)
        {
            PayGold(price); MarketEntry.Economy.Develop(port); int level = World.MarketData(port).developed;
            string name = OfficeFleet.PortName(port), limit = Math.Round(MarketEntry.Economy.LimitAt(port, level)).ToString("0");
            Notice.Show(name + ": capacity limit " + limit);
            Plugin.Log?.LogInfo("Trade office: " + name + " developed to level " + level + " for " + price + " gold, its capacity limit " + limit + ".");
        }

        internal static int Treasury(int region, int coin) { var s = World.State?.office; if (s != null) Normalize(s); return s?.treasury != null && InTreasury(region, coin) ? s.treasury[TreasuryAt(s.treasury, region, coin)] : 0; }
        internal static string Move(int house, int coin, int amount, bool deposit)
        {
            if (!World.Ready || World.SaveBlocked) return "Not available";
            int region = Region(house);
            if (!InTreasury(region, coin)) return "Choose a coin";
            if (amount <= 0) return "Choose an amount";
            var s = State; int i = TreasuryAt(s.treasury, region, coin);
            if (deposit)
            {
                if (PlayerGold.currency[coin] < amount) return "Not enough money";
                if ((long)s.treasury[i] + amount > int.MaxValue) return "The treasury is full";
                PlayerGold.currency[coin] -= amount; s.treasury[i] += amount;
                if (DayLogs.instance) DayLogs.instance.dayLogs[coin].LogTransaction(-amount, TransactionCategory.other);
                OfficeRecords.Add(house, RecordKind.Put, coin, amount);
                PayOwed(region);
            }
            else
            {
                if (s.treasury[i] < amount) return "Not enough in the treasury";
                if ((long)PlayerGold.currency[coin] + amount > int.MaxValue) return "Amount exceeds wallet limit";
                s.treasury[i] -= amount; PlayerGold.currency[coin] += amount;
                if (DayLogs.instance) DayLogs.instance.dayLogs[coin].LogTransaction(amount, TransactionCategory.other);
                OfficeRecords.Add(house, RecordKind.Take, coin, -amount);
            }
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            return null;
        }

        internal static int Salary(int house) => Rules.ClerkSalary(MarketEntry.Fx.State.smooth[Coin(house)] * (1 - Math.Min(100, FleetTraderEntry.Council.Boon(Region(house), Rules.SeatSteward)) / 100));
        internal static int Wages(int house) { var s = World.State?.office; int i = Slot(house); return s?.wages != null && i >= 0 ? s.wages[i] : 0; }
        internal static void Midnight(int day)
        {
            var s = World.State?.office; if (s == null) return;
            OfficeFleet.Midnight(day); OfficeRecords.Roll(s, day);
            foreach (int house in Houses)
            {
                int i = Slot(house); if (!Has(house, OfficeUpgrade.Clerk)) continue;
                if (!Live(house)) { if (s.owedSince != null && i < s.owedSince.Length && s.owedSince[i] > 0) s.owedSince[i] += Math.Max(0, day - s.salaryDay[i]); s.salaryDay[i] = day; continue; }
                int days = Mathf.Clamp(day - s.salaryDay[i], 0, Rules.ClerkOwedDays); s.salaryDay[i] = day;
                if (days == 0) continue;
                long due = (long)Salary(house) * days + s.wages[i]; int coin = Coin(house), owe = (int)Math.Min(int.MaxValue, due);
                int paid = ClerkTry(s, house, owe); ClerkPaid(s, house, RecordKind.Wages);
                s.wages[i] = owe - paid;
                Fit(ref s.owedSince, SlotCount(s));
                if (s.wages[i] <= 0) { s.owedSince[i] = 0; continue; }
                if (s.owedSince[i] == 0) s.owedSince[i] = day + 1;
                Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s clerk is owed " + s.wages[i] + " " + PlayerGold.GetCurrencyName(coin) + " (the treasury held too little).");
                if (OwedDays(house, day) >= Rules.ClerkOwedDays) Quit(house);
            }
        }
        private static int[] clerkTreasury, clerkPaid;
        private static int ClerkTry(OfficeState s, int house, int due)
        {
            int n = Content.RegionCount, region = Region(house); var fx = MarketEntry.Fx.State;
            if (clerkTreasury == null || clerkTreasury.Length != n) { clerkTreasury = new int[n]; clerkPaid = new int[n]; }
            for (int c = 0; c < n; c++) { clerkTreasury[c] = s.treasury[TreasuryAt(s.treasury, region, c)]; clerkPaid[c] = 0; }
            return Rules.ClerkPay(clerkTreasury, fx.smooth, fx.rates, Coin(house), due, clerkPaid);
        }
        private static void ClerkPaid(OfficeState s, int house, RecordKind kind)
        {
            int region = Region(house);
            for (int c = 0; c < clerkPaid.Length; c++) { s.treasury[TreasuryAt(s.treasury, region, c)] = clerkTreasury[c]; OfficeRecords.Add(house, kind, c, -(long)clerkPaid[c]); }
        }
        internal static void PayOwed(int region)
        {
            var s = World.State?.office; if (s?.wages == null) return;
            foreach (int house in Houses)
            {
                int i = Slot(house); if (i < 0 || i >= s.wages.Length || s.wages[i] <= 0) continue;
                if (Region(house) == region && Has(house, OfficeUpgrade.Clerk) && Live(house)) PayOwedAt(s, house);
            }
            FleetTraderEntry.Council.PayOwed(region);
        }
        internal static int PayOwedAt(OfficeState s, int house)
        {
            int i = Slot(house); if (i < 0 || i >= s.wages.Length || s.wages[i] <= 0) return 0;
            int paid = ClerkTry(s, house, s.wages[i]); if (paid <= 0) return 0;
            ClerkPaid(s, house, RecordKind.WagesPaid); s.wages[i] -= paid;
            if (s.wages[i] <= 0 && s.owedSince != null && i < s.owedSince.Length) s.owedSince[i] = 0;
            Plugin.Log?.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s clerk was paid " + paid + " " + PlayerGold.GetCurrencyName(Coin(house)) + " of his owed wages as money came into the treasury" +
                (s.wages[i] > 0 ? "; " + s.wages[i] + " still owed." : "."));
            return paid;
        }
        internal static int ClerkFunds(int house)
        {
            var s = World.State?.office; if (s?.treasury == null) return 0;
            Normalize(s);
            int region = Region(house), coin = Coin(house); var smooth = MarketEntry.Fx.State.smooth; double sum = 0;
            if (!InTreasury(region, coin) || !(smooth[coin] > 0)) return 0;
            for (int c = 0; c < Content.RegionCount; c++) if (smooth[c] > 0) sum += Math.Max(0, s.treasury[TreasuryAt(s.treasury, region, c)]) / smooth[c];
            return (int)Math.Min(int.MaxValue, Math.Floor(sum * smooth[coin] + 1e-9));
        }
        internal static int OwedDays(int house) => OwedDays(house, GameState.day);
        internal static int OwedDays(int house, int day) { var s = World.State?.office; int i = Slot(house); return s?.owedSince != null && i >= 0 && i < s.owedSince.Length && s.owedSince[i] > 0 ? Math.Max(0, day - (s.owedSince[i] - 1)) : 0; }
        internal static void Quit(int house)
        {
            var s = State; int i = Slot(house);
            s.upgrades[i] &= ~(int)OfficeUpgrade.Clerk; s.wages[i] = 0; s.salaryDay[i] = 0; if (s.owedSince != null) s.owedSince[i] = 0;
            s.clerkOutfit[i] = Rules.ClerkAnew; if (s.clerkLook != null && i < s.clerkLook.Length) s.clerkLook[i] = null;
            Notice.Show("The " + LoanEntry.Pledges.Name(house) + "'s clerk quit: his wages went unpaid for " + Rules.ClerkOwedDays + " days");
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s clerk quit after " + Rules.ClerkOwedDays + " days unpaid; the upgrades after him pause until a clerk is bought.");
            OfficeSites.Refresh(house);
        }
        internal static string PayWages(int house)
        {
            var s = State; int i = Slot(house), owed = s.wages[i]; if (owed <= 0) return null;
            int coin = Coin(house);
            int fromTreasury = ClerkTry(s, house, owed), fromWallet = owed - fromTreasury;
            if (PlayerGold.currency[coin] < fromWallet) return "Not enough " + PlayerGold.GetCurrencyName(coin) + " (" + owed.ToString("N0") + " owed, " + fromTreasury.ToString("N0") + " in the treasury)";
            ClerkPaid(s, house, RecordKind.WagesPaid); PlayerGold.currency[coin] -= fromWallet; s.wages[i] = 0; if (s.owedSince != null) s.owedSince[i] = 0;
            if (fromWallet > 0 && DayLogs.instance) DayLogs.instance.dayLogs[coin].LogTransaction(-fromWallet, TransactionCategory.other);
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            return null;
        }

        internal static void Bankruptcy(int region)
        {
            var s = World.State?.office; if (s == null) return;
            FleetTraderEntry.Council.Bankruptcy(region);
            OfficeFleet.Bankruptcy(region);
            for (int r = 0; r < TreasuryRegions; r++)
                if (region < 0 || r == region) for (int c = 0; c < TreasuryCoins(s.treasury); c++) { s.treasury[TreasuryAt(s.treasury, r, c)] = 0; s.earned[TreasuryAt(s.earned, r, c)] = 0; }
            OfficeRecords.Clear(region);
            foreach (int house in Houses)
            {
                if (region >= 0 && Region(house) != region || !IsOffice(house)) continue;
                ClearHouse(s, Slot(house));
                var b = HouseBoat(house);
                if (b && LoanEntry.Pledges.Owned(b)) LoanEntry.ForcedMove.Release(b);
                OfficeSites.Refresh(house);
                Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + " closed by the bankruptcy.");
            }
        }
        internal static void ClearHouse(OfficeState s, int i)
        {
            if (s == null || i < 0) return;
            void Zero(int[] a) { if (a != null && i < a.Length) a[i] = 0; }
            Zero(s.upgrades); Zero(s.wages); Zero(s.salaryDay); Zero(s.owedSince); Zero(s.clerkOutfit);
            Zero(s.crewHired); Zero(s.crewPeriod); Zero(s.coopDay); Zero(s.coopCount);
            if (s.clerkSpot != null) for (int k = i * ClerkSpotValues; k < (i + 1) * ClerkSpotValues && k < s.clerkSpot.Length; k++) s.clerkSpot[k] = 0f;
            if (s.clerkLook != null && i < s.clerkLook.Length) s.clerkLook[i] = null;
            if (s.keeperLook != null && i < s.keeperLook.Length) s.keeperLook[i] = null;
        }
        internal static int Uninstall()
        {
            var s = World.State?.office; int paid = 0;
            if (s != null)
                for (int r = 0; r < TreasuryRegions; r++)
                    for (int c = 0; c < TreasuryCoins(s.treasury); c++)
                    {
                        int i = TreasuryAt(s.treasury, r, c), v = s.treasury[i]; if (v <= 0) continue;
                        long room = (long)int.MaxValue - PlayerGold.currency[c]; int moved = (int)Math.Min(v, room);
                        PlayerGold.currency[c] += moved; s.treasury[i] -= moved; paid += moved;
                    }
            OfficeWharves.RemoveAll();
            OfficeSites.Clear();
            OfficeCarts.Restore();
            World.State.office = null; World.State.playerFleet = null;
            return paid;
        }
    }

    internal static class OfficeCarts
    {
        private static readonly Dictionary<int, Vector2> original = new Dictionary<int, Vector2>();
        private static readonly Dictionary<int, int> islands = new Dictionary<int, int>();
        internal static CargoCarrier Carrier(int index) => CargoCarrier.carriers != null && index >= 0 && index < CargoCarrier.carriers.Length ? CargoCarrier.carriers[index] : null;
        private static int[] adding;
        internal static int[] Adding => adding ?? (adding = Content.Houses().Where(h => h.Cart == "add").Select(h => h.House).ToArray());
        internal static int IslandOf(int house)
        {
            if (islands.TryGetValue(house, out var i)) return i;
            var p = Office.PortOf(house); var h = p && p.island ? p.island.GetComponentInParent<IslandHorizon>() : null;
            if (!h) return -1;
            return islands[house] = h.islandIndex;
        }
        internal static UnityEngine.SceneManagement.Scene IslandScene(int index)
        {
            int count = UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings;
            if (index > 0 && index < count) return UnityEngine.SceneManagement.SceneManager.GetSceneByBuildIndex(index);
            string path = ModScene(index, count, ModScenes);
            return path != null ? UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path) : default;
        }
        internal const string IslandApiGuid = "com.winter.customislandapi";
        internal static Dictionary<int, string> ModScenes;
        internal static void FindModScenes()
        {
#pragma warning disable SW016
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(IslandApiGuid, out var info) || info?.Instance == null) return;
#pragma warning restore SW016
            var manager = info.Instance.GetType().Assembly.GetType("CustomIslandAPI.IslandManager", false);
            ModScenes = manager?.GetField("sceneIndexes", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null) as Dictionary<int, string>;
            if (ModScenes == null) Plugin.Log?.LogWarning("Custom Island API's island scenes (IslandManager.sceneIndexes) not found: the trade office finds no scene of a mod's island.");
        }
        internal static string ModScene(int index, int buildCount, Dictionary<int, string> scenes) =>
            index > 0 && index >= buildCount && scenes != null && scenes.TryGetValue(index, out var path) ? path : null;
        internal static bool SceneKnown(int index, int buildCount, Dictionary<int, string> scenes) => index > 0 && index < buildCount || ModScene(index, buildCount, scenes) != null;
        private static readonly HashSet<int> sceneChecked = new HashSet<int>();
        internal static void CheckScene(int house)
        {
            if (!sceneChecked.Add(house)) return;
            int island = IslandOf(house);
            if (SceneKnown(island, UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings, ModScenes)) return;
            Plugin.Log.LogWarning("Trade office: the " + LoanEntry.Pledges.Name(house) + " stands " + (island < 0 ? "on no island the office knows" : "on island " + island + ", whose scene the office can't find") +
                ": the office there gets no wharf and no cart man.");
        }
        internal static void Apply()
        {
            foreach (int house in Adding) ServiceEntry.AddedCarriers.Keep(Content.House(house).Port, Office.Has(house, OfficeUpgrade.Cart));
            foreach (int house in Office.Houses)
            {
                int island = IslandOf(house); var c = Carrier(island); if (!c) continue;
                if (Office.Working(house, OfficeUpgrade.Cart))
                {
                    if (!original.ContainsKey(island)) original[island] = new Vector2(c.transportPriceMult, c.storagePriceMult);
                    c.transportPriceMult = 0f; c.storagePriceMult = 0f;
                }
                else if (original.TryGetValue(island, out var o)) { c.transportPriceMult = o.x; c.storagePriceMult = o.y; original.Remove(island); }
            }
        }
        internal static void Restore()
        {
            foreach (var kv in original) { var c = Carrier(kv.Key); if (c) { c.transportPriceMult = kv.Value.x; c.storagePriceMult = kv.Value.y; } }
            original.Clear();
        }
    }

    internal static class OfficeCrew
    {
        internal const string Guid = "com.zorkinian.virtualcrew";
        internal static readonly string[] RoleNames = { "Deckhand", "Navigator", "Pilot", "First Officer", "Chef", "Quartermaster", "Supercargo", "Lookout", "Steward" };
        private static readonly string[] RoleKeys = { "Deckhand", "Navigator", "Pilot", "ChiefOfficer", "Chef", "Quartermaster", "Supercargo", "Lookout", "Steward" };
        private static readonly int[] HubOdds = { 100, 20, 20, 10, 10, 10, 10, 10, 10 };
        private static readonly string[] SpareNames = { "Abel", "Bram", "Cato", "Dirk", "Elias", "Fenn", "Gideon", "Hale", "Ivo", "Jory", "Kesh", "Lorne" };
        private static bool tried; private static Type manager, crewman, role; private static ConstructorInfo make; private static string[] names;
        internal sealed class Candidate { internal int Slot, Role; internal string Name, Stats; internal object Crewman; internal bool Hired; internal int[] Abilities; }
        internal static readonly string[] AbilityNames = { "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma" };
        internal static bool Available { get { Find(); return make != null; } }
        private static void Find()
        {
            if (tried) return; tried = true;
            if (!Content.ModLoaded(Guid)) return;
            manager = VisibleTraderEntry.FleetCompat.TypeOf("SailwindVirtualCrew.VirtualCrewManager"); crewman = VisibleTraderEntry.FleetCompat.TypeOf("SailwindVirtualCrew.Crewman"); role = VisibleTraderEntry.FleetCompat.TypeOf("SailwindVirtualCrew.ShipRole");
            if (manager == null || crewman == null || role == null) { Plugin.Log.LogWarning("Trade office: Virtual Crew is loaded, but its classes aren't as expected; no crew at the office."); return; }
            make = crewman.GetConstructor(new[] { typeof(string), role, typeof(System.Random) });
            names = (AccessTools.Field(manager, "CrewNamePool")?.GetValue(null) as string[]) ?? SpareNames;
            if (make == null || AccessTools.Property(manager, "Instance") == null || AccessTools.Property(manager, "Crew") == null) { make = null; Plugin.Log.LogWarning("Trade office: Virtual Crew's crewman or crew list isn't as expected; no crew at the office."); }
        }
        private static object Manager => AccessTools.Property(manager, "Instance").GetValue(null, null);
        internal static int Period => Math.Max(0, GameState.day) / 7;
        internal static List<Candidate> Candidates(int house)
        {
            var list = new List<Candidate>(); Find(); if (make == null) return list;
            int period = Period, slot = Office.Slot(house); var st = World.State?.office;
            int hired = st?.crewHired != null && st.crewPeriod != null && slot >= 0 && st.crewPeriod[slot] == period ? st.crewHired[slot] : 0;
            var rng = new System.Random(unchecked(house * 1000003 + period * 7919 + 17));
            for (int i = 0; i < 5; i++)
            {
                string name = names[rng.Next(names.Length)]; int roll = rng.Next(200), r = 0;
                for (int sum = HubOdds[0]; roll >= sum && r < HubOdds.Length - 1; ) { r++; sum += HubOdds[r]; }
                var c = make.Invoke(new object[] { name, Enum.Parse(role, RoleKeys[r]), new System.Random(rng.Next()) });
                var abilities = Abilities(c);
                list.Add(new Candidate { Slot = i, Role = r, Name = name, Crewman = c, Hired = (hired & (1 << i)) != 0, Abilities = abilities, Stats = Stats(abilities) });
            }
            return list;
        }
        private static int[] Abilities(object c)
        {
            var values = new int[AbilityNames.Length];
            for (int k = 0; k < AbilityNames.Length; k++)
            {
                var m = (MemberInfo)AccessTools.Property(crewman, "Adv" + AbilityNames[k]) ?? AccessTools.Field(crewman, "Adv" + AbilityNames[k]);
                object v = m is PropertyInfo p ? p.GetValue(c, null) : m is FieldInfo f ? f.GetValue(c) : null;
                values[k] = v is int n ? n : -1;
            }
            return values;
        }
        private static string Stats(int[] abilities)
        {
            var parts = new List<string>();
            for (int k = 0; k < AbilityNames.Length; k++) if (abilities[k] >= 0) parts.Add(AbilityNames[k].Substring(0, 3) + " " + abilities[k]);
            return string.Join(" · ", parts.ToArray());
        }
        internal static int Beds()
        {
            Find(); if (make == null) return -1;
            try
            {
                var locator = VisibleTraderEntry.FleetCompat.TypeOf("SailwindVirtualCrew.LocatorUtils"); var count = locator != null ? AccessTools.Method(locator, "CountBeds", Type.EmptyTypes) : null;
                return count != null ? (int)count.Invoke(null, null) : -1;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: Virtual Crew's beds not counted: " + (e.InnerException ?? e).Message); return -1; }
        }
        internal static string[] Aboard(out int salary, out int shares)
        {
            salary = shares = -1; Find(); if (make == null) return new string[0];
            try
            {
                var m = Manager; var crew = AccessTools.Property(manager, "Crew").GetValue(m, null) as System.Collections.IList;
                var pay = AccessTools.Property(manager, "DailySalaryPay"); var cut = AccessTools.Property(manager, "CrewProfitSharePercent");
                if (pay != null) salary = (int)pay.GetValue(m, null);
                if (cut != null) shares = (int)cut.GetValue(m, null);
                var names = new List<string>(); if (crew == null) return names.ToArray();
                var name = AccessTools.Property(crewman, "Name"); var job = AccessTools.Property(crewman, "Role");
                foreach (var c in crew)
                {
                    string key = job != null ? job.GetValue(c, null)?.ToString() : null; int r = key != null ? Array.IndexOf(RoleKeys, key) : -1;
                    names.Add((name != null ? name.GetValue(c, null) as string : null) + (r >= 0 ? ", " + RoleNames[r] : key != null ? ", " + key : ""));
                }
                return names.ToArray();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: Virtual Crew's crew not read: " + (e.InnerException ?? e).Message); return new string[0]; }
        }
        internal static string Refusal(int house, Candidate c)
        {
            if (!Available) return "Needs the Virtual Crew mod";
            if (c == null) return "Choose a candidate";
            if (c.Hired) return "Hired";
            if (c.Role == 3 && FirstOfficers() >= 2) return "At most 2 First Officers";
            return null;
        }
        private static int FirstOfficers() { var p = AccessTools.Property(manager, "FirstOfficerCount"); return p != null ? (int)p.GetValue(Manager, null) : 0; }
        internal static bool Hire(int house, Candidate c)
        {
            var why = Refusal(house, c); if (why != null) { Notice.Show(why); return false; }
            try
            {
                var crew = AccessTools.Property(manager, "Crew").GetValue(Manager, null) as System.Collections.IList;
                if (crew == null) { Notice.Show("Virtual Crew's crew isn't ready"); return false; }
                crew.Add(c.Crewman);
                var st = Office.State; int slot = Office.Slot(house);
                Office.Fit(ref st.crewHired, Office.SlotCount(st)); Office.Fit(ref st.crewPeriod, Office.SlotCount(st));
                if (st.crewPeriod[slot] != Period) { st.crewPeriod[slot] = Period; st.crewHired[slot] = 0; }
                st.crewHired[slot] |= 1 << c.Slot; c.Hired = true;
                if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound();
                Notice.Show(c.Name + " hired as " + RoleNames[c.Role]);
                Plugin.Log.LogInfo("Trade office: " + c.Name + " (" + RoleNames[c.Role] + ") hired at the " + LoanEntry.Pledges.Name(house) + ".");
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: the hire failed: " + (e.InnerException ?? e).Message); Notice.Show("The hire failed"); return false; }
        }
    }

    internal static class OfficeBook
    {
        internal const float Discount = .9f, AbsentSupply = -.5f;
        internal const int DailyLimit = 10;
        internal static int Opening, Current;
        internal static bool Unsealable(int g)
        {
            var p = PrefabsDirectory.instance ? PrefabsDirectory.instance.GetGood(g) : null; var c = p ? p.GetComponent<ShipItemCrate>() : null;
            return c && c.amount > 0f;
        }
        internal static bool Offered(int g) => Unsealable(g) || WaterEntry.CargoCondition.LiquidCargo.Contains(g);
        internal const string LeftColor = "#010432";
        internal static bool FromOtherSources(EconomyUI ui, IslandMarket m, int g, out int office)
        {
            office = Active(ui);
            return office != 0 && m && g > 0 && !Rules.OfficeLeavesOut(g) && Absent(m, g) && Offered(g);
        }
        internal static bool Absent(IslandMarket m, int g) =>
            !m.HasGood(g) && Rules.OfficeAbsent(false, m.production != null && g >= 0 && g < m.production.Length ? m.production[g] : 0f);
        internal static int Active(EconomyUI ui)
        {
            if (Current == 0 || !ui || !ui.uiActive || !World.Ready) return 0;
            var m = Fields.Get<IslandMarket>(ui, "currentIsland"); var p = Office.PortOf(Current);
            return m && p && m.GetPort() == p && Office.Working(Current, OfficeUpgrade.Cooperation) ? Current : 0;
        }
        internal static int Left(int house)
        {
            var st = World.State?.office; int i = Office.Slot(house);
            if (st?.coopDay == null || st.coopCount == null || i < 0 || st.coopDay[i] != GameState.day) return DailyLimit;
            return Math.Max(0, DailyLimit - st.coopCount[i]);
        }
        internal static void Count(int house, int n)
        {
            var st = Office.State; int i = Office.Slot(house);
            Office.Fit(ref st.coopDay, Office.SlotCount(st)); Office.Fit(ref st.coopCount, Office.SlotCount(st));
            if (st.coopDay[i] != GameState.day) { st.coopDay[i] = GameState.day; st.coopCount[i] = 0; }
            st.coopCount[i] += n;
        }
        internal static int BuyRaw(IslandMarket m, int g, double stock, bool absent)
        {
            float p = absent ? m.GetGoodPriceAtSupply(g, AbsentSupply * MarketEntry.Economy.PricingCap(m, g)) : m.GetGoodPriceAtSupply(g, (float)stock);
            return Mathf.RoundToInt(p * (1 + (float)Rules.Spread(p)) * (absent ? 1f : Discount));
        }
        internal static bool Marked(Good good, IslandMarket m)
        {
            var item = good ? good.GetComponent<ShipItem>() : null; var r = item ? CargoRecords.Of(item) : null;
            return r != null && m && r.officePort == m.GetPortIndex() + 1;
        }
    }
    public sealed class OfficeBookMark : MonoBehaviour { internal int house; }
    [HarmonyPatch(typeof(GPButtonPortMissions), "OnActivate")] internal static class OfficeBookClickPatch
    {
        static void Prefix(GPButtonPortMissions __instance) { var b = __instance ? __instance.GetComponent<OfficeBookMark>() : null; OfficeBook.Opening = b ? b.house : 0; }
        static void Finalizer() { OfficeBook.Opening = 0; }
    }
    internal static class OfficeBookOpenPatch { internal static void Prefix() => OfficeBook.Current = OfficeBook.Opening; }
    internal static class OfficeBookClosePatch { internal static void Postfix() => OfficeBook.Current = 0; }
    [HarmonyPatch(typeof(EconomyUI), "RefreshGoodsList")] internal static class OfficeBookListPatch
    {
        static void Postfix(EconomyUI __instance)
        {
            var m = Fields.Get<IslandMarket>(__instance, "currentIsland"); var buttons = Fields.Get<EconomyUIButton[]>(__instance, "goodsListButtons");
            var materials = Fields.Get<Material[]>(__instance, "buttonMaterials"); if (!m || buttons == null || materials == null || materials.Length == 0) return;
            bool book = OfficeBook.Active(__instance) != 0;
            var deck = materials.Length > 3 ? WharfGoods.AtPort(m).ToList() : new List<Good>(); var area = deck.Count > 0 ? m.GetWarehouseArea() : null;
            if (!book && !area) return;
            foreach (var b in buttons)
            {
                if (!b) continue; int g = b.index;
                if (g == __instance.currentSelectedGood || g <= 0 || g >= m.currentPlayerGoods.Length || m.currentPlayerGoods[g] > 0) continue;
                if (area && MarketEntry.BulkTrade.Sellable(deck, m, g, area, true).Any()) b.SetButtonMaterial(materials[3]);
                else if (book && OfficeBook.FromOtherSources(__instance, m, g, out int office) && OfficeBook.Left(office) > 0) b.SetButtonMaterial(materials[0]);
            }
        }
    }

    internal struct FleetSeat { internal int Ship, House, Hull, Kind, Units; internal bool Own; }
    internal sealed class StoredHull { internal int SaveIndex, Hull, Fee, Coin; internal bool Original; internal string Name, Yard, Rig; }
    internal static class ShipwrightYards
    {
        internal const string Api = "ShipwrightAndTransport.FleetMoveApi", Missing = "Shipwright and Transport can't move the ship now";
        internal static Func<int, string[]> ReadyCall; internal static Func<int, int, string> CheckCall; internal static Func<int, int, int, string> HoldCall, JoinCall; internal static bool Sought;
        private static bool Found()
        {
            if (Sought) return JoinCall != null;
            Sought = true;
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(Api, false)).FirstOrDefault(x => x != null); if (type == null) return false;
            T Bind<T>(string name, params Type[] args) where T : class
            {
                var m = type.GetMethod(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, null, args, null);
                return m == null ? null : Delegate.CreateDelegate(typeof(T), m, false) as T;
            }
            ReadyCall = Bind<Func<int, string[]>>("Ready", typeof(int)); CheckCall = Bind<Func<int, int, string>>("Check", typeof(int), typeof(int));
            HoldCall = Bind<Func<int, int, int, string>>("Hold", typeof(int), typeof(int), typeof(int)); JoinCall = Bind<Func<int, int, int, string>>("Join", typeof(int), typeof(int), typeof(int));
            if (ReadyCall != null && CheckCall != null && HoldCall != null && JoinCall != null) return true;
            JoinCall = null; Plugin.Log?.LogWarning("Trade office: no trader can move to a stored ship: Shipwright and Transport's " + Api + " changed.");
            return false;
        }
        internal static StoredHull Read(string line)
        {
            var f = (line ?? "").Split('\t'); if (f.Length < 8) return null;
            int N(int k) => int.TryParse(f[k], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : -1;
            var h = new StoredHull { SaveIndex = N(0), Name = f[1], Hull = N(2), Yard = f[3], Fee = N(4), Coin = N(5), Original = N(6) == 1, Rig = f[7] };
            return h.SaveIndex > 0 && h.Hull >= 0 && h.Fee >= 0 && Rules.RegionIndex(h.Coin) ? h : null;
        }
        internal static List<StoredHull> Ready(int region)
        {
            var list = new List<StoredHull>(); if (!Found()) return list;
            try { foreach (string line in ReadyCall(region) ?? new string[0]) { var h = Read(line); if (h != null) list.Add(h); } }
            catch (Exception e) { Plugin.Log?.LogWarning("Trade office: the stored ships not read: " + e.Message); list.Clear(); }
            return list;
        }
        private static string Asked(Func<string> call)
        {
            if (!Found()) return Missing;
            try { return call(); } catch (Exception e) { Plugin.Log?.LogWarning("Trade office: Shipwright and Transport's answer on a stored ship: " + e.Message); return Missing; }
        }
        internal static string Check(int saveIndex, int fee) => Asked(() => CheckCall(saveIndex, fee));
        internal static string Hold(int saveIndex, int fee, int trader) => Asked(() => HoldCall(saveIndex, fee, trader));
        internal static string Join(int saveIndex, int fee, int trader) => Asked(() => JoinCall(saveIndex, fee, trader));
    }
    internal static class OfficeFleet
    {
        internal const int PerOffice = 3, Window = Rules.SumDays, FirstId = 100000, TripLog = 35, CostParts = 4;
        internal static readonly OfficeKindRow[] Table = Content.OfficeKinds();
        internal static readonly string[] Kinds = Table.Select(r => r.Name).ToArray();
        internal static readonly RouteProfitRow[] RouteRows = Content.RouteProfits();
        private static readonly OfficeHullRow[] HullRows = Content.OfficeHulls();
        internal static OfficeHullRow HullOn(int kind, int hull) { foreach (var r in HullRows) if (r.Kind == kind && r.Hull == hull) return r; return null; }
        internal static float Middle(int kind, int hull) => HullOn(kind, hull)?.Middle ?? Clamped(kind).Middle;
        private static double Alone(FleetSeat x, int kind, RouteProfitRow r)
        {
            var own = HullOn(kind, x.Hull); int region = Office.Region(x.House);
            return own != null && region >= 0 && region < own.Alone.Length ? own.Alone[region] : r.Alone;
        }
        internal static float HomeGrowth(int kind, int weight, int hull, TraderState t)
        {
            if (kind < 0 || kind >= Table.Length || Table[kind].HomeWeight <= 0) return 0;
            double own = AnyRoute(hull, t) ? FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverSmallHome) : 0;
            return own > 0 ? (float)own : Rules.TraderHomeCapacity(Table[kind].HomeWeight, weight);
        }
        internal static float HomeGrowth(int i, BoatState b, out int region)
        {
            region = -1; if (!Assigned(i)) return 0;
            region = Office.Region(Office.State.fleetHouse[i]); return HomeGrowth(Office.State.fleetKind[i], b.weight, Office.State.fleetHull[i], FleetTraderEntry.FleetTraders.Of(i));
        }
        internal const int BigUnits = 130;
        private static OfficeKindRow Clamped(int kind) => Table[Mathf.Clamp(kind, 0, Table.Length - 1)];
        internal static float OldShare(int kind, int units) { if (kind < 0) return 0f; var r = Clamped(kind); return units >= BigUnits ? r.OldShareBig : r.OldShare; }
        internal static float StartSum(int kind, int units) { var r = Clamped(kind); return units >= BigUnits ? r.StartBig : r.Start; }
        internal static int[] Allowed(int hull) => Enumerable.Range(0, Table.Length).Where(k => Array.IndexOf(Table[k].Hulls, hull) >= 0).ToArray();
        internal static int[] Allowed(int hull, TraderState t) => AnyRoute(hull, t) && Allowed(hull).Length > 0 ? Enumerable.Range(0, Table.Length).ToArray() : Allowed(hull);
        private static bool AnyRoute(int hull, TraderState t) => t != null && FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverAnyRoute) > 0 && SmallHull(hull);
        private static float StartSum(int i, int kind, TraderState t) => StartSum(SeatOf(i), kind, t);
        private static float StartSum(FleetSeat x, int kind, TraderState t)
        {
            if (AnyRoute(x.Hull, t)) for (int k = 0; k < Table.Length; k++) if (Table[k].Market == RouteMarket.Small) return StartSum(k, 0);
            return StartSum(kind, PlainUnits(x));
        }
        internal static FleetSeat SeatOf(int i)
        {
            var x = new FleetSeat { Ship = -1, Kind = NotAssigned }; var s = World.State?.office;
            if (s?.fleetHouse == null || s.fleetHull == null || i < 0 || i >= Ships.Count || i >= s.fleetHouse.Length || i >= s.fleetHull.Length) return x;
            x.Ship = i; x.Own = true; x.House = s.fleetHouse[i]; x.Hull = s.fleetHull[i]; x.Units = Ships[i].units; if (s.fleetKind != null && i < s.fleetKind.Length) x.Kind = s.fleetKind[i];
            return x;
        }
        internal static FleetSeat SeatFor(int i, int hull)
        {
            var x = SeatOf(i); x.Own = false; x.Hull = hull; x.Kind = NotAssigned; x.Units = 0; var allowed = Allowed(hull);
            if (allowed.Length > 0 && RouteShape(x, allowed[0], null, out int units, out _, out _, out _)) x.Units = units;
            return x;
        }
        internal static int Capital(int region) => Content.Capital(region);
        internal static List<BoatState> Ships => World.State.playerFleet ?? (World.State.playerFleet = new List<BoatState>());
        internal static int IndexOf(BoatState b) { var l = World.State?.playerFleet; return l == null || b == null ? -1 : l.IndexOf(b); }
        internal static bool Is(BoatState b) => IndexOf(b) >= 0;
        internal const int NotAssigned = -1;
        internal static bool Assigned(int i) { var s = World.State?.office; return s?.fleetKind != null && i >= 0 && i < s.fleetKind.Length && s.fleetKind[i] >= 0; }
        internal static bool Unassigned(int i) { var s = World.State?.office; return s?.fleetKind != null && i >= 0 && i < s.fleetKind.Length && s.fleetKind[i] < 0; }
        internal static string RouteName(int kind, int region) => kind >= 0 && kind < Table.Length ? Table[kind].Route.Replace("{region}", BookUI.RegionName(region)) : "Not assigned";
        internal static string KindName(int i) => Assigned(i) ? RouteName(Mathf.Clamp(Office.State.fleetKind[i], 0, Table.Length - 1), Office.Region(Office.State.fleetHouse[i])) : "Not assigned";
        internal static string KindShort(int i) => Assigned(i) ? Kinds[Mathf.Clamp(Office.State.fleetKind[i], 0, Table.Length - 1)] : "Not assigned";
        internal static IEnumerable<int> Of(int house) { var s = World.State?.office; var l = World.State?.playerFleet; if (s?.fleetHouse == null || l == null) yield break; for (int i = 0; i < l.Count && i < s.fleetHouse.Length; i++) if (s.fleetHouse[i] == house) yield return i; }
        private static void Fit()
        {
            var s = Office.State; int n = Ships.Count;
            A[] I<A>(A[] a, int per = 1) { var r = new A[n * per]; if (a != null) Array.Copy(a, r, Math.Min(a.Length, r.Length)); return r; }
            string[] S(string[] a) { var r = new string[n]; if (a != null) Array.Copy(a, r, Math.Min(a.Length, r.Length)); return r; }
            s.fleetHouse = I(s.fleetHouse); s.fleetHull = I(s.fleetHull); s.fleetKind = I(s.fleetKind); s.fleetCost = I(s.fleetCost); s.fleetLast = I(s.fleetLast); s.fleetLife = I(s.fleetLife);
            s.fleetSums = I(s.fleetSums, Window); s.fleetSumDay = I(s.fleetSumDay); s.fleetJoined = I(s.fleetJoined); s.fleetHeld = I(s.fleetHeld); s.fleetName = S(s.fleetName); s.fleetRig = S(s.fleetRig);
            s.fleetLastCoin = I(s.fleetLastCoin); s.fleetLastCoins = I(s.fleetLastCoins); s.fleetStart = I(s.fleetStart);
            s.fleetTripDay = I(s.fleetTripDay, TripLog); s.fleetTripPort = I(s.fleetTripPort, TripLog); s.fleetTripCoin = I(s.fleetTripCoin, TripLog); s.fleetTripCoins = I(s.fleetTripCoins, TripLog);
            s.fleetTripGood = I(s.fleetTripGood, TripLog); s.fleetTripCrates = I(s.fleetTripCrates, TripLog); s.fleetPorts = S(s.fleetPorts); s.fleetGoods = S(s.fleetGoods);
            s.fleetBestPort = I(s.fleetBestPort); s.fleetBestCoin = I(s.fleetBestCoin); s.fleetBestCoins = I(s.fleetBestCoins); s.fleetBestValue = I(s.fleetBestValue);
            s.fleetKept = I(s.fleetKept); s.fleetShare = I(s.fleetShare); s.fleetTripShare = I(s.fleetTripShare, TripLog);
            s.fleetTrader = I(s.fleetTrader); s.fleetSwap = I(s.fleetSwap); s.fleetTrips = I(s.fleetTrips);
            s.fleetCosts = I(s.fleetCosts, CostParts * Window); s.fleetFrom = I(s.fleetFrom); s.fleetMiles = I(s.fleetMiles); s.fleetRoutes = S(s.fleetRoutes); s.fleetAboard = S(s.fleetAboard);
            s.fleetOwn = I(s.fleetOwn, Rules.OwnDays); s.fleetOwnDays = I(s.fleetOwnDays, Rules.OwnDays);
        }
        private static bool Fitted()
        {
            var s = Office.State; int n = Ships.Count;
            bool I(Array a, int per = 1) => a != null && a.Length >= n * per; bool S(string[] a) => a != null && a.Length >= n;
            return I(s.fleetLastCoin) && I(s.fleetLastCoins) && I(s.fleetStart) && I(s.fleetTripDay, TripLog) && I(s.fleetTripPort, TripLog) && I(s.fleetTripCoin, TripLog) &&
                I(s.fleetTripCoins, TripLog) && I(s.fleetTripGood, TripLog) && I(s.fleetTripCrates, TripLog) && S(s.fleetPorts) && S(s.fleetGoods) && I(s.fleetBestPort) &&
                I(s.fleetBestCoin) && I(s.fleetBestCoins) && I(s.fleetBestValue) && I(s.fleetKept) && I(s.fleetShare) && I(s.fleetTripShare, TripLog) && I(s.fleetTrader) && I(s.fleetSwap) &&
                I(s.fleetTrips) && I(s.fleetCosts, CostParts * Window) && I(s.fleetFrom) && I(s.fleetMiles) && S(s.fleetRoutes) && S(s.fleetAboard) && I(s.fleetOwn, Rules.OwnDays) && I(s.fleetOwnDays, Rules.OwnDays);
        }
        private static void RemoveAt(int i)
        {
            var s = Office.State; var l = Ships; if (i < 0 || i >= l.Count) return;
            var gone = FleetTraderEntry.FleetTraders.Of(i); if (gone != null && gone.moveTo != 0) MoveOff(gone, s.fleetName[i] + " left the fleet");
            FleetTraderEntry.Council.ShipGone(i);
            A[] I<A>(A[] a, int per = 1) { if (a == null) return null; var r = a.ToList(); r.RemoveRange(i * per, Math.Min(per, Math.Max(0, r.Count - i * per))); return r.ToArray(); }
            string[] S(string[] a) { if (a == null) return null; var r = a.ToList(); if (i < r.Count) r.RemoveAt(i); return r.ToArray(); }
            s.fleetHouse = I(s.fleetHouse); s.fleetHull = I(s.fleetHull); s.fleetKind = I(s.fleetKind); s.fleetCost = I(s.fleetCost); s.fleetLast = I(s.fleetLast); s.fleetLife = I(s.fleetLife);
            s.fleetSums = I(s.fleetSums, Window); s.fleetSumDay = I(s.fleetSumDay); s.fleetJoined = I(s.fleetJoined); s.fleetHeld = I(s.fleetHeld); s.fleetName = S(s.fleetName); s.fleetRig = S(s.fleetRig);
            s.fleetLastCoin = I(s.fleetLastCoin); s.fleetLastCoins = I(s.fleetLastCoins); s.fleetStart = I(s.fleetStart);
            s.fleetTripDay = I(s.fleetTripDay, TripLog); s.fleetTripPort = I(s.fleetTripPort, TripLog); s.fleetTripCoin = I(s.fleetTripCoin, TripLog); s.fleetTripCoins = I(s.fleetTripCoins, TripLog);
            s.fleetTripGood = I(s.fleetTripGood, TripLog); s.fleetTripCrates = I(s.fleetTripCrates, TripLog); s.fleetPorts = S(s.fleetPorts); s.fleetGoods = S(s.fleetGoods);
            s.fleetBestPort = I(s.fleetBestPort); s.fleetBestCoin = I(s.fleetBestCoin); s.fleetBestCoins = I(s.fleetBestCoins); s.fleetBestValue = I(s.fleetBestValue);
            s.fleetKept = I(s.fleetKept); s.fleetShare = I(s.fleetShare); s.fleetTripShare = I(s.fleetTripShare, TripLog);
            s.fleetTrader = I(s.fleetTrader); s.fleetSwap = I(s.fleetSwap); s.fleetTrips = I(s.fleetTrips);
            s.fleetCosts = I(s.fleetCosts, CostParts * Window); s.fleetFrom = I(s.fleetFrom); s.fleetMiles = I(s.fleetMiles); s.fleetRoutes = S(s.fleetRoutes); s.fleetAboard = S(s.fleetAboard);
            s.fleetOwn = I(s.fleetOwn, Rules.OwnDays); s.fleetOwnDays = I(s.fleetOwnDays, Rules.OwnDays);
            l.RemoveAt(i);
            ChangeCheck();
        }
        internal static bool Keeps(int i) { var s = World.State?.office; return s?.fleetKept != null && i >= 0 && i < s.fleetKept.Length && s.fleetKept[i] != 0; }
        internal static int Kept(int saveIndex)
        {
            if (!World.Ready) return -1;
            var s = World.State?.office; var l = World.State?.playerFleet;
            if (saveIndex == 0 || s?.fleetKept == null || l == null) return 0;
            for (int i = 0; i < l.Count && i < s.fleetKept.Length; i++) if (s.fleetKept[i] == saveIndex) return 1;
            return 0;
        }
        internal static FleetDefinition Definition(OfficeKindRow row, int region, IEnumerable<FleetDefinition> fleet)
        {
            int home = row.Home == OfficeHome.Capital ? Capital(region) : row.Home == OfficeHome.None ? -1 : region;
            return fleet.FirstOrDefault(d => d.Group == row.Group && d.Home == home && !d.Ffl);
        }
        private static readonly HashSet<string> noRowTold = new HashSet<string>();
        internal static string RowRefusal(OfficeKindRow row, int region, IEnumerable<FleetDefinition> fleet)
        {
            if (Definition(row, region, fleet) != null) return null;
            string why = "No " + row.Name + " traders in " + BookUI.RegionName(region);
            if (noRowTold.Add(row.Name + "/" + region)) Plugin.Log?.LogWarning("Trade office: " + why + ": fleet.csv has no " + row.Group + " row for that region, so the office can't send a ship on that route there.");
            return why;
        }
        private static string RowRefusal(int kind, int region) => kind < 0 || kind >= Table.Length ? null : RowRefusal(Table[kind], region, TraderEntry.FleetDefinitions.Current);
        private static bool Shape(BoatState b, int house, int hull, int kind)
        {
            if (kind < 0 || kind >= Table.Length) return false;
            int region = Office.Region(house); var def = Definition(Table[kind], region, TraderEntry.FleetDefinitions.Current);
            if (def == null) return false;
            b.group = def.Group; b.home = def.Home; b.network = def.Network();
            Sized(b, def, kind, region, hull, FleetTraderEntry.FleetTraders.Of(IndexOf(b)));
            return true;
        }
        private static void Sized(BoatState b, FleetDefinition def, int kind, int region, int hull, TraderState t)
        {
            Levered(def, kind, region, hull, t, false, out b.units, out b.weight, out float speed, out float wait);
            b.speed = speed; b.wait = wait;
        }
        private static void Reshape(BoatState b, int i)
        {
            var s = Office.State; if (i < 0 || s.fleetKind == null || i >= s.fleetKind.Length || s.fleetKind[i] < 0) return;
            int region = Office.Region(s.fleetHouse[i]); var def = Definition(Clamped(s.fleetKind[i]), region, TraderEntry.FleetDefinitions.Current);
            if (def != null) Sized(b, def, s.fleetKind[i], region, s.fleetHull[i], FleetTraderEntry.FleetTraders.Of(i));
        }
        private static double Lever(TraderState t, int lever, bool sure) => sure ? FleetTraderEntry.FleetTraders.Sure(t, lever) : FleetTraderEntry.FleetTraders.Lever(t, lever);
        private static bool SmallHull(int hull) { var h = Content.Hull(hull); return h != null && h.Class == 0; }
        private static int SmallKind()
        {
            for (int k = 0; k < Table.Length; k++) if (Table[k].Market == RouteMarket.Small) return k;
            return -1;
        }
        private static void Levered(FleetDefinition def, int kind, int region, int hull, TraderState t, bool sure, out int units, out int weight, out float speed, out float wait)
        {
            var use = def; bool small = t != null && Lever(t, Rules.LeverAnyRoute, sure) > 0 && SmallHull(hull);
            if (small)
            {
                int own = SmallKind(); var its = own < 0 ? null : Definition(Table[own], region, TraderEntry.FleetDefinitions.Current);
                if (its != null) { use = its; kind = own; }
            }
            var row = HullOn(kind, hull); units = use.Units; weight = use.Weight; speed = use.Speed; wait = use.Wait;
            if (row != null) { units = row.Units; weight = row.Weight; speed = row.Speed; } else Hold(hull, ref units, ref weight);
            if (t == null) return;
            double more = small ? Lever(t, Rules.LeverSmallHold, sure) : 1, quick = small ? Lever(t, Rules.LeverSmallSpeed, sure) : 1; if (!(more > 0)) more = 1; if (!(quick > 0)) quick = 1;
            units = Rules.TraderHold(units, more * Lever(t, Rules.LeverSlots, sure)); weight = Rules.TraderHold(weight, more * Lever(t, Rules.LeverWeight, sure));
            speed = (float)(speed * quick * Lever(t, Rules.LeverSpeed, sure)); wait = (float)(wait * Lever(t, Rules.LeverPortTime, sure));
        }
        private static void Hold(int hull, ref int units, ref int weight) { var r = Content.Hull(hull); if (r != null && r.Units >= 0) { units = r.Units; weight = r.Weight; } }
        internal static bool RouteShape(int i, int kind, out int units, out int weight, out double speed, out double hours) => RouteShape(i, kind, FleetTraderEntry.FleetTraders.Of(i), out units, out weight, out speed, out hours);
        internal static bool RouteShape(int i, int kind, TraderState t, out int units, out int weight, out double speed, out double hours) => RouteShape(SeatOf(i), kind, t, out units, out weight, out speed, out hours);
        internal static bool RouteShape(FleetSeat x, int kind, TraderState t, out int units, out int weight, out double speed, out double hours)
        {
            units = weight = 0; speed = hours = 0;
            if (x.Ship < 0 || kind < 0 || kind >= Table.Length) return false;
            int region = Office.Region(x.House); var def = Definition(Table[kind], region, TraderEntry.FleetDefinitions.Current); if (def == null) return false;
            Levered(def, kind, region, x.Hull, t, false, out units, out weight, out float fast, out float wait); speed = fast; hours = wait * .008;
            return true;
        }
        private static bool Gains(FleetSeat x, int kind, TraderState t, bool sure, out double trips, out double slots)
        {
            trips = slots = 1;
            if (t == null || kind < 0 || kind >= Table.Length || x.Ship < 0) return false;
            int region = Office.Region(x.House); var def = Definition(Table[kind], region, TraderEntry.FleetDefinitions.Current); if (def == null) return false;
            Levered(def, kind, region, x.Hull, null, false, out int units, out _, out float speed, out float wait);
            Levered(def, kind, region, x.Hull, t, sure, out int hisUnits, out _, out float hisSpeed, out float hisWait);
            Rules.RouteDays(HullOn(kind, x.Hull)?.Arrivals ?? Table[kind].Arrivals, wait * .008, out double port, out double sea);
            trips = Rules.TraderTrips(port, sea, wait > 0 ? hisWait / (double)wait : 1, speed > 0 ? hisSpeed / (double)speed : 1);
            slots = units > 0 ? hisUnits / (double)units : 1;
            return true;
        }
        internal static int PlainUnits(int i) => PlainUnits(SeatOf(i));
        internal static int PlainUnits(FleetSeat x) => x.Ship < 0 ? 0 : x.Kind >= 0 && RouteShape(x, x.Kind, null, out int units, out _, out _, out _) ? units : x.Units;
        private static int NextId()
        {
            var s = Office.State; int id = Math.Max(FirstId, Math.Max(s.fleetNextId, Ships.Count == 0 ? FirstId : Ships.Max(x => x.id) + 1));
            s.fleetNextId = id + 1; return id;
        }
        internal static int Room(int region, out string why)
        {
            why = null;
            if (!World.Ready) { why = "Not available"; return 0; }
            var offices = Office.Houses.Where(h => Office.Region(h) == region && Office.Working(h, OfficeUpgrade.Fleet)).ToList();
            if (offices.Count == 0) { why = "No trade office with a trade fleet in " + BookUI.RegionName(region); return 0; }
            foreach (int h in offices) if (Of(h).Count() < PerOffice) return h;
            why = "The trade offices of " + BookUI.RegionName(region) + " have no room (3 ships each)"; return 0;
        }
        internal static string Refusal(int region, int hull)
        {
            if (Allowed(hull).Length == 0) return "Only the game's own hulls can trade";
            Room(region, out var why); return why ?? RowRefusal(Allowed(hull)[0], region);
        }
        internal static string RefusedSail(string rig)
        {
            if (string.IsNullOrEmpty(rig)) return null;
            var sails = PrefabsDirectory.instance ? PrefabsDirectory.instance.sails : null;
            foreach (var p in VisibleTraderEntry.TraderRigs.Read(rig.Split('\n')))
            {
                foreach (var m in p.ModSails) if (Rules.FleetSailRefused(m.SailName)) return m.SailName;
                foreach (var s in p.Sails)
                {
                    var sail = sails != null && s.Prefab >= 0 && s.Prefab < sails.Length && sails[s.Prefab] ? sails[s.Prefab].GetComponent<Sail>() : null;
                    if (sail && Rules.FleetSailRefused(sail.sailName)) return sail.sailName;
                }
            }
            return null;
        }
        internal static int Add(int region, int hull, string name, string rig, int kept = 0)
        {
            if (kept < 0 || kept != 0 && Kept(kept) != 0) { Plugin.Log?.LogInfo("Trade office: a ship not added to the fleet: its original (" + kept + ") is already kept for it, or the world isn't loaded."); return -1; }
            var why = Refusal(region, hull); if (why != null) { Notice.Show(why); return -1; }
            rig = WithHull(rig, hull); string refused = RefusedSail(rig); if (refused != null) { Plugin.Log.LogInfo("Trade office: a ship not added to the fleet: its rig has " + refused + "."); return -1; }
            int house = Room(region, out _); var port = Office.PortOf(house); if (!port) return -1;
            int i = Enrol(house, port.portIndex, hull, name, rig, kept); if (i < 0) return -1;
            var s = Office.State; int id = Ships[i].id;
            Notice.Show(s.fleetName[i] + " joined the " + LoanEntry.Pledges.Name(house) + "'s trade fleet: hire its trader at the office");
            Plugin.Log.LogInfo("Trade office: " + s.fleetName[i] + " (hull " + hull + ") joined the " + LoanEntry.Pledges.Name(house) + "'s fleet, trader " + id + ", waiting for its trader and route" +
                (kept != 0 ? "; its original (" + kept + ") kept in Shipwright and Transport's storage." : "."));
            return id;
        }
        private static int Enrol(int house, int port, int hull, string name, string rig, int kept)
        {
            var allowed = Allowed(hull); if (allowed.Length == 0 || port < 0) return -1;
            var b = new BoatState { id = NextId(), origin = port, remaining = 1.25 };
            if (!Shape(b, house, hull, allowed[0])) return -1;
            b.remaining = Math.Max(1.25, b.wait);
            foreach (int p in b.network) { var m = World.Market(p); if (!m) continue; var r = TraderEntry.Fleet.Report(World.MarketData(p).reports, p); if (r != null) TraderEntry.Fleet.PutReport(b.reports, r); }
            Ships.Add(b); Fit();
            var s = Office.State; int i = Ships.Count - 1;
            s.fleetHouse[i] = house; s.fleetHull[i] = hull; s.fleetKind[i] = NotAssigned; s.fleetName[i] = string.IsNullOrEmpty(name) ? LoanEntry.Pledges.Name(hull) : name; s.fleetRig[i] = rig; s.fleetJoined[i] = GameState.day; s.fleetSumDay[i] = GameState.day;
            s.fleetKept[i] = kept;
            return i;
        }
        internal static bool WharfBerth(BoatState b, int port) =>
            b != null && Rules.WharfBerthFor(Is(b), b.destination, b.origin, port, OfficeWharves.StandingPorts());
        internal static string WithHull(string rig, int hull)
        {
            if (string.IsNullOrEmpty(rig)) return rig;
            var lines = rig.Split('\n'); var f = lines[0].Split(' ');
            if (f.Length >= 3 && f[0] == "plan") { f[2] = hull.ToString(System.Globalization.CultureInfo.InvariantCulture); lines[0] = string.Join(" ", f); }
            return string.Join("\n", lines);
        }
        internal static string KindRefusal(int i, int kind) => KindRefusal(i, kind, FleetTraderEntry.FleetTraders.Of(i));
        internal static string KindRefusal(int i, int kind, TraderState t) => KindRefusal(SeatOf(i), kind, t);
        internal static string KindRefusal(FleetSeat x, int kind, TraderState t)
        {
            if (x.Ship < 0) return "No ship";
            if (!Allowed(x.Hull, t).Contains(kind)) return "This hull can't take that route";
            string noRow = RowRefusal(kind, Office.Region(x.House)); if (noRow != null) return noRow;
            int needed = Table[kind].ChronosRep;
            if (needed > 0 && kind != x.Kind && MarketEntry.Reputations.Level(MarketEntry.Reputations.Chronos) < needed) return "Needs Chronos reputation " + needed;
            return null;
        }
        internal static void SetKind(int i, int kind)
        {
            var why = KindRefusal(i, kind); if (why != null) { Notice.Show(why); return; }
            if (!Fitted()) Fit();
            if (Route(i, kind)) Notice.Show(Office.State.fleetName[i] + "'s route: " + RouteName(kind, Office.Region(Office.State.fleetHouse[i])) + ". It sails after its time in port");
            Terms(i);
        }
        private static bool Route(int i, int kind)
        {
            var s = Office.State; var b = Ships[i]; int was = s.fleetKind[i];
            Roll(i, GameState.day);
            if (was >= 0 && was != kind) ClearOwn(i);
            s.fleetKind[i] = kind;
            if (b.destination < 0 && b.goods.Length == 0) Shape(b, s.fleetHouse[i], s.fleetHull[i], kind);
            if (was >= 0) return false;
            b.remaining = Math.Max(1.25, b.wait);
            if (s.fleetStart == null || s.fleetStart.Length < Ships.Count) Fit();
            s.fleetStart[i] = GameState.day;
            Plugin.Log?.LogInfo("Trade office: " + s.fleetName[i] + " (trader " + b.id + ") given its route, " + Kinds[kind] + ", on day " + GameState.day + ".");
            return true;
        }
        private static void ClearOwn(int i)
        {
            var s = Office.State; int n = Rules.OwnDays;
            if (s.fleetOwn != null && (i + 1) * n <= s.fleetOwn.Length) Array.Clear(s.fleetOwn, i * n, n);
            if (s.fleetOwnDays != null && (i + 1) * n <= s.fleetOwnDays.Length) Array.Clear(s.fleetOwnDays, i * n, n);
        }
        internal static void Dismiss(int i)
        {
            if (i < 0 || i >= Ships.Count) return;
            var t = FleetTraderEntry.FleetTraders.Of(i);
            if (t != null && t.angry) { Notice.Show(Rules.SellRefused(FleetTraderEntry.FleetTraders.Woman(t))); return; }
            string busy = FleetTraderEntry.FleetTraders.Busy(t); if (busy != null) { Notice.Show(busy); return; }
            string name = Office.State.fleetName[i]; bool kept = Keeps(i);
            if (t != null) LetGo(i, t, Rules.MoodLetGo);
            int paid = Leave(i, RecordKind.Dismissed);
            if (paid >= 0) Notice.Show(kept ? name + " returned to Shipwright's storage" : name + " sold: " + paid + " gold into the treasury");
        }
        internal static int LeavePay(int i)
        {
            bool kept = Keeps(i); var hull = kept ? null : LoanEntry.Pledges.Find(Office.State.fleetHull[i]);
            return Rules.FleetLeavePay(hull ? hull.price : 0, kept);
        }
        private static int Leave(int i, RecordKind kind)
        {
            var s = Office.State; if (i < 0 || i >= Ships.Count) return -1;
            int house = s.fleetHouse[i], region = Office.Region(house), paid = LeavePay(i);
            int gold = Office.TreasuryAt(s.treasury, region, MarketEntry.FxRules.GoldCurrency);
            s.treasury[gold] = (int)Math.Min(int.MaxValue, (long)s.treasury[gold] + paid);
            OfficeRecords.Add(house, kind, MarketEntry.FxRules.GoldCurrency, paid);
            if (paid > 0) Office.PayOwed(region);
            RemoveAt(i);
            return paid;
        }
        internal static void Loaded()
        {
            Restride();
            var s = World.State?.office; if (s?.fleetRig == null || World.State.playerFleet == null) return;
            bool older = s.fleetTrips == null;
            if (s.fleetShare == null) ReadShares();
            if (older) StartSums();
            if (s.fleetHeld != null) Array.Clear(s.fleetHeld, 0, s.fleetHeld.Length);
            for (int i = 0; i < Ships.Count && i < s.fleetRig.Length; i++) if (Keeps(i)) s.fleetRig[i] = VisibleTraderEntry.FleetCompat.WithEmblems(s.fleetRig[i], s.fleetKept[i], null);
            for (int i = Math.Min(Ships.Count, s.fleetRig.Length) - 1; i >= 0; i--)
            {
                var missing = VisibleTraderEntry.TraderRigs.Missing(s.fleetRig[i]); if (missing.Count == 0) continue;
                string name = s.fleetName[i], mods = string.Join(", ", missing.Select(g => g == VisibleTraderEntry.TraderRigs.ShipyardExpansionGuid ? "Shipyard Expansion" : g).ToArray());
                bool kept = Keeps(i); int paid = Leave(i, RecordKind.Removed);
                Notice.Show(name + " left the trade fleet: its rig needs " + mods + ". " + (kept ? "Back in Shipwright's storage" : paid + " gold into the treasury"));
                Plugin.Log.LogWarning("Trade office: " + name + " left the fleet at the load: its rig needs " + mods + ", not loaded; " +
                    (kept ? "its original back in Shipwright and Transport's storage, nothing paid." : paid + " gold (80% of its hull) into the treasury."));
            }
        }
        private static void ReadShares()
        {
            Fit(); var s = Office.State;
            for (int i = 0; i < Ships.Count; i++)
            {
                if (s.fleetKind[i] < 0) continue;
                float share = OldShare(s.fleetKind[i], Ships[i].units);
                s.fleetShare[i] = share; s.fleetLife[i] = Whole(s.fleetLife[i] / (double)share);
                for (int at = i * TripLog; at < (i + 1) * TripLog; at++) if (s.fleetTripPort[at] > 0) s.fleetTripShare[at] = share;
            }
        }
        private static void StartSums()
        {
            Fit(); var s = Office.State; int today = GameState.day;
            Array.Clear(s.fleetSums, 0, s.fleetSums.Length);
            var old = new int[1];
            for (int i = 0; i < Ships.Count; i++)
            {
                s.fleetFrom[i] = today;
                int count = 0; while (count < TripLog && s.fleetTripPort[i * TripLog + count] > 0) count++;
                byte[] log = null;
                for (int r = count - 1; r >= 0; r--)
                {
                    int at = i * TripLog + r; old[Rules.TripProfit] = Rules.OfficeTripProfit(s.fleetTripCoins[at], s.fleetTripShare[at]);
                    log = Rules.TripLogged(log, Rules.TripRecord(old, null, null, null, null), TripLog);
                }
                s.fleetTrips[i] = log;
                float share = s.fleetShare[i];
                if (s.fleetBestPort[i] > 0 && share > 0) { s.fleetBestCoins[i] = Rules.OfficeTripProfit(s.fleetBestCoins[i], share); s.fleetBestValue[i] = Rules.OfficeTripProfit(s.fleetBestValue[i], share); }
            }
        }
        private static int Whole(double value) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Math.Round(value)));
        private static void Restride()
        {
            var s = World.State?.office; int n = World.State?.playerFleet?.Count ?? 0; if (s == null || n == 0) return;
            A[] R<A>(A[] a)
            {
                if (a == null || a.Length == n * TripLog || a.Length % n != 0) return a;
                int per = a.Length / n; var r = new A[n * TripLog];
                for (int i = 0; i < n; i++) Array.Copy(a, i * per, r, i * TripLog, Math.Min(per, TripLog));
                return r;
            }
            s.fleetTripDay = R(s.fleetTripDay); s.fleetTripPort = R(s.fleetTripPort); s.fleetTripCoin = R(s.fleetTripCoin); s.fleetTripCoins = R(s.fleetTripCoins);
            s.fleetTripGood = R(s.fleetTripGood); s.fleetTripCrates = R(s.fleetTripCrates); s.fleetTripShare = R(s.fleetTripShare);
        }
        internal static bool Held(BoatState b)
        {
            int i = IndexOf(b); var s = World.State?.office; if (i < 0 || s?.fleetHouse == null || i >= s.fleetHouse.Length) return false;
            return b.destination < 0 && (Unassigned(i) || !FleetTraderEntry.FleetTraders.Has(i) || Changing(i) || !Office.Working(s.fleetHouse[i], OfficeUpgrade.Fleet));
        }
        internal static bool Changing(int i) { var t = FleetTraderEntry.FleetTraders.Of(i); return t != null && t.changeWith != 0; }
        private const string NoMoney = "no money for cargo", Demanding = Rules.Demanding;
        internal static bool Stopped(int i) { var t = FleetTraderEntry.FleetTraders.Of(i); return t != null && t.stopped && i < Ships.Count && Ships[i].destination < 0; }
        internal static bool Angry(int i) { var t = FleetTraderEntry.FleetTraders.Of(i); return t != null && t.angry && i < Ships.Count && Ships[i].destination < 0; }
        internal static int ClerkStage(int region)
        {
            var s = Office.State; int sum = 0, n = 0;
            for (int i = 0; s.fleetHouse != null && i < Ships.Count && i < s.fleetHouse.Length; i++)
            {
                var t = FleetTraderEntry.FleetTraders.Of(i);
                if (t != null && Office.Region(s.fleetHouse[i]) == region) { sum += t.opinion; n++; }
            }
            return Rules.ClerkStage(sum, n);
        }
        internal static string ClerkWarning(int region)
        {
            var s = Office.State; var told = new List<string>(); int first = -1;
            for (int i = 0; s.fleetHouse != null && i < Ships.Count && i < s.fleetHouse.Length; i++)
            {
                if (!Angry(i) || Office.Region(s.fleetHouse[i]) != region) continue;
                if (first < 0) first = i;
                told.Add(FleetTraderEntry.FleetTraders.NameOf(FleetTraderEntry.FleetTraders.Of(i)) + " at " + PortName(Ships[i].origin));
            }
            if (first < 0) return null;
            if (told.Count > 1) return Rules.ClerkWarnMany(told.Count, string.Join(", ", told.ToArray()));
            var a = FleetTraderEntry.FleetTraders.Of(first);
            return Rules.ClerkWarnOne(FleetTraderEntry.FleetTraders.NameOf(a), s.fleetName[first], PortName(Ships[first].origin), FleetTraderEntry.FleetTraders.Woman(a));
        }
        private static int[] payPurse, payTreasury, payLent, payRepaid, payShared, payWages; private static double[] payRates;
        private static void Scratch(int n)
        {
            if (payPurse != null && payPurse.Length == n) return;
            payPurse = new int[n]; payTreasury = new int[n]; payLent = new int[n]; payRepaid = new int[n]; payShared = new int[n]; payWages = new int[n]; payRates = new double[n];
        }
        internal static void Purse(TraderState t)
        {
            int n = Content.RegionCount;
            if (t.purse == null) t.purse = new int[n]; else if (t.purse.Length < n) Array.Resize(ref t.purse, n);
        }
        private static void ReadTreasury(OfficeState s, int region, int[] into) { for (int c = 0; c < into.Length; c++) into[c] = s.treasury[Office.TreasuryAt(s.treasury, region, c)]; }
        private static void WriteTreasury(OfficeState s, int region, int[] from) { for (int c = 0; c < from.Length; c++) s.treasury[Office.TreasuryAt(s.treasury, region, c)] = from[c]; }
        private static void Record(int house, RecordKind kind, int[] coins, int sign) { for (int c = 0; c < coins.Length; c++) if (coins[c] != 0) OfficeRecords.Add(house, kind, c, sign * (long)coins[c]); }
        internal static double Budget(BoatState b)
        {
            int i = IndexOf(b); var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null) return 0;
            var s = Office.State; if (s.fleetHouse == null || i >= s.fleetHouse.Length) return 0;
            var smooth = MarketEntry.Fx.State.smooth; int region = Office.Region(s.fleetHouse[i]); double sum = 0;
            for (int c = 0; c < Content.RegionCount; c++)
            {
                if (!(smooth[c] > 0)) continue;
                if (t.purse != null && c < t.purse.Length) sum += Math.Max(0, t.purse[c]) / smooth[c];
                sum += Math.Max(0, s.treasury[Office.TreasuryAt(s.treasury, region, c)]) / smooth[c];
            }
            return sum;
        }
        internal static bool Pay(BoatState b, int currency, double coins)
        {
            int i = IndexOf(b); var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || !Rules.RegionIndex(currency)) return false;
            var s = Office.State; if (s.fleetHouse == null || i >= s.fleetHouse.Length) return false;
            int n = Content.RegionCount, house = s.fleetHouse[i], region = Office.Region(house); var fx = MarketEntry.Fx.State;
            Purse(t); Scratch(n);
            Array.Copy(t.purse, payPurse, n); ReadTreasury(s, region, payTreasury); Array.Copy(fx.rates, payRates, n); Array.Clear(payLent, 0, n);
            double loan = 0;
            if (!Rules.TraderPay(payPurse, payTreasury, fx.smooth, payRates, currency, Rules.TraderCoins(coins), payLent, ref loan)) return false;
            Array.Copy(payPurse, t.purse, n); WriteTreasury(s, region, payTreasury); Array.Copy(payRates, fx.rates, n);
            t.loan += loan; Record(house, RecordKind.Lent, payLent, -1);
            return true;
        }
        internal static void Refused(BoatState b, double hour)
        {
            int i = IndexOf(b); var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || t.stopped) return;
            t.stopped = true; t.stoppedAt = hour; t.stopAngry = false;
            string name = Office.State.fleetName[i];
            Notice.Show(name + " waits in port at " + PortName(b.origin) + ": " + NoMoney);
            Plugin.Log?.LogInfo("Trade office: " + name + " (trader " + b.id + ") stopped at " + PortName(b.origin) + ": the trader and the treasury hold no money for cargo.");
        }
        internal static void Departed(BoatState b, double hour)
        {
            int i = IndexOf(b); var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null) return;
            if (t.stopped) EndStop(t, hour);
            t.left = hour; t.tripEvent = 0; t.eventHour = 0; t.eventDay = (int)Math.Floor(hour / 24);
            if (Assigned(i)) t.divisor = Divisor(i, RowOf(i, Office.State.fleetKind[i]));
        }
        internal static void Leaves(BoatState b, double hour)
        {
            int i = IndexOf(b); var t = FleetTraderEntry.FleetTraders.Of(i);
            if (t != null && t.next) Effect(i, t, hour);
        }
        internal static bool Demands(BoatState b, double hour)
        {
            int i = IndexOf(b); var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || !t.angry) return false;
            if (t.stopped) return true;
            t.stopped = true; t.stoppedAt = hour; t.stopAngry = true;
            Plugin.Log?.LogInfo("Trade office: " + Office.State.fleetName[i] + " (trader " + b.id + ") stopped at " + PortName(b.origin) + ": " + FleetTraderEntry.FleetTraders.NameOf(t) + " is Angry and demands a new deal.");
            return true;
        }
        private static void Running(int hull, out int hands, out double wear, out int dues)
        {
            var h = Content.Hull(hull); int size = h != null ? h.Class : 1;
            hands = Rules.TraderHands(h != null ? h.Hands : 0, size, h != null ? h.Length : 0, h != null ? h.Beam : 0);
            wear = Rules.TraderWear(h != null ? h.Wear : 0, size); dues = Rules.TraderDues(h != null ? h.Dues : 0, size);
        }
        private static RouteProfitRow RowOf(int i, int kind) => RowOf(SeatOf(i), kind);
        private static RouteProfitRow RowOf(FleetSeat x, int kind) => Rules.RouteRow(RouteRows, kind, Office.Region(x.House), PlainUnits(x) >= BigUnits);
        private static double Divisor(int i, RouteProfitRow r) => Divisor(SeatOf(i), r);
        private static double Divisor(FleetSeat x, RouteProfitRow r)
        {
            var s = Office.State; int region = Office.Region(x.House), small = 0, medium = 0, chronos = 0, abroad = 0; double slots = 0;
            for (int j = 0; j < Ships.Count && j < s.fleetKind.Length; j++)
            {
                if (j == x.Ship || s.fleetKind[j] < 0) continue;
                bool here = Office.Region(s.fleetHouse[j]) == region;
                switch (Clamped(s.fleetKind[j]).Market)
                {
                    case RouteMarket.Small: if (here) small++; break;
                    case RouteMarket.Medium: if (here) medium++; break;
                    case RouteMarket.Slots: slots += Ships[j].units; break;
                    case RouteMarket.Chronos: if (here) chronos++; else abroad++; break;
                }
            }
            return Rules.RouteDivisor(r, small, medium, slots, chronos, abroad);
        }
        internal static double RouteEstimate(int i) => RouteEstimate(i, Office.State.fleetKind[i]);
        internal static double RouteEstimate(int i, int kind) => RouteEstimate(i, kind, FleetTraderEntry.FleetTraders.Of(i));
        internal static double RouteEstimate(int i, int kind, TraderState t) => RouteEstimate(SeatOf(i), kind, t);
        internal static double RouteEstimate(FleetSeat x, int kind, TraderState t)
        {
            var s = Office.State; var r = RowOf(x, kind); if (r == null) return 0;
            double table = Rules.TraderEstimate(Alone(x, kind, r), Sure(x, kind, t)), alone = table; int n = Rules.OwnDays, i = x.Ship;
            if (x.Own && kind == x.Kind && s.fleetSumDay != null && i < s.fleetSumDay.Length)
            {
                int today = GameState.day, last = s.fleetSumDay[i];
                alone = Rules.RouteOwnAlone(table, Gold(Rules.SumRead(s.fleetOwn, i * n, last, today, n)), Rules.SumRead(s.fleetOwnDays, i * n, last, today, n) / 24.0);
            }
            return alone / Divisor(x, r);
        }
        private static double Sure(FleetSeat x, int kind, TraderState t)
        {
            if (t == null || !Gains(x, kind, t, true, out double trips, out double slots)) return 1;
            var row = Clamped(kind); bool big = PlainUnits(x) >= BigUnits;
            double prices = Rules.TraderPrices(big ? row.SalesBig : row.Sales, Lever(t, Rules.LeverSell, true), Lever(t, Rules.LeverBuy, true));
            return trips * slots * prices * (Lever(t, Rules.LeverFixedPrice, true) > 0 ? big ? row.FixedBig : row.Fixed : 1);
        }
        internal static Func<int, bool> WharfServes = h => Office.Has(h, OfficeUpgrade.Wharf) && Office.Working(h, OfficeUpgrade.Wharf);
        private static double UpkeepOf(int house, TraderState t) => (t == null ? 1 : Lever(t, Rules.LeverUpkeep, false)) * (WharfServes(house) ? Rules.WharfUpkeep : 1);
        internal static double CostsDay(int i, int kind) => CostsDay(i, kind, FleetTraderEntry.FleetTraders.Of(i));
        internal static double CostsDay(int i, int kind, TraderState t) => CostsDay(SeatOf(i), kind, t);
        internal static double CostsDay(FleetSeat x, int kind, TraderState t)
        {
            Running(x.Hull, out int hands, out double wear, out int dues); var row = Clamped(kind); var own = HullOn(kind, x.Hull); double sea = own?.SeaDays ?? row.SeaDays, arrivals = own?.Arrivals ?? row.Arrivals;
            if (t == null) return Rules.TraderRunningDay(hands, wear, dues, sea, arrivals, 1, 1, UpkeepOf(x.House, null), 1);
            Gains(x, kind, t, false, out double trips, out _);
            return Rules.TraderRunningDay(hands, wear, dues, sea, arrivals * trips, Lever(t, Rules.LeverCrew, false), Lever(t, Rules.LeverSupplies, false), UpkeepOf(x.House, t), Lever(t, Rules.LeverDues, false));
        }
        internal static void Terms(int i) => Terms(i, -1, true);
        private static void Terms(int i, float oldShare, bool period)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || !Assigned(i)) return;
            var s = Office.State; if (!Fitted()) Fit();
            int kind = s.fleetKind[i]; double costs = CostsDay(i, kind, t), estimate = RouteEstimate(i, kind, t);
            float share = (float)Rules.TraderOldShare(oldShare >= 0 ? oldShare : OldShare(kind, PlainUnits(i)), Clamped(kind).OldFee, costs, estimate);
            Take(i, t, kind, share, costs / MarketEntry.FxRules.Gold, estimate, costs, Startup.CalendarHour, period);
        }
        private static void Take(int i, TraderState t, int kind, float share, double wage, double estimate, double costs, double hour, bool period)
        {
            var s = Office.State; if (!Fitted()) Fit();
            if (kind != s.fleetKind[i]) Route(i, kind);
            if (t.terms) Carry(t, hour);
            t.share = share; t.wage = wage; s.fleetShare[i] = share;
            t.dealEstimate = estimate; t.dealCosts = costs; t.next = false;
            if (period) t.period = GameState.day;
            if (!t.terms)
            {
                int home = Office.Coin(s.fleetHouse[i]);
                t.terms = true; Purse(t); Rules.TraderSums(t, GameState.day);
                t.purse[home] = (int)Math.Min(int.MaxValue, (long)t.purse[home] + Rules.TraderCoins(StartSum(i, kind, t) / MarketEntry.FxRules.Gold * MarketEntry.Fx.State.smooth[home]));
                t.since = t.left = hour; t.stoppedHours = t.angryHours = 0; t.stopped = t.stopAngry = false; t.carry = t.carryDays = 0;
            }
            if (Ships[i].destination < 0 && FleetTraderEntry.FleetTraders.Of(i) == t) Reshape(Ships[i], i);
        }
        internal static void Effect(int i, TraderState t) => Effect(i, t, Startup.CalendarHour);
        internal static void Effect(int i, TraderState t, double hour)
        {
            if (t == null || !t.next || i < 0 || i >= Ships.Count) return;
            Take(i, t, t.nextKind, t.nextShare, t.nextWage, t.nextEstimate, t.nextCosts, hour, true);
            Plugin.Log?.LogInfo("Trade office: " + Office.State.fleetName[i] + "'s contract with " + FleetTraderEntry.FleetTraders.NameOf(t) + " took effect on day " + GameState.day + ": " + Kinds[Mathf.Clamp(t.nextKind, 0, Kinds.Length - 1)] +
                ", the office's share " + Rules.PercentText(t.share * 100) + "%, a wage of " + Rules.TraderNumber(t.wage * MarketEntry.FxRules.Gold, 1) + " gold a day" + (t.carryDays > 0 ? ", " + Rules.TraderNumber(t.carryDays, 2) + " days on the old wage" : "") + ".");
        }
        private static double Worth(TraderState t)
        {
            var smooth = MarketEntry.Fx.State.smooth; double sum = 0; if (t?.purse == null) return sum;
            for (int c = 0; c < t.purse.Length && c < smooth.Length; c++) if (smooth[c] > 0) sum += Math.Max(0, t.purse[c]) / smooth[c];
            return sum;
        }
        internal static DealOffer Offer(int i, TraderState t, bool hired, int kind, float share, double wage) => Offer(SeatOf(i), t, hired, kind, share, wage);
        internal static DealOffer Offer(FleetSeat x, TraderState t, bool hired, int kind, float share, double wage) => OfferAt(x, t, hired, kind, share, wage, double.NaN);
        internal static DealOffer OfferAt(FleetSeat x, TraderState t, bool hired, int kind, float share, double wage, double present)
        {
            var o = new DealOffer { Kind = kind, Share = Mathf.Clamp01(share), Hired = hired && t != null };
            o.Refusal = KindRefusal(x, kind, t); if (o.Refusal != null) return o;
            if (!Fitted()) Fit();
            var s = Office.State; int today = GameState.day, i = x.Ship; double gold = MarketEntry.FxRules.Gold;
            o.Estimate = RouteEstimate(x, kind, t); o.Costs = CostsDay(x, kind, t); o.Start = StartSum(x, kind, t); o.Keep = Lever(t, Rules.LeverKeep, true);
            o.Wage = Math.Max(0, Math.Min(Rules.DealWageMost * o.Costs, wage));
            o.Income = Rules.DealIncome(o.Estimate, o.Share, o.Wage); o.Cover = Rules.DealCover(o.Income, o.Costs);
            bool seated = !double.IsNaN(present) && o.Hired;
            o.First = !seated && (!o.Hired || !t.terms || !Assigned(i));
            if (o.Hired) o.Purse = (Worth(t) - Math.Max(0, t.debt) - Math.Max(0, t.arrears)) * gold;
            if (!o.First)
            {
                int had = t.next ? t.nextKind : s.fleetKind[i];
                o.Present = seated ? present : Rules.DealCover(Rules.DealIncome(RouteEstimate(i, had, t), t.next ? t.nextShare : t.share, (t.next ? t.nextWage : t.wage) * gold), CostsDay(i, had, t));
                o.Angry = t.angry || Rules.DealAngry(t.opinion); o.Better = o.Cover > o.Present + 1e-9;
            }
            if (o.Hired && t.period >= 0 && !seated) o.DaysLeft = Math.Max(0, Rules.DealPeriod - (today - t.period));
            int early = o.First || seated ? 0 : Rules.DealEarly(today, t.period, o.Angry, o.Better);
            o.Accept = Rules.DealFloorOf(Lever(t, Rules.LeverAccept, true)); o.Floor = !Rules.DealFloor(o.Cover, o.Accept); o.Zero = Zero(t, true);
            o.Opinion = Rules.DealOpinion(o.First, o.Hired ? t.opinion : 0, o.Cover, o.First ? 0 : o.Present, o.Zero);
            o.Rivals = o.First ? -RivalsOf(x, t) : 0;
            o.Score = Rules.DealScoreOf(o.Opinion + o.Rivals, o.Purse, o.First ? 0 : o.Start, MarketEntry.Reputations.Level(Office.Region(x.House)), early);
            o.Accepted = !o.Floor && Rules.DealAccepted(o.Score, o.Better, o.Angry);
            return o;
        }
        internal static double Zero(TraderState t, bool sure) => Rules.DealZero(t?.level ?? 1, Lever(t, Rules.LeverWant, sure), Lever(t, Rules.LeverDealZero, sure));
        internal static double PayTimes(TraderState t) => t == null || !(t.dealCosts > 0) ? 1 : Rules.TraderPayTimes(Rules.DealCoverKept(t.dealEstimate, t.share, t.wage * MarketEntry.FxRules.Gold, t.dealCosts), Zero(t, false));
        private static double RivalsOf(FleetSeat x, TraderState t)
        {
            var s = Office.State; if (s?.fleetHouse == null) return 0;
            int region = Office.Region(x.House); double fall = 0;
            for (int j = 0; j < Ships.Count && j < s.fleetHouse.Length; j++)
            {
                var o = j == x.Ship ? null : FleetTraderEntry.FleetTraders.Of(j); if (o == null || o == t || Office.Region(s.fleetHouse[j]) != region) continue;
                double theirs = Lever(o, Rules.LeverJoin, true); if (theirs > 0) fall += theirs;
            }
            return fall;
        }
        internal static double DaysToSale(int i) => i >= 0 && i < Ships.Count && Ships[i].destination >= 0 ? Math.Max(0, Ships[i].remaining) * .008 / 24 : 0;
        internal static string ChangeRefusal(int i)
        {
            var s = World.State?.office; if (s?.fleetHouse == null || i < 0 || i >= Ships.Count || i >= s.fleetHouse.Length) return "No ship";
            var t = FleetTraderEntry.FleetTraders.Of(i);
            if (t == null) return Rules.ChangeNoTrader;
            if (!t.terms || !Assigned(i)) return Rules.ChangeNoContract;
            if (t.angry || Rules.DealAngry(t.opinion)) return Rules.ChangeAngry;
            if (FleetTraderEntry.FleetTraders.SwapOf(i) != null) return Rules.ChangeSwapWaits;
            if (t.changeWith != 0) return Rules.ChangeWaits;
            if (t.moveTo != 0) return Rules.MoveWaits;
            if (t.postTo > 0) return FleetTraderEntry.FleetTraders.Busy(t);
            if (t.next) return Rules.ChangeDealWaits;
            return null;
        }
        internal static string ChangeRefusal(int i, int j)
        {
            var s = World.State?.office;
            if (s?.fleetHouse == null || i == j || j < 0 || j >= Ships.Count || j >= s.fleetHouse.Length || i < 0 || i >= s.fleetHouse.Length || Office.Region(s.fleetHouse[i]) != Office.Region(s.fleetHouse[j])) return "No ship";
            string why = ChangeRefusal(j) ?? ChangeRefusal(i); if (why != null) return why;
            TraderState a = FleetTraderEntry.FleetTraders.Of(i), b = FleetTraderEntry.FleetTraders.Of(j);
            if (KindRefusal(j, s.fleetKind[j], a) != null) return Rules.ChangeRouteRefused(FleetTraderEntry.FleetTraders.NameOf(a), true);
            if (KindRefusal(i, s.fleetKind[i], b) != null) return Rules.ChangeRouteRefused(FleetTraderEntry.FleetTraders.NameOf(b), false);
            return null;
        }
        internal static ChangeOffer Change(int i, int j)
        {
            var o = new ChangeOffer { Refusal = ChangeRefusal(i, j) }; if (o.Refusal != null) return o;
            if (!Fitted()) Fit();
            double di = DaysToSale(i), dj = DaysToSale(j);
            o.A = ChangeSideOf(i, j, Rules.ChangeWaitDays(di, dj)); o.B = ChangeSideOf(j, i, Rules.ChangeWaitDays(dj, di));
            return o;
        }
        private static ChangeSide ChangeSideOf(int i, int j, double waitDays)
        {
            var s = Office.State; TraderState t = FleetTraderEntry.FleetTraders.Of(i), u = FleetTraderEntry.FleetTraders.Of(j);
            int today = GameState.day, ki = s.fleetKind[i], kj = s.fleetKind[j]; double gold = MarketEntry.FxRules.Gold;
            var c = new ChangeSide { Ship = i, WaitDays = waitDays };
            c.EstimateNow = RouteEstimate(i, ki, t); c.CostsNow = CostsDay(i, ki, t); c.IncomeNow = Rules.DealIncome(c.EstimateNow, t.share, t.wage * gold); c.CoverNow = Rules.DealCover(c.IncomeNow, c.CostsNow);
            c.EstimateAfter = RouteEstimate(j, kj, t); c.CostsAfter = CostsDay(j, kj, t); c.IncomeAfter = Rules.DealIncome(c.EstimateAfter, u.share, u.wage * gold); c.CoverAfter = Rules.DealCover(c.IncomeAfter, c.CostsAfter);
            c.DaysNow = t.period < 0 ? Rules.NoPeriod : Rules.DealDaysLeft(today, t.period); c.DaysAfter = u.period < 0 ? Rules.NoPeriod : Rules.DealDaysLeft(today, u.period);
            Running(s.fleetHull[i], out int hands, out double wear, out _);
            c.Idle = t.wage * gold - Rules.TraderIdleDay(hands, wear, Lever(t, Rules.LeverCrew, false), UpkeepOf(s.fleetHouse[i], t));
            c.WaitCost = Rules.ChangeWaitCost(c.IncomeNow - c.CostsNow, c.Idle, waitDays);
            double wait = Rules.DealWait(c.IncomeNow - c.CostsNow, c.Idle, c.CostsNow, waitDays);
            c.Start = StartSum(j, kj, t); c.Purse = (Worth(t) - Math.Max(0, t.debt) - Math.Max(0, t.arrears)) * gold;
            c.OpinionNow = Rules.OpinionExact(t); c.Loss = Rules.ChangeLoss(c.CoverNow, c.CoverAfter); c.OpinionAfter = Rules.OpinionStopped(c.OpinionNow + c.Loss);
            c.Score = Rules.ChangeScoreOf(c.OpinionNow + c.Loss, c.Purse, c.Start, MarketEntry.Reputations.Level(Office.Region(s.fleetHouse[i])), wait);
            c.Better = Rules.ChangeBetter(c.CoverNow, c.CoverAfter, Math.Max(0, c.DaysAfter), wait);
            c.Accept = Rules.DealFloorOf(Lever(t, Rules.LeverAccept, true)); c.Floor = !Rules.DealFloor(c.CoverAfter, c.Accept);
            c.Accepted = Rules.ChangeAccepted(c.Score, c.Better, c.Floor);
            return c;
        }
        private static void Carry(TraderState t, double hour)
        {
            double billed = Rules.TraderBilledDays(hour, t.since, t.stoppedHours + (t.stopped ? Math.Max(0, hour - t.stoppedAt) : 0));
            t.carry = Rules.DealWage(t.carry, t.carryDays, t.wage, billed); t.carryDays = Math.Max(t.carryDays, billed);
        }
        internal static int ChangePartner(int i)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || t.changeWith == 0) return -1;
            int key = Rules.ChangeKey(t);
            for (int j = 0; j < Ships.Count; j++)
            {
                var o = j == i ? null : FleetTraderEntry.FleetTraders.Of(j);
                if (o != null && o.changeWith == key && Rules.ChangeKey(o) == t.changeWith) return j;
            }
            return -1;
        }
        internal static string ChangeSign(int i, int j)
        {
            var o = Change(i, j); if (o.Refusal != null) return o.Refusal;
            TraderState a = FleetTraderEntry.FleetTraders.Of(i), b = FleetTraderEntry.FleetTraders.Of(j);
            if (!o.Accepted) return FleetTraderEntry.FleetTraders.NameOf(o.A.Accepted ? b : a) + " refuses to change ships";
            var s = Office.State; int day = GameState.day;
            Signed(i, a, b, o.A, day); Signed(j, b, a, o.B, day);
            a.changeWith = Rules.ChangeKey(b); b.changeWith = Rules.ChangeKey(a);
            string na = FleetTraderEntry.FleetTraders.NameOf(a), nb = FleetTraderEntry.FleetTraders.NameOf(b);
            bool now = Ships[i].destination < 0 && Ships[j].destination < 0;
            Plugin.Log?.LogInfo("Trade office: " + na + " of " + s.fleetName[i] + " and " + nb + " of " + s.fleetName[j] + " signed to change ships: covers " + Rules.TraderNumber(o.A.CoverNow, 3) + " to " + Rules.TraderNumber(o.A.CoverAfter, 3) +
                " and " + Rules.TraderNumber(o.B.CoverNow, 3) + " to " + Rules.TraderNumber(o.B.CoverAfter, 3) + ", scores " + Rules.TraderNumber(o.A.Score.Sum, 2) + " and " + Rules.TraderNumber(o.B.Score.Sum, 2) + ", waits " +
                Rules.TraderNumber(o.A.WaitDays, 2) + " and " + Rules.TraderNumber(o.B.WaitDays, 2) + " days, opinion " + Rules.TraderNumber(o.A.Loss, 1) + " and " + Rules.TraderNumber(o.B.Loss, 1) + (now ? "; both in port." : "; after both sales."));
            if (now) ChangeNow(i, j, Startup.CalendarHour, -1);
            else if (!a.angry && !b.angry) Notice.Show(na + " and " + nb + " change ships after both sales");
            return null;
        }
        private static void Signed(int i, TraderState t, TraderState with, ChangeSide c, int day)
        {
            if (!(c.Loss < 0)) return;
            double before = Rules.OpinionExact(t); Rules.OpinionAdd(t, c.Loss); Angered(i, t);
            t.moods = Rules.MoodPush(t.moods, day, Rules.MoodChange, Rules.OpinionExact(t) - before, Rules.TraderId(with), false);
        }
        private static void ChangeAtSale(int i, double hour)
        {
            if (!Changing(i)) return;
            int j = ChangePartner(i);
            if (j < 0) { ChangeDrop(i); return; }
            if (Ships[j].destination < 0) ChangeNow(i, j, hour, j);
            else Plugin.Log?.LogInfo("Trade office: " + Office.State.fleetName[i] + " waits in port for " + Office.State.fleetName[j] + "'s sale to change ships.");
        }
        private static void ChangeNow(int i, int j, double hour, int waited)
        {
            var s = Office.State; TraderState a = FleetTraderEntry.FleetTraders.Of(i), b = FleetTraderEntry.FleetTraders.Of(j); if (a == null || b == null) return;
            int day = GameState.day;
            if (waited == i || waited == j) SettleWait(waited, waited == i ? a : b, hour);
            RollTrader(i, a, day); RollTrader(j, b, day);
            Carry(a, hour); Carry(b, hour);
            float share = a.share; double wage = a.wage; int period = a.period;
            a.share = b.share; a.wage = b.wage; a.period = b.period; b.share = share; b.wage = wage; b.period = period;
            s.fleetTrader[i] = b; s.fleetTrader[j] = a; a.changeWith = b.changeWith = 0; VisibleTraderEntry.VisibleTraders.Redress(i); VisibleTraderEntry.VisibleTraders.Redress(j);
            a.dealEstimate = RouteEstimate(j, s.fleetKind[j], a); a.dealCosts = CostsDay(j, s.fleetKind[j], a);
            b.dealEstimate = RouteEstimate(i, s.fleetKind[i], b); b.dealCosts = CostsDay(i, s.fleetKind[i], b);
            if (Ships[i].destination < 0) Reshape(Ships[i], i);
            if (Ships[j].destination < 0) Reshape(Ships[j], j);
            string na = FleetTraderEntry.FleetTraders.NameOf(a), nb = FleetTraderEntry.FleetTraders.NameOf(b);
            if (waited >= 0 || !a.angry && !b.angry) Notice.Show(na + " and " + nb + " changed ships: " + na + " now sails " + s.fleetName[j] + ", " + nb + " " + s.fleetName[i]);
            Plugin.Log?.LogInfo("Trade office: " + na + " and " + nb + " changed ships on day " + day + ": " + na + " sails " + s.fleetName[j] + " (share " + Rules.PercentText(a.share * 100) + "%, a wage of " +
                Rules.TraderNumber(a.wage * MarketEntry.FxRules.Gold, 1) + " gold a day), " + nb + " " + s.fleetName[i] + " (share " + Rules.PercentText(b.share * 100) + "%, a wage of " + Rules.TraderNumber(b.wage * MarketEntry.FxRules.Gold, 1) +
                " gold a day)" + (waited >= 0 ? ", " + s.fleetName[waited] + " having waited in port." : ", both in port."));
        }
        private static void SettleWait(int x, TraderState t, double hour)
        {
            var s = Office.State; int house = s.fleetHouse[x], region = Office.Region(house), home = Office.Coin(house), n = Content.RegionCount, day = GameState.day;
            var fx = MarketEntry.Fx.State; double gold = MarketEntry.FxRules.Gold;
            if (t.stopped) EndStop(t, hour);
            double days = Rules.TraderBilledDays(hour, t.since, t.stoppedHours), run = Rules.TraderBilledDays(hour, t.since, t.angryHours);
            Running(s.fleetHull[x], out int hands, out double wear, out _);
            double crew = Rules.TraderCrew(hands, run) * Lever(t, Rules.LeverCrew, false), upkeep = Rules.TraderUpkeep(wear, run) * UpkeepOf(house, t), wage = Rules.DealWage(t.carry, t.carryDays, t.wage, days);
            Purse(t); Scratch(n); ReadTreasury(s, region, payTreasury); Array.Copy(fx.rates, payRates, n);
            Array.Clear(payRepaid, 0, n); Array.Clear(payShared, 0, n); Array.Clear(payWages, 0, n); Array.Clear(payLent, 0, n);
            Rules.TraderSettle(t.purse, payTreasury, fx.smooth, payRates, home, home, 0, 0, t.share, wage, (crew + upkeep) / gold, ref t.debt, ref t.arrears, ref t.wageOwed, payRepaid, payShared, payWages, payLent);
            WriteTreasury(s, region, payTreasury); Array.Copy(payRates, fx.rates, n);
            Record(house, RecordKind.Repaid, payRepaid, 1); Record(house, RecordKind.TraderWages, payWages, -1); Record(house, RecordKind.Lent, payLent, -1);
            double paid = 0; for (int c = 0; c < n; c++) if (payWages[c] != 0 && fx.smooth[c] > 0) paid += payWages[c] / fx.smooth[c];
            t.since = hour; t.stoppedHours = t.angryHours = 0; t.carry = t.carryDays = 0;
            Roll(x, day); Rules.SumAdd(s.fleetCosts, x * CostParts * Window, day, crew / gold); Rules.SumAdd(s.fleetCosts, (x * CostParts + 2) * Window, day, upkeep / gold);
            RollTrader(x, t, day); Rules.SumAdd(t.wages, 0, day, paid); Rules.SumAdd(t.costs, 0, day, (crew + upkeep) / gold);
            Office.PayOwed(region);
            Plugin.Log?.LogInfo("Trade office: " + FleetTraderEntry.FleetTraders.NameOf(t) + "'s wait in port on " + s.fleetName[x] + " settled: " + Rules.TraderNumber(days, 2) + " days, " + Rules.TraderNumber(wage * gold, 1) + " gold of wage due, " +
                Rules.TraderNumber(paid * gold, 1) + " paid, crew " + Rules.TraderNumber(crew, 1) + " and upkeep " + Rules.TraderNumber(upkeep, 1) + " gold.");
        }
        private static void ChangeDrop(int i)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || t.changeWith == 0) return;
            t.changeWith = 0;
            string name = FleetTraderEntry.FleetTraders.NameOf(t), ship = Office.State.fleetName[i];
            Notice.Show(name + "'s change of ships is called off: the other ship left the fleet");
            Plugin.Log?.LogInfo("Trade office: " + name + " of " + ship + ": the change of ships called off, the other ship gone from the fleet; " + ship + " sails on.");
        }
        internal static void ChangeCheck()
        {
            var s = World.State?.office; if (s?.fleetTrader == null) return;
            for (int i = 0; i < Ships.Count && i < s.fleetTrader.Length; i++) if (Changing(i) && ChangePartner(i) < 0) ChangeDrop(i);
        }
        internal static int Moving(int saveIndex)
        {
            if (!World.Ready) return -1;
            if (saveIndex == 0 || World.State?.office?.fleetTrader == null || World.State.playerFleet == null) return 0;
            for (int i = 0; i < Ships.Count; i++) { var t = FleetTraderEntry.FleetTraders.Of(i); if (t != null && t.moveTo == saveIndex) return 1; }
            return 0;
        }
        internal static string MoveRefusal(int i)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i);
            if (t == null) return Rules.ChangeNoTrader;
            if (!t.terms || !Assigned(i)) return Rules.ChangeNoContract;
            if (t.angry) return Rules.SellRefused(FleetTraderEntry.FleetTraders.Woman(t));
            if (FleetTraderEntry.FleetTraders.SwapOf(i) != null) return Rules.ChangeSwapWaits;
            return FleetTraderEntry.FleetTraders.Busy(t);
        }
        private static string StoredRefusal(StoredHull h, int region)
        {
            if (h == null) return "No ship";
            var allowed = Allowed(h.Hull); if (allowed.Length == 0) return "Only the game's own hulls can trade";
            string why = RowRefusal(allowed[0], region); if (why != null) return why;
            if (Kept(h.SaveIndex) != 0 || Moving(h.SaveIndex) != 0) return h.Name + " is already in the fleet";
            return RefusedSail(WithHull(h.Rig, h.Hull)) != null ? Rules.FleetSailRefusal : null;
        }
        internal static List<StoredHull> Stored(int i)
        {
            if (MoveRefusal(i) != null) return new List<StoredHull>();
            int region = Office.Region(Office.State.fleetHouse[i]); var list = ShipwrightYards.Ready(region);
            list.RemoveAll(h => StoredRefusal(h, region) != null);
            return list;
        }
        internal static string StoredCheck(StoredHull h) => ShipwrightYards.Check(h.SaveIndex, h.Fee);
        internal static string MoveSign(int i, StoredHull h, int kind, float share, double wage)
        {
            string why = MoveRefusal(i); if (why != null) return why;
            var s = Office.State; var t = FleetTraderEntry.FleetTraders.Of(i); string name = FleetTraderEntry.FleetTraders.NameOf(t), ship = s.fleetName[i];
            why = StoredRefusal(h, Office.Region(s.fleetHouse[i])); if (why != null) return why;
            var o = Offer(SeatFor(i, h.Hull), t, true, kind, share, wage);
            if (o.Refusal != null) return o.Refusal;
            if (!o.Accepted) return o.Floor ? Rules.DealFloorRefused(name, o.Accept) : name + " refuses the contract";
            why = ShipwrightYards.Check(h.SaveIndex, h.Fee); if (why != null) return why;
            string terms = RouteName(kind, Office.Region(s.fleetHouse[i])) + ", the office's share " + Rules.PercentText(o.Share * 100) + "%, a wage of " + Rules.TraderNumber(o.Wage, 1) + " gold a day (cover " + Rules.TraderNumber(o.Cover, 3) +
                ", score " + Rules.TraderNumber(o.Score.Sum, 2) + ", opinion " + o.Opinion + ")";
            if (Ships[i].destination < 0) return MoveNow(i, t, h, h.Fee, Startup.CalendarHour, o, terms);
            why = ShipwrightYards.Hold(h.SaveIndex, h.Fee, Ships[i].id); if (why != null) return why;
            FleetTraderEntry.FleetTraders.Contracted(i, t, o, kind);
            t.moveTo = h.SaveIndex; t.moveHull = h.Hull; t.moveKept = h.Original; t.moveName = h.Name; t.moveRig = h.Rig;
            if (!t.angry) Notice.Show(name + " signed: " + Rules.TraderHe(FleetTraderEntry.FleetTraders.Woman(t)) + " moves to " + h.Name + " after " + ship + "'s sale");
            Plugin.Log?.LogInfo("Trade office: " + name + " signed to move from " + ship + " to " + h.Name + " (save index " + h.SaveIndex + ", hull " + h.Hull + ", held at " + h.Yard + ", fee " + h.Fee + "): " + terms + ", after the sale.");
            return null;
        }
        private static string MoveNow(int i, TraderState t, StoredHull h, int fee, double hour, DealOffer o, string terms)
        {
            var s = Office.State; int house = s.fleetHouse[i]; string name = FleetTraderEntry.FleetTraders.NameOf(t), ship = s.fleetName[i];
            int n = Enrol(house, Content.House(house)?.Port ?? -1, h.Hull, h.Name, WithHull(h.Rig, h.Hull), h.Original ? h.SaveIndex : 0); if (n < 0) return h.Name + " can't join the fleet";
            string why = ShipwrightYards.Join(h.SaveIndex, fee, Ships[n].id), joined = s.fleetName[n];
            if (why != null) { RemoveAt(n); return why; }
            if (o != null) FleetTraderEntry.FleetTraders.Contracted(n, t, o, o.Kind);
            RollTrader(i, t, GameState.day); t.moveTo = t.moveHull = 0; t.moveKept = false; t.moveName = t.moveRig = null;
            s.fleetTrader[n] = t; s.fleetTrader[i] = null; Effect(n, t, hour); VisibleTraderEntry.VisibleTraders.Redress(n);
            bool kept = Keeps(i); int id = Ships[n].id, paid = Leave(i, RecordKind.Dismissed);
            if (o == null || !t.angry) Notice.Show(name + " now sails " + joined + ". " + ship + (kept ? " returned to Shipwright's storage" : " sold: " + paid.ToString("N0") + " gold into the treasury"));
            Plugin.Log?.LogInfo("Trade office: " + name + " moved from " + ship + " to " + joined + " (trader " + id + ", hull " + h.Hull + ", save index " + h.SaveIndex + (h.Original ? ", a kept original" : "") + ") on day " + GameState.day + ", " +
                (kept ? "the old ship back in storage" : "the old ship sold for " + paid + " gold") + (terms != null ? ": " + terms : "") + ".");
            return null;
        }
        private static bool MoveAtSale(int i, double hour)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || t.moveTo == 0) return false;
            string why = MoveNow(i, t, new StoredHull { SaveIndex = t.moveTo, Hull = t.moveHull, Original = t.moveKept, Name = t.moveName, Rig = t.moveRig }, 0, hour, null, null);
            if (why == null) return true;
            MoveOff(t, why); return false;
        }
        private static void MoveOff(TraderState t, string why)
        {
            string name = FleetTraderEntry.FleetTraders.NameOf(t), to = t.moveName;
            t.moveTo = t.moveHull = 0; t.moveKept = t.next = false; t.moveName = t.moveRig = null;
            Notice.Show(name + "'s move to " + to + " is called off: " + why);
            Plugin.Log?.LogInfo("Trade office: " + name + "'s move to " + to + " called off: " + why + ".");
        }
        internal static void Rivals(int i, TraderState t)
        {
            var s = Office.State; if (t == null || s.fleetHouse == null || i < 0 || i >= s.fleetHouse.Length) return;
            int region = Office.Region(s.fleetHouse[i]), day = GameState.day; double join = Lever(t, Rules.LeverJoin, true);
            for (int j = 0; j < Ships.Count && j < s.fleetHouse.Length; j++)
            {
                var o = j == i ? null : FleetTraderEntry.FleetTraders.Of(j); if (o == null || Office.Region(s.fleetHouse[j]) != region) continue;
                if (join > 0) Rival(j, o, join, t, day);
                double theirs = Lever(o, Rules.LeverJoin, true); if (theirs > 0) Rival(i, t, theirs, o, day);
            }
        }
        private static void Rival(int i, TraderState t, double fall, TraderState from, int day)
        {
            double before = Rules.OpinionExact(t); Rules.OpinionAdd(t, -fall); Angered(i, t);
            t.moods = Rules.MoodPush(t.moods, day, Rules.MoodRival, Rules.OpinionExact(t) - before, Rules.TraderId(from), false);
            Plugin.Log?.LogInfo("Trade office: " + FleetTraderEntry.FleetTraders.NameOf(t) + "'s opinion " + Rules.TraderNumber(Rules.OpinionExact(t) - before, 1) + " for " + FleetTraderEntry.FleetTraders.NameOf(from) + ", who is Obsessive.");
        }
        private static void Wanted(int i, TraderState t, int gained, int day)
        {
            double fall = Rules.DealLevelFall(Lever(t, Rules.LeverWant, false), gained); if (!(fall > 0)) return;
            double before = Rules.OpinionExact(t); Rules.OpinionAdd(t, -fall); Angered(i, t);
            t.moods = Rules.MoodPush(t.moods, day, Rules.MoodLevelWant, Rules.OpinionExact(t) - before, t.level, false);
        }
        private static void Talk(int i, TraderState t)
        {
            var s = Office.State; double talk = Lever(t, Rules.LeverChatty, true); if (!(talk > 0) || !t.terms) return;
            double gold = MarketEntry.FxRules.Gold, cover = Rules.DealCoverKept(t.dealEstimate, t.share, t.wage * gold, t.dealCosts), most = Lever(t, Rules.LeverChattyMost, true); int region = Office.Region(s.fleetHouse[i]);
            for (int j = 0; j < Ships.Count && j < s.fleetHouse.Length; j++)
            {
                var o = j == i ? null : FleetTraderEntry.FleetTraders.Of(j); if (o == null || !o.terms || Office.Region(s.fleetHouse[j]) != region) continue;
                if (!(Rules.DealCoverKept(o.dealEstimate, o.share, o.wage * gold, o.dealCosts) < cover - 1e-9)) continue;
                double add = Rules.TraderCapped(o.talkGiven, talk, most); o.talkGiven += add; o.talkOwed -= add;
            }
        }
        private static void Company(int i, TraderState t, int days)
        {
            var s = Office.State; double add = 0, most = 0; int region = Office.Region(s.fleetHouse[i]);
            for (int j = 0; j < Ships.Count && j < s.fleetHouse.Length; j++)
            {
                var o = j == i ? null : FleetTraderEntry.FleetTraders.Of(j); if (o == null || Office.Region(s.fleetHouse[j]) != region) continue;
                double each = Lever(o, Rules.LeverOthers, true); if (!(each > 0)) continue;
                add += each * days; most = Math.Max(most, Lever(o, Rules.LeverOthersMost, true));
            }
            if (!(add > 0)) return;
            add = Rules.TraderCapped(t.companyGiven, add, most); t.companyGiven += add; t.companyOwed += add;
        }
        internal static void Suggested(int i, TraderState t, bool hired, int kind, out float share, out double wage) => Suggested(SeatOf(i), t, hired, kind, out share, out wage);
        internal static void Suggested(FleetSeat x, TraderState t, bool hired, int kind, out float share, out double wage)
        {
            if (x.Own && hired && t != null && t.terms && Assigned(x.Ship)) { share = t.next ? t.nextShare : t.share; wage = (t.next ? t.nextWage : t.wage) * MarketEntry.FxRules.Gold; return; }
            double costs = CostsDay(x, kind, t); wage = costs;
            share = (float)Rules.DealShareFor(Zero(t, true), RouteEstimate(x, kind, t), costs, wage);
        }
        internal static void Migrate(int i)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); var s = Office.State; if (t == null || t.terms || !Assigned(i)) return;
            if (!Fitted()) Fit();
            Terms(i, s.fleetShare[i] > 0 ? s.fleetShare[i] : -1, false);
            if (Ships[i].destination < 0 || s.fleetCost[i] <= 0) return;
            int home = Office.Coin(s.fleetHouse[i]); double rate = MarketEntry.Fx.State.smooth[home], cost = s.fleetCost[i];
            int paid = Math.Min(t.purse[home], Rules.TraderCoins(cost * rate)); t.purse[home] -= paid; t.loan = Math.Max(0, cost - paid / rate);
        }
        private struct Bill
        {
            internal double Crew, Supplies, Upkeep, Dues, Wage, WagePaid, Hours, Days, Run, EventBill, Reward; internal int Cut, Kept, Missing, Gift, Office, Coin, Paid;
            internal double Costs => Crew + Supplies + Upkeep + Dues;
        }
        private static Bill Settle(int i, int house, int coin, double profit, double hour)
        {
            var bill = new Bill { Coin = coin }; var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null) return bill;
            var s = Office.State; int n = Content.RegionCount, region = Office.Region(house), home = Office.Coin(house); var fx = MarketEntry.Fx.State;
            Purse(t); Scratch(n); ReadTreasury(s, region, payTreasury); Array.Copy(fx.rates, payRates, n);
            Array.Clear(payRepaid, 0, n); Array.Clear(payShared, 0, n); Array.Clear(payWages, 0, n); Array.Clear(payLent, 0, n);
            double days = Rules.TraderBilledDays(hour, t.since, t.stoppedHours), run = Rules.TraderBilledDays(hour, t.since, t.angryHours), sea = Math.Max(0, (hour - t.left) / 24), gold = MarketEntry.FxRules.Gold;
            Running(s.fleetHull[i], out int hands, out double wear, out int dues);
            var e = FleetTraderEntry.FleetTraders.EventOf(t);
            double rest = e != null ? Rules.EventDays(t.eventHour, hour, t.eventHour, hour) : 0, free = Rules.EventDays(t.since, hour, t.holidayFrom, t.holidayTo);
            double crewTimes = e != null && e.Effects[Rules.EventCrew] > 0 ? e.Effects[Rules.EventCrew] : 1, supplyTimes = e != null && e.Effects[Rules.EventSupplies] > 0 ? e.Effects[Rules.EventSupplies] : 1;
            double crewBill = e != null ? e.Effects[Rules.EventHealer] + e.Effects[Rules.EventDemand] : 0, repair = e != null ? e.Effects[Rules.EventRepair] : 0;
            double crewLever = Lever(t, Rules.LeverCrew, false), upkeepLever = UpkeepOf(house, t);
            double crew = Rules.TraderCrew(hands, Math.Max(0, run - free) + (crewTimes - 1) * rest + crewBill) * crewLever;
            double supplies = Rules.TraderSuppliesPerHand * hands * Rules.EventSupplyDays(sea, e != null ? (t.eventHour - t.left) / 24 : sea, supplyTimes) * Lever(t, Rules.LeverSupplies, false);
            double upkeep = Rules.TraderUpkeep(wear, run + repair) * upkeepLever;
            double due = dues * Lever(t, Rules.LeverDues, false), costs = (crew + supplies + upkeep + due) / gold;
            bill.Crew = crew / gold; bill.Supplies = supplies / gold; bill.Upkeep = upkeep / gold; bill.Dues = due / gold;
            bill.EventBill = (Rules.TraderCrew(hands, crewBill) * crewLever + Rules.TraderUpkeep(wear, repair) * upkeepLever) / gold;
            bill.Reward = e != null ? Rules.TraderUpkeep(wear, e.Effects[Rules.EventReward]) / gold : 0;
            bill.Wage = Rules.DealWage(t.carry, t.carryDays, t.wage, days) + (e != null && e.Effects[Rules.EventWage] > 0 ? t.wage * (e.Effects[Rules.EventWage] - 1) * rest : 0);
            bill.Days = days; bill.Run = run; bill.Hours = Math.Max(0, hour - t.left); bill.Cut = Rules.TraderCut(t.share, profit, fx.smooth[coin]);
            double keep = Lever(t, Rules.LeverKeep, false), times = Lever(t, Rules.LeverShare, false); int to = Lever(t, Rules.LeverGoldShare, false) > 0 ? MarketEntry.FxRules.GoldCurrency : -1;
            double missing = e != null ? e.Effects[Rules.EventBooks] : 0, gift = e != null ? e.Effects[Rules.EventGift] : 0;
            bill.Kept = Rules.TraderKept(bill.Cut, keep); bill.Missing = Rules.TraderKept(bill.Cut - bill.Kept, missing); bill.Coin = to < 0 ? coin : to;
            bill.Office = Rules.TraderShareIn(bill.Cut - bill.Kept - bill.Missing, times, fx.smooth[coin], fx.smooth[bill.Coin]);
            if (bill.Reward > 0) t.purse[home] = (int)Math.Min(int.MaxValue, (long)t.purse[home] + Rules.TraderCoins(bill.Reward * fx.smooth[home]));
            Rules.TraderSettle(t.purse, payTreasury, fx.smooth, payRates, coin, home, t.loan, profit, t.share, bill.Wage, costs, ref t.debt, ref t.arrears, ref t.wageOwed, payRepaid, payShared, payWages, payLent,
                keep, times, to, missing, gift);
            WriteTreasury(s, region, payTreasury); Array.Copy(payRates, fx.rates, n);
            t.loan = 0; t.since = hour; t.stoppedHours = t.angryHours = 0; t.carry = t.carryDays = 0;
            Record(house, RecordKind.Repaid, payRepaid, 1); Record(house, RecordKind.Trip, payShared, 1); Record(house, RecordKind.TraderWages, payWages, -1); Record(house, RecordKind.Lent, payLent, -1);
            for (int c = 0; c < n; c++) if (payWages[c] != 0 && fx.smooth[c] > 0) bill.WagePaid += payWages[c] / fx.smooth[c];
            bill.Paid = payShared[bill.Coin];
            if (gift > 0 && bill.Paid > bill.Office)
            {
                int extra = bill.Paid - bill.Office; bill.Office = bill.Paid;
                bill.Gift = bill.Coin == coin && times == 1 ? extra : Rules.TraderCoins(extra / fx.smooth[bill.Coin] / Math.Max(1e-9, times) * fx.smooth[coin]);
            }
            Office.PayOwed(region);
            return bill;
        }
        private static readonly Dictionary<BoatState, double> sales = new Dictionary<BoatState, double>();
        private sealed class Sold
        {
            internal readonly Dictionary<int, double> Coins = new Dictionary<int, double>(); internal readonly Dictionary<int, int> Crates = new Dictionary<int, int>(), Lost = new Dictionary<int, int>();
        }
        private static double judgedTotal, judgedDeal, judgedLoad, judgedTypical, judgedTrip, judgedCosts, judgedDebt, judgedUnpaid, judgedWaited, judgedCompany, judgedTalk, judgedHeld, judgedFade, judgedOmen, judgedRest,
            judgedPercent, soakedLoss;
        internal static void LostCrate(BoatState b, int good)
        {
            if (IndexOf(b) < 0 || good < 0) return;
            if (!soldGoods.TryGetValue(b, out var sold)) soldGoods[b] = sold = new Sold();
            sold.Lost[good] = (sold.Lost.TryGetValue(good, out var lost) ? lost : 0) + 1;
        }
        internal static void Soaked(double coins) { if (coins > 0) soakedLoss += coins; }
        private static readonly Dictionary<BoatState, Sold> soldGoods = new Dictionary<BoatState, Sold>();
        internal static void Trade(BoatState b, int currency, double coins, bool buying, int good = -1)
        {
            int i = IndexOf(b); if (i < 0 || !Rules.RegionIndex(currency)) return;
            double value = coins / Math.Max(1e-9, MarketEntry.Fx.State.smooth[currency]);
            if (buying)
            {
                var s = Office.State; int cost = (int)Math.Round(value); s.fleetCost[i] = (int)Math.Min(int.MaxValue, s.fleetCost[i] + (long)cost);
                if (good < 0) return;
                if (s.fleetAboard == null || i >= s.fleetAboard.Length) Fit();
                s.fleetAboard[i] = Rules.Tally(s.fleetAboard[i], good, cost); return;
            }
            var t = FleetTraderEntry.FleetTraders.Of(i); if (t != null) { Purse(t); t.purse[currency] = (int)Math.Min(int.MaxValue, (long)t.purse[currency] + Rules.TraderCoins(coins)); }
            sales[b] = (sales.TryGetValue(b, out var v) ? v : 0) + value;
            if (good < 0) return;
            if (!soldGoods.TryGetValue(b, out var sold)) soldGoods[b] = sold = new Sold();
            sold.Coins[good] = (sold.Coins.TryGetValue(good, out var gv) ? gv : 0) + coins; sold.Crates[good] = (sold.Crates.TryGetValue(good, out var gc) ? gc : 0) + 1;
        }
        private static readonly int[] tripNumbers = new int[Rules.TripNumbers];
        private static byte[] Record(Sold sold, string aboard, double rate, int[] numbers)
        {
            if (sold == null || sold.Crates.Count + sold.Lost.Count == 0) return Rules.TripRecord(numbers, null, null, null, null);
            var costs = aboard == null ? null : Rules.ReadTally(aboard);
            var keys = new List<int>(sold.Crates.Keys); foreach (var key in sold.Lost.Keys) if (!sold.Crates.ContainsKey(key)) keys.Add(key);
            int n = keys.Count; int[] good = new int[n], count = new int[n], cost = new int[n], coins = new int[n];
            for (int k = 0; k < n; k++)
            {
                int g = keys[k]; good[k] = g;
                count[k] = (sold.Crates.TryGetValue(g, out var crates) ? crates : 0) + (sold.Lost.TryGetValue(g, out var lost) ? lost : 0);
                coins[k] = Rules.TraderCoins(sold.Coins.TryGetValue(g, out var c) ? c : 0);
                cost[k] = costs != null && costs.TryGetValue(g, out var paid) ? Whole(paid * rate) : -1;
            }
            return Rules.TripRecord(numbers, good, count, cost, coins);
        }
        private static int Miles(int from, int to)
        {
            var ports = Port.ports;
            if (from == to || ports == null || from < 0 || to < 0 || from >= ports.Length || to >= ports.Length || !ports[from] || !ports[to]) return 0;
            return Whole(Mission.GetDistance(ports[from], ports[to]));
        }
        internal static void Arrived(BoatState b, int saleCurrency, double hour)
        {
            int i = IndexOf(b); if (i < 0) return;
            var s = Office.State; int house = s.fleetHouse[i], region = Office.Region(house), coin = Rules.CoinClamp(saleCurrency), day = GameState.day;
            if (!Fitted()) Fit();
            var trader = FleetTraderEntry.FleetTraders.Of(i); var met = FleetTraderEntry.FleetTraders.EventOf(trader);
            double sold = sales.TryGetValue(b, out var v) ? v : 0; sales.Remove(b);
            double rate = MarketEntry.Fx.State.smooth[coin], gold = MarketEntry.FxRules.Gold, find = met != null ? met.Effects[Rules.EventFind] * s.fleetCost[i] : 0, soaked = soakedLoss; soakedLoss = 0;
            if (find > 0) { Purse(trader); sold += find; trader.purse[coin] = (int)Math.Min(int.MaxValue, (long)trader.purse[coin] + Rules.TraderCoins(find * rate)); }
            double cost = s.fleetCost[i], profit = sold - cost; s.fleetCost[i] = 0;
            bool judged = trader != null && trader.terms && FleetTraderEntry.FleetTraders.SwapOf(i) == null, inDebt = judged && trader.debt > 0;
            var bill = Settle(i, house, coin, profit, hour);
            FleetTraderEntry.Council.Share(region, house, bill.Coin, profit, bill.Paid);
            double part = profit > 0 ? profit - bill.Cut / rate : profit;
            int t = Office.TreasuryAt(s.earned, region, bill.Coin), whole = Whole(profit * rate);
            s.earned[t] = (int)Math.Min(int.MaxValue, (long)s.earned[t] + bill.Paid);
            s.fleetLife[i] = Whole(s.fleetLife[i] + profit);
            soldGoods.TryGetValue(b, out var byGood); soldGoods.Remove(b);
            string aboard = s.fleetAboard[i]; s.fleetAboard[i] = null;
            if (b.destination >= 0) s.fleetPorts[i] = Rules.Tally(s.fleetPorts[i], b.destination, 1);
            if (byGood != null) foreach (var kv in byGood.Crates) s.fleetGoods[i] = Rules.Tally(s.fleetGoods[i], kv.Key, kv.Value);
            int miles = Miles(b.origin, b.destination); s.fleetMiles[i] = (int)Math.Min(int.MaxValue, (long)s.fleetMiles[i] + miles);
            Roll(i, day);
            Rules.SumAdd(s.fleetSums, i * Window, day, profit);
            Rules.SumAdd(s.fleetCosts, i * CostParts * Window, day, bill.Crew); Rules.SumAdd(s.fleetCosts, (i * CostParts + 1) * Window, day, bill.Supplies);
            Rules.SumAdd(s.fleetCosts, (i * CostParts + 2) * Window, day, bill.Upkeep); Rules.SumAdd(s.fleetCosts, (i * CostParts + 3) * Window, day, bill.Dues);
            if (s.fleetKind[i] >= 0 && bill.Days > 0 && met == null)
            {
                var sailed = FleetTraderEntry.FleetTraders.Of(i); double divisor = sailed != null && sailed.divisor > 0 ? sailed.divisor : Divisor(i, RowOf(i, s.fleetKind[i]));
                Rules.SumAdd(s.fleetOwn, i * Rules.OwnDays, day, profit * divisor, Rules.OwnDays); Rules.SumAdd(s.fleetOwnDays, i * Rules.OwnDays, day, bill.Days * 24, Rules.OwnDays);
            }
            bool trip = b.goods != null && b.goods.Length > 0 && b.destination >= 0;
            TraderTrip(i, day, trip, b.destination, coin, profit, part, whole, profit > 0 ? whole - bill.Cut : whole, bill, byGood, miles);
            double rescue = met != null ? met.Effects[Rules.EventRep] : 0, pay = PayTimes(trader);
            if (trader != null && (trip || rescue > 0)) Fame(trader, b.destination, trip, profit > 0, rescue, pay);
            if (trader != null) Talk(i, trader);
            judgedTotal = judgedDeal = judgedLoad = judgedTypical = judgedTrip = judgedCosts = judgedDebt = judgedUnpaid = judgedWaited = judgedCompany = judgedTalk = judgedHeld = judgedFade = judgedOmen = judgedRest = judgedPercent = 0;
            if (judged)
            {
                int left = Rules.TripLeft(profit > 0 ? whole - bill.Cut : whole, bill.Kept, bill.Missing, bill.Gift, Whole(bill.Wage * rate), Whole(bill.Reward * rate),
                    Whole(bill.Crew * rate) + Whole(bill.Supplies * rate) + Whole(bill.Upkeep * rate) + Whole(bill.Dues * rate));
                Judge(i, trader, trip, bill, profit, inDebt, b.destination, day, Load(b), met != null ? trader.eventLift : 0, left >= 0);
            }
            double gained = 0;
            if (judged && trip && s.fleetKind[i] >= 0)
            {
                gained = Rules.TraderExperience(profit, cost, bill.Days, Clamped(s.fleetKind[i]).Market == RouteMarket.Small, FleetTraderEntry.FleetTraders.Lever(trader, Rules.LeverExperience) * pay);
                Wanted(i, trader, FleetTraderEntry.FleetTraders.Gain(i, trader, gained), day);
            }
            if (trip)
            {
                var numbers = tripNumbers; int crates = b.goods.Length;
                numbers[Rules.TripProfit] = whole; numbers[Rules.TripWage] = Whole(bill.Wage * rate); numbers[Rules.TripCrew] = Whole(bill.Crew * rate); numbers[Rules.TripSupplies] = Whole(bill.Supplies * rate);
                numbers[Rules.TripUpkeep] = Whole(bill.Upkeep * rate); numbers[Rules.TripDues] = Whole(bill.Dues * rate); numbers[Rules.TripHours] = aboard == null ? -1 : Whole(bill.Hours);
                numbers[Rules.TripEvent] = met != null ? trader.tripEvent : 0;
                numbers[Rules.TripEventCoins] = met == null ? 0 : Whole((bill.EventBill + bill.Reward + find) * rate + soaked) + bill.Missing + bill.Gift;
                numbers[Rules.TripEventCrates] = met == null ? 0 : Math.Max(Rules.EventCrates(crates, met.Effects[Rules.EventLost]), Rules.EventCrates(crates, met.Effects[Rules.EventSoaked]));
                numbers[Rules.TripFrom] = b.origin + 1; numbers[Rules.TripSoldIn] = coin + 1; numbers[Rules.TripCut] = bill.Cut; numbers[Rules.TripKept] = bill.Kept;
                numbers[Rules.TripWageDays] = Whole(bill.Days * 10); numbers[Rules.TripPromised] = 0; numbers[Rules.TripTypical] = Whole(judgedTypical / gold * rate);
                numbers[Rules.TripOpinion] = Whole((judgedTotal + judgedOmen) * 10); numbers[Rules.TripOpinionDeal] = Whole(judgedDeal * 10); numbers[Rules.TripOpinionLoad] = Whole(judgedLoad * 10);
                numbers[Rules.TripExperience] = Whole(gained);
                numbers[Rules.TripOpinionCosts] = Whole(judgedCosts * 10); numbers[Rules.TripOpinionTrip] = Whole(judgedTrip * 10) - numbers[Rules.TripOpinionCosts]; numbers[Rules.TripOpinionDebt] = Whole(judgedDebt * 10); numbers[Rules.TripOpinionUnpaid] = Whole(judgedUnpaid * 10);
                numbers[Rules.TripOpinionWaited] = Whole(judgedWaited * 10); numbers[Rules.TripOpinionCompany] = Whole(judgedCompany * 10); numbers[Rules.TripOpinionTalk] = Whole(judgedTalk * 10);
                numbers[Rules.TripOpinionHeld] = Whole(judgedHeld * 10); numbers[Rules.TripOpinionFade] = Whole(judgedFade * 10); numbers[Rules.TripOpinionOmen] = Whole(judgedOmen * 10);
                numbers[Rules.TripOpinionRest] = Whole(judgedRest * 10); numbers[Rules.TripLoad] = Whole(judgedPercent);
                var record = Record(byGood, aboard, rate, numbers);
                Rules.TripGood(record, 0, 0, out int top, out int most, out _, out _);
                s.fleetLast[i] = Whole(bill.Paid / MarketEntry.Fx.State.smooth[bill.Coin]); s.fleetLastCoin[i] = bill.Coin; s.fleetLastCoins[i] = bill.Office;
                KeepTrip(i, b.destination, bill.Coin, bill.Office, top, most, record);
                int value = Whole(profit);
                if (s.fleetBestPort[i] <= 0 || value > s.fleetBestValue[i]) { s.fleetBestPort[i] = b.destination + 1; s.fleetBestCoin[i] = coin; s.fleetBestCoins[i] = whole; s.fleetBestValue[i] = value; }
            }
            if (met != null) Plugin.Log?.LogInfo("Trade office: " + s.fleetName[i] + "'s sale at " + PortName(b.destination) + " after \"" + met.Name + "\": " + Rules.TraderNumber(bill.EventBill * gold, 1) + " gold billed, " +
                Rules.TraderNumber(bill.Reward * gold, 1) + " gold rewarded, " + Rules.TraderNumber(find * gold, 1) + " gold found, " + Rules.TraderNumber(soaked, 0) + " coins lost to the wet, " + bill.Missing + " of the share kept, " + bill.Gift + " given.");
            FleetTraderEntry.FleetTraders.TakeOver(i, hour);
            bool lost = judged && trader.angry && trader.opinion <= Rules.OpinionLeaveAt;
            if (!lost) ChangeAtSale(i, hour);
            if (!lost && MoveAtSale(i, hour)) return;
            if (s.fleetKind[i] >= 0) { if (b.group != Clamped(s.fleetKind[i]).Group) Shape(b, house, s.fleetHull[i], s.fleetKind[i]); else Reshape(b, i); }
            if (lost) Lost(i, trader);
        }
        private static double[] fameCarry = new double[0];
        private static SaveState fameState;
        private static void Fame(TraderState t, int port, bool cargo, bool won, double extra, double pay)
        {
            double percent = (cargo ? (FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverRep) + (won ? FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverRepWin) : 0)) * pay : 0) + Math.Max(0, extra); if (!(percent > 0)) return;
            var m = World.Market(port); int account = m ? MarketEntry.Reputations.Account(m) : Rules.Account(port, Content.Port(port)?.Region ?? -1); if (account < 0) return;
            int level = MarketEntry.Reputations.Level(account);
            double gain = Rules.TraderRepGain(percent, level, MarketEntry.Reputations.Required(account, level), MarketEntry.Reputations.Required(account, 1));
            if (fameState != World.State || fameCarry.Length <= account) { if (fameState != World.State) fameCarry = new double[0]; Array.Resize(ref fameCarry, Math.Max(account + 1, Content.RegionCount + 1)); fameState = World.State; }
            fameCarry[account] += gain * MarketEntry.Reputations.Fame(account); int whole = (int)Math.Floor(fameCarry[account] + 1e-8); if (whole <= 0) return;
            fameCarry[account] -= whole; MarketEntry.Reputations.Change(whole, account);
            Plugin.Log?.LogInfo("Trade office: " + FleetTraderEntry.FleetTraders.NameOf(t) + "'s arrival at " + PortName(port) + " gave " + whole + " reputation (" + Rules.TraderNumber(percent, 2) + "% of the level's " + MarketEntry.Reputations.Required(account, Math.Max(1, level)) + ").");
        }
        private static double Load(BoatState b)
        {
            int n = b.goods == null ? 0 : b.goods.Length; double mass = 0; var prefabs = PrefabsDirectory.instance;
            if (prefabs != null && b.weight > 0)
                for (int k = 0; k < n; k++) { var item = prefabs.GetGood(b.goods[k]); if (item) mass += item.mass; }
            return Rules.HoldLoad(n, b.units, mass, b.weight);
        }
        private static void Judge(int i, TraderState t, bool trip, Bill bill, double profit, bool inDebt, int port, int day, double load, double struck, bool gained)
        {
            double gold = MarketEntry.FxRules.Gold, cover = Rules.DealCoverKept(t.dealEstimate, t.share, t.wage * gold, t.dealCosts);
            double typical = Math.Max(0, t.dealEstimate) * Middle(Office.State.fleetKind[i], Office.State.fleetHull[i]) * Math.Max(0, bill.Days);
            double steps = trip ? Rules.TripSteps(profit * gold, typical) : 0, lean = Rules.OpinionLean(cover * t.dealCosts, t.wage * gold);
            double zero = Zero(t, false); bool under = load < Rules.LoadFull;
            double penalty = Rules.LoadPenalty(load, cover, t.dealCosts > 0 ? t.wage * gold / t.dealCosts : 0, bill.Days, zero, Rules.LoadHeld(t.loads));
            double company = t.companyOwed, talk = t.talkOwed;
            var r = Rules.OpinionAtSale(Rules.OpinionExact(t), t.waiting, cover, bill.Days, steps, lean, t.dealCosts, inDebt, t.wageOwed > 0, under,
                FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverTripDown), zero, company + talk, Rules.OpinionLift(t), bill.Costs * gold - t.dealCosts * Math.Max(0, bill.Run), gained, t.fleetBoost,
                FleetTraderEntry.FleetTraders.Lever(t, Rules.LeverTripUp));
            t.companyOwed = t.talkOwed = 0;
            double was = Rules.OpinionExact(t);
            Rules.OpinionSet(t, r.After); t.waiting = 0;
            double mid = Rules.OpinionExact(t);
            if (penalty > 0) Rules.OpinionAdd(t, -penalty);
            Angered(i, t);
            double now = Rules.OpinionExact(t), sale = Math.Max(mid, now) - was, loadRow = now - was - sale;
            if (penalty > 0 && !t.angry) t.loads = Rules.LoadHold(t.loads, -loadRow);
            t.loadBack = !under;
            Rules.OpinionRows(r, sale, company, talk, out double tripRow, out double debtRow, out double unpaidRow, out double companyRow, out double talkRow);
            if (Math.Abs(companyRow) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodCompany, companyRow, 0, true);
            if (Math.Abs(talkRow) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodTalk, talkRow, 0, true);
            if (Math.Abs(debtRow) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodDebt, debtRow, (int)Math.Round(bill.Days), false);
            if (Math.Abs(unpaidRow) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodUnpaid, unpaidRow, 0, false);
            if (Math.Abs(loadRow) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodLoad, loadRow, (int)Math.Round(load), false);
            if (trip || Math.Abs(tripRow) > 1e-9) t.moods = Rules.MoodPush(t.moods, day, Rules.MoodOfTrip(r.Trip, r.Costs, tripRow, steps), tripRow, port, false);
            double fade = r.After - Math.Max(-100, Math.Min(100, was + r.Move));
            judgedTotal = Rules.OpinionExact(t) - was; judgedLoad = loadRow; judgedTypical = typical; judgedTrip = r.Trip; judgedCosts = r.Costs; judgedDebt = r.Debt; judgedUnpaid = r.Unpaid;
            judgedWaited = r.Waited; judgedCompany = company; judgedTalk = talk; judgedFade = fade; judgedOmen = struck; judgedPercent = Math.Max(0, Math.Min(100, load));
            judgedRest = judgedTotal - (r.Move + fade + loadRow);
            string name = FleetTraderEntry.FleetTraders.NameOf(t);
            if (t.wageOwed > 0) Notice.Show("The treasury could not pay " + name + "'s whole wage at " + PortName(port));
            Warned(i, t);
            Plugin.Log?.LogInfo("Trade office: " + name + "'s opinion at the sale at " + PortName(port) + ": " + Rules.TraderNumber(was, 2) + " to " + Rules.TraderNumber(Rules.OpinionExact(t), 2) + " (trip " + Rules.TraderNumber(r.Trip, 2) + ", profit " + Rules.TraderNumber(profit * gold, 1) + " gold against a typical " + Rules.TraderNumber(typical, 1) + ", steps " + Rules.TraderNumber(steps, 2) + ", lean " + Rules.TraderNumber(lean, 2) + ", costs " + Rules.TraderNumber(r.Costs, 2) + ", debt " + Rules.TraderNumber(r.Debt, 2) + ", unpaid " + Rules.TraderNumber(r.Unpaid, 0) +
                ", waited " + Rules.TraderNumber(r.Waited, 2) + ", hold " + Rules.TraderNumber(load, 0) + "% loaded, load penalty " + Rules.TraderNumber(loadRow, 2) + ", " +
                Rules.TraderNumber(Rules.LoadHeld(t.loads), 2) + " held, time in fleet " + Rules.TraderNumber(t.fleetBoost, 2) + (t.angry ? ", Angry" : "") + ").");
        }
        internal static void EndStop(TraderState t, double hour)
        {
            double h = Math.Max(0, hour - t.stoppedAt); t.stoppedHours += h; if (t.stopAngry) t.angryHours += h;
            t.stopped = t.stopAngry = false;
        }
        internal static void Angered(int i, TraderState t)
        {
            if (!Rules.OpinionAngered(t)) return;
            if (t.stopped && !t.stopAngry) { double now = Startup.CalendarHour; t.stoppedHours += Math.Max(0, now - t.stoppedAt); t.stoppedAt = now; t.stopAngry = true; }
            bool woman = FleetTraderEntry.FleetTraders.Woman(t); string name = FleetTraderEntry.FleetTraders.NameOf(t), ship = Office.State.fleetName[i];
            Notice.Show(name + " is Angry and demands a new deal: " + ship + " stops trading in port until " + Rules.TraderHe(woman) + " signs one");
            Plugin.Log?.LogInfo("Trade office: " + name + " of " + ship + " turned Angry at -70 on day " + GameState.day + ".");
        }
        private static void Warned(int i, TraderState t)
        {
            if (!t.angry || t.warned || Rules.OpinionExact(t) > Rules.OpinionWarnAt) return;
            t.warned = true;
            bool woman = FleetTraderEntry.FleetTraders.Woman(t); string name = FleetTraderEntry.FleetTraders.NameOf(t), ship = Office.State.fleetName[i];
            Notice.Show(name + " is close to leaving with " + ship + ": sign a new deal with " + Rules.TraderHim(woman) + " first");
            Plugin.Log?.LogInfo("Trade office: " + name + " of " + ship + " is close to leaving (" + t.opinion + ").");
        }
        private static void Lost(int i, TraderState t)
        {
            var s = Office.State; if (i < 0 || i >= Ships.Count) return;
            string name = FleetTraderEntry.FleetTraders.NameOf(t), ship = s.fleetName[i]; int original = Keeps(i) ? s.fleetKept[i] : 0;
            OfficeRecords.Add(s.fleetHouse[i], RecordKind.Lost, MarketEntry.FxRules.GoldCurrency, 0);
            Notice.Show(Rules.FleetLost(name, ship, original > 0));
            RemoveAt(i);
            bool onSale = original > 0 && LoanEntry.Pledges.BackOnSale(original);
            Plugin.Log?.LogInfo("Trade office: " + name + " left the fleet at -100" + (original == 0 ? " and took " + ship : onSale ? ": " + ship + ", a kept original (save index " + original + "), no longer owned, for sale again, sent to its sale berth once the player is away" :
                ": " + ship + ", a kept original (save index " + original + "), not found owned in the world") + ", " + Rules.TraderNumber(Math.Max(0, t.debt) * MarketEntry.FxRules.Gold, 1) + " gold of debt lost.");
        }
        internal static void LetGo(int i, TraderState was, int kind)
        {
            var s = Office.State; if (was == null || s.fleetHouse == null || i < 0 || i >= s.fleetHouse.Length) return;
            int left = Rules.DealDaysLeft(GameState.day, was.period);
            Released(s.fleetHouse[i], was, kind, i, s.fleetName[i] + " with " + left + " days of the period left", Rules.TraderCoins(Rules.Severance(was.wage, left) * MarketEntry.Fx.State.smooth[Office.Coin(s.fleetHouse[i])]), left);
        }
        internal static void Released(int house, TraderState was, int kind, int skip, string from, int due, int daysLeft)
        {
            var s = Office.State; if (was == null || s.fleetHouse == null) return;
            int region = Office.Region(house), home = Office.Coin(house), day = GameState.day, n = Content.RegionCount, got = 0;
            var fx = MarketEntry.Fx.State;
            if (due > 0)
            {
                Scratch(n); ReadTreasury(s, region, payTreasury); Array.Clear(payLent, 0, n);
                got = Rules.ClerkPay(payTreasury, fx.smooth, fx.rates, home, due, payLent);
                WriteTreasury(s, region, payTreasury); Record(house, RecordKind.Severance, payLent, -1);
            }
            double loss = Rules.ReplaceLoss(daysLeft, Rules.StageOf(was.opinion, was.angry)); int id = Rules.TraderId(was), hit = 0;
            if (loss < 0)
                for (int j = 0; j < Ships.Count && j < s.fleetHouse.Length; j++)
                {
                    var o = j == skip ? null : FleetTraderEntry.FleetTraders.Of(j); if (o == null || Office.Region(s.fleetHouse[j]) != region || Lever(o, Rules.LeverCalm, true) > 0) continue;
                    double before = Rules.OpinionExact(o); Rules.OpinionAdd(o, loss); Angered(j, o);
                    o.moods = Rules.MoodPush(o.moods, day, kind, Rules.OpinionExact(o) - before, id, false); hit++;
                }
            Plugin.Log?.LogInfo("Trade office: " + FleetTraderEntry.FleetTraders.NameOf(was) + " let go from " + from + ": " + got + " of " + due + " " + PlayerGold.GetCurrencyName(home) +
                " severance paid, " + hit + " other traders of the region " + Rules.TraderNumber(loss, 0) + ".");
        }
        internal static string Give(int i, int coin, int coins)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); var s = World.State?.office;
            if (t == null || s?.fleetHouse == null || i >= s.fleetHouse.Length) return "No trader";
            if (!Rules.RegionIndex(coin)) return "No such coin";
            if (coins <= 0) return "Type an amount";
            int house = s.fleetHouse[i], at = Office.TreasuryAt(s.treasury, Office.Region(house), coin), day = GameState.day; double rate = MarketEntry.Fx.State.smooth[coin];
            if (!(rate > 0)) return "No such coin";
            if (s.treasury[at] < coins) return "Not enough in the treasury";
            Rules.GiftSplit(coins, rate, t.debt, t.loan, out int toDebt, out int toLoan, out int toPurse);
            s.treasury[at] -= coins - toDebt - toLoan;
            t.debt = Math.Max(0, t.debt - toDebt / rate); if (t.debt < 1e-9) t.debt = 0;
            t.loan = Math.Max(0, t.loan - toLoan / rate); if (t.loan < 1e-9) t.loan = 0;
            Purse(t); t.purse[coin] = (int)Math.Min(int.MaxValue, (long)t.purse[coin] + toPurse);
            OfficeRecords.Add(house, RecordKind.Given, coin, -coins); OfficeRecords.Add(house, RecordKind.Repaid, coin, toDebt + toLoan);
            if (t.giftFrom <= 0 || day - (t.giftFrom - 1) >= Rules.GiftWindow) { t.giftFrom = day + 1; t.giftPoints = 0; }
            double add = Math.Min(Rules.GiftPoints(coins / rate * MarketEntry.FxRules.Gold, t.dealCosts), Rules.GiftLeft(day, t.giftFrom, t.giftPoints)), moved = 0;
            if (add > 0) { t.giftPoints += add; moved = Rules.OpinionAdd(t, add); t.giftLeft += Math.Max(0, moved); t.moods = Rules.MoodPush(t.moods, day, Rules.MoodGift, moved, coin, false); }
            string name = FleetTraderEntry.FleetTraders.NameOf(t);
            Notice.Show("You gave " + name + " " + coins.ToString("N0") + " " + PlayerGold.GetCurrencyName(coin));
            Plugin.Log?.LogInfo("Trade office: " + coins + " " + PlayerGold.GetCurrencyName(coin) + " given to " + name + " (" + toDebt + " to the debt, " + toLoan + " to the cargo loan, " + toPurse + " into the purse); opinion +" +
                Rules.TraderNumber(moved, 2) + (t.angry ? ", still Angry" : "") + ".");
            return null;
        }
        internal static int GiftMost(int i, int coin)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); var s = World.State?.office;
            if (t == null || s?.fleetHouse == null || i >= s.fleetHouse.Length || !Rules.RegionIndex(coin)) return 0;
            int held = Math.Max(0, s.treasury[Office.TreasuryAt(s.treasury, Office.Region(s.fleetHouse[i]), coin)]);
            return Math.Min(held, Rules.GiftCoins(Rules.GiftLeft(GameState.day, t.giftFrom, t.giftPoints), t.dealCosts, MarketEntry.Fx.State.smooth[coin]));
        }
        private static void TraderTrip(int i, int day, bool trip, int port, int coin, double profit, double part, int profitCoins, int partCoins, Bill bill, Sold byGood, int miles)
        {
            var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null) return;
            RollTrader(i, t, day);
            Rules.SumAdd(t.profits, 0, day, profit); Rules.SumAdd(t.parts, 0, day, part); Rules.SumAdd(t.wages, 0, day, bill.WagePaid); Rules.SumAdd(t.costs, 0, day, bill.Costs);
            t.miles = (int)Math.Min(int.MaxValue, (long)t.miles + miles);
            if (!trip) return;
            t.trips++; if (profit < 0) t.losses++;
            t.life += profit; t.lifePart += part;
            int value = Whole(profit);
            t.lastPort = port + 1; t.lastCoin = coin; t.lastProfit = profitCoins; t.lastPart = partCoins; t.lastValue = value;
            if (t.bestPort <= 0 || value > t.bestValue) { t.bestPort = port + 1; t.bestCoin = coin; t.bestProfit = profitCoins; t.bestPart = partCoins; t.bestValue = value; }
            t.ports = Rules.Tally(t.ports, port, 1);
            if (byGood != null) foreach (var kv in byGood.Crates) t.goods = Rules.Tally(t.goods, kv.Key, kv.Value);
        }
        private static void RollTrader(int i, TraderState t, int day)
        {
            Rules.TraderSums(t, day);
            int last = t.sumsDay; if (day <= last) return;
            Rules.SumRoll(t.profits, 0, last, day); Rules.SumRoll(t.parts, 0, last, day); Rules.SumRoll(t.wages, 0, last, day); Rules.SumRoll(t.costs, 0, last, day);
            if (Assigned(i)) t.routes = Rules.Tally(t.routes, Office.State.fleetKind[i], day - last);
            if (i < Ships.Count) t.ships = Rules.Tally(t.ships, Ships[i].id, day - last);
            t.sumsDay = day;
        }
        private static void LogTrip(int i, int port, int coin, int coins, int good, int crates) => KeepTrip(i, port, coin, coins, good, crates, Rules.TripRecord(null, null, null, null, null));
        private static void KeepTrip(int i, int port, int coin, int coins, int good, int crates, byte[] record)
        {
            var s = Office.State;
            if (!Fitted()) Fit();
            int at = i * TripLog;
            foreach (var a in new Array[] { s.fleetTripDay, s.fleetTripPort, s.fleetTripCoin, s.fleetTripCoins, s.fleetTripGood, s.fleetTripCrates, s.fleetTripShare }) Array.Copy(a, at, a, at + 1, TripLog - 1);
            s.fleetTripDay[at] = GameState.day; s.fleetTripPort[at] = port + 1; s.fleetTripCoin[at] = coin; s.fleetTripCoins[at] = coins;
            s.fleetTripGood[at] = good + 1; s.fleetTripCrates[at] = crates; s.fleetTripShare[at] = s.fleetShare[i];
            s.fleetTrips[i] = Rules.TripLogged(s.fleetTrips[i], record, TripLog);
        }
        internal static List<string[]> TripRows(int i)
        {
            var s = World.State?.office; var rows = new List<string[]>(); if (s?.fleetTripPort == null || i < 0) return rows;
            for (int r = 0; r < TripLog; r++)
            {
                int at = i * TripLog + r; if (at >= s.fleetTripPort.Length || s.fleetTripPort[at] <= 0) break;
                int coins = at < s.fleetTripCoins.Length ? s.fleetTripCoins[at] : 0, coin = at < s.fleetTripCoin.Length ? Rules.CoinClamp(s.fleetTripCoin[at]) : 0;
                int good = s.fleetTripGood != null && at < s.fleetTripGood.Length ? s.fleetTripGood[at] - 1 : -1, crates = s.fleetTripCrates != null && at < s.fleetTripCrates.Length ? s.fleetTripCrates[at] : 0;
                float share = s.fleetTripShare != null && at < s.fleetTripShare.Length ? s.fleetTripShare[at] : 0;
                rows.Add(new[] { at < s.fleetTripDay.Length ? s.fleetTripDay[at].ToString() : "", PortName(s.fleetTripPort[at] - 1), good >= 0 ? GoodName(good) + " x" + crates : "",
                    (coins > 0 ? "+" : "") + coins.ToString("N0") + " " + OfficeUiParts.ShortCoin(coin) + (share > 0 ? " (" + Rules.PercentText(share * 100) + "%)" : "") });
            }
            return rows;
        }
        internal static bool Trip(int i, int r, out int day, out int port, out int good, out int crates, out int coin, out int coins, out int profit)
        {
            var s = World.State?.office; int at = i * TripLog + r; day = port = crates = coin = coins = profit = 0; good = -1;
            if (s?.fleetTripPort == null || i < 0 || r < 0 || r >= TripLog || at >= s.fleetTripPort.Length || s.fleetTripPort[at] <= 0) return false;
            day = at < s.fleetTripDay.Length ? s.fleetTripDay[at] : 0; port = s.fleetTripPort[at] - 1;
            coins = at < s.fleetTripCoins.Length ? s.fleetTripCoins[at] : 0; coin = at < s.fleetTripCoin.Length ? Rules.CoinClamp(s.fleetTripCoin[at]) : 0;
            good = s.fleetTripGood != null && at < s.fleetTripGood.Length ? s.fleetTripGood[at] - 1 : -1; crates = s.fleetTripCrates != null && at < s.fleetTripCrates.Length ? s.fleetTripCrates[at] : 0;
            profit = s.fleetTrips != null && i < s.fleetTrips.Length ? Rules.TripNumber(s.fleetTrips[i], r, Rules.TripProfit) : 0;
            return true;
        }
        internal static bool Best(int i, out int port, out int coin, out int profit)
        {
            var s = World.State?.office; port = -1; coin = profit = 0;
            if (s?.fleetBestPort == null || i < 0 || i >= s.fleetBestPort.Length || s.fleetBestPort[i] <= 0) return false;
            port = s.fleetBestPort[i] - 1; coin = s.fleetBestCoin != null && i < s.fleetBestCoin.Length ? Rules.CoinClamp(s.fleetBestCoin[i]) : 0;
            profit = s.fleetBestCoins != null && i < s.fleetBestCoins.Length ? s.fleetBestCoins[i] : 0;
            return true;
        }
        internal static string PortName(int p) { var port = p >= 0 && Port.ports != null && p < Port.ports.Length ? Port.ports[p] : null; return port ? port.GetPortName() : "port " + p; }
        internal static string GoodName(int g)
        {
            ShipItem item = null; try { item = PrefabsDirectory.instance ? PrefabsDirectory.instance.GetGood(g) : null; } catch { }
            return item ? item.name : "good " + g;
        }
        private const string NoneYet = "none yet";
        internal static string MostPort(string tally) { int port = Rules.Most(tally, out int visits); return port >= 0 ? PortName(port) + ", " + visits.ToString("N0") + (visits == 1 ? " visit" : " visits") : NoneYet; }
        internal static string MostGoods(string tally) { int good = Rules.Most(tally, out int crates); return good >= 0 ? GoodName(good) + ", " + crates.ToString("N0") + (crates == 1 ? " crate" : " crates") : NoneYet; }
        internal static string MostRoute(string tally, int region) { int kind = Rules.Most(tally, out int days); return kind >= 0 ? RouteName(kind, region) + " (" + Rules.OfficeDays(days) + ")" : NoneYet; }
        internal static string[] LifeRows(int i)
        {
            var s = World.State?.office;
            if (s == null || i < 0) return new[] { NoneYet, NoneYet, NoneYet, NoneYet, Rules.OfficeMiles(0) };
            int best = s.fleetBestPort != null && i < s.fleetBestPort.Length ? s.fleetBestPort[i] - 1 : -1;
            int bestCoins = best >= 0 && i < s.fleetBestCoins.Length ? s.fleetBestCoins[i] : 0, bestCoin = best >= 0 && i < s.fleetBestCoin.Length ? Rules.CoinClamp(s.fleetBestCoin[i]) : 0;
            int region = s.fleetHouse != null && i < s.fleetHouse.Length ? Office.Region(s.fleetHouse[i]) : -1;
            return new[] { MostPort(s.fleetPorts != null && i < s.fleetPorts.Length ? s.fleetPorts[i] : null), MostGoods(s.fleetGoods != null && i < s.fleetGoods.Length ? s.fleetGoods[i] : null),
                best >= 0 ? PortName(best) + ", " + (bestCoins > 0 ? "+" : "") + bestCoins.ToString("N0") + " " + OfficeUiParts.ShortCoin(bestCoin) : NoneYet,
                MostRoute(s.fleetRoutes != null && i < s.fleetRoutes.Length ? s.fleetRoutes[i] : null, region), Rules.OfficeMiles(s.fleetMiles != null && i < s.fleetMiles.Length ? s.fleetMiles[i] : 0) };
        }
        internal static int DaysIn(int i) { var s = World.State?.office; return s?.fleetJoined != null && i >= 0 && i < s.fleetJoined.Length ? Math.Max(0, GameState.day - s.fleetJoined[i]) : 0; }
        private static void Roll(int i, int day)
        {
            var s = Office.State; int last = s.fleetSumDay[i];
            if (day <= last) return;
            Rules.SumRoll(s.fleetSums, i * Window, last, day);
            if (s.fleetCosts != null && (i + 1) * CostParts * Window <= s.fleetCosts.Length) for (int k = 0; k < CostParts; k++) Rules.SumRoll(s.fleetCosts, (i * CostParts + k) * Window, last, day);
            if (s.fleetOwn != null && s.fleetOwnDays != null && (i + 1) * Rules.OwnDays <= Math.Min(s.fleetOwn.Length, s.fleetOwnDays.Length))
            { Rules.SumRoll(s.fleetOwn, i * Rules.OwnDays, last, day, Rules.OwnDays); Rules.SumRoll(s.fleetOwnDays, i * Rules.OwnDays, last, day, Rules.OwnDays); }
            if (s.fleetRoutes != null && i < s.fleetRoutes.Length && Assigned(i)) s.fleetRoutes[i] = Rules.Tally(s.fleetRoutes[i], s.fleetKind[i], day - last);
            s.fleetSumDay[i] = day;
        }
        internal static double Gold(int value) => value * MarketEntry.FxRules.Gold;
        internal static string LastTripText(int i)
        {
            var s = Office.State; bool has = s.fleetLastCoins != null && i < s.fleetLastCoins.Length && s.fleetLastCoin != null && i < s.fleetLastCoin.Length;
            if (!has || s.fleetLastCoins[i] == 0 && s.fleetLast[i] == 0) return "none yet";
            return (s.fleetLastCoins[i] > 0 ? "+" : "") + s.fleetLastCoins[i].ToString("N0") + " " + PlayerGold.GetCurrencyName(Rules.CoinClamp(s.fleetLastCoin[i]));
        }
        internal static string Position(int i)
        {
            if (i < 0 || i >= Ships.Count) return "unknown";
            var b = Ships[i];
            if (b.destination >= 0)
            {
                int done = b.trip > 0 ? Mathf.Clamp((int)Math.Round(100 * (1 - b.remaining / b.trip)), 0, 100) : -1;
                return "sailing from " + PortName(b.origin) + " to " + PortName(b.destination) + (done >= 0 ? ", " + done + "% of the way" : "");
            }
            if (Changing(i)) return "in port at " + PortName(b.origin) + ", " + ChangeWaitText(i);
            if (Held(b)) return "in port at " + PortName(b.origin) + ", waiting: " + HeldWhy(i);
            if (Angry(i)) return "in port at " + PortName(b.origin) + ", waiting: " + Demanding;
            if (Stopped(i)) return "in port at " + PortName(b.origin) + ", waiting: " + NoMoney;
            double hours = b.remaining * .008;
            return "in port at " + PortName(b.origin) + (hours >= .5 ? ", sails in about " + Math.Round(hours) + " h" : "");
        }
        private static string HeldWhy(int i)
        {
            var s = World.State?.office; int house = s?.fleetHouse != null && i < s.fleetHouse.Length ? s.fleetHouse[i] : 0;
            return !FleetTraderEntry.FleetTraders.Has(i) ? "no trader" : Unassigned(i) ? "its route is not set" : !Office.Live(house) ? "the office is closed" : !Office.Working(house, OfficeUpgrade.Fleet) ? "no clerk" : Angry(i) ? Demanding : NoMoney;
        }
        internal static string Where(int i, out bool waits)
        {
            waits = false; if (i < 0 || i >= Ships.Count) return "unknown";
            var b = Ships[i];
            if (b.destination >= 0) return "at sea to " + PortName(b.destination);
            if (!Held(b) && !Stopped(i) && !Angry(i)) return "in port at " + PortName(b.origin);
            waits = true; return Changing(i) ? ChangeWaitText(i) : !Held(b) && Angry(i) ? Demanding : "waiting: " + HeldWhy(i);
        }
        internal static string ChangeWaitText(int i) { int j = ChangePartner(i); return Rules.ChangeWaiting(j >= 0 ? Office.State.fleetName[j] : "the other ship"); }
        internal static string Place(int i)
        {
            if (i < 0 || i >= Ships.Count) return "unknown";
            var b = Ships[i];
            if (b.destination < 0) return Position(i);
            int done = b.trip > 0 ? Mathf.Clamp((int)Math.Round(100 * (1 - b.remaining / b.trip)), 0, 100) : -1;
            return "at sea to " + PortName(b.destination) + (done >= 0 ? ", " + done + "% of the way" : "");
        }
        internal static int SumsFrom(int i)
        {
            var s = World.State?.office; int from = 0; if (s == null || i < 0) return from;
            if (s.fleetJoined != null && i < s.fleetJoined.Length) from = Math.Max(from, s.fleetJoined[i]);
            if (s.fleetStart != null && i < s.fleetStart.Length) from = Math.Max(from, s.fleetStart[i]);
            if (s.fleetFrom != null && i < s.fleetFrom.Length) from = Math.Max(from, s.fleetFrom[i]);
            return from;
        }
        internal static bool SoldSince(int i, int from)
        {
            var s = World.State?.office; int at = i * TripLog;
            return s?.fleetTripPort != null && s.fleetTripDay != null && i >= 0 && at < s.fleetTripPort.Length && at < s.fleetTripDay.Length && s.fleetTripPort[at] > 0 && s.fleetTripDay[at] >= from;
        }
        internal static double DailyProfit(int i)
        {
            var s = World.State?.office; if (s?.fleetSums == null || s.fleetSumDay == null || i < 0 || i >= Ships.Count || i >= s.fleetSumDay.Length || (i + 1) * Window > s.fleetSums.Length) return double.NaN;
            int today = GameState.day, from = SumsFrom(i);
            if (!SoldSince(i, from)) return double.NaN;
            return Gold(Rules.SumRead(s.fleetSums, i * Window, s.fleetSumDay[i], today)) / Rules.SumDaysFrom(from, today);
        }
        internal static bool Expense(int i, double[] parts)
        {
            var s = World.State?.office;
            if (parts == null || s?.fleetCosts == null || s.fleetSumDay == null || i < 0 || i >= Ships.Count || i >= s.fleetSumDay.Length || (i + 1) * CostParts * Window > s.fleetCosts.Length) return false;
            int today = GameState.day, from = SumsFrom(i); if (!SoldSince(i, from)) return false;
            double days = Rules.SumDaysFrom(from, today);
            for (int k = 0; k < CostParts && k < parts.Length; k++) parts[k] = Rules.SumRead(s.fleetCosts, (i * CostParts + k) * Window, s.fleetSumDay[i], today) / days;
            return true;
        }
        internal static bool TraderDaily(TraderState t, out double profit, out double part, out double wage, out double cost)
        {
            profit = part = wage = cost = 0; if (t == null || t.lastPort <= 0) return false;
            int today = GameState.day; double days = Rules.SumDaysFrom(t.sumsFrom, today);
            profit = Rules.SumRead(t.profits, 0, t.sumsDay, today) / days; part = Rules.SumRead(t.parts, 0, t.sumsDay, today) / days;
            wage = Rules.SumRead(t.wages, 0, t.sumsDay, today) / days; cost = Rules.SumRead(t.costs, 0, t.sumsDay, today) / days;
            return true;
        }
        internal static double Borrowed(TraderState t) => t == null ? 0 : Math.Max(0, t.loan) + Math.Max(0, t.debt);
        internal static double Lent(int region)
        {
            var s = World.State?.office; double sum = 0; if (s?.fleetHouse == null) return sum;
            for (int i = 0; i < Ships.Count && i < s.fleetHouse.Length; i++) if (Office.Region(s.fleetHouse[i]) == region) sum += Borrowed(FleetTraderEntry.FleetTraders.Of(i));
            return sum;
        }
        internal static void Midnight(int day)
        {
            var s = World.State?.office; var l = World.State?.playerFleet; if (s?.fleetSumDay == null || s.fleetSums == null || l == null) return;
            if (l.Count > 0 && !Fitted()) Fit();
            for (int i = 0; i < l.Count && i < s.fleetSumDay.Length && (i + 1) * Window <= s.fleetSums.Length; i++)
            {
                Roll(i, day);
                var t = FleetTraderEntry.FleetTraders.Of(i); if (t == null || !t.terms) continue;
                int days = t.profits != null && t.profits.Length == Rules.SumDays ? Math.Max(0, day - t.sumsDay) : 0;
                RollTrader(i, t, day);
                Nightly(i, t, day, days);
                Sea(i, t, day, days);
            }
            for (int i = l.Count - 1; i >= 0; i--) { var t = FleetTraderEntry.FleetTraders.Of(i); if (t != null && t.angry && t.opinion <= Rules.OpinionLeaveAt) Lost(i, t); }
        }
        private static void Nightly(int i, TraderState t, int day, int days)
        {
            if (days <= 0) return;
            bool port = Ships[i].destination < 0, angry = t.angry && port;
            double move = Rules.OpinionAtMidnight(days, t.stopped && port, angry);
            if (move != 0)
            {
                double was = Rules.OpinionExact(t); Rules.OpinionAdd(t, move); Angered(i, t);
                t.moods = Rules.MoodPush(t.moods, day, angry ? Rules.MoodAngry : Rules.MoodNoMoney, Rules.OpinionExact(t) - was, Ships[i].origin, true);
            }
            if (t.loadBack && !t.angry)
            {
                double back = Rules.LoadBack(t.loads, days);
                if (back > 0)
                {
                    double was = Rules.OpinionExact(t); Rules.OpinionAdd(t, back);
                    t.moods = Rules.MoodPush(t.moods, day, Rules.MoodLoadBack, Rules.OpinionExact(t) - was, 0, true);
                }
            }
            if (t.envyBack > 0 && !t.angry)
            {
                double back = Math.Min(t.envyBack, Rules.CouncilEnvyBack * days); t.envyBack -= back;
                Rules.OpinionAdd(t, back);
            }
            if (t.omenLeft != 0)
            {
                double fade = Rules.EventFade(t.omenLeft, days); t.omenLeft -= fade; if (Math.Abs(t.omenLeft) < 1e-9) t.omenLeft = 0;
                Rules.OpinionAdd(t, -fade); Angered(i, t);
            }
            if (t.giftLeft > 0)
            {
                double fade = Math.Min(t.giftLeft, Rules.GiftFadeDay * days); t.giftLeft -= fade; if (t.giftLeft < 1e-9) t.giftLeft = 0;
                Rules.OpinionAdd(t, -fade); Angered(i, t);
            }
            if (!t.angry)
            {
                double by = Rules.FleetBoost(Rules.OpinionExact(t), t.fleetBoost, days);
                if (by != 0)
                {
                    double moved = Rules.OpinionAdd(t, by); t.fleetBoost = Math.Max(0, Math.Min(Rules.FleetMost, t.fleetBoost + (by > 0 ? Math.Max(0, moved) : by)));
                    Angered(i, t);
                }
            }
            Company(i, t, days);
            Warned(i, t);
            if (Rules.DealPeriodEnded(t.period, day - days, day))
                Notice.Show(FleetTraderEntry.FleetTraders.NameOf(t) + "'s 30-day contract for " + Office.State.fleetName[i] + " has ended");
        }
        private static void Sea(int i, TraderState t, int day, int days)
        {
            var b = Ships[i]; if (days <= 0 || b.destination < 0) return;
            if (t.tripEvent <= 0)
                for (int d = Math.Max(t.eventDay + 1, day - days + 1); d <= day; d++)
                {
                    int k = FleetTraderEntry.FleetTraders.Throw(t, b.id, d); if (k < 0) continue;
                    Met(i, t, b, k, d * 24.0); break;
                }
            t.eventDay = day;
        }
        private static void Met(int i, TraderState t, BoatState b, int k, double hour)
        {
            var e = FleetTraderEntry.FleetTraders.EventOf(k); if (e == null) return;
            t.tripEvent = k + 1; t.eventHour = hour; t.eventLift = 0;
            if (e.Effects[Rules.EventOpinion] != 0 && !t.angry)
            {
                double was = Rules.OpinionExact(t); Rules.OpinionAdd(t, e.Effects[Rules.EventOpinion]); Angered(i, t);
                t.eventLift = Rules.OpinionExact(t) - was; t.omenLeft += t.eventLift;
                t.moods = Rules.MoodPush(t.moods, (int)Math.Round(hour / 24), Rules.MoodEvent, t.eventLift, k + 1, false);
            }
            double speed = e.Effects[Rules.EventSpeed];
            if (speed > 0) { b.speed = (float)(b.speed * speed); b.trip /= speed; b.remaining /= speed; }
            if (e.Effects[Rules.EventHoliday] > 0) { t.holidayFrom = hour; t.holidayTo = hour + 24 * e.Effects[Rules.EventHoliday]; }
            if (e.Effects[Rules.EventNews] > 0) t.news = true;
            Plugin.Log?.LogInfo("Trade office: " + Office.State.fleetName[i] + " (trader " + b.id + ") met \"" + e.Name + "\" at sea at midnight of day " + (int)Math.Round(hour / 24) + ", from " + PortName(b.origin) + " to " + PortName(b.destination) + ", opinion " + Rules.TraderNumber(t.eventLift, 1) + ".");
        }
        internal static bool News(BoatState b)
        {
            var t = FleetTraderEntry.FleetTraders.Of(IndexOf(b)); if (t == null || !t.news) return false;
            t.news = false;
            return true;
        }
        internal static void Bankruptcy(int region)
        {
            var s = World.State?.office; var l = World.State?.playerFleet; if (s?.fleetHouse == null || l == null) return;
            for (int i = l.Count - 1; i >= 0; i--) if (i < s.fleetHouse.Length && (region < 0 || Office.Region(s.fleetHouse[i]) == region)) RemoveAt(i);
        }
    }
    public static class OfficeFleetApi
    {
        public static string Refusal(int region, int hull) { try { return OfficeFleet.Refusal(region, hull); } catch (Exception e) { return e.Message; } }
        public static int Add(int region, int hull, string name, string rig) { try { return OfficeFleet.Add(region, hull, name, rig); } catch (Exception e) { Plugin.Log.LogWarning("Trade office: a ship not added to the fleet: " + e.Message); return -1; } }
        public static int AddKept(int region, int hull, string name, string rig, int saveIndex) { try { return saveIndex < 1 ? -1 : OfficeFleet.Add(region, hull, name, rig, saveIndex); } catch (Exception e) { Plugin.Log.LogWarning("Trade office: a ship not added to the fleet: " + e.Message); return -1; } }
        public static float FeeFactor(int region) { try { return (float)(1 - Math.Min(100, FleetTraderEntry.Council.Boon(region, Rules.SeatDockmaster)) / 100); } catch (Exception) { return 1f; } }
        public static int Kept(int saveIndex) { try { return OfficeFleet.Kept(saveIndex); } catch (Exception) { return -1; } }
        public static int Moving(int saveIndex) { try { return OfficeFleet.Moving(saveIndex); } catch (Exception) { return -1; } }
        public static string SailRefusal(GameObject boat)
        {
            try
            {
                if (!boat) return null;
                foreach (var s in boat.GetComponentsInChildren<Sail>(true)) if (s && Rules.FleetSailRefused(s.sailName)) return Rules.FleetSailRefusal;
                return null;
            }
            catch (Exception e) { return e.Message; }
        }
        public static string RigOf(GameObject boat)
        {
            try
            {
                var custom = boat ? boat.GetComponent<SaveableBoatCustomization>() : null; var d = custom ? custom.GetData() : null; if (d == null) return null;
                var refs = boat.GetComponent<BoatRefs>(); var so = boat.GetComponent<SaveableObject>(); var inv = System.Globalization.CultureInfo.InvariantCulture;
                var text = new System.Text.StringBuilder("plan fleet ").Append(so ? so.sceneIndex : 0).Append(' ').Append(string.Join(",", (d.partActiveOptions ?? new List<int>()).Select(o => o.ToString(inv)).ToArray())).Append(" -\n");
                bool se = VisibleTraderEntry.TraderRigs.ShipyardExpansionChanged(boat.GetComponent<BoatCustomParts>());
                if (se) text.Append("needs ").Append(VisibleTraderEntry.TraderRigs.ShipyardExpansionGuid).Append('\n');
                if (d.customColors != null && d.customColors.Length >= 5) text.Append("colors ").Append(string.Join(" ", d.customColors.Take(5).Select(c => c.ToString(inv)).ToArray())).Append('\n');
                var onMast = new Dictionary<int, int>(); var modSails = new HashSet<int>();
                foreach (var s in d.sails ?? new List<SaveSailData>())
                {
                    if (s.prefabIndex >= VisibleTraderEntry.TraderRigs.FirstModSail && modSails.Add(s.prefabIndex)) { var line = VisibleTraderEntry.TraderRigs.ModSailLine(s.prefabIndex); if (line != null) text.Append(line).Append('\n'); }
                    float height = s.installHeight - (!se && refs && s.mastIndex >= 0 && s.mastIndex < refs.masts.Length ? VisibleTraderEntry.TraderRigs.MastAdded(refs.masts[s.mastIndex]) : 0f);
                    text.Append("sail ").Append(s.prefabIndex.ToString(inv)).Append(' ').Append(s.mastIndex.ToString(inv)).Append(' ').Append(height.ToString("R", inv)).Append(' ').Append(s.minAngle.ToString("R", inv)).Append(' ')
                        .Append(s.maxAngle.ToString("R", inv)).Append(' ').Append(s.sailColor.ToString(inv)).Append(' ').Append(s.scaleY.ToString("R", inv)).Append(' ').Append(s.scaleZ.ToString("R", inv)).Append('\n');
                    int k = onMast.TryGetValue(s.mastIndex, out var n) ? n : 0; onMast[s.mastIndex] = k + 1;
                    var sail = VisibleTraderEntry.FleetCompat.SailOf(refs, s.mastIndex, k, s.prefabIndex);
                    var texture = VisibleTraderEntry.FleetCompat.SailTexture(sail, s.prefabIndex);
                    if (texture != null) text.Append("texture ").Append(texture).Append('\n');
                    VisibleTraderEntry.FleetCompat.SailShape(sail, out float angle, out bool flipped);
                    if (!float.IsNaN(angle)) text.Append("angle ").Append(angle.ToString("R", inv)).Append('\n');
                    if (flipped) text.Append("flipped\n");
                }
                return VisibleTraderEntry.FleetCompat.WithEmblems(text.ToString(), so ? so.sceneIndex : 0, refs);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: a ship's rig not read: " + e.Message); return null; }
        }
    }

    internal static class OfficeItems
    {
        internal sealed class Entry { internal int Prefab, Region = -1; internal string Label, Sellers, Mod; }
        private static Entry U(int p, string label, string sellers) => new Entry { Prefab = p, Label = label, Sellers = sellers };
        private static Entry R(int p, int region, string label, string sellers) => new Entry { Prefab = p, Region = region, Label = label + " (" + BookUI.RegionName(region) + ")", Sellers = sellers };
        internal static readonly Entry[] Unique = {
            U(96, "Energy elixir", "Alchemist's Island, Sanctuary, Fire Fish Town, Sen'na"), U(97, "Snake oil", "Alchemist's Island, Sen'na"), U(98, "Whimsy water", "Sen'na"),
            U(40, "Bottle of 10 sips (empty)", "Al'Nilem"), U(160, "Big spyglass", "Sunspire"), U(133, "Big lantern", "Firefly Grotto"),
            U(163, "Sun totem", "Turtle Island"), U(164, "Rain totem", "On'na"),
            U(190, "Potted plant 1", "Saffron Island"), U(191, "Potted plant 2", "Saffron Island"), U(192, "Potted plant 3", "Saffron Island"), U(193, "Potted plant 4", "Saffron Island"),
            U(194, "Small potted plant 1", "Saffron Island"), U(195, "Small potted plant 2", "Saffron Island"), U(196, "Big potted plant", "Saffron Island"),
            U(134, "Blue lantern", "Kicia Bay, Fire Fish Town"), U(137, "Big ship model", "Kicia Bay"), U(138, "Small ship model", "Kicia Bay"),
            U(112, "Red lantern", "Dragon Cliffs"), U(113, "Green lantern", "Dragon Cliffs, Sage Hills, Sen'na") };
        internal static readonly Entry[] Regional = {
            R(93, 1, "Chip log", "Dragon Cliffs, Gold Rock City"), R(92, 2, "Chip log", "Fort Aestrin, Chronos"),
            R(83, 0, "Chronocompass", "Gold Rock City"), R(84, 1, "Chronocompass", "Dragon Cliffs"), R(85, 2, "Chronocompass", "Fort Aestrin"),
            R(170, 0, "Chronometer", "Gold Rock City"), R(171, 1, "Chronometer", "Dragon Cliffs"), R(172, 2, "Chronometer", "Fort Aestrin, Chronos"),
            R(80, 0, "Compass", "Gold Rock City, Neverdin, Oasis"), R(81, 1, "Compass", "Dragon Cliffs, Crab Beach, New Port, Turtle Island, Dead Cove"), R(82, 2, "Compass", "Fort Aestrin, Siren Song, Chronos"),
            R(60, 0, "Bed", "Gold Rock City"), R(61, 1, "Bed", "Dragon Cliffs, Kicia Bay"), R(62, 2, "Bed", "Fort Aestrin"), R(63, 2, "Bed with curtains", "Fort Aestrin"),
            R(66, 0, "Small table", "Gold Rock City, Neverdin"), R(67, 0, "Large table", "Gold Rock City"), R(68, 1, "Small table", "Dragon Cliffs"), R(69, 1, "Large table", "Dragon Cliffs, Kicia Bay"),
            R(64, 2, "Small table", "Fort Aestrin"), R(65, 2, "Large table", "Fort Aestrin"),
            R(78, 0, "Chair", "Gold Rock City"), R(77, 1, "Chair", "Dragon Cliffs, Kicia Bay"), R(74, 2, "Small chair", "Fort Aestrin"), R(75, 2, "Large chair", "Fort Aestrin"), R(76, 2, "Large chair 2", "Fort Aestrin"),
            R(185, 0, "Wall shelf", "Gold Rock City"), R(186, 1, "Wall shelf", "Dragon Cliffs"), R(187, 2, "Wall shelf", "Fort Aestrin"),
            R(107, 0, "Stove", "Gold Rock City"), R(106, 1, "Stove", "Dragon Cliffs, Kicia Bay"), R(105, 2, "Stove", "Fort Aestrin"),
            R(377, 0, "Smoker", "Gold Rock City"), R(378, 1, "Smoker", "Dragon Cliffs, Kicia Bay"), R(379, 2, "Smoker", "Fort Aestrin"),
            R(374, 0, "Drying rack", "Gold Rock City"), R(375, 1, "Drying rack", "Dragon Cliffs, Kicia Bay"), R(376, 2, "Drying rack", "Fort Aestrin"),
            R(110, 0, "Lantern", "many ports"), R(111, 1, "Yellow lantern", "many ports"), R(114, 2, "Oil lantern", "many ports"),
            R(300, 0, "Pipe", "many ports"), R(301, 1, "Pipe", "many ports"), R(302, 2, "Pipe", "many ports"),
            R(370, 0, "Slicing knife", "many ports"), R(371, 1, "Slicing knife", "many ports"), R(372, 2, "Slicing knife", "many ports"),
            R(382, 0, "Kettle", "many ports"), R(383, 1, "Kettle", "many ports"), R(384, 2, "Kettle", "many ports") };
        internal static List<Entry> List(int house, bool regional) => regional ? Regional.ToList() : Unique.ToList();
        private sealed class Modded { internal string Guid, Sellers, Where; internal int[] Prefabs; internal float Mult = 1f; internal string[] Labels; internal Func<GameObject> Find; }
        private const string Cities = "Gold Rock City, Dragon Cliffs, Fort Aestrin";
        private static Modded M(string guid, string sellers, params int[] prefabs) => new Modded { Guid = guid, Sellers = sellers, Prefabs = prefabs };
        private static Modded S(string guid, string sellers, params int[] prefabs) => new Modded { Guid = guid, Sellers = sellers, Where = "several ports", Prefabs = prefabs };
        private static Modded Found(string guid, string sellers, string type, string field) => new Modded { Guid = guid, Sellers = sellers, Where = "several ports", Prefabs = new int[0], Find = () =>
        {
#pragma warning disable SW016
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(guid, out var info) || info?.Instance == null) return null;
#pragma warning restore SW016
            var f = info.Instance.GetType().Assembly.GetType(type)?.GetField(field, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            return f?.GetValue(null) as GameObject;
        } };
        private static readonly Modded[] modded = {
            M("com.nandbrew.Windicators", "Gold Rock City", 507, 510, 509, 503, 505, 520), M("com.nandbrew.Windicators", "Dragon Cliffs", 501, 502, 504, 515, 523, 518, 517),
            M("com.nandbrew.Windicators", "Fort Aestrin", 506, 511, 508, 516, 519, 524, 514), S("com.nandbrew.Windicators", Cities, 512),
            M("com.kemy.kemyfurniture", "Gold Rock City", 460, 462, 461, 463, 464, 476, 465, 468, 484, 487, 479, 480, 485, 486),
            M("com.kemy.kemyfurniture", "Dragon Cliffs", 469, 470, 471, 472, 473, 482, 474, 475, 478, 477),
            M("com.kemy.kemyfurniture", "Fort Aestrin", 455, 458, 459, 452, 453, 481, 451, 467, 483, 466), S("com.kemy.kemyfurniture", Cities, 454, 456, 457),
            M("DogEggz.Cigar", "Sage Hills", 610), M("DogEggz.Cigar", "Neverdin", 615), M("DogEggz.Cigar", "Siren Song", 616), M("DogEggz.Cigar", "Crab Beach", 617),
            M("DogEggz.Cigar", "Gold Rock City", 618, 627, 630), M("DogEggz.Cigar", "Fort Aestrin", 619, 625, 626, 629), M("DogEggz.Cigar", "Dragon Cliffs", 620, 628, 631),
            M("DogEggz.Cigar", "Eastwind", 621), M("DogEggz.Cigar", "island 39", 622), M("DogEggz.Cigar", "Oasis", 623), M("DogEggz.Cigar", "Chronos", 624), S("DogEggz.Cigar", Cities, 614),
            M("DogEggz.JetPump", "Al'Ankh Academy", 604, 605, 606), M("DogEggz.PowerfulOar", "Kicia Bay", 603), S("DogEggz.PowerfulOar", Cities, 602),
            new Modded { Guid = "com.nandbrew.bettertables", Sellers = "Fort Aestrin", Prefabs = new[] { 440, 441 }, Labels = new[] { "Leveled Table 1", "Leveled Table 2" } },
            M("com.dixiecapt.sailwind.tinystove", "Fort Aestrin", 32701),
            M("com.raddude.betterfishing", "Gold Rock City", 803, 806), M("com.raddude.betterfishing", "Dragon Cliffs", 804, 807), M("com.raddude.betterfishing", "Fort Aestrin", 805, 808),
            S("com.raddude.betterfishing", "Gold Rock City, Fort Aestrin, Dragon Cliffs, Fire Fish Town, Oasis, Happy Bay", 800, 802),
            M("com.kingcam16.realisticskies", "Kicia Bay", 705), new Modded { Guid = "com.kingcam16.realisticskies", Sellers = "Kicia Bay", Prefabs = new[] { 706 }, Mult = .8f },
            new Modded { Guid = "com.kingcam16.realisticskies", Sellers = Cities + ", Kicia Bay", Where = "several ports", Prefabs = new[] { 701, 702 }, Mult = .8f },
            S("com.kingcam16.realisticskies", Cities, 703),
            S("com.raddude.climate", Cities, 820, 821, 822, 823, 824, 825), S("com.larsonlogistics.sailwind.navsuite", Cities, 830, 831, 832),
            Found("fluffyjesus.sailwind.hanginghammock", Cities, "HangingHammock.HammockFactory", "Prefab"),
            Found("kap.saildamage", "Fort Aestrin, Gold Rock City, Dragon Cliffs, Kicia Bay, Siren Song, Neverdin, Dead Cove, New Port, Crab Beach, Al'Nilem, Sunspire", "SailDamage.Sailcloth", "Template") };
        private static readonly Dictionary<int, float> shopMult = new Dictionary<int, float>();
        internal static List<Entry> ModdedList()
        {
            var list = new List<Entry>(); var dir = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null; if (dir == null) return list;
            foreach (var m in modded)
            {
#pragma warning disable SW016
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(m.Guid, out var info)) continue;
#pragma warning restore SW016
                string mod = info?.Metadata?.Name ?? m.Guid;
                var prefabs = m.Prefabs;
                if (m.Find != null)
                {
                    GameObject found = null; try { found = m.Find(); } catch (Exception e) { Plugin.Log.LogWarning("Trade office: " + mod + "'s item not found: " + e.Message); }
                    var fsp = found ? found.GetComponent<SaveablePrefab>() : null;
                    prefabs = fsp && fsp.prefabIndex >= 0 && fsp.prefabIndex < dir.Length && dir[fsp.prefabIndex] == found ? new[] { fsp.prefabIndex } : new int[0];
                }
                for (int i = 0; i < prefabs.Length; i++)
                {
                    int p = prefabs[i];
                    var go = p >= 0 && p < dir.Length ? dir[p] : null; var sp = go ? go.GetComponent<SaveablePrefab>() : null; var item = go ? go.GetComponent<ShipItem>() : null;
                    if (!sp || sp.prefabIndex != p || !item) continue;
                    shopMult[p] = m.Mult;
                    string name = m.Labels != null && i < m.Labels.Length ? m.Labels[i] : item.name;
                    list.Add(new Entry { Prefab = p, Label = name + " (" + (m.Where ?? m.Sellers) + ")", Sellers = m.Sellers, Mod = mod });
                }
            }
            return list.OrderBy(e => e.Mod, StringComparer.OrdinalIgnoreCase).ToList();
        }
        private static readonly Dictionary<int, Vector3> ups = new Dictionary<int, Vector3>();
        internal static Vector3 Up(int prefab) => ups.TryGetValue(prefab, out var u) ? u : prefab >= 60 && prefab <= 78 || prefab >= 374 && prefab <= 376 ? Vector3.forward : Vector3.up;
        internal static Quaternion Pose(int prefab, float yaw) => Quaternion.Euler(0f, yaw, 0f) * Quaternion.FromToRotation(Up(prefab), Vector3.up);
        private static ShipItem Item(int prefab) { var d = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null; return d != null && prefab >= 0 && prefab < d.Length && d[prefab] ? d[prefab].GetComponent<ShipItem>() : null; }
        internal static int Price(int house, Entry e)
        {
            var item = Item(e.Prefab); if (!item) return -1;
            float mult = shopMult.TryGetValue(e.Prefab, out var sm) ? sm : 1f;
            return Math.Max(1, (int)Math.Ceiling(ShopValue(e.Prefab, item.value) * mult * 1.1 * MarketEntry.Fx.State.smooth[Office.Coin(house)] - 1e-9));
        }
        internal static int ShopValue(int prefab, int value)
        {
            if (!Content.ModLoaded("com.kemy.kemyfurniture")) return value;
            if (prefab >= 60 && prefab <= 63) return 950;
            if (prefab >= 64 && prefab <= 69 || prefab == 72 || prefab == 73 || prefab == 440 || prefab == 441) return 650;
            if (prefab >= 74 && prefab <= 78) return 480;
            if (prefab >= 185 && prefab <= 187) return 450;
            return value;
        }
        internal static string Refusal(int house, Entry e)
        {
            if (!Office.Working(house, OfficeUpgrade.Items)) return "Not available";
            if (e == null || !Item(e.Prefab)) return "Not sold here";
            if (Office.Wages(house) > 0) return "Pay the clerk's wages first";
            int price = Price(house, e), coin = Office.Coin(house);
            if (PlayerGold.currency[coin] < price) return "Not enough " + PlayerGold.GetCurrencyName(coin);
            return null;
        }
        internal static ShipItem Buy(int house, Entry e)
        {
            var why = Refusal(house, e); if (why != null) { Notice.Show(why); return null; }
            var island = Office.IslandRoot(house); if (!island || !OfficeSpots.TryGet(house, OfficePart.Drop, out var drop)) { Notice.Show("Not available"); return null; }
            int price = Price(house, e), coin = Office.Coin(house);
            PlayerGold.currency[coin] -= price;
            if (DayLogs.instance) DayLogs.instance.dayLogs[coin].LogTransaction(-price, TransactionCategory.otherItems);
            var at = island.TransformPoint(drop.Position) + Vector3.up;
            float yaw = (island.rotation * drop.Turn).eulerAngles.y;
            var go = UnityEngine.Object.Instantiate(PrefabsDirectory.instance.directory[e.Prefab], at, Pose(e.Prefab, yaw), FloatingOriginManager.instance.transform);
            var item = go.GetComponent<ShipItem>(); item.sold = true; go.GetComponent<SaveablePrefab>().RegisterToSave();
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayGoldSound();
            Plugin.Log.LogInfo("Trade office: " + e.Label + " (prefab " + e.Prefab + ") bought at the " + LoanEntry.Pledges.Name(house) + " for " + price + " " + PlayerGold.GetCurrencyName(coin) + ".");
            return item;
        }
    }

    internal enum OfficePart { Table, Clerk, Paper, Book, Chest, Drop, Sign, CartDude, Cart }
    internal struct OfficePose
    {
        internal OfficePart Part; internal Vector3 Position, Scale; internal Quaternion Turn;
    }
    internal static class OfficeSpots
    {
        private static Dictionary<int, OfficePose[]> poses;
        private static Dictionary<int, OfficePose[]> Poses()
        {
            if (poses != null) return poses;
            var d = new Dictionary<int, OfficePose[]>();
            foreach (var h in Content.Houses())
                d[h.House] = h.Places.Select(p => new OfficePose { Part = (OfficePart)Enum.Parse(typeof(OfficePart), p.Part), Position = new Vector3(p.V[0], p.V[1], p.V[2]),
                    Turn = new Quaternion(p.V[3], p.V[4], p.V[5], p.V[6]), Scale = new Vector3(p.V[7], p.V[8], p.V[9]) }).ToArray();
            return poses = d;
        }
        internal static bool TryGet(int house, OfficePart part, out OfficePose pose)
        {
            pose = default;
            if (!Poses().TryGetValue(house, out var list)) return false;
            foreach (var p in list) if (p.Part == part) { pose = p; return true; }
            return false;
        }
        internal static int TablePrefab(int house) { var row = Content.House(house); return row != null ? row.Table : -1; }
        internal static void Place(Transform t, Transform island, OfficePose pose) => Place(t, island, pose.Position, pose.Turn, pose.Scale);
        internal static void Place(Transform t, Transform island, Vector3 position, Quaternion turn, Vector3 scale)
        {
            t.SetParent(island, false);
            t.localPosition = position; t.localRotation = turn;
            var s = island.lossyScale;
            t.localScale = new Vector3(scale.x / s.x, scale.y / s.y, scale.z / s.z);
        }
    }

    internal static class OfficeSites
    {
        private const float BuildRange = 450f, DropRange = 650f;
        private static readonly Dictionary<int, OfficeSite> sites = new Dictionary<int, OfficeSite>();
        private static float poll;
        internal static OfficeSite Site(int house) => sites.TryGetValue(house, out var s) && s ? s : null;
        internal static void Poll()
        {
            ClerkPlacer.Tick(); ClerkLook.Tick();
            if (World.Ready && !Uninstall.Prepared && (GameState.currentlyLoading || GameState.justStarted)) OfficeWharves.BuildEarly();
            if ((poll -= Time.unscaledDeltaTime) > 0) return; poll = 1;
            if (!World.Ready || Uninstall.Prepared || GameState.currentlyLoading || !GameState.playing && !Startup.BlocksGameplay) { if (!World.Ready || Uninstall.Prepared) Clear(); return; }
            OfficeCarts.Apply();
            var cam = Camera.main; if (!cam) return;
            Office.CheckHouses();
            foreach (int house in Office.Houses)
            {
                var b = Office.HouseBoat(house); if (!b) continue;
                OfficeCarts.CheckScene(house);
                float d = (b.transform.position - cam.transform.position).magnitude;
                var site = Site(house);
                bool wanted = LoanEntry.Pledges.Owned(b);
                if (!wanted || d > DropRange) { if (site) Remove(house); continue; }
                if (!site && d < BuildRange) site = Make(house, b);
                if (site) site.Sync();
            }
            OfficeWharves.Poll();
        }
        private static OfficeSite Make(int house, PurchasableBoat b)
        {
            var go = new GameObject("trade office " + house);
            var site = go.AddComponent<OfficeSite>();
            if (!site.Init(house, b)) { UnityEngine.Object.Destroy(go); return null; }
            sites[house] = site;
            return site;
        }
        private static void Remove(int house) { if (sites.TryGetValue(house, out var s)) { if (s) s.Destroy(); sites.Remove(house); } }
        internal static void Refresh(int house) { var s = Site(house); if (s) s.Sync(); poll = 0; }
        internal static void Clear() { foreach (var h in sites.Keys.ToList()) Remove(h); OfficeWharves.DropBuilt(); OfficeBookEntry.OfficeBookUI.Close(); }
    }

    public sealed class OfficeSite : MonoBehaviour
    {
        internal int house; private PurchasableBoat boat; private Transform island; private Port port;
        private GameObject sign, table, paper, chest; private TextMesh signText, signLabel; private LoanAction signButton;
        private float signTimer;
        internal bool Init(int index, PurchasableBoat b)
        {
            house = index; boat = b;
            port = Office.PortOf(index);
            island = Office.IslandRoot(index);
            if (!island) { Plugin.Log.LogWarning("Trade office: no island found for the " + LoanEntry.Pledges.Name(index)); return false; }
            transform.SetParent(island, false);
            return true;
        }
        internal Transform Island => island;
        internal Port Port => port;
        internal void Destroy()
        {
            if (OfficeBookEntry.OfficeBookUI.IsOpenFor(house)) OfficeBookEntry.OfficeBookUI.Close();
            UnityEngine.Object.Destroy(gameObject);
        }
        internal void Sync()
        {
            bool office = Office.IsOffice(house) && LoanEntry.Pledges.Owned(boat);
            bool offered = !office && LoanEntry.Pledges.Owned(boat) && MarketEntry.Reputations.Level(Office.Region(house)) >= Rules.OfficeLevel;
            if (offered) { if (!sign) MakeSign(); } else if (sign) { UnityEngine.Object.Destroy(sign); sign = null; }
            if (office) { if (!table) MakeTable(); if (!paper) MakePaper(); } else { if (table) UnityEngine.Object.Destroy(table); if (paper) UnityEngine.Object.Destroy(paper); table = paper = null; }
            bool treasury = office && Office.Has(house, OfficeUpgrade.Treasury);
            if (treasury) { if (!chest) MakeChest(); } else if (chest) { UnityEngine.Object.Destroy(chest); chest = null; }
            bool clerk = office && Office.Has(house, OfficeUpgrade.Clerk);
            if (clerk) { if (!clerkRoot) MakeClerk(); } else if (clerkRoot) { UnityEngine.Object.Destroy(clerkRoot); clerkRoot = null; }
            bool cart = office && Office.Has(house, OfficeUpgrade.Cart);
            if (cart) { if (!cartDude) MakeCartDude(); if (cartDude) PauseCartDude(!Office.Working(house, OfficeUpgrade.Cart)); }
            else { if (cartDude) { UnityEngine.Object.Destroy(cartDude); cartDude = null; } cartSearched = false; CartDudePaused = false; pausedParts.Clear(); pausedColliders.Clear(); }
            bool coop = office && Office.Working(house, OfficeUpgrade.Cooperation);
            if (coop) { if (!book) MakeBook(); } else if (book) { UnityEngine.Object.Destroy(book); book = null; }
        }
        private GameObject book;
        internal GameObject Book => book;
        private void MakeBook()
        {
            book = Copy(MissionPart("ui_book")?.gameObject, OfficePart.Book, "trade office book", c =>
            {
                var b = c.GetComponentInChildren<GPButtonPortMissions>(true); if (!b) return false;
                b.gameObject.AddComponent<OfficeBookMark>().house = house;
                return true;
            });
        }
        private GameObject cartDude; private bool cartSearched;
        internal GameObject CartDude => cartDude;
        internal bool CartDudePaused { get; private set; }
        private readonly List<GameObject> pausedParts = new List<GameObject>();
        private readonly List<Collider> pausedColliders = new List<Collider>();
        private void PauseCartDude(bool paused)
        {
            if (!cartDude || CartDudePaused == paused) return;
            if (paused)
            {
                pausedParts.Clear(); pausedColliders.Clear();
                foreach (Transform child in cartDude.transform) if (child.name != "cart" && child.gameObject.activeSelf) { child.gameObject.SetActive(false); pausedParts.Add(child.gameObject); }
                foreach (var c in cartDude.GetComponents<Collider>()) if (c.enabled) { c.enabled = false; pausedColliders.Add(c); }
            }
            else
            {
                foreach (var g in pausedParts) if (g) g.SetActive(true);
                foreach (var c in pausedColliders) if (c) c.enabled = true;
                pausedParts.Clear(); pausedColliders.Clear();
            }
            CartDudePaused = paused;
        }
        private void MakeCartDude()
        {
            if (cartSearched) return;
            var island = port ? port.island : null; var horizon = island ? island.GetComponentInParent<IslandHorizon>() : null;
            if (!horizon || !OfficeSpots.TryGet(house, OfficePart.CartDude, out var pose)) return;
            int carrier = horizon.islandIndex;
            if (!OfficeCarts.Carrier(carrier)) return;
            if (!OfficeCarts.IslandScene(carrier).isLoaded) return;
            cartSearched = true;
            var b = boat ? boat.transform.position : transform.position;
            var source = Resources.FindObjectsOfTypeAll<CargoTransportDude>().Where(d => d && d.gameObject.scene.IsValid() && !d.transform.IsChildOf(transform) && (d.transform.position - b).sqrMagnitude < 250f * 250f)
                .OrderBy(d => (d.transform.position - b).sqrMagnitude).FirstOrDefault();
            if (!source) { Plugin.Log.LogWarning("Trade office: no cart dude found near the " + LoanEntry.Pledges.Name(house) + " to copy; none this visit."); return; }
            cartDude = Copy(source.gameObject, OfficePart.CartDude, "trade office cart dude", c =>
            {
                foreach (var t in c.GetComponentsInChildren<Transform>(true).Where(t => t.name.IndexOf("speech ui", StringComparison.OrdinalIgnoreCase) >= 0).ToList()) if (t) DestroyImmediate(t.gameObject);
                foreach (var m in c.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m && m.GetType().Name == "NPCHitTalker").ToList()) if (m) DestroyImmediate(m.gameObject);
                var dude = c.GetComponent<CargoTransportDude>(); if (!dude) return false;
                dude.carrierIndex = carrier;
                var cartPart = c.transform.Cast<Transform>().FirstOrDefault(t => t.name == "cart");
                if (cartPart && OfficeSpots.TryGet(house, OfficePart.Cart, out var cp)) { cartPart.localPosition = cp.Position; cartPart.localRotation = cp.Turn; }
                if (cartPart && Content.House(house)?.Cart == "on") { cartPart.gameObject.SetActive(true); foreach (var r in cartPart.GetComponentsInChildren<Renderer>(true)) r.enabled = true; }
                c.SetActive(true);
                return true;
            });
            if (cartDude) Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s cart dude copied from " + source.name + " (carrier " + carrier + ").");
        }
        private GameObject clerkRoot;
        internal GameObject Clerk => clerkRoot;
        private void MakeClerk()
        {
            var dude = port ? port.GetDude() : null;
            var model = dude ? dude.GetComponentsInChildren<NPCAnimations>(true).Select(a => a.transform).FirstOrDefault() : null;
            if (!model || !OfficeSpots.TryGet(house, OfficePart.Clerk, out var pose)) return;
            clerkRoot = new GameObject("trade office clerk");
            OfficeSpots.Place(clerkRoot.transform, transform, pose);
            if (ClerkSpot(out var moved, out var turned)) { clerkRoot.transform.localPosition = moved; clerkRoot.transform.localRotation = turned; }
            var hold = new GameObject("trade office hold"); hold.SetActive(false);
            var body = Instantiate(model.gameObject, hold.transform); body.name = model.name;
            foreach (Transform child in body.transform.Cast<Transform>().ToArray())
                if (child.name.IndexOf("speech", StringComparison.OrdinalIgnoreCase) >= 0 || child.GetComponents<MonoBehaviour>().Any(m => m && m.GetType().Name == "NPCHitTalker")) DestroyImmediate(child.gameObject);
            VisibleTraderEntry.TraderOutfits.OwnClothes(body.transform);
            body.transform.SetParent(clerkRoot.transform, false);
            body.transform.localPosition = dude.transform.InverseTransformPoint(model.position);
            body.transform.localRotation = Quaternion.Inverse(dude.transform.rotation) * model.rotation;
            var ws = model.lossyScale; var hs = clerkRoot.transform.lossyScale; body.transform.localScale = new Vector3(ws.x / hs.x, ws.y / hs.y, ws.z / hs.z);
            var guard = clerkRoot.AddComponent<ClerkGuard>(); guard.site = this; guard.model = body.transform;
            guard.kept = new HashSet<Transform>(body.GetComponentsInChildren<Transform>(true));
            UnityEngine.Object.Destroy(hold);
            body.SetActive(true);
            var talk = clerkRoot.AddComponent<ClerkTalk>(); talk.site = this;
            var clickable = new GameObject("clerk button"); clickable.transform.SetParent(clerkRoot.transform, false);
            var hit = clickable.AddComponent<CapsuleCollider>(); hit.isTrigger = true; hit.direction = 1; hit.height = 1.8f; hit.radius = .3f; hit.center = new Vector3(0f, .9f, 0f);
            var hidden = clickable.AddComponent<MeshRenderer>(); hidden.sharedMaterials = new Material[0]; hidden.enabled = false;
            var button = clickable.AddComponent<LoanAction>(); button.action = talk.Clicked; button.lookText = "Clerk";
            var text = new GameObject(ClerkTextName); text.transform.SetParent(clerkRoot.transform, false); text.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            clickable.AddComponent<ClerkTextAt>().at = text.transform;
        }
        internal const string ClerkTextName = "clerk look text";
        internal void RemakeClerk()
        {
            if (clerkRoot) { UnityEngine.Object.Destroy(clerkRoot); clerkRoot = null; }
            if (Office.Has(house, OfficeUpgrade.Clerk)) MakeClerk();
        }
        private const int ClerkPieceMost = 128;
        internal void FitClerkArea()
        {
            var button = clerkRoot ? clerkRoot.transform.Find("clerk button") : null;
            var model = clerkRoot ? clerkRoot.GetComponentInChildren<NPCAnimations>(true) : null;
            var guard = clerkRoot ? clerkRoot.GetComponent<ClerkGuard>() : null;
            var talk = clerkRoot ? clerkRoot.GetComponent<ClerkTalk>() : null;
            if (!button || !model || !guard || !talk) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var verts = new List<Vector3>(); var sub = new List<int>(); var tris = new List<int>(); var baked = new Mesh();
            var holders = new Dictionary<Transform, GameObject>(); var meshes = new List<Mesh>(); int parts = 0, shells = 0, points = 0; bool done = false;
            var lo = Vector3.one * float.MaxValue; var hi = -lo;
            try
            {
                foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (!s.enabled || !s.gameObject.activeInHierarchy || !s.sharedMesh) continue;
                    var bones = (s.bones ?? new Transform[0]).Where(b => b).Distinct().ToArray(); if (bones.Length == 0) continue;
                    baked.Clear(); s.BakeMesh(baked); baked.GetVertices(verts); parts++;
                    var at = new Vector3[verts.Count]; for (int i = 0; i < at.Length; i++) at[i] = s.transform.position + s.transform.rotation * verts[i];
                    tris.Clear(); for (int m = 0; m < baked.subMeshCount; m++) { baked.GetTriangles(sub, m); tris.AddRange(sub); }
                    var pieces = new List<List<int>>(); ClerkPieces(at, tris, Enumerable.Range(0, tris.Count / 3).ToList(), pieces);
                    int k = 0;
                    foreach (var piece in pieces)
                    {
                        var pts = ClerkPiecePoints(at, tris, piece); if (pts.Count < 4) continue;
                        foreach (var p in pts) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                        var centre = Vector3.zero; foreach (var p in pts) centre += p; centre /= pts.Count;
                        var bone = ClerkBone(bones, centre);
                        if (!holders.TryGetValue(bone, out var holder))
                        {
                            holder = new GameObject("clerk button " + bone.name); holder.transform.SetParent(bone, false);
                            var hidden = holder.AddComponent<MeshRenderer>(); hidden.sharedMaterials = new Material[0]; hidden.enabled = false;
                            holders[bone] = holder;
                        }
                        for (int i = 0; i < pts.Count; i++) pts[i] = holder.transform.InverseTransformPoint(pts[i]);
                        var fan = new int[(pts.Count - 2) * 3];
                        for (int i = 0; i < pts.Count - 2; i++) { fan[i * 3] = 0; fan[i * 3 + 1] = i + 1; fan[i * 3 + 2] = i + 2; }
                        var mesh = new Mesh { name = "trade office clerk area " + s.name + " " + (k++) }; mesh.SetVertices(pts); mesh.triangles = fan; meshes.Add(mesh);
                        var shell = holder.AddComponent<MeshCollider>(); shell.convex = true; shell.isTrigger = true; shell.sharedMesh = mesh;
                        if (shell.bounds.size.sqrMagnitude <= 0f) { DestroyImmediate(shell); continue; }
                        shells++; points += pts.Count;
                    }
                }
                foreach (var h in holders.Values.ToList()) if (!h.GetComponent<MeshCollider>()) { holders.Remove(h.transform.parent); DestroyImmediate(h); }
                if (shells == 0) { Plugin.Log.LogWarning("Trade office: the clerk's click area kept as it was: " + parts + " parts drawn, no shell made."); return; }
                var text = clerkRoot.transform.Find(ClerkTextName);
                if (text) text.position = new Vector3((lo.x + hi.x) * .5f, lo.y + (hi.y - lo.y) * .7f, (lo.z + hi.z) * .5f);
                foreach (var h in holders.Values) { var b = h.AddComponent<LoanAction>(); b.action = talk.Clicked; b.lookText = "Clerk"; if (text) h.AddComponent<ClerkTextAt>().at = text; guard.kept?.Add(h.transform); }
                if (guard.holders != null) foreach (var h in guard.holders) if (h) Destroy(h);
                if (guard.area != null) foreach (var m in guard.area) if (m) Destroy(m);
                guard.holders = holders.Values.ToArray(); guard.area = meshes.ToArray(); done = true;
                var capsule = button.GetComponent<CapsuleCollider>(); if (capsule) Destroy(capsule);
                Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s clerk's click area fitted to his model: " + parts + " parts, " + shells + " shells on " + holders.Count + " bones, " + points + " points, " + sw.Elapsed.TotalMilliseconds.ToString("F1") + " ms.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: the clerk's click area kept as it was: " + e.Message); }
            finally
            {
                Destroy(baked);
                if (!done) { foreach (var h in holders.Values) if (h) DestroyImmediate(h); foreach (var m in meshes) if (m) Destroy(m); }
            }
        }
        private static void ClerkPieces(Vector3[] at, List<int> tris, List<int> faces, List<List<int>> into)
        {
            var corners = new HashSet<int>(); foreach (int f in faces) { corners.Add(tris[f * 3]); corners.Add(tris[f * 3 + 1]); corners.Add(tris[f * 3 + 2]); }
            if (corners.Count <= ClerkPieceMost || faces.Count < 2) { into.Add(faces); return; }
            var centres = faces.Select(f => (at[tris[f * 3]] + at[tris[f * 3 + 1]] + at[tris[f * 3 + 2]]) / 3f).ToList();
            var lo = Vector3.one * float.MaxValue; var hi = -lo; foreach (var c in centres) { lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); }
            var ext = hi - lo; int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
            var order = Enumerable.Range(0, faces.Count).OrderBy(i => centres[i][axis]).Select(i => faces[i]).ToList(); int half = order.Count / 2;
            ClerkPieces(at, tris, order.GetRange(0, half), into); ClerkPieces(at, tris, order.GetRange(half, order.Count - half), into);
        }
        private static List<Vector3> ClerkPiecePoints(Vector3[] at, List<int> tris, List<int> faces)
        {
            var cells = new HashSet<Vector3Int>(); var pts = new List<Vector3>(); var normal = Vector3.zero;
            foreach (int f in faces)
            {
                Vector3 a = at[tris[f * 3]], b = at[tris[f * 3 + 1]], c = at[tris[f * 3 + 2]];
                normal += Vector3.Cross(b - a, c - a);
                foreach (var p in new[] { a, b, c }) if (cells.Add(new Vector3Int(Mathf.FloorToInt(p.x * 1000f), Mathf.FloorToInt(p.y * 1000f), Mathf.FloorToInt(p.z * 1000f)))) pts.Add(p);
            }
            var n = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up;
            float min = float.MaxValue, max = float.MinValue; foreach (var p in pts) { float d = Vector3.Dot(p, n); min = Mathf.Min(min, d); max = Mathf.Max(max, d); }
            if (max - min < .01f) { int m = pts.Count; for (int i = 0; i < m; i++) { pts.Add(pts[i] - n * .005f); pts[i] += n * .005f; } }
            return pts;
        }
        private static Transform ClerkBone(Transform[] bones, Vector3 at)
        {
            Transform best = bones[0]; float bestD = float.MaxValue;
            foreach (var b in bones)
            {
                var end = b.position; float near = float.MaxValue;
                foreach (var c in bones) if (c != b && c.parent == b) { float d = (c.position - b.position).sqrMagnitude; if (d < near) { near = d; end = c.position; } }
                var seg = end - b.position; float t = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(at - b.position, seg) / seg.sqrMagnitude) : 0f;
                float dist = (at - (b.position + seg * t)).sqrMagnitude;
                if (dist < bestD) { bestD = dist; best = b; }
            }
            return best;
        }
        internal bool ClerkSpot(out Vector3 position, out Quaternion turn)
        {
            position = Vector3.zero; turn = Quaternion.identity;
            var s = World.State?.office; int i = Office.Slot(house) * Office.ClerkSpotValues;
            if (s?.clerkSpot == null || i < 0 || s.clerkSpot.Length < i + Office.ClerkSpotValues) return false;
            turn = new Quaternion(s.clerkSpot[i + 3], s.clerkSpot[i + 4], s.clerkSpot[i + 5], s.clerkSpot[i + 6]);
            if (turn.x == 0 && turn.y == 0 && turn.z == 0 && turn.w == 0) return false;
            position = new Vector3(s.clerkSpot[i], s.clerkSpot[i + 1], s.clerkSpot[i + 2]);
            return true;
        }
        internal void SaveClerkSpot()
        {
            if (!clerkRoot) return;
            var s = Office.State; Office.Fit(ref s.clerkSpot, Office.SlotCount(s) * Office.ClerkSpotValues);
            int i = Office.Slot(house) * Office.ClerkSpotValues; var p = clerkRoot.transform.localPosition; var q = clerkRoot.transform.localRotation;
            s.clerkSpot[i] = p.x; s.clerkSpot[i + 1] = p.y; s.clerkSpot[i + 2] = p.z; s.clerkSpot[i + 3] = q.x; s.clerkSpot[i + 4] = q.y; s.clerkSpot[i + 5] = q.z; s.clerkSpot[i + 6] = q.w;
        }
        internal void Dress(Transform model)
        {
            var look = World.State?.office?.clerkLook; int li = Office.Slot(house);
            if (look != null && li >= 0 && li < look.Length && look[li] != null && ClerkLook.Apply(model, look[li])) return;
            var s = Office.State; int i = Office.Slot(house);
            if (Rules.ClerkAsDude(s.clerkOutfit[i])) { Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s clerk looks like the port dude."); return; }
            var all = VisibleTraderEntry.TraderOutfits.Outfits; if (all.Count == 0) return;
            int pick = Rules.ClerkPicked(s.clerkOutfit[i]);
            if (pick < 0 || pick >= all.Count)
            {
                var worn = new HashSet<int>(); int keeper = WharfKeeper.Outfit(house); if (keeper >= 0) worn.Add(keeper);
                pick = Rules.PickOutfit(Office.Region(house), all.Select(o => o.Kind).ToList(), worn, UnityEngine.Random.value * .999999); s.clerkOutfit[i] = Rules.ClerkSaved(pick);
            }
            if (pick >= 0 && VisibleTraderEntry.TraderOutfits.DressWhole(model, pick)) Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s clerk wears outfit " + pick + " (" + all[pick].From + ").");
        }
        private GameObject Copy(GameObject source, OfficePart part, string name, Func<GameObject, bool> prepare = null)
        {
            if (!source || !OfficeSpots.TryGet(house, part, out var pose)) return null;
            var hold = new GameObject("trade office hold"); hold.SetActive(false);
            var copy = Instantiate(source, hold.transform); copy.name = name;
            foreach (var o in copy.GetComponentsInChildren<cakeslice.Outline>(true)) DestroyImmediate(o);
            if (prepare != null && !prepare(copy)) { UnityEngine.Object.Destroy(hold); return null; }
            OfficeSpots.Place(copy.transform, transform, pose);
            UnityEngine.Object.Destroy(hold);
            copy.SetActive(true);
            return copy;
        }
        private Transform MissionPart(string name)
        {
            var dude = port ? port.GetDude() : null;
            var ui = dude ? dude.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "mission UI") : null;
            return ui ? ui.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name) : null;
        }
        private void MakeSign()
        {
            var sale = Fields.Get<GameObject>(boat, "purchaseUI"); if (!sale) return;
            bool was = sale.activeSelf; sale.SetActive(false);
            try
            {
                sign = Copy(sale, OfficePart.Sign, "trade office sign", c =>
                {
                    var buy = c.GetComponentInChildren<GPButtonPurchaseBoat>(true); if (!buy) return false;
                    var plate = buy.gameObject; DestroyImmediate(buy);
                    signButton = plate.AddComponent<LoanAction>(); signButton.action = ClickSign; signButton.lookText = "";
                    var texts = c.GetComponentsInChildren<TextMesh>(true);
                    signLabel = texts.FirstOrDefault(t => t.transform.parent == plate.transform.parent);
                    signText = texts.FirstOrDefault(t => t != signLabel);
                    if (signText) { var fit = signText.gameObject.AddComponent<LoanTextFit>(); fit.originalScale = signText.transform.localScale; fit.maxWidth = .40f; }
                    return signText;
                });
            }
            finally { sale.SetActive(was); }
            signTimer = 0; UpdateSign();
        }
        private void ClickSign()
        {
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound();
            Office.Convert(house);
        }
        private void UpdateSign()
        {
            if (!sign || !signText) return;
            int region = Office.Region(house);
            string why = Office.ConvertRefusal(house);
            signText.text = "TRADE OFFICE\n\n" + (why == null || why == "Not enough gold" ? Rules.OfficePrice(boat.price) + " gold" :
                why.StartsWith("Needs ", StringComparison.Ordinal) && why.Contains("reputation") ? "needs " + BookUI.RegionName(region) + " rep. " + Rules.OfficeLevel : why.ToLowerInvariant());
            if (signLabel) signLabel.text = "Convert";
        }
        private void MakeTable()
        {
            var dir = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null; int prefab = OfficeSpots.TablePrefab(house);
            if (dir == null || prefab < 0 || prefab >= dir.Length || !dir[prefab]) return;
            table = Copy(dir[prefab], OfficePart.Table, "trade office table", c => { StripToScenery(c); return true; });
        }
        internal static void StripToScenery(GameObject c)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (var mb in c.GetComponentsInChildren<MonoBehaviour>(true).Reverse()) DestroyImmediate(mb);
                foreach (var j in c.GetComponentsInChildren<Joint>(true)) DestroyImmediate(j);
                foreach (var rb in c.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
                if (c.GetComponentsInChildren<MonoBehaviour>(true).Length == 0) break;
            }
            foreach (var col in c.GetComponentsInChildren<Collider>(true)) { col.isTrigger = false; col.gameObject.layer = 0; }
            foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
        }
        private void MakePaper()
        {
            paper = Copy(MissionPart("mission_details_UI_bg_001")?.gameObject, OfficePart.Paper, "trade office paper", c =>
            {
                foreach (var b in c.GetComponentsInChildren<GPButtonPortMissions>(true))
                {
                    var go = b.gameObject; DestroyImmediate(b);
                    var a = go.AddComponent<LoanAction>(); a.action = () => { if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound(); OfficeBookEntry.OfficeBookUI.Open(house, OfficeBookPage.Office); }; a.lookText = "Trade office";
                }
                return c.GetComponentInChildren<LoanAction>(true);
            });
        }
        private void MakeChest()
        {
            chest = Copy(MissionPart("moneychest")?.gameObject, OfficePart.Chest, "trade office chest", c =>
            {
                var button = c.GetComponentInChildren<CurrencyExchangeUIButton>(true); if (!button) return false;
                button.gameObject.AddComponent<OfficeBox>().house = house;
                foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                return true;
            });
        }
        private void Update()
        {
            if (!sign || (signTimer -= Time.unscaledDeltaTime) > 0) return;
            signTimer = .5f; UpdateSign();
        }
    }
    internal enum WharfPart { Cross, Stem, Ramp, Low, Stair, Cleat, Table, Documents, Keeper, Yard, Edit, Release, Platform, Square, Ladder, Lamp, LampPost, LampRope, Lantern, Walk }
    internal struct WharfPose
    {
        internal WharfPart Part; internal int Index; internal Vector3 Position, Scale; internal Quaternion Turn;
    }
    internal static class WharfSpots
    {
        private static Dictionary<int, WharfPose[]> poses; private static Dictionary<int, Vector3[]> oldCleats;
        internal const string OldCleat = "OldCleat";
        internal static Dictionary<int, WharfPose[]> Poses { get { if (poses == null) Read(); return poses; } }
        internal static Dictionary<int, Vector3[]> OldCleats { get { if (oldCleats == null) Read(); return oldCleats; } }
        private static void Read()
        {
            var p = new Dictionary<int, WharfPose[]>(); var o = new Dictionary<int, Vector3[]>();
            foreach (var h in Content.Houses())
            {
                if (h.Wharf == null) continue;
                p[h.House] = h.WharfPlaces.Where(x => x.Part != OldCleat).Select(x => new WharfPose { Part = (WharfPart)Enum.Parse(typeof(WharfPart), x.Part), Index = x.Index,
                    Position = new Vector3(x.V[0], x.V[1], x.V[2]), Turn = new Quaternion(x.V[3], x.V[4], x.V[5], x.V[6]), Scale = new Vector3(x.V[7], x.V[8], x.V[9]) }).ToArray();
                var old = h.WharfPlaces.Where(x => x.Part == OldCleat).OrderBy(x => x.Index).Select(x => new Vector3(x.V[0], x.V[1], x.V[2])).ToArray();
                if (old.Length > 0) o[h.House] = old;
            }
            oldCleats = o; poses = p;
        }
        internal const float OldCleatReach = .3f, MoorSavedReach = 40f, MoorSavedFor = 30f, SavedReach = 1f, SavedStretch = .5f;
        internal static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        internal static bool SavedAt(int house, Func<Vector3, Vector3> world, Vector3 at)
        {
            bool Near(Vector3 place) => Flat(world(place), at) < SavedReach;
            return Of(house, WharfPart.Cleat).Any(c => Near(c.Position)) || OldCleats.TryGetValue(house, out var old) && old.Any(Near);
        }
        internal static WharfPose[] Of(int house, WharfPart part) => Poses.TryGetValue(house, out var l) ? l.Where(p => p.Part == part).OrderBy(p => p.Index).ToArray() : new WharfPose[0];
        internal static bool TryGet(int house, WharfPart part, out WharfPose pose) { var l = Of(house, part); pose = l.Length > 0 ? l[0] : default; return l.Length > 0; }
        private static WharfRow Row(int house) => Content.House(house)?.Wharf;
        private static string Text(string s) => string.IsNullOrEmpty(s) ? null : s;
        internal static string Kind(int house) => Row(house)?.Kind;
        internal static string PiecePath(int house) => Text(Row(house)?.Piece);
        internal static string PieceMesh(int house) => Text(Row(house)?.Mesh) ?? "dock";
        internal static string CleatName(int house) => Text(Row(house)?.Cleat);
        internal const int TablePrefab = 67;
        internal static string LampPath(int house) => Text(Row(house)?.Lamp);
        internal static string LampPost(int house) => Text(Row(house)?.Post);
        internal static string LampRope(int house) => Text(Row(house)?.Rope);
        private static int oasisHouse = int.MinValue;
        internal static int OasisHouse => oasisHouse != int.MinValue ? oasisHouse : oasisHouse = Content.Houses().FirstOrDefault(h => h.Wharf != null && h.Wharf.Path == "oasis")?.House ?? -1;
        internal const string HaloName = "halo";
        internal const int FirstPathLamp = 8;
        internal const float PathLampOverGround = 3.3005f;
        internal const string StairMesh = "ita_building_3_interior_stairs";
        internal static readonly int[][] Sails = {
            new[] { 4, 0, 1, 3, 9, 7, 8, 6, 10, 12, 11, 2, 15, 16, 14, 13, 59, 60, 61, 70, 71, 72, 75, 76, 77, 80, 81, 82, 78, 79, 73, 62, 63 },
            new[] { 24, 25, 20, 21, 22, 29, 28, 27, 26, 17, 18, 19, 23, 53, 95, 96, 97, 98, 90, 91, 100, 101, 102, 106, 107, 103, 92, 93 },
            new[] { 37, 36, 30, 5, 39, 38, 34, 31, 40, 41, 42, 43, 33, 44, 45, 32, 48, 49, 50, 51, 52, 47, 46, 119, 120, 110, 111, 121, 114, 115, 117, 118, 116, 113 } };
        internal static readonly int[][] Colours = { new[] { 12, 13, 14, 15, 16, 17 }, new[] { 0, 1, 2, 3, 4, 5 }, new[] { 6, 7, 8, 9, 10, 11 } };
        internal static readonly Vector3 YardArea = new Vector3(11f, 27.5f, 44.5f);
        internal const float ReleaseOverSea = .2f;
        internal static readonly Vector3 PaperBox = new Vector3(1.187f, .861f, .102f), PaperCentre = new Vector3(-.311f, -.156f, .033f);
        internal static readonly Vector3 DockBox = new Vector3(6.239688f, 12.448506f, 2.8511288f), DockBoxCentre = new Vector3(-.0023959875f, .26352006f, -1.5380343f);
        internal static readonly Vector3[] DockPoles = { new Vector3(-2.64f, -5.77f, -.36f), new Vector3(-2.64f, 6.23f, -.36f) };
        internal const int DockLayer = 14;
        internal const string DockResource = "EconomyOverhaul.Data.wharf_dock.obj", DockMaterial = "buildings_A_paint";
        internal const string WallPath = "island cave church town/Cube.022", WallMesh = "Cube.022", WallResource = "EconomyOverhaul.Data.grotto_wall.obj";
        internal const int WallVertices = 1956;
        internal static readonly Vector3 WallBoundsCentre = new Vector3(-85.10155f, 12.12055f, -1127.5871f), WallBoundsSize = new Vector3(146.2853f, 32.0897f, 117.3944f);
        internal static readonly Vector2 WallRunStart = new Vector2(-31.2218075f, -1079.6023f), WallRunAxis = new Vector2(.49103f, -.87114f);
        internal const float WallGapFrom = 14.5f, WallGapTo = 17.6f, WallThick = .697f;
        internal const string PlatformResource = "EconomyOverhaul.Data.grotto_platform.obj";
        internal static bool WallMatches(string name, int vertices, Vector3 centre, Vector3 size) =>
            name == WallMesh && vertices == WallVertices && (centre - WallBoundsCentre).magnitude < .01f && (size - WallBoundsSize).magnitude < .01f;
        internal const string SceneryRoot = "scenery", FencePath = "fence stone (7)", CombinedPath = "_mesh combiner ( buildings_A_paint/New Game Object";
        internal const string CombinedResource = "EconomyOverhaul.Data.grotto_scenery_a.obj";
        internal static readonly Vector3 FenceAt = new Vector3(-25.060059f, 3f, -1097.2305f);
        internal const int CombinedVertices = 1404;
        internal static readonly Vector3 CombinedBoundsCentre = new Vector3(-74.93225f, 2.18845f, -1079.381f), CombinedBoundsSize = new Vector3(104.1121f, 4.2915f, 95.1418f);
        internal const string LadderMesh = "ladder", LadderMaterial = "wood4";
        internal const float LadderInward = .45f;
        internal static readonly Vector2 LadderBox = new Vector2(1.2f, .4f);
        internal static bool FenceMatches(Vector3 local, int vertices, Vector3 centre, Vector3 size) =>
            (local - FenceAt).magnitude < .05f && vertices == CombinedVertices && (centre - CombinedBoundsCentre).magnitude < .01f && (size - CombinedBoundsSize).magnitude < .01f;
        internal const float AreaBelow = .6f, AreaAbove = 3f, OriginOver = .3f;
        internal const float KeeperMarkerHalf = .9f;
        internal const string KeeperNight = "trade office wharf keeper night switch";
    }

    internal static class OfficeWharves
    {
        internal const string CleatName = "trade office wharf cleat";
        internal sealed class Wharf
        {
            internal int House; internal Transform Island; internal GameObject[] Cleats; internal float RetryAt, YardRetryAt;
            internal GameObject Built;
            internal BoxCollider[] Areas; internal Vector3[] Origins;
            internal GameObject YardRoot, Documents, Keeper; internal Shipyard Yard;
            internal MeshFilter WallFilter; internal MeshCollider WallCollider; internal Mesh WallGame;
            internal BoxCollider FenceCollider; internal MeshFilter CombinedFilter; internal Mesh CombinedGame;
            internal List<GameObject> Lamps; internal IslandStreetlightsManager LampManager;
            internal float BuiltAt;
            internal int YardVersion;
        }
        internal static readonly Dictionary<int, Wharf> wharves = new Dictionary<int, Wharf>();
        private static readonly HashSet<string> warned = new HashSet<string>();
        internal static void Warn(int house, string what) { if (warned.Add(house + what)) Plugin.Log.LogWarning("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s wharf: " + what); }
        internal static bool Standing(int house) => Rules.WharfHouse(house) && Office.Live(house) && Office.Has(house, OfficeUpgrade.Wharf);
        internal static IEnumerable<int> StandingPorts()
        {
            foreach (int house in Office.Houses)
            {
                if (!Standing(house)) continue;
                var p = Office.PortOf(house); if (p) yield return p.portIndex;
            }
        }
        internal static bool IsYard(Shipyard yard) => yard && (WharfYard.releasing.Contains(yard) || wharves.Values.Any(w => w.Yard == yard));
        internal static GameObject Documents(int house) => wharves.TryGetValue(house, out var w) && w.Documents ? w.Documents : null;
        internal static void Poll()
        {
            foreach (int house in Office.Houses)
            {
                if (!Rules.WharfHouse(house) || !Office.HouseBoat(house)) continue;
                wharves.TryGetValue(house, out var w);
                if (!Standing(house))
                {
                    if (w != null) RemoveSafe(w);
                    if (house == OasisPath.House) try { OasisPath.PutBack(); } catch (Exception e) { Warn(house, "its path not put back: " + e); }
                    continue;
                }
                if (w == null) wharves[house] = w = new Wharf { House = house };
                if (!w.Island) w.Island = Office.IslandRoot(house);
                if (!w.Island) continue;
                try
                {
                    if (w.Cleats == null || w.Cleats.Any(c => !c)) WharfMooring.MakeCleats(w);
                    bool loaded = SceneLoaded(house);
                    if (loaded && !w.Built) WharfBuild.Build(w);
                    else if (!loaded && w.Built) WharfBuild.DropBuilt(w);
                    if (w.Built && Time.unscaledTime < w.BuiltAt + WharfSpots.MoorSavedFor) WharfMooring.MoorSaved(w);
                    bool yard = w.Built && Office.Working(house, OfficeUpgrade.Wharf);
                    if (yard && !w.YardRoot) WharfYard.MakeYard(w);
                    else if (!yard && w.YardRoot && !InUse(w)) WharfYard.DropYard(w);
                    else if (yard && w.YardRoot && WharfYard.Stale(w) && !InUse(w) && !WharfYard.Moving(w)) WharfYard.Renew(w);
                    if (house == OasisPath.House && w.Built) OasisPath.Tick(w.Island);
                }
                catch (Exception e) { Warn(house, "an error; the step is tried again (the yard 30 s later, anything else the next second): " + e); }
            }
        }
        internal static void RemoveAll()
        {
            foreach (var w in wharves.Values.ToList()) RemoveSafe(w);
            try { OasisPath.PutBack(); } catch (Exception e) { Plugin.Log.LogWarning("Trade office: Oasis's path not put back: " + e); }
        }
        private static void RemoveSafe(Wharf w)
        {
            try { Remove(w); }
            catch (Exception e)
            {
                try { WharfYard.DropYard(w); } catch { } try { WharfBuild.RestoreWall(w); } catch { } try { WharfBuild.RestoreFence(w); } catch { } try { WharfLamps.DropLamps(w); } catch { }
                if (w.Built) Object.Destroy(w.Built);
                if (w.Cleats != null) foreach (var c in w.Cleats) if (c) { try { WharfMooring.Switched(w, c, false); } catch { } Object.Destroy(c); }
                wharves.Remove(w.House);
                Plugin.Log.LogWarning("Trade office: the " + LoanEntry.Pledges.Name(w.House) + "'s wharf not wholly removed: " + e);
            }
        }
        internal static void DropBuilt() { foreach (var w in wharves.Values) try { WharfBuild.DropBuilt(w); } catch (Exception e) { Warn(w.House, "its built parts not wholly dropped: " + e); } }
        internal static void BuildEarly()
        {
            foreach (int house in Office.Houses)
            {
                if (!Rules.WharfHouse(house) || wharves.TryGetValue(house, out var w) && w.Built || !Standing(house) || !SceneLoaded(house) || !Office.HouseBoat(house)) continue;
                if (w == null) wharves[house] = w = new Wharf { House = house };
                if (!w.Island) w.Island = Office.IslandRoot(house);
                if (!w.Island) continue;
                try { if (w.Cleats == null || w.Cleats.Any(c => !c)) WharfMooring.MakeCleats(w); WharfBuild.Build(w); }
                catch (Exception e) { Warn(house, "not built at the load (tried again): " + e); }
            }
        }
        internal static int SceneIndex(int house) => OfficeCarts.IslandOf(house);
        private static bool SceneLoaded(int house) => OfficeCarts.IslandScene(SceneIndex(house)).isLoaded;
        internal static bool InUse(Wharf w) => w.Yard && GameState.currentShipyard == w.Yard;
        private static void Remove(Wharf w)
        {
            if (w.House == OasisPath.House) try { OasisPath.PutBack(); } catch (Exception e) { Warn(w.House, "its path not put back: " + e); }
            WharfYard.DropYard(w);
            WharfMooring.LetGo(w);
            WharfBuild.DropBuilt(w);
            if (w.Cleats != null) foreach (var c in w.Cleats) if (c) { WharfMooring.Switched(w, c, false); Object.Destroy(c); }
            wharves.Remove(w.House);
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(w.House) + "'s wharf removed.");
        }
    }
    internal static class WharfBuild
    {
        internal static void Build(OfficeWharves.Wharf w)
        {
            if (Time.unscaledTime < w.RetryAt) return;
            int house = w.House; var root = new GameObject("trade office wharf " + house); root.transform.SetParent(w.Island, false);
            try
            {
                var groups = new List<List<GameObject>>(); var extra = new List<GameObject>(); int pieces = 0;
                if (WharfSpots.Kind(house) == "grotto")
                {
                    groups.Add(WharfSpots.Of(house, WharfPart.Low).Select(p => MakeDock(root.transform, p, "trade office wharf low " + p.Index)).ToList());
                    var stair = Stair(house);
                    if (stair && WharfSpots.TryGet(house, WharfPart.Stair, out var sp)) Copy(stair, root.transform, sp, "trade office wharf stair");
                    else OfficeWharves.Warn(house, "the cave's stair not found in its scene; the low pier stands without it, the quay wall whole");
                    if (stair)
                    {
                        try { CutWall(w); } catch (Exception e) { RestoreWall(w); OfficeWharves.Warn(house, "the quay wall not cut: " + e.Message); }
                        try { TakeFence(w); } catch (Exception e) { RestoreFence(w); OfficeWharves.Warn(house, "the warm wall behind the gap not taken away: " + e.Message); }
                        try { MakePlatform(root.transform, house); } catch (Exception e) { OfficeWharves.Warn(house, "no platform at the stair's top: " + e.Message); }
                    }
                }
                else
                {
                    var src = Source(w);
                    if (!src) throw new InvalidOperationException("the island's dock piece " + WharfSpots.PiecePath(house) + " not found");
                    foreach (var part in new[] { WharfPart.Cross, WharfPart.Stem })
                        groups.Add(WharfSpots.Of(house, part).Select(p => Copy(src, root.transform, p, "trade office wharf " + part.ToString().ToLowerInvariant() + " " + p.Index)).ToList());
                    foreach (var p in WharfSpots.Of(house, WharfPart.Ramp)) extra.Add(Copy(src, root.transform, p, "trade office wharf ramp"));
                    foreach (var p in WharfSpots.Of(house, WharfPart.Walk)) extra.Add(Copy(src, root.transform, p, "trade office wharf walk " + p.Index));
                }
                DropDoubled(w, groups.SelectMany(g => g).Concat(extra));
                pieces = groups.Sum(g => g.Count);
                MakeTable(w, root.transform);
                try { MakeLadders(w, root.transform); } catch (Exception e) { OfficeWharves.Warn(house, "no ladder: " + e.Message); }
                try { WharfLamps.MakeLamps(w); } catch (Exception e) { WharfLamps.DropLamps(w); OfficeWharves.Warn(house, "no lamps: " + e.Message); }
                WharfGoods.MakeAreas(w, root.transform, groups);
                w.Built = root; w.BuiltAt = Time.unscaledTime;
                Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s wharf built: " + pieces + " deck pieces, " + w.Areas.Length + " cargo areas (" + w.Areas.Sum(a => a.size.x * a.size.z).ToString("F0") + " m²), " +
                    (w.Lamps != null ? w.Lamps.Count : 0) + " lamp parts" + (WharfSpots.Of(house, WharfPart.Walk).Length > 0 ? ", the boardwalk" : "") + ".");
            }
            catch (Exception e)
            {
                Object.Destroy(root); w.Areas = null; w.Origins = null; w.RetryAt = Time.unscaledTime + 30f;
                try { RestoreWall(w); } catch { } try { RestoreFence(w); } catch { } try { WharfLamps.DropLamps(w); } catch { }
                OfficeWharves.Warn(house, "not built: " + e.Message);
            }
        }
        internal static void DropBuilt(OfficeWharves.Wharf w)
        {
            WharfYard.DropYard(w);
            RestoreWall(w);
            RestoreFence(w);
            WharfLamps.DropLamps(w);
            if (w.Built) Object.Destroy(w.Built);
            w.Built = null; w.Areas = null; w.Origins = null;
        }
        private static Mesh wallCut;
        private static void CutWall(OfficeWharves.Wharf w)
        {
            var t = w.Island.Find(WharfSpots.WallPath); var mf = t ? t.GetComponent<MeshFilter>() : null; var mc = t ? t.GetComponent<MeshCollider>() : null;
            var game = mf ? mf.sharedMesh : null;
            if (!game || !mc || mc.sharedMesh != game || !WharfSpots.WallMatches(game.name, game.vertexCount, game.bounds.center, game.bounds.size))
            {
                OfficeWharves.Warn(w.House, "the quay wall (" + WharfSpots.WallPath + ") isn't the game's as the wharf knows it" + (game ? " (" + game.name + ", " + game.vertexCount + " vertices)" : "") + "; it stays whole and the stair ends at it");
                return;
            }
            if (!wallCut)
            {
                wallCut = WoodEntry.ObjMesh.Load(WharfSpots.WallResource, "trade office wharf quay wall");
                wallCut.RecalculateTangents(); wallCut.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            w.WallFilter = mf; w.WallCollider = mc; w.WallGame = game;
            mf.sharedMesh = wallCut; mc.sharedMesh = wallCut;
        }
        internal static void RestoreWall(OfficeWharves.Wharf w)
        {
            if (w.WallGame)
            {
                if (w.WallFilter && w.WallFilter.sharedMesh == wallCut) w.WallFilter.sharedMesh = w.WallGame;
                if (w.WallCollider && w.WallCollider.sharedMesh == wallCut) w.WallCollider.sharedMesh = w.WallGame;
            }
            w.WallFilter = null; w.WallCollider = null; w.WallGame = null;
        }
        private static Mesh combinedCut;
        private static void TakeFence(OfficeWharves.Wharf w)
        {
            var sc = OfficeCarts.IslandScene(OfficeWharves.SceneIndex(w.House)); if (!sc.isLoaded) return;
            var scenery = sc.GetRootGameObjects().FirstOrDefault(g => g.name == WharfSpots.SceneryRoot);
            var fence = scenery ? scenery.transform.Find(WharfSpots.FencePath) : null; var col = fence ? fence.GetComponent<BoxCollider>() : null;
            var combined = scenery ? scenery.transform.Find(WharfSpots.CombinedPath) : null; var mf = combined ? combined.GetComponent<MeshFilter>() : null;
            var game = mf ? mf.sharedMesh : null;
            var local = fence && w.Island ? w.Island.InverseTransformPoint(fence.position + WharfLamps.SceneryLag(scenery.transform)) : Vector3.zero;
            if (!col || !game || !WharfSpots.FenceMatches(local, game.vertexCount, game.bounds.center, game.bounds.size))
            {
                OfficeWharves.Warn(w.House, "the warm wall behind the gap (" + WharfSpots.SceneryRoot + "/" + WharfSpots.FencePath + ") or its drawing isn't the game's as the wharf knows it" + (game ? " (" + game.vertexCount + " vertices)" : "") + "; it stays");
                return;
            }
            if (!combinedCut)
            {
                combinedCut = WoodEntry.ObjMesh.Load(WharfSpots.CombinedResource, "trade office wharf grotto scenery");
                combinedCut.RecalculateTangents(); combinedCut.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            w.FenceCollider = col; w.CombinedFilter = mf; w.CombinedGame = game;
            col.enabled = false; mf.sharedMesh = combinedCut;
        }
        internal static void RestoreFence(OfficeWharves.Wharf w)
        {
            if (w.FenceCollider) w.FenceCollider.enabled = true;
            if (w.CombinedGame && w.CombinedFilter && w.CombinedFilter.sharedMesh == combinedCut) w.CombinedFilter.sharedMesh = w.CombinedGame;
            w.FenceCollider = null; w.CombinedFilter = null; w.CombinedGame = null;
        }
        private static void DropDoubled(OfficeWharves.Wharf w, IEnumerable<GameObject> pieces)
        {
            var parts = new List<MeshFilter>();
            foreach (var p in pieces) if (p) parts.AddRange(p.GetComponentsInChildren<MeshFilter>(true).Where(f => f && f.transform != p.transform && f.sharedMesh && f.GetComponent<Renderer>()));
            var drop = Rules.Doubled(parts.Select(f => f.sharedMesh.GetInstanceID()).ToList(), parts.Select(f => f.transform.position).ToList(),
                parts.Select(f => f.transform.rotation).ToList(), parts.Select(f => f.transform.lossyScale).ToList());
            foreach (int i in drop) { var g = parts[i].gameObject; g.SetActive(false); Object.Destroy(g); }
            if (drop.Count > 0) Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(w.House) + "'s wharf: " + drop.Count + " doubled part" + (drop.Count == 1 ? "" : "s") + " of its pier pieces left out (" +
                string.Join(", ", drop.Select(i => parts[i].name).Distinct().ToArray()) + "; one kept in each place).");
        }
        private static GameObject Copy(GameObject src, Transform parent, WharfPose pose, string name)
        {
            var hold = new GameObject("trade office hold"); hold.SetActive(false);
            var c = Object.Instantiate(src, hold.transform); c.name = name;
            foreach (var o in c.GetComponentsInChildren<cakeslice.Outline>(true)) Object.DestroyImmediate(o);
            foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            c.SetActive(true);
            OfficeSpots.Place(c.transform, parent, pose.Position, pose.Turn, pose.Scale);
            Object.Destroy(hold);
            return c;
        }
        internal static Transform FindInScene(int scene, string path)
        {
            var sc = OfficeCarts.IslandScene(scene); if (!sc.isLoaded || path == null) return null;
            var parts = path.Split('/');
            foreach (var root in sc.GetRootGameObjects())
            {
                if (root.name != parts[0]) continue;
                var t = root.transform; for (int i = 1; i < parts.Length && t; i++) t = t.Find(parts[i]);
                if (t) return t;
            }
            return null;
        }
        private static GameObject Source(OfficeWharves.Wharf w)
        {
            int scene = OfficeWharves.SceneIndex(w.House);
            var named = FindInScene(scene, WharfSpots.PiecePath(w.House)); if (named) return named.gameObject;
            var sc = OfficeCarts.IslandScene(scene); if (!sc.isLoaded) return null;
            var near = WharfSpots.TryGet(w.House, WharfPart.Cross, out var cp) ? w.Island.TransformPoint(cp.Position) : w.Island.position;
            string mesh = WharfSpots.PieceMesh(w.House);
            var f = sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true))
                .Where(m => m && m.sharedMesh && m.sharedMesh.name == mesh && m.name.StartsWith(mesh, StringComparison.Ordinal) && Mathf.Abs(m.transform.forward.y) > .995f)
                .OrderBy(m => (m.transform.position - near).sqrMagnitude).FirstOrDefault();
            if (f) OfficeWharves.Warn(w.House, WharfSpots.PiecePath(w.House) + " not found; " + f.name + " copied instead");
            return f ? f.gameObject : null;
        }
        private static GameObject Stair(int house)
        {
            var sc = OfficeCarts.IslandScene(OfficeWharves.SceneIndex(house)); if (!sc.isLoaded) return null;
            var f = sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)).Where(m => m && m.sharedMesh && m.sharedMesh.name == WharfSpots.StairMesh)
                .OrderBy(m => Mathf.Abs(m.transform.lossyScale.y - m.transform.lossyScale.x)).FirstOrDefault();
            return f ? f.gameObject : null;
        }
        private static Mesh[] dockMeshes; private static Material dockPaint;
        private static GameObject MakeDock(Transform parent, WharfPose pose, string name)
        {
            if (dockMeshes == null || dockMeshes.Any(m => !m))
            {
                var l = WoodEntry.ObjMesh.LoadAll(WharfSpots.DockResource, "trade office wharf dock");
                if (l.Count != 2) throw new InvalidOperationException("the embedded dock holds " + l.Count + " meshes, not 2");
                foreach (var m in l) { m.RecalculateTangents(); m.hideFlags = HideFlags.DontUnloadUnusedAsset; }
                dockMeshes = l.ToArray();
            }
            var paint = DockPaint();
            var hold = new GameObject("trade office hold"); hold.SetActive(false);
            var go = new GameObject(name) { layer = WharfSpots.DockLayer }; go.transform.SetParent(hold.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = dockMeshes[0]; go.AddComponent<MeshRenderer>().sharedMaterial = paint;
            var box = go.AddComponent<BoxCollider>(); box.size = WharfSpots.DockBox; box.center = WharfSpots.DockBoxCentre;
            go.AddComponent<DockPushCol>();
            foreach (var at in WharfSpots.DockPoles)
            {
                var poles = new GameObject("dock_poles") { layer = WharfSpots.DockLayer }; poles.transform.SetParent(go.transform, false); poles.transform.localPosition = at;
                poles.AddComponent<MeshFilter>().sharedMesh = dockMeshes[1]; poles.AddComponent<MeshRenderer>().sharedMaterial = paint;
                poles.AddComponent<MeshCollider>().sharedMesh = dockMeshes[1];
            }
            OfficeSpots.Place(go.transform, parent, pose.Position, pose.Turn, pose.Scale);
            Object.Destroy(hold);
            return go;
        }
        private static Material DockPaint()
        {
#pragma warning disable SW014
            if (!dockPaint) dockPaint = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m && m.name == WharfSpots.DockMaterial);
#pragma warning restore SW014
            if (!dockPaint) throw new InvalidOperationException("the game's " + WharfSpots.DockMaterial + " material isn't loaded");
            return dockPaint;
        }
        private static Mesh ladderMesh; private static Material[] ladderMats;
        private static bool LadderSource()
        {
            if (ladderMesh && ladderMats != null && ladderMats.Length > 0 && ladderMats.All(m => m)) return true;
            var src = Resources.FindObjectsOfTypeAll<BoatLadder>().Select(l => l ? l.GetComponent<MeshFilter>() : null).FirstOrDefault(f => f && f.gameObject.scene.IsValid() && f.sharedMesh &&
                f.sharedMesh.name == WharfSpots.LadderMesh && f.GetComponent<MeshRenderer>() && f.GetComponent<MeshRenderer>().sharedMaterials.Any(m => m && m.name.StartsWith(WharfSpots.LadderMaterial, StringComparison.Ordinal)));
            if (!src) return false;
            ladderMesh = src.sharedMesh; ladderMats = src.GetComponent<MeshRenderer>().sharedMaterials; return true;
        }
        private static void MakeLadders(OfficeWharves.Wharf w, Transform root)
        {
            var rows = WharfSpots.Of(w.House, WharfPart.Ladder); if (rows.Length == 0) return;
            if (!LadderSource()) { OfficeWharves.Warn(w.House, "no game ladder (" + WharfSpots.LadderMesh + " in " + WharfSpots.LadderMaterial + ") loaded to copy; the pier stands without its ladder"); return; }
            var made = new List<GameObject>(); GameObject upper = null;
            foreach (var p in rows)
            {
                var go = new GameObject("trade office wharf ladder " + p.Index);
                OfficeSpots.Place(go.transform, root, p.Position, p.Turn, p.Scale);
                go.AddComponent<MeshFilter>().sharedMesh = ladderMesh; go.AddComponent<MeshRenderer>().sharedMaterials = ladderMats;
                made.Add(go); if (p.Index == 0) upper = go;
            }
            if (!upper) return;
            var lower = new List<cakeslice.Outline>();
            foreach (var g in made)
            {
                if (g == upper) continue;
                g.SetActive(false);
                var o = g.AddComponent<cakeslice.Outline>(); o.color = 2; o.enabled = false;
                g.SetActive(true);
                lower.Add(o);
            }
            var t = upper.transform; var b = ladderMesh.bounds; var sc = t.lossyScale;
            int k = 0; float best = -1f;
            for (int i = 0; i < 3; i++) { float d = Mathf.Abs(Vector3.Dot(t.TransformDirection(i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward), Vector3.up)); if (d > best) { best = d; k = i; } }
            int thin = Enumerable.Range(0, 3).Where(i => i != k).OrderBy(i => b.size[i]).First(), wide = 3 - k - thin;
            var box = new Bounds(b.center, b.size);
            foreach (var g in made) if (g != upper) box.Encapsulate(new Bounds(t.InverseTransformPoint(g.transform.TransformPoint(b.center)), b.size));
            var size = box.size; size[wide] = WharfSpots.LadderBox.x / Mathf.Abs(sc[wide]); size[thin] = WharfSpots.LadderBox.y / Mathf.Abs(sc[thin]);
            var col = upper.AddComponent<BoxCollider>(); col.isTrigger = true; col.center = box.center; col.size = size;
            var axis = thin == 0 ? Vector3.right : thin == 1 ? Vector3.up : Vector3.forward;
            var inward = t.TransformDirection(axis) * -Mathf.Sign(b.center[thin] == 0f ? 1f : b.center[thin]); inward.y = 0f;
            var mark = upper.AddComponent<WharfLadder>(); mark.inward = inward.sqrMagnitude > 1e-6f ? inward.normalized : Vector3.zero; mark.lower = lower.ToArray();
            upper.AddComponent<BoatLadder>();
        }
        private static Mesh platformMesh;
        private static void MakePlatform(Transform parent, int house)
        {
            if (!WharfSpots.TryGet(house, WharfPart.Platform, out var pose)) return;
            if (!platformMesh)
            {
                platformMesh = WoodEntry.ObjMesh.Load(WharfSpots.PlatformResource, "trade office wharf platform");
                platformMesh.RecalculateTangents(); platformMesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            var paint = DockPaint();
            var go = new GameObject("trade office wharf platform") { layer = WharfSpots.DockLayer };
            go.AddComponent<MeshFilter>().sharedMesh = platformMesh; go.AddComponent<MeshRenderer>().sharedMaterial = paint;
            go.AddComponent<MeshCollider>().sharedMesh = platformMesh;
            OfficeSpots.Place(go.transform, parent, pose.Position, pose.Turn, pose.Scale);
        }
        private static void MakeTable(OfficeWharves.Wharf w, Transform root)
        {
            var dir = PrefabsDirectory.instance ? PrefabsDirectory.instance.directory : null; int prefab = WharfSpots.TablePrefab;
            if (dir == null || prefab >= dir.Length || !dir[prefab] || !WharfSpots.TryGet(w.House, WharfPart.Table, out var tp)) { OfficeWharves.Warn(w.House, "no table"); return; }
            var hold = new GameObject("trade office hold"); hold.SetActive(false);
            var t = Object.Instantiate(dir[prefab], hold.transform); t.name = "trade office wharf table";
            OfficeSite.StripToScenery(t);
            OfficeSpots.Place(t.transform, root, tp.Position, tp.Turn, tp.Scale);
            Object.Destroy(hold);
        }
    }
    internal static class WharfLamps
    {
        internal static void MakeLamps(OfficeWharves.Wharf w)
        {
            DropLamps(w);
            int scene = OfficeWharves.SceneIndex(w.House); var made = new List<GameObject>(); w.Lamps = made;
            if (WharfSpots.LampPost(w.House) != null)
            {
                var post = WharfBuild.FindInScene(scene, WharfSpots.LampPost(w.House)); var rope = WharfBuild.FindInScene(scene, WharfSpots.LampRope(w.House));
                if (!post || !rope) { OfficeWharves.Warn(w.House, "the island's rope post or rope not found in its scene; no lamps"); return; }
                var woke = Woken(w, rope.root);
                var srcLamp = rope.GetComponentsInChildren<IslandStreetlight>(true).Select(x => x.transform).FirstOrDefault(); var srcHalo = rope.Find(WharfSpots.HaloName);
                var haloOff = srcLamp && srcHalo ? Quaternion.Inverse(srcLamp.rotation) * (srcHalo.position - srcLamp.position) : Vector3.zero;
                var posts = WharfSpots.Of(w.House, WharfPart.LampPost); var ropes = WharfSpots.Of(w.House, WharfPart.LampRope);
                foreach (var lr in WharfSpots.Of(w.House, WharfPart.Lantern))
                {
                    foreach (var pp in posts.Where(p => p.Index / 10 == lr.Index)) made.Add(LampCopy(w, post, pp, "trade office wharf lamp post " + pp.Index, woke));
                    foreach (var rp in ropes.Where(p => p.Index == lr.Index))
                    {
                        var c = LampCopy(w, rope, rp, "trade office wharf lamp rope " + rp.Index, woke); made.Add(c);
                        var lamp = c.GetComponentsInChildren<IslandStreetlight>(true).Select(x => x.transform).FirstOrDefault(); var halo = c.transform.Find(WharfSpots.HaloName);
                        if (!lamp) continue;
                        lamp.SetPositionAndRotation(w.Island.TransformPoint(lr.Position) - SceneryLag(rope.root), w.Island.rotation * lr.Turn);
                        var ls = lamp.lossyScale; lamp.localScale = Vector3.Scale(lamp.localScale, new Vector3(lr.Scale.x / ls.x, lr.Scale.y / ls.y, lr.Scale.z / ls.z));
                        if (halo && srcHalo) halo.position = lamp.position + lamp.rotation * haloOff;
                    }
                }
            }
            else
            {
                var src = WharfBuild.FindInScene(scene, WharfSpots.LampPath(w.House));
                if (!src) { OfficeWharves.Warn(w.House, "the island's lamp (" + WharfSpots.LampPath(w.House) + ") not found in its scene; no lamps"); return; }
                var woke = Woken(w, src.root);
                foreach (var p in WharfSpots.Of(w.House, WharfPart.Lamp))
                {
                    var at = p;
                    if (IsPathLamp(w.House, p))
                    {
                        if (!PathLampShown(w.Island, p)) continue;
                        at.Position = w.Island.InverseTransformPoint(PathLampPlace(w.Island, p));
                    }
                    made.Add(LampCopy(w, src, at, "trade office wharf lamp " + p.Index, woke));
                }
            }
        }
        internal static bool IsPathLamp(int house, WharfPose p) => house == OasisPath.House && p.Part == WharfPart.Lamp && p.Index >= WharfSpots.FirstPathLamp;
        internal static bool PathLampShown(Transform island, WharfPose p)
        {
            if (!island) return true;
            bool fromJ; var now = OasisPath.Now;
            if (now != null) fromJ = now.FromJ; else OasisPath.OhfState(out _, out fromJ);
            if (!fromJ) return true;
            var at = island.TransformPoint(p.Position);
            return Rules.PathAlong(OasisPath.Line(island, false), at.x, at.z) >= Rules.OasisPathJ;
        }
        internal static Vector3 PathLampPlace(Transform island, WharfPose p)
        {
            var at = island.TransformPoint(p.Position); float top = float.NegativeInfinity;
            foreach (var t in island.GetComponentsInChildren<Terrain>(true))
            {
                if (!t || !t.terrainData) continue;
                var o = t.GetPosition(); var s = t.terrainData.size;
                if (at.x < o.x || at.x > o.x + s.x || at.z < o.z || at.z > o.z + s.z) continue;
                top = Math.Max(top, o.y + t.SampleHeight(at));
            }
            return float.IsNegativeInfinity(top) ? at : new Vector3(at.x, top + WharfSpots.PathLampOverGround, at.z);
        }
        private static List<IslandStreetlight> Woken(OfficeWharves.Wharf w, Transform root)
        {
            var mgr = root.GetComponentInChildren<IslandStreetlightsManager>(true);
            if (!mgr) throw new InvalidOperationException("no lamp manager under " + root.name);
            w.LampManager = mgr;
            return root.GetComponentsInChildren<IslandStreetlight>(false).Where(x => x && Fields.Get<Material>(x, "onMat")).ToList();
        }
        private static GameObject LampCopy(OfficeWharves.Wharf w, Transform src, WharfPose pose, string name, List<IslandStreetlight> woke)
        {
            var hold = new GameObject("trade office hold"); hold.SetActive(false);
            try
            {
                var c = Object.Instantiate(src.gameObject, hold.transform); c.name = name;
                foreach (var o in c.GetComponentsInChildren<cakeslice.Outline>(true)) Object.DestroyImmediate(o);
                foreach (var r in c.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                foreach (var sl in c.GetComponentsInChildren<IslandStreetlight>(true))
                {
                    sl.gameObject.SetActive(true);
                    var mf = sl.GetComponent<MeshFilter>(); var mesh = mf ? mf.sharedMesh : null;
                    bool Same(IslandStreetlight x) { var f = x.GetComponent<MeshFilter>(); return f && f.sharedMesh == mesh; }
                    var like = woke.FirstOrDefault(x => Same(x) && x.offMat == sl.offMat) ?? woke.FirstOrDefault(Same);
                    var rd = sl.GetComponent<Renderer>(); var on = like ? Fields.Get<Material>(like, "onMat") : null;
                    if (rd && on) { var mats = rd.sharedMaterials; mats[0] = on; rd.sharedMaterials = mats; }
                    if (!sl.streetlightManager) sl.streetlightManager = w.LampManager;
                }
                OfficeSpots.Place(c.transform, w.Island, pose.Position, pose.Turn, pose.Scale);
                c.transform.SetParent(src.root, true);
                c.transform.position -= SceneryLag(src.root);
                return c;
            }
            finally { Object.Destroy(hold); }
        }
        internal static Vector3 SceneryLag(Transform sceneryRoot)
        {
            var s = sceneryRoot ? sceneryRoot.GetComponent<IslandSceneryScene>() : null; int i = s ? s.parentIslandIndex : -1;
            return Refs.islands != null && i >= 0 && i < Refs.islands.Length && Refs.islands[i] ? Refs.islands[i].position - sceneryRoot.position : Vector3.zero;
        }
        internal static void DropLamps(OfficeWharves.Wharf w)
        {
            if (w.Lamps == null) return;
            var list = w.LampManager ? AccessTools.Field(typeof(IslandStreetlightsManager), "streetlights")?.GetValue(w.LampManager) as List<IslandStreetlight> : null;
            foreach (var g in w.Lamps)
            {
                if (!g) continue;
                if (list != null) foreach (var sl in g.GetComponentsInChildren<IslandStreetlight>(true)) list.Remove(sl);
                Object.Destroy(g);
            }
            w.Lamps = null; w.LampManager = null;
        }
    }
    internal static class WharfMooring
    {
        internal static void MakeCleats(OfficeWharves.Wharf w)
        {
            var poses = WharfSpots.Of(w.House, WharfPart.Cleat); if (poses.Length == 0) return;
            var named = w.Island.Find(WharfSpots.CleatName(w.House)); var src = named ? named.GetComponent<GPButtonDockMooring>() : null;
            if (!src) src = w.Island.GetComponentsInChildren<GPButtonDockMooring>(true).FirstOrDefault(c => c && !c.name.StartsWith(OfficeWharves.CleatName, StringComparison.Ordinal));
            if (!src) { OfficeWharves.Warn(w.House, "no cleat of its island to copy"); return; }
            if (w.Cleats == null || w.Cleats.Length != poses.Length) w.Cleats = new GameObject[poses.Length];
            for (int i = 0; i < poses.Length; i++)
            {
                if (w.Cleats[i]) continue;
                var hold = new GameObject("trade office hold"); hold.SetActive(false);
                var c = Object.Instantiate(src.gameObject, hold.transform); c.name = OfficeWharves.CleatName + " " + w.House + " " + i;
                foreach (var o in c.GetComponentsInChildren<cakeslice.Outline>(true)) Object.DestroyImmediate(o);
                foreach (var m in c.GetComponentsInChildren<GPButtonDockMooring>(true)) m.mooringIndex = 0;
                var spring = c.GetComponent<SpringJoint>();
                if (spring) { spring.connectedBody = null; spring.anchor = Vector3.zero; spring.spring = 0f; }
                foreach (var col in c.GetComponents<Collider>()) col.enabled = true;
                c.SetActive(src.gameObject.activeSelf);
                OfficeSpots.Place(c.transform, w.Island, poses[i].Position, poses[i].Turn, poses[i].Scale);
                Object.Destroy(hold);
                w.Cleats[i] = c;
                Switched(w, c, true);
            }
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(w.House) + "'s wharf cleats made from " + src.name + " (" + poses.Length + ", " + (src.gameObject.activeSelf ? "on" : "off with the far island's") + ").");
        }
        internal static void Switched(OfficeWharves.Wharf w, GameObject cleat, bool add)
        {
            var sw = w.Island ? w.Island.GetComponent<IslandPerformanceSwitcher>() : null;
            var list = sw ? AccessTools.Field(typeof(IslandPerformanceSwitcher), "partialHideObjects")?.GetValue(sw) as List<GameObject> : null;
            if (list == null) { if (add) OfficeWharves.Warn(w.House, "its island has no switch list; the cleats stay on"); return; }
            if (add) { if (!list.Contains(cleat)) list.Add(cleat); }
            else list.RemoveAll(g => ReferenceEquals(g, cleat));
        }
        internal static void LetGo(OfficeWharves.Wharf w)
        {
            var cleats = new HashSet<Transform>(); if (w.Cleats != null) foreach (var c in w.Cleats) if (c) cleats.Add(c.transform);
            var names = new List<string>();
            foreach (var b in LoanEntry.Pledges.All())
            {
                var ropes = b ? b.GetComponent<BoatMooringRopes>() : null; if (!ropes || ropes.ropes == null) continue;
                bool tied = false;
                foreach (var r in ropes.ropes)
                {
                    var cleat = LoanEntry.Pledges.MooredTo(r);
                    if (cleat && cleats.Contains(cleat)) r.Unmoor();
                    else if (w.Island && Waits(r) && WharfSpots.SavedAt(w.House, w.Island.TransformPoint, r.transform.position)) TakeAboard(r);
                    else continue;
                    r.ResetRopePos(); tied = true;
                }
                if (!tied) continue;
                string n = LoanEntry.Pledges.Name(LoanEntry.Pledges.Index(b)); if (!names.Contains(n)) names.Add(n);
            }
            if (names.Count == 0) return;
            var port = Office.PortOf(w.House);
            Notice.Show("The wharf at " + (port ? port.GetPortName() : LoanEntry.Pledges.Name(w.House)) + " is gone. Let go from it: " + string.Join(", ", names.ToArray()));
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(w.House) + "'s wharf gone; let go: " + string.Join(", ", names.ToArray()) + ".");
        }
        private static bool Waits(PickupableBoatMooringRope r)
        {
#pragma warning disable SW015
            return r && !r.IsMoored() && !r.held && !r.IsAtInitialPos() && r.transform.parent == Refs.shiftingWorld;
#pragma warning restore SW015
        }
        private static void TakeAboard(PickupableBoatMooringRope r)
        {
            r.transform.parent = Fields.Get<Transform>(r, "initialParent");
            var save = r.GetComponent<SaveableObject>(); save.extraSetting = false; save.extraValue = 0f; save.extraValue1 = 0f;
        }
        internal static bool SavedHere(Vector3 at)
        {
            foreach (int house in WharfSpots.Poses.Keys) { var island = Office.IslandRoot(house); if (island && WharfSpots.SavedAt(house, island.TransformPoint, at)) return true; }
            return false;
        }
        private struct LoadTie { internal PickupableBoatMooringRope Rope; internal Pose Saved; internal float Length; internal Transform Cleat; }
        private static readonly List<LoadTie> loadTies = new List<LoadTie>();
        internal static void Reset() => loadTies.Clear();
        internal static void TiedByLoad(PickupableBoatMooringRope rope, SaveObjectData data)
        {
            var cleat = LoanEntry.Pledges.MooredTo(rope); if (!cleat) return;
            var tie = new LoadTie { Rope = rope, Saved = new Pose(data.position + FloatingOriginManager.instance.outCurrentOffset, data.rotation), Length = data.extraValue1, Cleat = cleat };
            if (World.Loading) loadTies.Add(tie); else if (SavedHere(tie.Saved.position)) PutBack(tie);
        }
        internal static void LoadEnds()
        {
            try { foreach (var t in loadTies) if (t.Cleat && LoanEntry.Pledges.MooredTo(t.Rope) == t.Cleat && SavedHere(t.Saved.position)) PutBack(t); }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: the ropes the load tied not compared with the wharves' cleats (they stay as the game tied them): " + e); }
            loadTies.Clear();
        }
        private static void PutBack(LoadTie t)
        {
            var boat = t.Rope.GetBoatRigidbody().GetComponent<PurchasableBoat>(); var ropes = boat ? boat.GetComponent<BoatMooringRopes>() : null;
            if (ropes && ropes.ropes.Any(r => r != t.Rope && LoanEntry.Pledges.MooredTo(r) == t.Cleat)) Fields.Set(t.Rope, "mooredToSpring", null);
            else t.Rope.Unmoor();
            t.Rope.transform.parent = Refs.shiftingWorld;
            t.Rope.transform.SetPositionAndRotation(t.Saved.position, t.Saved.rotation);
            var save = t.Rope.GetComponent<SaveableObject>(); save.extraSetting = true; save.extraValue = 0f; save.extraValue1 = t.Length;
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(LoanEntry.Pledges.Index(boat)) + "'s rope, saved at a wharf's cleat, taken off " + t.Cleat.name + ", where the game's load tied it.");
        }
        internal static readonly Action<PickupableBoatMooringRope, float> LoadLength = typeof(PickupableBoatMooringRope).GetMethod("LoadLength") is MethodInfo m ? AccessTools.MethodDelegate<Action<PickupableBoatMooringRope, float>>(m) : null;
        internal static float SavedLength(PickupableBoatMooringRope rope, GPButtonDockMooring cleat)
        {
            if (rope.IsMoored() || !cleat || !cleat.name.StartsWith(OfficeWharves.CleatName, StringComparison.Ordinal)) return 0f;
            var save = rope.GetComponent<SaveableObject>(); return save && save.extraSetting ? save.extraValue1 : 0f;
        }
        internal static float LengthFor(float saved, float way) => Mathf.Max(saved, way - WharfSpots.SavedStretch);
        internal static void KeepLength(PickupableBoatMooringRope rope, float saved) => LoadLength?.Invoke(rope, LengthFor(saved, Mathf.Sqrt(rope.currentRopeLengthSquared)));
        internal static void MoorSaved(OfficeWharves.Wharf w)
        {
            if (w.Cleats == null || !w.Island) return;
            WharfSpots.OldCleats.TryGetValue(w.House, out var old);
            foreach (var b in LoanEntry.Pledges.All())
            {
                var ropes = b ? b.GetComponent<BoatMooringRopes>() : null; if (!ropes || ropes.ropes == null) continue;
                foreach (var r in ropes.ropes)
                {
                    if (!Waits(r)) continue;
                    var at = r.transform.position;
                    for (int i = 0; i < w.Cleats.Length; i++)
                    {
                        var c = w.Cleats[i];
                        if (!(c && WharfSpots.Flat(at, c.transform.position) < WharfSpots.SavedReach) && !(old != null && i < old.Length && WharfSpots.Flat(at, w.Island.TransformPoint(old[i])) <= WharfSpots.OldCleatReach)) continue;
                        var m = c && c.activeInHierarchy ? c.GetComponent<GPButtonDockMooring>() : null;
                        if (m && m.spring && Vector3.Distance(b.transform.position, c.transform.position) < WharfSpots.MoorSavedReach && !LoanEntry.Pledges.CleatTaken(m))
                        {
                            r.MoorTo(m);
                            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(LoanEntry.Pledges.Index(b)) + "'s rope, saved at the " + LoanEntry.Pledges.Name(w.House) + "'s wharf cleat " + i + ", moored to that cleat again.");
                        }
                        break;
                    }
                }
            }
        }
    }
    internal static class WharfYard
    {
        internal static void MakeYard(OfficeWharves.Wharf w)
        {
            if (Time.unscaledTime < w.YardRetryAt) return;
            int house = w.House, region = Office.Region(house), version = WharfYardLists.Version(region); var root = w.Built.transform;
            if (region < 0 || !WharfYardLists.Current(region, out var listSails, out var listColours) || !PrefabsDirectory.instance || !WharfSpots.TryGet(house, WharfPart.Yard, out var yp) || !WharfSpots.TryGet(house, WharfPart.Edit, out var ep) ||
                !WharfSpots.TryGet(house, WharfPart.Release, out var rp) || !WharfSpots.TryGet(house, WharfPart.Documents, out var dp) || !WharfSpots.TryGet(house, WharfPart.Keeper, out var kp)) return;
            var port = Office.PortOf(house); var dude = port ? port.GetDude() : null;
            var paper = dude ? dude.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "mission_details_UI_bg_001") : null;
            if (!paper) { OfficeWharves.Warn(house, "no mission paper under the port man for its documents; no yard"); w.YardRetryAt = Time.unscaledTime + 30f; return; }
            GameObject yr = null, docs = null, keeper = null; Shipyard yard;
            try
            {
                yr = new GameObject(Rules.WharfYardName + " " + house); yr.SetActive(false);
                OfficeSpots.Place(yr.transform, root, yp.Position, yp.Turn, yp.Scale);
                var box = yr.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = WharfSpots.YardArea;
                yr.AddComponent<ShipyardSailInstaller>(); var parts = yr.AddComponent<ShipyardPartsInstaller>();
                var rotator = yr.AddComponent<ShipyardCameraRotator>(); rotator.enabled = false;
                yard = yr.AddComponent<Shipyard>();
                Transform Mark(string name, WharfPose p) { var t = new GameObject(name).transform; OfficeSpots.Place(t, root, p.Position, p.Turn, p.Scale); t.SetParent(yr.transform, true); return t; }
                var edit = Mark("edited ship position", ep); var release = Mark("ship release position", rp);
                release.position += Vector3.up * WharfSpots.ReleaseOverSea;
                Fields.Set(rotator, "boatPos", edit);
                var sails = PrefabsDirectory.instance.sails;
                yard.region = region; yard.availableSailColors = (int[])listColours.Clone();
                yard.sailPrefabs = listSails.Where(i => sails != null && i < sails.Length && sails[i]).Select(i => sails[i]).ToArray();
                yard.editedShipPosition = edit; yard.shipReleasePosition = release; yard.partsInstaller = parts;
                Fields.Set(yard, "boatsInTrigger", new List<GameObject>());
                keeper = WharfKeeper.MakeKeeper(w, kp, dude);
                docs = new GameObject("trade office wharf documents"); docs.SetActive(false);
                docs.AddComponent<MeshFilter>().sharedMesh = paper.sharedMesh; docs.AddComponent<MeshRenderer>().sharedMaterials = paper.GetComponent<MeshRenderer>().sharedMaterials;
                var dbox = docs.AddComponent<BoxCollider>(); dbox.isTrigger = true; dbox.size = WharfSpots.PaperBox; dbox.center = WharfSpots.PaperCentre;
                var night = new GameObject(WharfSpots.KeeperNight); night.transform.SetParent(docs.transform, false);
                var documents = docs.AddComponent<ShipyardDocuments>(); documents.shipyard = yard; documents.keeper = night;
                OfficeSpots.Place(docs.transform, root, dp.Position, dp.Turn, dp.Scale);
                yr.SetActive(true); docs.SetActive(true);
            }
            catch { foreach (var g in new[] { yr, docs, keeper }) if (g) Object.Destroy(g); w.YardRetryAt = Time.unscaledTime + 30f; throw; }
            w.YardRoot = yr; w.Yard = yard; w.Documents = docs; w.Keeper = keeper; w.YardVersion = version;
            LoanEntry.Bottomry.ForgetYards();
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(house) + "'s wharf yard made: region " + region + ", " + yard.sailPrefabs.Length + " sails (its region's list " + WharfYardLists.From(region) + ", " + listSails.Length + "; another mod may add more as it wakes), a keeper " + (keeper.transform.childCount > 0 ? "copied from the port man" : "not drawn (no model to copy)") + ".");
        }
        internal static bool Stale(OfficeWharves.Wharf w) => w.YardVersion != WharfYardLists.Version(Office.Region(w.House));
        internal static bool Moving(OfficeWharves.Wharf w) => w.Yard && Fields.Get<bool>(w.Yard, "movingShip");
        internal static void Renew(OfficeWharves.Wharf w)
        {
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(w.House) + "'s wharf yard dropped, to be made again with its region's new list.");
            DropYard(w);
        }
        internal static void DropYard(OfficeWharves.Wharf w)
        {
            if (OfficeWharves.InUse(w) || Moving(w))
            {
                w.YardRoot.transform.SetParent(w.Island, true);
                releasing.RemoveWhere(y => !y); releasing.Add(w.Yard);
                w.Yard.StartCoroutine(Release(w.Yard, w.YardRoot));
            }
            else if (w.YardRoot) Object.Destroy(w.YardRoot);
            if (w.Documents) Object.Destroy(w.Documents);
            if (w.Keeper) Object.Destroy(w.Keeper);
            if (w.YardRoot || w.Yard) LoanEntry.Bottomry.ForgetYards();
            w.YardRoot = w.Documents = w.Keeper = null; w.Yard = null;
        }
        internal static readonly HashSet<Shipyard> releasing = new HashSet<Shipyard>();
        private static System.Collections.IEnumerator Release(Shipyard yard, GameObject root)
        {
            while (yard && Fields.Get<bool>(yard, "movingShip")) yield return null;
            try { if (yard && GameState.currentShipyard == yard) yard.DischargeShip(); }
            finally { releasing.Remove(yard); if (root) Object.Destroy(root, 5f); }
        }
    }
    internal static class WharfYardLists
    {
        internal const string StoreName = "EconomyOverhaul.WharfYards.txt";
        private sealed class Kept { internal string Name; internal int[] Sails, Colours; }
        private static readonly Dictionary<int, Kept> kept = new Dictionary<int, Kept>();
        private static readonly Dictionary<int, int> versions = new Dictionary<int, int>();
        private static readonly HashSet<string> told = new HashSet<string>();
        private static readonly Func<GameObject, GameObject, bool> same = (a, b) => a == b;
        private static bool read;
        private static string StorePath => System.IO.Path.Combine(BepInEx.Paths.ConfigPath, StoreName);
        internal static int Version(int region) => versions.TryGetValue(region, out int v) ? v : 0;
        internal static bool Current(int region, out int[] sails, out int[] colours)
        {
            Read();
            if (kept.TryGetValue(region, out var k)) { sails = k.Sails; colours = k.Colours; return true; }
            bool built = region >= 0 && region < WharfSpots.Sails.Length && region < WharfSpots.Colours.Length;
            sails = built ? WharfSpots.Sails[region] : null; colours = built ? WharfSpots.Colours[region] : null;
            return built;
        }
        internal static string From(int region) { Read(); return kept.TryGetValue(region, out var k) ? "copied from " + k.Name : "built in"; }
        private static void Tell(string key, string text) { if (told.Add(key)) Plugin.Log.LogInfo("Trade office: " + text); }
        private static void Read()
        {
            if (read) return;
            read = true;
            try
            {
                string path = StorePath; if (!System.IO.File.Exists(path)) return;
                foreach (string line in System.IO.File.ReadAllLines(path))
                    if (Rules.ReadYardLine(line, out int region, out string name, out int[] sails, out int[] colours)) kept[region] = new Kept { Name = name, Sails = sails, Colours = colours };
                    else if (line.Trim().Length > 0) Plugin.Log.LogWarning("Trade office: a line of " + StoreName + " not read (its region keeps its other list): " + line);
                Plugin.Log.LogInfo("Trade office: " + StoreName + " read: " + kept.Count + " region list(s).");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: " + StoreName + " not read; the built-in yard lists are used: " + e.Message); }
        }
        private static void Write()
        {
            try { System.IO.File.WriteAllLines(StorePath, kept.OrderBy(k => k.Key).Select(k => Rules.YardLine(k.Key, k.Value.Name, k.Value.Sails, k.Value.Colours)).Where(l => l != null).ToArray()); }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: " + StoreName + " not written; the copied list holds until the game closes: " + e.Message); }
        }
        internal static void Seen(Shipyard yard)
        {
            string name = yard.name; int region = yard.region; var sails = yard.sailPrefabs; var colours = yard.availableSailColors;
            string skip = Rules.YardSkip(name, sails == null ? 0 : sails.Length, colours == null ? 0 : colours.Length);
            if (skip == Rules.YardOwn) return;
            string tag = "the yard " + name + " (region " + region + ")";
            if (skip != null || region < 0) { Tell("skip " + name, tag + " skipped: " + (skip ?? "no region") + "."); return; }
            Read();
            kept.TryGetValue(region, out var had);
            if (!Rules.YardSource(region, name, had?.Name)) { Tell("other " + name, tag + " is not its region's source (" + (region < Rules.YardSources.Length ? Rules.YardSources[region] : had?.Name) + "); its lists not copied."); return; }
            var all = PrefabsDirectory.instance ? PrefabsDirectory.instance.sails : null;
            if (all == null) { Tell("early " + name, tag + " skipped: the game's sail list not ready."); return; }
            bool known = Current(region, out var wasSails, out var wasColours);
            if (known && Rules.SameSails(sails, all, wasSails, same) && Rules.SameNumbers(colours, wasColours)) { Tell("same " + region, tag + ": its sails and colours match the wharf's list (" + From(region) + ")."); return; }
            var slots = new int[sails.Length];
            for (int i = 0; i < sails.Length; i++)
            {
                var sail = sails[i] ? sails[i].GetComponent<Sail>() : null; int slot = sail ? sail.prefabIndex : -1;
                if (slot < 0 || slot >= all.Length || all[slot] != sails[i]) { Tell("own " + name, tag + " skipped: its sail " + i + " (" + (sails[i] ? sails[i].name : "none") + ") is not the game's own; its lists not copied."); return; }
                slots[i] = slot;
            }
            var copied = (int[])colours.Clone();
            kept[region] = new Kept { Name = name, Sails = slots, Colours = copied };
            versions[region] = Version(region) + 1;
            Plugin.Log.LogInfo("Trade office: region " + region + "'s wharf yard list copied from " + name + ": " + Rules.YardChange(known ? wasSails : null, slots, known ? wasColours : null, copied) + ".");
            Write();
        }
    }
    internal static class WharfKeeper
    {
        internal static GameObject MakeKeeper(OfficeWharves.Wharf w, WharfPose pose, PortDude dude)
        {
            var holder = new GameObject("trade office wharf keeper"); GameObject hold = null;
            try
            {
                OfficeSpots.Place(holder.transform, w.Built.transform, pose.Position, pose.Turn, Vector3.one);
                holder.transform.position -= Vector3.up * WharfSpots.KeeperMarkerHalf;
                var model = dude ? dude.GetComponentsInChildren<NPCAnimations>(true).Select(a => a.transform).FirstOrDefault() : null;
                if (!model) return holder;
                hold = new GameObject("trade office hold"); hold.SetActive(false);
                var body = Object.Instantiate(model.gameObject, hold.transform); body.name = model.name;
                foreach (Transform child in body.transform.Cast<Transform>().ToArray())
                    if (child.name.IndexOf("speech", StringComparison.OrdinalIgnoreCase) >= 0 || child.GetComponents<MonoBehaviour>().Any(m => m && m.GetType().Name == "NPCHitTalker")) Object.DestroyImmediate(child.gameObject);
                VisibleTraderEntry.TraderOutfits.OwnClothes(body.transform);
                body.transform.SetParent(holder.transform, false);
                body.transform.localPosition = dude.transform.InverseTransformPoint(model.position);
                body.transform.localRotation = Quaternion.Inverse(dude.transform.rotation) * model.rotation;
                var ws = model.lossyScale; var hs = holder.transform.lossyScale; body.transform.localScale = new Vector3(ws.x / hs.x, ws.y / hs.y, ws.z / hs.z);
                var guard = holder.AddComponent<ClerkGuard>(); guard.model = body.transform; guard.kept = new HashSet<Transform>(body.GetComponentsInChildren<Transform>(true));
                guard.outfit = KeeperOutfit(w.House); guard.look = KeeperLook(w.House);
                Object.Destroy(hold);
                body.SetActive(true);
                return holder;
            }
            catch { if (hold) Object.Destroy(hold); Object.Destroy(holder); throw; }
        }
        private static int KeeperOutfit(int house)
        {
            var all = VisibleTraderEntry.TraderOutfits.Outfits; if (all.Count == 0) return -1;
            var worn = new HashSet<int>(); var s = World.State?.office; int i = Office.Slot(house);
            int clerk = s?.clerkOutfit != null && i >= 0 && i < s.clerkOutfit.Length ? Rules.ClerkKept(s.clerkOutfit[i]) : -1; if (clerk >= 0) worn.Add(clerk);
            return Rules.PickOutfit(Office.Region(house), all.Select(o => o.Kind).ToList(), worn, new System.Random(house).NextDouble() * .999999);
        }
        internal static string KeeperLook(int house) { var a = World.State?.office?.keeperLook; int i = Office.Slot(house); return a != null && i >= 0 && i < a.Length ? a[i] : null; }
        internal static void RemakeKeeper(int house)
        {
            if (!OfficeWharves.wharves.TryGetValue(house, out var w) || !w.Keeper || !w.Built || !w.Documents || !WharfSpots.TryGet(house, WharfPart.Keeper, out var kp)) return;
            var port = Office.PortOf(house); var fresh = MakeKeeper(w, kp, port ? port.GetDude() : null);
            var old = w.Keeper; w.Keeper = fresh; Object.Destroy(old);
        }
        internal static GameObject Keeper(int house) => OfficeWharves.wharves.TryGetValue(house, out var w) && w.Keeper ? w.Keeper : null;
        internal static int Outfit(int house) { var k = Keeper(house); var guard = k ? k.GetComponent<ClerkGuard>() : null; return guard ? guard.outfit : -1; }
    }
    internal static class WharfGoods
    {
        internal static void MakeAreas(OfficeWharves.Wharf w, Transform root, List<List<GameObject>> groups)
        {
            var areas = new List<BoxCollider>(); var origins = new List<Vector3>();
            foreach (var g in groups)
            {
                var run = g.Where(p => p && p.GetComponent<Collider>()).ToList(); if (run.Count == 0) continue;
                var first = run[0].transform.position; var along = run[run.Count - 1].transform.position - first; along.y = 0f;
                if (along.sqrMagnitude < .01f) { along = run[0].transform.forward; along.y = 0f; }
                if (along.sqrMagnitude < .01f) along = Vector3.forward;
                var frame = Quaternion.LookRotation(along.normalized, Vector3.up); var inverse = Quaternion.Inverse(frame);
                Vector3 lo = Vector3.one * float.MaxValue, hi = -lo; float originY = 0f;
                foreach (var p in run)
                {
                    originY += p.transform.position.y;
                    var col = p.GetComponent<Collider>();
                    var b = col is BoxCollider box ? new Bounds(box.center, box.size) : col is MeshCollider mc && mc.sharedMesh ? mc.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.zero);
                    for (int k = 0; k < 8; k++)
                    {
                        var c = inverse * (p.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))) - first);
                        lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c);
                    }
                }
                originY /= run.Count;
                var mid = first + frame * new Vector3((lo.x + hi.x) / 2, 0f, (lo.z + hi.z) / 2);
                float bottom = originY - WharfSpots.AreaBelow, top = originY + WharfSpots.AreaAbove;
                var go = new GameObject("trade office wharf cargo area") { layer = 2 }; go.transform.SetParent(root, false);
                var s = root.lossyScale; go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                go.transform.SetPositionAndRotation(new Vector3(mid.x, (bottom + top) / 2, mid.z), frame);
                var area = go.AddComponent<BoxCollider>(); area.isTrigger = true; area.size = new Vector3(hi.x - lo.x, top - bottom, hi.z - lo.z);
                areas.Add(area); origins.Add(new Vector3(mid.x, originY + WharfSpots.OriginOver, mid.z));
            }
            if (areas.Count == 0) throw new InvalidOperationException("no deck piece with a collider for the cargo area");
            foreach (var p in WharfSpots.Of(w.House, WharfPart.Square))
            {
                var floor = w.Island.TransformPoint(p.Position); var frame = w.Island.rotation * p.Turn;
                float bottom = floor.y - WharfSpots.AreaBelow, top = floor.y + WharfSpots.AreaAbove;
                var go = new GameObject("trade office wharf cargo area") { layer = 2 }; go.transform.SetParent(root, false);
                var s = root.lossyScale; go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                go.transform.SetPositionAndRotation(new Vector3(floor.x, (bottom + top) / 2, floor.z), frame);
                var area = go.AddComponent<BoxCollider>(); area.isTrigger = true; area.size = new Vector3(p.Scale.x, top - bottom, p.Scale.z);
                areas.Add(area); origins.Add(floor + Vector3.up * WharfSpots.OriginOver);
            }
            w.Areas = areas.ToArray(); w.Origins = origins.ToArray();
        }

        internal static bool Delivers(int house) => OfficeWharves.wharves.TryGetValue(house, out var w) && Decked(w) && Office.Working(house, OfficeUpgrade.Wharf);
        private static bool Decked(OfficeWharves.Wharf w) => w.Areas != null && w.Areas.Length > 0 && w.Areas.All(a => a);
        internal static bool Place(int house, IslandMarket market, List<Good> goods, out int found)
        {
            found = 0;
            return OfficeWharves.wharves.TryGetValue(house, out var w) && w.Areas != null && MarketEntry.CargoPlacement.PlaceOnWharf(market, goods, w.Areas, w.Origins, out found);
        }
        internal static IEnumerable<Good> Goods(int house) => OfficeWharves.wharves.TryGetValue(house, out var w) && Decked(w) ? OnDeck(w) : Enumerable.Empty<Good>();
        internal static IEnumerable<Good> AtPort(IslandMarket market)
        {
            var port = market ? market.GetPort() : null;
            if (port) foreach (var w in OfficeWharves.wharves.Values) if (Decked(w) && Office.PortOf(w.House) == port) return OnDeck(w);
            return Enumerable.Empty<Good>();
        }
        private static IEnumerable<Good> OnDeck(OfficeWharves.Wharf w)
        {
            var seen = new HashSet<Good>();
            foreach (var a in w.Areas)
                if (a) foreach (var c in Physics.OverlapBox(a.transform.TransformPoint(a.center), a.size * .5f, a.transform.rotation, ~0, QueryTriggerInteraction.Collide))
                {
                    var g = c.GetComponentInParent<Good>();
                    if (!g) { var rb = c.GetComponentInParent<ItemRigidbody>(); var si = rb ? rb.GetShipItem() : null; g = si ? si.GetComponent<Good>() : null; }
                    var item = g ? g.GetComponent<ShipItem>() : null;
                    if (item && !item.held && item.GetCurrentInventorySlot() < 100 && seen.Add(g)) yield return g;
                }
        }
    }

    internal static class OasisPath
    {
        internal static int House => WharfSpots.OasisHouse;
        private const string OhfGuid = "com.dixiecapt.sailwind.oasishousefix";
        internal sealed class GrassCut { internal int Layer, X, Y, W, H; internal int[,] Orig; internal bool[,] Cleared; }
        internal sealed class Painted
        {
            internal Terrain T; internal TerrainData D; internal TerrainLayer Layer;
            internal int Index, Res, X, Y, W, H, Sand, Cells, Tufts; internal bool Added, FromJ;
            internal float[,,] Orig, Done;
            internal readonly List<GrassCut> Grass = new List<GrassCut>();
        }
        private sealed class FineJob { internal TerrainData D; internal int From; internal double ReadMs; internal System.Diagnostics.Stopwatch Clock; internal volatile float[,,] Done; internal volatile string Error; }
        private static Painted painted; private static FineJob fine; private static bool gaveUp;
        private static Terrain terrain; private static TerrainLayer layer; private static bool layerLooked; private static FieldInfo ohfDone; private static bool ohfLooked;
        internal static Painted Now => painted;
        private static readonly HashSet<string> said = new HashSet<string>();
        private static void Warn(string what) { if (said.Add(what)) Plugin.Log.LogWarning("Trade office: Oasis's path: " + what); }
        private static void Once(string what) { if (said.Add(what)) Plugin.Log.LogInfo("Trade office: Oasis's path: " + what); }
        private static string Ms(double ms) => ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms";

        internal static List<Vector2> Line(Transform island, bool fromJ)
        {
            var l = new List<Vector2>(); var a = Rules.OasisPathLine;
            for (int i = 0; i + 1 < a.Length; i += 2) { var w = island.TransformPoint(new Vector3(a[i], 0f, a[i + 1])); l.Add(new Vector2(w.x, w.z)); }
            return fromJ ? Rules.PathFrom(l, Rules.OasisPathJ) : l;
        }
        private static Terrain TerrainOf(Transform island, Vector2 at)
        {
            if (terrain && terrain.transform.IsChildOf(island)) return terrain;
            terrain = null;
            foreach (var t in island.GetComponentsInChildren<Terrain>(true))
            {
                if (!t || !t.terrainData) continue;
                var p = t.GetPosition(); var s = t.terrainData.size;
                if (at.x >= p.x && at.x <= p.x + s.x && at.y >= p.z && at.y <= p.z + s.z) return terrain = t;
            }
            return null;
        }
#pragma warning disable SW016
        private static BepInEx.BaseUnityPlugin Ohf() => BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(OhfGuid, out var i) && i != null ? i.Instance : null;
#pragma warning restore SW016
        private static object OhfConfig(BepInEx.BaseUnityPlugin o, string section, string key)
        {
            foreach (var kv in o.Config) if (kv.Key.Section == section && kv.Key.Key == key) return kv.Value.BoxedValue;
            return null;
        }
        internal static void OhfState(out bool paints, out bool roads)
        {
            paints = roads = false; var o = Ohf(); if (!o) return;
            if (OhfConfig(o, "General", "Enabled") is bool on && !on) return;
            bool paths = OhfConfig(o, "Grounds", "Dirt drive and paths") is bool a && a, r = OhfConfig(o, "Grounds", "Dirt roads round the house") is bool b && b;
            float firm = OhfConfig(o, "Grounds", "Firmer dirt roads on Oasis (0 to 1)") is float f ? f : 0f;
            paints = paths || firm > .01f; roads = paths && r;
        }
        private static bool OhfPainted(BepInEx.BaseUnityPlugin o, TerrainData d)
        {
            if (!ohfLooked) { ohfLooked = true; ohfDone = AccessTools.Field(o.GetType(), "_pathsDone"); }
            if (ohfDone == null) { Warn("Oasis House Fix's record of its own paint (_pathsDone) is not in this version; the path is painted without waiting for it"); return true; }
            return ReferenceEquals(ohfDone.GetValue(o), d);
        }
        private static TerrainLayer Layer()
        {
            if (layerLooked) return layer;
            layerLooked = true;
            var found = Resources.FindObjectsOfTypeAll<TerrainLayer>().Where(l => l && l.name == Rules.OasisPathLayer).ToList();
            if (found.Count > 1)
            {
                var datas = Resources.FindObjectsOfTypeAll<TerrainData>().Where(d => d && d.terrainLayers != null).ToList();
                found = found.OrderByDescending(l => datas.Count(d => d.terrainLayers.Contains(l))).ToList();
            }
            layer = found.FirstOrDefault();
            if (!layer) Warn("the game's \"" + Rules.OasisPathLayer + "\" terrain layer was not found; no path");
            return layer;
        }

        internal static void Tick(Transform island)
        {
            if (gaveUp || !island) return;
            try
            {
                var t = TerrainOf(island, Line(island, false)[0]);
                if (!t) { Warn("no terrain under the office door; no path"); return; }
                var d = t.terrainData;
                if (painted != null)
                {
                    if (painted.D == d) return;
                    Plugin.Log.LogInfo("Trade office: Oasis's path: the terrain's data changed since the paint; painted again on the new data."); painted = null;
                }
                OhfState(out bool ohfPaints, out bool fromJ);
                var o = ohfPaints ? Ohf() : null;
                if (o && !OhfPainted(o, d)) { Once("waiting for Oasis House Fix's paint of Oasis's ground (the path is painted after it)"); return; }
                var l = Layer(); if (!l) { gaveUp = true; return; }
                if (d.alphamapResolution < Rules.OasisPathGrid) { Finer(d); return; }
                fine = null;
                Paint(t, d, l, Line(island, fromJ), fromJ);
            }
            catch (Exception e) { gaveUp = true; fine = null; Warn("not painted: " + e); try { PutBack(); } catch { } gaveUp = true; }
        }
        private static void Finer(TerrainData d)
        {
            var job = fine;
            if (job != null && job.D == d && job.From == d.alphamapResolution)
            {
                if (job.Error != null) { fine = null; gaveUp = true; Warn("the paint grid could not be made finer (" + job.Error + "); no path"); return; }
                var done = job.Done; if (done == null) return;
                fine = null;
                if (done.GetLength(2) != d.alphamapLayers) return;
                double worked = job.Clock.Elapsed.TotalMilliseconds; var sw = System.Diagnostics.Stopwatch.StartNew();
                int from = job.From, to = from * 2;
                d.alphamapResolution = to;
                if (d.alphamapResolution != to) { gaveUp = true; Warn("the paint grid stayed " + d.alphamapResolution + " when set to " + to + "; no path"); return; }
                d.SetAlphamaps(0, 0, done);
                Plugin.Log.LogInfo("Trade office: Oasis's path: the ground's paint grid made " + to + " (from " + from + ", " + (d.size.x / to).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m a cell; no other mod had): read " +
                    Ms(job.ReadMs) + ", worked out on a thread in " + Ms(worked) + ", written in " + Ms(sw.Elapsed.TotalMilliseconds) + " in one frame.");
                return;
            }
            int res = d.alphamapResolution;
            var clock = System.Diagnostics.Stopwatch.StartNew(); var a = d.GetAlphamaps(0, 0, res, res);
            var j = new FineJob { D = d, From = res, ReadMs = clock.Elapsed.TotalMilliseconds, Clock = System.Diagnostics.Stopwatch.StartNew() };
            fine = j;
            new System.Threading.Thread(() => { try { j.Done = Rules.FinerGrid(a); } catch (Exception e) { j.Error = e.Message; } }) { IsBackground = true, Name = "EconomyOverhaul Oasis paint grid", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }
        private static void Rect(Terrain t, int res, List<Vector2> line, out int x0, out int y0, out int w, out int h)
        {
            var p = t.GetPosition(); var s = t.terrainData.size; float cx = s.x / res, cz = s.z / res, m = Rules.OasisPathHalf + Rules.OasisPathSoft;
            float minX = line.Min(q => q.x) - m, maxX = line.Max(q => q.x) + m, minZ = line.Min(q => q.y) - m, maxZ = line.Max(q => q.y) + m;
            x0 = Mathf.Clamp(Mathf.FloorToInt((minX - p.x) / cx) - 2, 0, res - 1); y0 = Mathf.Clamp(Mathf.FloorToInt((minZ - p.z) / cz) - 2, 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.FloorToInt((maxX - p.x) / cx) + 2, 0, res - 1), y1 = Mathf.Clamp(Mathf.FloorToInt((maxZ - p.z) / cz) + 2, 0, res - 1);
            w = x1 - x0 + 1; h = y1 - y0 + 1;
        }
        private static void Paint(Terrain t, TerrainData d, TerrainLayer l, List<Vector2> line, bool fromJ)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var layers = d.terrainLayers ?? new TerrainLayer[0];
            var p = new Painted { T = t, D = d, Layer = l, FromJ = fromJ, Res = d.alphamapResolution };
            p.Sand = Array.FindIndex(layers, x => x && x.name.IndexOf("sand", StringComparison.OrdinalIgnoreCase) >= 0);
            Rect(t, p.Res, line, out p.X, out p.Y, out p.W, out p.H);
            p.Index = Array.IndexOf(layers, l);
            if (p.Index < 0) { d.terrainLayers = layers.Concat(new[] { l }).ToArray(); p.Index = d.terrainLayers.Length - 1; p.Added = true; }
            try
            {
                p.Orig = d.GetAlphamaps(p.X, p.Y, p.W, p.H);
                var a = (float[,,])p.Orig.Clone(); var pos = t.GetPosition(); float cx = d.size.x / p.Res, cz = d.size.z / p.Res;
                for (int y = 0; y < p.H; y++)
                    for (int x = 0; x < p.W; x++)
                        if (Rules.PaintCell(a, y, x, p.Index, Rules.PathWeight(Rules.PathDistance(line, pos.x + (p.X + x + .5f) * cx, pos.z + (p.Y + y + .5f) * cz)))) p.Cells++;
                d.SetAlphamaps(p.X, p.Y, a);
            }
            catch { if (p.Added && d.terrainLayers.Length == layers.Length + 1) d.terrainLayers = layers; throw; }
            p.Done = d.GetAlphamaps(p.X, p.Y, p.W, p.H);
            painted = p;
            double paintMs = sw.Elapsed.TotalMilliseconds;
            p.Tufts = GrassOff(p, line);
            Plugin.Log.LogInfo("Trade office: Oasis's path painted (" + (fromJ ? "P2, from J, " + Rules.OasisPathJ.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " m along the line, after Oasis House Fix's road" : "P1, from the office door") +
                "): '" + l.name + "' " + (p.Added ? "added as" : "already") + " layer " + (p.Index + 1) + " of " + d.alphamapLayers + " on '" + d.name + "' (grid " + p.Res + "), " + p.Cells + " cells in a " + p.W + " x " + p.H + " rectangle in " + Ms(paintMs) +
                ", " + p.Tufts + " grass tufts off; in all " + Ms(sw.Elapsed.TotalMilliseconds) + ". In memory only.");
        }
        private static int GrassOff(Painted p, List<Vector2> line)
        {
            var d = p.D; int dw = d.detailWidth, dh = d.detailHeight, n = d.detailPrototypes != null ? d.detailPrototypes.Length : 0;
            if (dw <= 0 || dh <= 0 || n == 0) return 0;
            var pos = p.T.GetPosition(); var size = d.size; float cx = size.x / dw, cz = size.z / dh, ax = size.x / p.Res, az = size.z / p.Res;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(p.X * ax / cx), 0, dw - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(p.Y * az / cz), 0, dh - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((p.X + p.W) * ax / cx), x0 + 1, dw), y1 = Mathf.Clamp(Mathf.CeilToInt((p.Y + p.H) * az / cz), y0 + 1, dh), w = x1 - x0, h = y1 - y0;
            var clear = new bool[h, w]; bool any = false;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (Rules.PathWeight(Rules.PathDistance(line, pos.x + (x0 + x + .5f) * cx, pos.z + (y0 + y + .5f) * cz)) > Rules.OasisPathGrassOver) { clear[y, x] = true; any = true; }
            if (!any) return 0;
            int tufts = 0;
            for (int k = 0; k < n; k++)
            {
                var g = d.GetDetailLayer(x0, y0, w, h, k); var orig = (int[,])g.Clone(); bool changed = false;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (clear[y, x] && g[y, x] != 0) { tufts += g[y, x]; g[y, x] = 0; changed = true; }
                if (changed) { d.SetDetailLayer(x0, y0, k, g); p.Grass.Add(new GrassCut { Layer = k, X = x0, Y = y0, W = w, H = h, Orig = orig, Cleared = clear }); }
            }
            return tufts;
        }

        internal static void PutBack()
        {
            fine = null; gaveUp = false;
            var p = painted; painted = null;
            if (p == null || !p.D) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var d = p.D; var layers = d.terrainLayers ?? new TerrainLayer[0]; int li = Array.IndexOf(layers, p.Layer), L = d.alphamapLayers, res = d.alphamapResolution;
            if (li != p.Index || L != p.Orig.GetLength(2))
            {
                Warn("the terrain's layers changed since the paint (" + layers.Length + " now, the path's at " + (li + 1) + " of them); the path is left until the game restarts");
                return;
            }
            float trace = p.Added ? 0f : 1f / 255f; var mix = new float[L]; int copied = 0, shared = 0; string how;
            void Zero(float[,,] a, int y, int x) { if (a[y, x, li] <= 0f) return; for (int k = 0; k < L; k++) mix[k] = k == li ? 0f : a[y, x, k]; Rules.TakeOff(a, y, x, li, 0f, mix); }
            if (res == p.Res)
            {
                var cur = d.GetAlphamaps(p.X, p.Y, p.W, p.H);
                for (int y = 0; y < p.H; y++)
                    for (int x = 0; x < p.W; x++)
                    {
                        bool same = true;
                        for (int k = 0; k < L && same; k++) if (Math.Abs(cur[y, x, k] - p.Done[y, x, k]) > .5f / 255f) same = false;
                        if (same) { bool was = false; for (int k = 0; k < L; k++) { if (cur[y, x, k] != p.Orig[y, x, k]) was = true; cur[y, x, k] = p.Orig[y, x, k]; } if (was) copied++; }
                        else if (cur[y, x, li] > p.Orig[y, x, li] + trace) { for (int k = 0; k < L; k++) mix[k] = p.Orig[y, x, k]; Rules.TakeOff(cur, y, x, li, p.Orig[y, x, li], mix); shared++; }
                        if (p.Added) Zero(cur, y, x);
                    }
                d.SetAlphamaps(p.X, p.Y, cur);
                how = "at its grid (" + res + "): " + copied + " cells still as painted copied back, " + shared + " changed since given their share back";
            }
            else if (res > p.Res && res % p.Res == 0)
            {
                int f = res / p.Res, FX = p.X * f, FY = p.Y * f, FW = Math.Min(p.W * f, res - FX), FH = Math.Min(p.H * f, res - FY);
                var now = d.GetAlphamaps(FX, FY, FW, FH);
                for (int i = 0; i < FH; i++)
                    for (int j = 0; j < FW; j++)
                    {
                        float fi = (FY + i + .5f) / f - .5f, fj = (FX + j + .5f) / f - .5f;
                        int i0 = Mathf.Clamp(Mathf.FloorToInt(fi), 0, p.Res - 1), i1 = Math.Min(p.Res - 1, i0 + 1), j0 = Mathf.Clamp(Mathf.FloorToInt(fj), 0, p.Res - 1), j1 = Math.Min(p.Res - 1, j0 + 1);
                        if (i0 >= p.Y && i1 < p.Y + p.H && j0 >= p.X && j1 < p.X + p.W)
                        {
                            float ti = Mathf.Clamp01(fi - i0), tj = Mathf.Clamp01(fj - j0);
                            for (int k = 0; k < L; k++)
                                mix[k] = (1f - tj) * (1f - ti) * p.Orig[i0 - p.Y, j0 - p.X, k] + tj * (1f - ti) * p.Orig[i0 - p.Y, j1 - p.X, k] + (1f - tj) * ti * p.Orig[i1 - p.Y, j0 - p.X, k] + tj * ti * p.Orig[i1 - p.Y, j1 - p.X, k];
                            if (now[i, j, li] > mix[li] + trace) { Rules.TakeOff(now, i, j, li, mix[li], mix); shared++; }
                        }
                        if (p.Added) Zero(now, i, j);
                    }
                d.SetAlphamaps(FX, FY, now);
                how = "by position (the grid " + p.Res + " then, " + res + " now): " + shared + " cells given their share back";
            }
            else { Warn("the paint grid went from " + p.Res + " to " + res + " since the paint; the path is left until the game restarts"); return; }
            int grass = GrassBack(p, out int skipped);
            string off = "";
            if (p.Added)
            {
                if (li == layers.Length - 1) { d.terrainLayers = layers.Take(li).ToArray(); off = "; its layer taken off"; }
                else off = "; its layer left on Oasis's terrain, empty (another layer was added after it)";
            }
            Plugin.Log.LogInfo("Trade office: Oasis's path put back " + how + "; grass " + grass + " of " + p.Tufts + " tufts back (" + skipped + " left: grass back since, or another mod's road there now)" + off + "; in " + Ms(sw.Elapsed.TotalMilliseconds) + ".");
        }
        private static int GrassBack(Painted p, out int skipped)
        {
            skipped = 0; if (p.Grass.Count == 0) return 0;
            var d = p.D; int res = d.alphamapResolution, back = 0, f = res % p.Res == 0 ? res / p.Res : 0; var pos = p.T ? p.T.GetPosition() : Vector3.zero; var size = d.size;
            float[,,] now = null; int sx = p.X * f, sy = p.Y * f, sw = Math.Min(p.W * f, res - sx), sh = Math.Min(p.H * f, res - sy);
            if (p.Sand >= 0 && f > 0 && p.T) now = d.GetAlphamaps(sx, sy, sw, sh);
            bool Road(float wx, float wz)
            {
                if (now == null) return false;
                int i = Mathf.Clamp(Mathf.FloorToInt((wx - pos.x) / (size.x / res)) - sx, 0, sw - 1), j = Mathf.Clamp(Mathf.FloorToInt((wz - pos.z) / (size.z / res)) - sy, 0, sh - 1);
                int oi = Mathf.Clamp(Mathf.FloorToInt((wx - pos.x) / (size.x / p.Res)) - p.X, 0, p.W - 1), oj = Mathf.Clamp(Mathf.FloorToInt((wz - pos.z) / (size.z / p.Res)) - p.Y, 0, p.H - 1);
                return now[j, i, p.Sand] - p.Orig[oj, oi, p.Sand] > .1f;
            }
            float cx = size.x / d.detailWidth, cz = size.z / d.detailHeight;
            foreach (var g in p.Grass)
            {
                var cur = d.GetDetailLayer(g.X, g.Y, g.W, g.H, g.Layer); bool changed = false;
                for (int y = 0; y < g.H; y++)
                    for (int x = 0; x < g.W; x++)
                    {
                        if (!g.Cleared[y, x] || g.Orig[y, x] == 0) continue;
                        if (cur[y, x] != 0 || Road(pos.x + (g.X + x + .5f) * cx, pos.z + (g.Y + y + .5f) * cz)) { skipped += g.Orig[y, x]; continue; }
                        cur[y, x] = g.Orig[y, x]; back += g.Orig[y, x]; changed = true;
                    }
                if (changed) d.SetDetailLayer(g.X, g.Y, g.Layer, cur);
            }
            return back;
        }

        internal static bool OnStone(Vector3 at)
        {
            var p = painted; if (p == null || !p.T || p.T.terrainData != p.D || p.D.alphamapResolution != p.Res) return false;
            var pos = p.T.GetPosition(); var size = p.D.size;
            int x = Mathf.FloorToInt((at.x - pos.x) / size.x * p.Res) - p.X, y = Mathf.FloorToInt((at.z - pos.z) / size.z * p.Res) - p.Y;
            return x >= 0 && y >= 0 && x < p.W && y < p.H && p.Done[y, x, p.Index] >= Rules.OasisPathStoneOver;
        }
        internal static bool Any => painted != null;
    }
    [HarmonyPatch(typeof(FootstepsAudio), "Update")] internal static class FootstepsStonePatch
    {
        private static FootstepsAudio swapped; private static AudioClip[] sand; private static bool swappedNow;
        static void Prefix(FootstepsAudio __instance, AudioClip[] ___stoneSteps, ref AudioClip[] ___sandSteps)
        {
            Restore();
            if (!OasisPath.Any || !__instance || !OasisPath.OnStone(__instance.transform.position)) return;
            if (___stoneSteps == null || ___stoneSteps.Length == 0) return;
            if (!ReferenceEquals(sand, ___sandSteps)) sand = ___sandSteps;
            if (!ReferenceEquals(swapped, __instance)) swapped = __instance;
            swappedNow = true; ___sandSteps = ___stoneSteps;
        }
        static void Finalizer() { Restore(); }
        private static void Restore() { if (!swappedNow) return; if (swapped) Fields.Set(swapped, "sandSteps", sand); swappedNow = false; }
    }
    public static class OfficeWharfApi
    {
        public static int[] Standing() => Office.Houses.Where(OfficeWharves.Standing).ToArray();
        public static int Port(int house) { var p = OfficeWharves.Standing(house) ? Office.PortOf(house) : null; return p ? p.portIndex : -1; }
        public static GameObject Documents(int house) => OfficeWharves.Documents(house);
    }

    internal static class WharfYardReleasePatch
    {
        private static bool warned;
        internal static void Prefix(Shipyard __instance, out GameObject __state) => __state = OfficeWharves.IsYard(__instance) ? __instance.GetCurrentBoat() : null;
        internal static void Postfix(Shipyard __instance, GameObject __state, bool __runOriginal)
        {
            if (!__runOriginal || !__state || __instance.GetCurrentBoat()) return;
            try
            {
                var manager = FloatingOriginManager.instance;
                if (FloatingOriginManager.ShiftingThisFrame || manager && Fields.Get<bool>(manager, "shifting")) return;
                var shifting = __state.GetComponent<ShiftingRigidbody>(); var probes = __state.GetComponent<Crest.BoatProbes>();
                if (!shifting || !shifting.gameObject.activeInHierarchy || !shifting.IsShifting() && !(probes && probes.dontUpdateVelocity)) return;
                shifting.RestoreMomentum();
                Plugin.Log.LogInfo("Trade office: a ship let go from a wharf yard still held a world shift's flags; given back the game's way (RestoreMomentum).");
            }
            catch (Exception e) { if (!warned) { warned = true; Plugin.Log.LogWarning("Trade office: a wharf yard's release check failed: " + e.Message); } }
        }
    }

    [HarmonyPatch(typeof(Shipyard), nameof(Shipyard.UpdateOrder), new[] { typeof(bool) })] internal static class WharfYardPricePatch
    {
        private static bool warned, failed;
        [HarmonyPriority(Priority.Last)]
        static void Postfix(Shipyard __instance, bool __runOriginal)
        {
            if (!__runOriginal) return; bool wharf = OfficeWharves.IsYard(__instance);
            double part = wharf ? 1 : FleetTraderEntry.Council.Boon(MarketEntry.Reputations.Location(__instance, __instance.region), Rules.SeatCarpenter) / 100; if (!(part > 0)) return;
            try
            {
                var ui = ShipyardUI.instance ? ShipyardUI.instance.shipyardOrderText : null; if (!ui) return;
                var lines = Fields.Get<List<string>>(ui, "lines"); var changed = new List<string[]>();
                int off = Rules.CutLines(lines, wharf ? Rules.WharfFreeLines : Rules.CouncilYardLines, part, changed, out int whole);
                if (whole != 0 && Fields.Get<int>(__instance, "currentOrderTotal") == 0) return;
                if (wharf && !warned && (__instance.IncludeHullCleaning() || __instance.IncludeRepair()) && !lines.Any(l => l != null && (l.EndsWith(": hull cleaning", StringComparison.Ordinal) || l.EndsWith(": hull repair", StringComparison.Ordinal))))
                { warned = true; Plugin.Log.LogWarning("Trade office: a wharf yard's order has no hull cleaning or repair line to make free (another mod changed the order?); charged as the order says."); }
                if (off == 0) return;
                int total = Fields.Get<int>(__instance, "currentOrderTotal") - off;
                Fields.Set(__instance, "currentOrderTotal", total);
                string coin = PlayerGold.GetCurrencyName(__instance.region), text = Fields.Get<string>(__instance, "currentOrderText") ?? "";
                foreach (var c in changed) { int at = text.LastIndexOf(c[0], StringComparison.Ordinal); if (at >= 0) text = text.Substring(0, at) + c[1] + text.Substring(at + c[0].Length); }
                int tail = text.LastIndexOf("\n\n TOTAL: ", StringComparison.Ordinal); if (tail >= 0) text = text.Substring(0, tail);
                Fields.Set(__instance, "currentOrderText", text + "\n\n TOTAL: " + total + " " + coin);
                ui.SetTotalLine(Rules.OrderTotalLine(total, coin));
                ui.DisplayCurrentText();
            }
            catch (Exception e) { if (!failed) { failed = true; Plugin.Log.LogWarning("Trade office: a wharf yard's free order not applied (charged as the order says): " + e); } }
        }
    }

    [HarmonyPatch(typeof(Shipyard), "Awake")] internal static class WharfYardCopyPatch
    {
        private static bool failed;
        [HarmonyPriority(Priority.First)]
        static void Prefix(Shipyard __instance)
        {
            try { if (__instance) WharfYardLists.Seen(__instance); }
            catch (Exception e) { if (!failed) { failed = true; Plugin.Log.LogWarning("Trade office: a shipyard's lists not compared with the wharf's (the wharf keeps its list): " + e); } }
        }
    }

    [HarmonyPatch(typeof(SaveableObject), "Load")] internal static class WharfRopeLoadPatch
    {
        private static bool failed;
        static void Postfix(SaveableObject __instance, SaveObjectData __0)
        {
            if (!__0.extraSetting || __0.extraValue != 0f) return;
            try { var rope = __instance.GetComponent<PickupableBoatMooringRope>(); if (rope) WharfMooring.TiedByLoad(rope, __0); }
            catch (Exception e) { if (!failed) { failed = true; Plugin.Log.LogWarning("Trade office: a rope the load tied not noted (it stays as the game tied it): " + e); } }
        }
    }

    [HarmonyPatch(typeof(PickupableBoatMooringRope), "MoorTo")] internal static class WharfRopeLengthPatch
    {
        static void Prefix(PickupableBoatMooringRope __instance, GPButtonDockMooring __0, out float __state) => __state = WharfMooring.SavedLength(__instance, __0);
        [HarmonyPriority(Priority.First)] static void Postfix(PickupableBoatMooringRope __instance, float __state) { if (__state > 0f) WharfMooring.KeepLength(__instance, __state); }
    }

    [DefaultExecutionOrder(1000)]
    public sealed class WharfLadder : MonoBehaviour
    {
        internal Vector3 inward; internal cakeslice.Outline[] lower; private cakeslice.Outline own;
        private void LateUpdate()
        {
            if (lower == null || lower.Length == 0) return;
            if (!own) own = GetComponent<cakeslice.Outline>(); if (!own) return;
            foreach (var o in lower)
                if (o) { if (o.color != own.color) o.color = own.color; if (o.enabled != own.enabled) o.enabled = own.enabled; }
        }
    }
    [HarmonyPatch(typeof(BoatLadder), nameof(BoatLadder.OnActivate), new Type[0])] internal static class WharfLadderLiftPatch
    {
        static void Postfix(BoatLadder __instance, bool __runOriginal)
        {
            if (!__runOriginal) return;
            var mark = __instance ? __instance.GetComponent<WharfLadder>() : null; if (!mark || mark.inward == Vector3.zero) return;
            var pc = GameObject.FindWithTag("PlayerController"); if (!pc || !pc.transform.parent || pc.transform.parent.gameObject.name != "_shifting world") return;
            var cc = pc.GetComponent<CharacterController>(); bool on = cc && cc.enabled; if (cc) cc.enabled = false;
            pc.transform.position += mark.inward * WharfSpots.LadderInward;
            if (cc) cc.enabled = on;
        }
    }
    public sealed class ClerkGuard : MonoBehaviour
    {
        internal OfficeSite site; internal Transform model; internal HashSet<Transform> kept;
        internal Mesh[] area; internal GameObject[] holders; internal Mesh whole;
        internal string look; internal int outfit = -1;
        private int frames;
        private void Update()
        {
            if (!model) { Destroy(this); return; }
            if (++frames >= 3) enabled = false;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t && !kept.Contains(t) && t.parent && kept.Contains(t.parent)) { Plugin.Log.LogInfo("Trade office: " + t.name + " taken off the clerk (another mod's)."); Destroy(t.gameObject); }
            foreach (var m in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (m && m.GetType().Name == "NPCHitTalker") { if (m.gameObject == model.gameObject) Destroy(m); else Destroy(m.gameObject); }
            VisibleTraderEntry.TraderOutfits.OwnClothes(model);
            if (frames == 1 && site) site.Dress(model);
            else if (frames == 1 && !ClerkLook.Apply(model, look) && outfit >= 0) VisibleTraderEntry.TraderOutfits.DressWhole(model, outfit);
            if (frames == 2 && site) site.FitClerkArea();
            if (frames == 3) whole = VisibleTraderEntry.TraderOutfits.Merge(model);
        }
        private void OnDestroy() { ClerkLook.Release(gameObject); if (area != null) foreach (var m in area) if (m) Destroy(m); if (whole) Destroy(whole); }
    }

    public sealed class ClerkTalk : MonoBehaviour
    {
        internal OfficeSite site;
        internal static readonly string[] Greetings = Rules.ClerkGreetings[Rules.StageHappy];
        internal const float Leave = 4.5f;
        private readonly List<KeyValuePair<string, string>> lines = new List<KeyValuePair<string, string>>();
        private int line; private bool fallback; private float timer;
        private GameObject ui; private TextMesh npcText, buttonText; private Transform bubble, bubbleGfx, buttonGfx;
        private Vector3 bubbleAt, bubbleScale, buttonScale, atPos, atScale = Vector3.one; private Quaternion atTurn = Quaternion.identity; private float baseW, baseH, margin = .2f, buttonW;
        internal bool Showing => ui && ui.activeSelf;
        internal string Text => npcText ? npcText.text : null;
        internal string Reply => buttonText ? buttonText.text : null;
        internal bool Fallback => fallback;
        private void Update()
        {
            if (ui && ui.activeSelf && Refs.observerMirror) ui.transform.rotation = Refs.observerMirror.transform.rotation;
            if (!Showing || (timer -= Time.unscaledDeltaTime) > 0) return; timer = .2f;
            var player = Refs.charController ? Refs.charController.transform.position : (Camera.main ? Camera.main.transform.position : transform.position + Vector3.one * 99f);
            var flat = player - transform.position; float d = new Vector2(flat.x, flat.z).magnitude, h = Mathf.Abs(flat.y);
            if (d > Leave || h > 3f) Close();
        }
        internal void Clicked() { if (Showing) Click(); else Begin(); }
        private void Compose()
        {
            lines.Clear();
            int house = site ? site.house : 0, coin = Office.Coin(house), region = Office.Region(house);
            if (Office.Wages(house) > 0)
            {
                lines.Add(new KeyValuePair<string, string>("Forgive me, Boss, but my wages are owed: " + Office.Wages(house).ToString("N0") + " " + PlayerGold.GetCurrencyName(coin) + ". The treasury ran dry. You can settle them at the office's papers.", "I'll see to it."));
                return;
            }
            string warning = OfficeFleet.ClerkWarning(region);
            if (warning != null) lines.Add(new KeyValuePair<string, string>(warning, Rules.ClerkWarnReply));
            var greetings = Rules.ClerkGreetingsOf(OfficeFleet.ClerkStage(region));
            lines.Add(new KeyValuePair<string, string>(greetings[UnityEngine.Random.Range(0, greetings.Length)], "Let me hear it."));
            int port = site && site.Port ? site.Port.portIndex : -1;
            string left = null, expected = null;
            if (port >= 0) TraderEntry.Fleet.ClerkShips(port, out left, out expected);
            if (left == null && expected == null) lines.Add(new KeyValuePair<string, string>("The harbour has been quiet, Boss. No trader news today.", "Any word of demand?"));
            else
            {
                if (left != null) lines.Add(new KeyValuePair<string, string>(left, expected != null ? "Go on." : "Any word of demand?"));
                if (expected != null) lines.Add(new KeyValuePair<string, string>(expected, "Any word of demand?"));
            }
            var told = port >= 0 ? DemandEntry.Demand.News(port) : null;
            var here = port >= 0 && Port.ports != null && port < Port.ports.Length ? Port.ports[port] : null;
            var there = told != null && told.demand >= 0 && told.demand < Port.ports.Length ? Port.ports[told.demand] : null;
            var maker = told != null && told.producer >= 0 && told.producer < Port.ports.Length ? Port.ports[told.producer] : null;
            if (told == null || !here || !there || !maker) { lines.Add(new KeyValuePair<string, string>("No shortages of note at present, Boss.", "Thank you.")); return; }
            DemandEntry.Demand.Hear(told);
            var g = PrefabsDirectory.instance ? PrefabsDirectory.instance.GetGood(told.good) : null; string good = g ? g.name : "goods";
            bool local = there.region == here.region, makerLocal = maker.region == here.region;
            lines.Add(new KeyValuePair<string, string>(local ? "Our correspondents report that " + there.GetPortName() + " is in want of " + good + ", Boss. Whoever brings it will be paid handsomely."
                : "All is well in this region, Boss. But " + there.GetPortName() + " in " + BookUI.RegionName((int)there.region) + " reports a grave shortage of " + good + ".", "Where might such goods be had?"));
            lines.Add(new KeyValuePair<string, string>(makerLocal ? maker.GetPortName() + ", close by, holds more " + good + " than its merchants can sell, Boss."
                : "You would have to sail for it, Boss: " + maker.GetPortName() + " in " + BookUI.RegionName((int)maker.region) + " is selling " + good + " at a low price.", "How old is this news?"));
            int days = Math.Max(0, GameState.day - told.startDay);
            lines.Add(new KeyValuePair<string, string>(days + (days == 1 ? " day" : " days") + ", Boss. I would advise haste.", "Thank you."));
        }
        private void Begin()
        {
            if (!site || !Office.Live(site.house)) return;
            Compose(); line = 0;
            if (!Build()) return;
            ui.SetActive(true); Place(); Say();
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.smallPop, .75f, 1f);
        }
        internal void Close() { if (ui) ui.SetActive(false); }
        internal void Click()
        {
            if (!Showing) return;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUISound(UISounds.smallPop, .75f, 1f);
            if (line >= lines.Count - 1) { Close(); return; }
            line++; Say();
        }
        private void Say()
        {
            var l = lines[Mathf.Clamp(line, 0, lines.Count - 1)];
            npcText.text = Rules.Wrap(l.Key, fallback ? 30 : LoanEntry.LoanTutorial.WrapWidth); buttonText.text = l.Value;
            Fit(); Clear();
        }
        private bool Build()
        {
            if (ui && (fallback == !LoanEntry.LoanTutorial.HasTemplate)) return npcText && buttonText;
            if (ui) { Destroy(ui); ui = null; }
            fallback = !LoanEntry.LoanTutorial.HasTemplate;
            if (!fallback)
            {
                atPos = LoanEntry.LoanTutorial.TemplatePos; atTurn = LoanEntry.LoanTutorial.TemplateTurn; atScale = LoanEntry.LoanTutorial.TemplateScale;
                ui = Instantiate(LoanEntry.LoanTutorial.Template, transform, false); ui.name = "clerk talk";
                ui.transform.localPosition = atPos; ui.transform.localRotation = atTurn; ui.transform.localScale = atScale;
                var hook = ui.GetComponentInChildren<GPButtonInterface>(true);
                buttonGfx = hook ? hook.transform : null;
                var texts = ui.GetComponentsInChildren<TextMesh>(true);
                buttonText = buttonGfx ? texts.FirstOrDefault(t => t.transform.parent == buttonGfx.parent) : null;
                npcText = texts.FirstOrDefault(t => t != buttonText);
                bubble = npcText ? npcText.transform.parent : null;
                bubbleGfx = bubble ? bubble.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.GetComponent<TextMesh>()).Select(r => r.transform).FirstOrDefault() : null;
                if (hook) { hook.gameObject.AddComponent<ClerkTalkButton>().owner = this; hook.onActivateInterface = hook.gameObject; }
                if (buttonGfx) buttonGfx.parent.gameObject.SetActive(true);
                if (bubble) bubbleAt = bubble.localPosition;
                if (bubbleGfx) { bubbleScale = bubbleGfx.localScale; baseW = Across(bubbleGfx, Vector3.right) * 2; baseH = Across(bubbleGfx, Vector3.up) * 2; }
                if (buttonGfx) { buttonScale = buttonGfx.localScale; buttonW = Across(buttonGfx, Vector3.right) * 2; }
                margin = npcText ? Mathf.Max(.05f, baseH - Size(npcText, npcText.text).y) : .2f;
            }
            else
            {
                var b = site ? LoanEntry.Pledges.Find(site.house) : null; var sale = b ? Fields.Get<GameObject>(b, "purchaseUI") : null;
                if (!sale) return false;
                bool was = sale.activeSelf; sale.SetActive(false);
                try { ui = Instantiate(sale, transform, false); } finally { sale.SetActive(was); }
                ui.name = "clerk talk (sign)"; ui.SetActive(false);
                var buy = ui.GetComponentInChildren<GPButtonPurchaseBoat>(true); if (!buy) { Destroy(ui); ui = null; return false; }
                var plate = buy.gameObject; DestroyImmediate(buy);
                foreach (var o in ui.GetComponentsInChildren<cakeslice.Outline>(true)) DestroyImmediate(o);
                var a = plate.AddComponent<LoanAction>(); a.action = Click; a.lookText = "";
                var texts = ui.GetComponentsInChildren<TextMesh>(true);
                buttonText = texts.FirstOrDefault(t => t.transform.parent == plate.transform.parent);
                npcText = texts.FirstOrDefault(t => t != buttonText);
                if (npcText) { var fit = npcText.gameObject.AddComponent<LoanTextFit>(); fit.originalScale = npcText.transform.localScale; fit.maxWidth = .55f; }
                if (buttonText) { var fit = buttonText.gameObject.AddComponent<LoanTextFit>(); fit.originalScale = buttonText.transform.localScale; fit.maxWidth = .30f; }
                atPos = new Vector3(0f, 1.55f, 0f); atTurn = Quaternion.identity;
                var ws = sale.transform.lossyScale * 1.6f; var ps = transform.lossyScale; atScale = new Vector3(ws.x / ps.x, ws.y / ps.y, ws.z / ps.z);
                ui.transform.localScale = atScale; bubbleGfx = buttonGfx = null;
            }
            if (!npcText || !buttonText) { Plugin.Log.LogWarning("Trade office: the clerk's speech has no texts."); return false; }
            if (fallback) Plugin.Log.LogWarning("Trade office: the clerk speaks in a copy of the house's sign (no tavern bubble was taken at the start menu).");
            else Plugin.Log.LogInfo("Trade office: the clerk speaks in the tavern's speech bubble.");
            return true;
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
        private void Fit()
        {
            if (bubbleGfx && baseW > 0 && baseH > 0)
            {
                var need = Size(npcText, npcText.text);
                float w = Mathf.Max(baseW, need.x / .85f), hh = Mathf.Max(baseH, need.y + margin);
                bubbleGfx.localScale = new Vector3(bubbleScale.x * w / baseW, bubbleScale.y * hh / baseH, bubbleScale.z);
                bubble.localPosition = bubbleAt + Vector3.up * (hh - baseH) / 2f;
            }
            if (buttonGfx && buttonW > 0)
            {
                float w = Mathf.Max(buttonW, Size(buttonText, buttonText.text).x / .85f);
                buttonGfx.localScale = new Vector3(buttonScale.x * w / buttonW, buttonScale.y, buttonScale.z);
            }
        }
        private Vector3 placed;
        private void Place()
        {
            var player = Refs.charController ? Refs.charController.transform.position : transform.position + transform.forward;
            var flat = Vector3.ProjectOnPlane(player - transform.position, transform.up); float d = flat.magnitude;
            var at = transform.position + (d > .01f ? flat / d : transform.forward) * Mathf.Clamp(d - 1.5f, 0f, 1.6f);
            var local = transform.InverseTransformPoint(at);
            ui.transform.localPosition = placed = new Vector3(local.x, atPos.y, local.z);
        }
        private static readonly Vector2[] Moves = Enumerable.Range(-10, 21).SelectMany(x => Enumerable.Range(0, 5).Select(y => new Vector2(x * .1f, -y * .1f)))
            .OrderBy(v => v.sqrMagnitude).ThenBy(v => -v.y).ToArray();
        private void Clear()
        {
            ui.transform.localPosition = placed;
            var cam = Camera.main; var eye = cam ? cam.transform.position : transform.position + transform.forward * 2f + Vector3.up * 1.5f;
            var facing = Quaternion.LookRotation(ui.transform.position - eye, Vector3.up);
            ui.transform.rotation = facing;
            Vector3 start = ui.transform.position, across = facing * Vector3.right;
            foreach (var move in Moves)
            {
                ui.transform.position = start + across * move.x + Vector3.up * move.y;
                if (!Blocked()) return;
            }
            ui.transform.position = start;
        }
        private bool Blocked()
        {
            foreach (var part in new[] { bubbleGfx, buttonGfx })
            {
                var mesh = part ? part.GetComponent<MeshFilter>() : null; if (!mesh || !mesh.sharedMesh) continue;
                var b = mesh.sharedMesh.bounds; var s = Vector3.Scale(b.extents, part.lossyScale);
                var half = new Vector3(Mathf.Max(Mathf.Abs(s.x), .03f), Mathf.Max(Mathf.Abs(s.y), .03f), Mathf.Max(Mathf.Abs(s.z), .03f));
                foreach (var c in Physics.OverlapBox(part.TransformPoint(b.center), half, part.rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(transform) && !(c.attachedRigidbody && !c.attachedRigidbody.isKinematic) && !c.CompareTag("Player") &&
                        !(Refs.charController && c.transform.IsChildOf(Refs.charController.transform))) return true;
            }
            return false;
        }
    }
    internal static class ClerkPlacer
    {
        private static OfficeSite site; private static Vector3 fromPos; private static Quaternion fromTurn; private static float started; private static bool valid;
        private static float yaw = float.NaN;
        private static bool swallow;
        internal static bool Active => site;
        internal static bool Valid => valid;
        internal static OfficeSite Site => site;
        internal static float Yaw => yaw;
        internal static bool Holds => swallow || !ReferenceEquals(site, null) && site;
        internal static readonly InputName[] Taken = { InputName.PickUp, InputName.Activate, InputName.RotateH, InputName.RotateV };
        internal static KeyCode Key(InputName input)
        {
            var k = GameInput.GetKeyCode(input, false, false);
            return k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6 ? KeyCode.None : k;
        }
        private static string Name(InputName input) { var k = Key(input); return k == KeyCode.None ? null : k.ToString(); }
        private static bool Down(InputName input) { var k = Key(input); return k != KeyCode.None && Input.GetKeyDown(k); }
        private static bool Held(InputName input) { var k = Key(input); return k != KeyCode.None && Input.GetKey(k); }
        private static bool AnyHeld()
        {
            foreach (var input in Taken)
                foreach (var k in new[] { GameInput.GetKeyCode(input, false, false), GameInput.GetKeyCode(input, true, false), GameInput.GetKeyCode(input, false, true) })
                    if (k != KeyCode.None && Input.GetKey(k)) return true;
            return false;
        }
        internal static bool Lets(InputName input, ref bool result)
        {
            if (!Holds || Array.IndexOf(Taken, input) < 0) return true;
            result = false; return false;
        }
        internal static void Begin(OfficeSite s, GoPointerButton from = null)
        {
            if (!s || !s.Clerk) return;
            site = s; fromPos = s.Clerk.transform.localPosition; fromTurn = s.Clerk.transform.localRotation; started = Time.unscaledTime; valid = false; yaw = float.NaN;
            if (from) from.Unclick();
            Notice.ShowFor(Rules.ClerkMoveHint(Name(InputName.Activate), Name(InputName.PickUp), Name(InputName.RotateH), Name(InputName.RotateV)), Rules.ClerkMoveHintSeconds);
        }
        internal static bool Aim(Ray ray, out Vector3 point, out string why)
        {
            point = Vector3.zero; why = null;
            var clerk = site ? site.Clerk : null;
            var hits = Physics.RaycastAll(ray, 8f, ~0, QueryTriggerInteraction.Ignore).Where(h => !(clerk && h.collider.transform.IsChildOf(clerk.transform)) &&
                !(Refs.charController && h.collider.transform.IsChildOf(Refs.charController.transform)) && !h.collider.CompareTag("Player")).OrderBy(h => h.distance).ToArray();
            if (hits.Length == 0) { why = "nothing there"; return false; }
            var hit = hits[0]; point = hit.point;
            if (hit.normal.y < .7f) why = "not level ground";
            else if (hit.collider.GetComponentInParent<BoatRefs>() || hit.collider.GetComponentInParent<ItemRigidbody>() || hit.collider.GetComponentInParent<ShipItem>()) why = "not on a ship or an item";
            else if (site && hit.collider.transform.IsChildOf(site.transform)) why = "not on the office's table";
            else if (hit.point.y < .3f) why = "not in the sea";
            else { var b = site ? LoanEntry.Pledges.Find(site.house) : null; if (!b || (b.transform.position - hit.point).magnitude > 150f) why = "too far from the office"; }
            return why == null;
        }
        internal static void Tick()
        {
            if (!site) { if (swallow && !AnyHeld()) swallow = false; return; }
            var clerk = site.Clerk; var cam = Camera.main;
            if (!clerk || !cam || !GameState.playing || !Office.Live(site.house)) { Cancel(); return; }
            valid = Aim(new Ray(cam.transform.position, cam.transform.forward), out var point, out var why);
            if (valid)
            {
                clerk.transform.position = point;
                if (float.IsNaN(yaw)) { var face = cam.transform.position - point; face.y = 0f; if (face.sqrMagnitude > .01f) clerk.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up); }
            }
            int turn = (Held(InputName.RotateV) ? 1 : 0) - (Held(InputName.RotateH) ? 1 : 0);
            if (turn != 0) { if (float.IsNaN(yaw)) yaw = clerk.transform.eulerAngles.y; yaw = Rules.ClerkTurn(yaw, turn, Time.unscaledDeltaTime); }
            if (!float.IsNaN(yaw)) clerk.transform.rotation = Rules.ClerkFacing(yaw);
            if (Time.unscaledTime - started < .3f) return;
            if (Input.GetMouseButtonDown(0) || Down(InputName.Activate)) { if (valid) Place(); else Notice.Show("He can't stand there: " + why); }
            else if (Input.GetMouseButtonDown(1) || Down(InputName.PickUp)) Cancel();
        }
        internal static void Turn(float degrees)
        {
            if (!site || !site.Clerk) return;
            if (float.IsNaN(yaw)) yaw = site.Clerk.transform.eulerAngles.y;
            yaw = Rules.ClerkTurn(yaw, Math.Sign(degrees), Math.Abs(degrees) / Rules.ClerkTurnRate); site.Clerk.transform.rotation = Rules.ClerkFacing(yaw);
        }
        internal static void Place()
        {
            if (!site) return;
            site.SaveClerkSpot(); Notice.Show("The clerk stands here now");
            Plugin.Log.LogInfo("Trade office: the " + LoanEntry.Pledges.Name(site.house) + "'s clerk moved to " + site.Clerk.transform.localPosition + ", facing " +
                site.Clerk.transform.eulerAngles.y.ToString("0") + " degrees (island-local).");
            site = null; swallow = true;
        }
        internal static void Cancel()
        {
            if (site && site.Clerk) { site.Clerk.transform.localPosition = fromPos; site.Clerk.transform.localRotation = fromTurn; }
            if (site) { Notice.Show("The clerk stays where he was"); swallow = true; }
            site = null;
        }
    }

    internal static class ClerkLook
    {
        internal const string Guid = "com.diamondminer99.playermodel";
        private static bool tried; private static Type model, appearance, screen, menu, body; private static PropertyInfo consumed;
        private static int editingHouse; private static bool editingKeeper;
        private static string Who(bool keeper) => keeper ? "the wharfmaster's" : "the clerk's";
        private static string[] Looks(OfficeState st, bool keeper) => keeper ? st.keeperLook ?? (st.keeperLook = new string[Office.SlotCount(st)]) : st.clerkLook ?? (st.clerkLook = new string[Office.SlotCount(st)]);
        private static bool Find()
        {
            if (tried) return model != null && appearance != null && screen != null;
            tried = true;
            if (!Content.ModLoaded(Guid)) return false;
            model = VisibleTraderEntry.FleetCompat.TypeOf("SailwindPlayerModel.PlayerModel"); appearance = VisibleTraderEntry.FleetCompat.TypeOf("SailwindPlayerModel.PlayerAppearance");
            screen = VisibleTraderEntry.FleetCompat.TypeOf("SailwindPlayerModel.CharacterScreen"); menu = VisibleTraderEntry.FleetCompat.TypeOf("SailwindPlayerModel.ModPauseMenu"); body = VisibleTraderEntry.FleetCompat.TypeOf("SailwindPlayerModel.BodyTemplate");
            if (screen != null) consumed = AccessTools.Property(screen, "ConsumedPauseKeyThisFrame");
            bool ok = model != null && appearance != null && screen != null && AccessTools.Property(model, "LocalAppearance") != null && AccessTools.Method(appearance, "Serialize") != null && AccessTools.Method(screen, "Open") != null;
            if (!ok) { Plugin.Log.LogWarning("Trade office: Player Model is loaded, but its members aren't as expected; the clerk's look can't be edited."); model = null; }
            return ok;
        }
        internal static bool Available => Find();
        private static object Local { get => AccessTools.Property(model, "LocalAppearance").GetValue(null, null); set => AccessTools.Property(model, "LocalAppearance").SetValue(null, value, null); }
        private static string Serialize(object a) => (string)AccessTools.Method(appearance, "Serialize").Invoke(a, null);
        private static object Deserialize(string s) => AccessTools.Method(appearance, "Deserialize", new[] { typeof(string) }).Invoke(null, new object[] { s });
        private static PropertyInfo isOpen; private static bool isOpenLooked;
        internal static bool ScreenOpen
        {
            get
            {
                if (!Find()) return false;
                if (!isOpenLooked) { isOpen = AccessTools.Property(screen, "IsOpen"); isOpenLooked = true; }
                return (bool)isOpen.GetValue(null, null);
            }
        }
        internal static bool KeyTaken => Find() && (ScreenOpen || consumed != null && (bool)consumed.GetValue(null, null));
        internal static string Edit(OfficeSite s)
        {
            if (!Find()) return "Needs the Player Model mod";
            if (editingHouse != 0) return "Already editing";
            if (!s || !s.Clerk) return "No clerk here";
            return Open(s.house, false);
        }
        internal static string EditKeeper(int house)
        {
            if (!Find()) return "Needs the Player Model mod";
            if (editingHouse != 0) return "Already editing";
            if (!OfficeWharves.Standing(house)) return "No wharf here";
            return Open(house, true);
        }
        private static string Open(int house, bool keeper)
        {
            try
            {
                var st = Office.State; string mine = Serialize(Local); st.playerLook = mine;
                Local = Deserialize(Looks(st, keeper)[Office.Slot(house)] ?? mine);
                AccessTools.Method(screen, "Open").Invoke(null, null);
                if (!ScreenOpen) { Restore(); return "Player Model's screen didn't open"; }
                editingHouse = house; editingKeeper = keeper;
                Plugin.Log.LogInfo("Trade office: " + Who(keeper) + " look opened in Player Model's screen.");
                return null;
            }
            catch (Exception e) { Restore(); Plugin.Log.LogWarning("Trade office: Player Model's screen not opened: " + (e.InnerException ?? e).Message); return "Player Model's screen didn't open"; }
        }
        internal static void Tick()
        {
            if (editingHouse == 0) { if (World.Ready && World.State?.office?.playerLook != null && Find()) Restore(); return; }
            if (ScreenOpen) return;
            int house = editingHouse; bool keeper = editingKeeper; editingHouse = 0;
            try
            {
                string edited = Serialize(Local); Restore();
                Looks(Office.State, keeper)[Office.Slot(house)] = edited;
                var hide = menu != null ? AccessTools.Method(menu, "Hide") : null; if (hide != null) hide.Invoke(null, null);
                Plugin.Log.LogInfo("Trade office: " + Who(keeper) + " look saved from Player Model's screen; the player's own look put back.");
            }
            catch (Exception e) { Restore(); Plugin.Log.LogWarning("Trade office: " + Who(keeper) + " look not read back: " + (e.InnerException ?? e).Message); return; }
            try
            {
                if (keeper) WharfKeeper.RemakeKeeper(house);
                else { var s = OfficeSites.Site(house); if (s && s.Clerk) s.RemakeClerk(); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: " + Who(keeper) + " look saved, but he wasn't made again wearing it: " + (e.InnerException ?? e).Message); }
        }
        private static void Restore()
        {
            var st = World.State?.office; if (st?.playerLook == null || !Find()) return;
            try { Local = Deserialize(st.playerLook); st.playerLook = null; }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: the player's look not put back: " + (e.InnerException ?? e).Message); }
        }
        internal static bool Apply(Transform modelRoot, string look)
        {
            if (!Find() || string.IsNullOrEmpty(look) || !modelRoot) return false;
            var cc = modelRoot.GetComponentInChildren<PsychoticLab.CharacterCustomizer>(true); if (!cc) return false;
            try
            {
#pragma warning disable SW005
                var ensure = body != null ? AccessTools.Method(body, "Ensure") : null; if (ensure != null) ensure.Invoke(null, null);
                try { AccessTools.Method(typeof(PsychoticLab.CharacterCustomizer), "BuildLists")?.Invoke(cc, null); }
                catch (Exception e) { Plugin.Log.LogWarning("Trade office: the NPC's part lists not made again for Player Model's look: " + (e.InnerException ?? e).Message); }
                var shared = body != null ? AccessTools.Property(body, "SharedMaterial")?.GetValue(null, null) as Material : null;
                if (shared) cc.mat = shared;
                AccessTools.Method(appearance, "ApplyLive", new[] { typeof(PsychoticLab.CharacterCustomizer) }).Invoke(Deserialize(look), new object[] { cc });
#pragma warning restore SW005
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trade office: Player Model's look not put on the NPC: " + (e.InnerException ?? e).Message); return false; }
        }
        internal static void Release(GameObject clerk)
        {
            if (!clerk || !Find()) return;
            try { var m = AccessTools.Method(appearance, "ReleaseOwnedMaterial", new[] { typeof(GameObject) }); if (m != null) m.Invoke(null, new object[] { clerk }); } catch (Exception) { }
        }
    }

    public sealed class ClerkTextAt : MonoBehaviour { internal Transform at; }
    internal static class ClerkLookTextPatch
    {
        internal static void Postfix(LookUI __instance, GoPointerButton button)
        {
            var c = button ? button.GetComponent<ClerkTextAt>() : null; if (!c || !c.at) return;
            __instance.transform.position = c.at.position;
            if (Camera.main) __instance.transform.LookAt(Camera.main.transform);
        }
    }

    internal sealed class ClerkTalkButton : MonoBehaviour, IGPButton
    {
        internal ClerkTalk owner;
        public void Activate() { if (owner) owner.Click(); }
    }

    public sealed class OfficeBox : MonoBehaviour
    {
        internal int house;
        internal static Component Opening;
        internal static int HouseOf(Component c) { var b = c ? c.GetComponent<OfficeBox>() : null; return b ? b.house : 0; }
    }

    [HarmonyPatch(typeof(GameInput), nameof(GameInput.GetKeyDown))] internal static class ClerkMoveKeyDownPatch
    { static bool Prefix(InputName inputName, ref bool __result) => ClerkPlacer.Lets(inputName, ref __result); }
    [HarmonyPatch(typeof(GameInput), nameof(GameInput.GetKey))] internal static class ClerkMoveKeyPatch
    { static bool Prefix(InputName inputName, ref bool __result) => ClerkPlacer.Lets(inputName, ref __result); }
    [HarmonyPatch(typeof(GameInput), nameof(GameInput.GetKeyUp))] internal static class ClerkMoveKeyUpPatch
    { static bool Prefix(InputName inputName, ref bool __result) => ClerkPlacer.Lets(inputName, ref __result); }
    internal static class OfficeEscapePatch
    {
        internal static bool Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.F10) && !Input.GetKeyDown(KeyCode.JoystickButton6)) return true;
            if (ClerkPlacer.Active) { ClerkPlacer.Cancel(); return false; }
            if (ClerkLook.KeyTaken) return true;
            if (!GameState.playing || GameState.currentlyLoading || GameState.currentShipyard) return true;
            return !OfficeBookEntry.OfficeBookUI.Escape() && !OfficeItemsPage.Escape();
        }
    }

    public sealed class OfficeTreasuryPage : MonoBehaviour
    {
        private CurrencyExchangeUI ui; private LoanAction tab; private int house; private bool ready;
        internal static OfficeTreasuryPage For(CurrencyExchangeUI ui) { var p = ui.GetComponent<OfficeTreasuryPage>(); if (!p) { p = ui.gameObject.AddComponent<OfficeTreasuryPage>(); p.ui = ui; } return p; }
        internal int House => house;
        private void Build()
        {
            if (ready) return; ready = true;
            var exit = ui.transform.Find("button exit (1)");
            var tabObject = Instantiate(exit.gameObject, ui.transform); tabObject.name = "button treasury tab";
            DestroyImmediate(tabObject.GetComponent<CurrencyExchangeUIButton>());
            foreach (var o in tabObject.GetComponentsInChildren<cakeslice.Outline>(true)) DestroyImmediate(o);
            tabObject.transform.localPosition = new Vector3(-.3521f, .0706f, -.3643f); tabObject.transform.localRotation = new Quaternion(-.706f, .038f, -.038f, .706f);
            tabObject.transform.localScale = new Vector3(1.8253f, 1.0116f, .9607f);
            tab = tabObject.AddComponent<LoanAction>(); tab.action = OpenTreasury; tab.lookText = "Treasury";
            var tabText = tabObject.transform.Find("text").GetComponent<TextMesh>();
            tabText.transform.localPosition = new Vector3(.0376f, -.0069f, -.0196f); tabText.transform.localRotation = new Quaternion(0, 1, 0, 0);
            tabText.transform.localScale = new Vector3(.001658f, .00301f, .0051f); tabText.text = "Treasury";
        }
        internal void Opened(Component chest)
        {
            house = OfficeBox.HouseOf(chest);
            if (house == 0) { if (ready) tab.gameObject.SetActive(false); return; }
            Build();
            tab.gameObject.SetActive(World.Ready && Office.Live(house) && Office.Has(house, OfficeUpgrade.Treasury));
        }
        internal void OpenTreasury()
        {
            if (!World.Ready || house == 0 || !Office.Live(house)) return;
            int h = house;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound();
            ui.CloseUI();
            OfficeBookEntry.OfficeBookUI.Open(h, OfficeBookPage.Treasury);
        }
    }
    internal static class OfficeTreasuryClickPatch
    {
        internal static void Prefix(CurrencyExchangeUIButton __instance)
        {
            if (Fields.Get<object>(__instance, "function").ToString() == "openUI") OfficeBox.Opening = __instance;
        }
        internal static void Finalizer() { OfficeBox.Opening = null; }
    }
    internal static class OfficeTreasuryOpenPatch
    { internal static void Postfix(CurrencyExchangeUI __instance) => OfficeTreasuryPage.For(__instance).Opened(OfficeBox.Opening); }

    internal enum RecordKind { Put = 0, Take = 1, Wages = 2, WagesPaid = 3, TraderWages = 4, Trip = 5, Dismissed = 6, Removed = 7, Lent = 8, Repaid = 9, Given = 10, Severance = 11, Lost = 12, Council = 13, CouncilShare = 14, CouncilTaken = 15, CouncilGold = 16 }
    internal static class OfficeRecords
    {
        internal const int PerRegion = 40;
        internal static readonly string[] Names = { "Deposit", "Withdrawal", "Clerk's wages", "Wages paid", "Traders' wages", "Trip shares", "Ship sold", "Removed: mod missing", "Money lent", "Loans paid back",
            "Money given", "Severance pay", "Ship lost", "Council salaries", "Councilors' shares", "Taken by a councilor", "Alchemist councilor's gold" };
        private static bool Merges(RecordKind k) => k == RecordKind.Wages || k == RecordKind.TraderWages || k == RecordKind.Trip || k == RecordKind.Lent || k == RecordKind.Repaid || k == RecordKind.Council || k == RecordKind.CouncilShare;
        internal sealed class Record { internal int Day, House, Kind, Coin, Amount; }
        internal static void Add(int house, RecordKind kind, int coin, long amount)
        {
            var s = World.State?.office; if (s == null || amount == 0 && kind != RecordKind.Lost) return;
            Sum(s, Office.Region(house), kind, coin, amount);
            int day = GameState.day, n = s.recDay?.Length ?? 0;
            if (s.recHouse == null || s.recKind == null || s.recCoin == null || s.recAmount == null || s.recHouse.Length != n || s.recKind.Length != n || s.recCoin.Length != n || s.recAmount.Length != n) { Clear(s); n = 0; }
            if (Merges(kind))
                for (int i = n - 1; i >= 0 && s.recDay[i] == day; i--)
                    if (s.recHouse[i] == house && s.recKind[i] == (int)kind && s.recCoin[i] == coin) { s.recAmount[i] = Clamp(s.recAmount[i] + amount); return; }
            var all = List(s); all.Add(new Record { Day = day, House = house, Kind = (int)kind, Coin = coin, Amount = Clamp(amount) });
            int region = Office.Region(house), mine = all.Count(r => Office.Region(r.House) == region);
            for (int i = 0; i < all.Count && mine > PerRegion; i++) if (Office.Region(all[i].House) == region) { all.RemoveAt(i--); mine--; }
            Store(s, all);
        }
        private static void Sum(OfficeState s, int region, RecordKind kind, int coin, long amount)
        {
            if (kind != RecordKind.Trip && kind != RecordKind.TraderWages && kind != RecordKind.Wages && kind != RecordKind.WagesPaid && kind != RecordKind.Council && kind != RecordKind.CouncilShare) return;
            var smooth = MarketEntry.Fx.State.smooth; if (region < 0 || coin < 0 || coin >= smooth.Length || !(smooth[coin] > 0)) return;
            Sized(s, region); int day = GameState.day; Roll(s, day);
            if (s.regionFrom[region] <= 0) s.regionFrom[region] = day + 1;
            var sums = kind == RecordKind.Trip ? s.regionShares : kind == RecordKind.TraderWages ? s.regionWages : kind == RecordKind.Council || kind == RecordKind.CouncilShare ? s.regionCouncil : s.regionClerk;
            Rules.SumAdd(sums, region * Rules.SumDays, day, amount / smooth[coin]);
        }
        private static void Sized(OfficeState s, int region)
        {
            int regions = Math.Max(region + 1, Office.TreasuryRegions), n = regions * Rules.SumDays;
            if (s.regionShares == null || s.regionShares.Length < n) Array.Resize(ref s.regionShares, n);
            if (s.regionWages == null || s.regionWages.Length < n) Array.Resize(ref s.regionWages, n);
            if (s.regionClerk == null || s.regionClerk.Length < n) Array.Resize(ref s.regionClerk, n);
            if (s.regionCouncil == null || s.regionCouncil.Length < n) Array.Resize(ref s.regionCouncil, n);
            if (s.regionFrom == null || s.regionFrom.Length < regions) Array.Resize(ref s.regionFrom, regions);
        }
        internal static void Roll(OfficeState s, int day)
        {
            int last = s.regionDay; if (day <= last || s.regionShares == null) return;
            for (int at = 0; at + Rules.SumDays <= s.regionShares.Length; at += Rules.SumDays)
            {
                Rules.SumRoll(s.regionShares, at, last, day);
                if (s.regionWages != null && at + Rules.SumDays <= s.regionWages.Length) Rules.SumRoll(s.regionWages, at, last, day);
                if (s.regionClerk != null && at + Rules.SumDays <= s.regionClerk.Length) Rules.SumRoll(s.regionClerk, at, last, day);
                if (s.regionCouncil != null && at + Rules.SumDays <= s.regionCouncil.Length) Rules.SumRoll(s.regionCouncil, at, last, day);
            }
            s.regionDay = day;
        }
        internal static int Summed(int region, RecordKind kind)
        {
            var s = World.State?.office; if (s == null || region < 0) return 0;
            var sums = kind == RecordKind.Trip ? s.regionShares : kind == RecordKind.TraderWages ? s.regionWages : kind == RecordKind.Wages || kind == RecordKind.WagesPaid ? s.regionClerk :
                kind == RecordKind.Council || kind == RecordKind.CouncilShare ? s.regionCouncil : null;
            return Rules.SumRead(sums, region * Rules.SumDays, s.regionDay, GameState.day);
        }
        internal static int SummedFrom(int region) { var s = World.State?.office; return s?.regionFrom != null && region >= 0 && region < s.regionFrom.Length ? s.regionFrom[region] - 1 : -1; }
        internal static bool Daily(int region, out double shares, out double wages, out double clerk)
        {
            shares = wages = clerk = 0; int from = SummedFrom(region); if (from < 0) return false;
            double days = Rules.SumDaysFrom(from, GameState.day);
            shares = Summed(region, RecordKind.Trip) / days; wages = Summed(region, RecordKind.TraderWages) / days; clerk = Summed(region, RecordKind.Wages) / days;
            return true;
        }
        internal static double DailyCouncil(int region)
        {
            int from = SummedFrom(region); if (from < 0) return 0;
            return Summed(region, RecordKind.Council) / (double)Rules.SumDaysFrom(from, GameState.day);
        }
        internal static List<Record> Of(int region) { var s = World.State?.office; return s == null ? new List<Record>() : Enumerable.Reverse(List(s)).Where(r => Office.Region(r.House) == region).ToList(); }
        internal static void Clear(int region) { var s = World.State?.office; if (s == null) return; Store(s, List(s).Where(r => region >= 0 && Office.Region(r.House) != region).ToList()); }
        private static int Clamp(long v) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, v));
        private static void Clear(OfficeState s) { s.recDay = new int[0]; s.recHouse = new int[0]; s.recKind = new int[0]; s.recCoin = new int[0]; s.recAmount = new int[0]; }
        private static List<Record> List(OfficeState s)
        {
            var l = new List<Record>(); int n = s.recDay?.Length ?? 0;
            if (s.recHouse?.Length != n || s.recKind?.Length != n || s.recCoin?.Length != n || s.recAmount?.Length != n) return l;
            for (int i = 0; i < n; i++) l.Add(new Record { Day = s.recDay[i], House = s.recHouse[i], Kind = s.recKind[i], Coin = s.recCoin[i], Amount = s.recAmount[i] });
            return l;
        }
        private static void Store(OfficeState s, List<Record> l)
        {
            s.recDay = l.Select(r => r.Day).ToArray(); s.recHouse = l.Select(r => r.House).ToArray(); s.recKind = l.Select(r => r.Kind).ToArray();
            s.recCoin = l.Select(r => r.Coin).ToArray(); s.recAmount = l.Select(r => r.Amount).ToArray();
        }
    }

    [HarmonyPatch(typeof(InventoryHotkeys), "Update")] internal static class InventoryHotkeysTypingPatch { static bool Prefix() => !OfficeBookEntry.OfficeBookUI.Typing; }

    public sealed class OfficeItemsPage : MonoBehaviour
    {
        internal static OfficeItemsPage Instance;
        private int house, kind, page, selected = -1, filter = -1, optionPage; private bool picking; private float timer;
        private List<OfficeItems.Entry> items = new List<OfficeItems.Entry>(); private List<string> filters = new List<string>(); private List<int> counts = new List<int>();
        private const int Rows = 7;
        private readonly GameObject[] rowButtons = new GameObject[Rows]; private readonly TextMesh[] rowTexts = new TextMesh[Rows]; private Material rowLook, filterLook;
        private void OnDestroy() { if (filterLook) Destroy(filterLook); }
        private TextMesh pageCount;
        private readonly GameObject[] tabButtons = new GameObject[3]; private Material tabOn, tabOff; private Vector3 localAt, worldAt, tabScale;
        private GameObject details; private TextMesh itemName, soldLabel, sold, atLabel, at, priceLabel, price, have, buyText;
        private static readonly string[] TabNames = { "unique", "regional", "modded" };
        private static readonly string[] PageParts = { "mission button (next", "mission button (previous", "mission button (back)", "mission button (local)", "mission button (world", "text (page count)" };
        internal static bool IsOpen => Instance && Instance.gameObject.activeSelf;
        internal static void Open(int h, int k = 0)
        {
            if (!Office.Working(h, OfficeUpgrade.Items)) return;
            if (!Instance)
            {
                var log = MissionListUI.instance; if (!log) return;
                var go = new GameObject("trade office items page"); go.layer = log.gameObject.layer; go.SetActive(false); go.transform.SetParent(log.transform, false);
                Instance = go.AddComponent<OfficeItemsPage>();
                try { if (!Instance.Build(log)) throw new Exception("the mission list's parts not found"); }
                catch (Exception e) { Plugin.Log.LogWarning("Trade office: the items page not built: " + e.Message); Destroy(go); Instance = null; return; }
            }
            Instance.Show(h, k);
        }
        internal static void Close() { if (IsOpen) Instance.Hide(); }
        internal static bool Escape() { if (!IsOpen) return false; Instance.Hide(); return true; }
        private bool Build(MissionListUI log)
        {
            var listBg = Fields.Get<GameObject>(log, "list"); var buttons = Fields.Get<GameObject>(log, "currentMissionsUI");
            var detailsSrc = Fields.Get<GameObject>(log, "details");
            var local = Fields.Get<GPButtonMissionListWorld>(log, "localButton");
            if (!listBg || !buttons || !detailsSrc || !local) return false;
            tabOn = local.activeMat; tabOff = local.inactiveMat;
            var bg = OfficeUiParts.Clone(listBg, transform, false); bg.name = "items list parchment";
            var list = OfficeUiParts.Clone(buttons, transform, false).transform; list.name = "items list";
            var fourth = OfficeUiParts.Find(list, "mission button (3)"); var fifth = OfficeUiParts.Find(list, "mission button (4)"); if (!fourth || !fifth) return false;
            float step = fourth.localPosition.y - fifth.localPosition.y, extra = step * (Rows - 5), roll = .012f;
            for (int i = 5; i < Rows; i++) { var c = Instantiate(fifth.gameObject, fifth.parent).transform; c.name = "mission button (" + i + ")"; c.localPosition = fifth.localPosition - new Vector3(0, step * (i - 4), 0); }
            for (int i = 0; i < Rows; i++)
            {
                var row = OfficeUiParts.Find(list, i == 0 ? "mission button" : "mission button (" + i + ")"); if (!row) return false;
                rowButtons[i] = row.Find("bg+trigger").gameObject; rowTexts[i] = row.Find("text").GetComponent<TextMesh>();
                int k = i; OfficeUiParts.Action(rowButtons[i], () => PressRow(k), "Look");
            }
            rowLook = rowButtons[0].GetComponent<Renderer>() ? rowButtons[0].GetComponent<Renderer>().sharedMaterial : null;
            if (rowLook) { filterLook = new Material(rowLook) { name = "items filter row" }; if (filterLook.HasProperty("_Color")) filterLook.color = new Color(.7f, .88f, 1f); }
            var bgMesh = bg.GetComponent<MeshFilter>() ? bg.GetComponent<MeshFilter>().sharedMesh : null;
            if (bgMesh && bgMesh.bounds.size.y > 1e-4f)
            {
                var top = new Vector3(0, bgMesh.bounds.max.y, 0); var before = bg.transform.TransformPoint(top); var sc = bg.transform.localScale;
                bg.transform.localScale = new Vector3(sc.x, sc.y * (bgMesh.bounds.size.y + (extra + roll) / Mathf.Max(1e-4f, sc.y)) / bgMesh.bounds.size.y, sc.z);
                bg.transform.position += before - bg.transform.TransformPoint(top);
            }
            var pages = OfficeUiParts.Find(list, "page buttons"); if (!pages) return false; pages.gameObject.SetActive(true);
            foreach (var n in new[] { "mission button (next", "mission button (previous", "mission button (back)", "text (page count)" })
            { var t = OfficeUiParts.FindStart(pages, n); if (t) t.localPosition -= new Vector3(0, extra, 0); }
            pageCount = OfficeUiParts.Find(pages, "text (page count)").GetComponent<TextMesh>();
            OfficeUiParts.Action(OfficeUiParts.FindStart(pages, "mission button (next").Find("bg+trigger").gameObject, () => Turn(1), "Next page");
            OfficeUiParts.Action(OfficeUiParts.FindStart(pages, "mission button (previous").Find("bg+trigger").gameObject, () => Turn(-1), "Previous page");
            var back = OfficeUiParts.FindStart(pages, "mission button (back)");
            OfficeUiParts.Action(back.Find("bg+trigger").gameObject, () => { OfficeUiParts.Click(); int h = house; Hide(); OfficeBookEntry.OfficeBookUI.Open(h, OfficeBookPage.Office); }, "Back to the office");
            var localT = OfficeUiParts.FindStart(pages, "mission button (local)"); var worldT = OfficeUiParts.FindStart(pages, "mission button (world");
            if (!localT || !worldT) return false;
            tabButtons[0] = localT.gameObject; tabButtons[1] = worldT.gameObject; localAt = localT.localPosition; worldAt = worldT.localPosition; tabScale = localT.localScale;
            var pitch = worldAt - localAt; int tabs = 2;
            foreach (var added in pages.Cast<Transform>().Where(t => !PageParts.Any(p => t.name.StartsWith(p, StringComparison.Ordinal))).ToArray())
            {
                if ((added.localPosition - worldAt - pitch).magnitude < pitch.magnitude * .1f) tabs = 3;
                added.gameObject.SetActive(false); Destroy(added.gameObject);
            }
            if (tabs == 3) { localAt += pitch / 4f; worldAt = localAt + pitch * 1.5f; tabScale.x *= 1.5f; }
            tabButtons[2] = Instantiate(worldT.gameObject, worldT.parent); tabButtons[2].name = "items tab (modded)";
            for (int i = 0; i < 3; i++)
            {
                int k = i; var trigger = tabButtons[i].transform.Find("bg+trigger");
                OfficeUiParts.Action(trigger.gameObject, () => { OfficeUiParts.Click(); SetKind(k); }, TabNames[i]);
                var t = tabButtons[i].transform.Find("text").GetComponent<TextMesh>(); t.text = TabNames[i];
            }
            details = OfficeUiParts.Clone(detailsSrc, transform, false); details.name = "items details";
            var d = details.transform;
            foreach (var n in new[] { "map", "map zoomed pos", "bg", "text (coords)", "text (amount)", "text (cargo)", "text (weight)", "text (due)", "static text (1)", "text (distance)", "text (gold per mile)", "text (gold per unit)", "text (liability)", "text (insurance level)",
                                      "EconomyOverhaul category label", "EconomyOverhaul category", "EconomyOverhaul capacity", "EconomyOverhaul capacity origin", "EconomyOverhaul capacity destination", "EconomyOverhaul reputation", "EconomyOverhaul note" })
                foreach (var t in d.GetComponentsInChildren<Transform>(true).Where(x => x.name == n).ToArray()) t.gameObject.SetActive(false);
            var statics = d.GetComponentsInChildren<TextMesh>(true).Where(t => t.name == "static text").ToArray();
            TextMesh S(string start) => statics.FirstOrDefault(t => t.text.TrimStart().StartsWith(start, StringComparison.Ordinal));
            soldLabel = S("Origin"); atLabel = S("Destination"); priceLabel = S("Reward");
            foreach (var t in statics) if (t != soldLabel && t != atLabel && t != priceLabel) t.gameObject.SetActive(false);
            TextMesh V(string n) => OfficeUiParts.Find(d, n)?.GetComponent<TextMesh>();
            itemName = V("text name"); sold = V("text (origin)"); at = V("text (destination)"); price = V("text (total gold)");
            if (!itemName || !sold || !at || !price || !soldLabel || !atLabel || !priceLabel) return false;
            TextMesh Under(string n, float down, float scale) { var t = Instantiate(price.gameObject, price.transform.parent).GetComponent<TextMesh>(); t.name = n; t.transform.localPosition = price.transform.localPosition + new Vector3(0, -down, 0); t.transform.localScale = price.transform.localScale * scale; return t; }
            have = Under("items wallet", .085f, .8f);
            sold.anchor = TextAnchor.UpperLeft; Move(sold, .71f);
            atLabel.gameObject.SetActive(false); at.gameObject.SetActive(false);
            var fit = sold.gameObject.GetComponent<LoanTextFit>() ?? sold.gameObject.AddComponent<LoanTextFit>(); fit.originalScale = sold.transform.localScale; fit.maxWidth = SoldWidth;
            var accept = OfficeUiParts.Find(d, "accept/cancel button"); if (!accept) return false;
            foreach (var n in new[] { "bg ", "text (mission count)", "bg (mission count)" }) { var c = accept.Find(n); if (c) c.gameObject.SetActive(false); }
            OfficeUiParts.Action(accept.Find("bg+trigger").gameObject, Buy, "Buy");
            buyText = accept.Find("text").GetComponent<TextMesh>(); buyText.text = "Buy";
            return true;
        }
        private const float SoldWidth = 1.4f;
        private static void Move(TextMesh t, float y) { var p = t.transform.localPosition; t.transform.localPosition = new Vector3(p.x, y, p.z); }
        private void Show(int h, int k)
        {
            house = h; kind = k; page = 0; selected = -1; filter = -1; picking = false; optionPage = 0;
            OfficeBookEntry.OfficeBookUI.Close();
            if (MissionListUI.instance) MissionListUI.instance.SetMenuActive(false);
            if (!gameObject.activeSelf) { gameObject.SetActive(true); OfficeUiParts.Take(); }
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayParchmentSound();
            timer = 0; Refresh();
        }
        private void Hide() { if (!gameObject.activeSelf) return; gameObject.SetActive(false); OfficeUiParts.Give(); house = 0; }
        private void Update()
        {
            if (!Office.Working(house, OfficeUpgrade.Items)) { Hide(); return; }
            if ((timer -= Time.unscaledDeltaTime) > 0) return; timer = .5f; Refresh();
        }
        private bool Filtered => kind != 0;
        private int First => Filtered ? 1 : 0;
        private int PerPage => Rows - First;
        private string Key(OfficeItems.Entry e) => kind == 2 ? e.Mod ?? "" : BookUI.RegionName(e.Region);
        private string AllLabel => kind == 2 ? "All mods" : "All regions";
        private int Pages => Math.Max(1, ((picking ? filters.Count + 1 : items.Count) + PerPage - 1) / PerPage);
        private void SetKind(int k) { kind = k; page = 0; selected = -1; filter = -1; picking = false; optionPage = 0; Refresh(); }
        private void PressRow(int r)
        {
            OfficeUiParts.Click();
            if (Filtered && r == 0) { picking = !picking; optionPage = 0; Refresh(); return; }
            int n = r - First;
            if (picking)
            {
                int o = optionPage * PerPage + n;
                if (o <= filters.Count) { filter = o - 1; picking = false; page = 0; selected = -1; }
                Refresh(); return;
            }
            selected = page * PerPage + n; Refresh();
        }
        private void Turn(int by)
        {
            int at = picking ? optionPage : page, next = Mathf.Clamp(at + by, 0, Pages - 1);
            if (next == at) return;
            if (picking) optionPage = next; else page = next;
            if (UISoundPlayer.instance) UISoundPlayer.instance.PlayParchmentSound(); Refresh();
        }
        private bool TabShown(int k, List<OfficeItems.Entry> modded) => k < 2 || modded.Count > 0;
        internal void Refresh()
        {
            var modded = OfficeItems.ModdedList();
            if (!TabShown(kind, modded)) SetKindQuiet(0);
            var all = kind == 2 ? modded : OfficeItems.List(house, kind == 1);
            filters = Filtered ? all.Select(Key).Distinct().ToList() : new List<string>();
            counts = filters.Select(f => all.Count(x => Key(x) == f)).ToList();
            if (filter >= filters.Count) filter = -1;
            items = filter < 0 ? all : all.Where(x => Key(x) == filters[filter]).ToList();
            int pages = Pages; if (picking) optionPage = Mathf.Clamp(optionPage, 0, pages - 1); else page = Mathf.Clamp(page, 0, pages - 1);
            bool three = TabShown(2, modded); var step = worldAt - localAt;
            for (int i = 0; i < 3; i++)
            {
                tabButtons[i].transform.localPosition = three ? localAt - step / 6f + step * (2f * i / 3f) : i == 0 ? localAt : worldAt;
                tabButtons[i].transform.localScale = three ? new Vector3(tabScale.x * 2f / 3f, tabScale.y, tabScale.z) : tabScale;
                tabButtons[i].SetActive(TabShown(i, modded));
                var r = tabButtons[i].transform.Find("bg+trigger").GetComponent<Renderer>(); if (r) r.sharedMaterial = i == kind ? tabOn : tabOff;
            }
            for (int i = 0; i < Rows; i++)
            {
                bool exists; string text, look = "Look"; bool filterRow = Filtered && i == 0;
                if (filterRow) { exists = true; text = "Filter: " + (filter < 0 ? AllLabel : filters[filter]) + (picking ? "  (pick one)" : "  (change)"); look = "Filter"; }
                else if (picking)
                {
                    int o = optionPage * PerPage + i - First; exists = o <= filters.Count;
                    text = !exists ? "" : (o - 1 == filter ? "> " : "") + (o == 0 ? AllLabel + " (" + counts.Sum() + ")" : filters[o - 1] + " (" + counts[o - 1] + ")"); look = "Show";
                }
                else { int n = page * PerPage + i - First; exists = n < items.Count; text = exists ? items[n].Label : ""; }
                rowButtons[i].SetActive(exists); rowTexts[i].text = text;
                var a = rowButtons[i].GetComponent<LoanAction>(); if (a) a.lookText = look;
                var r = rowButtons[i].GetComponent<Renderer>(); if (r) r.sharedMaterial = filterRow && filterLook ? filterLook : rowLook ?? r.sharedMaterial;
            }
            pageCount.text = ((picking ? optionPage : page) + 1) + " / " + pages;
            int coin = Office.Coin(house);
            var e = !picking && selected >= 0 && selected < items.Count ? items[selected] : null;
            details.SetActive(e != null);
            if (e == null) return;
            itemName.text = e.Label;
            soldLabel.text = "Sold at:"; sold.text = OfficeUiParts.Wrap(sold, e.Sellers, SoldWidth);
            priceLabel.text = "Price:";
            int cost = OfficeItems.Price(house, e);
            price.text = cost > 0 ? cost.ToString("N0") + " " + PlayerGold.GetCurrencyName(coin) : "-";
            have.text = "You have " + PlayerGold.currency[coin].ToString("N0");
        }
        private void Buy()
        {
            var e = selected >= 0 && selected < items.Count ? items[selected] : null; if (e == null) return;
            OfficeUiParts.Click();
            var why2 = OfficeItems.Refusal(house, e); if (why2 != null) { Notice.Show(why2); return; }
            OfficeItems.Buy(house, e); Refresh();
        }
        private void SetKindQuiet(int k) { kind = k; page = 0; selected = -1; filter = -1; picking = false; optionPage = 0; }
        internal int Kind { get => kind; set => SetKind(value); }
        internal int Filter => filter;
        internal List<string> Filters => filters;
        internal bool Picking => picking;
        internal void PressRowForTest(int r) => PressRow(r);
        internal int Page { get => page; set { page = value; Refresh(); } }
        internal int Selected { get => selected; set { selected = value; Refresh(); } }
        internal List<OfficeItems.Entry> Items => items;
        internal string RowsText => string.Join(" | ", rowTexts.Where(t => t.text.Length > 0).Select(t => t.text).ToArray()) + " (" + pageCount.text + ")";
        internal string DetailsText => details.activeSelf ? itemName.text + " | " + soldLabel.text + " " + sold.text.Replace("\n", " ") + " | " + priceLabel.text + " " + price.text + " | " + have.text : "(no item open)";
        internal bool BoughtAtShown => atLabel.gameObject.activeSelf || at.gameObject.activeSelf;
        internal bool TabVisible(int k) => tabButtons[k] && tabButtons[k].activeSelf;
        internal void PressBuy() => Buy();
    }
    public sealed partial class CargoState
    {
        [System.Runtime.Serialization.OptionalField] public int officePort;
    }
}
