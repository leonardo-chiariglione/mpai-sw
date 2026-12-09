r"""The ontology of MPAI-PTF V1.0 (2026-11-29; request: "do the same with PTF V1.0, but pay attention to what you have already done in AIF concerning security").

One list of elements gives the OWL file - ptf.owl in RDF/XML, ptf.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.
Built as the ontologies of MPAI-AIF V3.0, AIH-HSP V1.1 and CUI-CPP V2.1.

MPAI-PTF V1.0 references MPAI-AIF V3.0 normatively, and the ontology of MPAI-AIF V3.0 already specifies concepts of security: Hashing, Encryption (Symmetric,
Asymmetric), Key Management, Attestation Service, Authentication Methods, Trust Authority, Zero Trust, the Basic and Secure Profiles, Controller, Bout. One owner for each
concept (M3333): this ontology imports that of MPAI-AIF V3.0 and uses its elements - a PTF hash algorithm is a kind of aif:Hashing, a PTF Trust Operation that admits a
Controller is about aif:Controller, a Bout is aif:Bout - and defines only what is MPAI-PTF's. Where the two Standards name the same thing differently, or one name means two
things (Signature), the ontology says so (skos:closeMatch, skos:relatedMatch) and the chapter's last table lists it; neither Standard's pages or schemas are changed.

    python ontologies/PTF/V1.0/make_ptf_ontology.py      -> beside it: ptf.owl, ptf.ttl and ptf-ontology.html (the chapter's content)
"""
import html, os, re

HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/PTF/V1.0/ptf#'
AIF = HOST + '/AIF/V3.0/aif#'
WEB = 'https://mpai.community/standards/mpai-ptf/v1-0/'
DEF, DT = WEB + 'definitions/', WEB + 'data-types/'
SAT, SET, STT, TOT, CIR = (DT + s + '/' for s in ('security-algorithm-taxonomy', 'security-evidence-taxonomy', 'security-technology-taxonomy', 'trust-operation-taxonomy', 'cryptographic-instance-role-taxonomy'))
SCH = 'https://services.mpai.community/schemas/PTF/V1.0/data/'
AIFWEB = 'https://mpai.community/standards/mpai-aif/v3-0/'
CHOICE = 'MPAI choice'

def page(slug): return DT + slug + '/'
def ref(x): return x if x.startswith('http') else (AIF + x[4:] if x.startswith('aif:') else BASE + x)

