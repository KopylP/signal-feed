data "azurerm_client_config" "current" {}

locals {
  # Globally unique names get a stable suffix derived from the subscription and the prefix.
  suffix         = substr(sha1("${data.azurerm_client_config.current.subscription_id}-${var.name_prefix}"), 0, 6)
  storage_name   = substr("st${var.name_prefix}${local.suffix}", 0, 24)
  key_vault_name = substr("kv-${var.name_prefix}-${local.suffix}", 0, 24)
  function_name  = "func-${var.name_prefix}-${local.suffix}"

  # On every resource that takes tags (the RG tags do not inherit): cost and ownership filters in Azure.
  tags = {
    project    = "signal-feed"
    managed_by = "terraform"
  }
}

# The resource group belongs to the platform layer (infra/platform/), so that the infra pipeline's roles stop at it (ADR-0027).
data "azurerm_resource_group" "main" {
  name = "rg-${var.name_prefix}"
}

# Created by this layer before ADR-0027: forget it without deleting it; infra/platform/ imports it.
removed {
  from = azurerm_resource_group.main
  lifecycle {
    destroy = false
  }
}
