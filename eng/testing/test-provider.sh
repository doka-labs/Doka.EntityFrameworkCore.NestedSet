#!/usr/bin/env bash

# Builds and runs the tests of one database adapter against one pinned server
# of docker/compose.yml. The tests start that server themselves with
# Testcontainers. The optional lane selects all tests (the default), only the
# functional tests, or only the capacity and scale scenarios of the "Lane"
# trait "Scale".

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
if [[ "$#" -lt 2 || "$#" -gt 3 ]]; then
    echo "Usage: $0 <target> <results-directory> [all|functional|scale]" >&2
    exit 2
fi

target="$1"
results_directory="$2"
lane="${3:-all}"

# WHY: The capacity and scale scenarios carry the trait Lane=Scale. The two filters are complementary, so a
# functional run and a scale run of one target execute every test of the project exactly once.
case "${lane}" in
    all)
        filter=()
        name="${target}"
        ;;
    functional)
        filter=(--filter-not-trait "Lane=Scale")
        name="${target}-functional"
        ;;
    scale)
        filter=(--filter-trait "Lane=Scale")
        name="${target}-scale"
        ;;
    *)
        echo "Unknown lane '${lane}'. Use all, functional or scale." >&2
        exit 2
        ;;
esac

# WHY: docker/compose.yml is the one place that pins the images. Read the image of the service as data; the
# service line is followed by its image line.
image="$(awk -v service="  ${target}:" '$0 == service { found = 1; next } found && $1 == "image:" { print $2; exit }' \
    "${repo_root}/docker/compose.yml")"
if [[ -z "${image}" ]]; then
    echo "docker/compose.yml pins no image for the target '${target}'." >&2
    exit 2
fi

tag="${image%@*}"
version="${tag##*:}"
case "${target}" in
    mysql*)
        provider=MySql
        export NESTEDSET_MYSQL_ENGINE=mysql
        export NESTEDSET_MYSQL_VERSION="${version}"
        export NESTEDSET_MYSQL_IMAGE="${image}"
        ;;
    mariadb*)
        provider=MySql
        export NESTEDSET_MYSQL_ENGINE=mariadb
        export NESTEDSET_MYSQL_VERSION="${version}"
        export NESTEDSET_MYSQL_IMAGE="${image}"
        ;;
    postgres*)
        provider=PostgreSql
        export NESTEDSET_POSTGRES_VERSION="${version}"
        export NESTEDSET_POSTGRES_IMAGE="${image}"
        ;;
    sqlserver*)
        provider=SqlServer
        export NESTEDSET_SQLSERVER_IMAGE="${image}"
        ;;
    *)
        echo "Unsupported target '${target}'." >&2
        exit 2
        ;;
esac

if [[ "${results_directory}" != /* ]]; then
    results_directory="${repo_root}/${results_directory}"
fi

mkdir -p "${results_directory}"
project_name="Doka.EntityFrameworkCore.NestedSet.${provider}.Tests"
project="${repo_root}/tests/${project_name}/${project_name}.csproj"

# WHY: Tolerating an unreachable feed suits an offline developer loop, where a warm package cache can still
# satisfy the graph. On a runner it would let a feed outage produce a silently different resolution.
restore_options=(--tl:off)
if [[ "${CI:-false}" != "true" ]]; then
    restore_options+=(--ignore-failed-sources)
fi

dotnet restore "${project}" "${restore_options[@]}"
dotnet build "${project}" --configuration Release --no-restore --tl:off

# WHY: Reserve a new prefix in this directory; a stale report cannot satisfy this invocation.
prefix="$(mktemp "${results_directory}/${name}-XXXXXXXX")"
# WHY: With --no-build the test application receives every option dotnet test does not know, and it
# rejects the MSBuild switch --tl:off. Its own options keep the log free of progress output.
dotnet test --project "${project}" --configuration Release --no-build --no-restore \
    --no-progress --no-ansi \
    --coverlet \
    --coverlet-output-format cobertura \
    --coverlet-file-prefix "${prefix##*/}" \
    --results-directory "${results_directory}" \
    --report-xunit-trx \
    --report-xunit-trx-filename "${name}.trx" \
    ${filter[@]+"${filter[@]}"}