# ---- classes: (id, name, parents, definition, source, holder, notation, matches)  parents: ptf ids or 'aif:<id>'; matches: [(skos property, 'aif:<id>' or IRI)]
CLASSES = [
    ('ProcessInstance', 'Process Instance', [], 'An executable entity performing data processing or AI-based functions whose identity, credentials, and evidence can be verified according to MPAI-PTF; it identifies either an AIM Instance or a Process.', DEF, SCH + 'ProcessInstance.json', 'PTF-PRI', [('relatedMatch', 'aif:AIMImplementation')]),
    ('Credential', 'Credential', [], 'A signed object a Trust Operation validates: a Cryptographic Instance Identity, an Instance Credential or a Process Lifecycle Credential.', CHOICE + ': the common class of the three credentials the Trust Operation Taxonomy names ("ValidateCredential: a credential such as CII, InstanceCredential, or PLC")', None, None, []),
    ('CryptographicInstanceIdentity', 'Cryptographic Instance Identity', ['Credential'], 'A structured representation of the cryptographic identity of a Process Instance, including its public key and associated metadata.', DEF, SCH + 'CryptographicInstanceIdentity.json', 'PTF-CII', []),
    ('InstanceCredential', 'Instance Credential', ['Credential'], "A signed object binding a Process Instance's Cryptographic Instance Identity to a Trust Anchor, asserting identity and validity for a defined time period.", DEF, SCH + 'InstanceCredential.json', 'PTF-ICD', []),
    ('ProcessLifecycleCredential', 'Process Lifecycle Credential', ['Credential'], 'A credential that records and attests to the lifecycle state of a specific Process Instance (e.g., Created, Running, Terminated), with issuer, validity, optional supporting evidence, and a digital signature.', page('process-lifecycle-credential'), SCH + 'ProcessLifecycleCredential.json', 'PTF-PLC', []),
    ('Entitlement', 'Entitlement', [], 'An identifier of what the Issuer of an Instance Credential entitles its Subject to do, defined by the standard that uses it (for instance MPAI-CAV-TEC: the right to send an Ambulance or a Police alert).', page('instance-credential'), SCH + 'InstanceCredential.json#/properties/Entitlements', None, []),
    ('TrustAnchor', 'Trust Anchor', [], 'An entity whose public key is trusted to issue or validate Instance Credentials. Trust Anchors form the root of trust in MPAI-PTF.', DEF, SCH + 'TrustAnchor.json', 'PTF-TRA', [('closeMatch', 'aif:TrustAuthority')]),
    ('AttestationEvidence', 'Attestation Evidence', [], 'Information describing the state, configuration, or behaviour of a Process Instance, used to support trust decisions; a typed collection of Evidence Items.', DEF, SCH + 'AttestationEvidence.json', 'PTF-AEV', [('relatedMatch', 'aif:AttestationService')]),
    ('EvidenceItem', 'Evidence Item', [], 'A single element of Attestation Evidence, identified by a type defined in the Security Evidence Taxonomy.', DEF, SCH + 'AttestationEvidence.json', None, []),
    ('PolicyBinding', 'Policy Binding', [], 'A structured set of requirements defining the trust conditions that a Process Instance must satisfy, including required algorithms, evidence types, attributes, and trust anchors.', DEF, SCH + 'PolicyBinding.json', 'PTF-PBD', []),
    ('Profile', 'Profile', [], 'A subset of MPAI-PTF functionality defining specific requirements for trust establishment in particular environments.', DEF, SCH + 'Profile.json', 'PTF-PRO', []),
    ('BasicProfile', 'Basic Profile', ['Profile'], 'A Profile of MPAI-PTF specifying the minimum set of identity, credential, and evidence structures required for interoperable trust establishment.', DEF, None, None, [('closeMatch', 'aif:Basic')]),
    ('SecurityProfile', 'Security Profile', ['Profile'], 'A Profile extending the Basic Profile with additional requirements for attestation, evidence freshness, and policy-driven verification.', DEF, None, None, [('closeMatch', 'aif:Secure')]),
    ('ProfileType', 'Profile Type', [], 'The kind of a Profile: Deployment, Capability, Verification or Policy Profile.', page('profile'), SCH + 'Profile.json', None, []),
    ('InteroperabilityLevel', 'Interoperability Level', [], 'A level indicating the degree to which a Process Instance or trust component conforms to MPAI-PTF and, where applicable, to MPAI Application Standards.', DEF, None, None, []),
    ('MutualAuthentication', 'Mutual Authentication', [], "A trust establishment process in which two Process Instances independently verify each other's identity, credentials, and evidence.", DEF, None, None, [('relatedMatch', 'aif:AuthenticationService')]),
    ('TrustProtocol', 'Trust Protocol', [], 'The set of messages and procedures enabling Process Instances to exchange identity, credentials, evidence, and trust decisions.', DEF, None, None, []),
    ('TrustMessage', 'Trust Message', [], 'A signed, structured communication exchanged between entities participating in the MPAI-PTF Trust Framework: a Trust Request or a Trust Response.', page('trust-message'), SCH + 'TrustMessage.json', 'PTF-MSG', []),
    ('TrustRequest', 'Trust Request', ['TrustMessage'], 'A message sent by a Process Instance containing its identity, credentials, and evidence for evaluation by another Process Instance.', DEF, SCH + 'TrustMessage.json', None, []),
    ('TrustResponse', 'Trust Response', ['TrustMessage'], "A message containing the result of evaluating a Trust Request, including acceptance, rejection, or conditional trust, and optionally the responder's identity and credentials.", DEF, SCH + 'TrustMessage.json', None, []),
    ('VerificationPipeline', 'Verification Pipeline', [], 'The ordered set of procedures used to validate identity, credentials, evidence, and policy compliance to derive a Trust Decision.', DEF, None, None, []),
    ('TrustDecision', 'Trust Decision', [], "The outcome of the Verification Pipeline applied to a Trust Request, indicating whether the requester satisfies the responder's Policy Binding.", DEF, None, None, []),
    ('TrustOperation', 'Trust Operation', [], 'A structured description of an action performed within the MPAI-PTF Trust Framework that affects trust establishment, verification, or lifecycle management: what occurred, who performed it, when, on what object, and with what outcome.', page('trust-operation'), SCH + 'TrustOperation.json', 'PTF-TRO', []),
    ('FullTrustEnvironment', 'Full-Trust Environment', [], 'An environment in which no Process Instance is implicitly trusted; all trust must be established out-of-band through verification of identity, credentials, evidence, and policy.', DEF, None, None, [('closeMatch', 'aif:ZeroTrust')]),
    ('FullTrustOperation', 'Full-Trust Operation', [], 'Operation happening in a Full-Trust Environment.', DEF, None, None, []),
    ('Security', 'Security', [], 'A set of metadata and cryptographic parameters that ensure the identity, secure transmission, integrity, encryption and timestamps of Data exchanged between AIF components (Modules or AIMs).', page('security'), SCH + 'Security.json', 'PTF-SEC', [('relatedMatch', 'aif:SecurityAbstractionLayer')]),
    ('DataExchangeMetadata', 'Data Exchange Metadata', [], 'Information related to a data instance - provenance, annotations, authorisations, legal status, security - associated with data exchanged between Process Instances after trust has been established; it does not participate in trust establishment.', page('data-exchange-metadata'), SCH + 'DataExchangeMetadata.json', 'PTF-DEM', []),
    ('ErrorCode', 'Error Code', [], 'An error condition occurring during the execution of PTF components, including trust establishment, verification, and data processing.', page('error-code'), SCH + 'ErrorCode.json', 'PTF-ERR', []),
    # the taxonomies as classes of values
    ('SecurityAlgorithm', 'Security Algorithm', [], 'A cryptographic algorithm permitted for use in MPAI-PTF, referenced by a stable identifier of the Security Algorithm Taxonomy.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json', 'PTF-SAT', []),
    ('HashAlgorithm', 'Hash Algorithm', ['SecurityAlgorithm', 'aif:Hashing'], 'An allowed hash algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/Hash', 'Hash', []),
    ('SignatureAlgorithm', 'Signature Algorithm', ['SecurityAlgorithm'], 'An allowed digital signature algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/Signature', 'Signature', []),
    ('MACAlgorithm', 'MAC Algorithm', ['SecurityAlgorithm'], 'An allowed message authentication code algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/MAC', 'MAC', []),
    ('EncryptionAlgorithm', 'Encryption Algorithm', ['SecurityAlgorithm', 'aif:SymmetricEncryption'], 'An allowed symmetric encryption algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/Encryption', 'Encryption', []),
    ('AEADAlgorithm', 'AEAD Algorithm', ['SecurityAlgorithm', 'aif:SymmetricEncryption'], 'An allowed authenticated-encryption-with-associated-data algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/AEAD', 'AEAD', []),
    ('KeyExchangeAlgorithm', 'Key Exchange Algorithm', ['SecurityAlgorithm', 'aif:KeyManagement'], 'An allowed key-exchange or key-agreement algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/KeyExchange', 'KeyExchange', []),
    ('HybridAlgorithm', 'Hybrid Algorithm', ['SecurityAlgorithm'], 'An allowed hybrid classical + post-quantum algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/Hybrid', 'Hybrid', []),
    ('SecurityTechnology', 'Security Technology', [], 'A class of security technology used within the MPAI-PTF Trust Framework, independent of specific algorithms or implementations; the parent classification layer of the Security Algorithms.', STT, SCH + 'SecurityTechnologyTaxonomy.json', 'PTF-STT', []),
    ('EvidenceType', 'Evidence Type', [], 'A type of evidence supplied by AIMs and Processes during trust establishment and verification, identified by the Security Evidence Taxonomy.', SET, SCH + 'SecurityEvidenceTaxonomy.json', 'PTF-SET', []),
    ('CryptographicInstanceRole', 'Cryptographic Instance Role', [], 'A role that a Cryptographic Instance Identity may perform within the MPAI-PTF Trust Framework.', CIR, SCH + 'CryptographicInstanceRoleTaxonomy.json', 'PTF-CIR', []),
    ('TrustOperationType', 'Trust Operation Type', [], 'A trust-related operation that may be performed within the MPAI-PTF Trust Framework.', TOT, SCH + 'TrustOperationTaxonomy.json', 'PTF-TOT', []),
]
TECH = [   # (key in the schema, label on the page, name, definition, [(value, definition, uses algorithm ids, matches)])
    ('Identity', 'IdentityTechnologies', 'Identity Technology', 'Technologies used to establish or verify identity.', [
        ('PKI-X509', 'X.509 Public Key Infrastructure identity.', [], []), ('DID-W3C', 'W3C Decentralized Identifier identity.', [], []),
        ('VerifiableCredentials', 'W3C Verifiable Credentials for identity claims.', [], []), ('SPIFFE', 'SPIFFE identity framework.', [], []),
        ('TPM-Identity', 'TPM-backed hardware identity.', [], []), ('SecureEnclave-Identity', 'Identity derived from hardware secure enclave.', [], []),
        ('WebAuthn-FIDO2', 'WebAuthn/FIDO2 identity authentication.', [], []), ('PSK-Identity', 'Pre-shared key identity method.', [], []),
        ('Custom', 'Implementation-specific identity technology.', [], [])]),
    ('Authentication', 'AuthenticationTechnologies', 'Authentication Technology', 'Technologies used to authenticate an entity.', [
        ('mTLS', 'Mutual TLS authentication.', [], [('relatedMatch', 'aif:CertificateBasedAuthentication')]), ('OAuth2', 'OAuth 2.0 authentication.', [], [('relatedMatch', 'aif:TokenAuthentication')]),
        ('OpenID-Connect', 'OpenID Connect authentication.', [], [('relatedMatch', 'aif:TokenAuthentication')]), ('JWT-JWS', 'Authentication via signed JWT/JWS tokens.', [], [('relatedMatch', 'aif:TokenAuthentication')]),
        ('Kerberos', 'Kerberos ticket-based authentication.', [], [('relatedMatch', 'aif:TokenAuthentication')]), ('SASL', 'SASL authentication mechanisms.', [], []),
        ('HardwareSecurityKeys', 'Hardware key-based authentication (e.g., FIDO/U2F keys).', [], []), ('TPM-Attestation', 'TPM-based authentication via attestation.', [], []),
        ('TEE-Attestation', 'Trusted Execution Environment attestation authentication.', [], []), ('Custom', 'Implementation-specific authentication technology.', [], [])]),
    ('Authorization', 'AuthorizationTechnologies', 'Authorization Technology', 'Technologies used to express or enforce authorization.', [
        ('OAuth2-Scopes', 'OAuth 2.0 scope-based authorization.', [], []), ('OPA-Rego', 'Authorization policies defined in OPA Rego.', [], []), ('XACML', 'XACML authorization framework.', [], []),
        ('RBAC', 'Role-Based Access Control.', [], []), ('ABAC', 'Attribute-Based Access Control.', [], []), ('PBAC', 'Policy-Based Access Control.', [], []),
        ('Microsegmentation', 'Authorization via microsegmented network boundaries.', [], []), ('ServiceMesh-Authorization', 'Service mesh-enforced authorization.', [], []),
        ('Custom', 'Implementation-specific authorization technology.', [], [])]),
    ('Integrity', 'IntegrityTechnologies', 'Integrity Technology', 'Technologies providing data or message integrity.', [
        ('SHA-256', 'SHA-256 hashing for integrity.', ['HashSha256'], []), ('SHA-384', 'SHA-384 hashing for integrity.', ['HashSha384'], []), ('SHA-512', 'SHA-512 hashing for integrity.', ['HashSha512'], []),
        ('BLAKE3', 'BLAKE3 hashing for integrity.', ['HashBlake3'], []), ('HMAC', 'Hash-based Message Authentication Code.', ['MacHmacSha256', 'MacHmacSha384'], []),
        ('RSA-PSS', 'RSA-PSS signature for integrity.', ['SigRsaPssSha256', 'SigRsaPssSha384'], []), ('ECDSA-P256', 'ECDSA P-256 signature for integrity.', ['SigEcdsaP256Sha256'], []),
        ('Ed25519', 'Ed25519 signature for integrity.', ['SigEd25519'], []), ('MerkleTree', 'Merkle tree-based integrity checking.', [], []),
        ('AEAD-Integrity', 'Integrity from AEAD authenticated encryption.', ['AeadAes256Gcm', 'AeadChacha20Poly1305'], []), ('Custom', 'Implementation-specific integrity method.', [], [])]),
    ('Confidentiality', 'ConfidentialityTechnologies', 'Confidentiality Technology', 'Technologies providing confidentiality protection.', [
        ('TLS-1.3', 'TLS 1.3 protocol for confidentiality.', [], []), ('mTLS', 'Mutual TLS with confidentiality.', [], []), ('AES-256-GCM', 'AES-256-GCM authenticated encryption.', ['AeadAes256Gcm'], []),
        ('ChaCha20-Poly1305', 'ChaCha20-Poly1305 authenticated encryption.', ['AeadChacha20Poly1305'], []), ('RSA-OAEP', 'RSA-OAEP encryption.', [], [('relatedMatch', 'aif:AsymmetricEncryption')]),
        ('EndToEndEncryption', 'End-to-end encrypted communication.', [], []), ('TEE-ConfidentialCompute', 'Confidential computing inside a TEE.', [], []),
        ('HomomorphicEncryption', 'Confidential computation via homomorphic encryption.', [], []), ('SMPC', 'Secure multiparty computation.', [], []),
        ('Custom', 'Implementation-specific confidentiality mechanism.', [], [])]),
    ('FreshnessReplayProtection', 'FreshnessReplayProtectionTech', 'Freshness and Replay Protection Technology', 'Technologies preventing replay attacks and ensuring freshness.', [
        ('Nonces', 'Replay protection via nonces.', [], []), ('Timestamps', 'Replay protection via timestamps.', [], []), ('MonotonicCounters', 'Replay protection with monotonic counters.', [], []),
        ('SequenceNumbers', 'Replay protection via sequence numbers.', [], []), ('AntiReplayWindows', 'Replay protection via sliding windows.', [], []),
        ('ChannelBinding', 'Replay protection via binding data to the channel.', [], []), ('Custom', 'Implementation-specific replay protection technology.', [], [])]),
    ('Attestation', 'AttestationTechnologies', 'Attestation Technology', 'Technologies providing attestation of execution environment or system state.', [
        ('TPM-RemoteAttestation', 'TPM remote attestation.', [], [('relatedMatch', 'aif:AttestationService')]), ('TEE-SGX-Attestation', 'Intel SGX attestation.', [], [('relatedMatch', 'aif:AttestationService')]),
        ('TEE-SEV-Attestation', 'AMD SEV attestation.', [], [('relatedMatch', 'aif:AttestationService')]), ('TEE-TrustZone-Attestation', 'ARM TrustZone attestation.', [], [('relatedMatch', 'aif:AttestationService')]),
        ('RuntimeIntegrityChecks', 'Runtime integrity verification mechanisms.', [], []), ('RemoteMeasurementProtocols', 'Remote measurement-based integrity and attestation protocols.', [], []),
        ('Custom', 'Implementation-specific attestation technology.', [], [])]),
    ('Auditability', 'AuditabilityTechnologies', 'Auditability Technology', 'Technologies supporting tamper-evident auditability.', [
        ('TamperEvidentLogs', 'Logs designed to show tampering.', [], []), ('WORM-Storage', 'Write-Once-Read-Many immutable storage.', [], []), ('SignedLogging-RFC5848', 'Signed syslog messages (RFC 5848).', [], []),
        ('BlockchainLogging', 'Audit logging anchored in blockchains.', [], []), ('HashChainedLogs', 'Audit logs linked by cryptographic hashes.', [], []),
        ('SIEM', 'Security Information and Event Management systems.', [], []), ('ForensicTimestamping', 'Trusted forensic timestamping.', [], []), ('Custom', 'Implementation-specific auditability technology.', [], [])]),
    ('InfrastructureAbstraction', 'InfrastructureAbstractionTech', 'Infrastructure Abstraction Technology', 'Technologies abstracting or isolating infrastructure environments.', [
        ('VM-Isolation', 'Virtual machine isolation.', [], []), ('ContainerIsolation', 'Container-level isolation.', [], []), ('ServiceMesh', 'Service mesh network abstraction.', [], []),
        ('MicroVM', 'Lightweight micro-virtual machines.', [], []), ('TEE', 'Trusted Execution Environments.', [], []), ('HypervisorIsolation', 'Hypervisor isolation.', [], []),
        ('Custom', 'Implementation-specific infrastructure abstraction technology.', [], [])]),
]
def cid(s): return re.sub(r'[^A-Za-z0-9]', '', ' '.join(w[:1].upper() + w[1:].lower() if w.isupper() or w.isdigit() or len(w) <= 4 else w[:1].upper() + w[1:] for w in re.split(r'[-\s/.]+', s)))
for key, label, name, d, values in TECH:
    CLASSES.append((cid(name).replace('And', ''), name, ['SecurityTechnology'], d, STT, SCH + f'SecurityTechnologyTaxonomy.json#/properties/{key}', key, []))

