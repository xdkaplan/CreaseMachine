# Crease-as-a-Real — Phase 1 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Promote `Crease` from a derived Transient (`Pattern.CreaseMap`/`CreaseLines`, grown wholesale from `PieceMap`) to an **authored Real** with stable identity keyed by its `{A,B}` piece pair, held in the Doc's own `Doc.Creases` collection and **reconciled by a Doc mutation the tx triggers** — behavior-preserving at the render level, with **no deform state** (`Closed`/`Weight` are Phase 2).

**Architecture:** A `Crease : Real` (in the new `PieceSolver/Reals/` folder) owns its `CreaseId {A,B}` + edge set + a `Lines` render Transient. The **Doc owns the collection** — `Doc.Creases` (an `IReadOnlyDictionary<CreaseId, Crease>` over a private dict) — and a **`Doc.ReconcileCreases()` mutation** diffs it against the current partition (mint new pairs, update surviving pairs' edges in place = identity, destroy absent). This reconcile is **the Doc's response to a tx**, not a Crease-specific mechanism: it is invoked from the Doc's mutation-completion fan-out (`RaiseChanged()`, wrapping the four `Changed?.Invoke()` sites) and from the non-tx `Seed`; `Rebind` clears it. When more derived Reals arrive (Splines/Joins), they reconcile the same way. `Pattern` supplies the mesh-side inputs `ExtractCreaseAdjacency()` and `VertexPos(v)`. The render re-sources from `Doc.Creases`; `Pattern.CreaseMap` survives only as the propose flood-seed bootstrap; `Pattern.CreaseLines` retires.

**Tech Stack:** C# / .NET 8 (PieceSolver WPF app) + .NET 4.8 (GradCheck bench); Plankton mesh; the in-house Real/Transient node model. Tests: `test/NodeModelTests` (net8, expand its compile set) and `test/GradCheck` (net48).

## Global Constraints

- **Doc-orchestration touch is APPROVED (user, this session).** The reconcile is a **Doc mutation the tx calls** — this plan wraps the Doc's four `Changed?.Invoke()` sites in a `RaiseChanged()` (reconcile-then-notify), adds `Doc.Creases` + `Doc.ReconcileCreases()` + a `Doc()` ctor + a `Rebind` clear. **No delta-shape change; no change to `Run`/`OpenTx`/`CloseTx`/`Undo`/`Redo` semantics** (only the `Changed` fire is wrapped). `ITxAble` for Creases is **deferred to Phase 2**.
- **Naming (user's call, this session):** the collection is **`Doc.Creases`** — **there is no `CreaseRegistry` class.** Concrete Real types (`Crease`, `CreaseId`) live in **`PieceSolver/Reals/`**. Other names (`Doc.ReconcileCreases`, `Pattern.ExtractCreaseAdjacency`, `Pattern.VertexPos`, `Crease.Edges`) are accepted on sign-off; coin nothing else.
- **Phase 1 = NO `Closed`/`Weight`, NO `creaseVisual` per-crease colouring, NO reset-on-modify.** The reconcile is **stateless** (a pure function of `PieceMap`); it runs on apply AND invert. The coloured per-crease render is Phase 2.
- **Identity = the `{A,B}` piece pair, canonical `A = min(a,b)`.** A `Crease` is always an **interior** piece-pair edge (`ForEachInteriorEdge` gives interior edges only).
- **Behavior-preserving render:** creases look pixel-identical to today.
- **Crease edge definition (unchanged):** interior edge where `PieceMap[f1] != PieceMap[f2]`. Edge key = `Pattern.EdgeKey(a,b)`.
- Every task ends **build-green + committed**; touched test projects pass.

---

### Task 1: `CreaseId` — the `{A,B}` identity handle (in `Reals/`)

**Files:**
- Create: `PieceSolver/Reals/CreaseId.cs`
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs`

**Interfaces:**
- Produces: `readonly struct CreaseId : IEquatable<CreaseId>` — `int A, B` (canonical `A <= B`), `CreaseId(int,int)`, `long Key`, equality, `static string Name(int)`.

- [ ] **Step 1: Write the failing test** — append to `test/NodeModelTests/Program.cs` (call in `Main` before `Console.WriteLine("ALL PASS")`):

```csharp
// in Main():
CreaseIdCanonicalAndEquates();

static void CreaseIdCanonicalAndEquates()
{
    var x = new CreaseId(5, 2); var y = new CreaseId(2, 5);
    Assert(x.A == 2 && x.B == 5, "CreaseId canonicalizes A=min,B=max");
    Assert(x.Equals(y) && x == y, "order-independent equality");
    Assert(x.GetHashCode() == y.GetHashCode(), "order-independent hash");
    Assert(new CreaseId(2, 5) != new CreaseId(2, 6), "distinct pairs differ");
    Assert(CreaseId.Name(1) == "1 Crease" && CreaseId.Name(3) == "3 Creases", "plural name");
}
```

- [ ] **Step 2: Add to the compile set** — in `NodeModelTests.csproj`: `<Compile Include="..\..\PieceSolver\Reals\CreaseId.cs" />`

- [ ] **Step 3: Run to verify it fails** — `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`. Expected: build FAIL, `CreaseId` undefined.

- [ ] **Step 4: Write `PieceSolver/Reals/CreaseId.cs`**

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

- [ ] **Step 5: Run to verify it passes** — Expected: `ALL PASS`.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/Reals/CreaseId.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): CreaseId {A,B} handle in Reals/ (canonical A=min) + test"
```

---

### Task 2: `Crease : Real` — identity + edge set + lines Transient (in `Reals/`)

**Files:**
- Create: `PieceSolver/Reals/Crease.cs`
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs`

**Interfaces:**
- Consumes: `CreaseId` (Task 1); `Real`, `Transient<T>`, `RenderData`, `RenderKind`.
- Produces: `sealed class Crease : Real` — `CreaseId Id`, `HashSet<long> Edges` (get), `Transient<RenderData> Lines`, ctor `Crease(CreaseId, Func<int,(float,float,float)> vertexPos)`, `override string Name`, `override Transient<RenderData> Geometry => Lines`, `void SetEdges(HashSet<long>)`. `Lines` GROWS from `Edges` + `vertexPos` (mesh-free testable).

- [ ] **Step 1: Write the failing test** — append to `Program.cs`:

```csharp
// in Main():
CreaseLinesGrowFromEdges();

static void CreaseLinesGrowFromEdges()
{
    (float, float, float) Pos(int i) => (i, 0f, 0f);
    var c = new Crease(new CreaseId(0, 1), Pos);
    c.SetEdges(new System.Collections.Generic.HashSet<long> { ((long)2 << 32) | (uint)3 });
    var rd = c.Lines.Value;
    Assert(rd.Segments.Length == 6, "one edge -> 2 endpoints * 3 floats");
    Assert(rd.Segments[0] == 2f && rd.Segments[3] == 3f, "endpoints at x=2 and x=3");
    c.SetEdges(new System.Collections.Generic.HashSet<long>());
    Assert(c.Lines.Value.Segments.Length == 0, "cleared edges -> empty lines after regrow");
}
```

- [ ] **Step 2: Add to the compile set** — `<Compile Include="..\..\PieceSolver\Reals\Crease.cs" />`

- [ ] **Step 3: Run to verify it fails** — Expected: build FAIL, `Crease` undefined.

- [ ] **Step 4: Write `PieceSolver/Reals/Crease.cs`**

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
            AddDownstream(Lines);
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
git add PieceSolver/Reals/Crease.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): Crease Real in Reals/ (Id + Edges + grown Lines) + test"
```

---

### Task 3: `Pattern` — the mesh side (`ExtractCreaseAdjacency` + `VertexPos`)

**Files:**
- Modify: `PieceSolver/Pattern.cs`
- Modify: `test/GradCheck/Program.cs`, `test/GradCheck/GradCheck.csproj`

**Interfaces:**
- Consumes: `CreaseId` (Task 1); `Pattern._mesh`, `PieceMap`, `EdgeKey`, `MeshOps.ForEachInteriorEdge`.
- Produces on `Pattern`: `Dictionary<CreaseId, HashSet<long>> ExtractCreaseAdjacency()`; `(float,float,float) VertexPos(int v)`.

- [ ] **Step 1: Write the failing test** — extract's edge union == `DeriveCreases`. Add to `test/GradCheck/Program.cs` (near `UnweldTest();`):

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
    var derived = pat.CreaseMap.Value;
    var adj = pat.ExtractCreaseAdjacency();
    int unionCount = 0; foreach (var kv in adj) unionCount += kv.Value.Count;
    bool countOk = unionCount == derived.Count, coverOk = true;
    foreach (long e in derived) { int hits = 0; foreach (var kv in adj) if (kv.Value.Contains(e)) hits++; if (hits != 1) { coverOk = false; break; } }
    bool pairOk = adj.Count == 1 && adj.ContainsKey(new CreaseId(0, 1));
    Console.WriteLine("  derived=" + derived.Count + " union=" + unionCount + " (" + countOk + ")  pairs=" + adj.Count + " (" + pairOk + ")  cover=" + coverOk);
    Console.WriteLine("  RESULT: " + ((countOk && coverOk && pairOk) ? "PASS" : "FAIL"));
}
```

- [ ] **Step 2: Add crease sources to the bench compile set** — in `test/GradCheck/GradCheck.csproj` (after `MeshOps.cs`):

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

> **Implementer note:** compiling `Pattern.cs` into net48 will name further Plankton/BCL-only deps (`SolvedPiece.cs`, `UnionFind`, …). Add each `<Compile Include>` the compiler names until green. Do **not** add WPF/GL files; keep `ExtractCreaseAdjacency`/`VertexPos` mesh + PieceMap only.

- [ ] **Step 3: Run to verify it fails** — `dotnet build test/GradCheck/GradCheck.csproj -c Release` then run the exe. Expected: build FAIL, `ExtractCreaseAdjacency` undefined.

- [ ] **Step 4: Implement in `Pattern.cs`** (near `DeriveCreases`):

```csharp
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

public (float, float, float) VertexPos(int v)
{
    if (_mesh == null || v < 0 || v >= _mesh.Vertices.Count) return (0f, 0f, 0f);
    var p = _mesh.Vertices[v]; return ((float)p.X, (float)p.Y, (float)p.Z);
}
```

- [ ] **Step 5: Run to verify it passes** — the `crease-as-real` line prints `RESULT: PASS`; all other checks PASS.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/Pattern.cs test/GradCheck/GradCheck.csproj test/GradCheck/Program.cs
git commit -m "feat(crease): Pattern.ExtractCreaseAdjacency + VertexPos (union == DeriveCreases) + bench gate"
```

---

### Task 4: `Doc.Creases` + the reconcile mutation the tx triggers

**Files:**
- Modify: `PieceSolver/Doc.cs`
- Modify: `PieceSolver/MainWindow.xaml.cs` (`RelabelCreases`, one line)
- Modify: `test/NodeModelTests/NodeModelTests.csproj`, `test/NodeModelTests/Program.cs`

**Interfaces:**
- Consumes: `CreaseId`, `Crease` (Tasks 1–2), `Pattern.ExtractCreaseAdjacency`/`VertexPos` (Task 3), existing `Doc` mutation methods.
- Produces on `Doc`: ctor `Doc()`; `public IReadOnlyDictionary<CreaseId, Crease> Creases` (over a private `_creases`); `public void ReconcileCreases()` (the diff — the Doc mutation); a private `RaiseChanged()` (reconcile-then-`Changed`) wired into the four `Changed?.Invoke()` sites; `Rebind` clears `_creases`.

- [ ] **Step 1: Write the failing Doc-integration test** — a piece edit through a real `Doc` tx updates `Doc.Creases`, undo re-derives. Append to `test/NodeModelTests/Program.cs`:

```csharp
// in Main():
DocReconcilesCreasesOnEdit();

static void DocReconcilesCreasesOnEdit()
{
    var M = new Plankton.PlanktonMesh();
    for (int x = 0; x <= 2; x++) for (int y = 0; y <= 1; y++) M.Vertices.Add(x, y, 0);   // 3x2 grid -> 6 verts
    int V(int x, int y) => x * 2 + y;
    M.Faces.AddFace(V(0, 0), V(1, 0), V(1, 1), V(0, 1));   // face 0 (left)
    M.Faces.AddFace(V(1, 0), V(2, 0), V(2, 1), V(1, 1));   // face 1 (right)
    var pat = new Pattern(M, null); pat.PieceMap = new int[] { 0, 1 };
    var doc = new Doc(); doc.Rebind(pat); doc.ReconcileCreases();
    Assert(doc.Creases.ContainsKey(new CreaseId(0, 1)), "seam {0,1} minted");
    var c01 = doc.Creases[new CreaseId(0, 1)];

    using (var tx = doc.OpenTx()) { tx.Apply(new PieceDelta(new System.Collections.Generic.List<Op> { new Op(1, 1, 0) })); tx.Run(); }
    Assert(doc.Creases.Count == 0, "merged -> the seam's Crease destroyed (Doc reconciled on the tx)");
    doc.Undo();
    Assert(doc.Creases.ContainsKey(new CreaseId(0, 1)), "undo re-derives the seam (Doc reconciled on Invert)");
}
```

- [ ] **Step 2: Expand the test compile set** — `NodeModelTests` needs `Doc`/`Pattern`/`Tx` + Plankton. In `NodeModelTests.csproj`:

```xml
    <Reference Include="Plankton"><HintPath>..\..\lib\Plankton.dll</HintPath></Reference>
    <Compile Include="..\..\PieceSolver\PieceId.cs" />
    <Compile Include="..\..\PieceSolver\Tx.cs" />
    <Compile Include="..\..\PieceSolver\Pattern.cs" />
    <Compile Include="..\..\PieceSolver\Doc.cs" />
    <Compile Include="..\..\src\MeshOps.cs" />
```

> **Implementer note:** `Pattern`/`Doc` pull further Plankton/BCL deps (`SolvedPiece.cs`, `UnionFind`, …) — add each `<Compile>` the compiler names. If a GL/WPF type appears, STOP and report — `Doc`/`Pattern` should not have a view dependency.

- [ ] **Step 3: Run to verify it fails** — `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release`. Expected: build FAIL — `Doc.Creases`/`Doc.ReconcileCreases`/`Doc()` undefined.

- [ ] **Step 4: Implement the Doc changes in `Doc.cs`** — add near the `Pieces` property:

```csharp
readonly System.Collections.Generic.Dictionary<CreaseId, Crease> _creases = new System.Collections.Generic.Dictionary<CreaseId, Crease>();
public System.Collections.Generic.IReadOnlyDictionary<CreaseId, Crease> Creases => _creases;
public Doc() { }   // (present so future ctor wiring has a home; the vertexPos closure reads Pattern live below)

// The Doc's response to a partition mutation: bring the derived Reals (today: Creases) back in sync with the
// Store. A tx mutates PieceMap; this reconciles Doc.Creases from it — mint new {A,B} pairs, update surviving
// pairs' edge sets IN PLACE (identity preserved), destroy absent pairs. Public for the non-tx Seed path.
// When more derived Reals land (Splines/Joins), each reconciles here the same way.
public void ReconcileCreases()
{
    if (Pattern == null) return;
    var adj = Pattern.ExtractCreaseAdjacency();
    System.Collections.Generic.List<CreaseId> gone = null;
    foreach (var id in _creases.Keys) if (!adj.ContainsKey(id)) (gone ??= new System.Collections.Generic.List<CreaseId>()).Add(id);
    if (gone != null) foreach (var id in gone) _creases.Remove(id);
    foreach (var kv in adj)
    {
        if (!_creases.TryGetValue(kv.Key, out var c)) { c = new Crease(kv.Key, v => Pattern.VertexPos(v)); _creases[kv.Key] = c; }
        c.SetEdges(kv.Value);
    }
}

// The single "a mutation completed" fan-out: reconcile derived Reals, then notify. Replaces the bare Changed
// invocations so every partition change keeps Doc.Creases in lockstep.
void RaiseChanged() { ReconcileCreases(); Changed?.Invoke(); }
```

Replace the four `Changed?.Invoke()` sites with `RaiseChanged()`: `Undo()` (~140), `Redo()` (~141), `ApplyLive()` (~145), `CloseTx` rollback (~162: `if (parts.Count > 0) RaiseChanged();`).

Clear the collection on `Rebind` (~93): add `_creases.Clear();` alongside `Pieces.ClearSilent();`.

- [ ] **Step 5: Wire the non-tx Seed path** — in `MainWindow.xaml.cs`, `RelabelCreases()`, after `_doc.Pattern?.Seed();`/`Invalidate();`:

```csharp
            _doc.ReconcileCreases();   // Seed re-partitioned outside a tx -> reconcile the derived Creases
```

- [ ] **Step 6: Run to verify it passes** — `dotnet run --project test/NodeModelTests/NodeModelTests.csproj -c Release` → `ALL PASS`; then `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.

- [ ] **Step 7: Commit**

```bash
git add PieceSolver/Doc.cs PieceSolver/MainWindow.xaml.cs test/NodeModelTests/NodeModelTests.csproj test/NodeModelTests/Program.cs
git commit -m "feat(crease): Doc.Creases + reconcile mutation the tx triggers (apply/undo/redo + Seed) + integration test"
```

---

### Task 5: Re-source the render from `Doc.Creases` (behavior-preserving)

**Files:**
- Modify: `PieceSolver/MainWindow.xaml.cs` (`RebuildCreaseOverlay`, the `_creaseDirty` upload in `OnRender`)
- Modify: `PieceSolver/Pattern.cs` (retire `CreaseLines`; keep `CreaseMap` as the propose bootstrap)

**Interfaces:**
- Consumes: `Doc.Creases` (Task 4), `Crease.Edges`/`Lines`.
- Produces: `RebuildCreaseOverlay` sets `_creaseCount` from the `Doc.Creases` edge union; the `OnRender` crease-upload concatenates each `Crease.Lines.Value.Segments`. **`Pattern.CreaseLines` removed;** `Pattern.CreaseMap` kept only for the propose bootstrap.

- [ ] **Step 1: Re-source `RebuildCreaseOverlay`**

```csharp
void RebuildCreaseOverlay()
{
    int n = 0; if (_doc.Creases != null) foreach (var c in _doc.Creases.Values) n += c.Edges.Count;
    _creaseCount = n;             // gates ShowCreases + status; now the Crease Reals' edge union
    _creaseDirty = true;
    _gl?.InvalidateVisual();
}
```

- [ ] **Step 2: Re-source the `OnRender` crease upload** (the `_creaseDirty` block):

```csharp
if (_creaseDirty && _doc.Creases != null && _renderer != null)
{
    var pts = new System.Collections.Generic.List<float>();
    foreach (var c in _doc.Creases.Values) { var seg = c.Lines.Value.Segments; if (seg != null) pts.AddRange(seg); }
    _renderer.SetCreases(pts.ToArray());
    _creaseDirty = false;
}
```

- [ ] **Step 3: Retire `Pattern.CreaseLines`** — in `Pattern.cs`, remove the `CreaseLines` field + `DeriveCreaseLines` + `CreaseMap.AddDownstream(CreaseLines)`. **Keep** `CreaseMap` + `DeriveCreases` (the propose flood-seed `Supply`s + `Peek`s it); comment that `CreaseMap` is now ONLY the pre-piece propose bootstrap — the rendered creases are `Doc.Creases`.

- [ ] **Step 4: Grep for stragglers** — `grep -rn "CreaseLines" PieceSolver/`. Expected: zero hits (re-source any remaining consumer to `Doc.Creases`).

- [ ] **Step 5: Build** — `dotnet build PieceSolver/PieceSolver.csproj -c Release` → `0 Error(s)`.

- [ ] **Step 6: Commit**

```bash
git add PieceSolver/MainWindow.xaml.cs PieceSolver/Pattern.cs
git commit -m "feat(crease): render creases from Doc.Creases; retire Pattern.CreaseLines (behavior-preserving)"
```

---

### Task 6: Verify behavior-preservation in the app (manual launch check)

**Files:** none.

- [ ] **Step 1: Launch** — build; stop any running instance; run `PieceSolver/bin/Release/net8.0-windows/PieceSolver.exe`.
- [ ] **Step 2: Propose → creases identical.** Import STL, Propose, Accept. **Expected:** crease wires render exactly as before.
- [ ] **Step 3: Edit → creases update by identity.** Paint/carve/merge. **Expected:** wires update live; a merge removes that seam, a new adjacency adds one (reconcile via the Doc tx `RaiseChanged`).
- [ ] **Step 4: Undo/redo → creases revert.** `Ctrl+Z`/`Ctrl+Y`. **Expected:** wires track the reverted partition (reconcile on `Undo`/`Redo`).
- [ ] **Step 5: Load/subdivide/revert → cleared then re-derived.** **Expected:** `Rebind` clears `Doc.Creases`; next propose/`Seed` re-mints; no crash.
- [ ] **Step 6:** `git commit --allow-empty -m "chore(crease): Phase 1 (Crease as Doc-owned Real) verified in app"`

---

## Self-Review

**Spec coverage (CREASE-REAL.md Phase 1 + §Identity/Lifecycle):**
- "Crease becomes a Real, owns edge set + lines" → Task 2 (in `Reals/`). ✅
- "`Doc.Creases` registry (Doc-owned)" → Task 4 — `Doc.Creases` collection; **no `CreaseRegistry` class**; the reconcile is a Doc mutation the tx triggers. ✅
- "Identity = {A,B}, canonical A=lower; modify updates edge set in place" → Tasks 1, 4. ✅
- "Ops persist by identity (Seed/Carve/Delete/Grow/Merge/DelPiece/Subdivide)" → all piece edits funnel through the Doc tx (`ApplyLive`/`Undo`/`Redo` → `RaiseChanged` → `ReconcileCreases`); `Seed` reconciles via `RelabelCreases`; `Subdivide` rebinds → clears → re-derives. ✅ *(Wholesale reconcile; same identity result.)*
- "Interior piece-pair edges only" → Task 3 (`ForEachInteriorEdge`). ✅
- "Behavior-preserving render" → Task 5 + Task 6. ✅
- "Phase 1 no Closed/Weight, nothing to reset" → Global Constraint; stateless reconcile. ✅
- **`creaseVisual` per-crease colouring is Phase 2** — Task 5 keeps the monochrome union render. Not a gap. ✅

**Placeholder scan:** none. The two "add deps the compiler names" notes are explicit sub-steps.

**Type consistency:** `CreaseId(int,int)`/`.A/.B/.Key` (1,3,4); `Crease(CreaseId, Func<int,(float,float,float)>)`/`.Edges`/`.SetEdges`/`.Lines` (2,4,5); `Pattern.ExtractCreaseAdjacency()`/`.VertexPos(int)` (3,4); `Doc()`/`Doc.Creases` (IReadOnlyDictionary)/`Doc.ReconcileCreases()`/`RaiseChanged()` (4,5). `Op(face,from,to)`/`PieceDelta(List<Op>)` match Tx.cs.

**Sign-off items (all user-approved this session):** (1) Doc owns the collection `Doc.Creases`, no `CreaseRegistry`; (2) the reconcile is a Doc mutation wired into the Doc's `Changed` fan-out (frozen-path touch approved); (3) `Crease`/`CreaseId` in `PieceSolver/Reals/`; (4) `ITxAble` deferred to Phase 2; (5) test-only compile-set expansion.
