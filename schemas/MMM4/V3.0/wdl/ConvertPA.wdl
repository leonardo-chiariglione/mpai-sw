############################################################
# ############################################################
# Convert — FULL WF‑CONSISTENT WDL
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

struct Qualifier {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct ConvertPARequest {
  Item      Item
  Qualifier Qualifier
  Rights    Rights1            # Status = Model
}

# Paid service – phase 1 request
struct ConvertPARequestPay1 {
  Item                Item
  Qualifier           Qualifier
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct ConvertPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct ConvertPAResponseFree {
  String Status                # Ack | Err
  Item   Item
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct ConvertPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct ConvertPAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task convert_free {
  input {
    ConvertPARequest request
  }

  command <<<
    echo "Convert free service: converting item"
  >>>

  output {
    ConvertPAResponseFree response = object {
      Status:  "Ack",
      Item:    object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task convert_get_spm {
  input {
    ConvertPARequestPay1 request
  }

  command <<<
    echo "Convert produces SPM_2 with Transaction1"
  >>>

  output {
    ConvertPAResponsePay1 response
  }
}

task convert_transact {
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

task convert_execute {
  input {
    ConvertPARequestPay2 request
  }

  command <<<
    echo "Convert paid service: converting item"
  >>>

  output {
    ConvertPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Convert_WF {

  input {
    Boolean is_free_service
    ConvertPARequest        request_free
    ConvertPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call convert_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call convert_get_spm {
      input: request = request_pay1
    }

    if (convert_get_spm.response.Status == "Ack") {

      call convert_transact {
        input: spm_2 = convert_get_spm.response.SPM_2
      }

      call convert_execute {
        input:
          request = object {
            SPM_3:        convert_transact.spm_3,
            Transaction2: convert_transact.transaction2
          }
      }
    }
  }

  output {
    ConvertPAResponseFree free_response =
      if (is_free_service) then convert_free.response else null

    ConvertPAResponsePay2 paid_response =
      if (!is_free_service && defined(convert_execute.response))
      then convert_execute.response
      else null
  }
} — FULL WF‑CONSISTENT WDL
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

struct Qualifier {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct ConvertPARequest {
  Item      Item
  Qualifier Qualifier
  Rights    Rights1            # Status = Model
}

# Paid service – phase 1 request
struct ConvertPARequestPay1 {
  Item                Item
  Qualifier           Qualifier
  Rights              Rights1  # Status = Model
  ServicePricingModel SPM_1    # Status = Model
}

# Paid service – phase 2 request
struct ConvertPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct ConvertPAResponseFree {
  String Status                # Ack | Err
  Item   Item
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct ConvertPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
}

# Paid service – final response
struct ConvertPAResponsePay2 {
  String Status                # Ack
  Item   Item
  Rights Rights2               # Status = Final
  ServicePricingModel SPM_4    # Status = Final
}

############################################################
# TASKS
############################################################

task convert_free {
  input {
    ConvertPARequest request
  }

  command <<<
    echo "Convert free service: converting item"
  >>>

  output {
    ConvertPAResponseFree response = object {
      Status:  "Ack",
      Item:    object { payload: {} },
      Rights2: object { status: "Final" }
    }
  }
}

task convert_get_spm {
  input {
    ConvertPARequestPay1 request
  }

  command <<<
    echo "Convert produces SPM_2 with Transaction1"
  >>>

  output {
    ConvertPAResponsePay1 response
  }
}

task convert_transact {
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

task convert_execute {
  input {
    ConvertPARequestPay2 request
  }

  command <<<
    echo "Convert paid service: converting item"
  >>>

  output {
    ConvertPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Convert_WF {

  input {
    Boolean is_free_service
    ConvertPARequest        request_free
    ConvertPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call convert_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call convert_get_spm {
      input: request = request_pay1
    }

    if (convert_get_spm.response.Status == "Ack") {

      call convert_transact {
        input: spm_2 = convert_get_spm.response.SPM_2
      }

      call convert_execute {
        input:
          request = object {
            SPM_3:        convert_transact.spm_3,
            Transaction2: convert_transact.transaction2
          }
      }
    }
  }

  output {
    ConvertPAResponseFree free_response =
      if (is_free_service) then convert_free.response else null

    ConvertPAResponsePay2 paid_response =
      if (!is_free_service && defined(convert_execute.response))
      then convert_execute.response
      else null
  }
}