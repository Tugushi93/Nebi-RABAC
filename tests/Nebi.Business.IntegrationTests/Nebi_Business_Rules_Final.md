# Nebi — the business rules, as they now stand

The authorization model in force, after the three authorized corrections. Every rule here is
executable: the scenario that proves it is named, and all of them pass.

This describes the current InMemory business authorization scope and nothing beyond it.

---

## 1. The chain

```
User
  -> Organization Membership          (active)
  -> Organization Product             (enabled for that organization, product globally active)
  -> Group                            (of that organization and product)
  -> Assignment (GroupRole)           (+ scope rows, for HR)
  -> Role                             (of that organization and product)
  -> Permission                       (of that product's catalog)
```

Every link is necessary. Deny is the default and the only route to an allow is through all of
them.

| # | Rule | Where it is proved |
| --- | --- | --- |
| 1.1 | A user may belong to several organizations, and holds a separate set of access in each | `I`, `T`, `X` |
| 1.2 | An organization may have several products enabled; a product may be enabled for several organizations | `C`, `U` |
| 1.3 | Groups and roles each belong to exactly one organization **and** one product | `U`, `T`, `E` |
| 1.4 | A user may be in several groups; a group may hold several roles; a role may carry several permissions | `K`, `Q` |
| 1.5 | Permissions come only from the declaring product's catalog | `U`, `V` |
| 1.6 | Membership alone, product activation alone, and a role alone each grant nothing | `K`, `U`, `F` |
| 1.7 | Scope belongs to an assignment, not to a role or a user | `Q`, `G` |
| 1.8 | Only HR evaluates scope; configuring it elsewhere is refused | `G`, `U` |
| 1.9 | HolderGroup is not a scope kind and is refused wherever it is named | `N`, `AB` |

## 2. Permission inheritance

| # | Rule | Proof |
| --- | --- | --- |
| 2.1 | A user in no group, an empty group, a group with a role that carries nothing: all hold nothing | `K` 1–4 |
| 2.2 | Access is the **union** over every group, assignment and role the user holds | `K` 6–10 |
| 2.3 | The effective permission set never repeats a key, however many roles carry it | `K` 8–10 |
| 2.4 | `via` reports every assignment that carried the permission, and only those | `AA`, `K`, `R` |

## 3. Revocation

| # | Rule | Proof |
| --- | --- | --- |
| 3.1 | Removing a permission, a role from a group, a user from a group, or the group itself all deny on the next decision | `L` 1–5 |
| 3.2 | No token is reissued and nothing is cached; the next decision reads the new configuration | `F`, `L`, `B` |
| 3.3 | A permission held through two assignments survives losing one and is denied when the last goes | `L` 7, `F` 3 |
| 3.4 | Every removal is reversible, and the restored access is identical | `L` 6 |

## 4. HR scope

### 4.1 The six kinds

| Kind | Reaches | Value |
| --- | --- | --- |
| `Person` | one named employee | **required** |
| `DirectoryGroup` | everybody in the named published group | **required** |
| `Brand` | one named brand | **required** |
| `Self` | the caller's own employee record, and nobody else's | **forbidden** |
| `EveryoneInOrganization` | every employee of the grant's organization | **forbidden** |
| `AllBrandsOfOrganization` | every brand of the grant's organization | **forbidden** |

*(New in this round: the value column is enforced. A required value may not be missing, null,
empty or whitespace-only; a forbidden one is refused rather than dropped.)* — `AB`

### 4.2 How a scoped decision is made

| # | Rule | Proof |
| --- | --- | --- |
| 4.3 | A permission declaring no dimension ignores scope entirely | `G` 6, `N` |
| 4.4 | A scope-bearing permission needs a resolvable target of the right dimension, or `target_missing` | `N`, `J` |
| 4.5 | A target of another organization is out of reach for every kind | `N`, `I` |
| 4.6 | Only rows of the permission's own dimension are consulted; none at all is `no_scope_row` | `G` 3, `O` |
| 4.7 | Rows of one dimension are a **union**; different dimensions are independent | `O` 1–11 |
| 4.8 | Duplicate rows change nothing: access is granted once, through one assignment | `O` 12 |
| 4.9 | Configuring scope **replaces** the whole set, in one commit | `P`, `AB` |
| 4.10 | A row naming something that does not exist, or belongs to another organization, is refused when written | `N`, `AB` |
| 4.11 | An invalid row rejects the whole request; nothing is persisted and the previous reach stands | `AB` |
| 4.12 | Removing the reach is **idempotent**: 204 whether or not rows were there, and no audit record when nothing changed | `AD` |

### 4.3 The same-assignment invariant

A permission and the reach it is exercised through must come from the **same** assignment.

| Assignment holds | Decision |
| --- | --- |
| the permission, no rows | denied, `no_scope_row` |
| rows, not the permission | contributes nothing at all |
| the permission, rows that miss the target | denied, `target_outside_scope` |
| the permission and a row reaching the target | **allowed**, `via` names it |

Proof: `R` (four assignments, one allow), `H`, `AA`.

## 5. Organization and product isolation

