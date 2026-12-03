# The infra pipeline may grant only the roles listed in infra/platform/roles.tf (workload_assignable_roles), and never to itself:
# a new kind of role here goes into that list first, or the apply fails with an authorization error that names a condition (ADR-0027).
locals {
  function_roles = {
    blob  = { scope = azurerm_storage_account.main.id, role = "Storage Blob Data Owner" }
    queue = { scope = azurerm_storage_account.main.id, role = "Storage Queue Data Contributor" }
    table = { scope = azurerm_storage_account.main.id, role = "Storage Table Data Contributor" }
    vault = { scope = azurerm_key_vault.main.id, role = "Key Vault Secrets User" }
    # Wrap and unwrap with the session key only: no other key, no secret values.
    session_key = { scope = azurerm_key_vault_key.session.resource_versionless_id, role = "Key Vault Crypto Service Encryption User" }
  }

  operator_roles = {
    secrets = { scope = azurerm_key_vault.main.id, role = "Key Vault Secrets Officer" }
    blob    = { scope = azurerm_storage_account.main.id, role = "Storage Blob Data Contributor" }
    table   = { scope = azurerm_storage_account.main.id, role = "Storage Table Data Contributor" }
    queue   = { scope = azurerm_storage_account.main.id, role = "Storage Queue Data Contributor" }
    # TgLogin encrypts the session it uploads.
    session_key = { scope = azurerm_key_vault_key.session.resource_versionless_id, role = "Key Vault Crypto Service Encryption User" }
  }
}

# The function's managed identity: access to data and secrets without keys.
resource "azurerm_role_assignment" "function" {
  for_each             = local.function_roles
  scope                = each.value.scope
  role_definition_name = each.value.role
  principal_id         = azurerm_function_app_flex_consumption.main.identity[0].principal_id
}

# The operators group (infra/platform/): set secrets in Key Vault, upload the Telegram session (TgLogin), reset the chat binding (ChatBinding table)
# and start a job on demand (tools/run-now.cs puts a message into the run-now queue).
resource "azurerm_role_assignment" "operators" {
  for_each             = local.operator_roles
  scope                = each.value.scope
  role_definition_name = each.value.role
  principal_id         = local.operators_group_object_id
  principal_type       = "Group"
}

# Before ADR-0027 whoever ran Terraform granted itself these. The infra pipeline may not delete them (Key Vault Crypto Officer is outside
# its allow-list), so Terraform forgets them without deleting; the migration removes them together with the old pipeline identity.
removed {
  from = azurerm_role_assignment.terraform_storage
  lifecycle {
    destroy = false
  }
}

removed {
  from = azurerm_role_assignment.terraform_keys
  lifecycle {
    destroy = false
  }
}
