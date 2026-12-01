############################################################
# UM‑Capture — FULL WF‑CONSISTENT WDL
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

struct PointOfView {
  Object payload
}

struct ULocation {
  Object payload
}

struct Qualifier {
  Object payload
}

struct Item {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct UMCapturePARequest {
  PointOfView POV
  ULocation   ULocation
  Rights      Rights1           # Status = Model
}

# Paid service – phase 1 request
struct UMCapturePARequestPay1 {
  PointOfView         POV
  ULocation           ULocation
  Rights              Rights1   # Status = Model
  ServicePricingModel SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct UMCapturePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct UMCapturePAResponseFree {
  String Status                # Ack | Err
  Item   Item
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct UMCapturePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct UMCapturePAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task um_capture_free {
  input {
    UMCapturePARequest request
  }

  command <<<
    echo "UM‑Capture free service: capturing U‑Location with POV"
  >>>

  output {
    UMCapturePAResponseFree response = object {
      Status:  "Ack",
      Item:    object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task um_capture_get_spm {
  input {
    UMCapturePARequestPay1 request
  }

  command <<<
    echo "UM‑Capture produces SPM_2 with Transaction1"
  >>>

  output {
    UMCapturePAResponsePay1 response
  }
}

task um_capture_transact {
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

task um_capture_execute {
  input {
    UMCapturePARequestPay2 request
  }

  command <<<
    echo "UM‑Capture paid service: capturing and creating item"
  >>>

  output {
    UMCapturePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow UMCapture_WF {

  input {
    Boolean is_free_service
    UMCapturePARequest        request_free
    UMCapturePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call um_capture_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call um_capture_get_spm {
      input: request = request_pay1
    }

    if (um_capture_get_spm.response.Status == "Ack") {

      call um_capture_transact {
        input: spm_2 = um_capture_get_spm.response.SPM_2
      }

      call um_capture_execute {
        input:
          request = object {
            SPM_3:        um_capture_transact.spm_3,
            Transaction2: um_capture_transact.transaction2
          }
      }
    }
  }

  output {
    UMCapturePAResponseFree free_response =
      if (is_free_service) then um_capture_free.response else null

    UMCapturePAResponsePay2 paid_response =
      if (!is_free_service && defined(um_capture_execute.response))
      then um_capture_execute.response
      else null
  }
}