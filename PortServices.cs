using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EconomyOverhaul
{
    public static partial class Rules
    {
        public const float PersonReach = 2f, PersonNear = 4f, HipsOver = .135f, HipsForward = .04f, PressReach = .15f;
        public static bool ServiceDue(float cap, float baseCap, float share) => baseCap > 0 && cap - baseCap >= share * baseCap;
        public static bool CarrierKept(bool port, bool office, bool stored) => port || office || stored;
    }

    internal static class ServiceEntry
    {
        internal static class AddedCarriers
        {
            internal static void Keep(int port, bool office) => global::EconomyOverhaul.AddedCarriers.Keep(port, office);
        }
    }

    internal static class PortServices
    {
        internal const string HolderName = "EconomyOverhaul port services";
        private sealed class Site { internal GameObject Holder; internal Transform Root; internal readonly bool[] Tried = new bool[3]; }
        private static readonly Dictionary<int, Site> sites = new Dictionary<int, Site>();
        private static readonly Dictionary<int, int> islands = new Dictionary<int, int>();
        private static readonly HashSet<int> rootless = new HashSet<int>();
        private static bool Open => World.Ready && !World.Loading && !Startup.BlocksGameplay && !global::EconomyOverhaul.Uninstall.Prepared;
        internal static bool Holds(Transform t) { foreach (var s in sites.Values) if (s.Holder && t.IsChildOf(s.Holder.transform)) return true; return false; }
        internal static Transform Holder(int port) => sites.TryGetValue(port, out var s) && s.Holder ? s.Holder.transform : null;
        internal static int IslandOf(int port)
        {
            if (islands.TryGetValue(port, out int i)) return i;
            var p = Port.ports != null && port >= 0 && port < Port.ports.Length ? Port.ports[port] : null; var h = p && p.island ? p.island.GetComponentInParent<IslandHorizon>() : null;
            return h ? islands[port] = h.islandIndex : -1;
        }
        internal static bool Due(ServiceRow row) => row != null && Rules.ServiceDue(MarketEntry.Economy.Earned(row.Port), MarketEntry.Economy.BaseCap(row.Port), row.Share);
        internal static bool Due(int port, PortService service) => Due(Content.Services.Row(port, service));
        internal static void Loaded() => All();
        internal static void Prepared() => All();
        internal static void Midnight(int day) => All();
        internal static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            int index = scene.buildIndex; if (index <= 0) return;
            foreach (int port in Content.Services.Ports) if (IslandOf(port) == index) Sync(port);
        }
        internal static void Reset()
        {
            foreach (var s in sites.Values) if (s.Holder) Object.Destroy(s.Holder);
            sites.Clear();
        }
        internal static void Uninstall() { AddedCarriers.EmptyAll(); Reset(); }
        private static void All() { foreach (int port in Content.Services.Ports) Sync(port); }
        internal static void Sync(int port)
        {
            if (!Open) return;
            try
            {
                bool made = false;
                foreach (var row in Content.Services.Rows)
                {
                    if (row.Port != port || !Due(row)) continue;
                    if (row.Service == PortService.Cart) AddedCarriers.Ensure(port);
                    var site = SiteOf(port); if (site == null || site.Tried[(int)row.Service]) continue;
                    if (made) { Plugin.Instance.StartCoroutine(Rest(port)); return; }
                    made = site.Tried[(int)row.Service] = true; Make(site, row);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Port services: " + Content.Port(port).Name + " not looked after: " + e.Message); }
        }
        private static System.Collections.IEnumerator Rest(int port) { yield return null; Sync(port); }
        private static Site SiteOf(int port)
        {
            if (sites.TryGetValue(port, out var s) && s.Holder) return s;
            int island = IslandOf(port); if (island < 0) return null;
            var scene = OfficeEntry.OfficeCarts.IslandScene(island); if (!scene.isLoaded) return null;
            Transform root = null;
            foreach (var go in scene.GetRootGameObjects()) { var scenery = go.GetComponent<IslandSceneryScene>(); if (scenery && scenery.parentIslandIndex == island) { root = go.transform; break; } }
            if (!root)
            {
                if (rootless.Add(port)) Plugin.Log.LogWarning("Port services: " + Content.Port(port).Name + "'s island scene " + island + " has no scenery root; nothing made there.");
                return null;
            }
            var holder = new GameObject(HolderName); holder.transform.SetParent(root, false);
            return sites[port] = new Site { Holder = holder, Root = root };
        }
        private static bool Stands<T>(Transform root) where T : Component => root.GetComponentInChildren<T>();
        private static string Called(PortService service) => service == PortService.Cart ? "cart dude" : service == PortService.Tavern ? "tavern" : "tavern dude";
        internal static string Told(int port)
        {
            var holder = Holder(port);
            return string.Join(", ", Content.Services.Rows.Where(r => r.Port == port).Select(r => Called(r.Service) + (Due(r) ? " earned" : " not earned") + (holder && holder.Find("port " + Called(r.Service)) ? " and there" : "")).ToArray());
        }
        private static void Make(Site site, ServiceRow row)
        {
            string what = Called(row.Service), where = Content.Port(row.Port).Name;
            var clock = System.Diagnostics.Stopwatch.StartNew(); GameObject made = null;
            try
            {
                if (row.Service == PortService.Cart ? Stands<CargoTransportDude>(site.Root) : row.Service == PortService.Tavern ? Stands<Tavern>(site.Root) : Stands<TavernRumorsDude>(site.Root))
                { Plugin.Log.LogInfo("Port services: " + where + " has a " + what + " of its own; none made."); return; }
                if ((row.Service != PortService.Cart || row.Person >= 0) && !ServiceParts.Has(row.Service)) return;
                made = new GameObject("port " + what); made.SetActive(false); made.transform.SetParent(site.Holder.transform, false);
                if (row.Service == PortService.Cart) CartMan.Build(made.transform, site.Root, row, IslandOf(row.Port));
                else if (row.Service == PortService.Tavern) InnNotice.Build(made.transform, row);
                else RumourTeller.Build(made.transform, row);
                made.SetActive(true);
                Plugin.Log.LogInfo("Port services: the " + what + " at " + where + " made in " + clock.Elapsed.TotalMilliseconds.ToString("F2") + " ms.");
            }
            catch (Exception e)
            {
                if (made) Object.Destroy(made);
                Plugin.Log.LogWarning("Port services: the " + what + " at " + where + " not made: " + e.Message);
            }
        }
    }

    internal static class ServiceParts
    {
        internal static readonly Quaternion Round = new Quaternion(0f, 1f, 0f, 0f);
        internal const string BubbleResource = Plugin.Namespace + ".Data.speech_bubble.obj";
        internal static Mesh CartBody, CartWheels, Paper, Plate, Bubble;
        internal static Material CartLook, PaperLook, PlateLook, WordsLook, BubbleLook, DrinkLook;
        internal static Font Words;
        private static bool looked;
        internal static bool Has(PortService service)
        {
            if (!looked) Look();
            if (service == PortService.Cart) return CartBody && CartWheels && CartLook;
            if (!Paper || !PaperLook || !Plate || !PlateLook || !Words || !WordsLook) return false;
            if (service == PortService.Dude && !Bubble)
            {
                Bubble = WoodEntry.ObjMesh.Load(BubbleResource, "speech_bubble"); Bubble.UploadMeshData(true);
                BubbleLook = Plain("speech bubble", Color.white, .4811321f, .4811321f, .4811321f); DrinkLook = Plain("speech bubble 1", new Color(.9622642f, .9622642f, .9622642f), .7476493f, .62816197f, .41991264f);
            }
            return true;
        }
        private static Material Plain(string name, Color colour, float r, float g, float b)
        {
            var look = new Material(PlateLook.shader) { name = name, color = colour }; look.EnableKeyword("_EMISSION"); look.SetColor("_EmissionColor", new Color(r, g, b)); look.SetFloat("_Metallic", 1f); look.SetFloat("_Glossiness", 0f);
            return look;
        }
        private static void Take(Transform part, ref Mesh mesh, ref Material look)
        {
            var filter = part ? part.GetComponent<MeshFilter>() : null; var drawn = part ? part.GetComponent<MeshRenderer>() : null;
            if (filter && drawn) { mesh = filter.sharedMesh; look = drawn.sharedMaterial; }
        }
        private static void Look()
        {
            looked = true;
            var hire = CargoCarrierUI.instance;
            if (hire)
            {
                Take(hire.transform.Find("menu/info/bg"), ref Paper, ref PaperLook); Take(hire.transform.Find("menu/buy button/bg "), ref Plate, ref PlateLook);
                var words = hire.buttonText; var drawn = words ? words.GetComponent<MeshRenderer>() : null; if (drawn) { Words = words.font; WordsLook = drawn.sharedMaterial; }
            }
            var storage = CargoStorageUI.instance ? CargoStorageUI.instance.UIParent : null;
            if (storage)
                foreach (Transform part in storage.transform)
                {
                    if (part.name != "cart") continue;
                    Mesh mesh = null; Material look = null; Take(part, ref mesh, ref look); if (!mesh) continue;
                    if (mesh.name.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0) CartWheels = mesh; else { CartBody = mesh; CartLook = look; }
                }
            if (!Has(PortService.Cart)) Plugin.Log.LogWarning("Port services: no port gets a cart dude this session; the cart of the game's cargo storage screen was not found.");
            if (!Has(PortService.Tavern)) Plugin.Log.LogWarning("Port services: no port gets a tavern or a tavern dude this session; the paper, the button or the letters of the game's cart hire notice were not found.");
        }
        internal static Transform Empty(string name, Transform under, Vector3 at, Quaternion turn)
        {
            var t = new GameObject(name).transform; t.SetParent(under, false); t.localPosition = at; t.localRotation = turn;
            return t;
        }
        internal static TextMesh Text(string name, Transform under, Vector3 at, Vector3 scale, string words, float letter, float line, int size, TextAnchor anchor, FontStyle style)
        {
            var t = Empty(name, under, at, Round); t.localScale = scale; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = WordsLook;
            var text = t.gameObject.AddComponent<TextMesh>(); text.font = Words; text.text = words; text.characterSize = letter; text.lineSpacing = line; text.fontSize = size; text.anchor = anchor; text.alignment = TextAlignment.Center;
            text.fontStyle = style; text.color = Color.black;
            return text;
        }
        internal static GameObject Drawn(string name, Transform under, Vector3 at, Quaternion turn, Vector3 scale, Mesh mesh, Material look)
        {
            var t = Empty(name, under, at, turn); t.localScale = scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = look;
            return t.gameObject;
        }
        internal static GameObject Standing(string name, Transform under, ServiceSpot spot)
        {
            var go = new GameObject(name) { layer = 2 }; OfficeEntry.OfficeSpots.Place(go.transform, under, spot.Position, spot.Turn, spot.Scale);
            var body = go.AddComponent<Rigidbody>(); body.isKinematic = true;
            var near = go.AddComponent<SphereCollider>(); near.isTrigger = true; near.radius = Rules.PersonReach;
            go.AddComponent<NPCPlayerCol>();
            return go;
        }
    }

    internal static class PortPerson
    {
        internal const string Name = "port person";
        private static NPCAnimations Model(int port)
        {
            var dude = Port.ports[port] ? Port.ports[port].GetDude() : null; var model = dude ? dude.GetComponentInChildren<NPCAnimations>(true) : null;
            return model ? model : throw new InvalidOperationException("the dude of port " + port + " has no person to take the look from");
        }
        private static void Worn(Transform from, List<SkinnedMeshRenderer> into)
        {
            for (int i = 0; i < from.childCount; i++)
            {
                var part = from.GetChild(i); if (!part.gameObject.activeSelf) continue;
                var s = part.GetComponent<SkinnedMeshRenderer>(); if (s && s.sharedMesh) into.Add(s);
                Worn(part, into);
            }
        }
        private static List<SkinnedMeshRenderer> Worn(NPCAnimations model)
        {
            var clothes = model.transform.Find("Modular_Characters"); var worn = new List<SkinnedMeshRenderer>(); if (clothes) Worn(clothes, worn);
            return worn.Count > 0 ? worn : throw new InvalidOperationException("the person " + model.transform.parent.name + " wears nothing");
        }
        private static void Bones(Transform from, Transform to, Dictionary<Transform, Transform> bones)
        {
            var bone = new GameObject(from.name).transform; bone.SetParent(to, false); bone.localPosition = from.localPosition; bone.localRotation = from.localRotation; bone.localScale = from.localScale; bones.Add(from, bone);
            for (int i = 0; i < from.childCount; i++) if (from.GetChild(i).GetComponents<Component>().Length == 1) Bones(from.GetChild(i), bone, bones);
        }
        private static Transform[] Of(Transform[] from, Dictionary<Transform, Transform> bones)
        {
            var to = new Transform[from.Length];
            for (int i = 0; i < to.Length; i++) to[i] = !from[i] ? null : bones.TryGetValue(from[i], out var b) ? b : throw new InvalidOperationException("the bone " + from[i].name + " is not in the person's skeleton");
            return to;
        }
        private static void Rest(NPCAnimations model, NPCAnimations body)
        {
            var turns = Fields.Get<Quaternion[]>(model, "baseRots"); var places = Fields.Get<Vector3[]>(model, "basePositions"); if (turns == null || places == null) return;
            for (int i = 0; i < turns.Length; i++) body.breatheParts[i].localRotation = turns[i];
            if (body.head) body.head.localRotation = Fields.Get<Quaternion>(model, "headInitialRot");
            for (int i = 0; i < places.Length; i++) body.lockParts[i].localPosition = body.lockParts[i].parent.InverseTransformPoint(body.transform.TransformPoint(places[i]));
        }
        internal static GameObject Make(Transform under, int person, int cloth, SeatRow seat)
        {
            var model = Model(person); var worn = Worn(model); var look = cloth >= 0 ? Worn(Model(cloth))[0].sharedMaterial : null;
            var go = new GameObject(Name) { layer = 2 }; go.transform.SetParent(under, false); go.transform.localScale = Vector3.one * (seat != null ? seat.Size : model.transform.lossyScale.y);
            var bones = new Dictionary<Transform, Transform>(); var skeleton = model.transform.Find("Root");
            Bones(skeleton ? skeleton : throw new InvalidOperationException("the person of port " + person + " has no skeleton"), go.transform, bones);
            var body = go.AddComponent<NPCAnimations>();
            body.breatheParts = Of(model.breatheParts, bones); body.lockParts = Of(model.lockParts, bones); body.head = model.head ? Of(new[] { model.head }, bones)[0] : null;
            body.breatheAngles = model.breatheAngles; body.breatheDuration = model.breatheDuration; body.breatheAngle = model.breatheAngle; body.headLookAngle = model.headLookAngle;
            var near = go.AddComponent<SphereCollider>(); near.isTrigger = true; near.radius = Rules.PersonNear;
            Rest(model, body);
            var clothes = new GameObject("clothes").transform; clothes.SetParent(go.transform, false); clothes.localScale = model.transform.Find("Modular_Characters").localScale;
            foreach (var s in worn)
            {
                var part = new GameObject(s.name); part.transform.SetParent(clothes, false);
                var r = part.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = s.sharedMesh; r.sharedMaterial = look ? look : s.sharedMaterial; r.bones = Of(s.bones, bones); r.rootBone = s.rootBone ? Of(new[] { s.rootBone }, bones)[0] : null;
                r.localBounds = s.localBounds; r.quality = s.quality; r.shadowCastingMode = s.shadowCastingMode; r.receiveShadows = s.receiveShadows; r.lightProbeUsage = s.lightProbeUsage; r.reflectionProbeUsage = s.reflectionProbeUsage;
            }
            if (seat == null) return go;
            foreach (var b in Content.Services.Poses[seat.Pose]) { var bone = go.transform.Find(b.Bone); (bone ? bone : throw new InvalidOperationException("no bone " + b.Bone)).localRotation = b.Turn; }
            go.transform.localRotation = Quaternion.Euler(seat.Lean, 0f, 0f);
            go.transform.localPosition += new Vector3(0f, seat.Top + Rules.HipsOver, Rules.HipsForward) - under.InverseTransformPoint(go.transform.Find("Root/Hips").position);
            return go;
        }
    }

    internal static class CartMan
    {
        internal static void Build(Transform under, Transform root, ServiceRow row, int island)
        {
            var spot = Content.Services.Spot(row.Port, ServicePart.CartDude); var beside = Content.Services.Spot(row.Port, ServicePart.Cart);
            if (row.Person < 0)
            {
                CargoTransportDude own = null; foreach (var d in root.GetComponentsInChildren<CargoTransportDude>(true)) if (d.carrierIndex == island) { own = d; break; }
                if (!own) throw new InvalidOperationException("the island's own cart dude, switched off, was not found");
                OfficeEntry.OfficeSpots.Place(own.transform, under, spot.Position, spot.Turn, spot.Scale);
                var his = own.transform.Find("cart"); if (his) { his.localPosition = beside.Position; his.localRotation = beside.Turn; }
                own.gameObject.SetActive(true);
                return;
            }
            var man = ServiceParts.Standing("transport dude", under, spot);
            man.AddComponent<CargoTransportDude>().carrierIndex = island;
            PortPerson.Make(man.transform, row.Person, row.Cloth, null);
            var cart = ServiceParts.Drawn("cart", man.transform, beside.Position, beside.Turn, beside.Scale, ServiceParts.CartBody, ServiceParts.CartLook); cart.layer = 2;
            cart.AddComponent<MeshCollider>().sharedMesh = ServiceParts.CartBody;
            ServiceParts.Drawn("cart (1)", cart.transform, Vector3.zero, Quaternion.identity, Vector3.one, ServiceParts.CartWheels, ServiceParts.CartLook).layer = 2;
        }
    }

    internal static class InnNotice
    {
        internal static void Build(Transform under, ServiceRow row)
        {
            var at = Content.Services.Spot(row.Port, ServicePart.Notice); var reach = Content.Services.Spot(row.Port, ServicePart.Trigger);
            var inn = ServiceParts.Empty("inn prefab", under, Vector3.zero, Quaternion.identity);
            var menu = new GameObject("menu").transform; OfficeEntry.OfficeSpots.Place(menu, inn, at.Position, at.Turn, at.Scale);
            var near = new GameObject("inn trigger") { layer = 2 }; OfficeEntry.OfficeSpots.Place(near.transform, inn, reach.Position, reach.Turn, reach.Scale);
            near.AddComponent<BoxCollider>().isTrigger = true; near.AddComponent<Rigidbody>().isKinematic = true;
            var tavern = near.AddComponent<Tavern>(); tavern.rawPrice = row.Price; tavern.region = Port.ports[row.Port].region; tavern.roomUI = menu.gameObject;
            var buy = ServiceParts.Empty("buy button", menu, new Vector3(.06f, -.402f, .643f), Quaternion.identity); var middle = new Vector3(0f, .022507f, 0f);
            var plate = ServiceParts.Drawn("bg ", buy, middle, ServiceParts.Round, new Vector3(.6739425f, .19735186f, .721376f), ServiceParts.Plate, ServiceParts.PlateLook);
            var press = plate.AddComponent<BoxCollider>(); press.isTrigger = true; press.size = new Vector3(1f, 1f, Rules.PressReach / plate.transform.lossyScale.z); press.center = Vector3.back * press.size.z * .5f;
            plate.AddComponent<GPButtonTavernSleep>().tavern = tavern;
            ServiceParts.Text("text", buy, middle, new Vector3(.011744468f, .013049404f, .013049409f), "rest until\nmorning", 1f, .79f, 60, TextAnchor.MiddleCenter, FontStyle.Bold);
            var info = ServiceParts.Empty("info", menu, new Vector3(0f, .298f, 0f), Quaternion.identity);
            ServiceParts.Drawn("bg", info, new Vector3(.095301f, -.42f, .56686f), Quaternion.identity, new Vector3(1.7661121f, 2.5475125f, 3.8443232f), ServiceParts.Paper, ServiceParts.PaperLook);
            ServiceParts.Text("text info 0", info, new Vector3(.05f, .052f, .636f), new Vector3(.010530837f, .011966855f, .01196686f), "Rent a room until\nnext morning for\n\n\nFood and drink is\nincluded in the price.", 1f, 1f, 60, TextAnchor.UpperCenter, FontStyle.Normal);
            tavern.text = ServiceParts.Text("text info price", info, new Vector3(.05f, -.152f, .636f), new Vector3(.010956767f, .013695955f, .012450872f), "", 1f, 1f, 60, TextAnchor.UpperCenter, FontStyle.Bold);
        }
    }

    internal static class RumourTeller
    {
        internal static void Build(Transform under, ServiceRow row)
        {
            var spot = Content.Services.Spot(row.Port, ServicePart.Seat); var seat = Content.Services.Seat(row.Seat);
            var man = ServiceParts.Standing("tavern rumor dude", under, spot);
            var dude = man.AddComponent<TavernRumorsDude>(); dude.portIndex = row.Port; dude.specialRumors = new string[0];
            PortPerson.Make(man.transform, row.Person, row.Cloth, seat);
            var speech = ServiceParts.Empty("speech ui", man.transform, new Vector3(0f, 1.098f, 0f), ServiceParts.Round); dude.speechUI = speech.gameObject;
            var drink = ServiceParts.Empty("button", speech, new Vector3(0f, .216f, -.265f), ServiceParts.Round); dude.drinkButton = drink.gameObject;
            var plate = ServiceParts.Drawn("gfx (1)", drink, Vector3.zero, Quaternion.identity, new Vector3(.25088f, .098784f, .1568f), ServiceParts.Bubble, ServiceParts.DrinkLook);
            var press = plate.AddComponent<BoxCollider>(); press.isTrigger = true; press.size = new Vector3(2f, 2f, .271937f); press.center = new Vector3(0f, 0f, .0159685f);
            plate.AddComponent<GPButtonInterface>().onActivateInterface = man;
            ServiceParts.Text("New Text (1)", drink, Vector3.zero, Vector3.one * .7f, "give drink", .02f, 1f, 50, TextAnchor.MiddleCenter, FontStyle.Normal);
            var bubble = ServiceParts.Empty("speech bubble", speech, new Vector3(0f, .681f, 0f), ServiceParts.Round); var front = new Vector3(0f, 0f, .26f);
            ServiceParts.Drawn("gfx", bubble, front, Quaternion.identity, new Vector3(.55f, .19160068f, .26880002f), ServiceParts.Bubble, ServiceParts.BubbleLook);
            dude.text = ServiceParts.Text("New Text", bubble, front, Vector3.one * .6f, "Share a drink with a fellow sailor?", .02f, 1f, 50, TextAnchor.MiddleCenter, FontStyle.Normal);
            if (seat.Item >= 0) Chair(under, spot, seat);
        }
        private static void Chair(Transform under, ServiceSpot spot, SeatRow seat)
        {
            var prefab = PrefabsDirectory.instance.directory[seat.Item]; var filter = prefab ? prefab.GetComponent<MeshFilter>() : null; var look = prefab ? prefab.GetComponent<MeshRenderer>() : null;
            if (!filter || !look || !filter.sharedMesh) throw new InvalidOperationException("the game's chair " + seat.Item + " was not found");
            var floor = new GameObject("chair").transform; OfficeEntry.OfficeSpots.Place(floor, under, spot.Position, spot.Turn, spot.Scale);
            var chair = ServiceParts.Drawn(prefab.name, floor, Vector3.up * seat.Pivot, Quaternion.LookRotation(Vector3.up, Vector3.forward), prefab.transform.localScale, filter.sharedMesh, look.sharedMaterial);
            var box = chair.AddComponent<BoxCollider>(); box.center = filter.sharedMesh.bounds.center; box.size = filter.sharedMesh.bounds.size;
        }
    }

    [HarmonyPatch(typeof(Tavern), "Start")] internal static class OutdoorNoticePatch
    {
        [HarmonyPriority(Priority.Last)] static void Postfix(Tavern __instance)
        {
            if (!PortServices.Holds(__instance.transform)) return;
            foreach (var indoors in __instance.GetComponents<InteriorEffectsTrigger>()) Object.DestroyImmediate(indoors);
            foreach (var echo in __instance.GetComponents<AudioReverbZone>()) Object.DestroyImmediate(echo);
        }
    }

    internal static class AddedCarriers
    {
        private static readonly Dictionary<int, CargoCarrier> added = new Dictionary<int, CargoCarrier>();
        private static int[] ports;
        internal static int[] Ports => ports ?? (ports = Content.Houses().Where(h => h.Cart == "add" && Content.Live(h)).Select(h => h.Port)
            .Concat(Content.Services.Rows.Where(r => r.Service == PortService.Cart).Select(r => r.Port)).Distinct().ToArray());
        private static bool Stored(int island) => added.TryGetValue(island, out var c) && c && c.cargo != null && c.cargo.Count > 0;
        internal static void Keep(int port, bool office) { if (Rules.CarrierKept(PortServices.Due(port, PortService.Cart), office, Stored(PortServices.IslandOf(port)))) Ensure(port); else Drop(port); }
        internal static void Ensure(int port)
        {
            int island = PortServices.IslandOf(port);
            if (island < 0 || OfficeEntry.OfficeCarts.Carrier(island) || Array.IndexOf(Ports, port) < 0) return;
            var games = CargoCarrier.carriers.First(x => x && !added.ContainsValue(x)).transform;
            var go = new GameObject("EconomyOverhaul cart carrier " + island); go.SetActive(false);
            var c = go.AddComponent<CargoCarrier>(); c.portIndex = island; c.currency = (Currency)Math.Max(0, Rules.RegionCurrency(Content.Port(port).Region)); c.transportPriceMult = 2f; c.storagePriceMult = 1f;
            go.SetActive(true); go.transform.SetParent(games, false); added[island] = c;
            Plugin.Log.LogInfo("Port services: a cart carrier added for " + Content.Port(port).Name + " (island " + island + "), which has none.");
        }
        internal static void EnsureAt(int island)
        {
            foreach (int port in Ports) if (PortServices.IslandOf(port) == island) Ensure(port);
        }
        private static void Drop(int port)
        {
            int island = PortServices.IslandOf(port);
            if (!added.TryGetValue(island, out var c)) return;
            added.Remove(island);
            if (!c) return;
            Sun.OnNewDay -= c.RegisterDayPassed;
            if (OfficeEntry.OfficeCarts.Carrier(island) == c) CargoCarrier.carriers[island] = null;
            Object.Destroy(c.gameObject);
            Plugin.Log.LogInfo("Port services: " + Content.Port(port).Name + "'s added cart carrier removed (no cart dude and no cart contract there, nothing stored).");
        }
        internal static int EmptyAll()
        {
            var eye = Refs.observerMirror ? Refs.observerMirror.transform : Camera.main ? Camera.main.transform : null;
            var flat = eye ? Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized : Vector3.forward;
            var at = eye ? eye.position + flat + Vector3.up * .3f : Vector3.zero;
            int all = 0;
            foreach (int port in Ports)
            {
                if (!added.TryGetValue(PortServices.IslandOf(port), out var c) || !c || c.cargo == null || c.cargo.Count == 0) continue;
                int n = 0;
                foreach (var item in c.cargo.ToList())
                {
                    if (!item) continue;
                    item.WithdrawFromCarrier(); item.GetItemRigidbody().ExitInventorySlot(); item.transform.localScale = Vector3.one;
                    item.transform.position = at; item.GetItemRigidbody().transform.position = at; at += Vector3.up * .6f; n++;
                }
                c.cargo.Clear();
                if (n > 0) Plugin.Log.LogAlways("Prepared to uninstall: " + n + " items taken out of " + Content.Port(port).Name + "'s added cart, 1 m in front of the player.");
                all += n;
            }
            return all;
        }
    }

    internal static class AddedCarrierLoadPatch
    {
        internal static void Prefix(SavePrefabData data)
        {
            if (data != null && data.inventorySlot >= 100)
                try { AddedCarriers.EnsureAt(data.inventorySlot - 100); } catch (Exception e) { Plugin.Log.LogWarning("Port services: an added cart carrier not made for a stored item: " + e.Message); }
        }
    }
}
