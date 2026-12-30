terraform {
  required_version = ">= 1.11"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
  }

  # The bucket is passed to `terraform init` with -backend-config="bucket=...". The deploy role
  # (terraform/bootstrap) can access only this key, so change both together.
  backend "s3" {
    key          = "terraform.tfstate"
    region       = "eu-central-1"
    use_lockfile = true
    encrypt      = true
  }
}

provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project     = local.prefix
      Environment = var.environment
      ManagedBy   = "terraform"
    }
  }
}

data "aws_caller_identity" "current" {}

locals {
  prefix = "booking-calendar"

  # The deploy role (terraform/bootstrap) can manage only the function, log group and runtime
  # role with the names used here, so change both together.
  function_name = "${local.prefix}-api"

  account_id = data.aws_caller_identity.current.account_id
}
