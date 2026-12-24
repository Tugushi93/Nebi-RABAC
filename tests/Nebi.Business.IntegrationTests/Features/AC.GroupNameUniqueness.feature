Feature: Group names are unique inside a product and organization
  Two groups an administrator cannot tell apart in a list are how somebody ends up in the wrong
  one. A display name is therefore unique within one organization and one product — the same rule
  roles have always had.

  The boundary is the same boundary as everywhere else: the same name in another product, or
  another organization, is a different group and none of this one's business.

  | Organization | Product | Name  | Allowed |
  | same         | same    | same  | no      |
  | same         | other   | same  | yes     |
  | other        | same    | same  | yes     |
  | other        | other   | same  | yes     |

  Capitalisation and surrounding whitespace do not make a different name. The name is stored as
  it was written; only the comparison is normalised.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a group "Finance desk" exists in "crm" of "org-a" as "$original"

  Scenario: A group with an unused name is created
    When a group "Support desk" is created in "crm" of "org-a" as "$second"
    Then the request answers HTTP 201
    When group "$second" is read in "crm" of "org-a"
    Then the group is named "Support desk"

  Scenario: A second group of the same name is refused
    When a group "Finance desk" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the error code is "conflict"
    And the message mentions "already exists"
    When the groups of "crm" in "org-a" are listed
    Then the listed groups include "$original"
    And exactly 3 groups are listed

  Scenario Outline: A name that differs only in capitalisation or spacing is the same name
    When a group "<name>" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the error code is "conflict"

    Examples:
      | name            |
      | finance desk    |
      | FINANCE DESK    |
      | Finance Desk    |
      |  Finance desk   |
      | Finance desk    |

  Scenario: The same name in another product of the same organization is allowed
    When a group "Finance desk" is created in "hr" of "org-a" as "$hr"
    Then the request answers HTTP 201
    When group "$hr" is read in "hr" of "org-a"
    Then the group is named "Finance desk"
    When group "$original" is read in "crm" of "org-a"
    Then the group is named "Finance desk"

  Scenario: The same name in another organization is allowed
    Given the organization administrator of "org-b" is signed in
    When a group "Finance desk" is created in "crm" of "org-b" as "$otherOrg"
    Then the request answers HTTP 201
    When group "$otherOrg" is read in "crm" of "org-b"
    Then the group is named "Finance desk"

  Scenario: The same name in another organization and another product is allowed
    Given the organization administrator of "org-b" is signed in
    When a group "Finance desk" is created in "hr" of "org-b" as "$bGroup"
    Then the request answers HTTP 201
    # The two are separate groups, and each is visible only where it belongs.
    When the groups of "hr" in "org-b" are listed
    Then the listed groups include "$bGroup"
    Given the organization administrator of "org-a" is signed in
    When the groups of "hr" in "org-a" are listed
    Then the listed groups do not include "$bGroup"
    # Read from org-a the group simply is not there, which gives away less than a refusal would.
    When group "$bGroup" is read in "hr" of "org-a"
    Then the request is refused with HTTP 404

  Scenario: Renaming onto an existing name is refused, and the group keeps its own
    Given a group "Support desk" exists in "crm" of "org-a" as "$second"
    When group "$second" is renamed to "Finance desk" in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the error code is "conflict"
    When group "$second" is read in "crm" of "org-a"
    Then the group is named "Support desk"
    When group "$original" is read in "crm" of "org-a"
    Then the group is named "Finance desk"

  Scenario: Renaming onto an existing name in a different capitalisation is refused too
    Given a group "Support desk" exists in "crm" of "org-a" as "$second"
    When group "$second" is renamed to "  FINANCE DESK " in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When group "$second" is read in "crm" of "org-a"
    Then the group is named "Support desk"

  Scenario: Renaming a group to the name it already has is not a conflict
    When group "$original" is renamed to "Finance desk" in "crm" of "org-a"
    Then the request succeeds
    When group "$original" is read in "crm" of "org-a"
    Then the group is named "Finance desk"

  Scenario: Recapitalising a group's own name is not a conflict
    When group "$original" is renamed to "FINANCE DESK" in "crm" of "org-a"
    Then the request succeeds
    When group "$original" is read in "crm" of "org-a"
    Then the group is named "FINANCE DESK"

  Scenario: Renaming to an unused name succeeds
    When group "$original" is renamed to "Treasury desk" in "crm" of "org-a"
    Then the request succeeds
    When group "$original" is read in "crm" of "org-a"
    Then the group is named "Treasury desk"
    # And the name it gave up is now free.
    When a group "Finance desk" is created in "crm" of "org-a"
    Then the request answers HTTP 201

  Scenario: A deleted group releases its name
    When group "$original" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When a group "Finance desk" is created in "crm" of "org-a" as "$replacement"
    Then the request answers HTTP 201
    When group "$replacement" is read in "crm" of "org-a"
    Then the group is named "Finance desk"
    And the group has no members

  Scenario: A refused creation leaves the existing group exactly as it was
    Given "user-bidzina" is a member of group "$original" in "crm" of "org-a"
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And role "$role" is assigned to group "$original" in "crm" of "org-a" as "$assignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a group "Finance desk" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When group "$original" is read in "crm" of "org-a"
    Then the group is named "Finance desk"
    And the group has members "user-bidzina"
    And the group holds roles "$role"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: A refused rename leaves memberships and assignments untouched
    Given a group "Support desk" exists in "crm" of "org-a" as "$second"
    And "user-bidzina" is a member of group "$second" in "crm" of "org-a"
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And role "$role" is assigned to group "$second" in "crm" of "org-a" as "$assignment"
    When group "$second" is renamed to "Finance desk" in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When group "$second" is read in "crm" of "org-a"
    Then the group is named "Support desk"
    And the group has members "user-bidzina"
    And the group holds roles "$role"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: A group still cannot be created without a name
    When a group " " is created in "crm" of "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"

  Scenario: Role name uniqueness is unchanged by this rule
    Given a custom role "Desk" exists in "crm" of "org-a" as "$role"
    When a custom role "Desk" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When a custom role "Desk" is created in "hr" of "org-a"
    Then the request answers HTTP 201
    # And a group may share a name with a role, which is a different kind of thing entirely.
    When a group "Desk" is created in "crm" of "org-a"
    Then the request answers HTTP 201
