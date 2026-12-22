# Nebi

One deployable ASP.NET Core application, `Nebi.Api`, hosting two modules:

- **AccessManagement** — the control plane. It owns access configuration: products, groups, roles,
  the permission catalog, group membership, role assignments, scope, and the administrative audit.
- **Authorization** — the data plane and the gateway. It evaluates that configuration, and it is
  the reverse proxy: authentication, product/organization/permission resolution, the authorization
  decision, and YARP forwarding when the decision allows.

A request that is not allowed never reaches the destination product.

---

## Architecture

```
                         ┌──────────────────────────────────────────────────────┐
                         │  Nebi.Api  (one Kestrel, one container, one pipeline) │
                         │                                                      │
  admin client ────────▶ │  /api/access-management/...  use cases              │
                         │                    │                                 │
                         │                    │ administrative authorization    │
                         │                    ▼                                 │
                         │              ┌───────────────────────────────┐       │
                         │              │ Authorization module          │       │
                         │              │  evaluation engine            │       │
                         │              └───────────────────────────────┘       │
                         │                    ▲                                 │
                         │                    │ in-process decision             │
                         │                    │                                 │
  product client ──────▶ │  /hr/... /crm/...  proxy pipeline ──▶ YARP forwarder │ ──▶ product API
                         │                    │                                 │
                         │                    └── denied ──▶ 400/401/403/503    │
                         └──────────────────────────────────────────────────────┘
                                              │ reads
                                              ▼
                                   access configuration store
                                   (owned by AccessManagement)
```

Three properties hold the design together:

1. **Deny is the default.** Every failure path — unknown product, missing permission metadata,
   unresolvable organization, an engine fault — stops the request. No path turns a failure into an
   allow.
2. **One authoritative store.** AccessManagement owns it and writes it; Authorization reads it
   through a read-only contract. There is no second copy and nothing to keep in step.
3. **Trust comes from the server side.** The product comes from matched route metadata; the user
   comes from a signed token. Neither can be chosen by the caller.

### Modules, not services

The two modules run in one process. The gateway obtains decisions through
`IAuthorizationDecisionProvider`, which the host implements as a direct call into the engine. A
loopback HTTP call between two halves of the same process would add a socket, a serialisation
round trip and a failure mode that can fire while the process it points at is perfectly healthy.

The interface is what keeps that a deployment choice rather than a design one: if Authorization
later becomes its own service, an HTTP implementation replaces the in-process one and no
middleware, handler or test above it changes.

---

## Solution structure

```
Nebi.sln
│
├── src/
│   ├── Nebi.Api/                              the deployable: composition root, Program.cs
│   │     Authentication/                      one JWT scheme for the whole application
│   │     Gateway/                             InProcessAuthorizationDecisionProvider
│   │     OpenApi/                             one document, one Swagger UI
│   │     Development/                         Development Identity module (Development only)
│   │     Startup/                             product catalog vs proxy routing report
│   │     products.json reverseproxy.json permissions.json appsettings.json
│   │
│   ├── Modules/
│   │   ├── AccessManagement/
│   │   │   ├── Nebi.AccessManagement.Core/            domain + vertical-slice use cases
│   │   │   ├── Nebi.AccessManagement.Infrastructure/  the store, audit, admin authorizer, seed
│   │   │   └── Nebi.AccessManagement.Presentation/    HTTP endpoints
│   │   │
│   │   └── Authorization/
│   │       └── Nebi.Authorization/                    engine + gateway + forwarding
│   │
│   └── Nebi.DevProducts/                      development-only destination product stub
│
└── tests/
    ├── Nebi.AccessManagement.UnitTests/
    ├── Nebi.Authorization.UnitTests/              the engine
    ├── Nebi.Authorization.Proxy.UnitTests/        the gateway
    ├── Nebi.Authorization.Proxy.IntegrationTests/ gateway + forwarding, on the real host
    └── Nebi.Api.IntegrationTests/                 admin-to-decision-to-forward scenarios
```

**Five production projects.** `Nebi.DevProducts` is development and testing infrastructure and is
not one of them.

### Project dependency graph

```
                      Nebi.Api  (composition root; the only project that references everything)
                         │
      ┌──────────────────┼────────────────────────────────┐
      ▼                  ▼                                ▼
AccessManagement   AccessManagement                 Nebi.Authorization
 .Presentation      .Infrastructure ──────┐              │
      │                  │                │              │
      └────────┬─────────┘                │              │
               ▼                          │              │
      AccessManagement.Core ◀──────────────┼──────────────┘
                                           │        (public read contract only)
                                           └──▶ Nebi.Authorization
                                                (administrative authorization, in process)
```

