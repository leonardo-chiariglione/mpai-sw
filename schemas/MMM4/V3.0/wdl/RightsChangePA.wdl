############################################################
# Rights Change — FULL WF‑CONSISTENT WDL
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

struct TargetID {
  String id                    # ID of Process or Item
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct RightsChangePARequest {
  TargetID TargetID
  Rights   Rights1             # Status = Model (to be changed)
}

# Paid service – phase 1 request
struct RightsChangePARequestPay1 {
  TargetID            TargetID
  Rights              Rights1  # Status = Model (to be changed)
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct RightsChangePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct RightsChangePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct RightsChangePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct RightsChangePAResponsePay2 {
  String Status                # Ack
  TargetID TargetID            # Rights‑changed Process or Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task rights_change_free {
  input {
    RightsChangePARequest request
  }

  command <<<
    echo "Rights Change free service: changing rights"
  >>>

  output {
    RightsChangePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task rights_change_get_spm {
  input {
    RightsChangePARequestPay1 request
  }

  command <<<
    echo "Rights Change produces SPM_2 with Transaction1"
  >>>

  output {
    RightsChangePAResponsePay1 response
  }
}

task rights_change_transact {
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

task rights_change_execute {
  input {
    RightsChangePARequestPay2 request
  }

  command <<<
    echo "Rights Change paid service: changing rights"
  >>>

  output {
    RightsChangePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow RightsChange_WF {

  input {
    Boolean is_free_service
    RightsChangePARequest        request_free
    RightsChangePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call rights_change_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call rights_change_get_spm {
      input: request = request_pay1
    }

    if (rights_change_get_spm.response.Status == "Ack") {

      call rights_change_transact {
        input: spm_2 = rights_change_get_spm.response.SPM_2
      }

      call rights_change_execute {
        input:
          request = object {
            SPM_3:        rights_change_transact.spm_3,
            Transaction2: rights_change_transact.transaction2
          }
      }
    }
  }

  output {
    RightsChangePAResponseFree free_response =
      if (is_free_service) then rights_change_free.response else null

    RightsChangePAResponsePay2 paid_response =
      if (!is_free_service && defined(rights_change_execute.response))
      then rights_change_execute.response
      else null
  }
}