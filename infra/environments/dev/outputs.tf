output "resource_group" {
  value = data.azurerm_resource_group.this.name
}

output "function_app_name" {
  value = module.function_app.name
}

output "function_default_hostname" {
  value = module.function_app.default_hostname
}

output "service_bus_namespace" {
  value = module.service_bus.namespace_name
}

output "service_bus_fqdn" {
  value = module.service_bus.fully_qualified_namespace
}

output "service_bus_topic" {
  value = module.service_bus.topic_name
}

output "container_registry_login_server" {
  value = module.container_registry.login_server
}

output "container_registry_name" {
  value = module.container_registry.name
}

output "sharepoint_mock_url" {
  value = module.sharepoint_mock.url
}

output "sitecore_mock_url" {
  value = module.sitecore_mock.url
}

output "sharepoint_mock_app_name" {
  value = module.sharepoint_mock.name
}

output "sitecore_mock_app_name" {
  value = module.sitecore_mock.name
}

output "function_identity_client_id" {
  value = azurerm_user_assigned_identity.function.client_id
}

output "log_analytics_workspace_id" {
  value = module.observability.log_analytics_id
}