# ---- relations: (id, name, domain, range, definition, source, holder)   domain/range: ptf ids or 'aif:<id>'
RELATIONS = [
    ('hasEntitlement', 'has Entitlement', 'InstanceCredential', 'Entitlement', 'An Instance Credential may list the Entitlements the Issuer grants to its Subject. A verifier accepts an Entitlement only if the Signature verifies and the Issuer is a Trust Anchor whose Policies list it.', page('instance-credential'), SCH + 'InstanceCredential.json#/properties/Entitlements'),
    ('allowsEntitlement', 'allows Entitlement', 'TrustAnchor', 'Entitlement', 'A Trust Anchor lists in the AllowedEntitlements of its Policies the Entitlements it may grant in the Instance Credentials it issues.', page('trust-anchor'), SCH + 'TrustAnchor.json'),
    ('hasIdentity', 'has identity', 'ProcessInstance', 'CryptographicInstanceIdentity', 'A Process Instance has a Cryptographic Instance Identity: its public key and associated metadata.', DEF, SCH + 'CryptographicInstanceIdentity.json'),
    ('bindsIdentity', 'binds', 'InstanceCredential', 'CryptographicInstanceIdentity', "An Instance Credential binds a Process Instance's Cryptographic Instance Identity to a Trust Anchor.", DEF, SCH + 'InstanceCredential.json'),
    ('issuedBy', 'is issued by', 'InstanceCredential', 'TrustAnchor', 'An Instance Credential is issued by a Trust Anchor, whose public key is trusted to issue it.', DEF, SCH + 'InstanceCredential.json'),
    ('recordsLifecycleOf', 'records the lifecycle of', 'ProcessLifecycleCredential', 'ProcessInstance', 'A Process Lifecycle Credential records the lifecycle state of a Process Instance.', page('process-lifecycle-credential'), SCH + 'ProcessLifecycleCredential.json'),
    ('describesInstance', 'describes', 'AttestationEvidence', 'ProcessInstance', 'Attestation Evidence describes the state, configuration, or behaviour of a Process Instance.', DEF, SCH + 'AttestationEvidence.json'),
    ('hasItem', 'has Evidence Item', 'AttestationEvidence', 'EvidenceItem', 'Attestation Evidence is a collection of Evidence Items.', page('attestation-evidence'), SCH + 'AttestationEvidence.json'),
    ('ofEvidenceType', 'is of type', 'EvidenceItem', 'EvidenceType', 'An Evidence Item is identified by a type of the Security Evidence Taxonomy.', DEF, SCH + 'AttestationEvidence.json'),
    ('hasRole', 'has role', 'CryptographicInstanceIdentity', 'CryptographicInstanceRole', 'A Cryptographic Instance Identity performs roles in trust, security and attestation operations.', CIR, SCH + 'CryptographicInstanceIdentity.json'),
    ('usesAlgorithm', 'uses algorithm', 'CryptographicInstanceIdentity', 'SecurityAlgorithm', 'A Cryptographic Instance Identity, an Instance Credential or Attestation Evidence declares the algorithms it uses.', SAT, SCH + 'CryptographicInstanceIdentity.json'),
    ('requiresAlgorithm', 'requires algorithm', 'PolicyBinding', 'SecurityAlgorithm', 'A Policy Binding (and a Profile) declares the algorithms it requires.', SAT, SCH + 'PolicyBinding.json'),
    ('requiresEvidence', 'requires evidence', 'PolicyBinding', 'EvidenceType', 'A Policy Binding (and a Profile) declares the evidence types it requires.', SET, SCH + 'PolicyBinding.json'),
    ('requiresAnchor', 'requires Trust Anchor', 'PolicyBinding', 'TrustAnchor', 'A Policy Binding names the Trust Anchors it accepts.', DEF, SCH + 'PolicyBinding.json'),
    ('bindsPolicyTo', 'binds a policy to', 'PolicyBinding', 'ProcessInstance', 'A Policy Binding binds a policy to an AIM Instance, a Process Instance or an Instance Credential.', page('policy-binding'), SCH + 'PolicyBinding.json'),
    ('hasProfileType', 'is of type', 'Profile', 'ProfileType', 'A Profile is a Deployment, Capability, Verification or Policy Profile.', page('profile'), SCH + 'Profile.json'),
    ('extendsProfile', 'extends', 'SecurityProfile', 'BasicProfile', 'The Security Profile extends the Basic Profile.', DEF, None),
    ('carries', 'carries', 'TrustRequest', 'Credential', 'A Trust Request contains the identity, credentials, and evidence of the requester.', DEF, SCH + 'TrustMessage.json'),
    ('carriesEvidence', 'carries evidence', 'TrustRequest', 'AttestationEvidence', 'A Trust Request contains the evidence of the requester.', DEF, SCH + 'TrustMessage.json'),
    ('answers', 'answers', 'TrustResponse', 'TrustRequest', 'A Trust Response contains the result of evaluating a Trust Request.', DEF, SCH + 'TrustMessage.json'),
    ('derives', 'derives', 'VerificationPipeline', 'TrustDecision', 'The Verification Pipeline validates identity, credentials, evidence, and policy compliance to derive a Trust Decision.', DEF, None),
    ('against', 'is taken against', 'TrustDecision', 'PolicyBinding', "A Trust Decision says whether the requester satisfies the responder's Policy Binding.", DEF, None),
    ('ofOperationType', 'is of type', 'TrustOperation', 'TrustOperationType', 'A Trust Operation is of one of the types of the Trust Operation Taxonomy.', TOT, SCH + 'TrustOperation.json'),
    ('groupsAlgorithm', 'groups', 'SecurityTechnology', 'SecurityAlgorithm', 'A Security Technology is the parent class of the Security Algorithms that implement it.', STT, SCH + 'SecurityTechnologyTaxonomy.json'),
    ('protects', 'protects', 'Security', 'DataExchangeMetadata', 'Security ensures the identity, secure transmission, integrity, encryption and timestamps of Data exchanged after trust is established.', page('security'), SCH + 'Security.json'),
    ('inEnvironment', 'happens in', 'FullTrustOperation', 'FullTrustEnvironment', 'A Full-Trust Operation happens in a Full-Trust Environment.', DEF, None),
    ('protectsBout', 'is protected by the Verification Pipeline', 'aif:Bout', 'VerificationPipeline', 'A Bout is a Data Exchange, protected as the Verification Pipeline specifies; it may be given by the holder of an Instance Credential issued by the receiving Controller.', DEF, None),
]

