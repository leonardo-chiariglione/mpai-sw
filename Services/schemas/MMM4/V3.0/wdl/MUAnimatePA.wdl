############################################################
# MU‑Animate — FULL WF‑CONSISTENT WDL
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

struct ULocation {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MUAnimatePARequest {
  RItem       RItem
  PointOfView PointOfView
  ULocation   ULocation
  Rights      Rights1          # Status = Model
}

# Paid service – phase 1 request
struct MUAnimatePARequestPay1 {
  RItem               RItem
  PointOfView         PointOfView
  ULocation           ULocation
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct MUAnimatePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MUAnimatePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MUAnimatePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MUAnimatePAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mu_animate_free {
  input {
    MUAnimatePARequest request
  }

  command <<<
    echo "MU‑Animate free service: animating R‑Item"
  >>>

  output {
    MUAnimatePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mu_animate_get_spm {
  input {
    MUAnimatePARequestPay1 request
  }

  command <<<
    echo "MU‑Animate produces SPM_2 with Transaction1"
  >>>

  output {
    MUAnimatePAResponsePay1 response
  }
}

task mu_animate_transact {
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

task mu_animate_execute {
  input {
    MUAnimatePARequestPay2 request
  }

  command <<<
    echo "MU‑Animate paid service: animating R‑Item"
  >>>

  output {
    MUAnimatePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MUAnimate_WF {

  input {
    Boolean is_free_service
    MUAnimatePARequest        request_free
    MUAnimatePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mu_animate_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mu_animate_get_spm {
      input: request = request_pay1
    }

    if (mu_animate_get_spm.response.Status == "Ack") {

      call mu_animate_transact {
        input: spm_2 = mu_animate_get_spm.response.SPM_2
      }

      call mu_animate_execute {
        input:
          request = object {
            SPM_3:        mu_animate_transact.spm_3,
            Transaction2: mu_animate_transact.transaction2
          }
      }
    }
  }

  output {
    MUAnimatePAResponseFree free_response =
      if (is_free_service) then mu_animate_free.response else null

    MUAnimatePAResponsePay2 paid_response =
      if (!is_free_service && defined(mu_animate_execute.response))
      then mu_animate_execute.response
      else null
  }
}