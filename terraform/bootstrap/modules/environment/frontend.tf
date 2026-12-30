# Deploy role of the frontend: static files in a private S3 bucket, served by CloudFront with a
# certificate of its own. It can manage only these, and nothing of the backend.
locals {
  frontend_prefix = "${local.prefix}-app"

  # Bucket names are global across AWS, so the frontend stack must let Terraform generate the
  # rest of the name, with bucket_prefix.
  frontend_bucket_arn = "arn:aws:s3:::${local.frontend_prefix}-*"

  # In the same bucket as the state of the backend. Each deploy role can read only its own.
  frontend_state_arn = "${aws_s3_bucket.tf_state.arn}/frontend/terraform.tfstate"
}

resource "aws_iam_role" "frontend_deploy" {
  name = "${local.frontend_prefix}-deploy"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [{
      Effect = "Allow"
      Principal = {
        AWS = var.frontend_ci_role_arn
      }
      Action = [
        "sts:AssumeRole",
        "sts:TagSession",
      ]
    }]
  })
}

resource "aws_iam_role_policy" "frontend_deploy" {
  name = "${local.frontend_prefix}-deploy-policy"
  role = aws_iam_role.frontend_deploy.id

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
        Resource = local.frontend_state_arn
      },
      {
        Sid    = "LockState"
        Effect = "Allow"
        Action = [
          "s3:GetObject",
          "s3:PutObject",
          "s3:DeleteObject",
        ]
        Resource = "${local.frontend_state_arn}.tflock"
      },
      {
        # Terraform reads every setting of a bucket, also those that the stack does not use.
        Sid    = "Bucket"
        Effect = "Allow"
        Action = [
          "s3:CreateBucket",
          "s3:DeleteBucket",
          "s3:DeleteBucketPolicy",
          "s3:GetAccelerateConfiguration",
          "s3:GetBucket*",
          "s3:GetEncryptionConfiguration",
          "s3:GetLifecycleConfiguration",
          "s3:GetReplicationConfiguration",
          "s3:ListBucket",
          "s3:ListTagsForResource",
          "s3:PutBucketOwnershipControls",
          "s3:PutBucketPolicy",
          "s3:PutBucketPublicAccessBlock",
          "s3:PutBucketTagging",
          "s3:PutBucketVersioning",
          "s3:PutEncryptionConfiguration",
          "s3:PutLifecycleConfiguration",
          "s3:TagResource",
          "s3:UntagResource",
        ]
        Resource = local.frontend_bucket_arn
      },
      {
        Sid    = "Files"
        Effect = "Allow"
        Action = [
          "s3:DeleteObject",
          "s3:GetObject",
          "s3:PutObject",
        ]
        Resource = "${local.frontend_bucket_arn}/*"
      },
      {
        # Creating these has no resource to restrict to.
        Sid    = "CreateCloudFront"
        Effect = "Allow"
        Action = [
          "cloudfront:CreateDistribution",
          "cloudfront:CreateOriginAccessControl",
          "cloudfront:CreateResponseHeadersPolicy",
        ]
        Resource = "*"
      },
      {
        # CloudFront generates its IDs, so a single distribution cannot be named here.
        Sid    = "CloudFront"
        Effect = "Allow"
        Action = [
          "cloudfront:CreateInvalidation",
          "cloudfront:DeleteDistribution",
          "cloudfront:DeleteOriginAccessControl",
          "cloudfront:DeleteResponseHeadersPolicy",
          "cloudfront:GetDistribution",
          "cloudfront:GetDistributionConfig",
          "cloudfront:GetInvalidation",
          "cloudfront:GetOriginAccessControl",
          "cloudfront:GetOriginAccessControlConfig",
          "cloudfront:GetResponseHeadersPolicy",
          "cloudfront:GetResponseHeadersPolicyConfig",
          "cloudfront:ListTagsForResource",
          "cloudfront:TagResource",
          "cloudfront:UntagResource",
          "cloudfront:UpdateDistribution",
          "cloudfront:UpdateOriginAccessControl",
          "cloudfront:UpdateResponseHeadersPolicy",
        ]
        Resource = [
          "arn:aws:cloudfront::${local.account_id}:distribution/*",
          "arn:aws:cloudfront::${local.account_id}:origin-access-control/*",
          "arn:aws:cloudfront::${local.account_id}:response-headers-policy/*",
        ]
      },
      {
        # CloudFront accepts only certificates of us-east-1. Requesting one has no resource to
        # restrict to.
        Sid      = "RequestCertificate"
        Effect   = "Allow"
        Action   = "acm:RequestCertificate"
        Resource = "*"
        Condition = {
          StringEquals = {
            "aws:RequestedRegion" = "us-east-1"
          }
        }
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
        Resource = "arn:aws:acm:us-east-1:${local.account_id}:certificate/*"
      },
    ]
  })
}
