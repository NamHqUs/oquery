# Unit test design: run every database test against the configured DbTypes

Status: **phase 1 implemented and verified** (414/414 pass with Sqlite as the only enabled DbType).
Remaining phases are listed under "Progress".

## Parallelism and Update tests

- Read-only fixtures run in parallel. The assembly uses `ParallelScope.Fixtures`. `BuiltinFunctionExamplesTests`
  and `NorthStarDomainTests` no longer carry `[NonParallelizable]`.
- Tests within one fixture run sequentially, because a fixture shares one `OQueryEngine` and one connection.
  Test-level parallelism would need a connection per test.
- Update fixtures (`UpdateDialectTests`) stay `[NonParallelizable]`. NUnit documents that a non-parallel fixture
  "does not overlap with concurrent parallel-eligible tests", so they cannot race the read-only fixtures.
- Each Update test restores the rows it changes, so one run leaves the shared database as it found it.
- Parallel fixtures can target the same server database. `TestDatabase.OpenTarget` serializes seeding with `SeedLock`,
  so two fixtures never bootstrap the same database at once.
- Verified: 414/414 with SQLite only. `UpdateDialectTests` passes on all nine DbTypes (18 cases). The full run
  against all nine DbTypes is unchanged at 754 failures, all from the known seed and dialect gaps.


- Done: `DbTypeRegistry` reads enabled DbTypes from `ConnectionStrings`; `DbTarget` carries the dialect factory and seed
  provider; `TestBase` is `[TestFixtureSource]`-driven, takes a `DbTarget`, and ignores unreachable DbTypes with a reason.
  The 15 `TestBase` subclasses forward the target. `TestFixture` must not be on subclasses (it adds a no-argument fixture).
- Done: `UpdateDialectTests`, `BuiltinFunctionExamplesTests` and `NorthStarDomainTests` (renamed from
  `NorthStarDomainSqlServerTests`) take their DbTypes from `DbTypeRegistry`. No hard-coded dialect lists remain.
- Verified: with only Sqlite enabled, 414/414 pass.
- Verified against all nine DbTypes (containers running, config enabled in the build output only):
  2515 tests, 754 failures. Breakdown:
  - 548 missing tables. The `unit-test` dataset has no seed for Oracle, Db2, MariaDb, Firebird, Cockroach or SapHana,
    so they fall back to the northstar-demo script. Postgres also reports `dbo.user does not exist`.
  - About 110 dialect or engine errors: Firebird dynamic SQL (93), Oracle `AS` and parenthesis syntax (18),
    a recursive CTE that the dialect rejects, and a Db2 invalid-character error.
  - About 80 result mismatches in NorthStar and matrix tests (rounding scale and tie ordering).
- Todo: write `unit-test.<provider>.sql` seeds for the six providers above; fix the dialect errors; convert ~40 inline
  `:memory:` SQLite tests and ~80 exact-SQL assertions to result checks; remove unused `TestDatabase` getters and
  `DbServerType`; the folder move is done (see "Test layout").
- Known gap: SapHana opens a connection with no seed.


## Decisions

1. **No hard-coded DbType in test code.** Not SQLite, not SQL Server, not any other. Every database test runs once per
   DbType enabled in `ConnectionStrings`.
2. **Seed fallback.** A DbType uses `data-storage/unit-test/scripts/unit-test.<provider>.sql` when it exists. Otherwise
   it uses `data-storage/northstar-demo/scripts/northstar-demo.<provider>.sql`. All nine providers have the
   northstar-demo script.
3. **Exact-SQL assertions use option A.** Assert query results on the active DbType, not SQL text.
4. **Folder move happens in the same change** as the registry and fixture work.

## Goal

- No test hard-codes a database type. Not SQLite, not SQL Server, not any other.
- The set of database types comes only from `ConnectionStrings` in
  [appsettings.json](../src/OQuery.UnitTest/appsettings.json).
  An entry that is present (not commented out) enables that DbType.
- Development: only `Sqlite` is enabled. Before release, the user uncomments the other entries and the same tests run on every DbType.
- A DbType that is configured but unreachable is reported as **ignored with a reason**, not passed silently.
- Adding a new DbType must not require editing test bodies.

## Current state (measured)

| Area | Count | Problem |
| --- | --- | --- |
| `TestBase` subclasses | ~20 fixtures | `TestBase` hard-codes `DbServerType.Sqlite` and `new SqliteDialect()` |
| Inline `new SqliteConnection("Data Source=:memory:")` | ~15 files | Test body owns a SQLite database |
| Tests asserting exact SQL text | `SqlDialectTests` (16), `DateDifferenceQueryTests` (23), `FunctionMetadataTests` (40) | Expected strings are SQLite/SQL Server specific |
| Real-DB fixtures | `UpdateDialectTests`, `BuiltinFunctionExamplesTests`, `NorthStarDomainTests` | Each has its own hard-coded list of 9 dialects |
| Seed scripts | `unit-test.sqlserver.sql`, `unit-test.sqlite.sql`, `unit-test.postgres.sql` only | Other DbTypes have no unit-test seed |

