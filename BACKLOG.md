# Backlog

Living doc so a fresh Claude session can resume cold. Keep entries terse;
delete what's done.

## Current state (snapshot 2026-05-28)

- **Merged:** PR #1 scaffold, PR #2 storage AAD fix, PR #3 function unit tests + CI.
- **Deployed to `rg-azfunc-pub-dev` (Sub `8bd05b2f-...`, East US 2):** all infra applied — Service Bus, ACR, CAE, both container apps, function app + plan + storage, App Insights + LAWS, UAMIs, RBAC, diagnostic settings.
- **NOT yet deployed:**
  - **Function code** — function app is empty. The `function-app` workflow only triggers on changes under `src/Function/**`, `src/Shared/**`, or `tests/Function.Tests/**`. Any change to those (or `workflow_dispatch`) ships it.
  - **Mock images** — `mocks` workflow only triggers on changes under `src/SharePointMock/**`, `src/SitecoreMock/**`, or `src/Shared/**`. Until it runs, both container apps are on the public `mcr.microsoft.com/k8se/quickstart:latest` placeholder.
- **Local SB emulator** ready under `local/service-bus-emulator/`.
- **End-to-end on Azure has never run** because of the deployment gap above. Pushing any change that touches the relevant paths (or manually dispatching both workflows) closes it.

## Open PRs

None as of snapshot. Check `gh pr list` before assuming.

## Backlog (rough priority order)

### 1. Dead-letter handler  *(high)*
Second function in the same Function app that drains
`sbts-publisher/$deadletterqueue`, logs `DeadLetterReason` /
`DeadLetterErrorDescription` + the message body, and at minimum emits a
custom App Insights event. Stretch: republish to the live subscription after
a delay (manual / on-demand). Important for credibility — a reference
pipeline that silently loses poison messages is a bad demo.

Files: `src/Function/DeadLetterHandlerFunction.cs` (new). New attribute
target: `topicName: "%ServiceBus:TopicName%", subscriptionName: "%ServiceBus:SubscriptionName%/$deadletterqueue"`.

### 2. Custom telemetry across the pipeline  *(high)*
Add operation IDs / `Activity` propagation so the App Insights end-to-end
map lights up across publisher → SB → function → SharePoint mock → Sitecore
mock. Emit a structured `DocumentPublished` custom event with dimensions
(siteId, driveId, itemId, fileName, sizeBytes, durationMs). Currently we
only have logs.

Touches: `src/Function/DocumentPublishingFunction.cs`,
`src/Shared/SharePoint/SharePointClient.cs`, `src/Shared/Sitecore/SitecoreClient.cs`,
both mocks' `Program.cs`, `src/Publisher/Program.cs` (start the root activity).

### 3. Lint workflow  *(quick win)*
New `.github/workflows/lint.yml` running on every PR:
- `tofu fmt -check -recursive infra/`
- `dotnet format --verify-no-changes` on the solution
- Optional: `tflint` or `tfsec`

Should fail PRs that drift on formatting. Catches stuff the local hooks miss.

### 4. Bump GH Actions to Node 24-compatible versions  *(trivial)*
GH warned in PR #3's run log: `actions/checkout@v4`, `actions/setup-dotnet@v4`,
`actions/upload-artifact@v4` are on Node 20 which is deprecated June 2026.
Either pin to whatever new majors exist, or set `FORCE_JAVASCRIPT_ACTIONS_TO_NODE24=true`.

Files: all three workflows under `.github/workflows/`.

### 5. Dependabot config  *(quick win)*
`.github/dependabot.yml` covering:
- `nuget` ecosystem on `/` (the .sln globs it)
- `github-actions` ecosystem on `/`
- `terraform` ecosystem on `infra/` (works for tofu provider versions too)

Weekly schedule, group minor + patch.

### 6. Tighten SharePoint mock  *(medium)*
Currently the mock generates a fake text doc from the IDs. Replace with:
- In-memory map keyed by `(siteId, driveId, itemId)` with seeded sample documents (small PDF, text, image)
- `404` when item not found (so the function's failure-propagation tests have something to hit in integration)
- Optional `If-None-Match` / ETag headers for completeness

Files: `src/SharePointMock/Program.cs`, possibly a new `DocumentStore` class.

### 7. DevContainer + one-command bringup  *(nice-to-have)*
`.devcontainer/devcontainer.json` with .NET 10 SDK, Docker, OpenTofu, Azure
CLI, gh. Plus a `Makefile` (or `tasks.json`) wrapping common flows:
`make local-up` (emulator + both mocks + `func start`), `make publish-event`,
`make destroy-dev`.

### 8. Integration tests against deployed dev  *(nice-to-have)*
A workflow-dispatch-only test that hits the deployed function via the
publisher CLI, asserts the SharePoint mock saw the GETs and the Sitecore
mock saw the POST. Runs against real Azure. Needs a way to inspect ACA logs
or scrape `webhook.site` programmatically.

### 9. README polish + architecture diagram  *(low)*
The current ASCII art is fine but a real diagram (Mermaid or D2 in markdown)
would land better. Plus a "how MI flows" section that an unfamiliar reader
could follow.

## Things I've considered but don't think are worth doing

- Bicep alternative of the tofu modules — duplication, no upside.
- Promoting to multi-env (dev/test/prod) — Chris explicitly chose dev-only; revisit only if asked.
- Replacing the SB emulator with Azurite — Azurite doesn't speak Service Bus, so it's not actually an alternative.

## Operational facts to remember

- Tofu state: backend in `cmhtfstatesa` storage account, RG `RG-TF`,
  container `tfstate`. Keys: `azpubfunc-bootstrap.tfstate` (bootstrap),
  `azpubfunc-dev.tfstate` (dev environment).
- GHA service principal: client_id `4d66e196-0ed9-4f7d-9d23-c853699b82e8`,
  Owner on `rg-azfunc-pub-dev`, Storage Blob Data Contributor on
  `cmhtfstatesa`. Federated creds for `main`, `pull_request`, `environment:dev`.
- GitHub secrets at repo scope: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`,
  `AZURE_SUBSCRIPTION_ID`. `dev` environment exists.
- The container app `image` is `ignore_changes`'d in tofu, so the `mocks`
  workflow can roll revisions without infra drift.
- Function uses `AzureWebJobsStorage = ""` + `AzureWebJobsStorage__accountName`
  with MI — this is a known azurerm provider quirk for Flex Consumption.
- The provider has `storage_use_azuread = true` so post-create blob polls
  go through AAD (storage has `shared_access_key_enabled = false`).
