############################################################
# Property Change — FULL WF‑CONSISTENT WDL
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

struct PropertiesToBeChanged {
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
struct PropertyChangePARequest {
  PropertiesToBeChanged Properties
  Rights                Rights1     # Status = Model
}

# Paid service – phase 1 request
struct PropertyChangePARequestPay1 {
  PropertiesToBeChanged Properties
  Rights                Rights1     # Status = Model
  ServicePricingModel   SPM_1        # Status = Model
}

# Paid service – phase 2 request
struct PropertyChangePARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct PropertyChangePAResponseFree {
  String Status                  # Ack | Err
  Rights Rights2                 # Status = Final
}

# Paid service – phase 1 response
struct PropertyChangePAResponsePay1 {
  String Status                  # Ack | Err
  ServicePricingModel SPM_2      # Status = Model, contains Transaction1
}

# Paid service – final response
struct PropertyChangePAResponsePay2 {
  String Status                  # Ack
  Item   Item                    # Property‑changed Item
  Rights Rights2                 # Status = Final
  ServicePricingModel SPM_4      # Status = Final
}

############################################################
# TASKS
############################################################

task property_change_free {
  input {
    PropertyChangePARequest request
  }

  command <<<
    echo "Property Change free service: changing item properties"
  >>>

  output {
    PropertyChangePAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task property_change_get_spm {
  input {
    PropertyChangePARequestPay1 request
  }

  command <<<
    echo "Property Change produces SPM_2 with Transaction1"
  >>>

  output {
    PropertyChangePAResponsePay1 response
  }
}

task property_change_transact {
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

task property_change_execute {
  input {
    PropertyChangePARequestPay2 request
  }

  command <<<
    echo "Property Change paid service: changing item properties"
  >>>

  output {
    PropertyChangePAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow PropertyChange_WF {

  input {
    Boolean is_free_service
    PropertyChangePARequest        request_free
    PropertyChangePARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call property_change_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call property_change_get_spm {
      input: request = request_pay1
    }

    if (property_change_get_spm.response.Status == "Ack") {

      call property_change_transact {
        input: spm_2 = property_change_get_spm.response.SPM_2
      }

      call property_change_execute {
        input:
          request = object {
            SPM_3:        property_change_transact.spm_3,
            Transaction2: property_change_transact.transaction2
          }
      }
    }
  }

  output {
    PropertyChangePAResponseFree free_response =
      if (is_free_service) then property_change_free.response else null

    PropertyChangePAResponsePay2 paid_response =
      if (!is_free_service && defined(property_change_execute.response))
      then property_change_execute.response
      else null
  }
}