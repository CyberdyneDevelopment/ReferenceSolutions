@nonparallelizable
Feature: The requirement statuses and outcomes are stored definitions (FDW-9111)
  A requirement's statuses and the outcomes of its history are definitions the platform, a tenant or an organization states, as the record kinds
  are. Each is saved, read at the level asked for, refused when it has no name, and removed, on a real DocumentRecordsDb.

  Background:
    Given a DocumentRecordsDb on SQL Server for the vocabularies and a tenant and an organization of its own

  Scenario Outline: A <kind> saved for the tenant and one saved for the organization are read at the level asked for
    When the <kind> "Held" is saved for the tenant as "Held"
    And the <kind> "Waiting" is saved for the organization as "Waiting"
    Then the organization reads the <kind> definitions "Held,Waiting"
    And the tenant reads the <kind> definitions "Held"

    Examples:
      | kind               |
      | RequirementStatus  |
      | RequirementOutcome |

  Scenario Outline: A <kind> with no name is refused and nothing is written
    When the <kind> "Blank" is saved for the tenant as " "
    Then the save is refused as DocumentDefinitionBodyInvalid
    And the tenant reads the <kind> definitions ""

    Examples:
      | kind               |
      | RequirementStatus  |
      | RequirementOutcome |

  Scenario Outline: A removed <kind> is not read and a second removal says it is not there
    Given the <kind> "Held" is saved for the tenant as "Held"
    When the <kind> "Held" is removed from the tenant
    Then the tenant reads the <kind> definitions ""
    When the <kind> "Held" is removed from the tenant
    Then the removal is refused as DocumentDefinitionNotFound

    Examples:
      | kind               |
      | RequirementStatus  |
      | RequirementOutcome |
