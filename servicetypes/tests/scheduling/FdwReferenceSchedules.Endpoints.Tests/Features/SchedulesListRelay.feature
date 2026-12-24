@FDW-8485 @P1 @Scheduling
Feature: The API host's schedules list answers what the scheduler answers
  A caller of the API host who lists schedules sends a search, ids, a sort and a page, and gets the scheduler's page back. The relay used to pass on
  only the tag and answer a bare array, so a search was ignored and the whole list came back. It now forwards the whole query as sent and relays the
  scheduler's answer as it came: its status, its content type and its body, a refusal with its code and a schedule it left out (FDW-8360) included.

  Scenario: The caller's whole query reaches the scheduler as sent
    Given the scheduler answers 200 "application/json" with
      """
      {"items":[],"skip":10,"take":5,"totalCount":0,"hasMore":false,"leftOut":[]}
      """
    When a caller lists schedules with the query "?q=zzScheduleOne&tag=a&tag=b,c&id=x&id=y&skip=10&take=5&sort=name&total=true"
    Then the scheduler is asked for "/api/v1/schedules?q=zzScheduleOne&tag=a&tag=b,c&id=x&id=y&skip=10&take=5&sort=name&total=true"

  Scenario: A list asked for with no query asks the scheduler for the bare route
    Given the scheduler answers 200 "application/json" with
      """
      {"items":[],"skip":0,"take":100,"totalCount":0,"hasMore":false,"leftOut":[]}
      """
    When a caller lists schedules with no query
    Then the scheduler is asked for "/api/v1/schedules"

  Scenario: The scheduler's page comes back as it was sent, a left-out schedule included
    Given the scheduler answers 200 "application/json" with
      """
      {"items":[{"name":"Nightly report","implementation":"Cron"}],"skip":0,"take":100,"totalCount":1,"hasMore":false,"leftOut":[{"name":"Old window","implementation":"Window","code":"SERVICES-61006","message":"No implementation is attached to the stored schedule"}]}
      """
    When a caller lists schedules with no query
    Then the caller is answered 200 "application/json" with the same body

  Scenario: A refusal comes back with its status, its content type and its body
    Given the scheduler answers 403 "application/problem+json" with
      """
      {"status":403,"detail":"The caller may not read schedules","code":"AUTHORIZATION-100001"}
      """
    When a caller lists schedules with the query "?q=x"
    Then the caller is answered 403 "application/problem+json" with the same body

  Scenario: A scheduler that cannot be reached is told apart from an answer
    Given the scheduler cannot be reached
    When a caller lists schedules with the query "?q=x"
    Then the list is refused with the code "RSTPROXYANSWERS-70012"
    And nothing is written to the caller

  Scenario: A scheduler that does not answer in time is told apart from one that cannot be reached
    Given the scheduler does not answer in time
    When a caller lists schedules with no query
    Then the list is refused with the code "RSTPROXYANSWERS-110002"
    And nothing is written to the caller
