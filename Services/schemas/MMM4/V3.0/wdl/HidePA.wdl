############################################################
# Hide — FULL WF‑CONSISTENT WDL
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

struct ItemID {
  String id
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct HidePARequest {
  ItemID ItemID
  Rights Rights1               # Status = Model
}

# Paid service – phase 1 request
struct HidePARequestPay1 {
  ItemID              ItemID
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct HidePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct HidePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct HidePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct HidePAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task hide_free {
  input {
    HidePARequest request
  }

  command <<<
    echo "Hide free service: hiding item"
  >>>

  output {
    HidePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task hide_get_spm {
  input {
    HidePARequestPay1 request
  }

  command <<<
    echo "Hide produces SPM_2 with Transaction1"
  >>>

  output {
    HidePAResponsePay1 response
  }
}

task hide_transact {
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

task hide_execute {
  input {
    HidePARequestPay2 request
  }

  command <<<
    echo "Hide paid service: hiding item"
  >>>

  output {
    HidePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Hide_WF {

  input {
    Boolean is_free_service
    HidePARequest        request_free
    HidePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call hide_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call hide_get_spm {
      input: request = request_pay1
    }

    if (hide_get_spm.response.Status == "Ack") {

      call hide_transact {
        input: spm_2 = hide_get_spm.response.SPM_2
      }

      call hide_execute {
        input:
          request = object {
            SPM_3:        hide_transact.spm_3,
            Transaction2: hide_transact.transaction2
          }
      }
    }
  }

  output {
    HidePAResponseFree free_response =
      if (is_free_service) then hide_free.response else null

    HidePAResponsePay2 paid_response =
      if (!is_free_service && defined(hide_execute.response))
      then hide_execute.response
      else null
  }
}