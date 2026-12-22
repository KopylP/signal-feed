# Split Azure access into a platform layer and a workload layer

- Status: Accepted
- Date: 2026-12-03
- Deciders: Maintainer

## Context

Until now one App Registration (`signal-feed-deploy`, created by hand, [ADR-0004](0004-run-terraform-from-a-manual-workflow.md)) served both pipelines: the code deploy that runs on every push to `main`,
and the manual `infra` workflow. Terraform needed broad rights, so that one identity held:

- Contributor and Role Based Access Control Administrator on the whole subscription, with no condition: in effect Owner.
- Key Vault Crypto Officer on the vault (`roles.tf`), which includes `unwrapKey`.
- Storage Blob Data Contributor on the app's storage account.

Together these let the deploy job download the `tg-session` blob and unwrap its data key: the full MTProto session of the reader account.
So [ADR-0017](0017-encrypt-the-telegram-session-with-a-key-vault-key.md)'s promise that storage access alone does not reveal the session did not hold for the pipeline.
The deploy job runs automatically and uses third-party actions pinned by tag, so code merged into `main` or a compromised action could take over both the Telegram account and the subscription.
The federated credential trusted any job on `refs/heads/main`, with no approval step. Found in the project review on 2026-12-03.

## Decision

We split Azure access into two Terraform layers with separate state, identity and owner, as platform teams do:

- **Platform layer** (`infra/platform/`), applied locally by the subscription Owner. It creates:
  - the resource group and the state storage;
  - an App Registration per pipeline, each trusting one GitHub Environment (`environment:infra`, `environment:production`);
  - an operators security group;
  - a custom role that manages the session key but cannot use it;
  - every role the pipelines hold.
- **Workload layer** (`infra/`), applied by the `infra` workflow after an approval in its GitHub Environment. It creates the resources inside the group and grants roles only to the function's identity and the operators group.
  - The grant is fenced by an ABAC condition on the pipeline's RBAC Administrator role. It allows only an allow-list of data roles, and only to a group the platform layer created or to a service principal that is not a pipeline: never to a person and never to the pipelines themselves.
  - The workload layer learns the groups from the platform layer's outputs (`terraform_remote_state`), so the infra identity needs no rights in Entra ID.
  - The two states live in separate containers. The infra identity writes its own state and may only read the platform's.
- **Deploy** uses its own identity, which holds only Website Contributor on the resource group.

## Options considered

- **Keep one identity and narrow its roles**: less setup, but the deploy that runs on every push would still carry Terraform's rights, and Terraform cannot narrow the roles of the identity it runs as.
- **Two identities created by hand with `az` commands**: closes the gap, but the roles, the custom role and the ABAC condition would live in a shell snippet that drifts and is hard to review.
- **Platform and workload layers in Terraform (chosen)**: every right is code that goes through a pull request. A new kind of role needs a platform change that only the Owner applies, and a pipeline can never grant itself anything.
- **Let the infra identity read groups in Entra ID (Microsoft Graph `Group.Read.All`)**: no copied ids, but it is a tenant-wide permission that needs admin consent and reaches far beyond the resource group, only to look up one id. Rejected for remote state.
- **GitHub Environments created by Terraform (`integrations/github`)**: reproducible, but needs a GitHub token with admin rights on the repository, one more powerful secret for two objects that rarely change. They are created by hand, with the steps in `docs/developer-guide/ci-cd.md`.

## Consequences

- **What changes:**
  - The deploy identity cannot read storage or Key Vault, nor change roles.
  - The infra identity has no storage data role. The `azurerm` provider runs with `data_plane_available = false`, because containers and queues use the Resource Manager and tables `azapi` ([ADR-0019](0019-keep-storage-keys-off-and-manage-tables-through-arm.md)).
  - The infra identity manages the session key but cannot wrap, unwrap or back it up.
  - People get their data roles through the operators group, not as a personal object id.
- **What it does not close:** the infra identity is Contributor on the resource group, so it can still deploy code into the function app (or change the vault's permission model) and act through the app's identity.
  That is why it sits behind a manual run with a required reviewer: its protection is the approval, not its roles.
- **Cost:** none. Security groups and role assignment conditions work on Entra ID Free; nothing new has a standing cost.
- **Harder now:**
  - First-time setup is a local `terraform apply` of the platform layer by an Owner, plus two GitHub Environments.
  - Adding a new kind of role to `infra/roles.tf` needs its name in the platform allow-list first. Otherwise the workload apply fails with an authorization error that names the condition.
- **Migration** for an existing installation (import of the resource group and state storage, then removal of the old identity) is described in `docs/developer-guide/identity-and-access.md`.
- **Follow-up:**
  - Narrow Website Contributor to a custom "Function Code Deployer" role once the exact actions a Flex Consumption deploy needs are confirmed.
  - Consider pinning third-party actions by commit SHA. Today `.github/CLAUDE.md` pins them to a major version.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
2026-12-03: The custom role is now the generic "Key Vault Key Lifecycle Manager" (manage keys without using them), a capability like a role in a corporate catalog rather than one named for the session key. It also loses `keys/import/action`: keys are always generated in the vault, and an imported key could be one whose private part someone knows. The platform layer still defines it, because the infra pipeline holds it.
2026-12-22: The follow-up on actions is done: every action, first-party ones too, is pinned to a commit SHA with its version in a comment (`WorkflowTests`), and Dependabot updates them.
