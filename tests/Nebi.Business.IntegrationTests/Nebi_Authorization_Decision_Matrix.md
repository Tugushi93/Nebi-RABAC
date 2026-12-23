# Nebi — authorization decision matrix

Every condition that decides an authorization answer, the reason code it produces when it fails,
and the scenarios that execute it.

The engine evaluates in a fixed order. Each condition is checked against an otherwise complete
chain, so the reason code names the one thing that was wrong. Deny is the default: the only path
to `allowed` is through every row of this table.

## Evaluation order

| # | Condition | Fails with | Notes |
| --- | --- | --- | --- |
| 1 | The user exists | `unknown_user` | Proposed code — not in the central package |
| 2 | The user's account is Active | `user_disabled` | Proposed. Checked **before** any grant |
| 3 | The organization exists | `unknown_organization` | Proposed |
| 4 | The organization is Active | `organization_disabled` | Proposed |
| 5 | The user has an **active** membership of it | `organization_not_a_member` | Proposed. A disabled membership is the same as none |
| 6 | The product exists | `unknown_product` | Proposed |
| 7 | The product is globally Active | `product_inactive` | Proposed |
| 8 | The product is enabled **for this organization** | `product_not_enabled_for_organization` | Proposed |
| 9 | The permission key exists and is Active | `unknown_permission` | Package code. A retired key denies everybody |
| 10 | The key belongs to **this** product | `permission_product_mismatch` | Proposed |
| 11 | Some grant of the user, in this organization and product, carries the key | `no_grant` | Package code |
| 12a | If the key declares a dimension: a target was supplied and resolves, and its type matches the dimension | `target_missing` | Package code |
| 12b | The target belongs to this organization | `target_outside_scope` | Package code |
| 12c | **A grant that carries the key** has at least one scope row of that dimension | `no_scope_row` | Package code. The same-assignment invariant |
| 12d | One of those rows reaches the target | `target_outside_scope` | Package code |
| — | All of the above | `allowed` | |

`via` reports the grants: the one that allowed, or — on 12c and 12d — every grant that carried the
permission and was therefore considered.

## The matrix

Legend: **A** = allowed, **D** = denied. "Scenario" names the feature file and scenario that
executes the row.

### 1. Identity and context

| # | User | Organization | Membership | Product (global) | Product (org) | Expected | Reason | Scenario |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1.1 | active | active | active | active | enabled | **A** | `allowed` | AA, "One condition at a time" |
| 1.2 | unknown | active | — | active | enabled | **D** | `unknown_user` | AA; J5 |
| 1.3 | disabled | active | active | active | enabled | **D** | `user_disabled` | AA; I8; X; AE |
| 1.3b | **switched off mid-session** | active | active | active | enabled | **D** | `user_disabled`, and **A** again once switched back on | AE, "Standard RBAC access survives being switched off and on again" |
| 1.3c | disabled **administrator** | active | active | active | enabled (`access`) | **D** | `user_disabled` — administrative reads and writes refused with it | AF, "A disabled administrator is denied the administrative permission itself" |
| 1.4 | active | unknown | — | active | enabled | **D** | `unknown_organization` | AA; J5 |
| 1.5 | active | **disabled** | active | active | enabled | **D** | `organization_disabled` | C8; X; AA |
| 1.6 | active | active | **none** | active | enabled | **D** | `organization_not_a_member` | AA; I1; X |
| 1.7 | active | active | **inactive row** | active | enabled | **D** | `organization_not_a_member` | AA; I10; X |
| 1.8 | active | active | active | **unknown** | — | **D** | `unknown_product` | AA; J5 |
| 1.9 | active | active | active | **disabled** | — | **D** | `product_inactive` | AA; C5; J5 |
| 1.10 | active | active | active | active | **not enabled** | **D** | `product_not_enabled_for_organization` | AA; C1, C2; U; J5 |

### 2. The permission key