# ---- individuals: (id, name, [classes], definition, source, holder, extra relations, matches)
INDIVIDUALS = []
ALGO = [('Hash', 'HashAlgorithm', 'HASH', [('SHA256', 'SHA-256 hash algorithm.'), ('SHA384', 'SHA-384 hash algorithm.'), ('SHA512', 'SHA-512 hash algorithm.'), ('SHA3-256', 'SHA-3-256 hash algorithm.'),
                                         ('SHA3-512', 'SHA-3-512 hash algorithm.'), ('BLAKE3', 'BLAKE3 hash algorithm.'), ('CUSTOM', 'Implementation-specific hash algorithm.')]),
        ('Signature', 'SignatureAlgorithm', 'SIG', [('ED25519', 'Ed25519 signature algorithm.'), ('ECDSA-P256-SHA256', 'ECDSA P-256 with SHA-256.'), ('ECDSA-P384-SHA384', 'ECDSA P-384 with SHA-384.'),
                                                   ('RSA-PSS-SHA256', 'RSA-PSS using SHA-256.'), ('RSA-PSS-SHA384', 'RSA-PSS using SHA-384.'), ('DILITHIUM2', 'Dilithium-2 post-quantum signature algorithm.'),
                                                   ('FALCON512', 'Falcon-512 post-quantum signature algorithm.'), ('CUSTOM', 'Implementation-specific signature algorithm.')]),
        ('MAC', 'MACAlgorithm', 'MAC', [('HMAC-SHA256', 'HMAC using SHA-256.'), ('HMAC-SHA384', 'HMAC using SHA-384.'), ('CMAC-AES', 'CMAC using AES.'), ('CUSTOM', 'Implementation-specific MAC algorithm.')]),
        ('Encryption', 'EncryptionAlgorithm', 'ENC', [('AES-256-CBC', 'AES-256-CBC encryption.'), ('AES-256-CTR', 'AES-256-CTR encryption.'), ('CHACHA20', 'ChaCha20 encryption.'), ('CUSTOM', 'Implementation-specific encryption algorithm.')]),
        ('AEAD', 'AEADAlgorithm', 'AEAD', [('AES-256-GCM', 'AES-256-GCM authenticated encryption.'), ('CHACHA20-POLY1305', 'ChaCha20-Poly1305 authenticated encryption.'), ('CUSTOM', 'Implementation-specific AEAD algorithm.')]),
        ('KeyExchange', 'KeyExchangeAlgorithm', 'KX', [('X25519', 'X25519 key exchange.'), ('ECDH-P256', 'ECDH using P-256.'), ('ECDH-P384', 'ECDH using P-384.'), ('KYBER512', 'Kyber-512 post-quantum key encapsulation.'),
                                                     ('CUSTOM', 'Implementation-specific key-exchange algorithm.')]),
        ('Hybrid', 'HybridAlgorithm', 'HYBRID', [('X25519-KYBER512', 'Hybrid X25519 + Kyber-512.'), ('ECDH-P256-DILITHIUM2', 'Hybrid ECDH-P256 + Dilithium-2.'), ('CUSTOM', 'Implementation-specific hybrid algorithm.')])]
