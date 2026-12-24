# Manual testing guide

A walkthrough of the running application through Swagger, with the results recorded from an actual
run. Nothing here is a stub: every call goes through the same pipeline, the same engine and the
same store a product gateway would reach.

What is being tested is the **decision endpoint**, because that is Nebi's entire runtime surface
for products. Nebi forwards nothing — a product's own gateway asks `POST /authz/decide` and
enforces the answer — so the verdict on the wire is the whole observable behaviour.

## Starting up

```bash
dotnet run --project src/Nebi.Api      # http://localhost:5100
```

One process. Open **http://localhost:5100/swagger**.

```
swagger   200
openapi   200
health    200
```

## Getting a token

Only the **Access Management** API needs one. `POST /authz/decide` does not: it is called by a
service, and the user it asks about is data in the body.

Open **Development / Identity → `POST /dev/token`**, send `{ "userId": "user-keti" }`, copy the
`accessToken`, and paste it into **Authorize**. From then on Swagger attaches
`Authorization: Bearer …` to every Access Management operation.

Without it:

```
POST /api/access-management/groups/list   →  401
```

---

## The six decision cases

All six are **Authorization / Decisions → `POST /authz/decide`**. Paste each body in turn.

### 1 · Allowed permission

Nino is an HR Manager in `org-a`, scoped to Finance, and the target is a Finance employee.

```json
{
  "userId": "user-nino", "organizationId": "org-a",
  "productId": "hr", "permissionKey": "hr.employee.update",
  "correlationId": "case-1",
  "target": { "type": "Person", "id": "emp-a-finance-1" }
}
```

```
200  {"allowed":true,"reason":"allowed","correlationId":"case-1","via":["assignment-a-hr-manager"]}
```

`via` names the grant the allow came through. One grant carried both the permission and the reach.

### 2 · Missing permission

Levan is an active member of `org-a` and holds nothing in CRM.

```json
{
  "userId": "user-levan", "organizationId": "org-a",
  "productId": "crm", "permissionKey": "crm.customer.list",
  "correlationId": "case-2"
}
```

```
200  {"allowed":false,"reason":"no_grant","correlationId":"case-2","via":[]}
```

A refusal is still a `200`: the question was answerable and the answer is no.

### 3 · Invalid organization membership

Mariam belongs to `org-b` only. Membership is checked before any grant is looked at, so this is
not a missing permission — it is a question that should not have been asked of `org-a`.

```json
{
  "userId": "user-mariam", "organizationId": "org-a",
  "productId": "hr", "permissionKey": "hr.employee.list",
  "correlationId": "case-3"
}
```

```
200  {"allowed":false,"reason":"organization_not_a_member","correlationId":"case-3","via":[]}
```

### 4 · Target outside scope

Same user, same permission and same grant as case 1 — only the target changes.

```json
{
  "userId": "user-nino", "organizationId": "org-a",
  "productId": "hr", "permissionKey": "hr.employee.update",
  "correlationId": "case-4",
  "target": { "type": "Person", "id": "emp-a-it-1" }
}
```

```
200  {"allowed":false,"reason":"target_outside_scope","correlationId":"case-4","via":["assignment-a-hr-manager"]}
```

`via` is populated on a scope denial too: it names the grants that were considered, which is what
tells an administrator *which* scope row to look at.

### 5 · Missing scope configuration

Zura holds `hr.employee.update` through a grant with no scope row at all, and reaches the IT
department through a different grant that cannot update. Both facts are true, and together they
are not a permission anyone granted him.

```json
{
  "userId": "user-zura", "organizationId": "org-a",
  "productId": "hr", "permissionKey": "hr.employee.update",
  "correlationId": "case-5",
  "target": { "type": "Person", "id": "emp-a-it-1" }
}
```

```
200  {"allowed":false,"reason":"no_scope_row","correlationId":"case-5","via":["assignment-a-hr-manager-unscoped"]}
```

`no_scope_row` rather than `target_outside_scope`: the grant that carries the key has no reach
configured, which is a configuration gap and not a denial about this particular employee.

### 6 · Standard RBAC

CRM is a `StandardRbac` product and `crm.customer.create` declares no scope dimension, so the
request carries no target and no scope row is consulted.

```json
{
  "userId": "user-dato", "organizationId": "org-a",
  "productId": "crm", "permissionKey": "crm.customer.create",
  "correlationId": "case-6"
}
```

