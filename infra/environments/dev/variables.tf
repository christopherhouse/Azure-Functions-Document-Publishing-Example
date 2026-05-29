variable "subscription_id" {
  description = "Target Azure subscription."
  type        = string
}

variable "location" {
  description = "Azure region."
  type        = string
  default     = "eastus2"
}

variable "environment" {
  description = "Environment name suffix."
  type        = string
  default     = "dev"
}

variable "resource_group_name" {
  description = "Workload resource group, created by the bootstrap stack."
  type        = string
  default     = "rg-azfunc-pub-dev"
}

variable "log_retention_days" {
  description = "Log Analytics retention period in days."
  type        = number
  default     = 30
}

variable "sitecore_webhook_url" {
  description = "Webhook.site URL the function will POST 'Sitecore' uploads to. Set to a per-developer unique URL."
  type        = string
  default     = ""
}

variable "placeholder_image" {
  description = "Public image used for the initial container app deployment. The mocks workflow replaces it with images from ACR."
  type        = string
  default     = "mcr.microsoft.com/k8se/quickstart:latest"
}

variable "gha_client_id" {
  description = "Application (client) ID of the GitHub Actions federated service principal. Used to grant data-plane access for the integration test workflow."
  type        = string
  default     = "4d66e196-0ed9-4f7d-9d23-c853699b82e8"
}
