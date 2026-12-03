r"""The ontology of MPAI-MAS V1.1 (2026-11-29; request: "MPAI-MAS is about remote "media" service as a start but a lot more services. any ontology we can look at?"
- "build the MAS ontology").

One list of elements gives the OWL file - mas.owl in RDF/XML, mas.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

MPAI-MAS V1.1 is MPAI as a Service: a Remote Client Application has a Service Controller Instance created, Modules started in it, data given to and taken from
their Ports - also as Bouts - and everything released. The Controller, the AIMs and Modules, the Ports, the Bouts and the MPAI Store are concepts of MPAI-AIF V3.0;
the Instance Credential, the Trust Anchor, the Cryptographic Instance Identity and the Trust Messages of MPAI-PTF V1.0: this ontology imports their ontologies and
defines what MPAI-MAS adds - the service, its actors, its API and its operations, its planes and its life cycle, the AIM Description.

Services have ontologies of their own. Where one of their concepts is close to one of MPAI-MAS, the ontology states it by skos:closeMatch / skos:relatedMatch with
its identifier; nothing is copied:
  OWL-S 1.2 (W3C Member Submission)            http://www.daml.org/services/owl-s/1.2/{Service,Profile,Process,Grounding}.owl#
  W3C Web of Things Thing Description 1.1      https://www.w3.org/2019/wot/td#, https://www.w3.org/2019/wot/security#, https://www.w3.org/2019/wot/hypermedia#
  W3C DCAT 3                                    http://www.w3.org/ns/dcat#
Definitions are those of the pages read into sources\mas-pages.json on 2026-11-29 and of the schema.

    python ontologies/MAS/V1.1/make_mas_ontology.py      -> beside it: mas.ttl, mas.owl and mas-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/MAS/V1.1/mas#'
OWLS = 'http://www.daml.org/services/owl-s/1.2/'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'ptf': HOST + '/PTF/V1.0/ptf#', 'service': OWLS + 'Service.owl#', 'profile': OWLS + 'Profile.owl#', 'process': OWLS + 'Process.owl#',
       'grounding': OWLS + 'Grounding.owl#', 'td': 'https://www.w3.org/2019/wot/td#', 'wotsec': 'https://www.w3.org/2019/wot/security#', 'hctl': 'https://www.w3.org/2019/wot/hypermedia#',
       'dcat': 'http://www.w3.org/ns/dcat#'}
EXTNAME = {'service': 'OWL-S', 'profile': 'OWL-S', 'process': 'OWL-S', 'grounding': 'OWL-S', 'td': 'WoT TD', 'wotsec': 'WoT Security', 'hctl': 'WoT Hypermedia', 'dcat': 'DCAT'}
IMPORTED = ('aif', 'ptf')
WEB = 'https://mpai.community/standards/mpai-mas/v1-1/'
DEF, ARCH, API, DT = WEB + 'definitions/', WEB + 'architecture-and-operation/', WEB + 'api/', WEB + 'data-types/aim-description/'
SCH = 'https://services.mpai.community/schemas/MAS/V1.1/data/AIMDescription.json'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'mas-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
DEFLINES = [re.sub(r'^[–-]\s*', '- ', l.strip()) for l in PAGES['definitions']['text'].split('\n')]
def d(head, sub=None):
    i = DEFLINES.index(head, DEFLINES.index('Definition'))
    if sub is None: return DEFLINES[i + 1]
    for j in range(i + 1, i + 12):
        if DEFLINES[j] == '- ' + sub: return DEFLINES[j + 1]
    raise KeyError((head, sub))
def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x

CLASSES = []
def cls(cid, name, parents, dfn, src, holder=None, notation=None, matches=(), group='term'):
    CLASSES.append(dict(id=cid, name=name, parents=list(parents), dfn=dfn, src=src, holder=holder, notation=notation, matches=list(matches), group=group))

# ---- 1 the service and its actors
cls('MPAIasAService', 'MPAI as a Service', [], d('MPAI', 'as a Service').replace('(MaaS) ', ''), DEF, None, 'MaaS', [('closeMatch', 'service:Service')])
cls('ServiceControllerInstance', 'Service Controller Instance', ['aif:Controller'], d('Service Controller Instance').replace('(SCI) ', ''), DEF, None, 'SCI', [('relatedMatch', 'td:Thing')])
cls('RemoteClientApplication', 'Remote Client Application', [], d('Remote Client Application').replace('(RCA) ', ''), DEF, None, 'RCA')
cls('APIClient', 'API Client', [], 'The local client through which a Remote Client Application issues HTTPS Requests to the Server API.', CHOICE + ': named by the Architecture ("through the local API Client")')
cls('MASAPIService', 'MAS API Service', [], 'Exposes a REST API allowing Remote Client Applications to use AI Modules as a Service: the Server API, which creates the Service Controller Instances and forwards the requests to them.',
    ARCH, None, None, [('closeMatch', 'dcat:DataService')])
cls('Server', 'Server', [], d('Artificial Intelligence', 'Server'), DEF)
cls('StoreService', 'MPAI Store Service', [], 'Provides a package validation, registration and verification service for AIM Bundles, Metadata and Packages: the MPAI Store as the Service Controller Instance and the Implementers reach it, through the Store API.', ARCH)
cls('DeploymentController', 'Deployment Controller', [], 'Responsible for the provisioning and life cycle management of the resources required for the running of Controllers and AIMs.', ARCH)
cls('DeployedResources', 'Deployed Resources', [], 'The deployed VM and/or containerised resources required for the running of AIMs.', ARCH)
cls('Implementer', 'Implementer', [], 'Who registers with the MPAI Store, receiving an Implementer ID, and submits AIM Bundles for conformance validation and publication.', ARCH)
cls('AIMBundle', 'AIM Bundle', [], 'What an Implementer submits to the MPAI Store: the AIM Metadata containing the implementation package URLs and fingerprints.', ARCH, None, None, [('relatedMatch', 'aif:AIMImplementation')])
cls('Package', 'Package', [], 'The implementation of an AIM, retrieved from the Implementer\'s repository by the provisioned resources and checked for validity by submitting its calculated fingerprint to the MPAI Store before activation.', ARCH)
# ---- the planes, the agreement, the security
cls('ControlPlane', 'Control Plane', [], 'The deployment and control plane, responsible for the creation and termination of the infrastructure, with no access to application data.', ARCH)
cls('DataPlane', 'Data Plane', [], 'The application data plane, responsible for the exchange of application data, which is not exposed to the control plane; it carries the Bouts.', ARCH)
cls('ServiceLevelAgreement', 'Service Level Agreement', [], 'What a Remote Client Application and the MPAI as a Service Provider negotiate and agree before the use of the Server API; it describes the application security paradigm.', API, None, 'SLA')
cls('SecurityParadigm', 'Security Paradigm', [], 'The application security paradigm, chosen from the standard HTTP security paradigms (BASIC, DIGEST, BEARER); not normative.', API, None, None, [('closeMatch', 'wotsec:SecurityScheme')])
cls('TransportLayerSecurity', 'Transport Layer Security', [], d('Transport Layer Security').replace('(TLS) ', '') + ' Every API request uses its most recent version (RFC 8446).', DEF, None, 'TLS')
cls('UniqueUniversalIdentifier', 'Unique Universal Identifier', [], d('Unique Universal Identifier').replace('(UUID) ', '') + ' Recommended for the Service Controller Instance and Module Instance IDs.', DEF, None, 'UUID')
# ---- the API
cls('MASAPI', 'MAS API', [], 'The remote HTTPS-based protocol that exposes the MPAI-AIF Basic API functionality to a Remote Client Application: the minimum profile of its Request and Response Messages.', ARCH, None, None, [('relatedMatch', 'service:ServiceGrounding')])
cls('APIOperation', 'API Operation', [], 'A Request of the MAS API and its Response: an HTTP method on a route under the prefix /MPAI/AIFU, or under the prefix the Service Controller Instance returned.',
    API, None, None, [('relatedMatch', 'td:InteractionAffordance'), ('relatedMatch', 'process:AtomicProcess'), ('relatedMatch', 'hctl:Form')])
cls('RoutePrefix', 'Route Prefix', [], 'The prefix of the routes of the API: /MPAI/AIFU, or the alternative prefix the Controller Initialisation Response may return, to be used in all later Requests for that Service Controller Instance.', API)
cls('PortPath', 'Port Path', [], 'A boundary Port of a Module in a request URL: two path segments, its Data Type in canonical form and its Port Number, under /Input/ or /Output/; the form <DataType>#<PortNumber> is used outside a URL.', API)
cls('Refusal', 'Refusal', [], 'A refusal of a Bout operation: a standard HTTP status code (RFC 9110) with, as body, the MPAI-PTF Error Code of the check that failed.', API, None, None, [('relatedMatch', 'hctl:AdditionalExpectedResponse')])
cls('ServicePhase', 'Service Phase', [], 'A phase of the life cycle of an MPAI as a Service Instance.', ARCH)
cls('ModuleState', 'Module State', [], 'The state of a Module in a Service Controller Instance, with the date of its change, as the Responses of the API give it.', API, None, None, [('relatedMatch', 'aif:Status')])
cls('SigningMode', 'Signing Mode', [], 'How the Service Controller Instance signs the Bout Instances of a Bout it opens on an output Port: each Instance, or a chain at an interval.', API)
cls('ContentType', 'Content Type', [], 'The media type of the data of a Port in the body of a Request or Response: a native JSON object or a compressed JSON object (a Bout Instance).', API)
# ---- the Data Type
cls('AIMDescription', 'AIM Description', [], re.split(r'2\s+Functional', PAGES['aim-description']['text'].split('1 Definition\n')[-1])[0].strip(), DT, SCH, 'MAS-AID', [('relatedMatch', 'profile:Profile')], 'dt')
cls('PortDirection', 'Port Direction', [], 'The direction of the communication flow of a Port of an AIM Description.', DT, SCH, None, [], 'value')
cls('DocumentationType', 'Documentation Type', [], 'The type of a document an AIM Description references.', DT, SCH, None, [], 'value')

INDIVIDUALS = []
def ind(iid, name, c, dfn, src, notation=None, matches=()):
    INDIVIDUALS.append(dict(id=iid, name=name, cls=c, dfn=dfn, src=src, notation=notation or name, matches=list(matches)))
for v, m in [('BASIC', 'wotsec:BasicSecurityScheme'), ('DIGEST', 'wotsec:DigestSecurityScheme'), ('BEARER', 'wotsec:BearerSecurityScheme')]:
    ind('Security' + v.title(), v, 'SecurityParadigm', f'The HTTP security paradigm {v}.', API, v, [('closeMatch', m)])
OPS = [('InitialiseControllerInstance', 'Initialise the Controller Instance', 'POST /MPAI/AIFU/Controller', 'Creates a Service Controller Instance and returns its identifier, the Trust Anchor of its Controller and, where a proof was sent, an Instance Credential.'),
       ('StartModule', 'Start AI Module', 'POST /MPAI/AIFU/{cid}/MODULE/Start', 'Requests the Service Controller Instance to initiate a Module.'),
       ('PauseModule', 'Pause AI Module', 'GET /MPAI/AIFU/{cid}/MODULE/{mid}/Pause', 'Requests the Service Controller Instance to suspend a Module.'),
       ('ModuleStatus', 'AI Module Status', 'GET /MPAI/AIFU/{cid}/MODULE/{mid}', 'Requests the current status of a Module.'),
       ('ResumeModule', 'Resume AI Module', 'GET /MPAI/AIFU/{cid}/MODULE/{mid}/Resume', 'Requests the Service Controller Instance to resume a paused Module.'),
       ('SendInputData', 'Send Input Data', 'POST /MPAI/AIFU/{cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}', 'Delivers input data prepared by the Remote Client Application to an input Port of a Module.'),
       ('ReceiveOutputData', 'Receive Output Data', 'GET /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}', 'Receives the data delivered by an output Port of a Module.'),
       ('OpenBout', 'Open Bout', 'POST /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout', 'Has the Messages of an output Port given as a Bout, signed by the Controller of the Service Controller Instance.'),
       ('GetBout', 'Get Bout', 'GET /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout', 'Returns the Bout in force on an output Port.'),
       ('CloseBout', 'Close Bout', 'DELETE /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout', 'Closes the Bout in force on an output Port: the Service Controller Instance gives the CloseBout Trust Message.'),
       ('GiveBout', 'Give Bout', 'POST /MPAI/AIFU/{cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}/Bout', 'Gives the Service Controller Instance a Bout for an input Port, signed with the key of the Instance Credential; the Service Controller Instance accepts it (AcceptBout).'),
       ('EndBout', 'End Bout', 'POST /MPAI/AIFU/{cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}/Bout/Close', 'Ends the Bout the Remote Client Application gives on an input Port, with the CloseBout Trust Message signed by it.'),
       ('TerminateModule', 'Terminate AI Module', 'GET /MPAI/AIFU/{cid}/MODULE/{mid}/Stop', 'Releases a Module instantiated by the Service Controller Instance.'),
       ('DeleteControllerInstance', 'Delete Remote Controller Instance', 'DELETE /MPAI/AIFU/Controller/{cid}', 'Releases the Service Controller Instance; the Instance Credential of the Remote Client Application is revoked and the Bouts it gives are closed.')]
for iid, name, n, dfn in OPS:
    ind(iid, name, 'APIOperation', dfn, API, n)
for v, dfn in [('404', 'No Bout is in force.'), ('409', 'The Port may not be given as a Bout.'), ('415', 'The Remote Client Application does not accept application/zstd.'),
               ('401', 'The Remote Client Application gives a Bout and holds no valid Instance Credential of the Service Controller Instance.'), ('422', 'The Service Controller Instance refuses a Bout it is given (MPAI-PTF AcceptBout).')]:
    ind('Refusal' + v, v, 'Refusal', dfn, API)
for iid, name, dfn in [('CreationOfInfrastructure', 'Creation of infrastructure', 'Creation of a Controller instance and launch of the desired AI Modules; the responsibility of the control plane.'),
                       ('MessageExchange', 'Message Exchange', 'Delivery of messages to the input Ports and reception from the output Ports of the AI Modules, also as Bouts; the responsibility of the data plane.'),
                       ('TerminationOfInfrastructure', 'Termination of infrastructure', 'Termination of the AI Modules and release of the Controller.')]:
    ind(iid, name, 'ServicePhase', dfn, ARCH)
for v in ('ACTIVE', 'PAUSED'):
    ind('State' + v.title(), v, 'ModuleState', f'The Module State {v}.', API)
ind('SigningEachInstance', 'EachInstance', 'SigningMode', 'Each Bout Instance is signed.', API)
ind('SigningChain', 'Chain', 'SigningMode', 'The Bout Instances are signed as a chain, at the interval ChainInterval.', API)
ind('ContentJSON', 'application/json', 'ContentType', 'A native JSON object.', API)
ind('ContentZstd', 'application/zstd', 'ContentType', 'A compressed JSON object: a Bout Instance, a Zstandard frame (RFC 8878).', API)
for v in ('Input', 'Output'):
    ind('Direction' + v, v, 'PortDirection', f'The value "{v}" of Port Direction.', DT)
for v in ('Specification', 'Manual', 'Tutorial', 'Video'):
    ind('Doc' + v, v, 'DocumentationType', f'The value "{v}" of Documentation Type.', DT)

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('offersAccessTo', 'offers access to', 'MPAIasAService', 'ServiceControllerInstance', 'MPAI as a Service is a Service offering access to a Service Controller Instance.', DEF)
rel('governedBy', 'is governed by', 'MPAIasAService', 'ServiceLevelAgreement', 'The Service Level Agreement is agreed before the use of the Server API.', API)
rel('describesParadigm', 'describes', 'ServiceLevelAgreement', 'SecurityParadigm', 'The application security paradigm is described by the Service Level Agreement.', API)
rel('usesClient', 'uses', 'RemoteClientApplication', 'APIClient', 'The Remote Client Application issues HTTPS Requests to the Server API through the local API Client.', ARCH)
rel('requests', 'requests', 'RemoteClientApplication', 'APIOperation', 'The Remote Client Application issues the Requests of the API.', ARCH)
rel('exposes', 'exposes', 'MASAPIService', 'APIOperation', 'The MAS API Service exposes the API to Remote Client Applications.', ARCH)
rel('implementsAPI', 'implements', 'MASAPIService', 'MASAPI', 'The MAS API Service implements the MAS API.', ARCH)
rel('creates', 'creates', 'MASAPIService', 'ServiceControllerInstance', 'The MAS API Service creates a Controller Instance for the management of the AIMs launched for a Remote Client Application.', ARCH)
rel('activatedBy', 'is activated by', 'ServiceControllerInstance', 'RemoteClientApplication', 'The Service Controller Instance is the instance of a Controller to be activated by the Remote Client Application.', DEF)
rel('launches', 'launches', 'ServiceControllerInstance', 'aif:Module', 'The Service Controller Instance launches the Modules the Remote Client Application asks for, giving each an identity.', ARCH)
rel('retrievesFrom', 'retrieves from', 'ServiceControllerInstance', 'aif:MPAIStore', 'The Service Controller Instance retrieves Descriptions and Components of AIMs from the MPAI Store.', ARCH)
rel('provisionsThrough', 'provisions through', 'ServiceControllerInstance', 'DeploymentController', 'The Service Controller Instance initiates the provisioning and life cycle management of the resources required for the AIM.', ARCH)
rel('provisions', 'provisions', 'DeploymentController', 'DeployedResources', 'The Deployment Controller provisions the resources for the AIM, through installation and configuration to operation.', ARCH)
rel('runsOnServer', 'runs on', 'aif:AIM', 'Server', 'A Server is a remote machine executing one or more AIMs.', DEF)
rel('issuesCredential', 'issues', 'ServiceControllerInstance', 'ptf:InstanceCredential', 'The Service Controller Instance issues an Instance Credential to a Remote Client Application that sent a proof of identity, valid until the Instance is deleted.', API)
rel('givesAnchor', 'gives', 'ServiceControllerInstance', 'ptf:TrustAnchor', 'The Response to the Controller Initialisation gives the Trust Anchor of the Controller of the Service Controller Instance; only from it is it accepted.', API)
rel('provesWith', 'proves its identity with', 'RemoteClientApplication', 'ptf:CryptographicInstanceIdentity', 'A Remote Client Application that will give Bouts on input Ports sends its Cryptographic Instance Identity as proof.', API)
rel('verifiesWith', 'verifies with', 'RemoteClientApplication', 'ptf:TrustAnchor', 'With the public key of the Trust Anchor the Remote Client Application verifies the Bouts the Service Controller Instance gives and the Instance Credential it issues.', API)
rel('givesInput', 'gives data to', 'RemoteClientApplication', 'aif:Port', 'The Remote Client Application delivers data to the input Ports of the launched Modules, in full or as Bout Instances.', ARCH)
rel('takesOutput', 'takes data from', 'RemoteClientApplication', 'aif:Port', 'The Remote Client Application receives the data of the output Ports of the launched Modules, in full or as Bout Instances.', ARCH)
rel('givesBout', 'gives Bout', None, 'aif:Bout', 'The Service Controller Instance gives the Bout of an output Port, a Remote Client Application holding an Instance Credential that of an input Port.', ARCH)
rel('addresses', 'addresses', 'PortPath', 'aif:Port', 'A Port Path names a boundary Port of the Module by its Data Type and Port Number.', API)
rel('describes', 'describes', 'AIMDescription', 'aif:AIM', 'An AIM Description describes an AIM, Basic or Composite, implementation.', DT)
rel('restricts', 'is a restriction of', 'AIMDescription', 'aif:AIMMetadata', 'An AIM Description is a restriction of an AI Module Metadata.', DEF)
rel('selectedFrom', 'is selected from', 'AIMDescription', 'aif:MPAIStore', 'The Server API negotiates through the Store API the selection of appropriate AIM Descriptions.', ARCH)
rel('submits', 'submits', 'Implementer', 'AIMBundle', 'An Implementer submits an AIM Bundle to the MPAI Store for conformance validation and publication.', ARCH)
rel('validatedBy', 'is validated by', 'AIMBundle', 'StoreService', 'The MPAI Store tests the conformance of the code downloaded from the URL declared in the AIM Metadata.', ARCH)
rel('checkedBy', 'is checked by', 'Package', 'StoreService', 'A received Package is checked for validity by submitting its calculated fingerprint to the MPAI Store.', ARCH)
rel('securedBy', 'is secured by', 'APIOperation', 'TransportLayerSecurity', 'All API requests use the most recent version of TLS.', API)
rel('hasPhase', 'has phase', 'MPAIasAService', 'ServicePhase', 'The life cycle of an MPAI as a Service Instance.', ARCH)
rel('inPlane', 'is in plane', 'ServicePhase', None, 'Creation and termination of the infrastructure belong to the control plane, message exchange to the data plane.', ARCH)

# ---- terms MPAI-MAS uses that other Standards own
OWNED = [('Bout', 'aif:Bout'), ('Bout Instance', 'aif:BoutInstance'), ('Dictionary', 'aif:Dictionary'), ('MPAI Store', 'aif:MPAIStore'), ('Port', 'aif:Port'), ('Controller', 'aif:Controller'),
         ('AI Module (Simple or Composite)', 'aif:AIM'), ('Module', 'aif:Module'), ('AIM Metadata', 'aif:AIMMetadata'), ('API Profile (Basic, Secure)', 'aif:Profile'), ('Protocol', 'aif:Protocol'),
         ('Instance Credential', 'ptf:InstanceCredential'), ('Trust Anchor', 'ptf:TrustAnchor'), ('Cryptographic Instance Identity (the proof)', 'ptf:CryptographicInstanceIdentity'),
         ('CloseBout Trust Message', 'ptf:TrustMessage'), ('AcceptBout', 'ptf:OpAcceptBout'), ('Error Code', 'ptf:ErrorCode'), ('Data Exchange Metadata', 'ptf:DataExchangeMetadata')]

FINDINGS = [
    ('Definitions', 'Table 1 has "Artificial Intelligence - Description" ("A restriction of an AI Module Metadata"): the Data Type is the AIM Description. "Artificial Intelligence - Server" and "MPAI - Server" have the same definition. "MPAI - Store" ends with two dots.'),
    ('Actors', 'The Actors in the Scenario list A (MPAI Store Service) twice and have no B.'),
    ('Deployment', 'The resources of an AIM are provisioned by the Deployment Controller (Actor F), the Cloud Management Service (Action 12) and the Deployment Service (Action 13): three names for one actor, or two?'),
    ('Server', 'Server is defined as "a remote machine": the only place where MPAI-MAS names a machine rather than a concept.'),
    ('AIM Description', 'The page says "Profile of the as defined by the Standard" and refers to a "governing section 6.1.1"; the Protocol is "an ontology value" - the Protocols of the MPAI-AIF ontology.'),
    ('Remote Client', 'CAE-ASM V1.0 defines a "Remote Client" (a User Agent ... that runs on the device of a client of MPAI as a Service, MPAI-MAS); MPAI-MAS defines the Remote Client Application. The name differs.'),
    ('Service ontologies', 'OWL-S (Service, Profile, Process, Grounding) and the W3C Web of Things Thing Description (Interaction Affordances, Forms, Security Schemes) cover what MPAI-MAS specifies by its API; DCAT\'s Data Service its MAS API Service. None knows the Controller that runs Modules, nor the MPAI Store: those are MPAI-AIF\'s. Offers, prices and licences of services (schema.org Offer, ODRL, MPEG-21 Media Contract Ontology) are not in MPAI-MAS V1.1.'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'mas:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix mas: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-MAS V1.1"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.1" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-MAS V1.1, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0 and MPAI-PTF V1.0; terms of OWL-S 1.2, the W3C Web of Things Thing Description 1.1 and W3C DCAT 3 are referenced by their identifiers. Every element has its source; elements marked MPAI choice say why."@en .', '']
    for c in CLASSES:
        L = [f'mas:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'mas:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        m = ''.join(f' ;\n    skos:{p} {t(o)}' for p, o in i['matches'])
        out.append(f'mas:{i["id"]} a owl:NamedIndividual, mas:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["notation"])} ; skos:definition {q(i["dfn"])} ; dcterms:source {src(i["src"])}{m} .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES}
    EXTWEB = {'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'), 'ptf': ('MPAI-PTF', 'https://mpai.community/standards/mpai-ptf/v1-0/ontology/')}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n).replace('M P A I', 'MPAI').replace('A I M', 'AIM')
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            p, n = x.split(':', 1)
            if p in EXTWEB: return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
            return f'<a href="{e(ref(x))}">{EXTNAME[p]}: {e(n)}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        return f'<a href="{e(s)}">{e({DEF: "Definitions", ARCH: "Architecture and Operation", API: "API", DT: "AIM Description"}[s])}</a>'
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
    parts = ['<p>MPAI-MAS V1.1 specifies the ontology of Table 1 to Table 6: the service and its actors, its API, its Data Type, their relations and their values. '
             'Every element has a definition and the source of that definition in this Technical Specification. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             '<p>The Controller, the AI Modules, their Ports, the Bouts and the MPAI Store are concepts of MPAI-AIF V3.0; the Instance Credential, the Trust Anchor, the Cryptographic '
             'Instance Identity and the Trust Messages are concepts of MPAI-PTF V1.0. This ontology imports their ontologies (Table 5) and defines what MPAI-MAS adds: '
             'MPAI as a Service, the Service Controller Instance - a Controller - and the Remote Client Application, the actors of the service, its planes, its life cycle, '
             'its Service Level Agreement, its API with its operations, and the AIM Description.</p>',
             '<p>Services have ontologies of their own. Where one of their concepts is close to one of MPAI-MAS, it is given by its identifier: '
             '<a href="http://www.daml.org/services/owl-s/1.2/">OWL-S 1.2</a> (a service, its Profile, its Process, its Grounding), '
             'the W3C <a href="https://www.w3.org/TR/wot-thing-description11/">Web of Things Thing Description 1.1</a> (Interaction Affordances, Forms, Security Schemes) '
             'and W3C <a href="https://www.w3.org/TR/vocab-dcat-3/">DCAT 3</a> (Data Service). Nothing of them is copied.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    rows = lambda grp: [[e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), '; '.join(nm(o) for _, o in c['matches'])]
                        for c in CLASSES if c['group'] == grp]
    H = ['Class', 'Is a', 'Definition', 'Source', 'Close to']
    parts.append(table('Table 1 – The service, its actors and its API', H, rows('term')))
    parts.append(table('Table 2 – The Data Type and its values', H, rows('dt') + rows('value')))
    parts.append(table('Table 3 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    parts.append(table('Table 4 – The values', ['Value', 'Is a', 'Definition', 'Close to'],
                       [[f'<code>{e(i["notation"])}</code>' if i['cls'] == 'APIOperation' else e(i['name']), nm(i['cls']), (e(i['name']) + ': ' if i['cls'] == 'APIOperation' else '') + e(i['dfn']),
                         '; '.join(nm(o) for _, o in i['matches'])] for i in INDIVIDUALS]))
    parts.append(table('Table 5 – The terms MPAI-MAS uses that other Standards own', ['Term', 'Owner'], [[e(a), nm(b)] for a, b in OWNED]))
    parts.append(table('Table 6 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = [c['id'] for c in CLASSES] + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c['id'] for c in CLASSES}
    ok = lambda x: x is None or x in known or ext(x)
    for c in CLASSES: assert all(ok(p) for p in c['parents']) and all(ok(o) for _, o in c['matches']), c['id']
    for r in RELATIONS: assert ok(r['dom']) and ok(r['rng']), r
    for i in INDIVIDUALS: assert i['cls'] in known and all(ok(o) for _, o in i['matches']), i['id']
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'mas.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'mas.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'mas-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
