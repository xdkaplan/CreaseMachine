# Crease as a Real — lacing (`Closed` & `Weight`)

Promotes **Crease** from today's *derived Transient* (`Pattern.CreaseMap` / `CreaseLines`, grown from `PieceMap`) to an
**authored Real** born at **propose** (alongside Pieces), owning its identity, edge set, render lines, and two deform
scalars **`Closed`** and **`Weight`**. The near-term phases build the **architecture + the lacing UX** — author and
*visualize* the deform state — with **no solver at all**; the actual deform (`Align`) is a **later phase gated on the Jiang
engine**. This is the "crease-identity / reconcile-regen" step AGENTS.md brackets as the deferred gateway.

> **Design doc, not code.** Touches the Doc/Store model (a new Real type + `Doc.Creases`), which per AGENTS.md needs
> explicit user sign-off before implementation. Vocabulary is *accepted* (propose→accept); nothing coined unilaterally.

## Vocabulary (accepted)

The interaction skin is **shoelace-shaped**: you **lace** a crease shut by pulling the **aglets**, and **cinch** it closed.
The metaphor lives on the *verbs and handles*; the authored data underneath keeps its plain names (`Closed`, `Weight`).

| term | kind | meaning |
|---|---|---|
| `Crease` | **Real** | one per authoring seam (interior edge between two pieces). Born at **propose**; owns `{A,B}` piece ids, its edge set, render lines, `Closed`, `Weight`. In `Doc.Creases`. |
| `Doc.Creases` | registry | the tracked list of all `Crease` Reals (parallel to `Doc.Pieces`). |
| `Crease.Closed` | Real field `[0,1]` | **how much the gap is closed.** `0` = open (default), `1` = the panels meet. The magnitude / "how much." |
| `Crease.Weight` | Real field `[0,1]` | **the balance** — which side does the closing. `0.5` = symmetric (default), `0` = A-side, `1` = B-side. **Dormant while `Closed = 0`** (nothing to balance when open). |
| **`lace`** | **Ephemeral** (editor gizmo) | the on-crease authoring widget — **one per crossing**: a V that reaches onto both faces, tipped with the **A** and **B aglets** and crossing at the **lace handle**. Each side rides its face's *lace line* (perp to that face's normal). Drawn **only while the Crease is selected**. *(Plural **"laces"** is reserved: multiple lace-runs spaced along a long crease's length — future.)* |
| **`aglet`** | **Ephemeral** | a lace **tip**: **A aglet** (green), **B aglet** (blue) — pull one outward to close / bias that side. The real UX renders each as a **cylinder** (a simplified aglet) whose axis shows its lace direction. |
| **`lace handle`** | **Ephemeral** | the middle (white) grip where the lace crosses the crease — grab the lace here to **cinch** both sides. **Not** an aglet (an aglet is a tip). |
| **`cinch`** | action | tighten a crease toward closed; the **lace handle cinches** both sides at once. |
| **`lacing`** | operation | authoring a crease's closure through its lace (sets `Closed` + `Weight`). *(renames the old `creaseWeighting`.)* |
| `creaseVisual` | **Transient** (born stale) | the crease's always-on line-state: **two thick lines** when open (gap `>` `tolerance`), **one thin line** when closed (`≤` `tolerance`); coloured **red** (open) → **green/blue** as it closes A/B-biased. Parents: the `Crease` Real + the two `SolvedPiece`s. |
| **`tolerance`** | **Doc property** | the open↔closed gate. gap `>` tolerance → **open** (two thick lines); `≤` tolerance → **closed** (one thin line; the lace handle shows its hollow ring). A real distance (material/fab tolerance), not a per-crease value. |
| `Align` | **deferred** deform | the (future) Jiang solve that moves the panels **toward each other** by `Closed`, split by `Weight` (A moves `Closed·(1−Weight)`, B moves `Closed·Weight`) — **not** a pin-to-a-target-seam. Solver-internal, not authored. Out of scope near-term. |

Reuse: `Real`/`Transient`/`Ephemeral`, `Invalidate()` (the Real "rot your children" cascade = `RotDownstream`, `Real.cs:19`),
`rot`/`Mint`/`born stale`, `SolvedPiece` (the develop image), `IsometricLM` (triangle develop) + **Jiang** (quad/PQ deform —
*not yet built*, `docs/PAPER_JIANG2020.md`).

## Identity & geometry (the Phase-1 keying)

- **Identity = the piece pair; geometry = the edge set.** A `Crease` stores its two **piece ids `{A, B}`** and its **`edges`**
  = the *set* of interior edge-pairs joining A and B (matching how `CreaseMap` already aggregates one seam). Non-conforming /
  non-manifold seams are a named seam-consolidation follow-up.
- **Canonical orientation: `A` = the lower piece id.** So `Weight`'s A/B poles and the A/B aglets are stable no matter how the
  crease was minted.
- **A `Crease` is always an interior piece-pair edge.** A piece's edge against the OUTER hull is a **seam** (the future
  B-spline-seam feature / SAVE-OPEN's seam-pin), *not* a Crease — op handlers skip hull edges.
- **DAG wiring.** `creaseVisual` has two Upstream edges → `SolvedFor(A)` and `SolvedFor(B)`, and rots when **either of its own
  two** SolvedPieces rots (not when *any* crease touching A rots). The single-parent Real *tree* is `Doc.Creases`; the
  two-SolvedPiece dependency is Upstream/Downstream in the *DAG*. The **lace + aglets are Ephemeral** (an editor gizmo drawn on
  selection) — *not* in the DAG.

## Node graph

```
Pattern.PieceMap (Real)  ──┐  (propose)
                           ├─ mint ─►  Crease (Real, Doc.Creases)   {A,B} + edge set + lines + Closed + Weight
                           │              └─►  creaseVisual (Transient)   two-thick/one-thin vs Doc tolerance; coloured by Closed/Weight
                           └─►  SolvedPiece × 2 (Transient) ──────────────────────────────────────────────────────────────┘

  (the lace + its A/B aglets + the lace handle are an Ephemeral editor gizmo over a selected Crease — outside this DAG)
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

## Phase 2 — lacing: `Closed` + `Weight` authoring + the lace (NO solve)

Author and *visualize* the deform state; **no geometry deform yet** (the solve is deferred). The whole feature minus the solver.

- **`Closed` + `Weight`** stored on each `Crease` (Real). They drive `creaseVisual`'s **colour** (red open → green/blue) and its
  **line-state** (two thick → one thin at `tolerance`).
- **The lace** (Ephemeral) appears **when the Crease is selected**: the two side aglets (A/B) reaching onto each face + the lace
  handle at the crossing. It starts **open** (`Closed = 0`). Three grips, two jobs:
  - **A / B aglet** — rides its lace line, a real axis in 3D (perp to that face's normal), so it's **directional**: pull
    **outward** to close that side, **inward** to loosen. **Below cinch** the two sides are independent (each closes its own
    side; it transfers to the other only when it reaches the meet). **Once cinched** an aglet **rebalances only** — it shuttles
    `Weight` between A and B, holding the total, so it never reopens.
  - **Lace handle** — **cinches both**. A point on the crease has no natural up/down axis in 3D, so the handle is driven by drag
    **distance** (not a signed axis) → it is **increase-only**: dial the cinch by distance, release commits. The only way to
    loosen a committed cinch is **double-click the lace handle** (→ open, `0,0`). The lace handle renders a **filled disc** while
    there's slack, a **hollow ring** once closed.
  - *Authoring flow:* rough in with the A/B aglets, then cinch home with the lace handle — "how much" and "which side" land on two
    distinct motions.
- **Commit:** mouseup writes `Closed`/`Weight` in one transaction; the colour + line-state are `= f(Closed, Weight, tolerance)`,
  live. **No solve → no warm/cold-drift concern this phase.**
- *(Data framing: the aglets author per-side amounts `A`,`B`; stored `Closed = A+B` capped at the meet, `Weight = B/(A+B)`.)*
- Undo / journal-replay regenerate the state + colour → Definition-of-Done (minus **Persisted** — see Deferred).

## Determinism (this phase)

`Closed` + `Weight` are the only authored state (Real); the `creaseVisual` colour + line-state are a Transient
`= f(Closed, Weight, tolerance)`. Trivially deterministic — there is no solve. The **cold-from-anchor / warm-preview–cold-commit**
contract belongs to the **deferred `Align` phase** (a solve is what's path-dependent; there is none here).

## Deferred (later phases / decisions)

- **`Align` (the deform) — a whole later phase, gated on Jiang.** Each panel deforms *toward the other*: A moves
  `Closed·(1−Weight)`, B moves `Closed·Weight` (**not** pin-to-a-computed-`C`). It needs a **per-point A↔B seam correspondence**
  (which point on A's seam edge meets which on B — non-trivial when the two panels are tessellated differently along the seam);
  that pairing is **solver-internal**, established at solve. Its *contract* (inputs, the seam constraint, failure/residual, "meet
  welded" vs "stays developable") is **unspecified — spec it before building.** Needs the Jiang quad-isometry engine
  (`docs/PAPER_JIANG2020.md`; `IsometricLM` is edge-length = triangle-only), a new engine, not built. **Per-crease independent
  solve** for its v1; the globally-**coupled** solve (shared seam vertices / cones — the "lace up a corset" regime) is deferred.
- **Durable state + save/open.** v1 `Closed`/`Weight` are **session-only** (no sidecar) *and* a boundary-modify **resets** them
  to open (the crease Real persists; only the deform resets). Both are named deviations from the DoD **Persisted** criterion.
  Durable = the ops *carry* the state across a modify (not reset) + a save format (sidecar vs container). `SAVE-OPEN.md`
  currently saves mesh+partition only and re-derives creases.
- **Bezier / `BSpline`-seam** per-vertex `Weight` — the richer future edit (`src/BSpline.cs`).
