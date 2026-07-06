# Crease as a Real — `CreaseWeight` & the `Align` close

Promotes **Crease** from today's *derived Transient* (`Pattern.CreaseMap` / `CreaseLines`, grown from `PieceMap`)
to an **authored Real** born at **propose** (alongside Pieces), owning its identity, edge(s), render lines, and a
`CreaseWeight`. This is the "crease-identity / reconcile-regen" step AGENTS.md brackets as the deferred gateway.

> **Design doc, not code.** Touches the Doc/Store model (a new Real type + `Doc.Creases`), which per AGENTS.md needs
> explicit user sign-off before implementation. Vocabulary is *accepted* (propose→accept); nothing coined unilaterally.

## Vocabulary (accepted)

| term | kind | meaning |
|---|---|---|
| `Crease` | **Real** | one per authoring seam (the welded edge between two pieces). Born at **propose** alongside Pieces; owns its edge(s), render lines, and `CreaseWeight`. Lives in `Doc.Creases`. |
| `Doc.Creases` | registry | the tracked list of all `Crease` Reals (parallel to `Doc.Pieces`). |
| `CreaseWeight` | Real field on `Crease` | scalar `[0,1]` — which piece absorbs the gap on close: `0`=A→B, `1`=B→A, `0.5`=split. Defaults `0.5` at propose; edited post-solve. |
| `creaseVisual` | **Transient** (born stale) | the red gap. Parents: the `Crease` Real **and** the two `SolvedPiece` Transients. **Empty pre-solve** (no developed images → no gap); shows the gap post-solve. |
| `Align` | close regime | the Jiang isometric deform that closes the gap at the weighted seam. **v1-only regime** (no `Extend`). |
| `creaseWeighting` | operation | the interaction/command that sets `CreaseWeight` and commits the close. |
| correspondence | *split across two moments* | **identity** (which authoring edge / which two pieces) fixed at **propose**; the **A↔B developed pairing** (the two images the weight interpolates) materializes at **solve** from the `SolvedPiece`s. No separate map — reuse the seam-gap-ribbon mechanism. |

Reuse: `Real`/`Transient`/`Ephemeral`, `Invalidate()` (the Real "rot your children" cascade = `RotDownstream`, `Real.cs:19`),
`rot`/`Mint`/`born stale`, `SolvedPiece` (the develop anchor), `IsometricLM` (triangle develop) + **Jiang** (quad/PQ
deform — *not yet built*, `docs/PAPER_JIANG2020.md`).

## Identity & geometry (the Phase-1 keying)

- **Identity = the piece pair; geometry = the edge set.** A `Crease` stores its two **piece ids `{A, B}`** and its
  **`edges`** = the *set* of interior edge-pairs joining A and B (matching how `CreaseMap` already aggregates one seam).
  Non-conforming / non-manifold seams are a named seam-consolidation follow-up.
- **Canonical orientation: `A` = the lower piece id.** So `CreaseWeight`'s `0`=A→B direction and the A/B drag handles are
  stable no matter how the crease was minted.
- **A `Crease` is always an interior piece-pair edge.** A piece's edge against the OUTER hull is a **seam** (the future
  B-spline-seam feature / SAVE-OPEN's seam-pin), *not* a Crease — op handlers skip hull edges.
- **DAG wiring.** `creaseVisual` has two Upstream edges → `SolvedFor(A)` and `SolvedFor(B)`, and rots when **either of its
  own two** SolvedPieces rots (not when *any* crease touching A rots). The single-parent Real *tree* is `Doc.Creases`; the
  two-SolvedPiece dependency is Upstream/Downstream in the *DAG*.

## Node graph

```
Pattern.PieceMap (Real)  ──┐  (propose)
                           ├─ mint ─►  Crease (Real, Doc.Creases)   identity = authoring seam; owns CreaseWeight + edges + lines
                           │              └─►  creaseVisual (Transient, born stale; EMPTY until solve)  ◄─┐
                           └─►  SolvedPiece × 2 (Transient) ─────────────────────────────────────────────┘   (developed images = where the gap sits)
```

- **Propose mints the Creases** (alongside Pieces; identity = the authoring seam edge). `CreaseMap`/`CreaseLines` become
  the union over `Doc.Creases`, available *from propose* — no pre-solve gap (this is what "creases only at solve" stranded).
- `creaseVisual` is **empty pre-solve** (no `SolvedPiece` images) and shows the gap once solved. It rots when **either**
  parent changes: a `SolvedPiece` re-develops, **or** the `Crease` is `Invalidate()`d.
- A `Crease` is a Real → **no stale flag.** The **piecer ops** manage its lifecycle (below); a surviving Crease calls
  `Invalidate()` to rot its `creaseVisual`.

## Lifecycle — the piecer ops manage creases, from propose

A crease **is** a piece boundary, so its lifecycle belongs to the ops that move boundaries. Each op's delta includes its
crease create/destroy/merge, as a side-effect of the piece change:

