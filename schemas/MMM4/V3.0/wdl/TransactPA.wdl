############################################################
# Transact — FULL WF‑CONSISTENT WDL
############################################################

############################################################
# CORE DATA STRUCTURES
############################################################

struct Rights {
  String status              # Model | Final
}

struct Transaction {
  String transaction_id
  Int    value
  String currency
  String status              # Model | Final
}

struct ServicePricingModel {
  String spm_id
  String status              # Model | Final
  Transaction transaction
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

struct TransactPARequest {
  # free service request (no pricing)
}

struct TransactPARequestPay1 {
  ServicePricingModel SPM_1   # Status = Model
}

struct TransactPARequestPay2 {
  ServicePricingModel SPM_3   # Status = Model
  Transaction         Transaction2  # Status = Final
}

# ---- Responses ----

# Free service response
struct TransactPAResponseFree {
  String Status               # Ack | Err
  Rights Rights2              # Status = Final
}

# Paid service – phase 1 response
struct TransactPAResponsePay1 {
  String Status               # Ack | Err
  ServicePricingModel SPM_2   # Status = Model, contains Transaction1 (Model)
}

# Paid service – final response
struct TransactPAResponsePay2 {
  String Status               # Ack
  ServicePricingModel SPM_4   # Status = Final
}

############################################################
# TASKS
############################################################

task transact_free {
  input {
    TransactPARequest request
  }

  command <<<
    echo "Transact free service execution"
  >>>

  output {
    TransactPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task transact_get_spm {
  input {
    TransactPARequestPay1 request
  }

  command <<<
    echo "Transact produces SPM_2 with Transaction1"
  >>>

  output {
    TransactPAResponsePay1 response
  }
}

task transact_do_payment {
  input {
    ServicePricingModel spm_2
  }

  command <<<
    echo "Process produces Transaction2 and transacts"
  >>>

  output {
    Transaction transaction2
    ServicePricingModel spm_3
  }
}

task transact_finalize {
  input {
    TransactPARequestPay2 request
  }

  command <<<
    echo "Transact finalizes paid service"
  >>>

  output {
    TransactPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Transact_WF {

  input {
    Boolean is_free_service
    TransactPARequest        request_free
    TransactPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call transact_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call transact_get_spm {
      input: request = request_pay1
    }

    if (transact_get_spm.response.Status == "Ack") {

      call transact_do_payment {
        input: spm_2 = transact_get_spm.response.SPM_2
      }

      call transact_finalize {
        input:
          request = object {
            SPM_3:        transact_do_payment.spm_3,
            Transaction2: transact_do_payment.transaction2
          }
      }
    }
  }

  output {
    TransactPAResponseFree free_response =
      if (is_free_service) then transact_free.response else null

    TransactPAResponsePay2 paid_response =
      if (!is_free_service && defined(transact_finalize.response))
      then transact_finalize.response
      else null
  }
}