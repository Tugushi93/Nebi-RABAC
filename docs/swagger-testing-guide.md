# Swagger manual testing guide

Everything below runs against the real pipeline. Requests issued from the Swagger UI go through
authentication, product / organization / permission resolution, the authorization decision and the
YARP forwarder exactly as any other request does. There is no bypass and no stub endpoint.

**Swagger UI: http://localhost:5100/swagger**

---

## 1. Start the two processes

```bash
# the destination product, so forwarded requests have somewhere to land
dotnet run --project src/Nebi.DevProducts      # http://localhost:5400

# the application: Access Management, Authorization and the gateway
dotnet run --project src/Nebi.Api              # http://localhost:5100
```

Swagger is mapped only when `ASPNETCORE_ENVIRONMENT=Development`. In any other environment the UI
and the document are not mapped at all, and the application refuses to start if it finds a
development signing key configured.

The same is true of the Development Identity module behind `/dev/users` and `/dev/token`, which
additionally needs `DevelopmentIdentity:Enabled` — set in `appsettings.Development.json` — and
answers only to a caller on loopback.

## 2. Get a token

Open **Development / Identity → `GET /dev/users`** first. It lists every user the access
configuration holds, with each organization membership and whether a token would carry it:

```json
{
  "userId": "user-levan",
  "displayName": "Levan Topuria",
  "status": "Active",
  "organizations": [
    { "organizationId": "org-a", "membershipStatus": "Active",   "assertedByToken": true  },
    { "organizationId": "org-b", "membershipStatus": "Disabled", "assertedByToken": false }
  ]
}
```

Then **`POST /dev/token`**, Try it out, and send:

```json
{ "userId": "user-keti" }
```

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9…",
  "tokenType": "Bearer",
  "expiresInSeconds": 3600,
  "expiresAtUtc": "2026-12-21T15:05:13.93+00:00",
  "organizations": [ "org-a" ]
}
```

Copy `accessToken` into the green **Authorize** button at the top of the page. Every group below
then sends it automatically.

By curl:

```bash
TOKEN=$(curl -s -X POST http://localhost:5100/dev/token \
  -H "Content-Type: application/json" \
  -d '{"userId":"user-keti"}' | jq -r .accessToken)
```

`userId` is the only thing the request carries. Claims, roles, permissions and organization
memberships are read from the access configuration, never accepted from the caller — sending
`"organizations": ["org-b"]` changes nothing, because there is no such input. `organizations` in
the **response** is what the configuration says, shown so you know which value the
`X-Nebi-Active-Organization` header will accept.

This is not an authentication bypass. The token is an ordinary signed JWT and its issuer,
audience, lifetime and signature are validated exactly as strictly as a real one; only the signing
key differs. The module answers only in Development, only with `DevelopmentIdentity:Enabled` set,
and only to a caller on loopback.

### Which seeded user to use

| User | Holds | Use it for |
|------|-------|-----------|
| `user-keti` | Access Manager in `org-a` | every **Access Management** group |
| `user-nino` | HR Manager in `org-a`, scoped to the **Finance** department; CRM Operator | **Proxy / Nebi HR**, and read-only CRM |
| `user-dato` | CRM Administrator in `org-a` and `org-b` | **Proxy / Nebi CRM**, including writes |
| `user-levan` | member of `org-a`, **no product access** | the "missing permission" cases |

Product routes also need the **`X-Nebi-Active-Organization`** header, which Swagger shows as a
parameter on every `Proxy / …` operation. Use `org-a`. Access Management routes do not need it —
they carry the organization in the path.

---

## 3. The seven scenarios

Actual results, executed against a running pair.

### 1 · Unauthenticated → 401

Call `GET /hr/employees` **without** pressing Authorize.

```bash
curl -i http://localhost:5100/hr/employees
```

```
401   reasonCode: unauthenticated
```

### 2 · Missing permission → 403

Authorize as **`user-levan`**, then `GET /crm/customers`.

```bash
curl -i http://localhost:5100/crm/customers \
  -H "Authorization: Bearer $LEVAN" -H "X-Nebi-Active-Organization: org-a"
```

```
403   reasonCode: no_grant
```

Nothing reaches the product. The gateway stops the request before the forwarder.

### 3 · Valid permission → forwarded

Authorize as **`user-nino`**, then `GET /hr/employees`.

```bash
curl -i http://localhost:5100/hr/employees \
  -H "Authorization: Bearer $NINO" -H "X-Nebi-Active-Organization: org-a"
```

```
200   body: {"service":"Nebi.DevProducts","path":"/employees", … }
```

The `service` field proves the request actually reached the destination product rather than being
answered by the gateway.

### 4 · HR target outside scope → 403

Still as `user-nino`. She is scoped to the **Finance** department; `emp-a-it-1` is in **IT**.

```bash
curl -i -X PUT http://localhost:5100/hr/employees/emp-a-it-1 \
  -H "Authorization: Bearer $NINO" -H "X-Nebi-Active-Organization: org-a" \
  -H "Content-Type: application/json" -d '{}'
