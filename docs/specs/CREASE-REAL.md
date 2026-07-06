# Crease as a Real — `Closed` & `Weight` (deform authoring)

Promotes **Crease** from today's *derived Transient* (`Pattern.CreaseMap` / `CreaseLines`, grown from `PieceMap`) to an
**authored Real** born at **propose** (alongside Pieces), owning its identity, edge set, render lines, and two deform
scalars **`Closed`** and **`Weight`**. The near-term phases build the **architecture + UX** — author and *visualize* the
deform state — with **no solver at all**; the actual deform (`Align`) is a **later phase gated on the Jiang engine**. This
is the "crease-identity / reconcile-regen" step AGENTS.md brackets as the deferred gateway.

> **Design doc, not code.** Touches the Doc/Store model (a new Real type + `Doc.Creases`), which per AGENTS.md needs
> explicit user sign-off before implementation. Vocabulary is *accepted* (propose→accept); nothing coined unilaterally.

## Vocabulary (accepted)

| term | kind | meaning |
|---|---|---|
| `Crease` | **Real** | one per authoring seam (interior edge between two pieces). Born at **propose**; owns `{A,B}` piece ids, its edge set, render lines, `Closed`, `Weight`. In `Doc.Creases`. |
| `Doc.Creases` | registry | the tracked list of all `Crease` Reals (parallel to `Doc.Pieces`). |
| `Crease.Closed` | Real field `[0,1]` | **how much the gap is closed.** `0` = open (default), `1` = the panels meet. The magnitude / "how much." |
| `Crease.Weight` | Real field `[0,1]` | **the balance** — which side does the closing. `0.5` = symmetric (default), `0` = A-side deforms, `1` = B-side. **Dormant while `Closed = 0`** (nothing to balance when open). |
| `creaseVisual` | **Transient** (born stale) | the crease indicator, **coloured by `Closed`/`Weight`**: red = open (`Closed=0`) → toward green as it closes A-biased, toward blue as it closes B-biased. Present from propose (the crease wire); post-solve it *also* shows the gap geometry (needs the two `SolvedPiece` images). Parents: the `Crease` Real + the two `SolvedPiece`s. |
| `creaseWeighting` | operation | the interaction/widget that authors `Closed` + `Weight`. |
| `Align` | **deferred** deform | the (future) Jiang solve that deforms the panels **toward each other** by `Closed`, split by `Weight` (A moves `Closed·(1−Weight)`, B moves `Closed·Weight`) — **not** a pin-to-a-target-seam. Out of scope for the near-term phases. |
| correspondence | split | identity (`{A,B}` piece pair) fixed at **propose**; the developed A↔B pairing (needed only by the deferred `Align`) materializes at **solve**. |

Reuse: `Real`/`Transient`/`Ephemeral`, `Invalidate()` (the Real "rot your children" cascade = `RotDownstream`, `Real.cs:19`),
`rot`/`Mint`/`born stale`, `SolvedPiece` (the develop image), `IsometricLM` (triangle develop) + **Jiang** (quad/PQ deform —
*not yet built*, `docs/PAPER_JIANG2020.md`).

## Identity & geometry (the Phase-1 keying)

- **Identity = the piece pair; geometry = the edge set.** A `Crease` stores its two **piece ids `{A, B}`** and its **`edges`**
  = the *set* of interior edge-pairs joining A and B (matching how `CreaseMap` already aggregates one seam). Non-conforming /
  non-manifold seams are a named seam-consolidation follow-up.
- **Canonical orientation: `A` = the lower piece id.** So `Weight`'s A/B poles and the A/B drag handles are stable no matter
  how the crease was minted.
- **A `Crease` is always an interior piece-pair edge.** A piece's edge against the OUTER hull is a **seam** (the future
  B-spline-seam feature / SAVE-OPEN's seam-pin), *not* a Crease — op handlers skip hull edges.
- **DAG wiring.** `creaseVisual` has two Upstream edges → `SolvedFor(A)` and `SolvedFor(B)`, and rots when **either of its own
  two** SolvedPieces rots (not when *any* crease touching A rots). The single-parent Real *tree* is `Doc.Creases`; the
  two-SolvedPiece dependency is Upstream/Downstream in the *DAG*.

## Node graph

```
Pattern.PieceMap (Real)  ──┐  (propose)
                           ├─ mint ─►  Crease (Real, Doc.Creases)   {A,B} + edge set + lines + Closed + Weight
                           │              └─►  creaseVisual (Transient)   coloured by Closed/Weight; gap geom needs the two SolvedPieces
                           └─►  SolvedPiece × 2 (Transient) ──────────────────────────────────────────────────────────────┘
```

## Lifecycle — the piecer ops, from propose

Creases are minted at **propose** and maintained by the piecer ops (`Mint`/`Merge`/`DelPiece`/`Carve`/`Grow`/`Seed`).

