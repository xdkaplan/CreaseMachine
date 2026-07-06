# Crease-as-a-Real — Phase 1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Promote `Crease` from a derived Transient (`Pattern.CreaseMap`/`CreaseLines`, grown wholesale from `PieceMap`) to an **authored Real** with stable identity keyed by its `{A,B}` piece pair, held in a **Doc-owned registry** and reconciled after every partition change — **behavior-preserving at the render level**, with **no deform state** (`Closed`/`Weight` are Phase 2).

**Architecture:** A `Crease : Real` owns its `CreaseId {A,B}` + edge set + a `Lines` render Transient. A mesh-free `CreaseRegistry` holds the Creases keyed by `CreaseId` and **reconciles** against a target adjacency (mint new pairs, update surviving pairs' edges in place, destroy absent pairs). **The `Doc` owns the registry** (`Doc.Creases`), constructed with a vertex-position lookup over the current `Pattern`. `Pattern` supplies `ExtractCreaseAdjacency()` (mesh + `PieceMap` → `{A,B}→edges`) and `VertexPos(v)`. The Doc reconciles at its post-mutation chokepoints (a `RaiseChanged()` helper wrapping the four `Changed?.Invoke()` sites) and on the non-tx `Seed`; `Rebind` clears the registry. The render re-sources from `Doc.Creases` (behavior-preserving); `Pattern.CreaseMap` survives only as the propose flood-seed bootstrap; `Pattern.CreaseLines` retires.

**Tech Stack:** C# / .NET 8 (PieceSolver WPF app) + .NET 4.8 (GradCheck bench); Plankton mesh; the in-house Real/Transient node model. Tests: `test/NodeModelTests` (net8, expand its compile set) and `test/GradCheck` (net48, has Plankton + `MeshOps` + `BuildBumpyGrid`).

## Global Constraints

- **Doc-orchestration touch is APPROVED (user, this session).** This plan modifies `Doc` (adds `Doc.Creases` + a `RaiseChanged()` reconcile wrapper around the four `Changed?.Invoke()` sites + a `Rebind` clear + a ctor) and adds a reconcile call in `Pattern.Apply`/`Invert`'s **Doc-side** path only — **no delta-shape change, no change to `Run`/`OpenTx`/`CloseTx`/`Undo`/`Redo` semantics** (only the `Changed` fire is wrapped). `ITxAble` for Creases is **deferred to Phase 2** (Phase 1 creases are derived, not tx-authored).
- **Naming (user's call):** `Crease`, `CreaseId`, `CreaseRegistry`, `Doc.Creases`, `Crease.Edges`, `Doc.ReconcileCreases`, `Pattern.ExtractCreaseAdjacency`, `Pattern.VertexPos` — proposed by `CREASE-REAL.md` / this plan, accepted on sign-off; coin nothing else.
- **Phase 1 = NO `Closed`/`Weight`, NO `creaseVisual` per-crease colouring, NO reset-on-modify.** The reconcile is **stateless** (a pure function of `PieceMap`); it runs on apply AND invert (undo just re-derives). The per-crease coloured render (`creaseVisual`) is Phase 2.
- **Identity = the `{A,B}` piece pair, canonical `A = min(a,b)`.** A `Crease` is always an **interior** piece-pair edge (skip outer-hull edges — `ForEachInteriorEdge` gives interior edges only).
- **Behavior-preserving render:** creases must look pixel-identical to today after Phase 1.
- **Crease edge definition (unchanged):** interior edge (paired halfedges, both faces valid) where `PieceMap[f1] != PieceMap[f2]`. Edge key = `Pattern.EdgeKey(a,b)` = `((long)min<<32)|(uint)max`.
- Every task ends **build-green + committed**; touched test projects must pass.

---

### Task 1: `CreaseId` — the `{A,B}` identity handle

**Files:**
- Create: `PieceSolver/CreaseId.cs`
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs`

**Interfaces:**
- Produces: `readonly struct CreaseId : IEquatable<CreaseId>` with `int A, B` (canonical `A <= B`), `CreaseId(int,int)` canonicalizing ctor, `long Key`, `Equals`/`GetHashCode`/`==`/`!=`, `static string Name(int count)`.

- [ ] **Step 1: Write the failing test** — append to `test/NodeModelTests/Program.cs` (add the call in `Main` before `Console.WriteLine("ALL PASS")`):

```csharp
// in Main():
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

- [ ] **Step 2: Add `CreaseId.cs` to the test compile set** — in `NodeModelTests.csproj` `<ItemGroup>`:

```xml
    <Compile Include="..\..\PieceSolver\CreaseId.cs" />
```

- [ ] **Step 3: Run to verify it fails** — Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`. Expected: build FAIL, `CreaseId` undefined.

- [ ] **Step 4: Write `PieceSolver/CreaseId.cs`**

```csharp
using System;

namespace PieceSolver
{
    // A zero-cost typed handle identifying a Crease by its unordered piece pair {A,B}. Canonical A = min so the
    // pair is order-independent. Mirrors PieceId; the identity a Crease Real is keyed by in Doc.Creases.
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

- [ ] **Step 5: Run to verify it passes** — Run the same command. Expected: `ALL PASS`.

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
- Consumes: `CreaseId` (Task 1); `Real`, `Transient<T>`, `RenderData`, `RenderKind`.
- Produces: `sealed class Crease : Real` with `CreaseId Id`, `HashSet<long> Edges` (get), `Transient<RenderData> Lines`, ctor `Crease(CreaseId, Func<int,(float x,float y,float z)> vertexPos)`, `override string Name`, `override Transient<RenderData> Geometry => Lines`, `void SetEdges(HashSet<long>)` (replace + rot Lines). `Lines` GROWS from `Edges` + the injected `vertexPos` (unit-testable without a mesh).

- [ ] **Step 1: Write the failing test** — append to `Program.cs`:

```csharp
// in Main():
CreaseLinesGrowFromEdges();

static void CreaseLinesGrowFromEdges()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);      // vertex i at (i,0,0)
    var c = new Crease(new CreaseId(0, 1), Pos);
    long key = ((long)2 << 32) | (uint)3;                  // edge (2,3)
    c.SetEdges(new System.Collections.Generic.HashSet<long> { key });
    var rd = c.Lines.Value;                                // GROWN
    Assert(rd.Segments.Length == 6, "one edge -> 2 endpoints * 3 floats");
    Assert(rd.Segments[0] == 2f && rd.Segments[3] == 3f, "endpoints at x=2 and x=3");
    c.SetEdges(new System.Collections.Generic.HashSet<long>());
    Assert(c.Lines.Value.Segments.Length == 0, "cleared edges -> empty lines after regrow");
}
```

- [ ] **Step 2: Add to the compile set** — in `NodeModelTests.csproj`: `<Compile Include="..\..\PieceSolver\Crease.cs" />`

- [ ] **Step 3: Run to verify it fails** — Expected: build FAIL, `Crease` undefined.

- [ ] **Step 4: Write `PieceSolver/Crease.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // An authored Crease: one authoring seam (interior edge run between two pieces), keyed by its {A,B} piece
    // pair. Phase 1 owns identity + the edge set + the render lines (NO Closed/Weight yet — Phase 2). Lines is a
    // GROWN Transient of the edge run's GL_LINES positions, grown from Edges + the injected vertex-position
    // lookup (so a Crease can be exercised without a mesh). See docs/specs/CREASE-REAL.md.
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

- [ ] **Step 5: Run to verify it passes** — Expected: `ALL PASS`.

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
- Produces: `sealed class CreaseRegistry` — ctor `CreaseRegistry(Func<int,(float,float,float)> vertexPos)`; `IReadOnlyDictionary<CreaseId, Crease> Items`; `IEnumerable<Crease> All`; `int Count`; `int EdgeCount` (union edge total, for the render count); `void Reconcile(Dictionary<CreaseId, HashSet<long>> adjacency)` (mint absent, `SetEdges` on surviving = same object, destroy gone); `void Clear()`. Mesh-free (adjacency + positions fed in) → unit-testable without Plankton.

- [ ] **Step 1: Write the failing test** — append to `Program.cs`:

```csharp
// in Main():
ReconcilePreservesIdentity();

static void ReconcilePreservesIdentity()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    var reg = new CreaseRegistry(Pos);
    long E(int a, int b) => ((long)System.Math.Min(a, b) << 32) | (uint)System.Math.Max(a, b);
    var A = new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>
    {
        [new CreaseId(0, 1)] = new System.Collections.Generic.HashSet<long> { E(4, 5) },
        [new CreaseId(1, 2)] = new System.Collections.Generic.HashSet<long> { E(6, 7) },
    };
    reg.Reconcile(A);
    Assert(reg.Count == 2 && reg.EdgeCount == 2, "minted 2 creases, 2 edges total");
    var c01 = reg.Items[new CreaseId(0, 1)];

    var B = new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>
    {
        [new CreaseId(0, 1)] = new System.Collections.Generic.HashSet<long> { E(4, 5), E(5, 8) },
        [new CreaseId(0, 2)] = new System.Collections.Generic.HashSet<long> { E(9, 10) },
    };
    reg.Reconcile(B);
    Assert(reg.Count == 2, "{1,2} destroyed, {0,2} minted -> still 2");
    Assert(ReferenceEquals(reg.Items[new CreaseId(0, 1)], c01), "surviving pair keeps its SAME Crease object");
    Assert(reg.Items[new CreaseId(0, 1)].Edges.Count == 2, "surviving pair's edge set updated in place");
    Assert(!reg.Items.ContainsKey(new CreaseId(1, 2)), "gone pair destroyed");
}
```

- [ ] **Step 2: Add to the compile set** — `<Compile Include="..\..\PieceSolver\CreaseRegistry.cs" />`

- [ ] **Step 3: Run to verify it fails** — Expected: build FAIL, `CreaseRegistry` undefined.

- [ ] **Step 4: Write `PieceSolver/CreaseRegistry.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // The Crease Reals keyed by CreaseId {A,B}. Reconcile() diffs the registry against a target adjacency
    // (computed by Pattern from mesh + PieceMap): a pair present in both keeps its SAME Crease object (edges
    // updated in place = identity preserved); a new pair mints a Crease; a gone pair is destroyed. Mesh-free —
    // the owner (Doc) supplies the adjacency + a vertex-position lookup for new Creases' Lines. See CREASE-REAL.md.
    sealed class CreaseRegistry
    {
        readonly Dictionary<CreaseId, Crease> _items = new Dictionary<CreaseId, Crease>();
        readonly Func<int, (float, float, float)> _pos;

        public CreaseRegistry(Func<int, (float, float, float)> vertexPos) { _pos = vertexPos; }

        public IReadOnlyDictionary<CreaseId, Crease> Items => _items;
        public IEnumerable<Crease> All => _items.Values;
        public int Count => _items.Count;
        public int EdgeCount { get { int n = 0; foreach (var c in _items.Values) n += c.Edges.Count; return n; } }
        public void Clear() => _items.Clear();

        public void Reconcile(Dictionary<CreaseId, HashSet<long>> adjacency)
        {
            List<CreaseId> gone = null;
            foreach (var id in _items.Keys) if (!adjacency.ContainsKey(id)) (gone ??= new List<CreaseId>()).Add(id);
            if (gone != null) foreach (var id in gone) _items.Remove(id);

            foreach (var kv in adjacency)
            {
                if (!_items.TryGetValue(kv.Key, out var c)) { c = new Crease(kv.Key, _pos); _items[kv.Key] = c; }
                c.SetEdges(kv.Value);
            }
        }
    }
}
```

- [ ] **Step 5: Run to verify it passes** — Expected: `ALL PASS`.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/CreaseRegistry.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): CreaseRegistry reconcile — identity-preserving mint/update/destroy + test"
```

---

### Task 4: `Pattern` — the mesh side (`ExtractCreaseAdjacency` + `VertexPos`)

**Files:**
- Modify: `PieceSolver/Pattern.cs`
- Modify: `test/GradCheck/Program.cs`, `test/GradCheck/GradCheck.csproj`

**Interfaces:**
- Consumes: `CreaseId` (Task 1); `Pattern._mesh`, `PieceMap`, `EdgeKey`, `MeshOps.ForEachInteriorEdge`.
- Produces on `Pattern`: `Dictionary<CreaseId, HashSet<long>> ExtractCreaseAdjacency()` (interior cross-piece edges grouped by canonical pair) and `(float,float,float) VertexPos(int v)` (public position lookup over `_mesh`; safe on out-of-range → `(0,0,0)`). **No registry on Pattern** — the Doc owns it (Task 5).

- [ ] **Step 1: Write the failing test** — the extract's edge *union* must equal the existing `DeriveCreases`. Add to `test/GradCheck/Program.cs` (mirror `ObjRoundtripTest`; add the call near `UnweldTest();`):

```csharp
// with the other test calls:
CreaseAdjacencyMatchesDeriveTest();

static void CreaseAdjacencyMatchesDeriveTest()
{
    Console.WriteLine("=== ExtractCreaseAdjacency union == DeriveCreases (crease-as-real) ===");
    PlanktonMesh P = BuildBumpyGrid(7);
    int nF = P.Faces.Count, nV = P.Vertices.Count;
    double minx = double.MaxValue, maxx = double.MinValue;
    for (int v = 0; v < nV; v++) { double x = P.Vertices[v].X; if (x < minx) minx = x; if (x > maxx) maxx = x; }
    double mid = 0.5 * (minx + maxx);
    var pieceMap = new int[nF];
    for (int f = 0; f < nF; f++) { int[] fv = P.Faces.GetFaceVertices(f); double cx = 0; foreach (int v in fv) cx += P.Vertices[v].X; cx /= fv.Length; pieceMap[f] = cx < mid ? 0 : 1; }

    var pat = new Pattern(P, null); pat.PieceMap = pieceMap;
    var derived = pat.CreaseMap.Value;                 // old wholesale derive
    var adj = pat.ExtractCreaseAdjacency();
    int unionCount = 0; foreach (var kv in adj) unionCount += kv.Value.Count;
    bool countOk = unionCount == derived.Count;
    bool coverOk = true;
    foreach (long e in derived) { int hits = 0; foreach (var kv in adj) if (kv.Value.Contains(e)) hits++; if (hits != 1) { coverOk = false; break; } }
    bool pairOk = adj.Count == 1 && adj.ContainsKey(new CreaseId(0, 1));
    Console.WriteLine("  derived=" + derived.Count + " union=" + unionCount + " (" + countOk + ")  pairs=" + adj.Count + " (" + pairOk + ")  cover=" + coverOk);
    Console.WriteLine("  RESULT: " + ((countOk && coverOk && pairOk) ? "PASS" : "FAIL"));
}
```

- [ ] **Step 2: Add the crease sources to the bench compile set** — in `test/GradCheck/GradCheck.csproj` (after the existing `MeshOps.cs` line):

```xml
    <Compile Include="..\PieceSolver\Transient.cs" />
    <Compile Include="..\PieceSolver\Real.cs" />
    <Compile Include="..\PieceSolver\RenderData.cs" />
    <Compile Include="..\PieceSolver\PieceId.cs" />
    <Compile Include="..\PieceSolver\CreaseId.cs" />
    <Compile Include="..\PieceSolver\Crease.cs" />
    <Compile Include="..\PieceSolver\CreaseRegistry.cs" />
    <Compile Include="..\PieceSolver\Tx.cs" />
    <Compile Include="..\PieceSolver\Pattern.cs" />
```

> **Implementer note:** compiling `Pattern.cs` into net48 will name further Plankton/BCL-only deps (e.g. `SolvedPiece.cs`, `UnionFind`). Add each `<Compile Include>` the compiler names until green. Do **not** add WPF/GL files (`MeshView`, `MainWindow`, `View`, `Piecer`, `Doc` needs none of them either but is NOT needed for Task 4). If `Pattern` references a GL/WPF type, keep `ExtractCreaseAdjacency`/`VertexPos` dependency-light (mesh + PieceMap only) — they must be.

- [ ] **Step 3: Run to verify it fails** — Run: `dotnet build test/GradCheck/GradCheck.csproj -c Release` then `test/bin/Release/net48/GradCheck.exe`. Expected: build FAIL, `ExtractCreaseAdjacency` undefined.

- [ ] **Step 4: Implement in `PieceSolver/Pattern.cs`** (near `DeriveCreases`):

```csharp
// interior edges grouped by canonical {A,B} pair -> edge-key set. Same edge definition as DeriveCreases.
public System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>> ExtractCreaseAdjacency()
{
    var adj = new System.Collections.Generic.Dictionary<CreaseId, System.Collections.Generic.HashSet<long>>();
    if (_mesh == null || PieceMap == null) return adj;
    CreaseMachine.MeshOps.ForEachInteriorEdge(_mesh, (f1, f2, a, b) =>
    {
        if (f1 >= PieceMap.Length || f2 >= PieceMap.Length) return;
        int p1 = PieceMap[f1], p2 = PieceMap[f2];
        if (p1 == p2) return;
        var id = new CreaseId(p1, p2);
        if (!adj.TryGetValue(id, out var set)) { set = new System.Collections.Generic.HashSet<long>(); adj[id] = set; }
        set.Add(EdgeKey(a, b));
    });
    return adj;
}

// Position of a mesh vertex (for the Doc-owned CreaseRegistry's per-crease Lines). Safe on out-of-range.
public (float, float, float) VertexPos(int v)
{
    if (_mesh == null || v < 0 || v >= _mesh.Vertices.Count) return (0f, 0f, 0f);
    var p = _mesh.Vertices[v]; return ((float)p.X, (float)p.Y, (float)p.Z);
}
```

- [ ] **Step 5: Run to verify it passes** — the `crease-as-real` line prints `RESULT: PASS`; all other checks still PASS.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/Pattern.cs test/GradCheck/GradCheck.csproj test/GradCheck/Program.cs
git commit -m "feat(crease): Pattern.ExtractCreaseAdjacency + VertexPos (union == DeriveCreases) + bench gate"
```

---

### Task 5: `Doc` owns `Creases` + reconciles at its mutation chokepoints

**Files:**
- Modify: `PieceSolver/Doc.cs`
- Modify: `PieceSolver/MainWindow.xaml.cs` (`RelabelCreases`, one line)
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs` (Doc-integration test)

**Interfaces:**
- Consumes: `CreaseRegistry` (Task 3), `Pattern.ExtractCreaseAdjacency`/`VertexPos` (Task 4), existing `Doc` mutation methods.
- Produces on `Doc`: ctor `Doc()` constructing `Creases`; `public CreaseRegistry Creases { get; }` (registry over the current `Pattern`); `public void ReconcileCreases()`; a private `RaiseChanged()` = reconcile-then-`Changed`, wired into the four `Changed?.Invoke()` sites; `Rebind` clears `Creases`.

- [ ] **Step 1: Write the failing Doc-integration test** — a piece edit through a real `Doc` tx updates `Doc.Creases`, identity preserved. Append to `test/NodeModelTests/Program.cs`:

```csharp
// in Main():
DocReconcilesCreasesOnEdit();

static void DocReconcilesCreasesOnEdit()
{
    // 2x2 quad grid -> 4 faces; split L/R into pieces 0 and 1 (one seam {0,1}).
    var M = new Plankton.PlanktonMesh();
    // vertices: a 3x2 grid of points (x in {0,1,2}, y in {0,1}) -> 6 verts
    for (int x = 0; x <= 2; x++) for (int y = 0; y <= 1; y++) M.Vertices.Add(x, y, 0);
    int V(int x, int y) => x * 2 + y;
    M.Faces.AddFace(V(0, 0), V(1, 0), V(1, 1), V(0, 1));   // face 0 (left)
    M.Faces.AddFace(V(1, 0), V(2, 0), V(2, 1), V(1, 1));   // face 1 (right)
    var pat = new Pattern(M, null); pat.PieceMap = new int[] { 0, 1 };
    var doc = new Doc(); doc.Rebind(pat); doc.ReconcileCreases();
    Assert(doc.Creases.Items.ContainsKey(new CreaseId(0, 1)), "seam {0,1} minted");
    var c01 = doc.Creases.Items[new CreaseId(0, 1)];

    // move face 1 into piece 0 via a tx -> the two faces are now one piece -> no seam
    using (var tx = doc.OpenTx()) { tx.Apply(new PieceDelta(new System.Collections.Generic.List<Op> { new Op(1, 1, 0) })); tx.Run(); }
    Assert(doc.Creases.Count == 0, "merged -> the seam's Crease destroyed (Doc reconciled on the tx)");
    // undo -> seam back
    doc.Undo();
    Assert(doc.Creases.Items.ContainsKey(new CreaseId(0, 1)), "undo re-derives the seam (Doc reconciled on Invert)");
}
```

- [ ] **Step 2: Expand the test compile set** — `NodeModelTests` needs `Doc`/`Pattern`/`Tx` + Plankton now. Add a Plankton reference and the sources to `NodeModelTests.csproj`:

```xml
    <Reference Include="Plankton"><HintPath>..\..\lib\Plankton.dll</HintPath></Reference>
    <!-- and the compiles (add any further deps the compiler names — all Plankton/BCL): -->
    <Compile Include="..\..\PieceSolver\PieceId.cs" />
    <Compile Include="..\..\PieceSolver\Tx.cs" />
    <Compile Include="..\..\PieceSolver\Pattern.cs" />
    <Compile Include="..\..\PieceSolver\Doc.cs" />
    <Compile Include="..\..\src\MeshOps.cs" />
```

> **Implementer note:** `Pattern`/`Doc` pull `SolvedPiece.cs`, `UnionFind`, `Commands.cs`?, etc. — add each `<Compile>` the net8 compiler names, all Plankton/BCL. If a GL/WPF type appears, STOP: that means `Doc`/`Pattern` gained a view dependency that shouldn't be there — report it rather than dragging WPF into the test.

- [ ] **Step 3: Run to verify it fails** — Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`. Expected: build FAIL — `Doc.Creases` / `Doc.ReconcileCreases` / `Doc()` ctor undefined.

- [ ] **Step 4: Implement the Doc changes in `PieceSolver/Doc.cs`**

Add the ctor + registry + reconcile (near the `Pieces` property):

```csharp
public CreaseRegistry Creases { get; }
public Doc() { Creases = new CreaseRegistry(v => Pattern != null ? Pattern.VertexPos(v) : (0f, 0f, 0f)); }

// Reconcile the Crease Reals against the current partition (mesh + PieceMap). Public for the non-tx Seed path
// (RelabelCreases); the tx path reconciles automatically via RaiseChanged.
public void ReconcileCreases() { if (Pattern != null) Creases.Reconcile(Pattern.ExtractCreaseAdjacency()); }

// The single "a mutation completed" fan-out: reconcile the Creases, then notify. Replaces the bare Changed
// invocations below so every partition change keeps Doc.Creases in lockstep.
void RaiseChanged() { ReconcileCreases(); Changed?.Invoke(); }
```

Replace the four `Changed?.Invoke()` sites with `RaiseChanged()`:
- `Undo()` (line ~140): `... InvertInternal(d); _redo.Push(d); Record("undo"); RaiseChanged(); }`
- `Redo()` (line ~141): `... ApplyInternal(d); _undo.Push(d); Record("redo"); RaiseChanged(); }`
- `ApplyLive(d)` (line ~145): `{ ApplyInternal(d); RaiseChanged(); }`
- `CloseTx` rollback (line ~162): `if (parts.Count > 0) RaiseChanged();`

Clear the registry on `Rebind` (line ~93), before/with `Pieces.ClearSilent()`:

```csharp
public void Rebind(Pattern pattern) { _open?.Cancel(); Pattern = pattern; _undo.Clear(); _redo.Clear(); _open = null; Pieces.ClearSilent(); Creases.Clear(); }
```

- [ ] **Step 5: Wire the non-tx Seed path** — in `PieceSolver/MainWindow.xaml.cs`, `RelabelCreases()`, after `_doc.Pattern?.Seed();` (and its `Invalidate()`), add:

```csharp
            _doc.ReconcileCreases();   // Seed re-partitioned outside a tx -> reconcile the Crease Reals
