# ---------- The custom role ----------

# A capability, not a resource: manage the lifecycle of Key Vault keys (create, rotate, change the rotation policy, delete) without
# being able to use them. Built-in roles have no such split, and "Key Vault Crypto Officer" can unwrap (ADR-0027). Left out:
# wrap, unwrap, encrypt, decrypt, sign and verify (using a key); backup (a copy could be restored into another vault); release;
# and import, which would let someone install a key whose private part they know. Keys are always generated inside the vault.
resource "azurerm_role_definition" "key_lifecycle_manager" {
  name        = "Key Vault Key Lifecycle Manager (${var.name_prefix})"
  scope       = azurerm_resource_group.main.id
  description = "Creates, rotates and deletes Key Vault keys without being able to use, export or import them."

  permissions {
    data_actions = [
      "Microsoft.KeyVault/vaults/keys/*",
      "Microsoft.KeyVault/vaults/keyrotationpolicies/*",
    ]
    not_data_actions = [
      "Microsoft.KeyVault/vaults/keys/wrap/action",
      "Microsoft.KeyVault/vaults/keys/unwrap/action",
      "Microsoft.KeyVault/vaults/keys/encrypt/action",
      "Microsoft.KeyVault/vaults/keys/decrypt/action",
      "Microsoft.KeyVault/vaults/keys/sign/action",
      "Microsoft.KeyVault/vaults/keys/verify/action",
      "Microsoft.KeyVault/vaults/keys/backup/action",
      "Microsoft.KeyVault/vaults/keys/release/action",
      "Microsoft.KeyVault/vaults/keys/import/action",
    ]
  }

  assignable_scopes = [azurerm_resource_group.main.id]
}

# The role was named "Session Key Manager" before it became generic; a rename updates it in place, so its assignments stay.
moved {
  from = azurerm_role_definition.session_key_manager
  to   = azurerm_role_definition.key_lifecycle_manager
}

# ---------- What the infra pipeline may grant ----------

# The roles infra/roles.tf grants to the function's identity and the operators group. The infra pipeline can grant these and nothing
# else, and never to a pipeline identity: a new kind of role in infra/roles.tf goes into this list first.
locals {
  workload_assignable_roles = toset([
    "Storage Blob Data Owner",
    "Storage Blob Data Contributor",
    "Storage Queue Data Contributor",
    "Storage Table Data Contributor",
    "Key Vault Secrets User",
    "Key Vault Secrets Officer",
    "Key Vault Crypto Service Encryption User",
  ])
}

data "azurerm_role_definition" "workload_assignable" {
  for_each = local.workload_assignable_roles
  name     = each.value
  scope    = data.azurerm_subscription.current.id
}

locals {
  assignable_role_ids    = join(", ", sort([for role in data.azurerm_role_definition.workload_assignable : basename(role.id)]))
  pipeline_principal_ids = join(", ", sort([for sp in azuread_service_principal.pipeline : sp.object_id]))
  # Every group this layer creates (identities.tf). A new group is added here too, so the workload layer may grant it roles.
  platform_group_ids = join(", ", sort([azuread_group.operators.object_id]))

  # ABAC (attribute-based) condition on "Role Based Access Control Administrator". Creating a role assignment is allowed only for a role
  # in the list above, and only to a group of this layer or to a service principal (the function's managed identity, whose id is
  # unknown here) that is not one of the pipelines: never to a person, another group or a pipeline itself. Deleting one is allowed
  # for the listed roles to anyone but the pipelines, so that the workload layer can remove what it granted earlier.
  role_assignment_condition = <<-EOT
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
     )
     OR
     (
      @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.assignable_role_ids}}
      AND
      (
       @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {${local.platform_group_ids}}
       OR
       (
        @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
        AND
        @Request[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {${local.pipeline_principal_ids}}
       )
      )
     )
    )
    AND
    (
     (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
     )
     OR
     (
      @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.assignable_role_ids}}
      AND
      @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAllValues:GuidNotEquals {${local.pipeline_principal_ids}}
     )
    )
  EOT
}

# ---------- The infra pipeline ----------

# Creates and changes the resources inside the workload's resource group, nothing outside it.
resource "azurerm_role_assignment" "infra_contributor" {
  scope                = azurerm_resource_group.main.id
  role_definition_name = "Contributor"
  principal_id         = azuread_service_principal.pipeline["infra"].object_id
  principal_type       = "ServicePrincipal"
}

# Grants the workload roles (infra/roles.tf), fenced by the condition above.
resource "azurerm_role_assignment" "infra_role_assignments" {
  scope                = azurerm_resource_group.main.id
  role_definition_name = "Role Based Access Control Administrator"
  principal_id         = azuread_service_principal.pipeline["infra"].object_id
  principal_type       = "ServicePrincipal"
  condition            = local.role_assignment_condition
  condition_version    = "2.0"
}

# Creates and rotates the tg-session key (infra/keyvault.tf) without being able to unwrap it.
resource "azurerm_role_assignment" "infra_session_key" {
  scope              = azurerm_resource_group.main.id
  role_definition_id = azurerm_role_definition.key_lifecycle_manager.role_definition_resource_id
  principal_id       = azuread_service_principal.pipeline["infra"].object_id
  principal_type     = "ServicePrincipal"
}

# Reads and writes the workload state. No other storage data role: the app's blobs, tables and queues stay out of reach.
resource "azurerm_role_assignment" "infra_state" {
  scope                = local.state_container_scope
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azuread_service_principal.pipeline["infra"].object_id
  principal_type       = "ServicePrincipal"
}

# Reads this layer's outputs (terraform_remote_state in infra/platform.tf), never writes them.
resource "azurerm_role_assignment" "infra_platform_state" {
  scope                = local.platform_state_container_scope
  role_definition_name = "Storage Blob Data Reader"
  principal_id         = azuread_service_principal.pipeline["infra"].object_id
  principal_type       = "ServicePrincipal"
}

# ---------- The deploy pipeline ----------

# Uploads the code package to the function app. No data, secrets or role changes.
resource "azurerm_role_assignment" "deploy_website" {
  scope                = azurerm_resource_group.main.id
  role_definition_name = "Website Contributor"
  principal_id         = azuread_service_principal.pipeline["deploy"].object_id
  principal_type       = "ServicePrincipal"
}

# ---------- The operators group ----------

# Rotating the session key by hand (docs/user-guide/configuration.md) and creating it when an operator runs infra/ locally.
resource "azurerm_role_assignment" "operators_session_key" {
  scope              = azurerm_resource_group.main.id
  role_definition_id = azurerm_role_definition.key_lifecycle_manager.role_definition_resource_id
  principal_id       = azuread_group.operators.object_id
  principal_type     = "Group"
}

# Running either layer locally against the remote state (both containers).
resource "azurerm_role_assignment" "operators_state" {
  scope                = azurerm_storage_account.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azuread_group.operators.object_id
  principal_type       = "Group"
}
