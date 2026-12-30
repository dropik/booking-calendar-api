variable "environment" {
  description = "Deployment environment (dev or prod)"
  type        = string

  validation {
    condition     = contains(["dev", "prod"], var.environment)
    error_message = "Environment must be 'dev' or 'prod'."
  }
}

variable "aws_region" {
  description = "AWS region for all resources"
  type        = string
  default     = "eu-central-1"
}

variable "lambda_package_path" {
  description = "Path to the Lambda zip package. The file must be there at the same path for plan and apply."
  type        = string
}

variable "app_commit_sha" {
  description = "Full SHA of the commit the package was built from"
  type        = string

  validation {
    condition     = can(regex("^[0-9a-f]{40}$", var.app_commit_sha))
    error_message = "The commit SHA must have 40 lowercase hexadecimal characters."
  }
}

variable "frontend_url" {
  description = "Origin of the frontend, allowed by CORS (scheme and host, no trailing slash)"
  type        = string

  validation {
    condition     = can(regex("^https?://[^/]+$", var.frontend_url))
    error_message = "The frontend URL must be an origin such as https://example.com, without a path or trailing slash."
  }
}

variable "jwt_issuer" {
  description = "Issuer of the JWTs that the API creates and accepts"
  type        = string

  validation {
    condition     = var.jwt_issuer != ""
    error_message = "The JWT issuer must not be empty."
  }
}

variable "throttling_rate_limit" {
  description = "Steady number of requests per second the API accepts, for all clients together"
  type        = number
  default     = 20
}

variable "throttling_burst_limit" {
  description = "Number of requests the API accepts in a short burst above the steady rate"
  type        = number
  default     = 40
}

variable "api_domain_name" {
  description = "Custom domain name of the API, such as api.example.com. Creates its certificate. Null for no custom domain."
  type        = string
  default     = null
}

variable "attach_api_domain" {
  description = "Whether to serve the API on api_domain_name. Set it to true only after the certificate is issued."
  type        = bool
  default     = false

  validation {
    condition     = !var.attach_api_domain || var.api_domain_name != null
    error_message = "Setting attach_api_domain requires api_domain_name."
  }
}
