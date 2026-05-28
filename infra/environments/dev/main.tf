data "azurerm_resource_group" "this" {
  name = var.resource_group_name
}

resource "random_string" "suffix" {
  length  = 5
  upper   = false
  lower   = true
  numeric = true
  special = false
}

locals {
  tags = {
    project = "azfunc-pub"
    env     = var.environment
    managed = "opentofu"
  }
}

module "naming" {
  source        = "../../modules/naming"
  environment   = var.environment
  unique_suffix = random_string.suffix.result
}

module "observability" {
  source              = "../../modules/observability"
  resource_group_name = data.azurerm_resource_group.this.name
  location            = data.azurerm_resource_group.this.location
  log_analytics_name  = module.naming.names.log_analytics
  app_insights_name   = module.naming.names.app_insights
  retention_days      = var.log_retention_days
  tags                = local.tags
}

resource "azurerm_user_assigned_identity" "function" {
  name                = module.naming.names.function_identity
  resource_group_name = data.azurerm_resource_group.this.name
  location            = data.azurerm_resource_group.this.location
  tags                = local.tags
}

resource "azurerm_user_assigned_identity" "sharepoint_mock" {
  name                = module.naming.names.sharepoint_identity
  resource_group_name = data.azurerm_resource_group.this.name
  location            = data.azurerm_resource_group.this.location
  tags                = local.tags
}

resource "azurerm_user_assigned_identity" "sitecore_mock" {
  name                = module.naming.names.sitecore_identity
  resource_group_name = data.azurerm_resource_group.this.name
  location            = data.azurerm_resource_group.this.location
  tags                = local.tags
}

module "service_bus" {
  source                     = "../../modules/service-bus"
  resource_group_name        = data.azurerm_resource_group.this.name
  location                   = data.azurerm_resource_group.this.location
  namespace_name             = module.naming.names.service_bus_namespace
  topic_name                 = module.naming.names.service_bus_topic
  subscription_name          = module.naming.names.service_bus_subscription
  log_analytics_workspace_id = module.observability.log_analytics_id
  tags                       = local.tags
}

module "container_registry" {
  source                     = "../../modules/container-registry"
  resource_group_name        = data.azurerm_resource_group.this.name
  location                   = data.azurerm_resource_group.this.location
  name                       = module.naming.names.container_registry
  log_analytics_workspace_id = module.observability.log_analytics_id
  tags                       = local.tags
}

module "container_apps_env" {
  source                     = "../../modules/container-apps-env"
  resource_group_name        = data.azurerm_resource_group.this.name
  location                   = data.azurerm_resource_group.this.location
  name                       = module.naming.names.container_apps_env
  log_analytics_workspace_id = module.observability.log_analytics_id
  tags                       = local.tags
}

module "sharepoint_mock" {
  source                          = "../../modules/container-app"
  resource_group_name             = data.azurerm_resource_group.this.name
  name                            = module.naming.names.container_app_sharepoint
  container_app_environment_id    = module.container_apps_env.id
  identity_id                     = azurerm_user_assigned_identity.sharepoint_mock.id
  identity_principal_id           = azurerm_user_assigned_identity.sharepoint_mock.principal_id
  container_registry_id           = module.container_registry.id
  container_registry_login_server = module.container_registry.login_server
  image                           = var.placeholder_image
  app_insights_connection_string  = module.observability.app_insights_connection_string
  additional_env_vars = {
    APPLICATIONINSIGHTS_AUTHENTICATION_STRING = "ClientId=${azurerm_user_assigned_identity.sharepoint_mock.client_id};Authorization=AAD"
  }
  tags = local.tags
}

module "sitecore_mock" {
  source                          = "../../modules/container-app"
  resource_group_name             = data.azurerm_resource_group.this.name
  name                            = module.naming.names.container_app_sitecore
  container_app_environment_id    = module.container_apps_env.id
  identity_id                     = azurerm_user_assigned_identity.sitecore_mock.id
  identity_principal_id           = azurerm_user_assigned_identity.sitecore_mock.principal_id
  container_registry_id           = module.container_registry.id
  container_registry_login_server = module.container_registry.login_server
  image                           = var.placeholder_image
  app_insights_connection_string  = module.observability.app_insights_connection_string
  additional_env_vars = {
    APPLICATIONINSIGHTS_AUTHENTICATION_STRING = "ClientId=${azurerm_user_assigned_identity.sitecore_mock.client_id};Authorization=AAD"
  }
  tags = local.tags
}

resource "azurerm_role_assignment" "sharepoint_mock_monitoring" {
  scope                = module.observability.app_insights_id
  role_definition_name = "Monitoring Metrics Publisher"
  principal_id         = azurerm_user_assigned_identity.sharepoint_mock.principal_id
}

resource "azurerm_role_assignment" "sitecore_mock_monitoring" {
  scope                = module.observability.app_insights_id
  role_definition_name = "Monitoring Metrics Publisher"
  principal_id         = azurerm_user_assigned_identity.sitecore_mock.principal_id
}

module "function_app" {
  source                         = "../../modules/function-app"
  resource_group_name            = data.azurerm_resource_group.this.name
  location                       = data.azurerm_resource_group.this.location
  name                           = module.naming.names.function_app
  plan_name                      = module.naming.names.function_plan
  storage_account_name           = module.naming.names.function_storage
  identity_id                    = azurerm_user_assigned_identity.function.id
  identity_client_id             = azurerm_user_assigned_identity.function.client_id
  identity_principal_id          = azurerm_user_assigned_identity.function.principal_id
  app_insights_id                = module.observability.app_insights_id
  app_insights_connection_string = module.observability.app_insights_connection_string
  log_analytics_workspace_id     = module.observability.log_analytics_id
  service_bus_namespace_fqdn     = module.service_bus.fully_qualified_namespace
  service_bus_topic_name         = module.service_bus.topic_name
  service_bus_subscription_name  = module.service_bus.subscription_name
  service_bus_subscription_id    = module.service_bus.subscription_id
  sharepoint_base_url            = module.sharepoint_mock.url
  sitecore_base_url              = coalesce(var.sitecore_webhook_url, module.sitecore_mock.url)
  tags                           = local.tags
}
