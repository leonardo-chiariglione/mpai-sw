############################################################
# Register — FULL WF‑CONSISTENT WDL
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

struct PersonalData {
  Object payload
}

struct PersonalProfile {
  Object payload
}

struct AccountLevel {
  String level
}

struct User {
  Object payload
}

struct Persona {
  Object payload
}

struct Account {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Requests ----

# Free service request
struct RegisterPARequest {
  PersonalData PersonalData
  User         User
  Persona      Persona
  Rights       Rights1          # Status = Model
}

# Paid service – phase 1 request
struct RegisterPARequestPay1 {
  PersonalProfile     PersonalProfile
  AccountLevel        AccountLevel
  User                User
  Persona             Persona
  Rights              Rights1   # Status = Model
  ServicePricingModel SPM_1     # Status = Model
}

# Paid service – phase 2 request
struct RegisterPARequestPay2 {
  ServicePricingModel SPM_3         # Status = Model
  Transaction         Transaction2 # Status = Final
}

# ---- Responses ----

# Free service response
struct RegisterPAResponseFree {
  String Status                # Ack | Err
  Rights Rights2               # Status = Final
}

# Paid service – phase 1 response
struct RegisterPAResponsePay1 {
  String Status                # Ack | Err
  ServicePricingModel SPM_2    # Status = Model, contains Transaction1
  Array[String] EnabledEntities
}

# Paid service – final response
struct RegisterPAResponsePay2 {
  ServicePricingModel SPM_4    # Status = Model
  Account Account1
}

############################################################
# TASKS
############################################################

task register_free {
  input {
    RegisterPARequest request
  }

  command <<<
    echo "Register free service: identifying user and persona"
  >>>

  output {
    RegisterPAResponseFree response = object {
      Status:  "Ack",
      Rights2: object { status: "Final" }
    }
  }
}

task register_get_spm {
  input {
    RegisterPARequestPay1 request
  }

  command <<<
    echo "Register produces SPM_2 with Transaction1 and enabled entities"
  >>>

  output {
    RegisterPAResponsePay1 response
  }
}

task register_transact {
  input {
    ServicePricingModel spm_2
  }

  command <<<
    echo "Human produces Transaction2 and transacts"
  >>>

  output {
    Transaction transaction2
    ServicePricingModel spm_3
  }
}

task register_finalize {
  input {
    RegisterPARequestPay2 request
  }

  command <<<
    echo "Register finalizes paid registration and creates account"
  >>>

  output {
    RegisterPAResponsePay2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Register_WF {

  input {
    Boolean is_free_service
    RegisterPARequest        request_free
    RegisterPARequestPay1    request_pay1
  }

  # ---- FREE SERVICE PATH ----
  if (is_free_service) {
    call register_free {
      input: request = request_free
    }
  }

  # ---- PAID SERVICE PATH ----
  if (!is_free_service) {

    call register_get_spm {
      input: request = request_pay1
    }

    if (register_get_spm.response.Status == "Ack") {

      call register_transact {
        input: spm_2 = register_get_spm.response.SPM_2
      }

      call register_finalize {
        input:
          request = object {
            SPM_3:        register_transact.spm_3,
            Transaction2: register_transact.transaction2
          }
      }
    }
  }

  output {
    RegisterPAResponseFree free_response =
      if (is_free_service) then register_free.response else null

    RegisterPAResponsePay2 paid_response =
      if (!is_free_service && defined(register_finalize.response))
      then register_finalize.response
      else null
  }
}