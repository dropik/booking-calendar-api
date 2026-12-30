variable "global_profile" {
  description = "AWS CLI profile for the global account"
  type        = string
}

variable "dev_profile" {
  description = "AWS CLI profile for the dev account"
  type        = string
}

variable "prod_profile" {
  description = "AWS CLI profile for the prod account"
  type        = string
}

variable "aws_region" {
  description = "AWS region for all resources"
  type        = string
  default     = "eu-central-1"
}

variable "github_repository" {
  description = "GitHub repository in owner/repo format, trusted by the CI roles"
  type        = string
  default     = "dropik/booking-calendar-api"
}

variable "frontend_github_repository" {
  description = "GitHub repository of the frontend in owner/repo format, trusted by its CI roles"
  type        = string
  default     = "dropik/booking-calendar-app"
}