```

- [ ] **Step 6: Run to verify it passes** — Run: `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`. Expected: `ALL PASS`. Then `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.

- [ ] **Step 7: Commit**

```bash
git add PieceSolver/Doc.cs PieceSolver/MainWindow.xaml.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): Doc owns Creases; reconcile on tx apply/undo/redo + Seed; Rebind clears + Doc-integration test"
```

---

### Task 6: Re-source the render from `Doc.Creases` (behavior-preserving)

**Files:**
- Modify: `PieceSolver/MainWindow.xaml.cs` (`RebuildCreaseOverlay`, the `_creaseDirty` upload in `OnRender`)
- Modify: `PieceSolver/Pattern.cs` (retire `CreaseLines`; keep `CreaseMap` as the propose flood-seed bootstrap)

**Interfaces:**
- Consumes: `Doc.Creases` (Task 5), `CreaseRegistry.EdgeCount`/`All` (Task 3), `Crease.Lines`.
- Produces: `RebuildCreaseOverlay` sets `_creaseCount = _doc.Creases.EdgeCount`; the `OnRender` crease-upload concatenates `_doc.Creases.All`'s `Lines.Value.Segments` and feeds `_renderer.SetCreases(...)`. **`Pattern.CreaseLines` removed;** `Pattern.CreaseMap` retained **only** for the propose bootstrap (`SeedCreaseEdges.Supply` + `Seed.Peek`).

