"""Validate every run and summarize per-process measurements without pooling tails."""
import csv
from pathlib import Path
from statistics import median
import sys

root = Path(sys.argv[1])
clients = ('Raw', 'Dapper', 'Upstream', 'BBFH')
labels = ('Npgsql', 'Dapper', 'Upstream', 'BBFH')
cases = {
    'lookup': ('Lookup by ID', 1000),
    'fetch100': ('Fetch 100', 200),
    'fetch10000': ('Fetch 10,000', 25),
    'join100': ('Join 100', 200),
    'stream10000': ('Stream 10,000', 25),
    'insert1': ('Insert 1 + rollback', 100),
    'insert1000': ('Insert 1,000 + rollback', 3),
    'update100': ('Update 100 + rollback', 100),
    'transaction': ('Read + commit', 100),
    'concurrent8': ('Lookup × 8 clients', 4000),
}

def read(file, keys):
    result = {}
    with (root / file).open(newline='') as f:
        for row in csv.DictReader(f):
            key = tuple(row[k] for k in keys)
            if key in result or None in row or None in row.values():
                raise ValueError(f'Invalid or duplicate record {key}')
            result[key] = row
    return result

runs = read('runs.csv', ['version','client','workload','round'])
bdn = read('bdn.csv', ['version','client'])
versions = sorted({key[0] for key in runs})
if [v.split('.')[0] for v in versions] != ['17','18'] or len(runs) != 320 or len(bdn) != 8:
    raise ValueError('Expected two versions, four clients and four complete rounds')

def samples(version, client, case):
    rows = [runs[version,client,case,str(i)] for i in range(1,5)]
    for row in rows:
        if (int(row['n']) != cases[case][1] or
            not 0 < float(row['p50_us']) <= float(row['p95_us']) <= float(row['p99_us']) or
            abs(float(row['ops_s']) * float(row['seconds']) - int(row['n'])) > 0.1):
            raise ValueError(row)
    return rows

def table(title, lines):
    print(f'\n### {title}\n')
    print('| Workload | ' + ' | '.join(labels) + ' |')
    print('|---|---:|---:|---:|---:|')
    for label, values in lines:
        print('| ' + label + ' | ' + ' | '.join(values) + ' |')

print('# Comparative PostgreSQL results')
print('\nEach cell is the median of four process-level statistics, except the separate BenchmarkDotNet run. Lower latency and allocations are better. Higher throughput is better.')
for version in versions:
    print(f'\n## PostgreSQL {version}')
    for title, metric in [('Median latency (ms)', 'p50_us'), ('Client allocations (bytes per operation)', 'bytes')]:
        lines = []
        for case, (label, _) in cases.items():
            values = []
            for client in clients:
                rows = samples(version, client, case)
                if metric == 'bytes':
                    values.append(f"{median(int(r['bytes'])/int(r['n']) for r in rows):,.0f}")
                else:
                    values.append(f"{median(float(r[metric]) for r in rows)/1000:,.3f}")
            lines.append((label, values))
        table(title, lines)
    lines = []
    for case, label, metric, scale in [
        ('lookup','First query (ms)', 'first_query_us', 1000),
        ('lookup','Single client (ops/s)', 'ops_s', 1),
        ('concurrent8','Eight clients (ops/s)', 'ops_s', 1),
        ('concurrent8','Eight clients P95 (ms)', 'p95_us', 1000),
        ('concurrent8','Eight clients P99 (ms)', 'p99_us', 1000)]:
        values = [median(float(r[metric]) for r in samples(version,c,case))/scale for c in clients]
        lines.append((label,[f'{v:,.0f}' if scale == 1 else f'{v:,.3f}' for v in values]))
    lines.append(('BenchmarkDotNet mean ± SD (µs)',
                  [f"{bdn[version,c]['mean_us']} ± {bdn[version,c]['sd_us']}" for c in clients]))
    table('Lookup detail', lines)
    ranges = []
    for case in ('lookup', 'fetch10000', 'stream10000', 'insert1000', 'concurrent8'):
        values = []
        for c in clients:
            timings = [float(r['p50_us'])/1000 for r in samples(version,c,case)]
            values.append(f'{min(timings):.3f}–{max(timings):.3f}')
        ranges.append((cases[case][0],values))
    table('Range of round medians (ms)', ranges)
