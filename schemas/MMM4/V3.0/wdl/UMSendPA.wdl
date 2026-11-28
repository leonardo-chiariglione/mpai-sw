############################################################
# UM‑Send — FULL WF‑CONSISTENT WDL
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

struct MProcessID {
  String id
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct UMSendPARequest {
  Message    Message
  MProcessID MProcessID
  Rights     Rights1           # Status = Model
}

# Paid service – phase 1 request
struct UMSendPARequestPay1 {
  Message             Message
  MProcessID          MProcessID
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct UMSendPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct UMSendPAResponseFree {
  String Status                # Ack | Err
}

# Paid service – phase 1 response
struct UMSendPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct UMSendPAResponsePay2 {
  String Status                # Ack
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task um_send_free {
  input {
    UMSendPARequest request
  }

  command <<<
    echo "UM‑Send free service: sending message with final rights"
  >>>

  output {
    UMSendPAResponseFree response = object {
      Status: "Ack"
    }
  }
}

task um_send_get_spm {
  input {
    UMSendPARequestPay1 request
  }

  command <<<
    echo "UM‑Send produces SPM_2 with Transaction1"
  >>>

  output {
    UMSendPAResponsePay1 response
  }
}

task um_send_transact {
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

task um_send_execute {
  input {
    UMSendPARequestPay2 request
  }

  command <<<
    echo "UM‑Send paid service: sending message with final rights"
  >>>

  output {
    UMSendPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow UMSend_WF {

  input {
    Boolean is_free_service
    UMSendPARequest        request_free
    UMSendPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call um_send_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call um_send_get_spm {
      input: request = request_pay1
    }

    if (um_send_get_spm.response.Status == "Ack") {

      call um_send_transact {
        input: spm_2 = um_send_get_spm.response.SPM_2
      }

      call um_send_execute {
        input:
          request = object {
            SPM_3:        um_send_transact.spm_3,
            Transaction2: um_send_transact.transaction2
          }
      }
    }
  }

  output {
    UMSendPAResponseFree free_response =
      if (is_free_service) then um_send_free.response else null

    UMSendPAResponsePay2 paid_response =
      if (!is_free_service && defined(um_send_execute.response))
      then um_send_execute.response
      else null
  }
}