############################################################
# Identify — FULL WF‑CONSISTENT WDL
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

struct Data {
  Object payload
}

struct Qualifier {
  Object payload
}

struct ProcessID {
  String id
}

struct ItemID {
  String id
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct IdentifyPARequest {
  Data       Data
  Qualifier  Qualifier
  ProcessID  ProcessID
  Rights     Rights1            # Status = Model
}

# Paid service – phase 1 request
struct IdentifyPARequestPay1 {
  Data               Data
  Qualifier          Qualifier
  ProcessID          ProcessID
  Rights             Rights1    # Status = Model
  ServicePricingModel SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct IdentifyPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct IdentifyPAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct IdentifyPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct IdentifyPAResponsePay2 {
  String Status                # Ack
  ItemID ItemID
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task identify_free {
  input {
    IdentifyPARequest request
  }

  command <<<
    echo "Identify free service: identifying item"
  >>>

  output {
    IdentifyPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task identify_get_spm {
  input {
    IdentifyPARequestPay1 request
  }

  command <<<
    echo "Identify produces SPM_2 with Transaction1"
  >>>

  output {
    IdentifyPAResponsePay1 response
  }
}

task identify_transact {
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

task identify_execute {
  input {
    IdentifyPARequestPay2 request
  }

  command <<<
    echo "Identify paid service: identifying item"
  >>>

  output {
    IdentifyPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Identify_WF {

  input {
    Boolean is_free_service
    IdentifyPARequest        request_free
    IdentifyPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call identify_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call identify_get_spm {
      input: request = request_pay1
    }

    if (identify_get_spm.response.Status == "Ack") {

      call identify_transact {
        input: spm_2 = identify_get_spm.response.SPM_2
      }

      call identify_execute {
        input:
          request = object {
            SPM_3:        identify_transact.spm_3,
            Transaction2: identify_transact.transaction2
          }
      }
    }
  }

  output {
    IdentifyPAResponseFree free_response =
      if (is_free_service) then identify_free.response else null

    IdentifyPAResponsePay2 paid_response =
      if (!is_free_service && defined(identify_execute.response))
      then identify_execute.response
      else null
  }
}