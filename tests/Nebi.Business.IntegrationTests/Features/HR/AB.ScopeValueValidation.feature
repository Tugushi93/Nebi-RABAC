Feature: Strict scope value validation
  Three of the six scope kinds name an entity and need a value. The other three take their
  meaning from the asker and the assignment, and must not be given one.

  | Kind                    | Value     |
  | Person                  | required  |
  | DirectoryGroup          | required  |
  | Brand                   | required  |
  | Self                    | forbidden |
  | EveryoneInOrganization  | forbidden |
  | AllBrandsOfOrganization | forbidden |

  A request that breaks either rule is refused outright. It is never normalised into something
  the caller did not ask for: dropping a supplied value would store a reach wider than the
  request described, and accepting a blank one would store a row that names nothing.

  Nothing is written when a request is refused — not even the rows that were valid.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update, hr.brand-report.read" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

  Scenario Outline: A kind that names an entity accepts a value
    When the scope of assignment "$assignment" is set to "<kind>" "<value>" in "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches "<kind>" "<value>"

    Examples:
      | kind           | value           |
      | Person         | emp-a-finance-1 |
      | DirectoryGroup | dg-a-finance    |
      | Brand          | brand-a-1       |

  Scenario Outline: A kind that names an entity refuses a blank value
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind   | Value   |
      | <kind> | <value> |
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "requires a value"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

    Examples: omitted, empty and whitespace-only
      | kind           | value   |
      | Person         | -       |
      | DirectoryGroup | -       |
      | Brand          | -       |
      | Person         | (empty) |
      | DirectoryGroup | (empty) |
      | Brand          | (empty) |
      | Person         | (blank) |
      | DirectoryGroup | (blank) |
      | Brand          | (blank) |

  Scenario Outline: A kind that names an entity refuses a whitespace-only value sent as a single row
    When the scope of assignment "$assignment" is set to "<kind>" "(blank)" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "requires a value"

    Examples:
      | kind           |
      | Person         |
      | DirectoryGroup |
      | Brand          |

  Scenario Outline: A kind that takes no value accepts an omitted one
    When the scope of assignment "$assignment" is set to "<kind>" "-" in "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly 1 scope row

    Examples:
      | kind                    |
      | Self                    |
      | EveryoneInOrganization  |
      | AllBrandsOfOrganization |

  Scenario Outline: A kind that takes no value refuses one
    When the scope of assignment "$assignment" is set to "<kind>" "<value>" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "takes no value"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

    Examples: a value of the shape another kind would take
      | kind                    | value           |
      | Self                    | emp-a-finance-1 |
      | EveryoneInOrganization  | dg-a-finance    |
      | AllBrandsOfOrganization | brand-a-1       |

  Scenario Outline: A kind that takes no value refuses a blank one as firmly as a real one
    # An empty or whitespace-only string is still a supplied value. Accepting it would make the
    # contract depend on how a client happens to serialise "nothing".
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind   | Value |
      | <kind> | <blank> |
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"

    Examples:
      | kind                    | blank   |
      | Self                    | (empty) |
      | EveryoneInOrganization  | (empty) |
      | AllBrandsOfOrganization | (empty) |
      | Self                    | (blank) |
      | EveryoneInOrganization  | (blank) |
      | AllBrandsOfOrganization | (blank) |

  Scenario: One invalid row rejects the whole request and keeps the previous reach
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    # Two good rows and one bad one. The good rows must not be persisted either.
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                   | Value        |
      | DirectoryGroup         | dg-a-it      |
      | Person                 | emp-a-eng-1  |
      | EveryoneInOrganization | dg-a-finance |
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
    # The previous reach is intact, and neither narrower nor wider than it was.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A rejected first configuration leaves an assignment reaching nothing
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind | Value           |
      | Self | emp-a-finance-1 |
    Then the request is refused with HTTP 400
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: Existing authorization decisions elsewhere are untouched by a rejected request
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"
    When the scope of assignment "$assignment" is set to "AllBrandsOfOrganization" "brand-a-1" in "org-a"
    Then the request is refused with HTTP 400
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |

  Scenario: Entity existence and organization ownership are still enforced alongside the value rules
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-nobody" in "org-a"
    Then the request is refused with HTTP 409
    And the error code is "invariant_violated"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-b-finance" in "org-a"
    Then the request is refused with HTTP 409
    And the error code is "invariant_violated"
    When the scope of assignment "$assignment" is set to "Person" "emp-b-finance-1" in "org-a"
    Then the request is refused with HTTP 409
    And the error code is "invariant_violated"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

  Scenario: HolderGroup is still not a scope kind, with or without a value
    When the scope of assignment "$assignment" is set to "HolderGroup" "grp-a-hr-managers" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "HolderGroup"
    When the scope of assignment "$assignment" is set to "HolderGroup" "-" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

  Scenario: A valid configuration still replaces the previous one completely
    # The validation changes nothing about the replacement semantics.
    Given the scope of assignment "$assignment" in "org-a" is:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | Person         | emp-a-it-1   |
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                   | Value |
      | EveryoneInOrganization |       |
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind                   | Value |
      | EveryoneInOrganization |       |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
