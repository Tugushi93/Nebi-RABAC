/**
 * The vocabulary and the request helpers every folder is built from.
 *
 * One place knows the domain terms, the route shapes and what a good assertion looks like. A
 * folder module below says what it is testing; nothing in a folder module repeats how to build a
 * request, how to read a decision, or what the seed is called.
 */

export const ACCESS = '/api/access-management';
export const PLATFORM = '/api/platform';

/**
 * Seed identifiers, from AccessConfigurationSeed. The collection reads these and never changes
 * them: everything it writes, it writes under its own run-scoped names and deletes afterwards.
 */
export const SEED = {
  platformAdmin: 'user-platform',
  orgAdminA: 'user-keti',
  orgAdminB: 'user-vato',
  plainUser: 'user-bidzina',
  secondUser: 'user-tamar',
  hrManager: 'user-nino',
  dualOrgUser: 'user-giorgi',
  dualOrgCrmUser: 'user-dato',
  disabledUser: 'user-ana',
  halfMemberUser: 'user-levan',
  selfServiceUser: 'user-ilia',
  orgBUser: 'user-mariam',
  engLead: 'user-nodar',

  orgA: 'org-a',
  orgB: 'org-b',
  orgDisabled: 'org-c',

  hr: 'hr',
  crm: 'crm',
  chat: 'chat',
  access: 'access',
  legacy: 'legacy',

  // groups
  crmAdminsA: 'grp-a-crm-admins',
  crmOperatorsA: 'grp-a-crm-operators',
  crmAdminsB: 'grp-b-crm-admins',
  hrManagersA: 'grp-a-hr-managers',
  hrViewersA: 'grp-a-hr-viewers',
  hrUnscopedA: 'grp-a-hr-managers-unscoped',

  // roles
  crmAdminRoleA: 'role-a-crm-administrator',
  crmOperatorRoleA: 'role-a-crm-operator',
  crmAdminRoleB: 'role-b-crm-administrator',
  hrManagerRoleA: 'role-a-hr-manager',
  hrViewerRoleA: 'role-a-hr-viewer',
  salesManagerRoleA: 'role-a-crm-sales-manager',

  // assignments
  hrManagerAssignmentA: 'assignment-a-hr-manager',
  hrViewerAssignmentA: 'assignment-a-hr-viewer',
  hrUnscopedAssignmentA: 'assignment-a-hr-manager-unscoped',
  hrBrandAssignmentA: 'assignment-a-hr-brand-reporting',
  crmAdminAssignmentA: 'assignment-a-crm-admin',
  crmOperatorAssignmentA: 'assignment-a-crm-operator',
  crmAdminAssignmentB: 'assignment-b-crm-admin',
  hrManagerAssignmentB: 'assignment-b-hr-manager',

  // directory
  financeGroup: 'dg-a-finance',
  itGroup: 'dg-a-it',
  engineeringGroup: 'dg-a-engineering',
  engineeringTree: 'dg-a-engineering-tree',
  leadershipGroup: 'dg-a-leadership',
  financeGroupB: 'dg-b-finance',

  financeEmployee: 'emp-a-finance-1',
  financeEmployee2: 'emp-a-finance-2',
  itEmployee: 'emp-a-it-1',
  selfEmployee: 'emp-a-it-self',
  engEmployee: 'emp-a-eng-1',
  engLeadEmployee: 'emp-a-eng-lead',
  platformEmployee: 'emp-a-platform-1',
  orgBEmployee: 'emp-b-finance-1',

  brand1: 'brand-a-1',
  brand2: 'brand-a-2',
  brandB: 'brand-b-1',

  // templates
  crmOperatorTemplate: 'tmpl-crm-operator',
  crmAdminTemplate: 'tmpl-crm-administrator',
  hrManagerTemplate: 'tmpl-hr-manager',
  chatTemplate: 'tmpl-chat-participant',
};

/** The tokens the collection issues, and who each one is. */
export const TOKENS = {
  tokenPlatform: SEED.platformAdmin,
  tokenOrgAdminA: SEED.orgAdminA,
  tokenOrgAdminB: SEED.orgAdminB,
  tokenPlainUser: SEED.plainUser,
  tokenSecondUser: SEED.secondUser,
  tokenHrManager: SEED.hrManager,
  tokenDualOrgUser: SEED.dualOrgUser,
  tokenDualOrgCrmUser: SEED.dualOrgCrmUser,
};

// ---- request construction -------------------------------------------------------------------

let order = 0;

/** Restarts the request numbering. Called once per build so a rebuild is byte-identical. */
export const resetOrder = () => { order = 0; };

/**
 * One request and its assertions.
 *
 * `auth` names the environment variable holding the bearer token; `null` sends none, which is
 * what the decision endpoint and the development token endpoint take.
 */
