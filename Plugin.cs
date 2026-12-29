using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

[assembly: InternalsVisibleTo("EconomyOverhaul.QA")]
[assembly: InternalsVisibleTo("EconomyOverhaul.Tests")]

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public static double Clamp(double x, double lo, double hi) => Math.Max(lo, Math.Min(hi, x));
        public static int Round(double x) => checked((int)Math.Round(x, MidpointRounding.ToEven));
        public static bool StaleSave(double savedHour, double gameHour) => savedHour > 0 && Math.Abs(savedHour - gameHour) > .01;
        public static bool ModItem(int prefabIndex) => prefabIndex >= 640 && prefabIndex <= 646;
        public static bool InPlace(double x, double z, double placeX, double placeZ, double radius) =>
            !(radius > 0) || (x - placeX) * (x - placeX) + (z - placeZ) * (z - placeZ) <= radius * radius;
    }

    internal sealed class RegionRow { internal int Region, Currency, Account; internal double Rate; internal string Name, Lane, Board, Coin, Ruler, Title; internal bool Gold, OwnRep; }
    internal sealed class PortRow
    {
        internal int Port, Tier = -1, Region = -1, Account = -1, Island = -1;
        internal string Name, Pack, Mod;
        internal float X = float.NaN, Z = float.NaN, Radius = float.NaN;
        internal string[] Flags;
        internal bool Has(string flag) => Array.IndexOf(Flags, flag) >= 0;
        internal bool Vanilla => Has("vanilla");
        internal bool ModRun => Has("modrun");
        internal bool Placed => Radius > 0;
        internal Func<string, bool> ModReadBy;
        internal bool ModOn;
    }
    public enum PriceProfile { Staple, ConsumerGoods, Industrial, Precious, Luxury }
    internal sealed class GoodRow { internal int Good, BuyFrom = -1, Rep = -1; internal PriceProfile? Profile; internal bool WaterProof, Liquid, Demand, Fragile, Cargo, CapFlow, NoSale, NoOffice, Lie; internal float Cap, CapitalCap, PriceCap, FragileOdds; }
    internal enum OfficeHome { Region, Capital, None }
    internal enum RouteMarket { Small, Medium, Slots, Chronos }
    internal sealed class OfficeKindRow { internal string Name, Route, Group; internal OfficeHome Home; internal float OldFee, OldShare, OldShareBig, SeaDays, Arrivals, Start, StartBig, Sales, SalesBig, Fixed, FixedBig, Middle; internal int[] Hulls; internal int ChronosRep, HomeWeight; internal RouteMarket Market; }
    internal sealed class OfficeHullRow { internal int Kind, Hull, Units, Weight; internal float Speed, SeaDays, Arrivals, Middle; internal float[] Alone; }
    internal sealed class RouteProfitRow { internal int Kind, Region = -1, Big = -1; internal float Alone, Small, Medium, Slots, Chronos, Abroad; }
    internal sealed class HullPlace { internal string Kind, Name; internal float[] V; }
    internal sealed class HullRow
    {
        internal string Key, Object, Mod, Name; internal int Number, Index, Class, Pool, Lantern, Units, Weight; internal bool Cabin; internal float[] Helm;
        internal float Length, Beam, Draft, Force, Wear; internal int Hands, Dues;
        internal readonly List<HullPlace> Places = new List<HullPlace>();
    }
    internal sealed class HouseSpot { internal string Part; internal int Index; internal float[] V; }
    internal sealed class WharfRow { internal string Kind, Piece, Mesh, Cleat, Lamp, Post, Rope, Path; }
    internal sealed class HouseRow
    {
        internal int House, Port, Region, Table; internal string Object, Mod, Name, Cart; internal WharfRow Wharf;
        internal readonly List<HouseSpot> Places = new List<HouseSpot>(), WharfPlaces = new List<HouseSpot>();
    }
    internal enum PortService { Cart, Tavern, Dude }
    internal enum ServicePart { Notice, Trigger, Seat, CartDude, Cart }
    internal sealed class ServiceRow { internal int Port, Person = -1, Cloth = -1; internal PortService Service; internal float Share, Price; internal string Seat; }
    internal sealed class ServiceSpot { internal int Port; internal ServicePart Part; internal Vector3 Position, Scale; internal Quaternion Turn; }
    internal sealed class SeatRow { internal string Kind, Pose; internal int Item = -1; internal float Pivot, Top, Lean, Size; }
    internal sealed class BoneTurn { internal string Bone; internal Quaternion Turn; }
    internal sealed class ServiceTables
    {
        internal const string RowsFile = "port_services.csv", SpotsFile = "port_service_spots.csv", SeatsFile = "seats.csv", PosesFile = "seat_poses.csv";
        private static readonly string[] serviceNames = { "cart", "tavern", "dude" };
        internal readonly List<ServiceRow> Rows = new List<ServiceRow>();
        internal readonly List<ServiceSpot> Spots = new List<ServiceSpot>();
        internal readonly List<SeatRow> Seats = new List<SeatRow>();
        internal readonly Dictionary<string, List<BoneTurn>> Poses = new Dictionary<string, List<BoneTurn>>();
        internal int[] Ports = new int[0];
        internal ServiceRow Row(int port, PortService service) { foreach (var r in Rows) if (r.Port == port && r.Service == service) return r; return null; }
        internal ServiceSpot Spot(int port, ServicePart part) { foreach (var s in Spots) if (s.Port == port && s.Part == part) return s; return null; }
        internal SeatRow Seat(string kind) { foreach (var s in Seats) if (s.Kind == kind) return s; return null; }
        internal static PortService ServiceOf(ServicePart part) => part == ServicePart.Seat ? PortService.Dude : part == ServicePart.CartDude || part == ServicePart.Cart ? PortService.Cart : PortService.Tavern;
        private static InvalidDataException Bad(string file, string[] c, string why) => new InvalidDataException(file + ", row \"" + string.Join(",", c) + "\": " + why);
        private static void Cells(string file, string[] c, int count) { if (c.Length != count) throw Bad(file, c, "has " + c.Length + " columns, not " + count); }
        private static float Number(string file, string[] c, int at)
        {
            if (!float.TryParse(c[at], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) || float.IsNaN(v) || float.IsInfinity(v)) throw Bad(file, c, "\"" + c[at] + "\" is not a number");
            return v;
        }
        private static int Whole(string file, string[] c, int at)
        {
            if (c[at].Length == 0) return -1;
            if (!int.TryParse(c[at], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int v)) throw Bad(file, c, "\"" + c[at] + "\" is not a whole number");
            return v;
        }
        private static Quaternion Turn(string file, string[] c, int at)
        {
            var q = new Quaternion(Number(file, c, at), Number(file, c, at + 1), Number(file, c, at + 2), Number(file, c, at + 3));
            if (Math.Abs(Math.Sqrt((double)q.x * q.x + (double)q.y * q.y + (double)q.z * q.z + (double)q.w * q.w) - 1) > .001) throw Bad(file, c, "its turn is not a whole one (length 1)");
            return q;
        }
        internal static ServiceTables Read(IEnumerable<string[]> rows, IEnumerable<string[]> spots, IEnumerable<string[]> seats, IEnumerable<string[]> poses, Func<int, PortRow> port)
        {
            var t = new ServiceTables();
            foreach (var c in poses)
            {
                Cells(PosesFile, c, 6);
                if (c[0].Length == 0 || c[1].Length == 0) throw Bad(PosesFile, c, "names no pose or no bone");
                if (!t.Poses.TryGetValue(c[0], out var bones)) t.Poses.Add(c[0], bones = new List<BoneTurn>());
                if (bones.Any(b => b.Bone == c[1])) throw Bad(PosesFile, c, "the bone stands twice in the pose");
                bones.Add(new BoneTurn { Bone = c[1], Turn = Turn(PosesFile, c, 2) });
            }
            HashSet<string> first = null;
            foreach (var pose in t.Poses)
            {
                var names = new HashSet<string>(pose.Value.Select(b => b.Bone));
                if (first == null) first = names; else if (!first.SetEquals(names)) throw new InvalidDataException(PosesFile + ": pose " + pose.Key + " turns other bones than the pose before it");
            }
            foreach (var c in seats)
            {
                Cells(SeatsFile, c, 7);
                var s = new SeatRow { Kind = c[0], Item = Whole(SeatsFile, c, 1), Top = Number(SeatsFile, c, 3), Pose = c[4], Lean = Number(SeatsFile, c, 5), Size = Number(SeatsFile, c, 6) };
                if (s.Item >= 0) s.Pivot = Number(SeatsFile, c, 2); else if (c[2].Length > 0) throw Bad(SeatsFile, c, "gives a height for a chair it doesn't name");
                if (s.Kind.Length == 0 || t.Seat(s.Kind) != null) throw Bad(SeatsFile, c, "has no kind, or one that stands twice");
                if (!t.Poses.ContainsKey(s.Pose)) throw Bad(SeatsFile, c, "names a pose " + PosesFile + " doesn't have");
                if (!(s.Top > 0) || !(s.Size > 0)) throw Bad(SeatsFile, c, "its seat's height and its person's size must be above 0");
                t.Seats.Add(s);
            }
            PortRow Known(int p) { var row = p >= 0 ? port(p) : null; return row != null && !row.Vanilla ? row : null; }
            foreach (var c in rows)
            {
                Cells(RowsFile, c, 7);
                int service = Array.IndexOf(serviceNames, c[1]);
                if (service < 0) throw Bad(RowsFile, c, "has no service of " + string.Join(", ", serviceNames));
                var r = new ServiceRow { Port = Whole(RowsFile, c, 0), Service = (PortService)service, Share = Number(RowsFile, c, 2), Person = Whole(RowsFile, c, 4), Cloth = Whole(RowsFile, c, 5), Seat = c[6] };
                var own = Known(r.Port);
                if (own == null || own.Tier < 1 || own.Has("noaward")) throw Bad(RowsFile, c, "its port is not one of the game's whose capacity grows");
                if (t.Row(r.Port, r.Service) != null) throw Bad(RowsFile, c, "the port's service stands twice");
                if (!(r.Share > 0) || r.Share > 1) throw Bad(RowsFile, c, "its share must be above 0 and at most 1");
                bool tavern = r.Service == PortService.Tavern, dude = r.Service == PortService.Dude;
                if (tavern) r.Price = Number(RowsFile, c, 3);
                if (tavern ? !(r.Price > 0) : c[3].Length > 0) throw Bad(RowsFile, c, "a tavern has a price above 0, the others none");
                if (tavern && r.Person >= 0 || dude && r.Person < 0 || r.Cloth >= 0 && r.Person < 0) throw Bad(RowsFile, c, "a tavern dude has a person, a tavern none, and clothes go with a person");
                if (r.Person >= 0 && Known(r.Person) == null || r.Cloth >= 0 && Known(r.Cloth) == null) throw Bad(RowsFile, c, "its person or clothes come from a port the game doesn't have");
                if (dude ? t.Seat(r.Seat) == null : r.Seat.Length > 0) throw Bad(RowsFile, c, "a tavern dude has a seat of " + SeatsFile + ", the others none");
                t.Rows.Add(r);
            }
            foreach (var c in spots)
            {
                Cells(SpotsFile, c, 12);
                if (!Enum.TryParse(c[1], out ServicePart part) || part.ToString() != c[1]) throw Bad(SpotsFile, c, "has no part of " + string.Join(", ", Enum.GetNames(typeof(ServicePart))));
                var s = new ServiceSpot { Port = Whole(SpotsFile, c, 0), Part = part, Position = new Vector3(Number(SpotsFile, c, 2), Number(SpotsFile, c, 3), Number(SpotsFile, c, 4)), Turn = Turn(SpotsFile, c, 5),
                    Scale = new Vector3(Number(SpotsFile, c, 9), Number(SpotsFile, c, 10), Number(SpotsFile, c, 11)) };
                if (t.Row(s.Port, ServiceOf(part)) == null) throw Bad(SpotsFile, c, "its port has no such service in " + RowsFile);
                if (t.Spot(s.Port, part) != null) throw Bad(SpotsFile, c, "the port's part stands twice");
                if (!(s.Scale.x > 0) || !(s.Scale.y > 0) || !(s.Scale.z > 0)) throw Bad(SpotsFile, c, "its size must be above 0");
                t.Spots.Add(s);
            }
            foreach (var r in t.Rows)
                foreach (ServicePart part in Enum.GetValues(typeof(ServicePart)))
                    if (ServiceOf(part) == r.Service && t.Spot(r.Port, part) == null) throw new InvalidDataException(SpotsFile + " has no " + part + " for port " + r.Port + "'s " + serviceNames[(int)r.Service] + " in " + RowsFile);
            t.Ports = t.Rows.Select(r => r.Port).Distinct().ToArray();
            return t;
        }
    }
    internal sealed class TraderNameRow { internal int Region, Origin; internal string Name; internal bool Woman; }
    internal sealed class TraderOriginRow { internal string Key, Name, Text, Council; internal int Region = -1, Digits; internal float[] Step, Most; internal float Base, CouncilStep, CouncilMost; internal int[][] Levers; internal char[] Forms; internal int Speaks; internal string[] Ranks; internal readonly int[] Lines = { -1, -1 }; }
    internal sealed class TraderPersonalityRow { internal string Key, Name, Good, Bad, Council; internal int[] Never; internal float Step; internal int Top; internal double[] Levers; internal int Speaks; internal readonly int[] Lines = { -1, -1 }; }
    internal sealed class TraderEventRow { internal string Key, Name, Text; internal bool Good; internal float Faces; internal int When; internal double[] Effects; }
    internal sealed class TraderLookRow { internal int Region, Style, Origin = -1, Never = -1; internal bool Woman; internal string[] Pieces; }
    internal sealed class TraderTables
    {
        internal const string NamesFile = "trader_names.csv", OriginsFile = "trader_origins.txt", PersonalitiesFile = "trader_personalities.txt", EventsFile = "trader_events.txt", LinesFile = "trader_lines.txt", LooksFile = "trader_looks.csv";
        internal const int LinesEach = 4, SpeaksPlain = -1, SpeaksSailor = 1, RanksEach = 4;
        internal static readonly string[] LineVoices = { "plain", "sailor" };
        internal static readonly string[] LineOccasions = { "greeting happy", "greeting neutral", "greeting unsatisfied", "apology happy", "apology neutral", "apology unsatisfied", "berth happy" };
        internal static readonly string[] EventEffects = { "supplies", "opinion", "speed", "news", "reward", "rep", "find", "stay", "healer", "soaked", "soakedprice", "repair", "lost", "wage", "crew",
            "demand", "books", "holiday", "gift" };
        internal static readonly string[] EventWhen = { "Debt", "Unsatisfied", "Happy", "Loyal" };
        internal static readonly string[] LeverNames = { "speed", "port", "slots", "weight", "crew", "supplies", "upkeep", "dues", "buy", "sell", "share", "good", "bad", "experience", "levelcost",
            "tripup", "dealdown", "rep", "repwin", "miles", "nocapacity", "raise", "raisemost", "want", "tripdown", "accept", "others", "othersmost", "chatty", "chattymost", "join", "calm",
            "anyroute", "smallspeed", "quiet", "fullports", "bycrate", "fixedprice", "keep", "book", "goldshare", "envy", "noseat", "seattop", "seatup", "seatdown", "seatchat", "seatgift",
            "seatkeep", "seatchange", "seatothers", "seatlow", "seathigh", "seatrough", "seatenvy", "seatself", "seatplus", "seatpay", "seatwise", "smallhold", "dealzero", "smallhome" };
        internal static readonly string[] LookStyles = { "Al'Ankh", "Emerald", "Aestrin", "Lagoon", "Senna", "generic" };
        internal static readonly string[] LookColumns = { "All_01_Hair #", "HeadCoverings_#", "Male_02_FacialHair #", "@_Head_All_Elements #", "@_01_Eyebrows #", "@_03_Torso #", "@_04_Arm_Upper_Right #|@_05_Arm_Upper_Left #",
            "All_05_Shoulder_Attachment_Right #|All_06_Shoulder_Attachment_Left #", "@_06_Arm_Lower_Right #", "@_07_Arm_Lower_Left #", "@_08_Hand_Right #", "@_09_Hand_Left #", "@_10_Hips #", "All_09_Hips_Attachment #",
            "@_11_Leg_Right #|@_12_Leg_Left #" };
        internal static int LeverIndex(string name) => Array.IndexOf(LeverNames, name);
        private static bool Times(int lever) => lever >= 0 && lever < Rules.LeverTimesCount;
        internal readonly List<TraderOriginRow> Origins = new List<TraderOriginRow>();
        internal readonly List<TraderPersonalityRow> Personalities = new List<TraderPersonalityRow>();
        internal readonly List<TraderNameRow> Names = new List<TraderNameRow>();
        internal readonly List<TraderEventRow> Events = new List<TraderEventRow>();
        internal readonly List<TraderLookRow> Looks = new List<TraderLookRow>();
        private static readonly int[] noLooks = new int[0];
        private int[][] looksOf = new int[0][];
        internal string[] Lines = new string[0];
        private readonly List<string> lineBlocks = new List<string>();
        internal int NamesPer, RegionCount;
        private TraderNameRow[][][] grid = new TraderNameRow[0][][];
        internal bool Serves(int origin, int region) => origin >= 0 && origin < Origins.Count && (Origins[origin].Region < 0 || Origins[origin].Region == region);
        internal TraderNameRow Name(int region, int origin, int slot) =>
            region >= 0 && region < grid.Length && origin >= 0 && origin < grid[region].Length && grid[region][origin] != null && slot >= 0 && slot < grid[region][origin].Length ? grid[region][origin][slot] : null;
        internal bool HasNames(int region) => region >= 0 && region < grid.Length && grid[region].Any(o => o != null);
        internal TraderLookRow Look(int look) { int row = Rules.LookRow(look); return row >= 0 && row < Looks.Count ? Looks[row] : null; }
        internal int LookRank(int look, int origin) { var l = Look(look); return l == null ? 4 : l.Origin >= 0 ? l.Origin == origin ? 0 : 2 : l.Never == origin && origin >= 0 ? 3 : 1; }
        internal int[] LooksOf(int region, bool woman) { int at = region * 2 + (woman ? 1 : 0); return region >= 0 && at < looksOf.Length ? looksOf[at] : noLooks; }
        internal bool Sailor(int origin, int personality)
        {
            int a = origin >= 0 && origin < Origins.Count ? Origins[origin].Speaks : 0, b = personality >= 0 && personality < Personalities.Count ? Personalities[personality].Speaks : 0;
            return a >= 0 && b >= 0 && a + b > 0;
        }
        internal int LineAt(int origin, int personality, int occasion, int slot)
        {
            int voice = Sailor(origin, personality) ? 1 : 0;
            var blocks = slot < LinesEach ? origin >= 0 && origin < Origins.Count ? Origins[origin].Lines : null : personality >= 0 && personality < Personalities.Count ? Personalities[personality].Lines : null;
            return blocks == null || blocks[voice] < 0 ? -1 : blocks[voice] + occasion * LinesEach + slot % LinesEach;
        }
        internal string LineName(int line)
        {
            int block = LineOccasions.Length * LinesEach;
            return line >= 0 && line < Lines.Length ? lineBlocks[line / block] + " " + (line % block + 1) : "line " + line;
        }
        private static InvalidDataException Bad(string file, string[] c, string why) => new InvalidDataException(file + ", row \"" + string.Join("|", c) + "\": " + why);
        private static float Number(string file, string[] c, string s)
        {
            if (!float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) || float.IsNaN(v) || float.IsInfinity(v)) throw Bad(file, c, "\"" + s + "\" is not a number");
            return v;
        }
        private static double Exact(string file, string[] c, string s)
        {
            if (!double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) || double.IsNaN(v) || double.IsInfinity(v)) throw Bad(file, c, "\"" + s + "\" is not a number");
            return v;
        }
        private static float[] Numbers(string file, string[] c, string s) => s.Length == 0 ? new float[0] : s.Split(' ').Select(x => Number(file, c, x)).ToArray();
        private static int Speech(string file, string[] c, string s) => s.Length == 0 ? 0 : s == LineVoices[0] ? SpeaksPlain : s == LineVoices[1] ? SpeaksSailor : throw Bad(file, c, "\"" + s + "\" is not plain, sailor or empty");
        private void ReadLines(IEnumerable<string[]> rows)
        {
            var lines = new List<string>();
            foreach (var c in rows)
            {
                if (c.Length != 3 + LinesEach || c.Any(x => x.Length == 0)) throw Bad(LinesFile, c, "needs a name, a voice, an occasion and " + LinesEach + " lines");
                int voice = Array.IndexOf(LineVoices, c[1]), occasion = lines.Count / LinesEach % LineOccasions.Length;
                if (voice < 0 || c[2] != LineOccasions[occasion]) throw Bad(LinesFile, c, "has a voice other than plain or sailor, or not the next occasion, \"" + LineOccasions[occasion] + "\"");
                var o = Origins.FirstOrDefault(x => x.Key == c[0]); var p = o == null ? Personalities.FirstOrDefault(x => x.Key == c[0]) : null;
                if (o == null && p == null) throw Bad(LinesFile, c, "names no origin or personality");
                var starts = o != null ? o.Lines : p.Lines;
                if (occasion == 0 && starts[voice] < 0) { starts[voice] = lines.Count; lineBlocks.Add((o != null ? o.Name : p.Name) + " " + c[1]); }
                else if (occasion == 0 || starts[voice] != lines.Count - occasion * LinesEach) throw Bad(LinesFile, c, "stands twice, or apart from the rest of its block");
                lines.AddRange(c.Skip(3));
            }
            if (lines.Count % (LineOccasions.Length * LinesEach) != 0) throw new InvalidDataException(LinesFile + ": its last block is not whole");
            foreach (var x in Origins.Select(o => new { o.Name, o.Speaks, o.Lines }).Concat(Personalities.Select(p => new { p.Name, p.Speaks, p.Lines })))
                if (x.Lines[0] < 0 || x.Lines[1] < 0 != (x.Speaks == SpeaksPlain)) throw new InvalidDataException(LinesFile + ": " + x.Name + " needs plain lines, and sailor ones unless always plain");
            Lines = lines.ToArray();
        }
        private void ReadLooks(IEnumerable<string[]> rows, int[] needed)
        {
            foreach (var c in rows)
            {
                if (c.Length != 4 + LookColumns.Length) throw Bad(LooksFile, c, "has " + c.Length + " columns, not " + (4 + LookColumns.Length));
                var l = new TraderLookRow { Woman = c[1] == "1", Style = Array.IndexOf(LookStyles, c[2]) }; var pieces = new List<string>();
                if (!int.TryParse(c[0], out l.Region) || l.Region < 0 || c[1] != "0" && c[1] != "1" || l.Style < 0) throw Bad(LooksFile, c, "has no region's number, a woman's mark other than 0 or 1, or a style not one of " + string.Join(", ", LookStyles));
                bool never = c[3].StartsWith("not ", StringComparison.Ordinal); int origin = c[3].Length == 0 ? -1 : Origins.FindIndex(o => o.Key == (never ? c[3].Substring(4) : c[3]));
                if (c[3].Length > 0 && !Serves(origin, l.Region)) throw Bad(LooksFile, c, "names an origin " + OriginsFile + " doesn't have, or not of its region");
                if (never) l.Never = origin; else l.Origin = origin;
                for (int k = 0; k < LookColumns.Length; k++)
                {
                    string cell = c[4 + k]; bool own = LookColumns[k][0] == '@';
                    if (cell.Length == 0 && !own) continue;
                    string tail = LookColumns[k].EndsWith("_#", StringComparison.Ordinal) ? cell.Substring(cell.LastIndexOf(' ') + 1) : cell;
                    if (!int.TryParse(tail, out int n) || n < 0 || tail != n.ToString() || l.Woman && LookColumns[k][0] == 'M') throw Bad(LooksFile, c, "\"" + cell + "\" is not a piece's number, or a beard on a woman");
                    foreach (string piece in LookColumns[k].Split('|')) pieces.Add(piece.Replace("@", l.Woman ? "Female" : "Male").Replace("#", cell));
                }
                l.Pieces = pieces.ToArray();
                if (Looks.Any(x => x.Region == l.Region && x.Style == l.Style && x.Pieces.SequenceEqual(l.Pieces))) throw Bad(LooksFile, c, "stands twice");
                Looks.Add(l);
            }
            looksOf = Enumerable.Range(0, Looks.Count == 0 ? 0 : 2 * Looks.Max(l => l.Region) + 2).Select(k => Enumerable.Range(0, Looks.Count).Where(i => Looks[i].Region * 2 + (Looks[i].Woman ? 1 : 0) == k).Select(i => Rules.LookFirst + i).ToArray()).ToArray();
            foreach (int r in needed)
                foreach (bool woman in new[] { true, false })
                    if (LooksOf(r, woman).Length < Names.Count(n => n.Region == r && n.Woman == woman)) throw new InvalidDataException(LooksFile + ": region " + r + " needs as many " + (woman ? "women's" : "men's") + " looks as " + NamesFile + " has names");
        }
        internal static int Places(string text) { int n = 0; while (text.Contains("{" + n + "}")) n++; return n; }
        internal static TraderTables Read(IEnumerable<string[]> names, IEnumerable<string[]> origins, IEnumerable<string[]> personalities, IEnumerable<int> regions, IEnumerable<string[]> events = null, IEnumerable<string[]> lines = null, IEnumerable<string[]> looks = null)
        {
            var t = new TraderTables(); var needed = regions.Distinct().ToArray();
            t.RegionCount = needed.Length == 0 ? 0 : needed.Max() + 1;
            foreach (var c in origins)
            {
                if (c.Length != 14) throw Bad(OriginsFile, c, "has " + c.Length + " columns, not 14");
                var o = new TraderOriginRow { Key = c[0], Name = c[1], Text = c[3], Step = Numbers(OriginsFile, c, c[4]), Most = Numbers(OriginsFile, c, c[5]), Base = c[6].Length > 0 ? Number(OriginsFile, c, c[6]) : 0f };
                if (c[2].Length > 0) { if (!int.TryParse(c[2], out o.Region) || o.Region < 0) throw Bad(OriginsFile, c, "its region is not a region's number"); }
                if (!int.TryParse(c[7], out o.Digits) || o.Digits < 0) throw Bad(OriginsFile, c, "its digits are not a whole number");
                o.Speaks = Speech(OriginsFile, c, c[9]); o.Ranks = c[10].Length > 0 ? c[10].Split(',') : null;
                if (o.Ranks != null && (o.Ranks.Length != RanksEach || o.Ranks.Any(r => r.Length == 0))) throw Bad(OriginsFile, c, "needs " + RanksEach + " ranks or none");
                o.Council = c[11]; if (Places(o.Council) != 1 || !o.Council.EndsWith(".", StringComparison.Ordinal)) throw Bad(OriginsFile, c, "needs a sentence of its effect in the council with one number ({0})");
                o.CouncilStep = Number(OriginsFile, c, c[12]); o.CouncilMost = c[13].Length > 0 ? Number(OriginsFile, c, c[13]) : 0f;
                if (!(o.CouncilStep > 0) || o.CouncilMost < 0) throw Bad(OriginsFile, c, "needs a council step above 0 and a council most above 0 or none");
                if (o.Key.Length == 0 || o.Name.Length == 0 || t.Origins.Any(x => x.Key == o.Key)) throw Bad(OriginsFile, c, "has no key or name, or a key that stands twice");
                int places = Places(o.Text);
                if (places == 0 || o.Step.Length != places || o.Most.Length != 0 && o.Most.Length != places || o.Step.Any(s => !(s > 0)))
                    throw Bad(OriginsFile, c, "needs a step above 0 for each of its numbers ({0}, {1}), and a most for each or none");
                var entries = c[8].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (entries.Length != places) throw Bad(OriginsFile, c, "needs one lever entry for each of its numbers ({0}, {1})");
                o.Levers = new int[places][]; o.Forms = new char[places];
                for (int k = 0; k < places; k++)
                {
                    string e = entries[k]; char form = e[e.Length - 1];
                    if (form == '+' || form == '-' || form == '*') e = e.Substring(0, e.Length - 1); else form = ' ';
                    o.Forms[k] = form; o.Levers[k] = e.Split(',').Select(LeverIndex).ToArray();
                    if (o.Levers[k].Any(x => x < 0) || o.Levers[k].Any(x => Times(x)) && form == ' ') throw Bad(OriginsFile, c, "names a lever " + string.Join(", ", LeverNames) + " don't hold, or a factor without + - or *");
                }
                t.Origins.Add(o);
            }
            foreach (var c in personalities)
            {
                if (c.Length != 10) throw Bad(PersonalitiesFile, c, "has " + c.Length + " columns, not 10");
                var p = new TraderPersonalityRow { Key = c[0], Name = c[1], Good = c[2], Bad = c[3], Council = c[9], Step = c[5].Length > 0 ? Number(PersonalitiesFile, c, c[5]) : 0f, Top = Rules.TraderTopLevel, Speaks = Speech(PersonalitiesFile, c, c[8]) };
                if (c[6].Length > 0 && (!int.TryParse(c[6], out p.Top) || p.Top < Rules.TraderTopLevel)) throw Bad(PersonalitiesFile, c, "its top level is not a whole number of " + Rules.TraderTopLevel + " or more");
                p.Never = c[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(k => t.Origins.FindIndex(o => o.Key == k)).ToArray();
                if (p.Key.Length == 0 || p.Name.Length == 0 || p.Good.Length == 0 || p.Bad.Length == 0 || p.Council.Length == 0 || t.Personalities.Any(x => x.Key == p.Key)) throw Bad(PersonalitiesFile, c, "has an empty cell or a key that stands twice");
                if (p.Never.Any(o => o < 0)) throw Bad(PersonalitiesFile, c, "names an origin " + OriginsFile + " doesn't have");
                if ((Places(p.Good) + Places(p.Bad) > 0) != (p.Step > 0)) throw Bad(PersonalitiesFile, c, "a step goes with a number ({0}) in its text, and only then");
                p.Levers = LeverNames.Select((n, x) => Times(x) ? 1.0 : 0.0).ToArray();
                foreach (var pair in c[7].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int at = pair.IndexOf('='), x = at > 0 ? LeverIndex(pair.Substring(0, at)) : -1;
                    if (x < 0) throw Bad(PersonalitiesFile, c, "\"" + pair + "\" is not a lever=number of " + string.Join(", ", LeverNames));
                    p.Levers[x] = Exact(PersonalitiesFile, c, pair.Substring(at + 1));
                }
                t.Personalities.Add(p);
            }
            if (t.Origins.Count == 0 || t.Personalities.Count == 0) throw new InvalidDataException(OriginsFile + " and " + PersonalitiesFile + " need a row each at least");
            foreach (var c in events ?? Enumerable.Empty<string[]>())
            {
                if (c.Length != 7) throw Bad(EventsFile, c, "has " + c.Length + " columns, not 7");
                var e = new TraderEventRow { Key = c[0], Name = c[1], Good = c[2] == "good", Faces = Number(EventsFile, c, c[3]), Text = c[6], Effects = new double[EventEffects.Length] };
                if (e.Key.Length == 0 || e.Name.Length == 0 || e.Text.Length == 0 || c[2] != "good" && c[2] != "bad" || t.Events.Any(x => x.Key == e.Key))
                    throw Bad(EventsFile, c, "has an empty cell, a side other than good or bad, or a key that stands twice");
                if (!(e.Faces >= 0)) throw Bad(EventsFile, c, "has faces below 0");
                foreach (var w in c[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int x = Array.IndexOf(EventWhen, w);
                    if (x < 0) throw Bad(EventsFile, c, "\"" + w + "\" is not one of " + string.Join(", ", EventWhen));
                    e.When |= 1 << x;
                }
                foreach (var pair in c[5].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int at = pair.IndexOf('='), x = at > 0 ? Array.IndexOf(EventEffects, pair.Substring(0, at)) : -1;
                    if (x < 0) throw Bad(EventsFile, c, "\"" + pair + "\" is not an effect=number of " + string.Join(", ", EventEffects));
                    e.Effects[x] = Exact(EventsFile, c, pair.Substring(at + 1));
                }
                if (e.Effects.All(v => v == 0)) throw Bad(EventsFile, c, "has no effect");
                t.Events.Add(e);
            }
            if (t.Events.Sum(e => e.Faces * Math.Max(1, Rules.EventBits(e.When))) > Rules.EventFaces) throw new InvalidDataException(EventsFile + ": its faces add up to more than the die's " + Rules.EventFaces);
            foreach (var c in names)
            {
                if (c.Length != 4) throw Bad(NamesFile, c, "has " + c.Length + " columns, not 4");
                var n = new TraderNameRow { Name = c[2], Woman = c[3] == "1", Origin = t.Origins.FindIndex(o => o.Key == c[1]) };
                if (!int.TryParse(c[0], out n.Region) || n.Region < 0) throw Bad(NamesFile, c, "its region is not a region's number");
                if (n.Origin < 0 || !t.Serves(n.Origin, n.Region)) throw Bad(NamesFile, c, "its origin is not in " + OriginsFile + " or not of its region");
                if (n.Name.Length == 0 || c[3] != "0" && c[3] != "1" || t.Names.Any(x => x.Name == n.Name)) throw Bad(NamesFile, c, "has no name, a name that stands twice, or a woman's mark other than 0 or 1");
                t.Names.Add(n);
            }
            if (lines != null) t.ReadLines(lines);
            if (looks != null) t.ReadLooks(looks, needed);
            int regionsNamed = Math.Max(t.RegionCount, t.Names.Count == 0 ? 0 : t.Names.Max(n => n.Region) + 1);
            t.grid = new TraderNameRow[regionsNamed][][];
            for (int r = 0; r < regionsNamed; r++)
            {
                t.grid[r] = new TraderNameRow[t.Origins.Count][];
                for (int o = 0; o < t.Origins.Count; o++) { var list = t.Names.Where(n => n.Region == r && n.Origin == o).ToArray(); if (list.Length > 0) t.grid[r][o] = list; }
            }
            var groups = t.grid.SelectMany(g => g).Where(g => g != null).ToArray();
            t.NamesPer = groups.Length > 0 ? groups[0].Length : 0;
            if (groups.Any(g => g.Length != t.NamesPer)) throw new InvalidDataException(NamesFile + ": every origin of a region needs " + t.NamesPer + " names, as the first one has");
            foreach (int r in needed)
                for (int o = 0; o < t.Origins.Count; o++)
                    if (t.Serves(o, r) && t.Name(r, o, 0) == null) throw new InvalidDataException(NamesFile + " has no " + t.Origins[o].Name + " names for region " + r + ", where a trade office stands");
            return t;
        }
    }
    internal sealed class ContentPack
    {
        internal string Name;
        internal readonly List<PortRow> Ports = new List<PortRow>();
        internal readonly Dictionary<int, float[]> Production = new Dictionary<int, float[]>();
    }
    internal static class Content
    {
        internal static readonly List<RegionRow> Regions = new List<RegionRow>();
        internal static readonly Dictionary<int, PortRow> Ports = new Dictionary<int, PortRow>();
        internal static readonly Dictionary<int, GoodRow> Goods = new Dictionary<int, GoodRow>();
        internal static readonly Dictionary<int, float[]> Production = new Dictionary<int, float[]>();
        internal static readonly List<ContentPack> Packs = new List<ContentPack>();
        private static readonly List<FleetDefinition> fleet = new List<FleetDefinition>();
        internal static FleetDefinition[] Fleet() { if (!loaded) Load(); return fleet.ToArray(); }
        private static Dictionary<string, int> planPools = new Dictionary<string, int>();
        internal static int PlanPool(string plan) { if (!loaded) Load(); return planPools.TryGetValue(plan, out int n) ? n : 1; }
        internal static Dictionary<string, int> PlanPools(IEnumerable<FleetDefinition> rows)
        {
            var pools = new Dictionary<string, int>();
            foreach (var d in rows) foreach (string plan in d.Plans) if (plan != null) pools[plan] = pools.TryGetValue(plan, out int n) ? Math.Max(n, d.Pool) : d.Pool;
            return pools;
        }
        private static readonly List<OfficeKindRow> officeKinds = new List<OfficeKindRow>();
        internal static OfficeKindRow[] OfficeKinds() { if (!loaded) Load(); return officeKinds.ToArray(); }
        private static readonly List<OfficeHullRow> officeHulls = new List<OfficeHullRow>();
        internal static OfficeHullRow[] OfficeHulls() { if (!loaded) Load(); return officeHulls.ToArray(); }
        private static readonly List<RouteProfitRow> routeProfits = new List<RouteProfitRow>();
        internal static RouteProfitRow[] RouteProfits() { if (!loaded) Load(); return routeProfits.ToArray(); }
        private static readonly List<HullRow> hulls = new List<HullRow>();
        internal static HullRow[] Hulls() { if (!loaded) Load(); return hulls.ToArray(); }
        internal static IReadOnlyList<HullRow> HullList { get { if (!loaded) Load(); return hulls; } }
        internal static HullRow Hull(int number) { if (!loaded) Load(); foreach (var h in hulls) if (h.Number == number) return h; return null; }
#pragma warning disable SW016
        internal static Func<string, bool> ModLoaded = guid => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(guid);
#pragma warning restore SW016
        internal static bool Live(HullRow h) => h != null && (h.Mod.Length == 0 || ModLoaded(h.Mod));
        private static readonly List<HouseRow> houses = new List<HouseRow>();
        internal static HouseRow[] Houses() { if (!loaded) Load(); return houses.ToArray(); }
        internal static HouseRow House(int house) { if (!loaded) Load(); foreach (var h in houses) if (h.House == house) return h; return null; }
        internal static bool Live(HouseRow h) => h != null && (h.Mod.Length == 0 || ModLoaded(h.Mod));
        private static ServiceTables services;
        internal static ServiceTables Services { get { if (!loaded) Load(); return services; } }
        private static TraderTables traders;
        internal static TraderTables Traders { get { if (!loaded) Load(); return traders; } }
        internal static int HullNumber(string token, string file)
        {
            if (!loaded) Load();
            var row = int.TryParse(token, out int n) ? hulls.FirstOrDefault(h => h.Index >= 0 && h.Index == n) : hulls.FirstOrDefault(h => h.Key == token);
            if (row == null) throw new InvalidDataException(file + " names the hull \"" + token + "\", which hulls.csv has no row for");
            return row.Number;
        }
        private static int goodCount;
        private static GoodRow[] goodTable = new GoodRow[0];
        private static RegionRow[] regionTable = new RegionRow[0];
        private static RegionRow gold, ownRep;
        private static bool loaded;
        internal static RegionRow Region(int region) { if (!loaded) Load(); return (uint)region < (uint)regionTable.Length ? regionTable[region] : null; }
        internal static RegionRow Gold { get { if (!loaded) Load(); return gold; } }
        internal static int OwnAccount { get { if (!loaded) Load(); return ownRep != null ? ownRep.Account : -1; } }
        internal static readonly int PortRegions = Enum.GetValues(typeof(PortRegion)).Length - 1;
        private static int tableCount;
        private static bool[] floating = new bool[0], currencyRows = new bool[0];
        private static int[] floatingList = new int[0];
        internal static int RegionCount { get { if (!loaded) Load(); return Math.Max(tableCount, Math.Max(PlayerGold.currency?.Length ?? 0, PlayerReputation.GetSaveData()?.Length ?? 0)); } }
        internal static bool Floating(int currency) { if (!loaded) Load(); return (uint)currency < (uint)floating.Length && floating[currency]; }
        internal static bool HasCurrency(int currency) { if (!loaded) Load(); return (uint)currency < (uint)currencyRows.Length && currencyRows[currency]; }
        internal static int[] FloatingCurrencies { get { if (!loaded) Load(); return floatingList; } }
        internal static int FloatIndex(int currency) { if (!loaded) Load(); int k = 0; foreach (int c in floatingList) if (c < currency) k++; return k; }
        internal static double[] Rates()
        {
            if (!loaded) Load();
            var rates = new double[RegionCount];
            foreach (var r in regionTable) rates[r.Currency] = r.Rate;
            for (int c = 0; c < rates.Length; c++) if (!(rates[c] > 0)) rates[c] = GamePrice(c);
            return rates;
        }
        private static double GamePrice(int currency)
        {
            var market = CurrencyMarket.instance;
            return market && market.currentPrices != null && currency < market.currentPrices.Length && market.currentPrices[currency] > 0 ? market.currentPrices[currency] : 1;
        }
        internal static int GameGoods() => Math.Max(GoodCount, MarketGoods());
        internal static int MarketGoods()
        {
            if (!loaded) Load();
            foreach (int port in managed) { var m = World.Market(port); if (m && m.production != null) return m.production.Length; }
            return -1;
        }
        internal static IEnumerable<string> PastGame(int gameGoods)
        {
            if (!loaded) Load();
            if (gameGoods < 0) return new string[0];
            var rows = Goods.Keys.Where(g => g >= gameGoods).OrderBy(g => g).ToArray();
            return rows.Length == 0 ? new string[0] : new[] { "EconomyOverhaul's goods.csv has rows for goods the game doesn't have (" + string.Join(", ", rows.Select(g => g.ToString()).ToArray()) +
                "; the game has " + gameGoods + "): no market writes a price report and no pack switches on until the game has them" };
        }
        internal static void Grow(SaveState s, double[] rates, int[] floats, int goods)
        {
            if (s == null) return;
            if (s.markets != null) foreach (var m in s.markets) if (m != null) { GrowReports(m.reports, goods); GrowReports(m.incoming, goods); }
            if (s.fleet != null) foreach (var b in s.fleet) if (b != null) GrowReports(b.reports, goods);
            if (s.playerFleet != null) foreach (var b in s.playerFleet) if (b != null) GrowReports(b.reports, goods);
            if (s.bookSnapshots != null) foreach (var x in s.bookSnapshots) if (x != null) { x.buy = Grow(x.buy, goods); x.sell = Grow(x.sell, goods); }
            int n = rates.Length;
            s.fractionalPenalty = Grow(s.fractionalPenalty, n, null);
            var fx = s.fx;
            if (fx != null)
            {
                int was = (fx.rates?.Length ?? 0) - 1;
                fx.rates = Grow(fx.rates, n, rates); fx.basis = Grow(fx.basis, n, rates); fx.smooth = Grow(fx.smooth, n, rates);
                fx.cargo = Grow(fx.cargo, n, null); fx.shops = Grow(fx.shops, n, null); fx.npc = Grow(fx.npc, n, null);
                fx.closes = Closes(fx.closes, was, rates, floats);
            }
            if (s.receipts != null)
                foreach (var r in s.receipts)
                    if (r?.rows != null)
                        foreach (var row in r.rows)
                            if (row != null) row.shortfall = Grow(row.shortfall, n);
        }
        private static void GrowReports(List<ReportState> reports, int n)
        {
            if (reports == null) return;
            foreach (var r in reports)
            {
                if (r == null) continue;
                r.supply = Grow(r.supply, n); r.values = Grow(r.values, n); r.buy = Grow(r.buy, n); r.sell = Grow(r.sell, n);
            }
        }
        private static float[] Grow(float[] a, int n) => a != null && a.Length < n ? SaveLoadManager.ResizeArray(a, n) : a;
        private static int[] Grow(int[] a, int n) => a != null && a.Length < n ? SaveLoadManager.ResizeArray(a, n) : a;
        private static double[] Grow(double[] a, int n, double[] fill)
        {
            if (a == null || a.Length >= n) return a;
            int was = a.Length;
            Array.Resize(ref a, n);
            if (fill != null) for (int i = was; i < n; i++) a[i] = fill[i];
            return a;
        }
        private static double[] Closes(double[] closes, int was, double[] rates, int[] floats)
        {
            int now = floats.Length;
            if (closes == null || was == now) return closes;
            if (was <= 0 || was > now || closes.Length % was != 0) return new double[0];
            int days = closes.Length / was;
            var laid = new double[days * now];
            for (int d = 0; d < days; d++) for (int k = 0; k < now; k++) laid[d * now + k] = k < was ? closes[d * was + k] : rates[floats[k]];
            return laid;
        }
        internal static string Coin(int currency) { if (!loaded) Load(); return regionTable.FirstOrDefault(r => r.Currency == currency)?.Coin ?? ""; }
        internal static string[] Lanes() { if (!loaded) Load(); return regionTable.Where(r => r.Lane.Length > 0).Select(r => r.Lane).ToArray(); }
        internal static string[] Boards() { if (!loaded) Load(); return regionTable.Select(r => r.Board).ToArray(); }
        private static int HubRegion => hub >= 0 && Ports.TryGetValue(hub, out var h) ? h.Region : -1;
        private static int CapitalIn(int region) => Ports.Values.Concat(livePorts.Values).Where(p => p.Region == region && p.Has("capital")).Select(p => p.Port).DefaultIfEmpty(-1).First();
        internal static int Capital(int region) { if (!loaded) Load(); int own = CapitalIn(region); return own >= 0 ? own : CapitalIn(HubRegion); }
        internal static string Ruler(int region)
        {
            if (!loaded) Load();
            string own = Region(region)?.Ruler;
            return !string.IsNullOrEmpty(own) ? own : Region(HubRegion)?.Ruler ?? "";
        }
        internal static int GoodCount { get { if (!loaded) Load(); return goodCount; } }
        internal static GoodRow Good(int good) { if (!loaded) Load(); return (uint)good < (uint)goodTable.Length ? goodTable[good] : null; }
        internal static PortRow Port(int port) { if (!loaded) Load(); return Ports.TryGetValue(port, out var p) || livePorts.TryGetValue(port, out p) ? p : null; }
        internal static ContentPack Pack(string name) { if (!loaded) Load(); return Packs.FirstOrDefault(p => p.Name == name); }
        private static readonly HashSet<int> managed = new HashSet<int>();
        private static readonly Dictionary<int, int> islandAccounts = new Dictionary<int, int>();
        private static readonly Dictionary<int, PortRow> packPorts = new Dictionary<int, PortRow>();
        private static Dictionary<int, PortRow> livePorts = new Dictionary<int, PortRow>();
        private static HashSet<ContentPack> livePacks = new HashSet<ContentPack>();
        private static int[] packPortList = new int[0], livePortList = new int[0];
        private static int hub = -1;
        internal static bool PortHas(int port, string flag) => Port(port)?.Has(flag) == true;
        internal static bool Saved(int port) { if (!loaded) Load(); return managed.Contains(port); }
        internal static bool Managed(int port)
        {
            if (!loaded) Load();
            if (!managed.Contains(port)) return false;
            if (!packPorts.TryGetValue(port, out var row)) return true;
            var live = global::Port.ports != null && port < global::Port.ports.Length ? global::Port.ports[port] : null;
            return !live || live.portIndex != port || Matches(row, live);
        }
        private static readonly Dictionary<int, PortRow> missionPorts = new Dictionary<int, PortRow>();
        internal static bool MissionSaved(int port) => Saved(port) || missionPorts.ContainsKey(port);
        internal static bool MissionEnd(int port) => Managed(port) || missionPorts.ContainsKey(port);
        internal static bool MissionPort(global::Port port)
        {
            if (!port) return false;
            if (!loaded) Load();
            return missionPorts.TryGetValue(port.portIndex, out var row) && Matches(row, port) && ModOn(row);
        }
        internal static bool Claims(global::Port port)
        {
            if (!port) return false;
            if (!loaded) Load();
            if (Ports.TryGetValue(port.portIndex, out var row)) return !row.Vanilla;
            return packPorts.TryGetValue(port.portIndex, out row) && Matches(row, port) && (string.IsNullOrEmpty(row.Mod) || ModOn(row));
        }
        internal static bool Matches(PortRow row, global::Port port) =>
            port.portIndex == row.Port && (int)port.region == row.Region && string.Equals(port.GetPortName(), row.Name, StringComparison.OrdinalIgnoreCase);
        internal static bool ModRun(global::Port port)
        {
            if (!port) return false;
            if (!loaded) Load();
            return Ports.TryGetValue(port.portIndex, out var row) && row.ModRun && Matches(row, port) && ModOn(row);
        }
        internal static bool ModOn(PortRow row)
        {
            if (row.ModReadBy != ModLoaded) { row.ModReadBy = ModLoaded; row.ModOn = ModLoaded(row.Mod); }
            return row.ModOn;
        }
        internal static bool PackPresent(ContentPack pack)
        {
            foreach (var p in pack.Ports) if (!string.IsNullOrEmpty(p.Mod) && !ModOn(p)) return false;
            return true;
        }
        internal static PortRow PackRow(int port) { if (!loaded) Load(); return packPorts.TryGetValue(port, out var row) ? row : null; }
        internal static int[] PackPorts { get { if (!loaded) Load(); return packPortList; } }
        internal static int[] LivePorts => livePortList;
        internal static bool IsLive(ContentPack pack) => livePacks.Contains(pack);
        internal static void SetLive(IEnumerable<ContentPack> packs)
        {
            var on = new HashSet<ContentPack>(packs);
            var rows = new Dictionary<int, PortRow>();
            foreach (var pack in Packs) if (on.Contains(pack)) foreach (var p in pack.Ports) rows.Add(p.Port, p);
            livePortList = rows.Keys.ToArray(); livePorts = rows; livePacks = on;
        }
        internal static int Hub { get { if (!loaded) Load(); return hub; } }
        internal static int IslandAccount(int island, int fallback)
        {
            if (!loaded) Load();
            if (islandAccounts.TryGetValue(island, out int a)) return a;
            foreach (var p in livePorts.Values) if (p.Island == island && p.Account >= 0) return p.Account;
            return fallback;
        }
        internal static int[] PortsWith(string flag) { if (!loaded) Load(); return Ports.Values.Concat(livePorts.Values).Where(p => p.Has(flag)).Select(p => p.Port).OrderBy(p => p).ToArray(); }
        internal static HashSet<int> GoodSet(Func<GoodRow, bool> test) { if (!loaded) Load(); return new HashSet<int>(Goods.Values.Where(test).Select(g => g.Good)); }
        internal static bool Priced(int good) => Good(good)?.Profile.HasValue == true;
        private static bool gameChecked;
        private const string LeavesPort = "EconomyOverhaul leaves port ";
        internal static bool Bridge(string line) => line.StartsWith(LeavesPort, StringComparison.Ordinal);
        internal static List<string> Uncovered(global::Port[] ports, int goods, Func<int, string> goodName)
        {
            if (!loaded) Load();
            const string Stays = "; it stays as the game or its mod made it.";
            var lines = new List<string>();
            if (ports != null)
                foreach (var p in ports)
                {
                    if (!p) continue;
                    if (packPorts.TryGetValue(p.portIndex, out var row) && !Matches(row, p))
                        lines.Add("EconomyOverhaul's pack " + row.Pack + " names port " + row.Port + " " + row.Name + " in region " + row.Region + ", but the game's port " + p.portIndex + " is " +
                            p.GetPortName() + " in region " + (int)p.region + "; the pack stays off and the port stays as the game or its mod made it.");
                    else if (!managed.Contains(p.portIndex) && !Ports.ContainsKey(p.portIndex))
                        lines.Add("EconomyOverhaul has no table row for port " + p.portIndex + " (" + p.GetPortName() + ", region " + (int)p.region + ")" + Stays);
                    else if (Ports.TryGetValue(p.portIndex, out row) && row.ModRun && ModOn(row))
                        lines.Add(Matches(row, p)
                            ? LeavesPort + row.Port + " (" + row.Name + ", region " + row.Region + ") to its mod " + row.Mod + ": the game's market clock stays off it."
                            : "EconomyOverhaul's row for port " + row.Port + " names " + row.Name + " in region " + row.Region + ", run by its mod " + row.Mod + ", but the game's port " + p.portIndex + " is " +
                                p.GetPortName() + " in region " + (int)p.region + Stays);
                }
            for (int r = 0; r < PortRegions; r++)
                if (Region(r) == null) lines.Add("EconomyOverhaul has no table row for region " + r + " (" + (PortRegion)r + ")" + Stays);
            foreach (int c in Enum.GetValues(typeof(Currency)))
                if (!HasCurrency(c)) lines.Add("EconomyOverhaul has no table row for currency " + c + " (" + (Currency)c + ")" + Stays);
            for (int g = 1; g < goods; g++)
            {
                if (Good(g) != null) continue;
                string name = goodName(g);
                if (name != null) lines.Add("EconomyOverhaul has no table row for good " + g + " (" + name + ")" + Stays);
            }
            return lines;
        }
        internal static void CheckGame()
        {
            if (gameChecked) return;
            gameChecked = true;
            try
            {
                var directory = PrefabsDirectory.instance;
                foreach (string line in Uncovered(global::Port.ports, GameGoods(), g => { var item = directory ? directory.GetGood(g) : null; return item ? item.name : null; }))
                    if (Bridge(line)) Plugin.Log.LogInfo(line); else Plugin.Log.LogWarning(line);
                foreach (string line in PastGame(MarketGoods())) Plugin.Log.LogWarning(line);
            }
            catch (Exception e) { Plugin.Log.LogWarning("EconomyOverhaul's content check stopped: " + e.Message); }
        }
        private static float Number(string s) => s.Length > 0 ? float.Parse(s, System.Globalization.CultureInfo.InvariantCulture) : 0;
        private static int Id(string s) => s.Length > 0 ? int.Parse(s) : -1;
        private static int[] Ids(string s) => s.Length > 0 ? s.Split(' ').Select(int.Parse).ToArray() : null;
        private static int[] HullIds(string s, string file) => s.Length > 0 ? s.Split(' ').Select(t => HullNumber(t, file)).ToArray() : null;
        private static float Measured(string s) => s.Length > 0 ? float.Parse(s, System.Globalization.CultureInfo.InvariantCulture) : float.NaN;
        internal static void Load()
        {
            if (loaded) return;
            loaded = true;
            try { Read(); }
            catch
            {
                Regions.Clear(); Ports.Clear(); Goods.Clear(); Production.Clear(); Packs.Clear(); managed.Clear(); islandAccounts.Clear(); fleet.Clear(); packPorts.Clear(); missionPorts.Clear();
                hulls.Clear(); officeKinds.Clear(); officeHulls.Clear(); routeProfits.Clear(); houses.Clear(); services = null; traders = null; planPools = new Dictionary<string, int>();
                packPortList = new int[0]; SetLive(new ContentPack[0]);
                goodTable = new GoodRow[0]; goodCount = 0; hub = -1; regionTable = new RegionRow[0]; gold = ownRep = null; loaded = false;
                tableCount = 0; floating = currencyRows = new bool[0]; floatingList = new int[0];
                throw;
            }
        }
        private static void Read()
        {
            foreach (var c in Embedded.Csv("regions.csv"))
            {
                var flags = c[10].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var row = new RegionRow { Region = int.Parse(c[0]), Name = c[1], Currency = int.Parse(c[2]), Account = int.Parse(c[3]), Rate = double.Parse(c[4], System.Globalization.CultureInfo.InvariantCulture),
                    Lane = c[5], Board = c[6], Coin = c[7], Ruler = c[8], Title = c[9], Gold = flags.Contains("gold"), OwnRep = flags.Contains("ownrep") };
                if (row.Region != Regions.Count || row.Currency < 0 || row.Account < 0 || !(row.Rate > 0) || double.IsInfinity(row.Rate) || Regions.Any(r => r.Currency == row.Currency))
                    throw new InvalidDataException("Invalid region row: " + string.Join(",", c));
                Regions.Add(row);
            }
            if (Regions.Count(r => r.Gold) != 1 || Regions.Count(r => r.OwnRep) > 1) throw new InvalidDataException("regions.csv needs one gold row and at most one ownrep row");
            regionTable = Regions.ToArray(); gold = regionTable.First(r => r.Gold); ownRep = regionTable.FirstOrDefault(r => r.OwnRep);
            tableCount = regionTable.Max(r => Math.Max(r.Currency, r.Account)) + 1;
            floatingList = regionTable.Where(r => !r.Gold).Select(r => r.Currency).OrderBy(c => c).ToArray();
            floating = new bool[tableCount]; currencyRows = new bool[tableCount];
            foreach (var r in regionTable) { currencyRows[r.Currency] = true; floating[r.Currency] = !r.Gold; }
            foreach (var c in Embedded.Csv("goods.csv"))
                Goods.Add(int.Parse(c[0]), new GoodRow { Good = int.Parse(c[0]), Profile = c[1].Length > 0 ? (PriceProfile?)(PriceProfile)Enum.Parse(typeof(PriceProfile), c[1]) : null,
                    WaterProof = c[2] == "1", Liquid = c[3] == "1", Demand = c[4] == "1", Fragile = Number(c[5]) >= 1, FragileOdds = Number(c[5]), Rep = Id(c[6]), Cargo = c[7] == "1", CapFlow = c[8] == "1",
                    BuyFrom = Id(c[9]), Cap = Number(c[10]), CapitalCap = Number(c[11]), PriceCap = Number(c[12]), NoSale = c[13] == "1", NoOffice = c[14] == "1", Lie = c[15] == "1" });
            goodCount = Goods.Keys.Max() + 1;
            goodTable = new GoodRow[goodCount];
            foreach (var g in Goods.Values) goodTable[g.Good] = g;
            foreach (var p in ReadPorts("ports.csv", null))
            {
                Ports.Add(p.Port, p);
                if (!p.Vanilla) managed.Add(p.Port);
                if (p.Island >= 0 && p.Account >= 0) islandAccounts.Add(p.Island, p.Account);
                if (p.Has("hub") && hub < 0) hub = p.Port;
            }
            ReadSupply("supply.csv", Ports.Values, Production);
            ReadHulls();
            var kinds = new Dictionary<string, TraderKind>();
            fleet.AddRange(ReadFleet("fleet.csv", kinds));
            foreach (var c in Embedded.Csv("office_fleet.csv"))
            {
                var row = new OfficeKindRow { Name = c[1], Route = c[2], Group = c[3], Home = (OfficeHome)TraderKind.Choice(c[4], "home", "region", "capital", "none"),
                    OldFee = Number(c[5]), OldShare = Number(c[6]), OldShareBig = Number(c[7]),
                    Hulls = HullIds(c[8], "office_fleet.csv") ?? new int[0], ChronosRep = int.Parse(c[9]), SeaDays = Number(c[10]), Arrivals = Number(c[11]), Start = Number(c[12]), StartBig = Number(c[13]), Market = (RouteMarket)int.Parse(c[14]),
                    Sales = Number(c[15]), SalesBig = Number(c[16]), Fixed = Number(c[17]), FixedBig = Number(c[18]), Middle = Number(c[19]), HomeWeight = int.Parse(c[20]) };
                if (int.Parse(c[0]) != officeKinds.Count || !kinds.ContainsKey(row.Group) || row.Hulls.Length == 0 || row.Hulls.Any(n => hulls.First(h => h.Number == n).Mod.Length > 0) || !Enum.IsDefined(typeof(RouteMarket), row.Market) ||
                    !(row.Sales >= 1) || !(row.SalesBig >= 1) || !(row.Fixed >= 1) || !(row.FixedBig >= 1) || !(row.Middle > 0) || row.HomeWeight < 0)
                    throw new InvalidDataException("office_fleet.csv: kind " + c[0] + " is not the next number, names no main fleet group, allows no hull or a modded one, counts in no market, has sales or fixed below 1, no middle trip or a home weight below 0");
                officeKinds.Add(row);
            }
            foreach (var c in Embedded.Csv("office_hulls.csv"))
            {
                var row = new OfficeHullRow { Kind = int.Parse(c[0]), Hull = HullNumber(c[1], "office_hulls.csv"), Units = int.Parse(c[2]), Weight = int.Parse(c[3]), Speed = (float)(Number(c[4]) / Rules.KnotsPerSpeed), SeaDays = Number(c[5]), Arrivals = Number(c[6]),
                    Middle = Number(c[7]), Alone = c.Skip(8).Select(Number).ToArray() };
                if (row.Kind < 0 || row.Kind >= officeKinds.Count || Array.IndexOf(officeKinds[row.Kind].Hulls, row.Hull) < 0 || officeHulls.Any(h => h.Kind == row.Kind && h.Hull == row.Hull) || row.Units < 1 || row.Weight < 1 ||
                    !(row.Speed > 0) || !(row.SeaDays > 0) || !(row.Arrivals > 0) || !(row.Middle > 0) || row.Alone.Length == 0 || row.Alone.Any(a => !(a > 0)))
                    throw new InvalidDataException("Invalid office_hulls.csv row: " + string.Join(",", c));
                officeHulls.Add(row);
            }
            foreach (var c in Embedded.Csv("route_profit.csv"))
            {
                var row = new RouteProfitRow { Kind = int.Parse(c[0]), Region = Id(c[1]), Big = Id(c[2]), Alone = Number(c[3]), Small = Number(c[4]), Medium = Number(c[5]), Slots = Number(c[6]), Chronos = Number(c[7]), Abroad = Number(c[8]) };
                if (row.Kind < 0 || row.Kind >= officeKinds.Count || row.Big > 1 || !(row.Alone > 0) || row.Small < 0 || row.Medium < 0 || row.Slots < 0 || row.Chronos < 0 || row.Abroad < 0)
                    throw new InvalidDataException("Invalid route_profit.csv row: " + string.Join(",", c));
                routeProfits.Add(row);
            }
            string routes = RouteProblem(officeKinds, hulls);
            if (routes != null) throw new InvalidDataException(routes);
            foreach (string name in Embedded.Names("packs.").Select(n => n.Split('.')[1]).Distinct().OrderBy(n => n, StringComparer.Ordinal))
            {
                var pack = new ContentPack { Name = name };
                pack.Ports.AddRange(ReadPorts("packs." + name + ".ports.csv", name));
                if (pack.Ports.Count == 0 || pack.Ports.Any(p => Ports.ContainsKey(p.Port) || packPorts.ContainsKey(p.Port) || p.Port < 0 || p.Vanilla || p.Has("hub") || p.Has("noshare")) || pack.Ports.Select(p => p.Port).Distinct().Count() != pack.Ports.Count)
                    throw new InvalidDataException("Pack " + name + " has no port, repeats a port or adds a vanilla, hub or noshare one");
                if (Embedded.Names("packs." + name + ".offsets.csv").Any())
                    throw new InvalidDataException("Pack " + name + " has an offsets.csv: EconomyOverhaul shares a pack's make and use over the main ports itself");
                if (Embedded.Names("packs." + name + ".supply.csv").Any()) ReadSupply("packs." + name + ".supply.csv", pack.Ports, pack.Production);
                foreach (var p in pack.Ports) { managed.Add(p.Port); packPorts.Add(p.Port, p); }
                packPortList = packPortList.Concat(pack.Ports.Select(p => p.Port)).ToArray();
                if (Embedded.Names("packs." + name + ".fleet.csv").Any())
                {
                    var known = new HashSet<string>(kinds.Keys);
                    var rows = ReadFleet("packs." + name + ".fleet.csv", kinds, pack).ToList();
                    if (rows.Count == 0 || rows.Any(d => known.Contains(d.Group)))
                        throw new InvalidDataException("Pack " + name + "'s fleet.csv has no row, or a group of the main table or another pack");
                    fleet.AddRange(rows);
                }
                Packs.Add(pack);
            }
            foreach (var c in Embedded.Csv("mission_ports.csv"))
            {
                var row = new PortRow { Port = int.Parse(c[0]), Name = c[1], Region = int.Parse(c[2]), Mod = c[3], Flags = new string[0] };
                if (row.Port < 0 || Ports.ContainsKey(row.Port) || packPorts.ContainsKey(row.Port) || row.Name.Length == 0 || row.Region < 0 || row.Region >= PortRegions || row.Mod.Length == 0)
                    throw new InvalidDataException("mission_ports.csv: port " + row.Port + " is a port of ports.csv or a pack, or has no name, region or mod");
                missionPorts.Add(row.Port, row);
            }
            string lagoon = LagoonProblem(Ports.Values.Concat(packPorts.Values), fleet);
            if (lagoon != null) throw new InvalidDataException(lagoon);
            planPools = PlanPools(fleet);
            ReadHouses();
            services = ServiceTables.Read(Embedded.Csv(ServiceTables.RowsFile), Embedded.Csv(ServiceTables.SpotsFile), Embedded.Csv(ServiceTables.SeatsFile), Embedded.Csv(ServiceTables.PosesFile),
                p => Ports.TryGetValue(p, out var row) ? row : null);
            traders = TraderTables.Read(Embedded.Csv(TraderTables.NamesFile), Embedded.Bars(TraderTables.OriginsFile), Embedded.Bars(TraderTables.PersonalitiesFile), houses.Select(h => h.Region),
                Embedded.Bars(TraderTables.EventsFile), Embedded.Bars(TraderTables.LinesFile), Embedded.Csv(TraderTables.LooksFile));
        }
        private static void ReadHouses()
        {
            foreach (var c in Embedded.Csv("houses.csv"))
            {
                var h = new HouseRow { House = int.Parse(c[0]), Object = c[1], Mod = c[2], Name = c[3], Port = int.Parse(c[4]), Table = int.Parse(c[5]), Cart = c[6] };
                TraderKind.Choice(h.Cart, "cart", "on", "keep", "add");
                h.Region = Ports.TryGetValue(h.Port, out var port) || packPorts.TryGetValue(h.Port, out port) ? port.Region : -1;
                if (h.House <= 0 || houses.Any(x => x.House == h.House) || hulls.Any(x => x.Number == h.House) || h.Object.Length == 0 || h.Name.Length == 0 || h.Table < 0 || h.Region < 0 || h.Region >= PortRegions)
                    throw new InvalidDataException("Invalid houses.csv row: " + string.Join(",", c));
                houses.Add(h);
            }
            HouseRow Of(string house, string file) => houses.FirstOrDefault(x => x.House == int.Parse(house)) ?? throw new InvalidDataException(file + " names the house " + house + ", which houses.csv has no row for");
            foreach (var c in Embedded.Csv("wharves.csv"))
            {
                var h = Of(c[0], "wharves.csv");
                var w = new WharfRow { Kind = c[1], Piece = c[2], Mesh = c[3], Cleat = c[4], Lamp = c[5], Post = c[6], Rope = c[7], Path = c[8] };
                int kind = TraderKind.Choice(w.Kind, "kind", "pier", "grotto"); TraderKind.Choice(w.Path, "path", "", "oasis");
                if (h.Wharf != null || kind == 0 && w.Piece.Length == 0 || w.Cleat.Length == 0 || (w.Post.Length > 0) != (w.Rope.Length > 0) || w.Post.Length > 0 && w.Lamp.Length > 0)
                    throw new InvalidDataException("Invalid wharves.csv row: " + string.Join(",", c));
                h.Wharf = w;
            }
            if (houses.Count(h => h.Wharf != null && h.Wharf.Path == "oasis") > 1) throw new InvalidDataException("wharves.csv names the Oasis path at more than one house");
            foreach (var c in Embedded.Csv("office_spots.csv"))
            {
                var h = Of(c[0], "office_spots.csv");
                var v = c.Skip(2).Select(Number).ToArray();
                if (!Enum.IsDefined(typeof(OfficePart), c[1]) || v.Length != 10 || h.Places.Any(p => p.Part == c[1]))
                    throw new InvalidDataException("Invalid office_spots.csv row: " + string.Join(",", c));
                h.Places.Add(new HouseSpot { Part = c[1], V = v });
            }
            foreach (var c in Embedded.Csv("wharf_spots.csv"))
            {
                var h = Of(c[0], "wharf_spots.csv"); int index = int.Parse(c[2]); bool old = c[1] == "OldCleat";
                var v = c.Skip(3).Where(x => x.Length > 0).Select(Number).ToArray();
                if (h.Wharf == null || !old && !Enum.IsDefined(typeof(WharfPart), c[1]) || index < 0 || v.Length != (old ? 3 : 10) || h.WharfPlaces.Any(p => p.Part == c[1] && p.Index == index))
                    throw new InvalidDataException("Invalid wharf_spots.csv row: " + string.Join(",", c));
                h.WharfPlaces.Add(new HouseSpot { Part = c[1], Index = index, V = v });
            }
        }
        private static IEnumerable<FleetDefinition> ReadFleet(string file, Dictionary<string, TraderKind> kinds, ContentPack pack = null)
        {
            const int kindAt = 20;
            foreach (var c in Embedded.Csv(file))
            {
                string group = c[0];
                if (group.Length == 0 || char.IsDigit(group[group.Length - 1])) throw new InvalidDataException(file + ": the group \"" + group + "\" is empty or ends in a digit");
                var kind = new TraderKind(c, kindAt);
                if (!kinds.TryGetValue(group, out var same)) kinds.Add(group, kind);
                else if (same.Text != kind.Text) throw new InvalidDataException(file + ": the rows of group " + group + " differ in their kind columns");
                else kind = same;
                string poolCell = c[kindAt + TraderKind.Columns + 1]; int pool = poolCell.Length > 0 ? int.Parse(poolCell) : 1;
                if (pool < 1) throw new InvalidDataException(file + ": a row of group " + group + " draws " + pool + " copies of its plans; at least 1");
                yield return new FleetDefinition(group, int.Parse(c[1]), int.Parse(c[2]), int.Parse(c[3]), int.Parse(c[4]), Number(c[5]), Number(c[6]), c[7] == "1", int.Parse(c[8]), Id(c[9]),
                    Ids(c[10]), Ids(c[11]), Ids(c[12]), Ids(c[13]), HullIds(c[14], file), c[15].Length > 0 ? c[15].Split(' ').Select(x => x == "-" ? null : x).ToArray() : null, c[16], Ids(c[17]), c[18] == "1", Ids(c[19]),
                    kind, (NetworkScope)TraderKind.Choice(c[kindAt + TraderKind.Columns], "scope", "home", "all", "hub"), pack, pool);
            }
        }
        private static void ReadHulls()
        {
            foreach (var c in Embedded.Csv("hulls.csv"))
            {
                var h = new HullRow { Key = c[0], Index = Id(c[1]), Object = c[2], Mod = c[3], Name = c[4], Class = TraderKind.Choice(c[5], "class", "small", "medium", "large"), Pool = int.Parse(c[6]),
                    Lantern = int.Parse(c[7]), Units = Id(c[8]), Weight = Id(c[9]), Helm = c[10].Length > 0 ? c[10].Split(' ').Select(Number).ToArray() : null,
                    Cabin = TraderKind.Choice(c[11], "deck", "open", "cabin") == 1, Length = Measured(c[12]), Beam = Measured(c[13]), Draft = Measured(c[14]), Force = Measured(c[15]),
                    Hands = Id(c[16]), Dues = Id(c[17]), Wear = Measured(c[18]) };
                h.Number = h.Index >= 0 ? h.Index : 1000 + hulls.Count;
                if (h.Key.Length == 0 || h.Key.All(char.IsDigit) || hulls.Any(x => x.Key == h.Key || x.Number == h.Number) || (h.Index >= 0) == (h.Object.Length > 0) ||
                    h.Mod.Length == 0 && h.Index < 0 || h.Name.Length == 0 || h.Pool < 1 || h.Helm != null && h.Helm.Length != 3 || (h.Units >= 0) != (h.Weight >= 0) ||
                    h.Hands == 0 || h.Dues == 0 || h.Wear <= 0 || h.Mod.Length == 0 && (h.Hands < 0 || h.Dues < 0 || float.IsNaN(h.Wear)))
                    throw new InvalidDataException("Invalid hulls.csv row: " + string.Join(",", c));
                hulls.Add(h);
            }
            foreach (var c in Embedded.Csv("hull_places.csv"))
            {
                int number = HullNumber(c[0], "hull_places.csv"), kind = TraderKind.Choice(c[1], "kind", "lantern", "cargo", "fit", "range");
                var h = hulls.First(x => x.Number == number);
                var v = c.Skip(3).Where(x => x.Length > 0).Select(Number).ToArray();
                if (v.Length != (kind == 2 ? 5 : kind == 3 ? 2 : 3) || (kind >= 2) != (c[2].Length > 0) || kind == 1 && h.Places.Any(p => p.Kind == "cargo"))
                    throw new InvalidDataException("Invalid hull_places.csv row: " + string.Join(",", c));
                h.Places.Add(new HullPlace { Kind = c[1], Name = c[2], V = v });
            }
        }
        private static IEnumerable<PortRow> ReadPorts(string file, string pack)
        {
            foreach (var c in Embedded.Csv(file))
            {
                var row = new PortRow { Port = int.Parse(c[0]), Name = c[1], Tier = Id(c[2]), Region = Id(c[3]), Account = Id(c[4]), Island = Id(c[5]), Pack = pack,
                    Flags = c[6].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), Mod = c[7], X = Measured(c[8]), Z = Measured(c[9]), Radius = Measured(c[10]) };
                string problem = ModRowProblem(row) ?? PortProblem(row);
                if (problem != null) throw new InvalidDataException(file + ": port " + row.Port + " " + problem);
                yield return row;
            }
        }
        internal static string ModRowProblem(PortRow row)
        {
            if (row.ModRun && ((row.Pack == null) != row.Vanilla || string.IsNullOrEmpty(row.Mod) || string.IsNullOrEmpty(row.Name) || row.Region < 0))
                return "is flagged modrun without its mod's GUID, a name or a region, or with the vanilla flag where it doesn't belong (a main row needs it, a pack's row runs without it)";
            if ((!float.IsNaN(row.X) || !float.IsNaN(row.Z) || !float.IsNaN(row.Radius)) && (row.Pack == null || float.IsNaN(row.X) || float.IsNaN(row.Z) || !row.Placed))
                return "gives a place that is not a pack row's x, z and a radius above 0";
            return null;
        }
        internal const int MaxTier = 4, OfficeRoutes = 5;
        internal static readonly string[] PortFlags = { "vanilla", "modrun", "capital", "hub", "lagoon", "rough", "nonetwork", "nodemand", "nodestination", "nomission", "noaward", "nolookup", "noshare" };
        internal static string PortProblem(PortRow row)
        {
            foreach (string flag in row.Flags)
                if (Array.IndexOf(PortFlags, flag) < 0) return "has the flag \"" + flag + "\", which EconomyOverhaul doesn't know (it knows " + string.Join(", ", PortFlags) + ")";
            if (row.Vanilla) return null;
            if (row.Tier < 0 || row.Tier > MaxTier) return "has tier " + row.Tier + ", outside 0-" + MaxTier + ", the tiers with a price cap";
            if (row.Region < 0 || row.Region >= PortRegions) return "has region " + row.Region + ", which the game doesn't have";
            if (row.Account >= 0 && !regionTable.Any(r => r.Account == row.Account)) return "has account " + row.Account + ", which no regions.csv row has";
            return null;
        }
        internal static string RouteProblem(IEnumerable<OfficeKindRow> kinds, IEnumerable<HullRow> rows)
        {
            var hull = rows.FirstOrDefault(h => kinds.Count(k => k.Hulls.Contains(h.Number)) > OfficeRoutes);
            return hull == null ? null : "office_fleet.csv lets the hull " + hull.Key + " take more than " + OfficeRoutes + " kinds, more than the office's route list shows";
        }
        internal static string LagoonProblem(IEnumerable<PortRow> ports, IEnumerable<FleetDefinition> rows)
        {
            var homes = rows.Where(d => d.Ffl).Select(d => d.Home).ToList();
            var port = ports.FirstOrDefault(p => p.Has("lagoon") && !homes.Contains(p.Region));
            return port == null ? null : "port " + port.Port + " is flagged lagoon outside the lagoon traders' home region";
        }
        private static void ReadSupply(string file, IEnumerable<PortRow> ports, Dictionary<int, float[]> into)
        {
            foreach (var p in ports) if (!p.Vanilla) into.Add(p.Port, new float[GoodCount]);
            var seen = new HashSet<long>();
            foreach (var c in Embedded.Csv(file))
            {
                int port = int.Parse(c[0]), good = int.Parse(c[1]);
                float value = Supply.ParseCoefficient(c[2]);
                if (!into.TryGetValue(port, out var row) || !Priced(good) || !seen.Add((long)port << 32 | (uint)good) || float.IsNaN(value) || float.IsInfinity(value))
                    throw new InvalidDataException("Invalid supply row in " + file + ": " + string.Join(",", c));
                row[good] = value;
            }
        }
    }

    [BepInPlugin(Guid, "EconomyOverhaul", Version)]
    [BepInIncompatibility("DogEggz.EconomicRebalance")]
    [BepInDependency(TradeSaleCompatibility.DizzyGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(NandCommandCompatibility.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.raddude.sailadex", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.DogEggz.postalexpansion", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(OfficeCarts.IslandApiGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.winter.betterports", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.nandbrew.shipyardexpansion", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(DangerousWatersCompatibility.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ScrambledSeasCompatibility.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(VirtualCrewCompatibility.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CustomShipPaintCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(DeftHands.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(SailDamageCompatibility.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CouncilStorms.BetterStorm, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(TamarackMissionCompatibility.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "DogEggz.EconomyOverhaul";
        public const string Version = "1.3.5";
        internal const string Namespace = "EconomyOverhaul";
        internal static ModLog Log;
        internal static Plugin Instance;
        private Harmony harmony;
        private void Awake()
        {
            Instance = this; Log = new ModLog(Logger);
            try
            {
                Settings.Bind(Config);
                ProblemReport.Start(Config);
                Supply.Load();
                CargoStainMaterial.Load();
                harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(Plugin).Assembly);
                TradeSaleCompatibility.Install(harmony);
                try { NandCommandCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("NANDcommand SetLevel compatibility unavailable: " + e.Message); }
                RentalYard.PatchOtherYardButtons(harmony);
                try { DangerousWatersCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("Dangerous Waters plunder compatibility unavailable: " + e.Message); }
                try { ScrambledSeasCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("Scrambled Seas start compatibility unavailable: " + e.Message); }
                try { VirtualCrewCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("Virtual Crew compatibility unavailable: " + e.Message); }
                try { SailWearCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("Sail Damage's tearing unavailable to the Council Chamber: " + e.Message); }
                try { CouncilStorms.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("The storms' range unavailable to the Council Chamber: " + e.Message); }
                try { PostalBoardCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("Postal Expansion board compatibility unavailable: " + e.Message); }
                try { TamarackMissionCompatibility.Install(harmony); }
                catch (Exception e) { Logger.LogWarning("Tamarack Island mission compatibility unavailable: " + e.Message); }
                try { CustomShipPaintCompat.AfterScan = HullStrip.Unpaint; CustomShipPaintCompat.Install(harmony, "planks, poles and the visible traders (the trade fleet's ships keep its look)"); }
                catch (Exception e) { Logger.LogWarning("Custom Ship Paint compatibility unavailable: " + e.Message); }
                DeftHands.Start(BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(DeftHands.Guid, out var deftHands) ? deftHands : null);
                try { OfficeCarts.FindModScenes(); }
                catch (Exception e) { Logger.LogWarning("Custom Island API's island scenes unavailable: " + e.Message); }
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += PortServices.SceneLoaded;
                Log.LogInfo("EconomyOverhaul " + Version + " loaded; zero starting stock for new games, experimental port economy and capacity-based purchase floors.");
            }
            catch (Exception e)
            {
                harmony?.UnpatchSelf();
                TradeSaleCompatibility.Restore();
                Logger.LogError("EconomyOverhaul could not initialize. No partial patch set retained. " + e);
                enabled = false;
            }
        }
        private void Update()
        {
            foreach (var step in Lifecycle.Frame) step();
        }
        private void FixedUpdate() => VisibleTraders.FixedUpdate();
        private void OnGUI() { Startup.Draw(); World.DrawSaveWarning(); }
        private IEnumerator Start()
        {
            yield return null; yield return null;
            if (EconomyUI.instance) TradeLoanUI.Attach(EconomyUI.instance);
            if (MissionListUI.instance) LedgerUI.Attach(MissionListUI.instance);
            Pledges.RecordBerths();
            foreach (var water in UnityEngine.Object.FindObjectsOfType<BoatDamageWater>()) BoatWater.Register(water);
            WetOutline.Hook();
        }
        private void OnDestroy() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= PortServices.SceneLoaded; Startup.Cancel(); harmony?.UnpatchSelf(); TradeSaleCompatibility.Restore(); WetOutline.Unhook(); }
    }
    internal static class Fields
    {
        private static readonly Dictionary<(Type, string), FieldInfo> cache = new Dictionary<(Type, string), FieldInfo>();
        public static FieldInfo Find(Type type, string name)
        {
            var key = (type, name);
            if (!cache.TryGetValue(key, out FieldInfo f)) cache[key] = f = AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName + "." + name);
            return f;
        }
        public static T Get<T>(object obj, string name) => (T)Find(obj.GetType(), name).GetValue(obj);
        public static void Set(object obj, string name, object value) => Find(obj.GetType(), name).SetValue(obj, value);
        private static readonly Dictionary<(Type, string), MethodInfo> methods = new Dictionary<(Type, string), MethodInfo>();
        public static object Call(object obj, string name, params object[] args)
        {
            var key = (obj.GetType(), name);
            if (!methods.TryGetValue(key, out MethodInfo m)) methods[key] = m = AccessTools.Method(obj.GetType(), name);
            return m.Invoke(obj, args);
        }
    }
    internal static class Embedded
    {
        internal static IEnumerable<string[]> Csv(string name, bool header = true)
        {
            using (var reader = new StreamReader(typeof(Embedded).Assembly.GetManifestResourceStream("EconomyOverhaul.Data." + name)))
            {
                if (header) reader.ReadLine();
                for (string line; (line = reader.ReadLine()) != null;) yield return line.Split(',');
            }
        }
        internal static IEnumerable<string[]> Bars(string name)
        {
            using (var reader = new StreamReader(typeof(Embedded).Assembly.GetManifestResourceStream("EconomyOverhaul.Data." + name)))
            {
                reader.ReadLine();
                for (string line; (line = reader.ReadLine()) != null;) if (line.Length > 0) yield return line.Split('|');
            }
        }
        internal static IEnumerable<string> Names(string prefix) => typeof(Embedded).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("EconomyOverhaul.Data." + prefix, StringComparison.Ordinal)).Select(n => n.Substring("EconomyOverhaul.Data.".Length));
    }
    internal static class World
    {
        internal static SaveState State = new SaveState();
        internal static bool Ready, Loading, SaveBlocked;
        internal static bool Running => Ready && !Loading && !Startup.BlocksGameplay && !SaveBlocked && !GameState.currentlyLoading && Sun.sun && GameState.playing && !Sun.SunPaused();
        internal static readonly Dictionary<int, MarketState> Markets = new Dictionary<int, MarketState>();
        internal static readonly Dictionary<int, CargoState> Cargo = new Dictionary<int, CargoState>();
        internal static readonly HashSet<int> Removed = new HashSet<int>();
        internal static double CalendarHour => GameState.day * 24.0 + (Sun.sun ? Sun.sun.globalTime : 0);
        internal static IslandMarket Market(int port) => Port.ports != null && port >= 0 && port < Port.ports.Length && Port.ports[port] ? Port.ports[port].GetComponent<IslandMarket>() : null;
        internal static MarketState MarketData(int port)
        {
            if (!Markets.TryGetValue(port, out MarketState s)) { s = new MarketState { port = port }; if (Content.Managed(port)) { Markets.Add(port, s); State.markets.Add(s); } }
            return s;
        }
        internal static void Reset()
        {
            foreach (var step in Lifecycle.Reset) step();
        }
        internal static void Clear()
        {
            Ready = false; Loading = false; SaveBlocked = false; SaveOffAdvice = ReloadAdvice; State = new SaveState();
            saveFailures = 0; retryAt = -1; keepLastGood = false; Quitting = false;
            Markets.Clear(); Cargo.Clear(); Removed.Clear();
        }
        internal static void NewGame()
        {
            Reset(); Startup.Begin(zeroStock: true);
        }
        internal static void Tick()
        {
            if (!Ready || Loading || Startup.BlocksGameplay || GameState.currentlyLoading || !Sun.sun || SaveBlocked) return;
            Content.CheckGame();
            foreach (var step in Lifecycle.Day) step(GameState.day);
            Economy.Configure();
            if (!GameState.playing || GameState.currentShipyard || (EconomyUI.instance && EconomyUI.instance.uiActive)) return;
            double dt = Time.deltaTime * Sun.sun.timescale / .008;
            State.trafficTime += dt;
            VisibleTraders.TrafficDt = dt;
            Fleet.Tick(dt);
        }
        internal static void Save() => Save(true);
        private static void Save(bool write)
        {
            if (Uninstall.Prepared) { GameState.modData.Remove(Plugin.Guid); return; }
            if (Startup.BlocksGameplay) throw new InvalidOperationException("Economy preparation is not complete; save deferred");
            if (!Ready || SaveBlocked) return;
            foreach (var step in Lifecycle.Saving) step();
            State.savedHour = CalendarHour;
            StateCodec.Validate(State);
            if (write) GameState.modData[Plugin.Guid] = StateCodec.Encode(State);
        }
        private static readonly System.Reflection.FieldInfo saveBusy = AccessTools.Field(typeof(SaveLoadManager), "busy");
        internal static void SaveForGame(SaveLoadManager manager)
        {
            if (keepLastGood) { keepLastGood = false; KeepLastGood(); return; }
            try { Save(true); saveFailures = 0; retryAt = -1; }
            catch (Exception e)
            {
                if (manager) saveBusy?.SetValue(manager, false);
                if (Startup.BlocksGameplay) throw;
                if (SaveFailed(e, true, "while the game saved")) throw;
                KeepLastGood();
            }
        }
        private static void KeepLastGood()
        {
            try { if (GameState.modData != null && GameState.modData.TryGetValue(Plugin.Guid, out string slot)) GameState.modData[Plugin.Guid] = StateCodec.Restamp(slot, CalendarHour); }
            catch (Exception e) { Plugin.Log?.LogError("The economy of the last save could not be dated to this save; its next load may start the economy over. " + e); }
        }
        internal const int SaveRetries = 3;
        internal const float SaveRetryDelay = 5f;
        private static int saveFailures;
        private static float retryAt = -1;
        private static bool retryCompressed = true, keepLastGood;
        internal static int SaveFailures => saveFailures;
        internal static bool SaveRetryPending => retryAt >= 0;
        internal const string SaveRetryNotice = "EconomyOverhaul could not save the economy; trying again in a few seconds.";
        internal const string LastGoodNotice = "EconomyOverhaul could not save the economy; the game was saved with the economy of your last save. See BepInEx log.";
        internal static bool Quitting;
        internal static bool SaveWaits(int failures, bool quitting) => failures <= SaveRetries && !quitting;
        private static bool SaveFailed(Exception e, bool compressed, string when)
        {
            saveFailures++;
            if (SaveWaits(saveFailures, Quitting))
            {
                Plugin.Log?.LogError("Economic save failed " + when + " (try " + saveFailures + " of " + (SaveRetries + 1) + "); this save waits, tried again in " + SaveRetryDelay + " s. " + e);
                retryAt = Time.realtimeSinceStartup + SaveRetryDelay; retryCompressed = compressed;
                Notice.Show(SaveRetryNotice);
                return true;
            }
            Plugin.Log?.LogError("Economic save failed " + when + " (try " + saveFailures + " of " + (SaveRetries + 1) + "); the game saves with the economy of the last save. " + e);
            saveFailures = 0; retryAt = -1;
            Notice.Show(LastGoodNotice);
            return false;
        }
        internal static void SaveRetryTick()
        {
            if (retryAt < 0 || Time.realtimeSinceStartup < retryAt) return;
            var m = SaveLoadManager.instance;
            if (!GameState.playing || GameState.currentlyLoading || GameRefusesSave(m)) { retryAt = Time.realtimeSinceStartup + 1f; return; }
            retryAt = -1;
            m.SaveGame(retryCompressed);
        }
        internal static bool GameRefusesSave(SaveLoadManager m) =>
            !m || (saveBusy != null && (bool)saveBusy.GetValue(m)) || GameState.inBed || !SaveLoadManager.readyToSave || GameState.currentShipyard;
        private const string ReloadAdvice = "Reload your save", NewGameAdvice = "Start a new game";
        private const string ReloadWarning = "EconomyOverhaul: saving is off. " + ReloadAdvice + "; see the BepInEx log.", NewGameWarning = "EconomyOverhaul: saving is off. " + NewGameAdvice + "; see the BepInEx log.";
        private static string SaveOffAdvice = ReloadAdvice;
        internal static string SaveOffNotice => "EconomyOverhaul save error. " + SaveOffAdvice + "; see BepInEx log.";
        internal static bool CanSave(bool compressed = true)
        {
            if (SaveBlocked) { Notice.Show(SaveOffNotice); return false; }
            if (Startup.BlocksGameplay) return false;
            if (!Ready) return true;
            try { Save(false); return true; }
            catch (Exception e)
            {
                if (SaveFailed(e, compressed, "at the check before the game's save")) return false;
                keepLastGood = true;
                return true;
            }
        }
        private static GUIStyle warningStyle;
        internal static void DrawSaveWarning()
        {
            if (!SaveBlocked || !GameState.playing) return;
            if (warningStyle == null)
            {
                var paper = new Texture2D(1, 1); paper.SetPixel(0, 0, new Color(.93f, .87f, .74f, .92f)); paper.Apply();
                warningStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, padding = new RectOffset(12, 12, 4, 4) };
                warningStyle.normal.textColor = Color.black; warningStyle.normal.background = paper;
            }
            GUI.Label(new Rect(10, 10, 640, 30), SaveOffAdvice == NewGameAdvice ? NewGameWarning : ReloadWarning, warningStyle);
        }
        internal static void Load()
        {
            Packs.Refresh();
            bool firstInstall = !GameState.modData.TryGetValue(Plugin.Guid, out string json);
            if (firstInstall)
            {
                State = new SaveState();
            }
            else
            {
                try
                {
                    State = StateCodec.Decode(json);
                }
                catch (Exception e)
                {
                    SaveBlocked = true; SaveOffAdvice = NewGameAdvice; Ready = false; Plugin.Log.LogError("Economic save could not be restored; saving is blocked to protect the original data. " + e);
                    Notice.Show(SaveOffNotice); return;
                }
                if (Rules.StaleSave(State.savedHour, CalendarHour))
                {
                    Plugin.Log.LogWarning("EconomyOverhaul data from hour " + State.savedHour.ToString("0.00") + " in a save of hour " + CalendarHour.ToString("0.00") +
                        ": the game saved without the mod since; starting as a first installation.");
                    State = new SaveState(); firstInstall = true;
                }
            }
            if (ReputationNotifUI.instance) ReputationNotifUI.instance.HardCopyReps();
            Markets.Clear(); Cargo.Clear(); Removed.Clear();
            foreach (var s in State.markets) Markets.Add(s.port, s);
            foreach (var c in State.cargo) Cargo.Add(c.id, c);
            foreach (int id in State.removedCargo) Removed.Add(id);
            foreach (var row in Supply.ManagedRows())
            {
                var m = Market(row.Port);
                if (m) { Supply.Apply(m); Economy.EnsureKnownPrices(m); if (firstInstall) MarketData(row.Port); }
            }
            if (!firstInstall && State.version < 5)
            {
                foreach (var row in Supply.ManagedRows())
                {
                    var m = Market(row.Port); var office = m ? m.GetComponent<IslandMissionOffice>() : null;
                    try { if (office) Missions.Migrate(m, office, MarketData(row.Port)); }
                    catch (Exception e) { Plugin.Log.LogError("Warehouse migration failed at port " + row.Port + "; its old warehouse is kept. " + e); }
                }
                Plugin.Log.LogAlways("Mission warehouses migrated to state version 5 (port capacity + 100, 80% filled).");
            }
            State.version = SaveState.Current;
            Ready = true; Loading = false;
            foreach (var step in Lifecycle.Loaded) step();
            if (firstInstall)
            {
                Startup.Begin(zeroStock: true);
                Plugin.Log.LogAlways("First installation: market stock and warehouses cleared; the new game's preparation queued.");
                return;
            }
            Fleet.ReconcileNetworks();
            Plugin.Log.LogInfo("Restored EconomyOverhaul state; normal simulation speed, no startup rerun.");
        }
        internal static void RefreshMarkets()
        {
            foreach (var row in Supply.ManagedRows()) { var market = Market(row.Port); if (market) Economy.Refresh(market); }
        }
    }
    internal static class NewGamePatch { internal static void Prefix() => World.NewGame(); }
    internal static class BeginLoadPatch
    {
        internal static void Prefix() { World.Reset(); World.Loading = true; GameState.modData.Remove(Plugin.Guid); }
        internal static void Postfix() { World.Loading = false; WharfMooring.LoadEnds(); }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "SaveModData")] internal static class SavePatch { static void Prefix(SaveLoadManager __instance) { WoodCuts.Save(); WoodGroups.Save(); World.SaveForGame(__instance); } }
    [HarmonyPatch(typeof(SaveLoadManager), "LoadModData")] internal static class LoadPatch { static void Postfix() { WoodCuts.Load(); WoodGroups.Load(); World.Load(); } }
    [HarmonyPatch(typeof(SaveLoadManager), "SaveGame")] internal static class ProtectSavePatch
    { static bool Prefix(SaveLoadManager __instance, bool compressed) => World.GameRefusesSave(__instance) || Startup.RequestSave(compressed); }
    [HarmonyPatch(typeof(StartMenu), "ButtonClick", new[] { typeof(StartMenuButtonType) })] internal static class QuitSavePatch
    {
        [HarmonyPriority(Priority.Last)]
        static void Prefix(StartMenuButtonType button, bool __runOriginal) { if (__runOriginal && button == StartMenuButtonType.Quit) World.Quitting = true; }
    }

    internal sealed class ModLog
    {
        internal readonly ManualLogSource Source;
        internal ModLog(ManualLogSource source) { Source = source; }
        internal void LogInfo(object data) { if (Settings.DebugLog) Source.LogInfo(data); else ProblemReport.Info(data); }
        internal void LogAlways(object data) => Source.LogInfo(data);
        internal void LogWarning(object data) => Source.LogWarning(data);
        internal void LogError(object data) => Source.LogError(data);
    }
    internal static class ProblemReport
    {
        private static BlackBoxReports.BlackBoxClient.Buffer info;
        internal static void Start(ConfigFile config)
        {
            var box = BlackBoxReports.BlackBoxClient.Register(Plugin.Guid);
            info = box.Buffer("info.txt", 1, true); box.IncludeConfig(config); box.AddSummary(Summary); box.AddFile("state.txt", State);
        }
        internal static void Info(object data) => info?.Write(data as string ?? data?.ToString() ?? "");
        internal static string Summary()
        {
            var s = World.State; if (Startup.Failed) return "the economy's preparation failed"; if (Startup.IsPreparing) return Startup.Progress; if (!World.Ready) return "no game loaded";
            return "day " + GameState.day + ": " + s.markets.Count + " ports, " + s.fleet.Count + " traders (" + s.fleet.Count(Fleet.LaidUp) + " laid up), " + (s.office?.fleetName?.Length ?? 0) + " trade fleet ships, " + Demand.Active.Count() + " demand events\n" +
                s.missions.Count + " missions, " + s.cargo.Count + " cargo records (" + s.cargo.Count(c => c.loan) + " with a loan), " + s.bottomry.Count + " ship loans, " + (s.rental != null ? "a ship rented" : "no ship rented") +
                (World.SaveBlocked ? "\n" + World.SaveOffNotice : "") + (Uninstall.Prepared ? "\nprepared to uninstall" : "");
        }
        internal static string State()
        {
            var text = new StringBuilder("EconomyOverhaul " + Plugin.Version + "\n" + Summary() + "\n"); if (!World.Ready) return text.ToString();
            string N(double value) => value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            string Name(int port) => port < 0 ? "none" : port + " " + (Content.Port(port)?.Name ?? "unknown");
            text.Append("\nPORTS: capacity (base, limit, the most it had), goods over and short, services\n");
            foreach (var m in World.State.markets.OrderBy(x => x.port).ToList())
            {
                var market = World.Market(m.port); string services = PortServices.Told(m.port);
                text.Append(Name(m.port) + ": " + N(Economy.Cap(m.port)) + " (" + N(Economy.BaseCap(m.port)) + ", " + N(Economy.BaseCap(m.port) + Economy.MostBonus(m.port)) + ", " + N(Economy.Earned(m.port)) + "), " +
                    (market && market.currentSupply != null ? N(market.currentSupply.Where(x => x > 0).Sum()) + " and " + N(market.currentSupply.Where(x => x < 0).Sum()) : "no market") + (services.Length > 0 ? "; " + services : "") + "\n");
            }
            text.Append("\nTRADERS: group and home number, from, to, hours left, crates\n");
            foreach (var b in World.State.fleet)
                text.Append(b.id + " " + b.group + " " + b.home + ": " + Name(b.origin) + " to " + Name(b.destination) + ", " + N(b.remaining * .008) + " h, " + (b.goods?.Length ?? 0) + (Fleet.LaidUp(b) ? ", laid up" : "") + "\n");
            text.Append("\nDEMAND EVENTS: good, short at, made at, since day\n");
            foreach (var e in Demand.Active) text.Append(e.id + ": good " + e.good + ", " + Name(e.demand) + ", " + Name(e.producer) + ", " + e.startDay + "\n");
            return text.ToString();
        }
    }
    internal static class Settings
    {
        internal static ConfigEntry<bool> DebugLogOption;
        internal static bool DebugLog => DebugLogOption?.Value ?? false;
        internal static ConfigEntry<bool> WaterDamage, WaterDamageHint, CoverHint, TarpWear, CargoDamageHint, FragileCargo;
        internal static ConfigEntry<string> TarpColour, TarpColourCode;
        internal static ConfigEntry<string> PlankTexture, PlankColour, PlankColourCode;
        internal static ConfigEntry<string> PoleTexture, PoleColour, PoleColourCode;
        internal static bool FragileEnabled => FragileCargo?.Value ?? true;
        internal static bool CoverHintEnabled => CoverHint?.Value ?? false;
        internal static bool CargoDamageHintEnabled => CargoDamageHint?.Value ?? true;
        internal static ConfigEntry<KeyboardShortcut> BraceKey, PuntKey, SnapKey, GroupSelectKey, MakeGroupKey;
        internal static ConfigEntry<KeyboardShortcut> PoleLongerKey, PoleShorterKey, PoleThickerKey, PoleThinnerKey,
            PlankLongerKey, PlankShorterKey, PlankWiderKey, PlankNarrowerKey, PlankThickerKey, PlankThinnerKey;
        internal static ConfigEntry<bool> ShowRodWeight;
        internal static bool RodWeightShown => ShowRodWeight?.Value ?? false;
        internal static ConfigEntry<float> PlankWeight, PoleWeight;
        internal static ConfigEntry<bool> PalletNailToSnap, CargoNailToMove;
        internal enum PlankCount { FeeEquivalent, FixedHalfPercent }
        internal static ConfigEntry<int> HammerTime;
        internal static ConfigEntry<PlankCount> PlanksNeeded;
        internal static ConfigEntry<float> PlankRepairPercent;
        internal static float HammerSeconds => HammerTime?.Value ?? 20;
        internal static bool FixedPlanks => PlanksNeeded != null && PlanksNeeded.Value == PlankCount.FixedHalfPercent;
        internal static double FixedRepairPercent => Rules.PlankRepairPercent(PlankRepairPercent?.Value ?? .5);
        private static void PlankCountButtons(ConfigEntryBase entry)
        {
            bool wasFixed = FixedPlanks; float was = (float)FixedRepairPercent;
            GUILayout.BeginVertical();
            bool fee = GUILayout.Toggle(!wasFixed, "Fixing fee equivalent", "Button", GUILayout.ExpandWidth(true));
            GUILayout.BeginHorizontal();
            bool fix = GUILayout.Toggle(wasFixed, "Fixed " + Rules.PercentText(was) + "% per plank", "Button", GUILayout.Width(160));
            float now = (float)Rules.PlankRepairPercent(GUILayout.HorizontalSlider(was, (float)Rules.PlankRepairLeast, (float)Rules.PlankRepairMost, GUILayout.ExpandWidth(true)));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            if (now != was) { PlankRepairPercent.Value = now; PlanksNeeded.Value = PlankCount.FixedHalfPercent; }
            else if (fix && !wasFixed) PlanksNeeded.Value = PlankCount.FixedHalfPercent;
            else if (fee && wasFixed) PlanksNeeded.Value = PlankCount.FeeEquivalent;
        }
        internal enum WaterSpeed { Quarter, Half, ThreeQuarters, Normal }
        internal enum DryingSpeedChoice { AsWaterDamage, Normal, OneAndHalf, Double, TwoAndHalf, Triple }
        internal static ConfigEntry<WaterSpeed> WaterDamageSpeedOption;
        internal static ConfigEntry<DryingSpeedChoice> DryingSpeedOption;
        internal static double WaterDamageSpeed => Rules.WaterDamageSpeed(WaterDamageSpeedOption != null ? (int)WaterDamageSpeedOption.Value : 3);
        internal static double DryingSpeed => Rules.DryingSpeed(DryingSpeedOption != null ? (int)DryingSpeedOption.Value : 0, WaterDamageSpeed);
        internal static ConfigEntry<int> LanternCoverOption;
        internal static int LanternCover => LanternCoverOption?.Value ?? Rules.LanternCoverDefault;
        private static readonly string[] WaterSpeedNames = { "0.25x", "0.5x", "0.75x", "1x" };
        private static readonly string[] DryingSpeedNames = { "1x", "1.5x", "2x", "2.5x", "3x" };
        private static void WaterSpeedButtons(ConfigEntryBase entry)
        {
            int was = (int)WaterDamageSpeedOption.Value, now = GUILayout.Toolbar(was, WaterSpeedNames, GUILayout.ExpandWidth(true));
            if (now != was) WaterDamageSpeedOption.Value = (WaterSpeed)now;
        }
        private static void DryingSpeedButtons(ConfigEntryBase entry)
        {
            int was = (int)DryingSpeedOption.Value;
            GUILayout.BeginVertical();
            bool asWater = GUILayout.Toggle(was == 0, "As water damage speed", "Button", GUILayout.ExpandWidth(true));
            int row = GUILayout.Toolbar(was == 0 ? -1 : was - 1, DryingSpeedNames, GUILayout.ExpandWidth(true));
            GUILayout.EndVertical();
            if (asWater && was != 0) DryingSpeedOption.Value = DryingSpeedChoice.AsWaterDamage;
            else if (row >= 0 && row != was - 1) DryingSpeedOption.Value = (DryingSpeedChoice)(row + 1);
        }
        internal static bool WaterEnabled => WaterDamage?.Value ?? true;
        internal static bool TarpWearing => TarpWear?.Value ?? true;
        private static bool tarpWearWas = true;
        internal static bool WaterHintEnabled => WaterDamageHint?.Value ?? true;
        internal static ConfigEntry<bool> WetOutlineOption;
        internal static bool WetOutlineEnabled => WetOutlineOption?.Value ?? true;
        internal static ConfigEntry<bool> DryingOutlineOption;
        internal static bool DryingOutlineEnabled => DryingOutlineOption?.Value ?? true;
        internal static ConfigEntry<bool> VisibleTraders;
        internal static bool VisibleTradersEnabled => VisibleTraders?.Value ?? true;
        internal static void Bind(ConfigFile config)
        {
            DebugLogOption = config.Bind("Debug", "Debug log", false,
                "Also log the mod's info lines, for bug reports. Off: only warnings and errors.");
            WaterDamage = config.Bind("Cargo", "Enable water damage", true,
                "Cargo gets wet and loses value. Off: damage pauses, cargo at full value.");
            WaterDamageHint = config.Bind("Cargo", "Show water damage percentage", true,
                "Show cargo's water condition (100% to 0%) in its hint.");
            WaterDamageSpeedOption = config.Bind("Cargo", "Water damage speed", WaterSpeed.Normal, new ConfigDescription(
                "How fast cargo takes water damage.",
                null, new ConfigurationManagerAttributes { CustomDrawer = WaterSpeedButtons }));
            DryingSpeedOption = config.Bind("Cargo", "Drying speed", DryingSpeedChoice.AsWaterDamage, new ConfigDescription(
                "How fast wet cargo dries.",
                null, new ConfigurationManagerAttributes { CustomDrawer = DryingSpeedButtons }));
            LanternCoverOption = config.Bind("Cargo", "Lantern drying as % covered", Rules.LanternCoverDefault, new ConfigDescription(
                "Near a lit lantern, cargo dries as if this % covered. Big lantern: 20% less.",
                new AcceptableValueRange<int>(Rules.LanternCoverLeast, Rules.LanternCoverMost)));
            LanternCoverOption.SettingChanged += (s,e) => Lanterns.Changed();
            CoverHint = config.Bind("Cargo", "Show cover percentage", false,
                "Show how much of the cargo's top is covered, in its hint.");
            CoverHint.SettingChanged += (s,e) => { foreach(var c in CargoCondition.Active) c.RefreshHint(); };
            CargoDamageHint = config.Bind("Cargo", "Show cargo damage percentage", true,
                "Show fragile cargo's damage (0% to 100%) in its hint.");
            CargoDamageHint.SettingChanged += (s,e) => { foreach(var c in CargoCondition.Active) c.RefreshHint(); };
            WetOutlineOption = config.Bind("Cargo", "Deep blue outline on wet cargo", true,
                "Outline cargo deep blue while it is getting wet.");
            DryingOutlineOption = config.Bind("Cargo", "Yellow outline for drying cargo", true,
                "Outline cargo yellow while it is drying.");
            FragileCargo = config.Bind("Cargo", "Enable fragile cargo", true,
                "Hull impacts damage fragile cargo; fragile missions pay x2 if intact. Off: damage pauses, taken missions lose the x2.");
            FragileCargo.SettingChanged += (s,e) => { Missions.DropFragile(); foreach(var c in CargoCondition.Active) { c.RefreshHint(); c.RefreshAppearance(); } };
            KeyPanel.Clear();
            ConfigEntry<KeyboardShortcut> Key(string section, string key, KeyCode code, string shown, string tip) =>
                KeyPanel.Add(config.Bind(section, key, new KeyboardShortcut(code), new ConfigDescription(tip, null, new ConfigurationManagerAttributes { DispName = shown, Browsable = false })), shown);
            BraceKey = Key("Wood pole", "Brace key", KeyCode.H, "Brace key", "Brace a held pole; with the pick-up key it pushes boats, docks or the sea bed.");
            PoleLongerKey = Key("Wood pole", "Longer key", KeyCode.Q, "Increase length", "Lengthen a held or attached (not nailed) pole by 0.1 m. With the mouse wheel: lean it.");
            PoleShorterKey = Key("Wood pole", "Shorter key", KeyCode.E, "Decrease length", "Shorten a held or attached (not nailed) pole by 0.1 m.");
            PoleThickerKey = Key("Wood pole", "Thicker key", KeyCode.O, "Increase thickness", "Thicken a held or attached (not nailed) pole.");
            PoleThinnerKey = Key("Wood pole", "Thinner key", KeyCode.L, "Decrease thickness", "Thin a held or attached (not nailed) pole.");
            PuntKey = Key("Wood pole", "Punt mode key", KeyCode.P, "Punt mode key", "Hold a pole upright to punt: Q forward, R back.");
            SnapKey = Key("Wood pole", "Snap key", KeyCode.LeftShift, "Snap key", "Hold to snap a plank or pole you place to a placed one beside it or end to end.");
            GroupSelectKey = Key("Wood pole", "Group select key", KeyCode.Q, "Group select key", "With the hammer: select a plank or pole for a group, or take a grouped one out.");
            MakeGroupKey = Key("Wood pole", "Make group key", KeyCode.E, "Make group key", "With the hammer: make the selected pieces a group, or add them to the group you point at.");
            PlankLongerKey = Key("Wood plank", "Longer key", KeyCode.Q, "Increase length", "Lengthen a plank being placed or attached (not nailed) by 0.1 m.");
            PlankShorterKey = Key("Wood plank", "Shorter key", KeyCode.E, "Decrease length", "Shorten a plank being placed or attached (not nailed) by 0.1 m.");
            PlankWiderKey = Key("Wood plank", "Wider key", KeyCode.O, "Increase width", "Widen a plank being placed or attached (not nailed) by 0.05 m.");
            PlankNarrowerKey = Key("Wood plank", "Narrower key", KeyCode.L, "Decrease width", "Narrow a plank being placed or attached (not nailed) by 0.05 m.");
            PlankThickerKey = Key("Wood plank", "Thicker key", KeyCode.I, "Increase thickness", "Thicken a plank being placed or attached (not nailed) by 0.05 m.");
            PlankThinnerKey = Key("Wood plank", "Thinner key", KeyCode.K, "Decrease thickness", "Thin a plank being placed or attached (not nailed) by 0.05 m.");
            config.Bind("Key bindings", "Key bindings", "", new ConfigDescription(
                "Show or hide the mod's keys.",
                null, new ConfigurationManagerAttributes { CustomDrawer = KeyPanel.Draw, HideDefaultButton = true, HideSettingName = true }));
            ShowRodWeight = config.Bind("Wood pole", "Show pole and plank weight", false,
                "Show a held pole's or plank's weight.");
            PoleTexture = config.Bind("Wood pole", "Pole texture", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawPoleTexture }));
            PoleColour = config.Bind("Wood pole", "Pole color", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawPoleColour }));
            PoleColourCode = config.Bind("Wood pole", "Pole color code", "#FFFFFF", new ConfigDescription(
                "#RRGGBB for Custom Color.",
                null, new ConfigurationManagerAttributes { Browsable = false }));
            HammerTime = config.Bind("Wood plank", "Hammering time", 20, new ConfigDescription(
                "Seconds to hammer in one plank. Halved on a caulked hull.",
                new AcceptableValueRange<int>(0, 20)));
            PlanksNeeded = config.Bind("Wood plank", "Planks needed", PlankCount.FeeEquivalent, new ConfigDescription(
                "Planks per 1% of hull: as the shipyard's fee, or a fixed % per plank.",
                null, new ConfigurationManagerAttributes { CustomDrawer = PlankCountButtons }));
            PlankRepairPercent = config.Bind("Wood plank", "Hull repaired per plank", .5f, new ConfigDescription(
                "Hull % one plank repairs on Fixed.",
                new AcceptableValueRange<float>((float)Rules.PlankRepairLeast, (float)Rules.PlankRepairMost), new ConfigurationManagerAttributes { Browsable = false }));
            PlankTexture = config.Bind("Wood plank", "Plank texture", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawTexture }));
            PlankColour = config.Bind("Wood plank", "Plank color", Rules.PlankDefault, new ConfigDescription("", null, new ConfigurationManagerAttributes { CustomDrawer = PlankLooks.DrawColour }));
            PlankColourCode = config.Bind("Wood plank", "Plank color code", "#FFFFFF", new ConfigDescription(
                "#RRGGBB for Custom Color.",
                null, new ConfigurationManagerAttributes { Browsable = false }));
            PlankWeight = config.Bind("Wood plank", "Plank weight", Rules.PlankMass0, new ConfigDescription(
                "Weight of a shop-size plank. Other sizes scale by volume.",
                new AcceptableValueRange<float>(Rules.WoodLeast, Rules.PlankWeightMost), new ConfigurationManagerAttributes { CustomDrawer = WoodWeights.DrawPlank }));
            PoleWeight = config.Bind("Wood pole", "Pole weight", Rules.PoleLbPerMetre, new ConfigDescription(
                "Weight per meter of pole. Thicker poles weigh more.",
                new AcceptableValueRange<float>(Rules.WoodLeast, Rules.PoleWeightMost), new ConfigurationManagerAttributes { CustomDrawer = WoodWeights.DrawPole }));
            PlankWeight.SettingChanged += (s,e) => WoodWeights.Changed();
            PoleWeight.SettingChanged += (s,e) => WoodWeights.Changed();
            PalletNailToSnap = config.Bind("Wood pallet", "Pallet must be nailed to snap cargo", true,
                "Off: cargo also snaps onto a pallet that isn't nailed.");
            CargoNailToMove = config.Bind("Wood pallet", "Cargo must be nailed to move with pallet", true,
                "Off: a picked-up pallet carries all its snapped cargo.");
            TarpWear = config.Bind("Canvas", "Tarp wearing", true,
                "Tied tarps lose 10 health a day and tear at 0. Off: wear pauses.");
            WaterDamage.SettingChanged += (s,e) => { foreach(var c in CargoCondition.Active) c.RefreshSettings(); };
            WaterDamageHint.SettingChanged += (s,e) => { foreach(var c in CargoCondition.Active) c.RefreshHint(); };
            TarpWear.SettingChanged += (s,e) => { tarpWearWas = TarpCloth.Rebase(tarpWearWas); };
            tarpWearWas = TarpWear.Value;
            TarpColour = config.Bind("Canvas", "Tarp colour", Rules.TarpDefault, new ConfigDescription(
                "Color new tarps are tied in. R on a tarp's knot gives it this color, then the next.",
                null, new ConfigurationManagerAttributes { DispName = "Tarp color", CustomDrawer = TarpColours.Draw }));
            TarpColourCode = config.Bind("Canvas", "Tarp colour code", "#FFFFFF", new ConfigDescription(
                "Custom Color as #RRGGBB.",
                null, new ConfigurationManagerAttributes { DispName = "Tarp color code", Browsable = false }));
            TarpColours.ReadOld();
            VisibleTraders = config.Bind("Traders", "Visible traders", true,
                "Show trader ships within 3 km. Off: they trade unseen.");
            VisibleTraders.SettingChanged += (s,e) => EconomyOverhaul.VisibleTraders.SettingChanged();
            config.Bind("Uninstall", "Prepare to uninstall", "", new ConfigDescription(
                "Removes the mod's items, ends a rental, charges open loans. Then save, quit and remove the mod. Click twice.",
                null, new ConfigurationManagerAttributes { CustomDrawer = Uninstall.Draw, HideDefaultButton = true }));
        }
    }

    internal static class KeyPanel
    {
        private static readonly List<KeyValuePair<GUIContent, ConfigEntry<KeyboardShortcut>>> rows = new List<KeyValuePair<GUIContent, ConfigEntry<KeyboardShortcut>>>();
        private static ConfigEntry<KeyboardShortcut> waiting;
        private static KeyCode[] codes;
        private static bool open;
        internal static IEnumerable<string> Rows => rows.Select(r => r.Value.Definition.Section + ": " + r.Key.text);
        internal static void Clear() { rows.Clear(); waiting = null; }
        internal static ConfigEntry<KeyboardShortcut> Add(ConfigEntry<KeyboardShortcut> entry, string shown)
        {
            rows.Add(new KeyValuePair<GUIContent, ConfigEntry<KeyboardShortcut>>(new GUIContent(shown, entry.Description.Description), entry));
            return entry;
        }
        internal static void Draw(ConfigEntryBase entry)
        {
            bool shown = open; string section = null;
            GUILayout.BeginVertical();
            if (GUILayout.Button(shown ? "[-] Key bindings" : "[+] Key bindings", GUILayout.ExpandWidth(true))) { open = !shown; waiting = null; }
            if (shown)
                foreach (var row in rows)
                {
                    if (row.Value.Definition.Section != section) GUILayout.Label(section = row.Value.Definition.Section);
                    Row(row.Key, row.Value);
                }
            GUILayout.EndVertical();
        }
        private static void Row(GUIContent name, ConfigEntry<KeyboardShortcut> key)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(160));
            if (waiting == key)
            {
                GUILayout.Label("Press a key", GUILayout.ExpandWidth(true));
                GUIUtility.keyboardControl = -1;
                if (GUILayout.Button("Cancel", GUILayout.ExpandWidth(false))) waiting = null;
                else if (Event.current.type == EventType.Repaint) Read(key);
            }
            else
            {
                if (GUILayout.Button(key.Value.ToString(), GUILayout.ExpandWidth(true))) waiting = key;
                if (GUILayout.Button("Clear", GUILayout.ExpandWidth(false))) key.Value = KeyboardShortcut.Empty;
                if (GUILayout.Button("Reset", GUILayout.ExpandWidth(false))) key.Value = (KeyboardShortcut)key.DefaultValue;
            }
            GUILayout.EndHorizontal();
        }
        private static void Read(ConfigEntry<KeyboardShortcut> key)
        {
            var input = UnityInput.Current;
            if (codes == null) codes = input.SupportedKeyCodes.Where(c => c != KeyCode.None && c != KeyCode.Mouse0).ToArray();
            foreach (var code in codes)
                if (input.GetKeyUp(code)) { key.Value = new KeyboardShortcut(code, codes.Where(c => input.GetKey(c)).ToArray()); waiting = null; return; }
        }
    }

    internal static class Notice
    {
        internal const float Fill = .92f;
        private static float width;
        internal static void Show(string text) { if (NotificationUi.instance) NotificationUi.instance.ShowNotification(Wrap(text)); }
        internal static void ShowFor(string text, float seconds) { if (NotificationUi.instance) NotificationUi.instance.ShowNotification(Wrap(text), seconds); }
        internal static string Wrap(string text)
        {
            var ui = NotificationUi.instance; var mesh = ui ? Fields.Get<TextMesh>(ui, "text") : null;
            if (!mesh || !mesh.font || string.IsNullOrEmpty(text)) return text;
            if (width <= 0) width = BoxWidth(ui, mesh) * Fill;
            if (width <= 0) return text;
            return string.Join("\n", text.Split('\n').Select(line => WrapLine(mesh, line)).ToArray());
        }
        internal static float Measure(TextMesh mesh, string line)
        {
            mesh.font.RequestCharactersInTexture(line, mesh.fontSize, mesh.fontStyle); float w = 0;
            foreach (char c in line) if (mesh.font.GetCharacterInfo(c, out var info, mesh.fontSize, mesh.fontStyle)) w += info.advance * .1f * mesh.characterSize;
            return w;
        }
        private static string WrapLine(TextMesh mesh, string line)
        {
            var lines = new List<string>(); string current = "";
            foreach (var word in line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string next = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && Measure(mesh, next) > width) { lines.Add(current); current = word; } else current = next;
            }
            if (current.Length > 0) lines.Add(current);
            return string.Join("\n", lines.ToArray());
        }
        internal static float BoxWidth(NotificationUi ui, TextMesh mesh)
        {
            var box = Fields.Get<GameObject>(ui, "UI"); if (!box) return 0;
            float best = 0; Transform parchment = null;
            foreach (var f in box.GetComponentsInChildren<MeshFilter>(true))
                if (f.gameObject != mesh.gameObject && f.sharedMesh && f.sharedMesh.bounds.size.x * Scale(f.transform, box.transform) > best)
                { best = f.sharedMesh.bounds.size.x * Scale(f.transform, box.transform); parchment = f.transform; }
            float unit = Scale(mesh.transform, box.transform);
            return parchment && unit > 0 ? best / unit : 0;
        }
        private static float Scale(Transform t, Transform root) { float s = 1; for (; t && t != root; t = t.parent) s *= Mathf.Abs(t.localScale.x); return s; }
    }

    internal static class GameText
    {
        internal static GameObject Bare(GameObject source, Transform parent, string name)
        {
            var copy = UnityEngine.Object.Instantiate(source, parent); copy.name = name;
            foreach (var extra in copy.GetComponents<Component>()) if (!(extra is Transform) && !(extra is TextMesh) && !(extra is MeshRenderer)) UnityEngine.Object.DestroyImmediate(extra);
            foreach (var child in copy.transform.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
            return copy;
        }
    }

    public sealed class LoanAction : GoPointerButton
    {
        internal Action action;
        internal Action<float> along;
        internal Material ownedMaterial;
        internal Mesh ownedMesh;
        internal void SetTint(Color tint)
        {
            if (ownedMaterial && ownedMaterial.HasProperty("_Color")) ownedMaterial.color = tint;
        }
        public override void Start() { base.Start(); UpdateColor(); }
        public override void OnActivate() { if (!unclickable) action?.Invoke(); }
        public override void OnActivateHit(RaycastHit hit) { if (!unclickable && along != null) along(Rules.SliderPart(transform.InverseTransformPoint(hit.point).x)); }
        internal bool At(Ray ray, out float part)
        {
            part = 0; var t = transform; float face = t.InverseTransformPoint(ray.origin).z < 0 ? -BookPage.BarThick / 2 : BookPage.BarThick / 2;
            if (!new Plane(t.forward, t.TransformPoint(0, 0, face)).Raycast(ray, out float far)) return false;
            part = Rules.SliderPart(t.InverseTransformPoint(ray.GetPoint(far)).x); return true;
        }
        private void OnDestroy() { if (ownedMaterial) Destroy(ownedMaterial); if (ownedMesh) Destroy(ownedMesh); }
    }

    internal static class BookUI
    {
        internal static readonly Color Ink = Color.black, Warning = Color.black;
        private const float TextScale = .8f, PlateDepth = .012f;
        private const int TextSize = 64;
        internal const float ClickLock = .5f, Flat = .014f;
        internal static string RegionName(int r) => Content.Region(r)?.Name ?? "";
        internal static float MeasureLine(TextMesh text, string value)
        {
            if (!text || !text.font) return float.PositiveInfinity;
            text.font.RequestCharactersInTexture(value, text.fontSize, text.fontStyle);
            var fit = text.GetComponent<LoanTextFit>(); float scale = fit ? fit.originalScale.x : text.transform.localScale.x;
            float width = 0;
            foreach (char character in value)
                if (text.font.GetCharacterInfo(character, out var info, text.fontSize, text.fontStyle))
                    width += info.advance * .1f * text.characterSize * scale;
            return width;
        }
        internal static float Measure(Font font, string value, float size)
        {
            if (!font || string.IsNullOrEmpty(value)) return 0;
            font.RequestCharactersInTexture(value, TextSize, FontStyle.Normal);
            float scale = size * TextScale / 6.4f, width = 0;
            foreach (char character in value)
                if (font.GetCharacterInfo(character, out var info, TextSize, FontStyle.Normal))
                    width += info.advance * .1f * scale;
            return width;
        }
        internal static string Money(int amount, string currency) => amount.ToString("N0") + " " + currency;
        internal static bool TryWalletAfterDebit(int before, int debit, out int after)
        {
            long candidate = (long)before - debit;
            if (candidate < int.MinValue || candidate > int.MaxValue) { after = before; return false; }
            after = (int)candidate; return true;
        }
        internal static Vector3 Position(float x, float y, float depth = .022f) => new Vector3(-x, depth, -y);
        internal static TextMesh Text(Transform parent, Font font, string text, float x, float y, float size,
            float width = 0, TextAnchor anchor = TextAnchor.LowerLeft, Color? color = null,
            TextMesh nativeStyle = null, bool keepNativeSize = false)
        {
            var go = new GameObject("Respondentia text"); go.layer = parent.gameObject.layer; go.transform.SetParent(parent, false);
            go.transform.localPosition = Position(x, y);
            go.transform.localRotation = nativeStyle
                ? Quaternion.Inverse(parent.rotation) * nativeStyle.transform.rotation
                : Quaternion.LookRotation(Vector3.down, Vector3.back);
            var parentScale = parent.lossyScale;
            var nativeScale = nativeStyle ? nativeStyle.transform.lossyScale : Vector3.zero;
            go.transform.localScale = nativeStyle && keepNativeSize
                ? new Vector3(nativeScale.x / Mathf.Max(parentScale.x, .0001f), nativeScale.y / Mathf.Max(parentScale.y, .0001f), nativeScale.z / Mathf.Max(parentScale.z, .0001f))
                : Vector3.one * (size * TextScale / 6.4f);
            var t = go.AddComponent<TextMesh>(); t.font = nativeStyle ? nativeStyle.font : font;
            t.fontSize = nativeStyle ? nativeStyle.fontSize : TextSize; t.characterSize = nativeStyle ? nativeStyle.characterSize : 1;
            t.fontStyle = nativeStyle ? nativeStyle.fontStyle : FontStyle.Normal;
            t.anchor = nativeStyle ? nativeStyle.anchor : anchor;
            t.alignment = nativeStyle ? nativeStyle.alignment : anchor == TextAnchor.LowerRight ? TextAlignment.Right : anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter ? TextAlignment.Center : TextAlignment.Left;
            t.color = color ?? Ink; t.richText = false; t.lineSpacing = nativeStyle ? nativeStyle.lineSpacing : .58f; t.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = t.font.material;
            if (width > 0) { var fit = go.AddComponent<LoanTextFit>(); fit.maxWidth = width; fit.originalScale = go.transform.localScale; }
            return t;
        }
        internal static LoanAction Button(Transform parent, MeshRenderer native, Font font, string label,
            float x, float y, float width, float height, Action action, Color tint, out TextMesh text, bool useNativeLabelStyle = false)
        {
            var go = new GameObject("Respondentia " + label); go.layer = native.gameObject.layer; go.transform.SetParent(parent, false);
            var mesh = native.GetComponent<MeshFilter>().sharedMesh;
            var material = new Material(native.sharedMaterial); if (material.HasProperty("_Color")) material.color = tint;
            Vector3 targetCenter = Position(x, y, PlateDepth);
            LoanAction button;
            if (useNativeLabelStyle)
            {
                Vector3 sourceCenter = parent.InverseTransformPoint(native.transform.TransformPoint(mesh.bounds.center));
                targetCenter.y = sourceCenter.y;
                go.transform.localPosition = parent.InverseTransformPoint(native.transform.position) + targetCenter - sourceCenter;
                go.transform.localRotation = Quaternion.Inverse(parent.rotation) * native.transform.rotation;
                var parentScale = parent.lossyScale; var sourceScale = native.transform.lossyScale;
                go.transform.localScale = new Vector3(sourceScale.x / Mathf.Max(parentScale.x, .0001f),
                    sourceScale.y / Mathf.Max(parentScale.y, .0001f), sourceScale.z / Mathf.Max(parentScale.z, .0001f));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                var nativeCollider = native.GetComponent<BoxCollider>();
                var collider = go.AddComponent<BoxCollider>();
                if (nativeCollider) { collider.center = nativeCollider.center; collider.size = nativeCollider.size; collider.isTrigger = nativeCollider.isTrigger; }
                else { collider.center = mesh.bounds.center; collider.size = mesh.bounds.size; }
                button = go.AddComponent<LoanAction>();
            }
            else button = Sheet(go, native, mesh, label, targetCenter, width, height, material);
            button.action = action; button.ownedMaterial = material; button.lookText = label;
            var nativeText = useNativeLabelStyle ? native.GetComponentInChildren<TextMesh>(true) : null;
            text = Text(parent, font, label, x, y, .019f, width * .94f, TextAnchor.MiddleCenter, null, nativeText, useNativeLabelStyle);
            if (nativeText)
            {
                var frameBounds = InFrameBounds(native, parent);
                Vector3 nativeTextPosition = parent.InverseTransformPoint(nativeText.transform.position);
                Vector3 relativeLabel = nativeTextPosition - frameBounds.center;
                text.transform.localPosition = targetCenter + relativeLabel;
            }
            return button;
        }
        internal static LoanAction Surface(Transform parent, MeshRenderer native, string label, float x, float y, float width, float height, Material material)
        {
            var go = new GameObject("Respondentia " + label); go.layer = native.gameObject.layer; go.transform.SetParent(parent, false);
            var button = Sheet(go, native, native.GetComponent<MeshFilter>().sharedMesh, label, Position(x, y, PlateDepth), width, height, material);
            button.lookText = label; return button;
        }
        private static LoanAction Sheet(GameObject go, MeshRenderer native, Mesh mesh, string label, Vector3 targetCenter, float width, float height, Material material)
        {
            var frame = native.transform.parent.parent.parent;
            var rotation = Quaternion.Inverse(frame.rotation) * native.transform.rotation;
            var raw = mesh.bounds; var bounds = new Bounds(rotation * raw.center, Vector3.zero);
            for (int i = 0; i < 8; i++) bounds.Encapsulate(rotation * (raw.center + Vector3.Scale(raw.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            go.transform.localPosition = targetCenter;
            go.transform.localScale = new Vector3(width / bounds.size.x, .006f / Mathf.Max(bounds.size.y, .001f), height / bounds.size.z);
            var surface = new GameObject(label + " bookmark"); surface.layer = go.layer; surface.transform.SetParent(go.transform, false);
            surface.transform.localPosition = -bounds.center; surface.transform.localRotation = rotation;
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            surface.AddComponent<MeshRenderer>().sharedMaterial = material;
            var collider = surface.AddComponent<BoxCollider>(); collider.center = raw.center; collider.size = raw.size;
            return surface.AddComponent<LoanAction>();
        }
        internal static Bounds InFrameBounds(MeshRenderer renderer, Transform frame)
        {
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var raw = mesh.bounds;
            var bounds = new Bounds(frame.InverseTransformPoint(renderer.transform.TransformPoint(raw.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = raw.center + Vector3.Scale(raw.extents, new Vector3(
                    (i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                bounds.Encapsulate(frame.InverseTransformPoint(renderer.transform.TransformPoint(corner)));
            }
            return bounds;
        }
    }

    internal struct BookBit
    {
        internal string Text; internal int Coin;
        internal const int Wording = -2;
        public static implicit operator BookBit(string text) => new BookBit { Text = text ?? "", Coin = -1 };
        internal static BookBit Words(string text) => new BookBit { Text = text ?? "", Coin = Wording };
        internal static BookBit Of(int coin) => new BookBit { Text = OfficeUiParts.ShortCoin(coin), Coin = coin };
    }

    internal sealed class BookText
    {
        internal readonly TextMesh Mesh; private readonly Vector3 scale; private readonly float most; private string shown;
        internal BookText(TextMesh mesh, float most) { Mesh = mesh; scale = mesh.transform.localScale; this.most = most; shown = mesh.text; Fit(); }
        internal void Set(string value) { value = value ?? ""; if (value == shown) return; shown = value; Mesh.text = value; Fit(); }
        internal void Paint(Color colour) => Mesh.color = colour;
        private void Fit()
        {
            Mesh.transform.localScale = scale; if (most <= 0) return;
            float wide = BookUI.MeasureLine(Mesh, shown); if (wide > most) Mesh.transform.localScale = scale * (most / wide);
        }
    }

    internal sealed class BookRow
    {
        internal readonly LoanAction Button; private readonly MeshRenderer look; private readonly Material on, off; private bool lit;
        internal BookRow(LoanAction button, Material on, Material off, bool lit) { Button = button; look = button.GetComponent<MeshRenderer>(); this.on = on; this.off = off; this.lit = lit; }
        internal void Light(bool value) { if (value == lit) return; lit = value; look.sharedMaterial = value ? on : off; }
        internal void Hide() { if (look.enabled) look.enabled = false; }
    }

    internal sealed class BookPlate
    {
        internal readonly LoanAction Button; internal readonly BookText Label; private readonly BookPage page; private readonly MeshRenderer look; private Color tint; private bool grey;
        internal BookPlate(BookPage page, LoanAction button, BookText label, Color tint, bool grey) { this.page = page; Button = button; Label = label; look = button.GetComponent<MeshRenderer>(); this.tint = tint; this.grey = grey; }
        internal void Look(Color value, bool off)
        {
            if (value == tint && off == grey) return; tint = value; grey = off;
            look.sharedMaterial = page.PlateLook(value, off); Button.unclickable = off;
        }
    }

    internal sealed class BookBar
    {
        private readonly MeshRenderer fill; private readonly float x0, y0, x1, y1; private float part = float.NaN;
        internal BookBar(MeshRenderer fill, float x0, float y0, float x1, float y1) { this.fill = fill; this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
        internal void Set(float value)
        {
            value = Mathf.Clamp01(value); if (value == part) return; part = value; fill.enabled = value > 0;
            if (value > 0) BookPage.Place(fill.transform, x0, y0, x0 + (x1 - x0) * value, y1, BookPage.FillDepth);
        }
    }

    internal sealed class BookMood
    {
        private readonly Transform mark; private readonly float x0, y0, x1, y1; private int at = int.MinValue;
        internal BookMood(Transform mark, float x0, float y0, float x1, float y1) { this.mark = mark; this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
        internal void Set(int opinion)
        {
            if (opinion == at) return; at = opinion; float m = BookPage.Along(x0, x1, opinion);
            BookPage.Place(mark, m - 4, y0 - 7, m + 4, y1 + 7, BookPage.MarkDepth);
        }
    }

    internal sealed class BookRun
    {
        private readonly BookPage page; private readonly float px, basePy, size, most; private readonly TextAnchor at; private readonly Color? colour;
        private readonly List<BookText> made = new List<BookText>(); private BookBit[] shown;
        internal BookRun(BookPage page, float px, float basePy, float size, TextAnchor at, Color? colour, float most) { this.page = page; this.px = px; this.basePy = basePy; this.size = size; this.at = at; this.colour = colour; this.most = most; }
        internal void Set(params BookBit[] bits)
        {
            if (Same(bits)) return;
            foreach (var t in made) if (t.Mesh) UnityEngine.Object.Destroy(t.Mesh.gameObject);
            made.Clear(); shown = (BookBit[])bits.Clone(); page.Lay(made, shown, px, basePy, size, at, colour, most);
        }
        private bool Same(BookBit[] bits)
        {
            if (shown == null || shown.Length != bits.Length) return false;
            for (int i = 0; i < bits.Length; i++) if (shown[i].Coin != bits[i].Coin || shown[i].Text != bits[i].Text) return false;
            return true;
        }
    }

    internal sealed class BookPager
    {
        internal readonly BookPlate Back, Next; internal readonly BookText Label;
        internal BookPager(BookPlate back, BookPlate next, BookText label) { Back = back; Next = next; Label = label; }
    }

    internal sealed class BookSlider
    {
        internal readonly BookRun Value; internal readonly BookBar Bar; private readonly LoanAction grip; private readonly Transform knob; private readonly float x0, x1, y; private float part = float.NaN;
        internal BookSlider(BookRun value, BookBar bar, LoanAction grip, Transform knob, float x0, float x1, float y) { Value = value; Bar = bar; this.grip = grip; this.knob = knob; this.x0 = x0; this.x1 = x1; this.y = y; }
        internal bool At(Ray ray, out float value) { value = 0; return grip && grip.At(ray, out value); }
        internal void Move(float value)
        {
            value = Mathf.Clamp01(value); if (value == part) return; part = value; Bar.Set(value);
            float k = x0 + (x1 - x0) * value; BookPage.Place(knob, k - 6, y + 22, k + 6, y + 56, BookPage.MarkDepth);
        }
    }

    internal sealed class BookPageStore : MonoBehaviour
    {
        private readonly Dictionary<long, Material> owned = new Dictionary<long, Material>(); private bool hooked;
        internal Material Look(long key, Func<Material> make) { if (!owned.TryGetValue(key, out var m) || !m) owned[key] = m = make(); return m; }
        internal Material Letters(Font font, bool white)
        {
            return Look(BookPage.Key(white ? 5 : 4, font.GetInstanceID()), () =>
            {
                var m = new Material(font.material); var shader = Shader.Find("GUI/Text Shader"); if (shader) m.shader = shader; if (white) m.color = Color.white;
                if (!hooked) { Font.textureRebuilt += Refresh; hooked = true; }
                return m;
            });
        }
        private void Refresh(Font font)
        {
            if (!font) return;
            if (owned.TryGetValue(BookPage.Key(4, font.GetInstanceID()), out var a) && a) a.mainTexture = font.material.mainTexture;
            if (owned.TryGetValue(BookPage.Key(5, font.GetInstanceID()), out var b) && b) b.mainTexture = font.material.mainTexture;
        }
        private void OnDestroy() { if (hooked) Font.textureRebuilt -= Refresh; foreach (var m in owned.Values) if (m) Destroy(m); owned.Clear(); }
    }

    internal sealed class BookPage
    {
        internal const float Unit = 1776.8f, Left = 285, LeftEnd = 905, Right = 1020, RightEnd = 1640, WordsDrop = .40f, FiguresDrop = .27f;
        internal const float BarThick = .01f, BoxDepth = .0135f, LineDepth = .0137f, MarkDepth = .0138f, GroundDepth = .0132f, FillDepth = .0136f, FrontDepth = .021f;
        private const float MidX = 960f, MidY = 545.4f, AtX = .165f, AtY = .154f, Lens = 1482.6f, Eye = .8484f, Gap = .22f, Step = 157, Wide = 149;
        internal static readonly Color Red = new Color32(58, 2, 1, 255), Orange = new Color32(74, 14, 0, 255), Green = new Color32(0, 7, 1, 255), Soft = new Color(0f, 0f, 0f, .75f), Plain = Color.black, Gold = new Color32(190, 140, 40, 255);
        internal static readonly Color Blue = new Color(.38f, .8f, 1f), Warm = new Color(1f, .55f, .22f), Off = new Color(.74f, .71f, .66f);
        private static readonly Color Ground = new Color32(112, 86, 66, 255), Blank = new Color32(120, 92, 70, 255);
        private static readonly float[] MoodEdges = { -100, -70, -21, 21, 70, 100 };
        private static readonly Color[] MoodColours = { new Color32(122, 34, 26, 255), new Color32(168, 96, 40, 255), new Color32(140, 112, 88, 255), new Color32(84, 118, 62, 255), new Color32(48, 92, 44, 255) };

        internal readonly Transform Parent; internal readonly Font Writing, Figures;
        private readonly MeshRenderer plate, row; private readonly Material rowOn, rowOff; private readonly BookPageStore store;
        private readonly Dictionary<int, Font> coins = new Dictionary<int, Font>();

        private BookPage(Transform parent, Font writing, Font figures, MeshRenderer plate, MeshRenderer row, Material rowOn, Material rowOff)
        {
            Parent = parent; Writing = writing; Figures = figures; this.plate = plate; this.row = row; this.rowOn = rowOn; this.rowOff = rowOff;
            store = parent.GetComponent<BookPageStore>(); if (!store) store = parent.gameObject.AddComponent<BookPageStore>();
        }
        private BookPage(BookPage whole, Transform parent)
        {
            Parent = parent; Writing = whole.Writing; Figures = whole.Figures; plate = whole.plate; row = whole.row; rowOn = whole.rowOn; rowOff = whole.rowOff; store = whole.store; coins = whole.coins;
        }
        internal BookPage On(Transform parent) => new BookPage(this, parent);
        internal static BookPage Open(Transform parent)
        {
            var log = MissionListUI.instance; var trade = EconomyUI.instance; if (!parent || !log || !trade) return null;
            Font writing = OfficeUiParts.FontOf(log, "Architect", null), figures = OfficeUiParts.FontOf(log, "Kaushan", null); if (!writing || !figures) return null;
            var looks = Fields.Get<Material[]>(trade, "buttonMaterials");
            var plate = Fields.Get<EconomyUIButton>(trade, "buyButton").GetComponent<MeshRenderer>();
            var row = Fields.Get<EconomyUIButton[]>(trade, "goodsListButtons").First(b => b && b.GetComponent<MeshFilter>()).GetComponent<MeshRenderer>();
            return new BookPage(parent, writing, figures, plate, row, looks[2], looks[0]);
        }

        internal static float X(float px) => AtX + (px - MidX) / Unit;
        internal static float Y(float py) => AtY - (py - MidY) / Unit;
        internal static float PixelsAt(float depth) => Lens / (Eye - depth);
        internal static float Middle(float top, float height, float size) => top + height / 2 + .315f * size * Unit;
        internal static float Along(float x0, float x1, float opinion) => x0 + (x1 - x0) * (opinion + 100f) / 200f;
        internal static float Start(float px, float total, TextAnchor at) => at == TextAnchor.LowerRight ? px - total : at == TextAnchor.LowerCenter ? px - total / 2 : px;
        internal static float Shrink(float total, float most) => most > 0 && total > most ? most / total * .995f : 1f;
        internal static long Key(int kind, int value) => (long)kind << 32 | (uint)value;
        internal static float Spaced(float[] wide, bool[] tight, float gap)
        {
            float total = 0;
            for (int i = 0; i < wide.Length; i++) { if (i + 1 < wide.Length && !tight[i + 1]) wide[i] += gap; total += wide[i]; }
            return total;
        }
        internal static List<string> Lines(string text, float width, Func<string, float> measure)
        {
            var lines = new List<string>(); string line = "";
            foreach (var word in (text ?? "").Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && measure(next) > width) { lines.Add(line); line = word; } else line = next;
            }
            lines.Add(line); return lines;
        }
        internal static void CoinLook(string font, out float size, out float lift, out float tail)
        {
            size = 1; lift = 0; tail = 0; font = font ?? "";
            if (font.IndexOf("Callimundial", StringComparison.OrdinalIgnoreCase) >= 0) { size = 1.1f; lift = .24f; tail = .35f; }
            else if (font.IndexOf("Polo", StringComparison.OrdinalIgnoreCase) >= 0) lift = .56f;
            else if (font.IndexOf("IMMORTAL", StringComparison.OrdinalIgnoreCase) >= 0) lift = .13f;
        }
        internal static void Place(Transform t, float x0, float y0, float x1, float y1, float depth)
        {
            float k = PixelsAt(depth);
            t.localPosition = BookUI.Position(AtX + ((x0 + x1) / 2 - MidX) / k, AtY - ((y0 + y1) / 2 - MidY) / k, depth);
            t.localScale = new Vector3((x1 - x0) / k, (y1 - y0) / k, 1);
        }
        private static int Pack(Color colour) { Color32 c = colour; return c.r << 24 | c.g << 16 | c.b << 8 | c.a; }

#pragma warning disable SW014
        internal Font CoinFont(int coin)
        {
            if (coins.TryGetValue(coin, out var font)) return font;
            font = Figures; var fx = CurrencyExchangeUI.instance;
            if (fx)
                foreach (var b in fx.GetComponentsInChildren<CurrencyExchangeUIButton>(true))
                    if (Fields.Get<object>(b, "function").ToString() == "selectSellCurrency" && Fields.Get<int>(b, "index") == coin)
                    { var t = b.GetComponentInChildren<TextMesh>(true); if (t && t.font) font = t.font; break; }
            coins[coin] = font; return font;
        }
#pragma warning restore SW014
        internal Material PlateLook(Color tint, bool off) => store.Look(Key(off ? 2 : 1, Pack(tint)), () =>
        {
            var m = new Material(plate.sharedMaterial); if (m.HasProperty("_Color")) m.color = tint; if (off) m.mainTexture = null; return m;
        });

        private BookText Make(Font font, string s, float px, float basePy, float size, TextAnchor at, Color? colour, float drop, float lift, float widthPx, bool white)
        {
            var t = BookUI.Text(Parent, font, s, X(px), Y(basePy) - drop * size + lift, size, 0, at);
            var p = t.transform.localPosition; t.transform.localPosition = new Vector3(p.x, BookUI.Flat, p.z);
            t.GetComponent<MeshRenderer>().sharedMaterial = store.Letters(font, white); t.color = colour ?? Plain;
            return new BookText(t, widthPx / Unit);
        }
        internal BookText Text(string s, float px, float basePy, float size, TextAnchor at = TextAnchor.LowerLeft, Color? colour = null, bool figures = false, float widthPx = 0) =>
            Make(figures ? Figures : Writing, s, px, basePy, size, at, colour, figures ? FiguresDrop : WordsDrop, 0, widthPx, false);
        internal BookText Coin(string s, int coin, float px, float basePy, float size, Color? colour = null)
        {
            var font = CoinFont(coin); CoinLook(font.name, out _, out float lift, out _);
            return Make(font, s, px, basePy, size, TextAnchor.LowerLeft, colour, WordsDrop, lift * size, 0, true);
        }
        internal float Wrap(string s, float px, float basePy, float size, float widthPx, float step, Color? colour = null)
        {
            foreach (var line in Lines(s, widthPx, w => BookUI.Measure(Writing, w, size) * Unit)) { Text(line, px, basePy, size, TextAnchor.LowerLeft, colour); basePy += step; }
            return basePy;
        }
        internal BookRun Run(float px, float basePy, float size, TextAnchor at, Color? colour, float mostPx, params BookBit[] bits)
        {
            var run = new BookRun(this, px, basePy, size, at, colour, mostPx); run.Set(bits); return run;
        }
        internal void Lay(List<BookText> made, BookBit[] bits, float px, float basePy, float size, TextAnchor at, Color? colour, float mostPx)
        {
            var wide = new float[bits.Length]; var tight = new bool[bits.Length];
            for (int i = 0; i < bits.Length; i++)
            {
                var b = bits[i]; tight[i] = b.Text.Length > 0 && b.Text[0] == ')';
                if (b.Coin < 0) { wide[i] = BookUI.Measure(b.Coin == BookBit.Wording ? Writing : Figures, b.Text, size) * Unit; continue; }
                var font = CoinFont(b.Coin); CoinLook(font.name, out float grow, out _, out float tail);
                wide[i] = BookUI.Measure(font, b.Text, size * grow) * Unit - tail * size * Unit;
            }
            float total = Spaced(wide, tight, size * Unit * Gap);
            if (mostPx > 0 && total > mostPx) { Lay(made, bits, px, basePy, size * Shrink(total, mostPx), at, colour, 0); return; }
            float from = Start(px, total, at);
            for (int i = 0; i < bits.Length; i++)
            {
                var b = bits[i];
                if (b.Coin < 0) made.Add(Text(b.Text, from, basePy, size, TextAnchor.LowerLeft, colour, b.Coin != BookBit.Wording));
                else { CoinLook(CoinFont(b.Coin).name, out float grow, out _, out _); made.Add(Coin(b.Text, b.Coin, from, basePy, size * grow, colour)); }
                from += wide[i];
            }
        }

        internal BookRow Row(float x0, float y0, float x1, float y1, bool on, Action action = null)
        {
            var b = BookUI.Surface(Parent, row, "", X((x0 + x1) / 2), Y((y0 + y1) / 2), (x1 - x0) / Unit, (y1 - y0) / Unit, on ? rowOn : rowOff);
            b.action = action; return new BookRow(b, rowOn, rowOff, on);
        }
        internal BookPlate Plate(string label, float x0, float y0, float x1, float y1, Color tint, float size = .0155f, bool off = false, Action action = null)
        {
            var b = BookUI.Surface(Parent, plate, label, X((x0 + x1) / 2), Y((y0 + y1) / 2), (x1 - x0) / Unit, (y1 - y0) / Unit, PlateLook(tint, off));
            b.action = action; b.unclickable = off;
            var t = Text(label, (x0 + x1) / 2 + 4, (y0 + y1) / 2 + .315f * size * Unit, size, TextAnchor.LowerCenter, null, false, x1 - x0 - 30);
            return new BookPlate(this, b, t, tint, off);
        }
        private MeshRenderer Quad(float x0, float y0, float x1, float y1, float depth)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.layer = Parent.gameObject.layer; go.transform.SetParent(Parent, false); go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);
            Place(go.transform, x0, y0, x1, y1, depth); return go.GetComponent<MeshRenderer>();
        }
        internal MeshRenderer Box(float x0, float y0, float x1, float y1, Color colour, float depth = BoxDepth)
        {
            var r = Quad(x0, y0, x1, y1, depth); r.sharedMaterial = store.Look(Key(0, Pack(colour)), () => new Material(Shader.Find("Unlit/Color")) { color = colour }); return r;
        }
        internal MeshRenderer Line(float x0, float x1, float y, float thick = 1f) => Box(x0, y - thick / 2, x1, y + thick / 2, Plain, LineDepth);
        internal void Frame(float x0, float y0, float x1, float y1, float w = 3f, float depth = BoxDepth)
        {
            Box(x0 - w, y0 - w, x1 + w, y0, Plain, depth); Box(x0 - w, y1, x1 + w, y1 + w, Plain, depth); Box(x0 - w, y0, x0, y1, Plain, depth); Box(x1, y0, x1 + w, y1, Plain, depth);
        }
        internal MeshRenderer Face(Texture picture, float x0, float y0, float x1, float y1, float w = 3f)
        {
            Frame(x0, y0, x1, y1, w, FrontDepth); if (!picture) return Box(x0, y0, x1, y1, Blank, FrontDepth);
            var r = Quad(x0, y0, x1, y1, FrontDepth); r.sharedMaterial = store.Look(Key(3, picture.GetInstanceID()), () => new Material(Shader.Find("Unlit/Texture")) { mainTexture = picture }); return r;
        }
        internal void Flag(Texture picture, float x1, float y0, float y1)
        {
            float x0 = x1 - (y1 - y0) * (picture ? Mathf.Clamp(picture.width / (float)picture.height, .5f, 2f) : 1.5f); Face(null, x0, y0, x1, y1); if (!picture) return;
            Quad(x0, y0, x1, y1, FrontDepth).sharedMaterial = store.Look(Key(6, picture.GetInstanceID()), () => new Material(Shader.Find("Sprites/Default")) { mainTexture = picture });
        }
        internal LedgerOrnament Ornament(float x0, float x1, float y)
        {
            var o = LedgerOrnament.Create(Parent, "book ornament", X(x0), X(x1), Y(y)); o.transform.localPosition = new Vector3(0, BookUI.Flat - LedgerOrnament.Depth, 0); return o;
        }
        internal BookBar Bar(float x0, float y0, float x1, float y1, float part, Color fill)
        {
            Frame(x0, y0, x1, y1, 2f); Box(x0, y0, x1, y1, Ground, GroundDepth);
            var bar = new BookBar(Box(x0, y0, x1, y1, fill, FillDepth), x0, y0, x1, y1); bar.Set(part); return bar;
        }
        internal BookMood Mood(float x0, float y0, float x1, float y1, int opinion)
        {
            Frame(x0, y0, x1, y1, 2f);
            for (int i = 0; i + 1 < MoodEdges.Length; i++) Box(Along(x0, x1, MoodEdges[i]), y0, Along(x0, x1, MoodEdges[i + 1]), y1, MoodColours[i]);
            var mood = new BookMood(Box(x0, y0, x1, y1, Plain, MarkDepth).transform, x0, y0, x1, y1); mood.Set(opinion); return mood;
        }
        internal BookText Pair(string label, string value, float x, float y, float at, Color? colour = null, float size = .0135f)
        {
            Text(label, x, y, size); return Text(value, x + at, y, size * 1.08f, TextAnchor.LowerLeft, colour, true);
        }
        internal BookText Title(string head, string under, float x0, float x1, float rule = 196)
        {
            var t = Text(head, x0, 124, .026f, TextAnchor.LowerLeft, null, false, x1 - x0);
            if (under.Length > 0) Text(under, x0, 162, .0142f, TextAnchor.LowerLeft, null, false, x1 - x0);
            if (rule > 0) Ornament(x0, x1, rule); return t;
        }
        internal BookPager Pager(string label, float middle, float y, Action back = null, Action next = null)
        {
            var b = Plate("<", middle - 156, y - 21, middle - 104, y + 21, Color.white, .0155f, false, back); var n = Plate(">", middle + 104, y - 21, middle + 156, y + 21, Color.white, .0155f, false, next);
            return new BookPager(b, n, Text(label, middle, y + 8, .015f, TextAnchor.LowerCenter));
        }
        internal LoanAction Along(float x0, float y0, float x1, float y1, Action<float> set)
        {
            var r = Quad(x0, y0, x1, y1, GroundDepth); r.enabled = false; r.gameObject.name = "book slider bar";
            r.gameObject.AddComponent<BoxCollider>().size = new Vector3(1, 1, BarThick);
            var b = r.gameObject.AddComponent<LoanAction>(); b.along = set; return b;
        }
        internal BookSlider Slider(string name, float x0, float x1, float y, float part, Action less, Action more, Action<float> set, params BookBit[] value)
        {
            Text(name, x0, y, .0175f); var shown = Run(x1, y, .019f, TextAnchor.LowerRight, null, 0, value);
            Plate("-", x0, y + 18, x0 + 56, y + 60, Color.white, .02f, false, less); Plate("+", x1 - 56, y + 18, x1, y + 60, Color.white, .02f, false, more);
            var grip = set != null ? Along(x0 + 76, y + 18, x1 - 76, y + 60, set) : null;
            var slider = new BookSlider(shown, Bar(x0 + 76, y + 32, x1 - 76, y + 46, part, Gold), grip, Box(x0, y, x1, y, Plain, MarkDepth).transform, x0 + 76, x1 - 76, y); slider.Move(part); return slider;
        }
        internal BookRow[] Tabs(float x, string[] names, float[] wide, int on, Action<int> pick = null)
        {
            var rows = new BookRow[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int k = i; rows[i] = Row(x, 76, x + wide[i], 112, i == on, pick == null ? (Action)null : () => pick(k));
                Text(names[i], x + wide[i] / 2, 101, .0138f, TextAnchor.LowerCenter, null, false, wide[i] - 14); x += wide[i] + 10;
            }
            return rows;
        }
        internal BookPager Listing(string title, string[] names, string[] values, float x0, float x1, float y, string page, Action back = null, Action next = null)
        {
            Text(title, x0, y, .0155f); BookPager pager = null;
            if (page != null)
            {
                var b = Plate("", x1 - 124, y - 26, x1 - 86, y + 8, Color.white, .0125f, false, back); Text("<", x1 - 104, y - 1, .0155f, TextAnchor.LowerCenter); var label = Text(page, x1 - 62, y - 1, .0118f, TextAnchor.LowerCenter);
                var n = Plate("", x1 - 38, y - 26, x1, y + 8, Color.white, .0125f, false, next); Text(">", x1 - 18, y - 1, .0155f, TextAnchor.LowerCenter); pager = new BookPager(b, n, label);
            }
            for (int i = 0; i < names.Length; i++) { Text(names[i], x0, y + 32 + i * 28, .0128f, TextAnchor.LowerLeft, null, false, x1 - x0 - 82); Text(values[i], x1, y + 32 + i * 28, .0138f, TextAnchor.LowerRight, null, true); }
            return pager;
        }
        internal BookRun Entry(string label, float x0, float x1, float y, params BookBit[] value) { Text(label, x0, y, .0135f); return Run(x1 - 2, y, .0146f, TextAnchor.LowerRight, null, 330, value); }
        internal BookPlate[] Actions(float x, string[] labels, int warm, float size, int off, params Action[] actions)
        {
            var plates = new BookPlate[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                bool grey = (off >> i & 1) != 0;
                plates[i] = Plate(labels[i], x + i * Step, 846, x + i * Step + Wide, 896, grey ? Off : i == warm ? Warm : Blue, size, grey, i < actions.Length ? actions[i] : null);
            }
            return plates;
        }
    }

    public sealed class LoanTextFit : MonoBehaviour
    {
        internal float maxWidth; internal Vector3 originalScale;
        private string last; private float lastWidth = float.NaN; private TextMesh text;
        private void LateUpdate()
        {
            if (!text) text = GetComponent<TextMesh>();
            if (last == text.text && lastWidth == maxWidth) return; last = text.text; lastWidth = maxWidth;
            transform.localScale = originalScale;
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            float widest = 0, current = 0;
            foreach (char c in text.text)
            {
                if (c == '\n') { widest = Mathf.Max(widest, current); current = 0; }
                else if (text.font.GetCharacterInfo(c, out var info, text.fontSize, text.fontStyle)) current += info.advance * .1f * text.characterSize * originalScale.x;
            }
            widest = Mathf.Max(widest, current);
            if (widest > maxWidth) transform.localScale = originalScale * (maxWidth / widest);
        }
    }

    internal static class BookLog
    {
        private static readonly Dictionary<string, float> last = new Dictionary<string, float>();
        internal static void Error(string where, Exception e)
        {
            float now = Time.realtimeSinceStartup;
            if (last.TryGetValue(where, out float at) && now - at < 60) return;
            last[where] = now;
            Plugin.Log?.LogError("Trade book error while " + where + ": " + e);
        }
    }

    public sealed class BlackBookText : MonoBehaviour
    {
        private Material material;
        private TextMesh text;
        internal static void Apply(TextMesh text)
        { text.color=Color.black; if(!text.GetComponent<BlackBookText>())text.gameObject.AddComponent<BlackBookText>().Build(text); }
        private void Build(TextMesh value)
        {
            text=value; var shader=Shader.Find("GUI/Text Shader");
            material=new Material(text.font.material);if(shader)material.shader=shader;
            text.GetComponent<Renderer>().sharedMaterial=material;
            Font.textureRebuilt+=Refresh;
        }
        private void Refresh(Font font){if(text&&text.font==font&&material)material.mainTexture=font.material.mainTexture;}
        private void OnDestroy(){Font.textureRebuilt-=Refresh;if(material)Destroy(material);}
    }

    internal sealed class LedgerOrnament : MonoBehaviour
    {
        private const float ReferenceScale = .00032f;
        private const float HalfStroke = 2f * ReferenceScale;
        internal const float Depth = .022f;
        private Mesh ownedMesh;
        private Material ownedMaterial;

        private void OnDestroy()
        {
            if (ownedMesh) Destroy(ownedMesh);
            if (ownedMaterial) Destroy(ownedMaterial);
        }

        internal static LedgerOrnament Create(Transform parent, string name, float left, float right, float centerY)
        {
            var curl = new List<Vector2> { new Vector2(91, 123) };
            Bezier(curl, new Vector2(78, 123), new Vector2(69, 116), new Vector2(69, 105));
            Bezier(curl, new Vector2(69, 98), new Vector2(74, 91), new Vector2(81, 91));
            Bezier(curl, new Vector2(87, 91), new Vector2(93, 96), new Vector2(93, 102));
            Bezier(curl, new Vector2(93, 107), new Vector2(89, 111), new Vector2(84, 111));

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (float mirrorY in new[] { 1f, -1f })
            {
                var path = new List<Vector2>();
                for (int i = curl.Count - 1; i >= 0; i--)
                    path.Add(Map(curl[i], left, 1, centerY, mirrorY));
                for (int i = 0; i < curl.Count; i++)
                    path.Add(Map(curl[i], right, -1, centerY, mirrorY));
                Stroke(path, vertices, triangles);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds(); mesh.RecalculateNormals();
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(Shader.Find("Unlit/Color")) { color = Color.black };
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var owner = go.AddComponent<LedgerOrnament>();
            owner.ownedMesh = mesh; owner.ownedMaterial = material;
            return owner;
        }

        private static Vector2 Map(Vector2 point, float edgeX, float mirrorX, float centerY, float mirrorY)
        {
            return new Vector2(edgeX + mirrorX * (point.x - 67) * ReferenceScale,
                centerY + mirrorY * (129.5f - point.y) * ReferenceScale);
        }

        private static void Bezier(List<Vector2> points, Vector2 p1, Vector2 p2, Vector2 p3)
        {
            Vector2 p0 = points[points.Count - 1];
            for (int step = 1; step <= 24; step++)
            {
                float t = step / 24f, u = 1f - t;
                points.Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3);
            }
        }

        private static void Stroke(List<Vector2> path, List<Vector3> vertices, List<int> triangles)
        {
            int first = vertices.Count;
            for (int i = 0; i < path.Count; i++)
            {
                Vector2 tangent = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                Vector2 offset = new Vector2(-tangent.y, tangent.x) * HalfStroke;
                vertices.Add(Position(path[i] + offset)); vertices.Add(Position(path[i] - offset));
                if (i == 0) continue;
                int a = first + (i - 1) * 2;
                DoubleSidedTriangle(triangles, a, a + 1, a + 2);
                DoubleSidedTriangle(triangles, a + 1, a + 3, a + 2);
            }
            RoundCap(path[0], vertices, triangles);
            RoundCap(path[path.Count - 1], vertices, triangles);
        }

        private static void RoundCap(Vector2 center, List<Vector3> vertices, List<int> triangles)
        {
            int first = vertices.Count; vertices.Add(Position(center));
            const int steps = 16;
            for (int i = 0; i < steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                vertices.Add(Position(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * HalfStroke));
            }
            for (int i = 0; i < steps; i++) DoubleSidedTriangle(triangles, first, first + i + 1, first + (i + 1) % steps + 1);
        }

        private static Vector3 Position(Vector2 point) => BookUI.Position(point.x, point.y, Depth);

        private static void DoubleSidedTriangle(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(c); triangles.Add(b); triangles.Add(a);
        }
    }

    internal static class CursorRay
    {
        private static readonly AccessTools.FieldRef<MouseButtonPointer, Camera> camera = AccessTools.FieldRefAccess<MouseButtonPointer, Camera>("uiCam");
        private static readonly AccessTools.FieldRef<MouseButtonPointer, bool> mouse = AccessTools.FieldRefAccess<MouseButtonPointer, bool>("trackMouse");
        internal static bool At(out Ray ray)
        {
            ray = default; var p = MouseButtonPointer.instance; var c = p ? camera(p) : null; if (!c) return false;
            ray = c.ScreenPointToRay(mouse(p) ? Input.mousePosition : c.WorldToScreenPoint(p.controllerPointer.position)); return true;
        }
    }

    internal static class OfficeUiParts
    {
        private static GameObject stash;
        internal static GameObject Clone(GameObject source, Transform parent, bool worldPose)
        {
            if (!stash) { stash = new GameObject("trade office UI stash"); stash.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(stash); }
            var copy = UnityEngine.Object.Instantiate(source, stash.transform, worldPose);
            foreach (var c in copy.GetComponentsInChildren<Component>(true))
                if (c is GoPointerButton && !(c is LoanAction) || c is cakeslice.Outline) UnityEngine.Object.DestroyImmediate(c);
            copy.transform.SetParent(parent, worldPose);
            copy.SetActive(true);
            return copy;
        }
        internal static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        internal static Transform FindStart(Transform root, string start) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(start, StringComparison.Ordinal));
        internal static LoanAction Action(GameObject go, Action action, string look)
        {
            var a = go.GetComponent<LoanAction>() ?? go.AddComponent<LoanAction>(); a.action = action; a.lookText = look; return a;
        }
#pragma warning disable SW014
        internal static Font FontOf(Component root, string name, Font fallback) =>
            root.GetComponentsInChildren<TextMesh>(true).Select(t => t.font).FirstOrDefault(f => f && f.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
            ?? Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f => f && f.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) ?? fallback;
#pragma warning restore SW014
        internal static void Click() { if (UISoundPlayer.instance) UISoundPlayer.instance.PlayUIClickSound(); }
        internal static void Leave(GameObject page) { if (!page) return; page.SetActive(false); UnityEngine.Object.Destroy(page); }
        internal static void LookAgain()
        {
            if (!GameState.inCursorMenu || !CursorRay.At(out var ray)) return;
            Physics.SyncTransforms();
            if (!Physics.Raycast(ray, out var hit, 160f, 32)) return;
            var b = hit.collider.GetComponent<LoanAction>(); if (b && !b.unclickable) b.Look(null);
        }
        internal static void Take() { MouseLook.ToggleMouseLookAndCursor(false); Refs.SetPlayerControl(false); }
        internal static void Give() { MouseLook.ToggleMouseLookAndCursor(true); Refs.SetPlayerControl(true); }
        internal static string ShortCoin(int c) => Content.Coin(c);
        internal static string Wrap(TextMesh tm, string text, float width)
        {
            var result = new System.Text.StringBuilder(); string line = "";
            foreach (var word in (text ?? "").Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && BookUI.MeasureLine(tm, next) > width) { result.Append(line).Append('\n'); line = word; } else line = next;
            }
            return result.Append(line).ToString();
        }
    }

    [Serializable] public sealed class SaveState
    {
        internal const int Current = 7;
        public int version = Current;
        public int chronosReputation;
        public FxState fx;
        public double trafficTime;
        public List<MarketState> markets = new List<MarketState>();
        public List<BoatState> fleet = new List<BoatState>();
        public List<CargoState> cargo = new List<CargoState>();
        public List<MissionState> missions = new List<MissionState>();
        public double[] fractionalPenalty = new double[Content.RegionCount];
        public List<int> removedCargo = new List<int>();
        public double loanPauseUntil;
        public List<BottomryLoan> bottomry = new List<BottomryLoan>();
        public int bottomryNextId;
        public List<SeizedPledge> seized = new List<SeizedPledge>();
        public List<DefaultBlock> defaults = new List<DefaultBlock>();
        public List<int> burned = new List<int>();
        public int bottomryDay;
        public RentalState rental;
        public List<int> unrentable = new List<int>();
        public List<int> homeLater = new List<int>();
        public List<BookSnapshot> bookSnapshots = new List<BookSnapshot>();
        public int bookNextId;
        public List<int> playerBook = new List<int>();
        public int reportDay;
        [System.Runtime.Serialization.OptionalField] public List<TarpState> tarps = new List<TarpState>();
        [System.Runtime.Serialization.OptionalField] public List<TarpState> otherTarps = new List<TarpState>();
        [System.Runtime.Serialization.OptionalField] public double savedHour;
        [System.Runtime.Serialization.OptionalField] public DemandState demand;
        [System.Runtime.Serialization.OptionalField] public List<ReportState> reportTable;
        [System.Runtime.Serialization.OptionalField] public bool tutorialRespondentia;
        [System.Runtime.Serialization.OptionalField] public bool tutorialBottomry;
        [System.Runtime.Serialization.OptionalField] public bool tutorialOffice;
        [System.Runtime.Serialization.OptionalField] public OfficeState office;
        [System.Runtime.Serialization.OptionalField] public List<BoatState> playerFleet;
        [System.Runtime.Serialization.OptionalField] public List<ReceiptState> receipts = new List<ReceiptState>();
        internal SaveState Copy() => (SaveState)MemberwiseClone();
    }

    internal static class StateCodec
    {
        private static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(typeof(SaveState),
            new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = int.MaxValue });

        internal const string BinaryPrefix = "EOB7:";
        private static System.Runtime.Serialization.Formatters.Binary.BinaryFormatter Formatter() =>
            new System.Runtime.Serialization.Formatters.Binary.BinaryFormatter { Binder = TypeBinder.Instance };
        private static int lastEncoded = 1 << 20;
        internal static string Encode(SaveState state)
        {
            if (state == null || state.version != SaveState.Current) throw new InvalidDataException("Economic state of version " + state?.version + " is not migrated to " + SaveState.Current);
            using (var stream = new MemoryStream(lastEncoded + lastEncoded / 8))
            {
                Formatter().Serialize(stream, state); lastEncoded = Math.Max(1024, (int)stream.Length);
                return BinaryPrefix + Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length);
            }
        }
        internal static SaveState Decode(string slot)
        {
            if (slot == null || !slot.StartsWith(BinaryPrefix, StringComparison.Ordinal)) return Read(slot);
            SaveState result;
            using (var stream = new MemoryStream(Convert.FromBase64String(slot.Substring(BinaryPrefix.Length))))
                result = Formatter().Deserialize(stream) as SaveState ?? throw new InvalidDataException("Economic save's binary data holds no economic state");
            if (result.version < 7) throw new InvalidDataException("Economic binary save of state version " + result.version);
            return Finish(result);
        }
        internal static string Restamp(string slot, double hour)
        {
            var state = Decode(slot);
            if (state.savedHour <= 0) return slot;
            state.savedHour = hour; state.version = SaveState.Current;
            return Encode(state);
        }
        internal static string SlotJson(string slot) => slot != null && slot.StartsWith(BinaryPrefix, StringComparison.Ordinal) ? Write(Decode(slot)) : slot;
        internal sealed class TypeBinder : System.Runtime.Serialization.SerializationBinder
        {
            internal static readonly TypeBinder Instance = new TypeBinder();
            private static readonly Assembly Own = typeof(SaveState).Assembly, Core = typeof(object).Assembly;
            private static readonly string OwnName = Own.GetName().Name, CoreName = Core.GetName().Name;
            internal static readonly HashSet<Type> Allowed = Graph(typeof(SaveState));
            private readonly Dictionary<string, Type> found = new Dictionary<string, Type>();
            public override Type BindToType(string assemblyName, string typeName)
            {
                string name = typeName + ", " + assemblyName;
                lock (found)
                {
                    if (!found.TryGetValue(name, out var type))
                    {
                        type = Type.GetType(name, Resolve, null, true);
                        if (!Allowed.Contains(type)) throw new InvalidDataException("Economic save names a type it may not hold: " + type.FullName);
                        found.Add(name, type);
                    }
                    return type;
                }
            }
            private static Assembly Resolve(AssemblyName name) => name.Name == OwnName ? Own : name.Name == CoreName ? Core :
                throw new InvalidDataException("Economic save names an assembly it may not hold: " + name.Name);
            private static HashSet<Type> Graph(Type root)
            {
                var set = new HashSet<Type>(); var todo = new Stack<Type>(); todo.Push(root);
                while (todo.Count > 0)
                {
                    var t = todo.Pop(); if (!set.Add(t)) continue;
                    if (t.IsArray) todo.Push(t.GetElementType());
                    if (t.IsGenericType) foreach (var a in t.GetGenericArguments()) todo.Push(a);
                    if (t.Assembly == Own) foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) if (!f.IsNotSerialized) todo.Push(f.FieldType);
                }
                return set;
            }
        }

        internal static string Write(SaveState state)
        {
            if (state == null || state.version != SaveState.Current) throw new InvalidDataException("Economic state of version " + state?.version + " is not migrated to " + SaveState.Current);
            using (var stream = new MemoryStream()) { Serializer().WriteObject(stream, Tabled(state)); return Encoding.UTF8.GetString(stream.ToArray()); }
        }
        private static SaveState Tabled(SaveState state)
        {
            var table = new List<ReportState>(); var numbers = new Dictionary<ReportState, int>();
            int[] Numbers(List<ReportState> reports)
            {
                if (reports == null) return null;
                var ids = new int[reports.Count];
                for (int i = 0; i < ids.Length; i++)
                {
                    var r = reports[i] ?? throw new InvalidDataException("Economic state holds an empty price report");
                    if (!numbers.TryGetValue(r, out int id)) { id = table.Count; numbers.Add(r, id); table.Add(r); }
                    ids[i] = id;
                }
                return ids;
            }
            var copy = state.Copy(); copy.reportTable = table;
            copy.markets = state.markets?.Select(m =>
            {
                if (m == null) return null;
                var c = m.Copy(); c.reportIds = Numbers(m.reports); c.incomingIds = Numbers(m.incoming); c.reports = c.incoming = null; return c;
            }).ToList();
            copy.fleet = state.fleet?.Select(b =>
            {
                if (b == null) return null;
                var c = b.Copy(); c.reportIds = Numbers(b.reports); c.reports = null; return c;
            }).ToList();
            return copy;
        }
        private static void Untable(SaveState s)
        {
            var table = s.reportTable;
            if (table == null || !table.All(Report)) throw new InvalidDataException("Economic save's price report table is missing or damaged");
            List<ReportState> Reports(int[] ids)
            {
                if (ids == null) return null;
                var list = new List<ReportState>(ids.Length);
                foreach (int id in ids)
                {
                    if (id < 0 || id >= table.Count) throw new InvalidDataException("Economic save's price report " + id + " is outside its table of " + table.Count);
                    list.Add(table[id]);
                }
                return list;
            }
            if (s.markets != null) foreach (var m in s.markets) if (m != null) { m.reports = Reports(m.reportIds); m.incoming = Reports(m.incomingIds); m.reportIds = m.incomingIds = null; }
            if (s.fleet != null) foreach (var b in s.fleet) if (b != null) { b.reports = Reports(b.reportIds); b.reportIds = null; }
            s.reportTable = null;
        }
        private static void Share(SaveState s)
        {
            var shared = new Dictionary<ReportState, ReportState>(SameReport.Instance); int total = 0;
            void Join(List<ReportState> reports)
            {
                if (reports == null) return;
                for (int i = 0; i < reports.Count; i++, total++)
                    if (shared.TryGetValue(reports[i], out var one)) reports[i] = one; else shared.Add(reports[i], reports[i]);
            }
            foreach (var m in s.markets) { Join(m.reports); Join(m.incoming); }
            foreach (var b in s.fleet) Join(b.reports);
            Plugin.Log?.LogAlways("Economic save of state version " + s.version + ": its " + total + " price reports joined into " + shared.Count + " shared ones (written as version " + SaveState.Current + " from the next save).");
        }
        private sealed class SameReport : IEqualityComparer<ReportState>
        {
            internal static readonly SameReport Instance = new SameReport();
            public bool Equals(ReportState a, ReportState b) => ReferenceEquals(a, b) || a != null && b != null && a.port == b.port && a.day == b.day &&
                a.approved == b.approved && a.cap.Equals(b.cap) && a.surplus.Equals(b.surplus) && a.deficit.Equals(b.deficit) &&
                a.supply.SequenceEqual(b.supply) && a.values.SequenceEqual(b.values) && a.buy.SequenceEqual(b.buy) && a.sell.SequenceEqual(b.sell);
            public int GetHashCode(ReportState r) => unchecked(((r.port * 397) ^ r.day) * 397 ^ r.cap.GetHashCode());
        }
        internal static SaveState Read(string json)
        {
            SaveState result;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) result = (SaveState)Serializer().ReadObject(stream);
            if (result?.version >= 6) Untable(result);
            return Finish(result);
        }
        private static SaveState Finish(SaveState result)
        {
            Content.Grow(result, Content.Rates(), Content.FloatingCurrencies, Content.GameGoods());
            if (result != null && result.tarps == null) result.tarps = new List<TarpState>();
            if (result != null && result.otherTarps == null) result.otherTarps = new List<TarpState>();
            if (result != null) result.receipts = TradeReceipts.Clean(result.receipts);
            if (result?.demand != null && result.demand.heard == null) result.demand.heard = new List<int>();
            var dropped = Fleet.DropAbsent(result);
            if (dropped.Count > 0) Plugin.Log?.LogWarning("Economic save with " + (result.fleet.Count + dropped.Count) + " traders: " + dropped.Count + " dropped, their pack's mod not loaded (" + string.Join(", ", dropped.Select(b => b.group + " of " + b.home + ", id " + b.id).ToArray()) + ").");
            int added = Fleet.TopUp(result);
            if (added > 0) Plugin.Log?.LogWarning("Economic save with " + (result.fleet.Count - added) + " traders: " + added + " added (" + string.Join(", ", result.fleet.Skip(result.fleet.Count - added).Select(b => b.group + " of " + b.home + " at port " + b.origin).ToArray()) + ").");
            Validate(result);
            if (result.version < 6) Share(result);
            float[] values = null;
            void OneValues(List<ReportState> reports) { if (reports != null) foreach (var r in reports) { if (values == null) values = r.values; else if (!ReferenceEquals(r.values, values) && r.values.SequenceEqual(values)) r.values = values; } }
            foreach (var m in result.markets) { OneValues(m.reports); OneValues(m.incoming); }
            foreach (var b in result.fleet) OneValues(b.reports);
            foreach (var b in result.fleet) { var d = FleetDefinitions.Current.FirstOrDefault(x => x.Matches(b)); if (d != null) { b.speed = d.Speed; b.wait = d.Wait; b.units = Math.Max(b.units, d.Units); } }
            return result;
        }
        private static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
        private static bool PortId(int id) => Content.Saved(id);
        private static bool Snapshot(BookSnapshot x) => x != null && PortId(x.port) && Finite(x.seen) && x.buy != null && x.buy.Length >= Content.GoodCount && x.sell != null && x.sell.Length >= Content.GoodCount;
        private static bool Report(ReportState r) => r != null && PortId(r.port) && r.cap > 0 && Finite(r.cap) &&
            r.supply?.Length >= Content.GoodCount && r.values?.Length >= Content.GoodCount && r.buy?.Length >= Content.GoodCount && r.sell?.Length >= Content.GoodCount &&
            r.supply.All(x => Finite(x)) && r.values.All(x => Finite(x));
        internal static bool ValidDeparture(DepartureState d) => d != null && d.boat >= 0 && PortId(d.origin) && PortId(d.destination) &&
            d.goods != null && d.goods.Length <= 200 && d.goods.All(Rules.TradedGood) &&
            Finite(d.departure) && Finite(d.arrival) && d.arrival >= d.departure && Finite(d.calendarHour) &&
            (d.group == null || FleetDefinitions.KnownGroup(d.group));
        internal static void Validate(SaveState s)
        {
            bool valid = s != null && s.version >= 4 && s.version <= SaveState.Current && s.chronosReputation >= 0 && s.chronosReputation <= Reputations.Cap && s.markets != null && s.fleet != null && s.cargo != null && s.missions != null &&
                s.fractionalPenalty?.Length >= Content.RegionCount && s.removedCargo != null &&
                Finite(s.trafficTime) && s.fractionalPenalty.All(x => Finite(x) && x >= 0 && x < 1) && Finite(s.savedHour) && s.savedHour >= 0 &&
                Finite(s.loanPauseUntil) && s.bottomry != null && s.seized != null && s.bottomryNextId >= 0 &&
                s.bottomry.All(Bottomry.Valid) && s.bottomry.Select(b => b.id).Distinct().Count() == s.bottomry.Count &&
                s.seized.All(p => p != null && p.pledge > 0) && s.seized.Select(p => p.pledge).Distinct().Count() == s.seized.Count &&
                s.defaults != null && s.defaults.All(d => d != null && Rules.RegionIndex(d.region) && Rules.RegionIndex(d.currency)) &&
                s.burned != null && s.burned.All(i => i > 0) && s.bottomryDay >= 0 &&
                (s.rental == null || s.rental.ship > 0 && Rules.RegionIndex(s.rental.region) && Rules.RegionIndex(s.rental.currency) &&
                    s.rental.charges >= 0 && s.rental.deposit >= 0 && s.rental.daily > 0 && s.rental.startDay >= 0 && s.rental.lastDay >= s.rental.startDay) &&
                s.unrentable != null && s.unrentable.All(i => i > 0) && s.homeLater != null && s.homeLater.All(i => i > 0);
            if (!valid) throw new InvalidDataException("Incomplete or unsupported economic save");
            if (s.fx != null) Fx.Validate(s.fx);
            var seen = new HashSet<ReportState>();
            bool Checked(ReportState r) => r != null && (seen.Contains(r) || Report(r) && seen.Add(r));
            foreach (var market in s.markets)
                if (market?.lastDeparture != null && (!ValidDeparture(market.lastDeparture) || market.lastDeparture.origin != market.port))
                { Plugin.Log?.LogWarning("Discarded invalid historical departure report at port " + market.port); market.lastDeparture = null; }
            valid = s.markets.All(m => m != null && PortId(m.port) && Finite(m.bonus) && m.bonus >= 0 && m.developed >= 0 && m.developed <= Rules.DevelopLevels && Finite(m.kept) && m.kept >= 0 && Finite(m.timer) && Finite(m.warehouseTimer) &&
                m.reports != null && m.reports.All(Checked)) && s.markets.Select(m => m.port).Distinct().Count() == s.markets.Count;
            valid &= s.cargo.All(c => c != null && c.id > 0 && Rules.CargoGood(c.good) && Finite(c.health) && c.health >= 0 && c.health <= 100 && Finite(c.impact) && c.impact >= 0 && c.impact <= 100 &&
                Finite(c.fxPressure) && c.fxPressure >= 0 && (c.fxPressure == 0 || FxRules.Floats(c.fxCurrency)) &&
                (c.stainHistory == null || c.stainHistory.Length == CargoStainHistory.Bytes) &&
                (!c.loan || Rules.RegionIndex(c.region) && c.principal > 0 && c.interest >= 0 &&
                Finite(c.rate) && c.rate >= 0 && c.rate <= 1 && Finite(c.reservation) && c.reservation > 0)) && s.cargo.Select(c => c.id).Distinct().Count() == s.cargo.Count;
            valid &= s.fleet.Count == FleetDefinitions.Total && s.fleet.All(b => b != null && PortId(b.origin) && (b.destination == -1 || PortId(b.destination)) &&
                b.units > 0 && FleetDefinitions.Kind(b.group) is TraderKind kind && b.units <= kind.MaxUnits && b.weight > 0 && b.speed > 0 && Finite(b.speed) && Finite(b.wait) && Finite(b.remaining) && Finite(b.trip) &&
                b.network != null && b.network.Length > 0 && b.network.All(PortId) && b.goods != null && b.goods.Length <= b.units &&
                b.goods.All(Rules.TradedGood) && b.reports != null && b.reports.All(Checked) && b.lane >= 0 && b.lane < Rules.LaneLimit &&
                FleetDefinitions.KnownGroup(b.group)) && s.fleet.Select(b => b.id).Distinct().Count() == s.fleet.Count;
            valid &= s.missions.All(m => m != null && Content.MissionSaved(m.origin) && Content.MissionSaved(m.destination) && m.creditedDeliveries >= 0 &&
                m.category >= (int)MissionCategory.None && m.category <= (int)MissionCategory.Luxury && m.modifiers >= 0 && m.modifiers <= 15);
            bool Entry(BookEntry e) => e != null && PortId(e.port) && Finite(e.seen) && FleetDefinitions.KnownBookGroup(e.group);
            valid &= s.markets.All(m => (m.incoming == null || m.incoming.All(Checked)) &&
                (m.book == null || m.book.All(Entry)) && (m.bookIncoming == null || m.bookIncoming.All(Entry)) &&
                (m.released == null || m.released.Count <= 128));
            valid &= s.bookSnapshots == null || s.bookSnapshots.All(Snapshot) &&
                s.bookSnapshots.Select(x => x.id).Distinct().Count() == s.bookSnapshots.Count && s.bookSnapshots.All(x => x.id > 0 && x.id <= s.bookNextId);
            valid &= s.fleet.All(b => b.book == null || b.book.Count <= 128) && (s.playerBook == null || s.playerBook.Count <= 128);
            valid &= s.tarps != null && s.tarps.All(t => TarpRecords.ValidRecord(t) && TarpRecords.FourSpots(t)) && (s.otherTarps == null || s.otherTarps.All(TarpRecords.ValidRecord));
            valid &= s.demand == null || s.demand.events != null && s.demand.pickedGoods != null && s.demand.pickedPorts != null && s.demand.heard != null &&
                s.demand.events.Concat(s.demand.news ?? new List<DemandEvent>()).All(e => e != null && PortId(e.demand) && PortId(e.producer) && Rules.DemandGood(e.good) && Finite(e.amount) && Finite(e.added));
            if (!valid) throw new InvalidDataException("Economic save records failed integrity checks");
        }
    }

    internal static class CargoRecords
    {
        internal static CargoState Of(ShipItem item)
        {
            var save = item ? item.GetComponent<SaveablePrefab>() : null;
            return save && World.Cargo.TryGetValue(save.instanceId, out var record) ? record : null;
        }
        internal static void Destroyed(int id)
        {
            if (id <= 0 || !World.Cargo.ContainsKey(id)) return;
            if (World.Removed.Add(id)) World.State.removedCargo.Add(id);
            Prune();
        }
        internal static void Prune()
        {
            foreach (var c in World.State.cargo.Where(c => World.Removed.Contains(c.id) && !c.loan).ToArray())
            { World.State.cargo.Remove(c); World.Cargo.Remove(c.id); }
        }
        internal static bool Retires(int parent, bool comesBack) => parent != -2 && (parent != -3 || !comesBack);
        internal static bool ComesBack(SaveablePrefab save)
        {
            var manager = SaveLoadManager.instance; if (!manager) return true;
            int id = save.instanceId;
            foreach (var obj in manager.GetCurrentObjects())
            {
                var cached = obj && obj.localItems ? obj.localItems.GetCachedItems() : null;
                if (cached != null) foreach (var data in cached) if (data != null && data.instanceId == id) return true;
            }
            foreach (var other in manager.GetCurrentPrefabs()) if (other && other != save && other.instanceId == id) return true;
            return false;
        }
    }
    internal static class RetireCargoRecordPatch
    {
        internal static void Prefix(ShipItem __instance, out int __state)
        {
            __state = 0;
            if (!World.Ready || World.Loading || GameState.currentlyLoading || World.SaveBlocked) return;
            var save = __instance.GetComponent<SaveablePrefab>(); if (!save) return;
            int parent = save.GetParentObject();
            bool comesBack = parent == -3 && World.Cargo.ContainsKey(save.instanceId) && CargoRecords.ComesBack(save);
            if (CargoRecords.Retires(parent, comesBack)) __state = save.instanceId;
        }
        internal static void Postfix(int __state, bool __runOriginal) { if (__runOriginal) CargoRecords.Destroyed(__state); }
    }

    internal static class Startup
    {
        internal const double FrameBudgetMs = 250;
        internal const int MaxBatchSteps = 16384;
        private static IEnumerator job;
        private static UnityEngine.Random.State random;
        private static float readyAfter;
        private static bool restorePlaying, restoreControl;
        private static bool? deferredSave;
        private static double anchorHour, horizon, now;
        private static int generation;
        private static GUIStyle progressStyle;
        internal static bool Running { get; private set; }
        internal static bool Failed { get; private set; }
        internal static bool IsPreparing => job != null;
        internal static bool BlocksGameplay => IsPreparing || Failed;
        internal static string Progress { get; private set; }
        internal static int Preheated { get; private set; }
        internal static int Combined { get; private set; }
        internal static int Arrivals { get; private set; }
        internal static int Batches { get; private set; }
        internal static double CpuMs { get; private set; }
        internal static double PeakBatchMs { get; private set; }
        internal static double PeakStepMs { get; private set; }
        internal static double CalendarHour => Running ? anchorHour + (now - horizon) * .008 : World.CalendarHour;

        internal static void Begin(bool zeroStock)
        {
            Cancel();
            restorePlaying = GameState.playing;
            restoreControl = restorePlaying && !GameState.currentlyLoading;
            GameState.playing = false;
            if (restoreControl) Refs.SetPlayerControl(false);
            anchorHour = World.CalendarHour; now = 0;
            horizon = SimulationClock.MarketInterval(.72f) * SimulationClock.WarmupCycles;
            Preheated = Combined = Arrivals = Batches = 0;
            CpuMs = PeakBatchMs = PeakStepMs = 0;
            int seed = UnityEngine.Random.Range(1, int.MaxValue);
            var outer = UnityEngine.Random.state;
            UnityEngine.Random.InitState(seed); random = UnityEngine.Random.state;
            UnityEngine.Random.state = outer;
            readyAfter = Time.realtimeSinceStartup + 5;
            Progress = "Preparing economy: waiting for ports";
            job = Simulate(zeroStock);
        }

        internal static void Cancel()
        {
            (job as IDisposable)?.Dispose(); job = null;
            Running = Failed = false; deferredSave = null; generation++;
        }

        internal static void Pump(double budgetMs = FrameBudgetMs, int maxSteps = MaxBatchSteps)
        {
            if (!IsPreparing || Time.realtimeSinceStartup < readyAfter) return;
            var outer = UnityEngine.Random.state;
            var watch = Stopwatch.StartNew();
            UnityEngine.Random.state = random;
            bool finished = false;
            try
            {
                for (int i = 0; i < maxSteps; i++)
                {
                    double before = watch.Elapsed.TotalMilliseconds;
                    bool more = job.MoveNext();
                    PeakStepMs = Math.Max(PeakStepMs, watch.Elapsed.TotalMilliseconds - before);
                    if (!more) { finished = true; break; }
                    if (watch.Elapsed.TotalMilliseconds >= budgetMs) break;
                }
            }
            catch (Exception e)
            {
                (job as IDisposable)?.Dispose(); job = null; Running = false; Failed = true;
                World.SaveBlocked = true;
                Progress = "Economy preparation failed. Reload your save; see BepInEx log.";
                Plugin.Log?.LogError(Progress + " " + e);
            }
            finally
            {
                random = UnityEngine.Random.state; UnityEngine.Random.state = outer;
                double elapsed = watch.Elapsed.TotalMilliseconds;
                CpuMs += elapsed; PeakBatchMs = Math.Max(PeakBatchMs, elapsed); Batches++;
            }
            if (finished) Finish();
        }

        private sealed class MarketEvent
        {
            internal IslandMarket market;
            internal MarketState state;
            internal double interval, production, warehouse;
            internal int cycles;
        }

        private static IEnumerator Simulate(bool zeroStock)
        {
            Packs.Refresh();
            Running = true; World.Ready = true; Economy.Configure();
            var ports = new List<MarketEvent>();
            foreach (var row in Supply.ManagedRows())
            {
                var m = World.Market(row.Port); if (!m) continue;
                Supply.Apply(m);
                if (zeroStock)
                {
                    if (!Rules.ModStock(row.Port)) m.currentSupply = new float[m.production.Length];
                    Economy.EnsureKnownPrices(m, clear: true);
                    var office = m.GetComponent<IslandMissionOffice>();
                    if (office) Missions.Prefill(m, office, World.MarketData(row.Port));
                }
                var s = World.MarketData(row.Port);
                s.reports.Clear();
                int historyDay = (int)Math.Floor(CalendarHour / 24);
                foreach (var report in m.knownPrices) if (report != null) report.day = historyDay;
                Economy.Refresh(m);
                double interval = SimulationClock.MarketInterval(m.econCycleDuration);
                ports.Add(new MarketEvent { market = m, state = s, interval = interval,
                    production = interval, warehouse = SimulationClock.WarehouseInterval });
                yield return null;
            }
            if (ports.Count == 0) throw new InvalidOperationException("No managed markets registered for startup");
            for (int cycle = 0; cycle < SimulationClock.PreheatCycles; cycle++)
            {
#pragma warning disable SW058
                Progress = $"Preparing economy: preheat {cycle + 1} / {SimulationClock.PreheatCycles}";
#pragma warning restore SW058
                foreach (var p in ports) { Economy.Cycle(p.market); yield return null; }
                Preheated = cycle + 1;
            }
            Progress = "Preparing economy: preparing traders";
            foreach (var p in ports)
                foreach (var q in ports)
                {
                    if (p == q) continue;
                    var opening = Fleet.Report(q.state.reports, q.market.GetPortIndex());
                    if (opening != null && opening.approved) Fleet.Publish(p.market, p.state, opening);
                }
            var initialize = Fleet.InitializeSteps();
            while (initialize.MoveNext()) yield return null;
            double startTraffic = World.State.trafficTime;
            while (true)
            {
                double nextTime = double.PositiveInfinity;
                MarketEvent nextMarket = null; BoatState nextBoat = null; bool warehouse = false;
                foreach (var p in ports)
                    if (p.cycles < SimulationClock.WarmupCycles && p.production < nextTime)
                    { nextTime = p.production; nextMarket = p; }
                foreach (var p in ports)
                    if (!p.state.blocked && p.warehouse < nextTime)
                    { nextTime = p.warehouse; nextMarket = p; warehouse = true; }
                foreach (var boat in World.State.fleet)
                    if (now + boat.remaining < nextTime && !Fleet.LaidUp(boat))
                    { nextTime = now + boat.remaining; nextBoat = boat; }
                double target = Math.Min(nextTime, horizon);
                double elapsed = Math.Max(0, target - now);
                foreach (var boat in World.State.fleet) if (!Fleet.LaidUp(boat)) boat.remaining = Math.Max(0, boat.remaining - elapsed);
                now = target; World.State.trafficTime = startTraffic + now;
                if (nextTime > horizon) break;
                if (nextBoat != null)
                {
                    if (nextBoat.destination >= 0) Arrivals++;
                    var step = Fleet.StartupEvent(nextBoat);
                    try { while (step.MoveNext()) yield return null; }
                    finally { (step as IDisposable)?.Dispose(); }
                }
                else if (warehouse)
                {
                    nextMarket.state.pending = 3;
                    Missions.DrainWarehouse(nextMarket.market, nextMarket.state);
                    nextMarket.warehouse = now + SimulationClock.WarehouseInterval;
                }
                else
                {
                    bool wasBlocked = nextMarket.state.blocked;
                    Economy.Cycle(nextMarket.market);
                    if (wasBlocked) nextMarket.warehouse = now + SimulationClock.WarehouseInterval;
                    nextMarket.cycles++;
                    nextMarket.production = (nextMarket.cycles + 1) * nextMarket.interval;
                    int least = int.MaxValue;
                    for (int k = 0; k < ports.Count; k++) if (ports[k].cycles < least) least = ports[k].cycles;
                    Combined = least;
                }
#pragma warning disable SW058
                Progress = $"Preparing economy: combined warmup {Combined} / {SimulationClock.WarmupCycles}";
#pragma warning restore SW058
                yield return null;
            }
            foreach (var p in ports)
            {
                p.state.timer = Math.Max(0, p.production - horizon) * .008 * 100;
                p.state.warehouseTimer = (p.state.blocked ? SimulationClock.WarehouseInterval : Math.Max(0, p.warehouse - horizon)) * .008 * 125;
            }
            Fx.ResetInitial();
            World.State.reportDay = GameState.day;
            Demand.Midnight(GameState.day);
        }

        private static void Finish()
        {
            (job as IDisposable)?.Dispose(); job = null; Running = false;
            try
            {
                StateCodec.Validate(World.State);
                if (!GameState.playing) GameState.playing = restorePlaying;
                else if (!restorePlaying) Plugin.Log?.LogInfo("Play began during the economy preparation; it stays on.");
                if (restoreControl) Refs.SetPlayerControl(true);
                if (EconomyUI.instance && EconomyUI.instance.uiActive) EconomyUI.instance.RefreshPage();
                foreach (var p in World.State.markets) PortCapacityUI.RefreshVisible(p.port);
                Plugin.Log?.LogInfo($"Economy ready: {Preheated} preheat + {Combined} combined cycles; {World.State.fleet.Count} boats; {Arrivals} arrivals; {Batches} batches, {CpuMs:F1} ms CPU, peak batch {PeakBatchMs:F2} ms / step {PeakStepMs:F2} ms. No startup backlog.");
            }
            catch (Exception e)
            {
                Failed = true; World.SaveBlocked = true; GameState.playing = false;
                Progress = "Economy preparation failed. Reload your save; see BepInEx log.";
                Plugin.Log?.LogError(Progress + " " + e);
                return;
            }
            foreach (var step in Lifecycle.Prepared) step();
        }

        internal static bool RequestSave(bool compressed)
        {
            if (IsPreparing) { deferredSave = compressed; return false; }
            return World.CanSave(compressed);
        }
        internal static void SaveWhenReady()
        {
            if (!deferredSave.HasValue || BlocksGameplay || World.SaveBlocked || !SaveLoadManager.readyToSave || !GameState.playing || GameState.currentlyLoading) return;
            bool compressed = deferredSave.Value; deferredSave = null;
            SaveLoadManager.instance.SaveGame(compressed);
        }
        internal static IEnumerator Gate(IEnumerator native)
        {
            int run = generation;
            try
            {
                while (run == generation)
                {
                    while (BlocksGameplay && run == generation) yield return null;
                    if (run != generation || !native.MoveNext()) yield break;
                    run = generation;
                    while (BlocksGameplay && run == generation) yield return null;
                    if (run != generation) yield break;
                    yield return native.Current;
                }
            }
            finally { (native as IDisposable)?.Dispose(); }
        }
        internal static IEnumerator StartOnTime(IEnumerator native, StartMenu menu)
        {
            try
            {
                while (true)
                {
                    while (BlocksGameplay && menu && Fields.Get<bool>(menu, "fPressed")) yield return null;
                    if (!native.MoveNext()) yield break;
                    yield return native.Current;
                }
            }
            finally { (native as IDisposable)?.Dispose(); }
        }
        internal static void Draw()
        {
            if (!BlocksGameplay) return;
            float scale = Mathf.Clamp(Screen.height / 1080f, .8f, 2);
            var rect = new Rect((Screen.width - 580 * scale) / 2f, Screen.height * .62f, 580 * scale, 94 * scale);
            GUI.Box(rect, "");
            if (progressStyle == null) progressStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            progressStyle.fontSize = Mathf.RoundToInt(20 * scale);
            GUI.Label(new Rect(rect.x + 16 * scale, rect.y + 8 * scale, rect.width - 32 * scale, rect.height - 16 * scale), Progress, progressStyle);
        }
    }
    [HarmonyPatch(typeof(StartMenu), "MovePlayerToStartPos")]
    internal static class PrepareNewGamePatch { static void Postfix(ref IEnumerator __result) => __result = Startup.Gate(__result); }
    [HarmonyPatch(typeof(StartMenu), "LoadGameAnimation")]
    internal static class PrepareLoadPatch { static void Postfix(ref IEnumerator __result) => __result = Startup.Gate(__result); }
    [HarmonyPatch(typeof(Sun), "SunPaused")]
    internal static class PrepareClockPatch { static void Postfix(ref bool __result) { if (Startup.BlocksGameplay) __result = true; } }
    internal static class PrepareTradePatch { internal static bool Prefix() => !Startup.BlocksGameplay; }
    internal static class PrepareMissionsPatch { internal static bool Prefix() => !Startup.BlocksGameplay; }

    internal static class SimulationClock
    {
        internal const int PreheatCycles = 10, WarmupCycles = 50, CycleBudget = 8, FleetEventBudget = 128;
        internal const float NormalSpeed = .0003f;
        internal static double MarketInterval(float duration) => duration / (double)NormalSpeed / (.008 * 100);
        internal static double WarehouseInterval => .1 / NormalSpeed / (.008 * 125);
#pragma warning disable SW020
        internal static int Advance(ref double remaining, double elapsed, double interval, int budget, Action cycle, Func<bool> blocked = null)
        {
            remaining -= elapsed;
            int count = 0;
            while (remaining <= 0 && count < budget && !(blocked?.Invoke() ?? false))
            {
                remaining += interval;
                cycle(); count++;
            }
            return count;
        }
        internal static int Advance<T>(ref double remaining, double elapsed, double interval, int budget, T state, Action<T> cycle, Func<T, bool> blocked = null)
        {
            remaining -= elapsed;
            int count = 0;
            while (remaining <= 0 && count < budget && !(blocked != null && blocked(state)))
            {
                remaining += interval;
                cycle(state); count++;
            }
            return count;
        }
#pragma warning restore SW020
    }

    internal static class Clock
    {
        internal static float Now => Time.time;
        internal static float Real => Time.realtimeSinceStartup;
    }

    internal static class Uninstall
    {
        internal static bool Prepared { get; private set; }
        private static float armedUntil;
        internal static void Reset() { Prepared = false; armedUntil = 0; }
        internal static string Refusal() =>
            !GameState.playing || GameState.currentlyLoading || !World.Ready && !World.SaveBlocked ? "Load a game first" :
            Startup.BlocksGameplay ? "Wait until the economy preparation is done" :
            ForcedMove.Busy ? "Wait until the ship move is done" : null;
        internal static void Draw(ConfigEntryBase entry)
        {
            if (Prepared) { GUILayout.Label("Done: save, quit, then remove the mod."); return; }
            var refusal = Refusal();
            if (refusal != null) { GUILayout.Label(refusal); return; }
            bool armed = Time.realtimeSinceStartup < armedUntil;
            if (!GUILayout.Button(armed ? "Click again to confirm" : "Prepare to uninstall", GUILayout.ExpandWidth(true))) return;
            if (!armed) { armedUntil = Time.realtimeSinceStartup + 5; return; }
            armedUntil = 0; Run();
        }
        internal static int Run()
        {
            if (Prepared || Refusal() != null) return -1;
            foreach (var step in Lifecycle.Uninstall) step();
            Prepared = true; World.Ready = false; World.SaveBlocked = false;
            Plugin.Log.LogAlways("Prepared to uninstall: " + itemsRemoved + " items of the mod removed; the next save holds no data of the mod.");
            Notice.Show("EconomyOverhaul removed from this game (" + itemsRemoved + " items). Save, quit, then remove the mod.");
            return itemsRemoved;
        }
        private static int itemsRemoved;
        internal static void RemoveAll()
        {
            itemsRemoved = RemoveItems();
            foreach (var s in Resources.FindObjectsOfTypeAll<ShopItemSpawner>())
            {
                var p = s && s.gameObject.scene.IsValid() && s.itemPrefab ? s.itemPrefab.GetComponent<SaveablePrefab>() : null;
                if (p && Rules.ModItem(p.prefabIndex)) UnityEngine.Object.Destroy(s.gameObject);
            }
        }
        internal static int RemoveItems()
        {
            var manager = SaveLoadManager.instance; int removed = 0;
            var prefabs = manager.GetCurrentPrefabs().Where(p => p).ToList();
            foreach (var p in prefabs)
            {
                if (!Rules.ModItem(p.prefabIndex)) continue;
                var item = p.GetComponent<ShipItem>(); if (!item) continue;
                if (p.currentCrateId != 0)
                    foreach (var crate in prefabs.Where(c => c.instanceId == p.currentCrateId).Select(c => c.GetComponent<CrateInventory>()).Where(c => c))
                        crate.containedItems.Remove(item);
                item.DestroyItem(); removed++;
            }
            foreach (var o in manager.GetCurrentObjects() ?? new SaveableObject[0])
            {
                var cached = o && o.localItems ? o.localItems.GetCachedItems() : null;
                if (cached != null) removed += cached.RemoveAll(d => d != null && Rules.ModItem(d.prefabIndex));
            }
            return removed;
        }
        internal static float[] SavedSupply(IslandMarket m) => Prepared ? null : m.currentSupply;
        internal static PriceReport[] SavedPrices(IslandMarket m) => Prepared ? null : m.knownPrices;
        internal static int[] SavedWarehouse(IslandMissionOffice o) => Prepared ? null : o.GetData();
    }
    internal sealed class ConfigurationManagerAttributes { public Action<ConfigEntryBase> CustomDrawer; public bool? HideDefaultButton; public bool? HideSettingName; public bool? Browsable; public string DispName; public int? Order; }
    internal sealed class SteppedRange : AcceptableValueRange<float>
    {
        private readonly float step;
        internal SteppedRange(float least, float most, float step) : base(least, most) { this.step = step; }
        public override object Clamp(object value) => Mathf.Round((float)base.Clamp(value) / step) * step;
    }
    internal static class UninstallSavePatch
    {
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var supply = AccessTools.Field(typeof(IslandMarket), "currentSupply"); var prices = AccessTools.Field(typeof(IslandMarket), "knownPrices");
            var warehouse = AccessTools.Method(typeof(IslandMissionOffice), "GetData");
            int s = 0, p = 0, w = 0;
            foreach (var c in instructions)
            {
                if (c.LoadsField(supply)) { c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(Uninstall), nameof(Uninstall.SavedSupply)); s++; }
                else if (c.LoadsField(prices)) { c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(Uninstall), nameof(Uninstall.SavedPrices)); p++; }
                else if (c.Calls(warehouse)) { c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(Uninstall), nameof(Uninstall.SavedWarehouse)); w++; }
                yield return c;
            }
            if (s != 1 || p != 1 || w != 1) throw new InvalidOperationException("The game's save of markets changed (" + s + "/" + p + "/" + w + ")");
        }
    }

    internal static class Packs
    {
        private sealed class Slot
        {
            internal ContentPack Pack;
            internal PortRow Row;
            internal Port Port, Found;
            internal IslandMarket Market, FoundMarket, Native;
            internal float[] Production;
            internal float Cap, Cycle, Limit;
            internal bool Away;
        }
        private static Slot[] slots;
        private static List<ContentPack> on = new List<ContentPack>();
        private static bool initialized;
        private static float nextPoll;
        private static Slot[] Slots
        {
            get
            {
                if (slots != null) return slots;
                Content.Load();
                return slots = Content.Packs.SelectMany(pack => pack.Ports.Select(row => new Slot { Pack = pack, Row = row })).ToArray();
            }
        }

        internal static void Refresh()
        {
            if (Startup.Running) return;
            var all = Slots;
            bool changed = !initialized;
            foreach (var s in all)
            {
                s.FoundMarket = Find(s, out s.Found);
                if (s.Found != s.Port || s.FoundMarket != s.Market) changed = true;
            }
            foreach (var pack in Content.Packs) if (Complete(pack) != on.Contains(pack)) changed = true;
            if (changed)
            {
                var now = Content.Packs.Where(Complete).ToList();
                foreach (var s in all)
                {
                    var target = now.Contains(s.Pack) ? s.FoundMarket : null;
                    if (s.Native && s.Native != target) Restore(s);
                    if (target && (s.Native != target || s.Production == null)) Capture(s, target);
                    s.Port = s.Found; s.Market = s.FoundMarket;
                }
                on = now; initialized = true;
                var live = new Dictionary<int, float[]>();
                foreach (var s in all) if (on.Contains(s.Pack) && s.Production != null) live[s.Row.Port] = s.Production;
                foreach (string line in Supply.SetPacks(on, live)) Plugin.Log.LogInfo(line);
                if (Port.ports != null)
                    foreach (var port in Port.ports)
                    {
                        if (!port) continue;
                        var market = port.GetComponent<IslandMarket>();
                        if (market)
                        {
                            Supply.Apply(market);
                            if (Supply.Contains(market.GetPortIndex())) Economy.EnsureKnownPrices(market);
                        }
                    }
                foreach (var s in all) if (!on.Contains(s.Pack)) Restore(s);
                if (World.Ready)
                {
                    foreach (var s in all)
                    {
                        if (!on.Contains(s.Pack)) continue;
                        var market = World.Market(s.Row.Port);
                        if (market) { World.MarketData(s.Row.Port); Economy.Refresh(market); }
                    }
                    Fleet.ReconcileNetworks();
                }
            }
            SyncEconomyUI(EconomyUI.instance);
        }

        internal static void Poll()
        {
            if (Time.realtimeSinceStartup < nextPoll) return;
            nextPoll = Time.realtimeSinceStartup + .5f;
            Refresh();
        }

        private static IslandMarket Find(Slot s, out Port found)
        {
            found = null;
            var row = s.Row;
            if (Port.ports == null || row.Port >= Port.ports.Length || !string.IsNullOrEmpty(row.Mod) && !Content.ModOn(row)) return null;
            var candidate = Port.ports[row.Port];
            if (!candidate || !Content.Matches(row, candidate)) return null;
            var market = candidate.GetComponent<IslandMarket>();
            if (!market || market.GetPortIndex() != row.Port || market.production == null || market.production.Length < Content.GoodCount) return null;
            if (row.Placed && !Home(s, candidate)) return null;
            found = candidate;
            return market;
        }

        private static bool Home(Slot s, Port port)
        {
            var row = s.Row;
            var fom = FloatingOriginManager.instance;
            var real = fom ? fom.ShiftingPosToRealPos(port.transform.position) : port.transform.position;
            bool home = Rules.InPlace(real.x, real.z, row.X, row.Z, row.Radius);
            if (home == s.Away)
            {
                s.Away = !home;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                if (s.Away) Plugin.Log.LogWarning("EconomyOverhaul's pack " + row.Pack + " finds port " + row.Port + " " + row.Name + " at " + real.x.ToString("0", ci) + ", " + real.z.ToString("0", ci) +
                    ", more than " + row.Radius.ToString("0", ci) + " m from its place " + row.X.ToString("0", ci) + ", " + row.Z.ToString("0", ci) + ": the pack stays off while the port lies elsewhere.");
            }
            return home;
        }

        private static bool Complete(ContentPack pack)
        {
            foreach (var s in Slots) if (s.Pack == pack && !s.FoundMarket) return false;
            return true;
        }

        private static void Capture(Slot s, IslandMarket market)
        {
            s.Native = market; s.Production = (float[])market.production.Clone();
            s.Cap = market.goodsSoftCapOverride; s.Cycle = market.econCycleDuration;
            s.Limit = market.supplyPurchaseLimit;
        }

        private static void Restore(Slot s)
        {
            if (s.Native && s.Production != null)
            {
                Array.Copy(s.Production, s.Native.production, Math.Min(s.Production.Length, s.Native.production.Length));
                s.Native.goodsSoftCapOverride = s.Cap; s.Native.econCycleDuration = s.Cycle;
                s.Native.supplyPurchaseLimit = s.Limit;
            }
            s.Native = null; s.Production = null;
        }

        internal static void SyncEconomyUI(EconomyUI ui)
        {
            if (!ui) return;
            int[][] islands = Fields.Get<int[][]>(ui, "bookmarkIslands");
            if (islands != null && SyncTabs(islands, on)) Fields.Set(ui, "bookmarkIslands", islands);
        }

        internal static bool SyncTabs(int[][] islands, ICollection<ContentPack> live)
        {
            bool changed = false;
            foreach (var s in Slots)
            {
                int tab = s.Row.Region, id = s.Row.Port;
                if (tab < 0 || tab >= islands.Length || islands[tab] == null) continue;
                int[] current = islands[tab];
                int count = 0;
                foreach (int p in current) if (p == id) count++;
                bool isLive = live.Contains(s.Pack);
                if (isLive ? count == 1 : count == 0) continue;
                var kept = current.Where(p => p != id);
                islands[tab] = (isLive ? kept.Concat(new[] { id }) : kept).ToArray();
                changed = true;
            }
            return changed;
        }
    }

    [HarmonyPatch(typeof(EconomyUI), "InitializeRegionIslands")]
    internal static class PackTabsPatch
    {
        private static void Postfix(EconomyUI __instance) => Packs.SyncEconomyUI(__instance);
    }

    internal static class TradeSaleCompatibility
    {
        internal const string DizzyGuid = "com.dizzy.sailwind.fixes";
        private static readonly MethodInfo Sale = AccessTools.Method(typeof(EconomyUI), "SellGood");
        private static Patch suspended;

        internal static void Install(Harmony harmony)
        {
            if (suspended != null) return;
            try
            {
                var patch = Harmony.GetPatchInfo(Sale)?.Prefixes.FirstOrDefault(p =>
                    p.owner == DizzyGuid &&
                    p.PatchMethod.DeclaringType?.FullName == "Dizzy.Fixes.EconomyUiSellGoodPatch" &&
                    p.PatchMethod.Name == "Prefix");
                if (patch == null)
                {
                    if (Harmony.GetPatchInfo(Sale)?.Prefixes.Any(p => p.owner == DizzyGuid) == true)
                        Plugin.Log.LogWarning("Dizzy compatibility: Dizzy Sailwind Fixes patches the trade-book sale, but not by the prefix this mod knows (Dizzy.Fixes.EconomyUiSellGoodPatch.Prefix): both sale handlers may run.");
                    return;
                }

                suspended = patch;
                harmony.Unpatch(Sale, patch.PatchMethod);
                Plugin.Log.LogInfo("Dizzy compatibility: EconomyOverhaul handles trade-book sales; only Dizzy's overlapping sale prefix is suspended.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Dizzy compatibility could not be checked (" + e.GetType().Name + ": " + e.Message + "); both sale handlers may run."); }
        }

        internal static void Restore()
        {
            var patch = suspended;
            if (patch == null) return;
            if (Harmony.GetPatchInfo(Sale)?.Prefixes.Any(p =>
                p.owner == patch.owner && p.PatchMethod == patch.PatchMethod) != true)
            {
                new Harmony(patch.owner).Patch(Sale, prefix: new HarmonyMethod(patch.PatchMethod)
                {
                    priority = patch.priority,
                    before = patch.before,
                    after = patch.after
                });
            }
            suspended = null;
        }
    }

    internal static class DangerousWatersCompatibility
    {
        internal const string Guid = "com.roy.dangerouswaters";
        internal static void Install(Harmony harmony)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("DangerousWaters.Plunder", false)).FirstOrDefault(t => t != null);
            if (type == null) return;
            var take = AccessTools.Method(type, "TakeCargo", new[] { typeof(int) });
            if (take == null) { Plugin.Log?.LogWarning("Dangerous Waters plunder compatibility unavailable: Plunder.TakeCargo changed."); return; }
            harmony.Patch(take, prefix: new HarmonyMethod(typeof(DangerousWatersCompatibility), nameof(Begin)),
                finalizer: new HarmonyMethod(typeof(DangerousWatersCompatibility), nameof(End)));
            Plugin.Log?.LogInfo("Dangerous Waters: financed cargo a boarding party takes counts as lost with a sinking.");
        }
        private static void Begin() => Loans.BeginPlunder();
        private static void End() { Loans.EndPlunder(); }
    }
    internal static class VirtualCrewCompatibility
    {
        internal const string Guid = "com.zorkinian.virtualcrew";
        private sealed class Sale { internal ShipItem Item; internal CargoState Loan; internal IslandMarket Market; internal int Currency, Before; }
        private static Sale sale;
        internal static void Install(Harmony harmony)
        {
            Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name, false)).FirstOrDefault(t => t != null);
            var trade = Find("SailwindVirtualCrew.SupercargoTradeService"); var manager = Find("SailwindVirtualCrew.VirtualCrewManager");
            if (trade == null && manager == null)
            {
#pragma warning disable SW016
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Guid)) Plugin.Log?.LogWarning("Virtual Crew compatibility unavailable: its classes changed.");
#pragma warning restore SW016
                return;
            }
            var sell = SaleMethod(trade);
            var price = trade == null ? null : AccessTools.Method(trade, "GetSellPrice", new[] { typeof(IslandMarket), typeof(int), typeof(int) });
            if (sell == null || price == null || price.ReturnType != typeof(int))
                Plugin.Log?.LogWarning("Virtual Crew sale compatibility unavailable: SupercargoTradeService.TrySellCargoAtPort or GetSellPrice changed.");
            else
            {
                harmony.Patch(sell, prefix: new HarmonyMethod(typeof(VirtualCrewCompatibility), nameof(Begin)), postfix: new HarmonyMethod(typeof(VirtualCrewCompatibility), nameof(Sold)),
                    finalizer: new HarmonyMethod(typeof(VirtualCrewCompatibility), nameof(End)));
                harmony.Patch(price, postfix: new HarmonyMethod(typeof(VirtualCrewCompatibility), nameof(Price)));
                Plugin.Log?.LogInfo("Virtual Crew: the crew's sale of financed cargo repays its loan; their price counts the cargo's damage.");
            }
            var water = manager == null ? null : AccessTools.Method(manager, "IsStewardWaterSource");
            if (water == null || water.ReturnType != typeof(bool) || water.GetParameters().FirstOrDefault()?.ParameterType != typeof(ShipItemBottle))
                Plugin.Log?.LogWarning("Virtual Crew steward compatibility unavailable: VirtualCrewManager.IsStewardWaterSource changed.");
            else
            {
                harmony.Patch(water, postfix: new HarmonyMethod(typeof(VirtualCrewCompatibility), nameof(Water)));
                Plugin.Log?.LogInfo("Virtual Crew: the steward draws no water from a financed barrel.");
            }
            var state = Find("SailwindVirtualCrew.CrewPayPatchState");
            pendingSale = state == null ? null : AccessTools.Field(state, "PendingEconomySale");
            pendingPurchase = state == null ? null : AccessTools.Field(state, "PendingEconomyPurchase");
            instance = manager == null ? null : AccessTools.PropertyGetter(manager, "Instance");
            recordSale = manager == null ? null : AccessTools.Method(manager, "RecordCargoSale", new[] { typeof(ShipItem), typeof(int), typeof(int) });
            recordPurchase = manager == null ? null : AccessTools.Method(manager, "RecordCargoPurchase", new[] { typeof(ShipItem), typeof(int), typeof(int) });
            if (pendingSale == null || !pendingSale.IsStatic || pendingPurchase == null || !pendingPurchase.IsStatic || instance == null || !instance.IsStatic || recordSale == null || recordPurchase == null)
            {
                pendingSale = pendingPurchase = null; instance = recordSale = recordPurchase = null;
                Plugin.Log?.LogWarning("Virtual Crew crew pay compatibility unavailable: its CrewPayPatchState or VirtualCrewManager's cargo records changed.");
            }
            else
            {
                var clear = new HarmonyMethod(typeof(VirtualCrewCompatibility), nameof(ClearPending)) { priority = Priority.First };
                harmony.Patch(AccessTools.Method(typeof(EconomyUI), "SellGood"), postfix: clear);
                harmony.Patch(AccessTools.Method(typeof(EconomyUI), "BuyGood"), postfix: clear);
                Plugin.Log?.LogInfo("Virtual Crew: its crew pay counts each crate the trade book buys or sells, at this mod's price.");
            }
        }
        internal static MethodInfo SaleMethod(Type trade) => trade?.GetMethods(AccessTools.all).FirstOrDefault(m =>
        {
            var p = m.GetParameters(); return m.Name == "TrySellCargoAtPort" && m.IsStatic && m.ReturnType == typeof(bool) && p.Length >= 3 && p[0].ParameterType == typeof(ShipItem) && p[0].Name == "item" && p[1].ParameterType == typeof(IslandMarket) && p[1].Name == "market" && p[2].ParameterType == typeof(int);
        });
        private static FieldInfo pendingSale, pendingPurchase; private static MethodInfo instance, recordSale, recordPurchase; private static bool payWarned;
        internal static void ClearPending()
        {
            if (pendingSale == null) return;
            try { pendingSale.SetValue(null, null); pendingPurchase.SetValue(null, null); }
            catch (Exception e) { PayWarning(e); }
        }
        internal static void Traded(TradeBatch batch, List<Good> staged)
        {
            if (recordSale == null || batch == null || !batch.Valid) return;
            try
            {
                var crew = instance.Invoke(null, null); if (crew == null) return;
                bool sale = batch.Action == TradeAction.Sell;
                for (int i = 0; i < batch.Units.Count; i++)
                {
                    var good = sale ? batch.Units[i].Cargo : staged != null && i < staged.Count ? staged[i] : null;
                    var item = good ? good.GetComponent<ShipItem>() : null; if (!item) continue;
                    (sale ? recordSale : recordPurchase).Invoke(crew, new object[] { item, batch.Units[i].Quote.Total, batch.Currency });
                }
            }
            catch (Exception e) { PayWarning(e); }
        }
        private static void PayWarning(Exception e)
        {
            if (payWarned) return; payWarned = true;
            Plugin.Log?.LogWarning("Virtual Crew: a trade-book trade's crew pay was not recorded: " + (e.InnerException ?? e).Message);
        }
        private static bool Begin(ShipItem item, IslandMarket market, ref bool __result)
        {
            sale = null;
            int currency = GameState.currentCurrency;
            if (!World.Ready || !item || PlayerGold.currency == null || currency < 0 || currency >= PlayerGold.currency.Length) return true;
            int region = market ? MarketEntry.Reputations.Account(market) : -1;
            if (FleetTraderEntry.Council.SaleBanned(region)) { Notice.Show(FleetTraderEntry.Council.SaleBan(region)); __result = false; return false; }
            sale = new Sale { Item = item, Loan = Loans.Find(item), Market = market, Currency = currency, Before = PlayerGold.currency[currency] };
            if (sale.Loan != null) Loans.HoldForCrewSale(sale.Loan);
            return true;
        }
        private static void Price(ref int __result)
        {
            if (sale != null && sale.Item) __result = Rules.CrewSalePrice(MarketEntry.CouncilTrade.Sale(sale.Market, sale.Item, __result, MarketEntry.CouncilTrade.Part(MarketEntry.Reputations.Account(sale.Market), false), LoanEntry.Loans.Rate(sale.Currency)), CargoCondition.Factor(sale.Item));
            if (sale != null && sale.Item && CargoCondition.OutOfTrade(sale.Item)) __result = Rules.OpenedBarrelPrice;
        }
        private static void Sold(bool __result)
        {
            var s = sale; if (s?.Loan == null || !__result || !World.Ready) return;
            try { Loans.SettleCrewSale(s.Loan, checked(PlayerGold.currency[s.Currency] - s.Before), s.Currency, s.Market); }
            catch (Exception e) { Plugin.Log?.LogWarning("Virtual Crew: a financed crate's loan was not settled: " + e.Message); }
        }
        private static void End() { sale = null; Loans.HoldForCrewSale(null); }
        private static void Water(ShipItemBottle bottle, ref bool __result) { if (__result && World.Ready && Loans.Find(bottle) != null) __result = false; }
    }
    internal static class ScrambledSeasCompatibility
    {
        internal const string Guid = "com.nandbrew.scrambledseas";
        private static FieldInfo enabled, setUp;
        private static PropertyInfo container, separation;
        private static Type scrambler;
        private static bool warned, scaleWarned;
        internal static bool Present { get; private set; }
        internal static bool Scrambled
        {
            get
            {
                if (!Present) return false;
                if (enabled != null && setUp != null) return enabled.GetValue(null) is bool on && on && setUp.GetValue(null) is bool ran && ran;
                if (!warned) { warned = true; Plugin.Log?.LogWarning("Scrambled Seas: whether this game is scrambled can't be read (its version changed), so it is judged by the ports moved from their vanilla places."); }
                return MapStretch.MaxMove() > 50;
            }
        }
        internal static double WorldScale
        {
            get
            {
                if (!Scrambled) return 0;
                try { if (container != null && separation != null && container.GetValue(null) is object c && separation.GetValue(c) is int s) return Rules.WorldScale(s); }
                catch (Exception) { }
                if (!scaleWarned) { scaleWarned = true; Plugin.Log?.LogWarning("Scrambled Seas: its world scale can't be read (its version changed), so missions keep its own reach."); }
                return 0;
            }
        }
        private static FieldInfo StaticBool(Type type, string name)
        {
            var f = type == null ? null : AccessTools.Field(type, name);
            return f != null && f.IsStatic && f.FieldType == typeof(bool) ? f : null;
        }
        internal static void Install(Harmony harmony)
        {
            var main = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ScrambledSeas.Main", false)).FirstOrDefault(t => t != null);
#pragma warning disable SW016
            Present = main != null || BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Guid);
#pragma warning restore SW016
            scrambler = main?.Assembly.GetType("ScrambledSeas.WorldScrambler", false);
            enabled = StaticBool(main, "pluginEnabled"); setUp = StaticBool(scrambler, "setupRan");
            container = main == null ? null : AccessTools.Property(main, "saveContainer");
            if (container?.GetGetMethod(true)?.IsStatic != true) container = null;
            separation = container == null ? null : AccessTools.Property(container.PropertyType, "minArchipelagoSeparation");
            if (separation?.PropertyType != typeof(int)) separation = null;
            if (Present && enabled != null && setUp != null) Plugin.Log?.LogInfo("Scrambled Seas: a scrambled game is told by Scrambled Seas' own state; on one a local trader keeps to its own island group.");
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ScrambledSeas.Patches+StartNewGamePatch", false)).FirstOrDefault(t => t != null);
            if (type == null)
            {
#pragma warning disable SW016
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Guid)) Plugin.Log?.LogWarning("Scrambled Seas start compatibility unavailable: its start routine changed.");
#pragma warning restore SW016
                return;
            }
            var start = AccessTools.Method(type, "MovePlayerToStartPos");
            if (start == null || start.ReturnType != typeof(IEnumerator)) { Plugin.Log?.LogWarning("Scrambled Seas start compatibility unavailable: its start routine changed."); return; }
            if (start.GetParameters().FirstOrDefault()?.ParameterType != typeof(StartMenu)) { Plugin.Log?.LogWarning("Scrambled Seas start compatibility unavailable: its start routine changed."); return; }
            harmony.Patch(start, postfix: new HarmonyMethod(typeof(ScrambledSeasCompatibility), nameof(Gate)));
            Plugin.Log?.LogInfo("Scrambled Seas: its new-game start runs on time; play begins once the economy is prepared.");
        }
        private static void Gate(ref IEnumerator __result, object[] __args) => __result = Startup.StartOnTime(__result, __args.Length > 0 ? __args[0] as StartMenu : null);
        internal static Dictionary<int, int> IslandGroups()
        {
            try
            {
                if (scrambler == null || !(AccessTools.Field(scrambler, "regionDefs")?.GetValue(null) is IEnumerable defs)) return null;
                var groups = new Dictionary<int, int>();
                foreach (var def in defs)
                {
                    if (def == null) continue;
                    var t = def.GetType();
                    if (!(AccessTools.Property(t, "index")?.GetValue(def) is int group) || !(AccessTools.Property(t, "islands")?.GetValue(def) is IEnumerable<int> members)) return null;
                    foreach (int island in members) groups[island] = group;
                }
                return groups;
            }
            catch (Exception e) { Plugin.Log?.LogWarning("Scrambled Seas: its island groups could not be read: " + e.Message); return null; }
        }
    }
    internal static class NandCommandCompatibility
    {
        internal const string Guid = "com.nandbrew.nandcommand";
        internal static void Install(Harmony harmony)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("NANDCommand.Commands.SetLevelCommand", false)).FirstOrDefault(t => t != null);
            if (type == null) return;
            var run = AccessTools.Method(type, "OnRun", new[] { typeof(List<string>) });
            if (run == null) { Plugin.Log?.LogWarning("NANDcommand SetLevel compatibility unavailable: command signature changed."); return; }
            harmony.Patch(run, prefix: new HarmonyMethod(typeof(NandCommandCompatibility), nameof(SetLevel)));
            var usage = AccessTools.PropertyGetter(type, "Usage");
            if (usage != null) harmony.Patch(usage, postfix: new HarmonyMethod(typeof(NandCommandCompatibility), nameof(Usage)));
            Plugin.Log?.LogInfo("NANDcommand: SetLevel 3 <level 0-10> now controls Chronos reputation.");
        }
        private static void Usage(ref string __result) => __result = "<region (0-2 native, 3 Chronos)> <level (0-10)>";
        internal static bool SetLevel(List<string> __0)
        {
            if (__0 == null || __0.Count == 0 || !int.TryParse(__0[0], out int region) || region != Reputations.Chronos) return true;
            string message;
            if (__0.Count != 2 || !int.TryParse(__0[1], out int level) || level < 0 || level > 10)
                message = "Usage: setlevel 3 <level 0-10>";
            else if (!World.Ready || World.Loading || World.SaveBlocked || Startup.BlocksGameplay || GameState.currentlyLoading)
                message = "Chronos reputation unavailable until the economy is ready.";
            else {
                World.State.chronosReputation = Reputations.Required(Reputations.Chronos, level);
                if (EconomyUI.instance && EconomyUI.instance.uiActive) EconomyUI.instance.RefreshPage();
                message = "Set Chronos to level " + level + " (" + World.State.chronosReputation + " reputation).";
            }
            Plugin.Log?.LogInfo(message); Notice.Show(message);
            return false;
        }
    }
    internal static class Lifecycle
    {
        internal static readonly Action[] Reset =
        {
            Startup.Cancel, TradeBook.Reset, World.Clear, Fleet.BeginRegistrationGrace, Missions.Reset, () => Missions.DeliveredItems.Clear(),
            TarpRecords.Clear, global::EconomyOverhaul.Uninstall.Reset, VisibleTraders.Reset, TraderPortraits.Reset, Bottomry.ForgetYards, WoodCuts.Reset, PortServices.Reset, WharfMooring.Reset
        };
        internal static readonly Action[] Loaded =
        {
            () => Fx.Ensure(), Fx.Sync, Fleet.BeginRegistrationGrace, Economy.Configure, TradeBook.Loaded, Bottomry.Loaded, Rentals.Loaded, TarpRecords.Loaded,
            Missions.Loaded, OfficeFleet.Loaded, FleetTraders.Loaded, Council.Loaded, TraderPortraits.Loaded, World.RefreshMarkets, () => { foreach (var c in new List<CargoCondition>(CargoCondition.Active)) c.Restore(); },
            Loans.PurgeRemoved, PortServices.Loaded
        };
        internal static readonly Action[] Prepared = { PortServices.Prepared };
        internal static readonly Action[] Saving =
        {
            () => { foreach (var c in CargoCondition.Active) c.PrepareSave(); }, CargoRecords.Prune, TradeBook.Collect,
            () => { var tarps = TarpRecords.Records(); World.State.tarps = tarps.Where(TarpRecords.FourSpots).ToList(); World.State.otherTarps = tarps.Where(t => !TarpRecords.FourSpots(t)).ToList(); }
        };
        internal static readonly Action<int>[] Day = { Fx.AdvanceDay, TradeBook.AdvanceDay, Rentals.AdvanceDay, Bottomry.AdvanceDay };
        internal static readonly Action<int>[] ReportDay = { Demand.Midnight, Office.Midnight, Council.Midnight, PortServices.Midnight };
        internal static readonly Action[] Frame =
        {
            WoodPlanks.Tick, KnotNails.Tick, RentalSign.Poll, OfficeSites.Poll, () => { if (!Startup.Running) Packs.Poll(); },
            () => { if (Startup.IsPreparing) Startup.Pump(); else { World.Tick(); TradeBook.Watch(); } }, Startup.SaveWhenReady, World.SaveRetryTick, VisibleTraders.Update, TraderPortraits.Tick
        };
        internal static readonly Action[] Uninstall =
        {
            Rentals.EndForUninstall, () => { foreach (var c in World.State.cargo.Where(c => c.loan).ToList()) Loans.Collect(c); },
            () => { foreach (var l in World.State.bottomry.ToList()) { World.State.bottomry.Remove(l); Bottomry.Charge(l, Bottomry.Owed(l)); } },
            TarpRecords.Clear, () => { int treasury = Office.Uninstall(); if (treasury > 0) Plugin.Log.LogAlways("Prepared to uninstall: " + treasury + " coins of the trade offices' treasuries paid into the wallet."); },
            PortServices.Uninstall, global::EconomyOverhaul.Uninstall.RemoveAll, Missions.Reset
        };
    }
    internal static class Hooks
    {
        internal static void Failed(Exception e, string handler) => Plugin.Log?.LogError("Error while running patch " + handler + ": " + e);
        [HarmonyPatch(typeof(CrateSealUI), "ShowUI")] internal static class CrateSealUIShowUI
        {
            static void Prefix() => UnbundleCratePatch.Prefix();
            static void Postfix(CrateSealUI __instance, ShipItemCrate crate) => SealPromptPatch.Postfix(__instance, crate);
        }
        [HarmonyPatch(typeof(CurrencyExchangeUI), "OpenUI")] internal static class CurrencyExchangeUIOpenUI
        {
            static void Postfix(CurrencyExchangeUI __instance)
            {
                FxBoothOpenPatch.Postfix(__instance); FxQuantityOpenPatch.Postfix(__instance);
                BottomryPageOpenPatch.Postfix(__instance); OfficeTreasuryOpenPatch.Postfix(__instance);
            }
        }
        [HarmonyPatch(typeof(CurrencyExchangeUI), "UpdateTexts")] internal static class CurrencyExchangeUIUpdateTexts
        {
            static void Postfix(CurrencyExchangeUI __instance) => FxBoothTextPatch.Postfix(__instance);
            [HarmonyPostfix, HarmonyPriority(Priority.Last)] static void PostfixLast(CurrencyExchangeUI __instance) => BottomryPageTextPatch.Postfix(__instance);
        }
        [HarmonyPatch(typeof(CurrencyExchangeUIButton), "OnActivate")] internal static class CurrencyExchangeUIButtonOnActivate
        {
            [HarmonyPrefix, HarmonyPriority(Priority.First)]
            static bool PrefixFirst(CurrencyExchangeUIButton __instance)
            {
                bool run = BottomryPageClickPatch.Prefix(__instance);
                OfficeTreasuryClickPatch.Prefix(__instance);
                return run;
            }
            static bool Prefix(CurrencyExchangeUIButton __instance, out int? __state)
            {
                FxBoothLocationPatch.Prefix(__instance, out __state);
                return FxQuantityClickPatch.Prefix(__instance);
            }
            static void Finalizer(Exception __exception, int? __state)
            {
                if (__exception == null) { FxBoothLocationPatch.Finalizer(__state); OfficeTreasuryClickPatch.Finalizer(); return; }
                try { FxBoothLocationPatch.Finalizer(__state); } catch (Exception x) { Failed(x, nameof(FxBoothLocationPatch)); }
                try { OfficeTreasuryClickPatch.Finalizer(); } catch (Exception x) { Failed(x, nameof(OfficeTreasuryClickPatch)); }
            }
        }
        [HarmonyPatch(typeof(EconomyUI), "CloseUI")] internal static class EconomyUICloseUI
        {
            static void Prefix() => TradeBookClosePatch.Prefix();
            static void Postfix(EconomyUI __instance) { TradeBookClosePatch.Postfix(); TradeQuoteClosePatch.Postfix(__instance); OfficeBookClosePatch.Postfix(); }
        }
        [HarmonyPatch(typeof(EconomyUI), "OpenUI")] internal static class EconomyUIOpenUI
        {
            static bool Prefix(EconomyUI __instance)
            {
                CartSessionPatch.Prefix(__instance);
                bool run = PrepareTradePatch.Prefix();
                OfficeBookOpenPatch.Prefix();
                return run;
            }
            [HarmonyPostfix, HarmonyPriority(Priority.First)] static void PostfixFirst(EconomyUI __instance) => TradeBookOpenPatch.Postfix(__instance);
            static void Postfix(EconomyUI __instance) { FxChronosBookPatch.Postfix(__instance); TradeBookHealthPatch.Postfix(__instance); TradeQuoteOpenPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(GoPointerButton), "OnAltActivate", new[] { typeof(GoPointer) })] internal static class GoPointerButtonOnAltActivate
        {
            static bool Prefix(GoPointerButton __instance, GoPointer activatingPointer) => TarpTiePatch.Prefix(__instance, activatingPointer);
            static void Postfix(GoPointerButton __instance, GoPointer activatingPointer) { UnbundlePatch.Postfix(__instance, activatingPointer); PalletItemSnapPatch.Postfix(__instance, activatingPointer); PlankStepPatch.Postfix(__instance, activatingPointer); }
        }
        [HarmonyPatch(typeof(GoPointer), "DropItem")] internal static class GoPointerDropItem
        {
            static bool Prefix(GoPointer __instance, out ShipItem __state)
            {
                bool run = PoleBraceDropPatch.Prefix(__instance);
                CargoPlacementPatch.Prefix(__instance, out __state);
                return run;
            }
            static void Postfix(ShipItem __state) => CargoPlacementPatch.Postfix(__state);
        }
        [HarmonyPatch(typeof(GoPointer), "LateUpdate")] internal static class GoPointerLateUpdate
        {
            static void Prefix(GoPointer __instance) { PoleBracePointerPatch.Prefix(__instance); PoleLeanPointerPatch.Prefix(__instance); RodUnblockedDropPatch.Prefix(__instance); }
            [HarmonyAfter(DeftHands.Guid)]
            static void Postfix(GoPointer __instance)
            {
                PoleBracePointerPatch.Postfix(); PoleKeysPatch.Postfix(__instance); PoleLeanPointerPatch.Postfix();
                PalletPointerPatch.Postfix(__instance); TarpAimPatch.Postfix(__instance);
            }
            static void Finalizer() => PoleBracePointerPatch.Finalizer();
        }
        [HarmonyPatch(typeof(GoPointer), "PickUpItem")] internal static class GoPointerPickUpItem
        {
            static void Prefix(PickupableItem item) => CoverPickupPatch.Prefix(item);
            [HarmonyAfter(DeftHands.Guid)] static void Postfix(GoPointer __instance, PickupableItem item) => PackHoldPatch.Postfix(__instance, item);
        }
        [HarmonyPatch(typeof(IslandMarketWarehouseArea), "IsGoodValid")] internal static class IslandMarketWarehouseAreaIsGoodValid
        {
            static void Postfix(IslandMarketWarehouseArea __instance, Good good, ref bool __result, bool __runOriginal) { if (__runOriginal) WarehouseReachPatch.Postfix(__instance, good, ref __result); OpenedCargoMarketPatch.Postfix(good, ref __result);}
        }
        [HarmonyPatch(typeof(ItemRigidbody), "FixedUpdate")] internal static class ItemRigidbodyFixedUpdate
        {
            static bool Prefix(ItemRigidbody __instance) => PoleBraceStepPatch.Prefix(__instance);
            static void Postfix(ItemRigidbody __instance) { PoleCarryStepPatch.Postfix(__instance); PalletCarryStepPatch.Postfix(__instance); }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => CleanupDebtPatch.Transpiler(instructions);
        }
        [HarmonyPatch(typeof(LookUI), "ShowLookText")] internal static class LookUIShowLookText
        {
            static void Prefix(GoPointerButton button) => HintKeepPatch.Prefix(button);
            static void Postfix(LookUI __instance, GoPointerButton button, TextMesh ___controlsText, TextMesh ___hintText)
            {
                PlankLookUIPatch.Postfix(__instance, button, ___controlsText, ___hintText);
                RodPointedHintPatch.Postfix(__instance, button);
                NailedCargoControlsPatch.Postfix(__instance, button, ___controlsText);
                TarpKnotHint.Postfix(__instance, button, ___controlsText);
            }
            [HarmonyPostfix, HarmonyPriority(Priority.Last)] static void PostfixLast(LookUI __instance, GoPointerButton button) => ClerkLookTextPatch.Postfix(__instance, button);
            [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyAfter(RodHints.NudgeGuid)] static void PostfixAfterNudge(LookUI __instance) => RodHintIconGuardPatch.Postfix(__instance);
        }
        [HarmonyPatch(typeof(MissionListUI), "EnablePortMissionUI")] internal static class MissionListUIEnablePortMissionUI
        {
            static bool Prefix() => PrepareMissionsPatch.Prefix();
            static void Postfix(MissionListUI __instance, PortDude dude) { PortCapacityOpenPatch.Postfix(__instance, dude); BoardOpenPatch.Postfix(__instance); LedgerOfficePatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(PortDude), "ActivateMissionListUI")] internal static class PortDudeActivateMissionListUI
        {
            [HarmonyBefore("com.nandbrew.missionrework")] static void Prefix(PortDude __instance, bool openEconomyUI) => OfficeOpenPatch.Prefix(__instance, openEconomyUI);
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) => PortReputationQueriesPatch.Transpiler(instructions, __originalMethod);
        }
        [HarmonyPatch(typeof(PrefabsDirectory), "Start")] internal static class PrefabsDirectoryStart
        {
            static void Prefix(PrefabsDirectory __instance) { PlankRegistrationPatch.Prefix(__instance); CargoManualRegistrationPatch.Prefix(__instance); }
        }
        [HarmonyPatch] internal static class SaveLoadManagerDoSaveGame
        {
            internal struct State { internal bool book; internal List<SaveableObject> seized; }
            static MethodBase TargetMethod() => AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(SaveLoadManager), "DoSaveGame"));
            static void Prefix(out State __state)
            {
                __state = default;
                TradeBookSavePatch.Prefix(out __state.book);
                SeizedSavePatch.Prefix(out __state.seized);
            }
            static void Finalizer(Exception __exception, State __state)
            {
                if (__exception == null) { TradeBookSavePatch.Finalizer(__state.book); SeizedSavePatch.Finalizer(__state.seized); return; }
                try { TradeBookSavePatch.Finalizer(__state.book); } catch (Exception x) { Failed(x, nameof(TradeBookSavePatch)); }
                try { SeizedSavePatch.Finalizer(__state.seized); } catch (Exception x) { Failed(x, nameof(SeizedSavePatch)); }
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => UninstallSavePatch.Transpiler(instructions);
        }
        [HarmonyPatch(typeof(SaveLoadManager), "LoadGame")] internal static class SaveLoadManagerLoadGame
        {
            [HarmonyPrefix, HarmonyPriority(Priority.First)] static void PrefixFirst() => TraderTemplatesLoadPatch.Prefix();
            static void Prefix() => BeginLoadPatch.Prefix();
            [HarmonyPriority(Priority.First)] static void Postfix() => BeginLoadPatch.Postfix();
        }
        [HarmonyPatch(typeof(SaveablePrefab), "Load")] internal static class SaveablePrefabLoad
        {
            static void Prefix(SavePrefabData data) => AddedCarrierLoadPatch.Prefix(data);
            static void Postfix(SaveablePrefab __instance, SavePrefabData data) { PlankLoadPatch.Postfix(__instance, data); CargoLoadPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(ShipItem), "DestroyItem")] internal static class ShipItemDestroyItem
        {
            internal struct State { internal int record, fallback; }
            static void Prefix(ShipItem __instance, out State __state)
            {
                __state = default;
                RetireCargoRecordPatch.Prefix(__instance, out __state.record);
                RemovalFallbackPatch.Prefix(__instance, out __state.fallback);
                CoverRemovePatch.Prefix(__instance);
            }
            [HarmonyPrefix, HarmonyPriority(Priority.Last)]
            static void PrefixLast(ShipItem __instance, bool __runOriginal) { PoleRemovePatch.Prefix(__instance, __runOriginal); PalletRemovePatch.Prefix(__instance, __runOriginal); }
            [HarmonyPostfix, HarmonyPriority(Priority.First)]
            static void PostfixFirst(ShipItem __instance, State __state, bool __runOriginal) => RemovalFallbackPatch.Postfix(__instance, __state.fallback, __runOriginal);
            static void Postfix(State __state, bool __runOriginal) => RetireCargoRecordPatch.Postfix(__state.record, __runOriginal);
        }
        [HarmonyPatch(typeof(ShipItemHammer), "OnAltActivate", new Type[0])] internal static class ShipItemHammerOnAltActivate
        {
            [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyBefore("com.dizzy.sailwind.nudge")]
            static void PrefixFirst(ShipItemHammer __instance, out ShipItem __state) => TarpUnnailPatch.Prefix(__instance, out __state);
            static bool Prefix(ShipItemHammer __instance, bool __runOriginal)
            {
                bool run = PlankHammerPatch.Prefix(__instance, __runOriginal);
                return run && KnotNailPatch.Prefix(__instance);
            }
            static void Postfix(ShipItem __state) => TarpUnnailPatch.Postfix(__state);
        }
        [HarmonyPatch(typeof(ShipItemHammer), "OnAltHeld", new Type[0])] internal static class ShipItemHammerOnAltHeld
        {
            static bool Prefix(ShipItemHammer __instance)
            {
                bool run = PlankHammerHeldPatch.Prefix(__instance);
                return run && KnotNailHeldPatch.Prefix(__instance);
            }
        }
        [HarmonyPatch(typeof(ShipItem), "OnPickup")] internal static class ShipItemOnPickup
        {
            static void Prefix(ShipItem __instance) { PolePickupPatch.Prefix(__instance); PalletPickupPatch.Prefix(__instance); }
            static void Postfix(ShipItem __instance) { PlankPickupPatch.Postfix(__instance); PolePickupPatch.Postfix(__instance); CargoPickupPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(Shipyard), "DischargeShip")] internal static class ShipyardDischargeShip
        {
            static void Prefix(Shipyard __instance, out GameObject __state) => WharfYardReleasePatch.Prefix(__instance, out __state);
            static void Postfix(Shipyard __instance, GameObject __state, bool __runOriginal)
            {
                RentalYardDischargePatch.Postfix(__instance);
                WharfYardReleasePatch.Postfix(__instance, __state, __runOriginal);
            }
        }
        [HarmonyPatch(typeof(Shopkeeper), "GetPrice")] internal static class ShopkeeperGetPrice
        {
            static bool Prefix(Shopkeeper __instance, ShipItem item, ref int __result) => BulkDiscountPatch.Prefix(__instance, item, ref __result);
            static void Postfix(ShipItem item, ref int __result) => OpenedCargoShopPatch.Postfix(item, ref __result);
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) => LocalRetailReputationPatch.Transpiler(instructions, __originalMethod);
        }
        [HarmonyPatch(typeof(StartMenu), "LateUpdate")] internal static class StartMenuLateUpdate
        {
            static bool Prefix(bool __runOriginal)
            {
                bool run = __runOriginal;
                run &= PlankViewEscapePatch.Prefix(run);
                run &= RentalPanelEscapePatch.Prefix(run);
                run &= OfficeEscapePatch.Prefix(run);
                return run;
            }
        }
        [HarmonyPatch(typeof(StartMenu), "StartNewGame")] internal static class StartMenuStartNewGame
        {
            [HarmonyPriority(Priority.First)] static void Prefix() { NewGamePatch.Prefix(); TraderTemplatesNewGamePatch.Prefix(); }
        }
        [HarmonyPatch(typeof(TavernRumorsDude), "Awake")] internal static class TavernRumorsDudeAwake
        {
            static void Postfix(TavernRumorsDude __instance) { LoanTutorialTemplatePatch.Postfix(__instance); TraderBubbleLookPatch.Postfix(__instance); }
        }
        [HarmonyPatch(typeof(TavernRumorsDude), "ClickDrinkButton")] internal static class TavernRumorsDudeClickDrinkButton
        {
            static void Prefix(ShipItemBottle ___currentDrink, out bool __state) { DemandAskPatch.Prefix(___currentDrink, out __state); RumorDrinkPatch.Prefix(___currentDrink); }
            static void Postfix(TavernRumorsDude __instance, ShipItemBottle ___currentDrink, bool __state, bool __runOriginal) => DemandAskPatch.Postfix(__instance, ___currentDrink, __state, __runOriginal);
            static void Finalizer() => RumorDrinkPatch.Finalizer();
        }
        [HarmonyPatch(typeof(TavernRumorsDude), "OnTriggerEnter")] internal static class TavernRumorsDudeOnTriggerEnter
        {
            static void Prefix(ShipItemBottle ___currentDrink, out ShipItemBottle __state) => RumorRefusedDrinkPatch.Prefix(___currentDrink, out __state);
            static void Postfix(TavernRumorsDude __instance, Collider other, ref ShipItemBottle ___currentDrink, ShipItemBottle __state)
            {
                DemandFoodPatch.Postfix(__instance, other);
                RumorRefusedDrinkPatch.Postfix(__instance, ref ___currentDrink, __state);
            }
        }
    }
}