- `Mint` / split → **create** crease(s) along the new boundary.
- `Merge` A+B → **destroy** the A–B crease; **merge** A–C + B–C into one AB–C crease (creases sharing a third neighbour coalesce).
- `DelPiece` (delete + donate), `Carve`, `Grow` → reassign / move / destroy the affected creases.

Consequences: the deferred **`Creaser`** is *not* needed for crease *lifecycle* — the piecer owns it; a Creaser, if it
ever exists, only edits crease *weight/type* (the `creaseWeighting` interaction). Pre-solve the ops still run this logic
(creases exist from propose); only the `creaseVisual` gap is absent until a solve.

## Phase 1 — Crease becomes a Real (data layer; no weight, no solve)

- **Today:** `Pattern.CreaseMap` (Transient edge-keys) + `CreaseLines` (Transient GL buffer), grown from `PieceMap`.
- **After:** each `Crease` Real (born at propose) owns its edge(s) + lines; `Doc.Creases` is the registry;
  `CreaseMap`/`CreaseLines` retire, or become thin derived views over `Doc.Creases`.
- The piecer ops gain create/destroy/merge crease logic. **Behavior-preserving *at the render level*** — creases look
  identical (`CreaseMap`/`CreaseLines` output unchanged). But Crease Real **identity is NOT stable** in Phase 1: the ops
  mint/destroy per boundary edit (the deferred crease-identity gateway). Phase 1 carries no `CreaseWeight`, so the ID
  churn has no consequence yet. No `Align`.

## Phase 2 — `CreaseWeight` + `Align` + `creaseWeighting`

- **`CreaseWeight`** (Real on each `Crease`). Post-solve, target seam `Cᵢ = lerp(Aᵢ, Bᵢ, w)` over the developed A↔B pairing.
- **`Align`** — a **cold** Jiang deform: from the pristine anchor (the `SolvedPiece` "0"), pin both panels' seam to `C`
  and solve (isometry-preserving) so they meet welded. Deterministic — same weight → same mesh, path-independent. Closed
  geometry is a Transient (cold-refresh from anchor + weight + correspondence).
- **`creaseWeighting` interaction:** select the red `creaseVisual` → three handles (**middle / A / B**) → drag sets `CreaseWeight`.
  - Drag = **ephemeral warm preview** (live Jiang, view-only, discarded on release — never written to a Real). Aim the
    warm target at the same `C` so the mouseup snap is small ("CAD-normal", not a pop).
  - **Mouseup = commit:** one transaction sets `CreaseWeight` (Real); the close Transient cold-refreshes. Loading cursor
    for the latency is fine.
  - Undo / journal-replay / reload regenerate the identical mesh from the stored weight → Definition-of-Done satisfied.

## Determinism contract

- **`CreaseWeight` is the only authored state** (Real). Closed geometry and `creaseVisual` are Transients, **cold**-refreshed
  from (anchor `SolvedPiece` + weight + correspondence). No warm/dragged state ever leaks into a Real.
- Cold-from-anchor is *why* the weight is authoritative: the result never reads the flapped state, so an interactive drag
  cannot accumulate drift (the Jiang solve is path-dependent when warm-started — hence warm=preview, cold=truth).

## v1 limitations / deferred

- **Ops blind-recreate → `CreaseWeight`s reset.** v1's ops remove+recreate the affected Creases, so their weights reset on
  a boundary edit. Durable weights need the ops to *carry the weight over by authoring-seam identity* (mint-match, not blind
  re-mint) — the crease-identity gateway. Punt it; log it.
- **Weights are session-only — file persistence deferred (no sidecar).** `CreaseWeight` is authored Real state, so the DoD
  ("**Persisted** — Reals round-trip through save/open") requires it be saved. **v1 does not** — weights reset to `0.5` on
  reopen, and undo/journal-replay hold only within a session. **Named DoD deviation**; the save format (sidecar vs container)
  is a follow-up spec (`SAVE-OPEN.md` currently saves mesh+partition only and re-derives creases).
- **Per-crease solve (v1).** Each `Crease` Aligns **independently** (its own cold solve over its two SolvedPieces). This is
  *not* globally consistent — where creases share a seam vertex (cones, loops) independent solves can pull that vertex to
  different targets. v1 accepts that; the globally-**coupled** solve (one solve over all weighted creases — the
  "can't-isolate-solve" point) is deferred.
- **`Align` only** — no `Extend` (ruling-extension, the strain-free close for *inset* gaps).
- **Jiang isn't built.** `Align` needs the quad/PQ isometric deform (Jiang 2020: diagonal-parallelogram isometry, planar via
  **Varignon** even for warped quads, accordion-free because it never picks a diagonal). A **new engine beside `IsometricLM`**
  (which is edge-length isometry: rigid for triangles, under-determined for quads), not a tweak.
- **Scalar weight** only; the bezier / `BSpline`-seam per-vertex weight is the richer future edit (`src/BSpline.cs`).
