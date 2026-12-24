Feature: Assignment and effective-permission consistency
  The decision contract, held to the documented semantics on every path: allowed, reason, via and
  the correlation identifier the caller sent.

  What via means is not "the assignments this user has". It is the assignments the engine actually
  considered for this question:

    * allowed, no scope dimension   -> every assignment that carries the permission
    * allowed, scope dimension      -> the one assignment whose own scope row reached the target
    * denied before the carry step  -> nothing, because no assignment was ever consulted
    * denied at the scope step      -> every assignment that carries the permission

  These scenarios assert that contract rather than restating it, and check that what the
  effective-permission summary reports and what the engine decides cannot drift apart.

  # ---- via on the allow paths ---------------------------------------------------------------------

  Scenario: An unscoped allow names every assignment that carries the permission
    # Dato holds crm.customer.list through CRM Administrators and through CRM Operators. Both
    # carried it, so both were considered.
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then the decision is a well-formed verdict
    And access is allowed
    And the reason is "allowed"
    And the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator"

  Scenario: An unscoped allow names only the assignments that carry the permission asked about
    # The same user, one key further. Only the Administrator role carries update, so the Operator
    # assignment has no business appearing even though the user holds it.
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin"

  Scenario: A scoped allow names the one assignment whose own reach matched
    # Zura carries hr.employee.read through two assignments. Only the Viewer one has a scope row
    # that names emp-a-finance-2, so only that one is reported: an allow says which assignment
    # actually produced it, not which ones were in the running.
    When a gateway asks whether "user-zura" may "hr.employee.read" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-viewer"

  # ---- via on the deny paths ----------------------------------------------------------------------

  Scenario: A no_grant denial reports no assignment at all
    # Bidzina belongs to org-a and is in no group. There was nothing to consider.
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: A no_scope_row denial names the carrying assignments and nothing else
    # Zura holds hr.vacation.approve only through the unscoped HR Manager assignment, which has no
    # scope rows at all. The Viewer assignment has rows, but does not carry this permission, so it
    # neither helps nor appears.
    When a gateway asks whether "user-zura" may "hr.vacation.approve" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "assignment-a-hr-manager-unscoped"

  Scenario: A target_outside_scope denial names every assignment that carried the permission
    # emp-a-eng-1 is in neither the IT group nor the named person row, so both carrying
    # assignments were consulted and both came up short.
    When a gateway asks whether "user-zura" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "assignment-a-hr-manager-unscoped, assignment-a-hr-viewer"

  Scenario: A target_missing denial still names the assignments that were consulted
    # The permission is held; what is missing is the target it needs.
    When a gateway asks whether "user-zura" may "hr.employee.read" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    And the assignments considered were "assignment-a-hr-manager-unscoped, assignment-a-hr-viewer"

  Scenario: An unknown permission reports no assignment
    # The evaluation ends before any assignment is looked at, so via must be empty even for a user
    # who holds a great deal.
    When a gateway asks whether "user-dato" may "crm.customer.teleport" in "crm" of "org-a"
    Then access is denied
    And the reason is "unknown_permission"
    And no assignment is reported

  Scenario: A permission belonging to another product reports no assignment
    When a gateway asks whether "user-dato" may "hr.employee.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    And no assignment is reported

  Scenario: A context denial reports no assignment even when the user holds several
    # Dato holds two CRM assignments in org-a. Once the membership is off, none of them is
    # consulted, and via must not hint that they exist.
    When the membership of "user-dato" in "org-a" is disabled
    And a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    And no assignment is reported

    When the account of "user-dato" is disabled
    And a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is denied
    And the reason is "user_disabled"
    And no assignment is reported

  Scenario: via never names an assignment from another organization
    # Dato holds crm.customer.list in both organizations through two different assignments. Each
    # question is answered by its own organization alone.
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is allowed
    And the assignments considered were "assignment-b-crm-admin"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator"

  Scenario: via never names an assignment from another product
    # Nino holds HR assignments and a CRM one in the same organization. The CRM question sees only
    # the CRM assignment.
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-operator"
    When a gateway asks whether "user-nino" may "hr.employee.list" in "hr" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-hr-manager"

  # ---- the contract as a whole --------------------------------------------------------------------

  Scenario: The correlation identifier is echoed unchanged on an allow and on a denial
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a" with correlation "corr-allow-1"
    Then access is allowed
    And the correlation identifier is echoed as "corr-allow-1"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a" with correlation "corr-deny-1"
    Then access is denied
    And the reason is "no_grant"
    And the correlation identifier is echoed as "corr-deny-1"

  Scenario: Removing one of two carrying assignments shrinks via to the one that is left
    # The clearest statement that via is computed, not remembered.
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator"

    Given the organization administrator of "org-a" is signed in
    When role "role-a-crm-operator" is unassigned from group "grp-a-crm-operators" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin"

  Scenario: Adding an assignment that carries the permission grows via to include it
    Given the organization administrator of "org-a" is signed in
    And a custom role "Second" exists in "crm" of "org-a" with permissions "crm.customer.update" as "$role"
    And a group "Second" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-dato" is a member of group "$group" in "crm" of "org-a"

    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin, $assignment"
    # The key the new role does not carry is unaffected.
    When a gateway asks whether "user-dato" may "crm.customer.create" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin"

  Scenario: The effective-permission summary and the decision name the same assignments
    # The summary is the administrator's view and the decision is the gateway's. For an active
    # member they have to agree, or one of the two screens is lying.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective access reports 2 assignments

    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator"
    When a gateway asks whether "user-dato" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "crm.customer.create" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    # And nothing beyond the summary is allowed.
    When a gateway asks whether "user-dato" may "crm.customer.teleport" in "crm" of "org-a"
    Then access is denied
    And the reason is "unknown_permission"

  Scenario: Revoking a permission from a role moves the summary and the decision together
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read, crm.customer.update"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