- **Creases persist by identity; a *modify* resets to open — it does NOT re-mint.** Each op diffs piece-adjacency: a
  newly-adjacent pair **mints** a Crease; a no-longer-adjacent pair's Crease is **destroyed**; a still-adjacent pair whose
  boundary the op changed keeps its **same Crease Real** (stable `{A,B}` identity, `Doc.Creases` slot, undo history), updates
  its **edge set** in place, and (Phase 2+) resets it to open (`Closed = 0`). So `Merge` coalesces (the surviving A–C crease
  absorbs the destroyed B–C's edges, then resets), and `Subdivide` re-derives every crease's edge set under the *same*
  `{A,B}` and resets — **no orphaning**, because identity is the piece pair, which subdivide preserves. **Carrying** the
  deform across a modify (instead of resetting) is the durable-reconcile deferral.
- Pre-solve the ops still run this (creases exist from propose); only the `creaseVisual` *gap geometry* is absent until a solve.
- The deferred **`Creaser`** isn't needed for lifecycle (the piecer owns it); a Creaser, if it exists, only edits weight/type.

## Phase 1 — Crease becomes a Real (arch; no deform state)

- **Today:** `Pattern.CreaseMap` (Transient edge-keys) + `CreaseLines` (Transient GL buffer), grown from `PieceMap`.
- **After:** each `Crease` Real (born at propose) owns its edge set + lines; `Doc.Creases` is the registry; `CreaseMap`/
  `CreaseLines` retire or become thin derived views over `Doc.Creases`; the ops do the persist-by-identity above.
- **Behavior-preserving *at the render level*** — creases look identical. Crease Real **identity IS stable** (keyed by the
  `{A,B}` pair; a modify updates the edge set in place, not a re-mint). Genuine create/destroy only when piece-adjacency
  changes. Phase 1 carries no `Closed`/`Weight`, so there is nothing to reset yet.

## Phase 2 — `Closed` + `Weight` authoring + the widget (NO solve)

Author and *visualize* the deform state; **no geometry deform yet** (the solve is deferred). The whole feature minus the solver.

- **`Closed` + `Weight`** stored on each `Crease` (Real). Drive the `creaseVisual` **colour** (red open → green/blue as it closes).
- **The widget** (on a selected `creaseVisual`; the crease starts **open**, `Closed=0`): a **middle** grab → increases
  **`Closed`** symmetrically (the zip; `Weight` unchanged). An **A** / **B** grab → **tightens *and* rebalances toward that
  side**: while `Closed < 1` it *both* raises `Closed` and shifts `Weight` toward that pole; once `Closed = 1` (met) it can
  only transfer close between the sides (`Weight` shifts, `Closed` stays 1). Rationale — **provisional, pending user test**:
  every lace needs tightening, so a side grab shouldn't force a redundant "zip first, then rebalance"; one pull does both.
  All grabs act **from the current state**. (Equivalent framing: the handles author per-side amounts `A`,`B`; stored
  `Closed = A+B` capped at 1, `Weight = B/(A+B)` — which is *why* pulling A does both.)
- **Commit:** mouseup writes `Closed`/`Weight` in one transaction; the colour is `= f(Closed, Weight)`, live. **No solve → no
  warm/cold-drift concern this phase.**
- Undo / journal-replay regenerate the state + colour → Definition-of-Done (minus **Persisted** — see Deferred).

## Determinism (this phase)

`Closed` + `Weight` are the only authored state (Real); the `creaseVisual` colour is a Transient `= f(Closed, Weight)`.
Trivially deterministic — there is no solve. The **cold-from-anchor / warm-preview–cold-commit** contract belongs to the
**deferred `Align` phase** (a solve is what's path-dependent; there is none here).

## Deferred (later phases / decisions)

- **`Align` (the deform) — a whole later phase, gated on Jiang.** Each panel deforms *toward the other*: A moves
  `Closed·(1−Weight)`, B moves `Closed·Weight` (**not** pin-to-a-computed-`C`). Its *contract* (inputs, the seam constraint,
  the non-conforming-tessellation pairing, failure/residual, "meet welded" vs "stays developable") is **unspecified — spec it
  before building.** Needs the Jiang quad-isometry engine (`docs/PAPER_JIANG2020.md`; `IsometricLM` is edge-length =
  triangle-only), a new engine, not built. **Per-crease independent solve** for its v1; the globally-**coupled** solve (shared
  seam vertices / cones) is deferred.
- **Durable state + save/open.** v1 `Closed`/`Weight` are **session-only** (no sidecar) *and* a boundary-modify **resets** them
  to open (the crease Real persists; only the deform resets). Both are named deviations from the DoD **Persisted** criterion.
  Durable = the ops *carry* the state across a modify (not reset) + a save format (sidecar vs container). `SAVE-OPEN.md`
  currently saves mesh+partition only and re-derives creases.
- **`Extend`** — ruling-extension (the strain-free close for *inset* gaps), a second deform regime.
- **Bezier / `BSpline`-seam** per-vertex `Weight` — the richer future edit (`src/BSpline.cs`).
