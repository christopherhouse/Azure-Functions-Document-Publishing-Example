terraform {
  backend "azurerm" {
    resource_group_name  = "RG-TF"
    storage_account_name = "cmhtfstatesa"
    container_name       = "tfstate"
    key                  = "azpubfunc-dev.tfstate"
    use_azuread_auth     = true
  }
}
