# Nebi

One deployable ASP.NET Core application, `Nebi.Api`, hosting two modules:

- **AccessManagement** — the control plane. It owns access configuration: products, groups, roles,
  the permission catalog, group membership, role assignments, scope, and the administrative audit.
- **Authorization** — the data plane. It evaluates that configuration and answers one question,
  over HTTP, at `POST /authz/decide`.

**Nebi routes nothing.** Each Nebi product runs its own API gateway with its own authorization
middleware. That middleware calls the decision endpoint and enforces the answer itself. Nebi is a
decision service beside the products, not a reverse proxy in front of them.

---

## Architecture

```
                         ┌─────────────────────────────────────────────────┐
                         │  Nebi.Api  (one Kestrel, one container)         │
                         │                                                 │
  admin client ────────▶ │  /api/access-management/...   use cases         │
                         │                    │                            │
                         │                    │ administrative             │
                         │                    │ authorization, in process  │
                         │                    ▼                            │
                         │          ┌──────────────────────────┐           │
  product gateway ─────▶ │  /authz/ │ Authorization module     │           │
   (HR, CRM, …)          │  decide  │  evaluation engine       │           │
                         │          └──────────────────────────┘           │
                         │                    │ reads                      │
                         │                    ▼                            │
                         │          access configuration store             │
                         │          (owned by AccessManagement)            │
                         └─────────────────────────────────────────────────┘

  product client ──▶ product gateway ──▶ POST /authz/decide ──▶ { allowed, reason, via }
                           │                                            │
                           └──── enforces the verdict, forwards or refuses
```

The product's gateway owns the request: it authenticates the caller, works out which permission
the route needs, asks Nebi, and either serves the request or refuses it. Nebi never sees the
product request and never forwards one.

Three properties hold the design together:

1. **Deny is the default.** Every failure path — unknown product, unknown permission, unresolvable
   organization, an engine fault — produces a refusal. No path turns a failure into an allow, and
   a gateway that cannot reach the decision endpoint is expected to fail closed.
2. **One authoritative store.** AccessManagement owns it and writes it; Authorization reads it
   through a read-only contract. There is no second copy and nothing to keep in step.
3. **Access is not in the token.** A token says who the caller is; the configuration says what
   they may do. Granting and revoking therefore take effect on the next decision, with no reissue
   and no wait for a lifetime to expire.
4. **Everything operational is owned by one organization and one product.** Groups, roles,
   role permissions, grants and scope rows all carry that pair, and every lookup is keyed on it.
   An administrator of one organization cannot read, edit or even discover another's
   configuration.

### Two administrative tiers

| Tier | Held as | Scope of authority |
|------|---------|--------------------|
| **Platform Administrator** | an explicit `PlatformAdministrator` row in the configuration | administers **every** organization without belonging to any: creates them, enables and disables their products, appoints and revokes their administrators, manages the global Default Role templates, reads the audit across all of them |
| **Organization Administrator** | the `access.*` keys through an ordinary group of the `access` product, in **one** organization | every product **enabled for** that organization: groups, membership, Custom Roles, customising their own Default Roles, assignments, HR scope, their own audit |

Platform authority is **administrative only**. The decision engine never reads the platform
table, so a Platform Administrator holds no HR, CRM or Chat permission anywhere except through an
ordinary group, like anybody else. Global management is not an authorization bypass.

The `access` product — which carries the administrative permissions themselves — is
platform-managed: an Organization Administrator asking for it is refused. That is what stops one
from appointing another, or granting themselves a key they were missing, through ordinary role
and group operations.

### Modules, not services

The two modules run in one process. AccessManagement authorizes its own administrative operations
by calling the engine directly, through `IAuthorizationDecisionService`. A loopback HTTP call
between two halves of the same process would add a socket, a serialisation round trip and a
failure mode that can fire while the process it points at is perfectly healthy.

`POST /authz/decide` is the same engine behind an HTTP contract, for callers that are genuinely
out of process — which is every product gateway.

---

## Solution structure

```
Nebi.sln
│
├── src/
│   ├── Nebi.Api/                              the deployable: composition root, Program.cs
│   │     Authentication/                      one JWT scheme for the whole application
│   │     OpenApi/                             one document, one Swagger UI
│   │     Development/                         Development Identity module (Development only)
│   │     appsettings.json appsettings.Development.json
│   │
│   └── Modules/
│       ├── AccessManagement/
│       │   ├── Nebi.AccessManagement.MockData/        shared configuration model: records, tables,
│       │   │                                          view, draft, persistence contracts, validator
│       │   ├── Platform/   Nebi.AccessManagement.Platform.{Core,Infrastructure,Presentation}
│       │   ├── HR/         Nebi.AccessManagement.HR.{Core,Infrastructure,Presentation}
│       │   ├── Tikito/     Nebi.AccessManagement.Tikito.{Core,Infrastructure,Presentation}
│       │   ├── Chat/       Nebi.AccessManagement.Chat.{Core,Infrastructure,Presentation}
│       │   └── CRM/        Nebi.AccessManagement.CRM.{Core,Infrastructure,Presentation}
│       │
│       └── Authorization/
│           └── Nebi.Authorization/                    the engine, POST /authz/decide,
│                                                      POST /authz/resolve-scope, effective permissions
│
└── tests/
    ├── AccessManagement/{Platform,HR,Tikito,Chat,CRM}/*.UnitTests   use cases, administrative security, the store
    ├── Authorization/Nebi.Authorization.UnitTests                   the engine over the real seed
    ├── Nebi.Api.IntegrationTests                                    the real host over HTTP; architecture tests
    └── Nebi.Business.IntegrationTests                               Reqnroll business scenarios over HTTP
```

