# Seam-gap ribbon — red bridging mesh over Free-float seam gaps

> **Status: SPEC — not yet implemented.** A client-presentation visual: draw a red mesh spanning the gap
> between two developed pieces along their shared seam, so "here's where it doesn't zip up" reads at a glance.
> Design settled in a 2026-07-01 brainstorm (propose→accept; the user's call). Spec lives in `docs/specs/`
> per project convention (alongside SAVE-OPEN / INCREMENTAL-SOLVE), not the skill default.

Builds on Free-float develop ([CURVED-CREASE-DEVELOP.md](CURVED-CREASE-DEVELOP.md) §2 / INCREMENTAL-SOLVE.md)
and the welded-mesh-reconstructs-creases insight ([SAVE-OPEN.md](SAVE-OPEN.md)).

---

# Part 1 — Design Note

## The problem it visualizes

In **Free-float** develop each piece flattens/develops independently with only its crease corners pinned, so
adjacent pieces **gap or overlap** along their shared seam. That gap *is* the fabrication error. For a client
presentation we want it shown literally: a red surface bridging the two pieces' now-separated seam edges —
flat/invisible where the seam closes tight, opening into red exactly where it doesn't.

## Geometry: a per-edge quad ribbon

For each **authoring seam edge** `(a,b)` shared by pieces **P** and **Q** (an interior edge of the welded
authoring mesh whose two faces are in different groups), emit one quad joining P's developed edge to Q's:

```
quad = [ devP(a), devP(b), devQ(b), devQ(a) ]   (as two triangles)
```

A quad-strip runs the length of every seam. Where the seam is closed the quad is ~zero-area (invisible);
where P and Q separated it opens into visible surface. **Bridges gaps AND overlaps** — an overlap just yields
a folded quad; both are errors worth showing. Curved seams and gaps that vary along the seam are handled
naturally (it's per-edge). Junctions where 3+ pieces meet need no special case — each seam is an independent
P/Q pair.

## Where the data comes from (why the bake builds it — approach A)

The correspondence is only cleanly available **inside `RunBakeFreeFloat`**, where the per-piece developed
positions and the unweld maps still exist (after `CombineMeshes` the per-piece identity is flattened). Two
lookups, both from data the bake already has:

- **`devPos[u]`** — developed position of each develop-mesh vertex `u`, gathered from the per-piece
  components + their `vmaps` (`vmaps[c][lv] = u` → `comps[c].Vertices[lv]` is the developed position).
- **`vertOf[(authoringVertex, piece)] = u`** — from the unweld map (`unweldVMap[u] = authoring vertex`) and
  `pieceOf(u)` (`= pieceMap[any face using u]`; the develop mesh is face-1:1 with authoring, unwelded BY
  region, so each `u` belongs to exactly one piece).

Then iterate the **authoring welded mesh's** interior edges where `pieceMap[f1] != pieceMap[f2]` → `(a,b,P,Q)`
→ push the two triangles `devPos[vertOf(a,P)], devPos[vertOf(b,P)], devPos[vertOf(b,Q)]` and
`…, devPos[vertOf(b,Q)], devPos[vertOf(a,Q)]` into a `RenderData` position buffer. Store it on the window
(e.g. `_seamRibbon`), rebuilt each Free-float bake alongside `_pqResult`.

## Rendering

A separate overlay mesh, drawn in the **Developed view** only:

- **Flat Red 2** (`OpenColor.Red2` = `0xffc9c9`) — reuse MeshView's existing flat-colour path (`uEdge == 1`
  with `uEdgeColor` = Red 2), so no new shader; just a VAO + a draw call.
- **Double-sided** (cull off) so a gap reads from either side; **depth-tested** (occludes correctly against
  the pieces, and is occluded by nearer geometry — it's a real surface in 3D).
- Gated by a new **advanced toggle "Show seam gaps", default ON**. Built like `PieceIdColors` / `ShowRuling`
  (a `SimSettings` bool → a checkbox in the display Advanced section → a per-frame uniform / draw gate).

Coupled develop welds its seams (no gaps), so the ribbon is empty there — the toggle simply shows nothing.

## Weld multi-component imports (removes the FBX limitation)

The ribbon needs a **welded authoring mesh** so seam edges are shared. Painted-STL and opened `.obj` docs are
already welded; a raw **FBX solid** loads unwelded (per-brep-face components, no shared edges). Rather than
carry that as a limitation, we **weld multi-component imports on load** — which also unifies the FBX-solid
path onto the same welded-mesh + Pattern model as everything else (and closes the SAVE-OPEN.md
weld-at-import follow-on).

**Capture the partition BEFORE welding** (the one trap): welding alone would let `Seed` flood the
now-connected components into a single piece, losing the brep-face structure. So the order is —
`SplitComponents` → assign each component a fresh piece id (mint via `Doc.MintId`; the initial `PieceMap`) →
`Weld` (coincident verts merged, faces 1:1 so the `PieceMap` stays index-aligned) → set that `PieceMap`
directly (**no `Seed`**). Result: brep faces become the initial pieces, brep edges become creases (shared
edges between pieces), and free-float's `UnweldByRegion` regenerates the components at develop — identical
develop, plus the ribbon now works. Scope: **multi-component** imports only (FBX solids / multi-object OBJ);
a single-component STL is unchanged. *(Caveat: a non-conforming seam — mismatched tessellation across a brep
edge — can't vertex-weld and stays split there; conforming seams weld within a tolerance.)*

## Decisions

1. **Per-edge quad ribbon** — one quad per authoring seam edge bridging P's developed edge to Q's; degenerate
   where closed. Bridges gaps and overlaps.
2. **Built in `RunBakeFreeFloat` (approach A)** — the only place per-piece developed positions + the unweld
   correspondence coexist; stored as a `RenderData` overlay rebuilt each Free-float bake.
3. **Flat Red 2, double-sided, depth-tested**, Developed view only; reuses the `uEdge` flat-colour path.
4. **Advanced toggle "Show seam gaps", default ON** — self-hiding, so an always-on default is honest and
   low-fuss for presentation; the toggle lets it be turned off for plain inspection.
5. **Weld multi-component imports** — capture the component partition, weld, set `PieceMap` (no `Seed`); FBX
   solids join the welded-mesh + Pattern model so the ribbon works universally. Single-component unchanged.
6. **Naming:** toggle "Show seam gaps"; the overlay is the **seam-gap ribbon**.

## Non-goals (deferred)

Quantifying the gap (a measured mm readout / colour-by-magnitude) · gap ribbons on the flat panel layout
(the gap is a 3D-developed phenomenon; flats are independent) · a distinct overlap-vs-gap colour (both are
Red 2) · animating the zip.

---

# Part 2 — Implementation Plan

Build-green per step; one commit each.

### Phase 0 — weld multi-component imports (unblocks FBX; unifies the path)
- `MeshOps.Weld(M, out int[] faceMap, tol=0)` → a welded `PlanktonMesh` (coincident verts merged by position;
  `faceMap[weldedFace] = original face` so any per-face attribute — `pieceMap` — realigns, robust to unused
  faces). Auto tolerance from the bbox. **This is the single weld primitive** — refactor `MeshIO.WriteObj`'s
  inline weld to call it (group faces by `pieceMap[faceMap[j]]`); the existing round-trip bench gate
  re-verifies WriteObj is unchanged. Save + Import now share one weld (the mirror of the bake's `UnweldByRegion`).
- Import path (`ApplyLoad` / `ImportMesh`): after load, if the mesh is multi-component (`SplitComponents` > 1),
  build the component `pieceMap` (each component → a fresh id via `Doc.MintId`), `Weld(out faceMap)`, set
  `_session` to the welded mesh, `RebindPattern`, and set `Pattern.PieceMap[j] = componentPieceMap[faceMap[j]]`
  directly (**no `Seed`**). Single-component: unchanged (current flow).
- Verify: an FBX cube imports as one connected mesh, 6 pieces, creases at the brep edges; free-float develops
  identically (UnweldByRegion regenerates the 6 components). Existing STL/NURBS flow unaffected.

### Phase 1 — ribbon builder in the bake
- In `RunBakeFreeFloat`, after the develop loop, build `devPos[]` (from `comps`+`vmaps`) and
  `vertOf` (from the unweld map + `pieceMap`), iterate the authoring welded mesh's cross-piece interior edges,
  and emit the two triangles per seam edge into a `RenderData` (positions; a shared Red 2 colour, or colour
  set at draw). Store `_seamRibbon`; clear it on non-Free-float bakes.
- The authoring welded mesh + `pieceMap` are `authoring.Mesh` + `_doc.Pattern.PieceMap` (captured in
  `OnSolveAsync`); the unweld map is the `unweldVMap` the Free-float setup already produces.

### Phase 2 — render it
- `MeshView`: upload `_seamRibbon` to a VAO; in the Developed-view draw, if the ribbon is non-empty and the
  toggle is on, draw it with `uEdge=1`, `uEdgeColor=Red2`, cull disabled, depth-test on.
- Wire from `OnRender` alongside the other overlays (ruling / creases).

### Phase 3 — the toggle
- `SimSettings.ShowSeamGaps` (bool, default **true**); a "Show seam gaps" checkbox in the display Advanced
  section; a `PropertyChanged` hook to `InvalidateVisual` (no rebuild needed — visibility only).

## Verification & risks
- Each step builds 0/0 + launches. Manual check: paint a 2-piece STL, Solve (Free-float), confirm a red
  ribbon appears along the seam and vanishes where pieces meet cleanly; toggle it off/on. Then an **FBX cube**
  (Phase 0): confirm it imports welded with 6 pieces + brep-edge creases and grows ribbons on Solve.
- **Correspondence indexing** is the main ribbon risk (`vertOf` / `devPos` must line up per piece) — a wrong
  map connects the wrong vertices (visibly garbled), so it's self-evident on the first Solve.
- **Phase 0** touches the shared engine (`MeshOps.Weld`) + the import path: risk is welding the wrong verts
  (non-conforming seams) or a misaligned captured `pieceMap`; verify the FBX cube AND that single-component
  STL import is unchanged.
- No engine/solver **math** changes → bench checksums unaffected; the ribbon + toggle are PieceSolver-only.
