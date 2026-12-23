# Nebi business scenario tests

Business workflows, written in Gherkin and executed against a real Nebi.Api.

These are not unit tests of handlers. Each scenario starts the whole application — the real
composition root, the real Access Management module, the real authorization engine, the real
in-memory store with its seed, and the real JWT bearer handler — and then talks to it over HTTP
exactly as an administrator or a product gateway would. Nothing is mocked, no internal handler is
called directly, and no decision is computed inside the test.

```
Features/           the business scenarios, in Gherkin
StepDefinitions/    the bindings every feature shares
Fixtures/           the application host and the per-scenario state
Clients/            typed HTTP clients for identity, administration and decisions
Hooks/              start one application per scenario, stop it afterwards
TestConfiguration/  the configuration root the scenario hosts run against
reqnroll.json       Reqnroll configuration
```

**33 feature files, 316 scenarios, 446 executed cases, all passing.**

| | Feature | What it covers |
| --- | --- | --- |
| A | Platform administration | the tier above the organization |
| B | Organization administration | the boundaries of an organization administrator |
| C | Organization products | activation, deactivation, restoration |
| D | Default roles | provisioning from templates, per-organization copies |
| E | Custom roles | building a role from a product catalog |
| F | Standard RBAC lifecycle | the 16-step grant-and-revoke workflow |
| G | HR scoped RBAC lifecycle | the 13-step scoped workflow, and the six scope kinds |
| H | Same-assignment invariant | permission and reach must come from one assignment |
| I | Organization and product isolation | the seeded isolation cases |
| J | Security and the decision contract | tokens, refusals, and what a 200 does not mean |
| K | Permission inheritance | every shape of the User → Group → Role → Permission chain |
| L | Revocation and restoration | breaking and restoring each link |
| M | A role shared by two groups | what a shared role shares, and what it does not |
| N | The scope kind matrix | each kind against inside, outside, foreign, missing, unknown and wrong-dimension targets |
| O | Several scope rows on one assignment | union within a dimension, independence across dimensions |
| P | Changing the reach of an assignment | replacement semantics, in both directions |
| Q | Scoped workflows | the permission/unit matrices across several assignments |
| R | The same-assignment invariant, assignment by assignment | four assignments, one allow |
| S | HR organizational structure | units, subtrees, standing groups, Self |
| T | Organization isolation, in both directions | org-a → org-b and org-b → org-a |
| U | Product isolation | keys, names, activation and restoration across products |
| V | The role lifecycle | create, customise, rename, delete, and reject cleanly |
| W | The administrative permission keys | each of the seven `access.*` keys on its own |
| X | Organization, user and membership states | the three switches above every grant |
| Y | Repeating an administrative operation | what a second identical call does |
| Z | The administrative audit trail | one record matching on every property at once |
| AA | The authorization decision matrix | every condition, its reason code, and precedence |
| AB | Strict scope value validation | which kinds need a value, which refuse one, and what a rejected request leaves behind |
| AC | Group name uniqueness | one display name per organization and product |
| AD | Idempotent scope removal | removing a reach that is already gone |
| AE | User state transitions | an account switched off and on again |
| AF | Administrator state transitions | the same, for both administrative tiers |
| AG | Organization lifecycle audit | creation, rename, deactivation and reactivation |

## Installation

Nothing to install beyond the repository prerequisites.

* **.NET SDK 10.0.400** or later.
* Packages come from the repository's central package management
  (`Directory.Packages.props`): **Reqnroll.xUnit 3.3.4** (which brings `Reqnroll` and
  `Reqnroll.Tools.MsBuild.Generation` of the same version), **xunit 2.9.3**,
  **xunit.runner.visualstudio 3.1.4** and **Microsoft.NET.Test.Sdk 17.14.1**.

```bash
dotnet restore
dotnet build
```

The `.feature` files are turned into test classes by the Reqnroll MSBuild generator during the
build, so a feature you add is discoverable as soon as the project compiles. There is no code
generation step to run by hand and no `dotnet tool` to install. The generated code goes to `obj`,
not next to the feature files, so renaming or deleting a feature cannot leave a stale test class
behind.

One deliberate difference from the rest of the repository: this project sets
`<InvariantGlobalization>false</InvariantGlobalization>`. Reqnroll resolves its binding culture by
name before any test runs, which globalization-invariant mode cannot do. The production host and
every other project keep the repository-wide setting.

## Rider

Rider has first-class Reqnroll support through its Gherkin plugin.