export function request({ name, method, path, query = {}, body, auth = 'tokenOrgAdminA', tests = [], setup = [], headers = {} }) {
  const queryEntries = Object.entries(query).map(([key, value]) => ({ key, value: String(value) }));
  const rawQuery = queryEntries.length
    ? '?' + queryEntries.map(({ key, value }) => `${key}=${value}`).join('&')
    : '';

  const events = [];
  if (setup.length) events.push({ listen: 'prerequest', script: { type: 'text/javascript', exec: setup } });
  if (tests.length) events.push({ listen: 'test', script: { type: 'text/javascript', exec: tests } });

  const header = [{ key: 'Content-Type', value: 'application/json' }];
  if (auth) header.push({ key: 'Authorization', value: `Bearer {{${auth}}}` });
  for (const [key, value] of Object.entries(headers)) header.push({ key, value });

  const item = {
    name: `${String(++order).padStart(3, '0')}. ${name}`,
    event: events,
    request: {
      method,
      header,
      url: {
        raw: `{{baseUrl}}${path}${rawQuery}`,
        host: ['{{baseUrl}}'],
        path: path.replace(/^\//, '').split('/'),
        query: queryEntries,
      },
    },
  };

  if (body !== undefined) item.request.body = { mode: 'raw', raw: JSON.stringify(body, null, 2) };

  return item;
}

/** The context every Access Management route carries in its query string. */
export const ctx = (productId, organizationId) => ({ productId, organizationId });

export const status = (code) => `pm.test("status is ${code}", () => pm.response.to.have.status(${code}));`;

/** A problem response, with its machine-readable code. */
export const problem = (code, errorCode) => [
  status(code),
  'const problemBody = pm.response.json();',
  ...(errorCode ? [`pm.test("errorCode is ${errorCode}", () => pm.expect(problemBody.errorCode).to.eql("${errorCode}"));`] : []),
  'pm.test("the problem names a title", () => pm.expect(problemBody.title).to.be.a("string").and.not.empty);',
];

/** Asserts the named properties exist on the response body, with the expected primitive types. */
export const schema = (label, fields) => [
  `const ${label} = pm.response.json();`,
  ...Object.entries(fields).map(([property, type]) =>
    type === 'array'
      ? `pm.test("${label}.${property} is an array", () => pm.expect(${label}.${property}).to.be.an("array"));`
      : `pm.test("${label}.${property} is a ${type}", () => pm.expect(${label}.${property}).to.be.a("${type}"));`),
];

// ---- decisions ------------------------------------------------------------------------------

/** The decision request body, as a product gateway sends it. */
export const decide = ({ user, organization, product, key, target, correlation }) => ({
  userId: user,
  organizationId: organization,
  productId: product,
  permissionKey: key,
  ...(target ? { target: { type: target.type, id: target.id } } : {}),
  ...(correlation ? { correlationId: correlation } : {}),
});

/**
 * Asserts a verdict.
 *
 * `allowed` is read from the body and never inferred from the status: HTTP 200 from
 * POST /authz/decide means the service answered, not that the answer was yes.
 */
export const verdict = (allowed, reason) => [
  'pm.test("the service answered", () => pm.response.to.have.status(200));',
  'const body = pm.response.json();',
  `pm.test("allowed is ${allowed}", () => pm.expect(body.allowed).to.eql(${allowed}));`,
  ...(reason ? [`pm.test("reason is ${reason}", () => pm.expect(body.reason).to.eql("${reason}"));`] : []),
  'pm.test("via is an array of strings", () => {',
  '  pm.expect(body.via).to.be.an("array");',
  '  body.via.forEach((id) => pm.expect(id).to.be.a("string"));',
  '});',
];

/** A verdict whose `via` must contain this assignment. `id` may be a {{variable}}. */
export const via = (allowed, reason, id) => [
  ...verdict(allowed, reason),
  `pm.test("via names ${id}", () => pm.expect(body.via).to.include(${literal(id)}));`,
];

/** A verdict whose `via` must be exactly this set, in any order. */
export const viaExactly = (allowed, reason, ids) => [
  ...verdict(allowed, reason),
  `pm.test("via is exactly [${ids.join(', ')}]", () => {`,
  `  const expected = [${ids.map(literal).join(', ')}].sort();`,
  '  pm.expect([...body.via].sort()).to.eql(expected);',
  '});',
];

/** A verdict that must name no assignment at all. */
export const viaEmpty = (reason) => [
  ...verdict(false, reason),
  'pm.test("no assignment was considered", () => pm.expect(body.via).to.be.an("array").that.is.empty);',
];

/** `{{variable}}` resolves at run time; anything else is a literal the generator knows. */
const literal = (id) =>
  /^\{\{.+\}\}$/.test(id) ? `pm.environment.get("${id.slice(2, -2)}")` : JSON.stringify(id);

export { literal };

// ---- capturing identifiers ------------------------------------------------------------------

/**
 * Saves an identifier the service generated.
 *
 * Nothing downstream hard-codes a created identifier: it is read from the response that created
 * it, which is also what proves the create returned one.
 */
export const capture = (variable, property) => [
  `pm.test("${property} came back", () => pm.expect(pm.response.json().${property}).to.be.a("string").and.not.empty);`,
  `pm.environment.set("${variable}", pm.response.json().${property});`,
];

/** A name unique to this run, so the collection can be run twice without colliding. */
export const unique = (label) => `${label} {{runSuffix}}`;

// ---- folders --------------------------------------------------------------------------------

export function makeFolders() {
  const folders = [];
  const folder = (name, description, items) => folders.push({ name, description, item: items.flat() });
  return { folders, folder };
}