`src/` is exactly the seventeen production projects: the host, the engine, the shared
`Nebi.AccessManagement.MockData` model and five modules of three projects each. There is no
gateway, no destination stub and no second host.

### `Nebi.AccessManagement.MockData`

Formerly `Nebi.AccessManagement.Core`; renamed on 2026-12-25 without any change in behaviour.
It currently includes **temporary in-memory configuration models** (entity records,
`AccessConfigurationTables`, `AccessConfigurationView`, `AccessConfigurationDraft`) and the
**persistence contracts** (`IAccessConfigurationStore`, `IAccessConfigurationReader`,
`CommitContext`, `MutationOutcome`, `AuditEntry`, `OperationResult`). The in-memory tables are a
stand-in for a persistence mechanism that has not been chosen yet. Its validation and consistency
rules (`AccessConfigurationValidator`), the snapshot semantics, the atomic commit, the seed shape,
the authorization read model contract and the audit records are **not** disposable mock behaviour:
they run on seed and on every commit and are relied upon by every module and by the engine.

### Project dependency graph

```
                      Nebi.Api  (composition root; the only project that references everything)
                         │
      ┌──────────────────┼────────────────────────────────┐
      ▼                  ▼                                ▼
 <Module>.Presentation  <Module>.Infrastructure ──┐   Nebi.Authorization
      │                  │                        │        │
      └────────┬─────────┘                        │        │
               ▼                                  │        │
     <Module>.Core                                │        │
               │                                  │        │
               ▼                                  │        │
  Nebi.AccessManagement.MockData ◀────────────────┼────────┘
                                                  │   (PublicContracts read model only)
                                                  └──▶ Nebi.Authorization
                                                       (administrative authorization, in process)
```

| From | To | Why |
|------|----|-----|
| `Nebi.Api` | every module project | composition root |
| `<Module>.Presentation` | `<Module>.Core` | maps HTTP to use cases |
| `<Module>.Infrastructure` | `<Module>.Core` | implements its ports |
| `<Module>.Infrastructure` | `Nebi.Authorization` | the control plane authorises its own operations with the data plane |
| `<Module>.Core` | `Nebi.AccessManagement.MockData` | records, draft, view, write port |
| `Nebi.Authorization` | `Nebi.AccessManagement.MockData` | reads configuration through the public read contract |
| `Nebi.AccessManagement.MockData` | *nothing* | references no module and not the engine |

Acyclic: the only edges between modules are `Authorization → MockData` and
`<Module>.Infrastructure → Authorization`. `MockData` references neither, so the two cannot close a
loop. No product module references another product module. `ProjectBoundaryTests` and
`ModuleBoundaryTests` assert all of this, so a stray project reference fails a test rather than
being discovered when the modules need separating.

---

## Inside `Nebi.Authorization`

One class library, and after the gateway was removed there is very little of it:

```
Nebi.Authorization/
  Common/
    CorrelationIdMiddleware.cs   reads or mints the identifier, echoes it, scopes the log
    Errors/DecisionReasonCodes.cs
  Configuration/    ConfigurationSections, ObservabilityOptions
  Features/
    Decide/         DecideHandler, ScopeEvaluator, the engine read model,
                    IAccessConfigurationReadPort, IAuthorizationDecisionService
    GetEffectivePermissions/
  DataAccess/       AccessManagementReadAdapter  (the cross-module read seam)
  Endpoints/        POST /authz/decide
  DependencyInjection.cs   the module's single entry point: what to register, what to map
```

What used to sit here — `Proxy/Middleware`, `Proxy/Resolvers`, `Proxy/Routing`,
`Proxy/Forwarding`, the product catalog, the endpoint permission manifest, the identity-forwarding
transform — is gone. Resolving which product and which permission a request needs is now the
product gateway's job, because only the product knows its own routes.

`DataAccess/AccessManagementReadAdapter` is the only place in the module that knows
AccessManagement exists. The engine depends on its own port and its own read model.

---

## Request pipeline

