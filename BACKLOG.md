# Backlog

Living doc so a fresh Claude session can resume cold. Keep entries terse;
delete what's done.

## Current state (snapshot 2026-05-29)

- **Merged:** PR #1 scaffold, PR #2 storage AAD fix, PR #3 function unit tests + CI, PR #4 backlog doc, PR #5 dead-letter handler, PR #6 custom telemetry, PR #7 lint workflow, PR #8 bump GH actions, PR #9 dependabot config, PR #10 SharePoint mock store + 404s, PR #11 README polish + Mermaid diagram, PR #12 integration test workflow.
- **All infra applied** to `rg-azfunc-pub-dev` (Sub `8bd05b2f-...`, East US 2): Service Bus, ACR, CAE, both container apps, function app + plan + storage, App Insights + LAWS, UAMIs, RBAC, diagnostic settings.
- **Function code deployed** to `func-azfunc-pub-dev*` via `function-app` workflow (latest run 2026-05-29).
- **Mock images deployed** to both container apps via `mocks` workflow (latest run 2026-05-29 after the DocumentStore PR).
- **End-to-end on Azure**: covered by the new `integration` workflow (`workflow_dispatch`), runs happy-path + dead-letter assertions against the live pipeline.
- **Local SB emulator** ready under `local/service-bus-emulator/`.

## Open PRs

None as of snapshot. Check `gh pr list` before assuming.

## Backlog (rough priority order)

### 1. DevContainer + one-command bringup  *(nice-to-have)*
`.devcontainer/devcontainer.json` with .NET 10 SDK, Docker, OpenTofu, Azure
CLI, gh. Plus a `Makefile` (or `tasks.json`) wrapping common flows:
`make local-up` (emulator + both mocks + `func start`), `make publish-event`,
`make destroy-dev`.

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