Edges, stated plainly:

| From | To | Why |
|------|----|-----|
| `Nebi.Api` | all four module projects | composition root |
| `AccessManagement.Presentation` | `AccessManagement.Core` | maps HTTP to use cases |
| `AccessManagement.Infrastructure` | `AccessManagement.Core` | implements its ports |
| `AccessManagement.Infrastructure` | `Nebi.Authorization` | the control plane authorises its own operations with the data plane |
| `Nebi.Authorization` | `AccessManagement.Core` | reads configuration through the public read contract |
| `AccessManagement.Core` | *nothing* | Core references neither Presentation, Infrastructure, nor the other module |

Acyclic: the only edges between modules are `Authorization → AccessManagement.Core` and
`AccessManagement.Infrastructure → Authorization`. `AccessManagement.Core` references neither, so
the two cannot close a loop. `ModuleBoundaryTests` asserts all of this by reflection, so a stray
project reference fails a test rather than being discovered when the modules need separating.

---

## Inside `Nebi.Authorization`

One class library, organised by **what each part is for** rather than by what kind of class it
contains:

```
Nebi.Authorization/
  Common/
    Identity/       user id and organization membership from JWT claims
    Errors/         reason codes, decision reason codes, the problem response writer
    Extensions/     HttpContext helpers (proxy request context, matched route)
  Configuration/    options, snapshot factories, startup validation
  Features/
    Decide/         DecideHandler, ScopeEvaluator, the decision contract, the engine read model,
                    IAccessConfigurationReadPort, IAuthorizationDecisionService
    GetEffectivePermissions/
  Proxy/
    Middleware/     correlation, inbound header sanitizer, the gate, exception handler,
                    ProxyRequestContext
    Resolvers/      product resolution, permission resolution
    Routing/        Product, ProductCatalog, permission manifest, manifest entry + match
    Forwarding/     identity forwarding transform
    (root)          AuthorizationHandler, IAuthorizationHandler, IAuthorizationDecisionProvider,
                    AuthorizationRequest — transport-side preparation of a decision
  DataAccess/       AccessManagementReadAdapter  (the cross-module read seam)
  Endpoints/        POST /authz/decide
  DependencyInjection.cs   the module's single entry point: what to register, what to map
```

The earlier layout had `Abstractions/`, `Models/`, `Handlers/`, `Evaluation/` and `Middleware/`
at the top level. Those group files by their C# shape, which tells a reader nothing about why the
file exists: a decision model, a gateway request model and a routing enum all landed in `Models/`
despite belonging to three different concerns. The engine's own types now sit with the engine,
and the gateway's with the gateway.

Two rules hold the split together:

- **`Common` is for things more than one concern genuinely shares** — claim extraction, the error
  contract, HttpContext helpers. No authorization decision, no scope evaluation, no
  product-specific rule lives there, and there is no `Utils` or `Helpers`.
- **`DataAccess/AccessManagementReadAdapter` is the only place in the module that knows
  AccessManagement exists.** The engine depends on its own port and its own read model.

---

## Request pipeline

Proxy middleware runs **only inside the YARP pipeline**. In a single deployable that matters:
application-level proxy middleware would also wrap the Access Management API, which has its own
authorization, its own error contract and no use for an identity header sanitizer.

```
Nebi.Api pipeline
  UseExceptionHandler                       ProxyExceptionHandler for proxied requests,
                                            problem details for everything else
  UseSwaggerUI                              Development only, before routing
  UseRouting
  UseAuthentication                         one JWT scheme
  UseAuthorization
  ├── /api/access-management/...   AccessManagement use cases (each checks an access.* permission)
  ├── /authz/decide     internal decision endpoint
  ├── /dev/users, /dev/token   Development Identity (Development + flag + loopback)
  ├── /health/*         live, ready
  ├── /openapi, /swagger
  ├── MapReverseProxy ──┬── correlation
  │                     ├── inbound header sanitizer    strips client-supplied X-Nebi-*
  │                     ├── authorization               the gate: product → public? → principal →
  │                     │                               user → organization → permission →
  │                     │                               decision → allow or refuse
  │                     └── YARP forwarder
  └── MapFallback       one 404 shape for anything no route matched
```

