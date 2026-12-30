resource "aws_lambda_function" "api" {
  function_name    = local.function_name
  description      = "REST API backend of Booking Calendar"
  role             = aws_iam_role.runtime.arn
  runtime          = "dotnet10"
  architectures    = ["arm64"]
  handler          = "BookingCalendarApi"
  memory_size      = 3008
  timeout          = 30
  filename         = var.lambda_package_path
  source_code_hash = filebase64sha256(var.lambda_package_path)
  publish          = true

  environment {
    variables = {
      ApiSettings__Environment = var.environment == "prod" ? "Production" : "Development"
      APP_COMMIT_SHA           = var.app_commit_sha
      FrontendUrl              = var.frontend_url
      JWT__Issuer              = var.jwt_issuer
      SSM_PARAMETER_PATH       = "/${local.prefix}/"
      TZ                       = "Europe/Rome"
    }
  }

  # Without the log group in place Lambda would create it itself, with no retention.
  depends_on = [
    aws_cloudwatch_log_group.api,
    aws_iam_role_policy.runtime,
  ]
}

resource "aws_lambda_alias" "live" {
  name             = "live"
  description      = "Version that serves the API"
  function_name    = aws_lambda_function.api.function_name
  function_version = aws_lambda_function.api.version
}

resource "aws_lambda_permission" "api_gateway" {
  statement_id  = "AllowApiGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.api.function_name
  qualifier     = aws_lambda_alias.live.name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.api.execution_arn}/${var.environment}/*/*"
}

resource "aws_cloudwatch_log_group" "api" {
  name              = "/aws/lambda/${local.function_name}"
  retention_in_days = 365
}

resource "aws_iam_role" "runtime" {
  name = "${local.function_name}-runtime"

  # Created by terraform/bootstrap. The deploy role may write this role only with the boundary.
  permissions_boundary = "arn:aws:iam::${local.account_id}:policy/${local.prefix}-runtime-boundary"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Service = "lambda.amazonaws.com"
      }
      Action = "sts:AssumeRole"
    }]
  })
}

resource "aws_iam_role_policy" "runtime" {
  name = "${local.function_name}-runtime-policy"
  role = aws_iam_role.runtime.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid    = "WriteOwnLogs"
        Effect = "Allow"
        Action = [
          "logs:CreateLogStream",
          "logs:PutLogEvents",
        ]
        Resource = "${aws_cloudwatch_log_group.api.arn}:*"
      },
      {
        Sid    = "ReadConfiguration"
        Effect = "Allow"
        Action = [
          "ssm:GetParameter",
          "ssm:GetParameters",
          "ssm:GetParametersByPath",
        ]
        Resource = [
          "arn:aws:ssm:${var.aws_region}:${local.account_id}:parameter/${local.prefix}",
          "arn:aws:ssm:${var.aws_region}:${local.account_id}:parameter/${local.prefix}/*",
        ]
      },
      {
        # The secrets are encrypted with the aws/ssm key, whose ID is not known here.
        Sid      = "DecryptConfiguration"
        Effect   = "Allow"
        Action   = "kms:Decrypt"
        Resource = "arn:aws:kms:${var.aws_region}:${local.account_id}:key/*"
        Condition = {
          StringEquals = {
            "kms:ViaService" = "ssm.${var.aws_region}.amazonaws.com"
          }
        }
      },
    ]
  })
}
