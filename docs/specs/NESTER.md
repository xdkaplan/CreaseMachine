# The Nester — 2D nest layout with per-piece Real transforms

> **Status:** proposed, awaiting approval (2026-12-16). No code until this doc is approved.
> Naming is settled with the user (`Nester` / `Nest` / `PieceTransform` / `PieceTransformDelta`).

## Intent / why

The flattened panels are a **cut/nest sheet for fabrication**. In duct/sheet-metal terms: each
developed panel is a **flat pattern**, and arranging those patterns on a sheet to cut them is
**nesting** — the laid-out result is **the nest**. Today the flat patterns render inside the 3D
viewport, auto-arranged in a transient row recomputed every bake; you can't arrange them and any
arrangement evaporates on the next Solve.

This feature introduces the **`Nester`**: an editor that ranges over the whole 2D pattern and lets you
move flat patterns around the nest, with each panel's position stored as **authored Real state**. Drag
a panel, it stays; a re-solve updates its *shape* (Transient) but not its *position* (Real); save/open
round-trips the arrangement.

The deeper purpose is to **define the Real↔Transient relationship for a nested object cleanly, in its
simplest form (move only), before any other nest features** (stock boundary, rotation/flip/scale,
auto-nest, export) are built. `Nester`/`Nest` is the name those features land under later without a
rename.

## Model fit (how it sits next to `Piecer`)

- `Piecer` ranges over the whole **mesh** and edits per-**face** piece labels (`PieceMap`), selection-scoped.
- `Nester` ranges over the whole **2D pattern** and edits per-**piece** transforms (`PieceTransform`), selection-scoped.

Same shape, different surface and Real. Consistent with the settled rule that **gesture mode is a mode
*within* an editor, not its own editor**: move / rotate / flip / scale are `Nester` **gestures**, not
separate editors. `Piecer` cuts the mesh into pieces; `Nester` nests those pieces' flat patterns.

## Goals

- Flat patterns render in the **2D Layout pane** (`View2DPane`), not the 3D viewport.
- The **`Nester`** editor lets you **drag** a panel; its position persists as **Real** (undoable, saved).
- A re-solve updates a panel's *shape* (Transient) and leaves its *position* (Real) untouched.
- The relationship is minimal and reusable by later nest features.

## Non-goals (out for this cut)

- **Rotation / flip / scale** gestures (transform is translation-only: `(x, y)`). These are future
  `Nester` gestures; each carries a fabrication decision (scale changes cut dimensions; flip/mirror is
  often a grain/finish-side no-go) to settle when built.
- **Stock / sheet boundary**, **auto-nest / collision / snapping**, **DXF/SVG/PDF export**. (The
  automatic pack — where we actually need "nest" as a *verb* — is reserved as a future **`NestAuto`**
  (propose), separate from the manual `Nester`.)
- Promoting the **Nest** to its own Store — `PieceTransform`s live in `Pattern` for now.

## Anti-goals

- Position stored anywhere Transient (lost on re-solve) or recomputed from geometry.
- Touching the Doc/tx *primitives* (`Run`/`OpenTx`/`Undo`/`Redo`/delta *mechanism*) rather than adding
  one new delta *shape* on top of them.
- A render path that duplicates picking/drag logic a WPF canvas gives for free.

## Constraints

- **net8 WPF, engine in-process.** The 2D pane is WPF; the 3D viewport is OpenTK/GL.
- **Real = undoable + saved + never stale**; Transient = derived, not saved. Flat pattern is Transient
  (`SolvedPiece._flat`); `PieceTransform` is Real.
- **Transaction layer is frozen** (AGENTS.md): new Commands on top of the primitives are fine; changing
  the primitives is not. This adds a **new delta shape** (`PieceTransformDelta`) and a branch in
  `Pattern.Apply/Invert` — additive, mirroring the existing `PieceDelta` path. **Accepted by the user**
  as part of approving this doc.
- **`Editor`/`IEditorHost` get generalized off the mesh** (decision (b), below).

