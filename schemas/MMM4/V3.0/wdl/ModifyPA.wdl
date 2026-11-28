############################################################
# Modify — FULL WF1‑CONSISTENT WDL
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

struct Item {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct ModifyPARequest {
  Data      Data
  Qualifier Qualifier
  ProcessID ProcessID
  Rights    Rights1            # Status = Model
}

# Paid service – phase 1 request
struct ModifyPARequestPay1 {
  Data               Data
  Qualifier          Qualifier
  ProcessID          ProcessID
  Rights             Rights1   # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct ModifyPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct ModifyPAResponseFree {
  String Status                # Ack | Err
  Item   Item2
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct ModifyPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct ModifyPAResponsePay2 {
  String Status                # Ack
  Item   Item2
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task modify_free {
  input {
    ModifyPARequest request
  }

  command <<<
    echo "Modify free service: creating and verifying item"
  >>>

  output {
    ModifyPAResponseFree response = object {
      Status:  "Ack",
      Item2:   object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task modify_get_spm {
  input {
    ModifyPARequestPay1 request
  }

  command <<<
    echo "Modify produces SPM_2 with Transaction1"
  >>>

  output {
    ModifyPAResponsePay1 response
  }
}

task modify_transact {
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

task modify_execute {
  input {
    ModifyPARequestPay2 request
  }

  command <<<
    echo "Modify paid service: creating and verifying item"
  >>>

  output {
    ModifyPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Modify_WF {

  input {
    Boolean is_free_service
    ModifyPARequest        request_free
    ModifyPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call modify_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call modify_get_spm {
      input: request = request_pay1
    }

    if (modify_get_spm.response.Status == "Ack") {

      call modify_transact {
        input: spm_2 = modify_get_spm.response.SPM_2
      }

      call modify_execute {
        input:
          request = object {
            SPM_3:        modify_transact.spm_3,
            Transaction2: modify_transact.transaction2
          }
      }
    }
  }

  output {
    ModifyPAResponseFree free_response =
      if (is_free_service) then modify_free.response else null

    ModifyPAResponsePay2 paid_response =
      if (!is_free_service && defined(modify_execute.response))
      then modify_execute.response
      else null
  }
}