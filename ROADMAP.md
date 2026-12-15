# Priorities

1. **Compatibility and data integrity.** Isolate and upgrade the legacy
   netcoreapp2.1/net472 provider suites (including Npgsql 4 and MySqlConnector
   1). Keep Framework targets until consumer inventory and approval. Add
   PostgreSQL version coverage, timestamp boundaries, arrays, ranges,
   cancellation under load, nested rollback, failed commit and externally
   owned connections. Audit token forwarding, async disposal and cache
   concurrency. Keep Database instances scoped to one operation.
2. **Measured incremental work.** Profile cache keys, boxing, parameter
   expansion and emitted materializers. Compare latency and allocations
   before changing cache lifetimes. Test bounded transactional batch
   inserts/updates and optional PostgreSQL COPY separately for key, trigger
   and rollback semantics. Explore opt-in ActivitySource diagnostics for
   OpenTelemetry without recording SQL values. Stage nullable annotations
   internally before changing caller warnings.
3. **Architecture experiments.** PocoData and MultiPocoFactory rely on
   reflection and runtime code generation. Prototype opt-in generated
   factories for known shapes behind the existing mapper contract. Retain
   dynamic fallback on JIT runtimes. Test converter parity, aliases, joins
   and nulls. Native AOT needs an explicit unsupported-shape error, static
   provider registration and trimmed publish tests. No AOT guarantee today.
