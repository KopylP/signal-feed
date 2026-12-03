data "azurerm_client_config" "current" {}

data "azurerm_subscription" "current" {}

data "azuread_client_config" "current" {}

locals {
  # The same suffix as the workload layer (infra/main.tf), so both layers derive names from one formula.
  suffix             = substr(sha1("${data.azurerm_client_config.current.subscription_id}-${var.name_prefix}"), 0, 6)
  state_storage_name = var.state_storage_account_name != "" ? var.state_storage_account_name : substr("st${var.name_prefix}tf${local.suffix}", 0, 24)

  tags = {
    project    = "signal-feed"
    managed_by = "terraform"
    layer      = "platform"
  }
}

# The workload's resource group. It is created here, not in infra/, so that the infra pipeline's roles stop at this group
# instead of covering the whole subscription. infra/ reads it as a data source.
resource "azurerm_resource_group" "main" {
  name     = "rg-${var.name_prefix}"
  location = var.location
  tags     = local.tags
}

# Terraform state of both layers. Keys are off, so the backends sign in with Entra ID (use_azuread_auth); versioning and soft delete
# let a damaged or deleted state be restored.
resource "azurerm_resource_group" "state" {
  name     = var.state_resource_group_name
  location = var.location
  tags     = local.tags
}

resource "azurerm_storage_account" "state" {
  name                            = local.state_storage_name
  resource_group_name             = azurerm_resource_group.state.name
  location                        = azurerm_resource_group.state.location
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  min_tls_version                 = "TLS1_2"
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  tags                            = local.tags

  blob_properties {
    versioning_enabled = true

    delete_retention_policy {
      days = 30
    }

    container_delete_retention_policy {
      days = 30
    }
  }
}

# One container per layer, so that the infra pipeline can write its own state but only read this layer's: it cannot rewrite
# what the Owner applies. Role assignments are scoped to a container by its Resource Manager ID (locals below).
resource "azurerm_storage_container" "state" {
  name                  = var.state_container_name
  storage_account_id    = azurerm_storage_account.state.id
  container_access_type = "private"
}

resource "azurerm_storage_container" "platform_state" {
  name                  = var.platform_state_container_name
  storage_account_id    = azurerm_storage_account.state.id
  container_access_type = "private"
}

locals {
  state_container_scope          = "${azurerm_storage_account.state.id}/blobServices/default/containers/${azurerm_storage_container.state.name}"
  platform_state_container_scope = "${azurerm_storage_account.state.id}/blobServices/default/containers/${azurerm_storage_container.platform_state.name}"
}
