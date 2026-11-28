############################################################
# Discover — FULL WF‑CONSISTENT WDL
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

struct Discovery {
  Object payload
}

struct Data {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct DiscoverPARequest {
  Discovery Discovery
  Rights    Rights1            # Status = Model
}

# Paid service – phase 1 request
struct DiscoverPARequestPay1 {
  Discovery          Discovery
  Rights             Rights1   # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct DiscoverPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct DiscoverPAResponseFree {
  String Status                # Ack | Err
  Data   Data
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct DiscoverPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct DiscoverPAResponsePay2 {
  String Status                # Ack
  Data   Data
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task discover_free {
  input {
    DiscoverPARequest request
  }

  command <<<
    echo "Discover free service: producing requested data"
  >>>

  output {
    DiscoverPAResponseFree response = object {
      Status:  "Ack",
      Data:    object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task discover_get_spm {
  input {
    DiscoverPARequestPay1 request
  }

  command <<<
    echo "Discover produces SPM_2 with Transaction1"
  >>>

  output {
    DiscoverPAResponsePay1 response
  }
}

task discover_transact {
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

task discover_execute {
  input {
    DiscoverPARequestPay2 request
  }

  command <<<
    echo "Discover paid service: producing requested data"
  >>>

  output {
    DiscoverPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Discover_WF {

  input {
    Boolean is_free_service
    DiscoverPARequest        request_free
    DiscoverPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call discover_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call discover_get_spm {
      input: request = request_pay1
    }

    if (discover_get_spm.response.Status == "Ack") {

      call discover_transact {
        input: spm_2 = discover_get_spm.response.SPM_2
      }

      call discover_execute {
        input:
          request = object {
            SPM_3:        discover_transact.spm_3,
            Transaction2: discover_transact.transaction2
          }
      }
    }
  }

  output {
    DiscoverPAResponseFree free_response =
      if (is_free_service) then discover_free.response else null

    DiscoverPAResponsePay2 paid_response =
      if (!is_free_service && defined(discover_execute.response))
      then discover_execute.response
      else null
  }
}