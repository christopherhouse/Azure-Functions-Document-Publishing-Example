variable "tenant_id" {
  description = "Microsoft Entra tenant ID."
  type        = string
}

variable "target_subscription_id" {
  description = "Subscription where workload resources will be deployed."
  type        = string
}

variable "tf_state_subscription_id" {
  description = "Subscription that hosts the shared Terraform state storage account."
  type        = string
}

variable "tf_state_resource_group" {
  description = "Resource group of the shared Terraform state storage account."
  type        = string
  default     = "RG-TF"
}

variable "tf_state_storage_account" {
  description = "Name of the shared Terraform state storage account."
  type        = string
  default     = "cmhtfstatesa"
}

variable "github_repository" {
  description = "GitHub owner/repo slug to bind federated credentials to."
  type        = string
}

variable "location" {
  description = "Azure region for the workload resource group."
  type        = string
  default     = "eastus2"
}

variable "workload_resource_group_name" {
  description = "Name of the workload resource group that the GHA SP will own."
  type        = string
  default     = "rg-azfunc-pub-dev"
}

variable "app_registration_display_name" {
  description = "Display name for the Entra app registration used by GitHub Actions."
  type        = string
  default     = "gha-azfunc-pub"
}
