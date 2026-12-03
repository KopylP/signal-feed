# The values for GitHub (Settings → Environments → infra / production → Variables) and for the workload layer.

output "infra_client_id" {
  description = "AZURE_CLIENT_ID of the infra environment."
  value       = azuread_application.pipeline["infra"].client_id
}

output "deploy_client_id" {
  description = "AZURE_CLIENT_ID of the production environment."
  value       = azuread_application.pipeline["deploy"].client_id
}

output "tenant_id" {
  description = "AZURE_TENANT_ID (repository variable)."
  value       = data.azurerm_client_config.current.tenant_id
}

output "subscription_id" {
  description = "AZURE_SUBSCRIPTION_ID (repository variable)."
  value       = data.azurerm_client_config.current.subscription_id
}

output "operators_group_object_id" {
  description = "operators_group_object_id of the workload layer (TF_OPERATORS_GROUP_OBJECT_ID)."
  value       = azuread_group.operators.object_id
}

output "resource_group_name" {
  description = "The workload's resource group."
  value       = azurerm_resource_group.main.name
}

output "state_resource_group_name" {
  description = "TFSTATE_RESOURCE_GROUP."
  value       = azurerm_resource_group.state.name
}

output "state_storage_account_name" {
  description = "TFSTATE_STORAGE_ACCOUNT."
  value       = azurerm_storage_account.state.name
}

output "state_container_name" {
  description = "TFSTATE_CONTAINER."
  value       = azurerm_storage_container.state.name
}
