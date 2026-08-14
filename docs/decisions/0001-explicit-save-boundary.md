# Decision 0001: Explicit save boundary

- Status: accepted
- Scope: MagicEF v1 reference protocol

## Context

Legacy MagicEF repositories constructed and owned their database contexts. Their `Add`, `Update`, and `Delete` methods called `SaveChanges` immediately, which gave each short-lived repository operation a complete persistence lifecycle.

MagicEF v1 instead uses dependency injection. Generated repositories in one scope receive the same scoped `DbContext`. Retaining the legacy behavior would make every repository write flush all pending changes in that shared tracker while also splitting a multi-repository application operation across several independent saves.

## Decision

Repository write methods only stage EF tracking changes. The reference protocol exposes `IDataSession<TContext>` as a scoped, context-specific save capability with `SaveChanges` and `SaveChangesAsync`.

Generated registration binds one data session to the same configured scoped context as writable repositories. Update and delete APIs are synchronous because staging those states performs no asynchronous work. Asynchronous add methods remain for EF value generators that require them.

MagicEF does not provide immediate-save convenience methods in the core contract. A save flushes all tracked changes, so an entity-specific convenience name could misrepresent its effect.

## Consequences

- Multiple repositories can participate in one EF save and, for providers supporting transactions, one default transaction.
- Persistence and concurrency exceptions occur at the data-session save boundary.
- Cancellation applies to asynchronous staging when EF performs asynchronous value generation and to `SaveChangesAsync`; failed or cancelled saves can leave state tracked.
- Read-only repositories are unchanged and read-only-only registrations do not expose a save gateway.
- Multiple contexts remain separate units of work and are distinguished by `IDataSession<TContext>`.
- Legacy applications must place explicit saves at their intended operation boundaries.
