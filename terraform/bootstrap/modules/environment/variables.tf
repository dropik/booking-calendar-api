variable "environment" {
  description = "Environment name (dev or prod)"
  type        = string
}

variable "ci_role_arn" {
  description = "ARN of the CI role in the global account that may assume the deploy role"
  type        = string
}

variable "frontend_ci_role_arn" {
  description = "ARN of the CI role in the global account that may assume the deploy role of the frontend"
  type        = string
}
