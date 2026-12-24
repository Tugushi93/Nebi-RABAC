/** Folders 12 to 15: what an assignment reaches, and how that reach is configured and validated. */

import {
  ACCESS, SEED,
  request, ctx, status, problem, capture, unique,
  decide, verdict, via, viaExactly,
} from '../lib/kit.mjs';

/** The four requests that stand up a scoped HR assignment with one member in it. */
const scopedSetup = (label, { group, role, assignment, user = SEED.plainUser, key = 'hr.employee.update' }) => [
  request({
    name: `Set up a scoped HR role (${label})`,
    method: 'POST',
    path: `${ACCESS}/roles`,
    query: ctx(SEED.hr, SEED.orgA),
    body: { name: unique(`${label} role`), permissionKeys: [key] },
    tests: [status(201), ...capture(role, 'roleId')],
  }),
  request({
    name: `Set up the group (${label})`,
    method: 'POST',
    path: `${ACCESS}/groups`,
    query: ctx(SEED.hr, SEED.orgA),
    body: { name: unique(`${label} desk`) },
    tests: [status(201), ...capture(group, 'groupId')],
  }),
  request({
    name: `Join the role to the group (${label})`,
    method: 'PUT',
    path: `${ACCESS}/groups/{{${group}}}/roles/{{${role}}}`,
    query: ctx(SEED.hr, SEED.orgA),
    tests: [status(201), ...capture(assignment, 'assignmentId')],
  }),
  request({
    name: `Put a member in it (${label})`,
    method: 'PUT',
    path: `${ACCESS}/groups/{{${group}}}/members/${user}`,
    query: ctx(SEED.hr, SEED.orgA),
    tests: [status(204)],
  }),
];

const scopedTeardown = (label, { group, role }) => [
  request({
    name: `Clean up: delete the group (${label})`,
    method: 'DELETE',
    path: `${ACCESS}/groups/{{${group}}}`,
    query: ctx(SEED.hr, SEED.orgA),
    tests: [status(204)],
  }),
  request({
    name: `Clean up: delete the role (${label})`,
    method: 'DELETE',
    path: `${ACCESS}/roles/{{${role}}}`,
    query: ctx(SEED.hr, SEED.orgA),
    tests: [status(204)],
  }),
];

/** Configure one scope row and ask one question inside the reach and one outside it. */
const reachCase = ({ assignment, kind, value, user, key, dimension, inside, outside }) => [
  request({
    name: `Reach ${kind}${value ? ` ${value}` : ''}`,
    method: 'PUT',
    path: `${ACCESS}/scopes/{{${assignment}}}`,
    query: ctx(SEED.hr, SEED.orgA),
    body: { scopes: [{ kind, ...(value ? { value } : {}) }] },
    tests: [
      status(200),
      'pm.test("one row, as sent", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(1));',
      `pm.test("of kind ${kind}", () => pm.expect(pm.response.json().scopes[0].kind).to.eql("${kind}"));`,
      ...(value ? [`pm.test("naming ${value}", () => pm.expect(pm.response.json().scopes[0].value).to.eql("${value}"));`] : []),
    ],
  }),
  request({
    name: `${kind}: ${inside} is inside the reach`,
    method: 'POST',
    path: '/authz/decide',
    auth: null,
    body: decide({ user, organization: SEED.orgA, product: SEED.hr, key, target: { type: dimension, id: inside } }),
    tests: via(true, 'allowed', `{{${assignment}}}`),
  }),
  request({
    name: `${kind}: ${outside} is outside it`,
    method: 'POST',
    path: '/authz/decide',
    auth: null,
    body: decide({ user, organization: SEED.orgA, product: SEED.hr, key, target: { type: dimension, id: outside } }),
    tests: viaExactly(false, 'target_outside_scope', [`{{${assignment}}}`]),
  }),
];

