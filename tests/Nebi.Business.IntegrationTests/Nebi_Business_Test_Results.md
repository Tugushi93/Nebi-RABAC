# Nebi — business test execution results

Recorded on **2026-12-24**, .NET SDK 10.0.400, Reqnroll.xUnit 3.3.4, xunit 2.9.3,
Microsoft.NET.Test.Sdk 17.14.1.

```bash
dotnet restore
dotnet build
dotnet test tests/Nebi.Business.IntegrationTests
dotnet test Nebi.sln
```

## Headline

| Measure | Value |
| --- | --- |
| Feature files | **33** |
| Gherkin scenario blocks | **316** (285 `Scenario:` + 31 `Scenario Outline:`) |
| Executed test cases | **446** |
| Passed | **446** |
| Failed | **0** |
| Skipped | **0** |
| Pending or undefined bindings | **0** (`missingOrPendingStepsOutcome: Error`) |
| Build warnings | **0** |
| Duration | 4 m 26 s – 4 m 28 s |

The suite grew from 360 cases to **446** (+86) in this round, and from 128 at the start of the
programme. No existing scenario was deleted; four had their expectations updated because a
production rule changed, each with a comment recording why.

## Runs

The brief requires at least three runs including one clean rebuild.

| # | What | Result | Duration |
| --- | --- | --- | --- |
| 1 | Business suite after the three production corrections and the new features | 446 passed / 0 failed | 4 m 26 s |
| 2 | Business suite after `dotnet clean` and a full rebuild | 446 passed / 0 failed | 4 m 27 s |
| 3 | Business suite again, no rebuild | 446 passed / 0 failed | 4 m 28 s |
| 4 | Whole solution (`dotnet test Nebi.sln`) | all four projects pass | — |

Identical counts and no failures in every run, which is the repeatability evidence.

### The rest of the solution

| Project | Result |
| --- | --- |
| `Nebi.AccessManagement.UnitTests` | 67 passed / 0 failed |
| `Nebi.Authorization.UnitTests` | 48 passed / 0 failed |
| `Nebi.Api.IntegrationTests` | 70 passed / 0 failed |
| `Nebi.Business.IntegrationTests` | 446 passed / 0 failed |
| **Total** | **631 passed / 0 failed** |

The three existing suites were run against the production corrections **before** any new scenario
was written, so the changes are known not to have moved behaviour they depend on.

## Per feature

| Feature file | Blocks | Cases |
| --- | --- | --- |
| `A.PlatformAdministration` | 12 | 15 |
| `B.OrganizationAdministration` | 10 | 11 |
| `C.OrganizationProducts` | 8 | 8 |
| `D.DefaultRoles` | 10 | 10 |
| `E.CustomRoles` | 12 | 12 |
| `F.StandardRbacLifecycle` | 4 | 4 |
| `G.ScopedRbacLifecycle` | 7 | 21 |
| `H.SameAssignmentInvariant` | 5 | 5 |
| `I.OrganizationAndProductIsolation` | 11 | 13 |
| `J.SecurityAndDecisionContract` | 15 | 29 |
| `K.PermissionInheritance` | 12 | 12 |
| `L.RevocationAndRestoration` | 7 | 7 |
| `M.SharedRoles` | 7 | 7 |
| `N.ScopeKindMatrix` | 12 | 36 |
| `O.MultipleScopeRows` | 12 | 12 |
| `P.ScopeModification` | 8 | 10 |
| `Q.ScopedWorkflows` | 4 | 7 |
| `R.SameAssignmentInvariantMatrix` | 5 | 5 |
| `S.HrHierarchy` | 9 | 9 |
| `T.OrganizationIsolationBothWays` | 11 | 15 |
| `U.ProductIsolation` | 11 | 13 |
| `V.RoleLifecycle` | 10 | 10 |
| `W.AdministrativePermissions` | 10 | 10 |
| `X.StatesAndTransitions` | 10 | 10 |
| `Y.Idempotency` | 15 | 15 |
| `Z.AuditTrail` | 11 | 11 |
| `AA.DecisionMatrix` | 7 | 43 |
| **`AB.ScopeValueValidation`** *(new)* | 12 | 33 |
| **`AC.GroupNameUniqueness`** *(new)* | 14 | 20 |
| **`AD.ScopeRemovalIdempotency`** *(new)* | 11 | 11 |
| **`AE.UserStateTransitions`** *(new)* | 7 | 7 |
| **`AF.AdministratorStateTransitions`** *(new)* | 8 | 8 |
| **`AG.OrganizationLifecycleAudit`** *(new)* | 7 | 7 |
| **Total** | **316** | **446** |

