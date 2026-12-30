# CI roles of the frontend, which has its own repository and Terraform project. They mirror those
# of the backend in iam.tf. Its artifacts are in the same bucket, under a prefix that the backend
# roles can not reach.

locals {
  frontend_prefix           = "${local.prefix}-app"
  frontend_artifacts_prefix = "frontend/"

  # Exact subjects, without pull_request, for the same reason as in iam.tf.
  frontend_ci_subjects = {
    ci = [
      "repo:${var.frontend_github_repository}:ref:refs/heads/master",
      "repo:${var.frontend_github_repository}:environment:dev",
    ]
    ci-prod = [
      "repo:${var.frontend_github_repository}:environment:prod",
    ]
  }

  # Releases and prod plans are written only by the prod role.
  frontend_ci_permissions = {
    ci = {
      deploy_role_arn = module.dev.frontend_deploy_role_arn
      read            = [local.commits_prefix, local.releases_prefix]
      write           = [local.commits_prefix]
    }
    ci-prod = {
      deploy_role_arn = module.prod.frontend_deploy_role_arn
      read            = [local.commits_prefix, local.plans_prefix, local.releases_prefix]
      write           = [local.plans_prefix, local.releases_prefix]
    }
  }
}

resource "aws_iam_role" "frontend_ci" {
  provider = aws.global
  for_each = local.frontend_ci_subjects

  name = "${local.frontend_prefix}-${each.key}"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        Federated = aws_iam_openid_connect_provider.github.arn
      }
      Action = "sts:AssumeRoleWithWebIdentity"
      Condition = {
        StringEquals = {
          "token.actions.githubusercontent.com:aud" = "sts.amazonaws.com"
          "token.actions.githubusercontent.com:sub" = each.value
        }
      }
    }]
  })
}

resource "aws_iam_role_policy" "frontend_ci" {
  provider = aws.global
  for_each = local.frontend_ci_permissions

  name = "${local.frontend_prefix}-${each.key}-policy"
  role = aws_iam_role.frontend_ci[each.key].id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "ListArtifacts"
        Effect   = "Allow"
        Action   = "s3:ListBucket"
        Resource = aws_s3_bucket.ci_artifacts.arn
      },
      {
        Sid      = "ReadArtifacts"
        Effect   = "Allow"
        Action   = "s3:GetObject"
        Resource = [for prefix in each.value.read : "${aws_s3_bucket.ci_artifacts.arn}/${local.frontend_artifacts_prefix}${prefix}*"]
      },
      {
        Sid      = "WriteArtifacts"
        Effect   = "Allow"
        Action   = "s3:PutObject"
        Resource = [for prefix in each.value.write : "${aws_s3_bucket.ci_artifacts.arn}/${local.frontend_artifacts_prefix}${prefix}*"]
      },
      {
        Sid    = "AssumeDeployRole"
        Effect = "Allow"
        Action = [
          "sts:AssumeRole",
          "sts:TagSession",
        ]
        Resource = each.value.deploy_role_arn
      },
    ]
  })
}
