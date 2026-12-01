############################################################
# Post — FULL WF‑CONSISTENT WDL
############################################################

############################################################
# CORE DATA STRUCTURES
############################################################

struct Rights {
  String status                      # Model | Final
}

struct Transaction {
  String transaction_id
  Int    value
  String currency
  String status                      # Model | Final
}

struct ServicePricingModel {
  String spm_id
  String status                      # Model | Final
  Transaction transaction
}

struct ServiceProviderLicence {
  String status                      # Model | Final
}

struct Asset {
  Object payload
}

############################################################
# REQUEST / RESPONSE OBJECTS
############################################################

# ---- Sender → Post ----

struct PostPARequest1 {
  ServicePricingModel    SPM_1        # Status = Model
  ServiceProviderLicence Licence1     # Status = Model
}

struct PostPAResponse1 {
  String Status                      # Ack | Err
  ServicePricingModel SPM_2           # Status = Model
  Transaction Transaction1            # Status = Model (Sender pre‑value)
}

struct PostPARequest2 {
  Asset                Asset2
  ServicePricingModel  SPM_3           # Status = Model
  Transaction          Transaction2    # Status = Final
  ServiceProviderLicence Licence2       # Status = Final
}

struct PostPAResponse2 {
  ServicePricingModel SPM_4             # Status = Final
}

# ---- Receiver → Post ----

struct PostPARequestR1 {
  ServicePricingModel  SPM_R1           # Status = Model
  Transaction          TransactionR1    # Status = Model
}

struct PostPAResponseR1 {
  String Status                        # Ack | Err
  ServicePricingModel SPM_R2            # Status = Model
}

struct PostPARequestR2 {
  ServicePricingModel  SPM_R3           # Status = Model
  Transaction          TransactionR2    # Status = Final
}

############################################################
# TASKS
############################################################

task post_review_sender {
  input {
    PostPARequest1 request
  }

  command <<<
    echo "Post Service reviews sender request"
  >>>

  output {
    PostPAResponse1 response
  }
}

task sender_transact_pre {
  input {
    Transaction transaction1
  }

  command <<<
    echo "Sender produces Transaction2 and transacts to Post Service"
  >>>

  output {
    Transaction transaction2
    ServicePricingModel spm_3
    ServiceProviderLicence licence2
    Asset asset2
  }
}

task post_operate {
  input {
    PostPARequest2 request
  }

  command <<<
    echo "Post Service operates per Service Provider Licence"
  >>>

  output {
    Boolean active = true
  }
}

task post_review_receiver {
  input {
    PostPARequestR1 request
  }

  command <<<
    echo "Post Service reviews receiver request"
  >>>

  output {
    PostPAResponseR1 response
  }
}

task receiver_transact {
  input {
    Transaction transactionR1
  }

  command <<<
    echo "Receiver produces TransactionR2 and transacts"
  >>>

  output {
    Transaction transactionR2
    Transaction transactionR3
    ServicePricingModel spm_r3
  }
}

task sender_finalize {
  input {
    Asset asset2
  }

  command <<<
    echo "Sender updates asset rights and settles payments"
  >>>

  output {
    Asset asset3
    ServicePricingModel spm_s1
  }
}

task post_finalize {
  input {
    Boolean active
  }

  command <<<
    echo "Post Service finalizes and stops operating"
  >>>

  output {
    PostPAResponse2 response
  }
}

############################################################
# FULL WORKFLOW
############################################################

workflow Post_WF {

  input {
    PostPARequest1 sender_request1
  }

  call post_review_sender {
    input: request = sender_request1
  }

  if (post_review_sender.response.Status == "Ack") {

    call sender_transact_pre {
      input: transaction1 = post_review_sender.response.Transaction1
    }

    call post_operate {
      input:
        request = object {
          Asset2:   sender_transact_pre.asset2,
          SPM_3:    sender_transact_pre.spm_3,
          Transaction2: sender_transact_pre.transaction2,
          Licence2: sender_transact_pre.licence2
        }
    }

    # Receiver loop (abstracted as single iteration)
    call post_review_receiver {
      input:
        request = object {
          SPM_R1: object {},
          TransactionR1: object {}
        }
    }

    if (post_review_receiver.response.Status == "Ack") {

      call receiver_transact {
        input: transactionR1 = object {}
      }

      call sender_finalize {
        input: asset2 = sender_transact_pre.asset2
      }
    }

    call post_finalize {
      input: active = post_operate.active
    }
  }

  output {
    PostPAResponse2 final_response = post_finalize.response
  }
}