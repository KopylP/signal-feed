# Encrypt the Telegram session with a Key Vault key

- Status: Accepted
- Date: 2026-11-25
- Deciders: Maintainer

## Context

The Telegram session blob (`tg-session/wtelegram.session`) is the reader account: whoever holds it reads Telegram as that account.
Since ADR-0016 the same container also holds `login-attempt.json`, the sign-in in progress (phone, login code, SRP proof of the 2FA password).
Both were readable by anyone with blob read access: the function, the deployer, and anyone with a storage account key or SAS (shared keys are not disabled).
Azure Storage encrypts at rest, but it decrypts for every reader, so it does not narrow who can read the blobs.

## Decision

We encrypt both blobs in code with envelope encryption. Each blob is AES-256-GCM with a data key; the data key is wrapped with an RSA-3072 key
(`tg-session`) in the existing Key Vault (RSA-OAEP-256), and the blob carries the wrapped key and the key version (`Shared/TelegramSession/SessionEnvelope`).
The header and the blob name are authenticated. A process wraps one data key and reuses it with fresh nonces; a key read from a blob is unwrapped once and cached.
Terraform creates the key (Key Vault generates it, so no secret reaches the state) and grants "Key Vault Crypto Service Encryption User" on that key only
to the function and the deployer (`TgLogin`). The app setting `SessionKeyId` names the versionless key; the app refuses to start in Azure without it.
A session stored before this change is read once and written back encrypted.
The key rotates itself: a Key Vault rotation policy makes a new version every 90 days (versions expire after a year), with no function or pipeline of ours.
A process always writes with its own data key wrapped by the current version, never with a key it read, so every rewritten blob moves to the newest version.

## Options considered

- **Customer-managed key for the storage account**: Terraform only, but Azure decrypts for every reader, so storage access alone still reads the session.
- **Encrypt with a secret (a symmetric key) in Key Vault**: simple, but the key itself would be readable by the function and handed around; a Key Vault key never leaves the vault.
- **Wrap every write in Key Vault**: no key in memory between writes, but a call to Key Vault on every session flush and every poll of the sign-in.
- **A timer function that rotates the key and re-encrypts the blobs**: full control, but more code and a broader role for the function; Key Vault already rotates on a schedule, and the blobs are rewritten often enough.
- **Envelope encryption with a cached data key (chosen)**: storage access alone shows ciphertext, Key Vault is called about once per process, and the key can be rotated.

## Consequences

Reading the session now needs both blob access and the key role, and Key Vault audit logs show who unwrapped. The function and the deployer keep both, so this
protects against storage-only access (keys, SAS, a leaked connection string, a backup), not against a compromised function. A blob names its key version, and only
versions of `SessionKeyId` are accepted, so a blob cannot make the app send its token to another vault. Deleting or disabling the key makes the session unreadable:
sign in again. Rotating the key needs no migration: new writes use the new version, the session within an hour. Disabling old versions after a rotation
makes old copies unreadable (`docs/user-guide/configuration.md`, "Rotating the session key"). Locally against Azurite (no `SessionKeyId`) the blobs stay in clear.
`TgLogin` needs `SESSION_KEY_ID`. Whoever runs Terraform needs "Key Vault Crypto Officer" on the vault, which Terraform grants; the first apply may need a rerun
while that role propagates.

## Updates

<!-- Append dated notes only (YYYY-MM-DD: note). Never rewrite the sections above after acceptance. -->
2026-12-03: Whoever runs Terraform no longer gets "Key Vault Crypto Officer". The platform layer grants a custom "Session Key Manager" role that creates and rotates the key but cannot wrap, unwrap or back it up, and the pipeline identities hold no storage data role, so neither pipeline can read the session ([ADR-0027](0027-split-azure-access-into-a-platform-layer-and-a-workload-layer.md)). People who run `TgLogin` get the key role through the operators group.
