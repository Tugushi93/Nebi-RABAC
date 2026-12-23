# Nebi — final business coverage

Every agreed business authorization requirement, its unique identifier, and the executable
scenarios that prove it.

**All totals in this document are generated**, not typed. `Requirements/Build-CoverageReport.ps1`
derives them from `Requirements/business-requirements.psv`, the `.feature` files and the TRX of
the recorded run, and refuses to produce a report when any claim in the catalogue does not hold.
The per-requirement table it generates is `Nebi_Requirements_Traceability.md`.

---

## Totals

| Measure | Value |
| --- | --- |
| Total agreed business requirements | **246** |
| Fully Covered and Passed | **246** |
| Covered but Failed | 0 |
| Partially Covered | 0 |
| Not Covered | 0 |
| Blocked | 0 |
| Business Decision Required | 0 |
| Executed test cases | **446** |
| Passed | 446 |
| Failed | 0 |
| Skipped | 0 |

| Percentage | Value | Definition |
| --- | --- | --- |
| **Business requirement coverage** | **100.0 %** | 246 ÷ 246 — requirements exercised by executable scenarios (Fully Covered and Passed, plus Covered but Failed). Partially covered, blocked and undecided requirements would **not** count. |
| **Business requirement pass rate** | **100.0 %** | 246 ÷ 246 — requirements exercised **and** passing. A properly tested but failing requirement would count towards coverage and not towards this. |
| **Test execution pass rate** | **100.0 %** | 446 ÷ 446 executed cases |

The denominator was not manipulated: it is the count of rows in the catalogue, every one of which
is a rule the business agreed, and the three requirements that were previously blocked or
undecided are still in it — now covered rather than removed.

## The counting discrepancy in the previous report, explained

The previous report claimed **187** total requirements while the detailed tables in the same
document listed **217**. The independent review was right.

**Cause.** The detailed tables were written first and the totals were tallied by hand afterwards,
section by section. Several sections were miscounted — `BR-SCOPE` was tallied as 36 rows against
40 listed, `BR-ADMIN` as 13 against 20, and smaller slips in `BR-ORGISO`, `BR-PRODISO`,
`BR-ROLE`, `BR-STATE`, `BR-IDEM`, `BR-AUDIT`, `BR-INV` and `BR-DIR`. The arithmetic was then
carried forward into the percentages, which were therefore wrong as well — understating the
denominator by 30 and overstating the coverage percentage.

**Fix.** The catalogue is now a data file, and no total is ever written by hand again:

```
Requirements/business-requirements.psv          one row per requirement, pipe-delimited
Requirements/Build-CoverageReport.ps1           validates and generates the totals
Nebi_Requirements_Traceability.md               generated; never edited
```

The script fails with a non-zero exit code unless every one of these holds:

* every requirement identifier is unique;
* every status is one of the six agreed values;
* every scenario a requirement cites exists in a feature file;
* every cited scenario was executed in the recorded run;
* every requirement marked Fully Covered and Passed cites only scenarios whose cases all passed;
* no two scenarios in the suite share a title, so each TRX result maps to exactly one scenario.

**Why 246 now and not 217.** The 217 rows carry over unchanged in meaning; 29 were added by this
round for rules that did not exist before: the scope value contract (4), group name uniqueness
(10), idempotent scope removal (4), user state transitions (4), administrator state transitions
(3) and the organization lifecycle audit (4). Nothing was invented to raise a percentage — each
new identifier states a rule that is now enforced in production and was not before.

## By area

| Area | Requirements | Fully Covered and Passed |
| --- | --- | --- |
| Business model | 17 | 17 |
| Permission inheritance | 14 | 14 |
| Revocation | 9 | 9 |
| Shared roles | 5 | 5 |
| Scope kinds and cases | 17 | 17 |
| Multiple scope rows | 12 | 12 |
| Scope modification | 8 | 8 |
| Scope validation *(new rules)* | 7 | 7 |
| Group naming *(new rules)* | 10 | 10 |
| Scoped workflows | 7 | 7 |
| Same-assignment invariant | 6 | 6 |
| HR structure | 8 | 8 |
| Organization isolation | 13 | 13 |
| Product isolation | 13 | 13 |
| Roles | 16 | 16 |
| Administration | 23 | 23 |
| States and transitions | 20 | 20 |
| Idempotency | 16 | 16 |
| Audit | 17 | 17 |
| Decision contract | 8 | 8 |
| **Total** | **246** | **246** |

Counts in this table come from the same generated data; the authoritative per-requirement listing
is `Nebi_Requirements_Traceability.md`.

## The six requirements that were not fully covered before

| Requirement | Previous status | Now | How |
| --- | --- | --- | --- |
| BR-SCOPE-39 — a kind that takes no value refuses one | Covered but Failed (DEFECT-01) | Fully Covered and Passed | Production corrected: the value is refused, not dropped |
| BR-GROUP-01 — group names unique per organization and product | Business Decision Required (OPEN-01) | Fully Covered and Passed | Decision approved, uniqueness implemented in both handlers and the invariant |
| BR-IDEM-12 — removing a reach is idempotent | Business Decision Required (OPEN-02) | Fully Covered and Passed | Decision approved, `DELETE` now answers 204 on repeat |
| BR-STATE-15 — reactivating a user restores their access | Blocked | Fully Covered and Passed | Test-only state transition through the module's public read contract and the existing host parameter |
| BR-STATE-16 — a disabled administrator holds no authority | Blocked | Fully Covered and Passed | Same mechanism, applied to both administrative tiers |
| BR-AUDIT-13 — organization lifecycle audit | Partially Covered | Fully Covered and Passed | `AG.OrganizationLifecycleAudit`, matching each record on all its properties |

Neither blocked requirement needed a production endpoint or a seed change to unblock: the
fixture reads the live configuration through `IAccessConfigurationReader`, changes one row, and
restarts the application on the result. The authorization engine is never bypassed.

## What 100 % does and does not mean

It means: every rule in the agreed catalogue has at least one executable scenario that exercises
it against the real application over HTTP, and all of those scenarios pass.

It does not mean:

* that the catalogue is the complete set of rules the product will ever need — it is the set
  agreed for this InMemory business authorization scope, and a new rule should arrive as a new
  identifier with a failing scenario first;
* that non-business concerns are covered — persistence, gateway integration, performance,
  penetration testing and JWT infrastructure are all explicitly out of scope and are not counted
  in the denominator;
* production readiness beyond that scope.

The honest ceiling of this suite is the InMemory model: it proves the business authorization
rules, on the real engine, with real HTTP and real tokens, and nothing about how the system would
behave on a database, under load, or against a hostile network.
