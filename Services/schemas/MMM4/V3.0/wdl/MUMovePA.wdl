############################################################
# MU‑Move — FULL WF‑CONSISTENT WDL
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
struct MUMovePARequest {
  RItem       RItem
  PointOfView PointOfView1
  PointOfView PointOfView2
  ULocation   ULocation
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct MUMovePARequestPay1 {
  RItem               RItem
  PointOfView         PointOfView1
  PointOfView         PointOfView2
  ULocation           ULocation
  Rights              Rights1   # Status = Model
  ServicePricingModel SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MUMovePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MUMovePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MUMovePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MUMovePAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mu_move_free {
  input {
    MUMovePARequest request
  }

  command <<<
    echo "MU‑Move free service: moving R‑Item"
  >>>

  output {
    MUMovePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mu_move_get_spm {
  input {
    MUMovePARequestPay1 request
  }

  command <<<
    echo "MU‑Move produces SPM_2 with Transaction1"
  >>>

  output {
    MUMovePAResponsePay1 response
  }
}

task mu_move_transact {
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

task mu_move_execute {
  input {
    MUMovePARequestPay2 request
  }

  command <<<
    echo "MU‑Move paid service: moving R‑Item"
  >>>

  output {
    MUMovePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MUMove_WF {

  input {
    Boolean is_free_service
    MUMovePARequest        request_free
    MUMovePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mu_move_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mu_move_get_spm {
      input: request = request_pay1
    }

    if (mu_move_get_spm.response.Status == "Ack") {

      call mu_move_transact {
        input: spm_2 = mu_move_get_spm.response.SPM_2
      }

      call mu_move_execute {
        input:
          request = object {
            SPM_3:        mu_move_transact.spm_3,
            Transaction2: mu_move_transact.transaction2
          }
      }
    }
  }

  output {
    MUMovePAResponseFree free_response =
      if (is_free_service) then mu_move_free.response else null

    MUMovePAResponsePay2 paid_response =
      if (!is_free_service && defined(mu_move_execute.response))
      then mu_move_execute.response
      else null
  }
}