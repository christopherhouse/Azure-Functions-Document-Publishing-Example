# Azure-Functions-Document-Publishing-Example

End-to-end mock of a document-publishing pipeline:

```
Publisher CLI ──► Service Bus topic ──► Function (Flex Consumption)
                                              │
                                              ├──► SharePoint mock (Container App)
                                              │       GET drive item + content
                                              │
                                              └──► Sitecore mock (Container App)
                                                  or webhook.site
                                                  POST upload
```

The function is triggered by `Microsoft.Graph.ListUpdated`-shaped CloudEvents
landing on a Service Bus topic (in the real world: published by Microsoft Graph
through an Event Grid partner topic). It calls SharePoint to fetch the
referenced drive item metadata + content, then POSTs the file as a base64 blob
to "Sitecore".

Identity-based connections everywhere in Azure (no SAS, no account keys). The
local Service Bus emulator is the only path that uses SAS, because that's the
only auth mode the emulator supports.

## Stack

| Concern             | Tool                                       |
| ------------------- | ------------------------------------------ |
| Function runtime    | .NET 10, isolated worker, Flex Consumption |
| Mocks               | ASP.NET minimal API, Azure Container Apps  |
| Container registry  | Azure Container Registry (Basic)           |
| Messaging           | Azure Service Bus Standard (topic)         |
| Observability       | Workspace-based App Insights + LAWS        |
| IaC                 | OpenTofu, AzureRM provider 4.x             |
| CI/CD               | GitHub Actions, OIDC, no secrets           |
| Local message bus   | Microsoft Service Bus emulator (Docker)    |

## Repository layout

```
src/
  Shared/           DTOs + HttpClient-based SharePoint / Sitecore clients
  Function/         SB-triggered Flex Consumption function
  SharePointMock/   ASP.NET minimal API mimicking Microsoft Graph drive item shape
  SitecoreMock/     ASP.NET minimal API receiving uploads (offline fallback)
  Publisher/        CLI that publishes mock events to the SB topic
infra/
  bootstrap/        One-time SP + federated creds + RG + state RBAC
  modules/          naming, observability, service-bus, container-*, function-app, diagnostic-settings
  environments/dev/ Calls modules into the workload RG
local/
  service-bus-emulator/   docker-compose for local SB emulator
.github/workflows/
  infra.yml         tofu plan/apply/destroy
  app.yml           build + deploy function
  mocks.yml         build + push images, update ACA revisions
```

## One-time bootstrap

Run locally with your own Azure credentials. Creates the GitHub Actions Entra
app, federated credentials, workload resource group, and the RBAC needed for
GHA to take over.

```powershell
az login --tenant 76de2d2d-77f8-438d-9a87-01806f2345da
az account set --subscription 8bd05b2f-62c5-4def-9869-f0617ebb3970

cd infra/bootstrap
cp terraform.tfvars.example terraform.tfvars
tofu init
tofu apply
```

Take the three outputs (`gha_client_id`, `gha_tenant_id`, `gha_subscription_id`)
and add them as GitHub Actions repository secrets (`AZURE_CLIENT_ID`,
`AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`). Also create a GitHub **environment**
named `dev` — the federated credential is scoped to it.

## Deploy from GitHub Actions

1. **`infra`** — runs on push to `main` (or workflow_dispatch). Plans on PR. Provisions all Azure resources into `rg-azfunc-pub-dev`. Container apps come up on a public placeholder image.
2. **`mocks`** — builds the two ASP.NET images, pushes to ACR (managed-identity auth), updates each container app revision in place.
3. **`function-app`** — zips and deploys the function to the Flex Consumption plan.

The container app `image` is `ignore_changes`'d in tofu so the `mocks`
workflow can roll new revisions without infra drift.

## Local development

### Start the Service Bus emulator

```powershell
cd local/service-bus-emulator
cp .env.example .env   # set ACCEPT_EULA=Y + strong MSSQL_SA_PASSWORD
docker compose up -d
```

### Run the mocks

```powershell
dotnet run --project src/SharePointMock --urls http://0.0.0.0:8081
dotnet run --project src/SitecoreMock   --urls http://0.0.0.0:8082
```

### Run the function

```powershell
cp src/Function/local.settings.json.example src/Function/local.settings.json
cd src/Function
func start            # or: dotnet run
```

`local.settings.json` is gitignored. It points the function at the local
emulator (SAS) and the local SharePoint/Sitecore mocks on `http://localhost:8081`
and `http://localhost:8082`.

### Publish a test event

```powershell
dotnet run --project src/Publisher -- \
  --ServiceBus:ConnectionString="Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;" \
  --Event:SiteId=site-123 \
  --Event:DriveId=drive-abc \
  --Event:ItemId=item-789 \
  --Event:FileName=quarterly-report.pdf
```

### Publish to the real Azure topic

```powershell
az login
dotnet run --project src/Publisher -- \
  --ServiceBus:Namespace=sbns-azfunc-pub-dev.servicebus.windows.net \
  --Event:SiteId=site-123 \
  --Event:DriveId=drive-abc \
  --Event:ItemId=item-789
```

Uses `DefaultAzureCredential` — your `az` session is the principal. You'll need
**Azure Service Bus Data Sender** on the topic.

## Pointing "Sitecore" at webhook.site

Grab a unique URL from <https://webhook.site> and set
`sitecore_webhook_url` in `infra/environments/dev/terraform.tfvars`, then apply.
The function will POST uploads there instead of to the Sitecore container app.

## Notes / known sharp edges

- Flex Consumption requires the `AzureWebJobsStorage` setting to be set to an empty string and `AzureWebJobsStorage__accountName` / `__credential=managedidentity` / `__clientId` to be used for the actual storage connection. This is a current `azurerm` provider quirk.
- Service Bus topic role assignments must be scoped to the **subscription** resource, not the topic. The function module already does this.
- ACR must allow ARM audience tokens (default for new registries) for ACA managed-identity image pull to work.