FAMILY = {'HASH': 'Hash', 'SIG': 'Sig', 'MAC': 'Mac', 'ENC': 'Enc', 'AEAD': 'Aead', 'KX': 'Kx', 'HYBRID': 'Hybrid'}
for key, cls, code, values in ALGO:
    for v, d in values:
        iid = FAMILY[code] + ''.join(p[:1].upper() + p[1:].lower() for p in re.split(r'[-]', v))
        INDIVIDUALS.append((iid, f'PTF-ALGO-{code}-{v}', [cls], d, SAT, SCH + f'SecurityAlgorithmTaxonomy.json#/properties/{key}', [], []))
HYBRID_PARTS = {'HybridX25519Kyber512': ['KxX25519', 'KxKyber512'], 'HybridEcdhP256Dilithium2': ['KxEcdhP256', 'SigDilithium2']}
INDIVIDUALS = [(i, n, c, d, s, h, [('combines', p) for p in HYBRID_PARTS.get(i, [])], m) for i, n, c, d, s, h, x, m in INDIVIDUALS]
RELATIONS.append(('combines', 'combines', 'HybridAlgorithm', 'SecurityAlgorithm', 'A hybrid algorithm combines a classical and a post-quantum algorithm.', SAT, SCH + 'SecurityAlgorithmTaxonomy.json#/properties/Hybrid'))

seen_tech = {}
for key, label, name, d, values in TECH:
    cls = cid(name).replace('And', '')
    for v, vd, algos, m in values:
        if v != 'Custom' and v in seen_tech:                      # the same technology listed under two properties (mTLS): one value of both classes
            i = seen_tech[v]; INDIVIDUALS[i] = (INDIVIDUALS[i][0], v, INDIVIDUALS[i][2] + [cls], INDIVIDUALS[i][3] + ' ' + vd, STT, INDIVIDUALS[i][5], INDIVIDUALS[i][6], INDIVIDUALS[i][7] + m)
            continue
        iid = 'Tech' + (cls.replace('Technology', '') if v == 'Custom' else '') + cid(v)
        seen_tech[v] = len(INDIVIDUALS)
        INDIVIDUALS.append((iid, v, [cls], vd, STT, SCH + f'SecurityTechnologyTaxonomy.json#/properties/{key}', [('groupsAlgorithm', a) for a in algos], m))

EVID = [('TEE-REPORT', 'TEEReport', 'Report of a trusted execution environment.', []),
        ('TPM-QUOTE', 'TPMQuote', "A quote of a TPM 2.0: the TPMS_ATTEST of TPM2_Quote over a nonce the verifier chose, its signature by the attestation key, and the certificate of that key by the TPM's manufacturer; the measurements it covers are given as Runtime Measurement items.", []),
        ('CODE-HASH', 'CodeHash', 'Hash of the code (the Implementation) that runs.', [('relatedMatch', 'aif:Hashing')]),
        ('CONFIG-HASH', 'ConfigHash', 'Hash of the configuration, or of a model, the code uses.', [('relatedMatch', 'aif:Hashing')]),
        ('RUNTIME-MEASUREMENT', 'RuntimeMeasurement', 'A measurement taken while the code runs.', []),
        ('ENVIRONMENT', 'Environment', 'Description of the environment the code runs in.', []),
        ('CUSTOM', 'Custom', 'Deployment-specific evidence.', [])]
for v, label, d, m in EVID:
    INDIVIDUALS.append(('Evid' + label, f'AIF-EVID-{v}', ['EvidenceType'], d, SET, SCH + 'SecurityEvidenceTaxonomy.json', [], m))
