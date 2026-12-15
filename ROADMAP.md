# Roadmap review

## Production changes in PR #2

1. **Data integrity.** Transaction startup observes cancellation before opening
   and forwards it to asynchronous providers. Failed commits release transaction
   state and the acquired connection reference. The PostgreSQL checks cover
   deferred constraints, subsequent rollback, nested abort, connection ownership,
   in-flight cancellation, ranges and microsecond UTC boundaries.
2. **Performance.** Mapping cache hits use value keys and avoid allocating
   closures and Lazy objects. [Measurements](validation/Benchmarks/README.md)
   support lower allocations. Wall times were noisy. Command helpers use typed
   results and forward existing provider tasks. Cache lifetimes are unchanged.
3. **Operations.** The .NET 10 ActivitySource is opt-in. No SQL or parameters
   are attached. New diagnostics and experiment files use nullable annotations.
   Public signatures remain unchanged. NuGet audit covers transitive packages.

## Experiments and decision points

- [Batches](validation/Consumer/BatchChecks.cs) compare 128-row chunks using
  PostgreSQL arrays and binary COPY. Both paths exercise triggers, generated
  keys, bounded updates and rollback. COPY has no per-row RETURNING result.
  Keep bulk operations separate from CRUD pending throughput and failure-mode
  measurements on representative schemas.
- [Generated mapping](validation/Projection) uses a private compiler generator
  and a statically registered PostgreSQL factory. It checks two known join
  segments, aliases, a mapper converter, nulls and unsupported shapes. The JIT
  test compares the existing emitted factory. Native AOT compiles just the
  known projection path. Neither generator nor prototype ships in the package.

## Next decisions

1. Validate transaction recovery and allocation results in a staging workload.
   A lost connection during commit can leave the outcome unknown. Reconcile
   durable keys before any retry. Never share a Database instance concurrently.
2. Before promoting the generator, define shape registration, schema mismatch
   behavior and converter coverage. Retain dynamic fallback for ordinary JIT
   use. PocoData and MultiPocoFactory still rely on reflection and emitted IL.
   Full trimming or Native AOT support would require a separate design review.
