Feature: Chat lifecycle with sessions
  Chat is Standard RBAC: a permission is held or it is not, and there is no reach to configure.
  What this lifecycle adds to the earlier Chat scenarios is the session model around it. A Chat
  session is a token that names the product; it authenticates a member who holds nothing, it
  administers nothing, and every grant and revocation made by the administrator takes effect on
  the very next decision without that token changing.

  Scenario: Chat access from first sign-in to last revocation, with tokens that never change
    # 1. A member of org-a opens a Chat session. Nothing is held, and the token says nothing about it.
    When a development token is requested for "user-bidzina" in "org-a" for product "chat"
    Then the request answers HTTP 200
    And the token identifies "user-bidzina"
    And the token names organization "org-a"
    And the token names product "chat"
    And the token carries no roles and no permissions

    # 2. The business decision says no, with the reason a product reads as "configure something".
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When a product service resolves the scope of "user-bidzina" for "chat.message.read" in "chat" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"

    # 3. A Chat session is not an administrative one: the Chat administration refuses it.
    Given "user-bidzina" is signed in to "org-a" for product "chat"
    When the groups of "chat" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "From a chat token" is created in "chat" of "org-a"
    Then the request is refused with HTTP 403
    When the access management context is read
    Then the request is refused with HTTP 403

    # 4. The administrator's own session, opened once.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then nothing is held

    # 5 to 9. Role, permission, group, assignment, member.
    When a custom role "Announcer" is created in "chat" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "chat.message.send" is attached to role "$role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a group "Announcers" is created in "chat" of "org-a" as "$group"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "chat" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When "user-bidzina" is added to group "$group" in "chat" of "org-a"
    Then the request answers HTTP 204

    # 10. Allowed on the next decision. No token was reissued anywhere.
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    And the reason is "allowed"
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # A Standard RBAC key has no dimension: the collection is unscoped.
    When a product service resolves the scope of "user-bidzina" for "chat.message.send" in "chat" of "org-a"
    Then the scope is unscoped
    And the scope was collected from assignments "$assignment"

    # 11. Configured and effective agree.
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then the effective permissions are "chat.message.send"
    And the effective permissions are a subset of the configured permissions
    And the effective access reports 1 assignment

    # 12. Chat has no scope surface at all: there is nothing to configure a reach on.
    When the scope of assignment "$assignment" is set to "Person" "emp-a-finance-1" in "chat" of "org-a"
    Then the request is refused with HTTP 404

    # 13. The second key arrives through the same assignment.
    When permission "chat.message.read" is attached to role "$role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # 14. The membership is switched off: nothing is effective, everything stays configured.
    When the membership of "user-bidzina" in "org-a" is disabled
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    And no assignment is reported
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then the configured permissions are "chat.message.read, chat.message.send"
    And no effective permissions are held
    And the effective access reason is "organization_not_a_member"
    # And no new Chat session can be opened for the disabled membership.
    When a development token is requested for "user-bidzina" in "org-a" for product "chat"
    Then the token is refused with reason "organization_not_a_member"

    # 15. Switched back on: effective again, with nothing re-granted.
    When the membership of "user-bidzina" in "org-a" is reactivated
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # 16. Revoking one permission leaves the other.
    Given the organization administrator of "org-a" is signed in
    When permission "chat.message.send" is removed from role "$role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed

    # 17. Removing the assignment revokes what remained; the role and the group survive it.
    When role "$role" is unassigned from group "$group" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When role "$role" is read in "chat" of "org-a"
    Then the role carries permissions "chat.message.read"
    When group "$group" is read in "chat" of "org-a"
    Then the group has members "user-bidzina"
    And the group holds no roles

    # 18. The audit names the administrator for every change, and never the member.
    When the audit of "chat" in "org-a" is read
    Then the request succeeds
    And the audit records an action "role.created" by "user-keti"
    And the audit records an action "role.permission.attached" by "user-keti"
    And the audit records an action "role.permission.removed" by "user-keti"
    And the audit records an action "group.created" by "user-keti"
    And the audit records an action "group.member.added" by "user-keti"
    And the audit records an action "assignment.created" by "user-keti"
    And the audit records an action "assignment.removed" by "user-keti"
    And the audit targets organization "org-a"

    # 19. Chat switched off for the organization: even the seeded participant is denied, with the
    # reason that names the platform as the remedy, and no Chat session can be opened.
    Given the Platform Administrator is signed in
    When product "chat" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-levan" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a development token is requested for "user-levan" in "org-a" for product "chat"
    Then the token is refused with reason "product_not_enabled_for_organization"

  Scenario: Chat is not available in org-b, and no session can pretend it is
    # org-b never subscribed to Chat. A Chat token for a member of org-b is refused; the
    # administrative surface says the product is not enabled; the engine says the same.
    When a development token is requested for "user-mariam" in "org-b" for product "chat"
    Then the token is refused with reason "product_not_enabled_for_organization"
    When a gateway asks whether "user-mariam" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    Given the organization administrator of "org-b" is signed in
    When the groups of "chat" in "org-b" are listed
    Then the request is refused with HTTP 409
    And the message mentions "not enabled for organization 'org-b'"
    # An org-a Chat session does not reach into org-b either.
    Given "user-levan" is signed in to "org-a" for product "chat"
    When the groups of "chat" in "org-b" are listed
    Then the request is refused with HTTP 403

  Scenario: Disabling Chat for the organization suspends it without deleting anything
    Given the Platform Administrator is signed in
    When product "chat" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-levan" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a development token is requested for "user-levan" in "org-a" for product "chat"
    Then the token is refused with reason "product_not_enabled_for_organization"
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context does not list product "chat"
    # The organization administrator cannot open a product that is switched off; the platform
    # tier reads what will come back when it is switched on again.
    When the effective access of "user-levan" in "chat" of "org-a" is read
    Then the request is refused with HTTP 409
    Given the Platform Administrator is signed in
    When the effective access of "user-levan" in "chat" of "org-a" is read
    Then the request succeeds
    And the configured permissions are "chat.message.read, chat.message.send"
    And no effective permissions are held
    And the product is reported as not enabled
    When product "chat" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-levan" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-chat"
