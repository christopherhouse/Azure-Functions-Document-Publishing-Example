terraform {
  required_version = ">= 1.6.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.0"
    }
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.0"
    }
  }
}

provider "azurerm" {
  subscription_id = var.target_subscription_id
  features {}
}

provider "azurerm" {
  alias           = "state"
  subscription_id = var.tf_state_subscription_id
  features {}
}

provider "azuread" {
  tenant_id = var.tenant_id
}