## Approach (chosen)

A **WPF vector canvas** (`NestView`, propose) replaces the `View2DPane` placeholder: it draws each
live piece's flat-pattern **boundary outline** as a polygon, positioned by that piece's
`PieceTransform`; pan/zoom the nest; drag + hit-test are native WPF. Chosen over a second GL viewport
because a nest *is* a 2D vector drawing, dragging/picking are exact and trivial, and it's the on-ramp
to DXF/SVG export. (GL-reuse was rejected: shaded meshes are the wrong medium, GL drag-picking is
fiddly, dead-end for export.)

**Decision (b) — the `Nester` is a first-class `Editor`.** Today's `Editor` base + `IEditorHost` are
mesh-shaped (mesh picking, brush footprint, per-face `FaceFill` tint) — a 2D-canvas editor uses none of
that. So this work **generalizes `Editor`/`IEditorHost`** so a non-mesh (2D) surface is first-class,
then builds `Nester` on it. This is the larger, deliberate path (vs. pane-local handling); chosen
because the `Nester` will own a growing share of 2D editing (rotate/flip/scale/multi-select), and that
belongs in the editor abstraction, not bolted beside it.

**Storage stays in `Pattern`** (not a new Store). A dedicated Nest store is the move when *other
objects* (stock, annotations, multiple sheets) arrive.

## Data model — the Real↔Transient relationship

```
Pattern (Real, ITxAble)
 ├─ PieceMap : int[]                                 (Real, existing) per-face piece id
 ├─ Transforms : Dictionary<int, PieceTransform>     (Real, NEW) per-piece nest transform
 └─ Solved : Dictionary<int, SolvedPiece>            (Transient, existing) per-piece developed 3D + flat 2D

PieceTransform  (NEW, Real datum; propose this exact shape)
 └─ (float X, float Y)      // translation only this cut; rotation/flip/scale are later fields here
```

- **Real = `PieceTransform`** — keyed by the **stable int piece id** (the key `SolvedPiece` already
  uses). Authored truth: undoable, saved, never stale. Supersedes the vestigial `SolvedPiece.SlotX`
  ("not yet wired"), which is removed. Forward-shaped so rotation/flip/scale become fields, not a rename.
- **Transient = `SolvedPiece._flat`** — the BFF flat pattern. Unchanged.
- **The Nest is a projection, not state:** {each live piece's flat outline (Transient) drawn through its
  `PieceTransform` (Real)}. No new Real for "the nest" — it's a view over the per-piece data.
- **The `NestView` draws Transient geometry through the Real transform.** Re-solve rebuilds outlines;
  transforms are untouched, so panels keep their spots.

## The transaction — `PieceTransformDelta`

A gesture commits **one** transaction = one undo unit, via `OpenTx → Apply → Run`. The `Nester` owns
and transacts these.

```csharp
// one invertible atom: piece id's nest transform went From -> To
readonly struct XformOp { int Piece; PieceTransform From, To; }   // propose names
sealed class PieceTransformDelta : IDelta { List<XformOp> Ops; }
```

- `Pattern.Apply/Invert` gain a branch: `if (d is PieceTransformDelta td) { Transforms[op.Piece] = op.To/From }`.
- Moving a panel **derives nothing** — no `Invalidate()`, no `RotTouched` on this path (transforms rot no
  Transient). The `NestView` redraws on `Doc.Changed`.
- A multi-select move = one `PieceTransformDelta` with several `XformOp`s → one undo unit.
- The delta is built directly from drag start/end; `Pattern.ComputeDelta` (the PieceMap-diff helper) is
  not used here.

## The `Nester` editor

- Ranges over the whole 2D pattern; **selection = a set of pieces** (grab one or several panels), like
  `Piecer`'s selection is a set of pieces.