| # | Rule | Proof |
| --- | --- | --- |
| 5.1 | A change in one organization never changes another — both directions, adding and removing | `T` |
| 5.2 | A foreign role or group cannot be read, renamed, re-permissioned or deleted, and is unchanged by the attempt | `T`, `E` |
| 5.3 | Group membership cannot cross the organization boundary | `T`, `I` |
| 5.4 | A permission key is spendable only in the product that declares it | `I`, `U` |
| 5.5 | A role cannot be assigned to a group of another product | `U` |
| 5.6 | Disabling one product leaves others untouched; restoring one restores its configuration, scope included | `U`, `C` |
| 5.7 | The same name may exist in another organization or product and stays a separate thing | `T`, `U`, `AC` |

## 6. Roles and groups

| # | Rule | Proof |
| --- | --- | --- |
| 6.1 | Enabling a product provisions the organization its own Default Roles; repeating it duplicates nothing | `D`, `Y` |
| 6.2 | Default Roles are customisable, and customisation survives deactivation and reactivation | `D` |
| 6.3 | A template edit governs future provisioning only | `D` |
| 6.4 | A Default Role cannot be deleted; a Custom Role can, once no assignment holds it | `D`, `V`, `E` |
| 6.5 | A rejected role change leaves the role exactly as it was | `V` |
| 6.6 | A **role** name is unique within one organization and product | `Y`, `AC` |
| 6.7 | A **group** name is unique within one organization and product *(new in this round)* | `AC` |
| 6.8 | Name comparison trims whitespace and ignores capitalisation; the name is stored as written | `AC` |
| 6.9 | Renaming a group to its own name — or a recapitalisation of it — is not a conflict | `AC` |
| 6.10 | A deleted group releases its name | `AC` |
| 6.11 | A refused creation or rename leaves memberships, assignments and decisions untouched | `AC` |

## 7. Administration

| # | Rule | Proof |
| --- | --- | --- |
| 7.1 | The platform tier administers every organization, including a disabled one, and holds **no** product permission anywhere | `A`, `X` |
| 7.2 | An Organization Administrator administers every enabled product of their own organization and nothing outside it | `B`, `I` |
| 7.3 | They cannot enable products, appoint administrators, modify global templates, or reach the `access` product | `B`, `W` |
| 7.4 | They cannot widen their own access: no self-added membership, no change to a group they belong to | `B` |
| 7.5 | Each of the seven `access.*` keys gates its own operations and nothing else | `W` |
| 7.6 | Administrative authority is held through an ordinary group, role and assignment, and is revoked the same way, immediately | `W`, `B` |

## 8. Account, organization and membership state

| # | Rule | Proof |
| --- | --- | --- |
| 8.1 | A disabled user is denied before any grant is considered | `AE`, `I`, `AA` |
| 8.2 | A disabled organization denies every decision in it; its configuration is kept | `X`, `C` |
| 8.3 | An inactive membership is refused exactly like no membership | `X`, `I` |
| 8.4 | Reactivating an account restores exactly the access that was configured, scope included *(new in this round)* | `AE` |
| 8.5 | Reactivation does **not** restore access that was revoked while the account was off | `AE` |
| 8.6 | A disabled administrator holds no administrative authority, reads or writes; the appointment itself survives *(new)* | `AF` |
| 8.7 | Reactivation restores authority that still exists, and not authority that was revoked | `AF` |
| 8.8 | A disabled account cannot be added to a group; it can once reactivated | `AE`, `I` |

## 9. Repeating an operation

| Operation repeated | Answer |
| --- | --- |
| Add the same member | 409, one membership |
| Assign the same role | 409, one assignment |
| Attach the same permission | 409, one copy |
| Create a group with an existing name | 409, the first untouched |
| Remove a member, permission, assignment or group again | 404 |
| Configure the same scope again | 200, same rows |
| **Remove scope again** | **204**, one audit record in total *(changed in this round)* |
| Enable or disable an already-enabled product | success, nothing duplicated |
| Appoint the same administrator | 409 |

Proof: `Y`, `AD`.

## 10. The decision contract

| # | Rule | Proof |
| --- | --- | --- |
| 10.1 | Every answerable question is HTTP 200 — allow and deny alike | `AA`, `J` |
| 10.2 | The body carries a boolean `allowed`, a non-empty `reason`, and `via` as an array of strings | enforced on every assertion |
| 10.3 | A malformed request is 400 and a rejected peer is 401, each with **no verdict** | `J` |
| 10.4 | Each failing condition has its own reason code; when several fail, the earlier one in the evaluation order answers | `AA` |
| 10.5 | The correlation identifier is echoed | `J` |

Evaluation order: user exists → account active → organization exists → organization active →
active membership → product exists → product active → product enabled for the organization →
permission known and active → permission belongs to this product → a grant carries it → scope.

## 11. Audit

| # | Rule | Proof |
| --- | --- | --- |
| 11.1 | Groups, memberships, roles, permissions, assignments and scope are all audited | `Z` |
| 11.2 | Organization creation, rename, deactivation and reactivation are audited *(new in this round)* | `AG` |
| 11.3 | Product activation and administrator appointment are audited | `Z`, `AG` |
| 11.4 | Action, actor, organization, product, entity, previous and new value agree on **one** record | `Z`, `AG` |
| 11.5 | The actor comes from the token, never from the request | `Z`, `F` |
| 11.6 | A refused change, and a change that did nothing, write no record | `Z`, `AG`, `AD` |
| 11.7 | One organization's audit never shows another's changes | `Z`, `AG` |

---

Feature-file key: `A`–`J` the original suite, `K`–`AA` the coverage expansion, `AB`–`AG` this
round. Full identifiers and scenario names are in `Nebi_Requirements_Traceability.md`.
