@nonparallelizable
Feature: Which hosts an Azure Key Vault address may be on is a setting
  An Azure Key Vault secret manager's address must be an https address on a host the Azure Key Vault type accepts (FDW-8804). The type declares
  the public cloud's suffix, .vault.azure.net, and a host that registers its services can change the list, so a vault in another Azure cloud or on a
  managed HSM can be saved. The refusal lists the suffixes in force, and nothing is assumed when they cannot be read.

  Scenario: A vault on the public cloud's host is accepted when no host changes the setting
    Given an Azure vault row "Vault" at "https://stub.vault.azure.net/"
    When the vault row is saved
    Then the vault row is accepted

  Scenario: An address on another host is refused, and the refusal lists the accepted suffix
    Given an Azure vault row "Vault" at "https://stub.vault.azure.cn/"
    When the vault row is saved
    Then the vault row is refused over "VaultUri"
    And the vault refusal lists the suffix ".vault.azure.net"

  Scenario: A host that sets other suffixes accepts a vault on one of them
    Given a host that sets the accepted vault host suffixes to ".vault.azure.cn, .managedhsm.azure.net"
    And an Azure vault row "Vault" at "https://stub.managedhsm.azure.net/"
    When the vault row is saved
    Then the vault row is accepted

  Scenario: A host that sets other suffixes no longer accepts the type's default, and the refusal lists the ones in force
    Given a host that sets the accepted vault host suffixes to ".vault.azure.cn, .managedhsm.azure.net"
    And an Azure vault row "Vault" at "https://stub.vault.azure.net/"
    When the vault row is saved
    Then the vault row is refused over "VaultUri"
    And the vault refusal lists the suffix ".vault.azure.cn"
    And the vault refusal lists the suffix ".managedhsm.azure.net"

  Scenario: An address that is not https is refused on an accepted host
    Given an Azure vault row "Vault" at "http://stub.vault.azure.net/"
    When the vault row is saved
    Then the vault row is refused over "VaultUri"

  Scenario Outline: A list that cannot be used refuses the save and states that the hosts are not declared
    Given a host that sets the accepted vault host suffixes to <list>
    And an Azure vault row "Vault" at "https://stub.vault.azure.net/"
    When the vault row is saved
    Then the vault row is refused
    And the vault refusal states "declares no usable VaultHostSuffixes"

    Examples:
      | list         |
      | nothing      |
      | a blank one  |
