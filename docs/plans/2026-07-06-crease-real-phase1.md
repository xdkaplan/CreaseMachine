# Crease-as-a-Real — Phase 1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Promote `Crease` from a derived Transient (`Pattern.CreaseMap`/`CreaseLines`) to an **authored Real** keyed by its `{A,B}` piece pair, held in the Doc's `Doc.Creases` collection and kept in sync by a **`Crease.Reconcile` domain operation** the display refresh drives — behavior-preserving at the render level, **no deform state** (`Closed`/`Weight` are Phase 2), and shaped so Phase 2 **extends** it rather than rips it out.

**Architecture (settled over review — read the deltas):**
- **`Doc` is architectural.** It owns the collection **`Doc.Creases`** (a `Dictionary<CreaseId, Crease>`) the way it owns `Doc.Pieces` — and nothing else crease-specific. **No `Doc.ReconcileCreases` method** (domain logic doesn't live on the orchestrator).
- **`Crease.Reconcile(...)` is a static domain method on the `Crease` type** (in the new `PieceSolver/Reals/` folder): diff the collection against the current partition — **park** gone pairs (keep the object, `Active=false`), **rehydrate** returning pairs (the *same* object, `Active=true`), **update** surviving pairs' edges in place (guarded by `SetEquals`), **mint** genuinely new pairs.
- **Driven from the crease-display refresh (`RebuildCreaseOverlay`)** — the single point every partition change flows through before creases show (tx via `Doc.Changed`, propose, Import, Open, `EnsurePieceMap`). This is why creases don't vanish on Import/Open: reconcile at the read, not per-writer.
- **`Pattern`** supplies the mesh-side inputs `ExtractCreaseAdjacency()` + `VertexPos(v)`. **Frozen `Apply`/`Invert` are untouched.**
- **Park, don't destroy** (Phase-2 seam): a destroy→undo re-attaches the same `Crease`, so Phase 2 adds authored-state journaling *on top* instead of re-plumbing lifecycle. Parked creases are purged on `Seed`/`Rebind` (fresh partition = clean). **Provisional plumbing:** a stateless recompute cannot carry `Closed`/`Weight` across a from-scratch journal replay or save/load — Phase 2 moves crease birth/death *into* the transaction. This is scaffold you *extend*, not build atop as-is.

**Tech Stack:** C# / .NET 8 (PieceSolver) + .NET 4.8 (GradCheck bench); Plankton; the Real/Transient node model. Tests: `test/NodeModelTests` (net8) + `test/GradCheck` (net48).

## Global Constraints

- **Frozen primitives untouched.** `Pattern.Apply`/`Invert`, `Doc.Run`/`OpenTx`/`CloseTx`/`Undo`/`Redo` — no changes. The reconcile hangs off the *read* (`RebuildCreaseOverlay`), never a write primitive. (`Doc.Creases` + `Rebind` clearing it are additive collection ownership — architectural, user-approved.)
- **Naming (user's call):** collection **`Doc.Creases`** (no `CreaseRegistry` class, no `Doc.ReconcileCreases`); operation **`Crease.Reconcile`**; concrete Reals in **`PieceSolver/Reals/`**. `Pattern.ExtractCreaseAdjacency`, `Pattern.VertexPos`, `Crease.Edges`, `Crease.Active` accepted on sign-off.
- **Phase 1 = NO `Closed`/`Weight`, NO per-crease coloured `creaseVisual`.** Behavior-preserving monochrome render.
- **Identity = `{A,B}`, canonical `A = min`.** Interior piece-pair edges only (`ForEachInteriorEdge`). Edge def unchanged: `PieceMap[f1] != PieceMap[f2]`, key `Pattern.EdgeKey`.
- **Park-don't-destroy is interactive-undo only** — it does NOT survive journal-replay or save/load (Phase 2). Bound the pool: clear `Doc.Creases` on `Seed`/`Rebind`.
- Every task **build-green + committed**.

---

### Task 1: `CreaseId` — the `{A,B}` handle (in `Reals/`)

**Files:** Create `PieceSolver/Reals/CreaseId.cs`; modify `test/NodeModelTests/NodeModelTests.csproj`, `Program.cs`.
**Produces:** `readonly struct CreaseId : IEquatable<CreaseId>` — `int A,B` (canonical `A<=B`), `long Key`, equality, `static string Name(int)`.

- [ ] **Step 1: Failing test** — append to `Program.cs` (call in `Main` before `"ALL PASS"`):

```csharp
CreaseIdCanonicalAndEquates();
static void CreaseIdCanonicalAndEquates()
{
    var x = new CreaseId(5, 2); var y = new CreaseId(2, 5);
    Assert(x.A == 2 && x.B == 5, "canonical A=min,B=max");
    Assert(x == y && x.GetHashCode() == y.GetHashCode(), "order-independent equality+hash");
    Assert(new CreaseId(2, 5) != new CreaseId(2, 6), "distinct pairs differ");
    Assert(CreaseId.Name(1) == "1 Crease" && CreaseId.Name(3) == "3 Creases", "plural name");
}
```

- [ ] **Step 2: Compile set** — `NodeModelTests.csproj`: `<Compile Include="..\..\PieceSolver\Reals\CreaseId.cs" />`
- [ ] **Step 3: Verify fails** — `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release` → build FAIL.
- [ ] **Step 4: Write `PieceSolver/Reals/CreaseId.cs`**

```csharp
using System;

namespace PieceSolver
{
    // Zero-cost handle identifying a Crease by its unordered piece pair {A,B}. Canonical A = min (order-
    // independent). Mirrors PieceId; the key a Crease Real lives under in Doc.Creases.
    public readonly struct CreaseId : IEquatable<CreaseId>
    {
        public readonly int A, B;
        public CreaseId(int a, int b) { if (a <= b) { A = a; B = b; } else { A = b; B = a; } }
        public long Key => ((long)A << 32) | (uint)B;
        public bool Equals(CreaseId o) => A == o.A && B == o.B;
        public override bool Equals(object o) => o is CreaseId c && Equals(c);
        public override int GetHashCode() => (int)(Key ^ (Key >> 32));
        public static bool operator ==(CreaseId x, CreaseId y) => x.Equals(y);
        public static bool operator !=(CreaseId x, CreaseId y) => !x.Equals(y);
        public override string ToString() => A + "|" + B;
        public static string Name(int count) => $"{count} {(count == 1 ? "Crease" : "Creases")}";
    }
}
```

- [ ] **Step 5: Verify passes** → `ALL PASS`.
- [ ] **Step 6: Commit** — `git add PieceSolver/Reals/CreaseId.cs test/NodeModelTests/* && git commit -m "feat(crease): CreaseId handle in Reals/ + test"`

---

### Task 2: `Crease : Real` + the `Crease.Reconcile` domain operation

**Files:** Create `PieceSolver/Reals/Crease.cs`; modify `NodeModelTests.csproj`, `Program.cs`.
**Consumes:** `CreaseId`, `Real`, `Transient<T>`, `RenderData`, `RenderKind`.
**Produces:** `sealed class Crease : Real` — `CreaseId Id`, `HashSet<long> Edges`, `bool Active`, `Transient<RenderData> Lines`, ctor `Crease(CreaseId, Func<int,(float,float,float)> vertexPos)`, `SetEdges(HashSet<long>)`, `override Name`/`Geometry`; and **static** `void Reconcile(Dictionary<CreaseId, Crease> creases, Dictionary<CreaseId, HashSet<long>> adjacency, Func<int,(float,float,float)> vertexPos)` — park/rehydrate/update/mint, `SetEquals`-guarded.

- [ ] **Step 1: Failing tests** — append to `Program.cs`:

```csharp
CreaseLinesGrowFromEdges();
CreaseReconcileParksRehydratesGuards();

static void CreaseLinesGrowFromEdges()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    var c = new Crease(new CreaseId(0, 1), Pos);
    c.SetEdges(new System.Collections.Generic.HashSet<long> { ((long)2 << 32) | (uint)3 });
    var rd = c.Lines.Value;
    Assert(rd.Segments.Length == 6 && rd.Segments[0] == 2f && rd.Segments[3] == 3f, "one edge -> endpoints x=2,3");
}

static void CreaseReconcileParksRehydratesGuards()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    long E(int a, int b) => ((long)System.Math.Min(a, b) << 32) | (uint)System.Math.Max(a, b);
    System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>> Adj(params (int, int, long)[] xs)
    { var d = new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>(); foreach (var (a, b, e) in xs) { var id = new CreaseId(a, b); if (!d.TryGetValue(id, out var s)) { s = new System.Collections.Generic.HashSet<long>(); d[id] = s; } s.Add(e); } return d; }

    var creases = new System.Collections.Generic.Dictionary<CreaseId, Crease>();
    Crease.Reconcile(creases, Adj((0, 1, E(4, 5)), (1, 2, E(6, 7))), Pos);
    Assert(creases.Count == 2 && creases[new CreaseId(0, 1)].Active, "minted 2, active");
    var c01 = creases[new CreaseId(0, 1)]; var c12 = creases[new CreaseId(1, 2)];
    c01.Lines.Value.ToString();   // force-grow so we can test the SetEquals guard below (Lines now fresh)

    // {1,2} gone -> PARKED (same object, Active=false, still in the dict); {0,1} unchanged edges -> no re-grow
    Crease.Reconcile(creases, Adj((0, 1, E(4, 5))), Pos);
    Assert(!creases[new CreaseId(1, 2)].Active && ReferenceEquals(creases[new CreaseId(1, 2)], c12), "{1,2} parked, same object");
    Assert(creases[new CreaseId(0, 1)].Lines.Peek(out _), "SetEquals guard: unchanged {0,1} did NOT re-grow its Lines");

    // {1,2} back -> REHYDRATE the same parked object, Active=true
    Crease.Reconcile(creases, Adj((0, 1, E(4, 5)), (1, 2, E(6, 7))), Pos);
    Assert(creases[new CreaseId(1, 2)].Active && ReferenceEquals(creases[new CreaseId(1, 2)], c12), "rehydrated SAME object");
    Assert(ReferenceEquals(creases[new CreaseId(0, 1)], c01), "surviving {0,1} kept its object throughout");
}
```

- [ ] **Step 2: Compile set** — `<Compile Include="..\..\PieceSolver\Reals\Crease.cs" />`
- [ ] **Step 3: Verify fails** → build FAIL, `Crease` undefined.
- [ ] **Step 4: Write `PieceSolver/Reals/Crease.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // An authored Crease: one authoring seam (interior edge run between two pieces), keyed by {A,B}. Phase 1
    // owns identity + the edge set + render lines (NO Closed/Weight — Phase 2). Lines GROWS from Edges + the
    // injected vertex-position lookup (exercisable without a mesh). Active=false = PARKED (kept addressable so a
    // returning pair rehydrates the SAME object; Phase 2 rehydrates its authored weight). See CREASE-REAL.md.
    sealed class Crease : Real
    {
        public readonly CreaseId Id;
        public HashSet<long> Edges { get; private set; } = new HashSet<long>();
        public bool Active = true;
        public readonly Transient<RenderData> Lines;
        readonly Func<int, (float x, float y, float z)> _pos;

        public Crease(CreaseId id, Func<int, (float x, float y, float z)> vertexPos)
        { Id = id; _pos = vertexPos; Lines = new Transient<RenderData>(GrowLines); AddDownstream(Lines); }

        public override string Name => "Crease " + Id;
        public override Transient<RenderData> Geometry => Lines;
        public void SetEdges(HashSet<long> edges) { Edges = edges ?? new HashSet<long>(); Invalidate(); }

        RenderData GrowLines()
        {
            var pts = new List<float>(Edges.Count * 6);
            foreach (long key in Edges)
            {
                int a = (int)(key >> 32), b = (int)(key & 0xFFFFFFFFL);
                var pa = _pos(a); var pb = _pos(b);
                pts.Add(pa.x); pts.Add(pa.y); pts.Add(pa.z); pts.Add(pb.x); pts.Add(pb.y); pts.Add(pb.z);
            }
            return new RenderData { Kind = RenderKind.Lines, Segments = pts.ToArray() };
        }

        // Bring `creases` in sync with `adjacency` (the current partition). PARK gone pairs (Active=false, kept),
        // REHYDRATE returning ones (same object, Active=true), UPDATE surviving edges in place (SetEquals-guarded
        // so an unchanged seam doesn't re-grow its GL buffer), MINT new pairs. Provisional Phase-1 plumbing: a
        // stateless recompute can't carry Closed/Weight across journal-replay/save — Phase 2 moves lifecycle into
        // the tx. Parked entries are purged by the caller on Seed/Rebind (bounds the pool).
        public static void Reconcile(Dictionary<CreaseId, Crease> creases,
                                     Dictionary<CreaseId, HashSet<long>> adjacency,
                                     Func<int, (float, float, float)> vertexPos)
        {
            foreach (var kv in creases) if (kv.Value.Active && !adjacency.ContainsKey(kv.Key)) kv.Value.Active = false;   // park
            foreach (var kv in adjacency)
            {
                if (creases.TryGetValue(kv.Key, out var c))
                { c.Active = true; if (!c.Edges.SetEquals(kv.Value)) c.SetEdges(kv.Value); }                              // rehydrate/update
                else { c = new Crease(kv.Key, vertexPos); creases[kv.Key] = c; c.SetEdges(kv.Value); }                    // mint
            }
        }
    }
}
```

- [ ] **Step 5: Verify passes** → `ALL PASS`.
- [ ] **Step 6: Commit** — `git add PieceSolver/Reals/Crease.cs test/NodeModelTests/* && git commit -m "feat(crease): Crease Real + static Crease.Reconcile (park/rehydrate/update/mint) + tests"`

---

### Task 3: `Pattern` — the mesh side (`ExtractCreaseAdjacency` + `VertexPos`)

**Files:** Modify `PieceSolver/Pattern.cs`; `test/GradCheck/Program.cs`, `GradCheck.csproj`.
**Produces:** `Dictionary<CreaseId, HashSet<long>> ExtractCreaseAdjacency()`; `(float,float,float) VertexPos(int v)`.

- [ ] **Step 1: Failing test** — extract union == `DeriveCreases`. Add to `test/GradCheck/Program.cs` (near `UnweldTest();`):

```csharp
CreaseAdjacencyMatchesDeriveTest();
static void CreaseAdjacencyMatchesDeriveTest()
{
    Console.WriteLine("=== ExtractCreaseAdjacency union == DeriveCreases (crease-as-real) ===");
    PlanktonMesh P = BuildBumpyGrid(7); int nF = P.Faces.Count, nV = P.Vertices.Count;
    double minx = double.MaxValue, maxx = double.MinValue;
    for (int v = 0; v < nV; v++) { double x = P.Vertices[v].X; if (x < minx) minx = x; if (x > maxx) maxx = x; }
    double mid = 0.5 * (minx + maxx); var pm = new int[nF];
    for (int f = 0; f < nF; f++) { int[] fv = P.Faces.GetFaceVertices(f); double cx = 0; foreach (int v in fv) cx += P.Vertices[v].X; cx /= fv.Length; pm[f] = cx < mid ? 0 : 1; }
    var pat = new Pattern(P, null); pat.PieceMap = pm;
    var derived = pat.CreaseMap.Value; var adj = pat.ExtractCreaseAdjacency();
    int union = 0; foreach (var kv in adj) union += kv.Value.Count;
    bool countOk = union == derived.Count, coverOk = true;
    foreach (long e in derived) { int hits = 0; foreach (var kv in adj) if (kv.Value.Contains(e)) hits++; if (hits != 1) { coverOk = false; break; } }
    bool pairOk = adj.Count == 1 && adj.ContainsKey(new CreaseId(0, 1));
    Console.WriteLine("  derived=" + derived.Count + " union=" + union + " (" + countOk + ")  pairs=" + adj.Count + " (" + pairOk + ")  cover=" + coverOk);
    Console.WriteLine("  RESULT: " + ((countOk && coverOk && pairOk) ? "PASS" : "FAIL"));
}
```

- [ ] **Step 2: Compile set** — in `GradCheck.csproj` after `MeshOps.cs`:

```xml
    <Compile Include="..\PieceSolver\Transient.cs" />
    <Compile Include="..\PieceSolver\Real.cs" />
    <Compile Include="..\PieceSolver\RenderData.cs" />
    <Compile Include="..\PieceSolver\PieceId.cs" />
    <Compile Include="..\PieceSolver\Reals\CreaseId.cs" />
    <Compile Include="..\PieceSolver\Reals\Crease.cs" />
    <Compile Include="..\PieceSolver\Tx.cs" />
    <Compile Include="..\PieceSolver\Pattern.cs" />
```

> **Implementer note:** `Pattern.cs` names further Plankton/BCL deps (`SolvedPiece.cs`, `UnionFind`, …) — add each until green; no WPF/GL files. Keep `ExtractCreaseAdjacency`/`VertexPos` mesh + PieceMap only.

- [ ] **Step 3: Verify fails** — build FAIL, `ExtractCreaseAdjacency` undefined.
- [ ] **Step 4: Implement in `Pattern.cs`** (near `DeriveCreases`):

```csharp
public System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>> ExtractCreaseAdjacency()
{
    var adj = new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>();
    if (_mesh == null || PieceMap == null) return adj;
    CreaseMachine.MeshOps.ForEachInteriorEdge(_mesh, (f1, f2, a, b) =>
    {
        if (f1 >= PieceMap.Length || f2 >= PieceMap.Length) return;
        int p1 = PieceMap[f1], p2 = PieceMap[f2]; if (p1 == p2) return;
        var id = new CreaseId(p1, p2);
        if (!adj.TryGetValue(id, out var set)) { set = new System.Collections.Generic.HashSet<long>(); adj[id] = set; }
        set.Add(EdgeKey(a, b));
    });
    return adj;
}
public (float, float, float) VertexPos(int v)
{
    if (_mesh == null || v < 0 || v >= _mesh.Vertices.Count) return (0f, 0f, 0f);
    var p = _mesh.Vertices[v]; return ((float)p.X, (float)p.Y, (float)p.Z);
}
```

- [ ] **Step 5: Verify passes** → `crease-as-real` line `RESULT: PASS`; all checks PASS.
- [ ] **Step 6: Commit** — `git add PieceSolver/Pattern.cs test/GradCheck/* && git commit -m "feat(crease): Pattern.ExtractCreaseAdjacency + VertexPos (union == DeriveCreases) + bench gate"`

---

### Task 4: `Doc.Creases` — the architectural collection

**Files:** Modify `PieceSolver/Doc.cs`.
**Produces:** `public System.Collections.Generic.Dictionary<CreaseId, Crease> Creases { get; } = new();`; `Rebind` clears it. **No reconcile method on the Doc** — that's `Crease.Reconcile`.

- [ ] **Step 1: Implement in `Doc.cs`** — add the collection near `Pieces`:

```csharp
// The Crease Reals, keyed by {A,B} (parallel to Pieces). The Doc owns the collection; the reconcile that keeps
// it in sync with the partition is Crease.Reconcile (domain logic on the Real), driven from the crease refresh.
// Holds parked (Active=false) creases too — cleared on Rebind / a fresh Seed. See docs/specs/CREASE-REAL.md.
public System.Collections.Generic.Dictionary<CreaseId, Crease> Creases { get; } = new System.Collections.Generic.Dictionary<CreaseId, Crease>();
```

In `Rebind` (line ~93), clear it alongside `Pieces.ClearSilent()`:

```csharp
public void Rebind(Pattern pattern) { _open?.Cancel(); Pattern = pattern; _undo.Clear(); _redo.Clear(); _open = null; Pieces.ClearSilent(); Creases.Clear(); }
```

- [ ] **Step 2: Build** — `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.
- [ ] **Step 3: Commit** — `git add PieceSolver/Doc.cs && git commit -m "feat(crease): Doc.Creases collection (architectural; Rebind clears)"`

---

### Task 5: Drive `Crease.Reconcile` from the refresh; render from `Doc.Creases`

**Files:** Modify `PieceSolver/MainWindow.xaml.cs` (`RebuildCreaseOverlay`, the `_creaseDirty` upload, the direct-`PieceMap`-write paths, the `Seed` paths); `PieceSolver/Pattern.cs` (retire `CreaseLines`).
**Consumes:** `Crease.Reconcile` (Task 2), `Doc.Creases` (Task 4), `Pattern.ExtractCreaseAdjacency`/`VertexPos` (Task 3).

- [ ] **Step 1: Reconcile in the refresh; count from active creases** — rewrite `RebuildCreaseOverlay`:

```csharp
void RebuildCreaseOverlay()
{
    if (_doc.Pattern != null)
        Crease.Reconcile(_doc.Creases, _doc.Pattern.ExtractCreaseAdjacency(), v => _doc.Pattern.VertexPos(v));
    int n = 0; foreach (var c in _doc.Creases.Values) if (c.Active) n += c.Edges.Count;
    _creaseCount = n;             // gates ShowCreases + status
    _creaseDirty = true;
    _gl?.InvalidateVisual();
}
```

- [ ] **Step 2: Render from active creases** — rewrite the `_creaseDirty` upload block in `OnRender`:

```csharp
if (_creaseDirty && _renderer != null)
{
    var pts = new System.Collections.Generic.List<float>();
    foreach (var c in _doc.Creases.Values) if (c.Active) { var seg = c.Lines.Value.Segments; if (seg != null) pts.AddRange(seg); }
    _renderer.SetCreases(pts.ToArray());
    _creaseDirty = false;
}
```

- [ ] **Step 3: Make the missed writers refresh (the 🔴 fix).** After a **direct** `PieceMap` write, call `RebuildCreaseOverlay()` so the reconcile runs. Add it at:
  - **Import (multi-component)** — `ApplyLoad`, after `RebindPattern()` + `_doc.Pattern.PieceMap = importedPieceMap;` set: `RebuildCreaseOverlay();`
  - **File▸Open** — `OpenDocumentPath`, after `_doc.Pattern.PieceMap = pieceMap;`: `RebuildCreaseOverlay();`
  - **`EnsurePieceMap`** (the fallback `Seed` in `RebuildPieces`) — after its `Seed()`: `RebuildCreaseOverlay();`
  - *(tx edits already reach it via the `Doc.Changed` handler → `RebuildCreaseOverlay`; propose via `RelabelCreases`.)*

- [ ] **Step 4: Purge parked on a fresh partition.** Clear `Doc.Creases` before re-seeding, so a new partition (new piece ids) doesn't leak stale parked creases:
  - In `RelabelCreases` (propose), before `_doc.Pattern?.Seed();`: `_doc.Creases.Clear();`
  - `Rebind` already clears (Task 4).

- [ ] **Step 5: Retire `Pattern.CreaseLines`** — remove the `CreaseLines` field + `DeriveCreaseLines` + `CreaseMap.AddDownstream(CreaseLines)`. **Keep** `CreaseMap` + `DeriveCreases` (the propose flood-seed `Supply`s/`Peek`s it); comment that `CreaseMap` is now ONLY the pre-piece propose bootstrap — rendered creases are `Doc.Creases`.

- [ ] **Step 6: Grep** — `grep -rn "CreaseLines" PieceSolver/` → zero hits (re-source any straggler).

- [ ] **Step 7: Build** — `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.

- [ ] **Step 8: Commit** — `git add PieceSolver/MainWindow.xaml.cs PieceSolver/Pattern.cs && git commit -m "feat(crease): drive Crease.Reconcile from the refresh (fixes Import/Open); render from Doc.Creases; retire CreaseLines"`

---

### Task 6: Verify in the app (manual launch check — exercise the paths you didn't unit-test)

**Files:** none.

- [ ] **Step 1: Launch** — build; stop any instance; run the exe.
- [ ] **Step 2: Propose → creases identical.** Import STL, Propose, Accept. **Expected:** crease wires exactly as before.
- [ ] **Step 3: Edit → creases update.** Paint/carve/**merge**. **Expected:** wires update live; a merge removes that seam.
- [ ] **Step 4: Undo/redo → creases revert (and rehydrate the same object).** After a merge, `Ctrl+Z`. **Expected:** the seam's wires return (the parked `Crease` re-attaches). Redo removes it again.
- [ ] **Step 5: 🔴 the review's cases — Import a multi-piece FBX, and File▸Open a saved `.obj`.** **Expected (was broken pre-fix):** crease wires render on both. This is the regression the plan exists to prevent.
- [ ] **Step 6: Subdivide/Revert.** **Expected:** `Doc.Creases` clears then re-mints on the new partition; no crash, no stale wires.
- [ ] **Step 7:** `git commit --allow-empty -m "chore(crease): Phase 1 verified — Import/Open show creases, undo rehydrates"`

---

## Self-Review

**Spec + review coverage:**
- Crease is a Real, owns edges + lines, in `Reals/` → Task 2. ✅
- `Doc.Creases` architectural collection; **no `CreaseRegistry`, no `Doc.ReconcileCreases`** → Tasks 4, 5; reconcile is `Crease.Reconcile` (domain) → Task 2. ✅
- Identity `{A,B}` canonical, update-in-place → Tasks 1, 2 (`ReferenceEquals` asserted). ✅
- **🔴 Import/Open (and `EnsurePieceMap`) show creases** → Task 5 Step 3 (refresh drives the reconcile; the missed writers call it) + Task 6 Step 5. ✅
- **🟠 frozen primitives untouched** → reconcile hangs off the *read* (`RebuildCreaseOverlay`), never `Apply`/`Invert`. ✅
- **🧭 park-don't-destroy** → Task 2 `Active` flag: gone→park, return→rehydrate same object (`ReferenceEquals` tested); purged on Seed/Rebind (Task 5 Step 4, Task 4). ✅
- **🟡 `SetEquals` guard** → Task 2 (tested: unchanged pair doesn't re-grow Lines). ✅
- **🟡 provisional label** → header + `Crease.Reconcile` doc-comment (Phase 2 moves lifecycle into the tx; interactive-undo only). ✅
- Behavior-preserving render → Task 5 + Task 6. ✅
- `creaseVisual` per-crease colouring is Phase 2 — not a gap. ✅

**Placeholder scan:** none. **Type consistency:** `CreaseId`/`Crease(CreaseId, Func<int,(float,float,float)>)`/`.Edges`/`.Active`/`.SetEdges`/`.Lines`/`static Crease.Reconcile(Dictionary<CreaseId,Crease>, Dictionary<CreaseId,HashSet<long>>, Func<int,(float,float,float)>)` consistent (2,5); `Pattern.ExtractCreaseAdjacency()`/`.VertexPos(int)` (3,5); `Doc.Creases` (Dictionary) (4,5). `Op(face,from,to)`/`PieceDelta(List<Op>)` match Tx.cs.

**Sign-off items (user-approved):** `Doc.Creases` collection + `Crease.Reconcile` domain op; reconcile driven from the read (frozen primitives untouched); `Reals/` folder; park-don't-destroy as provisional Phase-1 plumbing; `ITxAble`/persisted lifecycle deferred to Phase 2; test-only compile-set expansion.
