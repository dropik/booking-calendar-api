terraform {
  required_version = ">= 1.11"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
  }

  # The bucket (created by this same project) and the CLI profile are passed to
  # `terraform init` with -backend-config. See terraform/README.md for the first apply.
  backend "s3" {
    key          = "bootstrap/terraform.tfstate"
    region       = "eu-central-1"
    use_lockfile = true
    encrypt      = true
  }
}

provider "aws" {
  alias   = "global"
  region  = var.aws_region
  profile = var.global_profile

  default_tags {
    tags = merge(local.tags, { Environment = "global" })
  }
}

provider "aws" {
  alias   = "dev"
  region  = var.aws_region
  profile = var.dev_profile

  default_tags {
    tags = merge(local.tags, { Environment = "dev" })
  }
}

provider "aws" {
  alias   = "prod"
  region  = var.aws_region
  profile = var.prod_profile

  default_tags {
    tags = merge(local.tags, { Environment = "prod" })
  }
}

locals {
  prefix = "booking-calendar"

  tags = {
    Project   = local.prefix
    ManagedBy = "terraform"
  }
}

# --- Per-environment resources ---

module "dev" {
  source = "./modules/environment"

  providers = {
    aws = aws.dev
  }

  environment          = "dev"
  ci_role_arn          = aws_iam_role.ci.arn
  frontend_ci_role_arn = aws_iam_role.frontend_ci["ci"].arn
}

module "prod" {
  source = "./modules/environment"

  providers = {
    aws = aws.prod
  }

  environment          = "prod"
  ci_role_arn          = aws_iam_role.ci_prod.arn
  frontend_ci_role_arn = aws_iam_role.frontend_ci["ci-prod"].arn
}
