@upgrade @nonparallelizable @FDW-9097 @FDW-9101
Feature: A DocumentRecordsDb of 1.8.0 that holds rows is upgraded by FDW-9097.sql and its rows read correctly through the DocumentRecord connection (FDW-9096)
  A durable DocumentRecordsDb of 1.8.0 is upgraded in this order: scripts/migrations/FDW-9097.sql, then the databases publish, which makes the tables 1.8.0 did not have. The script
  states the value the existing rows take (Required and Searchable are false, a requirement rule's Name is its Code) and prints the number of rows of each statement. It stops,
  changing nothing, when doc.RecordRequirement or doc.ReminderEntry holds a row, because a requirement has no truthful Status and a reminder no truthful rule, level, channel
  or delivery. A second run changes nothing.

  Each scenario builds its own scratch database from the DocumentRecordsDb files of a databases checkout at 1.8.0, puts 1.8.0 rows in it, runs the script as sqlcmd runs it,
  and drops the database. The publish is stood in by making each table 1.8.0 lacks from the files under test. Nothing is read from an existing database. Without
  FDW_TEST_MSSQL_CONNECTION, FDW_TEST_DOCUMENTRECORDS_DDL (the folder under test) and FDW_TEST_DOCUMENTRECORDS_DDL_1_8_0 (the folder at 1.8.0) each scenario is skipped,
  and the skip shows in the run.

  Background:
    Given a DocumentRecordsDb in the shape of 1.8.0 and a tenant of its own

  Scenario: The definitions of 1.8.0 read correctly through the connection after the script and the publish
    Given the 1.8.0 database holds the attributes
      | Code   | Name   | DataType | AppliesTo |
      | colour | Colour | Text     | Document  |
      | pole   | Pole   | Number   | Record    |
    And the 1.8.0 database holds the requirement rules
      | Code  | RecordKind | ExpectedDocumentType |
      | title | Pole       | Title                |
    And the 1.8.0 database holds the document types
      | Code   | Name   |
      | permit | Permit |
    And the 1.8.0 database holds the workflow stages
      | Code   | Name   | DocumentType | StageOrder |
      | review | Review | permit       | 2          |
    When FDW-9097.sql runs
    And the publish adds the tables 1.8.0 lacks
    Then the script upgraded the database
    And the script printed "doc.AttributeDefinition.Required: 2 attribute(s) set to 0."
    And the script printed "doc.AttributeDefinition.Searchable: 2 attribute(s) set to 0."
    And the script printed "doc.RequirementRuleDefinition: 1 rule(s) given their Code as Name"
    And the tenant reads the attribute "colour" with
      | Name   | DataType | AppliesTo | Required | Searchable | Choices | ChoicesFrom |
      | Colour | Text     | Document  | false    | false      |         |             |
    And the tenant reads the attribute "pole" with
      | Name | DataType | AppliesTo | Required | Searchable | Choices | ChoicesFrom |
      | Pole | Number   | Record    | false    | false      |         |             |
    And the tenant reads the requirement rule "title" with
      | RecordKind | ExpectedDocumentType | Name  | Assignee | DueDays | OpensAfter |
      | Pole       | Title                | title |          |         |            |
    And the tenant reads the document type "permit" with
      | Name   | Description | Attributes | Workflow | Custodian | Classification | HideAfterRecordedDays | PurgeAfterHiddenDays | CopyRules | SettingsJson |
      | Permit |             |            |          |           |                |                       |                      |           |              |
    And the tenant reads the workflow stage "review" with
      | Name   | DocumentType | Order | Workflow | DaysAllowed | ApprovedBy | Marks |
      | Review | permit       | 2     |          |             |            |       |
    And the six tables the script changes have the columns and constraints of a database built from the new files

  Scenario: A database of 1.8.0 that holds no row is upgraded too and the script says there was nothing to state
    When FDW-9097.sql runs
    Then the script upgraded the database
    And the script printed "doc.AttributeDefinition.Required: nothing to do."
    And the script printed "doc.AttributeDefinition.Searchable: nothing to do."
    And the script printed "doc.RequirementRuleDefinition: nothing to do."
    And the six tables the script changes have the columns and constraints of a database built from the new files

  Scenario: A second run changes nothing
    Given the 1.8.0 database holds the attributes
      | Code   | Name   | DataType | AppliesTo |
      | colour | Colour | Text     | Document  |
    And the 1.8.0 database holds the requirement rules
      | Code  | RecordKind | ExpectedDocumentType |
      | title | Pole       | Title                |
    When FDW-9097.sql runs
    And the database is noted
    And FDW-9097.sql runs again
    Then the script upgraded the database
    And the script printed "doc.AttributeDefinition.Required: nothing to do."
    And the script printed "doc.AttributeDefinition.Searchable: nothing to do."
    And the script printed "doc.RequirementRuleDefinition: nothing to do."
    And the database is as it was when it was noted

  Scenario: A requirement of 1.8.0 stops the script before it changes anything
    Given the 1.8.0 database holds the attributes
      | Code   | Name   | DataType | AppliesTo |
      | colour | Colour | Text     | Document  |
    And the 1.8.0 database holds a requirement of an organization
    And the database is noted
    When FDW-9097.sql runs
    Then the script refused, saying "FDW-9097 stopped BEFORE changing anything: doc.RecordRequirement holds 1 row(s) and doc.ReminderEntry holds 0 row(s)"
    And the script refused, saying "Operator: 1) export the rows"
    And the database is as it was when it was noted

  Scenario: A reminder of 1.8.0 stops the script before it changes anything
    Given the 1.8.0 database holds the attributes
      | Code   | Name   | DataType | AppliesTo |
      | colour | Colour | Text     | Document  |
    And the 1.8.0 database holds a requirement of an organization
    And the 1.8.0 database holds a reminder about that requirement
    And the database is noted
    When FDW-9097.sql runs
    Then the script refused, saying "doc.RecordRequirement holds 1 row(s) and doc.ReminderEntry holds 1 row(s)"
    And the database is as it was when it was noted

  Scenario: After the operator exports and deletes the rows the refusal names, the script runs and the definitions read correctly
    Given the 1.8.0 database holds the attributes
      | Code   | Name   | DataType | AppliesTo |
      | colour | Colour | Text     | Document  |
    And the 1.8.0 database holds a requirement of an organization
    And the 1.8.0 database holds a reminder about that requirement
    When FDW-9097.sql runs
    Then the script refused, saying "FDW-9097 stopped BEFORE changing anything"
    When the operator exports and deletes the rows the refusal names
    And FDW-9097.sql runs again
    And the publish adds the tables 1.8.0 lacks
    Then the script upgraded the database
    And the tenant reads the attribute "colour" with
      | Name   | DataType | AppliesTo | Required | Searchable | Choices | ChoicesFrom |
      | Colour | Text     | Document  | false    | false      |         |             |
    And the six tables the script changes have the columns and constraints of a database built from the new files

  Scenario: A host of 1.8.0 cannot save a requirement or record or list a reminder on the upgraded database, and its reads of definitions and requirements keep working
    Given the 1.8.0 database holds the attributes
      | Code   | Name   | DataType | AppliesTo |
      | colour | Colour | Text     | Document  |
    When FDW-9097.sql runs
    And the publish adds the tables 1.8.0 lacks
    Then the script upgraded the database
    And SQL Server refuses the statement of 1.8.0 that saves a requirement with error 515
    And SQL Server refuses the statement of 1.8.0 that records a reminder with error 207
    And SQL Server refuses the statement of 1.8.0 that lists reminders with error 207
    And the statement of 1.8.0 that reads attributes still runs
    And the statement of 1.8.0 that reads requirements still runs
