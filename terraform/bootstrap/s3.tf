# Bucket names are global across AWS, so every bucket gets a generated suffix. The real names
# are outputs, and the pipeline receives them as GitHub variables.

# --- Bootstrap state ---

resource "aws_s3_bucket" "bootstrap_state" {
  provider      = aws.global
  bucket_prefix = "${local.prefix}-bootstrap-tf-state-"

  lifecycle {
    prevent_destroy = true
  }
}

resource "aws_s3_bucket_versioning" "bootstrap_state" {
  provider = aws.global
  bucket   = aws_s3_bucket.bootstrap_state.id

  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_s3_bucket_public_access_block" "bootstrap_state" {
  provider = aws.global
  bucket   = aws_s3_bucket.bootstrap_state.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# SSE-S3 is enough: the state holds no secret values, so a customer-managed KMS key adds cost only.
#trivy:ignore:AVD-AWS-0132
resource "aws_s3_bucket_server_side_encryption_configuration" "bootstrap_state" {
  provider = aws.global
  bucket   = aws_s3_bucket.bootstrap_state.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

# --- CI artifacts ---

locals {
  # Layout of the artifact bucket. S3 lifecycle rules can only include prefixes, not exclude
  # them, so everything that expires needs a prefix of its own, next to releases/.
  commits_prefix  = "commits/"
  plans_prefix    = "plans/"
  releases_prefix = "releases/"
}

resource "aws_s3_bucket" "ci_artifacts" {
  provider      = aws.global
  bucket_prefix = "${local.prefix}-ci-artifacts-"

  # releases/ is kept permanently.
  lifecycle {
    prevent_destroy = true
  }
}

resource "aws_s3_bucket_public_access_block" "ci_artifacts" {
  provider = aws.global
  bucket   = aws_s3_bucket.ci_artifacts.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

# SSE-S3 is enough: build artifacts of a public repository and plans without secret values.
#trivy:ignore:AVD-AWS-0132
resource "aws_s3_bucket_server_side_encryption_configuration" "ci_artifacts" {
  provider = aws.global
  bucket   = aws_s3_bucket.ci_artifacts.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

# Nothing here matches releases/, which is what keeps it permanently.
resource "aws_s3_bucket_lifecycle_configuration" "ci_artifacts" {
  provider = aws.global
  bucket   = aws_s3_bucket.ci_artifacts.id

  dynamic "rule" {
    for_each = {
      expire-commits          = local.commits_prefix
      expire-plans            = local.plans_prefix
      expire-frontend-commits = "${local.frontend_artifacts_prefix}${local.commits_prefix}"
      expire-frontend-plans   = "${local.frontend_artifacts_prefix}${local.plans_prefix}"
    }

    content {
      id     = rule.key
      status = "Enabled"

      filter {
        prefix = rule.value
      }

      expiration {
        days = 90
      }
    }
  }
}
