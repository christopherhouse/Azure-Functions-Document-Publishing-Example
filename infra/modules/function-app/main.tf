resource "azurerm_storage_account" "fn" {
  name                            = var.storage_account_name
  resource_group_name             = var.resource_group_name
  location                        = var.location
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  account_kind                    = "StorageV2"
  shared_access_key_enabled       = false
  allow_nested_items_to_be_public = false
  min_tls_version                 = "TLS1_2"
  tags                            = var.tags
}

resource "azurerm_storage_container" "deployments" {
  name                  = "deployments"
  storage_account_id    = azurerm_storage_account.fn.id
  container_access_type = "private"
}

resource "azurerm_role_assignment" "fn_storage_blob_owner" {
  scope                = azurerm_storage_account.fn.id
  role_definition_name = "Storage Blob Data Owner"
  principal_id         = var.identity_principal_id
}

resource "azurerm_role_assignment" "fn_sb_receiver" {
  scope                = var.service_bus_subscription_id
  role_definition_name = "Azure Service Bus Data Receiver"
  principal_id         = var.identity_principal_id
}

resource "azurerm_role_assignment" "fn_monitoring_publisher" {
  scope                = var.app_insights_id
  role_definition_name = "Monitoring Metrics Publisher"
  principal_id         = var.identity_principal_id
}

resource "azurerm_service_plan" "fn" {
  name                = var.plan_name
  resource_group_name = var.resource_group_name
  location            = var.location
  sku_name            = "FC1"
  os_type             = "Linux"
  tags                = var.tags
}

resource "azurerm_function_app_flex_consumption" "fn" {
  name                = var.name
  resource_group_name = var.resource_group_name
  location            = var.location
  service_plan_id     = azurerm_service_plan.fn.id

  storage_container_type            = "blobContainer"
  storage_container_endpoint        = "${azurerm_storage_account.fn.primary_blob_endpoint}${azurerm_storage_container.deployments.name}"
  storage_authentication_type       = "UserAssignedIdentity"
  storage_user_assigned_identity_id = var.identity_id

  runtime_name           = "dotnet-isolated"
  runtime_version        = "10.0"
  maximum_instance_count = 40
  instance_memory_in_mb  = 2048

  identity {
    type         = "UserAssigned"
    identity_ids = [var.identity_id]
  }

  site_config {
    application_insights_connection_string = var.app_insights_connection_string
  }

  app_settings = {
    AzureWebJobsStorage              = ""
    AzureWebJobsStorage__accountName = azurerm_storage_account.fn.name
    AzureWebJobsStorage__credential  = "managedidentity"
    AzureWebJobsStorage__clientId    = var.identity_client_id

    ServiceBusConnection__fullyQualifiedNamespace = var.service_bus_namespace_fqdn
    ServiceBusConnection__credential              = "managedidentity"
    ServiceBusConnection__clientId                = var.identity_client_id

    SharePoint__BaseUrl          = var.sharepoint_base_url
    Sitecore__BaseUrl            = var.sitecore_base_url
    ServiceBus__TopicName        = var.service_bus_topic_name
    ServiceBus__SubscriptionName = var.service_bus_subscription_name

    APPLICATIONINSIGHTS_AUTHENTICATION_STRING = "ClientId=${var.identity_client_id};Authorization=AAD"
  }

  tags = var.tags

  depends_on = [
    azurerm_role_assignment.fn_storage_blob_owner,
    azurerm_role_assignment.fn_sb_receiver,
    azurerm_role_assignment.fn_monitoring_publisher,
  ]
}

module "diag_func" {
  source                     = "../diagnostic-settings"
  name                       = "diag-to-laws"
  target_resource_id         = azurerm_function_app_flex_consumption.fn.id
  log_analytics_workspace_id = var.log_analytics_workspace_id
}

module "diag_storage" {
  source                     = "../diagnostic-settings"
  name                       = "diag-to-laws"
  target_resource_id         = azurerm_storage_account.fn.id
  log_analytics_workspace_id = var.log_analytics_workspace_id
}