The forwarder sits at the end of that pipeline, so a stage that does not call the next delegate
has, by construction, prevented forwarding. There is no second path to the product.

**One gate, not five.** Resolving the product, the identity, the organization and the permission
used to be four middleware components writing into a shared mutable object, with the gate
re-validating everything they wrote because it could not know whether they had run. The security
of that rested on the registration order of five classes in another file, and the re-checks
existed precisely because the compiler cannot enforce that. It is now one middleware executing
those steps as statements: a step that fails returns, so nothing later can run on context that
was never established. The resolvers are unchanged — each still owns its rule, and the gate calls
them without knowing how any of them decides anything.

**Route conflicts.** Proxy routes are catch-alls under each product's path prefix (`/hr/**`,
`/crm/**`, `/legacy/**`); the Access Management surface is under `/api`, `/authz`, `/dev`,
`/health`, `/openapi` and `/swagger`. They do not overlap, and the reverse proxy is mapped last.
An end-to-end test asserts that no `/api/...` request ever reaches the destination product.

### Authorization decision flow

```
gateway                                            engine
-------                                            ------
build AuthorizationContext
  user, organization, product, permission,
  scope requirement, correlation id
        │
        ▼
AuthorizationHandler  (one handler)
  validate required context ──────────────▶ deny, no call made
  scope required?
    no  -> context without a target
    yes -> resolve the route value
             missing -> deny target_missing, no call made
        │
        ▼
IAuthorizationDecisionProvider  (in process)
        │                                    1 user exists and is active
        │                                    2 organization exists, active, user is a member
        │                                    3 product exists and is active
        │                                    4 permission exists, active, owned by the product
        │                                    5 groups of the user in THIS org and product
        │                                    6 roles held by those groups
        │                                    7 permissions carried by those roles
        │                                    8 scope rows of the grants that carry the key
        ◀─────────────────────────────────── { allowed, reason, via }
        │
        ▼
Allowed     -> next middleware -> YARP forwards
Denied      -> 403 (or 400) with the reason code, never forwarded
Unavailable -> 503, never forwarded
```

There is **one** handler. `StandardRbac` and `ScopedRbac` are capability declarations on the
product, not a strategy selector: whether a scope is evaluated is a property of the permission.

---

## Access Management API

Every operation is **`POST /api/access-management/{feature}/{action}`** carrying one JSON body —
including the reads. The URL names the use case rather than a resource, which is what this API
is: a set of administrative operations, not a document store. There are no path parameters and no
query strings, so an operation has one input shape and adding an input to a use case does not
change its URL.

Reads are POSTs too. That costs HTTP caching, which this API does not use — an administrative
read of live access configuration is the last thing that should come from a cache — and buys one
shape for every operation.

| Action | Body | Permission |
|---|---|---|
| `products/list` | `organizationId` | `access.directory.read` |
| `products/get` | `organizationId`, `productId` | `access.directory.read` |
| `organizations/list` | *(none — decided entirely by who is asking)* | `access.directory.read` |
| `users/list` | `productId`, `organizationId` | `access.directory.read` |
| `users/get-access` | + `userId` | `access.directory.read` |
| `groups/list` | `productId`, `organizationId` | `access.directory.read` |
| `groups/get` | + `groupId` | `access.directory.read` |
| `groups/create` | + `name`, `groupId?` | `access.group.manage` |
| `groups/update` | + `groupId`, `name` | `access.group.manage` |
| `groups/delete` | + `groupId` | `access.group.manage` |
| `groups/list-members` | + `groupId` | `access.directory.read` |
| `groups/add-member` | + `groupId`, `userId` | `access.group.manage` |
| `groups/remove-member` | + `groupId`, `userId` | `access.group.manage` |
| `roles/list` | `productId`, `organizationId` | `access.directory.read` |
| `roles/get` | + `roleId` | `access.directory.read` |
| `roles/create` | + `name`, `roleId?` | `access.role.manage` |
| `roles/update` | + `roleId`, `name` | `access.role.manage` |
| `roles/delete` | + `roleId` | `access.role.manage` |
| `permissions/list` | `productId`, `organizationId` | `access.directory.read` |
| `permissions/attach-to-role` | + `roleId`, `permissionKey` | `access.permission.manage` |
| `permissions/remove-from-role` | + `roleId`, `permissionKey` | `access.permission.manage` |
| `assignments/assign-role` | + `groupId`, `roleId`, `grantId?` | `access.assignment.manage` |
| `assignments/remove-role` | + `groupId`, `roleId` | `access.assignment.manage` |
| `scopes/get` | + `grantId` | `access.directory.read` |
| `scopes/configure` | + `grantId`, `scopes[]` | `access.scope.manage` |
| `scopes/remove` | + `grantId` | `access.scope.manage` |
| `audit/list` | `productId`, `organizationId`, `take?` | `access.audit.read` |

