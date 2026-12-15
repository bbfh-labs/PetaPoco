# Comparative PostgreSQL results

Each cell is the median of four process-level statistics, except the separate BenchmarkDotNet run. Lower latency and allocations are better. Higher throughput is better.

## PostgreSQL 17.12

### Median latency (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.357 | 0.326 | 0.394 | 0.473 |
| Fetch 100 | 0.627 | 0.664 | 0.671 | 0.727 |
| Fetch 10,000 | 20.642 | 17.335 | 21.770 | 21.604 |
| Join 100 | 0.859 | 0.982 | 0.892 | 0.920 |
| Stream 10,000 | 15.575 | 16.109 | 14.220 | 11.583 |
| Insert 1 + rollback | 0.498 | 0.587 | 0.468 | 0.682 |
| Insert 1,000 + rollback | 225.812 | 203.408 | 247.093 | 234.206 |
| Update 100 + rollback | 0.564 | 0.577 | 0.732 | 0.713 |
| Read + commit | 0.435 | 0.406 | 0.600 | 0.485 |
| Lookup × 8 clients | 0.602 | 0.612 | 0.654 | 0.689 |

### Client allocations (bytes per operation)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 2,256 | 2,399 | 4,456 | 3,763 |
| Fetch 100 | 23,897 | 34,337 | 25,889 | 25,193 |
| Fetch 10,000 | 2,216,179 | 3,255,795 | 2,218,359 | 2,217,251 |
| Join 100 | 27,955 | 38,394 | 30,025 | 29,341 |
| Stream 10,000 | 1,899,876 | 2,891,380 | 1,917,025 | 1,767,934 |
| Insert 1 + rollback | 2,299 | 2,243 | 3,273 | 3,145 |
| Insert 1,000 + rollback | 1,624,317 | 1,383,309 | 2,456,413 | 2,285,687 |
| Update 100 + rollback | 2,186 | 1,950 | 3,038 | 2,884 |
| Read + commit | 2,383 | 2,425 | 4,766 | 4,097 |
| Lookup × 8 clients | 1,942 | 1,998 | 4,124 | 3,434 |

### Lookup detail

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| First query (ms) | 51.258 | 116.114 | 108.001 | 100.722 |
| Single client (ops/s) | 2,221 | 2,641 | 2,104 | 1,784 |
| Eight clients (ops/s) | 11,624 | 11,569 | 10,696 | 9,302 |
| Eight clients P95 (ms) | 1.130 | 1.139 | 1.226 | 1.501 |
| Eight clients P99 (ms) | 1.668 | 1.700 | 1.706 | 3.243 |
| BenchmarkDotNet mean ± SD (µs) | 304.178 ± 55.555 | 450.773 ± 155.631 | 361.547 ± 42.583 | 362.914 ± 70.126 |

### Range of round medians (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.285–0.396 | 0.281–0.381 | 0.307–0.484 | 0.391–0.563 |
| Fetch 10,000 | 17.932–24.686 | 13.007–25.309 | 15.566–26.441 | 16.684–26.338 |
| Stream 10,000 | 12.560–21.269 | 10.253–20.998 | 8.130–17.604 | 11.097–13.310 |
| Insert 1,000 + rollback | 213.131–235.543 | 181.251–224.370 | 220.053–275.964 | 196.365–293.256 |
| Lookup × 8 clients | 0.564–0.651 | 0.573–0.634 | 0.594–0.706 | 0.648–0.761 |

## PostgreSQL 18.7

### Median latency (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.366 | 0.289 | 0.397 | 0.401 |
| Fetch 100 | 0.676 | 0.633 | 0.705 | 0.731 |
| Fetch 10,000 | 22.538 | 22.952 | 20.600 | 20.590 |
| Join 100 | 0.960 | 0.807 | 0.986 | 0.885 |
| Stream 10,000 | 16.760 | 11.823 | 17.147 | 13.381 |
| Insert 1 + rollback | 0.443 | 0.531 | 0.606 | 0.501 |
| Insert 1,000 + rollback | 264.286 | 252.647 | 261.973 | 257.880 |
| Update 100 + rollback | 0.740 | 0.623 | 0.652 | 0.643 |
| Read + commit | 0.493 | 0.488 | 0.443 | 0.526 |
| Lookup × 8 clients | 0.587 | 0.600 | 0.642 | 0.683 |

### Client allocations (bytes per operation)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 2,256 | 2,400 | 4,459 | 3,775 |
| Fetch 100 | 23,897 | 34,337 | 25,889 | 25,193 |
| Fetch 10,000 | 2,216,100 | 3,256,296 | 2,218,212 | 2,217,122 |
| Join 100 | 27,953 | 38,393 | 30,025 | 28,699 |
| Stream 10,000 | 1,723,912 | 2,597,875 | 1,842,736 | 1,686,082 |
| Insert 1 + rollback | 2,395 | 2,251 | 3,274 | 3,133 |
| Insert 1,000 + rollback | 1,624,568 | 1,384,284 | 2,462,041 | 2,303,981 |
| Update 100 + rollback | 2,187 | 1,947 | 3,036 | 2,893 |
| Read + commit | 2,388 | 2,428 | 4,755 | 4,098 |
| Lookup × 8 clients | 1,943 | 1,994 | 4,125 | 3,431 |

### Lookup detail

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| First query (ms) | 58.217 | 121.476 | 95.970 | 114.461 |
| Single client (ops/s) | 2,248 | 2,884 | 2,058 | 2,195 |
| Eight clients (ops/s) | 11,657 | 11,947 | 10,093 | 9,483 |
| Eight clients P95 (ms) | 1.149 | 1.115 | 1.458 | 1.516 |
| Eight clients P99 (ms) | 1.694 | 1.506 | 2.327 | 2.485 |
| BenchmarkDotNet mean ± SD (µs) | 362.245 ± 127.749 | 327.986 ± 29.288 | 369.885 ± 86.905 | 310.403 ± 39.397 |

### Range of round medians (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.271–0.410 | 0.270–0.371 | 0.290–0.412 | 0.382–0.431 |
| Fetch 10,000 | 18.028–27.134 | 12.569–26.344 | 18.374–24.838 | 17.479–23.202 |
| Stream 10,000 | 7.653–25.963 | 9.331–15.130 | 9.807–20.059 | 8.871–17.620 |
| Insert 1,000 + rollback | 213.785–286.903 | 152.581–280.569 | 245.780–309.395 | 243.720–348.035 |
| Lookup × 8 clients | 0.564–0.643 | 0.558–0.609 | 0.636–0.699 | 0.649–0.691 |
