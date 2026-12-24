Feature: Chat Standard RBAC lifecycle
  Chat is the second Standard RBAC product, served by its own module and its own controller. The
  CRM lifecycle proves the CRM module; nothing it proves transfers to Chat, because Chat shares the
  kernel invariants with CRM and not the code. So the same access is built, exercised, revoked and
  restored here, through the Chat routes, with one unchanged user identity throughout.

  Chat is enabled for org-a only. Every scenario works in org-a; what Chat looks like from an
  organization that does not have it is covered by the product isolation features.

  Scenario: Granting and revoking Chat access end to end
    # An active user of org-a who holds nothing in Chat.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then the request succeeds
    And nothing is held

    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # The administrator builds the access out of ordinary parts, through the Chat routes.
    When a custom role "Announcer" is created in "chat" of "org-a"
    Then the request answers HTTP 201
    When permission "chat.message.send" is attached to role "the role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a group "Announcers" is created in "chat" of "org-a"
    Then the request answers HTTP 201
    When role "the role" is assigned to group "the group" in "chat" of "org-a"
    Then the request answers HTTP 201

    # Still denied: everything exists except the link to a person.
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    When "user-bidzina" is added to group "the group" in "chat" of "org-a"
    Then the request answers HTTP 204

    # Allowed, through the assignment this scenario created, and only for the key it carries.
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    And the reason is "allowed"
    And access is granted through assignment "the assignment"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # The administrative read agrees with the decision.
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then the effective permissions are "chat.message.send"

    # Removing the permission denies immediately; the assignment still exists and carries nothing.
    When permission "chat.message.send" is removed from role "the role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # Restoring it allows again, with no token reissued anywhere.
    When permission "chat.message.send" is attached to role "the role" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    And access is granted through assignment "the assignment"

    # Removing the membership revokes just as immediately.
    When "user-bidzina" is removed from group "the group" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Removing the assignment revokes every permission it carried
    Given the organization administrator of "org-a" is signed in
    And a custom role "Participant Plus" exists in "chat" of "org-a" with permissions "chat.message.read, chat.message.send"
    And a group "Plus Users" exists in "chat" of "org-a"
    And role "the role" is assigned to group "the group" in "chat" of "org-a"
    And "user-bidzina" is a member of group "the group" in "chat" of "org-a"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    When role "the role" is unassigned from group "the group" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied

  Scenario: Deleting the group revokes what its members held through it
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader" exists in "chat" of "org-a" with permissions "chat.message.read"
    And a group "Readers" exists in "chat" of "org-a"
    And role "the role" is assigned to group "the group" in "chat" of "org-a"
    And "user-bidzina" is a member of group "the group" in "chat" of "org-a"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    When group "the group" is deleted in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # The role survives the group; it is simply assigned to nothing now.
    When role "the role" is read in "chat" of "org-a"
    Then the request succeeds
    And the role carries permissions "chat.message.read"

  Scenario: The seeded participant holds exactly what the Default role carries
    # Levan is in grp-a-chat-users, whose one assignment carries the Chat Participant Default role.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-levan" in "chat" of "org-a" is read
    Then the request succeeds
    And the effective permissions are "chat.message.read, chat.message.send"
    And the effective permissions are a subset of the configured permissions
    When a gateway asks whether "user-levan" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-chat"

  Scenario: The Chat catalogue is Chat's alone and a role of another product cannot be attached in Chat
    Given the organization administrator of "org-a" is signed in
    When the permission catalog of "chat" in "org-a" is listed
    Then the request succeeds
    And every catalog entry belongs to product "chat"
    And the permission catalog contains "chat.message.read" with dimension "None"
    And the permission catalog contains "chat.message.send" with dimension "None"
    And the permission catalog does not contain "crm.customer.read"
    # A CRM permission is not a Chat permission, whatever the role: the same refusal CRM gives an
    # HR key, from the Chat module.
    Given a custom role "Mixed" exists in "chat" of "org-a"
    When permission "crm.customer.read" is attached to role "the role" in "chat" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "belongs to product crm"
    When role "the role" is read in "chat" of "org-a"
    Then the role carries no permissions
    # A CRM role is not visible from Chat, so it cannot be assigned to a Chat group.
    Given a group "Mixed Users" exists in "chat" of "org-a"
    When role "role-a-crm-operator" is assigned to group "the group" in "chat" of "org-a"
    Then the request is refused with HTTP 404

  Scenario: Chat administration is audited against the actor who made the change
    Given the organization administrator of "org-a" is signed in
    And a group "Audited Chat" exists in "chat" of "org-a"
    When the audit of "chat" in "org-a" is read
    Then the request succeeds
    And the audit records an action "group.created" by "user-keti"
    And the audit targets organization "org-a"
