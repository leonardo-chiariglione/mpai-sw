############################################################
# Execute — FULL WF‑CONSISTENT WDL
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

struct ExecuteOutput {
  Object data                # Output data produced by program execution
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct ExecutePARequest {
  Rights Rights1              # Status = Model
}

# Paid service – phase 1 request
struct ExecutePARequestPay1 {
  Rights              Rights1 # Status = Model
  ServicePricingModel SPM_1   # Status = Model
}

# Paid service – phase 2 request
struct ExecutePARequestPay2 {
  ServicePricingModel SPM_3        # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct ExecutePAResponseFree {
  String Status               # Ack | Err
  Rights Rights2              # Status = Final
}

# Paid service – phase 1 response
struct ExecutePAResponsePay1 {
  String Status               # Ack | Err
  ServicePricingModel SPM_2   # Status = Model, contains Transaction1 (Model)
}

# Paid service – final response
struct ExecutePAResponsePay2 {
  String Status               # Ack
  Rights Rights2              # Status = Final
  ServicePricingModel SPM_4   # Status = Final
  ExecuteOutput OutputData
}

############################################################
# TASKS
############################################################

task execute_free {
  input {
    ExecutePARequest request
  }

  command <<<
    echo "Execute free service"
  >>>

  output {
    ExecutePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task execute_get_spm {
  input {
    ExecutePARequestPay1 request
  }

  command <<<
    echo "Execute produces SPM_2 with Transaction1"
  >>>

  output {
    ExecutePAResponsePay1 response
  }
}

task execute_do_payment {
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

task execute_finalize {
  input {
    ExecutePARequestPay2 request
  }

  command <<<
    echo "Execute activates program and produces output data"
  >>>

  output {
    ExecutePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Execute_WF {

  input {
    Boolean is_free_service
    ExecutePARequest        request_free
    ExecutePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call execute_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call execute_get_spm {
      input: request = request_pay1
    }

    if (execute_get_spm.response.Status == "Ack") {

      call execute_do_payment {
        input: spm_2 = execute_get_spm.response.SPM_2
      }

      call execute_finalize {
        input:
          request = object {
            SPM_3:        execute_do_payment.spm_3,
            Transaction2: execute_do_payment.transaction2
          }
      }
    }
  }

  output {
    ExecutePAResponseFree free_response =
      if (is_free_service) then execute_free.response else null

    ExecutePAResponsePay2 paid_response =
      if (!is_free_service && defined(execute_finalize.response))
      then execute_finalize.response
      else null
  }
}