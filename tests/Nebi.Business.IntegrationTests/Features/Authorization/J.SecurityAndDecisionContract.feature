Feature: Security and the decision contract
  The two surfaces have different callers and different failure modes, and a gateway must be able
  to tell a decision from a failure to decide.

  The administrative API is for people: it needs a valid token, and an authenticated caller is
  still refused what they have no administrative right to do. The decision endpoint is for product
  gateways: it answers HTTP 200 for every question it can answer, whatever the verdict, and
  refuses to answer at all when the request is not a question or the caller is not a known peer.

  Scenario: A management request without a token is not a request from anybody
    Given nobody is signed in
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 401

  Scenario: A forged token is refused by the same handler that validates a real one
    Given a forged token is presented
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 401

  Scenario Outline: An authenticated ordinary user holds no administrative right
    # Authentication proves who is asking. It says nothing about what they may do.
    Given "user-bidzina" is signed in
    When <attempt>
    Then the request is refused with HTTP 403

    Examples:
      | attempt                                                     |
      | the groups of "crm" in "org-a" are listed                   |
      | a group "Intruders" is created in "crm" of "org-a"          |
      | the roles of "crm" in "org-a" are listed                    |
      | the audit of "crm" in "org-a" is read                       |

  Scenario: A platform operation requires platform authority, not an administrative token
    Given the organization administrator of "org-a" is signed in
    When an organization named "Nebi Intruder" is created
    Then the request is refused with HTTP 403
    # And no organization was created by the refused call.
    Given the Platform Administrator is signed in
    When the organizations are listed
    Then exactly 3 organizations are listed
    And the organization list includes "org-a"

  Scenario Outline: The decision endpoint answers every answerable question with HTTP 200
    # Allowed and denied are both decisions, and both are reported the same way. A gateway reads
    # the body, never the status code.
    When a gateway asks whether "<user>" may "<permission>" in "<product>" of "<organization>"
    Then the decision endpoint answers HTTP 200
    And access is <verdict>
    And the reason is "<reason>"

    Examples: a real question, answered
      | user       | organization | product | permission        | verdict | reason  |
      | user-nino  | org-a        | crm     | crm.customer.list | allowed | allowed |
      | user-nino  | org-a        | crm     | crm.customer.create | denied | no_grant |

    Examples: subjects and contexts that do not exist
      | user         | organization | product | permission        | verdict | reason                |
      | user-nobody  | org-a        | crm     | crm.customer.list | denied  | unknown_user          |
      | user-nino    | org-nobody   | crm     | crm.customer.list | denied  | unknown_organization  |
      | user-nino    | org-a        | nothing | crm.customer.list | denied  | unknown_product       |
      | user-nino    | org-a        | crm     | crm.customer.teleport | denied | unknown_permission  |

    Examples: states that are real but closed
      | user       | organization | product | permission         | verdict | reason                              |
      | user-ana   | org-a        | hr      | hr.employee.list   | denied  | user_disabled                       |
      | user-nino  | org-b        | crm     | crm.customer.list  | denied  | organization_not_a_member           |
      | user-nino  | org-a        | legacy  | legacy.report.read | denied  | product_inactive                    |
      | user-dato  | org-b        | chat    | chat.message.send  | denied  | product_not_enabled_for_organization |

  Scenario: A permission retired from the catalog is answered as unknown, not as held
    # hr.employee.delete is seeded Disabled. Retiring a key must deny everybody holding it.
    When a gateway asks whether "user-nino" may "hr.employee.delete" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "unknown_permission"

  Scenario Outline: A scope-bearing permission needs a target the engine can resolve
    When a gateway asks whether "user-nino" may "hr.employee.update" on "<type>" "<target>" in "hr" of "org-a"
    Then access is denied
    And the reason is "<reason>"

    Examples:
      | type   | target          | reason               | note                                     |
      | Person | emp-nobody      | target_missing       | no such employee                         |
      | Brand  | emp-a-finance-1 | target_missing       | the dimension is not the one asked for   |
      | Person | emp-b-finance-1 | target_outside_scope | a real employee of another organization  |

  Scenario: An incomplete request is not a decision at all
    # 400 rather than a denial, because a gateway must fail closed on a dependency error instead
    # of logging a refusal that nobody ever asked for.
    When a gateway asks a decision with no permission key for "user-nino" in "crm" of "org-a"
    Then the decision endpoint answers HTTP 400
    And no verdict is offered

  Scenario: The correlation identifier is echoed so a decision can be found in a trace
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a" with correlation "trace-0001"
    Then access is allowed
    And the correlation identifier is echoed as "trace-0001"

  @service-token
  Scenario: Where a service credential is configured, the decision endpoint requires it
    # The host for this scenario runs with AuthorizationApi:RequiredServiceToken configured. A
    # rejected peer gets 401 and no verdict, which a gateway reads as a dependency failure rather
    # than as a denial.
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then the decision endpoint answers HTTP 401
    And no verdict is offered

  @service-token
  Scenario: The configured service credential is accepted
    When a gateway asks with the service token "scenario-gateway-token" whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is allowed

  @service-token
  Scenario: A wrong service credential is refused
    When a gateway asks with the service token "not-the-gateway-token" whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then the decision endpoint answers HTTP 401
    And no verdict is offered

  Scenario: A token says who the caller is and never what they hold
    When a development token is requested for "user-nino"
    Then the request succeeds
    And the token asserts membership of "org-a"
    And the token carries no roles and no permissions

  Scenario: The Platform Administrator token asserts no organization membership
    When a development token is requested for "user-platform"
    Then the request succeeds
    And the token asserts no organization membership

  Scenario: A token cannot be minted for somebody who does not exist
    # The development identity module reads the access configuration and asserts nothing of its
    # own, so a user it has never heard of cannot be given one.
    When a development token is requested for "user-nobody"
    Then the request is refused with HTTP 400
    And the message mentions "No user 'user-nobody' in the access configuration"
