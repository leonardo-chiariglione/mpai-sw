r"""The ontology of MPAI-AIF V3.0 (2026-11-29; request: "build the AIF ontology and add a chapter to 3.0 after Data Types").

One list of elements gives the OWL file - aif.owl in RDF/XML, aif.ttl the same in Turtle - and the HTML of the chapter "Ontology" of the Technical Specification, so
that they say the same thing.
Every element has: a preferred name (the term of AIF V3.0), a definition, its source (the page of AIF V3.0, quoted short) and, where it has one, its holder - the
field of an AIF V3.0 schema that carries it. An element with no source in AIF is marked "MPAI choice" with its reason.

    python ontologies/AIF/V3.0/make_aif_ontology.py      -> beside it: aif.owl, aif.ttl and aif-ontology.html (the chapter's content)

D:\AI\Services\ontologies is the sibling of D:\AI\Services\schemas (decided on 2026-11-29): the ontologies of the MPAI standards, one folder for each standard and version, as the
schemas. HOST is where that folder is published on the web: the identifiers of the elements begin with it, so it is decided once and kept.
"""
import html, os, re

HOST = 'https://ontologies.mpai.community'                     # to be confirmed before publication
BASE = HOST + '/AIF/V3.0/aif#'
WEB = 'https://mpai.community/standards/mpai-aif/v3-0/'
DEF, META, VOC = WEB + 'definitions/', WEB + 'metadata/', 'https://mpai.community/standards/mpai-aif/mpai-ontology/v3-0/'
SCH = 'https://services.mpai.community/schemas/AIF/V3.0/data/'
AIMMD, AIFMD = SCH + 'AIMMetadata.json', SCH + 'AIFMetadata.json'
CHOICE = 'MPAI choice'

