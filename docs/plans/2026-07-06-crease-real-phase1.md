# Crease-as-a-Real — Phase 1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Promote `Crease` from a derived Transient to an **authored Real** keyed by its `{A,B}` piece pair, held in `Doc.Creases` and kept in sync by **`Crease.Reconcile(doc)`** driven from the crease refresh — behavior-preserving render, **no deform state** (`Closed`/`Weight` are Phase 2), and shaped so Phase 2 **extends** it (park-don't-destroy).

**Architecture (settled over review):**
- **`Doc` is architectural** — owns the collection `Doc.Creases` (`Dictionary<CreaseId, Crease>`), nothing crease-specific beyond that. No reconcile method on the Doc.
- **`Crease.Reconcile(Doc doc)` is the static domain operation on `Crease`** (in `PieceSolver/reals/`): it reads `doc.Creases` + `doc.Pattern.ExtractCreaseAdjacency()` + `doc.Pattern.VertexPos` itself — **park** gone pairs (`Active=false`, kept), **rehydrate** returning pairs (same object, `Active=true`), **update** surviving edges in place (`SetEquals`-guarded), **mint** new pairs.
- **Driven from the crease-display refresh (`RebuildCreaseOverlay`)** — the one point every partition change flows through before creases show (tx via `Doc.Changed`, propose, Import, Open, `EnsurePieceMap`). Reconcile at the read → creases don't vanish on Import/Open; **frozen `Apply`/`Invert` untouched.**
- **Park, don't destroy** (Phase-2 seam): destroy→undo re-attaches the *same* `Crease`, so Phase 2 adds authored-state journaling *on top*. Parked creases purged on `Seed`/`Rebind`. **Provisional plumbing:** a stateless recompute can't carry `Closed`/`Weight` across journal-replay/save — Phase 2 moves lifecycle into the tx. Interactive-undo only.

**Tech Stack:** C# / .NET 8 (PieceSolver) + .NET 4.8 (GradCheck bench); Plankton; the Real/Transient node model.

## Global Constraints

