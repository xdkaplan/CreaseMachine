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

## Limitation (named)

The ribbon needs a **welded authoring mesh** so seam edges are shared (the painted-STL flow and opened
`.obj` documents are always welded). A raw **FBX solid** (unwelded per-brep-face components, no shared seam
edges) produces no authoring seam edges → no ribbons, until the **weld-FBX-at-import** follow-on
(SAVE-OPEN.md §Deferred) lands. Note in-app if useful; otherwise silent (empty ribbon).

## Decisions

1. **Per-edge quad ribbon** — one quad per authoring seam edge bridging P's developed edge to Q's; degenerate
   where closed. Bridges gaps and overlaps.
2. **Built in `RunBakeFreeFloat` (approach A)** — the only place per-piece developed positions + the unweld
   correspondence coexist; stored as a `RenderData` overlay rebuilt each Free-float bake.
3. **Flat Red 2, double-sided, depth-tested**, Developed view only; reuses the `uEdge` flat-colour path.
4. **Advanced toggle "Show seam gaps", default ON** — self-hiding, so an always-on default is honest and
   low-fuss for presentation; the toggle lets it be turned off for plain inspection.
5. **Naming:** toggle "Show seam gaps"; the overlay is the **seam-gap ribbon**.

## Non-goals (deferred)

Quantifying the gap (a measured mm readout / colour-by-magnitude) · gap ribbons on the flat panel layout
(the gap is a 3D-developed phenomenon; flats are independent) · FBX-solid support (needs weld-at-import) ·
a distinct overlap-vs-gap colour (both are Red 2) · animating the zip.

---

# Part 2 — Implementation Plan

Build-green per step; one commit each.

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
- Each step builds 0/0 + launches. Manual check: paint a 2-piece model, Solve (Free-float), confirm a red
  ribbon appears along the seam and vanishes where pieces meet cleanly; toggle it off/on.
- **Correspondence indexing** is the main risk (`vertOf` / `devPos` must line up per piece) — a wrong map
  makes ribbons connect the wrong vertices (visibly garbled), so it's self-evident on the first Solve.
- No engine/solver math changes → bench checksums unaffected. PieceSolver-only.
