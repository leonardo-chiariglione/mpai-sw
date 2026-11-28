############################################################
# Interpret — FULL WF‑CONSISTENT WDL
############################################################

############################################################
# CORE DATA STRUCTURES
############################################################

struct Rights {
  String status                # Model | Final
}

struct Transaction {
  String transaction_id
  Int    value
  String currency
  String status                # Model | Final
}

struct ServicePricingModel {
  String spm_id
  String status                # Model | Final
  Transaction transaction
}

struct Interpretation {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct InterpretPARequest {
  Interpretation Interpretation
  Rights         Rights1        # Status = Model
}

# Paid service – phase 1 request
struct InterpretPARequestPay1 {
  Interpretation      Interpretation
  Rights              Rights1   # Status = Model
  ServicePricingModel SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct InterpretPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct InterpretPAResponseFree {
  String Status                # Ack | Err
  Interpretation Interpretation
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct InterpretPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct InterpretPAResponsePay2 {
  String Status                # Ack
  Interpretation Interpretation
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task interpret_free {
  input {
    InterpretPARequest request
  }

  command <<<
    echo "Interpret free service: producing interpretation"
  >>>

  output {
    InterpretPAResponseFree response = object {
      Status: "Ack",
      Interpretation: object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task interpret_get_spm {
  input {
    InterpretPARequestPay1 request
  }

  command <<<
    echo "Interpret produces SPM_2 with Transaction1"
  >>>

  output {
    InterpretPAResponsePay1 response
  }
}

task interpret_transact {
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

task interpret_execute {
  input {
    InterpretPARequestPay2 request
  }

  command <<<
    echo "Interpret paid service: producing interpretation"
  >>>

  output {
    InterpretPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Interpret_WF {

  input {
    Boolean is_free_service
    InterpretPARequest        request_free
    InterpretPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call interpret_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call interpret_get_spm {
      input: request = request_pay1
    }

    if (interpret_get_spm.response.Status == "Ack") {

      call interpret_transact {
        input: spm_2 = interpret_get_spm.response.SPM_2
      }

      call interpret_execute {
        input:
          request = object {
            SPM_3:        interpret_transact.spm_3,
            Transaction2: interpret_transact.transaction2
          }
      }
    }
  }

  output {
    InterpretPAResponseFree free_response =
      if (is_free_service) then interpret_free.response else null

    InterpretPAResponsePay2 paid_response =
      if (!is_free_service && defined(interpret_execute.response))
      then interpret_execute.response
      else null
  }
}