```
Nebi.Api pipeline
  UseExceptionHandler            problem details
  UseNebiCorrelationId           every request carries an identifier, in and out
  UseSwaggerUI                   Development only, before routing
  UseRouting
  UseAuthentication              one JWT scheme
  UseAuthorization
  ├── /api/access-management/...   AccessManagement use cases (each checks an access.* permission)
  ├── /authz/decide                the decision endpoint (service credential, not a user token)
  ├── /dev/users, /dev/token       Development Identity (Development + flag + loopback)
  ├── /openapi, /swagger           Development only
  └── /health/live, /health/ready
```

There is no proxy pipeline and no fallback route. An unmatched path gets Kestrel's ordinary 404.

Correlation runs at application level rather than inside a sub-pipeline, because every surface
here is now a first-class endpoint: an administrative call deserves an identifier as much as a
decision does.

### Authorization decision flow

```
product gateway                                    Nebi
---------------                                    ----
authenticate the caller
work out the permission the route needs
work out the target, if the permission is scoped
        │
        │  POST /authz/decide
        │  { userId, organizationId, productId, permissionKey,
        │    correlationId?, target?: { type, id } }
        ▼
                                             1 user exists and is active
                                             2 organization exists, active, user is a member
                                             3 product exists and is active platform-wide
                                            3b product is ENABLED FOR THIS ORGANIZATION
                                             4 permission exists, active, owned by the product
                                             5 groups of the user in THIS org and product
                                             6 roles held by those groups, owned by the same
                                               organization and product as the group
                                             7 permissions carried by those roles
                                             8 scope rows of the grants that carry the key
        ◀─────────────────────────────────── 200 { allowed, reason, correlationId, via }
        │
        ▼
allowed       -> serve the request
not allowed   -> refuse, using `reason` to say why
non-200       -> a dependency failure, not a verdict: fail closed
```

A malformed request is answered **400**, never `allowed: false`. A missing or wrong service
credential is answered **401**. Neither is a decision, which is what keeps "I could not ask" out
of the allow-and-deny vocabulary.

Whether a scope is evaluated is a property of the **permission**, not a strategy the caller
selects. `StandardRbac` and `ScopedRbac` are capability declarations on the product; a permission
declaring no scope dimension consults no scope row, and a request for one carries no target.

---

## Access Management API

The Access Management API is REST-shaped: **GET** reads, **POST** creates, **PUT** updates and
configures an idempotent relationship, **DELETE** removes. No `GET` takes a request body.

One rule covers the whole surface: **the context — `productId` and `organizationId` — travels in
the query string on every route, reads and writes alike.** A body, where there is one, carries
only the representation of the resource: a name, a permission set. The thing being acted on is a
route parameter, and a relationship is addressed by both of its ends.

| Method | Route | Body | Permission |
|---|---|---|---|
| `GET` | `/organizations` | — | `access.directory.read` |
| `GET` | `/products?organizationId=` | — | `access.directory.read` |
| `GET` | `/products/{productId}?organizationId=` | — | `access.directory.read` |
| `GET` | `/users?productId=&organizationId=` | — | `access.directory.read` |
| `GET` | `/users/{userId}/access?productId=&organizationId=` | — | `access.directory.read` |
| `GET` | `/groups?productId=&organizationId=` | — | `access.directory.read` |
| `GET` | `/groups/{groupId}?…` | — | `access.directory.read` |
| `POST` | `/groups?…` | `name`, `groupId?` | `access.group.manage` |
| `PUT` | `/groups/{groupId}?…` | `name` | `access.group.manage` |
| `DELETE` | `/groups/{groupId}?…` | — | `access.group.manage` |
| `GET` | `/groups/{groupId}/members?…` | — | `access.directory.read` |
| `PUT` | `/groups/{groupId}/members/{userId}?…` | — | `access.group.manage` |
| `DELETE` | `/groups/{groupId}/members/{userId}?…` | — | `access.group.manage` |
| `PUT` | `/groups/{groupId}/roles/{roleId}?…&grantId=` | — | `access.assignment.manage` |
| `DELETE` | `/groups/{groupId}/roles/{roleId}?…` | — | `access.assignment.manage` |
| `GET` | `/roles?productId=&organizationId=` | — | `access.directory.read` |
| `GET` | `/roles/{roleId}?…` | — | `access.directory.read` |
| `POST` | `/roles?…` | `name`, `roleId?`, `permissionKeys?` | `access.role.manage` |
| `PUT` | `/roles/{roleId}?…` | `name` | `access.role.manage` |
| `DELETE` | `/roles/{roleId}?…` | — | `access.role.manage` |
| `GET` | `/permissions?productId=&organizationId=` | — | `access.directory.read` |
| `PUT` | `/roles/{roleId}/permissions/{permissionKey}?…` | — | `access.permission.manage` |
| `DELETE` | `/roles/{roleId}/permissions/{permissionKey}?…` | — | `access.permission.manage` |
| `GET` | `/scopes/{grantId}?…` | — | `access.directory.read` |
| `PUT` | `/scopes/{grantId}?…` | `scopes[]` | `access.scope.manage` |
| `DELETE` | `/scopes/{grantId}?…` | — | `access.scope.manage` |
| `GET` | `/audit?productId=&organizationId=&take=` | — | `access.audit.read` |

