# Infrastructure

Terraform code for the API, in two projects that never share state:

| Project | Applied by | Creates |
| --- | --- | --- |
| `bootstrap/` | an administrator, by hand | state buckets, artifact bucket, GitHub OIDC provider and CI roles, deploy roles |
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

The CI roles trust the GitHub environments `dev` and `prod`, so GitHub decides who can use them. Restrict the `dev`
environment to the `master` branch. Restrict `prod` to `v*` tags and require a reviewer.

### Artifact bucket

| Prefix | Written by | Kept |
| --- | --- | --- |
| `commits/` | `booking-calendar-ci` | 90 days |
| `plans/` | `booking-calendar-ci-prod` | 90 days |
| `releases/` | `booking-calendar-ci-prod` | permanently |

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

The API does not work and the database can not be migrated until you set the real values in the Parameter Store
console of that account. Set them, then deploy again. Terraform never stores them in state, and later applies never
change them.

### Custom domain

DNS records are added by hand, so the domain takes two applies. Neither of them waits for DNS.

1. Set `api_domain_name` and apply. Add the `api_certificate_validation_record` output to DNS and keep it there,
   because certificate renewals need it too.
2. When ACM shows the certificate as issued, set `attach_api_domain = true` and apply. Add the `api_domain_record`
   output to DNS.

If the certificate is not issued yet, step 2 stops with an error and the API keeps its current URL. To change the
domain name later, set `attach_api_domain = false` first and repeat both steps.

## Checks

```sh
terraform fmt -check -recursive
terraform init -backend=false && terraform validate
trivy config --severity HIGH,CRITICAL .
```

Run the second line in `bootstrap/` as well. Accepted Trivy findings are explained in `trivy:ignore` comments next to
the code.
