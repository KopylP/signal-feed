# Changelog

What changed in Signal Feed and what the operator must do about it. Newest first.
This is not a commit log: only changes that alter behavior, a contract or a setting are listed.

Each pull request adds one section named by a random word, `## [falcon] - 2026-11-24`. After the deploy the pipeline puts the build version in front of the word:
`## [v2026.11.24.131-falcon] - 2026-11-24`, and uses the section as the release notes (ADR-0007).
The structure, categories and templates are in the `write-changelog` skill (`.claude/skills/write-changelog/SKILL.md`).
Categories, in order: Setup required, Contract changes, Added, Logic, Improved, Fixed, Security, Removed / Deprecated, Dependencies.

## [v2026.12.19.168-moss] - 2026-12-19

### Improved
- Telemetry goes to Application Insights through OpenTelemetry (Application Insights 3): the host and the functions write one trace per run, so the logs and calls of a function sit under its request ([ADR-0032](docs/adr/0032-send-telemetry-through-opentelemetry-with-application-insights-3.md)).
- Sampling keeps a fixed number of traces a second, with their logs, instead of adaptive sampling that always kept requests and exceptions; at this app's volume nothing is dropped, and the sampling settings in `host.json` are gone.

### Dependencies
- Application Insights 2.23 → 3.2 (Microsoft.Azure.Functions.Worker.ApplicationInsights 2.51 replaced by Microsoft.Azure.Functions.Worker.OpenTelemetry 1.2), Microsoft.Extensions.AI and Http.Resilience 10.11 → 11.1, Options.DataAnnotations 10.0 → 11.0, OpenAI 2.14 → 2.15, Microsoft.Agents.AI 1.28 → 1.29, Azure.Security.KeyVault.Keys 4.10 → 4.11, Telegram.Bot 22.10.5 → 22.10.5.2, WTelegramClient 4.4.11 → 4.4.13, Functions Storage Queues extension 5.5.5 → 5.5.6.

## [v2026.12.17.166-condor] - 2026-12-17

### Contract changes
- **Storage: `chat-messages` message body** (compatible)
  - Before: `updateId`, `text`, `reportId`, `chatId`, `sentAt`
  - After: the same, plus an optional `image` (`fileId`, `mediaType`); a message without it is read as before
  - Affects: nothing; questions already in the queue are answered as text
  - Migration: none
- **Storage: `chat-state/<chat id>.json`** (compatible)
  - Before: snapshot, handled update ids, session
  - After: the same, plus `albumIds` (the last 10 albums answered); a conversation saved before reads as one with none
  - Affects: nothing
  - Migration: none
- **Telegram messages: two new replies to a picture the chat cannot take** (compatible)
  - Before: a photo or image file was ignored without a reply
  - After: «Зображення завелике: надішліть до 5 МБ.» for a picture over 5 MB, «Цей формат зображення не підтримується: надішліть фото або файл JPEG, PNG чи WebP.» for another image format
  - Affects: nothing
  - Migration: none

