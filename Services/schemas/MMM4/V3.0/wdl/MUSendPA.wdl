############################################################
# MU‑Send — FULL WF‑CONSISTENT WDL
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

struct Message {
  Object payload
}

struct ProcessID {
  String id
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MUSendPARequest {
  Message   Message
  ProcessID ProcessID
  Rights    Rights1            # Status = Model
}

# Paid service – phase 1 request
struct MUSendPARequestPay1 {
  Message             Message
  ProcessID           ProcessID
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct MUSendPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MUSendPAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MUSendPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MUSendPAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mu_send_free {
  input {
    MUSendPARequest request
  }

  command <<<
    echo "MU‑Send free service: sending message"
  >>>

  output {
    MUSendPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mu_send_get_spm {
  input {
    MUSendPARequestPay1 request
  }

  command <<<
    echo "MU‑Send produces SPM_2 with Transaction1"
  >>>

  output {
    MUSendPAResponsePay1 response
  }
}

task mu_send_transact {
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

task mu_send_execute {
  input {
    MUSendPARequestPay2 request
  }

  command <<<
    echo "MU‑Send paid service: sending message"
  >>>

  output {
    MUSendPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MUSend_WF {

  input {
    Boolean is_free_service
    MUSendPARequest        request_free
    MUSendPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mu_send_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mu_send_get_spm {
      input: request = request_pay1
    }

    if (mu_send_get_spm.response.Status == "Ack") {

      call mu_send_transact {
        input: spm_2 = mu_send_get_spm.response.SPM_2
      }

      call mu_send_execute {
        input:
          request = object {
            SPM_3:        mu_send_transact.spm_3,
            Transaction2: mu_send_transact.transaction2
          }
      }
    }
  }

  output {
    MUSendPAResponseFree free_response =
      if (is_free_service) then mu_send_free.response else null

    MUSendPAResponsePay2 paid_response =
      if (!is_free_service && defined(mu_send_execute.response))
      then mu_send_execute.response
      else null
  }
}