ROLES = [('KEY-HOLDER', 'Entity that securely holds a cryptographic key.', [('relatedMatch', 'aif:KeyManagement')]), ('SIGNER', 'Entity authorized to generate digital signatures.', []),
         ('VERIFIER', 'Entity authorized to verify digital signatures.', []), ('ENCRYPTOR', 'Entity authorized to encrypt data.', [('relatedMatch', 'aif:Encryption')]),
         ('DECRYPTOR', 'Entity authorized to decrypt data.', [('relatedMatch', 'aif:Encryption')]), ('KEY-AGREEMENT-PARTY', 'Entity participating in a key agreement protocol.', [('relatedMatch', 'aif:KeyManagement')]),
         ('ATTESTATION-SOURCE', 'Entity that produces attestation evidence.', [('relatedMatch', 'aif:AttestationService')]),
         ('ROOT-OF-TRUST', 'Entity serving as a foundational trust anchor.', [('relatedMatch', 'TrustAnchor')])]
for v, d, m in ROLES:
    INDIVIDUALS.append(('Role' + ''.join(p.title() for p in v.split('-')), f'AIF-CII-ROLE-{v}', ['CryptographicInstanceRole'], d, CIR, SCH + 'CryptographicInstanceRoleTaxonomy.json', [], m))
OPS = [('VerifySignature', 'Verification of a digital signature on a PTF object.', []), ('VerifyHash', 'Verification of a hash value for integrity checking.', [('related', 'aif:Hashing')]),
       ('ValidateCredential', 'Validation of a credential such as CII, InstanceCredential, or PLC.', [('related', 'Credential')]), ('ValidateEvidence', 'Validation of attestation evidence items.', [('related', 'AttestationEvidence')]),
       ('EvaluatePolicy', 'Evaluation of a policy or policy rule.', [('related', 'PolicyBinding')]), ('BindPolicy', 'Binding a policy to a target object (e.g., instance, credential).', [('related', 'PolicyBinding')]),
       ('IssueCredential', 'Issuance of a new credential by an authority.', [('related', 'Credential')]), ('RevokeCredential', 'Revocation of a previously issued credential.', [('related', 'Credential')]),
       ('UpdateLifecycleState', "Update of a Process Instance's lifecycle state.", [('related', 'ProcessLifecycleCredential')]),
       ('VerifyCredential', 'Check that the credential of the party at the other end of a link, and the anchor that issued it, are valid - when the link is made and while it is open.', [('related', 'Credential'), ('related', 'TrustAnchor')]),
       ('VerifyMessage', 'Verification of a signed Message received from another party: its signature, that it is bound to the Port and the stamp it arrived with, that it is fresh and that it was not received before.', [('related', 'TrustMessage')]),
       ('ServePayload', 'Giving a payload that travels apart from its Message to the party that asked for it; refused if the Message that offered it does not concern that party.', []),
       ('VerifyPayload', 'Check of a payload received apart from its Message against the length and the hash that the signed Message states.', [('related', 'aif:Hashing')]),
       ('AcceptLink', 'Acceptance of a link opened by another party, under the identity it was admitted for.', []),
       ('CloseLink', 'Closing of a link because the credential at its other end, or the anchor that issued it, is no longer valid.', [('related', 'Credential')]),
       ('AcceptBout', 'Acceptance of a Bout on a Port, after the checks of the Verification Pipeline, from which time the Bout is in force on the Port.', [('related', 'aif:Bout'), ('related', 'aif:Port'), ('related', 'VerificationPipeline')]),
       ('CloseBout', 'Closing of a Bout by the party that gave it, stating its last Sequence and, in a Chain, its last chain value; later instances of the Bout are refused.', [('related', 'aif:Bout')]),
       ('VerifyChain', 'Verification of the signed instance that ends a segment of a Chain Bout, and of the chain values of the instances of the segment.', [('related', 'aif:Bout')]),
       ('AdmitController', 'Admission by a Trust Authority of a Controller to the Controllers of its service, in a role, with a credential.', [('related', 'aif:TrustAuthority'), ('related', 'aif:Controller')]),
       ('RefuseController', 'Refusal by a Trust Authority to admit a Controller to the Controllers of its service, with the reason.', [('related', 'aif:TrustAuthority'), ('related', 'aif:Controller')])]
for v, d, m in OPS:
    INDIVIDUALS.append(('Op' + v, v, ['TrustOperationType'], d, TOT, SCH + 'TrustOperationTaxonomy.json', [], m))
for v, d in [('DeploymentProfile', 'A Profile of the requirements of a deployment: required identities, credentials, evidence, algorithms, policies and freshness.'),
             ('CapabilityProfile', 'A Profile of the capabilities an implementation supports: identities, credentials, evidence and algorithms.'),
             ('VerificationProfile', 'A Profile of verification behaviour.'), ('PolicyProfile', 'A Profile of policy constraints.')]:
    INDIVIDUALS.append(('Type' + v, v, ['ProfileType'], d, page('profile'), SCH + 'Profile.json', [], []))

# ---- what the ontology found (in the chapter; the pages and schemas of MPAI-PTF V1.0 and of MPAI-AIF V3.0 are not changed)
FINDINGS = [
    ('Signature (MPAI-AIF V3.0 and MPAI-PTF)', 'MPAI-AIF V3.0 defines Signature as "a specific pattern added to data, enabling cybersecurity technologies to recognise threats" - a threat signature; MPAI-PTF means digital signatures (Signature Algorithms, the roles Signer and Verifier, VerifySignature). One name, two concepts: this ontology does not make a PTF Signature Algorithm a kind of aif:Signature. The definition of MPAI-AIF V3.0, out for comments, may be completed.'),
    ('Bout (MPAI-AIF V3.0 and MPAI-PTF)', 'Both define Bout. MPAI-PTF adds that a Bout may be given "by the holder of an Instance Credential issued by the receiving Controller" and that it is a Data Exchange protected by the Verification Pipeline. One owner: this ontology uses aif:Bout and states the addition as a relation; the definition of MPAI-AIF V3.0 may take it.'),
    ('Zero Trust and Full-Trust Environment', 'MPAI-AIF V3.0 calls Zero Trust "a cybersecurity model ... that assumes no implicit trust"; MPAI-PTF calls an environment where "no Process Instance is implicitly trusted" a Full-Trust Environment. The same idea under two names (skos:closeMatch).'),
    ('Trust Authority and Trust Anchor', 'MPAI-AIF V3.0: a Trust Authority admits Controllers, issuing each a credential; MPAI-PTF: a Trust Anchor is trusted to issue or validate Instance Credentials, and its Trust Operations AdmitController and RefuseController are performed by "a Trust Authority". Close concepts with two names (skos:closeMatch).'),
    ('Profiles', 'MPAI-AIF V3.0 has the Profiles Basic and Secure; MPAI-PTF the Basic Profile and the Security Profile (Definitions) and, in the Profile Data Type, four Profile Types (Deployment, Capability, Verification, Policy) that are not related to Basic or Security.'),
    ('Identifier prefixes', 'The values of the Cryptographic Instance Role and Security Evidence Taxonomies, specified by MPAI-PTF, begin with "AIF-" (AIF-CII-ROLE-..., AIF-EVID-...); those of the Security Algorithm Taxonomy with "PTF-".'),
    ('Headers and acronyms', 'Five schema Headers are not the acronyms of the Data Types page: Attestation Evidence PTF-ATE (page PTF-AEV), Instance Credential PTF-ICR (PTF-ICD), Policy Binding PTF-POL (PTF-PBD), Profile PTF-PRF (PTF-PRO), Trust Operation PTF-TOP (PTF-TRO). The four taxonomy schemas have no Header. The ontology gives the page\'s acronyms.'),
    ('Instance Credential', 'The Definitions: it binds a Process Instance\'s Cryptographic Instance Identity to a Trust Anchor; its page: it binds a "Logical Instance Identity" - not defined - to a Cryptographic Instance Identity.'),
    ('Security Technology Taxonomy', 'Its Functional Requirements list categories (signature, hashing, encryption, key establishment, message authentication, post-quantum, hybrid) that are not those of its Semantics and schema (Identity, Authentication, Authorization, Integrity, Confidentiality, Freshness and Replay Protection, Attestation, Auditability, Infrastructure Abstraction); the page labels (IdentityTechnologies, FreshnessReplayProtectionTech, ...) are not the schema keys. mTLS is listed under Authentication and under Confidentiality: here it is one technology of both.'),
]