### Added
- **Pictures in the chat**: the reader can send a photo, a screenshot or an image file with a question as its caption, or reply with a question to a message that has a photo, and the assistant answers about the picture ([how it works](docs/user-guide/how-it-works.md#asking-about-the-digest), ADR-0030).
  - Enable: on by default; the chat model in `OpenAIChatModel` must accept images (a model that does not answers «Не вдалося відповісти»)
  - Settings: none
  - Limits: one picture per question, up to 5 MB, JPEG, PNG or WebP (a photo is always taken); a picture without a caption is asked about as «Що на цьому зображенні?»; only the first picture of an album is answered; the assistant sees a picture only in the turn it came with, later it remembers only its own answer; voice, video and stickers are still ignored; a picture costs roughly a thousand more input tokens once

## [v2026.12.09.160-horizon] - 2026-12-09

### Fixed
- An alert message on the `to-alert` queue that cannot be read is dropped with a warning in the log, like the other queues, instead of being retried into `to-alert-poison`.

## [v2026.12.09.157-coral] - 2026-12-03

### Setup required
- **Platform layer apply**: required, to rename the role and remove the import permission
  - Where: the subscription Owner's machine, `terraform apply` in `infra/platform/`
  - Value: none; the plan shows the role `Session Key Manager (<prefix>)` updated in place to `Key Vault Key Lifecycle Manager (<prefix>)`, and the moved resource address. Its assignments to the infra pipeline and the operators group stay
  - Apply: any time; nothing in the app or the workflows depends on it

### Contract changes
- **Azure: the custom key role** (compatible)
  - Before: `Session Key Manager (<prefix>)`, which could also import a key
  - After: `Key Vault Key Lifecycle Manager (<prefix>)`: create, rotate and delete keys, never use, back up, release or import them
  - Affects: scripts or portal views that look the role up by its old name
  - Migration: none; the role keeps its id

### Security
- The infra pipeline and the operators can no longer import a key into Key Vault, so nobody can install a session key whose private part they know.

## [v2026.12.03.150-dolphin] - 2026-12-03

### Setup required
- **`infra` workflow run**: optional, any time after the merge
  - Where: GitHub Actions, workflow `infra` with apply (approved in the `infra` environment)
  - Value: none; it lowers the function's instance limit from 10 to 3 and raises the telemetry cap from 0.1 to 0.15 GB a day
  - Apply: the code does not depend on it and deploys as usual

### Contract changes
- **Telegram: a warning about poison queues** (compatible)
  - Before: only «⚠️ Не оцінено N постів» hinted at failed messages, and only for scoring
  - After: after the digest, while any poison queue holds messages: «⚠️ Є повідомлення, які не вдалося обробити», one line per queue (`to-score-poison: 3`), and how to clear them
  - Affects: nothing
  - Migration: none
- **App Setting `OpenAIReasoningEffort`** (compatible)
  - Before: scoring and the digest sent no reasoning effort, so the model used its default (`medium`)
  - After: `none`, `low`, `medium` or `high`, default `low`; also in the bot's models menu
  - Affects: nothing; an empty or missing value takes the default
  - Migration: none

### Added
- **Daily warning about poison queues**: a message that failed five times in any queue is named in Telegram after the digest, every day until the queue is empty ([troubleshooting](docs/user-guide/troubleshooting.md)).
  - Enable: on by default
  - Settings: none
  - Limits: once a day, with the digest; no Azure alert rule
- **`OpenAIReasoningEffort`**: how much the scoring and digest model thinks before answering ([configuration](docs/user-guide/configuration.md)).
  - Enable: on by default (`low`)
  - Settings: `OpenAIReasoningEffort` (default `low`)
  - Limits: none

### Logic
- **Scoring and digest: reasoning and output are bounded**
  - Before: the model's default reasoning (`medium`) and no output limit
  - After: `low` reasoning and an output limit per call (1000 tokens plus 300 per post for scoring, 16000 for the digest); an answer cut off at the limit fails with «The model reached the output limit»
  - Effect: scoring costs noticeably less; quality can be raised back with `OpenAIReasoningEffort`
- **Collecting: the posts of all sources are queued together**
  - Before: each source's posts went to the queue on their own, so an hourly run made scoring batches of one to three posts
  - After: one queue write per run, in batches of `ScoringBatchSize`, after all sources are read; read positions move only after it
  - Effect: fewer scoring calls for the same posts; a failed queue write is reported for every source of that run, which is read again next time
- **Collecting: a gap after an outage is read at most `RetentionDays` back**
  - Before: a known source read every message since its last position, however old
  - After: messages older than `RetentionDays` (2 by default) are skipped, and the read position still moves past them
  - Effect: after a long outage old news is no longer embedded, scored and then deleted

### Improved
- Reads of many posts filter by publication time in the table and fetch only the columns they need: the daily summary, `/stats` and the alert cooldown no longer download post text and vectors.
- Successful function runs are now logged to Application Insights too (`Host.Results` at `Information`), not only failures.

## [v2026.12.03.147-maple] - 2026-12-03

### Setup required
- **Immutable OIDC subjects**: a repository that uses them (`gh api repos/<owner>/<repo>/actions/oidc/customization/sub` shows `use_immutable_subject: true`) sets `github_subject_prefix` in `infra/platform/terraform.tfvars` to its `sub_claim_prefix` and applies the platform layer again, otherwise Azure rejects the pipelines' sign-in.
- **Platform layer `infra/platform/`**: required, before the next `infra` run and the next code deploy
  - Where: applied by the subscription Owner from their own machine (`terraform apply` in `infra/platform/`), never by a pipeline
  - Value: `github_repository` and `operator_object_ids` (yourself) in `infra/platform/terraform.tfvars`; an existing installation also sets `state_resource_group_name` and `state_storage_account_name` to its state storage and imports it with the resource group
  - Apply: the steps in [identity and access: migrating](docs/developer-guide/identity-and-access.md#migrating-from-the-single-pipeline-identity), in order: platform apply and state move, GitHub Environments, `infra` workflow, a deploy, then remove the old `signal-feed-deploy` identity
- **GitHub Environments `infra` and `production`**: required
  - Where: GitHub, Settings → Environments
  - Value: `infra` with you as required reviewer, `production` without; both accept only `main`; each has the variable `AZURE_CLIENT_ID` (outputs `infra_client_id` and `deploy_client_id`)
  - Apply: before the next run of either workflow; until then Azure sign-in fails with `AADSTS700213`
- **Remote Terraform backends sign in with Entra ID**: required for a local `infra/backend.tf`
  - Where: `infra/backend.tf` (local runs only; the workflow already does this)
  - Value: `use_azuread_auth = true`, as in `infra/backend.tf.example`: the platform layer turns the state account's keys off
  - Apply: before the next local `terraform init` against the remote state

### Contract changes
- **Terraform: the workload layer no longer creates the resource group** (breaking)
  - Before: `infra/` created `rg-<prefix>` (`azurerm_resource_group.main`)
  - After: `infra/platform/` creates it; `infra/` reads it and forgets its old resource without deleting it (`removed`)
  - Affects: a first apply of `infra/` before the platform layer fails because the group is missing
  - Migration: import the group into the platform layer first (see Setup required)
- **Terraform variables of `infra/`** (breaking)
  - Before: `deployer_object_id` (your object id), `location`
  - After: `state_storage_account_name` (required), `state_resource_group_name` (default `rg-tfstate`), `platform_state_container` (default `tfstate-platform`). Your roles go to the operators group, whose id is read from the platform's state. The region is the platform layer's `location`
  - Affects: `infra/terraform.tfvars` and the `infra` workflow
  - Migration: remove `deployer_object_id` and `location` from `terraform.tfvars` and set `state_storage_account_name`
- **GitHub Variables** (breaking)
  - Before: repository variables `AZURE_CLIENT_ID`, `TF_DEPLOYER_OBJECT_ID`, `TF_LOCATION`
  - After: `AZURE_CLIENT_ID` per environment; `TFSTATE_RESOURCE_GROUP` and `TFSTATE_STORAGE_ACCOUNT` also tell the workload layer where the platform's state is
  - Affects: both workflows
  - Migration: delete the three repository variables after creating the environments
- **Roles of people** (compatible)
  - Before: your user held the data roles (`deployer_object_id`) and, if you ran Terraform, Key Vault Crypto Officer
  - After: the operators group holds the data roles, Session Key Manager (rotate the key, no unwrap) and access to the state
  - Affects: after joining the group, run `az login` again before `TgLogin`, `run-now` or key commands
  - Migration: none; remove the old Crypto Officer assignment as the migration describes

### Security
- Neither pipeline can read the Telegram session any more:
  - the code deploy holds only Website Contributor;
  - the `infra` workflow runs only after an approval, with roles limited to the resource group;
  - the `infra` workflow cannot use the session key, cannot read the app's storage data, and may grant only allow-listed data roles, never to itself.
- The function app accepts only HTTPS and no longer accepts basic-authentication publishing, so no publishing password sits in the Terraform state.
- The Terraform state storage has its keys off, versioning and 30-day soft delete. The platform's state is in its own container, which the `infra` workflow can read but not write.

## [v2026.11.28.142-onyx] - 2026-11-28

### Contract changes
- **Telegram: how a prompt change is shown before the confirmation** (compatible)
  - Before: removed lines as «− <code>…</code>», added lines as «+ <code>…</code>», a reworded line twice
  - After: a legend «закреслене буде видалено, жирне додано»; a reworded line once, «✏️ …» with the removed words struck through and the added ones in bold (a change of spaces alone is named); other lines whole, 🔴 struck through when removed and 🟢 in bold when added; «…» for unchanged lines between changes of a rewrite, while a small edit shows its whole fragment with the unchanged lines as context; an edit that changes nothing says «без змін»
  - Affects: nothing
  - Migration: none

## [v2026.11.28.141-meteor] - 2026-11-28

### Contract changes
- **Prompt files: one editable brief per prompt and a fixed contract file instead of editable sections** (breaking)
  - Before: 16 marked sections inside `scoring.md`, `digest.md` and `chat.md` (`scoring-role`, `scoring-work`, `chat-style`, …), each edited and stored by its id
  - After: `scoring.md`, `digest.md`, `chat.md` are the editable briefs, `profile.md` (your work) is shared by scoring and the digest, and `scoring.contract.md`, `digest.contract.md`, `chat.contract.md` hold the fixed rules, which come last and take precedence
  - Affects: prompt edits made from the bot before this release are not read any more; every prompt starts from the shipped text. Waiting plans that change an old section are refused
  - Migration: none; to keep an earlier edit, ask the agent to make it again («додай у мої інтереси …»)
- **Chat tools: `propose_prompt_edit`, `propose_prompt_rewrite` and `propose_prompt_reset` take `prompt` (`scoring`, `digest`, `chat` or `profile`) instead of a section id** (breaking)
  - Before: `propose_prompt_rewrite(section, new_text)` with a section id such as `chat-style`
  - After: `propose_prompt_rewrite(prompt, new_text)` with the whole editable text of the prompt
  - Affects: nothing outside the agent
  - Migration: none
- **Storage: `settings/overrides.json` keeps the prompt texts under `promptTexts`** (breaking)
  - Before: `promptSections`, by section id
  - After: `promptTexts`, by `scoring`, `digest`, `chat`, `profile`; `promptSections` is ignored and dropped on the next write
  - Affects: the earlier prompt edits (see above)
  - Migration: none

### Logic
- **Prompts: what the owner can change from the chat**
  - Before: chosen sections of each prompt, one section per step; a section could not get a heading
  - After: the whole brief of a prompt or the shared `profile` (your work), up to 6000 characters each, with its own headings allowed; the fixed rules (output fields and limits, input format, tool names, the rules about data and confirmations) still cannot be changed, and a text cannot imitate them
  - Effect: «скороти промпт чату», «перепиши мою роботу» change one text; your work is edited once for scoring and the digest ([configuration](docs/user-guide/configuration.md#prompts-from-the-chat))

## [v2026.11.28.140-bison] - 2026-11-28

### Contract changes
- **Model I/O: the digest schema has a `skipped` field** (compatible)
  - Before: `overview`, `headlines`, `for_marketplace`, `notable`, `recommended`, `needs_verification`
  - After: also `skipped`, a note of up to 300 characters about the posts the model left out
  - Affects: nothing; an answer without it shows the count line only, as before
  - Migration: none
- **Telegram: the «📌 Можна пропустити» section** (compatible)
  - Before: only «Ще 12 постів (повторів — 4, менш важливих — 8).»
  - After: the model's note first, then the same count line under it; the section also appears when there is a note and no count
  - Affects: nothing
  - Migration: none
- **Prompt files: a new editable section `digest-skipped`** (compatible)
  - Before: the style of the "can be skipped" section could not be changed
  - After: «Digest: the "can be skipped" note» sets what the note says and how, from the chat like the other sections
  - Affects: nothing
  - Migration: none

### Added
- **The "can be skipped" note follows the prompt**: the model writes what kind of posts it left out and why, and you can change its style by asking the agent («у секції можна пропустити перелічуй теми через кому») ([configuration](docs/user-guide/configuration.md#prompts-from-the-chat))
  - Enable: on by default
  - Settings: none
  - Limits: the count line under it is written by code and stays fixed; the model sees only the posts selected for the digest (up to `DigestSize`)

## [v2026.11.28.138-marble] - 2026-11-28

### Contract changes
- **Prompt files: more editable sections** (compatible)
  - Before: 5 editable sections (`scoring-work`, `scoring-interests`, `scoring-scale`, `digest-about`, `chat-style`)
  - After: also `scoring-role`, `scoring-judging`, `digest-role`, `digest-judging`, `chat-role`, `chat-lookup`, `chat-choices`, `chat-actions`, `chat-settings-dialog`, `chat-memory`; the ids that existed keep their meaning and any text you set for them
  - Affects: nothing; a section you did not edit follows the shipped file
  - Migration: none
- **Storage: a new step kind in the waiting proposals of `settings/overrides.json`** (compatible)
  - Before: prompt steps are `EditPrompt` (8) and `ResetPrompt` (9)
  - After: also `RewritePrompt` (12)
  - Affects: rolling the app back to an earlier release while a rewrite waits for its tap: that plan is refused as unknown (asking the agent again fixes it)
  - Migration: none

### Added
- **Rewrite a whole prompt section from the chat**: ask the agent to rewrite or shorten a section as a whole («скороти промпт чату вдвічі»); the bot sends the lines that change (− removed, + added) and the length before and after, then the confirm button ([configuration](docs/user-guide/configuration.md#prompts-from-the-chat), ADR-0025)
  - Enable: on by default
  - Settings: none
  - Limits: only editable sections; the output fields and limits, the tool names and the data rules stay fixed

### Logic
- **Prompt edits: limits**
  - Before: at most 3 text edits per plan, a fragment up to 500 characters, a section up to 2000
  - After: at most 6 text steps (edits and rewrites) per plan, a fragment up to 1500 characters, a section up to 6000
  - Effect: a long section can now be cut or reworked from the bot

### Improved
- The chat prompt is about 11% shorter: the tool descriptions it repeated are left to the tools themselves, and much more of it is editable (about 3.9 of 9.5 thousand characters instead of 190 of 10.7).

## [v2026.11.28.134-anchor] - 2026-11-28

### Removed / Deprecated
- Removed the `posts-collected` queue and the `AlertSchedule` setting (Terraform variable `alert_schedule`, GitHub Variable `TF_ALERT_SCHEDULE`), unused since the alerts are decided by the scorer (ADR-0024); run `infra` with apply, and delete the GitHub Variable if it is set

## [v2026.11.28.133-lotus] - 2026-11-28

### Setup required
- **Queues `to-deduplicate`, `topics-to-follow`, `to-alert`**: required
  - Where: Terraform (`infra/storage.tf`)
  - Value: nothing to set; Terraform creates them
  - Apply: run `infra` with apply **before** this code deploys (three queues are added, nothing else). The old `posts-collected` queue and the `AlertSchedule` setting are removed by a later `infra` run, after the deploy
- **Followed topics from before this release**: optional
  - Where: the bot
  - Value: ask the agent to stop following each topic and follow it again («перестань стежити за X», then «стеж за X»)
  - Apply: after the deploy; until then those topics match by words only, because their vectors were never stored

### Contract changes
- **Functions and queues: the alert timer is gone, alerts are decided by the scorer and sent from a queue** (breaking)
  - Before: `AlertFunction` (timer `AlertSchedule`) chose and sent alerts every hour; the deduplication stage was `EmbeddingFunction` on `posts-collected`
  - After: `ScorerFunction` decides and publishes to `to-alert`, `AlertSenderFunction` sends; `FollowTopicFunction` (queue `topics-to-follow`) embeds a newly followed topic; `DeduplicationFunction` reads `to-deduplicate`
  - Affects: the `AlertSchedule` setting and the `alert` job of `run-now` no longer exist; messages left in `posts-collected` at the deploy are not processed (it is empty a few minutes after each hourly collection)
  - Migration: deploy right after an hourly collection has finished; then run `infra` again to drop `posts-collected` and `AlertSchedule`
- **`Posts`: a new column `WatchAlertedAt`; `AlertedAt` is now set when a group alert is decided** (compatible)
  - Before: `AlertedAt` was set when the group alert was sent; a followed-topic post had no mark
  - After: both marks are set at the decision, before the alert is queued; the post becomes `Sent` when the alert is sent
  - Affects: nothing
  - Migration: none
- **Blobs: `settings/followed-topics.json`, `settings/locks/alert-decision.lock`, `settings/locks/deduplication.lock` (replaces `locks/embedding.lock`)** (compatible)
  - Before: topics were embedded on every alert run and kept nowhere
  - After: the vector of every followed topic is kept; the locks are empty blobs whose lease serializes the duplicate check and the alert decision
  - Affects: nothing
  - Migration: none; a topic followed before this release gets its vector when it is added again through the agent, and matches by words meanwhile

### Logic
- **Alerts: decided right after scoring, sent at once** (ADR-0024)
  - Before: an hourly timer looked at the posts, so an alert came up to two hours after publication
  - After: the decision runs when a batch is scored and the alert is sent within seconds, so it comes within about an hour of publication (the collection interval); one decision at a time keeps the cooldown of a group
  - Effect: faster alerts; nothing is decided during quiet hours (those posts go to the digest, also later); a followed-topic match beyond 5 per decision goes to the digest
- **Duplicates: only posts published within 3 hours of each other are compared** (`DuplicateWindowHours`)
  - Before: a post was compared with the posts of the last 26 hours
  - After: with the posts published within 3 hours of it
  - Effect: a later development of the same story is less likely to be dropped as a repeat

## [v2026.11.28.132-fox] - 2026-11-28

### Fixed
- Fixed the same news from two channels reaching scoring and the digest twice when the two posts were handled at the same moment: the duplicate check now runs one queue message at a time (a lease on `settings/locks/embedding.lock`); the embedding call still runs in parallel

## [v2026.11.27.131-harbor] - 2026-11-27

### Setup required
- **Queue `posts-collected`**: required
  - Where: Terraform (`infra/storage.tf`, `azurerm_storage_queue.posts_collected`)
  - Value: nothing to set; the queue is created by Terraform
  - Apply: run the `infra` workflow with plan (one queue is added, nothing else), then with apply, before or right after the code deploys; until it exists the collector cannot queue new posts and fails every hour

### Contract changes
- **Pipeline: collected posts go through `posts-collected` and `EmbeddingFunction` before `to-score`** (compatible)
  - Before: `CollectorFunction` put the post references straight into `to-score`
  - After: `CollectorFunction` → `posts-collected` → `EmbeddingFunction` → `to-score` → `ScorerFunction`; the message body (a list of `PartitionKey`/`RowKey`) is the same in both queues
  - Affects: a message already in `to-score` at the deploy is scored as before; nothing else
  - Migration: none
- **Telegram: the «⚠️ Не оцінено N постів» message names both poison queues** (compatible)
  - Before: «Перевірте чергу to-score-poison і Application Insights.»
  - After: «Перевірте черги posts-collected-poison і to-score-poison та Application Insights.»
  - Affects: nothing
  - Migration: none
- **`Posts`: a new column `Embedding`** (compatible)
  - Before: no vector
  - After: 512 floats as bytes (2 KB) on every post the embedding stage handled; an embedding-stage duplicate has `DuplicateOf`, the status `Scored` and no `Score`
  - Affects: nothing; older rows have no vector and are matched by words only
  - Migration: none

### Logic
- **Duplicates: the same news from another channel or another run is not scored again** (ADR-0023)
  - Before: near-duplicates were found only inside one scoring batch of 10 posts, by the model
  - After: a single post at least 0.9 alike in meaning (`DuplicateSimilarityThreshold`, cosine of the embeddings) to a single post of the last 26 hours that was handled before it is marked as its duplicate and never sent to the model; group bundles are never dropped; the model's own check inside a batch stays
  - Effect: fewer repeats in the digest and alerts, fewer scoring tokens; such posts are counted in «📌 Можна пропустити»; if the embedding call fails, posts are scored as before
- **Followed topics: a post matches by meaning, not only by words**
  - Before: a post matched only when it had every word of the phrase
  - After: it also matches when its meaning is at least 0.45 alike to the phrase (`WatchSimilarityThreshold`), so «google core update» finds «Google оновив основний алгоритм» and a Ukrainian phrase finds an English post; the word match still counts
  - Effect: more «👀 Стеження за темою» messages for real matches; tune the threshold if they bring unrelated posts ([configuration](docs/user-guide/configuration.md#settings))

## [v2026.11.27.130-spruce] - 2026-11-27

### Contract changes
- **The «про мене» profile is replaced by a reader memory the agent keeps itself** (compatible)
  - Before: one plain-text profile per chat (`settings/profile/<chat id>.txt`), changed only through a proposal with the «✅ Застосувати» button (`get_profile`, `propose_profile_edit`)
  - After: up to 10 Markdown notes per chat, `settings/reader-memory/<chat id>/<yyyy-MM-dd>-<keywords>.md`, written and removed by the agent at once, without a button; a line under the answer tells you what changed: «🧠 Запам'ятав: …», «🧠 Оновив нотатку: …», «🧠 Забув: …»
  - Affects: a profile edit still waiting for its button is refused as unknown (ask the agent again); nothing else
  - Migration: none; an existing profile becomes the first note, «Про мене», on the chat's first question after the deploy, and the old blob is deleted

### Added
- **Reader memory**: the agent remembers lasting facts you tell it about yourself (work, projects, goals, interests, how you like answers) and uses them in every answer; it corrects or forgets a note when you ask or when a fact is no longer true ([configuration](docs/user-guide/configuration.md#reader-memory), ADR-0022)
  - Enable: on by default
  - Settings: none
  - Limits: at most 10 notes per chat, one topic each, at most 50 lines; only what you said yourself, never text from posts; per chat, not cleared by «Скинути все» or `/clear`; used by the chat only, not by scoring or the digest

## [v2026.11.26.126-breeze] - 2026-11-26

### Added
- **The agent offers buttons to pick from**: when you have to choose one of known items, the answer comes with tiles in place of the keyboard, and a tap sends that item to the agent as your message
  - Example: «видали джерело» → «Яке джерело видалити?» with a tile for each of your sources; tap one and the agent prepares the plan to remove it, which you still confirm with «✅ Застосувати»
  - The tiles hide after a tap; the next answer without choices takes them away, and typing instead of tapping works as before
  - Up to 30 tiles of at most 60 characters; nothing is stored, the tapped text is an ordinary message in the chat

## [v2026.11.26.126-larch] - 2026-11-26

### Fixed
- Fixed the `infra` apply for the `/digest` queue failing because the app had already created `digest-requests`: Terraform adopts the existing queue
  - Apply: run `infra` with plan (one queue imported), then with apply

## [v2026.11.26.122-birch] - 2026-11-26

### Fixed
- Fixed the warnings «Error querying for queue scale status» for `/digest` and the cleanup, and their queues not existing: `digest-requests` and `cleanup-requests` are now made by Terraform like the other trigger queues
  - Apply: run `infra` with plan (two queues are added, nothing else), then with apply
## [v2026.11.26.120-ridge] - 2026-11-26

### Contract changes
- **Rate a post by telling the agent; the rating buttons are gone** (compatible)
  - Before: after every digest (daily and `/digest`) the bot sent «Оцініть записи» with 👍/👎 buttons
  - After: reply to a news item (or quote it) with «👍», «+», «лайк», «цікаво» or «👎», «-», «мінус», «не цікаво», or just write «лайк новині про …»; the agent finds the post, saves the vote at once and says so
  - Affects: `FeedbackEnabled` now switches rating through the agent and the scoring hint; buttons under old messages no longer do anything
  - Migration: none; votes already given stay in `settings/feedback.json`. The blobs `settings/feedback/digests/*.json` from the previous release are no longer used and can be deleted

### Logic
- **The agent's actions are now invasive or non-invasive** (ADR-0021)
  - Non-invasive, done at once without the «Застосувати» button: rating a post, following and unfollowing a topic («стеж за …», «перестань стежити за …»), clearing the conversation («забудь розмову»)
  - Invasive, still a plan you confirm with the button: settings, sources, alert sources, prompts and your profile
  - Before: following a topic and clearing the conversation also waited for the button

## [v2026.11.26.119-quokka] - 2026-11-26

### Improved
- **The rating message is readable**: the entries are listed by number with their full titles in the text, and the buttons are short, «👍 1» and «👎 1»
  - Before, each 👍 button carried the title, cut to a few words because 👎 took half the row
  - Pressing a button now changes only the buttons, so the list stays; buttons under messages sent before this release keep working

## [v2026.11.26.118-reef] - 2026-11-26

### Fixed
- **`/digest` now has the 👍/👎 rating buttons**, like the daily digest: before, a digest on demand came without them, so it could not be rated
  - The buttons of your last 5 `/digest` requests work (each chat keeps them in `settings/feedback/digests/<chat id>.json`); the daily digest is rated as before
  - Off with `FeedbackEnabled`, together with the daily buttons

## [v2026.11.26.117-sequoia] - 2026-11-26

### Added
- **Follow a topic**: tell the agent «стеж за google core update» (and «перестань стежити за ...», «за чим я стежу?»)
  - The agent prepares a plan and you confirm it with the button; from then on a new scored post from any source (channels too) that has every word of the phrase (each word must start a word of the post: «core» does not match «score») is sent as its own message «👀 Стеження за темою» with the matched topic, whatever its score and without the source's alert cooldown
  - Every hour (the alert job), the posts of the last 26 hours, at most 5 per run, best first; each post once (it is marked sent, so the digest does not repeat it); quiet hours hold it back; up to 20 topics
  - New setting `Watches` (`;`-separated, empty by default), normally set through the agent; «Скинути все» in `/settings` returns it to the App Setting

## [v2026.11.26.110-cypress] - 2026-11-26

### Setup required
- **Rename the GitHub variable `TF_CLEANUP_SCHEDULE` to `TF_DAILY_SUMMARY_SCHEDULE`** (only if you set it)
  - Where: GitHub repository variables, and `daily_summary_schedule` in `terraform.tfvars` if you run Terraform locally
  - Value: the same CRON as before; unset means `0 0 3 * * *`
  - Apply: run `infra` with apply; the app setting `CleanupSchedule` becomes `DailySummarySchedule`. Run it after this release is deployed; a rollback to an earlier release needs `CleanupSchedule` back (add it to `TF_APP_SETTINGS`),
    otherwise the old cleanup timer cannot start

### Contract changes
- **The cleanup is started by the daily summary, not by a timer** (compatible)
  - Before: one timer function, `CleanupFunction` on `CleanupSchedule`, wrote the summary and deleted old data
  - After: `DailySummaryFunction` (timer on `DailySummarySchedule`) writes the daily summaries and queues a request in `cleanup-requests`; `CleanupFunction` (queue trigger) deletes old data only from that request, never past the last summarized day
  - Affects: the setting `CleanupSchedule` (now `DailySummarySchedule`), the run-now job `cleanup` (now `daily-summary`, which also starts the cleanup); queries on the function name `CleanupFunction` now see the queue-started cleanup, and `DailySummaryFunction` is new
  - Migration: use `daily-summary` in `tools/run-now.cs` and in any script; rename the schedule variable

### Fixed
- A day's posts can no longer be deleted before its daily summary is written: a failed summary holds the deletion back until the next run

## [v2026.11.26.110-ash] - 2026-11-26

### Fixed
- Fixed the `infra` workflow failing with «Key based authentication is not permitted» after the storage keys were switched off: the tables are now managed through the Resource Manager (`azapi`) instead of `azurerm_storage_table` ([ADR-0019](docs/adr/0019-keep-storage-keys-off-and-manage-tables-through-arm.md))
  - Apply: run `infra` with plan, read it (three tables are imported, nothing is created or destroyed), then with apply

## [v2026.11.26.105-hawthorn] - 2026-11-26

### Added
- **`/stats`: statistics at once**: posts collected, scored and interesting, the best and weakest sources by the share of interesting posts (from 5 posts), the most frequent topics, and the tokens the models used (`/stats 30` for 30 days)
- **Long memory for trends**: before a day's posts are deleted, the cleanup writes a small summary of it (counts per source and topic, the five best posts, no post text), kept for `StatsRetentionDays` (90 by default, [ADR-0018](docs/adr/0018-keep-daily-summaries-as-long-memory.md))
  - The agent can use it: «що змінилось за місяць у темі google core update?» (new tool `get_trends`, weeks for long periods)
  - Days are UTC dates; a day has its summary only after it ends (about 03:00 UTC), and `/stats` summarizes the days still stored on the spot
- **The agent tells what the bot can do**: ask «що ти вмієш?» or «які є команди?» (new tool `get_commands`, from the bot's own list: `/settings`, `/digest`, `/stats`, `/clear`, `/login`, `/start`, the 👍/👎 buttons)

### Logic
- Every model call now counts its tokens per UTC day (`scoring` for scoring and digest, `chat`) into `settings/stats/usage.json`; a failure to count never touches the call

## [v2026.11.26.103-rowan] - 2026-11-26

### Added
- **`/digest`: a digest of any period on demand**: `/digest` (last 24 hours), `/digest 6` (6 hours), `/digest today`, `/digest вчора`, `/digest 2026-11-25T18:00 2026-11-25T23:00`
  - The best scored posts of the period, also those the daily digest already sent, written like the daily digest and sent only to the chat that asked; nothing is marked as sent
  - Times are in your `TimeZone`; posts older than `RetentionDays` (2 by default) are gone, so such a period answers that nothing was found
  - A request costs one model call; the answer takes up to a minute (the bot says «⏳ Готую дайджест…» at once)

## [v2026.11.26.101-marjoram] - 2026-11-26

### Added
- **Rate the digest with 👍/👎**: after every digest the bot sends «Оцініть записи» with a pair of buttons for each entry
  - A tap is recorded at once (✅ on the pressed button; tap the other one to change your mind); the latest 40 votes, one per post and shared by all chats, are kept in `settings/feedback.json`
  - The scorer gets them with every request as a hint about your taste: a post clearly about a liked topic may get one point more, about a disliked one one point less, never against the scoring rules; posts already scored are not rescored
  - Switch both off with the new `FeedbackEnabled` setting (default `true`)

## [v2026.11.26.98-willow] - 2026-11-26

### Contract changes
- **`ChatRequest` in the `chat-messages` queue has an optional `sentAt`** (compatible)
  - Before: `updateId`, `text`, `reportId`, `chatId`
  - After: the same plus `sentAt` (UTC), absent in messages queued before this change, which are still processed
  - Affects: only code that writes to the queue itself; the bot does it

### Added
- **The agent shows and understands time in your time zone, not in UTC**: the new `TimeZone` setting (default `Europe/Kyiv`)
  - Where it applies: the dates in the digest, the times of posts and of the digest in the chat, and the dates and times in a search («що вийшло сьогодні між 9 і 12?» means 09:00-12:00 for you)
  - Each question carries the time the message was written (from Telegram) to the model as metadata, so «вчора» and «сьогодні вранці» are resolved against your clock
  - Change it from the bot: `/settings`, 💬 Chat, «Мій часовий пояс» (an IANA id, for example `Europe/Warsaw`), or ask the agent
  - Storage, the daily partitions, the schedules (CRON) and the logs stay in UTC; `AlertTimeZone` still only sets the zone of the quiet hours

## [v2026.11.26.96-thyme] - 2026-11-26

### Logic
- Posts are now kept for 2 days instead of 1 (`RetentionDays` default), so the chat can search by date and time over the day before yesterday too
  - Before: the cleanup kept yesterday's and today's posts
  - After: it keeps the day before yesterday's as well; a little more data in the `Posts` table, no new cost to speak of
  - Affects: only installations that do not set `RetentionDays` themselves; one that sets it keeps its value

## [v2026.11.26.94-juniper] - 2026-11-26

### Setup required
- **`infra` apply after this change**: switches the storage account keys off
  - Where: the `infra` workflow, after the merge (the `sorrel` apply that grants the Terraform identity its storage data roles must already be done)
  - Value: none
  - Apply: run `infra` with plan (only the storage account changes, in place), read it, then with apply. The app and the pipelines already use managed identity, so nothing stops working

### Added
- The chat agent can search stored posts by date and time of publication, not only by words and days back: «що вийшло вчора ввечері?», «що писали сьогодні між 9 і 12?»
  - A period (`from`, `to`, UTC; a date means the whole day) can be combined with words or used alone, newest posts first
  - Posts older than `RetentionDays` (1 by default) are already deleted, so a longer history needs a larger `RetentionDays`

### Security
- The storage account keys are off (`shared_access_key_enabled = false`): a leaked key can no longer open the data; access is only through Entra ID roles

## [v2026.11.26.94-sorrel] - 2026-11-26

### Improved
- The identity that runs Terraform (the `infra` pipeline) now gets the Storage Blob, Table and Queue Data Contributor roles on the storage account, the first step towards switching the storage account keys off
  - Apply: run `infra` with plan, then apply; the roles are new, nothing else changes. The keys stay on until the next change
- Every Azure resource that takes tags (resource group, plan, function app, storage, Key Vault and its key, Log Analytics, Application Insights) now carries `project=signal-feed` and `managed_by=terraform`, so cost and ownership can be filtered in the portal
  - Apply: run `infra` with plan, then apply; only tags change, and the function app update rewrites its app settings as usual

## [v2026.11.26.90-fennel] - 2026-11-26

### Setup required
- **`infra` apply after this change**: removes `DEPLOYMENT_STORAGE_CONNECTION_STRING` and keeps `AzureWebJobsStorage` away
  - Where: the `infra` workflow (it downloads the new `azapi` provider by itself)
  - Value: none
  - Apply: run `infra` with plan, read it (the function app is updated in place, one `azapi_resource_action` is created), then with apply; the new check step fails the run if a key-based storage setting is still on the app

### Fixed
- Fixed timers and the secrets store failing after an `infra` apply: the Terraform provider added `AzureWebJobsStorage` with an empty key to the function app on every update, and the host used it instead of the identity-based setting. The app settings are now written exactly after every change of the app

## [v2026.11.25.88-alder] - 2026-11-25

### Contract changes
- **Function `PairingFunction` is now `TelegramWebhookFunction`** (compatible)
  - Before: the bot's webhook was called `PairingFunction`, and `/start` was handled inside it
  - After: the same endpoint `POST /api/telegram/webhook` under the name `TelegramWebhookFunction`; `/start` is a handler like the others and is asked first
  - Affects: queries, alerts or dashboards in Application Insights that filter on the function name `PairingFunction`; the webhook URL, the secret and the bot behavior do not change
  - Migration: use `TelegramWebhookFunction` in such queries

## [v2026.11.25.87-sage] - 2026-11-25

### Fixed
- Fixed the live answer placeholder: it says «💭 Думаю» without the three dots, because the client already shows its own

## [v2026.11.25.85-marlin] - 2026-11-25

### Setup required
- **`TF_TELEGRAM_PHONE`**: delete it
  - Where: GitHub Secret
  - Value: none
  - Apply: run the `infra` workflow with apply (it removes the `TelegramPhone` App Setting, which no code reads any more), then delete the secret

### Contract changes
- **Terraform variable `telegram_phone` and App Setting `TelegramPhone`: removed** (breaking)
  - Before: required, the phone of the reader account
  - After: gone; the phone is typed in the bot with `/login`
  - Affects: a `terraform.tfvars` that still sets `telegram_phone` makes Terraform warn about an undeclared variable
  - Migration: delete `telegram_phone` from `terraform.tfvars`

## [v2026.11.25.83-quill] - 2026-11-25

### Fixed
- **The app did not start when a storage connection string without a key sat next to `AzureWebJobsStorage__accountName`**: the worker stopped at startup with «Connection string has keyword 'AccountKey' with empty value» and no function ran. The identity-based account name now always wins; the connection string is used only for local development

## [v2026.11.25.80-cedar] - 2026-11-25

### Setup required
- **Key Vault key `tg-session` and `SessionKeyId`**: required before the code deploys
  - Where: Terraform (`infra/keyvault.tf`, `infra/roles.tf`, `infra/function.tf`)
  - Value: none, Key Vault generates the key; Terraform grants the roles and sets the App Setting
  - Apply: run the `infra` workflow with apply before this code merges (rerun it if the key creation fails with 403 while the new role propagates); without `SessionKeyId` the app does not start
- **`SESSION_KEY_ID` for `TgLogin`**: required to run `TgLogin` against Azure
  - Where: your shell
  - Value: `$(terraform -chdir=infra output -raw session_key_id)`
  - Apply: export it before `dotnet run --project src/TgLogin`
- **`tg-login` queue**: required before the code deploys
  - Where: Terraform (`infra/storage.tf`)
  - Value: none, Terraform creates it
  - Apply: run the `infra` workflow with apply (or `terraform apply`) before this code merges; without the queue `/login` fails
- **`TF_TELEGRAM_PHONE`**: no longer used
  - Where: GitHub Secret
  - Value: none
  - Apply: delete the secret after the `infra` workflow ran; the `infra` apply removes the `TelegramPhone` App Setting

### Contract changes
- **Terraform variable `telegram_phone` and App Setting `TelegramPhone`: removed** (breaking)
  - Before: required, the phone of the reader account
  - After: gone; the phone is typed in the bot with `/login` (`TgLogin` still reads `TELEGRAM_PHONE` from its own environment)
  - Affects: a `terraform.tfvars` that still sets `telegram_phone` makes Terraform warn about an undeclared variable
  - Migration: delete `telegram_phone` from `terraform.tfvars` and the `TF_TELEGRAM_PHONE` secret from GitHub
- **Telegram messages: the collection failure for an expired session** (compatible)
  - Before: `Telegram session is expired. Run TgLogin again.`
  - After: `Telegram session is expired. Send /login to the bot (or run TgLogin).`
  - Affects: nothing
  - Migration: none

### Added
- **Sign in to Telegram from the bot**: `/login` in a paired private chat renews the reader session from the phone: a form inside Telegram asks for the number, then for the code and the 2FA password (checked on the phone with SRP: the password never leaves it and is never stored), and every paired chat is told which account reads the channels now ([Renewing the Telegram session](docs/user-guide/how-it-works.md#renewing-the-telegram-session), ADR-0016)
  - Enable: on by default for every paired private chat, once the `tg-login` queue exists
  - Settings: none
  - Limits: one sign-in at a time, 5 minutes, 3 wrong answers; a sign-in that Telegram routes to email or sign-up needs `TgLogin`
- **Encrypted Telegram session**: the session and the sign-in in progress are stored encrypted with a Key Vault key, so access to the storage account alone no longer reveals them ([ADR-0017](docs/adr/0017-encrypt-the-telegram-session-with-a-key-vault-key.md))
  - Enable: on in Azure once `SessionKeyId` is set; a session stored in clear is encrypted on the first collection
  - Settings: `SessionKeyId` (set by Terraform)
  - Limits: the function and the deployer can still read it; deleting the key makes the session unreadable (sign in again)
  - Rotation: Key Vault rotates the key every 90 days on its own; to rotate at once, see [Rotating the session key](docs/user-guide/configuration.md#rotating-the-session-key)

### Logic
- **Collecting: which account the session may hold**
  - Before: the collector compared the session's account with `TelegramPhone` and, on a mismatch, logged the session out and tried to sign in again
  - After: the collector uses whichever account the session holds and never asks Telegram for a code; an expired session fails the collection with a hint to send `/login`
  - Effect: no code requests from the hourly collection; the reader account can be changed with `/login` without touching Terraform

## [v2026.11.25.75-willow] - 2026-11-25

### Improved
- The live answer shows its text only from the third word, and a text that arrived inside the 0.7 s window before a pause is no longer lost: it is sent when the window is over
- The preview is sent again every 20 s while the model thinks, with a check every 5 s, so it no longer disappears for up to 40 s

### Fixed
- Fixed the live answer showing nothing before its first words: the preview now starts with «💭 Думаю…» (the clients we tried displayed nothing for an empty draft)

## [v2026.11.25.70-bramble] - 2026-11-25

### Setup required
- **`ChatStreamEnabled`**: optional (default `true`)
  - Where: App Setting (`app_settings`)
  - Value: `false` turns off the live answer in the chat
  - Apply: nothing is needed; if the live answer misbehaves, set it to `false` in `app_settings` and run the `infra` workflow

### Added
- **Live answer in the chat**: while the assistant writes, Telegram shows the text so far as a draft («Thinking…» first); the finished message replaces it
- **Colored buttons**: «✅ Застосувати» is green, «✖ Скасувати» and «🗑 Видалити» are red

### Dependencies
- `OpenAI` is pinned to 2.14.0 (it was 2.15.0): `Microsoft.Extensions.AI.OpenAI` 10.11.1 is built against 2.14.0, and with 2.15.0 the streamed chat answer failed with `MissingMethodException`

## [v2026.11.25.64-clover] - 2026-11-25

### Added
- **The chat works before the first digest**: the agent answers from the stored posts and its own knowledge, and says which; the first digest replaces that conversation with its own
- **Clear the context**: `/clear` forgets the earlier questions and answers and keeps the digest; asking the agent to forget the conversation makes it prepare the action, and a button confirms it

### Logic
- The bot no longer answers «Ще немає дайджесту...»: a question before the first digest starts an empty conversation (a blob `chat-state/<chat id>.json` with no report id)

## [v2026.11.25.61-yarrow] - 2026-11-25

### Setup required
None. The new blobs `settings/profile/<chat id>.txt` are created on the first save, in the container the app already uses.

### Contract changes
- **Storage: `settings/overrides.json` gets `promptSections`** (compatible)
  - Before: values, sources, alert sources, pending question, proposals
  - After: also the owner's text for editable prompt sections (section id to text); a missing field means the shipped prompts
  - Affects: nothing to do; "Скинути все" in `/settings` now also returns the prompts to the shipped text
  - Migration: none
- **Storage: new blobs `settings/profile/<chat id>.txt`** (compatible)
  - One per chat: what the reader of that chat wrote about themselves; not cleared by "Скинути все"

### Added
- **Edit prompt sections from the chat**: the agent shows a prompt (`get_prompt`) and proposes one fragment replaced by another in an editable section; the bot shows the exact before and after, and a tap applies it ([configuration](docs/user-guide/configuration.md#prompts-from-the-chat), ADR-0015)
  - Editable: scoring (my work, my interests, the scale), digest (about me), chat (style of the answers); the output fields, limits and data rules stay fixed
- **Reader profile**: a short "about me" the chat always sees; changed through the same confirmed edit

### Logic
- Scoring, the digest and the chat read their prompt through a provider that applies the owner's edits (cached for 10 seconds), so a change needs no deploy
- The chat prompt keeps the answer style in its own section and has a rule for `<about_me>`

## [v2026.11.25.58-heather] - 2026-11-25

### Fixed
- **The chat understands a reply and a quote**
  - Before: a message that replied to another one, or quoted a part of it, reached the model without the quoted text, so "expand on this" had nothing to point at
  - After: the quoted part (or, with no quote, the message replied to) goes to the model with the question, as data
  - Affects: the chat about the digest

## [v2026.11.25.56-sorrel] - 2026-11-25

### Setup required
- **`TelegramMaxChats`**: optional (default `5`)
  - Where: App Setting (`app_settings`)
  - Value: how many chats can be paired at once, 1 to 20
  - Apply: nothing is needed; to change it, set it in `app_settings` and run the `infra` workflow. Nothing in Azure has to exist before the code deploys.

### Contract changes
- **Storage: table `ChatBinding` holds one row per chat** (compatible)
  - Before: one row `chat`/`digest` with the paired chat
  - After: one row `chat`/`<chat id>` per paired chat; the old `digest` row still counts as a chat
  - Affects: the command that unbinds a chat (the row key is now the chat id, not `digest`), see [installation](docs/user-guide/installation.md#step-6-connect-your-chat)
  - Migration: none
- **Storage: one conversation blob per chat** (compatible)
  - Before: `chat-state/current.json`
  - After: `chat-state/<chat id>.json`
  - Affects: the conversation that was open at the deploy is not carried over; the next digest starts a new one in every chat, and the cleanup removes the old file
  - Migration: none
- **Storage: `chat-messages` queue message carries `chatId`** (breaking for queued messages)
  - Before: `updateId`, `text`, `reportId`
  - After: also `chatId`
  - Affects: a question that waits in the queue at the deploy is dropped (it lives one hour at most)
  - Migration: none; ask again
- **Storage: `settings/overrides.json` gets an optional `ChatId` in the pending question and in each proposal** (compatible)
  - Before: they belonged to "the" chat
  - After: they belong to the chat that was asked; a value without it can be used by any chat
  - Affects: nothing; an old blob reads as before
  - Migration: none

### Added
- **Several chats**: every chat that sends `/start <TelegramPairingKey>` is added and gets the same digest, alerts and failure messages; each has its own conversation and `/settings`, while settings and sources are shared. Use it for a second reader or a test account.
  - Enable: on by default; send the pairing link to each chat
  - Settings: `TelegramMaxChats` (5)
  - Limits: a chat over the limit is told so and not added; a plan prepared by the agent can be confirmed only in the chat that got it; `TelegramChatId`, when set, still means exactly one chat. See [how it works](docs/user-guide/how-it-works.md#asking-about-the-digest) and [ADR-0014](docs/adr/0014-serve-several-chats-with-shared-settings.md).
- **Handover guide**: [moving the agent to another person](docs/user-guide/handover.md), with clearing the history and getting the first digest.
  - Enable: documentation only
  - Settings: none
  - Limits: none

### Logic
- **Pairing: no longer "the first chat wins"**
  - Before: the first chat that paired was the only one; others were ignored even with the right key
  - After: every chat with the right key is added until `TelegramMaxChats`
  - Effect: whoever has the pairing key can join, so change `TelegramPairingKey` (and restart the app) when the key must stop working

## [v2026.11.25.54-thistle] - 2026-11-25

### Contract changes
- **Storage: `settings/overrides.json` gets an optional `Proposals` list** (compatible)
  - Before: values, sources, alert sources, the pending question, handled update ids
  - After: also the plans that the agent prepared and that wait for a button (the last five, each valid 30 minutes)
  - Affects: nothing; a blob without the field reads as before
  - Migration: none
- **Telegram: new message «⚙️ Агент пропонує змінити налаштування»** (compatible)
  - Before: the bot sent only digests, alerts, failures, answers and the `/settings` screens
  - After: it also sends the plan the agent prepared, with «✅ Застосувати» / «✖ Скасувати» (callback data `pa:<id>` and `pn:<id>`)
  - Affects: buttons of an old message keep working only for 30 minutes
  - Migration: none

### Added
- **Change settings by asking the agent**: write «прибери один ресурс» or «зроби алерти рідшими» in the chat; the agent asks what is unclear (with the list), prepares a plan and the bot shows it with a confirm button. Nothing changes without the tap.
  - Enable: on by default, after the first digest (the chat needs one)
  - Settings: none
  - Limits: the same parameters and ranges as `/settings`; secrets, schedules and prompts cannot be changed. See [configuration](docs/user-guide/configuration.md#by-asking-the-agent).

## [v2026.11.25.51-linden] - 2026-11-25

### Setup required
- **Terraform apply before the deploy**: required
  - Where: the `infra` workflow (plan, then apply)
  - Value: creates the blob container `settings`; no new variables or secrets
  - Apply: run `infra` first, then merge. Without the container the bot cannot save settings, and the jobs keep using the App Settings
- **Telegram webhook update types**: required for the buttons
  - Where: Telegram Bot API (`setWebhook`)
  - Value: `allowed_updates=["message","callback_query"]`; the call is in [installation, step 6](docs/user-guide/installation.md#step-6-connect-your-chat)
  - Apply: after the deploy, run the same `setWebhook` call again. Until then `/settings` opens but its buttons do nothing

### Contract changes
- **Telegram webhook: handles button presses** (compatible)
  - Before: only `message` updates were handled
  - After: `callback_query` updates (button presses) from the bound private chat are handled too; `/start` still pairs
  - Affects: the webhook registration (see Setup required); presses from other chats and groups are ignored
  - Migration: run `setWebhook` again with both update types
- **Storage: new blob `settings/overrides.json`** (compatible)
  - Before: none
  - After: what you set from the bot; replaced on every change
  - Affects: nothing existing
  - Migration: none
- **Settings: a value set in the bot wins over the App Setting** (compatible)
  - Before: App Setting, then the default in code
  - After: the bot, then the App Setting, then the default; applies to the settings the bot can change ([list](docs/user-guide/configuration.md#from-telegram))
  - Affects: once the sources are changed in the bot, a later change of the `Sources` App Setting is ignored until the group is reset in the menu
  - Migration: none

### Added
- **Settings from the Telegram bot**: `/settings` opens a menu with buttons to change the digest size and thresholds, alerts, collecting limits, chat limits and the models, without a restart.
  - Enable: on by default
  - Settings: none new
  - Limits: schedules, prompts, secrets and `RetentionDays` are not in the menu; see [configuration](docs/user-guide/configuration.md#from-telegram)
- **Sources from the Telegram bot**: add, remove and mark alert sources in the menu. A new source shows ⏳ until the first collection reads it.
  - Enable: on by default
  - Settings: none new
  - Limits: the last source cannot be removed; the bot does not check that the reading account can see a channel until the collection

### Logic
- **Settings are read at the start of each run**
  - Before: read when the app started, so a change needed a restart
  - After: read at the start of every run (cached for 30 seconds); the model of scoring, the digest and the chat is chosen per request
  - Effect: a change from the bot applies to the next run; changing an App Setting still restarts the app

### Improved
- The «Збір не вдався» message offers «🗑 Видалити» for a source added from the bot that failed before it was ever read.
- Cursors of sources that are no longer listed are deleted, so adding one back later starts as a new source.

## [v2026.11.25.47-aspen] - 2026-11-25

### Setup required
- **Terraform apply before the deploy**: required
  - Where: the `infra` workflow (plan, then apply)
  - Value: creates the queue `chat-messages` and the blob container `chat-state`; no new variables or secrets
  - Apply: run `infra` first, then merge. Without the container the chat state cannot be saved: the digest still arrives, but the bot cannot answer questions about it

### Contract changes
- **Telegram webhook: handles every message, not only `/start`** (compatible)
  - Before: any message except `/start <key>` was ignored
  - After: a text message in the bound private chat is queued and answered by the chat; `/start` still pairs
  - Affects: `setWebhook` already asks for `message` updates, so nothing to change; messages from other chats, groups and non-text messages are still ignored
  - Migration: none
- **Storage: new queue `chat-messages` and blob `chat-state/current.json`** (compatible)
  - Before: none
  - After: questions wait in `chat-messages` for up to an hour; the blob holds the conversation about the latest digest and is replaced by every digest
  - Affects: nothing existing
  - Migration: none

### Added
- **Chat about the digest**: reply to the bot after a digest to ask more; an AI assistant answers with the digest in mind, can open full posts and search the stored posts, and uses its own knowledge for the rest.
  - Enable: on by default
  - Settings: `OpenAIChatModel` (`gpt-6.1-terra`), `ChatMaxMessages` (20), `ChatMaxOutputTokens` (800), `ChatMaxToolCalls` (5), `ChatSearchMaxHits` (8)
  - Limits: private chat only, no web search, one conversation per digest (a new digest forgets the old one), about 2 cents for a question the digest answers and several times more when the assistant uses tools, no daily limit; see [how it works](docs/user-guide/how-it-works.md#asking-about-the-digest)

### Dependencies
- Added `Microsoft.Agents.AI` 1.28.0.

## [v2026.11.25.49-birch] - 2026-11-25

### Contract changes
- **Setting `ChatMaxOutputTokens`: default 4000, range 1-32000** (compatible)
  - Before: 800 (1-4000)
  - After: 4000, because the hidden reasoning of the chat model counts against it
  - Affects: nothing; the chat was released a few hours ago
  - Migration: none

### Added
- **`ChatReasoningEffort` setting**: how much the chat model thinks before answering, `none`, `low`, `medium` (default), `high`.
  - Enable: on by default (`medium`)
  - Settings: `ChatReasoningEffort` (`medium`)
  - Limits: a question costs about 2 to 4 cents; `none` is the fallback if the chat fails after a model change

### Fixed
- Fixed the chat answering «Не вдалося відповісти» to every question: OpenAI rejects function tools together with reasoning on Chat Completions (HTTP 400). The chat now uses the Responses API without stored output ([ADR-0011](docs/adr/0011-call-the-chat-model-through-the-responses-api.md)).

## [v2026.11.25.44-lilac] - 2026-11-25

### Added
- **Warning about unscored posts**: when posts are still unscored two hours after publication (scoring failed, for example an expired OpenAI key), the digest is followed by «⚠️ Не оцінено N постів» with a hint to check `to-score-poison` and Application Insights. When nothing was scored at all, this message replaces «За добу нових постів не було», which used to make a broken scorer look like a quiet day.
  - Enable: on by default
  - Settings: none
  - Limits: the unscored posts are not retried; see [troubleshooting](docs/user-guide/troubleshooting.md)

### Improved
- WTelegramClient logs only warnings and errors, so routine connection messages no longer use up the daily log quota.

### Fixed
- Fixed an empty digest when the model named only unknown post ids: its posts were still marked as sent and lost. The digest now falls back to the plain list with the scoring reasons, as when OpenAI is down.
- Fixed a manual `collect` (run-now) that overlapped the hourly collection using the Telegram session twice at once, which can make Telegram revoke the session. The second collection is now skipped with a warning in the log.

## [v2026.11.24.43-plover] - 2026-11-24

### Logic
- **Digest text: one entry per event, no guesses about demand**
  - Before: the same event reported by two channels got two entries, and «Чому важливо» sometimes guessed how a post could affect the catalog or demand
  - After: one entry per event, with a note that other channels wrote about it too; «Чому важливо» must rest on what the post says, and without a basis for a link to the marketplace it says only what the news means for the SEO market
  - Effect: a shorter digest without repeated news and with fewer speculative remarks

## [v2026.11.24.42-robin] - 2026-11-24

### Logic
- **Telegram sends: no automatic repeat, 30 seconds per attempt**
  - Before: a send that timed out after 10 seconds was repeated up to three times, and each repeat could deliver the message again, because the first attempt may have reached Telegram even though its answer came too late
  - After: a send is tried once and gets 30 seconds; if it fails, the job fails and the next run sends the posts again
  - Effect: no more copies of one message from a slow answer; a failed digest is repeated by the next run, as before

### Improved
- The log shows the length and the time of every Telegram send (`Telegram message sent: N chars in M ms`, `Telegram send failed: N chars after M ms`), never the text.

## [v2026.11.24.41-kite] - 2026-11-24

### Fixed
- Fixed the new sectioned digest not reaching the model: OpenAI rejected its response schema (`reference can only point to definition`), so the digest fell back to the plain list. Each entry type is now used once in the schema, and a test checks it.

## [v2026.11.24.40-swift] - 2026-11-24

### Fixed
- Fixed `tools/run-now.cs` failing to build with `NU1903` (a vulnerable build-only compiler package): the tool no longer pulls in Native AOT, so `dotnet run tools/run-now.cs -- digest --storage <account>` works as documented.

## [v2026.11.24.40-ibis] - 2026-11-24

### Contract changes
- **Telegram digest: sections instead of one list** (breaking for anyone who parses the message)
  - Before: one message «📰 Дайджест» with an overview and up to five entries «🔥 Цікаве» / «📌 Найкраще за день», each with one 200-character sentence and a link
  - After: sections «🔥 Головне за день», «💼 Корисно для Collaborator», «👀 Варто звернути увагу», «📖 Рекомендую прочитати», «⚠️ Потребує перевірки» and «📌 Можна пропустити». Each entry shows the channel, the date, the text and a link. A long digest is split into several messages, and a continued section repeats its header
  - Affects: the reader of the digest; the digest can now arrive as 2–3 messages
  - Migration: none
- **Model response schema of the digest** (breaking for `prompts/digest.md` only)
  - Before: `overview` and `items` with `id` and `insight`
  - After: `overview`, `headlines`, `for_marketplace`, `notable`, `recommended` and `needs_verification`
  - Affects: `prompts/digest.md` and `DigestSummary` change together; a custom prompt written for the old schema stops working
  - Migration: none for the default prompt

### Added
- **«Можна пропустити» line**: the digest says how many posts were left out and why (near-duplicates and less important ones).
  - Enable: always on
  - Settings: none
  - Limits: it counts candidates from the last 26 hours that did not make it into the digest

### Logic
- **Digest size**
  - Before: `DigestSize` defaulted to 5 and could not exceed 8, the limit of one Telegram message
  - After: it defaults to 7 and can be 1–12, because the digest is split into several messages
  - Effect: more posts in the digest by default; the model may leave weak ones out, and they are counted in «Можна пропустити»

## [v2026.11.24.40-crane] - 2026-11-24

### Logic
- **Scoring: what counts as valuable**
  - Before: posts were scored against three short topics (SEO, link building, Collaborator)
  - After: the prompt describes the owner's work on the Collaborator site catalog and eight areas of interest (Google updates, link building, SEO market, AI and SEO, publishers and media, competitors, tools and analytics, practical cases). Facts and numbers raise the score, an opinion without data is capped at 6, and a connection to the owner's work counts only when the text contains it
  - Effect: the digest and alerts favor news that affects a link marketplace; more posts about the general SEO market may score lower than before
- **Digest text: why it matters**
  - Before: the overview and each insight only said what was interesting
  - After: insights keep specific numbers and names, show opinions and forecasts as the author's, and say why a post matters for the marketplace only when the connection is real; the overview is cut to 350 characters and says plainly when nothing important happened
  - Effect: shorter, more specific digest text. The message layout does not change

## [v2026.11.24.39-finch] - 2026-11-24

### Fixed
- Fixed the first collection run failing for every source with «Збір не вдався» and `Status: 404, Service returned no content`: a source with no saved position yet is now read from the start of the day instead of raising an error.

## [v2026.11.24.38-lark] - 2026-11-24

### Fixed
- Fixed the first code deploy failing with "Cannot find required .azurefunctions directory": the build artifact now keeps hidden files.

## [v2026.11.24.38-wren] - 2026-11-24

### Setup required
- **`TF_TELEGRAM_API_ID`**: moved from GitHub Variables to GitHub Secrets
  - Where: GitHub Secrets (Settings → Secrets and variables → Actions → Secrets)
  - Value: the `api_id` from my.telegram.org, the same as before
  - Apply: create the secret and delete the old variable before you run the `infra` workflow; with an empty secret the plan fails

### Security
- The Telegram `api_id` is no longer read from GitHub Variables (not masked in the logs of a public repository), and `telegram_api_id` is a `sensitive` Terraform variable.

## [v2026.11.24.38-heron] - 2026-11-24

### Setup required
- **`TF_BUDGET_ALERT_EMAIL`, `TF_TELEGRAM_PHONE`, `TF_TELEGRAM_CHAT_ID`**: moved from GitHub Variables to GitHub Secrets (`TF_TELEGRAM_CHAT_ID` is optional)
  - Where: GitHub Secrets (Settings → Secrets and variables → Actions → Secrets)
  - Value: the same values as before
  - Apply: create the secrets, delete the old variables, then run the `infra` workflow. Without the secrets the workflow fails because the two required Terraform variables are empty

### Security
- Email, phone and chat id are no longer read from GitHub Variables, whose values are not masked in the logs of a public repository, and the matching Terraform variables are `sensitive`, so the plan summary hides them.

### Dependencies
- Terraform 1.9.8 → 1.17.2 (`.terraform-version`, used by `deploy.yml` and `infra.yml`).

## [v2026.11.24.38-otter] - 2026-11-24

### Logic
- **Scoring: topics of interest**
  - Before: `scoring.md` held the placeholders `{тема 1}` to `{тема 3}`, so posts were scored against nothing
  - After: posts are scored against SEO, link building and Collaborator as a platform
  - Effect: the digest favors posts on these topics; the example posts and the "not interesting" list are gone until real ones are added
- **Prompts: language**
  - Before: `scoring.md` and `digest.md` were written in Ukrainian
  - After: both are written in English and ask the model for Ukrainian `topic`, `reason`, `overview` and `insight`
  - Effect: the digest text stays Ukrainian; wording of scores and summaries may differ slightly

## [v2026.11.24.38-pine] - 2026-11-24

### Setup required
- **Infrastructure change**: new `run-now` queue and the `Storage Queue Data Contributor` role for `deployer_object_id`
  - Where: Terraform
  - Value: none
  - Apply: run the `infra` workflow with apply (or `terraform apply`) before the code merges. The app starts without it, but `tools/run-now.cs` cannot reach Azure until the role exists
- **`ManualRunsEnabled`**: optional (default `false`)
  - Where: App Setting (`app_settings`)
  - Value: `true` only while you test a job with `tools/run-now.cs`, then `false` again
  - Apply: `az functionapp config appsettings set -g <rg> -n <function-app> --settings ManualRunsEnabled=true`

### Added
- **Start a job now**: `dotnet run tools/run-now.cs -- digest --storage <account>` puts a job name (`collect`, `digest`, `alert`, `cleanup`) into the `run-now` queue and the app runs it instead of waiting for the schedule.
  - Enable: set `ManualRunsEnabled=true`; access to the queue is controlled by Azure roles
  - Settings: `ManualRunsEnabled` (default `false`)
  - Limits: it does not wait for the result (read the function logs); a failed job is not retried; `digest` and `alert` send real Telegram messages. See [run a job now](docs/user-guide/configuration.md#run-a-job-now)

### Security
- Anyone who can write to the `run-now` queue can start a job while `ManualRunsEnabled` is `true`; it is `false` unless you turn it on, and access to the queue is by Azure role only.

## [v2026.11.24.38-raven] - 2026-11-24

### Setup required
- **`TelegramPairingKey`**: required, the app does not start without it
  - Where: Key Vault (secret)
  - Value: a random string of 16-64 characters from `A-Z a-z 0-9 _ -` (it travels in a t.me link), for example `openssl rand -hex 16`
  - Apply: `az keyvault secret set --vault-name <kv> --name TelegramPairingKey --value "$(openssl rand -hex 16)"`, before the code deploys
- **`TelegramWebhookSecret`**: required, the app does not start without it
  - Where: Key Vault (secret)
  - Value: a random token of `A-Z a-z 0-9 _ -`, for example `openssl rand -hex 32`
  - Apply: `az keyvault secret set --vault-name <kv> --name TelegramWebhookSecret --value "$(openssl rand -hex 32)"`, before the code deploys
- **Infrastructure change**: new `ChatBinding` table, two Key Vault references, and the deployer gets `Storage Table Data Contributor`
  - Where: Terraform
  - Value: none
  - Apply: run the `infra` workflow with apply (or `terraform apply`) first, then set the two secrets, then merge the code
- **Connect the chat**: call Telegram `setWebhook`, then press **Start** in the bot with your pairing key
  - Where: command line, after the code is deployed
  - Value: webhook URL `https://<function-host>/api/telegram/webhook` with the `TelegramWebhookSecret` as `secret_token`
  - Apply: [installation, step 6](docs/user-guide/installation.md#step-6-connect-your-chat). Until the chat is paired, the digest and alerts fail and their posts wait for the next run
- **`telegram_chat_id` / `TF_TELEGRAM_CHAT_ID`**: now optional (default empty)
  - Where: Terraform variable, GitHub Variable
  - Value: leave it as it is to keep sending to the same chat; clear it to bind the chat by pairing instead
  - Apply: nothing, an existing value keeps working and turns pairing off

### Contract changes
- **App Settings: `TelegramChatId` is optional** (compatible)
  - Before: required, the app did not start without it
  - After: optional; when set it overrides the paired chat, when empty the chat comes from pairing
  - Affects: nothing for an existing setup that has it set
  - Migration: none
- **Storage: new table `ChatBinding`** (compatible)
  - Before: no such table
  - After: one row (partition `chat`, row `digest`, column `ChatId`) holds the paired chat; delete the row to pair another chat
  - Affects: nothing
  - Migration: none, Terraform creates the table and the app creates it locally
- **HTTP: new anonymous endpoint `POST /api/telegram/webhook`** (compatible)
  - Before: the app had only timer and queue triggers
  - After: the bot's webhook; requests without the `X-Telegram-Bot-Api-Secret-Token` header are rejected with 401
  - Affects: nothing
  - Migration: none

### Added
- **Chat pairing**: write `/start <pairing key>` to the bot in a private chat and the agent remembers that chat for the digest and alerts. It replies «✅ Чат прив'язано. Дайджести й алерти надходитимуть сюди.»
  - Enable: on by default; needs the setup above
  - Settings: `TelegramPairingKey`, `TelegramWebhookSecret` (secrets); `TelegramChatId` stays as an override
  - Limits: one chat only, the first pairing wins; groups and channels cannot be paired; wrong keys get no reply. See [installation](docs/user-guide/installation.md#step-6-connect-your-chat)

### Security
- The webhook compares the secret token and the pairing key in constant time and never logs either. It checks the secret before reading the request body and accepts bodies up to 64 KB.

### Dependencies
- Added `Microsoft.Azure.Functions.Worker.Extensions.Http` 3.3.0 (the HTTP trigger).

## [v2026.11.24.38-iris] - 2026-11-24

### Setup required
- **Let `github-actions[bot]` push to `main`**: required for the changelog headings to receive the build version. The release itself works without it, and the next release renames the headings.
  - Where: repository settings, branch protection or rulesets for `main`
  - Value: allow pushes by `github-actions[bot]` (the `GITHUB_TOKEN` of the release job), without a pull request
  - Apply: before merging this change

### Contract changes
- **Release tag: `vYYYY.MM.DD.N` becomes `vYYYY.MM.DD.N-word`** (compatible)
  - Before: `v2026.11.24.131`
  - After: `v2026.11.24.131-falcon` when the merged change adds a changelog section; a push with no section keeps the plain tag
  - Affects: anything that parses release tags. The rollback input accepts both shapes
  - Migration: none, old tags keep working
- **Release notes come from `CHANGELOG.md`** (compatible)
  - Before: notes generated by GitHub
  - After: the text of the changelog section; GitHub still generates the notes when there is no section
  - Affects: readers of the GitHub Releases page
  - Migration: none

### Added
- **`CHANGELOG.md`**: a changelog for operators, written in each pull request by the `write-changelog` skill, in categories with templates.
  - Enable: on by default
  - Settings: none
  - Limits: only changes that alter behavior, a contract or a setting are listed
