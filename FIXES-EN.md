# EconomyOverhaul 1.2.4 — small bugfixes and optimizations (unofficial patch set)

Hi! A user of the mod (with ~100 other Sailwind mods installed) shared a full BepInEx log and the
1.2.4 source zip. I reconstructed a buildable project from the zip, compiled it, and prepared the
small fixes below. Everything is also in the attached patch file **`eo-fixes.patch`**
(`git apply eo-fixes.patch`, paths are repo-relative: `Plugin.cs`, `VisibleTraders.cs`, `NewMarket.cs`).
No gameplay/economy logic is changed — only the listed items.

## Rebuilding the zip (how this was verified)

The zip contains only the 9 `.cs` files — no project file and no data. The mod reads 38 embedded
resources named `EconomyOverhaul.Data.*` (CSVs, `lanes.txt`, `islands.bin`,
`cargo-stain.bundle`, OBJ models), so a from-source build needs them embedded under exactly those
logical names. I extracted them from the shipped 1.2.4 DLL, validated every CSV's column count
against the parsers in `Content.Load` (regions 11, goods 16, office_fleet 12, houses 7, wharves 9,
office_spots 12, ports 11, fleet 34 = 20 + 12 kind columns + scope + pool, hulls 16,
hull_places 8 — all match), created a `netstandard2.0` csproj referencing BepInEx/0Harmony from the
BepInEx core folder and `Assembly-CSharp` + Unity modules from the game's `Managed` folder
(including the legacy `UnityEngine.dll`, without it: 36 × CS0012 for `MonoBehaviour`), and built
with the .NET 8 SDK: **0 errors, 0 warnings**. The resulting DLL references exactly the same
assemblies as the shipped one and embeds the same 38 resources.

Log evidence quoted below is from the user's real session:
`Economy ready: 10 preheat + 50 combined cycles; 56 boats; 1624 arrivals; 37 batches, 9107,5 ms CPU, peak batch 251,93 ms / step 92,27 ms.`

---

## Bug fixes

### 1. Plugin version constant says "1.2.3" in the 1.2.4 source — `Plugin.cs`, `Plugin` class

```csharp
public const string Version = "1.2.3";   // shipped DLL reports 1.2.4
```

BepInEx takes the displayed plugin version from the `[BepInPlugin(..., Version)]` attribute, so a
build from this source self-reports 1.2.3 and version checkers permanently offer an "update" from
1.2.3 → 1.2.4. Changed to `"1.2.4"`. (Nothing else reads `Plugin.Version` — no save migration is
keyed on it; verified by grep.)

### 2. Missing embedded resource = cryptic crash instead of a diagnosable error — `Plugin.cs` `Embedded.Csv`, `VisibleTraders.cs` `TraderRigs.Load`

Both did:

```csharp
using (var reader = new StreamReader(typeof(...).Assembly.GetManifestResourceStream("EconomyOverhaul.Data." + name)))
```

If the resource is absent (broken/partial build), `GetManifestResourceStream` returns null and
`StreamReader` throws `ArgumentNullException` with no resource name — the log doesn't say *which*
file is missing. Now both throw a named `InvalidDataException`:

```csharp
using (var stream = typeof(Embedded).Assembly.GetManifestResourceStream("EconomyOverhaul.Data." + name)
    ?? throw new InvalidDataException("EconomyOverhaul embedded resource 'EconomyOverhaul.Data." + name + "' is missing from the DLL (broken build?)"))
using (var reader = new StreamReader(stream))
```

(The other resource readers — lanes, islands.bin, OBJ meshes, cargo-stain bundle — already null-check.)

---

## Optimizations (behavior unchanged)

### 3. Economy preparation freezes the frame for up to 250 ms — `Plugin.cs`, `Startup.FrameBudgetMs`

```csharp
internal const double FrameBudgetMs = 250;   // -> 100
```

`Startup.Pump()` runs `job.MoveNext()` until the budget is spent, once per rendered frame, while
`GameState.playing` is held off — so each batch is a hard main-thread freeze. The log shows
`peak batch 251,93 ms`. At 100 ms the same ~9.1 s of CPU work is sliced into more batches, the
loading screen stays responsive, total preparation time is essentially unchanged.

### 4. The sail-plan publishing double loop cannot be sliced by the frame budget — `Plugin.cs`, `Startup.Simulate`

