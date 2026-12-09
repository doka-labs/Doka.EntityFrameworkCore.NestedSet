# Database images

## Images

`compose.yml` pins every image by tag and by the digest of its
multi-platform index; no other file holds a pin. The SQL Server images exist
for x64 only.

| Service | Image | Used by |
| --- | --- | --- |
| `mysql84` | `mysql:8.4.13` | MySQL adapter tests and benchmarks |
| `mysql97` | `mysql:9.7.4` | MySQL adapter tests and benchmarks |
| `mariadb1011` | `mariadb:10.11.20` | MySQL adapter tests and benchmarks |
| `mariadb114` | `mariadb:11.4.14` | MySQL adapter tests and benchmarks |
| `mariadb118` | `mariadb:11.8.10` | MySQL adapter tests and benchmarks |
| `mariadb123` | `mariadb:12.3.4` | MySQL adapter tests and benchmarks; the default MySQL target |
| `postgres15` | `postgres:15.20-alpine3.25` | PostgreSQL adapter tests |
| `postgres16` | `postgres:16.16-alpine3.25` | PostgreSQL adapter tests |
| `postgres17` | `postgres:17.12-alpine3.25` | PostgreSQL adapter tests and benchmarks |
| `postgres18` | `postgres:18.7-alpine3.25` | PostgreSQL adapter tests |
| `postgres19` | `postgres:19.0-alpine3.25` | PostgreSQL adapter tests |
| `sqlserver2019` | `mcr.microsoft.com/mssql/server:2019-CU32-GDR14-ubuntu-20.04` | SQL Server adapter tests |
| `sqlserver2022` | `mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04` | SQL Server adapter tests and benchmarks |
| `sqlserver2025` | `mcr.microsoft.com/mssql/server:2025-CU11-GDR1-ubuntu-24.04` | SQL Server adapter tests |

MySQL and MariaDB run with `utf8mb4` and `utf8mb4_unicode_ci`, so Unicode
identities and payload pass through unchanged.

## How tests use the images

Every test and benchmark application embeds `compose.yml` as a
resource and reads the `image:` line of a service. The tests start that image
themselves with Testcontainers on a free port and remove the container when
the run ends; they do not use the Compose services below, and no server
outlives a run. `eng/testing/test-provider.sh` selects the service by its
name.

## Update an image

Change the tag and the digest of the service in the same commit as the test
changes the new version needs. The current index digest of a tag:

```sh
docker buildx imagetools inspect mariadb:12.3.4 --format '{{json .Manifest.Digest}}'
```

Expected: the digest of the multi-platform index in quotes, `"sha256:..."`;
without the quotes it is the value after `@` in the `image:` line.

## Run a database locally

Start a service and wait until it is healthy:

```sh
docker compose -f docker/compose.yml up -d --wait mariadb123
```

Expected: `Container doka-nestedset-mariadb123-1 Healthy`. The services are
for running the samples against an existing server and for checking a result
by hand. A bare `docker compose up` starts every server.

## Connect from an IDE

| Service | Host and port | Database | User | Password |
| --- | --- | --- | --- | --- |
| `mysql84` | `127.0.0.1:37084` | `nestedset` | `nestedset` | `nestedset-local` |
| `mysql97` | `127.0.0.1:37097` | `nestedset` | `nestedset` | `nestedset-local` |
| `mariadb1011` | `127.0.0.1:37110` | `nestedset` | `nestedset` | `nestedset-local` |
| `mariadb114` | `127.0.0.1:37114` | `nestedset` | `nestedset` | `nestedset-local` |
| `mariadb118` | `127.0.0.1:37118` | `nestedset` | `nestedset` | `nestedset-local` |
| `mariadb123` | `127.0.0.1:37123` | `nestedset` | `nestedset` | `nestedset-local` |
| `postgres15` | `127.0.0.1:57415` | `nestedset` | `nestedset` | `nestedset-local` |
| `postgres16` | `127.0.0.1:57416` | `nestedset` | `nestedset` | `nestedset-local` |
| `postgres17` | `127.0.0.1:57417` | `nestedset` | `nestedset` | `nestedset-local` |
| `postgres18` | `127.0.0.1:57418` | `nestedset` | `nestedset` | `nestedset-local` |
| `postgres19` | `127.0.0.1:57419` | `nestedset` | `nestedset` | `nestedset-local` |
| `sqlserver2019` | `127.0.0.1:52419` | `master` | `sa` | `NestedSet-local-1` |
| `sqlserver2022` | `127.0.0.1:52422` | `master` | `sa` | `NestedSet-local-1` |
| `sqlserver2025` | `127.0.0.1:52425` | `master` | `sa` | `NestedSet-local-1` |

The MySQL and MariaDB servers also accept the user `root` with the password
`nestedset-local-root`. These are local defaults for development; the
variables `NESTEDSET_DEV_DATABASE`, `NESTEDSET_DEV_USER`,
`NESTEDSET_DEV_PASSWORD`, `NESTEDSET_DEV_ROOT_PASSWORD` and
`NESTEDSET_DEV_SQLSERVER_PASSWORD` override them, and one variable per
service, for example `NESTEDSET_DEV_MARIADB123_PORT`, overrides its port.

## Stop and clean up

```sh
docker compose -f docker/compose.yml down
```

Expected: Compose reports every running container of the project as
removed. The command stops the servers and keeps their data. This command deletes the data as
well:

```sh
docker compose -f docker/compose.yml down --volumes
```

Expected: Compose reports the containers and then the named volumes of the
project as removed.
