# Initial Release build measurements

Run the commands in the repository README. Debian 13 x64, Xeon Platinum
8573C shared worker, SDK 10.0.405, net10.0, Npgsql 10.0.4 and PostgreSQL 17
over loopback. Seven batches after warmup, median wall time and mean
current-thread allocation. Cold mapping includes explicit cache reset and
IL creation in a warmed process. Scalar includes network time and excludes
allocations on other threads. These are observations, not regression limits.

```
flush + remap + read         311979.0 ns/op    5312.0 B/op
metadata lookup                 661.4 ns/op     200.0 B/op
cached factory + read           414.3 ns/op     624.0 B/op
materialize                      91.3 ns/op      56.0 B/op
SQL generation                 1275.4 ns/op    1856.0 B/op
bind command                    818.9 ns/op     866.0 B/op
PostgreSQL scalar            237931.0 ns/op    1623.7 B/op
```

## Cache experiment

SDK 10.0.405, Npgsql 11.0.0, PostgreSQL 17, same cloud worker. Medians
of three Release processes before (69706c4) and after changing cache keys
to value tuples and moving closures to misses. Times in ns/op, allocations
in B/op. Timing varied considerably, including the unchanged direct delegate
and database controls. Only the cache allocation reduction was consistent.

| Operation | Before ns | After ns | Before B | After B |
|---|---:|---:|---:|---:|
| Flush, remap and read | 122305 | 126179 | 5312 | 5216 |
| Metadata lookup | 196.4 | 79.9 | 200 | 0 |
| Cached factory and read | 767.3 | 441.5 | 624 | 56 |
| Materialize | 54.8 | 237.8 | 56 | 56 |
| SQL generation | 771.1 | 778.4 | 1856 | 1856 |
| Bind | 835.4 | 674.2 | 866.8 | 867.2 |
| PostgreSQL scalar | 219939.8 | 289155.8 | 1623.8 | 1623.9 |
