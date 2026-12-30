resource "aws_iam_openid_connect_provider" "github" {
  provider = aws.global

  url            = "https://token.actions.githubusercontent.com"
  client_id_list = ["sts.amazonaws.com"]
}

locals {
  # Exact subjects, compared with StringEquals. There is no pull_request subject on purpose:
  # code that is not merged must never get AWS credentials.
  ci_subjects = {
    ci = [
      "repo:${var.github_repository}:ref:refs/heads/master",
      "repo:${var.github_repository}:environment:dev",
    ]
    ci_prod = [
      "repo:${var.github_repository}:environment:prod",
    ]
  }

  ci_assume_role_policies = {
    for role, subjects in local.ci_subjects : role => jsonencode({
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
            "token.actions.githubusercontent.com:sub" = subjects
          }
        }
      }]
    })
  }
}

# --- Build on master and dev deploys ---

resource "aws_iam_role" "ci" {
  provider = aws.global
  name     = "${local.prefix}-ci"

  assume_role_policy = local.ci_assume_role_policies.ci
}

resource "aws_iam_role_policy" "ci" {
  provider = aws.global
  name     = "${local.prefix}-ci-policy"
  role     = aws_iam_role.ci.id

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
        Sid    = "ReadArtifacts"
        Effect = "Allow"
        Action = "s3:GetObject"
        Resource = [
          "${aws_s3_bucket.ci_artifacts.arn}/${local.commits_prefix}*",
          "${aws_s3_bucket.ci_artifacts.arn}/${local.releases_prefix}*",
        ]
      },
      {
        # Releases and prod plans are written only by the prod role.
        Sid      = "WriteCommitArtifacts"
        Effect   = "Allow"
        Action   = "s3:PutObject"
        Resource = "${aws_s3_bucket.ci_artifacts.arn}/${local.commits_prefix}*"
      },
      {
        Sid    = "AssumeDevDeployRole"
        Effect = "Allow"
        Action = [
          "sts:AssumeRole",
          "sts:TagSession",
        ]
        Resource = module.dev.deploy_role_arn
      },
    ]
  })
}

# --- Prod deploys ---

# Assumable only from the `prod` GitHub environment, so a push to master or a dev deploy can
# never reach the prod deploy role.
resource "aws_iam_role" "ci_prod" {
  provider = aws.global
  name     = "${local.prefix}-ci-prod"

  assume_role_policy = local.ci_assume_role_policies.ci_prod
}

resource "aws_iam_role_policy" "ci_prod" {
  provider = aws.global
  name     = "${local.prefix}-ci-prod-policy"
  role     = aws_iam_role.ci_prod.id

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
        Sid    = "ReadArtifacts"
        Effect = "Allow"
        Action = "s3:GetObject"
        Resource = [
          "${aws_s3_bucket.ci_artifacts.arn}/${local.commits_prefix}*",
          "${aws_s3_bucket.ci_artifacts.arn}/${local.plans_prefix}*",
          "${aws_s3_bucket.ci_artifacts.arn}/${local.releases_prefix}*",
        ]
      },
      {
        Sid    = "WriteReleasesAndPlans"
        Effect = "Allow"
        Action = "s3:PutObject"
        Resource = [
          "${aws_s3_bucket.ci_artifacts.arn}/${local.plans_prefix}*",
          "${aws_s3_bucket.ci_artifacts.arn}/${local.releases_prefix}*",
        ]
      },
      {
        Sid    = "AssumeProdDeployRole"
        Effect = "Allow"
        Action = [
          "sts:AssumeRole",
          "sts:TagSession",
        ]
        Resource = module.prod.deploy_role_arn
      },
    ]
  })
}