## What this round added

| Area | Scenarios | What they prove |
| --- | --- | --- |
| Scope value validation (DEFECT-01) | `AB`, 33 cases | All six kinds against valid, missing, empty, whitespace and forbidden values; whole-request rejection; previous reach preserved |
| Group name uniqueness (OPEN-01) | `AC`, 20 cases | Uniqueness per organization and product; case and whitespace; rename rules; name release on delete; refused operations change nothing |
| Idempotent scope removal (OPEN-02) | `AD`, 11 cases | 204 on every repeat; 404 and 403 still refused; state identical to `PUT []`; no duplicate audit record |
| User state transitions (BR-STATE-15) | `AE`, 7 cases | Standard and scoped access survive off/on; revocations made while off are not restored; others unaffected |
| Administrator state transitions (BR-STATE-16) | `AF`, 8 cases | Disabled organization and platform administrators hold nothing; appointment survives; revoked authority is not restored |
| Organization lifecycle audit (BR-AUDIT-13) | `AG`, 7 cases | Creation, rename, deactivation and reactivation, each matched on one record with actor, organization, entity and both values |

## How the state transitions are made, without production changes

`AE` and `AF` need a user's account status to change mid-scenario. Account status is owned by the
identity system — there is no endpoint for it, and adding one so a test could reach it would be
production surface built for the test.

Instead the fixture (`ScenarioState.RestartWithAsync`) reads the live configuration through
`IAccessConfigurationReader` — the module's own **public** read contract, the same one the
authorization engine uses — changes the single user row in the tables, and starts the application
again on them through the existing `NebiApiHost.Create(..., initialConfiguration)` parameter.

* Everything the scenario built survives, because it is in those tables: groups, roles,
  assignments, scope rows, memberships and the audit trail.
* Nothing is mocked. The new application is the same real host with the same real engine, and
  every decision still goes over HTTP.
* Tokens issued before the transition stay valid, because the signing key, issuer and audience
  are fixed — which is what makes "the same credential, a different answer" demonstrable.

## Independence, isolation and ordering

| Property | How it was verified |
| --- | --- |
| Independent execution | Individual scenarios and features run alone with `--filter` give the same results as in the full suite |
| Repeatability | Three full runs, identical |
| Clean rebuild | Run 2 followed `dotnet clean`; generated code-behind is regenerated into `obj` |
| Isolated state | One complete `NebiApiHost` per scenario with its own seeded in-memory store; identifiers carry a per-scenario nonce and a per-call sequence |
| No order dependency | Scenarios share nothing: no static mutable state, no cross-scenario fixture, no cleanup step |
| Sequential | `AssemblyInfo.cs` — `DisableTestParallelization = true`, `MaxParallelThreads = 1` |
| No skipped scenarios | 0 skipped in every run |
| No undefined bindings | `missingOrPendingStepsOutcome: Error` |
| Unique scenario titles | Enforced by `Requirements/Build-CoverageReport.ps1`, so every TRX result maps to exactly one scenario |

## Coverage totals are generated, not typed

`Requirements/Build-CoverageReport.ps1` reads `Requirements/business-requirements.psv`, the
feature files and the TRX, and fails with a non-zero exit code unless:

* every requirement identifier is unique;
* every status is one of the six agreed values;
* every scenario a requirement cites exists in a feature file;
* every cited scenario was executed in the recorded run;
* every requirement marked as passing cites only scenarios whose cases all passed;
* no two scenarios share a title.

Its output for this run:

```
Requirements              : 246
  FullyCoveredAndPassed     : 246
  CoveredButFailed          : 0
  PartiallyCovered          : 0
  NotCovered                : 0
  Blocked                   : 0
  BusinessDecisionRequired  : 0
Scenarios declared        : 316
Scenario titles executed  : 316
Executed cases            : 446 (passed 446, failed 0)

Business requirement coverage : 100.0 %  (246 of 246)
Business requirement pass rate: 100.0 %  (246 of 246)
Test execution pass rate      : 100.0 %  (446 of 446)

Validation passed: ids unique, statuses known, every cited scenario exists, ran and agrees with its status.
```

## Reports

Written on every run by loggers configured in the `.csproj`:

```
tests/Nebi.Business.IntegrationTests/TestResults/Nebi.Business.IntegrationTests.trx
tests/Nebi.Business.IntegrationTests/TestResults/Nebi.Business.IntegrationTests.html
```
