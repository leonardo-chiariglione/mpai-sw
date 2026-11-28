############################################################
# MM-Send — FULL WF1‑CONSISTENT WDL
############################################################

############################################################
# CORE DATA STRUCTURES
############################################################

struct Message {
  Object payload
}

struct ProcessIDs {
  Array[String] ids
}

struct Rights {
  String status        # Model | Final
}

struct Transaction {
  String transaction_id
  Int    value
  String currency
  String status        # Model | Final
}

struct ServicePricingModel {
  String spm_id
  String status        # Model | Final
  Transaction transaction
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

struct MMSendPARequest {
  Message     Message
  ProcessIDs  ProcessIDs
  Rights      Rights          # Status = Model
}

struct MMSendPARequestPay1 {
  Message               Message
  ProcessIDs            ProcessIDs
  Rights                Rights          # Status = Model
  ServicePricingModel   SPM_1            # Status = Model
}

struct MMSendPARequestPay2 {
  ServicePricingModel   SPM_3             # Status = Model
  Transaction           Transaction2      # Status = Final
}

# ---- Responses ----

# Free service response (WF1 step 2)
struct MMSendPAResponseFree {
  String Status          # Ack | Err
  Rights Rights2         # Status = Final
}

# Paid service – phase 1 response
struct MMSendPAResponsePay1 {
  String Status          # Ack | Err
  ServicePricingModel SPM_2   # Status = Model, contains Transaction1
}

# Paid service – final response
struct MMSendPAResponsePay2 {
  String Status          # Ack
  Rights Rights2         # Status = Final
  ServicePricingModel SPM_4   # Status = Final
}

############################################################
# TASKS
############################################################

task mmsend_free {
  input {
    MMSendPARequest request
  }

  command <<<
    echo "MM-Send free service execution"
  >>>

  output {
    MMSendPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mmsend_get_spm {
  input {
    MMSendPARequestPay1 request
  }

  command <<<
    echo "MM-Send produces SPM_2 with Transaction1"
  >>>

  output {
    MMSendPAResponsePay1 response
  }
}

task mmsend_transact {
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

task mmsend_execute {
  input {
    MMSendPARequestPay2 request
  }

  command <<<
    echo "MM-Send executes paid service and finalizes"
  >>>

  output {
    MMSendPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MMSend_WF1 {

  input {
    Boolean is_free_service
    MMSendPARequest request_free
    MMSendPARequestPay1 request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mmsend_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mmsend_get_spm {
      input: request = request_pay1
    }

    if (mmsend_get_spm.response.Status == "Ack") {

      call mmsend_transact {
        input: spm_2 = mmsend_get_spm.response.SPM_2
      }

      call mmsend_execute {
        input:
          request = object {
            SPM_3:        mmsend_transact.spm_3,
            Transaction2: mmsend_transact.transaction2
          }
      }
    }
  }

  output {
    MMSendPAResponseFree free_response =
      if (is_free_service) then mmsend_free.response else null

    MMSendPAResponsePay2 paid_response =
      if (!is_free_service && defined(mmsend_execute.response))
      then mmsend_execute.response
      else null
  }
}
