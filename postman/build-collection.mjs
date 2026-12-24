/**
 * Generates the Nebi Postman collection.
 *
 * The collection is generated rather than hand-maintained because it has to stay in step with the
 * domain: when an entity is renamed, one vocabulary table in lib/kit.mjs changes and every
 * request, variable and assertion follows. Hand-editing several hundred requests after a
 * refactoring is how a collection drifts away from the service it is supposed to exercise.
 *
 *   node postman/build-collection.mjs
 *
 * Writes postman/Nebi.postman_collection.json and postman/Nebi.postman_environment.json.
 *
 * Each folder is self-contained: it issues no tokens of its own (the collection pre-request
 * script does that lazily), creates whatever it needs, asserts, and deletes what it created. That
 * is what makes any single folder runnable on its own and the whole collection runnable twice in
 * a row against one running instance.
 */

import { writeFileSync, mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';

import { TOKENS, makeFolders, resetOrder } from './lib/kit.mjs';

import foundation from './folders/01-foundation.mjs';
import catalogue from './folders/02-catalogue.mjs';
import membership from './folders/03-membership.mjs';
import scope from './folders/04-scope.mjs';
import authorization from './folders/05-authorization.mjs';
import isolation from './folders/06-isolation.mjs';
import lifecycle from './folders/07-lifecycle.mjs';
import contract from './folders/08-contract.mjs';
import workflows from './folders/09-workflows.mjs';
import context from './folders/10-context.mjs';

const here = dirname(fileURLToPath(import.meta.url));

resetOrder();
const { folders, folder } = makeFolders();

for (const build of [
  foundation, catalogue, membership, scope, authorization,
  isolation, lifecycle, contract, workflows, context,
]) {
  build(folder);
}

// ---- the collection pre-request script --------------------------------------------------------
//
// Runs before every request in the collection. It gives each folder what it needs to stand on
// its own: a run-scoped suffix so two runs never collide over a name, and the tokens, fetched
// once and only if they are missing. Running folder 17 by itself therefore works exactly as if
// the whole collection had been run.

const collectionPreRequest = [
  'if (!pm.environment.get("runSuffix")) {',
  '  pm.environment.set("runSuffix", Math.random().toString(36).slice(2, 8));',
  '}',
  '',
  'const identities = {',
  ...Object.entries(TOKENS).map(([variable, userId]) => `  ${variable}: "${userId}",`),
  '};',
  '',
  'const missing = Object.keys(identities).filter((key) => !pm.environment.get(key));',
  '',
  'missing.forEach((key) => {',
  '  pm.sendRequest({',
  '    url: pm.environment.get("baseUrl") + "/dev/token",',
  '    method: "POST",',
  '    header: { "Content-Type": "application/json" },',
  '    body: { mode: "raw", raw: JSON.stringify({ userId: identities[key] }) },',
  '  }, (error, response) => {',
  '    if (!error && response.code === 200) {',
  '      pm.environment.set(key, response.json().accessToken);',
  '    }',
  '  });',
  '});',
];

// ---- write ------------------------------------------------------------------------------------

const collection = {
  info: {
    name: 'Nebi Access Control - Assignment-centric RBAC',
    description:
      'Complete business coverage against a freshly seeded Nebi.Api.\n\n' +
      'The model is Assignment-centric: User -> OrganizationMembership -> GroupMembership -> ' +
      'Group -> Assignment -> Role -> Permission, with AssignmentScope hanging off the ' +
      'assignment for the scoped product.\n\n' +
      'Every decision assertion reads `allowed` from the body. HTTP 200 from POST /authz/decide ' +
      'means the service answered, never that the answer was yes.\n\n' +
      'Every folder is self-contained: tokens are issued lazily by the collection pre-request ' +
      'script, resources are created under run-scoped names, and each folder deletes what it ' +
      'created. The collection is safe to run repeatedly against one instance, and any single ' +
      'folder can be run on its own.\n\n' +
      'Two things this API deliberately does not offer, and which therefore cannot be exercised ' +
      'here: the status of a user account and the status of an organization membership are both ' +
      'owned by the identity system. Folders 24 and 25 cover what the API can observe of them.',
    schema: 'https://schema.getpostman.com/json/collection/v2.1.0/collection.json',
  },
  item: folders,
  event: [{ listen: 'prerequest', script: { type: 'text/javascript', exec: collectionPreRequest } }],
  variable: [{ key: 'baseUrl', value: 'http://localhost:5100' }],
};

/** Every environment variable the collection writes. Exported empty: never with a live token. */
const variables = [
  'runSuffix',
  ...Object.keys(TOKENS),
  'lifecycleOrgId', 'emptyRoleId', 'customRoleId', 'groupFolderId',
  'uniqueGroupId', 'uniqueHrGroupId', 'uniqueBGroupId', 'supportGroupId', 'reusedGroupId',
  'memberGroupId', 'memberRoleId', 'memberAssignmentId',
  'assignGroupId', 'assignRoleId', 'assignSecondRoleId', 'assignmentId', 'secondAssignmentId',
  'scopeGroupId', 'scopeRoleId', 'scopeAssignmentId',
  'rowsGroupId', 'rowsRoleId', 'rowsAssignmentId',
  'modGroupId', 'modRoleId', 'modAssignmentId',
  'validGroupId', 'validRoleId', 'validAssignmentId',
  'chainGroupId', 'chainRoleId', 'chainAssignmentId',
  'hrChainGroupId', 'hrChainRoleId', 'hrChainAssignmentId',
  'inhGroupId', 'inhSecondGroupId', 'inhReaderRoleId', 'inhCreatorRoleId',
  'inhReadAssignmentId', 'inhCreateAssignmentId',
  'sharedRoleId', 'sharedGroupAId', 'sharedGroupBId', 'sharedAssignmentAId', 'sharedAssignmentBId',
  'revokeGroupId', 'revokeRoleId', 'revokeAssignmentId', 'revokeSecondGroupId', 'revokeSecondAssignmentId',
  'invCarryGroupId', 'invCarryRoleId', 'invCarryAssignmentId',
  'invReachGroupId', 'invReachRoleId', 'invReachAssignmentId',
  'invBothGroupId', 'invBothRoleId', 'invBothAssignmentId',
  'isoGroupAId', 'isoRoleAId', 'isoAssignmentAId', 'isoGroupBId', 'isoRoleBId', 'isoAssignmentBId',
  'prodHrGroupId', 'prodHrRoleId', 'prodHrAssignmentId', 'prodCrmGroupId', 'prodCrmRoleId', 'prodCrmAssignmentId',
  'adminGroupId', 'adminRoleId', 'adminAssignmentId',
  'adminLifecycleOrgId',
  'idemGroupId', 'idemRoleId', 'idemAssignmentId',
  'auditGroupId', 'auditRoleId', 'auditAssignmentId',
  'wfaRoleId', 'wfaGroupId', 'wfaAssignmentId',
  'wfbRoleId', 'wfbGroupId', 'wfbAssignmentId',
  'wfcRoleAId', 'wfcGroupAId', 'wfcAssignmentAId', 'wfcRoleBId', 'wfcGroupBId', 'wfcAssignmentBId',
  'wfdRoleId', 'wfdGroupId', 'wfdAssignmentId',
  'effRoleId', 'effGroupId', 'effAssignmentId',
  'effHrRoleId', 'effHrGroupId', 'effHrAssignmentId', 'effHrSecondGroupId',
];

const environment = {
  name: 'Nebi local',
  values: [
    { key: 'baseUrl', value: 'http://localhost:5100', enabled: true },
    ...variables.map((key) => ({ key, value: '', enabled: true })),
  ],
  _postman_variable_scope: 'environment',
};

mkdirSync(here, { recursive: true });
writeFileSync(join(here, 'Nebi.postman_collection.json'), JSON.stringify(collection, null, 2) + '\n');
writeFileSync(join(here, 'Nebi.postman_environment.json'), JSON.stringify(environment, null, 2) + '\n');

const requests = folders.reduce((total, f) => total + f.item.length, 0);
const assertions = JSON.stringify(collection).split('pm.test(').length - 1;

console.log(`Wrote ${folders.length} folders, ${requests} requests, ${assertions} assertions.`);

for (const f of folders) {
  console.log(`  ${f.name}: ${f.item.length}`);
}
