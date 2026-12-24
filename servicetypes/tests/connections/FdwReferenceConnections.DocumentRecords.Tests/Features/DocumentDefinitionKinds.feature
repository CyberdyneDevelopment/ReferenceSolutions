@nonparallelizable
Feature: The record kinds, link kinds, workflows and requirement rules are stored definitions (FDW-9096)
  The DocumentRecord connection saves, reads and removes the definition kinds that DocumentRecordsStored.feature and DocumentRecordsVocabularies.feature do not cover,
  on a real DocumentRecordsDb. A definition is read at the level asked for, saved again in place, refused when it has no name, and removed with a second removal
  refused as not found. A requirement rule also keeps the parts the upgrade of FDW-9097 states: its name, its assignee, its due days and what it opens after.

  Background:
    Given a DocumentRecordsDb on SQL Server for the definition kinds and a tenant and an organization of its own

  Scenario Outline: A <kind> saved for the tenant and one saved for the organization are read at the level asked for
    When the <kind> definition "alpha" is saved for the tenant as "Alpha"
    And the <kind> definition "beta" is saved for the organization as "Beta"
    Then the organization finds the <kind> definitions "alpha,beta"
    And the tenant finds the <kind> definitions "alpha"
    And another tenant finds the <kind> definitions ""

    Examples:
      | kind       |
      | RecordKind |
      | LinkKind   |
      | Workflow   |

  Scenario Outline: A <kind> saved again replaces its name and keeps one row
    Given the <kind> definition "alpha" is saved for the tenant as "Alpha"
    When the <kind> definition "alpha" is saved again for the tenant as "Alpha renamed"
    Then the tenant finds the <kind> definitions "alpha"
    And the tenant finds the <kind> definition "alpha" named "Alpha renamed"

    Examples:
      | kind       |
      | RecordKind |
      | LinkKind   |
      | Workflow   |

  Scenario Outline: A <kind> with no name is refused and nothing is written
    When the <kind> definition "blank" is saved for the tenant as " "
    Then the definition is refused as DocumentDefinitionBodyInvalid
    And the tenant finds the <kind> definitions ""

    Examples:
      | kind       |
      | RecordKind |
      | LinkKind   |
      | Workflow   |

  Scenario Outline: A removed <kind> is not read and a second removal says it is not there
    Given the <kind> definition "alpha" is saved for the tenant as "Alpha"
    When the <kind> definition "alpha" is removed from the tenant
    Then the tenant finds the <kind> definitions ""
    When the <kind> definition "alpha" is removed from the tenant
    Then the definition removal is refused as DocumentDefinitionNotFound

    Examples:
      | kind       |
      | RecordKind |
      | LinkKind   |
      | Workflow   |

  Scenario: A workflow keeps its description and a workflow without one keeps none
    When the workflow "described" is saved for the tenant with the description "Two signatures"
    And the workflow "plain" is saved for the tenant with no description
    Then the tenant finds the workflow "described" with the description "Two signatures"
    And the tenant finds the workflow "plain" with no description

  Scenario: A requirement rule keeps its record kind, document type, assignee, due days and what it opens after
    When the requirement rule "title" is saved for the tenant with
      | Name        | RecordKind | ExpectedDocumentType | Assignee   | DueDays | OpensAfter |
      | Title check | Pole       | Title                | Role:clerk | 14      | review     |
    Then the tenant finds the requirement rule "title" with
      | Name        | RecordKind | ExpectedDocumentType | Assignee   | DueDays | OpensAfter |
      | Title check | Pole       | Title                | Role:clerk | 14      | review     |

  Scenario: A requirement rule with no assignee, no due days and nothing it opens after reads them as none
    When the requirement rule "title" is saved for the tenant with
      | Name        | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      | Title check | Pole       | Title                |          |         |            |
    Then the tenant finds the requirement rule "title" with
      | Name        | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      | Title check | Pole       | Title                |          |         |            |

  Scenario: A requirement rule saved again replaces every part, and the parts that are now none read as none
    Given the requirement rule "title" is saved for the tenant with
      | Name        | RecordKind | ExpectedDocumentType | Assignee   | DueDays | OpensAfter |
      | Title check | Pole       | Title                | Role:clerk | 14      | review     |
    When the requirement rule "title" is saved again for the tenant with
      | Name          | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      | Title checked | Parcel     | Deed                 |          |         |            |
    Then the tenant finds the requirement rule "title" with
      | Name          | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      | Title checked | Parcel     | Deed                 |          |         |            |
    And the tenant finds 1 requirement rule definitions

  Scenario: A requirement rule saved for the organization is read at the organization's level and not at the tenant's
    When the requirement rule "title" is saved for the organization with
      | Name        | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      | Title check | Pole       | Title                |          |         |            |
    Then the organization finds 1 requirement rule definitions
    And the tenant finds 0 requirement rule definitions

  Scenario: A requirement rule with no name is refused and nothing is written
    When the requirement rule "title" is saved for the tenant with
      | Name | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      |      | Pole       | Title                |          |         |            |
    Then the definition is refused as DocumentDefinitionBodyInvalid
    And the tenant finds 0 requirement rule definitions

  Scenario: A requirement rule with an assignee of a kind that does not exist is refused when it is read
    Given a requirement rule "title" stored with the assignee kind "Nobody"
    When the tenant's requirement rules are read
    Then the definition read is refused as DocumentDefinitionBodyInvalid

  Scenario: A removed requirement rule is not read and a second removal says it is not there
    Given the requirement rule "title" is saved for the tenant with
      | Name        | RecordKind | ExpectedDocumentType | Assignee | DueDays | OpensAfter |
      | Title check | Pole       | Title                |          |         |            |
    When the requirement rule "title" is removed from the tenant
    Then the tenant finds 0 requirement rule definitions
    When the requirement rule "title" is removed from the tenant
    Then the definition removal is refused as DocumentDefinitionNotFound
