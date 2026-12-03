# The platform layer's outputs (infra/platform/): the groups this layer grants roles to. Read from its state, which the infra pipeline
# may read but not write, so the workload layer needs no rights in Entra ID and no copied object ids (ADR-0027).
data "terraform_remote_state" "platform" {
  backend = "azurerm"
  config = {
    resource_group_name  = var.state_resource_group_name
    storage_account_name = var.state_storage_account_name
    container_name       = var.platform_state_container
    key                  = "platform.tfstate"
    use_azuread_auth     = true
  }
}

locals {
  operators_group_object_id = data.terraform_remote_state.platform.outputs.operators_group_object_id
}