| # | Key | Expected | Reason | Scenario |
| --- | --- | --- | --- | --- |
| 2.1 | in this product's catalog, Active, carried by a grant | **A** | `allowed` | AA; K |
| 2.2 | not in any catalog | **D** | `unknown_permission` | AA; J5 |
| 2.3 | in the catalog but **Disabled** | **D** | `unknown_permission` | AA; J6 |
| 2.4 | real, but declared by another product | **D** | `permission_product_mismatch` | AA; I5 |

### 3. The grant chain (Standard RBAC)

| # | Group membership | Assignment | Role carries key | Expected | Reason | Scenario |
| --- | --- | --- | --- | --- | --- | --- |
| 3.1 | none | — | — | **D** | `no_grant` | K, "A user in no group"; AA |
| 3.2 | member | **no role** | — | **D** | `no_grant` | K, "a group that carries no role" |
| 3.3 | member | role assigned | **no permissions** | **D** | `no_grant` | K, "a role with no permissions" |
| 3.4 | **not a member** | role assigned | carries it | **D** | `no_grant` | F1 (before membership); K |
| 3.5 | member | role assigned | carries it | **A** | `allowed` | K; F1; L |
| 3.6 | member of two groups, one role each | both | both carry it | **A**, `via` = both | `allowed` | K, "Two groups with different roles"; M |
| 3.7 | member of two groups, same role | both | carries it | **A**, `via` = both grants | `allowed` | K, "Two groups sharing one role" |
| 3.8 | member | two roles on one group | one carries it | **A**, `via` = that grant | `allowed` | K, "One group holding two roles" |
| 3.9 | member | two roles | both carry it | **A**, `via` = both, permission listed once | `allowed` | K, "Two roles carrying the same permission" |

### 4. Revocation (each removal denies on the next decision)

| # | What is removed | Expected afterwards | Reason | Scenario |
| --- | --- | --- | --- | --- |
| 4.1 | one permission of several | that key **D**, the others **A** | `no_grant` | L1 |
| 4.2 | every permission of the role | **D** | `no_grant` | L2 |
| 4.3 | the assignment | **D** | `no_grant` | L3; F2 |
| 4.4 | the membership | **D** (others unaffected) | `no_grant` | L4; F1 |
| 4.5 | the group | **D** | `no_grant` | L5 |
| 4.6 | one of two assignments carrying the key | **A** through the other | `allowed` | L7; F3 |
| 4.7 | the last assignment carrying the key | **D** | `no_grant` | L7 |
| 4.8 | — then restored | **A** again | `allowed` | L6, L7 |

### 5. Scope (HR, ScopedRbac)

| # | Permission dimension | Target | Scope rows on the carrying grant | Expected | Reason | Scenario |
| --- | --- | --- | --- | --- | --- | --- |
| 5.1 | None | absent | any | **A** | `allowed` | G6; N, "no dimension" |
| 5.2 | Person | **absent** | any | **D** | `target_missing` | G5; N; AA |
| 5.3 | Person | unknown id | any | **D** | `target_missing` | N; J7; AA |
| 5.4 | Person | real, **wrong type sent** | any | **D** | `target_missing` | N; J7; AA |
| 5.5 | Person | **another organization** | any | **D** | `target_outside_scope` | N; I4; AA |
| 5.6 | Person | in this organization | **none of this dimension** | **D** | `no_scope_row` | G1; N; R; AA |
| 5.7 | Person | in this organization | rows exist, none reach it | **D** | `target_outside_scope` | G1; O; P; AA |
| 5.8 | Person | in this organization | a row reaches it | **A** | `allowed` | G1, G2; O; AA |
| 5.9 | Brand | brand of this organization | Brand row naming it | **A** | `allowed` | G2; O; AA |
| 5.10 | Brand | another brand | Brand row naming only the first | **D** | `target_outside_scope` | G2; O; AA |
| 5.11 | Person | in this organization | only **Brand** rows | **D** | `no_scope_row` | G3; O, "Only the dimension of the permission" |

