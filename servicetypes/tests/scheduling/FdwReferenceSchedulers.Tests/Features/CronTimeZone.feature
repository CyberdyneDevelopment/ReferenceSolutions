@FDW-8150 @P1 @Scheduling
Feature: A cron schedule with no time zone, or one that does not exist, is refused with a code
  A cron schedule fires in the time zone it states; nothing stands in for one it does not state (FDW-8150). The Quartz cron kind looked the zone up
  directly, so a schedule with none or with one the host does not know threw out of the translation instead of answering a failure, and the
  reconciliation pass could stop on it and leave every schedule after it unreconciled. It now answers REFQUARTZ-60001 for a missing zone and
  REFQUARTZ-60008 for an unknown one, as it answers a missing cron expression.

  Scenario: A cron schedule that states no time zone is refused, naming the field
    Given a "Cron" schedule "Nightly report" in the time zone "" to create
    When the engine is asked to create it
    Then the creation is refused with the code "REFQUARTZ-60001"
    And the refusal says "TimeZoneId"

  Scenario: A cron schedule whose time zone does not exist is refused, naming the zone
    Given a "Cron" schedule "Nightly report" in the time zone "Not/AZone" to create
    When the engine is asked to create it
    Then the creation is refused with the code "REFQUARTZ-60008"
    And the refusal says "Not/AZone"

  Scenario: Changing a cron schedule to a time zone that does not exist is refused
    Given a "Cron" schedule "Nightly report" in the time zone "Not/AZone" to create
    When the engine is asked to update it
    Then the creation is refused with the code "REFQUARTZ-60008"

  Scenario: A cron schedule in a time zone that exists is translated as before
    Given a "Cron" schedule "Nightly report" in the time zone "America/Chicago" to create
    When the engine is asked to create it
    Then the creation is accepted
