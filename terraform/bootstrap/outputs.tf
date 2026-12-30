output "bootstrap_state_bucket" {
  description = "State bucket of this bootstrap project (pass to terraform init as -backend-config=\"bucket=...\")"
  value       = aws_s3_bucket.bootstrap_state.id
}

output "artifacts_bucket" {
  description = "S3 bucket for CI artifacts, with the prefixes commits/, plans/ and releases/"
  value       = aws_s3_bucket.ci_artifacts.id
}

output "ci_role_arn" {
  description = "CI role ARN for the build on master and for dev deploys"
  value       = aws_iam_role.ci.arn
}

output "ci_prod_role_arn" {
  description = "CI role ARN for prod deploys (usable only from the prod GitHub environment)"
  value       = aws_iam_role.ci_prod.arn
}

output "dev_deploy_role_arn" {
  description = "Deploy role ARN in the dev account"
  value       = module.dev.deploy_role_arn
}

output "dev_tf_state_bucket" {
  description = "State bucket of the root stack in the dev account"
  value       = module.dev.tf_state_bucket
}

output "prod_deploy_role_arn" {
  description = "Deploy role ARN in the prod account"
  value       = module.prod.deploy_role_arn
}

output "prod_tf_state_bucket" {
  description = "State bucket of the root stack in the prod account"
  value       = module.prod.tf_state_bucket
}

output "frontend_ci_role_arn" {
  description = "CI role ARN of the frontend for the build on master and for dev deploys"
  value       = aws_iam_role.frontend_ci["ci"].arn
}

output "frontend_ci_prod_role_arn" {
  description = "CI role ARN of the frontend for prod deploys (usable only from the prod GitHub environment)"
  value       = aws_iam_role.frontend_ci["ci-prod"].arn
}

output "dev_frontend_deploy_role_arn" {
  description = "Deploy role ARN of the frontend in the dev account"
  value       = module.dev.frontend_deploy_role_arn
}

output "prod_frontend_deploy_role_arn" {
  description = "Deploy role ARN of the frontend in the prod account"
  value       = module.prod.frontend_deploy_role_arn
}
