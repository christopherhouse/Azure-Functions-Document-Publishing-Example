output "gha_client_id" {
  description = "Set as AZURE_CLIENT_ID GitHub secret."
  value       = azuread_application.gha.client_id
}

output "gha_tenant_id" {
  description = "Set as AZURE_TENANT_ID GitHub secret."
  value       = var.tenant_id
}

output "gha_subscription_id" {
  description = "Set as AZURE_SUBSCRIPTION_ID GitHub secret."
  value       = var.target_subscription_id
}

output "workload_resource_group" {
  description = "Resource group the GHA SP can deploy into."
  value       = azurerm_resource_group.workload.name
}