# ---- classes: (id, name, parent, definition, source, holder)
CLASSES = [
    ('Component', 'Component', None, 'One of the 9 elements of the AIF Reference Model: User Agent, Module, Controller, Communication, Private Storage, Shared Storage, Access, MPAI Store and Trust.', DEF, None),
    ('AIF', 'AI Framework', None, 'The environment where Modules are executed.', DEF, AIFMD),
    ('AIM', 'AI Module', None, 'A processing element receiving AIM-specific Inputs and producing AIM-specific Outputs according to its Function.', DEF, AIMMD),
    ('BasicAIM', 'Basic AIM', 'AIM', 'An AIM that does not aggregate other AIMs.', CHOICE + ': the AIM Metadata says "An AIM is Basic or Composite"', AIMMD + '#/properties/AIMType'),
    ('CompositeAIM', 'Composite AIM', 'AIM', 'An AIM aggregating more than one AIM.', DEF, AIMMD + '#/properties/SubAIMs'),
    ('Module', 'Module', 'AIM', 'The AIM a Controller runs at the top of the AIM hierarchy, Basic or Composite.', DEF, None),
    ('Controller', 'Controller', 'Component', 'A Component that runs a Module and controls its AIMs, so that they execute in the correct order and at the time when they are needed.', DEF, None),
    ('UserAgent', 'User Agent', 'Component', 'The Component interfacing the user with an AIF through the Controller.', DEF, None),
    ('Communication', 'Communication', 'Component', 'The infrastructure that implements message passing between AIMs.', DEF, None),
    ('PrivateStorage', 'Private Storage', 'Component', 'A Component storing the data of an AIM or of a Module. Only that AIM, or the AIMs of that Module, may access it.', DEF, None),
    ('SharedStorage', 'Shared Storage', 'Component', 'A Component to store data shared among AIMs.', DEF, None),
    ('SecureStorage', 'Secure Storage', 'Component', 'A Component to store data securely.', DEF, None),
    ('Access', 'Access', 'Component', 'Static or slowly changing data that the AIMs of a Module read and do not write, organised in Sources written by the Controller.', DEF, AIMMD + '#/properties/AccessSources'),
    ('MPAIStore', 'MPAI Store', 'Component', 'The repository of AIM Metadata, AIM Instance Metadata and approved AIM Implementations.', DEF, None),
    ('Trust', 'Trust', 'Component', 'The Component of the Reference Model that establishes trust among Controllers and AIMs.', CHOICE + ': named among the 9 Components in the definition of Component, not defined on its own', None),
    ('Port', 'Port', None, 'A physical or logical communication interface of an AIM.', DEF, AIMMD + '#/properties/ExternalPorts'),
    ('ExternalPort', 'External Port', 'Port', 'An input or output Port of a Module through which it exchanges Messages with the Modules of other Controllers admitted by the same Trust Authority.', DEF, None),
    ('RemotePort', 'Remote Port', 'Port', 'A Port associated with a specific remote AIM.', DEF, None),
    ('Channel', 'Channel', None, 'A physical or logical connection between an output Port of an AIM and an input Port of an AIM.', DEF, AIMMD + '#/properties/Topology'),
    ('Topology', 'Topology', None, 'The set of Channels connecting the AIMs of a Composite AIM or of a Module.', DEF, AIMMD + '#/properties/Topology'),
    ('DataType', 'Data Type', None, 'The type of the data received or produced at a Port of an AIM, specified by the Standard that specifies the AIM; the Data Types of MPAI-AIF are specified in Data Types.', DEF, AIMMD + '#/$defs/PortOptions'),
    ('Metadata', 'Metadata', None, 'Data associated to Data.', DEF, None),
    ('AIFMetadata', 'AIF Metadata', 'Metadata', 'The data set describing the capabilities of an AIF as set by the AIF Implementer.', DEF, AIFMD),
    ('AIMMetadata', 'AIM Metadata', 'Metadata', 'The description of an AIM as a Standard specifies it.', DEF, AIMMD),
    ('AIMInstanceMetadata', 'AIM Instance Metadata', 'Metadata', 'The description of an AIM as an Implementation implements it.', DEF, SCH + 'AIMInstance.json'),
    ('AIMImplementation', 'AIM Implementation', None, 'An implementation of an AIM, described by its AIM Instance Metadata.', CHOICE + ': used by the Definitions of AIM Metadata and MPAI Store, not defined on its own', AIMMD + '#/properties/Implementations'),
    ('AIMLicence', 'AIM Licence', None, 'The licence an Implementer offers for an AIM Implementation.', WEB + 'data-types/', SCH + 'AIMLicence.json'),
    ('Trace', 'Trace', None, 'The record of what a Controller and the AIMs of its Module did.', WEB + 'data-types/', SCH + 'Trace.json'),
    ('Message', 'Message', None, 'A sequence of Records.', DEF, None),
    ('Record', 'Record', None, 'Data with a specified Format.', DEF, None),
    ('Structure', 'Structure', None, 'A composition of Records.', DEF, None),
    ('Bout', 'Bout', None, 'What the instances of a flow of one Data Type on one Port have in common, given once by a Controller as a Zstandard dictionary.', DEF, SCH + 'Bout.json'),
    ('BoutInstance', 'Bout Instance', None, 'An instance of the Data Type of a Bout, compressed with the Dictionary of the Bout into one Zstandard frame.', DEF, None),
    ('Dictionary', 'Dictionary', None, 'The Zstandard dictionary of a Bout: its Dictionary_ID is the BoutID, its content the canonical form of an instance of the Data Type of the Bout.', DEF, None),
    ('Source', 'Source', None, 'A set of items of Access, each identified by a Key, with a Version and one Writer.', DEF, AIMMD + '#/properties/AccessSources'),
    ('Setting', 'Setting', None, 'A name by which the Controller gives an Implementation what it needs to run.', DEF, AIMMD + '#/properties/AccessSources'),
    ('Provider', 'Provider', None, 'A third party holding the rights to data, which it publishes at a URI that the Metadata of an AIM names, for the Controller to obtain.', DEF, None),
    ('KnowledgeBase', 'Knowledge Base', None, 'Structured and/or unstructured information made accessible to AIMs via MPAI-specified interfaces.', DEF, None),
    ('TrustAuthority', 'Trust Authority', None, 'The party that admits Controllers into a set of Controllers exchanging Messages, issuing to each a credential that names it, its role and the time for which it is valid.', DEF, None),
    ('TrustedZone', 'Trusted Zone', None, 'An environment that contains only trusted objects, i.e., objects that do not require further authentication.', DEF, None),
    ('Device', 'Device', None, 'A hardware and/or software entity running at least one instance of an AIF.', DEF, None),
    ('GroupElement', 'Group Element', 'AIF', 'An AIF in a proximity-based scenario.', DEF, None),
    ('TimeBase', 'Time Base', None, 'The protocol specifying how Components can access timing information.', DEF, None),
    ('Status', 'Status', None, 'The set of parameters characterising a Component.', DEF, None),
    ('Profile', 'Profile', None, 'The set of requirements a Controller meets and an AIM requires: Basic or Secure.', WEB + 'zero-trust-and-profiles/', AIMMD + '#/properties/APIProfile'),
    ('ZeroTrust', 'Zero Trust', None, 'A cybersecurity model primarily focused on data and service protection that assumes no implicit trust.', DEF, None),
    ('SecurityAbstractionLayer', 'Security Abstraction Layer', None, 'The set of Trusted Services that provide security functionalities to AIF.', DEF, None),
    ('AttestationService', 'Attestation Service', None, 'A capability provided by an AIF Implementation to provide digitally signed Security tokens.', DEF, None),
    ('AuthenticationService', 'Authentication Service', None, 'A capability provided by an AIF Implementation to verify the identity of a user, device, or application.', DEF, None),
    ('Encryption', 'Encryption', None, 'The conversion of data to a format that is intelligible only if appropriate keys are known.', DEF, None),
    ('AsymmetricEncryption', 'Asymmetric Encryption', 'Encryption', 'An encryption method that uses two different keys - public key and private key - for data encryption and decryption, respectively.', DEF, None),
    ('SymmetricEncryption', 'Symmetric Encryption', 'Encryption', 'An encryption method where data encryption and decryption use the same key.', DEF, None),
    ('Cypher', 'Cypher', None, 'A system for encrypting and decrypting data.', DEF, None),
    ('Hashing', 'Hashing', None, 'The conversion of data of any size into a usually fixed-length string of characters for data authentication, security, etc.', DEF, None),
    ('KeyManagement', 'Key Management', None, 'Operations on cryptographic keys, such as generation, exchange, and storage, to ensure the security of encrypted data.', DEF, None),
    ('Signature', 'Signature', None, 'A specific pattern added to data, enabling cybersecurity technologies to recognise threats.', DEF, None),
    # the vocabulary of the AIF metadata (the "MPAI Ontology" V3.0), as classes
    ('ResourcePolicy', 'Resource Policy', None, 'The set of conditions under which specific actions may be applied; in the AIM Metadata, the Minimum, Maximum and Request of a Resource an AIM needs.', DEF, AIMMD + '#/$defs/ResourcePolicy'),
    ('Resource', 'Resource', None, 'What a Resource Policy is about: memory, storage, processing units and their properties.', VOC, AIMMD + '#/$defs/ResourcePolicy'),
    ('AuthenticationMethod', 'Authentication Method', None, 'The way an AIF authenticates.', VOC, AIFMD + '#/properties/Authentication'),
    ('Protocol', 'Protocol', None, 'The protocol a Port uses to exchange data.', VOC, AIMMD + '#/$defs/PortOptions'),
    ('TransportProtocol', 'Transport Protocol', 'Protocol', 'A protocol carrying data between end points (UDP, TCP).', CHOICE + ': grouping by layer, so that a requirement on a kind of protocol can be stated', None),
    ('ApplicationProtocol', 'Application Protocol', 'Protocol', 'A protocol of the application layer (HTTP, HTTPS, CoAP, CoAPS, RPC, OCCI).', CHOICE + ': grouping by layer', None),
    ('MediaProtocol', 'Media Protocol', 'Protocol', 'A protocol carrying real-time media and its control (RTP, RTCP).', CHOICE + ': grouping by layer', None),
    ('BluetoothProtocol', 'Bluetooth Protocol', 'Protocol', 'A protocol of the Bluetooth stack (L2CAP, BNEP, RFCOMM, SDP).', CHOICE + ': grouping by layer', None),
    ('ProcessorArchitecture', 'Processor Architecture', None, 'The architecture of the processor an AIM Implementation is built for.', VOC, AIMMD + '#/properties/Implementations'),
    ('OperatingSystem', 'Operating System', None, 'The operating system an AIM Implementation runs on.', VOC, AIMMD + '#/properties/Implementations'),
    ('LinuxDistribution', 'Linux Distribution', 'OperatingSystem', 'An operating system built on the Linux kernel (Debian, Ubuntu, Red Hat).', CHOICE + ': the vocabulary lists Linux beside its distributions; an AIM that requires Linux runs on them', None),
    ('RealTimeOperatingSystem', 'Real-Time Operating System', 'OperatingSystem', 'An operating system that guarantees the timing of its tasks (RTOS; Zephyr is one).', CHOICE + ': the vocabulary lists RTOS beside Zephyr', None),
]

