# Crease as a Real — `CreaseWeight` & the `Align` close

Promotes **Crease** from today's *derived Transient* (`Pattern.CreaseMap` / `CreaseLines`, grown from
`PieceMap`) to an **authored Real** that owns its identity, a `CreaseWeight`, and its own edge + render
data. This is the "crease-identity / reconcile-regen" step AGENTS.md brackets as the deferred gateway.

> **This is a design doc, not code.** It touches the Doc/Store model (a new Real type + `Doc.Creases`),
> which per AGENTS.md needs explicit user sign-off before implementation. Vocabulary below is *accepted*
> (settled propose→accept); nothing here is coined unilaterally.

## Vocabulary (accepted)

| term | kind | meaning |
|---|---|---|
| `Crease` | **Real** | one per authoring seam (the welded edge between two pieces). Owns its edge(s), its `CreaseWeight`, and (Phase 1) its render lines. Minted by the Free solve; lives in `Doc.Creases`. |
| `Doc.Creases` | registry | the tracked list of all `Crease` Reals (parallel to `Doc.Pieces`). |
| `CreaseWeight` | Real field on `Crease` | scalar `[0,1]` — which piece absorbs the gap on close: `0` = A moves to B, `1` = B moves to A, `0.5` = split. |
| `creaseVisual` | **Transient** (born stale) | the red gap. Parents: the `Crease` Real **and** the two `SolvedPiece` Transients. |
| `Align` | close regime | the Jiang isometric deform that closes the gap at the weighted seam. **The only regime in v1** (no `Extend`). |
| `creaseWeighting` | operation | the interaction/command that sets `CreaseWeight` and commits the close. |
| correspondence | *intrinsic* to `Crease` | the A↔B vertex pairing = the authoring seam's two developed images — reused from the seam-gap-ribbon mechanism (exact, **not** geometrically re-guessed). No separate map. |

Reuse: `Real`/`Transient`/`Ephemeral`/`rot`/`Mint`/`born stale`, `SolvedPiece` (the develop anchor),
`IsometricLM` (triangle develop) + **Jiang** (quad/PQ deform — *not yet built*, see `docs/PAPER_JIANG2020.md`).

## Node graph

```
Pattern.PieceMap (Real)
   ├─ mint ─►  Crease (Real, in Doc.Creases)      identity = authoring seam; owns CreaseWeight
   │              └─►  creaseVisual (Transient, born stale)  ◄─┐
   └─►  SolvedPiece × 2 (Transient) ──────────────────────────┘   (the developed images = where the gap sits)
```

- **The Free solve mints the Creases** (identity = the authoring seam edge). Each grows a born-stale `creaseVisual`.
- `creaseVisual` rots when **either** parent changes: a `SolvedPiece` re-develops (a parent-piece edit), **or** the
  `Crease` is reconciled (boundary changed). The develop chain alone invalidates the visual, even if the crease didn't move.
- A `Crease` is a Real → **no stale flag.** The **piecer ops** (`Delete`/`Carve`/`Grow`/`Mint`/`Merge`) each explicitly
  **remove + recreate** the affected `Crease` Reals inside their transaction — there is no "reconcile status." A recreated
  Crease's `creaseVisual` is born stale; a *surviving* Crease (or the Pattern) calls **`Invalidate()`** (the Real
  rot-your-children cascade, `Real.cs:19` = `RotDownstream`) to rot its `creaseVisual`. This is **conditional on
  post-first-solve** — Creases don't exist until the Free solve mints them, so a piecer op *before* the first solve
  touches no Creases.

## Phase 1 — Crease becomes a Real (data layer only; no weight, no solve)

Rehome the crease data from the monolithic Pattern Transients into per-`Crease` Reals:

- **Today:** `Pattern.CreaseMap` (Transient `HashSet<long>` edge keys) + `CreaseLines` (Transient GL segment buffer),
  both *grown from* `PieceMap`.
- **After:** each `Crease` Real owns its edge(s) + render lines; `Doc.Creases` is the registry. `CreaseMap` / `CreaseLines`
  retire, or become thin derived views that iterate `Doc.Creases`.
- Free solve mints `Crease`s (identity = authoring seam); the piecer ops remove/recreate them (**v1: blind re-mint — see limits**).
- **Ships as a behavior-preserving refactor** — creases render identically; they're just Real-owned now. No `CreaseWeight`,
  no `Align`, no gap-close yet. This is the crease-identity promotion, isolated.

## Phase 2 — `CreaseWeight` + `Align` + `creaseWeighting`

- **`CreaseWeight`** (Real on each `Crease`). Target seam `Cᵢ = lerp(Aᵢ, Bᵢ, w)` per correspondence pair.
- **`Align`** — a **cold** Jiang deform: from the pristine anchor (the `SolvedPiece` "0"), pin both panels' seam to `C`
  and solve (isometry-preserving) so they meet welded. Deterministic — same weight → same mesh, path-independent. The
  closed geometry is a Transient (cold-refresh from anchor + weight + correspondence).
- **`creaseWeighting` interaction:** select the red `creaseVisual` → three handles (**middle / A / B**) → drag sets `CreaseWeight`.
  - Drag = **ephemeral warm preview** (live Jiang, view-only, discarded on release — *never* written to a Real). Aim the
    warm target at the same `C` so the mouseup snap is small ("CAD-normal", not a pop).
  - **Mouseup = commit:** one transaction sets `CreaseWeight` (Real); the close Transient cold-refreshes. Loading cursor
    for the latency is fine.
  - Undo / journal-replay / reload regenerate the identical mesh from the stored weight → Definition-of-Done satisfied.

## Determinism contract

- **`CreaseWeight` is the only authored state** (Real). The closed geometry and `creaseVisual` are Transients,
  **cold**-refreshed from (anchor `SolvedPiece` + weight + correspondence). No warm/dragged state ever leaks into a Real.
- Cold-from-anchor is *why* the weight is authoritative: the result never reads the flapped state, so an interactive
  drag cannot accumulate drift (the Jiang solve is path-dependent when warm-started — hence warm=preview, cold=truth).

## v1 limitations / deferred

- **Ops recreate → `CreaseWeight`s reset.** v1's piecer ops just remove+recreate the affected Creases, so their weights
  reset. Durable weights need the ops to *carry the weight over by authoring-seam identity* (mint-match, not blind re-mint)
  — the crease-identity gateway. Punt it; log it.
- **`Align` only** — no `Extend` (ruling-extension, the strain-free close for *inset* gaps) in v1, even where applicable.
- **Jiang isn't built.** `Align` needs the quad/PQ isometric deform (Jiang 2020: diagonal-parallelogram isometry, planar
  via Varignon even for warped quads, accordion-free because it never picks a diagonal). It's a **new engine beside
  `IsometricLM`**, not a tweak — `IsometricLM` is edge-length isometry (rigid for triangles, under-determined for quads).
- **Scalar weight** only; the bezier / `BSpline`-seam per-vertex weight is the richer future edit (reuse `src/BSpline.cs`).