```json
POST /api/access-management/groups/add-member

{
  "productId": "crm",
  "organizationId": "org-a",
  "groupId": "grp-a-crm-operators",
  "userId": "user-bidzina"
}
```

**What is never in a body is who is asking.** The acting administrator comes from the
authenticated principal's `sub` claim and nothing else. A body field naming the actor would let
any caller act as any administrator and would turn the audit trail into a record of what the
caller claimed rather than of who acted.

`productId` and `organizationId` in a body are untrusted input: they say which context the caller
wants to act in. Whether they may is decided by `AccessContextGuard`, which resolves both and then
checks the actor's administrative permission in that organization. Naming a product or
organization in a body grants nothing.

### Administrative authorization

The Access Management API is protected by the access model it manages. An administrator is a user
holding an `access.*` permission through an ordinary group, role and grant in the `access`
product, in the organization the change targets. There is no Super Admin bypass and no "authenticated
means administrator" shortcut.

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

**The internal decision endpoint** (`POST /authz/decide`) is for service callers, not end users:
it takes a user identifier as data, so anything able to call it can ask what any user may do.
Deployments must restrict it at the network level and set `AuthorizationApi:RequiredServiceToken`.
It is not used by the in-process gateway and exists as the contract for a future split.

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

Requires the .NET 10 SDK. Two terminals:

```bash
# the destination product stub (development only)   http://localhost:5400
dotnet run --project src/Nebi.DevProducts

# the application                                   http://localhost:5100
dotnet run --project src/Nebi.Api
```

| URL | What |
|-----|------|
| `http://localhost:5100/swagger` | the single Swagger UI |
| `http://localhost:5100/openapi/v1.json` | the document, Access Management + Authorization + Proxy routes |
| `http://localhost:5100/health/live`, `/health/ready` | health |
| `http://localhost:5100/dev/users`, `/dev/token` | the Development Identity module (Development + explicit flag + loopback) |

### Swagger groups

| Group | Covers |
|-------|--------|
| `Development / Identity` | `GET /dev/users`, `POST /dev/token` — start here |
| `Access Management / Products · Users · Organizations · Groups · Group Memberships · Roles · Permissions · Assignments · Scopes · Audit` | the control plane, one group per business feature |
| `Authorization / Decisions` | the internal decision contract |
| `Proxy / Nebi HR`, `Proxy / Nebi CRM` | the protected product routes, one group per routed product |

The proxy routes are YARP configuration, not endpoints with metadata, so nothing about them is
discovered by document generation. They are merged in by a document transformer that reads the
product catalog and the endpoint permission manifests — the same configuration that decides what
is reachable — so the description cannot drift from the routes actually served. Because those
operations are injected rather than discovered, the transformer also attaches the bearer security
requirement to them by hand; without that the Authorize button would not send a token to a proxy
route and every call from the UI would come back 401.

Every requirement is built through one helper, which passes the host document to the scheme
reference. That is not decoration: a requirement is written as the *name* of a scheme declared in
components, and a reference with no document to resolve against serializes as an empty object.
The document stays valid and generation reports nothing — it simply means "requires no scheme",
and the UI stops attaching the Authorization header. `OpenApiSecurityTests` asserts the
serialized document rather than the object model, because that is the only place the difference
shows.

Routes approved for anonymous forwarding — those declaring `Nebi.Protected: false` **and** listed
in `Forwarding:ApprovedPublicRoutes` — are documented with an explicitly empty security
requirement, so anonymity is stated rather than inferred from an absence.

Requests issued from the UI go through the whole pipeline. Nothing bypasses authorization, and
there are no stub forwarding endpoints.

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

| User | Holds | Use it for |
|------|-------|-----------|
| `user-keti` | Access Manager in `org-a` | the Access Management groups |
| `user-nino` | HR Manager in `org-a` scoped to Finance; CRM Operator | the HR proxy routes |
| `user-dato` | CRM Administrator in `org-a` and `org-b` | the CRM proxy routes |
| `user-levan` | member of `org-a`, no product access | the "missing permission" cases |

