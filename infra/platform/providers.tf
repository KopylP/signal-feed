terraform {
  required_version = ">= 1.5"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.50"
    }
    # App Registrations, their federated credentials and the operators group live in Entra ID.
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.0"
    }
  }
}

# The subscription comes from the ARM_SUBSCRIPTION_ID environment variable. This layer is applied by the subscription Owner from
# their own machine (az login), never by a pipeline: it creates the identities the pipelines run as.
provider "azurerm" {
  features {
    # The state storage account has its keys off, and nothing here needs its data plane: containers go through the Resource Manager.
    storage {
      data_plane_available = false
    }
  }
}

provider "azuread" {}
