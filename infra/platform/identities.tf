# One App Registration per pipeline. Each trusts exactly one GitHub Environment, so a token is issued only to a job that names it:
# the infra job waits there for a reviewer's approval, the deploy job does not.
locals {
  pipelines = {
    infra = {
      display_name = "${var.name_prefix}-github-infra"
      environment  = "infra"
      description  = "Runs terraform plan and apply for the workload layer (infra/) from the infra workflow."
    }
    deploy = {
      display_name = "${var.name_prefix}-github-deploy"
      environment  = "production"
      description  = "Deploys the function app code from the build-test-deploy workflow."
    }
  }
}

resource "azuread_application" "pipeline" {
  for_each         = local.pipelines
  display_name     = each.value.display_name
  description      = each.value.description
  sign_in_audience = "AzureADMyOrg"
  owners           = [data.azuread_client_config.current.object_id]
}

resource "azuread_service_principal" "pipeline" {
  for_each    = local.pipelines
  client_id   = azuread_application.pipeline[each.key].client_id
  description = each.value.description
  owners      = [data.azuread_client_config.current.object_id]
}

resource "azuread_application_federated_identity_credential" "pipeline" {
  for_each       = local.pipelines
  application_id = azuread_application.pipeline[each.key].id
  display_name   = "github-${each.value.environment}"
  description    = "GitHub Actions jobs of ${var.github_repository} in the ${each.value.environment} environment."
  issuer         = "https://token.actions.githubusercontent.com"
  subject        = "${var.github_subject_prefix != "" ? var.github_subject_prefix : "repo:${var.github_repository}"}:environment:${each.value.environment}"
  audiences      = ["api://AzureADTokenExchange"]
}

# People get their access through this group, never one by one: adding or removing someone changes the membership, not the roles.
# The workload layer grants the group its data roles (infra/roles.tf); this layer grants it the session key and the state.
# Groups are created and filled only here: the pipelines have no rights in Entra ID. A new group also goes into platform_group_ids
# (roles.tf) and into an output, so that the workload layer may grant it roles.
resource "azuread_group" "operators" {
  display_name     = "sg-${var.name_prefix}-operators"
  description      = "Operators of Signal Feed: secrets, TgLogin, run-now, the session key and local Terraform runs."
  security_enabled = true
  owners           = [data.azuread_client_config.current.object_id]
  members          = var.operator_object_ids
}