`TestDatabase.GetDbConnection(DbServerType)` and the `GetNorthStar*Connection` methods are also a hard-coded
list of database types, duplicated in four places.

## Proposed design

### 1. One registry, driven by config

A single class, `DbTypeRegistry`, reads `ConnectionStrings` from `appsettings.json` (comments are already
allowed: `MetadataLoader` uses `JsonCommentHandling.Skip`). It maps each key to a `DbTarget`:

```
DbTarget(Name, ConnectionString, CreateDialect, OpenConnection, SeedScripts, UsesSchemas)
```

- The registry is the **only** place that maps a name to a dialect class, a connection type and seed scripts.
- A key with no registry entry fails the test run with a clear message. This prevents silent typos.
- A registry entry without a connection string is simply not enabled.

### 2. Dialect-parameterised fixtures

- `TestBase` loses its hard-coded SQLite. It gets its engine from the `DbTarget` supplied by a
  `[TestFixtureSource]` that yields one fixture per enabled DbType.
  Test bodies keep using `_db` and `_sqlDialect`, so they do not change.
- Real-DB matrix fixtures (`UpdateDialectTests`, `BuiltinFunctionExamplesTests`, `NorthStarDomainTests`) drop their
  own dialect lists and use the same registry.
- Each enabled DbType gets its own connection, opened once per fixture, and its own seed. The seed is the
  `unit-test` and `northstar-demo` scripts for that provider.

### 3. Pure tests stay dialect-free

Tests that do not touch a database (parsers, metadata validation, `MetadataAuthorizer`) keep running once with no
DbType. They are not expanded per DbType.

### 4. Expected SQL text is looked up per DbType

Exact-SQL assertions cannot be one string for every DbType. Two options:

- **A (recommended):** assert the *result* of running the SQL on the active DbType (for example, the date difference
  value), not the SQL text. Keep a small number of exact-SQL tests that assert text for each DbType through a
  `DbTarget`-keyed table in the test file.
- **B:** keep exact text, with a `Dictionary<DbTypeName, string>` of expected SQL for each DbType.
  Adding a DbType then means adding expected strings. This is more work and more fragile.

### 5. Inline `:memory:` connections are removed

The ~15 inline `new SqliteConnection("Data Source=:memory:")` blocks use the fixture's `DbTarget` connection
instead. Tests that deliberately build an in-memory SQLite database (for example a parser fixture) are the only
exception, and they are marked as in-memory tests.

## Gaps to resolve before implementation

1. **Missing seed scripts.** Only SQL Server, SQLite and Postgres have a `unit-test` script. Oracle, Db2, MySQL/MariaDB,
   Firebird, Cockroach and SAP HANA need `unit-test.<provider>.sql` scripts, or their fixtures are ignored with reason
   "no unit-test seed".
2. **Ignored vs failed.** A reachable server with a failing test must fail. An unreachable server must be
   ignored with a reason. Both states must be visible in the test output.
3. **Test run time.** Each enabled DbType runs the full suite. With all 9 types, expect roughly 9x the
   run time of today's SQLite-only run. Fixtures should share one connection per DbType.

## Test layout (after the change)

```
OQuery.UnitTest/
  Setup/
    DbTypeRegistry.cs        // config -> DbTarget, the only place with dialect names
    DbTarget.cs
    MetadataLoader.cs        // unchanged
    TestDatabase.cs          // connection and seed helpers per provider
  Tests/
    Metadata/                // metadata rules; no DbType
    Query/
      Parser/                // OQuery text -> definitions; no DbType
      Syntax/                // generated SQL text and SqlDialect output, compared in memory
      Execution/             // runs queries against each enabled DbType
    Update/
      Parser/                // (no tests yet)
      Syntax/                // (no tests yet)
  Tests/
    Metadata/                // metadata rules; no DbType
    Query/
      Parser/                // OQuery text -> definitions; no DbType
      Syntax/                // generated SQL text and SqlDialect output, compared in memory
      Execution/             // runs queries against each enabled DbType
    Update/
      Parser/                // (no tests yet)
      Syntax/                // (no tests yet)
      Execution/             // runs Update against each enabled DbType
  QueryTestBase.cs           // : TestBase; fixtures share one engine and seed per DbType
  UpdateTestBase.cs          // : TestBase; own Sellers/Departments/Members metadata; reseeds before every test
```

Namespaces match the folders (`OQuery.UnitTest.Tests.Query.Syntax`, and so on).

Classification is by what a test does: Syntax compares text or in-memory results, and Execution runs SQL on a
DbType. Some Syntax tests still execute on SQLite today. Those are candidates to become in-memory checks.

The rename `NorthStarDomainSqlServerTests` -> `NorthStarDomainTests` is done.

## Open questions (answered)

1. Missing unit-test seed: fall back to the northstar-demo seed. Answered.
2. Exact-SQL tests: result-based (option A). Answered.
3. Folder move: same change. Answered.
