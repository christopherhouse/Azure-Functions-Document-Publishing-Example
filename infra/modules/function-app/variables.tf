variable "resource_group_name" { type = string }
variable "location" { type = string }
variable "name" { type = string }
variable "plan_name" { type = string }
variable "storage_account_name" { type = string }
variable "identity_id" { type = string }
variable "identity_client_id" { type = string }
variable "identity_principal_id" { type = string }
variable "app_insights_id" { type = string }
variable "app_insights_connection_string" {
  type      = string
  sensitive = true
}
variable "log_analytics_workspace_id" { type = string }
variable "service_bus_namespace_fqdn" { type = string }
variable "service_bus_topic_name" { type = string }
variable "service_bus_subscription_name" { type = string }
variable "service_bus_subscription_id" { type = string }
variable "sharepoint_base_url" { type = string }
variable "sitecore_base_url" { type = string }
variable "tags" { type = map(string) }
