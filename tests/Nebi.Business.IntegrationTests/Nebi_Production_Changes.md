# Nebi — authorized production changes

Three business corrections were authorized: DEFECT-01 (strict scope value validation), OPEN-01
(group name uniqueness) and OPEN-02 (idempotent scope removal). This is everything that changed
in `src/`, and nothing outside those three was touched.

```
 Application/Features/Groups/CreateGroup/CreateGroup.cs                    | 13 +++++
 Application/Features/Groups/UpdateGroup/UpdateGroup.cs                    | 11 ++++
 Application/Features/Scopes/ConfigureGrantScope/ConfigureGrantScope.cs    | 67 ++++++++++++++----
 Application/Features/Scopes/RemoveGrantScope/RemoveGrantScope.cs          | 14 ++++-
 Domain/Services/AccessConfigurationValidator.cs                           | 19 ++++++
 Domain/Services/DisplayNames.cs                                           | new file, 28 lines
 6 files, 112 insertions, 12 deletions
```

No new dependency, no new endpoint, no new entity, no configuration change, no change to the seed
and no architectural change. The in-memory store, the module boundaries and the decision engine
are untouched.

---

## 1. DEFECT-01 — strict scope value validation

**File:** `Application/Features/Scopes/ConfigureGrantScope/ConfigureGrantScope.cs`

### The rule now enforced

| Scope kind | Value |
| --- | --- |
| `Person` | required — missing, null, empty and whitespace-only are all refused |
| `DirectoryGroup` | required |
| `Brand` | required |
| `Self` | forbidden — any supplied value, including empty and whitespace-only, is refused |
| `EveryoneInOrganization` | forbidden |
| `AllBrandsOfOrganization` | forbidden |

Omitted and null stay acceptable for the three kinds that take no value, as the agreed contract
allows; what is refused is a value that was actually supplied.

### What changed

Before, the handler normalised instead of validating:

```csharp
rows.Add(new ScopeAssignment(
    grantId + "-scope-" + index++,
    grantId,
    kind,
    ScopeKinds.RequiresValue(kind) ? row.Value?.Trim() : null));   // the value was dropped
```

Now each row is checked and a failure is collected rather than applied:

```csharp
if (ScopeKinds.RequiresValue(kind))
{
    if (string.IsNullOrWhiteSpace(row.Value))
    {
        errors.Add($"Row {position}: scope kind {kind} names a single entity and requires a value.");
        continue;
    }

    rows.Add(new ScopeAssignment(grantId + "-scope-" + position, grantId, kind, row.Value.Trim()));
    continue;
}

if (row.Value is not null)
{
    errors.Add(
        $"Row {position}: scope kind {kind} takes no value, but '{row.Value}' was supplied. " +
        "Omit the value, or use a kind that names an entity.");
    continue;
}
```

and the whole request is rejected before anything is written:

```csharp
if (errors.Count > 0)
{
    return OperationResult<GrantScopeResponse>.Invalid(string.Join(" ", errors));
}
```

### Properties this gives

* **Atomic.** Validation happens before `_store.Commit`, so a request with one bad row among
  several good ones persists nothing and leaves the previous reach exactly as it was.
* **Every row is reported.** The errors are collected and returned together, so a caller fixing a
  three-row request does not have to discover the problems one at a time.
* **HTTP 400, `errorCode: validation_failed`**, through the existing `OperationResult.Invalid`
  path — no new error infrastructure.
* **Nothing else moved.** Entity existence and organization ownership are still enforced by the
  configuration invariant at commit time (409, `invariant_violated`), and unsupported kinds —
  `HolderGroup` included — are refused as before.

The XML documentation on `ScopeRowRequest.Value` was expanded to state the rule and why a
supplied value is refused rather than ignored.

**Covered by:** `AB.ScopeValueValidation.feature` (12 scenarios, 36 cases) and
`N.ScopeKindMatrix.feature`.

---

## 2. OPEN-01 — group names are unique within an organization and product

**Files:** `CreateGroup.cs`, `UpdateGroup.cs`, `AccessConfigurationValidator.cs`, and the new
`Domain/Services/DisplayNames.cs`.

### The rule

A group display name is unique within one organization and one product — the rule roles already
had. The same name in another product, or another organization, is a different group.

Comparison trims surrounding whitespace and ignores capitalisation. The name is **stored as
written**; only the comparison is normalised.