- [ ] **Step 1: Re-source `RebuildCreaseOverlay`** — replace the `CreaseMap.Value.Count` read:

```csharp
void RebuildCreaseOverlay()
{
    _creaseCount = _doc.Creases?.EdgeCount ?? 0;   // gates ShowCreases + status; now from the Crease Reals
    _creaseDirty = true;
    _gl?.InvalidateVisual();
}
```

- [ ] **Step 2: Re-source the `OnRender` crease upload** — replace the `_doc.Pattern.CreaseLines.Value` read (the `_creaseDirty` block) with a concatenation over the registry:

```csharp
if (_creaseDirty && _doc.Creases != null && _renderer != null)
{
    var pts = new System.Collections.Generic.List<float>();
    foreach (var c in _doc.Creases.All) { var seg = c.Lines.Value.Segments; if (seg != null) pts.AddRange(seg); }
    _renderer.SetCreases(pts.ToArray());
    _creaseDirty = false;
}
```

- [ ] **Step 3: Retire `Pattern.CreaseLines`** — in `Pattern.cs`, remove the `CreaseLines` field + `DeriveCreaseLines` + its `AddDownstream`/`CreaseMap.AddDownstream(CreaseLines)` wiring. **Keep** `CreaseMap` + `DeriveCreases` (the propose flood-seed still `Supply`s + `Peek`s it). Add a comment on `CreaseMap` that it is now ONLY the pre-piece propose bootstrap; the rendered creases are `Doc.Creases`.

