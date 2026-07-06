# Crease-as-a-Real — Phase 1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Promote `Crease` from a derived Transient (`Pattern.CreaseMap`/`CreaseLines`, grown wholesale from `PieceMap`) to an **authored Real** with stable identity keyed by its `{A,B}` piece pair, held in a registry and reconciled by the piecer ops — **behavior-preserving at the render level**, with **no deform state** (`Closed`/`Weight` are Phase 2).

**Architecture:** A `Crease : Real` owns its `CreaseId {A,B}` + edge set + a `Lines` render Transient. A mesh-free `CreaseRegistry` holds the Creases keyed by `CreaseId` and **reconciles** against a target adjacency (mint new pairs, update surviving pairs' edges in place, destroy absent pairs). `Pattern` owns one `CreaseRegistry`, extracts the current `{A,B}→edges` adjacency from `mesh + PieceMap`, and reconciles after every `PieceMap` change (`Apply`/`Invert`/`Seed`). `CreaseMap`/`CreaseLines` are re-pointed to derive from the registry, so their existing consumers are untouched. `Doc.Creases` is a thin accessor.

**Tech Stack:** C# / .NET 8 (PieceSolver WPF app) + .NET 4.8 (GradCheck bench); Plankton mesh; the in-house Real/Transient node model (`Transient.cs`, `Real.cs`). Tests: `test/NodeModelTests` (net8, BCL-only, `Assert`+`Main` pattern) and `test/GradCheck` (net48, has Plankton + `MeshOps` + `BuildBumpyGrid`).

## Global Constraints

- **Frozen layers need sign-off (this plan IS the sign-off artifact).** Per `AGENTS.md`: do not change `Doc.Run`/`OpenTx`/`CloseTx`/`Undo`/`Redo`/`Apply`/`Invert` primitives or delta shapes without acceptance. This plan touches **`Pattern.Apply`/`Invert`** (adds a reconcile call, like the existing `RotTouched`) and adds **`Doc.Creases`** (one accessor). No delta-shape or Doc-primitive changes.
- **Naming is the user's call** (`AGENTS.md`): `Crease`, `CreaseId`, `CreaseRegistry`, `Doc.Creases`, `Crease.Edges`, `ReconcileCreases` are proposed by `docs/specs/CREASE-REAL.md` / this plan — treat as accepted-on-sign-off; coin nothing else.
- **Phase 1 = NO `Closed`/`Weight`, NO `creaseVisual` colouring, NO reset-on-modify.** The reconcile is **stateless** (a pure function of `PieceMap`); it runs on `Apply` and `Invert`.
- **Identity = the `{A,B}` piece pair, canonical `A = min(a,b)`.** A `Crease` is always an **interior** piece-pair edge (skip outer-hull edges).
- **Behavior-preserving render:** creases must look pixel-identical to today after Phase 1.
- **Crease edge definition (unchanged):** an interior edge (paired halfedges, both faces valid) where `PieceMap[f1] != PieceMap[f2]`. Edge key = `Pattern.EdgeKey(a,b)` = `((long)min<<32)|(uint)max`.
- Every task ends **build-green + committed**; `test/NodeModelTests` and `test/GradCheck` must pass where touched.

---

### Task 1: `CreaseId` — the `{A,B}` identity handle

**Files:**
- Create: `PieceSolver/CreaseId.cs`
- Modify (test compile set): `test/NodeModelTests/NodeModelTests.csproj`
- Modify (test): `test/NodeModelTests/Program.cs`

**Interfaces:**
- Produces: `readonly struct CreaseId : IEquatable<CreaseId>` with `int A, B` (canonical `A <= B`), `CreaseId(int, int)` (canonicalizing ctor), `long Key` (packed), `Equals`/`GetHashCode`/`==`/`!=`, `static string Name(int count)`.

- [ ] **Step 1: Write the failing test** — append to `test/NodeModelTests/Program.cs` (add the call in `Main` before `Console.WriteLine("ALL PASS")`, and the method):

```csharp
// in Main(): add this line with the other test calls
CreaseIdCanonicalAndEquates();

static void CreaseIdCanonicalAndEquates()
{
    var x = new CreaseId(5, 2);
    var y = new CreaseId(2, 5);
    Assert(x.A == 2 && x.B == 5, "CreaseId canonicalizes A=min,B=max");
    Assert(x.Equals(y) && x == y, "order-independent equality");
    Assert(x.GetHashCode() == y.GetHashCode(), "order-independent hash");
    Assert(new CreaseId(2, 5) != new CreaseId(2, 6), "distinct pairs differ");
    Assert(CreaseId.Name(1) == "1 Crease" && CreaseId.Name(3) == "3 Creases", "plural name");
}
```

- [ ] **Step 2: Add `CreaseId.cs` to the test compile set** — in `test/NodeModelTests/NodeModelTests.csproj`, inside the `<ItemGroup>`:

```xml
    <Compile Include="..\..\PieceSolver\CreaseId.cs" />
```

- [ ] **Step 3: Run test to verify it fails**

Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`
Expected: build FAIL — `CreaseId` does not exist.

- [ ] **Step 4: Write `PieceSolver/CreaseId.cs`**

```csharp
using System;

namespace PieceSolver
{
    // A zero-cost typed handle identifying a Crease by its unordered piece pair {A,B}. Canonical A = min so
    // the pair is order-independent (a Crease between pieces 5 and 2 is the same as between 2 and 5). Mirrors
    // PieceId; the identity a Crease Real is keyed by in the CreaseRegistry / Doc.Creases.
    public readonly struct CreaseId : IEquatable<CreaseId>
    {
        public readonly int A, B;   // A <= B (canonical)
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

- [ ] **Step 5: Run test to verify it passes**

Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`
Expected: `ALL PASS`.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/CreaseId.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): CreaseId {A,B} identity handle (canonical A=min) + test"
```

---

### Task 2: `Crease : Real` — identity + edge set + lines Transient

**Files:**
- Create: `PieceSolver/Crease.cs`
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs`

**Interfaces:**
- Consumes: `CreaseId` (Task 1); `Real`, `Transient<T>`, `RenderData`, `RenderKind` (existing).
- Produces: `sealed class Crease : Real` with `CreaseId Id`, `HashSet<long> Edges`, `Transient<RenderData> Lines`, ctor `Crease(CreaseId id, Func<int,(float x,float y,float z)> vertexPos)`, `override string Name`, `override Transient<RenderData> Geometry => Lines`, `void SetEdges(HashSet<long> edges)` (replaces the set + rots `Lines`). `Lines` GROWS from `Edges` + the injected `vertexPos` (so it is unit-testable without Plankton).

- [ ] **Step 1: Write the failing test** — append to `test/NodeModelTests/Program.cs`:

```csharp
// in Main():
CreaseLinesGrowFromEdges();

static void CreaseLinesGrowFromEdges()
{
    // fake vertex positions: vertex i at (i, 0, 0)
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    var c = new Crease(new CreaseId(0, 1), Pos);
    // edge between vertices 2 and 3 (EdgeKey packs min<<32 | max)
    long key = ((long)2 << 32) | (uint)3;
    c.SetEdges(new System.Collections.Generic.HashSet<long> { key });
    var rd = c.Lines.Value;   // GROWN
    Assert(rd.Segments.Length == 6, "one edge -> 2 endpoints * 3 floats");
    Assert(rd.Segments[0] == 2f && rd.Segments[3] == 3f, "endpoints at x=2 and x=3");
    // mutate -> Lines rot -> regrow empty
    c.SetEdges(new System.Collections.Generic.HashSet<long>());
    Assert(c.Lines.Value.Segments.Length == 0, "cleared edges -> empty lines after regrow");
}
```

- [ ] **Step 2: Add to the test compile set** — in `NodeModelTests.csproj`:

```xml
    <Compile Include="..\..\PieceSolver\Crease.cs" />
```

- [ ] **Step 3: Run to verify it fails**

Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`
Expected: build FAIL — `Crease` undefined.

- [ ] **Step 4: Write `PieceSolver/Crease.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // An authored Crease: one authoring seam (interior edge run between two pieces), keyed by its {A,B} piece
    // pair. Phase 1 owns identity + the edge set + the render lines (NO Closed/Weight yet — that is Phase 2).
    // Lines is a GROWN Transient of the edge run's GL_LINES positions, grown from Edges + the injected vertex-
    // position lookup (so a Crease can be exercised without a mesh). See docs/specs/CREASE-REAL.md.
    sealed class Crease : Real
    {
        public readonly CreaseId Id;
        public HashSet<long> Edges { get; private set; } = new HashSet<long>();
        public readonly Transient<RenderData> Lines;
        readonly Func<int, (float x, float y, float z)> _pos;

        public Crease(CreaseId id, Func<int, (float x, float y, float z)> vertexPos)
        {
            Id = id; _pos = vertexPos;
            Lines = new Transient<RenderData>(GrowLines);
            AddDownstream(Lines);   // an edge-set change (Invalidate) rots Lines
        }

        public override string Name => "Crease " + Id;
        public override Transient<RenderData> Geometry => Lines;

        // Replace the edge set and rot the lines. Same object -> identity preserved (the reconcile calls this
        // on a surviving pair rather than re-minting).
        public void SetEdges(HashSet<long> edges) { Edges = edges ?? new HashSet<long>(); Invalidate(); }

        RenderData GrowLines()
        {
            var pts = new List<float>(Edges.Count * 6);
            foreach (long key in Edges)
            {
                int a = (int)(key >> 32), b = (int)(key & 0xFFFFFFFFL);
                var pa = _pos(a); var pb = _pos(b);
                pts.Add(pa.x); pts.Add(pa.y); pts.Add(pa.z);
                pts.Add(pb.x); pts.Add(pb.y); pts.Add(pb.z);
            }
            return new RenderData { Kind = RenderKind.Lines, Segments = pts.ToArray() };
        }
    }
}
```

- [ ] **Step 5: Run to verify it passes**

Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`
Expected: `ALL PASS`.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/Crease.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): Crease Real (Id + Edges + grown Lines) + test"
```

---

### Task 3: `CreaseRegistry` — the identity-preserving reconcile (the risky core)

**Files:**
- Create: `PieceSolver/CreaseRegistry.cs`
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs`

**Interfaces:**
- Consumes: `CreaseId`, `Crease` (Tasks 1–2).
- Produces: `sealed class CreaseRegistry` with:
  - ctor `CreaseRegistry(Func<int,(float,float,float)> vertexPos)` (passed to each minted Crease),
  - `IReadOnlyDictionary<CreaseId, Crease> Items` (or `IEnumerable<Crease> All`),
  - `int Count`,
  - `void Reconcile(Dictionary<CreaseId, HashSet<long>> adjacency)` — mint absent, `SetEdges` on surviving (same object), destroy gone,
  - `void Clear()`.
- Mesh-free by design: adjacency is fed in, so this unit-tests without Plankton.

- [ ] **Step 1: Write the failing test** — append to `test/NodeModelTests/Program.cs`:

```csharp
// in Main():
ReconcilePreservesIdentity();

static void ReconcilePreservesIdentity()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    var reg = new CreaseRegistry(Pos);
    long E(int a, int b) => ((long)System.Math.Min(a, b) << 32) | (uint)System.Math.Max(a, b);

    // first reconcile: two creases {0,1} and {1,2}
    reg.Reconcile(new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>
    {
        [new CreaseId(0, 1)] = new System.Collections.Generic.HashSet<long> { E(4, 5) },
        [new CreaseId(1, 2)] = new System.Collections.Generic.HashSet<long> { E(6, 7) },
    });
    Assert(reg.Count == 2, "minted 2 creases");
    var c01 = reg.Items[new CreaseId(0, 1)];

    // second reconcile: {0,1} survives with a NEW edge set; {1,2} gone; {0,2} new
    reg.Reconcile(new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>
    {
        [new CreaseId(0, 1)] = new System.Collections.Generic.HashSet<long> { E(4, 5), E(5, 8) },
        [new CreaseId(0, 2)] = new System.Collections.Generic.HashSet<long> { E(9, 10) },
    });
    Assert(reg.Count == 2, "{1,2} destroyed, {0,2} minted -> still 2");
    Assert(ReferenceEquals(reg.Items[new CreaseId(0, 1)], c01), "surviving pair keeps its SAME Crease object");
    Assert(reg.Items[new CreaseId(0, 1)].Edges.Count == 2, "surviving pair's edge set updated in place");
    Assert(!reg.Items.ContainsKey(new CreaseId(1, 2)), "gone pair destroyed");
}
```

- [ ] **Step 2: Add to the test compile set** — in `NodeModelTests.csproj`:

```xml
    <Compile Include="..\..\PieceSolver\CreaseRegistry.cs" />
```

- [ ] **Step 3: Run to verify it fails**

Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`
Expected: build FAIL — `CreaseRegistry` undefined.

- [ ] **Step 4: Write `PieceSolver/CreaseRegistry.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // The Crease Reals keyed by CreaseId {A,B}. Reconcile() diffs the registry against a target adjacency
    // (computed by Pattern from mesh + PieceMap): a pair present in both keeps its SAME Crease object (edges
    // updated in place = identity preserved); a new pair mints a Crease; a gone pair is destroyed. Mesh-free —
    // the caller supplies the adjacency + a vertex-position lookup for new Creases' Lines. See CREASE-REAL.md.
    sealed class CreaseRegistry
    {
        readonly Dictionary<CreaseId, Crease> _items = new Dictionary<CreaseId, Crease>();
        readonly Func<int, (float, float, float)> _pos;

        public CreaseRegistry(Func<int, (float, float, float)> vertexPos) { _pos = vertexPos; }

        public IReadOnlyDictionary<CreaseId, Crease> Items => _items;
        public IEnumerable<Crease> All => _items.Values;
        public int Count => _items.Count;
        public void Clear() => _items.Clear();

        // Wholesale reconcile: surviving pairs keep identity (SetEdges in place), absent pairs are destroyed,
        // new pairs are minted. Stateless w.r.t. Closed/Weight (Phase 1) — it is a pure function of `adjacency`.
        public void Reconcile(Dictionary<CreaseId, HashSet<long>> adjacency)
        {
            // destroy pairs no longer present
            List<CreaseId> gone = null;
            foreach (var id in _items.Keys)
                if (!adjacency.ContainsKey(id)) (gone ??= new List<CreaseId>()).Add(id);
            if (gone != null) foreach (var id in gone) _items.Remove(id);

            // mint new / update surviving
            foreach (var kv in adjacency)
            {
                if (!_items.TryGetValue(kv.Key, out var c)) { c = new Crease(kv.Key, _pos); _items[kv.Key] = c; }
                c.SetEdges(kv.Value);
            }
        }
    }
}
```

- [ ] **Step 5: Run to verify it passes**

Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`
Expected: `ALL PASS`.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/CreaseRegistry.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): CreaseRegistry reconcile — identity-preserving mint/update/destroy + test"
```

---

### Task 4: `Pattern` extracts adjacency + owns the registry (mesh side)

**Files:**
- Modify: `PieceSolver/Pattern.cs` (add the registry + `ExtractCreaseAdjacency` + `ReconcileCreases`; keep `CreaseMap`/`CreaseLines` for now)
- Modify: `test/GradCheck/Program.cs`, `test/GradCheck/GradCheck.csproj`

**Interfaces:**
- Consumes: `CreaseId`, `CreaseRegistry` (Tasks 1,3); existing `Pattern._mesh`, `PieceMap`, `EdgeKey`, `MeshOps.ForEachInteriorEdge`.
- Produces on `Pattern`: `public readonly CreaseRegistry Creases;` (constructed in the `Pattern` ctor with a vertex-position lookup over `_mesh`), `Dictionary<CreaseId, HashSet<long>> ExtractCreaseAdjacency()`, `void ReconcileCreases()` (= `Creases.Reconcile(ExtractCreaseAdjacency())`). `ExtractCreaseAdjacency` skips **hull** edges (a face-pair where one side is unused/boundary is not interior; already handled by `ForEachInteriorEdge` giving only interior edges — a hull edge has no opposite face).

- [ ] **Step 1: Write the failing test** — the extract must produce the same edge *union* as the existing `DeriveCreases`. Add to `test/GradCheck/Program.cs` (mirror the existing `ObjRoundtripTest` structure; add the call in the battery near `UnweldTest();`):

```csharp
// with the other test calls:
CreaseAdjacencyMatchesDeriveTest();

static void CreaseAdjacencyMatchesDeriveTest()
{
    Console.WriteLine("=== ExtractCreaseAdjacency union == DeriveCreases (crease-as-real) ===");
    PlanktonMesh P = BuildBumpyGrid(7);
    int nF = P.Faces.Count, nV = P.Vertices.Count;
    // 2-piece split by x (same as UnweldTest)
    double minx = double.MaxValue, maxx = double.MinValue;
    for (int v = 0; v < nV; v++) { double x = P.Vertices[v].X; if (x < minx) minx = x; if (x > maxx) maxx = x; }
    double mid = 0.5 * (minx + maxx);
    var pieceMap = new int[nF];
    for (int f = 0; f < nF; f++) { int[] fv = P.Faces.GetFaceVertices(f); double cx = 0; foreach (int v in fv) cx += P.Vertices[v].X; cx /= fv.Length; pieceMap[f] = cx < mid ? 0 : 1; }

    var pat = new Pattern(P, null); pat.PieceMap = pieceMap;
    var derived = pat.CreaseMap.Value;                 // old wholesale derive (HashSet<long>)
    var adj = pat.ExtractCreaseAdjacency();             // new per-pair extract
    int unionCount = 0; foreach (var kv in adj) unionCount += kv.Value.Count;
    bool countOk = unionCount == derived.Count;
    // every derived edge appears in exactly one pair's set
    bool coverOk = true;
    foreach (long e in derived) { int hits = 0; foreach (var kv in adj) if (kv.Value.Contains(e)) hits++; if (hits != 1) { coverOk = false; break; } }
    bool pairOk = adj.Count == 1 && adj.ContainsKey(new CreaseId(0, 1));
    Console.WriteLine("  derived=" + derived.Count + " union=" + unionCount + " (" + countOk + ")  pairs=" + adj.Count + " (" + pairOk + ")  cover=" + coverOk);
    Console.WriteLine("  RESULT: " + ((countOk && coverOk && pairOk) ? "PASS" : "FAIL"));
}
```

- [ ] **Step 2: Add the crease sources to the bench compile set** — in `test/GradCheck/GradCheck.csproj` (it already compiles `MeshOps.cs`; the node-model + Tx deps `Pattern` needs are NOT there yet — add the minimal set):

```xml
    <Compile Include="..\PieceSolver\Transient.cs" />
    <Compile Include="..\PieceSolver\Real.cs" />
    <Compile Include="..\PieceSolver\RenderData.cs" />
    <Compile Include="..\PieceSolver\CreaseId.cs" />
    <Compile Include="..\PieceSolver\Crease.cs" />
    <Compile Include="..\PieceSolver\CreaseRegistry.cs" />
    <Compile Include="..\PieceSolver\PieceId.cs" />
    <Compile Include="..\PieceSolver\Tx.cs" />
    <Compile Include="..\PieceSolver\Pattern.cs" />
```

> **Note for the implementer:** compiling `Pattern.cs` into net48 GradCheck may surface further deps (e.g. `SolvedPiece.cs`, `UnionFind`). Add each missing `<Compile Include>` the compiler names until it builds green — they are all Plankton/BCL-only. Do **not** pull in WPF/GL files (`MeshView`, `MainWindow`, `View`, `Piecer`); if `Pattern` references one, that is a signal the extract logic belongs in a smaller helper — keep `ExtractCreaseAdjacency` dependency-light (mesh + PieceMap only).

- [ ] **Step 3: Run to verify it fails**

Run: `dotnet build test/GradCheck/GradCheck.csproj -c Release` then `test/bin/Release/net48/GradCheck.exe`
Expected: build FAIL — `Pattern.ExtractCreaseAdjacency` / `Pattern.Creases` undefined.

- [ ] **Step 4: Implement in `PieceSolver/Pattern.cs`** — add the field + methods (near `CreaseMap`/`DeriveCreases`). Construct `Creases` in the ctor:

```csharp
// field, near CreaseMap/CreaseLines:
public readonly CreaseRegistry Creases;

// in the Pattern ctor (after _mesh = mesh; _mint = mint;):
Creases = new CreaseRegistry(v =>
{
    if (_mesh == null || v < 0 || v >= _mesh.Vertices.Count) return (0f, 0f, 0f);
    var p = _mesh.Vertices[v]; return ((float)p.X, (float)p.Y, (float)p.Z);
});

// interior edges grouped by canonical {A,B} pair -> edge-key set. Same edge definition as DeriveCreases.
public System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>> ExtractCreaseAdjacency()
{
    var adj = new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>();
    if (_mesh == null || PieceMap == null) return adj;
    CreaseMachine.MeshOps.ForEachInteriorEdge(_mesh, (f1, f2, a, b) =>
    {
        if (f1 >= PieceMap.Length || f2 >= PieceMap.Length) return;
        int p1 = PieceMap[f1], p2 = PieceMap[f2];
        if (p1 == p2) return;                 // not a crease
        var id = new CreaseId(p1, p2);
        if (!adj.TryGetValue(id, out var set)) { set = new System.Collections.Generic.HashSet<long>(); adj[id] = set; }
        set.Add(EdgeKey(a, b));
    });
    return adj;
}

public void ReconcileCreases() => Creases.Reconcile(ExtractCreaseAdjacency());
```

- [ ] **Step 5: Run to verify it passes**

Run: `dotnet build test/GradCheck/GradCheck.csproj -c Release` then `test/bin/Release/net48/GradCheck.exe`
Expected: the `crease-as-real` line prints `RESULT: PASS`, all other bench checks still PASS.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/Pattern.cs test/GradCheck/GradCheck.csproj test/GradCheck/Program.cs
git commit -m "feat(crease): Pattern.Creases registry + ExtractCreaseAdjacency (union == DeriveCreases) + bench gate"
```

---

### Task 5: Reconcile on every `PieceMap` change (`Apply`/`Invert`/`Seed`)

**Files:**
- Modify: `PieceSolver/Pattern.cs` (`Apply`, `Invert`, `Seed`)
- Modify: `test/GradCheck/Program.cs`

**Interfaces:**
- Consumes: `Pattern.ReconcileCreases` (Task 4), existing `Pattern.Apply`/`Invert`/`Seed`.
- Produces: after any `PieceMap` mutation, `Pattern.Creases` reflects the current partition, with surviving `{A,B}` pairs keeping their Crease objects.

- [ ] **Step 1: Write the failing test** — identity preserved across a piece edit. Add to `test/GradCheck/Program.cs`:

```csharp
// with the other test calls:
CreaseIdentityAcrossEditTest();

static void CreaseIdentityAcrossEditTest()
{
    Console.WriteLine("=== Crease identity preserved across a PieceMap edit ===");
    PlanktonMesh P = BuildBumpyGrid(7);
    int nF = P.Faces.Count, nV = P.Vertices.Count;
    double minx = double.MaxValue, maxx = double.MinValue;
    for (int v = 0; v < nV; v++) { double x = P.Vertices[v].X; if (x < minx) minx = x; if (x > maxx) maxx = x; }
    double mid = 0.5 * (minx + maxx);
    var pm = new int[nF];
    for (int f = 0; f < nF; f++) { int[] fv = P.Faces.GetFaceVertices(f); double cx = 0; foreach (int v in fv) cx += P.Vertices[v].X; cx /= fv.Length; pm[f] = cx < mid ? 0 : 1; }
    var pat = new Pattern(P, null); pat.PieceMap = pm; pat.ReconcileCreases();
    var c01 = pat.Creases.Items[new CreaseId(0, 1)];

    // move one boundary face from piece 1 to piece 0 (a "modify" that keeps the {0,1} pair adjacent) via Apply
    int moved = -1; for (int f = 0; f < nF; f++) if (pm[f] == 1) { moved = f; break; }
    var delta = new PieceDelta(new System.Collections.Generic.List<Op> { new Op(moved, 1, 0) });
    pat.Apply(delta);

    bool sameObj = pat.Creases.Items.ContainsKey(new CreaseId(0, 1)) && ReferenceEquals(pat.Creases.Items[new CreaseId(0, 1)], c01);
    // Invert -> back to the original partition; the {0,1} pair still present
    pat.Invert(delta);
    bool afterInvert = pat.Creases.Items.ContainsKey(new CreaseId(0, 1));
    Console.WriteLine("  sameObjectAfterApply=" + sameObj + "  presentAfterInvert=" + afterInvert);
    Console.WriteLine("  RESULT: " + ((sameObj && afterInvert) ? "PASS" : "FAIL"));
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet build test/GradCheck/GradCheck.csproj -c Release` then run the exe.
Expected: `RESULT: FAIL` (Apply/Invert do not reconcile yet; the object may still match only by luck of not being touched — if it PASSES here, it is because reconcile is not wired and the registry is stale; verify the assertion is meaningful by also asserting the edge set updated — see note).

> **Implementer note:** to make the test unambiguous, also assert the edge count changed after `Apply` (the moved face shifts the seam): add `bool edgesChanged = pat.Creases.Items[new CreaseId(0,1)].Edges.Count != c01Edges;` where `int c01Edges = c01.Edges.Count;` captured before `Apply`; include `edgesChanged` in the RESULT. Pre-wiring this is false (stale registry) → FAIL.

- [ ] **Step 3: Wire the reconcile into `Pattern.Apply`/`Invert`/`Seed`**

In `Apply` and `Invert`, add `ReconcileCreases();` after `Invalidate();` (alongside the existing `RotTouched(pd);`):

```csharp
public void Apply(IDelta d)
{
    if (PieceMap == null || !(d is PieceDelta pd)) return;
    foreach (var o in pd.Ops) if (o.Face >= 0 && o.Face < PieceMap.Length) PieceMap[o.Face] = o.To;
    Invalidate();
    RotTouched(pd);
    ReconcileCreases();   // creases follow the partition (identity-preserving)
}
public void Invert(IDelta d)
{
    if (PieceMap == null || !(d is PieceDelta pd)) return;
    foreach (var o in pd.Ops) if (o.Face >= 0 && o.Face < PieceMap.Length) PieceMap[o.Face] = o.From;
    Invalidate();
    RotTouched(pd);
    ReconcileCreases();
}
```

In `Seed`, at the end (after `PieceMap = piece;`):

```csharp
    PieceMap = piece;
    ReconcileCreases();   // the freshly-seeded partition mints its creases
```

- [ ] **Step 4: Run to verify it passes**

Run: `dotnet build test/GradCheck/GradCheck.csproj -c Release` then run the exe.
Expected: both crease lines print `RESULT: PASS`; all other checks still PASS (esp. the identity-weighted checksums — reconcile is pure, no gradient impact).

- [ ] **Step 5: Commit**

```bash
git add PieceSolver/Pattern.cs test/GradCheck/Program.cs
git commit -m "feat(crease): reconcile creases on Apply/Invert/Seed (identity preserved across edits) + bench gate"
```

---

### Task 6: Re-source `CreaseMap`/`CreaseLines` from `Creases`; add `Doc.Creases`

**Files:**
- Modify: `PieceSolver/Pattern.cs` (re-point `DeriveCreases`/`DeriveCreaseLines` to iterate `Creases`)
- Modify: `PieceSolver/Doc.cs` (add the accessor)

**Interfaces:**
- Consumes: `Pattern.Creases` (Task 4).
- Produces: `CreaseMap.Value` == union of `Creases.All`'s `Edges`; `CreaseLines.Value` == concatenation of `Creases.All`'s `Lines`; `Doc.Creases => Pattern?.Creases` (nullable). **Consumers of `CreaseMap`/`CreaseLines` are unchanged** (`RebuildCreaseOverlay` reads `CreaseMap.Value.Count`; `OnRender` reads `CreaseLines.Value.Segments`).

- [ ] **Step 1: Re-point the derives in `Pattern.cs`** — `DeriveCreases` unions the registry; `DeriveCreaseLines` concatenates per-Crease lines:

```csharp
HashSet<long> DeriveCreases()
{
    var set = new HashSet<long>();
    foreach (var c in Creases.All) foreach (long e in c.Edges) set.Add(e);
    return set;
}

RenderData DeriveCreaseLines()
{
    var pts = new List<float>();
    foreach (var c in Creases.All)
    {
        var seg = c.Lines.Value.Segments;   // GROWN per-crease
        if (seg != null) pts.AddRange(seg);
    }
    return new RenderData { Kind = RenderKind.Lines, Segments = pts.ToArray() };
}
```

> Keep `CreaseMap`/`CreaseLines` as the existing GROWN Transients (unchanged wiring); only their bodies now read `Creases` instead of the raw `PieceMap`. The Seed bootstrap `CreaseMap.Supply(...)` path (`SeedCreaseEdges` in `MainWindow`) still works — it Supplies a provisional set used by `Seed()`'s flood; after `Seed()` reconciles, `CreaseMap` re-derives from `Creases`. Verify `SeedCreaseEdges`'s `.Supply` + `Seed`'s `.Peek` still function (the provisional-then-real handshake is unchanged).

- [ ] **Step 2: Add `Doc.Creases` accessor in `Doc.cs`** (next to `public Pattern Pattern`):

```csharp
public CreaseRegistry Creases => Pattern?.Creases;   // the Crease Reals, surfaced from the Store (parallel to Pieces)
```

- [ ] **Step 3: Build + run the bench**

Run: `dotnet build test/GradCheck/GradCheck.csproj -c Release` then run the exe.
Expected: the `union == DeriveCreases` check still PASSES (now both come from `Creases`; the check is self-consistent but still guards the extract→union path); all checks PASS.

- [ ] **Step 4: Build the app**

Run: `dotnet build PieceSolver/PieceSolver.csproj -c Release`
Expected: `Build succeeded. 0 Error(s)`.

- [ ] **Step 5: Commit**

```bash
git add PieceSolver/Pattern.cs PieceSolver/Doc.cs
git commit -m "feat(crease): CreaseMap/CreaseLines derive from Creases; Doc.Creases accessor"
```

---

### Task 7: Verify behavior-preservation in the app (manual launch check)

**Files:** none (verification only).

- [ ] **Step 1: Launch**

```bash
dotnet build PieceSolver/PieceSolver.csproj -c Release
# stop any running instance, then:
PieceSolver/bin/Release/net8.0-windows/PieceSolver.exe
```

- [ ] **Step 2: Propose → creases identical.** Import an STL, **Propose creases**, Accept. **Expected:** the crease wires render exactly as before this plan (same segments, same look). Confirm `Doc.Creases.Count` matches the number of distinct piece-pairs (Console: creases-committed count is by *edge*; pairs ≤ edges).

- [ ] **Step 3: Edit pieces → creases update by identity.** Paint/carve/merge pieces. **Expected:** crease wires update live to the new piece boundaries (no orphaned or missing segments), identical to pre-plan behavior. A merge of two adjacent pieces removes that seam's crease; a new adjacency adds one.

- [ ] **Step 4: Undo/redo → creases revert.** `Ctrl+Z`/`Ctrl+Y` after edits. **Expected:** crease wires track the reverted/reapplied partition exactly (reconcile runs on `Invert`).

- [ ] **Step 5: Subdivide (if wired) → same creases at finer res.** **Expected:** the same `{A,B}` seams, re-derived edge sets. (If Subdivide rebinds the Pattern, `Doc.Creases` follows the new Pattern — a fresh registry, re-reconciled on the next Seed; acceptable Phase-1 behavior.)

- [ ] **Step 6: Commit a note** (docs only):

```bash
git commit --allow-empty -m "chore(crease): Phase 1 (Crease as Real) verified behavior-preserving in app"
```

---

## Self-Review

**Spec coverage (docs/specs/CREASE-REAL.md Phase 1 + §Identity/Lifecycle):**
- "Crease becomes a Real, born, owns edge set + lines" → Tasks 2 (Crease), 4 (registry on Pattern). ✅
- "Doc.Creases registry parallel to Doc.Pieces" → Task 6 accessor (realized as `Pattern.Creases` surfaced on Doc — **flagged deviation**, sign-off item). ✅
- "Identity = {A,B} pair, canonical A=lower; modify updates edge set in place, not re-mint" → Tasks 1 (canonical), 3 (reconcile keeps object), 5 (across Apply/Invert). ✅
- "Ops persist by identity (Seed/Carve/Delete/Grow/Merge/DelPiece/Subdivide)" → Task 5 wires the reconcile into `Apply`/`Invert`/`Seed`, which **all** ops funnel through (Carve/Delete/Grow/Merge/DelPiece all commit via `Pattern.Apply`; Seed is the propose/subdivide reset). ✅ *(No per-op code — the single reconcile covers them; noted as the wholesale-vs-per-op-diff decision.)*
- "A Crease is always an interior piece-pair edge; hull edges skipped" → Task 4 uses `ForEachInteriorEdge` (interior only). ✅
- "Behavior-preserving at render level" → Task 6 (thin views) + Task 7 (launch check). ✅
- "Phase 1 carries no Closed/Weight, nothing to reset" → explicit Global Constraint; reconcile is stateless. ✅
- **DAG note (spec §DAG wiring):** the spec's `creaseVisual` two-SolvedPiece Upstream wiring is **Phase 2** (needs SolvedPieces + tolerance colouring); Phase 1's `Crease.Lines` grows from `Edges` + positions only. Not a gap — out of Phase-1 scope. ✅

**Placeholder scan:** none — every code step has full code; manual steps have exact launch + expected observations.

**Type consistency:** `CreaseId(int,int)` canonical, `.Key`, `.A/.B` used consistently (Tasks 1,3,4). `Crease(CreaseId, Func<int,(float,float,float)>)`, `.Edges`, `.SetEdges`, `.Lines` consistent (Tasks 2,3,4,6). `CreaseRegistry(Func<int,(float,float,float)>)`, `.Reconcile(Dictionary<CreaseId,HashSet<long>>)`, `.Items`, `.All`, `.Count` consistent (Tasks 3,4,6). `Pattern.Creases`, `.ExtractCreaseAdjacency()`, `.ReconcileCreases()` consistent (Tasks 4,5,6). `Op(face,from,to)` / `PieceDelta(List<Op>)` match the existing Tx types.

**Open sign-off items (call out before executing):**
1. `Doc.Creases` realized as `Pattern.Creases` + a Doc accessor (vs a first-class Doc-owned registry).
2. Wholesale reconcile in `Apply`/`Invert` (vs per-op incremental adjacency diff).
3. Adding node-model + `Pattern`/`Tx` sources to the `GradCheck` net48 compile set (test-only).
