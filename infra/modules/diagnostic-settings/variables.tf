variable "name" {
  description = "Name for the diagnostic setting."
  type        = string
}

variable "target_resource_id" {
  description = "Resource the diagnostic setting attaches to."
  type        = string
}

variable "log_analytics_workspace_id" {
  description = "Destination Log Analytics workspace resource ID."
  type        = string
}
