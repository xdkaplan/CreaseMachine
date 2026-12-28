# The Real / Transient / Ephemeral node model — a portable primer

A small state-architecture pattern for an interactive editor (CAD, vector,
3D, DAW — anything with documents, undo, derived views, and a save file).
It answers three questions *with one distinction*: **what can be undone,
what must be recomputed, and what gets written to disk.**

This is a generic write-up. The examples below are deliberately *not* from
any one app — substitute your own domain's objects.

---

## The one distinction

Every piece of state in the editor is exactly one of three kinds:

| Kind | What it is | Undoable? | Saved to disk? | Recomputed? |
|------|------------|-----------|----------------|-------------|
| **Real** | authored source of truth | **yes** (only via a transaction) | **yes** (the *only* thing saved) | never — it's the source |
| **Transient** | *derived* from Reals | no | no | **yes** — cached, refreshed when stale |
| **Ephemeral** | computed once, thrown away | no | no | no — just discarded |

Read the table top-to-bottom as a **durability scale: safe → dragons.**
Real is bedrock. Transient is a cache that can go stale. Ephemeral
evaporates the moment its scope ends.

### Real — the authored truth
The things the user actually *creates and edits*, plus their properties.
In a CAD app: the solids, sketches, the feature/assembly tree, parameters.
Reals are the sole contents of the save file. They are **never stale**
(they're the source), and they change **only through a transaction** (see
below), which is what makes undo possible.

### Transient — derived, cached, refreshable
Anything *computed from* Reals: a tessellation for display, bounding boxes,
a flattened/meshed representation, snap guides, an analysis overlay. A
Transient is **computed-from** Real, never a live alias of it. It carries a
**Fresh / Stale** flag; when its inputs change it's marked stale and
**refreshed** on next use. It is never saved — on reload you rebuild it
from the Reals. Two flavors:
- **Grown** — regenerates *itself* on read (pull).
- **Supplied** — fed by an external producer (push), e.g. a background
  solve writes its result into the Transient.

### Ephemeral — scratch that evaporates
State that lives only for a moment and is thrown away when its scope ends:
the in-progress gesture's accumulators, the current **selection**, the
camera/viewport, a marquee rectangle. Not undoable, not saved, and — unlike
a Transient — **not even refreshed**. It just ceases to exist.

> Rule of thumb: *If losing it on reload is fine and nobody undoes it, it's
> not Real.* If you also never need to recompute it, it's Ephemeral; if you
> do, it's Transient.

---

## The two graphs

The Reals and the Transients live in **two different graphs**, and keeping
them separate (with distinct vocabulary) is the heart of the pattern.

### Real → an ownership **tree**  (Parent / Child)
Reals are organized by **containment**: a group *contains* shapes, an
assembly *contains* parts. Each Real has **one parent** (who owns it). The
edges are **Parent / Child** = *contains* / *owned-by*. This tree is what
gets walked to save, to delete-with-children, to scope a selection.

### Transient → a dependency **DAG**  (Upstream / Downstream)
Transients are organized by **derivation**: a Transient *derives from* one
or more inputs and *feeds* others. A Transient can have **several
upstreams** (hence a DAG, not a tree). The edges are **Upstream /
Downstream** = *derives-from* / *feeds*. The DAG **hangs off** the Real
tree: **Reals are the sources** (roots) of the dependency graph, and
Transients fan out downstream from them.

Keeping the two vocabularies apart is load-bearing. "Parent/Child" is
*only* ownership; "Upstream/Downstream" is *only* derivation. A Transient
is never a "child" of the Real it derives from — it's **downstream** of it.
Conflating them is how refresh logic and undo logic start corrupting each
other.

```
   Real tree (ownership)            Transient DAG (derivation)
        Doc                          Real ──► Transient ──► Transient
       /   \                                 ▲
    Group  Part          a Transient may derive from several Reals/Transients
    /  \
 Shape Shape            (Reals are the SOURCES of the DAG; Transients hang off them)
```

---

## Refresh (the "rot" cascade)

When a Real changes, every Transient **downstream** of it is now stale.
Mark them stale and let them refresh on next read — don't eagerly
recompute. A common name for "mark-stale-and-propagate" is **rot**: a Real
mutation **originates** a rot, which **cascades downstream** through the
DAG. A Grown Transient regrows itself when next pulled; a Supplied one
waits for its producer to refill it.

Crucially: **only a Real originates a rot.** A Transient that changes
because it refreshed does *not* start a new authored change — it's just
catching up to its sources. This is why Reals change only via transactions
and Transients never do.

---

## Transactions (how Reals mutate, and why undo works)

Every mutation of a Real goes through one chokepoint — a **transaction**:

```
open  →  apply change(s)  →  run        (one gesture = one transaction)
```

- All the edits in a gesture accumulate into **one undo unit**.
- The change is expressed as a reversible **delta** (an invertible
  description of what changed: "this property went From → To"), so undo is
  just *invert the delta* and redo is *re-apply* it.
- During the gesture, the preview/accumulators are **Ephemeral**; only on
  "run" do they become a committed Real change on the undo stack.
- Entry points **self-reject while a transaction is open** (or while a long
  operation has marked the doc busy), so a stray undo mid-gesture is a clean
  no-op rather than a corruption.

The **selection** and the **camera** are *not* on the undo stack — they're
Ephemeral. Undo moves authored state, not where you were looking.

---

## Why this earns its keep

One distinction answers all three hard questions consistently:

- **Undo** operates on Reals only, through transactions/deltas.
- **Save** writes Reals only; everything else rebuilds on load.
- **Refresh** propagates down the Transient DAG when a Real rots.

Get the three buckets right and the editor's trickiest subsystems — undo,
persistence, and incremental recompute — stop fighting each other, because
each one is defined over exactly one bucket.

---

*Adapted, domain-stripped, from the CreaseMachine/PieceSolver node model
(`docs/specs/DOC-SPEC.md`). Nothing here is specific to that app.*
