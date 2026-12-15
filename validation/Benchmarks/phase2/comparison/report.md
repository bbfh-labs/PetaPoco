# Comparative PostgreSQL results

Each cell is the median of four process-level statistics, except the separate BenchmarkDotNet run. Lower latency and allocations are better. Higher throughput is better.

## PostgreSQL 17.12

### Median latency (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.349 | 0.431 | 0.372 | 0.310 |
| Fetch 100 | 0.557 | 0.751 | 0.691 | 0.616 |
| Fetch 10,000 | 17.375 | 23.535 | 21.377 | 19.500 |
| Join 100 | 0.852 | 1.004 | 0.846 | 0.916 |
| Stream 10,000 | 18.521 | 15.724 | 12.101 | 17.401 |
| Insert 1 + rollback | 0.592 | 0.529 | 0.464 | 0.600 |
| Insert 1,000 + rollback | 242.036 | 283.732 | 267.006 | 256.993 |
| Update 100 + rollback | 0.674 | 0.744 | 0.632 | 0.606 |
| Read + commit | 0.502 | 0.483 | 0.524 | 0.452 |
| Lookup × 8 clients | 0.615 | 0.617 | 0.665 | 0.712 |

### Client allocations (bytes per operation)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 2,255 | 2,400 | 4,456 | 2,696 |
| Fetch 100 | 23,897 | 34,337 | 25,889 | 24,305 |
| Fetch 10,000 | 2,216,097 | 3,255,833 | 2,217,928 | 2,216,677 |
| Join 100 | 27,964 | 38,266 | 30,025 | 28,366 |
| Stream 10,000 | 1,920,670 | 2,594,566 | 1,700,744 | 1,889,575 |
| Insert 1 + rollback | 2,325 | 2,252 | 3,270 | 2,380 |
| Insert 1,000 + rollback | 1,624,473 | 1,384,127 | 2,455,548 | 1,608,421 |
| Update 100 + rollback | 2,181 | 1,946 | 3,039 | 2,174 |
| Read + commit | 2,381 | 2,422 | 4,763 | 3,073 |
| Lookup × 8 clients | 1,944 | 1,995 | 4,132 | 2,391 |

### Lookup detail

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| First query (ms) | 68.669 | 111.413 | 106.068 | 110.927 |
| Single client (ops/s) | 2,344 | 2,047 | 2,330 | 2,697 |
| Eight clients (ops/s) | 10,691 | 11,455 | 10,581 | 9,386 |
| Eight clients P95 (ms) | 1.257 | 1.171 | 1.272 | 1.734 |
| Eight clients P99 (ms) | 2.677 | 1.909 | 1.855 | 3.355 |
| BenchmarkDotNet mean ± SD (µs) | 371.502 ± 44.206 | 325.023 ± 38.573 | 442.105 ± 62.531 | 389.292 ± 122.812 |

### Range of round medians (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.315–0.380 | 0.292–0.481 | 0.336–0.461 | 0.296–0.361 |
| Fetch 10,000 | 14.716–17.854 | 21.732–30.645 | 16.977–23.402 | 17.079–21.870 |
| Stream 10,000 | 13.426–21.030 | 9.257–21.931 | 7.764–16.254 | 12.541–21.471 |
| Insert 1,000 + rollback | 224.376–264.599 | 257.271–298.271 | 246.341–302.980 | 194.621–290.458 |
| Lookup × 8 clients | 0.587–0.693 | 0.572–0.628 | 0.644–0.666 | 0.697–0.864 |

## PostgreSQL 18.7

### Median latency (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.365 | 0.377 | 0.367 | 0.410 |
| Fetch 100 | 0.645 | 0.643 | 0.821 | 0.741 |
| Fetch 10,000 | 23.540 | 25.184 | 24.149 | 18.619 |
| Join 100 | 0.843 | 0.873 | 0.893 | 0.870 |
| Stream 10,000 | 9.525 | 9.598 | 11.089 | 10.346 |
| Insert 1 + rollback | 0.553 | 0.396 | 0.483 | 0.440 |
| Insert 1,000 + rollback | 236.023 | 263.444 | 287.222 | 250.960 |
| Update 100 + rollback | 0.671 | 0.642 | 0.682 | 0.713 |
| Read + commit | 0.494 | 0.426 | 0.543 | 0.552 |
| Lookup × 8 clients | 0.607 | 0.644 | 0.698 | 0.686 |

### Client allocations (bytes per operation)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 2,256 | 2,397 | 4,462 | 2,697 |
| Fetch 100 | 23,897 | 34,337 | 25,889 | 24,305 |
| Fetch 10,000 | 2,216,108 | 3,256,384 | 2,218,027 | 2,216,195 |
| Join 100 | 27,842 | 38,389 | 30,025 | 28,220 |
| Stream 10,000 | 1,532,310 | 2,608,948 | 1,721,746 | 1,536,908 |
| Insert 1 + rollback | 2,399 | 2,253 | 3,276 | 2,312 |
| Insert 1,000 + rollback | 1,624,024 | 1,393,327 | 2,465,092 | 1,607,795 |
| Update 100 + rollback | 2,186 | 1,941 | 3,046 | 2,173 |
| Read + commit | 2,384 | 2,433 | 4,782 | 3,073 |
| Lookup × 8 clients | 1,941 | 1,995 | 4,129 | 2,389 |

### Lookup detail

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| First query (ms) | 59.615 | 113.552 | 119.766 | 116.309 |
| Single client (ops/s) | 2,356 | 2,322 | 2,362 | 1,964 |
| Eight clients (ops/s) | 10,784 | 10,621 | 10,064 | 10,414 |
| Eight clients P95 (ms) | 1.242 | 1.337 | 1.311 | 1.263 |
| Eight clients P99 (ms) | 2.033 | 2.587 | 1.939 | 2.186 |
| BenchmarkDotNet mean ± SD (µs) | 332.963 ± 46.124 | 356.396 ± 68.114 | 418.689 ± 92.600 | 408.273 ± 111.411 |

### Range of round medians (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.299–0.444 | 0.342–0.438 | 0.356–0.417 | 0.272–0.490 |
| Fetch 10,000 | 14.566–27.152 | 24.199–31.570 | 14.464–24.924 | 15.710–20.282 |
| Stream 10,000 | 8.809–19.276 | 7.508–11.808 | 7.204–16.035 | 9.561–19.128 |
| Insert 1,000 + rollback | 218.493–249.591 | 238.085–274.043 | 273.508–312.734 | 220.166–313.063 |
| Lookup × 8 clients | 0.568–0.691 | 0.629–0.690 | 0.668–0.735 | 0.632–0.697 |
