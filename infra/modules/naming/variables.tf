variable "project" {
  description = "Project short name (used inside resource names)."
  type        = string
  default     = "azfunc-pub"
}

variable "environment" {
  description = "Environment suffix (e.g. dev)."
  type        = string
}

variable "unique_suffix" {
  description = "Short random suffix appended to globally-unique resource names (storage, ACR)."
  type        = string
  validation {
    condition     = length(var.unique_suffix) >= 4 && length(var.unique_suffix) <= 8
    error_message = "unique_suffix must be 4-8 characters."
  }
}