```
200  {"allowed":true,"reason":"allowed","correlationId":"case-6","via":["assignment-a-crm-admin"]}
```

### A malformed request is not a verdict

```json
{ "userId": "user-nino" }
```

```
400  Incomplete decision request.
     userId, organizationId, productId and permissionKey are all required.
```

Deliberately not `allowed: false`. A gateway must not mistake "I could not ask" for "no".

---

## Granting and revoking, end to end

Bidzina is an active member of `org-a` and in no group at all.

**Before** — `POST /authz/decide`:

```json
{ "userId": "user-bidzina", "organizationId": "org-a",
  "productId": "crm", "permissionKey": "crm.customer.list" }
```

```
200  {"allowed":false,"reason":"no_grant","via":[]}
```

**Grant** — **Access Management / Group Memberships → `POST /groups/add-member`**, as `user-keti`:

```json
{ "productId": "crm", "organizationId": "org-a",
  "groupId": "grp-a-crm-operators", "userId": "user-bidzina" }
```

```
204
```

**After** — the same decision request, unchanged:

```
200  {"allowed":true,"reason":"allowed","via":["assignment-a-crm-operator"]}
```

No token was reissued and nothing was refreshed. Access is not in the token: it is in the
configuration, and the next decision reads the configuration. Sending `/groups/remove-member` with
the same body returns the decision to `no_grant` just as immediately.

**Audit** — **Access Management / Audit → `POST /audit/list`** with
`{ "productId": "crm", "organizationId": "org-a", "take": 1 }`:

```json
[{
  "auditId": "audit-000002",
  "actorId": "user-keti",
  "productId": "crm",
  "organizationId": "org-a",
  "action": "group.member.added",
  "entityType": "UserGroup",
  "entityId": "grp-a-crm-operators",
  "timestampUtc": "2026-12-22T16:07:21.3192407+00:00",
  "correlationId": "0HNR08MDMCC0C:00000001",
  "previousValue": null,
  "newValue": "user-bidzina"
}]
```

`actorId` is `user-keti` because that is who the token said was asking. No request body named an
actor, and none could have.

---

## Correlation

Send a decision request with a `X-Correlation-Id` header:

```
X-Correlation-Id: manual-check-1
```

The response carries it back:

```
X-Correlation-Id: manual-check-1
```

An inbound identifier is validated before it is used — bounded length, and letters, digits, `-`,
`_`, `:` and `.` only — and replaced rather than truncated if it fails. When none arrives, the
request's own trace identifier is used.

The body-level `correlationId` field is separate and simpler: it is echoed back verbatim, so a
gateway can match a verdict to the request it asked about without parsing headers.

Every decision writes one structured log line:

```json
{
  "LogLevel": "Information",
  "Category": "Nebi.Authorization.Endpoints.Decide",
  "Message": "Decision True for user user-nino in org-a/hr on hr.employee.update (target Person:emp-a-finance-1). Reason: allowed. Via: assignment-a-hr-manager. CorrelationId: case-1.",
  "State": {
    "Allowed": true, "UserId": "user-nino", "OrganizationId": "org-a",
    "ProductId": "hr", "PermissionKey": "hr.employee.update",
    "TargetType": "Person", "TargetId": "emp-a-finance-1",
    "Reason": "allowed", "Via": "assignment-a-hr-manager", "CorrelationId": "case-1"
  }
}
```

Every field is a named property, not an interpolated string, so a log pipeline can query "every
`target_outside_scope` on `hr.employee.update` in `org-a`" without parsing prose.

---

## What is no longer here

Earlier versions of this guide walked through forwarding: start a destination product on `:5400`,
send `GET /hr/employees` through Nebi, and check what arrived. None of that exists now. Nebi does
not route product traffic, there is no `X-Nebi-Active-Organization` header, no `Proxy / …` Swagger
groups and no destination stub.

A request to a product path is simply unmatched:

```
GET /hr/employees   →  404
```

The equivalent test is now the product gateway's: it asks `POST /authz/decide` and enforces the
answer. Cases 1 to 6 above are exactly the questions it asks.

## A note on the service credential

`POST /authz/decide` is documented as anonymous and is anonymous — it carries no user identity by
design. What restricts it is `AuthorizationApi:RequiredServiceToken`, presented in
`X-Nebi-Service-Token`. It is **unset in development**, which is why every call above worked
without one. Set it in every deployed environment, and restrict the endpoint to the product
gateways at the network level as well: anything able to call it can ask what any user may do.
