locals {
  base         = "${var.project}-${var.environment}"
  base_compact = replace(local.base, "-", "")

  names = {
    resource_group           = "rg-${local.base}"
    log_analytics            = "log-${local.base}"
    app_insights             = "appi-${local.base}"
    service_bus_namespace    = "sbns-${local.base}"
    service_bus_topic        = "sbt-sharepoint-events"
    service_bus_subscription = "sbts-publisher"
    container_registry       = "cr${local.base_compact}${var.unique_suffix}"
    container_apps_env       = "cae-${local.base}"
    container_app_sharepoint = "ca-${local.base}-sp"
    container_app_sitecore   = "ca-${local.base}-sc"
    function_app             = "func-${local.base}"
    function_storage         = "stfn${local.base_compact}${var.unique_suffix}"
    function_plan            = "plan-${local.base}"
    function_identity        = "id-${local.base}-func"
    sharepoint_identity      = "id-${local.base}-sp"
    sitecore_identity        = "id-${local.base}-sc"
  }
}