* **Open the solution.** `Nebi.Business.IntegrationTests` is already part of `Nebi.sln`.
* **Build once** before using the feature files. The generated test classes appear after a build,
  and Rider's Unit Tests window lists one test per scenario, named with the scenario's own
  sentence.
* **Run or debug a scenario** from the green gutter icon next to `Scenario:` in the `.feature`
  file, or from the Unit Tests window. Breakpoints in step definitions work normally; so do
  breakpoints in production code, because the application under test is running in the same
  process.
* **Navigate from a step to its binding** with Ctrl+click (⌘+click) on the step text. An unbound
  step shows up unresolved, which is the quickest way to notice a typo before running anything.
* **Settings → Build → Gherkin** lets Rider know the step definitions live in this project if
  navigation ever stops resolving.

## Running all scenarios

```bash
dotnet test tests/Nebi.Business.IntegrationTests/Nebi.Business.IntegrationTests.csproj
```

The suite takes four to five minutes, almost all of it spent starting 446 applications — one per
scenario. Scenarios run one at a time; see *Test data isolation* below.

Expect **446 passed, 0 failed**.

To run the whole repository's tests, including the existing unit and API integration suites:

```bash
dotnet test
```

## Running one feature or one scenario

`dotnet test` filters on the generated class and method names. A feature becomes a class named
after its title, and a scenario becomes a method named after its sentence, so filtering on a
fragment of either works:

```bash
# one feature
dotnet test --filter "FullyQualifiedName~StandardRBACLifecycleFeature"

# one scenario
dotnet test --filter "FullyQualifiedName~GrantingAndRevokingCRMAccessEndToEnd"

# everything about scope
dotnet test --filter "FullyQualifiedName~Scope"
```

The feature class names, as generated:

| Feature file | Test class |
| --- | --- |
| `A.PlatformAdministration.feature` | `PlatformAdministrationFeature` |
| `B.OrganizationAdministration.feature` | `OrganizationAdministrationFeature` |
| `C.OrganizationProducts.feature` | `OrganizationProductsFeature` |
| `D.DefaultRoles.feature` | `DefaultRolesFeature` |
| `E.CustomRoles.feature` | `CustomRolesFeature` |
| `F.StandardRbacLifecycle.feature` | `StandardRBACLifecycleFeature` |
| `G.ScopedRbacLifecycle.feature` | `HRScopedRBACLifecycleFeature` |
| `H.SameAssignmentInvariant.feature` | `TheSame_AssignmentInvariantFeature` |
| `I.OrganizationAndProductIsolation.feature` | `OrganizationAndProductIsolationFeature` |
| `J.SecurityAndDecisionContract.feature` | `SecurityAndTheDecisionContractFeature` |
| `K.PermissionInheritance.feature` | `PermissionInheritanceFeature` |
| `L.RevocationAndRestoration.feature` | `RevocationAndRestorationFeature` |
| `M.SharedRoles.feature` | `ARoleSharedByTwoGroupsFeature` |
| `N.ScopeKindMatrix.feature` | `TheScopeKindMatrixFeature` |
| `O.MultipleScopeRows.feature` | `SeveralScopeRowsOnOneAssignmentFeature` |
| `P.ScopeModification.feature` | `ChangingTheReachOfAnAssignmentFeature` |
| `Q.ScopedWorkflows.feature` | `ScopedWorkflowsAcrossSeveralAssignmentsFeature` |
| `R.SameAssignmentInvariantMatrix.feature` | `TheSame_AssignmentInvariantAssignmentByAssignmentFeature` |
| `S.HrHierarchy.feature` | `HROrganizationalStructureFeature` |
| `T.OrganizationIsolationBothWays.feature` | `OrganizationIsolationInBothDirectionsFeature` |
| `U.ProductIsolation.feature` | `ProductIsolationFeature` |
| `V.RoleLifecycle.feature` | `TheRoleLifecycleFeature` |
| `W.AdministrativePermissions.feature` | `TheAdministrativePermissionKeysFeature` |
| `X.StatesAndTransitions.feature` | `OrganizationUserAndMembershipStatesFeature` |
| `Y.Idempotency.feature` | `RepeatingAnAdministrativeOperationFeature` |
| `Z.AuditTrail.feature` | `TheAdministrativeAuditTrailFeature` |
| `AA.DecisionMatrix.feature` | `TheAuthorizationDecisionMatrixFeature` |

In Rider, use the gutter icon on the scenario instead.

## Keeping the coverage documents honest