# ---- relations: (id, name, domain, range, definition, source, holder)
RELATIONS = [
    ('runs', 'runs', 'Controller', 'Module', 'A Controller runs a Module.', DEF, None),
    ('controls', 'controls', 'Controller', 'AIM', 'A Controller controls the AIMs of the Module it runs.', DEF, None),
    ('interfacesThrough', 'interfaces the user through', 'UserAgent', 'Controller', 'A User Agent interfaces the user with an AIF through the Controller.', DEF, None),
    ('hasSubAIM', 'has Sub-AIM', 'CompositeAIM', 'AIM', 'A Composite AIM aggregates AIMs, its Sub-AIMs.', DEF, AIMMD + '#/properties/SubAIMs'),
    ('hasPort', 'has Port', 'AIM', 'Port', 'An AIM has Ports, its interfaces.', DEF, AIMMD + '#/properties/ExternalPorts'),
    ('portDataType', 'has Data Type', 'Port', 'DataType', 'A Port is addressed by its Data Type and Port Number.', AIMMD, AIMMD + '#/$defs/PortOptions'),
    ('portProtocol', 'uses Protocol', 'Port', 'Protocol', 'A Port uses a Protocol, where one applies.', AIMMD, AIMMD + '#/$defs/PortOptions'),
    ('firewallProtocol', 'opens the firewall for', 'AIMImplementation', 'TransportProtocol', 'An AIM Implementation requires firewall openings, each for a Transport Protocol (TCP or UDP), a Direction and a port Range.', AIMMD, AIMMD + '#/properties/Implementations'),
    ('hasTopology', 'has Topology', 'CompositeAIM', 'Topology', 'A Composite AIM or a Module has the Topology of its Channels.', DEF, AIMMD + '#/properties/Topology'),
    ('hasChannel', 'has Channel', 'Topology', 'Channel', 'A Topology is a set of Channels.', DEF, AIMMD + '#/properties/Topology'),
    ('fromPort', 'from Port', 'Channel', 'Port', 'A Channel leaves an output Port.', DEF, AIMMD + '#/$defs/PortID'),
    ('toPort', 'to Port', 'Channel', 'Port', 'A Channel enters an input Port.', DEF, AIMMD + '#/$defs/PortID'),
    ('describedBy', 'is described by', 'AIM', 'AIMMetadata', 'An AIM is described by its AIM Metadata.', DEF, AIMMD),
    ('implements', 'implements', 'AIMImplementation', 'AIM', 'An AIM Implementation implements an AIM.', DEF, AIMMD + '#/properties/Implementations'),
    ('instanceDescribedBy', 'is described by', 'AIMImplementation', 'AIMInstanceMetadata', 'An AIM Implementation is described by its AIM Instance Metadata.', DEF, SCH + 'AIMInstance.json'),
    ('licensedBy', 'is offered under', 'AIMImplementation', 'AIMLicence', 'An AIM Implementation is offered under an AIM Licence.', AIMMD, AIMMD + '#/properties/Licence'),
    ('keeps', 'keeps', 'MPAIStore', 'AIMImplementation', 'The MPAI Store keeps AIM Metadata, AIM Instance Metadata and approved AIM Implementations.', DEF, None),
    ('hasSource', 'has Source', 'Access', 'Source', 'Access is organised in Sources.', DEF, AIMMD + '#/properties/AccessSources'),
    ('givenAs', 'is given as', 'Source', 'Setting', 'The Controller gives an Implementation an item of Access under a Setting.', DEF, AIMMD + '#/properties/AccessSources'),
    ('publishedBy', 'is published by', 'Source', 'Provider', 'A Provider publishes data at a URI that the Metadata of an AIM names.', DEF, AIMMD + '#/properties/AccessSources'),
    ('admits', 'admits', 'TrustAuthority', 'Controller', 'A Trust Authority admits Controllers into a set of Controllers exchanging Messages.', DEF, None),
    ('requiresProfile', 'requires Profile', 'AIM', 'Profile', 'The AIM Metadata of an AIM declares the Profile it requires.', WEB + 'conformance/', AIMMD + '#/properties/APIProfile'),
    ('conformsToProfile', 'conforms to Profile', 'Controller', 'Profile', 'A Controller conforms to a Profile if it meets its requirements.', WEB + 'conformance/', AIFMD),
    ('hasResourcePolicy', 'has Resource Policy', 'AIM', 'ResourcePolicy', 'An AIM states the Resources it needs as Resource Policies.', AIMMD, AIMMD + '#/properties/ResourcePolicies'),
    ('aboutResource', 'is about', 'ResourcePolicy', 'Resource', 'A Resource Policy is about one Resource (its Name).', VOC, AIMMD + '#/$defs/ResourcePolicy'),
    ('builtFor', 'is built for', 'AIMImplementation', 'ProcessorArchitecture', 'An AIM Implementation is built for a Processor Architecture.', VOC, AIMMD + '#/properties/Implementations'),
    ('runsOn', 'runs on', 'AIMImplementation', 'OperatingSystem', 'An AIM Implementation runs on an Operating System, from a minimum version (MinimumOSver).', VOC, AIMMD + '#/properties/Implementations'),
    ('authenticatesBy', 'authenticates by', 'AIF', 'AuthenticationMethod', 'An AIF authenticates by an Authentication Method.', VOC, AIFMD + '#/properties/Authentication'),
    ('securedVersionOf', 'is the secured version of', 'Protocol', 'Protocol', 'A protocol that is another carried over a secure transport (HTTPS of HTTP, CoAPS of CoAP).', CHOICE + ': relation between values of the vocabulary', None),
    ('distributionOf', 'is a distribution of', 'OperatingSystem', 'OperatingSystem', 'An operating system that is a distribution of another (Ubuntu, Debian, Red Hat of Linux).', CHOICE + ': relation between values of the vocabulary', None),
]

