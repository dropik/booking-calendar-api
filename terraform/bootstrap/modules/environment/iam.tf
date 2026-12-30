# Names used by the root stack (terraform/). The deploy role can manage only these.
locals {
  function_arn     = "arn:aws:lambda:${local.region}:${local.account_id}:function:${local.prefix}-api"
  log_group_arn    = "arn:aws:logs:${local.region}:${local.account_id}:log-group:/aws/lambda/${local.prefix}-api"
  runtime_role_arn = "arn:aws:iam::${local.account_id}:role/${local.prefix}-api-runtime"
  parameters_arn   = "arn:aws:ssm:${local.region}:${local.account_id}:parameter/${local.prefix}"
}

# Upper limit for the Lambda runtime role. The root stack creates that role, so without this
# limit the deploy role could give it, and through it itself, any permission in the account.
resource "aws_iam_policy" "runtime_boundary" {
  name        = "${local.prefix}-runtime-boundary"
  description = "Upper limit for the permissions of the Lambda runtime role"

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
        Resource = "${local.log_group_arn}:*"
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
          local.parameters_arn,
          "${local.parameters_arn}/*",
        ]
      },
      {
        # The secrets are encrypted with the aws/ssm key, whose ID is not known here.
        Sid      = "DecryptConfiguration"
        Effect   = "Allow"
        Action   = "kms:Decrypt"
        Resource = "arn:aws:kms:${local.region}:${local.account_id}:key/*"
        Condition = {
          StringEquals = {
            "kms:ViaService" = "ssm.${local.region}.amazonaws.com"
          }
        }
      },
    ]
  })
}

resource "aws_iam_role" "deploy" {
  name = "${local.prefix}-deploy"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        AWS = var.ci_role_arn
      }
      Action = [
        "sts:AssumeRole",
        "sts:TagSession",
      ]
    }]
  })
}

