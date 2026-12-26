@FDW-10876 @P0 @Scheduling
Feature: The Quartz engine holds a schedule by its Id
  A schedule's name is unique within its tenant only. Two tenants with a schedule of one name shared one Quartz job, and neither schedule fired. Every job and
  trigger is held by the schedule's Id, and the jobs a persistent Quartz store still holds by name are removed before a schedule is stored.

  Scenario: Two tenants with a schedule of one name each have their own job
    Given an enabled Cron schedule "Nightly" of the tenant "Alpha"
    And an enabled Cron schedule "Nightly" of the tenant "Beta"
    When the reconciliation pass runs on the engine
    Then the engine holds one job for each schedule, by its Id and with its own pipeline

  Scenario: The jobs an earlier version stored by name are removed
    Given an enabled Cron schedule "Nightly" of the tenant "Alpha"
    And the engine still holds by name the job of "Nightly" with its trigger, the job of "On demand" with none, and a fire of "Nightly" to send again
    When the reconciliation pass runs on the engine
    Then the engine holds one job for each schedule, by its Id and with its own pipeline
    And the engine holds no fire to send again

  Scenario: A second pass keeps what the first one stored
    Given an enabled Cron schedule "Nightly" of the tenant "Alpha"
    When the reconciliation pass runs on the engine
    And the reconciliation pass runs on the engine
    Then the engine holds one job for each schedule, by its Id and with its own pipeline

  Scenario: No schedule is stored while the jobs held by name cannot be removed
    Given an enabled Cron schedule "Nightly" of the tenant "Alpha"
    And the engine cannot be reached to remove the jobs held by name
    When the reconciliation pass fails on the engine
    Then the engine holds no job
