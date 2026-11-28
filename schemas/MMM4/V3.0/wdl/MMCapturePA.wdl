############################################################
# MM‑Capture — FULL WF‑CONSISTENT WDL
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

struct Qualifier {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct MMCapturePARequest {
  Item        Item
  PointOfView PointOfView
  MLocation   MLocation
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct MMCapturePARequestPay1 {
  Item                Item
  PointOfView          PointOfView
  MLocation            MLocation
  Rights               Rights1   # Status = Model
  ServicePricingModel  SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct MMCapturePARequestPay2 {
  ServicePricingModel  SPM_3         # Status = Model
  Transaction          Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct MMCapturePAResponseFree {
  String Status                # Ack | Err
  Item   Item
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct MMCapturePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct MMCapturePAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task mm_capture_free {
  input {
    MMCapturePARequest request
  }

  command <<<
    echo "MM‑Capture free service: capturing data and creating item"
  >>>

  output {
    MMCapturePAResponseFree response = object {
      Status:  "Ack",
      Item:    object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task mm_capture_get_spm {
  input {
    MMCapturePARequestPay1 request
  }

  command <<<
    echo "MM‑Capture produces SPM_2 with Transaction1"
  >>>

  output {
    MMCapturePAResponsePay1 response
  }
}

task mm_capture_transact {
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

task mm_capture_execute {
  input {
    MMCapturePARequestPay2 request
  }

  command <<<
    echo "MM‑Capture paid service: capturing data and creating item"
  >>>

  output {
    MMCapturePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow MMCapture_WF {

  input {
    Boolean is_free_service
    MMCapturePARequest        request_free
    MMCapturePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call mm_capture_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call mm_capture_get_spm {
      input: request = request_pay1
    }

    if (mm_capture_get_spm.response.Status == "Ack") {

      call mm_capture_transact {
        input: spm_2 = mm_capture_get_spm.response.SPM_2
      }

      call mm_capture_execute {
        input:
          request = object {
            SPM_3:        mm_capture_transact.spm_3,
            Transaction2: mm_capture_transact.transaction2
          }
      }
    }
  }

  output {
    MMCapturePAResponseFree free_response =
      if (is_free_service) then mm_capture_free.response else null

    MMCapturePAResponsePay2 paid_response =
      if (!is_free_service && defined(mm_capture_execute.response))
      then mm_capture_execute.response
      else null
  }
}