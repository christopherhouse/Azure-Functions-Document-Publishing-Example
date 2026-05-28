# Bootstrap

One-time stack that creates the Entra app registration, service principal,
federated credentials for GitHub Actions OIDC, the workload resource group,
and RBAC so GHA can deploy the dev environment without secrets.

## Run it (locally, with your own credentials)

```powershell
az login --tenant 76de2d2d-77f8-438d-9a87-01806f2345da
az account set --subscription 8bd05b2f-62c5-4def-9869-f0617ebb3970

cd infra/bootstrap
cp terraform.tfvars.example terraform.tfvars   # then edit if needed

tofu init
tofu plan -out tfplan
tofu apply tfplan
```

## After it applies

Capture the three outputs and add them to the repo's GitHub Actions secrets:

| Output                | GitHub secret          |
| --------------------- | ---------------------- |
| `gha_client_id`       | `AZURE_CLIENT_ID`      |
| `gha_tenant_id`       | `AZURE_TENANT_ID`      |
| `gha_subscription_id` | `AZURE_SUBSCRIPTION_ID`|

Also create a GitHub environment named `dev` in the repo settings (the
federated credential is bound to `environment:dev`).
