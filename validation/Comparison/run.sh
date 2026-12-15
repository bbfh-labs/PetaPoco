#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_PROCESSOR_COUNT=${DOTNET_PROCESSOR_COUNT:-2}
root=$(cd ../.. && pwd)
mkdir -p "$root/artifacts"
out=$(mktemp -d "$root/artifacts/comparison-XXXXXXXX")
echo "Results in $out"
dotnet restore ../../PetaPoco --locked-mode
dotnet pack ../../PetaPoco -c Release --no-restore -o "$root/artifacts"
dotnet restore Reference --locked-mode
# Fresh cache prevents an earlier preview with the same version from being reused.
dotnet restore Fork --packages "$out/packages"
for project in Reference Fork; do
  dotnet build "$project" --no-restore -c Release
done
compose=(docker compose -p "comparison-$$" -f "$PWD/compose.yml")
trap '"${compose[@]}" down -v' EXIT
"${compose[@]}" up -d --wait
for version in 17 18; do
  "${compose[@]}" exec -T "pg$version" psql -v ON_ERROR_STOP=1 -U postgres <seed.sql
  docker image inspect "postgres:$version" --format '{{index .RepoDigests 0}}' >>"$out/environment.txt"
done
dotnet --info >>"$out/environment.txt"
echo "DOTNET_PROCESSOR_COUNT=$DOTNET_PROCESSOR_COUNT" >>"$out/environment.txt"
echo 'version,client,round,workload,n,seconds,ops_s,p50_us,p95_us,p99_us,bytes,cpu_ms,gen0,gen1,gen2,peak_rss_bytes,first_query_us' >"$out/runs.csv"
echo 'kind,version,client,mean_us,sd_us' >"$out/bdn.csv"
clients=(Raw Dapper Upstream BBFH)
for ((round=0; round<4; round++)); do
  for ((slot=0; slot<4; slot++)); do
    client=${clients[$(((slot+round)%4))]}
    host=Reference
    if [[ $client == BBFH ]]; then host=Fork; fi
    dll="$PWD/$host/bin/Release/net10.0/$host.dll"
    versions=(17 18)
    if ((round % 2)); then versions=(18 17); fi
    for version in "${versions[@]}"; do
      echo "Round $((round+1)) $client PostgreSQL $version"
      dotnet "$dll" "$client" "$version" "$((round+1))" >>"$out/runs.csv"
      if ((round == 0)); then
        log="$out/$version-$client.log"
        (cd "$out" && dotnet "$dll" "$client" "$version" bdn) >"$log" 2>&1
        grep '^BDN,' "$log" >>"$out/bdn.csv"
      fi
    done
  done
done
python3 summarize.py "$out" | tee "$out/report.md"
