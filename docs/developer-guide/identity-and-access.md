# Identity and access

**Audience:** the Owner of the Azure subscription and developers who change `infra/`, the pipelines or who may do what.
Why it is built this way: [ADR-0027](../adr/0027-split-azure-access-into-a-platform-layer-and-a-workload-layer.md). How the pipelines run: [CI/CD](ci-cd.md).

## Two layers, three actors

Access is split the way platform teams split it. A **platform layer** decides who exists and what each identity may do.
A **workload layer** builds the app inside those limits. Each layer has its own Terraform state, its own identity and its own owner.

| Actor | Runs | Applies | May do |
|---|---|---|---|
| **Owner** (you) | `terraform apply` in `infra/platform/`, locally with `az login`, rarely | the platform layer | everything: creates the identities, the group, the custom role, and grants the pipelines their roles |
| **`<prefix>-github-infra`** | the `infra` workflow, by hand, after a reviewer approves it in the `infra` environment | the workload layer (`infra/`) | create resources inside `rg-<prefix>` and grant allow-listed roles to the function and the operators group |
| **`<prefix>-github-deploy`** | `build-test-deploy`, on every push to `main`, in the `production` environment | the code | upload the package to the Function App, nothing else |

![The Owner applies the platform layer, which creates the Entra ID identities and the operators group, the resource group rg-tfstate with the state storage, and the resource group rg-prefix with the pipelines' roles. The infra workflow, after an approval, applies the workload layer, which creates the Function App, storage, Key Vault and monitoring inside rg-prefix and grants the roles of the function and the group. The deploy workflow uploads the code to the Function App](images/identity-layers.drawio.svg)

Both pipeline identities sign in with OIDC and have no secret to leak or rotate. Each trusts exactly one GitHub Environment.
Azure issues a token only to a job that names that environment (federated subject `repo:<owner>/<repo>:environment:<name>`), and the `infra` environment asks a reviewer first.

## Who holds which role

![Four cards. The infra identity holds Contributor, RBAC Administrator with the ABAC condition and Key Vault Key Lifecycle Manager on rg-prefix, Blob Data Contributor on the tfstate container and Blob Data Reader on tfstate-platform. The deploy identity holds Website Contributor. The operators group holds Key Vault Key Lifecycle Manager and state access from the platform layer, and Key Vault Secrets Officer, Blob, Table and Queue Data Contributor and Crypto Service Encryption User on the key from the workload layer. The function identity holds Blob Data Owner, Queue and Table Data Contributor, Key Vault Secrets User and Crypto Service Encryption User on the key, all from the workload layer](images/identity-roles.drawio.svg)

| Principal | Role | Scope | Granted by |
|---|---|---|---|
| `<prefix>-github-infra` | Contributor | `rg-<prefix>` | platform |
| | Role Based Access Control Administrator, with the [condition](#the-abac-condition) | `rg-<prefix>` | platform |
| | Key Vault Key Lifecycle Manager (custom) | `rg-<prefix>` | platform |
| | Storage Blob Data Contributor | container `tfstate` (its own state) | platform |
| | Storage Blob Data Reader | container `tfstate-platform` (the platform's outputs) | platform |
| `<prefix>-github-deploy` | Website Contributor | `rg-<prefix>` | platform |
| `sg-<prefix>-operators` | Key Vault Key Lifecycle Manager (custom) | `rg-<prefix>` | platform |
| | Storage Blob Data Contributor | state storage account | platform |
| | Key Vault Secrets Officer | Key Vault | workload |
| | Storage Blob, Table and Queue Data Contributor | app storage account (TgLogin, `ChatBinding`, `run-now`) | workload |
| | Key Vault Crypto Service Encryption User | key `tg-session` (TgLogin encrypts the session) | workload |
| Function App (system-assigned) | Storage Blob Data Owner, Queue and Table Data Contributor | app storage account | workload |
| | Key Vault Secrets User | Key Vault | workload |
| | Key Vault Crypto Service Encryption User | key `tg-session` | workload |

The code lives in `infra/platform/roles.tf` (platform) and `infra/roles.tf` (workload).

**Key Vault Key Lifecycle Manager** is a custom role made by the platform layer. Like a role in a corporate catalog it names a capability, not a resource: manage keys without using them.
It creates, rotates and deletes keys and their rotation policies. It cannot wrap, unwrap, encrypt, decrypt, sign, verify, back up, release or import a key.
Terraform needs exactly this to create `tg-session`, and it can never open the session with it. Import is left out because keys are always generated inside the vault (ADR-0017): an imported key could be one whose private part someone knows.
The platform defines it because the infra pipeline holds it, and a pipeline never defines or grants its own rights. Built-in roles have no such split (Key Vault Crypto Officer can unwrap).

**People get roles through `sg-<prefix>-operators`, never one by one.** Adding a colleague, or removing a former owner ([handover](../user-guide/handover.md)), is a change of the members in `infra/platform/terraform.tfvars`, not of roles.
The pipelines and the function hold their roles directly, because each has its own set.
A new group (for example read-only access to logs) is defined in `infra/platform/identities.tf`, added to `platform_group_ids` and to an output, and gets its roles from the workload layer.

## The ABAC condition

ABAC (attribute-based access control) is a condition attached to a role assignment: Azure checks the attributes of each request against it and refuses what does not match.
The infra identity's "Role Based Access Control Administrator" carries one (`role_assignment_condition` in `infra/platform/roles.tf`). It may **create** a role assignment only when both hold:

- the role is one of seven data roles: Storage Blob Data Owner and Contributor, Storage Queue and Table Data Contributor, Key Vault Secrets User and Officer, Key Vault Crypto Service Encryption User;
- the principal is a group the platform layer created, or a service principal (the function's managed identity) that is not one of the two pipelines.

It may **delete** a role assignment of those roles from anyone but the pipelines. So the infra pipeline cannot:
- give itself or the deploy identity a role;
- grant Owner, Contributor or Key Vault Crypto Officer to anyone;
- grant a person a role directly.

A new kind of role in `infra/roles.tf` goes into `workload_assignable_roles` in `infra/platform/roles.tf` first, and the Owner applies the platform layer. Otherwise the infra apply fails with `AuthorizationFailed` and a message that names a condition.

## How a change goes through

| Change | Where | Who applies |
|---|---|---|
| The function needs a role that is already allow-listed | `infra/roles.tf`, pull request | the `infra` workflow, after the approval |
| A new kind of role | `infra/platform/roles.tf` (allow-list), then `infra/roles.tf` | the Owner locally, then the `infra` workflow |
| A pipeline needs more rights | `infra/platform/roles.tf` | only the Owner |
| Someone joins or leaves the operators | `operator_object_ids` in `infra/platform/terraform.tfvars` | the Owner |
| A new group | `infra/platform/identities.tf` and `roles.tf` (`platform_group_ids`), an output, then `infra/roles.tf` | the Owner, then the `infra` workflow |
| A role granted by hand in the portal | not done: the next apply of the owning layer removes or ignores it | — |

The workload layer reads the groups from the platform layer's outputs (`data "terraform_remote_state" "platform"` in `infra/platform.tf`).
So the infra identity needs no permission in Entra ID, and nobody copies object ids between the layers. Renaming an output of `infra/platform/outputs.tf` breaks the workload layer.

The two states live in separate containers of the state storage. The infra identity writes `tfstate` and only reads `tfstate-platform`, so it cannot rewrite the state the Owner applies.
The account has its keys off, versioning and 30-day soft delete, so a damaged state can be restored.

## Who rotates what

| What | Who | How |
|---|---|---|
| Key `tg-session` | Key Vault itself | the rotation policy in `infra/keyvault.tf`: a new version every 90 days, each version expires after a year |
| The key's rotation policy | the infra pipeline | Terraform, with Key Vault Key Lifecycle Manager |
| An early key rotation (a leaked session copy, a handover) | an operator | [Rotating the session key](../user-guide/configuration.md#rotating-the-session-key), with Key Vault Key Lifecycle Manager from the group |
| Secrets (OpenAI, bot token, pairing key, webhook secret) | an operator | `az keyvault secret set`, with Key Vault Secrets Officer from the group |
| Pipeline credentials | nothing to rotate | OIDC: a short-lived token per run, no client secret |
| Storage account keys | nothing to rotate | off (`shared_access_key_enabled = false`) |

## First-time setup

You need Owner on the subscription and the right to create App Registrations and groups in Entra ID. In a personal tenant both are yours.

1. **Platform layer.**
   ```bash
   az login && export ARM_SUBSCRIPTION_ID=$(az account show --query id -o tsv)
   cd infra/platform
   cp terraform.tfvars.example terraform.tfvars   # github_repository and operator_object_ids (yourself); github_subject_prefix only for a repository with immutable OIDC subjects
   terraform init && terraform apply
   ```
2. **Move its state** to the storage it has just created. Copy `backend.tf.example` to `backend.tf`, put in the outputs `state_resource_group_name`, `state_storage_account_name` and `platform_state_container_name`, then run `terraform init -migrate-state`.
   Run `az login` again first: your token learns about the new group membership only after a fresh sign-in.
   If the backend answers 403, wait a few minutes for the role to propagate.
3. **GitHub Environments** (Settings → Environments), created by hand once:
   - `infra`: required reviewer (you), deployment branches: only `main`, variable `AZURE_CLIENT_ID` = output `infra_client_id`.
   - `production`: no reviewer, deployment branches: only `main`, variable `AZURE_CLIENT_ID` = output `deploy_client_id`.
   - Repository variables: `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `TFSTATE_RESOURCE_GROUP`, `TFSTATE_STORAGE_ACCOUNT` from the outputs (the full table is in [CI/CD](ci-cd.md#github-variables)).

   The same environments through the API, if you prefer commands (fill in the ids):
   ```bash
   gh api -X PUT repos/<owner>/<repo>/environments/infra --input - <<'EOF'
   {"reviewers":[{"type":"User","id":<your-github-user-id>}],"deployment_branch_policy":{"protected_branches":false,"custom_branch_policies":true}}
   EOF
   gh api -X POST repos/<owner>/<repo>/environments/infra/deployment-branch-policies -f name=main -f type=branch
   gh api -X POST repos/<owner>/<repo>/environments/infra/variables -f name=AZURE_CLIENT_ID -f value=<infra_client_id>
   ```
   Do the same for `production` without `reviewers`.
4. **Workload layer:** run the `infra` workflow (plan, then with `apply`) and approve it. Or apply `infra/` locally, as in [installation](../user-guide/installation.md#step-2-create-the-azure-resources).

## Migrating from the single pipeline identity

An installation made before ADR-0027 has one App Registration (`signal-feed-deploy`) with subscription-wide roles, a resource group created by `infra/` and a state storage created by hand.
Nothing is recreated, and the app keeps running throughout.

1. **Import what exists into the platform layer.**
   Set `state_resource_group_name` and `state_storage_account_name` in `infra/platform/terraform.tfvars` to the names you created. Then, in `infra/platform`, after `terraform init`:
   ```bash
   SUB=$(az account show --query id -o tsv)
   terraform import azurerm_resource_group.main /subscriptions/$SUB/resourceGroups/rg-signalfeed
   terraform import azurerm_resource_group.state /subscriptions/$SUB/resourceGroups/rg-tfstate
   terraform import azurerm_storage_account.state /subscriptions/$SUB/resourceGroups/rg-tfstate/providers/Microsoft.Storage/storageAccounts/<state-account>
   terraform import azurerm_storage_container.state /subscriptions/$SUB/resourceGroups/rg-tfstate/providers/Microsoft.Storage/storageAccounts/<state-account>/blobServices/default/containers/tfstate
   terraform apply
   ```
   The apply turns the state account's keys off. From then on every backend signs in with Entra ID: add `use_azuread_auth = true` to a local `infra/backend.tf`, as in `infra/backend.tf.example`.
   Then move the platform state as in step 2 of the first-time setup.
2. **GitHub:** create the two environments (step 3 above), delete the repository variables `AZURE_CLIENT_ID`, `TF_DEPLOYER_OBJECT_ID` and `TF_LOCATION`, and check that `TFSTATE_RESOURCE_GROUP` and `TFSTATE_STORAGE_ACCOUNT` are set.
3. **Apply the workload layer** from `main` with the `infra` workflow. The plan should:
   - forget the resource group (`removed`) and the old Terraform-identity roles;
   - replace your personal data roles with the group's;
   - set `https_only` and turn basic publishing authentication off;
   - change nothing else.
4. **Deploy** once (push to `main` or run `build-test-deploy`) and check that the code arrives.
5. **Remove the old identity** and the roles Terraform forgot:
   ```bash
   OLD=$(az ad app list --display-name signal-feed-deploy --query "[0].appId" -o tsv)
   az role assignment list --assignee $OLD --all --query "[].id" -o tsv | xargs -r az role assignment delete --ids
   az ad app delete --id $OLD
   ME=$(az ad signed-in-user show --query id -o tsv)   # if you ever ran infra/ locally, it granted you Crypto Officer
   az role assignment delete --assignee $ME --role "Key Vault Crypto Officer" --scope $(az keyvault show -n <key-vault> --query id -o tsv)
   ```

## Limits

- **The infra identity can still reach the app's data indirectly.** As Contributor on the resource group it can deploy code into the Function App, or change the Key Vault permission model, and act as the app's identity. Its protection is the manual run with a required reviewer, not its roles.
- **The ABAC condition admits any service principal that is not a pipeline,** because the function's identity does not exist yet when the platform layer runs. The infra pipeline cannot create service principals, but it could grant an allow-listed role to one that already exists in the tenant.
- **Website Contributor is broader than a deploy needs:** it can also change the app's settings or stop it. A custom "Function Code Deployer" role is a follow-up.
- **The platform layer runs only from the Owner's machine.** That is deliberate: no pipeline holds the right to create identities or grant roles.
