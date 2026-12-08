#!/usr/bin/env bash

# Runs the test projects that need no database server of their own: the core
# tests, the EF Core unit tests, the benchmark tests, the sample tests (each
# sample also runs once on the MariaDB container it starts through Docker), the
# SQLite adapter tests and the package consumer tests. Without an argument it
# runs all of them; with the arguments core, unit, benchmarks, samples, sqlite
# or package-consumer it runs the named ones.

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

project_path() {
    local name="$1"

    echo "${repo_root}/tests/${name}/${name}.csproj"
}

core_project="$(project_path Doka.NestedSet.Tests)"
unit_project="$(project_path Doka.EntityFrameworkCore.NestedSet.Unit.Tests)"
benchmarks_project="$(project_path Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests)"
samples_project="$(project_path Doka.EntityFrameworkCore.NestedSet.Samples.Tests)"
sqlite_project="$(project_path Doka.EntityFrameworkCore.NestedSet.Sqlite.Tests)"
consumer_project="$(project_path Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests)"

# WHY: Tolerating an unreachable feed suits an offline developer loop, where a warm package cache can still
# satisfy the graph. On a runner it would let a feed outage produce a silently different resolution.
restore_options=(--tl:off)
if [[ "${CI:-false}" != "true" ]]; then
    restore_options+=(--ignore-failed-sources)
fi

results_directory="${NESTEDSET_TEST_RESULTS_DIR:-${repo_root}/artifacts/coverage}"
mkdir -p "${results_directory}"

build_project() {
    local project="$1"

    dotnet restore "${project}" "${restore_options[@]}"
    dotnet build "${project}" --configuration Release --no-restore --tl:off
}

# Runs a built test project with coverage. Arguments after the TRX name are passed to the test application.
test_with_coverage() {
    local project="$1"
    local name="$2"
    local prefix
    shift 2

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
        "$@"
}

# Runs a built test project without coverage. Arguments after the TRX name are passed to the test application.
test_without_coverage() {
    local project="$1"
    local name="$2"
    shift 2

    dotnet test --project "${project}" --configuration Release --no-build --no-restore \
        --no-progress --no-ansi \
        --results-directory "${results_directory}" \
        --report-xunit-trx \
        --report-xunit-trx-filename "${name}.trx" \
        "$@"
}

run_project() {
    local project="$1"
    local name="$2"

    build_project "${project}"
    test_with_coverage "${project}" "${name}"
}

run_unit() {
    build_project "${unit_project}"
    # WHY: The CollectorSensitive tests check garbage-collector lifetimes, including of collectible modules, and
    # must observe the runtime without coverage instrumentation; all other tests run with coverage. The two
    # trait filters are complementary, so every test runs exactly once.
    test_with_coverage "${unit_project}" unit --filter-not-trait "Category=CollectorSensitive"
    test_without_coverage "${unit_project}" unit-collector-sensitive --filter-trait "Category=CollectorSensitive"
}

run_package_consumer() {
    # WHY: The package consumer tests start builds of packed packages in other processes and load no product
    # assembly themselves, so a coverage report of their own process would be empty.
    build_project "${consumer_project}"
    test_without_coverage "${consumer_project}" package-consumer
}

if [[ "$#" -eq 0 ]]; then
    set -- core unit benchmarks samples sqlite package-consumer
fi

for suite in "$@"; do
    case "${suite}" in
        core)
            run_project "${core_project}" core
            ;;
        unit)
            run_unit
            ;;
        benchmarks)
            run_project "${benchmarks_project}" benchmarks
            ;;
        samples)
            run_project "${samples_project}" samples
            ;;
        sqlite)
            run_project "${sqlite_project}" sqlite
            ;;
        package-consumer)
            run_package_consumer
            ;;
        *)
            echo "Unknown suite '${suite}'. Use core, unit, benchmarks, samples, sqlite or package-consumer." >&2
            exit 2
            ;;
    esac
done
