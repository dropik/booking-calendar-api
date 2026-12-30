output "deploy_role_arn" {
  description = "ARN of the deploy role in this account"
  value       = aws_iam_role.deploy.arn
}

output "tf_state_bucket" {
  description = "Name of the state bucket of the root stack"
  value       = aws_s3_bucket.tf_state.id
}

output "frontend_deploy_role_arn" {
  description = "ARN of the deploy role of the frontend in this account"
  value       = aws_iam_role.frontend_deploy.arn
}