def is_iri_ext(x): return x.startswith('aif:')

def ttl():
    out = [f'@prefix ptf: <{BASE}> .', f'@prefix aif: <{AIF}> .', '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-PTF V1.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.0" ; owl:imports <{AIF[:-1]}> ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-PTF V1.0, chapter Ontology. It imports the ontology of MPAI-AIF V3.0 and uses its elements of security. Every element has its source; elements marked MPAI choice say why."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    def t(x): return x if is_iri_ext(x) else f'ptf:{x}'
    for c, name, parents, d, s, h, n, m in CLASSES:
        lines = [f'ptf:{c} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        lines += [f'rdfs:subClassOf {t(p)}' for p in parents]
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'skos:{p} {t(o)}' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, d, s, h in RELATIONS:
        lines = [f'ptf:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; rdfs:domain {t(dom)} ; rdfs:range {t(rng)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, classes, d, s, h, extra, m in INDIVIDUALS:
        lines = [f'ptf:{iid} a owl:NamedIndividual, {", ".join(t(c) for c in classes)} ; rdfs:label {q(name)} ; skos:notation {lit(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'ptf:{p} ptf:{o}' for p, o in extra] + [f'skos:{p} {t(o)}' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    return '\n'.join(out) + '\n'


def owl():
    from xml.sax.saxutils import escape as x, quoteattr as qa
    ns = {'rdf': 'http://www.w3.org/1999/02/22-rdf-syntax-ns#', 'rdfs': 'http://www.w3.org/2000/01/rdf-schema#', 'owl': 'http://www.w3.org/2002/07/owl#',
          'skos': 'http://www.w3.org/2004/02/skos/core#', 'dcterms': 'http://purl.org/dc/terms/', 'ptf': BASE}
    out = ['<?xml version="1.0" encoding="UTF-8"?>', '<rdf:RDF ' + ' '.join(f'xmlns:{k}="{v}"' for k, v in ns.items()) + '>',
           f'  <owl:Ontology rdf:about="{BASE[:-1]}">', '    <rdfs:label xml:lang="en">Ontology of MPAI-PTF V1.0</rdfs:label>',
           f'    <owl:versionIRI rdf:resource="{BASE[:-1]}"/>', '    <owl:versionInfo>1.0</owl:versionInfo>', f'    <owl:imports rdf:resource="{AIF[:-1]}"/>', f'    <dcterms:source rdf:resource="{WEB}"/>',
           '    <rdfs:comment xml:lang="en">Specified by MPAI-PTF V1.0, chapter Ontology. It imports the ontology of MPAI-AIF V3.0 and uses its elements of security. Every element has its source; elements marked MPAI choice say why.</rdfs:comment>',
           '  </owl:Ontology>']
    def common(name, d, s, h, m):
        lines = [f'    <rdfs:label xml:lang="en">{x(name)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                 f'    <dcterms:source rdf:resource={qa(s)}/>' if s.startswith('http') else f'    <dcterms:source xml:lang="en">{x(s)}</dcterms:source>']
        if h: lines.append(f'    <rdfs:seeAlso rdf:resource={qa(h)}/>')
        lines += [f'    <skos:{p} rdf:resource={qa(ref(o))}/>' for p, o in m]
        return lines
    for c, name, parents, d, s, h, n, m in CLASSES:
        out += [f'  <owl:Class rdf:about={qa(BASE + c)}>'] + common(name, d, s, h, m)
        out += [f'    <rdfs:subClassOf rdf:resource={qa(ref(p))}/>' for p in parents]
        out += [f'    <skos:notation>{x(n)}</skos:notation>'] if n else []
        out += ['  </owl:Class>']
    for rid, name, dom, rng, d, s, h in RELATIONS:
        out += [f'  <owl:ObjectProperty rdf:about={qa(BASE + rid)}>'] + common(name, d, s, h, [])
        out += [f'    <rdfs:domain rdf:resource={qa(ref(dom))}/>', f'    <rdfs:range rdf:resource={qa(ref(rng))}/>', '  </owl:ObjectProperty>']
    for iid, name, classes, d, s, h, extra, m in INDIVIDUALS:
        out += [f'  <owl:NamedIndividual rdf:about={qa(BASE + iid)}>'] + [f'    <rdf:type rdf:resource={qa(ref(c))}/>' for c in classes] + [f'    <skos:notation>{x(name)}</skos:notation>']
        out += common(name, d, s, h, m) + [f'    <ptf:{p} rdf:resource={qa(BASE + o)}/>' for p, o in extra] + ['  </owl:NamedIndividual>']
    return '\n'.join(out + ['</rdf:RDF>']) + '\n'


def chapter():
    e = html.escape
    AIFNAME = {'aif:Hashing': 'Hashing', 'aif:SymmetricEncryption': 'Symmetric Encryption', 'aif:AsymmetricEncryption': 'Asymmetric Encryption', 'aif:Encryption': 'Encryption',
               'aif:KeyManagement': 'Key Management', 'aif:AttestationService': 'Attestation Service', 'aif:AuthenticationService': 'Authentication Service',
               'aif:TrustAuthority': 'Trust Authority', 'aif:ZeroTrust': 'Zero Trust', 'aif:Basic': 'Basic (Profile)', 'aif:Secure': 'Secure (Profile)', 'aif:Controller': 'Controller',
               'aif:Bout': 'Bout', 'aif:Port': 'Port', 'aif:AIMImplementation': 'AIM Implementation', 'aif:SecurityAbstractionLayer': 'Security Abstraction Layer',
               'aif:TokenAuthentication': 'Token Authentication', 'aif:CertificateBasedAuthentication': 'Certificate-based Authentication'}
    name = {c[0]: c[1] for c in CLASSES}
    def nm(x):
        if is_iri_ext(x): return f'<a href="{e(AIFWEB)}ontology/">MPAI-AIF: {e(AIFNAME.get(x, x[4:]))}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions', SAT: 'Security Algorithm Taxonomy', SET: 'Security Evidence Taxonomy', STT: 'Security Technology Taxonomy', TOT: 'Trust Operation Taxonomy',
                 CIR: 'Cryptographic Instance Role Taxonomy'}.get(s) or s.replace(DT, '').strip('/').replace('-', ' ').title()
        return f'<a href="{e(s)}">{e(label)}</a>'
    def match(m): return '; '.join(f'{"close to" if p == "closeMatch" else "related to"} {nm(o)}' for p, o in m)
    def table(caption, head, rows):
        r = ''.join('<tr>' + ''.join(f'<td>{c}</td>' for c in row) + '</tr>' for row in rows)
        # the width of each column is proportional to the number of characters in it (its heading and the text of its cells, without the markup), never under MINW percent
        plain = lambda t: html.unescape(re.sub(r'<[^>]+>', '', t))
        n = [len(h) + sum(len(plain(row[i])) for row in rows) for i, h in enumerate(head)]
        MINW = 7.0; low = set()
        while True:
            rest = 100 - MINW * len(low); big = sum(x for i, x in enumerate(n) if i not in low)
            new = {i for i, x in enumerate(n) if i not in low and x * rest / big < MINW}
            if not new: break
            low |= new
        rest = 100 - MINW * len(low); big = sum(x for i, x in enumerate(n) if i not in low)
        w = [MINW if i in low else round(x * rest / big, 1) for i, x in enumerate(n)]
        return (f'<p><strong>{e(caption)}</strong></p><table style="width: 100%; table-layout: fixed;"><thead><tr>'
                + ''.join(f'<th style="width: {w[i]}%;">{e(h)}</th>' for i, h in enumerate(head)) + f'</tr></thead><tbody>{r}</tbody></table>')
    tax_classes = {'SecurityAlgorithm', 'HashAlgorithm', 'SignatureAlgorithm', 'MACAlgorithm', 'EncryptionAlgorithm', 'AEADAlgorithm', 'KeyExchangeAlgorithm', 'HybridAlgorithm',
                   'SecurityTechnology', 'EvidenceType', 'CryptographicInstanceRole', 'TrustOperationType'} | {c[0] for c in CLASSES if c[2] == ['SecurityTechnology']}
    parts = ['<p>MPAI-PTF V1.0 specifies the ontology of Table 1 to Table 6: the concepts of the Process Instance Trust Framework, their relations, and the values of its taxonomies - '
             f'the <a href="{SAT}">Security Algorithm</a>, <a href="{STT}">Security Technology</a>, <a href="{SET}">Security Evidence</a>, <a href="{CIR}">Cryptographic Instance Role</a> '
             f'and <a href="{TOT}">Trust Operation</a> Taxonomies. Every element has a definition, the source of that definition in this Technical Specification and, where it has one, '
             'the Data Type of MPAI-PTF V1.0 that carries it. An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             f'<p>MPAI-PTF V1.0 references MPAI-AIF V3.0, whose <a href="{AIFWEB}ontology/">ontology</a> already specifies concepts of security - Hashing, Encryption, Key Management, '
             'Attestation Service, the Authentication Methods, Trust Authority, Zero Trust, the Profiles, Controller, Bout. This ontology imports it and uses those elements rather than '
             'defining them again: a Hash Algorithm is a kind of Hashing of MPAI-AIF, an Encryption or AEAD Algorithm a kind of its Symmetric Encryption, a Key Exchange Algorithm a kind of '
             'its Key Management, and the Trust Operations that admit a Controller or accept a Bout are about the Controller and the Bout of MPAI-AIF. Where the two Standards name the same '
             'concept differently, or one name has two meanings, the ontology says so and Table 7 lists it.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. The values keep the identifiers of the schemas of MPAI-PTF V1.0 (skos:notation). '
             f'Other Standards reference the elements of this ontology by their identifiers, which begin with {e(BASE)}.</p>']
    parts.append(table('Table 1 – The classes of the Trust Framework', ['Class', 'Is a', 'Definition', 'Source', 'MPAI-AIF'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(d), src(s), match(m)] for c, n, ps, d, s, h, no, m in CLASSES if c not in tax_classes]))
    parts.append(table('Table 2 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'],
                       [[e(n), nm(dm), nm(rg), e(d), src(s)] for rid, n, dm, rg, d, s, h in RELATIONS]))
    parts.append(table('Table 3 – The classes of the taxonomies', ['Class', 'Is a', 'Definition', 'Name in the schema'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(d), e(no or '')] for c, n, ps, d, s, h, no, m in CLASSES if c in tax_classes]))
    iname = {i[0]: i[1] for i in INDIVIDUALS}
    def rows(classes): return [[e(n), ', '.join(nm(c) for c in cl), e(d), e('; '.join(iname[o] for p, o in x)), match(m)] for iid, n, cl, d, s, h, x, m in INDIVIDUALS if set(cl) & classes]
    alg = {c[0] for c in CLASSES if 'SecurityAlgorithm' in c[2]}
    tech = {c[0] for c in CLASSES if c[2] == ['SecurityTechnology']}
    parts.append(table('Table 4 – The Security Algorithms', ['Identifier', 'Is a', 'Definition', 'Combines', 'MPAI-AIF'], rows(alg)))
    parts.append(table('Table 5 – The Security Technologies', ['Value', 'Is a', 'Definition', 'Groups the algorithms', 'MPAI-AIF'], rows(tech)))
    parts.append(table('Table 6 – The Evidence Types, Cryptographic Instance Roles, Trust Operation Types and Profile Types', ['Identifier', 'Is a', 'Definition', '', 'Related to'],
                       rows({'EvidenceType', 'CryptographicInstanceRole', 'TrustOperationType', 'ProfileType'})))
    parts.append(table('Table 7 – What the ontology found in MPAI-PTF V1.0 and in its relation to MPAI-AIF V3.0', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i[0] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c[0] for c in CLASSES}; indiv = {i[0] for i in INDIVIDUALS}; rels = {r[0] for r in RELATIONS}
    ok = lambda x: is_iri_ext(x) or x in known
    for c in CLASSES: assert all(ok(p) for p in c[2]) and all(ok(o) or o in indiv for _, o in c[7]), c[0]
    for r in RELATIONS: assert ok(r[2]) and ok(r[3]), r[0]
    for i in INDIVIDUALS:
        assert all(ok(c) for c in i[2]), i[0]
        for p, o in i[6]: assert p in rels and o in indiv, (i[0], p, o)
        for p, o in i[7]: assert ok(o), (i[0], o)
    open(os.path.join(here, 'ptf.owl'), 'w', encoding='utf-8', newline='\n').write(owl())
    open(os.path.join(here, 'ptf.ttl'), 'w', encoding='utf-8', newline='\n').write(ttl())
    open(os.path.join(here, 'ptf-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'individuals')
