############################################################
# MM‑Add — FULL WF‑CONSISTENT WDL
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
  Object payload
}

struct MLocation {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MMAddPARequest {
  Item        Item
  PointOfView PointOfView
  MLocation   MLocation
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct MMAddPARequestPay1 {
  Item                Item
  PointOfView          PointOfView
  MLocation            MLocation
  Rights               Rights1   # Status = Model
  ServicePricingModel  SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MMAddPARequestPay2 {
  ServicePricingModel  SPM_3         # Status = Model
  Transaction          Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MMAddPAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MMAddPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MMAddPAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mm_add_free {
  input {
    MMAddPARequest request
  }

  command <<<
    echo "MM‑Add free service: adding item"
  >>>

  output {
    MMAddPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mm_add_get_spm {
  input {
    MMAddPARequestPay1 request
  }

  command <<<
    echo "MM‑Add produces SPM_2 with Transaction1"
  >>>

  output {
    MMAddPAResponsePay1 response
  }
}

task mm_add_transact {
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

task mm_add_execute {
  input {
    MMAddPARequestPay2 request
  }

  command <<<
    echo "MM‑Add paid service: adding item"
  >>>

  output {
    MMAddPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MMAdd_WF {

  input {
    Boolean is_free_service
    MMAddPARequest        request_free
    MMAddPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mm_add_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mm_add_get_spm {
      input: request = request_pay1
    }

    if (mm_add_get_spm.response.Status == "Ack") {

      call mm_add_transact {
        input: spm_2 = mm_add_get_spm.response.SPM_2
      }

      call mm_add_execute {
        input:
          request = object {
            SPM_3:        mm_add_transact.spm_3,
            Transaction2: mm_add_transact.transaction2
          }
      }
    }
  }

  output {
    MMAddPAResponseFree free_response =
      if (is_free_service) then mm_add_free.response else null

    MMAddPAResponsePay2 paid_response =
      if (!is_free_service && defined(mm_add_execute.response))
      then mm_add_execute.response
      else null
  }
}
