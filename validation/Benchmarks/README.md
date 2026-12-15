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
