############################################################
# MM‑Move — FULL WF‑CONSISTENT WDL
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

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MMMovePARequest {
  Item        Item
  PointOfView PointOfView1
  PointOfView PointOfView2
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct MMMovePARequestPay1 {
  Item                Item
  PointOfView          PointOfView1
  PointOfView          PointOfView2
  Rights               Rights1   # Status = Model
  ServicePricingModel  SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MMMovePARequestPay2 {
  ServicePricingModel  SPM_3         # Status = Model
  Transaction          Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MMMovePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MMMovePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MMMovePAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mm_move_free {
  input {
    MMMovePARequest request
  }

  command <<<
    echo "MM‑Move free service: moving item"
  >>>

  output {
    MMMovePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mm_move_get_spm {
  input {
    MMMovePARequestPay1 request
  }

  command <<<
    echo "MM‑Move produces SPM_2 with Transaction1"
  >>>

  output {
    MMMovePAResponsePay1 response
  }
}

task mm_move_transact {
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

task mm_move_execute {
  input {
    MMMovePARequestPay2 request
  }

  command <<<
    echo "MM‑Move paid service: moving item"
  >>>

  output {
    MMMovePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MMMove_WF {

  input {
    Boolean is_free_service
    MMMovePARequest        request_free
    MMMovePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mm_move_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mm_move_get_spm {
      input: request = request_pay1
    }

    if (mm_move_get_spm.response.Status == "Ack") {

      call mm_move_transact {
        input: spm_2 = mm_move_get_spm.response.SPM_2
      }

      call mm_move_execute {
        input:
          request = object {
            SPM_3:        mm_move_transact.spm_3,
            Transaction2: mm_move_transact.transaction2
          }
      }
    }
  }

  output {
    MMMovePAResponseFree free_response =
      if (is_free_service) then mm_move_free.response else null

    MMMovePAResponsePay2 paid_response =
      if (!is_free_service && defined(mm_move_execute.response))
      then mm_move_execute.response
      else null
  }
}