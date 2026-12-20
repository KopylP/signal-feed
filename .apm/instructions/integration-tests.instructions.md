---
description: "Rules for the integration test project (Azurite, WireMock)"
applyTo: "tests/PostAgent.IntegrationTests/**"
---

# tests/PostAgent.IntegrationTests

The real adapters (`Infrastructure/` classes) against emulators: Azurite for Blob, Queue and Table storage, WireMock stubs for the Telegram Bot API and the OpenAI Responses and Chat Completions APIs (ADR-0031). Never real Azure, Telegram or OpenAI.
Run: `dotnet test --project tests/PostAgent.IntegrationTests`. Azurite starts in Docker (Testcontainers), or set `AZURITE_CONNECTION_STRING` to a running one on this machine (`AzuriteFixture.EnsureLocal` refuses any other: the reset wipes the account).

## Rules

- Folders mirror `src/PostAgent.Core` (`Digest/Infrastructure/DigestRequestQueueTests`); names and layout as in the unit tests: `XTests`, `Method_Condition_Result`, `// Arrange`, `// Act`, `// Assert`.
- A test class joins a collection and never runs in parallel with the others on the same emulator: `[Collection(AzuriteCollection.Name)]`, `[Collection(TelegramApiCollection.Name)]` or `[Collection(OpenAIApiCollection.Name)]`.
- Every test starts clean: `IAsyncLifetime.InitializeAsync` calls `AzuriteFixture.ResetAsync`, `TelegramBotApiStub.Reset` or `OpenAIApiStub.Reset`.
- Build clients with the fixture (`CreateQueueClient`, `CreateBlobServiceClient`, ...): it uses the production options (`StorageServices.QueueOptions()`, Base64 messages).
- Assert on what the emulator holds (the blob, the message, the entity) or on the requests the stub received (`StubbedMethod.Requests()`), not on mocks.
- Bot API answers are JSON files in `tests/PostAgent.TestKit/TestFiles/Responses/Telegram/`; stub a method with `Responds(file)`, for one chat with `ForChat(id)`. `VerifyEveryRequestWasStubbed` catches a call nobody expected.
- OpenAI answers are files in `TestFiles/Responses/OpenAI/` (`.json` a whole response, `.txt` the events of a streamed one); `OpenAIApiStub.RespondInOrder(files)` answers the calls in order (`RespondToChatCompletions(file)` for the Chat Completions API of scoring and the digest), the client is built as in production with `ClientOptions()`.
- The Telegram adapters keep their own typed `HttpClient`; a test points it at the stub with `TelegramBotApiStub.CreateHttpClient()`, with no change to production code. To test the clients as the host registers them (resilience included), set `ConfigurePrimaryHttpMessageHandler(telegram.CreateHandler)` (`NotificationsServicesTests`).
- Telemetry: `NotificationsServicesTests` starts a host with the telemetry of `Program.cs`, exporting to a WireMock stand-in for the Application Insights ingestion endpoint, and checks that the bot token never leaves the app (ADR-0032); keep it in step with `Program.cs`.
- Objects built more than once come from the factories in `tests/PostAgent.TestKit`. Values the test does not depend on (names, ids, texts) come from `Any` (ADR-0033).
- Every class is sealed, static or abstract (`TestConventionsTests`).
