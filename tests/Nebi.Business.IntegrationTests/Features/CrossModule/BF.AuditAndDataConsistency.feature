Feature: Audit and data consistency across the four products
  Every administrative write is one atomic commit: the configuration and its audit record are
  published together, so the very next read — a listing, a decision, a collection resolution, an
  administrative read or the audit itself — sees exactly the new state. Nothing here waits, polls
  or retries: each assertion follows its write immediately, and the counts are exact.

  Scenario Outline: In <product>, one sequence of writes leaves exactly one audit record per change and none for what was refused
    Given the organization administrator of "org-a" is signed in
    When a group "Audited" is created in "<product>" of "org-a" as "$group"
    Then the request answers HTTP 201
    When a group "Audited" is created in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When group "$group" is renamed to "Audited twice" in "<product>" of "org-a"
    Then the request succeeds
    When "user-bidzina" is added to group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is added to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When a custom role "Audited role" is created in "<product>" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "<key>" is attached to role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When permission "<key>" is attached to role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When permission "<foreignKey>" is attached to role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 400
    When role "$role" is assigned to group "$group" in "<product>" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When permission "<key>" is removed from role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When permission "<key>" is removed from role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When "user-bidzina" is removed from group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is removed from group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When group "$group" is deleted in "<product>" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is deleted in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is deleted in "<product>" of "org-a"
    Then the request answers HTTP 204
    When the audit of "<product>" in "org-a" is read
    Then the request succeeds
    And the audit contains exactly 1 record with action "group.created"
    And the audit contains exactly 1 record with action "group.updated"
    And the audit contains exactly 1 record with action "group.member.added"
    And the audit contains exactly 1 record with action "role.created"
    And the audit contains exactly 1 record with action "role.permission.attached"
    And the audit contains exactly 1 record with action "assignment.created"
    And the audit contains exactly 1 record with action "role.permission.removed"
    And the audit contains exactly 1 record with action "assignment.removed"
    And the audit contains exactly 1 record with action "group.member.removed"
    And the audit contains exactly 1 record with action "group.deleted"
    And the audit contains exactly 1 record with action "role.deleted"
    And the audit records an action "group.created" by "user-keti"
    And the audit targets organization "org-a"
    # The other products of the organization, and the same product of the other organization, saw nothing.
    When the audit of "<other>" in "org-a" is read
    Then the request succeeds
    And the audit contains no record with action "group.created"
    And the audit contains no record with action "role.created"
    Given the organization administrator of "org-b" is signed in
    When the audit of "<product>" in "org-b" is read
    Then the request succeeds
    And the audit contains no record with action "group.created"
    And the audit contains no record with action "role.created"

    Examples:
      | product | key                | foreignKey         | other  |
      | hr      | hr.profile.read    | crm.customer.read  | crm    |
      | tikito  | tikito.report.read | hr.profile.read    | hr     |
      | crm     | crm.customer.read  | chat.message.send  | tikito |

  Scenario: In Chat the same sequence is audited the same way, and Chat exists in org-a only
    Given the organization administrator of "org-a" is signed in
    When a group "Audited" is created in "chat" of "org-a" as "$group"
    Then the request answers HTTP 201
    When "user-bidzina" is added to group "$group" in "chat" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is added to group "$group" in "chat" of "org-a"
    Then the request is refused with HTTP 409
    When a custom role "Audited role" is created in "chat" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "chat.message.send" is attached to role "$role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is assigned to group "$group" in "chat" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When role "$role" is unassigned from group "$group" in "chat" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is deleted in "chat" of "org-a"
    Then the request answers HTTP 204
    When the audit of "chat" in "org-a" is read
    Then the request succeeds
    And the audit contains exactly 1 record with action "group.created"
    And the audit contains exactly 1 record with action "group.member.added"
    And the audit contains exactly 1 record with action "role.created"
    And the audit contains exactly 1 record with action "role.permission.attached"
    And the audit contains exactly 1 record with action "assignment.created"
    And the audit contains exactly 1 record with action "assignment.removed"
    And the audit contains exactly 1 record with action "group.deleted"
    When the audit of "hr" in "org-a" is read
    Then the audit contains no record with action "group.created"
    Given the organization administrator of "org-b" is signed in
    When the audit of "chat" in "org-b" is read
    Then the request is refused with HTTP 409

  Scenario: Scope writes are audited once each, and a write that changes nothing is not audited at all
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped audit" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$role"
    And a group "Scoped audit" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-engineering" in "hr" of "org-a"
    Then the request succeeds
    # A refused configuration: a Brand row naming another organization's brand. Nothing is written.
    When the scope of assignment "$assignment" is set to "Brand" "brand-b-1" in "hr" of "org-a"
    Then the request is refused with HTTP 400
    When the scope of assignment "$assignment" in "hr" of "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "hr" of "org-a" is removed
    Then the request answers HTTP 204
    When the audit of "hr" in "org-a" is read
    Then the request succeeds
    And the audit contains exactly 2 records with action "assignment.scope.configured"
    And the audit contains exactly 1 record with action "assignment.scope.removed"
    When the scope of assignment "$assignment" in "hr" of "org-a" is read
    Then the assignment reaches nothing

  Scenario: Every write is visible on the very next read, in every product, without waiting
    Given the organization administrator of "org-a" is signed in
    # HR: the assignment and its reach are decided on the next request.
    When a custom role "Instant HR" is created in "hr" of "org-a" as "$hrRole"
    And permission "hr.employee.read" is attached to role "$hrRole" in "hr" of "org-a"
    And a group "Instant HR" is created in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    And "user-bidzina" is added to group "$hrGroup" in "hr" of "org-a"
    And the scope of assignment "$hrAssignment" is set to "Person" "emp-a-finance-1" in "hr" of "org-a"
    And a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope lists exactly the persons "emp-a-finance-1"
    When the groups of "hr" in "org-a" are listed
    Then the listed groups include "$hrGroup"
    When the audit of "hr" in "org-a" is read
    Then the audit contains exactly 1 record with action "assignment.scope.configured"
    # Tikito: the same, over a brand.
    When a custom role "Instant Tikito" is created in "tikito" of "org-a" as "$tRole"
    And permission "tikito.ticket.read" is attached to role "$tRole" in "tikito" of "org-a"
    And a group "Instant Tikito" is created in "tikito" of "org-a" as "$tGroup"
    And role "$tRole" is assigned to group "$tGroup" in "tikito" of "org-a" as "$tAssignment"
    And "user-bidzina" is added to group "$tGroup" in "tikito" of "org-a"
    And the scope of assignment "$tAssignment" is set to "Brand" "brand-a-2" in "tikito" of "org-a"
    And a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-2"
    # Chat and CRM: held on the next request, revoked on the next request.
    When a custom role "Instant Chat" is created in "chat" of "org-a" as "$cRole"
    And permission "chat.message.send" is attached to role "$cRole" in "chat" of "org-a"
    And a group "Instant Chat" is created in "chat" of "org-a" as "$cGroup"
    And role "$cRole" is assigned to group "$cGroup" in "chat" of "org-a" as "$cAssignment"
    And "user-bidzina" is added to group "$cGroup" in "chat" of "org-a"
    And a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When "user-bidzina" is removed from group "$cGroup" in "chat" of "org-a"
    And a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a custom role "Instant CRM" is created in "crm" of "org-a" as "$crmRole"
    And permission "crm.customer.read" is attached to role "$crmRole" in "crm" of "org-a"
    And a group "Instant CRM" is created in "crm" of "org-a" as "$crmGroup"
    And role "$crmRole" is assigned to group "$crmGroup" in "crm" of "org-a" as "$crmAssignment"
    And "user-bidzina" is added to group "$crmGroup" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When permission "crm.customer.read" is removed from role "$crmRole" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # The administrative read agrees with every decision above, product by product.
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the effective permissions are "hr.employee.read"
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then the effective permissions are "tikito.ticket.read"
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then nothing is held
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then no effective permissions are held
    And the effective access reports 1 assignment

  Scenario: Platform writes are audited once each against the platform administrator, and a refused one not at all
    Given the Platform Administrator is signed in
    When a brand "Audited brand" is created in organization "org-a" for products "tikito" as "$brand"
    Then the request answers HTTP 201
    When a brand "Audited brand" is created in organization "org-a"
    Then the request is refused with HTTP 409
    When brand "$brand" is disabled in organization "org-a"
    Then the request succeeds
    When brand "$brand" is disabled in organization "org-a"
    Then the request succeeds
    When brand "$brand" is enabled in organization "org-a"
    Then the request succeeds
    When brand "$brand" is withdrawn from "tikito" in organization "org-a"
    Then the request succeeds
    When brand "$brand" is made available to "tikito" in organization "org-a"
    Then the request succeeds
    When product "tikito" is disabled for organization "org-a"
    Then the request succeeds
    When product "tikito" is disabled for organization "org-a"
    Then the request succeeds
    When product "tikito" is enabled for organization "org-a"
    Then the request succeeds
    When the platform audit is read
    Then the request succeeds
    And the audit contains exactly 1 record with action "brand.created"
    And the audit contains exactly 1 record with action "brand.disabled"
    And the audit contains exactly 1 record with action "brand.enabled"
    And the audit contains exactly 1 record with action "organization.product.brand.disabled"
    And the audit contains exactly 1 record with action "organization.product.brand.enabled"
    And the audit contains exactly 1 record with action "organization.product.disabled"
    And the audit contains exactly 1 record with action "organization.product.enabled"
    And the audit records an action "brand.created" by "user-platform"
    And the audit records an action "organization.product.disabled" by "user-platform"
