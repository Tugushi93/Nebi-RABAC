# Nebi — business defects

Every defect and open question raised by this testing programme, and where each one stands.

| ID | Title | Kind | Severity | Status |
| --- | --- | --- | --- | --- |
| DEFECT-01 | A scope kind that takes no value silently accepted one and stored a wider reach | Defect | Medium | **Resolved** — fixed in production, regression tests green |
| OPEN-01 | Group display names were not unique while role names were | Business decision | Low | **Resolved** — decision approved and implemented |
| OPEN-02 | Clearing a reach was idempotent through `PUT` and not through `DELETE` | Business decision | Low | **Resolved** — decision approved and implemented |

**Open business defects: none.** No test is failing, and no assertion was weakened to achieve
that: each one now passes because the production behaviour changed. The before-and-after of each
change is in `Nebi_Production_Changes.md`.

---

## DEFECT-01 — resolved

**Was:** `PUT /api/access-management/scopes/{grantId}` accepted a row such as
`{"kind":"EveryoneInOrganization","value":"dg-a-finance"}`, answered 200, silently dropped the
value and stored a row reaching the **whole organization** — wider than the caller had described.
The documented contract says the value must be omitted for that kind.

**Now:** the request is refused with **HTTP 400**, `errorCode: validation_failed`, naming the row
and the kind. Nothing is written. The complementary rule is enforced too: `Person`,
`DirectoryGroup` and `Brand` refuse a missing, null, empty or whitespace-only value.

**Proved by** `AB.ScopeValueValidation.feature` — 12 scenarios, 36 executed cases, covering all
six kinds with valid and invalid values, plus:

* one invalid row among valid ones rejects the whole request and persists nothing;
* a rejected request leaves the previous reach exactly as it was, neither wider nor narrower;
* decisions elsewhere in the organization are unaffected by a rejected request;
* entity existence and organization ownership are still enforced (409, `invariant_violated`);
* `HolderGroup` is still refused, with or without a value.

The scenario that used to carry the `@defect` tag — *A kind that takes no value refuses a
directory group* in `N.ScopeKindMatrix.feature` — now passes through the production correction,
with its assertion unchanged except for the error code it can now also check.

**Side effect worth recording:** one scenario changed its expected status. Writing
`DirectoryGroup` with no value used to be caught by the configuration invariant at commit time
(409, `invariant_violated`); it is now caught as bad input before anything is attempted (400,
`validation_failed`). That is the better answer — the request was malformed, not the
configuration — and the scenario was updated to assert it with a note explaining why.

---

## OPEN-01 — resolved by an approved business decision

**Was:** creating a second group with an existing name in the same organization and product
succeeded, producing two groups an administrator could not tell apart in a list. Role names had
always been unique in the same way.

**Decision:** approved — a group display name is unique within one organization and one product.

**Now:** a duplicate is refused with **HTTP 409**, `errorCode: conflict`. Comparison trims
whitespace and ignores capitalisation; the name is stored exactly as written. The same name in
another product or organization is still allowed. Renaming a group to the name it already has, or
to a recapitalisation of it, is not a conflict. A deleted group releases its name.

Enforced in the create handler, the rename handler **and** the configuration invariant — the
invariant is what makes it atomic, since a pre-check alone could be overtaken by another commit.

**Proved by** `AC.GroupNameUniqueness.feature` — 14 scenarios, 18 cases, including that a refused
creation or rename leaves memberships, assignments and authorization decisions untouched.

**Expectation changed:** the scenario in `Y.Idempotency.feature` that documented the old
behaviour — *Two groups of one product may share a display name and stay separate* — is replaced
by *A second group of the same name is refused, and the first is untouched*, with a comment
recording that this changed because of an approved business decision rather than a fix.

---

## OPEN-02 — resolved by an approved business decision

**Was:** `DELETE /api/access-management/scopes/{grantId}` answered 204 the first time and **404**
afterwards, while `PUT` with an empty set was idempotent. Two routes to the same state with
different repeat semantics, neither documented.

**Decision:** approved — removing a reach is idempotent.

**Now:**

| Case | Answer |
| --- | --- |
| Existing assignment with scope | 204, rows removed, one `grant.scope.removed` audit record |
| Existing assignment without scope | 204, nothing written, no audit record |
| Repeated removal | 204 every time, still one audit record in total |
| Grant that does not exist | 404 |
| Grant of another organization or product | 404 |
| Caller without `access.scope.manage` | 403 |

The authorization and existence checks run first, so an unauthorized or unknown request is never
converted into a successful one. No other endpoint's `DELETE` semantics changed.

**Proved by** `AD.ScopeRemovalIdempotency.feature` — 11 scenarios, including that the final state
matches `PUT` with an empty scopes array, that the assignment, role, membership and permissions
all survive, and that a removal which changed nothing writes no second audit record.

---

## Things checked and found correct

Candidates that turned out to be sound. Recorded so they are not re-opened.

| Behaviour | Why it is right | Scenario |
| --- | --- | --- |
| A scope row naming a non-existent entity, or one of another organization, is refused at write time (409) | A reach cannot be written across the organization boundary | `AB`, `N` |
| The effective-access read reports a grant carrying no permissions | The user genuinely holds the grant; the permission list — what authorization uses — is empty | `K` |
| A disabled user is refused before their grants are consulted | Account state is checked first, so a complete scoped chain cannot outlive the account | `AE`, `AA` |
| Administrative checks route through the decision engine | A disabled administrator is denied by the same rule as anyone else, with no special case | `AF` |
| A platform administrator can administer a disabled organization | Recovering one is what the tier is for | `X` |
| Re-enabling a product restores grants **and** their scope rows | Disabling denies and deletes nothing | `U` |
| Reactivating an account restores only what still exists | Revocations made while the account was off stay revoked | `AE`, `AF` |

## Nothing is outstanding

No defect was discovered outside the three authorized corrections during this round. Every new
scenario that failed on first run failed because of an error in the scenario itself — a seeded
name already in use, a `Given` that should have been a `When`, an unresolved label — and each was
corrected in the test, not by weakening an assertion.

The harness makes those mistakes loud on purpose: a `Given` whose call failed aborts the
scenario, and an unresolved `$label` throws rather than being passed through as a literal. Six
authoring errors were caught that way during this programme, each of which would otherwise have
produced a scenario that passed for the wrong reason.
