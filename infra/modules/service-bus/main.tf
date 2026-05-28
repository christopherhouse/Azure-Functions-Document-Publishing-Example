resource "azurerm_servicebus_namespace" "this" {
  name                          = var.namespace_name
  resource_group_name           = var.resource_group_name
  location                      = var.location
  sku                           = "Standard"
  local_auth_enabled            = false
  public_network_access_enabled = true
  minimum_tls_version           = "1.2"
  tags                          = var.tags
}

resource "azurerm_servicebus_topic" "events" {
  name         = var.topic_name
  namespace_id = azurerm_servicebus_namespace.this.id

  default_message_ttl   = "P14D"
  max_size_in_megabytes = 1024
}

resource "azurerm_servicebus_subscription" "publisher" {
  name                                 = var.subscription_name
  topic_id                             = azurerm_servicebus_topic.events.id
  max_delivery_count                   = 10
  default_message_ttl                  = "P14D"
  lock_duration                        = "PT1M"
  dead_lettering_on_message_expiration = true
}

module "diag" {
  source                     = "../diagnostic-settings"
  name                       = "diag-to-laws"
  target_resource_id         = azurerm_servicebus_namespace.this.id
  log_analytics_workspace_id = var.log_analytics_workspace_id
}