The requirement catalogue is a data file, and no total is ever written by hand:

```powershell
.RequirementsBuild-CoverageReport.ps1
```

It reads `Requirements/business-requirements.psv`, the feature files and the latest TRX, then
regenerates `Nebi_Requirements_Traceability.md` and prints the totals. It exits non-zero unless
every requirement id is unique, every cited scenario exists, every cited scenario ran, every
requirement marked as passing really passed, and no two scenarios share a title.

Run it after changing a feature file or the catalogue; a stale claim fails the script rather than
surviving into a report.

## Adding a scenario

1. **Write it in business language first.** A scenario describes what the business requires, not
   which endpoint is called. "Then access is denied / And the reason is `no_scope_row`" is the
   requirement; `PUT /api/access-management/scopes/{grantId}` is an implementation detail that
   belongs in a step definition.

2. **Reuse the existing vocabulary.** Most scenarios need no new C#. The bindings already cover
   signing in, organizations, products, groups, roles, permissions, assignments, scope, decisions
   and the usual assertions. Grep `StepDefinitions/` for a phrase before writing one.

3. **Write the expected outcome by hand.** It must come from the agreed business rules. Never
   derive it by asking the engine what it currently answers — a test that computes its own
   expectation cannot fail when the engine is wrong, which defeats the purpose of having it.

4. **Use a `Scenario Outline`** when the same rule holds for several users, organizations,
   permissions or scope kinds, and put the allowed and the denied case side by side in the
   `Examples` table. `G.ScopedRbacLifecycle.feature` does this for all six scope kinds.

5. **Name what you create, with an explicit label.** Anything created can be given a label:

   ```gherkin
   Given a custom role "Editor" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$editor"
   And a group "Desk" exists in "hr" of "org-a" as "$desk"
   And role "$editor" is assigned to group "$desk" in "hr" of "org-a" as "$editGrant"
   And the scope of assignment "$editGrant" is "DirectoryGroup" "dg-a-it" in "org-a"
   ```

   `the role`, `the group` and `the assignment` still mean "the most recent one" and are fine in a
   scenario that creates exactly one of each — but prefer `$labels` as soon as there are two,
   because a later edit that reorders the steps silently changes what "the assignment" means.

   A label that was never created is an **error**, not a literal: `Resolve` throws for anything
   beginning with `$` or `the ` that it does not know. A seed identifier such as
   `role-a-crm-operator` passes straight through.

6. **Several scope rows go in a table**, and the stored result can be checked against one:

   ```gherkin
   When the scope of assignment "$editGrant" in "org-a" is set to:
     | Kind           | Value        |
     | DirectoryGroup | dg-a-finance |
     | Person         | emp-a-it-1   |
   Then the request succeeds
   When the scope of assignment "$editGrant" in "org-a" is read
   Then the assignment has exactly the scopes:
     | Kind           | Value        |
     | DirectoryGroup | dg-a-finance |
     | Person         | emp-a-it-1   |
   ```

7. **Assert the outcome, not just the status.** After a refusal, read the thing back and show it
   did not change. After a revocation, check the decision *and* the effective access. The
   assertions for this already exist: `the role carries permissions`, `the group has members`,
   `the effective permissions are`, `the assignment has exactly the scopes`, `the audit contains
   one record where`.

8. **If you do need a new step**, add it to the step definition file that owns that part of the
   domain, keep `When` steps free of assertions (they record what the API answered; `Then` steps
   assert), and give it a `[Given]` form that **fails when the call fails** if it will be used as
   a precondition — `EnsurePrecondition` in `AccessManagementSteps` is the pattern.

A new or renamed step that no binding matches fails the scenario rather than quietly passing:
`reqnroll.json` sets `missingOrPendingStepsOutcome: Error`.

### What the harness refuses to let you get away with

| Mistake | What happens |
| --- | --- |
| A `Given` whose API call failed | The scenario errors immediately, naming the precondition |
| A mistyped `$label` or `the …` | `Resolve` throws, listing what *is* remembered |
| A decision response that is not a well-formed verdict | Every allow/deny/reason/via assertion fails — a 4xx, an empty body, a missing or non-boolean `allowed`, or a `via` that is not an array of strings are never read as "denied" |
| Asserting audit properties that come from different records | `the audit contains one record where:` matches a single record on all of them |

## Understanding a failed scenario

The runner prints every step of the failing scenario with its outcome, then the failure message.
A typical one:

