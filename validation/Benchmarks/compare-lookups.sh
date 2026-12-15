#!/usr/bin/env bash
# Compare identical benchmark executables, swapping only binary-compatible library DLLs.
set -euo pipefail
cd "$(dirname "$0")/../.."
: "${PG17_TEST:?Set PG17_TEST to a disposable PostgreSQL 17 connection string}"
: "${PG18_TEST:?Set PG18_TEST to a disposable PostgreSQL 18 connection string}"
export DOTNET_PROCESSOR_COUNT=2
case "${1:---lookup}" in
    --lookup) mode=--lookup; rounds=6; tiered=0; file=paired.csv ;;
    --sustained) mode=--sustained; rounds=3; tiered=1; file=sustained.csv ;;
    *) echo "Usage: $0 [--lookup|--sustained]" >&2; exit 2 ;;
esac
mkdir -p artifacts
out=$(mktemp -d "$PWD/artifacts/lookup-XXXXXXXX")
mkdir "$out/base"
git archive 010d59e | tar -x -C "$out/base"
dotnet restore "$out/base/PetaPoco" --locked-mode
dotnet build "$out/base/PetaPoco" --no-restore -c Release -f net10.0
dotnet restore validation/Benchmarks --locked-mode
dotnet build validation/Benchmarks --no-restore -c Release
dotnet restore validation/Upstream --locked-mode --packages "$out/packages"
for variant in upstream before after; do
    cp -R validation/Benchmarks/bin/Release/net10.0 "$out/$variant"
done
cp "$out/base/PetaPoco/bin/Release/net10.0/PetaPoco.dll" "$out/before/"
cp "$out/packages/petapoco.compiled/6.0.683/lib/netstandard2.1/PetaPoco.dll" "$out/upstream/"
variants=(before after upstream)
echo 'version,variant,round,clients,ops_s,p50_us,p95_us,p99_us,bytes_op,cpu_us_op' >"$out/$file"
for ((round=1; round<=rounds; round++)); do
    for pg in 17 18; do
        export PETAPOCO_TEST="$PG17_TEST"
        if [[ $pg == 18 ]]; then export PETAPOCO_TEST="$PG18_TEST"; fi
        for i in 0 1 2; do
            variant=${variants[$(((round+i+pg)%3))]}
            DOTNET_TieredCompilation=$tiered dotnet "$out/$variant/Benchmarks.dll" "$mode" "$variant" "$round" | tee -a "$out/$file"
        done
    done
done
if [[ $mode == --lookup ]]; then
    echo 'version,round,statements,ms' >"$out/batch.csv"
    for cs in "$PG17_TEST" "$PG18_TEST"; do
        PETAPOCO_TEST="$cs" dotnet "$out/after/Benchmarks.dll" --batch | tee -a "$out/batch.csv"
    done
fi
echo "Measurements in $out"
