#!/usr/bin/env bash
set -euo pipefail
verify="$(cd "$(dirname "$0")" && pwd)/verify-release.sh"
fixture=$(mktemp -d)
trap 'rm -rf "$fixture"' EXIT
cd "$fixture"
git init -q
commit() {
  git -c user.name=fixture -c user.email=test@example.invalid commit --allow-empty -qm "$1"
}
expect() {
  local actual=fail
  if GITHUB_REF_NAME="$2" bash "$verify" "$3"; then actual=pass; fi
  [[ $actual == "$1" ]] || { echo "Unexpected $actual for $2 at $3" >&2; exit 1; }
}
commit main
git update-ref refs/remotes/origin/main HEAD
expect pass bbfh-v1.0.0 1.0.0
expect fail bbfh-v1.0.1 1.0.0
expect fail bbfh-v1.0.0-rc.2 1.0.0-rc.2
commit develop
git update-ref refs/remotes/origin/develop HEAD
expect pass bbfh-rc-v1.0.0-rc.2 1.0.0-rc.2
expect fail bbfh-rc-v1.0.0-rc.1 1.0.0-rc.2
expect fail bbfh-rc-v1.0.0 1.0.0
expect fail bbfh-v1.0.0 1.0.0
commit unreviewed
expect fail bbfh-rc-v1.0.0-rc.2 1.0.0-rc.2
expect fail bbfh-v1.0.0 1.0.0