export default function build(folder) {
  // 12 ------------------------------------------------------------------------------------------

  folder(
    '12 Assignment scope: the kinds',
    'Each supported scope kind, configured on one assignment and asked one question inside its ' +
      'reach and one outside it. Person and DirectoryGroup name a value; Self, ' +
      'EveryoneInOrganization and AllBrandsOfOrganization take their meaning from the asker and ' +
      'the assignment itself.',
    [
      ...scopedSetup('kinds', { group: 'scopeGroupId', role: 'scopeRoleId', assignment: 'scopeAssignmentId' }),
      request({
        name: 'Before any reach is configured the permission is held and reaches nobody',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: viaExactly(false, 'no_scope_row', ['{{scopeAssignmentId}}']),
      }),
      ...reachCase({
        assignment: 'scopeAssignmentId', kind: 'Person', value: SEED.financeEmployee,
        user: SEED.plainUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.financeEmployee, outside: SEED.itEmployee,
      }),
      ...reachCase({
        assignment: 'scopeAssignmentId', kind: 'DirectoryGroup', value: SEED.financeGroup,
        user: SEED.plainUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.financeEmployee2, outside: SEED.itEmployee,
      }),
      ...reachCase({
        assignment: 'scopeAssignmentId', kind: 'DirectoryGroup', value: SEED.engineeringGroup,
        user: SEED.plainUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.engEmployee, outside: SEED.platformEmployee,
      }),
      ...reachCase({
        assignment: 'scopeAssignmentId', kind: 'DirectoryGroup', value: SEED.engineeringTree,
        user: SEED.plainUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.platformEmployee, outside: SEED.financeEmployee,
      }),
      ...reachCase({
        assignment: 'scopeAssignmentId', kind: 'DirectoryGroup', value: SEED.leadershipGroup,
        user: SEED.plainUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.itEmployee, outside: SEED.engEmployee,
      }),
      ...reachCase({
        assignment: 'scopeAssignmentId', kind: 'EveryoneInOrganization', value: null,
        user: SEED.plainUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.itEmployee, outside: SEED.orgBEmployee,
      }),
      ...scopedTeardown('kinds', { group: 'scopeGroupId', role: 'scopeRoleId' }),

      // Self and the brand dimension need a different member and a different key.
      ...scopedSetup('self', { group: 'rowsGroupId', role: 'rowsRoleId', assignment: 'rowsAssignmentId', user: SEED.selfServiceUser }),
      ...reachCase({
        assignment: 'rowsAssignmentId', kind: 'Self', value: null,
        user: SEED.selfServiceUser, key: 'hr.employee.update', dimension: 'Person',
        inside: SEED.selfEmployee, outside: SEED.itEmployee,
      }),
      request({
        name: 'Self reaches nobody for a user who has no employee record',
        method: 'PUT',
        path: `${ACCESS}/groups/{{rowsGroupId}}/members/${SEED.plainUser}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'and so that user is refused every target',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.selfEmployee },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{rowsAssignmentId}}']),
      }),
      ...scopedTeardown('self', { group: 'rowsGroupId', role: 'rowsRoleId' }),

      ...scopedSetup('brands', {
        group: 'modGroupId', role: 'modRoleId', assignment: 'modAssignmentId', key: 'hr.brand-report.read',
      }),
      ...reachCase({
        assignment: 'modAssignmentId', kind: 'Brand', value: SEED.brand1,
        user: SEED.plainUser, key: 'hr.brand-report.read', dimension: 'Brand',
        inside: SEED.brand1, outside: SEED.brand2,
      }),
      ...reachCase({
        assignment: 'modAssignmentId', kind: 'AllBrandsOfOrganization', value: null,
        user: SEED.plainUser, key: 'hr.brand-report.read', dimension: 'Brand',
        inside: SEED.brand2, outside: SEED.brandB,
      }),
      ...scopedTeardown('brands', { group: 'modGroupId', role: 'modRoleId' }),
    ],
  );

  // 13 ------------------------------------------------------------------------------------------

  folder(
    '13 Assignment scope: several rows',
    'Rows add up. Two rows reach the union of the two, and a wider row alongside a narrower one ' +
      'adds nothing the wider one did not already reach.',
    [
      ...scopedSetup('rows', { group: 'rowsGroupId', role: 'rowsRoleId', assignment: 'rowsAssignmentId' }),
      request({
        name: 'Two named people',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{rowsAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'Person', value: SEED.financeEmployee }, { kind: 'Person', value: SEED.itEmployee }] },
        tests: [
          status(200),
          'pm.test("two rows", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(2));',
          'pm.test("each row has its own identifier", () => {',
          '  const ids = pm.response.json().scopes.map((s) => s.assignmentScopeId);',
          '  pm.expect(new Set(ids).size).to.eql(2);',
          '});',
        ],
      }),
      request({
        name: 'The first is reached',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: via(true, 'allowed', '{{rowsAssignmentId}}'),
      }),
      request({
        name: 'The second is reached too',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.itEmployee },
        }),
        tests: via(true, 'allowed', '{{rowsAssignmentId}}'),
      }),
      request({
        name: 'A third person is reached by neither',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee2 },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{rowsAssignmentId}}']),
      }),
      request({
        name: 'A named person alongside their own unit',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{rowsAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: {
          scopes: [
            { kind: 'DirectoryGroup', value: SEED.financeGroup },
            { kind: 'Person', value: SEED.itEmployee },
          ],
        },
        tests: [status(200), 'pm.test("two rows", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(2));'],
      }),
      request({
        name: 'The unit is reached',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee2 },
        }),
        tests: via(true, 'allowed', '{{rowsAssignmentId}}'),
      }),
      request({
        name: 'and so is the person named outside it',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.itEmployee },
        }),
        tests: via(true, 'allowed', '{{rowsAssignmentId}}'),
      }),
      request({
        name: 'and somebody in neither is still outside',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.engEmployee },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{rowsAssignmentId}}']),
      }),
      request({
        name: 'A narrow row alongside EveryoneInOrganization adds nothing',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{rowsAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: {
          scopes: [
            { kind: 'Person', value: SEED.financeEmployee },
            { kind: 'EveryoneInOrganization' },
          ],
        },
        tests: [status(200), 'pm.test("two rows", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(2));'],
      }),
      request({
        name: 'Everybody in the organization is reached',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.engEmployee },
        }),
        tests: via(true, 'allowed', '{{rowsAssignmentId}}'),
      }),
      request({
        name: 'and the wider row still stops at the organization boundary',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.orgBEmployee },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{rowsAssignmentId}}']),
      }),
      ...scopedTeardown('rows', { group: 'rowsGroupId', role: 'rowsRoleId' }),
    ],
  );

  // 14 ------------------------------------------------------------------------------------------

  folder(
    '14 Assignment scope: changing and removing it',
    'PUT replaces the whole set rather than appending to it, which is what makes a narrowing take ' +
      'effect in one commit. Removing a reach is idempotent; removing it from an assignment that ' +
      'never had one answers the same.',
    [
      ...scopedSetup('change', { group: 'modGroupId', role: 'modRoleId', assignment: 'modAssignmentId' }),
      request({
        name: 'Start wide: two units',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: {
          scopes: [
            { kind: 'DirectoryGroup', value: SEED.financeGroup },
            { kind: 'DirectoryGroup', value: SEED.itGroup },
          ],
        },
        tests: [status(200), 'pm.test("two rows", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(2));'],
      }),
      request({
        name: 'Both units are reached',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.itEmployee },
        }),
        tests: via(true, 'allowed', '{{modAssignmentId}}'),
      }),
      request({
        name: 'Narrow to one: two rows become one',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: SEED.financeGroup }] },
        tests: [
          status(200),
          'pm.test("replaced, not appended", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(1));',
          `pm.test("the one that was kept", () =>`,
          `  pm.expect(pm.response.json().scopes[0].value).to.eql("${SEED.financeGroup}"));`,
        ],
      }),
      request({
        name: 'The removed unit is out of reach immediately',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.itEmployee },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{modAssignmentId}}']),
      }),
      request({
        name: 'and the kept one still is in reach',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: via(true, 'allowed', '{{modAssignmentId}}'),
      }),
      request({
        name: 'Move it: Finance out, Engineering in',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: SEED.engineeringGroup }] },
        tests: [status(200)],
      }),
      request({
        name: 'Finance is gone',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{modAssignmentId}}']),
      }),
      request({
        name: 'Engineering is there',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.engEmployee },
        }),
        tests: via(true, 'allowed', '{{modAssignmentId}}'),
      }),
      request({
        name: 'Read the reach back',
        method: 'GET',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          'const scope = pm.response.json();',
          'pm.test("it names its assignment, group and role", () => {',
          '  pm.expect(scope.assignmentId).to.eql(pm.environment.get("modAssignmentId"));',
          '  pm.expect(scope.groupId).to.eql(pm.environment.get("modGroupId"));',
          '  pm.expect(scope.roleId).to.eql(pm.environment.get("modRoleId"));',
          '});',
          `pm.test("one row, Engineering", () => {`,
          '  pm.expect(scope.scopes).to.have.lengthOf(1);',
          `  pm.expect(scope.scopes[0].value).to.eql("${SEED.engineeringGroup}");`,
          '});',
        ],
      }),
      request({
        name: 'Remove the reach',
        method: 'DELETE',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'The permission is held and reaches nobody, which has its own reason code',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.engEmployee },
        }),
        tests: viaExactly(false, 'no_scope_row', ['{{modAssignmentId}}']),
      }),
      request({
        name: 'Removing it again answers the same',
        method: 'DELETE',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'and a third time',
        method: 'DELETE',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'The reach is still nothing',
        method: 'GET',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(200), 'pm.test("no rows", () => pm.expect(pm.response.json().scopes).to.be.empty);'],
      }),
      request({
        name: 'Replacing with an empty set leaves the same state',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [] },
        tests: [status(200), 'pm.test("no rows", () => pm.expect(pm.response.json().scopes).to.be.empty);'],
      }),
      request({
        name: 'Restoring the reach allows again',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: SEED.engineeringGroup }] },
        tests: [status(200)],
      }),
      request({
        name: 'and it is the same assignment that answers',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.engEmployee },
        }),
        tests: via(true, 'allowed', '{{modAssignmentId}}'),
      }),
      request({
        name: 'An assignment that does not exist is still not found',
        method: 'DELETE',
        path: `${ACCESS}/scopes/assignment-nobody-{{runSuffix}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: problem(404, 'not_found'),
      }),
      request({
        name: 'An assignment of another organization cannot be addressed from here',
        method: 'GET',
        path: `${ACCESS}/scopes/${SEED.hrManagerAssignmentB}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: problem(404, 'not_found'),
      }),
      request({
        name: 'Deleting the group takes the assignment and its scope rows with it',
        method: 'DELETE',
        path: `${ACCESS}/groups/{{modGroupId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'and the scope is no longer addressable',
        method: 'GET',
        path: `${ACCESS}/scopes/{{modAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: problem(404, 'not_found'),
      }),
      request({
        name: 'Clean up: delete the role',
        method: 'DELETE',
        path: `${ACCESS}/roles/{{modRoleId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [status(204)],
      }),
    ],
  );

  // 15 ------------------------------------------------------------------------------------------

  folder(
    '15 Assignment scope: validation',
    'A scope row has to name something real, of the right kind, inside this organization. The ' +
      'two refusals are deliberately different: a row whose shape is wrong is rejected before ' +
      'anything is attempted (400 validation_failed), while a row whose value names something ' +
      'that does not exist or belongs to another organization is caught by validating the whole ' +
      'resulting configuration (409 invariant_violated). Either way one bad row rejects the ' +
      'whole request and persists nothing, so a narrowing never half-applies.',
    [
      ...scopedSetup('validation', { group: 'validGroupId', role: 'validRoleId', assignment: 'validAssignmentId' }),
      request({
        name: 'Establish a known good reach first',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: SEED.financeGroup }] },
        tests: [status(200)],
      }),
      request({
        name: 'HolderGroup is not a scope kind and must stay removed',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'HolderGroup', value: SEED.hrManagersA }] },
        tests: [
          ...problem(400, 'validation_failed'),
          'pm.test("the message names the kind that was refused", () =>',
          '  pm.expect(JSON.stringify(problemBody)).to.include("HolderGroup"));',
        ],
      }),
      request({
        name: 'A directory group that does not exist is refused by the configuration invariant',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: 'dg-nowhere-{{runSuffix}}' }] },
        tests: [
          ...problem(409, 'invariant_violated'),
          'pm.test("the message names what it pointed at", () =>',
          '  pm.expect(JSON.stringify(problemBody)).to.include("does not exist"));',
        ],
      }),
      request({
        name: 'A person who does not exist is refused the same way',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'Person', value: 'emp-nobody-{{runSuffix}}' }] },
        tests: problem(409, 'invariant_violated'),
      }),
      request({
        name: 'A directory group of another organization is refused the same way',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'DirectoryGroup', value: SEED.financeGroupB }] },
        tests: problem(409, 'invariant_violated'),
      }),
      request({
        name: 'A kind that takes no value is refused when given one',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'Self', value: SEED.financeEmployee }] },
        tests: [
          ...problem(400, 'validation_failed'),
          'pm.test("the message says the kind takes no value", () =>',
          '  pm.expect(JSON.stringify(problemBody)).to.include("takes no value"));',
        ],
      }),
      request({
        name: 'A kind that requires a value is refused without one',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'Person' }] },
        tests: problem(400, 'validation_failed'),
      }),
      request({
        name: 'An invented kind is refused',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: { scopes: [{ kind: 'Galaxy', value: 'everything' }] },
        tests: problem(400, 'validation_failed'),
      }),
      request({
        name: 'One bad row among good ones rejects the whole request',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        body: {
          scopes: [
            { kind: 'DirectoryGroup', value: SEED.itGroup },
            { kind: 'Person', value: 'emp-nobody-{{runSuffix}}' },
          ],
        },
        tests: problem(409, 'invariant_violated'),
      }),
      request({
        name: 'Every refusal left the original reach exactly as it was',
        method: 'GET',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.hr, SEED.orgA),
        tests: [
          status(200),
          'pm.test("still one row", () => pm.expect(pm.response.json().scopes).to.have.lengthOf(1));',
          `pm.test("still Finance", () => pm.expect(pm.response.json().scopes[0].value).to.eql("${SEED.financeGroup}"));`,
        ],
      }),
      request({
        name: 'and the decision it governs is unchanged',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: via(true, 'allowed', '{{validAssignmentId}}'),
      }),
      request({
        name: 'and the IT row from the rejected request was never persisted',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.plainUser, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.itEmployee },
        }),
        tests: viaExactly(false, 'target_outside_scope', ['{{validAssignmentId}}']),
      }),
      request({
        name: 'A decision elsewhere was untouched by the rejected request too',
        method: 'POST',
        path: '/authz/decide',
        auth: null,
        body: decide({
          user: SEED.hrManager, organization: SEED.orgA, product: SEED.hr, key: 'hr.employee.update',
          target: { type: 'Person', id: SEED.financeEmployee },
        }),
        tests: via(true, 'allowed', SEED.hrManagerAssignmentA),
      }),
      ...scopedTeardown('validation', { group: 'validGroupId', role: 'validRoleId' }),

      request({
        name: 'Scope cannot be configured in a product that evaluates none',
        method: 'POST',
        path: `${ACCESS}/roles`,
        query: ctx(SEED.crm, SEED.orgA),
        body: { name: unique('Unscopeable'), permissionKeys: ['crm.customer.read'] },
        tests: [status(201), ...capture('validRoleId', 'roleId')],
      }),
      request({
        name: 'with a group and an assignment in that product',
        method: 'POST',
        path: `${ACCESS}/groups`,
        query: ctx(SEED.crm, SEED.orgA),
        body: { name: unique('Unscopeable desk') },
        tests: [status(201), ...capture('validGroupId', 'groupId')],
      }),
      request({
        name: 'joined together',
        method: 'PUT',
        path: `${ACCESS}/groups/{{validGroupId}}/roles/{{validRoleId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(201), ...capture('validAssignmentId', 'assignmentId')],
      }),
      request({
        name: 'configuring a reach on it is refused',
        method: 'PUT',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        body: { scopes: [{ kind: 'Person', value: SEED.financeEmployee }] },
        tests: [
          ...problem(400, 'validation_failed'),
          'pm.test("the message says the product evaluates no scope", () =>',
          '  pm.expect(JSON.stringify(problemBody)).to.include("evaluates no scope"));',
        ],
      }),
      request({
        name: 'and the assignment still reaches nothing',
        method: 'GET',
        path: `${ACCESS}/scopes/{{validAssignmentId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(200), 'pm.test("no rows", () => pm.expect(pm.response.json().scopes).to.be.empty);'],
      }),
      request({
        name: 'Clean up: delete the CRM group',
        method: 'DELETE',
        path: `${ACCESS}/groups/{{validGroupId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
      request({
        name: 'Clean up: delete the CRM role',
        method: 'DELETE',
        path: `${ACCESS}/roles/{{validRoleId}}`,
        query: ctx(SEED.crm, SEED.orgA),
        tests: [status(204)],
      }),
    ],
  );
}
