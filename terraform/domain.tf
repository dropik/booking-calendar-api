# The custom domain takes two applies, because its DNS records are added by hand:
# 1. api_domain_name creates the certificate and outputs its validation record;
# 2. once the certificate is issued, attach_api_domain attaches it to the API and outputs the
#    target of the domain's CNAME record.

resource "aws_acm_certificate" "api" {
  count = var.api_domain_name != null ? 1 : 0

  domain_name       = var.api_domain_name
  validation_method = "DNS"

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_api_gateway_domain_name" "api" {
  count = var.attach_api_domain ? 1 : 0

  domain_name              = var.api_domain_name
  regional_certificate_arn = aws_acm_certificate.api[0].arn
  security_policy          = "TLS_1_2"

  endpoint_configuration {
    types = ["REGIONAL"]
  }

  lifecycle {
    # Fails at once instead of waiting for DNS, as aws_acm_certificate_validation would.
    precondition {
      condition     = aws_acm_certificate.api[0].status == "ISSUED"
      error_message = "The certificate is not issued yet. Add the api_certificate_validation_record output to DNS, wait until ACM shows the certificate as issued, then set attach_api_domain."
    }
  }
}

resource "aws_api_gateway_base_path_mapping" "api" {
  count = var.attach_api_domain ? 1 : 0

  api_id      = aws_api_gateway_rest_api.api.id
  stage_name  = aws_api_gateway_stage.api.stage_name
  domain_name = aws_api_gateway_domain_name.api[0].domain_name
}
