# Infrastructure

Terraform code for the API, in two projects that never share state. `bootstrap/` also serves the frontend, whose own
stack is in [its repository](https://github.com/dropik/booking-calendar-app):

| Project | Applied by | Creates |
| --- | --- | --- |
| `bootstrap/` | an administrator, by hand | state buckets, artifact bucket, GitHub OIDC provider, CI and deploy roles of the API and of the frontend |
| `.` (root stack) | the pipeline, once per environment | Lambda, API Gateway, log group, runtime role, secret parameters, custom domain |

There are three AWS accounts: `global` (bootstrap state, artifacts, CI roles), `dev` and `prod`. GitHub
Actions signs in to a CI role in the global account, and that role assumes the deploy role of one environment.

This repository is public. Do not commit account IDs, ARNs, bucket names, `.tfvars` or `backend.hcl` files.

## Bootstrap

You need Terraform 1.11 or later and an administrator CLI profile for each account. Put the profile names in
`bootstrap/terraform.tfvars`, which git ignores:

```hcl
global_profile = "..."
dev_profile    = "..."
prod_profile   = "..."
```

### First apply

The state bucket does not exist yet, so the first apply keeps its state in a local file. Run everything from
`terraform/bootstrap`.

1. Create `backend_override.tf`, which git ignores and which replaces the S3 backend:

   ```hcl
   terraform {
     backend "local" {}
   }
   ```

2. Apply, and note the outputs:

   ```sh
   terraform init
   terraform apply
   ```

3. Create `backend.hcl`, which git ignores, with the `bootstrap_state_bucket` output:

   ```hcl
   bucket  = "..."
   profile = "..." # the global account
   ```

4. Delete `backend_override.tf` and move the state to the bucket:

   ```sh
   terraform init -migrate-state -backend-config=backend.hcl
   ```

5. Check that `terraform plan` reports no changes, then delete the local `terraform.tfstate*` files.

### Later applies

```sh
terraform init -backend-config=backend.hcl
terraform apply
```

If `backend.hcl` is lost, look up the bucket in the global account: its name starts with
`booking-calendar-bootstrap-tf-state-`.

### GitHub environments

The CI roles trust the GitHub environments `dev` and `prod`, so GitHub decides who can use them. The `dev` environment
is restricted to the `master` branch, and `prod` to `v*` tags.

The workflows need these secrets, which are not confidential but would identify the accounts in the public logs. They
are outputs of this project:

| Secret | Repository | `dev` | `prod` |
| --- | --- | --- | --- |
| `ARTIFACTS_BUCKET` | `artifacts_bucket` | | |
| `AWS_CI_ROLE_ARN` | `ci_role_arn` | | `ci_prod_role_arn` |
| `AWS_DEPLOY_ROLE_ARN` | | `dev_deploy_role_arn` | `prod_deploy_role_arn` |
| `TF_STATE_BUCKET` | | `dev_tf_state_bucket` | `prod_tf_state_bucket` |

and these variables in each environment:

| Variable | Value |
| --- | --- |
| `FRONTEND_URL` | origin of the frontend, without a trailing slash |
| `JWT_ISSUER` | issuer of the tokens |
| `API_DOMAIN_NAME` | custom domain of the API, see below. Not set for no custom domain |
| `ATTACH_API_DOMAIN` | `true` once its certificate is issued |

The repository of the frontend needs the same two environments with the same restrictions, and these secrets:

| Secret | Repository | `dev` | `prod` |
| --- | --- | --- | --- |
| `ARTIFACTS_BUCKET` | `artifacts_bucket` | | |
| `AWS_CI_ROLE_ARN` | `frontend_ci_role_arn` | | `frontend_ci_prod_role_arn` |
| `AWS_DEPLOY_ROLE_ARN` | | `dev_frontend_deploy_role_arn` | `prod_frontend_deploy_role_arn` |
| `TF_STATE_BUCKET` | | `dev_tf_state_bucket` | `prod_tf_state_bucket` |

Its deploy roles allow only what its stack is expected to need:

- the state in `frontend/terraform.tfstate`;
- S3 buckets named `booking-calendar-app-*`;
- CloudFront distributions, with their origin access controls and response headers policies;
- certificates in `us-east-1`, the only region CloudFront takes them from.

### Artifact bucket

| Prefix | Written by | Kept |
| --- | --- | --- |
| `commits/` | `booking-calendar-ci`: packages of `master` and output of the dev deploys | 90 days |
| `plans/` | `booking-calendar-ci-prod`: output of the prod deploys | 90 days |
| `releases/` | `booking-calendar-ci-prod`: packages of the releases | permanently |

The frontend has the same three under `frontend/`, written by `booking-calendar-app-ci` and `booking-calendar-app-ci-prod`.

## Root stack

The pipeline sets the variables described in `variables.tf` and initializes the backend with the state bucket of the
environment:

```sh
terraform init -backend-config="bucket=<state bucket>"
```

### Secret values

The first apply in an environment creates its two SecureString parameters with a placeholder value:

- `/booking-calendar/DB/ConnectionString`
- `/booking-calendar/JWT/Key`

The first deploy stops there with an error, because the API does not work and the database can not be migrated without
the real values. Set them in the Parameter Store console of that account, then run the failed job again. Terraform never stores them in state, and later applies never
change them.

### Custom domain

DNS records are added by hand, so the domain takes two applies. Neither of them waits for DNS.

1. Set `API_DOMAIN_NAME` in the GitHub environment and deploy. Add the certificate record, shown in the summary of the
   workflow run, to DNS and keep it there, because certificate renewals need it too.
2. When ACM shows the certificate as issued, set `ATTACH_API_DOMAIN` to `true` and deploy. Add the record of the domain,
   shown in the summary too, to DNS.

If the certificate is not issued yet, step 2 stops with an error and the API keeps its current URL. To change the
domain name later, set `ATTACH_API_DOMAIN` to `false` first and repeat both steps.

## Checks

```sh
terraform fmt -check -recursive
terraform init -backend=false && terraform validate
trivy fs --config trivy.yaml . # in the root of the repository
```

Run the second line in `bootstrap/` as well. Accepted Trivy findings are explained in `trivy:ignore` comments next to
the code.
