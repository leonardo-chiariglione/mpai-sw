############################################################
# XYZ — FULL WF‑CONSISTENT WDL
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

struct Validation {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct XYZPARequest {
  Validation Validation
  Rights     Rights1           # Status = Model
}

# Paid service – phase 1 request
struct XYZPARequestPay1 {
  Validation          Validation
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct XYZPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct XYZPAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct XYZPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct XYZPAResponsePay2 {
  String Status                # Ack
  Validation Validation
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task xyz_free {
  input {
    XYZPARequest request
  }

  command <<<
    echo "XYZ free service: validating service"
  >>>

  output {
    XYZPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task xyz_get_spm {
  input {
    XYZPARequestPay1 request
  }

  command <<<
    echo "XYZ produces SPM_2 with Transaction1"
  >>>

  output {
    XYZPAResponsePay1 response
  }
}

task xyz_transact {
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

task xyz_execute {
  input {
    XYZPARequestPay2 request
  }

  command <<<
    echo "XYZ paid service: validating service"
  >>>

  output {
    XYZPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow XYZ_WF {

  input {
    Boolean is_free_service
    XYZPARequest        request_free
    XYZPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call xyz_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call xyz_get_spm {
      input: request = request_pay1
    }

    if (xyz_get_spm.response.Status == "Ack") {

      call xyz_transact {
        input: spm_2 = xyz_get_spm.response.SPM_2
      }

      call xyz_execute {
        input:
          request = object {
            SPM_3:        xyz_transact.spm_3,
            Transaction2: xyz_transact.transaction2
          }
      }
    }
  }

  output {
    XYZPAResponseFree free_response =
      if (is_free_service) then xyz_free.response else null

    XYZPAResponsePay2 paid_response =
      if (!is_free_service && defined(xyz_execute.response))
      then xyz_execute.response
      else null
  }
}