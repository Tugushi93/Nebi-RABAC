/**
 * Folders 31 and 32: the configured/effective distinction, and the administrative context read.
 *
 * Both are read-only against the seed except where a folder creates and then deletes its own
 * resources, so both are safe to run repeatedly and on their own.
 */

import {
  ACCESS, PLATFORM, SEED,
  request, ctx, status, problem, schema, capture, unique,
  decide, verdict, via, viaEmpty,
} from '../lib/kit.mjs';

/** Asserts the two lists and the invariant between them. */
const lists = (configured, effective) => [
  'const access = pm.response.json();',
  `pm.test("configured is [${configured.join(', ')}]", () =>`,
  `  pm.expect([...access.configuredPermissions].sort()).to.eql(${JSON.stringify([...configured].sort())}));`,
  `pm.test("effective is [${effective.join(', ')}]", () =>`,
  `  pm.expect([...access.effectivePermissions].sort()).to.eql(${JSON.stringify([...effective].sort())}));`,
  'pm.test("effective is a subset of configured", () =>',
  '  pm.expect(access.effectivePermissions.filter((key) => !access.configuredPermissions.includes(key))).to.be.empty);',
  'pm.test("ineffective is exactly the difference", () => {',
  '  const difference = access.configuredPermissions.filter((key) => !access.effectivePermissions.includes(key));',
  '  pm.expect(access.ineffectivePermissions.map((entry) => entry.permissionKey).sort()).to.eql(difference.sort());',
  '});',
];

const ineffectiveBecause = (key, reason) => [
  `pm.test("${key} is ineffective because ${reason}", () => {`,
  `  const entry = pm.response.json().ineffectivePermissions.find((item) => item.permissionKey === "${key}");`,
  `  pm.expect(entry, "an entry for ${key}").to.not.be.undefined;`,
  `  pm.expect(entry.reason).to.eql("${reason}");`,
  '});',
];

