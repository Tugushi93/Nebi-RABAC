Feature: CRM lifecycle with sessions
  CRM is Standard RBAC: a permission is held or it is not, and there is no reach to configure.
  This is the complete CRM lifecycle through the real HTTP APIs, from a member who holds nothing
  to one who holds nothing again, with the session model around it: a CRM session authenticates
  and administers nothing, and no token is reissued for any grant or revocation.

  Scenario: CRM access from first sign-in to last revocation, in twenty-four steps
    # 1. A member of org-a opens a CRM session: authenticated, holding nothing, the token says nothing about rights.
    When a development token is requested for "user-bidzina" in "org-a" for product "crm"
    Then the request answers HTTP 200
    And the token identifies "user-bidzina"
    And the token names organization "org-a"
    And the token names product "crm"
    And the token carries no roles and no permissions

    # 2. Denied before anything is configured, with the reason a product reads as "configure something".
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When a product service resolves the scope of "user-bidzina" for "crm.customer.read" in "crm" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"

    # 3. A CRM session is a business session: the CRM administration refuses it.
    Given "user-bidzina" is signed in to "org-a" for product "crm"
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "From a CRM token" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When the access management context is read
    Then the request is refused with HTTP 403

    # 4. The administrator's session, opened once, reads the empty state.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then nothing is held

    # 5. The catalogue is CRM's alone and declares no dimension on any key.
    When the permission catalog of "crm" in "org-a" is listed
    Then the request succeeds
    And every catalog entry belongs to product "crm"
    And the permission catalog contains "crm.customer.read" with dimension "None"
    And the permission catalog contains "crm.customer.list" with dimension "None"
    And the permission catalog contains "crm.customer.create" with dimension "None"
    And the permission catalog contains "crm.customer.update" with dimension "None"
    And the permission catalog does not contain "hr.employee.list"

    # 6 to 10. Role, two permissions, group, assignment, member.
    When a custom role "Account desk" is created in "crm" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When permission "crm.customer.list" is attached to role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a group "Account desk" is created in "crm" of "org-a" as "$group"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    # Everything exists except the link to a person: still nothing.
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204

    # 11. Allowed on the very next decision, through this assignment; no token changed.
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the reason is "allowed"
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 12. A Standard RBAC key has no dimension: the collection is unscoped, and no reach can be configured.
    When a product service resolves the scope of "user-bidzina" for "crm.customer.list" in "crm" of "org-a"
    Then the scope is unscoped
    And the scope was collected from assignments "$assignment"
    When the scope of assignment "$assignment" is set to "Person" "emp-a-finance-1" in "crm" of "org-a"
    Then the request is refused with HTTP 404

    # 13. Configured and effective agree while every gate is open.
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read"
    And the effective permissions are a subset of the configured permissions
    And the effective access reports 1 assignment

    # 14. A second assignment carrying update through a second role in the same group.
    When a custom role "Account editor" is created in "crm" of "org-a" as "$editorRole"
    Then the request answers HTTP 201
    When permission "crm.customer.update" is attached to role "$editorRole" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$editorRole" is assigned to group "$group" in "crm" of "org-a" as "$editorAssignment"
    Then the request answers HTTP 201
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$editorAssignment"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.update"
    And the effective access reports 2 assignments

    # 15. The account is switched off: nothing is effective, everything stays configured, no session opens.
    When the account of "user-bidzina" is disabled
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    And no assignment is reported
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.update"
    And no effective permissions are held
    And the effective access reason is "user_disabled"
    When a development token is requested for "user-bidzina" in "org-a" for product "crm"
    Then the token is refused with reason "user_disabled"

    # 16. Switched back on: effective again, with nothing re-granted.
    When the account of "user-bidzina" is reactivated
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$editorAssignment"

    # 17. The membership is switched off: the same, for the membership's reason.
    When the membership of "user-bidzina" in "org-a" is disabled
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a development token is requested for "user-bidzina" in "org-a" for product "crm"
    Then the token is refused with reason "organization_not_a_member"
    When the membership of "user-bidzina" in "org-a" is reactivated
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # 18. CRM is switched off for the organization: configured, not effective, no session; HR is untouched.
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a development token is requested for "user-bidzina" in "org-a" for product "crm"
    Then the token is refused with reason "product_not_enabled_for_organization"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.update"
    And no effective permissions are held
    When a gateway asks whether "user-giorgi" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # 19. Revoking one permission leaves the others.
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.list" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # 20. Attaching it again allows again.
    When permission "crm.customer.list" is attached to role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed

    # 21. Removing the second assignment takes update with it and nothing else.
    When role "$editorRole" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # 22. Removing the member revokes everything the group gave; the role and the group survive.
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then nothing is held
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.list, crm.customer.read"
    When group "$group" is read in "crm" of "org-a"
    Then the group has no members
    And the group holds roles "$role"

    # 23. The idle role can go only once nothing holds it; the group goes with its assignment.
    When role "$editorRole" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is deleted in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When group "$group" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204

    # 24. Every change was recorded against the administrator who made it, and never against the member.
    When the audit of "crm" in "org-a" is read
    Then the request succeeds
    And the audit records an action "role.created" by "user-keti"
    And the audit records an action "role.permission.attached" by "user-keti"
    And the audit records an action "group.created" by "user-keti"
    And the audit records an action "assignment.created" by "user-keti"
    And the audit records an action "group.member.added" by "user-keti"
    And the audit records an action "role.permission.removed" by "user-keti"
    And the audit records an action "assignment.removed" by "user-keti"
    And the audit records an action "group.member.removed" by "user-keti"
    And the audit records an action "role.deleted" by "user-keti"
    And the audit records an action "group.deleted" by "user-keti"
    And the audit targets organization "org-a"

  Scenario: The seeded CRM configuration holds exactly what it names, and org-b is a different CRM
    When a gateway asks whether "user-nino" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-operator"
    When a gateway asks whether "user-dato" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator"
    When a gateway asks whether "user-dato" may "crm.customer.read" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"
    When a gateway asks whether "user-nino" may "crm.customer.read" in "crm" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
