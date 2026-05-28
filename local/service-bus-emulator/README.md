# Service Bus emulator

Spins up Microsoft's official Service Bus emulator preconfigured with the
`sbt-sharepoint-events` topic and `sbts-publisher` subscription used by the
function.

The emulator only speaks SAS, so this is the **only** code path in the project
that uses a connection string. Every deployed environment uses managed identity.

## Run

```powershell
cp .env.example .env   # set ACCEPT_EULA=Y and a strong MSSQL_SA_PASSWORD
docker compose up -d
```

Health check: <http://localhost:5300/health>.

## Connection string for local apps

```
Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;
```

That value is what `local.settings.json` and the publisher's
`--ServiceBus:ConnectionString` expect.