```

```
403   reasonCode: target_outside_scope
```

She holds `hr.employee.update`. Holding the key is not reach.

### 5 · HR target inside scope → forwarded

Same permission, a Finance employee.

```bash
curl -i -X PUT http://localhost:5100/hr/employees/emp-a-finance-1 \
  -H "Authorization: Bearer $NINO" -H "X-Nebi-Active-Organization: org-a" \
  -H "Content-Type: application/json" -d '{}'
```

```
200   forwarded to Nebi.DevProducts
```

### 6 · Grant access through Access Management

Authorize as **`user-keti`**. Every call is a POST under `/api/access-management`, and every one
carries `"productId": "crm", "organizationId": "org-a"` in its body alongside the fields below.

| Step | Swagger group | Call | Body adds | Result |
|---|---|---|---|---|
| create group | Groups | `groups/create` | `"name":"CRM Readers","groupId":"grp-demo-readers"` | `201` |
| create role | Roles | `roles/create` | `"name":"CRM Reader","roleId":"role-demo-reader"` | `201` |
| attach permission | Permissions | `permissions/attach-to-role` | `"roleId":"role-demo-reader","permissionKey":"crm.customer.list"` | `204` |
| assign role | Assignments | `assignments/assign-role` | `"groupId":"grp-demo-readers","roleId":"role-demo-reader"` | `201` |
| add the user | Group Memberships | `groups/add-member` | `"groupId":"grp-demo-readers","userId":"user-levan"` | `204` |

Now repeat scenario 2 as `user-levan`:

```
200   forwarded to Nebi.DevProducts
```

The request that was refused a moment ago now reaches the product. Nothing was restarted and no
cache was cleared — the next decision simply reads the committed configuration.

### 7 · Revoke and verify

| Step | Swagger group | Call | Result |
|---|---|---|---|
| remove the user | Group Memberships | `groups/remove-member` `{"productId":"crm","organizationId":"org-a","groupId":"grp-demo-readers","userId":"user-levan"}` | `204` |

Repeat scenario 2 again:

```
403   reasonCode: no_grant
```

### Audit

**Access Management / Audit → `POST /api/access-management/audit/list`** with
`{"productId":"crm","organizationId":"org-a"}`, as `user-keti`.
Every step above appears, newest first:

```
group.member.removed      UserGroup        grp-demo-readers
group.member.added        UserGroup        grp-demo-readers
grant.created             GroupRole        grant-74ed549d33bf
role.permission.attached  RolePermission   role-demo-reader
role.created              Role             role-demo-reader
group.created             Group            grp-demo-readers
```

Each record carries the actor, product, organization, timestamp, correlation id and the previous
and new values. The audit is written in the same commit as the change it records, so the two
cannot diverge.

---

## 4. Also worth trying

**Organization isolation.** `user-giorgi` belongs to `org-a` and `org-b` but has HR groups only in
`org-a`. Mint a token for him — it comes back with both organizations, because the configuration
says he is in both — and call `GET /hr/employees` with `X-Nebi-Active-Organization: org-a`
(→ `200`) and then `org-b` (→ `403 no_grant`). Membership is not permission.

**A membership the token will not assert.** `user-levan` has a **disabled** `org-b` membership.
`GET /dev/users` shows it with `assertedByToken: false`, and his token carries only `org-a`.
Asking for `org-b` in the header is refused with `403 organization_not_a_member` — there is no
request field that could have put it in the token.

**Scope reconfiguration.** As `user-keti`, move the reach of Nino's grant:

```
POST /api/access-management/scopes/configure
{
  "productId": "hr",
  "organizationId": "org-a",
  "grantId": "grant-a-hr-manager",
  "scopes": [ { "kind": "Department", "value": "dept-a-it" } ]
}
```

Scenarios 4 and 5 then swap results: the IT employee is forwarded and the Finance employee is
refused.

**A disabled user.** `user-ana` holds a complete, correctly scoped HR Manager grant and is still
refused with `user_disabled`, because status is checked before grants.

**The internal decision API.** `Authorization / Decisions → POST /authz/decide` is the contract the
gateway uses. It is a service-to-service endpoint, not a user-facing one: it takes a user
identifier as data, so anything able to call it can ask what any user may do. The
`X-Nebi-Service-Token` header is documented on the operation; it is unset in development so the
application runs without setup, and a deployed environment must set
`AuthorizationApi:RequiredServiceToken` **and** restrict the endpoint to the gateway at the network
level. The gateway itself does not call it over HTTP — it reaches the engine in process.

---

## 5. Resetting

The store is in memory. Restart `Nebi.Api` and the seeded configuration is back at revision 1,
with every change from this guide gone.
