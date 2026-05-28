data "azurerm_client_config" "current" {}

resource "azurerm_resource_group" "workload" {
  name     = var.workload_resource_group_name
  location = var.location
  tags = {
    project = "azfunc-pub"
    env     = "dev"
    managed = "opentofu"
  }
}

resource "azuread_application" "gha" {
  display_name = var.app_registration_display_name
  owners       = [data.azurerm_client_config.current.object_id]
}

resource "azuread_service_principal" "gha" {
  client_id                    = azuread_application.gha.client_id
  app_role_assignment_required = false
  owners                       = [data.azurerm_client_config.current.object_id]
}

locals {
  fic_subjects = {
    main    = "repo:${var.github_repository}:ref:refs/heads/main"
    pr      = "repo:${var.github_repository}:pull_request"
    env_dev = "repo:${var.github_repository}:environment:dev"
  }
}

resource "azuread_application_federated_identity_credential" "gha" {
  for_each       = local.fic_subjects
  application_id = azuread_application.gha.id
  display_name   = "gha-${each.key}"
  description    = "GitHub Actions OIDC for ${each.key}"
  audiences      = ["api://AzureADTokenExchange"]
  issuer         = "https://token.actions.githubusercontent.com"
  subject        = each.value
}

resource "azurerm_role_assignment" "workload_owner" {
  scope                = azurerm_resource_group.workload.id
  role_definition_name = "Owner"
  principal_id         = azuread_service_principal.gha.object_id
  description          = "GHA SP needs Owner on workload RG to create resources and assign RBAC to managed identities."
}

data "azurerm_storage_account" "tfstate" {
  provider            = azurerm.state
  name                = var.tf_state_storage_account
  resource_group_name = var.tf_state_resource_group
}

resource "azurerm_role_assignment" "tfstate_blob" {
  provider             = azurerm.state
  scope                = data.azurerm_storage_account.tfstate.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azuread_service_principal.gha.object_id
  description          = "GHA SP reads/writes Terraform state blobs."
}
