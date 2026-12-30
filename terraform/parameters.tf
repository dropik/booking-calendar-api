# Secrets of the application in this environment. They are created with a placeholder, and the
# real values are set by hand afterwards (README.md).
# value_wo is never stored in state. ignore_changes = all keeps it that way for good: on any
# update of a parameter, even of its description, the provider writes the value again. The deploy
# role (bootstrap/) can not overwrite or delete parameters either.

resource "aws_ssm_parameter" "db_connection_string" {
  name             = "/${local.prefix}/DB/ConnectionString"
  description      = "Connection string of the MySQL database"
  type             = "SecureString"
  value_wo         = "placeholder"
  value_wo_version = 1

  lifecycle {
    prevent_destroy = true
    ignore_changes  = all
  }
}

resource "aws_ssm_parameter" "jwt_key" {
  name             = "/${local.prefix}/JWT/Key"
  description      = "Key that signs the access and refresh tokens"
  type             = "SecureString"
  value_wo         = "placeholder"
  value_wo_version = 1

  lifecycle {
    prevent_destroy = true
    ignore_changes  = all
  }
}