### 6. The six scope kinds

Each kind, with a target inside its reach and one outside, plus the four negative cases from §5.

| Kind | Value | Inside → | Outside → | Another organization → | No target → | Unknown target → | Wrong dimension → | Scenario |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `Person` | an employee | **A** | **D** `target_outside_scope` | **D** `target_outside_scope` | **D** `target_missing` | **D** `target_missing` | **D** `target_missing` | G2; N (4 outlines) |
| `DirectoryGroup` | a published group | **A** | **D** `target_outside_scope` | **D** | **D** | **D** | **D** | G2; N; S |
| `Self` | — | **A** (caller's own employee row) | **D** | **D** | **D** | **D** | n/a | G2; N; S |
| `EveryoneInOrganization` | — | **A** (anyone here) | n/a | **D** `target_outside_scope` | **D** | **D** | **D** | G2; N; I4 |
| `Brand` | a brand | **A** | **D** | **D** | **D** | **D** | **D** | G2; N; O |
| `AllBrandsOfOrganization` | — | **A** (any brand here) | n/a | **D** | **D** | **D** | **D** | G2; N; O |
| `HolderGroup` | — | **rejected at configuration time** (HTTP 400) | | | | | | N, "HolderGroup is not a supported scope kind" |

Edge cases of the kinds themselves:

| Case | Expected | Scenario |
| --- | --- | --- |
| `Self` for a user with **no employee record** | reaches nobody → `target_outside_scope` | S, "Self reaches nobody for a user with no employee record" |
| `Self` with several users on one assignment | each reaches only their own row | S, "Self reaches the caller and nobody else" |
| A unit group vs the same unit published **with descendants** | child employees only reachable through the second | S, first three scenarios |
| An employee in two published groups | reachable through either | S, "An employee in two published groups" |

### 6b. What may be written as a scope row

Validation happens before any decision is ever asked for. A row that cannot be honoured as
written is refused outright rather than normalised, because a dropped value stores a reach the
caller never asked for.

| Kind | Value | Written? | Answer when broken |
| --- | --- | --- | --- |
| `Person`, `DirectoryGroup`, `Brand` | present and non-blank, naming an entity of this organization | yes | 400 `validation_failed` when missing, null, empty or whitespace; 409 `invariant_violated` when the entity does not exist or belongs elsewhere |
| `Self`, `EveryoneInOrganization`, `AllBrandsOfOrganization` | omitted or null | yes | 400 `validation_failed` for **any** supplied value, including empty and whitespace |
| `HolderGroup`, or any unknown kind | — | never | 400 `validation_failed` |

| Rule | Scenario |
| --- | --- |
| One invalid row rejects the whole request; nothing is persisted | `AB`, "One invalid row rejects the whole request and keeps the previous reach" |
| A rejected request leaves the previous reach exactly as it was | `AB`, same scenario |
| A rejected request changes no decision elsewhere | `AB`, "Existing authorization decisions elsewhere are untouched by a rejected request" |
| A valid request still replaces the whole set | `AB`, "A valid configuration still replaces the previous one completely" |

### 6c. Removing a reach

| Case | Answer | Audit | Scenario |
| --- | --- | --- | --- |
| Assignment with rows | 204, rows gone | one `grant.scope.removed` | `AD`, "Removing an existing reach answers 204 and denies the scoped permission" |
| Assignment without rows | 204 | **none** | `AD`, "Removing the reach of an assignment that never had one answers 204" |
| Repeated removal | 204 every time | still one in total | `AD`, "Removing it again, and again, answers the same" |
| Unknown grant | 404 | — | `AD`, "A grant that does not exist is still not found" |
| Grant of another organization or product | 404 | — | `AD`, "A grant of another organization is still not found" |
| Caller without `access.scope.manage` | 403 | — | `AD`, "An administrator without the scope key cannot remove a reach, idempotent or not" |

After any of the successful cases the assignment, its role, the membership and the role's
permissions all remain; only the reach is gone, and a scope-bearing permission then answers
`no_scope_row` while a permission with no dimension is unaffected.

### 7. Several scope rows on one assignment

| Combination | Semantics | Scenario |
| --- | --- | --- |
| DirectoryGroup + DirectoryGroup | union of both units | O1 |
| DirectoryGroup + Person | the unit plus the named exception | O2 |
| Person + Person | exactly those two | O3 |
| Self + DirectoryGroup | the caller plus the unit | O4 |
| Self + Person | the caller plus that person | O5 |
| EveryoneInOrganization + Person | bounded by the organization; a foreign Person row is rejected at write time | O6 |
| Brand + Brand | both brands | O7 |
| Brand + AllBrandsOfOrganization | every brand of the organization | O8 |
| Person + Brand | the two dimensions answered independently | O9 |
| DirectoryGroup + Brand | likewise | O10 |
| Two identical rows | stored as written; access granted once, `via` names one grant | O, "A duplicated row" |
| Rows of one dimension only, asked for the other | `no_scope_row` | O, "Only the dimension of the permission" |

### 8. The same-assignment invariant

Four assignments, one target. Only D can produce an allow.

| Assignment | Carries the key | Reach | Contributes |
| --- | --- | --- | --- |
| A | yes | none | the permission, and `no_scope_row` |
| B | no | reaches the target | nothing at all |
| C | yes | reaches somebody else | the permission, and `target_outside_scope` |
| D | yes | reaches the target | the allow |

| Combination present | Expected | Reason | `via` | Scenario |
| --- | --- | --- | --- | --- |
| A + B | **D** | `no_scope_row` | A | R1; H1 |
| A + B + C | **D** | `target_outside_scope` | A, C | R2 |
| A + B + C + D | **A** | `allowed` | D | R3 |
| A + B + C (D removed again) | **D** | `target_outside_scope` | A, C | R3 |
| A (given its own row) + B | **A** | `allowed` | A | R4 |
| B only, for a key nothing carries | **D** | `no_grant` | — | R5 |

### 9. Isolation

| # | Rule | Expected | Scenario |
| --- | --- | --- | --- |
| 9.1 | Membership of org X grants nothing in org Y | **D** `organization_not_a_member` | I1; AA |
| 9.2 | Dual membership = two independent sets | each judged separately | I2; T, "One user, two organizations" |
| 9.3 | Changing a role in org X never changes org Y — both directions, add and remove | unchanged | T (2 outlines ×2 rows) |
| 9.4 | A role/group of org Y is unreachable from org X, and unchanged by the attempt | 403/404 + unchanged read-back | T (2 outlines ×2 rows) |
| 9.5 | Membership cannot be arranged across the boundary | 404 (foreign group) / 400 (foreign user) | T; I7 |
| 9.6 | A permission key is spendable only in its own product | **D** `permission_product_mismatch` | I5; U |
| 9.7 | Same role/group name in two products or two organizations stays separate | distinct entities | T; U |
| 9.8 | Disabling one product does not touch another | the other still **A** | U |
| 9.9 | Restoring a product restores its grants **and their scope rows** | **A** through the same grant | U, "Disabling HR … restores its scope configuration" |
| 9.10 | Activating a product grants nobody anything on its own | **D** `no_grant` until membership | U, "Activating a product … grants nobody anything" |

### 10. What a 200 does not mean

| # | Situation | HTTP | Body | Scenario |
| --- | --- | --- | --- | --- |
| 10.1 | A denial | **200** | `allowed:false` + reason | every denial row above; J5 |
| 10.2 | An incomplete request | **400** | no verdict | J8 |
| 10.3 | A rejected service credential | **401** | no verdict | J10, J12 |
| 10.4 | A malformed verdict (empty body, missing or non-boolean `allowed`, missing `reason`, `via` not an array of strings) | — | **fails the test** | enforced for every decision assertion by `AuthorizationSteps.RequireVerdict` |
