variable "location" {
  description = "Azure region of the resource group and the state storage. Use the same region as the workload layer (infra/)."
  type        = string
  default     = "westeurope"
}

variable "name_prefix" {
  description = "Resource name prefix: 3-11 lowercase letters or digits. Must match name_prefix of the workload layer (infra/), which finds its resource group as rg-<prefix>."
  type        = string
  default     = "signalfeed"

  validation {
    condition     = can(regex("^[a-z0-9]{3,11}$", var.name_prefix))
    error_message = "name_prefix must be 3-11 lowercase letters or digits."
  }
}

variable "github_repository" {
  description = "GitHub repository whose workflows may sign in to Azure, as owner/name exactly as GitHub spells it (the OIDC subject is case-sensitive)."
  type        = string

  validation {
    condition     = can(regex("^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$", var.github_repository))
    error_message = "github_repository must look like owner/name."
  }
}

variable "github_subject_prefix" {
  description = "The repository part of the OIDC subject when the repository uses immutable subjects (owner@id/name@id, see the sub_claim_prefix from `gh api repos/<owner>/<repo>/actions/oidc/customization/sub`). Empty: repo:<github_repository>."
  type        = string
  default     = ""
}

variable "operator_object_ids" {
  description = "Object IDs of the people in the operators group, yourself included (az ad signed-in-user show --query id -o tsv). The group gets the data roles people need: secrets, TgLogin, run-now."
  type        = list(string)

  validation {
    condition     = length(var.operator_object_ids) > 0
    error_message = "Add at least one operator (yourself)."
  }
}

variable "state_resource_group_name" {
  description = "Resource group of the Terraform state storage. Keep the name of an existing one when you import it."
  type        = string
  default     = "rg-tfstate"
}

variable "state_storage_account_name" {
  description = "Name of the Terraform state storage account. Empty: st<prefix>tf<hash>. Set it to the name of an existing account when you import it."
  type        = string
  default     = ""
}

variable "state_container_name" {
  description = "Blob container of the workload layer's state (infra/). The infra pipeline may read and write it."
  type        = string
  default     = "tfstate"
}

variable "platform_state_container_name" {
  description = "Blob container of this layer's state. Only the operators write it; the infra pipeline may only read it (the workload layer reads its outputs)."
  type        = string
  default     = "tfstate-platform"
}
