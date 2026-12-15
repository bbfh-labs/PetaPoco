#!/usr/bin/env bash
# Verify the checked-out tag against the version MSBuild put into the package.
set -euo pipefail
version=${1:?Expected a package version}
case "${GITHUB_REF_NAME:?Expected a release tag}" in
  bbfh-rc-v*)
    [[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+-rc\.[1-9][0-9]*$ ]]
    [[ $GITHUB_REF_NAME == "bbfh-rc-v$version" ]]
    git merge-base --is-ancestor HEAD refs/remotes/origin/develop
    ;;
  bbfh-v*)
    [[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
    [[ $GITHUB_REF_NAME == "bbfh-v$version" ]]
    git merge-base --is-ancestor HEAD refs/remotes/origin/main
    ;;
  *) exit 1 ;;
esac