resource "aws_iam_role_policy" "deploy" {
  name = "${local.prefix}-deploy-policy"
  role = aws_iam_role.deploy.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "ListState"
        Effect   = "Allow"
        Action   = "s3:ListBucket"
        Resource = aws_s3_bucket.tf_state.arn
      },
      {
        Sid    = "ReadWriteState"
        Effect = "Allow"
        Action = [
          "s3:GetObject",
          "s3:PutObject",
        ]
        Resource = "${aws_s3_bucket.tf_state.arn}/terraform.tfstate"
      },
      {
        Sid    = "LockState"
        Effect = "Allow"
        Action = [
          "s3:GetObject",
          "s3:PutObject",
          "s3:DeleteObject",
        ]
        Resource = "${aws_s3_bucket.tf_state.arn}/terraform.tfstate.tflock"
      },
      {
        # The connection string is also read by the pipeline, which runs the database migrations.
        # The aws/ssm key lets every principal of the account decrypt through SSM, so no
        # KMS permission is needed.
        Sid    = "ReadParameters"
        Effect = "Allow"
        Action = [
          "ssm:GetParameter",
          "ssm:ListTagsForResource",
        ]
        Resource = "${local.parameters_arn}/*"
      },
      {
        # Only new parameters: the values set by hand can not be overwritten, nor deleted.
        Sid      = "CreateParameters"
        Effect   = "Allow"
        Action   = "ssm:PutParameter"
        Resource = "${local.parameters_arn}/*"
        Condition = {
          StringEquals = {
            "ssm:Overwrite" = "false"
          }
        }
      },
      {
        Sid      = "TagParameters"
        Effect   = "Allow"
        Action   = "ssm:AddTagsToResource"
        Resource = "${local.parameters_arn}/*"
      },
      {
        # A list call: it cannot be restricted to some parameters. It does not return values.
        Sid      = "DescribeParameters"
        Effect   = "Allow"
        Action   = "ssm:DescribeParameters"
        Resource = "*"
      },
      {
        Sid    = "Lambda"
        Effect = "Allow"
        Action = [
          "lambda:AddPermission",
          "lambda:CreateAlias",
          "lambda:CreateFunction",
          "lambda:DeleteAlias",
          "lambda:DeleteFunction",
          "lambda:GetAlias",
          "lambda:GetFunction",
          "lambda:GetFunctionCodeSigningConfig",
          "lambda:GetFunctionConfiguration",
          "lambda:GetPolicy",
          "lambda:ListTags",
          "lambda:ListVersionsByFunction",
          "lambda:PublishVersion",
          "lambda:RemovePermission",
          "lambda:TagResource",
          "lambda:UntagResource",
          "lambda:UpdateAlias",
          "lambda:UpdateFunctionCode",
          "lambda:UpdateFunctionConfiguration",
        ]
        Resource = [
          local.function_arn,
          "${local.function_arn}:*",
        ]
      },
      {
        # API Gateway generates its IDs, so a single API cannot be named here.
        Sid    = "ApiGateway"
        Effect = "Allow"
        Action = [
          "apigateway:DELETE",
          "apigateway:GET",
          "apigateway:PATCH",
          "apigateway:POST",
          "apigateway:PUT",
        ]
        Resource = [
          "arn:aws:apigateway:${local.region}::/restapis",
          "arn:aws:apigateway:${local.region}::/restapis/*",
          "arn:aws:apigateway:${local.region}::/domainnames",
          "arn:aws:apigateway:${local.region}::/domainnames/*",
          "arn:aws:apigateway:${local.region}::/tags/*",
        ]
      },
      {
        # API Gateway creates this role itself, once per account.
        Sid      = "ApiGatewayServiceLinkedRole"
        Effect   = "Allow"
        Action   = "iam:CreateServiceLinkedRole"
        Resource = "arn:aws:iam::${local.account_id}:role/aws-service-role/ops.apigateway.amazonaws.com/*"
        Condition = {
          StringEquals = {
            "iam:AWSServiceName" = "ops.apigateway.amazonaws.com"
          }
        }
      },
      {
        # Requesting a certificate has no resource to restrict to.
        Sid      = "RequestCertificate"
        Effect   = "Allow"
        Action   = "acm:RequestCertificate"
        Resource = "*"
      },
      {
        Sid    = "Certificates"
        Effect = "Allow"
        Action = [
          "acm:AddTagsToCertificate",
          "acm:DeleteCertificate",
          "acm:DescribeCertificate",
          "acm:ListTagsForCertificate",
          "acm:RemoveTagsFromCertificate",
        ]
        Resource = "arn:aws:acm:${local.region}:${local.account_id}:certificate/*"
      },
      {
        Sid    = "LogGroup"
        Effect = "Allow"
        Action = [
          "logs:CreateLogGroup",
          "logs:DeleteLogGroup",
          "logs:DeleteRetentionPolicy",
          "logs:ListTagsForResource",
          "logs:PutRetentionPolicy",
          "logs:TagResource",
          "logs:UntagResource",
        ]
        Resource = [
          local.log_group_arn,
          "${local.log_group_arn}:*",
        ]
      },
      {
        # A list call: it cannot be restricted to one log group.
        Sid      = "DescribeLogGroups"
        Effect   = "Allow"
        Action   = "logs:DescribeLogGroups"
        Resource = "arn:aws:logs:${local.region}:${local.account_id}:log-group:*"
      },
      {
        Sid    = "WriteRuntimeRole"
        Effect = "Allow"
        Action = [
          "iam:CreateRole",
          "iam:DeleteRolePolicy",
          "iam:PutRolePolicy",
        ]
        Resource = local.runtime_role_arn
        Condition = {
          StringEquals = {
            "iam:PermissionsBoundary" = aws_iam_policy.runtime_boundary.arn
          }
        }
      },
      {
        Sid    = "ManageRuntimeRole"
        Effect = "Allow"
        Action = [
          "iam:DeleteRole",
          "iam:GetRole",
          "iam:GetRolePolicy",
          "iam:ListAttachedRolePolicies",
          "iam:ListInstanceProfilesForRole",
          "iam:ListRolePolicies",
          "iam:TagRole",
          "iam:UntagRole",
          "iam:UpdateAssumeRolePolicy",
          "iam:UpdateRole",
        ]
        Resource = local.runtime_role_arn
      },
      {
        Sid      = "PassRuntimeRole"
        Effect   = "Allow"
        Action   = "iam:PassRole"
        Resource = local.runtime_role_arn
        Condition = {
          StringEquals = {
            "iam:PassedToService" = "lambda.amazonaws.com"
          }
        }
      },
    ]
  })
}
