Feature: An Azure Key Vault secret manager reads its client secret from another secret manager
  A configuration row never holds a secret (FDW-8561). A row that signs in as a service principal states the secret manager
  that holds its client secret and the key it is stored under. A row that holds a secret itself is refused, when it is saved
  and when the secret manager is built, and no answer or log line shows the secret.

  Scenario Outline: A save of a row that holds a secret is refused without showing it
    Given an Azure vault row "Vault" that signs in with "<method>"
    And the row holds the secret "planted-value-8561" in "<field>"
    When the row is saved
    Then the save is refused over "<field>"
    And neither the answer nor the log shows "planted-value-8561"

    Examples:
      | method           | field               |
      | ServicePrincipal | ClientSecret        |
      | ManagedIdentity  | ClientSecret        |
      | Certificate      | CertificatePassword |

  Scenario Outline: A stored row that holds a secret builds no secret manager
    Given an Azure vault row "Vault" that signs in with "<method>"
    And the row holds the secret "planted-value-8561" in "<field>"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-21011"
    And the refusal states "<field>"
    And no client secret was read
    And neither the answer nor the log shows "planted-value-8561"

    Examples:
      | method           | field               |
      | ServicePrincipal | ClientSecret        |
      | ManagedIdentity  | ClientSecret        |
      | Certificate      | CertificatePassword |

  Scenario Outline: A valid row still saves
    Given an Azure vault row "Vault" that signs in with "<method>"
    When the row is saved
    Then the save is accepted

    Examples:
      | method           |
      | ServicePrincipal |
      | ManagedIdentity  |
      | Certificate      |
      | DeviceCode       |

  Scenario: A row whose old secret fields were cleared to empty text still saves
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the row holds the secret "" in "ClientSecret"
    And the row holds the secret "" in "CertificatePassword"
    When the row is saved
    Then the save is accepted

  Scenario: The referenced client secret signs in and a secret is read
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the secret manager "Store" holds "resolved-value-8561" under the key "azure-client"
    And the Azure vault holds "database-password" under the key "Db"
    When the Azure vault "Vault" is resolved
    And the secret "Db" is read from it
    Then the read answers "database-password"
    And the sign-in sent the client secret "resolved-value-8561"
    And the row still holds no secret
    And neither the answer nor the log shows "resolved-value-8561"

  Scenario Outline: A missing part of the reference is refused
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the row states no "<field>"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-21010"
    And the refusal states "<field>"
    And no client secret was read

    Examples:
      | field                   |
      | ClientSecretManagerName |
      | ClientSecretKeyName     |

  Scenario: An unknown secret manager passes its own failure up
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And there is no secret manager "Store"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61005"
    And the failure keeps the code that looking up "Store" gives

  Scenario: A failed read of the client secret passes its own failure up
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And reading the client secret fails with "SecretKeyRequired"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61005"
    And the failure keeps the code "SecretKeyRequired"

  Scenario: A cancelled read of the client secret stays a cancel
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And reading the client secret is cancelled
    When the Azure vault "Vault" is resolved
    Then the resolve is cancelled

  Scenario: A secret manager whose client secret is in itself is refused
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the client secret of "Vault" is in the secret manager "Vault"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61007"

  Scenario: Two secret managers whose client secrets are in each other are refused
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And an Azure vault row "Other" that signs in with "ServicePrincipal"
    And the client secret of "Vault" is in the secret manager "Other"
    And the client secret of "Other" is in the secret manager "Vault"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61007"

  Scenario: A loop through a secret manager of another kind is refused
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the secret manager "Store" reads its own login secret from "Vault"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61007"

  Scenario: Resolving one secret manager twice is not a loop
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the secret manager "Store" holds "resolved-value-8561" under the key "azure-client"
    When the Azure vault "Vault" is resolved
    And the Azure vault "Vault" is resolved
    Then the secret manager is built

  Scenario: A factory that takes no client secret is refused before the secret is read, and the log says so
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the host's Azure factory takes no client secret
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-61006"
    And the log holds the event "61006"
    And no client secret was read

  Scenario: A failure while the secret manager is built with a client secret states the kind of error and not its text
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the row states "VaultUri" as "not-an-address"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-91001"
    And the refusal states "UriFormatException"
    And the refusal does not state "Invalid URI"

  Scenario: The client secret in the error text of a host's own credential type is never shown
    Given an Azure vault row "Vault" that signs in with "ThrowsWithItsSecret"
    And the secret manager "Store" holds "resolved-value-8561" under the key "azure-client"
    And the host's credential type has thrown nothing
    When the Azure vault "Vault" is resolved
    Then the host's credential type threw a text that holds "resolved-value-8561"
    And it is refused with "AZUREKEYVAULT-91001"
    And the log holds the event "91001"
    And the refusal states "InvalidOperationException"
    And neither the answer nor the log shows "resolved-value-8561"

  Scenario: A failure while the secret manager is built without a client secret still states its text
    Given an Azure vault row "Vault" that signs in with "ManagedIdentity"
    And the row states "VaultUri" as "not-an-address"
    When the Azure vault "Vault" is resolved
    Then it is refused with "AZUREKEYVAULT-91001"
    And the refusal states "Invalid URI"

  Scenario: A managed identity reads no client secret
    Given an Azure vault row "Vault" that signs in with "ManagedIdentity"
    When the Azure vault "Vault" is resolved
    Then the secret manager is built
    And no client secret was read
