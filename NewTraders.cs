using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public static int BookTier(string group) => FleetDefinitions.BookTier(group);
        internal static string BookGroup(FleetDefinition d, int rank)
        {
            int tier = d.Book.Count(start => rank >= start);
            return tier == 0 ? d.Group : d.Group + (tier + 1);
        }
        public static bool BookUnlocked(string group, int home, int[] reps)
        {
            var kind = FleetDefinitions.BookKind(group); int tier = BookTier(group);
            if (kind != null && kind.Unlock == BookUnlock.Any) { foreach (int r in reps) if (r >= tier) return true; return false; }
            if (kind != null && kind.Unlock == BookUnlock.Regions) { int count = 0; foreach (int r in reps) if (r >= tier) count++; return home >= 0 && count > home; }
            return home >= 0 && home < reps.Length && reps[home] >= tier;
        }
        public static bool BookReleases(int portLevel) => portLevel > 0;
        public static bool LevelRose(int[] before, int[] now)
        {
            if (before == null || now == null) return false;
            for (int i = 0; i < Math.Min(before.Length, now.Length); i++) if (now[i] > before[i]) return true;
            return false;
        }
        public static bool BookCovers(string fg, int fh, string eg, int eh)
        {
            var f = FleetDefinitions.BookKind(fg); var e = FleetDefinitions.BookKind(eg);
            if (f != null && f.Unlock == BookUnlock.Any) return BookTier(eg) >= BookTier(fg);
            if (f != null && f.Unlock == BookUnlock.Regions) return eg == fg && eh >= fh || fh == 0 && e != null && e.Unlock == BookUnlock.Home && BookTier(eg) >= BookTier(fg);
            if (e != null && e.Unlock != BookUnlock.Home) return false;
            return fh == eh && BookTier(fg) <= BookTier(eg);
        }
        public const float TraderCapacity = .2f;
        public static float TraderHomeCapacity(int step, int weight) => step > 0 ? TraderCapacity * Math.Max(1, weight / step) : 0;
        public static bool RumorAccepted(int drink) => drink >= 2 && drink <= 13 && drink != 9;
        public static bool RumorBoatType(int drink) => drink >= 2 && drink <= 8;
        public static bool RumorLoadSize(int drink) => drink >= 2 && drink <= 4;
        public const double QuietPortPull = .05;
        public static double ReportPull(double percent, int ageDays, double perDay) => percent * (1 + perDay * Math.Max(0, ageDays));
        public const float TraderMilesMost = 5;
        public static float TraderMilesCapacity(double perHundred, double miles) => perHundred > 0 && miles > 0 ? (float)Math.Min(TraderMilesMost, perHundred * miles / 100) : 0;
        public static int TraderPriceIndex(int index, bool fixedPrice) => fixedPrice ? 0 : index;
        public static double TraderCrateRank(double cost, double profit, bool byCrate) => byCrate ? profit : profit / cost;
        public static bool PortCanGrow(bool award, float bonus, float baseCap) => award && bonus < baseCap;
        public static bool ValidRoute(string group, int origin, int destination, int home, int originRegion, int destinationRegion, double distance,
            bool forEvent = false, int eventRegion = -1)
        {
            if (origin == destination || !DestinationPort(destination)) return false;
            var kind = FleetDefinitions.Kind(group);
            if (kind != null && kind.HubTrips) return (HubPort(origin) && destination == home) || (origin == home && HubPort(destination)) || (!HubPort(origin) && origin != home && destination == home);
            if (HubPort(destination)) return false;
            if (kind == null) return true;
            if (kind.OwnEnd == OwnEnd.Alternate) return FleetDefinitions.OwnPort(group, origin) != FleetDefinitions.OwnPort(group, destination);
            if (kind.OwnEnd == OwnEnd.Either) return FleetDefinitions.OwnPort(group, origin) || FleetDefinitions.OwnPort(group, destination);
            if (forEvent && (kind.Events == EventTrips.Any || kind.Events == EventTrips.Home && eventRegion == home && destinationRegion == home)) return true;
            if (kind.MinDistance > 0 || kind.CrossHome)
                return distance > kind.MinDistance && (!kind.CrossHome || (originRegion == home) != (destinationRegion == home));
            if (kind.LagoonEnd) return LagoonPort(origin) != LagoonPort(destination);
            return true;
        }
        public static int HomeAccount(string group, int home, Func<int, int> portRegion)
        {
            var kind = FleetDefinitions.Kind(group);
            if (kind != null && kind.Account == KindAccount.Place) return -1;
            if (kind != null && kind.Account == KindAccount.HomePort) return portRegion != null && home >= 0 ? portRegion(home) : -1;
            var row = Content.Region(home);
            return row != null && !row.OwnRep ? row.Account : -1;
        }
        public const int BookPageRows = 9;
        public static int BookShiftRows(int ports) => ports > BookPageRows ? 1 : 0;
        internal static bool KeepsToGroup(NetworkScope scope, TraderKind kind) => scope == NetworkScope.Home && (kind == null || !kind.LagoonEnd && !kind.HubTrips);
        public static int LocalGroup(int[] network, Func<int, int> groupOf)
        {
            if (network == null || groupOf == null) return -1;
            var counts = new Dictionary<int, int>(); int most = 0;
            foreach (int p in network) { int g = groupOf(p); if (g < 0) continue; counts.TryGetValue(g, out int n); counts[g] = ++n; if (n > most) most = n; }
            int best = -1, first = int.MaxValue;
            foreach (int p in network) { int g = groupOf(p); if (g >= 0 && counts[g] == most && p < first) { first = p; best = g; } }
            return best;
        }
        public static bool InLocalGroup(int group, int portGroup) => group < 0 || portGroup < 0 || portGroup == group;
        public static int KeptGroup(int group, IEnumerable<int> openPorts, Func<int, int> groupOf)
        {
            if (group < 0 || openPorts == null || groupOf == null) return -1;
            foreach (int p in openPorts) if (InLocalGroup(group, groupOf(p))) return group;
            return -1;
        }
        public static bool Ungrouped(int[] own, Func<int, int> groupOf) => own != null && own.Length > 0 && groupOf != null && own.All(p => groupOf(p) < 0);
        public static int NearestGroup(int[] from, IEnumerable<int> ports, Func<int, int> groupOf, Func<int, int, double> distance)
        {
            if (from == null || ports == null || groupOf == null || distance == null) return -1;
            int best = -1, port = int.MaxValue; double near = double.PositiveInfinity;
            foreach (int p in ports)
            {
                int g = groupOf(p); if (g < 0) continue;
                foreach (int o in from) { double d = distance(o, p); if (!(d < double.PositiveInfinity)) continue; if (d < near || d == near && p < port) { near = d; port = p; best = g; } }
            }
            return best;
        }
        public static int[] TripPorts(int[] network, IEnumerable<int> wide, int group, Func<int, int> groupOf) =>
            (network ?? Array.Empty<int>()).Where(p => groupOf(p) < 0).Concat((wide ?? Enumerable.Empty<int>()).Where(p => groupOf(p) == group)).Distinct().OrderBy(p => p).ToArray();
    }

    internal static class TraderEntry
    {
        internal static class FleetDefinitions
        {
            internal static FleetDefinition[] Current => global::EconomyOverhaul.FleetDefinitions.Current;
            internal static FleetDefinition Look(string group, int home, bool ffl) => global::EconomyOverhaul.FleetDefinitions.Look(group, home, ffl);
            internal static bool HasLagoonRow(string group) => global::EconomyOverhaul.FleetDefinitions.HasLagoonRow(group);
            internal static int Place(BoatState b, List<BoatState> fleet) => global::EconomyOverhaul.FleetDefinitions.Place(b, fleet);
        }
        internal static class Fleet
        {
            internal static ReportState Report(List<ReportState> reports, int port) => global::EconomyOverhaul.Fleet.Report(reports, port);
            internal static void PutReport(List<ReportState> reports, ReportState report) => global::EconomyOverhaul.Fleet.PutReport(reports, report);
            internal static double Distance(int a, int b) => global::EconomyOverhaul.Fleet.Distance(a, b);
            internal static void ClerkShips(int port, out string left, out string expected) => global::EconomyOverhaul.Fleet.ClerkShips(port, out left, out expected);
            internal static bool LaidUp(BoatState b) => global::EconomyOverhaul.Fleet.LaidUp(b);
        }
        internal static class ScrambledInput
        {
            internal static global::EconomyOverhaul.ScrambledInput Read() => global::EconomyOverhaul.ScrambledInput.Read();
        }
        internal static class ScrambledLanes
        {
            internal static string Failure => global::EconomyOverhaul.ScrambledLanes.Failure;
            internal static float RequestedAt => global::EconomyOverhaul.ScrambledLanes.RequestedAt;
            internal static void Cancel() => global::EconomyOverhaul.ScrambledLanes.Cancel();
            internal static void Request(global::EconomyOverhaul.ScrambledInput input) => global::EconomyOverhaul.ScrambledLanes.Request(input);
            internal static ScrambledMap Ready => global::EconomyOverhaul.ScrambledLanes.Ready;
        }
    }

    internal enum BookUnlock { Home, Any, Regions }
    internal enum BookHome { Home, HomePort, None, Rank }
    internal enum KindAccount { Home, HomePort, Place }
    internal enum OwnEnd { None, Either, Alternate }
    internal enum EventTrips { None, Any, Home }
    internal enum NetworkScope { Home, All, Hub }
    internal sealed class TraderKind
    {
        internal const int Columns = 12;
        internal readonly int Tier, BookStep, MaxUnits;
        internal readonly double MinDistance;
        internal readonly bool CrossHome, LagoonEnd, HubTrips;
        internal readonly BookUnlock Unlock;
        internal readonly BookHome BookHome;
        internal readonly KindAccount Account;
        internal readonly OwnEnd OwnEnd;
        internal readonly EventTrips Events;
        internal readonly string Vessel, Text;
        internal TraderKind(string[] c, int at)
        {
            Text = string.Join(",", c, at, Columns);
            Tier = int.Parse(c[at], System.Globalization.CultureInfo.InvariantCulture);
            Unlock = (BookUnlock)Choice(c[at + 1], "unlock", "home", "any", "regions");
            if (c[at + 2].StartsWith("rank/", StringComparison.Ordinal)) { BookHome = BookHome.Rank; BookStep = int.Parse(c[at + 2].Substring(5), System.Globalization.CultureInfo.InvariantCulture); }
            else BookHome = (BookHome)Choice(c[at + 2], "bookhome", "home", "homeport", "none");
            Account = (KindAccount)Choice(c[at + 3], "account", "home", "homeport", "place");
            Vessel = c[at + 4];
            MaxUnits = int.Parse(c[at + 5], System.Globalization.CultureInfo.InvariantCulture);
            MinDistance = double.Parse(c[at + 6], System.Globalization.CultureInfo.InvariantCulture);
            CrossHome = Choice(c[at + 7], "crosshome", "0", "1") == 1;
            OwnEnd = (OwnEnd)Choice(c[at + 8], "ownend", "none", "either", "alternate");
            LagoonEnd = Choice(c[at + 9], "lagoonend", "0", "1") == 1;
            HubTrips = Choice(c[at + 10], "hub", "none", "trips") == 1;
            Events = (EventTrips)Choice(c[at + 11], "events", "none", "any", "home");
            if (Tier < 1 || BookHome == BookHome.Rank && BookStep < 1 || MaxUnits < 1) throw new System.IO.InvalidDataException("fleet.csv: a kind with tier " + Tier + ", book step " + BookStep + ", cargo cap " + MaxUnits);
        }
        internal static int Choice(string value, string column, params string[] options)
        {
            int i = Array.IndexOf(options, value);
            if (i < 0) throw new System.IO.InvalidDataException("The column " + column + "'s \"" + value + "\" is none of " + string.Join(", ", options));
            return i;
        }
    }

    internal sealed class FleetDefinition
    {
        internal readonly string Group;
        internal readonly int Home, Count, Units, Weight, MinimumMass, StartPort, Pool;
        internal readonly int[] StartPorts, Own, Adds, Leaves, Hulls, Outside, Book;
        internal readonly string[] Plans;
        internal readonly string OutfitName;
        internal readonly float Speed, Wait;
        internal readonly bool Ffl, NoLagoon;
        internal readonly TraderKind Kind;
        internal readonly NetworkScope Scope;
        internal readonly ContentPack Pack;
        internal FleetDefinition(string group, int home, int count, int units, int weight, float speed, float hours, bool ffl = false, int minimumMass = 0, int startPort = -1, int[] startPorts = null,
            int[] own = null, int[] adds = null, int[] leaves = null, int[] hulls = null, string[] plans = null, string outfit = "", int[] outside = null, bool noLagoon = false, int[] book = null,
            TraderKind kind = null, NetworkScope scope = NetworkScope.Home, ContentPack pack = null, int pool = 1)
        {
            NoLagoon = noLagoon; Book = book ?? Array.Empty<int>(); Kind = kind; Scope = scope; Pack = pack; Pool = pool;
            Group = group; Home = home; Count = count; Units = units; Weight = weight; Speed = speed; Wait = hours / .008f; Ffl = ffl; MinimumMass = minimumMass; StartPorts = startPorts; StartPort = startPorts != null && startPorts.Length > 0 ? startPorts[0] : startPort;
            Own = own ?? Array.Empty<int>(); Adds = adds ?? Array.Empty<int>(); Leaves = leaves ?? Array.Empty<int>();
            Hulls = hulls ?? Array.Empty<int>(); Plans = plans ?? Array.Empty<string>(); OutfitName = outfit ?? ""; Outside = outside ?? Array.Empty<int>();
        }
        internal bool Matches(BoatState b) => Matches(b.group, b.home, b.network);
        internal bool Matches(string group, int home, int[] network) => group == Group && home == Home &&
            (!FleetDefinitions.HasLagoonRow(Group) || (network != null && network.Any(p => Rules.LagoonPort(p))) == Ffl);
        internal int Origin(int index, int[] network) => StartPorts != null && StartPorts.Length > 0 ? StartPorts[index % StartPorts.Length] :
            StartPort >= 0 ? StartPort : RandomPort(network);
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int RandomPort(int[] network) => network[UnityEngine.Random.Range(0, network.Length)];
        internal int[] Network() => Network(false);
        internal int[] Network(bool anyRegion)
        {
            if (Scope == NetworkScope.Hub) return new[] { Home, Rules.Hub() };
            if (Ffl) return MarketEntry.Supply.ManagedRows().Where(p => Rules.LagoonPort(p.Port)).Select(p => p.Port).OrderBy(p => p).ToArray();
            return MarketEntry.Supply.ManagedRows().Where(p => Rules.NetworkPort(p.Port) &&
                (anyRegion || Scope == NetworkScope.All || p.Region == Home) &&
                (!Outside.Contains(p.Region) || Adds.Contains(p.Port)) &&
                !Leaves.Contains(p.Port) &&
                !(NoLagoon && Rules.LagoonPort(p.Port))).Select(p => p.Port).OrderBy(p => p).ToArray();
        }
        internal int[] NewNetwork()
        {
            var network = Network();
            if (network.Length > 0 || Pack == null) return network;
            var home = Pack.Ports.Where(p => p.Region == Home).Select(p => p.Port).OrderBy(p => p).ToArray();
            return home.Length > 0 ? home : Pack.Ports.Select(p => p.Port).OrderBy(p => p).ToArray();
        }
        internal void Apply(BoatState b) { b.units = Units; b.weight = Weight; b.speed = Speed; b.wait = Wait; }
    }
    internal static class FleetDefinitions
    {
        internal static readonly FleetDefinition[] Current = Content.Fleet();
        private static readonly Dictionary<string, TraderKind> kinds = Current.GroupBy(d => d.Group).ToDictionary(g => g.Key, g => g.First().Kind);
        private static readonly HashSet<string> lagoonGroups = new HashSet<string>(Current.Where(d => d.Ffl).Select(d => d.Group));
        private static readonly Dictionary<string, (TraderKind Kind, int Tier)> bookNames = BookNames();
        private static Dictionary<string, (TraderKind, int)> BookNames()
        {
            var all = new Dictionary<string, (TraderKind, int)>();
            foreach (var d in Current) if (d.Kind != null && !all.ContainsKey(d.Group)) all.Add(d.Group, (d.Kind, d.Kind.Tier));
            foreach (var d in Current)
                for (int step = 1; d.Kind != null && step <= d.Book.Length; step++)
                {
                    string name = d.Group + (step + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (!all.ContainsKey(name)) all.Add(name, (d.Kind, d.Kind.Tier + step));
                }
            return all;
        }
        internal static TraderKind Kind(string group) => group != null && kinds.TryGetValue(group, out var k) ? k : null;
        internal static TraderKind BookKind(string name) => name != null && bookNames.TryGetValue(name, out var b) ? b.Kind : null;
        internal static int BookTier(string name) => name != null && bookNames.TryGetValue(name, out var b) ? b.Tier : int.MaxValue;
        internal static bool KnownBookGroup(string name) => name != null && bookNames.ContainsKey(name);
        internal static bool HasLagoonRow(string group) => group != null && lagoonGroups.Contains(group);
        private static readonly Dictionary<string, ContentPack> packOf = Current.Where(d => d.Pack != null).GroupBy(d => d.Group).ToDictionary(g => g.Key, g => g.First().Pack);
        internal static bool LaidUp(string group) => group != null && (packOf.Count > 0 && packOf.TryGetValue(group, out var pack) && !Content.IsLive(pack) || HullDown().Contains(group));
        private static object hullDownFor; private static HashSet<string> hullDown;
        private static HashSet<string> HullDown()
        {
            if (hullDown != null && ReferenceEquals(hullDownFor, Current)) return hullDown;
            hullDownFor = Current;
            return hullDown = new HashSet<string>(Current.Where(d => d.Hulls.Any(n => { var h = Content.Hull(n); return h != null && h.Mod.Length > 0 && !Content.Live(h); })).Select(d => d.Group));
        }
        internal static bool PackGroup(string group) => packOf.Count > 0 && group != null && packOf.ContainsKey(group);
        internal static bool Present(FleetDefinition d) => d.Pack == null || Content.PackPresent(d.Pack);
        internal static bool Absent(string group) => packOf.Count > 0 && group != null && packOf.TryGetValue(group, out var pack) && !Content.PackPresent(pack);
        internal static int Place(BoatState b, List<BoatState> fleet)
        {
            var d = Current.FirstOrDefault(x => x.Matches(b));
            return d == null || fleet == null ? -1 : fleet.Where(d.Matches).OrderBy(x => x.id).ToList().FindIndex(x => x.id == b.id);
        }
        private static readonly Dictionary<string, int[]> own = ByGroup(d => d.Own), adds = ByGroup(d => d.Adds);
        private static Dictionary<string, int[]> ByGroup(Func<FleetDefinition, int[]> ports) =>
            Current.GroupBy(d => d.Group).ToDictionary(g => g.Key, g => g.SelectMany(ports).Distinct().ToArray());
        internal static bool OwnPort(string group, int port) => group != null && own.TryGetValue(group, out var ports) && Array.IndexOf(ports, port) >= 0;
        internal static int[] Adds(string group) => group != null && adds.TryGetValue(group, out var ports) ? ports : Array.Empty<int>();
        private static readonly HashSet<string> booked = new HashSet<string>(Current.Where(d => d.Book.Length > 0).Select(d => d.Group));
        internal static bool Booked(string group) => group != null && booked.Contains(group);
        private static readonly Dictionary<(string, int, bool), FleetDefinition> looks = Looks();
        private static Dictionary<(string, int, bool), FleetDefinition> Looks()
        {
            var all = new Dictionary<(string, int, bool), FleetDefinition>();
            foreach (var d in Current) if (!all.ContainsKey((d.Group, d.Home, d.Ffl))) all.Add((d.Group, d.Home, d.Ffl), d);
            return all;
        }
        internal static FleetDefinition Look(string group, int home, bool ffl) => group != null && looks.TryGetValue((group, home, ffl), out var d) ? d : null;
        internal static int Total => Current.Where(Present).Sum(d => d.Count);
        internal static FleetDefinition For(BoatState b) => Current.First(d => d.Matches(b));
        internal static int MinimumMass(string group) => Current.FirstOrDefault(d => d.Group == group)?.MinimumMass ?? 0;
        internal static bool KnownGroup(string group) => Current.Any(d => d.Group == group);
    }

    [Serializable] public sealed class BoatState
    {
        public int id, home, origin, destination = -1;
        public string group;
        public int units, weight;
        public float speed, wait;
        public double remaining, trip;
        public int[] network, goods = new int[0];
        public List<ReportState> reports = new List<ReportState>();
        public List<int> book = new List<int>();
        [System.Runtime.Serialization.OptionalField] public List<int> knownEvents;
        [System.Runtime.Serialization.OptionalField] public int lane;
        [System.Runtime.Serialization.OptionalField] public int[] reportIds;
        internal BoatState Copy() => (BoatState)MemberwiseClone();
    }

    internal static class MapStretch
    {
        internal const double DeadBand = 1.05;
        private static readonly float[] Reference = {
            0, 0.0f, 0.0f, 1, -5397.4f, 1166.5f, 2, -5248.4f, -1884.0f, 3, 3166.7f, -2574.5f, 4, -183.1f, -3884.3f, 5, -4672.7f, 3778.7f,
            6, -2057.0f, 14801.7f, 9, 86582.0f, 2186.5f, 10, 89814.6f, 6992.6f, 11, 87622.1f, 5294.4f, 12, 86291.2f, 9046.2f,
            13, 84222.9f, -1868.8f, 14, 83250.2f, 6177.5f, 15, 49354.7f, 83094.3f, 16, 52079.1f, 81941.6f, 17, 54103.5f, 79507.9f,
            18, 48822.2f, 86866.6f, 19, 45583.5f, 88232.4f, 20, 75868.1f, 38358.7f, 22, 69676.9f, -26907.4f, 23, 72036.0f, -26600.5f,
            24, 69077.1f, -25340.7f, 25, 68228.9f, -25746.6f, 26, 46754.4f, 83295.0f, 27, 50223.4f, 86487.4f, 28, 50794.3f, 84932.9f,
            29, 90940.6f, 3011.2f, 30, 82203.0f, 3945.7f, 31, -1537.5f, -3232.2f, 32, 3127.8f, 17682.4f, 33, 5883.0f, 26877.8f };
        private static int frame = -1; private static double current = 1, logged = 1;
        internal static int ReferencePorts => Reference.Length / 3;
        internal static double Rule(double ratio) => double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio < DeadBand ? 1 : ratio;
        internal static double Ratio(IList<Vector2> live, IList<Vector2> vanilla)
        {
            double sumLive = 0, sumVanilla = 0;
            for (int i = 0; i < live.Count; i++)
                for (int j = i + 1; j < live.Count; j++) { sumLive += Vector2.Distance(live[i], live[j]); sumVanilla += Vector2.Distance(vanilla[i], vanilla[j]); }
            return sumVanilla > 0 ? sumLive / sumVanilla : 1;
        }
        internal static double MaxMove()
        {
            var zero = Port.ports != null && Port.ports.Length > 0 ? Port.ports[0] : null;
            if (!zero) return 0;
            var o = zero.transform.position; double most = 0;
            for (int k = 0; k + 2 < Reference.Length; k += 3)
            {
                int index = (int)Reference[k];
                var port = index < Port.ports.Length ? Port.ports[index] : null;
                if (!port || port.portIndex != index) continue;
                var p = port.transform.position;
                most = Math.Max(most, Math.Sqrt(Math.Pow(p.x - o.x - Reference[k + 1], 2) + Math.Pow(p.z - o.z - Reference[k + 2], 2)));
            }
            return most;
        }
        internal static double Measure()
        {
            var live = new List<Vector2>(); var vanilla = new List<Vector2>();
            for (int k = 0; k + 2 < Reference.Length; k += 3)
            {
                int index = (int)Reference[k];
                var port = Port.ports != null && index < Port.ports.Length ? Port.ports[index] : null;
                if (!port || port.portIndex != index) continue;
                var p = port.transform.position; live.Add(new Vector2(p.x, p.z)); vanilla.Add(new Vector2(Reference[k + 1], Reference[k + 2]));
            }
            return Ratio(live, vanilla);
        }
        internal static double Current
        {
            get
            {
                if (Time.frameCount == frame) return current;
                frame = Time.frameCount; double ratio = Measure(); current = Rule(ratio);
                if (Math.Abs(current - logged) > .005) { logged = current; Plugin.Log?.LogInfo("Map stretch " + ratio.ToString("F3") + ": traders sail distances / " + current.ToString("F3") + "."); }
                return current;
            }
        }
    }

    internal static class Fleet
    {
        private static double? eventTime;
        private static double EventTime => eventTime ?? World.State.trafficTime;
        internal static float RecoveryAfter;
        internal static void BeginRegistrationGrace() => RecoveryAfter = Time.realtimeSinceStartup + 5;
        internal static bool LaidUp(BoatState b) => FleetDefinitions.LaidUp(b.group);
        internal static ReportState Report(List<ReportState> reports, int port) => reports.Find(r => r.port == port);
        internal static void PutReport(List<ReportState> reports, ReportState report)
        {
            if (reports == null || report == null) return;
            int i = reports.FindIndex(r => r.port == report.port);
            if (i < 0) reports.Add(report); else if (reports[i].day <= report.day) reports[i] = report;
        }
        internal static void ReconcileNetworks()
        {
            if (World.State?.fleet == null) return;
            var mine = World.State.playerFleet;
            foreach (var boat in World.State.fleet)
            {
                if (LaidUp(boat)) continue;
                var own = FleetDefinitions.PackGroup(boat.group) ? FleetDefinitions.Current.FirstOrDefault(d => d.Matches(boat)) : null;
                boat.network = own != null ? own.Network() : ReconcileNetwork(boat.network, boat.group, boat.home);
            }
            if (mine != null) foreach (var boat in mine) if (boat.network != null) boat.network = ReconcileNetwork(boat.network, boat.group, boat.home);
            if (!World.Ready) return;
            foreach (int port in Content.LivePorts)
            {
                var market = World.Market(port);
                if (!market || !MarketEntry.Supply.Contains(port)) continue;
                MarketEntry.Economy.Refresh(market);
                var report = Report(World.MarketData(port).reports, port);
                if (report == null) continue;
                foreach (var row in MarketEntry.Supply.ManagedRows())
                {
                    if (row.Port == port) continue;
                    var data = World.MarketData(row.Port); var m = World.Market(row.Port);
                    if (m && Report(data.reports, port) == null) Publish(m, data, report);
                }
                foreach (var boat in World.State.fleet)
                    if (boat.network.Contains(port) && Report(boat.reports, port) == null) PutReport(boat.reports, report);
                if (mine != null)
                    foreach (var boat in mine)
                        if (boat.network != null && boat.network.Contains(port) && Report(boat.reports, port) == null) PutReport(boat.reports, report);
            }
        }
        internal static int[] ReconcileNetwork(int[] network, string group, int home)
        {
            var missing = FleetDefinitions.Adds(group).Where(p => !network.Contains(p)).ToArray(); if (missing.Length > 0) network = network.Concat(missing).ToArray();
            var packPorts = Content.PackPorts; if (packPorts.Length == 0) return network;
            var definition = FleetDefinitions.Current.FirstOrDefault(d => d.Matches(group, home, network));
            int[] wanted = definition != null ? definition.Network() : Array.Empty<int>();
            foreach (int port in packPorts)
            {
                bool include = Array.IndexOf(wanted, port) >= 0;
                int occurrences = network.Count(p => p == port);
                if (include && occurrences == 1 || !include && occurrences == 0) continue;
                network = include ? network.Where(p => p != port).Concat(new[] { port }).ToArray() : network.Where(p => p != port).ToArray();
            }
            return network;
        }
        internal static void Initialize()
        {
            var steps = InitializeSteps();
            while (steps.MoveNext()) { }
        }
        internal static IEnumerator InitializeSteps()
        {
            World.State.fleet.Clear();
            foreach (var definition in FleetDefinitions.Current)
            {
                if (!FleetDefinitions.Present(definition)) continue;
                for (int i = 0; i < definition.Count; i++) { Add(definition, 1); yield return null; }
            }
        }
        private static void Add(FleetDefinition definition, int count)
        {
            int[] network = definition.NewNetwork();
            for (int j = 0; j < count; j++)
            {
#pragma warning disable SW058
                var b = new BoatState { id = World.State.fleet.Count == 0 ? 0 : World.State.fleet.Max(boat => boat.id) + 1, group = definition.Group, home = definition.Home, network = network,
                    origin = definition.Origin(World.State.fleet.Count(definition.Matches), network), remaining = 1.25 };
#pragma warning restore SW058
                definition.Apply(b);
                foreach (int p in network)
                {
                    var m = World.Market(p); if (!m) continue;
                    if (!Startup.Running) MarketEntry.Economy.Refresh(m); var r = Report(World.MarketData(p).reports, p); if (r != null) PutReport(b.reports, r);
                }
                World.State.fleet.Add(b);
            }
        }
        internal static List<BoatState> DropAbsent(SaveState s)
        {
            var gone = new List<BoatState>();
            if (s?.fleet == null) return gone;
            gone.AddRange(s.fleet.Where(b => b != null && FleetDefinitions.Absent(b.group)));
            if (gone.Count > 0) s.fleet.RemoveAll(gone.Contains);
            return gone;
        }
        internal static int TopUp(SaveState s)
        {
            int total = FleetDefinitions.Total;
            if (s?.fleet == null || s.markets == null || s.fleet.Any(b => b?.network == null) || s.fleet.Count >= total) return 0;
            int added = 0;
            foreach (var d in FleetDefinitions.Current)
            {
                if (!FleetDefinitions.Present(d)) continue;
                int have = s.fleet.Count(d.Matches); var network = d.NewNetwork();
                for (; have < d.Count && s.fleet.Count < total && network.Length > 0; have++, added++)
                {
                    var b = new BoatState { id = s.fleet.Count == 0 ? 0 : s.fleet.Max(x => x.id) + 1, group = d.Group, home = d.Home, network = network,
                        origin = network[have % network.Length], remaining = 1.25 };
                    d.Apply(b);
                    foreach (int p in network)
                    {
                        var m = s.markets.Find(x => x != null && x.port == p);
                        var r = m?.reports == null ? null : Report(m.reports, p); if (r != null) PutReport(b.reports, r);
                    }
                    s.fleet.Add(b);
                }
            }
            return added;
        }
        private static Port LivePort(int port) => Port.ports != null && port >= 0 && port < Port.ports.Length && Port.ports[port] && Port.ports[port].portIndex == port ? Port.ports[port] : null;
        internal static double Distance(int a, int b)
        {
            var from = LivePort(a); var to = LivePort(b);
            return from && to ? Mission.GetDistance(from, to) / MapStretch.Current : double.PositiveInfinity;
        }
        internal static double FlatDistance(int a, int b)
        {
            var from = LivePort(a); var to = LivePort(b); if (!from || !to) return double.PositiveInfinity;
            Vector3 p = from.transform.position, q = to.transform.position; double x = p.x - q.x, z = p.z - q.z;
            return Math.Sqrt(x * x + z * z);
        }
        private static bool Available(int port) => LivePort(port) && World.Market(port) && MarketEntry.Supply.Contains(port);
        private static bool InGrace()
        {
            if (RecoveryAfter <= 0) return false;
            if (Time.realtimeSinceStartup < RecoveryAfter) return true;
            RecoveryAfter = 0; return false;
        }
        private static bool RegistrationPending(BoatState b) => InGrace() &&
            (!Available(b.origin) || b.destination >= 0 && !Available(b.destination));
        internal static void Tick(double dt)
        {
            var fleet = World.State.fleet;
            foreach (var b in fleet) if (!LaidUp(b) && !RegistrationPending(b) && !VisibleTraderEntry.VisibleTraders.Clocked(b, dt)) b.remaining -= dt;
            var mine = World.State.playerFleet;
            if (mine != null) foreach (var b in mine) if (!RegistrationPending(b) && !OfficeEntry.OfficeFleet.Held(b) && !VisibleTraderEntry.VisibleTraders.Clocked(b, dt)) b.remaining -= dt;
            try
            {
                for (int count = 0; count < SimulationClock.FleetEventBudget; count++)
                {
                    BoatState next = null;
                    foreach (var b in fleet)
                        if (b.remaining <= 0 && !LaidUp(b) && !RegistrationPending(b) && (next == null || b.remaining < next.remaining || b.remaining == next.remaining && b.id < next.id)) next = b;
                    if (mine != null)
                        foreach (var b in mine)
                            if (b.remaining <= 0 && !RegistrationPending(b) && !OfficeEntry.OfficeFleet.Held(b) && (next == null || b.remaining < next.remaining || b.remaining == next.remaining && b.id < next.id)) next = b;
                    if (next == null) break;
                    double overdue = next.remaining;
                    eventTime = World.State.trafficTime + overdue;
                    if (!Recover(next)) { next.remaining = Math.Max(1.25, next.wait); }
                    else if (next.destination >= 0) Arrive(next); else Depart(next);
                    next.remaining += overdue;
                }
            }
            finally { eventTime = null; }
        }
        internal static IEnumerator StartupEvent(BoatState b)
        {
            if (!Recover(b)) { b.remaining = Math.Max(1.25, b.wait); yield break; }
            if (b.destination >= 0) Arrive(b);
            else
            {
                var departure = DepartSteps(b);
                while (departure.MoveNext()) yield return null;
            }
        }
        private static bool Recover(BoatState b)
        {
            if (b.destination >= 0 && Available(b.destination)) return true;
            if (b.destination < 0 && Available(b.origin))
            {
                if (b.goods.Length > 0) b.destination = b.origin;
                return true;
            }
            int fallback = Available(b.origin) ? b.origin : b.network.Where(Available).OrderBy(p => p).DefaultIfEmpty(-1).First();
            if (fallback < 0) return false;
            Plugin.Log?.LogWarning($"Trader {b.id}: unavailable port; recovering {b.goods.Length} cargo at port {fallback}.");
            b.destination = fallback;
            return true;
        }
        private static void Arrive(BoatState b)
        {
            var m = World.Market(b.destination);
            if (!m || !MarketEntry.Supply.Contains(b.destination)) { b.remaining = b.wait; return; }
            bool mine = OfficeEntry.OfficeFleet.Is(b); var terms = TermsOf(b, mine);
            MarketEntry.Economy.BatchDepth++;
            try
            {
                var goods = b.goods; int cur = MarketEntry.Fx.Currency(m); double soaked = 0;
                for (int k = 0; k < goods.Length; k++)
                {
                    int g = goods[k];
                    if (terms.Lost > 0 && Rules.EventHit(k, goods.Length, terms.Lost)) { if (mine) OfficeEntry.OfficeFleet.LostCrate(b, g); continue; }
                    double coins = MarketEntry.Fx.NpcQuote(m, g, false) * terms.Sell;
                    if (terms.Soaked > 0 && Rules.EventHit(k, goods.Length, terms.Soaked)) { soaked += coins * (1 - terms.SoakedPrice); coins *= terms.SoakedPrice; }
                    if (!terms.Fixed) { m.SellGood(g); MarketEntry.Fx.Record(cur, coins, false, TradeSource.Npc); }
                    OnTrade?.Invoke(b, cur, coins, false);
                    if (mine) OfficeEntry.OfficeFleet.Trade(b, cur, coins, false, g);
                }
                if (mine && soaked > 0) OfficeEntry.OfficeFleet.Soaked(soaked);
            }
            finally { MarketEntry.Economy.BatchDepth--; }
            if (mine) OfficeEntry.OfficeFleet.Arrived(b, MarketEntry.Fx.Currency(m), EventHour);
            b.goods = new int[0];
            if (!terms.NoCapacity && !Startup.Running)
            {
                if (Available(b.origin) && b.origin != b.destination) MarketEntry.Economy.Award(b.origin, Growth(b.origin, terms));
                MarketEntry.Economy.Award(b.destination, Growth(b.destination, terms) + (terms.Miles > 0 ? Rules.TraderMilesCapacity(terms.Miles, Miles(b.origin, b.destination)) : 0));
            }
            m.debugTraderVisits++;
            var data = World.MarketData(b.destination);
            foreach (var r in b.reports)
            {
                if (!r.approved) continue;
                if (Startup.Running) Publish(m, data, r);
                else PutReport(data.incoming ?? (data.incoming = new List<ReportState>()), r);
            }
            if (!mine) TradeBook.Arrive(b, b.destination);
            DemandEntry.Demand.Learn(b, b.destination);
            MarketEntry.Economy.Refresh(m);
            if (terms.Book && !Startup.Running) TradeBook.Told(b, Report(data.reports, b.destination));
            b.origin = b.destination; b.destination = -1; b.remaining = b.wait * terms.Stay;
        }
        private static double Miles(int from, int to) { var a = LivePort(from); var z = LivePort(to); return a && z && from != to ? Mission.GetDistance(a, z) : 0; }
        private static void Fresh(BoatState b)
        {
            if (b.network == null) return;
            foreach (int p in b.network)
            {
                var market = World.Market(p); if (!market) continue;
                MarketEntry.Economy.Refresh(market);
                var fresh = Report(World.MarketData(p).reports, p); if (fresh != null) PutReport(b.reports, fresh);
            }
            Plugin.Log?.LogInfo("Trade office: trader " + b.id + " plans with fresh prices of " + b.network.Length + " ports (news from a passing ship).");
        }
        internal static void Publish(IslandMarket m, MarketState data, ReportState r)
        {
            PutReport(data.reports, r);
            MarketEntry.Economy.EnsureKnownPrices(m);
            var known = TradeBook.Native(m);
            if (known[r.port] == null || known[r.port].day <= r.day)
                known[r.port] = r.port == m.GetPortIndex()
                    ? new PriceReport { day = r.day, approved = r.approved, buyPrices = (int[])r.buy.Clone(), sellPrices = (int[])r.sell.Clone() }
                    : new PriceReport { day = r.day, approved = r.approved, buyPrices = r.buy, sellPrices = r.sell };
        }
        private struct Terms { internal double Buy, Sell, Quiet, Miles, Stay, SoakedPrice; internal float Home; internal int Region, Lost, Soaked; internal bool Fixed, ByCrate, FullPorts, NoCapacity, Book; }
        private static readonly Terms Plain = new Terms { Buy = 1, Sell = 1, Stay = 1, SoakedPrice = 1 };
        private static Terms plan = Plain;
        private static Terms TermsOf(BoatState b, bool mine)
        {
            int i = mine ? OfficeEntry.OfficeFleet.IndexOf(b) : -1; var t = i < 0 ? null : FleetTraderEntry.FleetTraders.Of(i); if (t == null) return Plain;
            float home = OfficeEntry.OfficeFleet.HomeGrowth(i, b, out int region);
            var e = FleetTraderEntry.FleetTraders.EventOf(t); int crates = b.goods?.Length ?? 0;
            return new Terms { Home = home, Region = region, Buy = Lever(t, Rules.LeverBuy), Sell = Lever(t, Rules.LeverSell), Quiet = Lever(t, Rules.LeverQuiet), Miles = Lever(t, Rules.LeverMiles), Fixed = Lever(t, Rules.LeverFixedPrice) > 0,
                ByCrate = Lever(t, Rules.LeverByCrate) > 0, FullPorts = Lever(t, Rules.LeverFullPorts) > 0, NoCapacity = Lever(t, Rules.LeverNoCapacity) > 0, Book = Lever(t, Rules.LeverBook) > 0,
                Stay = e != null && e.Effects[Rules.EventStay] > 0 ? e.Effects[Rules.EventStay] : 1, SoakedPrice = e != null && e.Effects[Rules.EventSoakedPrice] > 0 ? e.Effects[Rules.EventSoakedPrice] : 1,
                Lost = e != null ? Rules.EventCrates(crates, e.Effects[Rules.EventLost]) : 0, Soaked = e != null ? Rules.EventCrates(crates, e.Effects[Rules.EventSoaked]) : 0 };
        }
        private static double Lever(TraderState t, int lever) => FleetTraderEntry.FleetTraders.Lever(t, lever);
        private static bool CanGrow(int port) => Rules.PortCanGrow(Rules.AwardPort(port), World.MarketData(port).bonus, MarketEntry.Economy.MostBonus(port));
        private static float Growth(int port, in Terms terms)
        {
            int region = MarketEntry.Supply.TryGet(port, out var row) ? Rules.Account(port, row.Region) : -1;
            return (terms.Home > 0 && region == terms.Region ? terms.Home : Rules.TraderCapacity) * (float)(1 + FleetTraderEntry.Council.Bonus(region, Rules.PostWarden) * Rules.CouncilFull[Rules.PostWarden] / 100);
        }
        private sealed class Candidate { internal int destination, cut; internal List<int> goods = new List<int>(); internal double cost, profit; }
        private sealed class Unit { internal int good, index; internal double ratio, cost, profit, weight; }
        private sealed class Heap
        {
            private readonly List<Unit> items = new List<Unit>();
            private static bool Before(Unit a, Unit b) => a.ratio > b.ratio || a.ratio == b.ratio && a.good < b.good;
            internal void Push(Unit u)
            {
                int n = items.Count; items.Add(u);
                while (n > 0) { int p = (n - 1) / 2; if (!Before(u, items[p])) break; items[n] = items[p]; n = p; }
                items[n] = u;
            }
            internal Unit Pop()
            {
                if (items.Count == 0) return null;
                Unit top = items[0], last = items[items.Count - 1]; items.RemoveAt(items.Count - 1);
                if (items.Count == 0) return top;
                int n = 0;
                while (n * 2 + 1 < items.Count) {
                    int child = n * 2 + 1; if (child + 1 < items.Count && Before(items[child + 1], items[child])) child++;
                    if (!Before(items[child], last)) break; items[n] = items[child]; n = child;
                }
                items[n] = last; return top;
            }
        }
        private static Candidate Plan(BoatState b, int dest, double[,] buys)
            => PlanWithCurrency(b, dest, buys, PlanningCurrency());
        internal static double[] PlanningCurrency()
        {
            var factors = new[] { 1.0, 1.0, 1.0, 1.0 };
            if (!Startup.BlocksGameplay) {
                var fx = MarketEntry.Fx.State;
                for (int i = 0; i < factors.Length; i++) factors[i] = fx.smooth[i] / fx.basis[i];
            }
            return factors;
        }
        private static Candidate PlanWithCurrency(BoatState b, int dest, double[,] buys, double[] factors, bool knowsLast = true, int forcedGood = 0, int forcedCount = 0, double budget = double.MaxValue)
        {
            var result = new Candidate { destination = dest };
            var m = World.Market(b.origin); var destinationMarket = World.Market(dest);
            if (!m || !destinationMarket || !MarketEntry.Supply.Contains(b.origin) || !MarketEntry.Supply.Contains(dest)) return result;
            var report = Report(b.reports, dest);
            if (report == null || !report.approved || report.supply == null) return result;
            double saleFactor = factors[MarketEntry.Fx.Currency(destinationMarket)] / factors[MarketEntry.Fx.Currency(m)];
            int goods = Content.GoodCount;
            int[] preceding = new int[goods], available = new int[goods];
            var departure = World.MarketData(b.origin).lastDeparture;
            double arrival = EventTime + 100 * Distance(b.origin, dest) / b.speed;
            if (knowsLast && StateCodec.ValidDeparture(departure) && departure.boat != b.id && departure.destination == dest &&
                departure.arrival > EventTime && departure.arrival < arrival)
                foreach (int g in departure.goods) preceding[g]++;
            for (int g = 1; g < goods; g++) if (Rules.TradedGood(g) && m.HasGood(g)) available[g] = Math.Max(0, (int)Math.Ceiling(m.currentSupply[g] - 1e-9) - 1);
            double weight = 0; var heap = new Heap();
            int minimumMass = FleetDefinitions.MinimumMass(b.group);
            Action<int, int> enqueue = (g, index) =>
            {
                if (index >= available[g] || index >= b.units) return;
                var item = PrefabsDirectory.instance.GetGood(g);
                if (!item || item.mass > b.weight || item.mass < minimumMass) return;
                int at = Rules.TraderPriceIndex(index, plan.Fixed);
                double buy = buys[g, at];
                if (buy == 0) {
                    int raw = m.GetGoodPriceAtSupply(g, m.currentSupply[g] - at);
                    buys[g, at] = buy = Rules.Round(raw * (1 + Rules.Spread(raw)));
                }
                buy *= plan.Buy;
                float own = Rules.PriceCap(g);
                double sell = Rules.Quote(report.values[g], report.supply[g] + preceding[g] + at + 1,
                    own > 0 ? own : report.cap, report.surplus, report.deficit, false, g) * saleFactor * plan.Sell;
                if (buy > 0 && sell > buy) heap.Push(new Unit { good = g, index = index, cost = buy, profit = sell - buy, ratio = Rules.TraderCrateRank(buy, sell - buy, plan.ByCrate), weight = item.mass });
            };
            int forced = 0; var forcedItem = forcedGood > 0 ? PrefabsDirectory.instance.GetGood(forcedGood) : null;
            for (; forcedItem && forced < forcedCount && forced < available[forcedGood] && forced < b.units && weight + forcedItem.mass <= b.weight; forced++)
            {
                int at = Rules.TraderPriceIndex(forced, plan.Fixed);
                double buy = buys[forcedGood, at];
                if (buy == 0) { int raw = m.GetGoodPriceAtSupply(forcedGood, m.currentSupply[forcedGood] - at); buys[forcedGood, at] = buy = Rules.Round(raw * (1 + Rules.Spread(raw))); }
                buy *= plan.Buy;
                if (result.cost + buy > budget) { result.cut++; break; }
                double sell =Rules.Quote(report.values[forcedGood], report.supply[forcedGood] + preceding[forcedGood] + at + 1, report.cap, report.surplus, report.deficit, false, forcedGood) * saleFactor * plan.Sell;
                result.goods.Add(forcedGood); weight += forcedItem.mass; result.cost += buy; result.profit += sell - buy;
            }
            for (int g = 1; g < goods; g++) enqueue(g, g == forcedGood ? forced : 0);
            while (result.goods.Count < b.units)
            {
                var unit = heap.Pop(); if (unit == null) break;
                if (weight + unit.weight > b.weight) continue;
                if (result.cost + unit.cost > budget) { result.cut++; continue; }
                result.goods.Add(unit.good); weight += unit.weight;
                result.cost += unit.cost; result.profit += unit.profit;
                enqueue(unit.good, unit.index + 1);
            }
            return result;
        }
        internal static Action<BoatState, double, bool, double, double> OnPlanned;
        internal static double PullPerDay = Rules.QuietPortPull;
        internal static Action<BoatState, int, double> OnCandidate;
        internal static Action<BoatState, int, double, bool> OnTrade;
        internal static int ReportAge(BoatState b, int port)
        {
            var report = Report(b.reports, port); if (report == null) return 0;
            int today = Startup.Running ? (int)Math.Floor(Startup.CalendarHour / 24) : GameState.day;
            return Math.Max(0, today - report.day);
        }
        private static void Depart(BoatState b)
        {
            var steps = DepartSteps(b);
            while (steps.MoveNext()) { }
        }
        private static IEnumerator DepartSteps(BoatState b)
        {
            var m = World.Market(b.origin); if (!m || !MarketEntry.Supply.Contains(b.origin)) { b.remaining = b.wait; yield break; }
            bool mine = OfficeEntry.OfficeFleet.Is(b);
            if (mine) OfficeEntry.OfficeFleet.Leaves(b, EventHour);
            if (mine && OfficeEntry.OfficeFleet.Demands(b, EventHour)) { b.remaining = b.wait; yield break; }
            var terms = TermsOf(b, mine); double pull = terms.Quiet > 0 ? terms.Quiet : PullPerDay;
            b.reports = World.MarketData(b.origin).reports.Where(r => r.approved).ToList();
            if (mine && OfficeEntry.OfficeFleet.News(b)) Fresh(b);
            double budget = mine ? OfficeEntry.OfficeFleet.Budget(b) : double.MaxValue; bool moneyShort = false;
            if (budget <= 0) { OfficeEntry.OfficeFleet.Refused(b, EventHour); b.remaining = b.wait; yield break; }
            Candidate best = null; int closest = -1; double closestDistance = double.MaxValue;
            var buys = new double[Content.GoodCount, b.units];
            var factors = PlanningCurrency();
            bool knowsLast = Rules.KnowsLastDeparture(UnityEngine.Random.value);
            DemandEntry.Demand.Learn(b, b.origin); DemandEntry.Demand.LearnFromReports(b);
            int EventRegion(DemandEvent e) { var demanding = LivePort(e.demand); var maker = LivePort(e.producer); return demanding && maker && demanding.region == maker.region ? (int)demanding.region : -1; }
            int group = -1; var ports = b.network;
            bool Local(int to) => group < 0 || Rules.InLocalGroup(group, LocalGroups.Of(to));
            bool CanSail(int from, int to, DemandEvent e = null) => from != to && LivePort(from) && LivePort(to) && World.Market(to) && MarketEntry.Supply.Contains(to) && ports.Contains(to) && Local(to) &&
                Rules.ValidRoute(b.group, from, to, b.home, (int)LivePort(from).region, (int)LivePort(to).region, Distance(from, to), e != null, e != null ? EventRegion(e) : -1);
            int found = LocalGroups.For(b, out var nearPorts);
            if (found >= 0)
            {
                if (nearPorts != null) ports = nearPorts;
                group = Rules.KeptGroup(found, ports.Where(p => CanSail(b.origin, p)), LocalGroups.Of);
                if (group < 0) ports = b.network;
            }
            var serve = DemandEntry.Demand.Serve(b, m, e => CanSail(b.origin, e.demand, e), out int need);
            var fetch = serve == null ? DemandEntry.Demand.Fetch(b, (e, from, to) => CanSail(from, to, e)) : null;
            Candidate served = null, fetched = null;
            double bestScore = 0; Candidate aloneBest = null; var watch = OnPlanned != null ? Stopwatch.StartNew() : null;
            bool Normal(int p) { var at = LivePort(p); return at && World.Market(p) && MarketEntry.Supply.Contains(p) && Local(p) && Rules.ValidRoute(b.group, b.origin, p, b.home, (int)m.GetPort().region, (int)at.region, Distance(b.origin, p)); }
            bool leaveFull = false;
            if (terms.FullPorts) foreach (int p in ports) if (Normal(p) && CanGrow(p)) { leaveFull = true; break; }
            foreach (int p in ports)
            {
                var destination = LivePort(p); var destinationMarket = World.Market(p);
                if (!destination || !destinationMarket || !MarketEntry.Supply.Contains(p)) continue;
                double distance = Distance(b.origin, p);
                bool normal = Local(p) && Rules.ValidRoute(b.group, b.origin, p, b.home, (int)m.GetPort().region, (int)destination.region, distance) && (!leaveFull || CanGrow(p));
                if (!normal && !(serve != null && p == serve.demand) && !(fetch != null && p == fetch.producer)) continue;
                if (normal && distance < closestDistance) { closest = p; closestDistance = distance; }
                bool serving = serve != null && p == serve.demand;
                Candidate candidate;
                plan = terms;
                try { candidate = PlanWithCurrency(b, p, buys, factors, knowsLast, serving ? serve.good : 0, serving ? need : 0, budget); }
                finally { plan = Plain; }
                moneyShort |= candidate.cut > 0;
                if (serving && candidate.goods.Contains(serve.good)) served = candidate;
                if (fetch != null && p == fetch.producer) fetched = candidate;
                if (normal) OnCandidate?.Invoke(b, p, candidate.cost > 0 && candidate.profit > 0 ? candidate.profit / candidate.cost : 0);
                if (normal && candidate.cost > 0 && candidate.profit > 0)
                {
                    double percent = candidate.profit / candidate.cost, pulled = Rules.ReportPull(percent, ReportAge(b, p), pull);
                    if (pulled > bestScore) { bestScore = pulled; best = candidate; }
                    if (aloneBest == null || percent > aloneBest.profit / aloneBest.cost) aloneBest = candidate;
                }
                yield return null;
            }
            if (served != null) best = served;
            else if (fetched != null) best = fetched;
            int purpose = served != null ? 1 : fetched != null ? 2 : 0;
            if (best == null && moneyShort) { if (mine) OfficeEntry.OfficeFleet.Refused(b, EventHour); b.remaining = b.wait; yield break; }
            if (best == null && closest >= 0) best = new Candidate { destination = closest };
            if (best == null) { b.remaining = b.wait; yield break; }
            OnPlanned?.Invoke(b, watch?.Elapsed.TotalMilliseconds ?? 0, purpose == 0 && pull > 0 && best.destination != (aloneBest != null ? aloneBest.destination : closest),
                best.cost > 0 ? best.profit / best.cost : 0, aloneBest != null && aloneBest.cost > 0 ? aloneBest.profit / aloneBest.cost : 0);
            MarketEntry.Economy.BatchDepth++;
            int paid = 0;
            try
            {
                foreach (int g in best.goods)
                {
                    double coins = MarketEntry.Fx.NpcQuote(m, g, true) * terms.Buy;
                    if (mine && !OfficeEntry.OfficeFleet.Pay(b, MarketEntry.Fx.Currency(m), coins)) break;
                    if (!terms.Fixed) { m.PurchaseGood(g); MarketEntry.Fx.Record(MarketEntry.Fx.Currency(m), coins, true, TradeSource.Npc); }
                    OnTrade?.Invoke(b, MarketEntry.Fx.Currency(m), coins, true); if (mine) OfficeEntry.OfficeFleet.Trade(b, MarketEntry.Fx.Currency(m), coins, true, g);
                    paid++;
                }
            }
            finally { MarketEntry.Economy.BatchDepth--; }
            if (paid == 0 && best.goods.Count > 0 && mine) { OfficeEntry.OfficeFleet.Refused(b, EventHour); b.remaining = b.wait; yield break; }
            if (mine) OfficeEntry.OfficeFleet.Departed(b, EventHour);
            b.goods = paid < best.goods.Count ? best.goods.GetRange(0, paid).ToArray() : best.goods.ToArray(); b.destination = best.destination;
            b.trip = b.remaining = 100 * Distance(b.origin, b.destination) / b.speed;
            VisibleTraderEntry.VisibleTraders.OnDepart(b, EventTime);
            DemandEntry.Demand.OnDepart?.Invoke(b, purpose);
            MarketEntry.Economy.Refresh(m); var own = Report(World.MarketData(b.origin).reports, b.origin); PutReport(b.reports, own);
            if (!mine) TradeBook.Depart(b, own, EventHour);
            World.MarketData(b.origin).lastDeparture = new DepartureState { boat = b.id, group = b.group, origin = b.origin, destination = b.destination,
                departure = EventTime, arrival = EventTime + b.trip, calendarHour = EventHour, goods = terms.Fixed ? new int[0] : (int[])b.goods.Clone() };
        }
        private static double EventHour => Startup.CalendarHour + (EventTime - World.State.trafficTime) * .008;
        internal static int RumorDay(double when, double now, double localOffset) =>
            (int)(Math.Floor((when + localOffset) / 24) - Math.Floor((now + localOffset) / 24));
        internal static bool RecentDeparture(double when, double now, double localOffset)
        {
            int day = RumorDay(when, now, localOffset);
            return day >= -2 && day <= 0;
        }
        internal static bool UpcomingArrival(double when, double now, double localOffset)
        {
            int day = RumorDay(when, now, localOffset);
            return day >= 0 && day <= 2;
        }
        internal static int RumorDrink = -1;
        internal static string RumorVessel(string group, bool boatType) => boatType ? FleetDefinitions.Kind(group)?.Vessel ?? "A trader" : "A trader";
        internal static string RumorCargo(string good, int count, bool loadSize) => count <= 0 ? "The hold was empty." :
            "Carrying " + (loadSize && count > 12 ? "a large load of " : loadSize && count > 4 ? "a sizeable load of " : "some ") + good + ".";
        internal static void ClerkShips(int port, out string left, out string expected)
        {
            left = expected = null;
            var currentPort = LivePort(port);
            if (!currentPort || !MarketEntry.Supply.Contains(port) || !FloatingOriginManager.instance) return;
            double offset = FloatingOriginManager.instance.GetGlobeCoords(currentPort.transform).x / 15;
            double now = World.CalendarHour;
            string When(double when)
            {
                double hour = ((when + offset) % 24 + 24) % 24; int day = RumorDay(when, now, offset);
                string dayText = day == 0 ? "today" : day == -1 ? "yesterday" : day == 1 ? "tomorrow" : day < 0 ? (-day) + " days ago" : "in " + day + " days";
                return dayText + " " + (hour >= 6 && hour < 12 ? "in the morning" : hour >= 12 && hour < 18 ? "in the afternoon" : "at night");
            }
            string Cargo(int[] goods)
            {
                var main = goods?.GroupBy(g => g).OrderByDescending(g => g.Count()).FirstOrDefault();
                var good = main != null && PrefabsDirectory.instance ? PrefabsDirectory.instance.GetGood(main.Key) : null;
                return RumorCargo(good ? good.name : null, good ? main.Count() : 0, true);
            }
            var last = World.MarketData(port).lastDeparture;
            if (StateCodec.ValidDeparture(last) && RecentDeparture(last.calendarHour, now, offset) && LivePort(last.destination) && MarketEntry.Supply.Contains(last.destination))
            {
                var vessel = RumorVessel(last.group, true);
                left = "From the harbour, Boss: " + char.ToLowerInvariant(vessel[0]) + vessel.Substring(1) + " left for " + LivePort(last.destination).GetPortName() + ", " + When(last.calendarHour) + ". " + Cargo(last.goods);
            }
            var incoming = World.State.fleet.Where(b => b.destination == port && !LaidUp(b) && UpcomingArrival(now + Math.Max(0, b.remaining) * .008, now, offset)).OrderBy(b => b.remaining).FirstOrDefault();
            if (incoming != null && LivePort(incoming.origin) && MarketEntry.Supply.Contains(incoming.origin))
                expected = RumorVessel(incoming.group, true) + " is expected from " + LivePort(incoming.origin).GetPortName() + ", " + When(now + Math.Max(0, incoming.remaining) * .008) + ", Boss. " + Cargo(incoming.goods);
        }
        internal static string Rumor(int port, int detail)
        {
            int drink = RumorDrink;
            bool boatType = drink > 0 ? Rules.RumorBoatType(drink) : detail == 0, loadSize = drink > 0 ? Rules.RumorLoadSize(drink) : detail > 0;
            var currentPort = LivePort(port);
            if (!currentPort || !MarketEntry.Supply.Contains(port)) return "It's been quiet around here.\nNo trader news today.";
            double offset = FloatingOriginManager.instance.GetGlobeCoords(currentPort.transform).x / 15;
            double now = World.CalendarHour;
            var last = World.MarketData(port).lastDeparture;
            int other; int[] goods; double when; string text;
            if (StateCodec.ValidDeparture(last) && RecentDeparture(last.calendarHour, now, offset))
            {
                other = last.destination; goods = last.goods; when = last.calendarHour;
                text = RumorVessel(last.group, boatType) + " left for ";
            }
            else
            {
                var incoming = World.State.fleet.Where(b => b.destination == port && !LaidUp(b) &&
                    UpcomingArrival(now + Math.Max(0, b.remaining) * .008, now, offset)).OrderBy(b => b.remaining).FirstOrDefault();
                if (incoming == null) return "It's been quiet around here.\nNo trader news today.";
                other = incoming.origin; goods = incoming.goods; when = now + Math.Max(0, incoming.remaining) * .008;
                text = RumorVessel(incoming.group, boatType) + " is expected from ";
            }
            var otherPort = LivePort(other);
            if (!otherPort || !currentPort || !MarketEntry.Supply.Contains(port) || !MarketEntry.Supply.Contains(other)) return "It's been quiet around here.\nNo trader news today.";
            double local = when + offset;
            double hour = (local % 24 + 24) % 24; int day = RumorDay(when, now, offset);
            string dayText = day == 0 ? "today" : day == -1 ? "yesterday" : day == 1 ? "tomorrow" : day < 0 ? (-day) + " days ago" : "in " + day + " days";
            text += otherPort.GetPortName() + ", " + dayText + " " + (hour >= 6 && hour < 12 ? "in the morning" : hour >= 12 && hour < 18 ? "in the afternoon" : "at night") + ". ";
            var main = goods.GroupBy(g => g).OrderByDescending(g => g.Count()).FirstOrDefault();
            text += RumorCargo(main == null ? null : PrefabsDirectory.instance.GetGood(main.Key).name, main?.Count() ?? 0, loadSize);
            return Rules.Wrap(text, 33);
        }
    }
    [HarmonyPatch(typeof(TraderBoat), "Update")] internal static class NativeFleetPatch { static bool Prefix() => false; }
    [HarmonyPatch(typeof(PortRumors), "GenerateRumorText")] internal static class TraderRumorPatch
    {
        static bool Prefix(PortRumors __instance, int level, ref string __result)
        { if (!World.Ready) return true; __result = Fleet.Rumor(__instance.GetComponent<Port>().portIndex, level); return false; }
    }
    internal static class RumorDrinkPatch
    {
        internal static void Prefix(ShipItemBottle ___currentDrink) => Fleet.RumorDrink = ___currentDrink ? Mathf.RoundToInt(___currentDrink.amount) : -1;
        internal static void Finalizer() { Fleet.RumorDrink = -1; }
    }
    internal static class RumorRefusedDrinkPatch
    {
        internal static void Prefix(ShipItemBottle ___currentDrink, out ShipItemBottle __state) => __state = ___currentDrink;
        internal static void Postfix(TavernRumorsDude __instance, ref ShipItemBottle ___currentDrink, ShipItemBottle __state)
        {
            if (!___currentDrink || ___currentDrink == __state || Rules.RumorAccepted(Mathf.RoundToInt(___currentDrink.amount))) return;
            ___currentDrink = __state;
            if (__instance.drinkButton) __instance.drinkButton.SetActive((bool)__state);
        }
    }
    internal static class TavernReach
    {
        private static readonly Action<TavernRumorsDude, Collider> Look = AccessTools.MethodDelegate<Action<TavernRumorsDude, Collider>>(AccessTools.Method(typeof(TavernRumorsDude), "OnTriggerEnter"));
        internal static void Drink(ShipItemBottle drink) { if (drink && drink.sold && drink.health >= drink.GetCapacity()) Show(drink); }
        internal static void Show(ShipItem item)
        {
            var shape = item.GetComponent<Collider>(); if (!shape || !shape.enabled) return;
            foreach (var near in Physics.OverlapBox(shape.bounds.center, shape.bounds.extents, Quaternion.identity, 1 << 2, QueryTriggerInteraction.Collide))
            {
                var body = near.attachedRigidbody; var dude = body ? body.GetComponent<TavernRumorsDude>() : null;
                if (dude) { Look(dude, shape); return; }
            }
        }
    }
    [HarmonyPatch(typeof(ShipItemBottle), "FillBottle")] internal static class DrinkPouredPatch { static void Postfix(ShipItemBottle __instance) => TavernReach.Drink(__instance); }
    [HarmonyPatch(typeof(ShipItemKettle), "PourTea")] internal static class TeaPouredPatch { static void Postfix(ShipItemBottle targetMug) => TavernReach.Drink(targetMug); }
    [HarmonyPatch(typeof(ShipItem), "Sell")] internal static class TavernBoughtPatch { static void Postfix(ShipItem __instance) { if (__instance is ShipItemBottle drink) TavernReach.Drink(drink); else if (__instance is ShipItemFood) TavernReach.Show(__instance); } }

    [Serializable] public sealed class ReportState
    {
        public int port, day;
        public bool approved;
        public float cap;
        public float[] supply, values;
        public int[] buy, sell;
        public float surplus, deficit;
    }
    [Serializable] public sealed class DepartureState
    {
        public int boat, origin, destination;
        public string group;
        public double departure, arrival, calendarHour;
        public int[] goods;
    }

    internal static partial class Economy
    {
        private static float[] sharedValues, chronosValues, valuesBuffer;
        private static float[] SharedValues(IslandMarket m)
        {
            int n = m.currentSupply.Length;
            if (valuesBuffer == null || valuesBuffer.Length != n) valuesBuffer = new float[n];
            for (int i = 1; i < n; i++) if (!Rules.GamePriced(i)) valuesBuffer[i] = m.GetGoodPriceAtSupply(i, 0);
            return KeptValues(valuesBuffer, MarketEntry.Reputations.Account(m) == MarketEntry.Reputations.Chronos);
        }
        internal static float[] KeptValues(float[] values, bool chronos)
        {
            var kept = chronos ? chronosValues : sharedValues;
            if (kept != null && kept.Length == values.Length && kept.SequenceEqual(values)) return kept;
            kept = (float[])values.Clone();
            if (chronos) chronosValues = kept; else sharedValues = kept;
            return kept;
        }
        internal static void CaptureReport(IslandMarket m)
        {
            if (!World.Ready || !MarketEntry.Supply.Contains(m.GetPortIndex()) || m.currentSupply == null || m.currentSupply.Length < Content.GoodCount) return;
            var native = m.GetSelfPriceReport(); if (native == null) return;
            if (Startup.Running) native.day = (int)Math.Floor(Startup.CalendarHour / 24);
            var r = new ReportState { port = m.GetPortIndex(), day = native.day, approved = native.approved,
                cap = Cap(m.GetPortIndex()), supply = (float[])m.currentSupply.Clone(), values = SharedValues(m),
                buy = (int[])native.buyPrices.Clone(), sell = (int[])native.sellPrices.Clone(),
                surplus = DebugMarketTracker.instance.positivePriceMult, deficit = DebugMarketTracker.instance.negativePriceMult };
            Fleet.PutReport(World.MarketData(r.port).reports, r);
        }
    }

    [HarmonyPatch(typeof(IslandMarket), "UpdateSelfPriceReport")] internal static class SelfReportPatch
    { static bool Prefix() => MarketEntry.Economy.BatchDepth == 0; static void Postfix(IslandMarket __instance) { if (MarketEntry.Economy.BatchDepth == 0) Economy.CaptureReport(__instance); } }
    [HarmonyPatch(typeof(IslandMarket), "ReceivePriceReports")]
    internal static class ReceivePriceReportsPatch
    {
        static void Prefix(IslandMarket __instance, PriceReport[] reports) => MarketEntry.Economy.EnsureKnownPrices(__instance, reports?.Length ?? 0);
    }

    [Serializable] public sealed class BookSnapshot
    {
        public int id, port, day;
        public double seen;
        public int[] buy, sell;
    }
    [Serializable] public sealed class BookEntry
    {
        public int snapshot, port, boat, home;
        public string group;
        public double seen;
    }

    internal static class TradeBook
    {
        private static SaveState indexed;
        private static readonly Dictionary<int, BookSnapshot> index = new Dictionary<int, BookSnapshot>();
        private static IslandMarket swapped;
        private static PriceReport[] native, view;

        private static Dictionary<int, BookSnapshot> Snapshots
        {
            get
            {
                var state = World.State;
                if (!ReferenceEquals(indexed, state))
                {
                    index.Clear();
                    if (state.bookSnapshots == null) state.bookSnapshots = new List<BookSnapshot>();
                    foreach (var s in state.bookSnapshots) index[s.id] = s;
                    indexed = state;
                }
                return index;
            }
        }
        internal static BookSnapshot Get(int id) => Snapshots.TryGetValue(id, out var s) ? s : null;
        internal static BookSnapshot Add(int port, int day, double seen, int[] buy, int[] sell) => AddShared(port, day, seen, (int[])buy.Clone(), (int[])sell.Clone());
        internal static BookSnapshot AddShared(int port, int day, double seen, int[] buy, int[] sell)
        {
            var map = Snapshots; var state = World.State;
            var s = new BookSnapshot { id = ++state.bookNextId, port = port, day = day, seen = seen, buy = buy, sell = sell };
            state.bookSnapshots.Add(s); map[s.id] = s; return s;
        }
        internal static PriceReport[] Native(IslandMarket m) => m && m == swapped ? native : m.knownPrices;

        internal static int Home(BoatState b)
        {
            var kind = FleetDefinitions.Kind(b.group);
            if (kind == null || kind.BookHome == BookHome.Home) return b.home;
            if (kind.BookHome == BookHome.None) return -1;
            if (kind.BookHome == BookHome.HomePort) return MarketEntry.Supply.TryGet(b.home, out var row) ? row.Region : -1;
            int i = FleetDefinitions.Place(b, World.State.fleet);
            return i < 0 ? -1 : i / kind.BookStep;
        }

        internal static string BookGroup(BoatState b)
        {
            if (!FleetDefinitions.Booked(b.group)) return b.group;
            var definition = FleetDefinitions.Current.FirstOrDefault(d => d.Matches(b));
            if (definition == null || definition.Ffl) return b.group;
            int i = World.State.fleet.Where(definition.Matches).OrderBy(x => x.id).ToList().FindIndex(x => x.id == b.id);
            return Rules.BookGroup(definition, i);
        }
        private static SaveState reclassed;
        internal static void Reclass()
        {
            var state = World.State; if (ReferenceEquals(reclassed, state) || state?.markets == null) return;
            reclassed = state;
            var boats = state.fleet.Where(x => x != null).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First());
            foreach (var data in state.markets)
                foreach (var list in new[] { data.book, data.bookIncoming })
                    if (list != null) foreach (var e in list) if (boats.TryGetValue(e.boat, out var b)) e.group = BookGroup(b);
        }
        internal static void Depart(BoatState b, ReportState own, double hour)
        {
            b.book = new List<int>();
            var data = World.MarketData(b.origin);
            if (data.book != null)
                foreach (int port in b.network)
                {
                    if (port == b.origin) continue;
                    BookEntry known = null;
                    foreach (var e in data.book) if (e.port == port && (known == null || e.seen > known.seen)) known = e;
                    if (known != null) Keep(b.book, Get(known.snapshot));
                }
            if (own != null && own.approved && own.buy != null && own.sell != null) Keep(b.book, AddShared(b.origin, own.day, hour, own.buy, own.sell));
        }
        internal static void Arrive(BoatState b, int port)
        {
            if (b.book == null || b.book.Count == 0) return;
            var data = World.MarketData(port);
            if (data.book == null) data.book = new List<BookEntry>();
            if (data.bookIncoming == null) data.bookIncoming = new List<BookEntry>();
            var target = Startup.Running ? data.book : data.bookIncoming;
            int home = Home(b);
            foreach (int id in b.book)
            {
                var s = Get(id); if (s == null || s.port == port) continue;
                File(target, new BookEntry { snapshot = id, port = s.port, seen = s.seen, group = BookGroup(b), home = home, boat = b.id });
            }
        }
        internal static void File(List<BookEntry> book, BookEntry e)
        {
            foreach (var o in book) if (o.port == e.port && o.seen >= e.seen && Rules.BookCovers(o.group, o.home, e.group, e.home)) return;
            book.RemoveAll(o => o.port == e.port && e.seen >= o.seen && Rules.BookCovers(e.group, e.home, o.group, o.home));
            book.Add(e);
        }
        internal static void Keep(List<int> list, BookSnapshot s)
        {
            if (s == null) return;
            int i = list.FindIndex(id => Get(id)?.port == s.port);
            if (i < 0) list.Add(s.id);
            else { var old = Get(list[i]); if (old == null || old.seen <= s.seen) list[i] = s.id; }
        }
        internal static void Told(BoatState b, ReportState own)
        {
            var state = World.State; if (state == null) return;
            if (state.playerBook == null) state.playerBook = new List<int>();
            if (b.reports != null) foreach (var r in b.reports) Told(state.playerBook, r);
            Told(state.playerBook, own);
        }
        private static void Told(List<int> book, ReportState r)
        {
            if (r == null || !r.approved || r.buy == null || r.sell == null) return;
            double seen = r.day * 24.0; int i = 0;
            while (i < book.Count && Get(book[i])?.port != r.port) i++;
            var old = i < book.Count ? Get(book[i]) : null;
            if (old != null && (old.seen > seen || ReferenceEquals(old.buy, r.buy) && ReferenceEquals(old.sell, r.sell))) return;
            var s = AddShared(r.port, r.day, seen, r.buy, r.sell);
            if (i < book.Count) book[i] = s.id; else book.Add(s.id);
        }

        internal static void AdvanceDay(int day)
        {
            if (!World.Ready || Startup.BlocksGameplay) return;
            var state = World.State;
            if (day < state.reportDay) { state.reportDay = day; return; }
            if (day == state.reportDay) return;
            state.reportDay = day;
            Reclass();
            PublishPending();
            PublishBook();
            Release();
            Collect();
            foreach (var step in Lifecycle.ReportDay) step(day);
        }
        internal static void PublishPending()
        {
            foreach (var data in World.State.markets)
            {
                if (data.incoming == null || data.incoming.Count == 0) continue;
                var m = World.Market(data.port);
                if (m && Content.Claims(m.GetPort()))
                {
                    foreach (var r in data.incoming) if (r.port != data.port) Fleet.Publish(m, data, r);
                    MarketEntry.Economy.Refresh(m);
                }
                data.incoming.Clear();
            }
        }
        internal static void PublishBook()
        {
            foreach (var data in World.State.markets)
            {
                if (data.bookIncoming == null || data.bookIncoming.Count == 0) continue;
                if (data.book == null) data.book = new List<BookEntry>();
                foreach (var e in data.bookIncoming) File(data.book, e);
                data.bookIncoming.Clear();
            }
        }
        internal static int[] Reps() { var reps = new int[Content.PortRegions]; for (int r = 0; r < reps.Length; r++) reps[r] = MarketEntry.Reputations.Level(r); return reps; }
        private static int[] levels;
        internal static void Watch()
        {
            if (!World.Ready || Startup.BlocksGameplay) { if (levels != null) levels = null; return; }
            int accounts = Content.RegionCount;
            bool check = GameState.playing && !World.Loading && !GameState.currentlyLoading, rose = false;
            if (levels == null || levels.Length != accounts) { levels = new int[accounts]; check = false; }
            for (int a = 0; a < accounts; a++) { int level = MarketEntry.Reputations.Level(a); if (check && level > levels[a]) rose = true; levels[a] = level; }
#pragma warning disable SW058
            if (rose) { Release(); Plugin.Log?.LogInfo("Reputation level up (" + string.Join(", ", levels.Select(x => x.ToString()).ToArray()) + "): trade-book reports released at once."); }
#pragma warning restore SW058
        }
        internal static void Release()
        {
            var reps = Reps();
            foreach (var data in World.State.markets)
            {
                if (data.book == null || data.book.Count == 0) continue;
                var market = World.Market(data.port); var port = market ? market.GetPort() : null;
                if (!port || !Rules.BookReleases(MarketEntry.Reputations.PortLevel(port))) continue;
                if (data.released == null) data.released = new List<int>();
                foreach (var e in data.book) if (Rules.BookUnlocked(e.group, e.home, reps)) Keep(data.released, Get(e.snapshot));
            }
        }
        internal static void Collect()
        {
            var state = World.State; var map = Snapshots; var used = new HashSet<int>();
            foreach (var m in state.markets)
            {
                m.book?.RemoveAll(e => !map.ContainsKey(e.snapshot)); m.bookIncoming?.RemoveAll(e => !map.ContainsKey(e.snapshot));
                m.released?.RemoveAll(id => !map.ContainsKey(id));
                if (m.book != null) foreach (var e in m.book) used.Add(e.snapshot);
                if (m.bookIncoming != null) foreach (var e in m.bookIncoming) used.Add(e.snapshot);
                if (m.released != null) foreach (int id in m.released) used.Add(id);
            }
            foreach (var b in state.fleet) { b.book?.RemoveAll(id => !map.ContainsKey(id)); if (b.book != null) foreach (int id in b.book) used.Add(id); }
            state.playerBook?.RemoveAll(id => !map.ContainsKey(id));
            if (state.playerBook != null) foreach (int id in state.playerBook) used.Add(id);
            if (state.bookSnapshots.RemoveAll(s => !used.Contains(s.id)) > 0) indexed = null;
        }

        internal static void See(IslandMarket market)
        {
            var known = Native(market); int self = market.GetPortIndex();
            var own = known != null && self < known.Length ? known[self] : null;
            if (own == null || !own.approved || own.buyPrices == null || own.sellPrices == null) return;
            if (World.State.playerBook == null) World.State.playerBook = new List<int>();
            Keep(World.State.playerBook, Add(self, own.day, World.CalendarHour, own.buyPrices, own.sellPrices));
        }
        private static int Length(PriceReport[] known) => Math.Max(known?.Length ?? 0, Math.Max(100, Port.ports?.Length ?? 0));
        private static PriceReport Copy(BookSnapshot s) => new PriceReport { day = s.day, approved = true, buyPrices = (int[])s.buy.Clone(), sellPrices = (int[])s.sell.Clone() };
        internal static PriceReport[] PlayerArray(int length)
        {
            var result = new PriceReport[length];
            if (World.State.playerBook != null)
                foreach (int id in World.State.playerBook) { var s = Get(id); if (s != null && s.port >= 0 && s.port < length) result[s.port] = Copy(s); }
            return result;
        }
        internal static PriceReport[] View(IslandMarket market, PriceReport[] known)
        {
            var result = PlayerArray(Length(known));
            int self = market.GetPortIndex(); result[self] = known[self];
            return result;
        }

        internal static void Open(EconomyUI ui)
        {
            Close(); if (!ui || !ui.uiActive || !World.Ready || Startup.BlocksGameplay) return;
            var market = Fields.Get<IslandMarket>(ui, "currentIsland"); if (!market || market.knownPrices == null || !MarketEntry.Supply.Contains(market.GetPortIndex())) return;
            if (World.State.playerBook == null) World.State.playerBook = new List<int>();
            var data = World.MarketData(market.GetPortIndex());
            if (data.released != null && Rules.BookReleases(MarketEntry.Reputations.PortLevel(market.GetPort())))
                foreach (int id in data.released) Keep(World.State.playerBook, Get(id));
            See(market);
            native = market.knownPrices; swapped = market;
            market.knownPrices = view = View(market, native);
            GameState.playerKnownPrices = PlayerArray(native.Length);
            ui.RefreshPage();
        }
        internal static void Close()
        {
            var market = swapped;
            if (market) { if (market.knownPrices != native) market.knownPrices = native; if (World.Ready) See(market); }
            swapped = null; native = view = null;
        }
        internal static bool HideView()
        {
            if (!swapped || view == null || swapped.knownPrices != view) return false;
            swapped.knownPrices = native; return true;
        }
        internal static void ShowView() { if (swapped && view != null && swapped.knownPrices == native) swapped.knownPrices = view; }
        internal static void Closed() { if (World.Ready && !Startup.BlocksGameplay && World.State.playerBook != null && World.State.playerBook.Count > 0) GameState.playerKnownPrices = PlayerArray(Length(GameState.playerKnownPrices)); }
        internal static void Loaded() { Close(); indexed = null; levels = null; Closed(); }
        internal static void Reset() { Close(); indexed = null; levels = null; index.Clear(); }
    }
    internal static class TradeBookOpenPatch
    { internal static void Postfix(EconomyUI __instance) => TradeBook.Open(__instance); }
    internal static class TradeBookClosePatch
    {
        internal static void Prefix() => TradeBook.Close();
        internal static void Postfix() => TradeBook.Closed();
    }
    internal static class TradeBookSavePatch
    {
        internal static void Prefix(out bool __state) => __state = TradeBook.HideView();
        internal static void Finalizer(bool __state) { if (__state) TradeBook.ShowView(); }
    }
    internal static class GoodPageLines
    {
        internal const string PriceLine = "Port price update at midnight everyday";
        internal const float CategoryY = .790f, CategorySize = .55f, PriceX = -.25f, PriceY = .79f, PriceSize = .65f;
        private static TextMesh category, price;
        private static TextMesh Copy(TextMesh source, string label, float x, float y, float size)
        {
            var o = Object.Instantiate(source.gameObject, source.transform.parent, false); o.name = label;
            o.transform.localPosition = new Vector3(x, y, source.transform.localPosition.z); o.transform.localScale = source.transform.localScale * size;
            return o.GetComponent<TextMesh>();
        }
        internal static void Show(EconomyUI ui, int good)
        {
            var name = Fields.Get<TextMesh>(ui, "textGoodName"); var ports = Fields.Get<TextMesh>(ui, "textIslandNames"); if (!name) return;
            if (!category) category = Copy(name, "economy good category", name.transform.localPosition.x, CategoryY, CategorySize);
            if (!price && ports)
            {
                price = Copy(ports, "economy price update", PriceX, PriceY, PriceSize);
                price.anchor = TextAnchor.MiddleCenter; price.alignment = TextAlignment.Center; price.text = PriceLine;
            }
            category.text = Rules.CategoryName(Rules.Category(good));
            Shift(ui, name.transform.parent);
        }
        private static Transform blockPage; private static Transform[] block; private static float[] blockY; private static float row; private static int shifted;
        private static void Shift(EconomyUI ui, Transform page)
        {
            if (blockPage != page) { blockPage = page; block = null; shifted = 0; }
            var tabs = Fields.Get<int[][]>(ui, "bookmarkIslands"); int tab = Fields.Get<int>(ui, "currentBookmark");
            int want = Rules.BookShiftRows(tabs != null && (uint)tab < (uint)tabs.Length && tabs[tab] != null ? tabs[tab].Length : 0);
            if (want == shifted) return;
            if (block == null)
            {
                var bar = Fields.Get<Transform>(ui, "islandHighlightBar"); var barParent = bar ? bar.parent : null;
                if (!page || !barParent || barParent.parent != page) return;
                float from = barParent.localPosition.y - .001f; row = .85f * barParent.localScale.y;
                var list = new List<Transform>(); foreach (Transform child in page) if (child.localPosition.y >= from) list.Add(child);
                block = list.ToArray(); blockY = block.Select(t => t.localPosition.y).ToArray();
            }
            for (int i = 0; i < block.Length; i++) if (block[i]) { var p = block[i].localPosition; p.y = blockY[i] + want * row; block[i].localPosition = p; }
            shifted = want;
        }
    }
    [HarmonyPatch(typeof(EconomyUI), "ShowGoodPage")] internal static class GoodPageLinesPatch
    { static void Postfix(EconomyUI __instance, int goodIndex) { try { GoodPageLines.Show(__instance, goodIndex); } catch (Exception e) { Plugin.Log?.LogWarning("Trade book: the good page's lines not drawn: " + e.Message); } } }
    [HarmonyPatch(typeof(EconomyUI), "ShowGoodPage")] internal static class TradeBookAgePatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList(); var day = AccessTools.Field(typeof(PriceReport), nameof(PriceReport.day)); int count = 0;
            for (int i = 0; i + 2 < code.Count; i++)
                if (code[i].LoadsField(day) && code[i + 1].opcode == System.Reflection.Emit.OpCodes.Ldc_I4_0 &&
                    (code[i + 2].opcode == System.Reflection.Emit.OpCodes.Bgt_S || code[i + 2].opcode == System.Reflection.Emit.OpCodes.Bgt))
                { code[i + 1].opcode = System.Reflection.Emit.OpCodes.Ldc_I4; code[i + 1].operand = int.MinValue; count++; }
            if (count != 1) throw new InvalidOperationException("Trade book age hook does not match this game version");
            return code;
        }
    }

    internal sealed class LandChart
    {
        internal const double Cell = 10;
        internal readonly int Index, I0, J0, W, H, Count;
        internal readonly double RootX, RootZ;
        private readonly int words;
        private readonly ulong[] bits;
        internal LandChart(int index, double rootX, double rootZ, int i0, int j0, IList<int[]> runs)
        {
            Index = index; RootX = rootX; RootZ = rootZ; I0 = i0; J0 = j0;
            foreach (var r in runs) { W = Math.Max(W, r[1] + r[2]); H = Math.Max(H, r[0] + 1); }
            words = (W + 63) >> 6; bits = new ulong[Math.Max(1, words * H)];
            foreach (var r in runs) for (int c = r[1]; c < r[1] + r[2]; c++) { bits[r[0] * words + (c >> 6)] |= 1UL << (c & 63); Count++; }
        }
        internal double MinX => I0 * Cell;
        internal double MinZ => J0 * Cell;
        internal double MaxX => (I0 + W) * Cell;
        internal double MaxZ => (J0 + H) * Cell;
        internal bool Has(int i, int j)
        {
            i -= I0; j -= J0;
            return i >= 0 && j >= 0 && i < W && j < H && (bits[j * words + (i >> 6)] >> (i & 63) & 1UL) != 0;
        }
        private bool RowAny(int j, int a, int b)
        {
            j -= J0; if (j < 0 || j >= H) return false;
            a = Math.Max(a - I0, 0); b = Math.Min(b - I0, W - 1); if (a > b) return false;
            int row = j * words, wa = a >> 6, wb = b >> 6;
            for (int w = wa; w <= wb; w++)
            {
                ulong m = ulong.MaxValue;
                if (w == wa) m &= ulong.MaxValue << (a & 63);
                if (w == wb && (b & 63) != 63) m &= (1UL << ((b & 63) + 1)) - 1;
                if ((bits[row + w] & m) != 0) return true;
            }
            return false;
        }
        internal bool Near(double x, double z, double d)
        {
            if (x < MinX - d || x > MaxX + d || z < MinZ - d || z > MaxZ + d) return false;
            int j0 = (int)Math.Floor((z - d) / Cell), j1 = (int)Math.Floor((z + d) / Cell);
            for (int j = j0; j <= j1; j++)
            {
                double lo = j * Cell, dz = z < lo ? lo - z : z > lo + Cell ? z - lo - Cell : 0;
                if (dz >= d) continue;
                double w = Math.Sqrt(d * d - dz * dz);
                if (RowAny(j, (int)Math.Floor((x - w) / Cell), (int)Math.Ceiling((x + w) / Cell) - 1)) return true;
            }
            return false;
        }
        internal void Each(Action<int, int> cell)
        {
            for (int j = 0; j < H; j++)
                for (int w = 0; w < words; w++)
                {
                    ulong v = bits[j * words + w];
                    for (int b = 0; v != 0; b++, v >>= 1) if ((v & 1UL) != 0) cell(I0 + (w << 6) + b, J0 + j);
                }
        }
    }

    internal static class IslandCharts
    {
        private static readonly object gate = new object();
        private static Dictionary<int, LandChart> islands;
        private static List<LandChart> fixedLand;
        private static Dictionary<int, int> portIsland;
        internal static Dictionary<int, LandChart> Islands { get { Load(); return islands; } }
        internal static List<LandChart> Fixed { get { Load(); return fixedLand; } }
        internal static Dictionary<int, int> PortIsland { get { Load(); return portIsland; } }
        internal static void Load()
        {
            lock (gate)
            {
                if (islands != null) return;
                Content.Load();
                var isl = new Dictionary<int, LandChart>(); var fx = new List<LandChart>(); var ports = new Dictionary<int, int>();
                foreach (string name in new[] { "islands.bin" }.Concat(Content.Packs.Select(p => "packs." + p.Name + ".islands.bin")))
                {
                    var s = typeof(IslandCharts).Assembly.GetManifestResourceStream("EconomyOverhaul.Data." + name);
                    if (s == null) continue;
                    using (s) using (var r = new System.IO.BinaryReader(s)) Parse(r, name, isl, fx, ports);
                }
                fixedLand = fx; portIsland = ports; islands = isl;
            }
        }
        private static void Parse(System.IO.BinaryReader r, string name, Dictionary<int, LandChart> isl, List<LandChart> fx, Dictionary<int, int> ports)
        {
            var magic = r.ReadBytes(4);
            if (magic.Length != 4 || magic[0] != 'E' || magic[1] != 'O' || magic[2] != 'I' || magic[3] != '1') throw new InvalidOperationException(name + ": not an island chart file");
            int n = r.ReadInt32();
            for (int k = 0; k < n; k++) { var c = Read(r); isl[c.Index] = c; }
            n = r.ReadInt32();
            for (int k = 0; k < n; k++) fx.Add(Read(r));
            n = r.ReadInt32();
            for (int k = 0; k < n; k++) { int port = r.ReadInt32(), island = r.ReadInt32(); ports[port] = island; }
        }
        private static LandChart Read(System.IO.BinaryReader r)
        {
            int index = r.ReadInt32(); float rx = r.ReadSingle(), rz = r.ReadSingle(); int i0 = r.ReadInt32(), j0 = r.ReadInt32(), runs = r.ReadInt32();
            var list = new List<int[]>(runs);
            for (int k = 0; k < runs; k++) { int row = r.ReadInt16(), col = r.ReadInt16(), count = r.ReadInt16(); list.Add(new[] { row, col, count }); }
            return new LandChart(index, rx, rz, i0, j0, list);
        }
    }

    internal static class ScrambleGroups
    {
        private static readonly string[] Order = { "A", "E", "M", "OM", "H", "C", "F" };
        internal static int Of(int port)
        {
            string g = VisibleTraderEntry.LaneMap.GroupOf(port); if (g == null) return -1;
            int i = Array.IndexOf(Order, g);
            return i >= 0 ? i : Order.Length + Array.IndexOf(VisibleTraderEntry.LaneMap.Groups.Where(n => Array.IndexOf(Order, n) < 0).ToArray(), g);
        }
        internal static HashSet<int> LagoonIslands() =>
            new HashSet<int>(IslandCharts.Islands.Values.Where(c => VisibleTraderEntry.LaneMap.InLagoon(new Vector2((float)c.RootX, (float)c.RootZ))).Select(c => c.Index));
    }

    internal static class LocalGroups
    {
        private static Dictionary<int, int> islands;
        private static bool laneGroups, scrambled;
        private static int frame = -1;
        internal static int For(BoatState b, out int[] ports)
        {
            ports = null;
            if (b?.network == null || !ScrambledSeasCompatibility.Present) return -1;
            FleetDefinition d = null;
            foreach (var x in FleetDefinitions.Current) if (x.Matches(b)) { d = x; break; }
            if (d == null || !Rules.KeepsToGroup(d.Scope, d.Kind) || !Scrambled()) return -1;
            if (!Rules.Ungrouped(d.Own, Of)) return Rules.LocalGroup(b.network, Of);
            var wide = d.Network(true);
            int g = Rules.NearestGroup(d.Own, wide, Of, Fleet.FlatDistance);
            if (g >= 0) ports = Rules.TripPorts(b.network, wide, g, Of);
            return g;
        }
        private static bool Scrambled()
        {
            if (Time.frameCount != frame) { frame = Time.frameCount; scrambled = ScrambledSeasCompatibility.Scrambled; }
            return scrambled;
        }
        internal static int Of(int port)
        {
            if (!IslandCharts.PortIsland.TryGetValue(port, out int island)) return -1;
            if (islands == null && !laneGroups)
            {
                var read = ScrambledSeasCompatibility.IslandGroups();
                if (read != null && read.Count == 0) return -1;
                islands = read; laneGroups = read == null;
                if (laneGroups) Plugin.Log?.LogWarning("Scrambled Seas: its island groups can't be read, so a local trader keeps to its lane map group.");
                else Plugin.Log?.LogInfo("Scrambled Seas: a local trader keeps to its own island group (" + islands.Count + " islands in " + islands.Values.Distinct().Count() + " groups, read from Scrambled Seas).");
            }
            if (islands != null) return islands.TryGetValue(island, out int g) ? g : -1;
            return ScrambleGroups.Of(port);
        }
    }

    internal sealed class ScrambledInput
    {
        internal readonly Dictionary<int, Vector2> Offsets = new Dictionary<int, Vector2>();
        internal readonly List<Vector3> Circles = new List<Vector3>();
        internal readonly List<string> Notes = new List<string>();
        internal readonly int[] Lagoon = Content.PortsWith("lagoon");
        internal string Key;
        internal Vector2 Plane;
        private static readonly Dictionary<int, float> radiusOf = new Dictionary<int, float>();
        internal const float CircleRadius = 2000f;
        internal const int PlaneIndex = -1;
        internal const string PlanePath = "_shifting world/island 26 lagoon parent terrain (-1)";
        internal const double PlaneX = 26766.6015625, PlaneZ = -71111.3984375;
        internal static ScrambledInput Read()
        {
            var fom = FloatingOriginManager.instance; var input = new ScrambledInput(); var key = new StringBuilder();
            var charts = IslandCharts.Islands;
            for (int i = 0; Refs.islands != null && i < Refs.islands.Length; i++)
            {
                var t = Refs.islands[i]; if (!t) continue;
                var real = fom.ShiftingPosToRealPos(t.position);
                if (charts.TryGetValue(i, out var c))
                {
                    var o = new Vector2((float)(real.x - c.RootX), (float)(real.z - c.RootZ)); input.Offsets[i] = o;
                    key.Append(i).Append(':').Append(Mathf.RoundToInt(o.x)).Append(',').Append(Mathf.RoundToInt(o.y)).Append(';');
                }
                else
                {
                    if (!radiusOf.TryGetValue(i, out float radius)) radiusOf[i] = radius = UnchartedRadius(t);
                    input.Circles.Add(new Vector3(real.x, real.z, radius));
                    key.Append(i).Append("c:").Append(Mathf.RoundToInt(real.x)).Append(',').Append(Mathf.RoundToInt(real.z)).Append(';');
                    input.Notes.Add("Scrambled lanes: island " + i + " (" + t.name + ") has no chart: kept clear as a circle of " + radius.ToString("F0") + " m round its root.");
                }
            }
            var plane = GameObject.Find(PlanePath);
            if (plane)
            {
                var real = fom.ShiftingPosToRealPos(plane.transform.position);
                input.Plane = new Vector2((float)(real.x - PlaneX), (float)(real.z - PlaneZ));
                key.Append("p:").Append(Mathf.RoundToInt(input.Plane.x)).Append(',').Append(Mathf.RoundToInt(input.Plane.y)).Append(';');
                if (input.Plane.sqrMagnitude > 1) input.Notes.Add("Scrambled lanes: the lagoon's terrain plane is moved by (" + input.Plane.x.ToString("F0") + ", " + input.Plane.y.ToString("F0") + ") m: its land kept clear where it lies.");
            }
            else input.Notes.Add("Scrambled lanes: the lagoon's terrain plane was not found: its land kept clear at the vanilla lagoon.");
            input.Key = key.ToString();
            return input;
        }
        private static float UnchartedRadius(Transform t)
        {
            try
            {
                var colliders = new List<Collider>(t.GetComponentsInChildren<Collider>(true));
                var hz = t.GetComponent<IslandHorizon>();
                if (hz && hz.islandIndex > 0 && hz.islandIndex < SceneManager.sceneCountInBuildSettings)
                {
                    var scene = SceneManager.GetSceneByBuildIndex(hz.islandIndex);
                    if (scene.isLoaded) foreach (var g in scene.GetRootGameObjects()) colliders.AddRange(g.GetComponentsInChildren<Collider>(true));
                }
                float most = 0; var root = t.position;
                foreach (var c in colliders)
                {
                    if (!c || c.isTrigger) continue;
                    var b = c.bounds;
                    foreach (float x in new[] { b.min.x, b.max.x }) foreach (float z in new[] { b.min.z, b.max.z }) most = Mathf.Max(most, new Vector2(x - root.x, z - root.z).magnitude);
                }
                return most > 50 && most < 20000 ? most : CircleRadius;
            }
            catch { return CircleRadius; }
        }
    }

    internal sealed class ScrambledMap
    {
        internal string Key;
        internal int Generation;
        internal readonly Dictionary<int, TraderHarbour> Harbours = new Dictionary<int, TraderHarbour>();
        internal readonly Dictionary<int, int> GroupOf = new Dictionary<int, int>();
        internal readonly Dictionary<int, Vector2> Offsets = new Dictionary<int, Vector2>();
        internal Vector2 Plane;
        internal readonly List<Vector2> LagoonPorts = new List<Vector2>();
        internal readonly Dictionary<long, Vector2> Exits = new Dictionary<long, Vector2>();
        internal readonly Dictionary<long, List<Vector2>> InGroup = new Dictionary<long, List<Vector2>>();
        internal readonly Dictionary<long, List<Vector2>> PortExit = new Dictionary<long, List<Vector2>>();
        internal readonly Dictionary<long, List<Vector2>> Lanes = new Dictionary<long, List<Vector2>>();
        internal readonly HashSet<int> Shut = new HashSet<int>();
        internal readonly List<string> Log = new List<string>();
        internal double Ms, HarbourMs, GridMs, SearchMs;
        internal int Searches, Straight, Detoured, NoWay, BerthsClosed, AnchoragesClosed, DirectDropped, HarbourWays, Blocked;
        internal float LongestWay;
        internal const float LagoonReach = 800f, SeaHalf = 60f, LagoonHalf = 20f;
        private readonly Dictionary<long, LanePath> trips = new Dictionary<long, LanePath>();
        internal TraderHarbour HarbourOf(int port) => Harbours.TryGetValue(port, out var h) ? h : null;
        internal int Choices(int from, int to) => Trip(from, to) != null ? 1 : 0;
        internal float HalfWidth(Vector2 p)
        {
            foreach (var q in LagoonPorts) if ((q - p).sqrMagnitude < LagoonReach * LagoonReach) return LagoonHalf;
            return SeaHalf;
        }
        private static List<Vector2> Way(Dictionary<long, List<Vector2>> ways, long a, long b, long scale)
        {
            if (a < b) return ways.TryGetValue(a * scale + b, out var w) ? w : null;
            if (!ways.TryGetValue(b * scale + a, out var back) || back == null) return null;
            var r = new List<Vector2>(back); r.Reverse(); return r;
        }
        internal LanePath Trip(int from, int to)
        {
            if (from == to) return null;
            long key = (long)from * 1000 + to;
            if (trips.TryGetValue(key, out var cached)) return cached;
            LanePath path = null;
            if (Harbours.ContainsKey(from) && Harbours.ContainsKey(to) && GroupOf.TryGetValue(from, out int ga) && GroupOf.TryGetValue(to, out int gb))
            {
                List<Vector2> pts = null;
                if (ga == gb) pts = Way(InGroup, from, to, 1000);
                else
                {
                    PortExit.TryGetValue((long)from * 100 + gb, out var a); PortExit.TryGetValue((long)to * 100 + ga, out var b);
                    var lane = Way(Lanes, ga, gb, 100);
                    if (a != null && b != null && lane != null) { pts = new List<Vector2>(a); pts.AddRange(lane); for (int i = b.Count - 1; i >= 0; i--) pts.Add(b[i]); }
                }
                if (pts != null && pts.Count >= 2) path = new LanePath(pts);
            }
            trips[key] = path;
            return path;
        }
    }

    internal sealed class ScrambleBuilder
    {
        private sealed class Placed
        {
            internal LandChart Chart; internal double Ox, Oz, Cx, Cz, R; internal int Island; internal bool Lagoon;
            internal double X0, Z0, X1, Z1;
            internal bool Near(double x, double z, double d)
            {
                if (x < X0 - d || x > X1 + d || z < Z0 - d || z > Z1 + d) return false;
                if (Chart != null) return Chart.Near(x - Ox, z - Oz, d);
                double dx = x - Cx, dz = z - Cz, r = R + d; return dx * dx + dz * dz < r * r;
            }
        }
        internal const double ClearSea = 120, ClearLagoon = 40, Close = 20, OwnPass = 12, NearLand = 40, Walk = 5;
        private readonly ScrambledInput input;
        private readonly IReadOnlyDictionary<int, TraderHarbour> vanilla;
        private readonly Func<bool> cancelled;
        private readonly List<Placed> lands = new List<Placed>();
        private readonly ScrambledMap map = new ScrambledMap();
        private RouteGrid grid;
        private ScrambleBuilder(ScrambledInput input, IReadOnlyDictionary<int, TraderHarbour> vanilla, Func<bool> cancelled)
        { this.input = input; this.vanilla = vanilla; this.cancelled = cancelled; }
        private void Check() { if (cancelled != null && cancelled()) throw new OperationCanceledException(); }

        internal static ScrambledMap Build(ScrambledInput input, IReadOnlyDictionary<int, TraderHarbour> vanilla, Func<bool> cancelled)
        {
            var b = new ScrambleBuilder(input, vanilla, cancelled);
            var all = Stopwatch.StartNew();
            b.Place();
            var t = Stopwatch.StartNew(); b.MakeHarbours(); b.map.HarbourMs = t.Elapsed.TotalMilliseconds;
            t = Stopwatch.StartNew(); b.grid = new RouteGrid(b.lands, b.map.LagoonPorts, b.Check); b.map.Blocked = b.grid.Blocked.Count; b.map.GridMs = t.Elapsed.TotalMilliseconds;
            t = Stopwatch.StartNew(); b.MakeLanes(); b.map.SearchMs = t.Elapsed.TotalMilliseconds;
            b.map.Ms = all.Elapsed.TotalMilliseconds; b.map.Key = input.Key;
            b.map.Log.AddRange(input.Notes);
            b.map.Log.Add("Scrambled lanes: made in " + b.map.Ms.ToString("F0") + " ms (harbours " + b.map.HarbourMs.ToString("F0") + ", land kept clear " + b.map.GridMs.ToString("F0") +
                " (" + b.map.Blocked + " cells of 50 m), routes " + b.map.SearchMs.ToString("F0") + "); ports drawn " + b.map.Harbours.Count + ", shut in " + b.map.Shut.Count +
                "; berths closed " + b.map.BerthsClosed + ", anchorages closed " + b.map.AnchoragesClosed + ", direct ways dropped " + b.map.DirectDropped + ", harbour ways " + b.map.HarbourWays +
                "; searches " + b.map.Searches + " (straight " + b.map.Straight + ", round land " + b.map.Detoured + ", no way " + b.map.NoWay + "), the longest " + (b.map.LongestWay / 1000).ToString("F0") + " km.");
            return b.map;
        }

        private void Place()
        {
            var lagoon = ScrambleGroups.LagoonIslands();
            foreach (var kv in input.Offsets)
            {
                if (!IslandCharts.Islands.TryGetValue(kv.Key, out var c)) continue;
                map.Offsets[kv.Key] = kv.Value;
                lands.Add(new Placed { Chart = c, Ox = kv.Value.x, Oz = kv.Value.y, Island = kv.Key, Lagoon = lagoon.Contains(kv.Key),
                    X0 = c.MinX + kv.Value.x, Z0 = c.MinZ + kv.Value.y, X1 = c.MaxX + kv.Value.x, Z1 = c.MaxZ + kv.Value.y });
            }
            map.Plane = input.Plane;
            foreach (var c in IslandCharts.Fixed)
            {
                var o = c.Index == ScrambledInput.PlaneIndex ? input.Plane : Vector2.zero;
                lands.Add(new Placed { Chart = c, Ox = o.x, Oz = o.y, Island = -1, Lagoon = true, X0 = c.MinX + o.x, Z0 = c.MinZ + o.y, X1 = c.MaxX + o.x, Z1 = c.MaxZ + o.y });
            }
            int n = 0;
            foreach (var c in input.Circles)
                lands.Add(new Placed { Cx = c.x, Cz = c.y, R = c.z, Island = -1000 - n++, X0 = c.x - c.z, Z0 = c.y - c.z, X1 = c.x + c.z, Z1 = c.y + c.z });
            foreach (int p in input.Lagoon)
                if (vanilla.TryGetValue(p, out var h) && IslandCharts.PortIsland.TryGetValue(p, out int i) && input.Offsets.TryGetValue(i, out var o)) map.LagoonPorts.Add(h.PortPoint + o);
        }
        private static bool Near(List<Placed> set, double x, double z, double d, int skip)
        {
            for (int k = 0; k < set.Count; k++) { var p = set[k]; if (p.Island != skip && p.Near(x, z, d)) return true; }
            return false;
        }
        private static bool NearOwn(List<Placed> set, double x, double z, double d, int own)
        {
            for (int k = 0; k < set.Count; k++) { var p = set[k]; if (p.Island == own && p.Near(x, z, d)) return true; }
            return false;
        }

        private sealed class Harbour
        {
            internal int Port, Island; internal Vector2 O; internal double Clear; internal List<Placed> Lands;
        }
        private void MakeHarbours()
        {
            var moves = new List<float>();
            foreach (var v in vanilla.Values.OrderBy(h => h.Port))
            {
                Check();
                if (!IslandCharts.PortIsland.TryGetValue(v.Port, out int island) || !input.Offsets.TryGetValue(island, out var o)) continue;
                int group = ScrambleGroups.Of(v.Port); if (group < 0) continue;
                var h = MakeHarbour(v, island, o, moves);
                if (h != null) { map.Harbours[v.Port] = h; map.GroupOf[v.Port] = group; }
            }
            if (moves.Count > 0)
            {
                moves.Sort();
                map.Log.Add("Scrambled lanes: arrival points made again " + moves.Count + ", from the vanilla one moved with its island: median " + moves[moves.Count / 2].ToString("F0") + " m, at most " + moves[moves.Count - 1].ToString("F0") + " m.");
            }
        }
        private static IEnumerable<Vector2> PointsOf(TraderHarbour v)
        {
            yield return v.Approach; yield return v.PortPoint; yield return v.Anchorage;
            foreach (var b in v.Berths)
            {
                yield return b.Centre;
                foreach (var p in b.Leg.Points) yield return p;
                if (b.Second != null) foreach (var p in b.Second.Points) yield return p;
                if (b.Direct != null) foreach (var p in b.Direct.Points) yield return p;
            }
            if (v.AnchorLeg != null) foreach (var p in v.AnchorLeg.Points) yield return p;
            if (v.AnchorSecond != null) foreach (var p in v.AnchorSecond.Points) yield return p;
        }
        private TraderHarbour MakeHarbour(TraderHarbour v, int island, Vector2 o, List<float> moves)
        {
            var hb = new Harbour { Port = v.Port, Island = island, O = o, Clear = Array.IndexOf(input.Lagoon, v.Port) >= 0 ? ClearLagoon : ClearSea };
            double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
            foreach (var p in PointsOf(v)) { x0 = Math.Min(x0, p.x + o.x); z0 = Math.Min(z0, p.y + o.y); x1 = Math.Max(x1, p.x + o.x); z1 = Math.Max(z1, p.y + o.y); }
            const double reach = 2000;
            hb.Lands = lands.Where(l => l.X1 >= x0 - reach && l.X0 <= x1 + reach && l.Z1 >= z0 - reach && l.Z0 <= z1 + reach).ToList();
            var h = new TraderHarbour { Port = v.Port, PortPoint = v.PortPoint + o, Anchorage = v.Anchorage + o, AnchorRadius = v.AnchorRadius };
            var berths = v.Berths.OrderBy(b => b.Number).ToList();
            LanePath first = berths.Count > 0 ? berths[0].Leg.Moved(o) : v.AnchorLeg?.Moved(o).Reversed();
            if (first == null) return null;
            float cut = Cut(hb, first);
            Vector2 arrival; List<Vector2> firstWay = null;
            if (cut >= 0) arrival = first.At(cut);
            else
            {
                firstWay = HarbourWay(hb, first.End, null);
                if (firstWay == null) { map.Log.Add("Scrambled lanes: port " + v.Port + ": no clear water reached from its harbour: not drawn."); return null; }
                arrival = firstWay[firstWay.Count - 1]; map.HarbourWays++;
            }
            h.Approach = arrival; moves.Add(Vector2.Distance(arrival, v.Approach + o));
            var closed = new List<int>();
            foreach (var b in berths)
            {
                Check();
                var leg = b.Leg.Moved(o);
                var kept = Kept(hb, leg, out float c);
                var joined = c >= 0 || b != berths[0] || firstWay == null ? Join(hb, leg, c, arrival) : leg.Part(0, leg.Length, firstWay);
                LanePath second = null, keptSecond = null;
                if (b.Second != null)
                {
                    var s = b.Second.Moved(o); keptSecond = Kept(hb, s, out float cs);
                    second = Join(hb, s, cs, arrival);
                }
                if (joined == null || OthersNear(hb, Outline(b.Centre + o, b.Heading, b.Length, b.Beam)) || OthersNear(hb, Samples(kept)) || keptSecond != null && OthersNear(hb, Samples(keptSecond)))
                { closed.Add(b.Number); map.BerthsClosed++; continue; }
                var nb = new TraderBerth { Port = b.Port, Number = b.Number, Class = b.Class, Side = b.Side, Centre = b.Centre + o, Heading = b.Heading, Length = b.Length, Beam = b.Beam, WayOut = b.WayOut, Leg = joined, Second = second, FleetOnly = b.FleetOnly, Takes = b.Takes, Slides = b.Slides };
                if (b.Direct != null)
                {
                    var d = b.Direct.Moved(o);
                    if (OthersNear(hb, Samples(d))) map.DirectDropped++; else nb.Direct = d;
                }
                VisibleTraderEntry.LaneMap.SetStraights(nb);
                h.Berths.Add(nb);
            }
            bool anchorOpen = false;
            if (v.AnchorLeg != null)
            {
                var leg = v.AnchorLeg.Moved(o).Reversed(); var kept = Kept(hb, leg, out float c); var joined = Join(hb, leg, c, arrival);
                LanePath keptSecond = null, second = null;
                if (v.AnchorSecond != null) { var s = v.AnchorSecond.Moved(o).Reversed(); keptSecond = Kept(hb, s, out float cs); second = Join(hb, s, cs, arrival); }
                if (joined == null || OthersNear(hb, h.Anchorage, v.AnchorRadius + Close) || OthersNear(hb, Samples(kept)) || keptSecond != null && OthersNear(hb, Samples(keptSecond))) map.AnchoragesClosed++;
                else { h.AnchorLeg = joined.Reversed(); h.AnchorSecond = second?.Reversed(); anchorOpen = true; }
            }
            if (closed.Count > 0 || !anchorOpen && v.AnchorLeg != null)
                map.Log.Add("Scrambled lanes: port " + v.Port + ": another island's land within 20 m: " + (closed.Count > 0 ? "berths " + string.Join(", ", closed.Select(n => n.ToString()).ToArray()) + " closed" : "no berth closed") +
                    (!anchorOpen && v.AnchorLeg != null ? ", the anchorage closed" : "") + ".");
            if (h.Berths.Count == 0 && !anchorOpen) { map.Log.Add("Scrambled lanes: port " + v.Port + ": no berth or anchorage left: not drawn."); return null; }
            return h;
        }
        private float Cut(Harbour hb, LanePath leg)
        {
            for (float s = 0; ; s += (float)Walk)
            {
                if (s > leg.Length) s = leg.Length;
                var p = leg.At(s);
                if (!Near(hb.Lands, p.x, p.y, hb.Clear, int.MinValue)) return s;
                if (s >= leg.Length) return -1;
            }
        }
        private LanePath Kept(Harbour hb, LanePath leg, out float cut)
        {
            cut = Cut(hb, leg);
            return cut >= 0 ? leg.Part(0, cut, null) : leg;
        }
        private LanePath Join(Harbour hb, LanePath leg, float cut, Vector2 arrival)
        {
            float at = cut >= 0 ? cut : leg.Length; var from = leg.At(at);
            if ((from - arrival).sqrMagnitude < 1f) return leg.Part(0, at, new[] { arrival });
            List<Vector2> more;
            if (Clear(hb, from, arrival)) more = new List<Vector2> { arrival };
            else { more = HarbourWay(hb, from, arrival); if (more == null) return null; map.HarbourWays++; }
            return leg.Part(0, at, more);
        }
        private bool Clear(Harbour hb, Vector2 a, Vector2 b)
        {
            float len = Vector2.Distance(a, b); int n = Mathf.Max(1, Mathf.CeilToInt(len / (float)Walk));
            for (int k = 0; k <= n; k++) { var p = Vector2.Lerp(a, b, (float)k / n); if (Near(hb.Lands, p.x, p.y, hb.Clear, int.MinValue)) return false; }
            return true;
        }
        private bool OthersNear(Harbour hb, IEnumerable<Vector2> pts)
        {
            foreach (var p in pts) if (Near(hb.Lands, p.x, p.y, Close, hb.Island)) return true;
            return false;
        }
        private bool OthersNear(Harbour hb, Vector2 p, double d) => Near(hb.Lands, p.x, p.y, d, hb.Island);
        private static IEnumerable<Vector2> Samples(LanePath leg)
        {
            for (float s = 0; s < leg.Length; s += 2.5f) yield return leg.At(s);
            yield return leg.End;
        }
        private static IEnumerable<Vector2> Outline(Vector2 c, float heading, float length, float beam)
        {
            float t = heading * Mathf.Deg2Rad; var f = new Vector2(Mathf.Sin(t), Mathf.Cos(t)); var r = new Vector2(Mathf.Cos(t), -Mathf.Sin(t));
            var corners = new[] { c + f * length / 2 + r * beam / 2, c + f * length / 2 - r * beam / 2, c - f * length / 2 - r * beam / 2, c - f * length / 2 + r * beam / 2 };
            for (int k = 0; k < 4; k++)
            {
                var a = corners[k]; var b = corners[(k + 1) % 4]; int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 2f));
                for (int i = 0; i < n; i++) yield return Vector2.Lerp(a, b, (float)i / n);
            }
        }
        private List<Vector2> HarbourWay(Harbour hb, Vector2 from, Vector2? to)
        {
            foreach (double margin in new[] { 400.0, 1500.0 })
            {
                var way = HarbourSearch(hb, from, to, margin);
                if (way != null) return way;
            }
            return null;
        }
        private List<Vector2> HarbourSearch(Harbour hb, Vector2 from, Vector2? to, double margin)
        {
            const double cell = 10, free = 30;
            var goal = to ?? from;
            double ox = Math.Floor((Math.Min(from.x, goal.x) - margin) / cell) * cell, oz = Math.Floor((Math.Min(from.y, goal.y) - margin) / cell) * cell;
            int w = (int)Math.Ceiling((Math.Max(from.x, goal.x) + margin - ox) / cell) + 1, h = (int)Math.Ceiling((Math.Max(from.y, goal.y) + margin - oz) / cell) + 1;
            var state = new sbyte[w * h];
            var g = new float[w * h]; var prev = new int[w * h]; var done = new bool[w * h];
            for (int i = 0; i < g.Length; i++) g[i] = float.MaxValue;
            int Index(Vector2 p) => Mathf.Clamp((int)((p.y - oz) / cell), 0, h - 1) * w + Mathf.Clamp((int)((p.x - ox) / cell), 0, w - 1);
            Vector2 Centre(int i) => new Vector2((float)(ox + (i % w + .5) * cell), (float)(oz + (i / w + .5) * cell));
            bool EndZone(Vector2 p) => (p - from).sqrMagnitude < free * free || to.HasValue && (p - to.Value).sqrMagnitude < free * free;
            sbyte State(int i)
            {
                if (state[i] != 0) return state[i];
                var p = Centre(i);
                bool pass = EndZone(p) || !NearOwn(hb.Lands, p.x, p.y, OwnPass, hb.Island) && !Near(hb.Lands, p.x, p.y, Close, hb.Island);
                return state[i] = !pass ? (sbyte)-1 : Near(hb.Lands, p.x, p.y, NearLand, int.MinValue) ? (sbyte)2 : (sbyte)1;
            }
            int start = Index(from), target = to.HasValue ? Index(to.Value) : -1, gx = target >= 0 ? target % w : 0, gz = target >= 0 ? target / w : 0;
            float H(int i) { if (target < 0) return 0; int dx = Math.Abs(i % w - gx), dz = Math.Abs(i / w - gz); return Math.Max(dx, dz) + .41421f * Math.Min(dx, dz); }
            var heap = new MinHeap(); g[start] = 0; prev[start] = -1; heap.Push(start, H(start));
            int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DZ = { 0, 0, 1, -1, 1, -1, 1, -1 }; float[] C = { 1, 1, 1, 1, 1.41421f, 1.41421f, 1.41421f, 1.41421f };
            int found = -1, expanded = 0;
            while (heap.Count > 0)
            {
                int u = heap.Pop(); if (done[u]) continue; done[u] = true;
                if (++expanded % 2048 == 0) Check();
                if (u == target || target < 0 && !Near(hb.Lands, Centre(u).x, Centre(u).y, hb.Clear, int.MinValue)) { found = u; break; }
                int ux = u % w, uz = u / w;
                for (int k = 0; k < 8; k++)
                {
                    int vx = ux + DX[k], vz = uz + DZ[k]; if (vx < 0 || vz < 0 || vx >= w || vz >= h) continue;
                    int v = vz * w + vx; if (done[v]) continue;
                    sbyte s = State(v); if (s < 0) continue;
                    if (k >= 4 && (State(uz * w + vx) < 0 || State(vz * w + ux) < 0)) continue;
                    float nd = g[u] + C[k] * (s == 2 ? 3f : 1f);
                    if (nd < g[v]) { g[v] = nd; prev[v] = u; heap.Push(v, nd + H(v)); }
                }
            }
            if (found < 0) return null;
            if (prev[found] < 0) return new List<Vector2> { to ?? Centre(found) };
            var cells = new List<Vector2>();
            for (int k = found; k >= 0; k = prev[k]) cells.Add(Centre(k));
            cells.Reverse(); cells[0] = from;
            if (to.HasValue) cells[cells.Count - 1] = to.Value;
            bool LineOk(Vector2 a, Vector2 b)
            {
                float len = Vector2.Distance(a, b); int n = Mathf.Max(1, Mathf.CeilToInt(len / 2.5f));
                for (int k = 1; k < n; k++)
                {
                    var p = Vector2.Lerp(a, b, (float)k / n);
                    if (!EndZone(p) && (NearOwn(hb.Lands, p.x, p.y, OwnPass, hb.Island) || Near(hb.Lands, p.x, p.y, Close, hb.Island))) return false;
                }
                return true;
            }
            var outp = new List<Vector2>(); int i0 = 0;
            while (i0 < cells.Count - 1)
            {
                int j = i0 + 1;
                while (j + 1 < cells.Count && LineOk(cells[i0], cells[j + 1])) j++;
                outp.Add(cells[j]); i0 = j;
            }
            return outp;
        }

        private void MakeLanes()
        {
            var ports = map.Harbours.Keys.OrderBy(p => p).ToList();
            foreach (int p in ports) { Check(); if (!grid.Open(map.Harbours[p].Approach)) map.Shut.Add(p); }
            foreach (int p in map.Shut) { var q = map.Harbours[p].Approach; map.Log.Add("Scrambled lanes: port " + p + " is shut in by land (no open sea from its arrival point at (" + q.x.ToString("F0") + ", " + q.y.ToString("F0") + ")): not drawn."); }
            var byGroup = ports.GroupBy(p => map.GroupOf[p]).ToDictionary(g => g.Key, g => g.ToList());
            var mid = new Dictionary<int, Vector2>(); var rad = new Dictionary<int, float>();
            foreach (var g in byGroup)
            {
                var c = Vector2.zero; foreach (int p in g.Value) c += map.Harbours[p].Approach; c /= g.Value.Count;
                mid[g.Key] = c; rad[g.Key] = g.Value.Max(p => Vector2.Distance(map.Harbours[p].Approach, c)) + 1500f;
            }
            var open = ports.Where(p => !map.Shut.Contains(p)).ToList();
            var groups = byGroup.Keys.OrderBy(k => k).ToList();
            for (int a = 0; a < open.Count; a++)
                for (int b = a + 1; b < open.Count; b++)
                    if (map.GroupOf[open[a]] == map.GroupOf[open[b]])
                        map.InGroup[(long)open[a] * 1000 + open[b]] = Search(map.Harbours[open[a]].Approach, map.Harbours[open[b]].Approach, open[a] + "-" + open[b]);
            for (int a = 0; a < groups.Count; a++)
                for (int b = a + 1; b < groups.Count; b++)
                {
                    int ga = groups[a], gb = groups[b]; var d = (mid[gb] - mid[ga]).normalized;
                    var ea = grid.NearestOpen(mid[ga] + d * rad[ga]); var eb = grid.NearestOpen(mid[gb] - d * rad[gb]);
                    map.Exits[(long)ga * 100 + gb] = ea; map.Exits[(long)gb * 100 + ga] = eb;
                    map.Lanes[(long)ga * 100 + gb] = Search(ea, eb, "group " + ga + "|" + gb);
                }
            foreach (int p in open)
                foreach (int g in groups)
                {
                    int own = map.GroupOf[p]; if (g == own) continue;
                    map.PortExit[(long)p * 100 + g] = Search(map.Harbours[p].Approach, map.Exits[(long)own * 100 + g], "port " + p + " to the exit toward group " + g);
                }
            foreach (int p in map.Shut) map.Harbours.Remove(p);
        }
        private List<Vector2> Search(Vector2 a, Vector2 b, string name)
        {
            Check();
            map.Searches++;
            var way = grid.Way(a, b, out bool straight);
            if (way == null) { map.NoWay++; map.Log.Add("Scrambled lanes: no way found " + name + "."); return null; }
            if (straight) map.Straight++; else map.Detoured++;
            float len = 0; for (int k = 1; k < way.Count; k++) len += Vector2.Distance(way[k - 1], way[k]);
            map.LongestWay = Mathf.Max(map.LongestWay, len);
            return way;
        }

        private sealed class RouteGrid
        {
            internal const double Cell = 50, EndFree = 200, EndNear = 600;
            internal readonly HashSet<long> Blocked = new HashSet<long>(), BlockedNear = new HashSet<long>();
            private readonly List<double[]> boxes = new List<double[]>();
            private readonly Action check;
            private HashSet<long> tiles;
            private readonly HashSet<long> shutIn = new HashSet<long>(), openCells = new HashSet<long>();
            internal static long Key(long cx, long cz) => (cx << 32) ^ (cz & 0xffffffffL);
            internal RouteGrid(List<Placed> lands, List<Vector2> lagoonPorts, Action check)
            {
                this.check = check;
                foreach (var l in lands)
                {
                    check();
                    var cells = new HashSet<long>();
                    if (l.Chart != null)
                    {
                        double ox = l.Ox, oz = l.Oz;
                        l.Chart.Each((i, j) =>
                        {
                            double x0 = i * LandChart.Cell + ox, z0 = j * LandChart.Cell + oz;
                            long a0 = (long)Math.Floor(x0 / Cell), a1 = (long)Math.Floor((x0 + LandChart.Cell - 1e-6) / Cell), b0 = (long)Math.Floor(z0 / Cell), b1 = (long)Math.Floor((z0 + LandChart.Cell - 1e-6) / Cell);
                            for (long a = a0; a <= a1; a++) for (long b = b0; b <= b1; b++) cells.Add(Key(a, b));
                        });
                    }
                    else
                    {
                        long r = (long)Math.Ceiling(l.R / Cell) + 1, cx = (long)Math.Floor(l.Cx / Cell), cz = (long)Math.Floor(l.Cz / Cell);
                        for (long a = -r; a <= r; a++) for (long b = -r; b <= r; b++)
                            {
                                double x = (cx + a + .5) * Cell, z = (cz + b + .5) * Cell;
                                if ((x - l.Cx) * (x - l.Cx) + (z - l.Cz) * (z - l.Cz) <= (l.R + Cell) * (l.R + Cell)) cells.Add(Key(cx + a, cz + b));
                            }
                    }
                    if (cells.Count == 0) continue;
                    long bx0 = long.MaxValue, bz0 = long.MaxValue, bx1 = long.MinValue, bz1 = long.MinValue;
                    foreach (long k in cells)
                    {
                        long cx = k >> 32, cz = (int)(k & 0xffffffffL);
                        bool lagoon = false;
                        if (l.Lagoon) foreach (var q in lagoonPorts) if (Sq((cx + .5) * Cell - q.x) + Sq((cz + .5) * Cell - q.y) <= ScrambledMap.LagoonReach * ScrambledMap.LagoonReach) { lagoon = true; break; }
                        int r = lagoon ? 0 : 2, rn = lagoon ? 0 : 1;
                        for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) Blocked.Add(Key(cx + a, cz + b));
                        for (int a = -rn; a <= rn; a++) for (int b = -rn; b <= rn; b++) BlockedNear.Add(Key(cx + a, cz + b));
                        bx0 = Math.Min(bx0, cx - r); bz0 = Math.Min(bz0, cz - r); bx1 = Math.Max(bx1, cx + r); bz1 = Math.Max(bz1, cz + r);
                    }
                    boxes.Add(new[] { bx0 * Cell, bz0 * Cell, (bx1 + 1) * Cell, (bz1 + 1) * Cell });
                }
            }
            private static double Sq(double v) => v * v;
            private bool IsBlocked(long cx, long cz) => Blocked.Contains(Key(cx, cz));

            private bool OpenSea(long cx, long cz)
            {
                if (tiles == null)
                {
                    tiles = new HashSet<long>();
                    foreach (var b in boxes)
                        for (long tx = (long)Math.Floor(b[0] / 1000); tx <= (long)Math.Floor(b[2] / 1000); tx++)
                            for (long tz = (long)Math.Floor(b[1] / 1000); tz <= (long)Math.Floor(b[3] / 1000); tz++) tiles.Add(Key(tx, tz));
                }
                return !tiles.Contains(Key((long)Math.Floor(cx * Cell / 1000), (long)Math.Floor(cz * Cell / 1000)));
            }
            private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
            internal bool Open(Vector2 p, bool end = true)
            {
                long sx = (long)Math.Floor(p.x / Cell), sz = (long)Math.Floor(p.y / Cell);
                bool Free(long x, long z) => end ? !BlockedFor(x, z, p, p) : !Blocked.Contains(Key(x, z));
                if (!Free(sx, sz) || shutIn.Contains(Key(sx, sz))) return false;
                if (openCells.Contains(Key(sx, sz))) return true;
                var seen = new HashSet<long> { Key(sx, sz) }; var queue = new Queue<long>(); queue.Enqueue(Key(sx, sz));
                while (queue.Count > 0 && seen.Count < 300000)
                {
                    long k = queue.Dequeue(); long x = k >> 32, z = (int)(k & 0xffffffffL);
                    if ((seen.Count & 4095) == 0) check();
                    if (OpenSea(x, z) || openCells.Contains(k)) { if (!end) openCells.UnionWith(seen); return true; }
                    for (int d = 0; d < 8; d++)
                    {
                        long vx = x + DX[d], vz = z + DZ[d];
                        if (!Free(vx, vz) || d >= 4 && (!Free(x + DX[d], z) || !Free(x, z + DZ[d])) || !seen.Add(Key(vx, vz))) continue;
                        queue.Enqueue(Key(vx, vz));
                    }
                }
                if (!end && queue.Count == 0) shutIn.UnionWith(seen);
                return false;
            }
            internal Vector2 NearestOpen(Vector2 p)
            {
                long cx = (long)Math.Floor(p.x / Cell), cz = (long)Math.Floor(p.y / Cell);
                var ring = new List<KeyValuePair<long, long>>();
                for (int r = 0; r < 4000; r++)
                {
                    check(); ring.Clear();
                    for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
                            if (Math.Max(Math.Abs(a), Math.Abs(b)) == r && !IsBlocked(cx + a, cz + b)) ring.Add(new KeyValuePair<long, long>(a * a + b * b, Key(cx + a, cz + b)));
                    foreach (var c in ring.OrderBy(c => c.Key))
                    {
                        var q = new Vector2((float)(((c.Value >> 32) + .5) * Cell), (float)(((int)(c.Value & 0xffffffffL) + .5) * Cell));
                        if (Open(q, false)) return q;
                    }
                }
                return p;
            }
            private void Cells(Vector2 a, Vector2 b, double from, double to, Func<long, long, double, bool> cell)
            {
                double dx = b.x - a.x, dz = b.y - a.y, len = Math.Sqrt(dx * dx + dz * dz); if (len < 1e-9) { cell((long)Math.Floor(a.x / Cell), (long)Math.Floor(a.y / Cell), 0); return; }
                double ux = dx / len, uz = dz / len, sx0 = a.x + ux * from, sz0 = a.y + uz * from;
                long x = (long)Math.Floor(sx0 / Cell), z = (long)Math.Floor(sz0 / Cell);
                int stepX = ux > 0 ? 1 : -1, stepZ = uz > 0 ? 1 : -1;
                double tMaxX = Math.Abs(ux) < 1e-12 ? double.MaxValue : from + ((ux > 0 ? (x + 1) * Cell : x * Cell) - sx0) / ux;
                double tMaxZ = Math.Abs(uz) < 1e-12 ? double.MaxValue : from + ((uz > 0 ? (z + 1) * Cell : z * Cell) - sz0) / uz;
                double tDX = Math.Abs(ux) < 1e-12 ? double.MaxValue : Cell / Math.Abs(ux), tDZ = Math.Abs(uz) < 1e-12 ? double.MaxValue : Cell / Math.Abs(uz);
                double t = from;
                while (t <= to)
                {
                    if (!cell(x, z, t)) return;
                    if (tMaxX < tMaxZ) { t = tMaxX; tMaxX += tDX; x += stepX; } else { t = tMaxZ; tMaxZ += tDZ; z += stepZ; }
                }
            }
            private List<double[]> Spans(Vector2 a, Vector2 b)
            {
                double dx = b.x - a.x, dz = b.y - a.y, len = Math.Sqrt(dx * dx + dz * dz); var spans = new List<double[]>();
                foreach (var bx in boxes)
                {
                    double t0 = 0, t1 = 1; bool hit = true;
                    double[] pp = { -dx, dx, -dz, dz }, qq = { a.x - bx[0], bx[2] - a.x, a.y - bx[1], bx[3] - a.y };
                    for (int k = 0; k < 4 && hit; k++)
                    {
                        if (Math.Abs(pp[k]) < 1e-12) { if (qq[k] < 0) hit = false; continue; }
                        double t = qq[k] / pp[k];
                        if (pp[k] < 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t);
                        if (t0 > t1) hit = false;
                    }
                    if (hit) spans.Add(new[] { t0 * len, t1 * len });
                }
                return spans;
            }
            private bool BlockedFor(long cx, long cz, Vector2 start, Vector2 goal)
            {
                double x = (cx + .5) * Cell, z = (cz + .5) * Cell, d = Math.Min(Sq(x - start.x) + Sq(z - start.y), Sq(x - goal.x) + Sq(z - goal.y));
                return d >= EndFree * EndFree && (d < EndNear * EndNear ? BlockedNear : Blocked).Contains(Key(cx, cz));
            }
            private List<double[]> BlockedStretches(Vector2 a, Vector2 b)
            {
                var hits = new List<double>();
                foreach (var sp in Spans(a, b))
                    Cells(a, b, sp[0], sp[1], (x, z, t) => { if (BlockedFor(x, z, a, b)) hits.Add(t); return true; });
                hits.Sort();
                var merged = new List<double[]>();
                foreach (double d in hits)
                {
                    if (merged.Count > 0 && d - merged[merged.Count - 1][1] < 500) merged[merged.Count - 1][1] = d;
                    else merged.Add(new[] { d, d });
                }
                return merged;
            }
            private bool LineClear(Vector2 a, Vector2 b, Vector2 start, Vector2 goal)
            {
                bool clear = true;
                foreach (var sp in Spans(a, b))
                {
                    Cells(a, b, sp[0], sp[1], (x, z, t) => { if (BlockedFor(x, z, start, goal)) { clear = false; return false; } return true; });
                    if (!clear) return false;
                }
                return true;
            }
            internal List<Vector2> Way(Vector2 a, Vector2 b, out bool straight)
            {
                var stretches = BlockedStretches(a, b); straight = stretches.Count == 0;
                if (straight) return new List<Vector2> { a, b };
                var path = new List<Vector2> { a };
                double len = Vector2.Distance(a, b); var u = (b - a) / (float)len;
                var spans = new List<Vector2[]>(); bool pocket = false;
                foreach (var st in stretches)
                {
                    double s0 = Math.Max(0, st[0] - 2 * Cell), s1 = Math.Min(len, st[1] + 2 * Cell);
                    if (s0 < EndFree) s0 = 0; if (len - s1 < EndFree) s1 = len;
                    var p0 = a + u * (float)s0; var p1 = a + u * (float)s1;
                    if (s0 > 0 && !Open(p0, false) || s1 < len && !Open(p1, false)) { pocket = true; break; }
                    spans.Add(new[] { s0 > 0 ? p0 : a, s1 < len ? p1 : b });
                }
                if (pocket) { spans.Clear(); spans.Add(new[] { a, b }); }
                foreach (var sp in spans)
                {
                    List<Vector2> detour = null;
                    foreach (double margin in new[] { 2000.0, 8000.0, 30000.0 }) { detour = AStar(sp[0], sp[1], a, b, margin); if (detour != null) break; }
                    if (detour == null) return null;
                    path.AddRange(detour);
                }
                path.Add(b);
                return Smooth(path, a, b);
            }
            private List<Vector2> Smooth(List<Vector2> path, Vector2 start, Vector2 goal)
            {
                var outp = new List<Vector2> { path[0] }; int i = 0;
                while (i < path.Count - 1)
                {
                    int j = i + 1;
                    while (j + 1 < path.Count && LineClear(path[i], path[j + 1], start, goal)) j++;
                    outp.Add(path[j]); i = j;
                }
                return outp;
            }
            private List<Vector2> AStar(Vector2 p0, Vector2 p1, Vector2 start, Vector2 goal, double margin)
            {
                long sx = (long)Math.Floor(p0.x / Cell), sz = (long)Math.Floor(p0.y / Cell), gx = (long)Math.Floor(p1.x / Cell), gz = (long)Math.Floor(p1.y / Cell);
                long m = (long)(margin / Cell), x0 = Math.Min(sx, gx) - m, z0 = Math.Min(sz, gz) - m;
                long wl = Math.Max(sx, gx) + m - x0 + 1, hl = Math.Max(sz, gz) + m - z0 + 1;
                if (wl * hl > 40000000L) return null;
                int w = (int)wl, h = (int)hl;
                var g = new float[w * h]; var from = new int[w * h]; var closed = new bool[w * h];
                for (int i = 0; i < g.Length; i++) g[i] = float.MaxValue;
                int S = (int)((sz - z0) * w + (sx - x0)), G = (int)((gz - z0) * w + (gx - x0));
                float H(int i) { float ddx = Math.Abs(i % w - (gx - x0)), ddz = Math.Abs(i / w - (gz - z0)); return Math.Max(ddx, ddz) + .41421f * Math.Min(ddx, ddz); }
                bool Free(long wx, long wz) => wx == sx && wz == sz || wx == gx && wz == gz || !BlockedFor(wx, wz, start, goal);
                var heap = new MinHeap(); g[S] = 0; from[S] = -1; heap.Push(S, H(S));
                float[] C = { 1, 1, 1, 1, 1.41421f, 1.41421f, 1.41421f, 1.41421f };
                int nodes = 0;
                while (heap.Count > 0)
                {
                    int cur = heap.Pop(); if (closed[cur]) continue; closed[cur] = true;
                    if (++nodes % 4096 == 0) check();
                    if (cur == G)
                    {
                        var cells = new List<Vector2>();
                        for (int k = cur; k >= 0; k = from[k]) cells.Add(new Vector2((float)((k % w + x0 + .5) * Cell), (float)((k / w + z0 + .5) * Cell)));
                        cells.Reverse(); return cells;
                    }
                    int ux = cur % w, uz = cur / w;
                    for (int k = 0; k < 8; k++)
                    {
                        int vx = ux + DX[k], vz = uz + DZ[k]; if (vx < 0 || vz < 0 || vx >= w || vz >= h) continue;
                        int v = vz * w + vx; if (closed[v] || !Free(vx + x0, vz + z0)) continue;
                        if (k >= 4 && (!Free(ux + DX[k] + x0, uz + z0) || !Free(ux + x0, uz + DZ[k] + z0))) continue;
                        float nd = g[cur] + C[k]; if (nd < g[v]) { g[v] = nd; from[v] = cur; heap.Push(v, nd + H(v)); }
                    }
                }
                return null;
            }
        }
    }

    internal sealed class MinHeap
    {
        private int[] items = new int[256]; private float[] keys = new float[256]; private int count;
        internal int Count => count;
        internal void Push(int item, float key)
        {
            if (count == items.Length) { Array.Resize(ref items, count * 2); Array.Resize(ref keys, count * 2); }
            int i = count++;
            while (i > 0) { int p = (i - 1) >> 1; if (keys[p] <= key) break; items[i] = items[p]; keys[i] = keys[p]; i = p; }
            items[i] = item; keys[i] = key;
        }
        internal int Pop()
        {
            int top = items[0]; int last = items[--count]; float lk = keys[count]; int i = 0;
            while (true)
            {
                int c = 2 * i + 1; if (c >= count) break;
                if (c + 1 < count && keys[c + 1] < keys[c]) c++;
                if (keys[c] >= lk) break;
                items[i] = items[c]; keys[i] = keys[c]; i = c;
            }
            if (count > 0) { items[i] = last; keys[i] = lk; }
            return top;
        }
    }

    internal static class ScrambledLanes
    {
        private static int generation;
        private static ScrambledMap finished;
        private static ScrambledMap ready, last;
        private static string failure;
        private static string asked;
        internal static bool Running { get; private set; }
        internal static string Failure => failure;
        internal static float RequestedAt { get; private set; } = -1;
        internal static float ReadyAt { get; private set; } = -1;
        internal static void Cancel()
        {
            Interlocked.Increment(ref generation); ready = null; failure = null; Running = false; RequestedAt = ReadyAt = -1; asked = null;
        }
        internal static void Request(ScrambledInput input)
        {
            if (asked != null && asked == input.Key && (Running || ready != null))
            {
                Plugin.Log?.LogInfo("Scrambled lanes: asked again for the same islands' places: the routes asked for " + (Time.realtimeSinceStartup - RequestedAt).ToString("F1") + " s ago are kept.");
                return;
            }
            Cancel(); asked = input.Key;
            RequestedAt = Time.realtimeSinceStartup;
            if (last != null && last.Key == input.Key)
            {
                ready = last; ReadyAt = RequestedAt;
                Plugin.Log?.LogInfo("Scrambled lanes: the islands lie as in the last map made this session: its routes are taken again.");
                return;
            }
            int gen = Volatile.Read(ref generation); Running = true;
            var vanilla = VisibleTraderEntry.LaneMap.VanillaHarbours;
            var thread = new Thread(() => Run(input, vanilla, gen)) { IsBackground = true, Name = "EconomyOverhaul scrambled lanes", Priority = System.Threading.ThreadPriority.BelowNormal };
            thread.Start();
        }
        private static void Run(ScrambledInput input, IReadOnlyDictionary<int, TraderHarbour> vanilla, int gen)
        {
            try
            {
                var map = ScrambleBuilder.Build(input, vanilla, () => Volatile.Read(ref generation) != gen);
                map.Generation = gen;
                if (Volatile.Read(ref generation) == gen) Interlocked.Exchange(ref finished, map);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (Volatile.Read(ref generation) == gen) Interlocked.Exchange(ref failure, e.ToString()); }
        }
        internal static ScrambledMap Ready
        {
            get
            {
                var f = Interlocked.Exchange(ref finished, null);
                if (f != null && f.Generation == Volatile.Read(ref generation))
                {
                    ready = last = f; Running = false; ReadyAt = Time.realtimeSinceStartup;
                    foreach (var line in f.Log) Plugin.Log?.LogInfo(line);
                }
                if (Running && failure != null) Running = false;
                return ready;
            }
        }
    }
}