# ---- individuals of the vocabulary: (id, name, class, definition, source, holder, extra triples)
R = AIMMD + '#/$defs/ResourcePolicy'
INDIVIDUALS = [
    ('Memory', 'Memory', 'Resource', 'Main memory; Minimum, Maximum and Request each a number, a space and GB (e.g. 8 GB).', VOC, R, []),
    ('Storage', 'Storage', 'Resource', 'Storage space; Minimum, Maximum and Request each a number, a space and GB.', VOC, R, []),
    ('StorageType', 'StorageType', 'Resource', 'The kind of storage, in words (e.g. SSD).', VOC, R, []),
    ('CPUNumber', 'CPU:Number', 'Resource', 'The number of CPUs (0 means all).', VOC, R, []),
    ('CPUClass', 'CPU:Class', 'Resource', 'The class of the CPU: Low, Medium or High.', VOC, R, []),
    ('GPUNumber', 'GPU:Number', 'Resource', 'The number of GPUs (0 means all).', VOC, R, []),
    ('GPUCUDAClass', 'GPU:CUDA:Class', 'Resource', 'The compute capability of a CUDA GPU, from SM10 to SM90.', VOC, R, []),
    ('GPUCUDAFrameBuffer', 'GPU:CUDA:FrameBuffer', 'Resource', 'The frame buffer of a CUDA GPU: its size in GB and its memory type (GDDR to GDDR6X).', VOC, R, []),
    ('GPUCUDAMemorySpeed', 'GPU:CUDA:MemorySpeed', 'Resource', 'The memory speed of a CUDA GPU, in GHz.', VOC, R, []),
    ('Reception', 'Reception', 'Resource', 'The rate at which the Module receives data, in MB/s.', VOC, R, []),
    ('Transmission', 'Transmission', 'Resource', 'The rate at which the Module transmits data, in MB/s.', VOC, R, []),
    ('TokenAuthentication', 'Token Authentication', 'AuthenticationMethod', 'Authentication by a token.', VOC, AIFMD + '#/properties/Authentication', []),
    ('CertificateBasedAuthentication', 'Certificate-based Authentication', 'AuthenticationMethod', 'Authentication by a certificate.', VOC, AIFMD + '#/properties/Authentication', []),
    ('PasswordBasedAuthentication', 'Password-based Authentication', 'AuthenticationMethod', 'Authentication by a password.', VOC, AIFMD + '#/properties/Authentication', []),
    ('UDP', 'UDP', 'TransportProtocol', 'User Datagram Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('TCP', 'TCP', 'TransportProtocol', 'Transmission Control Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('HTTP', 'HTTP', 'ApplicationProtocol', 'Hypertext Transfer Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('HTTPS', 'HTTPS', 'ApplicationProtocol', 'HTTP over a secure transport.', VOC, AIMMD + '#/$defs/PortOptions', [('securedVersionOf', 'HTTP')]),
    ('CoAP', 'CoAP', 'ApplicationProtocol', 'Constrained Application Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('CoAPS', 'CoAPS', 'ApplicationProtocol', 'CoAP over a secure transport.', VOC, AIMMD + '#/$defs/PortOptions', [('securedVersionOf', 'CoAP')]),
    ('RPC', 'RPC', 'ApplicationProtocol', 'Remote Procedure Call.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('OCCI', 'OCCI', 'ApplicationProtocol', 'Open Cloud Computing Interface.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('RTP', 'RTP', 'MediaProtocol', 'Real-time Transport Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('RTCP', 'RTCP', 'MediaProtocol', 'RTP Control Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('L2CAP', 'L2CAP', 'BluetoothProtocol', 'Logical Link Control and Adaptation Protocol of Bluetooth.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('BNEP', 'BNEP', 'BluetoothProtocol', 'Bluetooth Network Encapsulation Protocol.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('RFCOMM', 'RFCOMM', 'BluetoothProtocol', 'Serial port emulation over Bluetooth.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('SDP', 'SDP', 'BluetoothProtocol', 'Service Discovery Protocol of Bluetooth.', VOC, AIMMD + '#/$defs/PortOptions', []),
    ('x86', 'x86', 'ProcessorArchitecture', 'The 32-bit x86 architecture.', VOC, AIMMD + '#/properties/Implementations', []),
    ('x86_64', 'x86-64', 'ProcessorArchitecture', 'The 64-bit x86 architecture.', VOC, AIMMD + '#/properties/Implementations', []),
    ('ARM', 'ARM', 'ProcessorArchitecture', 'The 32-bit ARM architecture.', VOC, AIMMD + '#/properties/Implementations', []),
    ('ARM64', 'ARM64', 'ProcessorArchitecture', 'The 64-bit ARM architecture.', VOC, AIMMD + '#/properties/Implementations', []),
    ('MIPS', 'MIPS', 'ProcessorArchitecture', 'The MIPS architecture.', VOC, AIMMD + '#/properties/Implementations', []),
    ('RISC_V', 'RISC-V', 'ProcessorArchitecture', 'The RISC-V architecture.', VOC, AIMMD + '#/properties/Implementations', []),
    ('Windows', 'Windows', 'OperatingSystem', 'Microsoft Windows.', VOC, AIMMD + '#/properties/Implementations', []),
    ('Linux', 'Linux', 'OperatingSystem', 'An operating system on the Linux kernel.', VOC, AIMMD + '#/properties/Implementations', []),
    ('MacOS', 'MacOS', 'OperatingSystem', 'Apple macOS.', VOC, AIMMD + '#/properties/Implementations', []),
    ('Debian', 'Debian', 'LinuxDistribution', 'The Debian distribution of Linux.', VOC, AIMMD + '#/properties/Implementations', [('distributionOf', 'Linux')]),
    ('Ubuntu', 'Ubuntu', 'LinuxDistribution', 'The Ubuntu distribution of Linux.', VOC, AIMMD + '#/properties/Implementations', [('distributionOf', 'Linux')]),
    ('RedHat', 'RedHat', 'LinuxDistribution', 'The Red Hat distribution of Linux.', VOC, AIMMD + '#/properties/Implementations', [('distributionOf', 'Linux')]),
    ('Android', 'Android', 'OperatingSystem', 'Google Android.', VOC, AIMMD + '#/properties/Implementations', []),
    ('Zephyr', 'Zephyr', 'RealTimeOperatingSystem', 'The Zephyr real-time operating system.', VOC, AIMMD + '#/properties/Implementations', []),
    ('RTOS', 'RTOS', 'RealTimeOperatingSystem', 'A real-time operating system, not named.', VOC, AIMMD + '#/properties/Implementations', []),
    ('Oniro', 'Oniro', 'OperatingSystem', 'The Oniro operating system.', VOC, AIMMD + '#/properties/Implementations', []),
    ('iOS', 'iOS', 'OperatingSystem', 'Apple iOS.', VOC, AIMMD + '#/properties/Implementations', []),
    ('Basic', 'Basic', 'Profile', 'The Profile whose requirements of Zero Trust are met with the secure transports of the platform and the fingerprints of the MPAI Store, and the Basic API.', WEB + 'conformance/', AIMMD + '#/properties/APIProfile', []),
    ('Secure', 'Secure', 'Profile', 'The Basic Profile and, in addition, roots of trust in hardware, attestation, Secure Storage and the Security API.', WEB + 'conformance/', AIMMD + '#/properties/APIProfile', []),
]

# ---- what the ontology found where the vocabulary and the schemas differ (proposals for this draft)
FINDINGS = []       # 2026-11-29: the six differences found by the first build were fixed in AIF V3.0 (request: "fix the six differences in AIF V3.0")


def ttl():
    out = [f'@prefix aif: <{BASE}> .', '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '@prefix xsd: <http://www.w3.org/2001/XMLSchema#> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-AIF V3.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "3.0" ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-AIF V3.0, chapter Ontology. Every element has its source; elements marked MPAI choice say why."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    for cid, name, parent, d, s, h in CLASSES:
        lines = [f'aif:{cid} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if parent: lines.append(f'rdfs:subClassOf aif:{parent}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, d, s, h in RELATIONS:
        lines = [f'aif:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; rdfs:domain aif:{dom} ; rdfs:range aif:{rng} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, cls, d, s, h, extra in INDIVIDUALS:
        lines = [f'aif:{iid} a owl:NamedIndividual, aif:{cls} ; rdfs:label {q(name)} ; skos:notation {q(name)[:-3]} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'aif:{p} aif:{o}' for p, o in extra]
        out.append(' ;\n    '.join(lines) + ' .')
    return '\n'.join(out) + '\n'


def owl():
    from xml.sax.saxutils import escape as x, quoteattr as qa
    ns = {'rdf': 'http://www.w3.org/1999/02/22-rdf-syntax-ns#', 'rdfs': 'http://www.w3.org/2000/01/rdf-schema#', 'owl': 'http://www.w3.org/2002/07/owl#',
          'skos': 'http://www.w3.org/2004/02/skos/core#', 'dcterms': 'http://purl.org/dc/terms/', 'aif': BASE}
    out = ['<?xml version="1.0" encoding="UTF-8"?>', '<rdf:RDF ' + ' '.join(f'xmlns:{k}="{v}"' for k, v in ns.items()) + '>',
           f'  <owl:Ontology rdf:about="{BASE[:-1]}">', '    <rdfs:label xml:lang="en">Ontology of MPAI-AIF V3.0</rdfs:label>',
           f'    <owl:versionIRI rdf:resource="{BASE[:-1]}"/>', '    <owl:versionInfo>3.0</owl:versionInfo>', f'    <dcterms:source rdf:resource="{WEB}"/>',
           '    <rdfs:comment xml:lang="en">Specified by MPAI-AIF V3.0, chapter Ontology. Every element has its source; elements marked MPAI choice say why.</rdfs:comment>',
           '  </owl:Ontology>']

    def common(name, d, s, h):
        lines = [f'    <rdfs:label xml:lang="en">{x(name)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                 f'    <dcterms:source rdf:resource={qa(s)}/>' if s.startswith('http') else f'    <dcterms:source xml:lang="en">{x(s)}</dcterms:source>']
        if h: lines.append(f'    <rdfs:seeAlso rdf:resource={qa(h)}/>')
        return lines
    for cid, name, parent, d, s, h in CLASSES:
        out += [f'  <owl:Class rdf:about={qa(BASE + cid)}>'] + common(name, d, s, h)
        out += [f'    <rdfs:subClassOf rdf:resource={qa(BASE + parent)}/>'] if parent else []
        out += ['  </owl:Class>']
    for rid, name, dom, rng, d, s, h in RELATIONS:
        out += [f'  <owl:ObjectProperty rdf:about={qa(BASE + rid)}>'] + common(name, d, s, h)
        out += [f'    <rdfs:domain rdf:resource={qa(BASE + dom)}/>', f'    <rdfs:range rdf:resource={qa(BASE + rng)}/>', '  </owl:ObjectProperty>']
    for iid, name, cls, d, s, h, extra in INDIVIDUALS:
        out += [f'  <owl:NamedIndividual rdf:about={qa(BASE + iid)}>', f'    <rdf:type rdf:resource={qa(BASE + cls)}/>', f'    <skos:notation>{x(name)}</skos:notation>']
        out += common(name, d, s, h) + [f'    <aif:{p} rdf:resource={qa(BASE + o)}/>' for p, o in extra] + ['  </owl:NamedIndividual>']
    return '\n'.join(out + ['</rdf:RDF>']) + '\n'


def page():
    e = html.escape
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions', VOC: 'MPAI Ontology V3.0', AIMMD: 'AIM Metadata', AIFMD: 'AIF Metadata'}.get(s, s.replace(WEB, '').strip('/').replace('-', ' ').title() or 'AIF V3.0')
        return f'<a href="{e(s)}">{e(label)}</a>'
    def hold(h):
        if not h: return ''
        return f'<a href="{e(h)}">{e(h.replace(SCH, "").replace("#/properties/", ": ").replace("#/$defs/", ": "))}</a>'
    name = {c[0]: c[1] for c in CLASSES}
    th = '<tr><th>{}</th></tr>'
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
    parts = ['<p>MPAI-AIF V3.0 specifies the ontology of Table 1 to Table 4: the concepts of the AI Framework, their relations, and the values the fields of its Metadata may take. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the field of a Data Type of MPAI-AIF that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             '<p>The values of Table 3 and Table 4 are those of the <a href="' + VOC + '">MPAI Ontology V3.0</a>, which this chapter specifies as part of the ontology of MPAI-AIF V3.0; '
             'Versions 1.0 and 2.0 of the MPAI Ontology are unchanged. The ontology in OWL is at '
             f'<a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference the elements of this ontology by their identifiers, '
             f'which begin with {e(BASE)}.</p>']
    parts.append(table('Table 1 – The classes of the AI Framework', ['Class', 'Is a', 'Definition', 'Source', 'Holder'],
                       [[e(n), e(name.get(p, '')), e(d), src(s), hold(h)] for cid, n, p, d, s, h in CLASSES if cid not in ('ResourcePolicy', 'Resource', 'AuthenticationMethod', 'Protocol', 'TransportProtocol', 'ApplicationProtocol', 'MediaProtocol', 'BluetoothProtocol', 'ProcessorArchitecture', 'OperatingSystem', 'LinuxDistribution', 'RealTimeOperatingSystem')]))
    parts.append(table('Table 2 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source', 'Holder'],
                       [[e(n), e(name[dm]), e(name[rg]), e(d), src(s), hold(h)] for rid, n, dm, rg, d, s, h in RELATIONS]))
    parts.append(table('Table 3 – The classes of the vocabulary of the AIF Metadata', ['Class', 'Is a', 'Definition', 'Source', 'Holder'],
                       [[e(n), e(name.get(p, '')), e(d), src(s), hold(h)] for cid, n, p, d, s, h in CLASSES if cid in ('ResourcePolicy', 'Resource', 'AuthenticationMethod', 'Protocol', 'TransportProtocol', 'ApplicationProtocol', 'MediaProtocol', 'BluetoothProtocol', 'ProcessorArchitecture', 'OperatingSystem', 'LinuxDistribution', 'RealTimeOperatingSystem')]))
    rel = {r[0]: r[1] for r in RELATIONS}
    parts.append(table('Table 4 – The values of the vocabulary', ['Value', 'Is a', 'Definition', 'Related', 'Source', 'Holder'],
                       [[e(n), e(name[c]), e(d), e('; '.join(f'{rel[p]} {o}' for p, o in x)), src(s), hold(h)] for iid, n, c, d, s, h, x in INDIVIDUALS]))
    if FINDINGS: parts.append(table('Table 5 – Where the vocabulary and the Data Types of MPAI-AIF V3.0 differ', ['Element', 'Difference'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    open(os.path.join(here, 'aif.owl'), 'w', encoding='utf-8', newline='\n').write(owl())
    open(os.path.join(here, 'aif.ttl'), 'w', encoding='utf-8', newline='\n').write(ttl())
    open(os.path.join(here, 'aif-ontology.html'), 'w', encoding='utf-8', newline='\n').write(page())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'individuals')
