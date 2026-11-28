############################################################
# MM‑Animate — FULL WF‑CONSISTENT WDL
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
struct MMAnimatePARequest {
  Item        Item
  PointOfView PointOfView
  MLocation   MLocation
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct MMAnimatePARequestPay1 {
  Item                Item
  PointOfView          PointOfView
  MLocation            MLocation
  Rights               Rights1   # Status = Model
  ServicePricingModel  SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MMAnimatePARequestPay2 {
  ServicePricingModel  SPM_3         # Status = Model
  Transaction          Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MMAnimatePAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MMAnimatePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MMAnimatePAResponsePay2 {
  String Status                # Ack
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mm_animate_free {
  input {
    MMAnimatePARequest request
  }

  command <<<
    echo "MM‑Animate free service: animating item"
  >>>

  output {
    MMAnimatePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task mm_animate_get_spm {
  input {
    MMAnimatePARequestPay1 request
  }

  command <<<
    echo "MM‑Animate produces SPM_2 with Transaction1"
  >>>

  output {
    MMAnimatePAResponsePay1 response
  }
}

task mm_animate_transact {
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

task mm_animate_execute {
  input {
    MMAnimatePARequestPay2 request
  }

  command <<<
    echo "MM‑Animate paid service: animating item"
  >>>

  output {
    MMAnimatePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MMAnimate_WF {

  input {
    Boolean is_free_service
    MMAnimatePARequest        request_free
    MMAnimatePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mm_animate_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mm_animate_get_spm {
      input: request = request_pay1
    }

    if (mm_animate_get_spm.response.Status == "Ack") {

      call mm_animate_transact {
        input: spm_2 = mm_animate_get_spm.response.SPM_2
      }

      call mm_animate_execute {
        input:
          request = object {
            SPM_3:        mm_animate_transact.spm_3,
            Transaction2: mm_animate_transact.transaction2
          }
      }
    }
  }

  output {
    MMAnimatePAResponseFree free_response =
      if (is_free_service) then mm_animate_free.response else null

    MMAnimatePAResponsePay2 paid_response =
      if (!is_free_service && defined(mm_animate_execute.response))
      then mm_animate_execute.response
      else null
  }
}