export default function build(folder) {
  // 31 ------------------------------------------------------------------------------------------

  folder(
    '31 Configured versus effective permissions',
    'Two different questions, answered separately. Configured is what the configuration grants and ' +
      'survives a switched-off account, membership, organization or product. Effective is what is ' +
      'usable right now. Effective is always a subset of configured.\n\n' +
      'Account and membership status are owned by the identity system and have no write route, so ' +
      'those two rows are exercised against the seeded states; the transitions themselves are in ' +
      'the Reqnroll suite.',
    [
      request({
        name: 'An active member: the two lists agree',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.dualOrgCrmUser}/access`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [
          status(200),
          ...schema('summary', {
            userId: 'string', reason: 'string', userStatus: 'string', organizationStatus: 'string',
            productStatus: 'string', configuredPermissions: 'array', effectivePermissions: 'array',
            ineffectivePermissions: 'array', assignments: 'array',
          }),
          'pm.test("the context holds", () => pm.expect(summary.reason).to.eql("allowed"));',
          'pm.test("every status is reported", () => {',
          '  pm.expect(summary.userStatus).to.eql("Active");',
          '  pm.expect(summary.membershipStatus).to.eql("Active");',
          '  pm.expect(summary.organizationStatus).to.eql("Active");',
          '  pm.expect(summary.productStatus).to.eql("Active");',
          '  pm.expect(summary.isProductEnabled).to.eql(true);',
          '});',
          ...lists(
            ['crm.customer.create', 'crm.customer.list', 'crm.customer.read', 'crm.customer.update'],
            ['crm.customer.create', 'crm.customer.list', 'crm.customer.read', 'crm.customer.update']),
          'pm.test("nothing is ineffective", () => pm.expect(access.ineffectivePermissions).to.be.empty);',
        ],
      }),
      request({
        name: 'and the provenance of both lists is preserved',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.dualOrgCrmUser}/access`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [
          status(200),
          'const assignments = pm.response.json().assignments;',
          'pm.test("two assignments", () => pm.expect(assignments).to.have.lengthOf(2));',
          'pm.test("each names its group, role and keys", () => assignments.forEach((assignment) => {',
          '  pm.expect(assignment.assignmentId).to.be.a("string");',
          '  pm.expect(assignment.groupId).to.be.a("string");',
          '  pm.expect(assignment.roleId).to.be.a("string");',
          '  pm.expect(assignment.permissionKeys).to.be.an("array");',
          '  pm.expect(assignment.scopes).to.be.an("array");',
          '}));',
          'pm.test("ordered by assignment identifier", () => {',
          '  const ids = assignments.map((assignment) => assignment.assignmentId);',
          '  pm.expect(ids).to.eql([...ids].sort());',
          '});',
        ],
      }),
      request({
        name: 'A disabled account keeps its configuration and can use none of it',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.disabledUser}/access`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          'pm.test("the account is what is off", () => {',
          '  pm.expect(pm.response.json().userStatus).to.eql("Disabled");',
          '  pm.expect(pm.response.json().membershipStatus).to.eql("Active");',
          '  pm.expect(pm.response.json().reason).to.eql("user_disabled");',
          '});',
          ...lists(
            ['hr.employee.list', 'hr.employee.read', 'hr.employee.update', 'hr.profile.read',
             'hr.report.read', 'hr.vacation.approve'],
            []),
          ...ineffectiveBecause('hr.employee.update', 'user_disabled'),
          'pm.test("and the assignment beneath is intact", () =>',
          '  pm.expect(pm.response.json().assignments).to.have.lengthOf(1));',
        ],
      }),
      request({
        name: 'A seeded disabled membership reports the membership, not the account',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.hrManager}/access`,
        query: ctx(SEED.crm, SEED.orgB),
        auth: 'tokenOrgAdminB',
        tests: [
          status(200),
          'pm.test("never a member here", () => {',
          '  pm.expect(pm.response.json().userStatus).to.eql("Active");',
          '  pm.expect(pm.response.json().membershipStatus).to.eql(null);',
          '  pm.expect(pm.response.json().reason).to.eql("organization_not_a_member");',
          '});',
        ],
      }),

      // ---- standard RBAC, built and taken apart ------------------------------------------------

      request({
        name: 'Standard RBAC: a role',
        method: 'POST',
        path: `${ACCESS}/roles`,
        query: ctx(SEED.crm, SEED.orgA),
        body: { name: unique('Effective desk'), permissionKeys: ['crm.customer.read', 'crm.customer.update'] },
        tests: [status(201), ...capture('effRoleId', 'roleId')],
      }),
      request({
        name: 'a group',
        method: 'POST',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.crm, SEED.orgA),
        body: { name: unique('Effective desk') },
        tests: [status(201), ...capture('effGroupId', 'groupId')],
      }),
      request({
        name: 'the assignment',
        method: 'PUT',
        path: `${ACCESS}/groups/{{effGroupId}}/roles/{{effRoleId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(201), ...capture('effAssignmentId', 'assignmentId')],
      }),
      request({
        name: 'and the member',
        method: 'PUT',
        path: `${ACCESS}/groups/{{effGroupId}}/members/${SEED.plainUser}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'Both lists agree, because nothing is in the way',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [
          status(200),
          ...lists(['crm.customer.read', 'crm.customer.update'], ['crm.customer.read', 'crm.customer.update']),
        ],
      }),
      request({
        name: 'Revoking a permission moves both lists together',
        method: 'DELETE',
        path: `${ACCESS}/roles/{{effRoleId}}/permissions/crm.customer.update`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'the revoked key is in neither list',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(200), ...lists(['crm.customer.read'], ['crm.customer.read'])],
      }),
      request({
        name: 'Removing the group membership empties both lists',
        method: 'DELETE',
        path: `${ACCESS}/groups/{{effGroupId}}/members/${SEED.plainUser}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'and there is no configuration left to be ineffective',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(200), ...lists([], [])],
      }),

      // ---- HR scoped RBAC -----------------------------------------------------------------------

      request({
        name: 'HR scoped RBAC: a role carrying one scoped and one unscoped key',
        method: 'POST',
        path: `${ACCESS}/roles`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { name: unique('Effective HR'), permissionKeys: ['hr.employee.update', 'hr.employee.list'] },
        tests: [status(201), ...capture('effHrRoleId', 'roleId')],
      }),
      request({
        name: 'a group',
        method: 'POST',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { name: unique('Effective HR') },
        tests: [status(201), ...capture('effHrGroupId', 'groupId')],
      }),
      request({
        name: 'the assignment, with no reach yet',
        method: 'PUT',
        path: `${ACCESS}/groups/{{effHrGroupId}}/roles/{{effHrRoleId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(201), ...capture('effHrAssignmentId', 'assignmentId')],
      }),
      request({
        name: 'and the member',
        method: 'PUT',
        path: `${ACCESS}/groups/{{effHrGroupId}}/members/${SEED.plainUser}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'The scoped key is configured and has no reach, so it is not effective',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          'pm.test("the context itself is fine", () => pm.expect(pm.response.json().reason).to.eql("allowed"));',
          ...lists(['hr.employee.list', 'hr.employee.update'], ['hr.employee.list']),
          ...ineffectiveBecause('hr.employee.update', 'no_scope_row'),
        ],
      }),
      request({
        name: 'and the engine agrees, with the same reason code',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: verdict(false, 'no_scope_row'),
      }),
      request({
        name: 'Giving it a reach makes it effective',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{effHrAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: SEED.financeGroup }] },
        tests: [status(200)],
      }),
      request({
        name: 'both keys now, and the reach is visible on the assignment',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          ...lists(['hr.employee.list', 'hr.employee.update'], ['hr.employee.list', 'hr.employee.update']),
          'pm.test("the assignment carries its reach as rows", () => {',
          '  const assignment = pm.response.json().assignments.find(',
          '    (entry) => entry.assignmentId === pm.environment.get("effHrAssignmentId"));',
          '  pm.expect(assignment.scopes).to.have.lengthOf(1);',
          `  pm.expect(assignment.scopes[0].kind).to.eql("DirectoryGroup");`,
          `  pm.expect(assignment.scopes[0].value).to.eql("${SEED.financeGroup}");`,
          '});',
        ],
      }),
      request({
        name: 'Effective never means every target: the decision still refuses one outside the reach',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.itEmployee },
        }),
        tests: verdict(false, 'target_outside_scope'),
      }),

      // ---- the product switch -----------------------------------------------------------------

      request({
        name: 'Disabling the product leaves the configuration and removes the effectiveness',
        method: 'DELETE',
        path: `${PLATFORM}/organizations/${SEED.orgA}/products/${SEED.hr}`,
        auth: 'tokenPlatform',
        tests: [status(200)],
      }),
      request({
        name: 'read as the platform tier, because an organization administrator cannot administer it now',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.hr, SEED.orgA),
        auth: 'tokenPlatform',
        tests: [
          status(200),
          'pm.test("the product is healthy; the subscription is not", () => {',
          '  pm.expect(pm.response.json().productStatus).to.eql("Active");',
          '  pm.expect(pm.response.json().isProductEnabled).to.eql(false);',
          '  pm.expect(pm.response.json().reason).to.eql("product_not_enabled_for_organization");',
          '});',
          ...lists(['hr.employee.list', 'hr.employee.update'], []),
        ],
      }),
      request({
        name: 'Re-enabling it restores exactly what is configured now',
        method: 'PUT',
        path: `${PLATFORM}/organizations/${SEED.orgA}/products/${SEED.hr}`,
        auth: 'tokenPlatform',
        tests: [status(200)],
      }),
      request({
        name: 'and both lists agree again',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          ...lists(['hr.employee.list', 'hr.employee.update'], ['hr.employee.list', 'hr.employee.update']),
        ],
      }),

      // ---- several assignments -------------------------------------------------------------------

      request({
        name: 'A second assignment carrying the same key',
        method: 'POST',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { name: unique('Effective HR second') },
        tests: [status(201), ...capture('effHrSecondGroupId', 'groupId')],
      }),
      request({
        name: 'joined to the same role',
        method: 'PUT',
        path: `${ACCESS}/groups/{{effHrSecondGroupId}}/roles/{{effHrRoleId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(201)],
      }),
      request({
        name: 'with the same member',
        method: 'PUT',
        path: `${ACCESS}/groups/{{effHrSecondGroupId}}/members/${SEED.plainUser}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'The key is still named once, through two assignments',
        method: 'GET',
        path: `${ACCESS}/users/${SEED.plainUser}/access`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          ...lists(['hr.employee.list', 'hr.employee.update'], ['hr.employee.list', 'hr.employee.update']),
          'pm.test("two assignments", () => pm.expect(pm.response.json().assignments).to.have.lengthOf(2));',
        ],
      }),
      request({
        name: 'Clean up: delete the second HR group',
        method: 'DELETE',
        path: `${ACCESS}/groups/{{effHrSecondGroupId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'Clean up: delete the HR group',
        method: 'DELETE',
        path: `${ACCESS}/groups/{{effHrGroupId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'Clean up: delete the HR role',
        method: 'DELETE',
        path: `${ACCESS}/roles/{{effHrRoleId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'Clean up: delete the CRM group',
        method: 'DELETE',
        path: `${ACCESS}/groups/{{effGroupId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'Clean up: delete the CRM role',
        method: 'DELETE',
        path: `${ACCESS}/roles/{{effRoleId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
    ],
  );

  // 32 ------------------------------------------------------------------------------------------

  folder(
    '32 Access Management context and product switching',
    'The read an administrative client makes before it renders anything, and the proof that one ' +
      'token administers every enabled product.\n\n' +
      'No product is in the token. Switching product is a client concern: send a different ' +
      'productId to the same endpoints with the same token. There is no switch call, no ' +
      'server-side selected product and no per-product token, which is what lets two browser tabs ' +
      'administer two products at once.',
    [
      request({
        name: 'An organization administrator reads their context',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const context = pm.response.json();',
          `pm.test("identifies the caller", () => pm.expect(context.user.userId).to.eql("${SEED.orgAdminA}"));`,
          'pm.test("with a display name to render", () =>',
          '  pm.expect(context.user.displayName).to.be.a("string").and.not.empty);',
          `pm.test("resolves the organization from the identity", () =>`,
          `  pm.expect(context.organization.organizationId).to.eql("${SEED.orgA}"));`,
          'pm.test("an organization administrator, not a platform one", () => {',
          '  pm.expect(context.administration.isOrganizationAdmin).to.eql(true);',
          '  pm.expect(context.administration.isPlatformAdmin).to.eql(false);',
          '});',
          'pm.test("and no platform capabilities", () =>',
          '  pm.expect(context.platformCapabilities).to.eql(null));',
        ],
      }),
      request({
        name: 'The products are this organization’s business products, in a deterministic order',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const products = pm.response.json().products.map((product) => product.productId);',
          'pm.test("hr, crm and chat", () => pm.expect(products).to.eql(["chat", "crm", "hr"]));',
          'pm.test("ordered, so a client need not sort", () => pm.expect(products).to.eql([...products].sort()));',
          'pm.test("no duplicates", () => pm.expect(new Set(products).size).to.eql(products.length));',
          'pm.test("the internal access product is not a business product", () =>',
          '  pm.expect(products).to.not.include("access"));',
          'pm.test("and a globally retired product is in nobody’s switcher", () =>',
          '  pm.expect(products).to.not.include("legacy"));',
        ],
      }),
      request({
        name: 'The scoped product declares its mode and its scope kinds',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const hr = pm.response.json().products.find((product) => product.productId === "hr");',
          'pm.test("ScopedRbac", () => pm.expect(hr.authorizationMode).to.eql("ScopedRbac"));',
          'pm.test("supports scopes", () => pm.expect(hr.supportsScopes).to.eql(true));',
          'pm.test("every kind its integration accepts", () => pm.expect([...hr.supportedScopeKinds].sort()).to.eql(',
          '  ["AllBrandsOfOrganization", "Brand", "DirectoryGroup", "EveryoneInOrganization", "Person", "Self"]));',
          'pm.test("and scope management is offered", () => pm.expect(hr.capabilities.canManageScopes).to.eql(true));',
        ],
      }),
      request({
        name: 'A standard product declares no scope and offers no scope management',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const crm = pm.response.json().products.find((product) => product.productId === "crm");',
          'pm.test("StandardRbac", () => pm.expect(crm.authorizationMode).to.eql("StandardRbac"));',
          'pm.test("no scopes", () => pm.expect(crm.supportsScopes).to.eql(false));',
          'pm.test("and no kinds", () => pm.expect(crm.supportedScopeKinds).to.be.empty);',
          'pm.test("so scope management is not offered", () =>',
          '  pm.expect(crm.capabilities.canManageScopes).to.eql(false));',
          'pm.test("while everything else this administrator holds is", () => {',
          '  pm.expect(crm.capabilities.canViewDirectory).to.eql(true);',
          '  pm.expect(crm.capabilities.canManageGroups).to.eql(true);',
          '  pm.expect(crm.capabilities.canManageRoles).to.eql(true);',
          '  pm.expect(crm.capabilities.canManagePermissions).to.eql(true);',
          '  pm.expect(crm.capabilities.canManageAssignments).to.eql(true);',
          '  pm.expect(crm.capabilities.canViewAudit).to.eql(true);',
          '});',
        ],
      }),

      // ---- one token, three products -------------------------------------------------------------

      request({
        name: 'Switch to HR with the same token',
        method: 'GET',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.hr, SEED.orgA),
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          `pm.test("HR groups", () =>`,
          `  pm.expect(pm.response.json().map((group) => group.groupId)).to.include("${SEED.hrManagersA}"));`,
        ],
      }),
      request({
        name: 'Switch to CRM with the same token, nothing reissued',
        method: 'GET',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.crm, SEED.orgA),
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const groups = pm.response.json().map((group) => group.groupId);',
          `pm.test("CRM groups", () => pm.expect(groups).to.include("${SEED.crmAdminsA}"));`,
          `pm.test("and no HR group leaks in", () => pm.expect(groups).to.not.include("${SEED.hrManagersA}"));`,
        ],
      }),
      request({
        name: 'Switch to Chat with the same token',
        method: 'GET',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.chat, SEED.orgA),
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'pm.test("a chat group", () =>',
          '  pm.expect(pm.response.json().map((group) => group.groupId)).to.include("grp-a-chat-users"));',
        ],
      }),
      request({
        name: 'Back to HR: the earlier switch changed nothing',
        method: 'GET',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.hr, SEED.orgA),
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const groups = pm.response.json().map((group) => group.groupId);',
          `pm.test("HR again", () => pm.expect(groups).to.include("${SEED.hrManagersA}"));`,
          `pm.test("and still no CRM group", () => pm.expect(groups).to.not.include("${SEED.crmAdminsA}"));`,
        ],
      }),

      // ---- the platform administrator ---------------------------------------------------------------

      request({
        name: 'A platform administrator has no membership and still gets a context',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenPlatform',
        tests: [
          status(200),
          'const context = pm.response.json();',
          `pm.test("identifies the caller", () => pm.expect(context.user.userId).to.eql("${SEED.platformAdmin}"));`,
          'pm.test("platform authority", () => pm.expect(context.administration.isPlatformAdmin).to.eql(true));',
          'pm.test("no organization selected", () => pm.expect(context.organization).to.eql(null));',
          'pm.test("so no products yet", () => pm.expect(context.products).to.be.empty);',
          'pm.test("and the platform capabilities to render a selector", () => {',
          '  pm.expect(context.platformCapabilities.canManageOrganizations).to.eql(true);',
          '  pm.expect(context.platformCapabilities.canManageOrganizationProducts).to.eql(true);',
          '  pm.expect(context.platformCapabilities.canManageOrganizationAdministrators).to.eql(true);',
          '});',
        ],
      }),
      request({
        name: 'and selects an organization to get its products',
        method: 'GET',
        path: `${ACCESS}/context`,
        query: { organizationId: SEED.orgA },
        auth: 'tokenPlatform',
        tests: [
          status(200),
          'const context = pm.response.json();',
          `pm.test("the selected organization", () =>`,
          `  pm.expect(context.organization.organizationId).to.eql("${SEED.orgA}"));`,
          'pm.test("with its business products", () =>',
          '  pm.expect(context.products.map((product) => product.productId)).to.eql(["chat", "crm", "hr"]));',
          'pm.test("and administrative authority over all of it", () => {',
          '  const hr = context.products.find((product) => product.productId === "hr");',
          '  Object.keys(hr.capabilities).forEach((name) =>',
          '    pm.expect(hr.capabilities[name], name).to.eql(true));',
          '});',
        ],
      }),
      request({
        name: 'Platform authority still confers no product business permission',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.platformAdmin, organization: SEED.orgA, product: SEED.crm, key: 'crm.customer.list',
        }),
        tests: viaEmpty('organization_not_a_member'),
      }),

      // ---- refusals ------------------------------------------------------------------------------

      request({
        name: 'An ordinary user is refused',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenPlainUser',
        tests: problem(403),
      }),
      request({
        name: 'An administrator cannot select an organization they do not belong to',
        method: 'GET',
        path: `${ACCESS}/context`,
        query: { organizationId: SEED.orgB },
        auth: 'tokenOrgAdminA',
        tests: problem(403),
      }),
      request({
        name: 'An organization that does not exist is not found',
        method: 'GET',
        path: `${ACCESS}/context`,
        query: { organizationId: 'org-nowhere-{{runSuffix}}' },
        auth: 'tokenOrgAdminA',
        tests: problem(404, 'not_found'),
      }),
      request({
        name: 'An identity asserting several organizations must say which one',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenDualOrgCrmUser',
        tests: [
          ...problem(400),
          'pm.test("and says how to say it", () =>',
          '  pm.expect(JSON.stringify(problemBody)).to.include("organizationId"));',
        ],
      }),
      request({
        name: 'An unauthenticated request is refused',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: null,
        tests: [status(401)],
      }),

      // ---- configuration changes land at once --------------------------------------------------------

      request({
        name: 'Disable CRM for the organization',
        method: 'DELETE',
        path: `${PLATFORM}/organizations/${SEED.orgA}/products/${SEED.crm}`,
        auth: 'tokenPlatform',
        tests: [status(200)],
      }),
      request({
        name: 'The next context excludes it, with no token reissued',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'const products = pm.response.json().products.map((product) => product.productId);',
          'pm.test("crm is gone", () => pm.expect(products).to.not.include("crm"));',
          'pm.test("and the others remain", () => pm.expect(products).to.eql(["chat", "hr"]));',
        ],
      }),
      request({
        name: 'and the management surface agrees',
        method: 'GET',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.crm, SEED.orgA),
        auth: 'tokenOrgAdminA',
        tests: [status(409)],
      }),
      request({
        name: 'Re-enable it',
        method: 'PUT',
        path: `${PLATFORM}/organizations/${SEED.orgA}/products/${SEED.crm}`,
        auth: 'tokenPlatform',
        tests: [status(200)],
      }),
      request({
        name: 'and the next context has it back',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenOrgAdminA',
        tests: [
          status(200),
          'pm.test("all three again", () =>',
          '  pm.expect(pm.response.json().products.map((product) => product.productId)).to.eql(["chat", "crm", "hr"]));',
        ],
      }),
      request({
        name: 'with the same token still managing it',
        method: 'GET',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.crm, SEED.orgA),
        auth: 'tokenOrgAdminA',
        tests: [status(200)],
      }),

      // ---- revoking authority -------------------------------------------------------------------------

      request({
        name: 'Appoint a second administrator',
        method: 'PUT',
        path: `${PLATFORM}/organizations/${SEED.orgA}/administrators/${SEED.secondUser}`,
        auth: 'tokenPlatform',
        tests: [status(204)],
      }),
      request({
        name: 'who gets a context of their own',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenSecondUser',
        tests: [
          status(200),
          'pm.test("an organization administrator", () =>',
          '  pm.expect(pm.response.json().administration.isOrganizationAdmin).to.eql(true));',
          'pm.test("who may manage groups", () => {',
          '  const crm = pm.response.json().products.find((product) => product.productId === "crm");',
          '  pm.expect(crm.capabilities.canManageGroups).to.eql(true);',
          '});',
        ],
      }),
      request({
        name: 'Revoke it',
        method: 'DELETE',
        path: `${PLATFORM}/organizations/${SEED.orgA}/administrators/${SEED.secondUser}`,
        auth: 'tokenPlatform',
        tests: [status(204)],
      }),
      request({
        name: 'and the next context is refused, with the same token',
        method: 'GET',
        path: `${ACCESS}/context`,
        auth: 'tokenSecondUser',
        tests: problem(403),
      }),
    ],
  );
}
