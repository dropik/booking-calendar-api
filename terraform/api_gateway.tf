resource "aws_api_gateway_rest_api" "api" {
  name               = local.function_name
  description        = "REST API of Booking Calendar"
  binary_media_types = ["*/*"]

  endpoint_configuration {
    types = ["REGIONAL"]
  }
}

resource "aws_api_gateway_resource" "proxy" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  parent_id   = aws_api_gateway_rest_api.api.root_resource_id
  path_part   = "{proxy+}"
}

# The application authenticates requests itself (JWT), and answers CORS preflights too.
resource "aws_api_gateway_method" "proxy" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  resource_id   = aws_api_gateway_resource.proxy.id
  http_method   = "ANY"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "proxy" {
  rest_api_id             = aws_api_gateway_rest_api.api.id
  resource_id             = aws_api_gateway_resource.proxy.id
  http_method             = aws_api_gateway_method.proxy.http_method
  type                    = "AWS_PROXY"
  integration_http_method = "POST"
  uri                     = aws_lambda_alias.live.invoke_arn
  timeout_milliseconds    = 29000
}

resource "aws_api_gateway_deployment" "api" {
  rest_api_id = aws_api_gateway_rest_api.api.id

  # A deployment is a snapshot of the API. Everything that defines the API must be listed here,
  # or a change to it would not reach the stage. New Lambda versions need no new deployment,
  # because the integration points to the alias.
  triggers = {
    redeployment = sha256(jsonencode({
      binary_media_types = aws_api_gateway_rest_api.api.binary_media_types
      resource           = [aws_api_gateway_resource.proxy.id, aws_api_gateway_resource.proxy.path_part]
      method = [
        aws_api_gateway_method.proxy.http_method,
        aws_api_gateway_method.proxy.authorization,
      ]
      integration = [
        aws_api_gateway_integration.proxy.type,
        aws_api_gateway_integration.proxy.integration_http_method,
        aws_api_gateway_integration.proxy.uri,
        aws_api_gateway_integration.proxy.timeout_milliseconds,
      ]
    }))
  }

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_stage" "api" {
  rest_api_id   = aws_api_gateway_rest_api.api.id
  deployment_id = aws_api_gateway_deployment.api.id
  stage_name    = var.environment
}

resource "aws_api_gateway_method_settings" "throttling" {
  rest_api_id = aws_api_gateway_rest_api.api.id
  stage_name  = aws_api_gateway_stage.api.stage_name
  method_path = "*/*"

  settings {
    throttling_rate_limit  = var.throttling_rate_limit
    throttling_burst_limit = var.throttling_burst_limit
  }
}