- **Gestures (this cut): move only.** Pointer-down hit-tests outlines (topmost wins); pointer-move
  previews live (Ephemeral); pointer-up commits one `PieceTransformDelta` (`from` = positions at drag
  start, `to` = release). ESC cancels mid-drag (no tx). `Ctrl+Z`/`Ctrl+Y` through the existing stacks.
- Self-rejects when `!Doc.Ready` (a tx open or a bake running), like every gesture.
- Future gestures (rotate/flip/scale, marquee multi-select) are added here, not as new editors.

## Rendering — `NestView` (WPF vector canvas)

- Replace the `View2DPane` placeholder with a pan/zoom canvas control (`NestView`).
- **Outline:** each flat pattern is a `PlanktonMesh` on z=0; its draw shape is the **boundary loop**
  (ordered ring of boundary half-edges) as a closed polygon — a `Transient` derived from `_flat` so it
  rebuilds with the panel, not per frame.
- Draw each live piece's outline translated by its `PieceTransform`; muted fill, crisp stroke;
  hover/selected highlight.
- Pan/zoom are **Ephemeral** view state (not saved, not undoable) — matches the 3D camera.
- Units are the flat's own (isometric to the 3D mesh → true scale; matches the `mm` fabrication framing).
- **The flat pattern leaves the 3D viewport** — `ShowFlat`/`PlaceFlat`/`_flatRenderer` retire (patterns
  live only in the nest now).

## Initial placement (default — confirm by approving)

A newly-solved piece has no `PieceTransform` yet. To keep Real minimal (only *authored* positions are
saved): **unplaced patterns fall back to a transient default auto-flow** (reuse the current
row-with-gaps logic, display-only); **the first drag mints the Real `PieceTransform`.** An untouched
nest looks tidy without writing Real state; a panel becomes "placed" the moment you move it.
(Alternative, rejected unless you want it: seed every pattern's transform as Real on solve.)

## Save / Open round-trip (default — confirm by approving)

`PieceTransform` is Real, so it round-trips. Current save is neutral welded grouped-OBJ (`g piece_<id>`,
SAVE-OPEN.md); params are not saved. **Default:** write each placed piece's `(x,y)` into the save
(keyed by piece id, as a comment line so the OBJ stays a valid neutral mesh), restored on Open; a piece
with no record loads unplaced (auto-flow). Covered by the MeshIO bench round-trip gate.
(Alternative: land the nest pane first, wire save in a follow-up.)

## Piece lifecycle

`PieceTransform` is keyed by piece id, so it follows the existing id lifecycle (`PieceDelta` via
merge/carve/delete/split):
- id disappears (merged away / deleted) → drop its `PieceTransform`.
- new id (island/split) → no entry → unplaced → auto-flow.
- Pruning happens where piece ids change. A **merge survivor keeps its own transform**; donated ids drop
  theirs (my call).

## What's left to the builder

- Exact WPF canvas control (Canvas+Shapes vs DrawingVisual), pan/zoom math, hit-test order, highlight.
- Boundary-loop extraction from a flat `PlanktonMesh` (ordered ring) as a `Transient`.
- The `Editor`/`IEditorHost` generalization: the minimal non-mesh surface interface `Nester` needs
  (2D pick, selection, view refresh) vs. the mesh-specific bits `Piecer` keeps.
- Wiring `View2DPane` → `NestView`; redraw on `Doc.Changed`; relay on solve.

## Resolved with the user

- Names: `Nester` (editor) / `Nest` (the arrangement, a projection for now) / `PieceTransform` (Real) /
  `PieceTransformDelta` (delta) / `NestView` (canvas, propose).
- Decision (b): `Nester` is a first-class `Editor`; `Editor`/`IEditorHost` are generalized off the mesh.
- tx-layer addition (`PieceTransformDelta` + `Pattern.Apply/Invert` branch) accepted via this doc.

## Still to confirm (answered by approving as written)

- Initial placement: transient auto-flow + first-drag-mints-Real (default) vs seed-all-as-Real.
- Save: include `(x,y)` in save/open this cut (default) vs defer to a follow-up.
