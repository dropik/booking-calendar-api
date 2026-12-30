output "api_url" {
  description = "Base URL of the API: the custom domain once it is attached, the API Gateway URL before that"
  value       = var.attach_api_domain ? "https://${var.api_domain_name}" : aws_api_gateway_stage.api.invoke_url
}

output "api_gateway_url" {
  description = "API Gateway URL of the API. Works whatever the state of the custom domain and its DNS."
  value       = aws_api_gateway_stage.api.invoke_url
}

output "lambda_function_name" {
  description = "Name of the Lambda function"
  value       = aws_lambda_function.api.function_name
}

output "lambda_alias_name" {
  description = "Name of the alias that serves the API"
  value       = aws_lambda_alias.live.name
}

output "lambda_version" {
  description = "Function version the alias points to"
  value       = aws_lambda_alias.live.function_version
}

output "log_group_name" {
  description = "Name of the log group of the Lambda function"
  value       = aws_cloudwatch_log_group.api.name
}

output "api_certificate_validation_record" {
  description = "DNS record that validates the certificate (null without api_domain_name). Keep it in DNS: renewals need it too."
  value = var.api_domain_name == null ? null : one([
    for option in aws_acm_certificate.api[0].domain_validation_options : {
      name  = option.resource_record_name
      type  = option.resource_record_type
      value = option.resource_record_value
    }
  ])
}

output "api_domain_record" {
  description = "DNS record that points the custom domain to the API (null until attach_api_domain is set)"
  value = var.attach_api_domain ? {
    name  = var.api_domain_name
    type  = "CNAME"
    value = aws_api_gateway_domain_name.api[0].regional_domain_name
  } : null
}

output "db_connection_string_parameter" {
  description = "Name of the SSM parameter with the database connection string"
  value       = aws_ssm_parameter.db_connection_string.name
}