Product routes additionally need the **`X-Nebi-Active-Organization`** header (`org-a`), documented
as a parameter on every `Proxy / …` operation. Access Management routes carry the organization in
the path instead.

### Manual testing guide

A full walkthrough — unauthenticated → 401, missing permission → 403, valid permission →
forwarded, HR target outside and inside scope, granting and revoking through the Access Management
API, and the resulting audit trail — with actual recorded results, is in
**[`docs/swagger-testing-guide.md`](docs/swagger-testing-guide.md)**.

## Configuration

Deployment configuration lives with the deployable, in `src/Nebi.Api/`. Loaded once;
`reloadOnChange` is off, so two requests a second apart cannot be judged by different rules.
Environment overlays (`reverseproxy.Development.json` and friends) are loaded last.

### `products.json`

```json
{ "Products": { "hr": {
    "ProductId": "hr", "DisplayName": "Nebi HR",
    "AuthorizationMode": "ScopedRbac", "Enabled": true, "PathPrefix": "/hr" } } }
```

Validated at startup: key and `ProductId` agree and are unique; the mode is spelled out (numeric
values are rejected, because a number binds to an enum without complaint); `Enabled` is explicit;
`PathPrefix` is a literal absolute path, unique, not nested inside another's.

### `reverseproxy.json`

Standard YARP, with two metadata keys: `Nebi.ProductId` binds a route to a product, and
`Nebi.Protected: "false"` marks a route public (anything else, including absence or a typo, means
protected).

A public route must **also** be listed in `Forwarding:ApprovedPublicRoutes`. Route metadata alone
is too quiet a place to open a hole in the gate: one edited string turns a business endpoint
public and nothing about the diff looks like a security change. Startup refuses an unapproved
public route **and** an approval naming a route that is no longer public.

### `permissions.json` — the Endpoint Permission Manifest

The gateway cannot read a product's `[RequiresPermission]` attributes across a process boundary.
The manifest carries them. `RoutePattern` is **product-local**, excluding the proxy prefix, so a
product-side generator can emit it from its own routes. A protected route the manifest does not
describe is **never forwarded**.

### Cross-configuration validation

`StartupConfigurationValidator` checks what only exists between the files and throws: every route
declares a configured product; every `Match.Path` sits under its product's `PathPrefix`; every
`ClusterId` exists; every protected product has a manifest; every enabled product has a route;
public routes are approved and approvals are not stale; the organization selection header is not
also stripped as untrusted.

`ProxyAlignmentReporter` additionally reports, at startup, where the product catalog and the proxy
routing configuration disagree — a product routed but absent from the catalog answers every
decision `unknown_product`, which looks like a permissions problem rather than a configuration one.

### Product onboarding

1. Declare permission keys in product code (`[RequiresPermission("hr.employee.update")]`).
2. Add the product to `products.json`.
3. Add routes and a cluster to `reverseproxy.json` with `Nebi.ProductId` metadata.
4. Publish the manifest into `permissions.json`.
5. Register the keys in the catalog and create roles and assignments.
6. Restart.

Registering a product does **not** make it routable. Steps 2 and 3–4 are deliberately separate, so
an administrative API cannot expose a product.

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

Grants, roles, permissions, employees and brands are written out in
`Nebi.AccessManagement.Infrastructure/Seed/AccessConfigurationSeed.cs`. The sharpest case is
**`user-zura`**: he holds `hr.employee.update` through a grant with no reach, and reaches the IT
department through a grant that cannot update. Both facts are true and together they are not a
permission anyone granted him — the decision is `no_scope_row`.

---

## Testing

```bash
dotnet test
```

| Project | Covers |
|---------|--------|
| `Nebi.AccessManagement.UnitTests` | module boundaries, seed integrity, use cases, administrative security, isolation, concurrency and atomicity, audit |
| `Nebi.Authorization.UnitTests` | the evaluation engine over the real seed, no decision doubles |
| `Nebi.Authorization.Proxy.UnitTests` | the gateway: product and permission resolution, the single handler, organization context, configuration validation, the error contract |
| `Nebi.Authorization.Proxy.IntegrationTests` | the real host, real YARP, real upstream, with the decision stubbed so failure handling is testable |
| `Nebi.Api.IntegrationTests` | admin API → engine → decision → forwarding, nothing stubbed but the auth scheme |