The "preparing traders" section publishes every approved opening report from every port to every
other port in one unbroken segment with no `yield`:

```csharp
Progress = "Preparing economy: preparing traders";
foreach (var p in ports)
    foreach (var q in ports) { ... Fleet.Publish(...); }
```

`Startup.Pump` only checks its budget *between* `MoveNext()` calls, so this whole loop is one step
(the log's `peak step 92,27 ms` class of hitch). Added `yield return null;` at the end of each
outer iteration (braces added around the outer loop). Call order and results are identical; the
pump can now slice this section like everything else.

### 5. ~30 very long template-info lines on every startup — new option, default off — `Plugin.cs` `Settings`, `VisibleTraders.cs` `TraderHulls`

Each captured hull/plan template logs a several-hundred-character `t.Report` paragraph at Info
level (9 hulls + 20 plans in the captured log), plus a per-plan options line. Added
`Traders → Detailed template log` (default `false`, `Settings.TemplateLogEnabled`); the per-hull
(`Capture`), per-plan (`PlanStep`, template line) and per-plan hull-parts LogInfo calls are now
gated on it. The one-line summary (`"9 of 9 hull templates taken in … ms …; N sail plans to take"`),
all warnings (including the plan-not-used warning, which still includes `t.Report`), and all errors
are unchanged. Users/devs can re-enable it in the configurator for support logs.

### 6. Currency-exchange quantity buttons rebuild their text mesh every frame — `NewMarket.cs`, `FxQuantityButton.Refresh`

```csharp
else { shown = 0; label.text = original; }   // was: every LateUpdate, for every button
```

`Refresh()` runs from `LateUpdate()`; when Shift is not held it unconditionally assigned
`TextMesh.text`. Assigning `TextMesh.text` rebuilds the label geometry even when the value is
unchanged — so each of the ~10 buttons rebuilt its mesh 60×/s while the exchange UI was open.
Now the assignment only happens when leaving the shifted state:

```csharp
else if (shown != 0) { shown = 0; label.text = original; }
```

---

## Deliberately not changed (suggestions only)

- **Hull template capture at the menu is one ~1.2 s block** (`TraderHulls.Capture`: log line says
  `9 of 9 hull templates taken in 1163 ms`). The sail *plans* are already taken one per two frames
  via `PlanStep`; hulls could be queued the same way (one hull per `Poll`). Not done here because
  `Capture()` is also called synchronously from the new-game/load patches, so it needs a drain
  path; felt too risky for a ~1 s menu hitch. Worth doing carefully upstream.
- `Mast.Start() IndexOutOfRangeException` and several NullReferenceExceptions in the same user log
  come from the vanilla game and other mods interacting with the template rig swaps — not fixed
  here, and not caused by EconomyOverhaul code paths identified above.

## Files changed

| File | Changes |
|---|---|
| `Plugin.cs` | #1 version const · #2 `Embedded.Csv` guard · #3 `FrameBudgetMs` 250→100 · #4 yield in `Simulate` · #5 `Settings.TemplateLog` field + bind |
| `VisibleTraders.cs` | #2 `TraderRigs.Load` guard · #5 three LogInfo gates |
| `NewMarket.cs` | #6 `FxQuantityButton.Refresh` guard |

Full diff: **`eo-fixes.patch`** (applies cleanly with `git apply`; line endings may convert LF→CRLF
with default git settings — content identical).

Build scaffolding used for verification (not part of the patch, probably closest to your own
project): SDK-style csproj, `netstandard2.0`, `AssemblyVersion 1.2.4.0`, references: `BepInEx.dll`,
`0Harmony.dll`, game `Assembly-CSharp.dll`, `Crest.dll`, `Oculus.VR.dll`, `UnityEngine.dll` +
`UnityEngine.{CoreModule, UI, UIModule, TextRenderingModule, PhysicsModule, IMGUIModule,
TerrainModule, AudioModule, ClothModule, ParticleSystemModule, AnimationModule,
AssetBundleModule, ImageConversionModule}.dll`, all `Private=false`; `Data/*` embedded with
`LogicalName = EconomyOverhaul.Data.%(Filename)%(Extension)`.

Thanks for the mod — this is meant as a ready-to-apply contribution, feel free to take all or any
of it. The patched DLL from this build was **not** installed over the shipped one in any test
beyond compilation; item #5's default-off logging is the only user-visible change.
