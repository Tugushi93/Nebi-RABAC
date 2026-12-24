Feature: The authorization decision matrix
  One table of the conditions that decide an answer, and the answer each combination must
  produce.

  The conditions are: the user's account, the organization, the membership, the product's global
  status, the product's activation for the organization, the permission key, the assignment chain, and
  — for scope-bearing permissions — the scope rows and the target. Deny is the default; the only
  path to allow is through all of them.

  The rows are chosen by equivalence partition rather than by multiplying every column: each one
  turns exactly one condition off against an otherwise complete chain, so the reason code names
  the condition that failed. The precedence section at the end covers the combinations where more
  than one condition is off at once, following the evaluation order the engine documents.

  Scenario Outline: One condition at a time, for a permission with no scope dimension
    When a gateway asks whether "<user>" may "<permission>" in "<product>" of "<organization>"
    Then the decision endpoint answers HTTP 200
    And access is <verdict>
    And the reason is "<reason>"

    Examples: the complete chain
      | user       | organization | product | permission        | verdict | reason  | condition turned off |
      | user-nino  | org-a        | crm     | crm.customer.list | allowed | allowed | nothing              |
      | user-levan | org-a        | chat    | chat.message.send | allowed | allowed | nothing              |

    Examples: the user
      | user        | organization | product | permission        | verdict | reason        | condition turned off |
      | user-nobody | org-a        | crm     | crm.customer.list | denied  | unknown_user  | the user exists      |
      | user-ana    | org-a        | hr      | hr.employee.list  | denied  | user_disabled | the account is active |

    Examples: the organization and the membership
      | user       | organization | product | permission        | verdict | reason                    | condition turned off     |
      | user-nino  | org-nobody   | crm     | crm.customer.list | denied  | unknown_organization      | the organization exists  |
      | user-nino  | org-b        | crm     | crm.customer.list | denied  | organization_not_a_member | membership               |
      | user-levan | org-b        | chat    | chat.message.send | denied  | organization_not_a_member | the membership is active |

    Examples: the product
      | user      | organization | product | permission         | verdict | reason                               | condition turned off        |
      | user-nino | org-a        | nothing | crm.customer.list  | denied  | unknown_product                      | the product exists          |
      | user-nino | org-a        | legacy  | legacy.report.read | denied  | product_inactive                     | the product is active       |
      | user-dato | org-b        | chat    | chat.message.send  | denied  | product_not_enabled_for_organization | activation for the organization |

    Examples: the permission
      | user      | organization | product | permission            | verdict | reason                     | condition turned off            |
      | user-nino | org-a        | crm     | crm.customer.teleport | denied  | unknown_permission         | the key is in the catalog       |
      | user-nino | org-a        | hr      | hr.employee.delete    | denied  | unknown_permission         | the key is still active         |
      | user-nino | org-a        | crm     | hr.employee.list      | denied  | permission_product_mismatch | the key belongs to this product |

    Examples: the assignment chain
      | user         | organization | product | permission          | verdict | reason   | condition turned off          |
      | user-bidzina | org-a        | crm     | crm.customer.list   | denied  | no_grant | membership of a carrying group |
      | user-nino    | org-a        | crm     | crm.customer.create | denied  | no_grant | a role carrying the key        |
      | user-giorgi  | org-b        | hr      | hr.employee.list    | denied  | no_grant | any assignment at all          |

  Scenario Outline: One condition at a time, for a scope-bearing permission
    When a gateway asks whether "<user>" may "<permission>" on "<type>" "<target>" in "hr" of "<organization>"
    Then the decision endpoint answers HTTP 200
    And access is <verdict>
    And the reason is "<reason>"

    Examples: the complete chain
      | user        | organization | permission         | type   | target          | verdict | reason  | condition turned off |
      | user-nino   | org-a        | hr.employee.update | Person | emp-a-finance-1 | allowed | allowed | nothing              |
      | user-mariam | org-b        | hr.employee.update | Person | emp-b-finance-1 | allowed | allowed | nothing              |

    Examples: the scope rows
      | user       | organization | permission         | type   | target          | verdict | reason               | condition turned off        |
      | user-tamar | org-a        | hr.employee.update | Person | emp-a-finance-1 | denied  | no_scope_row         | any row of this dimension   |
      | user-nino  | org-a        | hr.employee.update | Person | emp-a-it-1      | denied  | target_outside_scope | the target being in a row   |
      | user-zura  | org-a        | hr.employee.update | Person | emp-a-it-1      | denied  | no_scope_row         | the row being on this assignment |

    Examples: the target
      | user      | organization | permission         | type   | target          | verdict | reason               | condition turned off     |
      | user-nino | org-a        | hr.employee.update | Person | emp-nobody      | denied  | target_missing       | the target existing      |
      | user-nino | org-a        | hr.employee.update | Brand  | emp-a-finance-1 | denied  | target_missing       | the dimension matching   |
      | user-nino | org-a        | hr.employee.update | Person | emp-b-finance-1 | denied  | target_outside_scope | the target's organization |

    Examples: the brand dimension
      | user      | organization | permission           | type  | target    | verdict | reason               | condition turned off |
      | user-nino | org-a        | hr.brand-report.read | Brand | brand-a-1 | allowed | allowed              | nothing              |
      | user-nino | org-a        | hr.brand-report.read | Brand | brand-a-2 | denied  | target_outside_scope | the brand being named |

  Scenario Outline: A scope-bearing permission without a target is never allowed
    When a gateway asks whether "<user>" may "hr.employee.update" in "hr" of "org-a"
    Then access is denied
    And the reason is "<reason>"

    Examples:
      | user         | reason         | note                                     |
      | user-nino    | target_missing | holds the permission and a reach         |
      | user-tamar   | target_missing | holds the permission and no reach        |
      | user-bidzina | no_grant       | does not hold the permission at all      |

  Scenario Outline: When several conditions are off, the earlier one in the evaluation order answers
    # The order is the one the engine documents: the user, then the organization, then the
    # membership, then the product, then the organization's activation of it, then the permission,
    # then the assignments, then the scope. Nothing here asserts a precedence the engine does not
    # already define — each row simply names which of two failing conditions is reported.
    When a gateway asks whether "<user>" may "<permission>" in "<product>" of "<organization>"
    Then access is denied
    And the reason is "<reason>"

    Examples:
      | user        | organization | product | permission            | reason                               | also wrong                        |
      | user-nobody | org-nobody   | nothing | crm.customer.teleport | unknown_user                         | organization, product, permission |
      | user-ana    | org-b        | crm     | crm.customer.teleport | user_disabled                        | membership, permission            |
      | user-nino   | org-nobody   | nothing | crm.customer.teleport | unknown_organization                 | product, permission               |
      | user-nino   | org-b        | nothing | crm.customer.teleport | organization_not_a_member            | product, permission               |
      | user-nino   | org-a        | legacy  | crm.customer.teleport | product_inactive                     | permission                        |
      | user-dato   | org-b        | chat    | chat.nonsense         | product_not_enabled_for_organization | permission                        |
      | user-nino   | org-a        | crm     | hr.employee.delete    | unknown_permission                   | product mismatch                  |

  Scenario: A disabled user inside a disabled organization is reported as the disabled user
    Given the Platform Administrator is signed in
    When organization "org-a" is deactivated
    Then the request succeeds
    When a gateway asks whether "user-ana" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When a gateway asks whether "user-nino" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_disabled"

  Scenario: A complete chain in a product the organization lost is reported as the activation, not the assignment
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    # And a user who would have been denied anyway gets the same answer, because the product is
    # resolved before any assignment is looked at.
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"

  Scenario Outline: Every denial reports the assignments it considered, and only those
    When a gateway asks whether "<user>" may "<permission>" on "Person" "<target>" in "hr" of "org-a"
    Then access is denied
    And the reason is "<reason>"
    And the assignments considered were "<via>"

    Examples:
      | user         | permission         | target          | reason               | via                                     |
      | user-bidzina | hr.employee.update | emp-a-finance-1 | no_grant             |                                         |
      | user-tamar   | hr.employee.update | emp-a-finance-1 | no_scope_row         | assignment-a-hr-manager-unscoped             |
      | user-zura    | hr.employee.update | emp-a-finance-1 | no_scope_row         | assignment-a-hr-manager-unscoped             |
      | user-nino    | hr.employee.update | emp-a-it-1      | target_outside_scope | assignment-a-hr-manager                      |
      | user-rusudan | hr.employee.update | emp-a-finance-1 | target_outside_scope | assignment-a-hr-eng-unit                     |