Forwarding is never asserted from a status code alone: the destination records what arrives, so
"was it forwarded" is answered by whether the request got there.

Both integration hosts build their container with `ValidateScopes` and `ValidateOnBuild` on, so a
captive dependency fails a test rather than the first person to run the application.

The test authentication scheme lives in the test projects only. A stand-in that shipped in a
production assembly would be a credential forgery endpoint waiting for a configuration mistake.

---

## Known limitations and open decisions

### Scope variants not supported

The central design's `HolderGroup(kind)` rule — "everyone in the units I sit in, plus sub-units" —
is **not implemented**. It depends on per-person directory groups published by the group system,
which does not exist yet. `Self`, `Person`, `Department`, `EveryoneInOrganization`, `Brand` and
`AllBrandsOfOrganization` are implemented.

The design expresses "the Finance department" as a directory group of users pushed in by the group
system. This seed carries the department on the employee record instead. **It is not equivalent to
the production directory-group model** — it is a temporary stand-in. When the group system exists,
`ScopeKind.Department` becomes a group reference and the matching rule changes from "the employee's
department is X" to "the employee is a member of group X".

Also absent: `BrandGroup` scope rows, and the `NotSelf` endpoint attribute (the reason code is
defined, nothing produces it).

### Proposed reason codes, still subject to approval

From the developer package and used with its meaning: `unknown_permission`, `no_grant`,
`target_missing`, `no_scope_row`, `target_outside_scope`, `not_self`.

**Proposed additions**, needing agreement before the real service is built: `unknown_user`,
`user_disabled`, `unknown_organization`, `organization_disabled`, `organization_not_a_member`,
`unknown_product`, `product_inactive`, `permission_product_mismatch`. The package rejects an
unknown or disabled user before its engine runs, as a 401 from the identity layer, so it never
needed codes for them; here the caller is the gateway, which has already authenticated the user,
and a transport error would be read as a dependency failure and answered 503 — wrong for what is
in fact a definite "no". One deliberate deviation: `user_disabled` becomes 403, not the package's
401, because the caller presented a valid token and a fresh one would not help.

### Development-only assumptions

- The development signing key is a shared secret in a committed file. Anyone with the repository
  can mint a token a Development-mode instance will accept. The application refuses to start with
  one configured elsewhere.
- `Nebi.DevProducts` accepts anything on `localhost:5400`, including requests that never passed
  through the gateway. It is development infrastructure, not a product.
- Nothing uses TLS locally.
- The seed is development and test data. A deployed environment must start from a real store.

None of this is a production control, and none of it should be carried forward.

### Downstream trust boundary

After an Allowed decision the gateway adds `X-Nebi-User-Id`, `X-Nebi-Organization-Id`,
`X-Nebi-Product-Id`, `X-Nebi-Permission-Key`, `X-Nebi-Authorization-Mode` and `X-Correlation-Id`.
**These are context from a trusted peer, not an authorization result.** Trust that rests on a
header alone is trust in whoever can open a socket to the product. Two things are required and are
**not** implemented: products must accept connections only from the gateway, and the gateway must
authenticate itself to them (mTLS or a signed service token).

### Open decisions

| # | Decision |
|---|----------|
| 1 | **Nebi Identity integration** — issuer, audience, claim names, reference tokens. The `Authentication` section is placeholder. |
| 2 | **Service-to-service authentication** — gateway → product, and gateway → Authorization if it ever splits out. |
| 3 | **The eight proposed reason codes.** |
| 4 | **Delegated administration.** What is enforced today: the actor holds the permission, in the `access` product, in the target organization, plus the self-grant guards. Per-product delegation and resource ownership beyond that are **not** implemented and the full model is not agreed. This is a restricted development policy. |
| 5 | **Revocation latency** — a disabled user is caught on the next decision today; a cached decision layer would reintroduce the gap. |
| 6 | **Decision latency budget** — no performance claim is made from the in-memory store. |
| 7 | **SQL Server migration** — `IAccessConfigurationStore` is the seam. The commit path copies every table and rebuilds every index, which is what makes reads lock-free; it is also the first thing that changes. |
| 8 | **Permission catalog publication** — keys are seeded. The attribute-driven publish-at-deploy mechanism is the next step; `PermissionCatalogAlignmentTests` stands in for it. |
