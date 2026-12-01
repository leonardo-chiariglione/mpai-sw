############################################################
# MU‑Add — FULL WF‑CONSISTENT WDL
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

struct RItem {
  Object payload
}

struct PointOfView {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MUAddPARequest {
  RItem        RItem
  PointOfView  PointOfView
  Rights       Rights1          # Status = Model
}

# Paid service – phase 1 request
struct MUAddPARequestPay1 {
  RItem               RItem
  PointOfView         PointOfView
  Rights              Rights1   # Status = Model
  ServicePricingModel SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MUAddPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MUAddPAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MUAddPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MUAddPAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mu_add_free {
  input {
    MUAddPARequest request
  }

  command <<<
    echo "MU‑Add free service: adding R‑Item"
  >>>

  output {
    MUAddPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mu_add_get_spm {
  input {
    MUAddPARequestPay1 request
  }

  command <<<
    echo "MU‑Add produces SPM_2 with Transaction1"
  >>>

  output {
    MUAddPAResponsePay1 response
  }
}

task mu_add_transact {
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

task mu_add_execute {
  input {
    MUAddPARequestPay2 request
  }

  command <<<
    echo "MU‑Add paid service: adding R‑Item"
  >>>

  output {
    MUAddPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MUAdd_WF {

  input {
    Boolean is_free_service
    MUAddPARequest        request_free
    MUAddPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mu_add_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mu_add_get_spm {
      input: request = request_pay1
    }

    if (mu_add_get_spm.response.Status == "Ack") {

      call mu_add_transact {
        input: spm_2 = mu_add_get_spm.response.SPM_2
      }

      call mu_add_execute {
        input:
          request = object {
            SPM_3:        mu_add_transact.spm_3,
            Transaction2: mu_add_transact.transaction2
          }
      }
    }
  }

  output {
    MUAddPAResponseFree free_response =
      if (is_free_service) then mu_add_free.response else null

    MUAddPAResponsePay2 paid_response =
      if (!is_free_service && defined(mu_add_execute.response))
      then mu_add_execute.response
      else null
  }
}