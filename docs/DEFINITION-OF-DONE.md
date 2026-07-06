# Definition of Done

Terse. A feature is **done** when:

- **Replayable** — every command is replayable from the journal.
- **Readable & concise** — the journal is human-readable and concise; use a `#` comment only when the user's action can't be inferred from the deltas alone.
- **Refresh / dependency tree functional** — the Real / Transient / Ephemeral relationships are functional and test-protected. (Model: [docs/specs/DOC-SPEC.md](specs/DOC-SPEC.md).)
- **Persisted** — authored **Real** state round-trips through save/open; **Transient** / **Ephemeral** state is re-derived, not saved.
