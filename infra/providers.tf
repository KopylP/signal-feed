terraform {
  required_version = ">= 1.5"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.50"
    }
    # Writes the Function App's App Settings exactly, see function.tf (azurerm injects one we do not want).
    azapi = {
      source  = "Azure/azapi"
      version = "~> 2.0"
    }
  }
}

# The subscription comes from the ARM_SUBSCRIPTION_ID environment variable.
provider "azurerm" {
  features {
    # Terraform never touches the storage data plane: containers and queues go through the Resource Manager (storage_account_id)
    # and tables through azapi (ADR-0019). So whoever runs Terraform needs no blob, table or queue data role, and the infra
    # pipeline cannot read the app's blobs, the Telegram session among them (ADR-0027).
    storage {
      data_plane_available = false
    }
  }
}

# Signs in like azurerm: ARM_USE_OIDC, ARM_CLIENT_ID, ARM_TENANT_ID and ARM_SUBSCRIPTION_ID.
provider "azapi" {}
