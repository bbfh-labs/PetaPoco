# Comparative PostgreSQL results

Each cell is the median of four process-level statistics, except the separate BenchmarkDotNet run. Lower latency and allocations are better. Higher throughput is better.

## PostgreSQL 17.12

### Median latency (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.406 | 0.363 | 0.397 | 0.408 |
| Fetch 100 | 0.772 | 0.698 | 0.775 | 0.712 |
| Fetch 10,000 | 20.133 | 22.687 | 24.619 | 24.070 |
| Join 100 | 1.059 | 0.795 | 0.918 | 1.036 |
| Stream 10,000 | 10.679 | 12.954 | 19.175 | 11.726 |
| Insert 1 + rollback | 0.514 | 0.533 | 0.525 | 0.574 |
| Insert 1,000 + rollback | 281.423 | 234.475 | 289.123 | 277.010 |
| Update 100 + rollback | 0.773 | 0.657 | 0.705 | 0.753 |
| Read + commit | 0.573 | 0.498 | 0.516 | 0.499 |
| Lookup × 8 clients | 0.639 | 0.608 | 0.734 | 0.641 |

### Client allocations (bytes per operation)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 2,257 | 2,400 | 4,456 | 2,696 |
| Fetch 100 | 23,897 | 34,337 | 25,889 | 24,305 |
| Fetch 10,000 | 2,216,120 | 3,255,830 | 2,218,068 | 2,216,227 |
| Join 100 | 27,955 | 38,393 | 30,025 | 27,989 |
| Stream 10,000 | 1,601,952 | 2,724,984 | 1,830,233 | 1,569,910 |
| Insert 1 + rollback | 2,235 | 2,254 | 3,277 | 2,363 |
| Insert 1,000 + rollback | 1,624,189 | 1,384,053 | 2,464,985 | 1,608,629 |
| Update 100 + rollback | 2,191 | 1,951 | 3,045 | 2,167 |
| Read + commit | 2,384 | 2,427 | 4,765 | 3,075 |
| Lookup × 8 clients | 1,941 | 1,994 | 4,123 | 2,389 |

### Lookup detail

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| First query (ms) | 67.443 | 118.934 | 113.403 | 114.320 |
| Single client (ops/s) | 2,121 | 2,050 | 1,962 | 2,043 |
| Eight clients (ops/s) | 10,337 | 11,590 | 8,859 | 10,561 |
| Eight clients P95 (ms) | 1.319 | 1.128 | 1.709 | 1.271 |
| Eight clients P99 (ms) | 2.597 | 1.659 | 3.296 | 1.980 |
| BenchmarkDotNet mean ± SD (µs) | 390.649 ± 61.939 | 314.667 ± 42.471 | 368.486 ± 78.206 | 355.000 ± 60.591 |

### Range of round medians (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.324–0.429 | 0.346–0.456 | 0.337–0.456 | 0.298–0.462 |
| Fetch 10,000 | 18.867–24.224 | 19.782–24.985 | 22.605–25.644 | 21.815–25.642 |
| Stream 10,000 | 9.159–11.161 | 9.932–34.498 | 13.614–23.168 | 10.556–14.317 |
| Insert 1,000 + rollback | 213.917–292.994 | 202.493–245.086 | 253.811–382.010 | 248.593–308.110 |
| Lookup × 8 clients | 0.575–0.661 | 0.595–0.655 | 0.703–0.778 | 0.605–0.716 |

## PostgreSQL 18.7

### Median latency (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.342 | 0.345 | 0.457 | 0.376 |
| Fetch 100 | 0.640 | 0.657 | 0.816 | 0.762 |
| Fetch 10,000 | 22.631 | 23.315 | 21.437 | 19.528 |
| Join 100 | 0.892 | 0.812 | 0.903 | 0.963 |
| Stream 10,000 | 13.264 | 10.037 | 18.360 | 17.403 |
| Insert 1 + rollback | 0.474 | 0.550 | 0.540 | 0.547 |
| Insert 1,000 + rollback | 230.853 | 270.554 | 316.916 | 279.641 |
| Update 100 + rollback | 0.702 | 0.707 | 0.742 | 0.786 |
| Read + commit | 0.453 | 0.561 | 0.551 | 0.527 |
| Lookup × 8 clients | 0.634 | 0.632 | 0.708 | 0.700 |

### Client allocations (bytes per operation)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 2,256 | 2,400 | 4,456 | 2,696 |
| Fetch 100 | 23,897 | 34,337 | 25,889 | 24,305 |
| Fetch 10,000 | 2,216,094 | 3,158,545 | 2,218,008 | 2,216,207 |
| Join 100 | 27,952 | 35,266 | 30,086 | 28,366 |
| Stream 10,000 | 1,634,285 | 2,514,021 | 1,955,109 | 1,926,657 |
| Insert 1 + rollback | 2,361 | 2,266 | 3,271 | 2,388 |
| Insert 1,000 + rollback | 1,624,317 | 1,384,411 | 2,458,959 | 1,608,391 |
| Update 100 + rollback | 2,196 | 1,949 | 3,042 | 2,178 |
| Read + commit | 2,381 | 2,418 | 4,755 | 3,080 |
| Lookup × 8 clients | 1,943 | 1,996 | 4,128 | 2,386 |

### Lookup detail

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| First query (ms) | 65.434 | 115.059 | 106.682 | 113.784 |
| Single client (ops/s) | 2,486 | 2,354 | 1,912 | 2,345 |
| Eight clients (ops/s) | 10,445 | 9,705 | 9,291 | 8,937 |
| Eight clients P95 (ms) | 1.256 | 1.339 | 1.660 | 1.457 |
| Eight clients P99 (ms) | 3.015 | 3.100 | 2.848 | 3.989 |
| BenchmarkDotNet mean ± SD (µs) | 236.608 ± 37.280 | 360.180 ± 28.309 | 405.204 ± 111.938 | 486.585 ± 208.950 |

### Range of round medians (ms)

| Workload | Npgsql | Dapper | Upstream | BBFH |
|---|---:|---:|---:|---:|
| Lookup by ID | 0.288–0.429 | 0.307–0.394 | 0.329–0.514 | 0.349–0.460 |
| Fetch 10,000 | 19.791–26.947 | 21.061–25.779 | 16.321–22.774 | 19.284–29.799 |
| Stream 10,000 | 9.466–18.240 | 8.952–12.561 | 13.873–20.371 | 8.825–21.390 |
| Insert 1,000 + rollback | 219.058–241.221 | 242.119–276.089 | 298.016–330.120 | 255.191–328.922 |
| Lookup × 8 clients | 0.596–0.746 | 0.625–0.664 | 0.691–0.996 | 0.651–0.743 |
