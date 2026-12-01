############################################################
# UM‑Actuate — FULL WF‑CONSISTENT WDL
# The combination of the UM‑Capture and MM‑Add Protocols:
#   1. the Import Service produces the Data of a scene at a
#      U‑Location and provides Rights1 on the Data;
#   2. the Locate Service MM‑Adds the Item at an M‑Location
#      with a Spatial Attitude and provides Rights2 on it;
#   3. the User receives the Rights corresponding to the
#      intersection of Rights1 and Rights2 (Status = Final).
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

struct ULocation {
  Object payload
}

struct Qualifier {
  Object payload
}

struct MLocation {
  Object payload
}

struct SpatialAttitude {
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
struct UMActuatePARequest {
  ULocation       ULocation
  Array[Qualifier] Qualifiers
  MLocation       MLocation
  SpatialAttitude SpatialAttitude
  Rights          Rights1        # Status = Model
}

# Paid service – phase 1 request
struct UMActuatePARequestPay1 {
  ULocation           ULocation
  Array[Qualifier]    Qualifiers
  MLocation           MLocation
  SpatialAttitude     SpatialAttitude
  Rights              Rights1    # Status = Model
  ServicePricingModel SPM_1      # Status = Model
}

# Paid service – phase 2 request
struct UMActuatePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Import Service response (the UM‑Capture part)
struct UMActuateImportResponse {
  String Status                # Ack | Err
  Item   Item                  # the Data produced from the scene
  Rights Rights1               # Status = Final
}

# Locate Service response (the MM‑Add part)
struct UMActuateLocateResponse {
  String Status                # Ack | Err
  Item   Item                  # the Item placed at the M‑Location
  Rights Rights2               # Status = Final
}

# Free service response
struct UMActuatePAResponseFree {
  String Status                # Ack | Err
  Item   Item
  Rights Rights                # Status = Final, intersection of Rights1 and Rights2
}

# Paid service – phase 1 response
struct UMActuatePAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct UMActuatePAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights                # Status = Final, intersection of Rights1 and Rights2
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task um_actuate_import {
  input {
    ULocation        ulocation
    Array[Qualifier] qualifiers
    Rights           rights1
  }

  command <<<
    echo "UM‑Actuate: Import Service produces the Data of the scene at the U‑Location"
  >>>

  output {
    UMActuateImportResponse response = object {
      Status:  "Ack",
      Item:    object { payload: {} },
      Rights1: object { status: "Final" }
    }
  }
}

task um_actuate_locate {
  input {
    Item            item
    MLocation       mlocation
    SpatialAttitude spatial_attitude
  }

  command <<<
    echo "UM‑Actuate: Locate Service MM‑Adds the Item at the M‑Location with the Spatial Attitude"
  >>>

  output {
    UMActuateLocateResponse response = object {
      Status:  "Ack",
      Item:    object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task um_actuate_intersect_rights {
  input {
    Rights rights1
    Rights rights2
  }

  command <<<
    echo "UM‑Actuate: Rights = intersection of Rights1 and Rights2"
  >>>

  output {
    Rights rights = object { status: "Final" }
  }
}

task um_actuate_get_spm {
  input {
    UMActuatePARequestPay1 request
  }

  command <<<
    echo "UM‑Actuate produces SPM_2 with Transaction1"
  >>>

  output {
    UMActuatePAResponsePay1 response
  }
}

task um_actuate_transact {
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

task um_actuate_execute {
  input {
    UMActuatePARequestPay1 request
    UMActuatePARequestPay2 payment
  }

  command <<<
    echo "UM‑Actuate paid service: importing the scene and MM‑Adding the Item"
  >>>

  output {
    UMActuatePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow UMActuate_WF {

  input {
    Boolean is_free_service
    UMActuatePARequest        request_free
    UMActuatePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {

    call um_actuate_import {
      input:
        ulocation  = request_free.ULocation,
        qualifiers = request_free.Qualifiers,
        rights1    = request_free.Rights1
    }

    if (um_actuate_import.response.Status == "Ack") {

      call um_actuate_locate {
        input:
          item             = um_actuate_import.response.Item,
          mlocation        = request_free.MLocation,
          spatial_attitude = request_free.SpatialAttitude
      }

      if (um_actuate_locate.response.Status == "Ack") {
        call um_actuate_intersect_rights {
          input:
            rights1 = um_actuate_import.response.Rights1,
            rights2 = um_actuate_locate.response.Rights2
        }
      }
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call um_actuate_get_spm {
      input: request = request_pay1
    }

    if (um_actuate_get_spm.response.Status == "Ack") {

      call um_actuate_transact {
        input: spm_2 = um_actuate_get_spm.response.SPM_2
      }

      call um_actuate_execute {
        input:
          request = request_pay1,
          payment = object {
            SPM_3:        um_actuate_transact.spm_3,
            Transaction2: um_actuate_transact.transaction2
          }
      }
    }
  }

  output {
    UMActuatePAResponseFree free_response =
      if (is_free_service && defined(um_actuate_intersect_rights.rights))
      then object {
        Status: "Ack",
        Item:   um_actuate_locate.response.Item,
        Rights: um_actuate_intersect_rights.rights
      }
      else null

    UMActuatePAResponsePay2 paid_response =
      if (!is_free_service && defined(um_actuate_execute.response))
      then um_actuate_execute.response
      else null
  }
}
