output "id" {
  value = azurerm_function_app_flex_consumption.fn.id
}

output "name" {
  value = azurerm_function_app_flex_consumption.fn.name
}

output "default_hostname" {
  value = azurerm_function_app_flex_consumption.fn.default_hostname
}

output "storage_account_name" {
  value = azurerm_storage_account.fn.name
}