- **Frozen primitives untouched:** `Pattern.Apply`/`Invert`, `Doc.Run`/`OpenTx`/`CloseTx`/`Undo`/`Redo`. The reconcile hangs off the read (`RebuildCreaseOverlay`), never a write. (`Doc.Creases` + `Rebind` clearing it are additive; user-approved.)
- **Naming (user's call):** `Doc.Creases` collection (no `CreaseRegistry`, no `Doc.ReconcileCreases`); `Crease.Reconcile(doc)` domain op; Reals in `PieceSolver/reals/`. `Pattern.ExtractCreaseAdjacency`, `Pattern.VertexPos`, `Crease.Edges`, `Crease.Active` accepted on sign-off.
- **Phase 1 = NO `Closed`/`Weight`, NO coloured per-crease `creaseVisual`.** Behavior-preserving monochrome render.
- **Identity = `{A,B}`, canonical `A=min`.** Interior piece-pair edges only. Edge def unchanged: `PieceMap[f1] != PieceMap[f2]`, key `Pattern.EdgeKey`.
- **Park-don't-destroy is interactive-undo only** (not journal-replay/save). Bound the pool: clear `Doc.Creases` on `Seed`/`Rebind`.
- Every task **build-green + committed**.

---

### Task 1: `CreaseId` — the `{A,B}` handle (in `reals/`)

**Files:** Create `PieceSolver/reals/CreaseId.cs`; modify `test/NodeModelTests/NodeModelTests.csproj`, `Program.cs`.

- [ ] **Step 1: Failing test** — append to `Program.cs` (call in `Main` before `"ALL PASS"`):

```csharp
CreaseIdCanonicalAndEquates();
static void CreaseIdCanonicalAndEquates()
{
    var x = new CreaseId(5, 2); var y = new CreaseId(2, 5);
    Assert(x.A == 2 && x.B == 5, "canonical A=min");
    Assert(x == y && x.GetHashCode() == y.GetHashCode(), "order-independent equality+hash");
    Assert(new CreaseId(2, 5) != new CreaseId(2, 6), "distinct pairs differ");
    Assert(CreaseId.Name(1) == "1 Crease" && CreaseId.Name(3) == "3 Creases", "plural name");
}
```

- [ ] **Step 2: Compile set** — `NodeModelTests.csproj`: `<Compile Include="..\..\PieceSolver\reals\CreaseId.cs" />`
- [ ] **Step 3: Verify fails** — `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release` → build FAIL.
- [ ] **Step 4: Write `PieceSolver/reals/CreaseId.cs`**

```csharp
using System;

namespace PieceSolver
{
    // Zero-cost handle identifying a Crease by its unordered piece pair {A,B}. Canonical A = min. Mirrors
    // PieceId; the key a Crease Real lives under in Doc.Creases.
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
- [ ] **Step 6: Commit** — `git add PieceSolver/reals/CreaseId.cs test/NodeModelTests/* && git commit -m "feat(crease): CreaseId handle in reals/ + test"`

---

### Task 2: `Crease : Real` — the type (Id + Edges + Active + Lines)

**Files:** Create `PieceSolver/reals/Crease.cs`; modify `NodeModelTests.csproj`, `Program.cs`.
**Produces:** `sealed class Crease : Real` — `CreaseId Id`, `HashSet<long> Edges`, `bool Active = true`, `Transient<RenderData> Lines`, ctor `Crease(CreaseId, Func<int,(float,float,float)> vertexPos)`, `SetEdges(HashSet<long>)`, `override Name`/`Geometry`. **No `Reconcile` yet** — it needs `Doc`/`Pattern` (Task 5).

- [ ] **Step 1: Failing test** — append to `Program.cs`:

```csharp
CreaseLinesGrowFromEdges();
static void CreaseLinesGrowFromEdges()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    var c = new Crease(new CreaseId(0, 1), Pos);
    c.SetEdges(new System.Collections.Generic.HashSet<long> { ((long)2 << 32) | (uint)3 });
    var rd = c.Lines.Value;
    Assert(rd.Segments.Length == 6 && rd.Segments[0] == 2f && rd.Segments[3] == 3f, "one edge -> endpoints x=2,3");
    c.SetEdges(new System.Collections.Generic.HashSet<long>());
    Assert(c.Lines.Value.Segments.Length == 0, "cleared -> empty after regrow");
}
```

- [ ] **Step 2: Compile set** — `<Compile Include="..\..\PieceSolver\reals\Crease.cs" />`
- [ ] **Step 3: Verify fails** → build FAIL, `Crease` undefined.
- [ ] **Step 4: Write `PieceSolver/reals/Crease.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // An authored Crease: one authoring seam (interior edge run between two pieces), keyed by {A,B}. Phase 1
    // owns identity + the edge set + render lines (NO Closed/Weight — Phase 2). Lines GROWS from Edges + the
    // injected vertex-position lookup. Active=false = PARKED — kept addressable so a returning pair rehydrates
    // the SAME object (Phase 2 rehydrates its authored weight). Reconcile lives in Crease.Reconcile (Task 5).
    // See docs/specs/CREASE-REAL.md.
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
    }
}
```

- [ ] **Step 5: Verify passes** → `ALL PASS`.
- [ ] **Step 6: Commit** — `git add PieceSolver/reals/Crease.cs test/NodeModelTests/* && git commit -m "feat(crease): Crease Real type (Id + Edges + Active + Lines) + test"`

---

### Task 3: `Pattern` — the mesh side (`ExtractCreaseAdjacency` + `VertexPos`)

**Files:** Modify `PieceSolver/reals/Pattern.cs`; `test/GradCheck/Program.cs`, `GradCheck.csproj`.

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

- [ ] **Step 2: Compile set** — in `GradCheck.csproj` after `MeshOps.cs` (paths relative to `test/`, so `..\PieceSolver\<subfolder>\<file>`): `transients\Transient.cs`, `reals\Real.cs`, `graphics\RenderData.cs`, `reals\PieceId.cs`, `reals\CreaseId.cs`, `reals\Crease.cs`, `document\Tx.cs`, `reals\Pattern.cs`.

> **Implementer note:** `Pattern.cs` names further Plankton/BCL deps (`SolvedPiece.cs`, `UnionFind`, …) — add each until green; no WPF/GL. Keep `ExtractCreaseAdjacency`/`VertexPos` mesh + PieceMap only. (`Crease.cs` compiles here without `Doc` because its `Reconcile` isn't added until Task 5.)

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

- [ ] **Step 5: Verify passes** → `crease-as-real` line `RESULT: PASS`.
- [ ] **Step 6: Commit** — `git add PieceSolver/reals/Pattern.cs test/GradCheck/* && git commit -m "feat(crease): Pattern.ExtractCreaseAdjacency + VertexPos + bench gate"`

---

### Task 4: `Doc.Creases` — the architectural collection

**Files:** Modify `PieceSolver/document/Doc.cs`.

- [ ] **Step 1: Implement in `Doc.cs`** — add near `Pieces`:

```csharp
// The Crease Reals keyed by {A,B} (parallel to Pieces). The Doc owns the collection; the reconcile that keeps
// it current is Crease.Reconcile(this) — domain logic on the Real, driven from the crease refresh. Holds parked
// (Active=false) creases too; cleared on Rebind / a fresh Seed. See docs/specs/CREASE-REAL.md.
public System.Collections.Generic.Dictionary<CreaseId, Crease> Creases { get; } = new System.Collections.Generic.Dictionary<CreaseId, Crease>();
```

In `Rebind` (line ~93), add `Creases.Clear();` alongside `Pieces.ClearSilent();`.

- [ ] **Step 2: Build** — `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.
- [ ] **Step 3: Commit** — `git add PieceSolver/document/Doc.cs && git commit -m "feat(crease): Doc.Creases collection (architectural; Rebind clears)"`

---

### Task 5: `Crease.Reconcile(doc)` — the reconcile domain op + integration test

**Files:** Modify `PieceSolver/reals/Crease.cs` (add the static method); `NodeModelTests.csproj`, `Program.cs`.
**Consumes:** `Doc.Creases` (Task 4), `Pattern.ExtractCreaseAdjacency`/`VertexPos` (Task 3).
**Produces:** `static void Crease.Reconcile(Doc doc)` — park/rehydrate/update/mint against `doc.Pattern`'s current partition.

- [ ] **Step 1: Failing integration test** — a partition change → `Crease.Reconcile(doc)` parks then rehydrates the *same* object. Append to `test/NodeModelTests/Program.cs`:

```csharp
CreaseReconcileViaDocParksRehydrates();
static void CreaseReconcileViaDocParksRehydrates()
{
    var M = new Plankton.PlanktonMesh();
    for (int x = 0; x <= 2; x++) for (int y = 0; y <= 1; y++) M.Vertices.Add(x, y, 0);   // 3x2 grid
    int V(int x, int y) => x * 2 + y;
    M.Faces.AddFace(V(0, 0), V(1, 0), V(1, 1), V(0, 1));   // face 0 (left)
    M.Faces.AddFace(V(1, 0), V(2, 0), V(2, 1), V(1, 1));   // face 1 (right)
    var pat = new Pattern(M, null);
    var doc = new Doc(); doc.Rebind(pat);

    pat.PieceMap = new int[] { 0, 1 }; Crease.Reconcile(doc);
    Assert(doc.Creases.ContainsKey(new CreaseId(0, 1)) && doc.Creases[new CreaseId(0, 1)].Active, "seam {0,1} minted, active");
    var c01 = doc.Creases[new CreaseId(0, 1)];
    int edges0 = c01.Edges.Count; c01.Lines.Value.ToString();   // grow Lines so the SetEquals guard is observable

    pat.PieceMap = new int[] { 0, 0 }; Crease.Reconcile(doc);   // merged -> no seam
    Assert(!doc.Creases[new CreaseId(0, 1)].Active && ReferenceEquals(doc.Creases[new CreaseId(0, 1)], c01), "parked, SAME object");

    pat.PieceMap = new int[] { 0, 1 }; Crease.Reconcile(doc);   // back
    Assert(doc.Creases[new CreaseId(0, 1)].Active && ReferenceEquals(doc.Creases[new CreaseId(0, 1)], c01), "rehydrated SAME object");

    Crease.Reconcile(doc);   // no partition change
    Assert(c01.Lines.Peek(out _), "SetEquals guard: unchanged seam did NOT re-grow its Lines");
}
```

- [ ] **Step 2: Expand the compile set** — `Crease.Reconcile(Doc)` makes `Crease.cs` reference `Doc`/`Pattern`, so `NodeModelTests` needs them + Plankton. In `NodeModelTests.csproj`:

```xml
    <Reference Include="Plankton"><HintPath>..\..\lib\Plankton.dll</HintPath></Reference>
    <Compile Include="..\..\PieceSolver\reals\PieceId.cs" />
    <Compile Include="..\..\PieceSolver\document\Tx.cs" />
    <Compile Include="..\..\PieceSolver\reals\Pattern.cs" />
    <Compile Include="..\..\PieceSolver\document\Doc.cs" />
    <Compile Include="..\..\src\MeshOps.cs" />
```

> **Implementer note:** add any further Plankton/BCL deps the compiler names (`SolvedPiece.cs`, `UnionFind`, …). If a GL/WPF type appears, STOP — `Doc`/`Pattern`/`Crease` must not have a view dependency.

- [ ] **Step 3: Verify fails** — `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release` → build FAIL, `Crease.Reconcile` undefined.
- [ ] **Step 4: Add `Crease.Reconcile(Doc)` to `PieceSolver/reals/Crease.cs`** (inside the class):

```csharp
        // Bring doc.Creases in sync with the current partition (doc.Pattern). PARK gone pairs (Active=false, kept),
        // REHYDRATE returning ones (same object, Active=true), UPDATE surviving edges in place (SetEquals-guarded,
        // so an unchanged seam doesn't re-grow its GL buffer), MINT new pairs. Provisional Phase-1 plumbing: a
        // stateless recompute can't carry Closed/Weight across journal-replay/save — Phase 2 moves lifecycle into
        // the tx. The caller purges parked entries on Seed/Rebind (bounds the pool).
        public static void Reconcile(Doc doc)
        {
            if (doc?.Pattern == null) return;
            var creases = doc.Creases;
            var adjacency = doc.Pattern.ExtractCreaseAdjacency();
            foreach (var kv in creases) if (kv.Value.Active && !adjacency.ContainsKey(kv.Key)) kv.Value.Active = false;
            foreach (var kv in adjacency)
            {
                if (creases.TryGetValue(kv.Key, out var c)) { c.Active = true; if (!c.Edges.SetEquals(kv.Value)) c.SetEdges(kv.Value); }
                else { var pat = doc.Pattern; c = new Crease(kv.Key, v => pat.VertexPos(v)); creases[kv.Key] = c; c.SetEdges(kv.Value); }
            }
        }
```

- [ ] **Step 5: Verify passes** → `ALL PASS`. Also `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.
- [ ] **Step 6: Commit** — `git add PieceSolver/reals/Crease.cs test/NodeModelTests/* && git commit -m "feat(crease): Crease.Reconcile(doc) — park/rehydrate/update/mint + Doc-integration test"`

---

### Task 6: Drive the reconcile from the refresh; render from `Doc.Creases`

**Files:** Modify `PieceSolver/ui/MainWindow.xaml.cs` (`RebuildCreaseOverlay`, the `_creaseDirty` upload, the direct-`PieceMap` writers, the `Seed` paths); `PieceSolver/reals/Pattern.cs` (retire `CreaseLines`).

- [ ] **Step 1: Reconcile in the refresh; count active** — rewrite `RebuildCreaseOverlay`:

```csharp
void RebuildCreaseOverlay()
{
    Crease.Reconcile(_doc);           // creases follow the current partition (parks/rehydrates/mints)
    int n = 0; foreach (var c in _doc.Creases.Values) if (c.Active) n += c.Edges.Count;
    _creaseCount = n;                 // gates ShowCreases + status
    _creaseDirty = true;
    _gl?.InvalidateVisual();
}
```

- [ ] **Step 2: Render active creases** — rewrite the `_creaseDirty` upload in `OnRender`:

```csharp
if (_creaseDirty && _renderer != null)
{
    var pts = new System.Collections.Generic.List<float>();
    foreach (var c in _doc.Creases.Values) if (c.Active) { var seg = c.Lines.Value.Segments; if (seg != null) pts.AddRange(seg); }
    _renderer.SetCreases(pts.ToArray());
    _creaseDirty = false;
}
```

- [ ] **Step 3: Make the missed writers refresh (the 🔴 fix).** After each **direct** `PieceMap` write, call `RebuildCreaseOverlay()`:
  - **Import (multi-component)** — `ApplyLoad`, after `_doc.Pattern.PieceMap = importedPieceMap;`.
  - **File▸Open** — `OpenDocumentPath`, after `_doc.Pattern.PieceMap = pieceMap;`.
  - **`EnsurePieceMap`** (fallback `Seed` in `RebuildPieces`) — after its `Seed()`.
  - *(tx edits reach it via the `Doc.Changed` handler; propose via `RelabelCreases`.)*

- [ ] **Step 4: Purge parked on a fresh partition** — in `RelabelCreases` (propose), before `_doc.Pattern?.Seed();`: `_doc.Creases.Clear();` (`Rebind` already clears for load/subdivide).

- [ ] **Step 5: Retire `Pattern.CreaseLines`** — remove the `CreaseLines` field + `DeriveCreaseLines` + `CreaseMap.AddDownstream(CreaseLines)`. **Keep** `CreaseMap` + `DeriveCreases` (the propose flood-seed `Supply`s/`Peek`s it); comment that `CreaseMap` is now ONLY the pre-piece propose bootstrap — rendered creases are `Doc.Creases`.

- [ ] **Step 6: Grep** — `grep -rn "CreaseLines" PieceSolver/` → zero hits.
- [ ] **Step 7: Build** — `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.
- [ ] **Step 8: Commit** — `git add PieceSolver/ui/MainWindow.xaml.cs PieceSolver/reals/Pattern.cs && git commit -m "feat(crease): drive Crease.Reconcile(_doc) from the refresh (fixes Import/Open); render from Doc.Creases; retire CreaseLines"`

---

### Task 7: Verify in the app (exercise the paths you didn't unit-test)

**Files:** none.

- [ ] **Step 1: Launch** — build; stop any instance; run the exe.
- [ ] **Step 2: Propose → creases identical.** Import STL, Propose, Accept.
- [ ] **Step 3: Edit → creases update.** Paint/carve/**merge**; a merge removes that seam.
- [ ] **Step 4: Undo/redo → same object rehydrates.** After a merge, `Ctrl+Z` → the seam returns; redo removes it.
- [ ] **Step 5: 🔴 the review's cases — Import a multi-piece FBX, File▸Open a saved `.obj`.** **Expected (was broken pre-fix):** crease wires render on both.
- [ ] **Step 6: Subdivide/Revert.** `Doc.Creases` clears then re-mints; no crash, no stale wires.
- [ ] **Step 7:** `git commit --allow-empty -m "chore(crease): Phase 1 verified — Import/Open show creases, undo rehydrates"`

---

## Self-Review

- Crease is a Real, in `reals/`, owns edges+lines → Task 2. ✅
- `Doc.Creases` architectural; `Crease.Reconcile(doc)` domain op (no `CreaseRegistry`, no `Doc.ReconcileCreases`); **called with `_doc`** → Tasks 4, 5, 6. ✅
- Identity `{A,B}` canonical, update-in-place, `ReferenceEquals`-tested → Tasks 1, 5. ✅
- **🔴 Import/Open/`EnsurePieceMap` show creases** → Task 6 Step 3 + Task 7 Step 5. ✅
- **🟠 frozen primitives untouched** → reconcile at the read. ✅
- **🧭 park-don't-destroy** → `Active` flag (Task 2) + Reconcile (Task 5, `ReferenceEquals` on rehydrate); purged on Seed/Rebind (Task 6 Step 4, Task 4). ✅
- **🟡 `SetEquals` guard** → Task 5 (tested). **provisional label** → header + method doc-comment. ✅
- Behavior-preserving render → Task 6 + Task 7; `creaseVisual` colouring is Phase 2 (not a gap). ✅

**Placeholder scan:** none. **Type consistency:** `CreaseId` / `Crease(CreaseId, Func<int,(float,float,float)>)` / `.Edges` / `.Active` / `.SetEdges` / `.Lines` / `static Crease.Reconcile(Doc)` (2,5,6); `Pattern.ExtractCreaseAdjacency()` / `.VertexPos(int)` (3,5); `Doc.Creases` Dictionary (4,5,6). `Op(face,from,to)` / `PieceDelta(List<Op>)` match Tx.cs.

**Sign-off items (user-approved):** `Doc.Creases` collection + `Crease.Reconcile(doc)` domain op called with `_doc`; reconcile driven from the read (frozen primitives untouched); `reals/` folder; park-don't-destroy provisional; `ITxAble`/persisted lifecycle deferred to Phase 2; test-only compile-set expansion.
