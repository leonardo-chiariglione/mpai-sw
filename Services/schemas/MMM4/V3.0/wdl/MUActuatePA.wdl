############################################################
# MU‑Actuate — FULL WF‑CONSISTENT WDL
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

struct Item {
  Object payload
}

struct PointOfView {
  Object location              # POV in M‑Instance or Universe
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MUActuatePARequest {
  Item        Item
  PointOfView POV_Location_MInstance
  PointOfView POV_Universe
  String      RItemType
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct MUActuatePARequestPay1 {
  Item                Item
  PointOfView          POV_Location_MInstance
  PointOfView          POV_Universe
  String               RItemType
  Rights               Rights1   # Status = Model
  ServicePricingModel  SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MUActuatePARequestPay2 {
  ServicePricingModel  SPM_3     # Status = Model
  Transaction          Transaction2  # Status = Final
}

# ---- Responses ----

# Free service response
struct MUActuatePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MUActuatePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MUActuatePAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mu_actuate_free {
  input {
    MUActuatePARequest request
  }

  command <<<
    echo "MU‑Actuate free service: actuating item"
  >>>

  output {
    MUActuatePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mu_actuate_get_spm {
  input {
    MUActuatePARequestPay1 request
  }

  command <<<
    echo "MU‑Actuate produces SPM_2 with Transaction1"
  >>>

  output {
    MUActuatePAResponsePay1 response
  }
}

task mu_actuate_transact {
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

task mu_actuate_execute {
  input {
    MUActuatePARequestPay2 request
  }

  command <<<
    echo "MU‑Actuate paid service: actuating item"
  >>>

  output {
    MUActuatePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MUActuate_WF {

  input {
    Boolean is_free_service
    MUActuatePARequest        request_free
    MUActuatePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mu_actuate_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mu_actuate_get_spm {
      input: request = request_pay1
    }

    if (mu_actuate_get_spm.response.Status == "Ack") {

      call mu_actuate_transact {
        input: spm_2 = mu_actuate_get_spm.response.SPM_2
      }

      call mu_actuate_execute {
        input:
          request = object {
            SPM_3:        mu_actuate_transact.spm_3,
            Transaction2: mu_actuate_transact.transaction2
          }
      }
    }
  }

  output {
    MUActuatePAResponseFree free_response =
      if (is_free_service) then mu_actuate_free.response else null

    MUActuatePAResponsePay2 paid_response =
      if (!is_free_service && defined(mu_actuate_execute.response))
      then mu_actuate_execute.response
      else null
  }
}