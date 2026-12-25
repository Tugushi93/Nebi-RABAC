Feature: The scope kind matrix
  Each of the six supported scope kinds, put through the same questions: a target inside the
  reach, a target outside it, a target in another organization, no target at all, a target that
  does not exist, and a target of the wrong dimension.

  The six kinds are Person, DirectoryGroup, Self, EveryoneInOrganization, Brand and
  AllBrandsOfOrganization. HolderGroup is not among them and must stay that way.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario Outline: A target in another organization is out of reach for every scope kind
    # Even EveryoneInOrganization and AllBrandsOfOrganization — "everyone" is everyone here.
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "<permission>" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "<kind>" "<value>" in "org-a"
    When a gateway asks whether "user-bidzina" may "<permission>" on "<dimension>" "<foreign>" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    Examples:
      | kind                    | value           | permission           | dimension | foreign         |
      | Person                  | emp-a-finance-1 | hr.employee.update   | Person    | emp-b-finance-1 |
      | DirectoryGroup          | dg-a-finance    | hr.employee.update   | Person    | emp-b-finance-1 |
      | Self                    | -               | hr.employee.update   | Person    | emp-b-finance-1 |
      | EveryoneInOrganization  | -               | hr.employee.update   | Person    | emp-b-finance-1 |
      | Brand                   | brand-a-1       | hr.brand-report.read | Brand     | brand-b-1       |
      | AllBrandsOfOrganization | -               | hr.brand-report.read | Brand     | brand-b-1       |

  Scenario Outline: A scope-bearing permission asked without a target is refused for every scope kind
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "<permission>" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "<kind>" "<value>" in "org-a"
    When a gateway asks whether "user-bidzina" may "<permission>" in "hr" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is denied
    And the reason is "target_missing"

    Examples:
      | kind                    | value           | permission           |
      | Person                  | emp-a-finance-1 | hr.employee.update   |
      | DirectoryGroup          | dg-a-finance    | hr.employee.update   |
      | Self                    | -               | hr.employee.update   |
      | EveryoneInOrganization  | -               | hr.employee.update   |
      | Brand                   | brand-a-1       | hr.brand-report.read |
      | AllBrandsOfOrganization | -               | hr.brand-report.read |

  Scenario Outline: A target that does not exist cannot be resolved, whatever the scope says
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "<permission>" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "<kind>" "<value>" in "org-a"
    When a gateway asks whether "user-bidzina" may "<permission>" on "<dimension>" "<unknown>" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"

    Examples:
      | kind                    | value           | permission           | dimension | unknown           |
      | Person                  | emp-a-finance-1 | hr.employee.update   | Person    | emp-nobody        |
      | DirectoryGroup          | dg-a-finance    | hr.employee.update   | Person    | emp-nobody        |
      | Self                    | -               | hr.employee.update   | Person    | emp-nobody        |
      | EveryoneInOrganization  | -               | hr.employee.update   | Person    | emp-nobody        |
      | Brand                   | brand-a-1       | hr.brand-report.read | Brand     | brand-nobody      |
      | AllBrandsOfOrganization | -               | hr.brand-report.read | Brand     | brand-nobody      |

  Scenario Outline: A target of the wrong dimension is not the target the permission needs
    # The gateway sends the dimension it read from the manifest. If it disagrees with the
    # permission's own dimension, what arrived was not the target that was asked for.
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "<permission>" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "<kind>" "<value>" in "org-a"
    When a gateway asks whether "user-bidzina" may "<permission>" on "<wrongDimension>" "<target>" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"

    Examples:
      | kind                    | value           | permission           | wrongDimension | target          |
      | Person                  | emp-a-finance-1 | hr.employee.update   | Brand          | emp-a-finance-1 |
      | DirectoryGroup          | dg-a-finance    | hr.employee.update   | Brand          | emp-a-finance-1 |
      | EveryoneInOrganization  | -               | hr.employee.update   | Brand          | emp-a-finance-1 |
      | Brand                   | brand-a-1       | hr.brand-report.read | Person         | brand-a-1       |
      | AllBrandsOfOrganization | -               | hr.brand-report.read | Person         | brand-a-1       |

  Scenario Outline: Removing the scope denies, and restoring it allows again
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "<permission>" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "<user>" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "<kind>" "<value>" in "org-a"
    When a gateway asks whether "<user>" may "<permission>" on "<dimension>" "<target>" in "hr" of "org-a"
    Then access is allowed
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "<user>" may "<permission>" on "<dimension>" "<target>" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$assignment"
    When the scope of assignment "$assignment" is set to "<kind>" "<value>" in "org-a"
    Then the request succeeds
    When a gateway asks whether "<user>" may "<permission>" on "<dimension>" "<target>" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    Examples:
      | kind                    | value           | user         | permission           | dimension | target          |
      | Person                  | emp-a-finance-1 | user-bidzina | hr.employee.update   | Person    | emp-a-finance-1 |
      | DirectoryGroup          | dg-a-finance    | user-bidzina | hr.employee.update   | Person    | emp-a-finance-2 |
      | Self                    | -               | user-ilia    | hr.employee.update   | Person    | emp-a-it-self   |
      | EveryoneInOrganization  | -               | user-bidzina | hr.employee.update   | Person    | emp-a-it-1      |
      | Brand                   | brand-a-1       | user-bidzina | hr.brand-report.read | Brand     | brand-a-1       |
      | AllBrandsOfOrganization | -               | user-bidzina | hr.brand-report.read | Brand     | brand-a-2       |

  Scenario: A permission that declares no dimension ignores the scope entirely, and a collection permission follows it
    # hr.profile.read has no dimension: a reach configured on the same assignment neither helps nor
    # hinders it. hr.employee.list is a collection permission over people: it follows the reach
    # exactly as hr.employee.update does, and loses it with it.
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.profile.read, hr.employee.list, hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "Person" "emp-a-finance-1" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-a-finance-1"
    When the scope of assignment "$assignment" in "org-a" is removed
    And a gateway asks whether "user-bidzina" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: HolderGroup is not a supported scope kind
    # The regression that keeps a removed concept removed. It must be refused as a kind the
    # product does not support, not accepted and quietly ignored.
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "HolderGroup" "grp-a-hr-managers" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "HolderGroup"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the request succeeds
    And the assignment reaches nothing

  Scenario: An invented scope kind is refused
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "WholeCompany" "-" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"

  Scenario: A scope row naming something that does not exist is refused when it is written
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-nobody" in "org-a"
    Then the request is refused with HTTP 409
    And the error code is "invariant_violated"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

  Scenario: A scope row naming an entity of another organization is refused when it is written
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-b-finance" in "org-a"
    Then the request is refused with HTTP 409
    And the error code is "invariant_violated"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

  Scenario: A kind that takes no value refuses a directory group
    # Formerly DEFECT-01, now fixed in production. The scope contract states that Value is
    # required for Person, DirectoryGroup and Brand and forbidden for the others. A request that
    # supplies one for EveryoneInOrganization describes a reach the kind cannot express — most
    # plausibly "everyone in that group" — and accepting it while dropping the value would store
    # something wider than was asked for.
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "EveryoneInOrganization" "dg-a-finance" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "takes no value"
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: A kind that needs a value refuses to be written without one
    # This used to be caught by the configuration invariant at commit time (409). With the strict
    # value rules it is caught as bad input before anything is attempted, which is the better
    # answer for a caller: the request was malformed, not the configuration.
    Given a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "-" in "org-a"
    Then the request is refused with HTTP 400
    And the error code is "validation_failed"
    And the message mentions "requires a value"
