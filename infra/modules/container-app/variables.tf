variable "resource_group_name" { type = string }
variable "name" { type = string }
variable "container_app_environment_id" { type = string }
variable "identity_id" { type = string }
variable "identity_principal_id" { type = string }
variable "container_registry_id" { type = string }
variable "container_registry_login_server" { type = string }
variable "image" { type = string }
variable "app_insights_connection_string" {
  type      = string
  sensitive = true
}
variable "target_port" {
  type    = number
  default = 8080
}
variable "external_ingress" {
  type    = bool
  default = true
}
variable "min_replicas" {
  type    = number
  default = 0
}
variable "max_replicas" {
  type    = number
  default = 2
}
variable "additional_env_vars" {
  type    = map(string)
  default = {}
}
variable "tags" { type = map(string) }