All routes are under `/api/access-management`. `?…` is `?productId=&organizationId=`.

```http
PUT /api/access-management/groups/grp-a-crm-operators/members/user-bidzina?productId=crm&organizationId=org-a
```

A membership is a relationship between a group and a user, so it is addressed by both ends and
configured with `PUT` — which is also what makes adding an existing member harmless rather than
an error. The same shape gives a role to a group and a permission to a role.

**Two endpoints stay `POST` deliberately.** `POST /authz/decide` is not a resource retrieval —
it evaluates a question whose input is a structured document, and it must never be cached or
bookmarked. `POST /dev/token` mints a credential. Both keep their existing contracts unchanged.

**What is never in a body is who is asking.** The acting administrator comes from the
authenticated principal's `sub` claim and nothing else. A body field naming the actor would let
any caller act as any administrator and would turn the audit trail into a record of what the
caller claimed rather than of who acted.

`productId` and `organizationId` in a body are untrusted input: they say which context the caller
wants to act in. Whether they may is decided by `AccessContextGuard`, which resolves both and then
checks the actor's administrative permission in that organization. Naming a product or
organization in a body grants nothing.

`ProductResponse.Routable` reports whether a product has a gateway in front of it, read from
`ProxyAlignment:RoutableProducts`. It is deployment information for an administrator; nothing in
the decision path consults it. See [open decisions](#open-decisions).

### Administrative authorization

The Access Management API is protected by the access model it manages. An administrator is a user
holding an `access.*` permission through an ordinary group, role and grant in the `access`
product, in the organization the change targets. There is no Super Admin bypass and no
"authenticated means administrator" shortcut.

| Key | Covers |
|-----|--------|
| `access.directory.read` | reading products, organizations, groups, roles, permissions, users |
| `access.group.manage` | create/update/delete groups, add/remove members |
| `access.role.manage` | create/update/delete roles |
| `access.permission.manage` | attach/remove permissions on roles |
| `access.assignment.manage` | assign/remove roles on groups |
| `access.scope.manage` | configure grant scope |
| `access.audit.read` | read the administrative history |

Two self-grant guards: an administrator cannot add **themselves** to a group, and cannot assign a
role to, or configure scope on, a group they are a member of. An administrator who can grant
access can otherwise grant it to themselves, which turns the right to administer into the right
to hold everything.

A third guard sits above those: the **`access` product is platform-managed**. An Organization
Administrator asking for it — to list its roles, create a group in it, assign its roles — is
refused `403`. Without that, appointing a second administrator would be an ordinary
`groups/add-member` call.

---

## Platform API

The one authority above the organization, at **`/api/platform`**. Every route requires an active
`PlatformAdministrator` row; an Organization Administrator holding all seven `access.*` keys is
still refused `403`.

| Method | Route | What |
|---|---|---|
| `GET` | `/organizations` | every organization, with its enabled products and administrators |
| `POST` | `/organizations` | register one, enable `access` for it and provision its administrator roles, in one commit |
| `GET` | `/organizations/{id}` | one organization |
| `PUT` | `/organizations/{id}` | rename |
| `PUT` | `/organizations/{id}/status` | enable or disable |
| `GET` | `/organizations/{id}/products` | every product with this organization's status and real availability |
| `PUT` | `/organizations/{id}/products/{productId}` | enable — idempotent, provisions Default Roles in the same commit |
| `DELETE` | `/organizations/{id}/products/{productId}` | disable — denies immediately, deletes nothing |
| `GET` | `/organizations/{id}/administrators` | who administers it |
| `PUT` | `/organizations/{id}/administrators/{userId}` | appoint an existing active member |
| `DELETE` | `/organizations/{id}/administrators/{userId}` | revoke |
| `GET` | `/role-templates?productId=` | the global Default Role catalogue |
| `GET` | `/role-templates/{templateRoleId}` | one template with its permission set |
| `PUT` | `/role-templates/{templateRoleId}/permissions` | replace a template's permissions |
| `GET` | `/audit?organizationId=&productId=&take=` | the administrative history across organizations |

**One shape across both surfaces.** Platform and Access Management routes now follow the same
conventions: GET reads, POST creates, PUT updates and configures idempotent relationships, DELETE
removes, and no GET takes a body. The only deliberate exceptions are `POST /authz/decide` and
`POST /dev/token`, neither of which is a resource retrieval.

**Identity boundary.** Appointing an administrator requires a user who already exists and already
holds an active membership of the organization. Users and memberships are owned by the identity
system; this API reads them and never creates them, and says so plainly when one is missing
rather than quietly provisioning it.

**Template edits do not propagate.** Replacing a template's permissions changes what the *next*
organization receives when the product is enabled for it, and changes nothing for any
organization that already holds a copy. Propagating would reach across every tenant at once,
which is the behaviour the organization-owned role model exists to prevent.

---

## The decision endpoint

```http
POST /authz/decide
X-Nebi-Service-Token: {the configured service credential}
Content-Type: application/json

{
  "userId": "user-nino",
  "organizationId": "org-a",
  "productId": "hr",
  "permissionKey": "hr.employee.update",
  "correlationId": "0HNQVA05G1AU2:00000001",
  "target": { "type": "Person", "id": "emp-a-finance-1" }
}
```

```json
{
  "allowed": true,
  "reason": "allowed",
  "correlationId": "0HNQVA05G1AU2:00000001",
  "via": [ "grant-a-hr-manager" ]
}
```

`userId`, `organizationId`, `productId` and `permissionKey` are required; anything missing is a
400. `target` is sent only for a permission that declares a scope dimension. `correlationId` is
echoed unchanged so a gateway can tie the verdict to the request it asked about, and `via` names
the grants an allow came through, or the grants considered for a scope denial.

| Status | Meaning for a gateway |
|---|---|
| `200` | a verdict — read `allowed` |
| `400` | the request was not a question; fix the caller |
| `401` | the service credential is missing or wrong; **not** a denial |
| anything else | a dependency failure; fail closed |

**This is a service-to-service API, not a user-facing one.** It takes a user identifier as data,
so anything that can call it can ask what any user may do. It carries no user identity and is
documented with an explicitly empty security requirement for that reason. What restricts it is
`AuthorizationApi:RequiredServiceToken`, presented in `X-Nebi-Service-Token` and compared in fixed
time. The token is **unset by default**, so a developer can run the application without
configuring anything; a deployed environment must set it *and* restrict the endpoint to the
product gateways at the network level. See [open decisions](#open-decisions).

---

## Data ownership and persistence

`AccessManagement` owns the authoritative store. `Authorization` consumes it through
`IAccessConfigurationReader`, which has exactly one method and no write surface at all.

**Concurrency.** One published view, held in a single field. Readers take it with one volatile read
and never block; whatever they hold stays valid for as long as they hold it. Writers serialise on
a lock.

**Transaction.** A commit copies the current tables into a private draft, lets the use case edit
it, validates the whole result, and only then publishes it with a single reference assignment.
Three failure points all leave the published configuration untouched: the use case can reject,
validation can refuse, an exception unwinds before the assignment. A half-applied change is not
representable.

**Visibility.** A decision that starts after a commit returns sees the new configuration; one that
started before it finishes on the old one. There is no cache to invalidate and no replication to
wait for, because both modules read this one store.

**Audit.** Every successful change writes an audit record in the same commit, so the two cannot
diverge. The administrative history is deliberately separate from authorization decision
telemetry: the first is rare and interesting individually, the second is high volume and
interesting in aggregate.

Still in memory. **This is not a production authorization database and makes no claim to represent
one** — a few dozen rows, every lookup a dictionary hit. `IAccessConfigurationStore` is the seam
for replacing it; the query that matters is `GetGrants(user, organization, product)`, which a SQL
implementation should push into one join.

---

## Running it

Requires the .NET 10 SDK. One terminal, one process:

```bash
dotnet run --project src/Nebi.Api        # http://localhost:5100
```

| URL | What |
|-----|------|
| `http://localhost:5100/swagger` | the single Swagger UI |
| `http://localhost:5100/openapi/v1.json` | the document: Access Management + the decision endpoint |
| `http://localhost:5100/health/live`, `/health/ready` | health |
| `http://localhost:5100/dev/users`, `/dev/token` | the Development Identity module (Development + explicit flag + loopback) |

### Swagger groups

| Group | Covers |
|-------|--------|
| `Development / Identity` | `GET /dev/users`, `POST /dev/token` — start here |
| `Access Management / Products · Users · Organizations · Groups · Group Memberships · Roles · Permissions · Assignments · Scopes · Audit` | the control plane, one group per business feature |
| `Authorization / Decisions` | `POST /authz/decide` |

Every operation in the document is a real endpoint with real metadata; nothing is injected by a
transformer any more. The bearer requirement is attached per operation rather than document-wide,
so the endpoints that are not user-authenticated — `/authz/decide`, `/dev/*`, health — carry an
explicitly empty `security` list. Empty is not the same as absent: absent means "whatever the
document requires", while empty states that the operation requires no scheme, which is what stops
the UI attaching a token to it.

Every requirement is built through one helper, which passes the host document to the scheme
reference. That is not decoration: a requirement is written as the *name* of a scheme declared in
components, and a reference with no document to resolve against serializes as an empty object.
The document stays valid and generation reports nothing — it simply means "requires no scheme",
and the UI stops attaching the Authorization header. `OpenApiSecurityTests` asserts the
serialized document rather than the object model, because that is the only place the difference
shows.

`/authz/decide` additionally documents `X-Nebi-Service-Token` as a header parameter, so a reader
of the document can see what actually restricts it rather than reading "anonymous" as "open".

Swagger is mapped only in the Development environment. A published description of every
administrative endpoint is not something a deployed environment should hand to anyone who can
reach it.

### Getting a token

The Development Identity module stands in for the identity provider locally. It is a module of
the one host — no second application, no second port.

Open **Development / Identity → `POST /dev/token`**, send `{ "userId": "user-keti" }`, and paste
the returned `accessToken` into the **Authorize** button. Or:

```bash
curl -s http://localhost:5100/dev/users | jq -r '.[] | "\(.userId)  \(.status)"'

TOKEN=$(curl -s -X POST http://localhost:5100/dev/token \
  -H "Content-Type: application/json" \
  -d '{"userId":"user-keti"}' | jq -r .accessToken)
```

The request carries a user identifier and **nothing else**. Claims, roles, permissions and
organization memberships are read from the access configuration through its public read contract,
never accepted from the caller, so a token cannot assert more than the configuration already says
about that user. `GET /dev/users` shows exactly what that is: every seeded user, their status, and
each membership with whether a token would carry it. There is no second list of users anywhere —
a disabled membership is listed and left out of the token.

Not an authentication bypass: the token is an ordinary signed JWT, and its issuer, audience,
lifetime and signature are validated exactly as strictly as a real one. Only the signing key
differs.

Three conditions must all hold for the endpoints to answer:

| Guard | Where |
|-------|-------|
| the environment is **Development** | checked at startup; otherwise nothing is registered or mapped |
| **`DevelopmentIdentity:Enabled`** is explicitly set | the same check; set in `appsettings.Development.json` |
| the caller is on **loopback** | per request, in the endpoints — they are anonymous, so reach is the only control left |

Switching the flag on outside Development **fails startup**, as does a `DevelopmentSigningKey`
configured in any other environment. In a deployed environment the routes do not exist at all.

A token is needed for the **Access Management** API. `POST /authz/decide` takes none — it is
called by a service, and the user it asks about is data in the body.

| User | Holds | Use it for |
|------|-------|-----------|
| `user-keti` | Access Manager in `org-a` | the Access Management groups |
| `user-nino` | HR Manager in `org-a` scoped to Finance; CRM Operator | scoped decisions |
| `user-dato` | CRM Administrator in `org-a` and `org-b` | standard RBAC decisions |
| `user-levan` | member of `org-a`, no product access | the "missing permission" cases |
| `user-mariam` | member of `org-b` only | the "not a member" case |

### Manual testing guide

A walkthrough of the decision endpoint in Swagger — allowed, missing permission, not a member of
the organization, target outside scope, scope removed, and standard RBAC — together with granting
and revoking through the Access Management API and the resulting audit trail, is in
**[`docs/swagger-testing-guide.md`](docs/swagger-testing-guide.md)**.

---

## Configuration

Deployment configuration lives with the deployable, in `src/Nebi.Api/`: `appsettings.json` with an
environment overlay. There is no proxy configuration, no product catalog file and no permission
manifest — those described routing, and Nebi no longer routes.

| Section | What |
|---|---|
| `Authentication` | authority, valid issuers and audiences, clock skew; `DevelopmentSigningKey` in Development only |
| `DevelopmentIdentity` | `Enabled`, `TokenLifetimeMinutes` — Development only, startup fails elsewhere |
| `Observability` | correlation header name, whether an inbound identifier is accepted, its maximum length |
| `AuthorizationApi` | `ServiceTokenHeaderName`, `RequiredServiceToken` — the decision endpoint's service credential |
| `ProxyAlignment` | `RoutableProducts`: which products have a gateway, reported as `ProductResponse.Routable` |

**Correlation.** An inbound identifier is accepted by default and echoed on the response, which is
what lets a product gateway's identifier appear on Nebi's log lines for the same request. It is
validated before it is used — bounded length, and letters, digits, `-`, `_`, `:` and `.` only — and
replaced rather than truncated if it fails. Turn `AcceptInboundCorrelationId` off at an untrusted
edge, where a caller could otherwise collide identifiers deliberately. When no usable identifier
arrives, the request's `TraceIdentifier` is used.

### Product onboarding

> A Platform Administrator now does steps 2 and 4 through `/api/platform`; an Organization
> Administrator cannot enable a product for their own organization.


1. Declare permission keys in product code.
2. Register the keys in the catalog, and create the roles, groups and assignments that carry them.
3. Point the product's gateway at `POST /authz/decide` and give it the service token.
4. List the product in `ProxyAlignment:RoutableProducts` so the catalog reports it as routable.

Registering a product in the catalog does **not** make it reachable, and nothing in the Access
Management API can make it reachable: whether a gateway exists is the product's deployment, not an
administrative setting here.

---

## Seed data

Deterministic and fixed. Nothing is generated or derived from the clock.

| Organization | Status | | Product | Mode | Status |
|---|---|---|---|---|---|
| `org-a` Nebi Georgia | Active | | `hr` | ScopedRbac | Active |
| `org-b` Nebi Europe | Active | | `crm` | StandardRbac | Active |
| `org-c` Nebi Archive | **Disabled** | | `chat` | StandardRbac | Active |
| | | | `legacy` | StandardRbac | **Disabled** |
| | | | `access` | StandardRbac | Active |

**Which organization may use which product** (`OrganizationProduct`):

| | `access` | `hr` | `crm` | `chat` | `legacy` |
|---|---|---|---|---|---|
| `org-a` | enabled | enabled | enabled | enabled | — |
| `org-b` | enabled | enabled | enabled | **—** | — |
| `org-c` | enabled | — | — | — | — |

Chat is deliberately enabled for `org-a` only: a product one organization has and another does
not is the case the whole relationship exists for. Asking for `chat` in `org-b` answers
`product_not_enabled_for_organization`, however complete the rest of the chain is.

The `access` product is enabled everywhere, including for the disabled `org-c`. It carries the
administrative permissions, so making it a business subscription would make administration depend
on the very thing administration is used to configure.

**Default Role templates** (global, per product — configuration, never evaluated):

| Template | Product | Permissions |
|---|---|---|
| `tmpl-hr-manager` | hr | the six HR Manager keys |
| `tmpl-hr-viewer` | hr | profile.read, employee.list, employee.read |
| `tmpl-hr-brand-reporting` | hr | brand-report.read |
| `tmpl-crm-administrator` | crm | list, read, create, update |
| `tmpl-crm-operator` | crm | list, read |
| `tmpl-chat-participant` | chat | message.read, message.send |
| `tmpl-access-organization-administrator` | access | all seven `access.*` keys |
| `tmpl-access-auditor` | access | directory.read, audit.read |

Each organization holds its **own copy** of every template of every product enabled for it:
`role-a-crm-operator` and `role-b-crm-operator` are independent rows. Customising one never
touches the other and never touches the template.

| User | Status | Memberships | Groups |
|------|--------|-------------|--------|
| `user-nino` | Active | org-a | HR Managers (A), CRM Operators (A) |
| `user-giorgi` | Active | org-a, org-b | HR Viewers (A) — **nothing in org-b** |
| `user-mariam` | Active | org-b | HR Managers (B) |
| `user-dato` | Active | org-a, org-b | CRM Admins (A), CRM Operators (A), CRM Admins (B) |
| `user-tamar` | Active | org-a | HR Managers without scope (A) |
| `user-zura` | Active | org-a | HR Managers without scope (A), HR Viewers (A) |
| `user-ilia` | Active | org-a | HR Self Service (A) — is `emp-a-it-self` |
| `user-levan` | Active | org-a, org-b (**membership disabled**) | Chat Users (A) |
| `user-ana` | **Disabled** | org-a | HR Managers dormant (A) — a full, scoped grant |
| `user-keti` | Active | org-a | **Access Managers (A)** |
| `user-vato` | Active | org-b | **Access Managers (B)** |
| `user-bidzina` | Active | org-a | none — holds no administrative permission |
| `user-rusudan`, `user-vano`, `user-mindia` | Active | org-a | the Directory Group scope cases |
| `user-nodar` | Active | org-a | none — is `emp-a-eng-lead`, a scope target with an account |
| `user-platform` | Active | **none** | **Platform Administrator** — administers every organization, holds no product permission anywhere |

Grants, roles, permissions, employees, brands and Directory Groups are written out in
`Nebi.AccessManagement.Infrastructure/Seed/AccessConfigurationSeed.cs`. The sharpest case is
**`user-zura`**: he holds `hr.employee.update` through a grant with no reach, and reaches the IT
department through a grant that cannot update. Both facts are true and together they are not a
permission anyone granted him — the decision is `no_scope_row`.

### Roles

A role belongs to **exactly one organization and one product**. `role-a-crm-operator` and
`role-b-crm-operator` are independent rows with independent permission sets; neither
organization can read, edit or discover the other's. `RoleType` distinguishes a **Default** role
(provisioned from the product template when the product was enabled, customisable, not deletable)
from a **Custom** role (created by an administrator, fully deletable once no group holds it).

### Scope

Scope hangs off the **grant**, not off the user and not off the role: the permission and the scope
row must come from the same grant, which is why holding a key through one grant and reach through
another is not a permission.

| Kind | Reach |
|---|---|
| `Person` | one named employee |
| `DirectoryGroup` | every employee in one named Directory Group |
| `EveryoneInOrganization` | every employee of the grant's organization |
| `Self` | the caller's own employee record |
| `Brand` | one named brand |
| `AllBrandsOfOrganization` | every brand of the grant's organization |

**Authorization does not own or traverse an organizational hierarchy.** An ad-hoc group, an
organizational unit, and a unit including its descendants are all the same `DirectoryGroup` row
naming a different prepared group — the directory flattens the membership before publishing it,
and the engine only ever asks "is this employee a member". For this phase the directory is
simulated by the in-memory seed; there is no separate Directory service.

---

## Testing

```bash
dotnet test
```

| Project | Covers |
|---------|--------|
| `Nebi.AccessManagement.UnitTests` | module boundaries, seed integrity, use cases, administrative security, isolation, concurrency and atomicity, audit |
| `Nebi.Authorization.UnitTests` | the evaluation engine over the real seed, no decision doubles |
| `Nebi.Api.IntegrationTests` | the real host: the Access Management API, the decision endpoint over HTTP, the Development Identity module, the generated OpenAPI document |

The integration suites drive exactly what a product gateway drives: change configuration through
the Access Management API, then ask `POST /authz/decide` what the answer is now. Nothing is
stubbed but the authentication scheme, and the Development Identity suites do not stub even that —
they send a real token at the real JWT bearer handler.

Both integration hosts build their container with `ValidateScopes` and `ValidateOnBuild` on, so a
captive dependency fails a test rather than the first person to run the application.

The test authentication scheme lives in the test projects only. A stand-in that shipped in a
production assembly would be a credential forgery endpoint waiting for a configuration mistake.

---

## Known limitations and open decisions

### Reason codes, still subject to approval

From the developer package and used with its meaning: `unknown_permission`, `no_grant`,
`target_missing`, `no_scope_row`, `target_outside_scope`, `not_self`.

**Proposed additions**, needing agreement: `unknown_user`, `user_disabled`,
`unknown_organization`, `organization_disabled`, `organization_not_a_member`, `unknown_product`,
`product_inactive`, `product_not_enabled_for_organization`, `permission_product_mismatch`.

`product_not_enabled_for_organization` is deliberately distinct from the two codes it sits
between: `product_inactive` means the product is retired platform-wide, `no_grant` means the user
holds nothing in it, and this one means the product is healthy and the user may well hold a
complete grant — what is missing is the organization's subscription, which only a Platform
Administrator can restore. A gateway operator needs to tell the three apart.

The package rejects an unknown or disabled user
before its engine runs, as a 401 from the identity layer, so it never needed codes for them; here
the caller is a product gateway that has already authenticated the user, and a transport error
would be read as a dependency failure — wrong for what is in fact a definite "no".

Also absent: `BrandGroup` scope rows, and the `NotSelf` endpoint attribute (the reason code is
defined, nothing produces it).

### Development-only assumptions

- The development signing key is a shared secret in a committed file. Anyone with the repository
  can mint a token a Development-mode instance will accept. The application refuses to start with
  one configured elsewhere.
- Nothing uses TLS locally.
- `AuthorizationApi:RequiredServiceToken` is unset by default, so a local `POST /authz/decide`
  answers anyone who can reach the port.
- The seed is development and test data. A deployed environment must start from a real store.

None of this is a production control, and none of it should be carried forward.

### The decision endpoint's trust boundary

The service token is a shared secret compared in fixed time. It identifies "a caller who was given
the secret", not *which* gateway is calling, and it does not survive being logged by an
intermediary. It is a floor, not a design: mutual TLS or a signed, short-lived service credential
is what this should become, alongside a network restriction that keeps the endpoint off any
general-purpose network. **Neither is implemented.**

Note also that `POST /authz/decide` is anonymous to ASP.NET Core — it carries no user identity by
design — so if the service token is left unset, the endpoint is open to anyone who can reach it.

### Open decisions

| # | Decision |
|---|----------|
| 1 | **Nebi Identity integration** — issuer, audience, claim names, reference tokens. The `Authentication` section is placeholder. |
| 2 | **Service-to-service authentication** — gateway → Nebi. A shared token is the current floor; mTLS or a signed credential is the intended answer. |
| 3 | **The eight proposed reason codes.** |
| 4 | **Delegated administration.** What is enforced today: the actor holds the permission, in the `access` product, in the target organization, plus the self-grant guards. Per-product delegation and resource ownership beyond that are **not** implemented and the full model is not agreed. This is a restricted development policy. |
| 5 | **Revocation latency** — a disabled user is caught on the next decision today; a cached decision layer in a gateway would reintroduce the gap, and whether gateways may cache a verdict is not decided. |
| 6 | **Decision latency budget** — no performance claim is made from the in-memory store. |
| 7 | **SQL Server migration** — `IAccessConfigurationStore` is the seam. The commit path copies every table and rebuilds every index, which is what makes reads lock-free; it is also the first thing that changes. |
| 8 | **Permission catalog publication** — keys are seeded. The attribute-driven publish-at-deploy mechanism is the next step; `PermissionCatalogAlignmentTests` stands in for it. |
| 9 | **`ProductResponse.Routable` and `ProxyAlignment:RoutableProducts`** — vestigial. They described what the removed reverse proxy would route; they now describe whether a product has a gateway, which Nebi cannot verify. Kept because removing the field would change an Access Management API contract. Decide whether products should report this themselves or the field should go. |