### Where it is enforced

**Creation** (`CreateGroupHandler`), with the message shaped like the role equivalent:

```csharp
if (view.GetGroups(context.ProductId, context.OrganizationId)
        .Any(existing => DisplayNames.Same(existing.Name, group.Name)))
{
    return OperationResult<GroupResponse>.Conflict(
        $"A group named '{group.Name}' already exists in {context.ProductId} for organization " +
        $"{context.OrganizationId}.");
}
```

**Renaming** (`UpdateGroupHandler`), excluding the group itself so that renaming a group to the
name it already has — or to a different capitalisation of it — is not a conflict:

```csharp
if (view.GetGroups(context.ProductId, context.OrganizationId)
        .Any(other => !Same(other.GroupId, groupId) && DisplayNames.Same(other.Name, updated.Name)))
```

**The configuration invariant** (`AccessConfigurationValidator`), which is what makes it atomic:

```csharp
var groupNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

foreach (var group in draft.Groups)
{
    ...
    if (DisplayNames.IsBlank(group.Name))
    {
        errors.Add($"Group({group.GroupId}): a group needs a name.");
        continue;
    }

    if (!groupNames.Add($"{group.OrganizationId}{group.ProductId}{DisplayNames.Normalize(group.Name)}"))
    {
        errors.Add(
            $"Group({group.GroupId}): organization '{group.OrganizationId}' already has a group named " +
            $"'{group.Name}' in product '{group.ProductId}'.");
    }
}
```

The validator runs inside the commit lock on the complete draft, so uniqueness holds for the
published configuration however the change arrived — a pre-check alone could be overtaken by
another commit between the check and the write.

### The shared normalization

`DisplayNames` is 28 lines and exists so that the two handlers and the invariant cannot drift
apart:

```csharp
public static string Normalize(string? name) => name?.Trim() ?? string.Empty;

public static bool Same(string? left, string? right)
    => string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

public static bool IsBlank(string? name) => string.IsNullOrWhiteSpace(name);
```

Role uniqueness was **not** touched: it keeps its own existing check and conventions.

**Seed compatibility:** the 15 seeded groups already have distinct names within each organization
and product, so the new invariant admits the seed unchanged — which the suite proves on every run,
since an invalid seed refuses to start the application.

**Covered by:** `AC.GroupNameUniqueness.feature` (14 scenarios, 18 cases) and the updated
`Y.Idempotency.feature`.

---

## 3. OPEN-02 — removing a reach is idempotent

**File:** `Application/Features/Scopes/RemoveGrantScope/RemoveGrantScope.cs`

### What changed

```csharp
 var existing = view.GetGrantScopes(grantId);
 if (existing.Count == 0)
 {
-    return OperationResult.NotFound("Grant scope", grantId);
+    return OperationResult.Success();
 }
```

An assignment that already reaches nothing is the state the caller asked for, so the call answers
**204** and commits nothing — which also means **no audit record** for a change that did not
happen.

### What deliberately did not change

| Case | Answer |
| --- | --- |
| Existing assignment with scope | 204, rows removed, `grant.scope.removed` audited |
| Existing assignment without scope | 204, nothing written |
| Repeated removal | 204 every time, one audit record in total |
| Grant that does not exist | 404 |
| Grant of another organization or product | 404 |
| Caller without `access.scope.manage` | 403 |
| A StandardRbac product | unchanged |

The existence and authorization checks run before the idempotence check, so an unauthorized or
unknown request is never converted into a successful one. The `DELETE` semantics of every other
endpoint — group members, role permissions, assignments — are untouched.

**Covered by:** `AD.ScopeRemovalIdempotency.feature` (11 scenarios) and the updated
`Y.Idempotency.feature`.

---

## Verification

| Check | Result |
| --- | --- |
| Solution builds | 0 warnings, 0 errors |
| `Nebi.AccessManagement.UnitTests` | 67 passed |
| `Nebi.Authorization.UnitTests` | 48 passed |
| `Nebi.Api.IntegrationTests` | 70 passed |
| `Nebi.Business.IntegrationTests` | 446 passed, 0 failed |
| Files changed outside the three corrections | none |
| Seed data changed | none |
| New endpoints, entities or dependencies | none |

The existing unit and API integration suites were run against the changes before any new scenario
was written, so the corrections are known not to have moved behaviour those suites rely on.
