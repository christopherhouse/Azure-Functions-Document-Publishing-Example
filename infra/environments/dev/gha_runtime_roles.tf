# Data-plane access for the GitHub Actions federated SP so the `integration`
# workflow can publish to the Service Bus topic and query App Insights via the
# underlying Log Analytics workspace. Bootstrap only grants Owner on the RG;
# Owner doesn't include data-plane actions for SB or LAWS.

data "azuread_service_principal" "gha" {
  client_id = var.gha_client_id
}

resource "azurerm_role_assignment" "gha_sb_sender" {
  scope                = module.service_bus.topic_id
  role_definition_name = "Azure Service Bus Data Sender"
  principal_id         = data.azuread_service_principal.gha.object_id
}

resource "azurerm_role_assignment" "gha_laws_reader" {
  scope                = module.observability.log_analytics_id
  role_definition_name = "Log Analytics Reader"
  principal_id         = data.azuread_service_principal.gha.object_id
}
