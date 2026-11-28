############################################################
# Author — FULL WF‑CONSISTENT WDL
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

struct ProcessID {
  String id
}

struct Data {
  Object payload
}

struct Qualifier {
  Object payload
}

struct Item {
  Data      Data
  Qualifier Qualifier
  Rights    Rights
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct AuthorPARequest {
  ProcessID ProcessID
  Rights    Rights1            # Status = Model
}

# Paid service – phase 1 request
struct AuthorPARequestPay1 {
  ProcessID          ProcessID
  Rights             Rights1   # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct AuthorPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct AuthorPAResponseFree {
  String Status                # Ack | Err
  Item   Item
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct AuthorPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct AuthorPAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task author_free {
  input {
    AuthorPARequest request
  }

  command <<<
    echo "Author free service: providing authoring app and creating item"
  >>>

  output {
    AuthorPAResponseFree response = object {
      Status: "Ack",
      Item: object {
        Data:      object { payload: {} },
        Qualifier: object { payload: {} },
        Rights:    object { status: "Final" }
      },
      Rights2: object { status: "Final" }
    }
  }
}

task author_get_spm {
  input {
    AuthorPARequestPay1 request
  }

  command <<<
    echo "Author produces SPM_2 with Transaction1"
  >>>

  output {
    AuthorPAResponsePay1 response
  }
}

task author_transact {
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

task author_execute {
  input {
    AuthorPARequestPay2 request
  }

  command <<<
    echo "Author paid service: providing authoring app and creating item"
  >>>

  output {
    AuthorPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Author_WF {

  input {
    Boolean is_free_service
    AuthorPARequest        request_free
    AuthorPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call author_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call author_get_spm {
      input: request = request_pay1
    }

    if (author_get_spm.response.Status == "Ack") {

      call author_transact {
        input: spm_2 = author_get_spm.response.SPM_2
      }

      call author_execute {
        input:
          request = object {
            SPM_3:        author_transact.spm_3,
            Transaction2: author_transact.transaction2
          }
      }
    }
  }

  output {
    AuthorPAResponseFree free_response =
      if (is_free_service) then author_free.response else null

    AuthorPAResponsePay2 paid_response =
      if (!is_free_service && defined(author_execute.response))
      then author_execute.response
      else null
  }
}