```
Given the organization administrator of "org-a" is signed in
 -> done: AuthenticationSteps.GivenTheOrganizationAdministratorIsSignedIn("org-a") (0.2s)
When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
 -> done: AuthorizationSteps.WhenAGatewayAsks(...) (0.0s)
Then access is allowed
 -> error: Expected access to be allowed, but it was refused. allowed=False, reason=no_grant, via=[]
```

Read it in this order:

* **The last `done` step** is the last thing that worked. Everything above it succeeded.
* **The failure message carries the actual answer**, not just the expectation: the HTTP status and
  body for an administrative call, and `allowed`, `reason` and `via` for a decision. That is
  usually enough to tell a wrong expectation from a real defect without re-running anything.
* **A decision failure distinguishes two things on purpose.** `Then access is denied` first
  asserts that a verdict was actually answered (HTTP 200) and only then that the verdict was
  "no". HTTP 200 from `POST /authz/decide` does not mean access was allowed, and a 400 or 401
  from it is a failure to decide — which a gateway must treat as a dependency error, never as a
  denial.
* **`via` names the assignments.** On an allow it is the assignment the permission came through;
  on a scope denial it is the assignments that carried the permission and were considered. An
  empty `via` with `no_grant` means nothing the user holds carries the permission at all.

When a scenario fails, fix the implementation or correct the expectation — whichever is actually
wrong. Do not weaken the assertion. A failed business requirement is supposed to stay a failed
test.

## Test data isolation

**Each scenario gets its own application.** `Hooks/ScenarioHooks.cs` starts a complete
`NebiApiHost` before the scenario and disposes it afterwards. The access configuration store is
in memory and belongs to that host, so a new host is a freshly seeded store.

That has three consequences worth relying on:

* A scenario cannot observe anything another scenario wrote, in either direction.
* Scenarios are order-independent and individually runnable — running one scenario gives exactly
  the same result as running it inside the full suite.
* There is no teardown script, so there is nothing that can fail during cleanup and poison the
  next scenario.

Identifiers a scenario mints carry an eight-character nonce (`role-3f2a91c7-sales-lead`), so even
the names cannot collide across a run.

Scenarios are also kept **sequential** (`AssemblyInfo.cs` disables xUnit parallelization). They
would be safe to parallelize, since the isolation is per-host rather than per-process, but running
them one at a time keeps the output readable and timing stable. Turning it on is a one-line change
once the suite has earned it.

Two things are shared on purpose and both are read-only: the seed definition, and the Development
Identity signing key configured in `Fixtures/NebiApplication.cs`.

Scenarios tagged `@service-token` get a host whose decision endpoint requires the service
credential (`AuthorizationApi:RequiredServiceToken`). That is the only configuration difference
between scenario hosts.

## Reports

Every run writes both reports, without any extra switches — the loggers are configured in the
`.csproj` and ship with the SDK:

```
tests/Nebi.Business.IntegrationTests/TestResults/Nebi.Business.IntegrationTests.trx
tests/Nebi.Business.IntegrationTests/TestResults/Nebi.Business.IntegrationTests.html
```

Both list every scenario by its own sentence, with its duration and outcome; the TRX additionally
carries the full step trace of each failure, which is what a CI run should keep as an artefact.
Open the HTML file in a browser for the human-readable version.

To write them somewhere else, or to add a logger for one run:

```bash
dotnet test --results-directory ./artifacts --logger "trx;LogFileName=business.trx"
```

## The coverage documents

Seven documents in this folder describe what the suite proves. The traceability document is
generated by script; the rest are written and kept in step with it:

| Document | What it holds |
| --- | --- |
| `Nebi_Business_Coverage_Final.md` | Every business requirement with a unique identifier, the scenarios that prove it, and a coverage status. Includes the totals and percentages. |
| `Nebi_Authorization_Decision_Matrix.md` | Every condition that decides an answer, the reason code it produces, and the scenarios that execute it — including the six scope kinds and the same-assignment invariant. |
| `Nebi_Business_Test_Results.md` | The recorded execution: counts per feature, the repeat runs, and the harness defences added against false positives. |
| `Nebi_Business_Defects.md` | Every defect and open question raised, and where each one now stands. |
| `Nebi_Production_Changes.md` | The three authorized production corrections, with the before and after of each. |
| `Nebi_Business_Rules_Final.md` | The business rules as they now stand, each with the scenario that proves it. |
| `Nebi_Requirements_Traceability.md` | Generated: every requirement id, its scenarios, and how many cases each ran. |