- [ ] **Step 4: Grep for stragglers** — Run: `grep -rn "CreaseLines" PieceSolver/`. Expected: zero hits after the removals (fix any remaining consumer to read `Doc.Creases`).

- [ ] **Step 5: Build**

Run: `dotnet build PieceSolver/PieceSolver.csproj -c Release`
Expected: `0 Error(s)`. (If `CreaseLines` is referenced elsewhere, Step 4 named it — re-source it.)

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/MainWindow.xaml.cs PieceSolver/Pattern.cs
git commit -m "feat(crease): render creases from Doc.Creases; retire Pattern.CreaseLines (behavior-preserving)"
```

---

### Task 7: Verify behavior-preservation in the app (manual launch check)

**Files:** none.

- [ ] **Step 1: Launch** — `dotnet build PieceSolver/PieceSolver.csproj -c Release`; stop any running instance; run `PieceSolver/bin/Release/net8.0-windows/PieceSolver.exe`.

- [ ] **Step 2: Propose → creases identical.** Import an STL, **Propose creases**, Accept. **Expected:** the crease wires render exactly as before this plan.

- [ ] **Step 3: Edit pieces → creases update by identity.** Paint / carve / merge. **Expected:** crease wires update live to the new boundaries (no orphaned/missing segments); a merge of two adjacent pieces removes that seam; a new adjacency adds one. The reconcile fires via the Doc's tx `RaiseChanged`.

- [ ] **Step 4: Undo/redo → creases revert.** `Ctrl+Z`/`Ctrl+Y`. **Expected:** crease wires track the reverted/reapplied partition exactly (reconcile runs on `Undo`/`Redo`).

- [ ] **Step 5: Load/subdivide/revert → `Doc.Creases` reset then re-derived.** **Expected:** `Rebind` clears the registry; the next propose/`Seed` re-mints — creases correct on the new mesh, no crash.

- [ ] **Step 6: Commit a note** — `git commit --allow-empty -m "chore(crease): Phase 1 (Crease as Doc-owned Real) verified behavior-preserving in app"`

---

## Self-Review

**Spec coverage (CREASE-REAL.md Phase 1 + §Identity/Lifecycle):**
- "Crease becomes a Real, owns edge set + lines" → Task 2. ✅
- "`Doc.Creases` registry (Doc-owned, first-class)" → Task 5 (Doc ctor + `Creases` + reconcile wiring). ✅ *(The chosen ownership — user-approved B: Doc owns it; `ITxAble`/undoable Closed-Weight is Phase 2.)*
- "Identity = {A,B}, canonical A=lower; modify updates edge set in place" → Tasks 1, 3, 5. ✅
- "Ops persist by identity (Seed/Carve/Delete/Grow/Merge/DelPiece/Subdivide)" → Task 5: all piece edits funnel through the Doc tx (`ApplyLive`/`Undo`/`Redo` → `RaiseChanged` → reconcile); `Seed` reconciles via `RelabelCreases`; `Subdivide` rebinds → clears → re-derives. ✅ *(Wholesale reconcile, not per-op incremental — same identity result.)*
- "Interior piece-pair edges only; hull skipped" → Task 4 (`ForEachInteriorEdge`). ✅
- "Behavior-preserving render" → Task 6 (union of Crease Lines == old union) + Task 7. ✅
- "Phase 1 no Closed/Weight, nothing to reset" → Global Constraint; stateless reconcile on apply+invert. ✅
- **`creaseVisual` per-crease colouring (two-thick/one-thin, red→green/blue) is Phase 2** — Task 6 keeps the single monochrome union render. Not a gap. ✅

**Placeholder scan:** none — code steps have full code; the two "add deps the compiler names" notes are explicit sub-steps, not vague ("add error handling") placeholders; manual steps have exact expected observations.

**Type consistency:** `CreaseId(int,int)`/`.A/.B/.Key` (Tasks 1,3,4,5); `Crease(CreaseId, Func<int,(float,float,float)>)`/`.Edges`/`.SetEdges`/`.Lines` (2,3,6); `CreaseRegistry(Func<int,(float,float,float)>)`/`.Reconcile(Dictionary<CreaseId,HashSet<long>>)`/`.Items`/`.All`/`.Count`/`.EdgeCount`/`.Clear` (3,5,6); `Pattern.ExtractCreaseAdjacency()`/`.VertexPos(int)` (4,5); `Doc()`/`Doc.Creases`/`Doc.ReconcileCreases()`/`RaiseChanged()` (5,6). `Op(face,from,to)`/`PieceDelta(List<Op>)` match Tx.cs.

**Sign-off items (all user-approved this session):** (1) Doc owns the registry [B]; (2) wholesale reconcile wired into the Doc's `Changed` fan-out (frozen-path touch approved); (3) `ITxAble` deferred to Phase 2; (4) expanding the two test projects' compile sets (test-only).
