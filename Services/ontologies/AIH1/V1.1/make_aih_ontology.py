r"""The ontology of AIH-HSP V1.1 (2026-11-29; request: "build the AIH ontology in the V1.1 version", after the review of its taxonomies).

One list of elements gives the OWL file - aih.owl in RDF/XML, aih.ttl the same in Turtle - and the HTML of the chapter "Ontology" of the Technical Specification, so
that they say the same thing. Built as the ontology of MPAI-AIF V3.0 (ontologies\AIF\V3.0\make_aif_ontology.py).

Every element has: a preferred name (the term of AIH-HSP V1.1), a definition, its source (the page of AIH-HSP V1.1 the definition is taken from) and, where it has one, its
holder - the schema of AIH-HSP V1.1 that carries it (for a value, its enumeration). What the taxonomies of V1.1 say as flat lists the ontology says as classes and relations:
the kinds of AIH Data and their hierarchy, the two axes of the Data Users, the de-identification techniques and the Data Status they lead to, the 40 Processing Types as an
operation on a domain of health data, the anomalies and the Risk levels. Where a grouping or a relation is not written in V1.1, it is marked "MPAI choice" with its reason.
Concepts of other Standards (AIM, AIF, AIW: MPAI-AIF) are not defined here. Where a term of the W3C Data Privacy Vocabulary (DPV 2.x, https://w3id.org/dpv#) is close, it
is referenced by its identifier (skos:closeMatch or skos:relatedMatch); nothing of DPV is copied.

    python ontologies/AIH1/V1.1/make_aih_ontology.py      -> beside it: aih.owl, aih.ttl and aih-ontology.html (the chapter's content)
"""
import html, os, re

HOST = 'https://ontologies.mpai.community'                     # as for MPAI-AIF V3.0 (decided on 2026-11-29: the files are uploaded there)
BASE = HOST + '/AIH1/V1.1/aih#'
WEB = 'https://mpai.community/standards/mpai-aih/hsp/v1-1/'
DEF, DT = WEB + 'definitions/', WEB + 'data-types/'
TAX, HPT, PRT = DT + 'aih-taxonomies/', DT + 'aih-data-processing-type/', DT + 'process-types/'
SCH = 'https://services.mpai.community/schemas/AIH1/V1.1/data/'
TAXS = SCH + 'AIHTaxonomies.json#/properties/'
DPV = 'https://w3id.org/dpv#'
CHOICE = 'MPAI choice'

def page(slug): return DT + slug + '/'

# ---- classes: (id, name, parent, definition, source, holder, notation, matches)
#      matches: [(skos property, IRI)]
CLASSES = [
    # the platform and its parts
    ('HealthSecurePlatform', 'Health Secure Platform', None, 'The ICT platform offering AIH services.', DEF, None, None, []),
    ('HealthBackEnd', 'Health Back End', None, 'The part of the Health Secure Platform collecting, storing, and processing health data, and carrying out Federated Learning functions on the AI Models from the Front End.', DEF, None, 'HBE', []),
    ('HealthFrontEnd', 'Health Front End', None, 'The end-user devices collecting and processing personal health data and updating the AI Models received from the Health Secure Platform Back End.', DEF, None, 'HFE', []),
    ('HealthDevice', 'Health Device', None, 'A device from which a Health Front End receives the Health Data of its End User.', page('health-data'), SCH + 'HealthData.json', None, []),
    ('FederatedLearningSystem', 'Federated Learning System', None, 'The system aggregating the data describing each of the AIH Model Instances for the update of a global Model for AIH system-wide distribution.', DEF, SCH + 'FederatedLearn.json', 'FLS', []),
    ('ExternalSource', 'External Source', None, 'A platform other than the Health Secure Platform from which the Health Back End may collect subsidiary data for health-related predictions.', DEF, None, None, []),
    ('SecureDataVault', 'Secure Data Vault', None, 'A repository that holds several types of data in an encrypted format; access to the data is controlled by the user through the presentation of appropriate credentials.', DEF, None, None, []),
    ('Blockchain', 'Blockchain', None, 'A shared immutable ledger stored on a peer-to-peer network of computers.', DEF, None, None, []),
    ('SmartContract', 'Smart Contract', None, 'A Program stored on a Blockchain that runs when activated by an external entity, e.g., a User or another Smart Contract.', DEF, None, None, []),
    ('Service', 'Service', None, 'Software functionality, or a set of software functionalities, such as the retrieval of specified information or the execution of a set of operations.', DEF, None, None, []),
    ('Token', 'Token', None, 'Service-specific Data provided by the Back End to a User who registers with the Back End to enable the User to access specific Services.', page('tokens'), SCH + 'Tokens.json', None, []),
    # Users: one class, two axes (the Data Users of the taxonomy mix a kind of organisation and a role)
    ('User', 'User', None, 'Any entity involved in or accessing the Health Secure Platform.', DEF, SCH + 'UserProfile.json', None, []),
    ('EndUser', 'End User', 'User', 'The holder of a Health Front End instance; individual who interacts with the AIH platform, primarily via a personal device, providing personal health data and receiving personalised data.', DEF, TAXS + 'DataUser', 'End User', [('closeMatch', DPV + 'DataSubject')]),
    ('ThirdPartyUser', 'Third-Party User', 'User', 'An Entity - excluding the AIH System and the End User - accessing the Health Back End to process some stored AIH Data.', DEF, SCH + 'ThirdPartyUserProfile.json', None, []),
    ('DataUserRole', 'Data User Role', None, 'The role a User has towards the AIH Data of an End User.', CHOICE + ': the Data Users of the taxonomy are of two kinds - roles and kinds of entity - which a User may combine (a Clinical Entity authorised by an End User)', TAXS + 'DataUser', None, []),
    ('AuthorisedEntity', 'Authorised Entity', 'ThirdPartyUser', 'Entity that has been authorised by an End User to process some of their AIH Data.', TAX, TAXS + 'DataUser', 'Authorised Entity', []),
    ('Caregiver', 'Caregiver', 'ThirdPartyUser', 'Health providers that interact with the Health Secure Platform to provide health and care services to specific End Users (nurses, caregivers, etc.).', TAX, TAXS + 'DataUser', 'Caregiver', []),
    ('EntityKind', 'Entity Kind', None, 'The kind of entity a Third-Party User is.', CHOICE + ': the second axis of the Data Users of the taxonomy (see Data User Role)', TAXS + 'DataUser', None, []),
    ('NonProfitEntity', 'Non-Profit Entity', 'ThirdPartyUser', 'Entity that is non-profit, e.g., a university.', TAX, TAXS + 'DataUser', 'Non-Profit Entity', [('closeMatch', DPV + 'NonProfitOrganisation')]),
    ('ProfitEntity', 'Profit Entity', 'ThirdPartyUser', 'Entity that is for profit, e.g., a pharmaceutical company.', TAX, TAXS + 'DataUser', 'Profit Entity', [('closeMatch', DPV + 'ForProfitOrganisation')]),
    ('ClinicalEntity', 'Clinical Entity', 'ThirdPartyUser', 'Entity that looks after the health of patients.', TAX, TAXS + 'DataUser', 'Clinical Entity', [('closeMatch', DPV + 'HealthcareOrganisation')]),
    # the data
    ('HealthData', 'Health Data', None, "End User's Data received by a Health Front End from a Health Device.", page('health-data'), SCH + 'HealthData.json', 'AIH-HLD', []),
    ('AIHData', 'AIH Data', None, 'Data that a Health Front End produces by combining Health Data with a Model Licence; it may be processed locally and then sent to the Health Back End.', page('aih-data'), SCH + 'AIHData.json', 'AIH-AHD', []),
    ('ProcessedAIHData', 'Processed AIH Data', 'AIHData', 'AIH Data that has undergone processing by an AIH Data Processing AIM designed to perform transformative procedures such as extract features, assess disease evolution, etc.', DEF, None, None, []),
    ('TimeSeriesData', 'Time Series Data', None, 'A collection of data points collected over time (e.g., heartbeats per minute, brain electrical activity, electrocardiogram).', DEF, None, None, []),
    ('PersonallyIdentifiableInformation', 'Personally Identifiable Information', None, "Any data that can be used to distinguish or trace an individual's identity, either alone or when combined with other information.", DEF, None, 'PII', [('closeMatch', DPV + 'PersonalData')]),
    ('Provenance', 'Provenance', None, 'A record trail that accounts for the origin of a piece of data together with an explanation of how and why it got to the present place.', DEF, None, None, []),
    # the Data Classes: the Data Types of AIH Data Objects
    ('AIHDataObject', 'AIH Data Object', None, 'The data of a kind that AIH Data carries, identified by its Data Type (an AIH Data Class).', TAX, TAXS + 'DataClass', None, []),
    ('BehaviouralSignalObject', 'Behavioural Signal Object', 'AIHDataObject', 'Observable human behavioural activity captured through sensors or digital interaction systems.', TAX, SCH + 'BehaviouralSignalObject.json', 'AIH-BSO', []),
    ('ClinicalRecordObject', 'Clinical Record Object', 'AIHDataObject', 'Symbolic health information such as diagnoses, observations, procedures, medications, and laboratory results.', TAX, SCH + 'ClinicalRecordObject.json', 'AIH-CRO', []),
    ('EHRObject', 'EHR Object', 'AIHDataObject', 'Electronic Health Record of a person.', TAX, SCH + 'EHRObject.json', 'AIH-EHO', []),
    ('MedicalImagingObject', 'Medical Imaging Object', 'AIHDataObject', 'Spatially organised visual representations of anatomical or functional structures.', TAX, SCH + 'MedicalImagingObject.json', 'AIH-MDI', []),
    ('OmicsObject', 'Omics Object', 'AIHDataObject', 'Molecular-level biological information derived from assays such as whole-genome sequencing, whole-exome sequencing, etc.', TAX, SCH + 'OmicsObject.json', 'AIH-GOM', []),
    ('PhysiologicalSignalObject', 'Physiological Signal Object', 'AIHDataObject', 'Biosignals captured from physiological processes whose primary structure is a sampled temporal sequence representing time-series measurements acquired from sensors.', TAX, SCH + 'PhysiologicalSignalObject.json', 'AIH-PSO', []),
    ('NeurophysiologicalSignalObject', 'Neurophysiological Signal Object', 'AIHDataObject', 'Biosignals captured from neural or neuro-cognitive processes.', TAX, SCH + 'NeurophysiologicalSignalObject.json', 'AIH-NSO', []),
    ('ECGObject', 'ECG Object', 'PhysiologicalSignalObject', 'Electrical activity of the heart recorded over time.', TAX, SCH + 'ECGObject.json', 'AIH-ECO', []),
    ('EEGObject', 'EEG Object', 'NeurophysiologicalSignalObject', 'Electrical activity of the brain recorded over time.', TAX, SCH + 'EEGObject.json', 'AIH-EEO', []),
    # Licences
    ('Licence', 'Licence', None, 'Document that creates a bond between a User, their AIH Data, the Health Back Ends, and any Third-Party User expressed by the conditions that regulate the access to that data.', DEF, None, None, []),
    ('ModelLicence', 'Model Licence', 'Licence', 'The AIH Data Licence that a Health Front End sends to the Health Back End.', page('model-licence'), SCH + 'ModelLicence.json', 'AIH-MDL', []),
    ('BlockchainLicence', 'Blockchain Licence', 'SmartContract', 'The Smart Contract in which the Blockchain stores a Model Licence.', page('blockchain-licence'), SCH + 'BlockchainLicence.json', 'AIH-BCL', []),
    # models
    ('AIHModel', 'AIH Model', None, 'An AIM trained model for processing AIH Data.', DEF, None, None, []),
    ('AIHModelInstance', 'AIH Model Instance', None, 'A local End User instance of the AIH Model.', DEF, SCH + 'FederatedLearn.json', None, []),
    # processes
    ('Process', 'Process', None, 'What the Health Secure Platform does with AIH Data: one of the Process Types.', PRT, SCH + 'ProcessTypes.json', None, []),
    ('Access', 'Access', 'Process', 'The process of a User or a Service to perform a data operation or function on the Health Secure Platform.', DEF, None, None, []),
    ('Audit', 'Audit', 'Process', 'Process that determines if the services are safeguarding licencing and maintaining data integrity and privacy.', DEF, SCH + 'Audit.json', None, []),
    ('Authentication', 'Authentication', 'Process', 'Process of verifying and attesting the identification of a User or a Service.', DEF, None, None, []),
    ('Anonymisation', 'Anonymisation', 'Process', 'The process of removing or transforming personally identifiable information from data to make it impossible to identify an individual, even with additional information.', DEF, SCH + 'DeIDAndAnonym.json', None, [('closeMatch', DPV + 'Anonymisation')]),
    ('DeIdentification', 'De-identification', 'Anonymisation', 'A mechanism that breaks the link between data and the individual with whom the data is initially associated; a type of data anonymisation.', DEF, SCH + 'DeIDAndAnonym.json', None, [('closeMatch', DPV + 'Deidentification')]),
    ('Pseudonymisation', 'Pseudonymisation', 'Process', 'The processing of personal data in such a way that the data can no longer be attributed to a specific individual without the use of additional information, provided that this additional information is kept separately and is subject to technical and organisational measures to ensure non-attribution.', DEF, None, None, [('closeMatch', DPV + 'Pseudonymisation')]),
    # the taxonomies as classes of values
    ('ProcessType', 'Process Type', None, 'A Type of Processing that can be performed on AIH Data.', PRT, SCH + 'ProcessTypes.json', None, []),
    ('DataStatus', 'Data Status', None, 'The state of AIH Data in terms of Anonymised, Pseudonymised, Identified.', TAX, TAXS + 'DataStatus', None, []),
    ('DataUsage', 'Data Usage', None, 'A type of authorised usage of AIH Data.', TAX, TAXS + 'DataUsage', None, []),
    ('DisclosureUsage', 'Disclosure Usage', 'DataUsage', 'A Data Usage that says to whom, and in which state, the processed data may be made known.', CHOICE + ': the Data Usages of the taxonomy are of two kinds - who may see the processed data, and for what purpose it may be used', TAXS + 'DataUsage', None, []),
    ('PurposeUsage', 'Purpose Usage', 'DataUsage', 'A Data Usage that says for what purpose, and by whom, the processed data may be used.', CHOICE + ': the second kind of the Data Usages (see Disclosure Usage)', TAXS + 'DataUsage', None, [('relatedMatch', DPV + 'Purpose')]),
    ('DeIDAndAnonymAlgorithm', 'DeID and Anonym Algorithm', None, 'A De-identification and Anonymisation Algorithm.', TAX, TAXS + 'DataProcessTechnique', None, []),
    ('TransformationTechnique', 'Transformation Technique', 'DeIDAndAnonymAlgorithm', 'An Algorithm that changes or removes values of the data.', CHOICE + ': the Algorithms of the taxonomy are of four kinds - transformations, privacy models, cryptographic methods, synthesis - which lead to different Data Statuses', TAXS + 'DataProcessTechnique', None, []),
    ('PrivacyModel', 'Privacy Model', 'DeIDAndAnonymAlgorithm', 'An Algorithm stated as a guarantee on the data that results (k-anonymity, l-diversity, differential privacy), met by transformations.', CHOICE + ': see Transformation Technique', TAXS + 'DataProcessTechnique', None, []),
    ('CryptographicTechnique', 'Cryptographic Technique', 'DeIDAndAnonymAlgorithm', 'An Algorithm that encrypts or hashes the data.', CHOICE + ': see Transformation Technique', TAXS + 'DataProcessTechnique', None, []),
    ('DataSynthesis', 'Data Synthesis', 'DeIDAndAnonymAlgorithm', 'An Algorithm that produces new data in place of the original.', CHOICE + ': see Transformation Technique', TAXS + 'DataProcessTechnique', None, []),
    ('DataAnomaly', 'Data Anomaly', None, 'A class of alert messages caused by anomalies in health data.', TAX, TAXS + 'DataAnomaly', None, []),
    ('PatternAnomaly', 'Pattern Anomaly', 'DataAnomaly', 'An anomaly defined by how data deviate from the rest of the data (a point, in a context, a set).', CHOICE + ': the Anomalies of the taxonomy are of two kinds - by the pattern of the data, and by the medical condition that causes them', TAXS + 'DataAnomaly', None, []),
    ('ConditionAnomaly', 'Condition Anomaly', 'DataAnomaly', 'An anomaly defined by the medical condition that causes it.', CHOICE + ': see Pattern Anomaly', TAXS + 'DataAnomaly', None, []),
    ('Risk', 'Risk', None, 'A Risk classified according to the Manchester Triage System.', TAX, TAXS + 'Risk', None, []),
    ('ARAData', 'ARA Data', None, 'Data describing anomaly in and risk from AIH Data.', page('ara-data'), SCH + 'ARAData.json', 'AIH-ARD', []),
    ('ProcessingType', 'AIH Data Processing Type', None, 'The kind of health state inferred from health data as a result of processing.', HPT, SCH + 'AIHDataProcessingType.json', 'AIH-HPT', []),
    ('InferenceOperation', 'Inference Operation', None, 'What an AIH Data Processing Type does with a health state: detects, classifies, quantifies, characterises, monitors, predicts, derives or assesses it.', CHOICE + ': each of the 40 names of the AIH Data Processing Types is an operation on a domain of health data; the ontology says the two', SCH + 'AIHDataProcessingType.json', None, []),
    ('HealthDataDomain', 'Health Data Domain', None, 'The kind of health data an AIH Data Processing Type infers from: health data of any kind, behavioural, clinical, molecular, imaging, neural or physiological.', HPT, SCH + 'AIHDataProcessingType.json', None, []),
]

# ---- relations: (id, name, domain, range, definition, source, holder)
RELATIONS = [
    ('partOf', 'is part of', 'HealthBackEnd', 'HealthSecurePlatform', 'The Health Back End and the Health Front Ends are the parts of the Health Secure Platform.', DEF, None),
    ('holds', 'holds', 'EndUser', 'HealthFrontEnd', 'An End User is the holder of a Health Front End instance.', DEF, None),
    ('receivesFrom', 'receives Health Data from', 'HealthFrontEnd', 'HealthDevice', 'A Health Front End receives the Health Data of its End User from Health Devices.', page('health-data'), SCH + 'HealthData.json'),
    ('produces', 'produces', 'HealthFrontEnd', 'AIHData', 'A Health Front End produces AIH Data by combining Health Data with a Model Licence.', page('aih-data'), SCH + 'AIHData.json'),
    ('combines', 'combines', 'AIHData', 'HealthData', 'AIH Data combines Health Data with a Model Licence.', page('aih-data'), SCH + 'AIHData.json'),
    ('underLicence', 'is under', 'AIHData', 'ModelLicence', 'AIH Data carries the Model Licence of its End User.', page('aih-data'), SCH + 'AIHData.json'),
    ('hasDataClass', 'is of Data Class', 'AIHData', 'AIHDataObject', 'AIH Data carries data of one of the AIH Data Classes.', TAX, TAXS + 'DataClass'),
    ('hasStatus', 'has Data Status', 'AIHData', 'DataStatus', 'AIH Data is Identified, Pseudonymised or Anonymised.', TAX, TAXS + 'DataStatus'),
    ('allowsUsage', 'allows Usage', 'Licence', 'DataUsage', 'A Licence states the Data Usages it allows.', page('model-licence'), SCH + 'ModelLicence.json'),
    ('allowsUser', 'allows User', 'Licence', 'User', 'A Licence states the Users that may access the AIH Data, by their kind and role.', DEF, SCH + 'ModelLicence.json'),
    ('allowsProcess', 'allows Process Type', 'Licence', 'ProcessType', 'A Licence states the Process Types that may be performed on the AIH Data.', page('licence-confirm'), SCH + 'LicenceConfirm.json'),
    ('storedAs', 'is stored as', 'ModelLicence', 'BlockchainLicence', 'The Blockchain stores a Model Licence as a Smart Contract, the Blockchain Licence.', page('blockchain-licence'), SCH + 'BlockchainLicence.json'),
    ('storedOn', 'is stored on', 'SmartContract', 'Blockchain', 'A Smart Contract is a Program stored on a Blockchain.', DEF, None),
    ('confirms', 'confirms', 'BlockchainLicence', 'Process', 'The Blockchain confirms that a Process of a Process Type on AIH Data conforms with the Blockchain Licence.', page('licence-confirm'), SCH + 'LicenceConfirm.json'),
    ('ofType', 'is of Process Type', 'Process', 'ProcessType', 'A Process is of one of the Process Types.', PRT, SCH + 'ProcessTypes.json'),
    ('accesses', 'accesses', 'ThirdPartyUser', 'HealthBackEnd', 'A Third-Party User accesses the Health Back End to process some stored AIH Data.', DEF, None),
    ('givenTokens', 'is given', 'User', 'Token', 'A User who registers with the Health Back End is given Tokens to access specific Services.', page('tokens'), SCH + 'Tokens.json'),
    ('hasRole', 'has role', 'User', 'DataUserRole', 'A User has a role towards the AIH Data of an End User.', CHOICE + ': the first axis of the Data Users', TAXS + 'DataUser'),
    ('hasEntityKind', 'is of kind', 'ThirdPartyUser', 'EntityKind', 'A Third-Party User is an entity of a kind.', CHOICE + ': the second axis of the Data Users', TAXS + 'DataUser'),
    ('updates', 'updates', 'HealthFrontEnd', 'AIHModelInstance', 'A Health Front End updates the AI Models received from the Health Back End: its AIH Model Instance.', DEF, None),
    ('instanceOf', 'is an instance of', 'AIHModelInstance', 'AIHModel', 'An AIH Model Instance is a local End User instance of the AIH Model.', DEF, None),
    ('aggregates', 'aggregates', 'FederatedLearningSystem', 'AIHModelInstance', 'The Federated Learning System aggregates the data describing each of the AIH Model Instances for the update of a global Model.', DEF, SCH + 'FederatedLearn.json'),
    ('collectsFrom', 'collects from', 'HealthBackEnd', 'ExternalSource', 'The Health Back End may collect subsidiary data from External Sources.', DEF, None),
    ('appliesAlgorithm', 'applies', 'Anonymisation', 'DeIDAndAnonymAlgorithm', 'A De-identification or Anonymisation applies an Algorithm.', page('de-id-and-anonym'), SCH + 'DeIDAndAnonym.json'),
    ('leadsTo', 'leads to', 'DeIDAndAnonymAlgorithm', 'DataStatus', 'An Algorithm leads to a Data Status of the data it is applied to: what it does to the link between the data and the End User.',
     CHOICE + ': from the Definitions of Anonymisation and Pseudonymisation - an Algorithm that keeps a way back to the End User (a mapping, a hash of an identifier) leads to Pseudonymised data; one that removes it leads towards Anonymised data, whether it does depends on the data and on the Privacy Model met', None),
    ('requiresStatus', 'requires', 'DisclosureUsage', 'DataStatus', 'A Disclosure Usage requires the processed data to have a Data Status.', TAX, TAXS + 'DataUsage'),
    ('restrictedTo', 'is restricted to', 'PurposeUsage', 'User', 'A Purpose Usage restricts the use of the processed data to some Users.', TAX, TAXS + 'DataUsage'),
    ('hasRisk', 'has Risk', 'ARAData', 'Risk', 'ARA Data says the Risk that an anomaly in AIH Data presents.', page('ara-data'), SCH + 'ARAData.json'),
    ('hasAnomaly', 'has Anomaly', 'ARAData', 'DataAnomaly', 'ARA Data says the anomaly found in AIH Data.', page('ara-data'), SCH + 'ARAData.json'),
    ('moreUrgentThan', 'is more urgent than', 'Risk', 'Risk', 'A Risk level is more urgent than the next one: Red, Orange, Yellow, Green, Blue.', TAX, TAXS + 'Risk'),
    ('hasOperation', 'has operation', 'ProcessingType', 'InferenceOperation', 'The operation an AIH Data Processing Type performs on a health state.', CHOICE + ': see Inference Operation', SCH + 'AIHDataProcessingType.json'),
    ('hasDomain', 'has domain', 'ProcessingType', 'HealthDataDomain', 'The kind of health data an AIH Data Processing Type infers from.', HPT, SCH + 'AIHDataProcessingType.json'),
    ('domainOf', 'is the domain of', 'HealthDataDomain', 'AIHDataObject', 'The AIH Data Classes whose data a Health Data Domain is.', CHOICE + ': the domains named by the Definition of the AIH Data Processing Types, related to the AIH Data Classes of the taxonomy that have the same names', None),
]

# ---- individuals: (id, name, class, definition, source, holder, extra relations, matches)
U = TAXS + 'DataUsage'
T = TAXS + 'DataProcessTechnique'
A = TAXS + 'DataAnomaly'
K = TAXS + 'Risk'
INDIVIDUALS = [
    # the axes of the Data Users, as values
    ('RoleEndUser', 'End User', 'DataUserRole', 'The End User whose AIH Data it is.', TAX, TAXS + 'DataUser', [], []),
    ('RoleAuthorised', 'Authorised Entity', 'DataUserRole', 'A User an End User has authorised to process some of their AIH Data.', TAX, TAXS + 'DataUser', [], []),
    ('RoleCaregiver', 'Caregiver', 'DataUserRole', 'A User providing health and care services to specific End Users.', TAX, TAXS + 'DataUser', [], []),
    ('KindNonProfit', 'Non-Profit Entity', 'EntityKind', 'An entity that is non-profit, e.g., a university.', TAX, TAXS + 'DataUser', [], [('closeMatch', DPV + 'NonProfitOrganisation')]),
    ('KindProfit', 'Profit Entity', 'EntityKind', 'An entity that is for profit, e.g., a pharmaceutical company.', TAX, TAXS + 'DataUser', [], [('closeMatch', DPV + 'ForProfitOrganisation')]),
    ('KindClinical', 'Clinical Entity', 'EntityKind', 'An entity that looks after the health of patients.', TAX, TAXS + 'DataUser', [], [('closeMatch', DPV + 'HealthcareOrganisation')]),
    # Data Status
    ('Anonymised', 'Anonymised', 'DataStatus', 'AIH Data that has undergone Anonymisation: AIH Data may be used if Anonymised.', TAX, TAXS + 'DataStatus', [], [('closeMatch', DPV + 'AnonymisedData')]),
    ('Pseudonymised', 'Pseudonymised', 'DataStatus', 'AIH Data that has undergone Pseudonymisation: AIH Data may be used if Pseudonymised.', TAX, TAXS + 'DataStatus', [], [('closeMatch', DPV + 'PseudonymisedData')]),
    ('Identified', 'Identified', 'DataStatus', 'AIH Data of an Identified End User: AIH Data may be used for an Identified End User.', TAX, TAXS + 'DataStatus', [], []),
    # Data Usage
    ('Unrestricted', 'Unrestricted', 'DisclosureUsage', 'The processed data is open to public or semi-public consultation.', TAX, U, [], []),
    ('PublishedPseudonymised', 'Pseudonymised', 'DisclosureUsage', 'The processed data may be published if End User identities are pseudonymised.', TAX, U, [('requiresStatus', 'Pseudonymised')], []),
    ('PublishedAnonymised', 'Anonymised', 'DisclosureUsage', 'The processed data may be published if End User identities are anonymised.', TAX, U, [('requiresStatus', 'Anonymised')], []),
    ('Research', 'Research', 'PurposeUsage', 'The processed data may be published if the publication is made on a journal to report research results.', TAX, U, [], [('closeMatch', DPV + 'ScientificResearch')]),
    ('PatientUse', 'Patient Use', 'PurposeUsage', 'The processed data may only be used by the patient or by individuals authorised by the patient.', TAX, U, [], []),
    ('HealthCare', 'Health Care', 'PurposeUsage', 'The processed data may only be used by a Clinical Entity for health-related purposes in the Clinical Entity.', TAX, U, [], []),
    # DeID and Anonym Algorithms
    ('DataMasking', 'Data Masking', 'TransformationTechnique', 'Replaces sensitive data with altered values while preserving the original data structure and format.', TAX, T, [('leadsTo', 'Pseudonymised')], []),
    ('DataAggregation', 'Data Aggregation', 'TransformationTechnique', 'Combines multiple data records into summary values to reduce individual data exposure.', TAX, T, [('leadsTo', 'Anonymised')], [('relatedMatch', DPV + 'Aggregate')]),
    ('Generalisation', 'Generalisation', 'TransformationTechnique', 'Substitutes specific data values with broader categories to reduce identifiability.', TAX, T, [('leadsTo', 'Anonymised')], []),
    ('Perturbation', 'Perturbation', 'TransformationTechnique', 'Introduces controlled modifications or noise into data to prevent accurate inference of original values.', TAX, T, [('leadsTo', 'Anonymised')], []),
    ('Tokenisation', 'Tokenisation', 'TransformationTechnique', 'Replaces sensitive data with surrogate tokens, with original values stored in a secure mapping.', TAX, T, [('leadsTo', 'Pseudonymised')], []),
    ('RemovalOfIdentifiers', 'Removal of Identifiers', 'TransformationTechnique', 'Deletes direct identifiers from a dataset to reduce the likelihood of re-identification.', TAX, T, [('leadsTo', 'Pseudonymised')], [('relatedMatch', DPV + 'DataRedaction')]),
    ('KAnonymity', 'K-Anonymity', 'PrivacyModel', 'Ensures each record is indistinguishable from at least k-1 others based on quasi-identifiers.', TAX, T, [('leadsTo', 'Anonymised')], []),
    ('LDiversity', 'L-Diversity', 'PrivacyModel', 'Ensures that multiple distinct sensitive values exist within each k-anonymous group.', TAX, T, [('leadsTo', 'Anonymised')], []),
    ('DifferentialPrivacy', 'Differential Privacy', 'PrivacyModel', 'Provides formal guarantees by limiting the influence of any single data subject through calibrated noise.', TAX, T, [('leadsTo', 'Anonymised')], [('closeMatch', DPV + 'DifferentialPrivacy')]),
    ('Hashing', 'Hashing', 'CryptographicTechnique', 'Applies a one-way cryptographic transformation that prevents recovery of the original data.', TAX, T, [('leadsTo', 'Pseudonymised')], [('closeMatch', DPV + 'HashFunctions')]),
    ('HomomorphicEncryption', 'Homomorphic Encryption', 'CryptographicTechnique', 'Enables computation on encrypted data and returns encrypted results without plaintext exposure.', TAX, T, [], [('closeMatch', DPV + 'HomomorphicEncryption')]),
    ('SyntheticDataGeneration', 'Synthetic Data Generation', 'DataSynthesis', 'Produces artificial data exhibiting statistical similarity to real data without representing real individuals.', TAX, T, [('leadsTo', 'Anonymised')], [('relatedMatch', DPV + 'SyntheticData')]),
    # Data Anomalies (the examples of the taxonomy as skos:example)
    ('PointAnomaly', 'Point Anomaly', 'PatternAnomaly', 'Individual data points that deviate significantly from the rest of the dataset. Example: sudden spikes in heart rate or blood pressure readings.', TAX, A, [], []),
    ('ContextualAnomaly', 'Contextual Anomaly', 'PatternAnomaly', 'Anomalous data points in a specific context, which may be normal in another. Example: elevated heart rate during sleep versus during exercise.', TAX, A, [], []),
    ('CollectiveAnomaly', 'Collective Anomaly', 'PatternAnomaly', 'A set of related data points that collectively deviate from the expected pattern. Example: a series of abnormal ECG readings indicating a potential cardiac event.', TAX, A, [], []),
    ('MedicalConditionAnomaly', 'Medical Condition Anomaly', 'ConditionAnomaly', 'Abnormalities in patient data due to medical conditions. Examples: seizures, falls, arrhythmias, atrial fibrillation, ventricular tachycardia.', TAX, A, [], []),
    # Risk
    ('Red', 'Red', 'Risk', 'Emergency. Critical situations that require immediate attention.', TAX, K, [('moreUrgentThan', 'Orange')], []),
    ('Orange', 'Orange', 'Risk', 'Very urgent. Patients who need quick attention but whose condition is not immediately life-threatening.', TAX, K, [('moreUrgentThan', 'Yellow')], []),
    ('Yellow', 'Yellow', 'Risk', 'Urgent. The patient needs care, but the condition is not serious.', TAX, K, [('moreUrgentThan', 'Green')], []),
    ('Green', 'Green', 'Risk', 'Less urgent. Patients with less severe conditions that can wait a bit longer for care.', TAX, K, [('moreUrgentThan', 'Blue')], []),
    ('Blue', 'Blue', 'Risk', 'Non-urgent. Patients whose conditions are not urgent and can wait for care.', TAX, K, [], []),
    # Process Types
    ('Store', 'Store', 'ProcessType', 'Store AIH Data.', PRT, SCH + 'ProcessTypes.json', [], []),
    ('Auditing', 'Auditing', 'ProcessType', 'Audit the Processing of AIH Data.', PRT, SCH + 'ProcessTypes.json', [], []),
    ('DeIDAndAnonym', 'DeIDAndAnonym', 'ProcessType', 'De-Identify and Anonymise AIH Data.', PRT, SCH + 'ProcessTypes.json', [], []),
    ('AIHDataProcessing', 'AIHDataProcessing', 'ProcessType', 'Process AIH Data.', PRT, SCH + 'ProcessTypes.json', [], []),
    ('LicenceChange', 'LicenceChange', 'ProcessType', 'Change a Licence.', PRT, SCH + 'ProcessTypes.json', [], []),
]

# the operations and domains of the AIH Data Processing Types (MPAI choice: read from their names), and the 40 types
OPERATIONS = [('Detection', 'Detection of the presence of a state, a condition, an event or a structure.'), ('Classification', 'Classification into a state or category.'),
              ('Quantification', 'Quantification of a measure, a parameter or an extent.'), ('Characterisation', 'Derivation of characteristic properties, patterns, profiles or signatures.'),
              ('Monitoring', 'Assessment of an evolution over time.'), ('Prediction', 'Prediction of a future state, outcome or risk.'),
              ('Derivation', 'Derivation of a phenotype, an outcome or a state from data.'), ('Assessment', 'Assessment of a risk or a prognosis.')]
DOMAINS = [('AnyHealthData', 'Health data of any kind', 'Health-relevant states inferred independently of the kind of data.', []),
           ('BehaviouralData', 'Behavioural data', 'Data of human behaviour.', ['BehaviouralSignalObject']),
           ('ClinicalData', 'Clinical data', 'Data of clinical records.', ['ClinicalRecordObject', 'EHRObject']),
           ('MolecularData', 'Biological (omics) data', 'Molecular-level biological data.', ['OmicsObject']),
           ('ImagingData', 'Imaging data', 'Medical images.', ['MedicalImagingObject']),
           ('NeuralData', 'Neurophysiological data', 'Data of neural or neuro-cognitive processes.', ['NeurophysiologicalSignalObject', 'EEGObject']),
           ('PhysiologicalData', 'Physiological data', 'Data of physiological processes.', ['PhysiologicalSignalObject', 'ECGObject'])]
for oid, d in OPERATIONS:
    INDIVIDUALS.append((oid, oid, 'InferenceOperation', d, CHOICE + ': read from the names of the AIH Data Processing Types', SCH + 'AIHDataProcessingType.json', [], []))
for did, name, d, classes in DOMAINS:
    INDIVIDUALS.append((did, name, 'HealthDataDomain', d, HPT, SCH + 'AIHDataProcessingType.json', [('domainOf', c) for c in classes], []))
PROCESSING = [   # (value, definition, operation, domain) - the 40 values of AIH-HPT, their definitions as the page gives them
    ('HealthStateDetection', 'Detection of the presence of a health-relevant state or condition.', 'Detection', 'AnyHealthData'),
    ('HealthStateClassification', 'Classification of an individual into a health-relevant state or category.', 'Classification', 'AnyHealthData'),
    ('HealthStateQuantification', 'Quantification of a health-relevant measure or parameter.', 'Quantification', 'AnyHealthData'),
    ('HealthStateCharacterisation', 'Derivation of characteristic properties of a health state.', 'Characterisation', 'AnyHealthData'),
    ('HealthStateMonitoring', 'Assessment of the evolution of a health state over time.', 'Monitoring', 'AnyHealthData'),
    ('HealthStatePrediction', 'Prediction of a future health state or outcome.', 'Prediction', 'AnyHealthData'),
    ('HealthPhenotypeDerivation', 'Derivation of a health phenotype from health data.', 'Derivation', 'AnyHealthData'),
    ('BehaviouralStateDetection', 'Detection of behaviour indicative of a health-relevant condition.', 'Detection', 'BehaviouralData'),
    ('BehaviouralStateClassification', 'Classification of behavioural health states.', 'Classification', 'BehaviouralData'),
    ('BehaviouralPatternCharacterisation', 'Characterisation of behavioural patterns relevant to health.', 'Characterisation', 'BehaviouralData'),
    ('BehaviouralTrendMonitoring', 'Monitoring of behavioural changes over time.', 'Monitoring', 'BehaviouralData'),
    ('BehaviouralRiskPrediction', 'Prediction of health risk based on behavioural data.', 'Prediction', 'BehaviouralData'),
    ('ClinicalConditionDetection', 'Detection of a clinical condition from clinical data.', 'Detection', 'ClinicalData'),
    ('ClinicalStateClassification', "Classification of an individual's clinical state.", 'Classification', 'ClinicalData'),
    ('ClinicalOutcomeDerivation', 'Derivation of clinical outcomes or endpoints.', 'Derivation', 'ClinicalData'),
    ('ClinicalPhenotypeDerivation', 'Derivation of a clinical phenotype.', 'Derivation', 'ClinicalData'),
    ('ClinicalRiskAssessment', 'Assessment of clinical risk or prognosis.', 'Assessment', 'ClinicalData'),
    ('MolecularVariantDetection', 'Detection of molecular or genomic variants.', 'Detection', 'MolecularData'),
    ('MolecularProfileQuantification', 'Quantification of molecular expression profiles.', 'Quantification', 'MolecularData'),
    ('MolecularSignatureCharacterisation', 'Characterisation of molecular signatures.', 'Characterisation', 'MolecularData'),
    ('BiomarkerStateDerivation', 'Derivation of health state through biomarkers.', 'Derivation', 'MolecularData'),
    ('MolecularRiskPrediction', 'Prediction of health risk based on molecular data.', 'Prediction', 'MolecularData'),
    ('AnatomicalStructureDetection', 'Detection of anatomical structures or anomalies.', 'Detection', 'ImagingData'),
    ('PathologicalStateClassification', 'Classification of pathological imaging findings.', 'Classification', 'ImagingData'),
    ('LesionExtentQuantification', 'Quantification of lesion or structural extent.', 'Quantification', 'ImagingData'),
    ('ImagingPhenotypeCharacterisation', 'Derivation of imaging-based phenotypes.', 'Characterisation', 'ImagingData'),
    ('DiseaseProgressionMonitoring', 'Monitoring of disease evolution through imaging.', 'Monitoring', 'ImagingData'),
    ('ImageDerivedRiskPrediction', 'Prediction of health risk from imaging features.', 'Prediction', 'ImagingData'),
    ('NeuralEventDetection', 'Detection of neurophysiological events.', 'Detection', 'NeuralData'),
    ('BrainStateClassification', 'Classification of brain or cognitive states.', 'Classification', 'NeuralData'),
    ('NeuroActivityQuantification', 'Quantification of neural activity measures.', 'Quantification', 'NeuralData'),
    ('NeuralPatternCharacterisation', 'Characterisation of neural patterns.', 'Characterisation', 'NeuralData'),
    ('NeuroStateMonitoring', 'Monitoring of neurofunctional state over time.', 'Monitoring', 'NeuralData'),
    ('NeurologicalRiskPrediction', 'Prediction of neurological health risk.', 'Prediction', 'NeuralData'),
    ('PhysiologicalEventDetection', 'Detection of physiological events.', 'Detection', 'PhysiologicalData'),
    ('PhysiologicalStateClassification', 'Classification of physiological health states.', 'Classification', 'PhysiologicalData'),
    ('PhysiologicalParameterQuantification', 'Quantification of physiological parameters.', 'Quantification', 'PhysiologicalData'),
    ('PhysiologicalProfileCharacterisation', 'Characterisation of physiological profiles.', 'Characterisation', 'PhysiologicalData'),
    ('PhysiologicalTrendMonitoring', 'Monitoring of physiological trends.', 'Monitoring', 'PhysiologicalData'),
    ('PhysiologicalRiskPrediction', 'Prediction of health risk from physiological data.', 'Prediction', 'PhysiologicalData'),
]
for v, d, op, dom in PROCESSING:
    INDIVIDUALS.append((v, v, 'ProcessingType', d, HPT, SCH + 'AIHDataProcessingType.json', [('hasOperation', op), ('hasDomain', dom)], []))

# ---- what the ontology found in the taxonomies of AIH-HSP V1.1 (said in the chapter; the published pages and schemas are not changed)
FINDINGS = [
    ('Data User', 'The six values are of two kinds that a User may combine: roles (End User, Authorised Entity, Caregiver) and kinds of entity (Non-Profit, Profit, Clinical Entity). A schema field takes one value: a Clinical Entity authorised by an End User cannot say both.'),
    ('Data Usage', 'The six values are of two kinds: who may see the processed data and in which Data Status (Unrestricted, Pseudonymised, Anonymised) and for what purpose (Research, Patient Use, Health Care). Pseudonymised and Anonymised are also values of Data Status.'),
    ('Data Status', 'The descriptions say what may be done with the data ("may be used if Anonymised"), which is what a Licence says; the ontology defines the states from the Definitions of Anonymisation and Pseudonymisation.'),
    ('DeID and Anonym Algorithms', 'The twelve values are of four kinds: transformations, privacy models (K-Anonymity, L-Diversity, Differential Privacy: guarantees, met by transformations), cryptographic techniques (Hashing, Homomorphic Encryption: the latter protects computation and does not anonymise) and data synthesis.'),
    ('Data Anomaly', 'Point, Contextual and Collective Anomaly classify by the pattern of the data; Medical Condition Anomaly by its cause. An anomaly may be of both kinds (a fall is a Point Anomaly due to a medical condition).'),
    ('Data Class', 'The ECG Object is a kind of Physiological Signal Object and the EEG Object a kind of Neurophysiological Signal Object: the enumeration does not say it, the ontology does. A Clinical Record Object and an EHR Object may hold the same information.'),
    ('AIH Data Processing Type', 'Each of the 40 values is an operation on a domain of health data; the ontology says the two, so that an Implementation can declare, e.g., every Prediction it supports.'),
    ('AIH Taxonomies page', 'The Functional Requirements list six taxonomies and the Semantics seven (Risk is not listed); the Definition reads "IH Data"; the description of Caregiver ends with "is folded into 2 intermediaries (back end and 3rd party)".'),
]


def ttl():
    out = [f'@prefix aih: <{BASE}> .', '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of AIH-HSP V1.1"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.1" ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by AIH-HSP V1.1, chapter Ontology. Every element has its source; elements marked MPAI choice say why. Terms of the W3C Data Privacy Vocabulary are referenced by their identifiers."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    for cid, name, parent, d, s, h, n, m in CLASSES:
        lines = [f'aih:{cid} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if parent: lines.append(f'rdfs:subClassOf aih:{parent}')
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'skos:{p} <{o}>' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, d, s, h in RELATIONS:
        lines = [f'aih:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; rdfs:domain aih:{dom} ; rdfs:range aih:{rng} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, cls, d, s, h, extra, m in INDIVIDUALS:
        lines = [f'aih:{iid} a owl:NamedIndividual, aih:{cls} ; rdfs:label {q(name)} ; skos:notation {lit(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'aih:{p} aih:{o}' for p, o in extra] + [f'skos:{p} <{o}>' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    return '\n'.join(out) + '\n'


def owl():
    from xml.sax.saxutils import escape as x, quoteattr as qa
    ns = {'rdf': 'http://www.w3.org/1999/02/22-rdf-syntax-ns#', 'rdfs': 'http://www.w3.org/2000/01/rdf-schema#', 'owl': 'http://www.w3.org/2002/07/owl#',
          'skos': 'http://www.w3.org/2004/02/skos/core#', 'dcterms': 'http://purl.org/dc/terms/', 'aih': BASE}
    out = ['<?xml version="1.0" encoding="UTF-8"?>', '<rdf:RDF ' + ' '.join(f'xmlns:{k}="{v}"' for k, v in ns.items()) + '>',
           f'  <owl:Ontology rdf:about="{BASE[:-1]}">', '    <rdfs:label xml:lang="en">Ontology of AIH-HSP V1.1</rdfs:label>',
           f'    <owl:versionIRI rdf:resource="{BASE[:-1]}"/>', '    <owl:versionInfo>1.1</owl:versionInfo>', f'    <dcterms:source rdf:resource="{WEB}"/>',
           '    <rdfs:comment xml:lang="en">Specified by AIH-HSP V1.1, chapter Ontology. Every element has its source; elements marked MPAI choice say why. Terms of the W3C Data Privacy Vocabulary are referenced by their identifiers.</rdfs:comment>',
           '  </owl:Ontology>']
    def common(name, d, s, h, m):
        lines = [f'    <rdfs:label xml:lang="en">{x(name)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                 f'    <dcterms:source rdf:resource={qa(s)}/>' if s.startswith('http') else f'    <dcterms:source xml:lang="en">{x(s)}</dcterms:source>']
        if h: lines.append(f'    <rdfs:seeAlso rdf:resource={qa(h)}/>')
        lines += [f'    <skos:{p} rdf:resource={qa(o)}/>' for p, o in m]
        return lines
    for cid, name, parent, d, s, h, n, m in CLASSES:
        out += [f'  <owl:Class rdf:about={qa(BASE + cid)}>'] + common(name, d, s, h, m)
        out += [f'    <rdfs:subClassOf rdf:resource={qa(BASE + parent)}/>'] if parent else []
        out += [f'    <skos:notation>{x(n)}</skos:notation>'] if n else []
        out += ['  </owl:Class>']
    for rid, name, dom, rng, d, s, h in RELATIONS:
        out += [f'  <owl:ObjectProperty rdf:about={qa(BASE + rid)}>'] + common(name, d, s, h, [])
        out += [f'    <rdfs:domain rdf:resource={qa(BASE + dom)}/>', f'    <rdfs:range rdf:resource={qa(BASE + rng)}/>', '  </owl:ObjectProperty>']
    for iid, name, cls, d, s, h, extra, m in INDIVIDUALS:
        out += [f'  <owl:NamedIndividual rdf:about={qa(BASE + iid)}>', f'    <rdf:type rdf:resource={qa(BASE + cls)}/>', f'    <skos:notation>{x(name)}</skos:notation>']
        out += common(name, d, s, h, m) + [f'    <aih:{p} rdf:resource={qa(BASE + o)}/>' for p, o in extra] + ['  </owl:NamedIndividual>']
    return '\n'.join(out + ['</rdf:RDF>']) + '\n'


def chapter():
    e = html.escape
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions', TAX: 'AIH Taxonomies', HPT: 'AIH Data Processing Type', PRT: 'Process Types'}.get(s) or s.replace(DT, '').strip('/').replace('-', ' ').title()
        return f'<a href="{e(s)}">{e(label)}</a>'
    def hold(h):
        if not h: return ''
        return f'<a href="{e(h)}">{e(h.replace(SCH, "").replace("#/properties/", ": "))}</a>'
    def match(m): return '; '.join(f'<a href="{e(o)}">dpv:{e(o.replace(DPV, ""))}</a>' for _, o in m)
    name = {c[0]: c[1] for c in CLASSES}
    iname = {i[0]: i[1] for i in INDIVIDUALS}
    rel = {r[0]: r[1] for r in RELATIONS}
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
    parts = ['<p>AIH-HSP V1.1 specifies the ontology of Table 1 to Table 4: the concepts of the Health Secure Platform, their relations, and the values of its taxonomies - '
             'the <a href="' + TAX + '">AIH Taxonomies</a>, the <a href="' + HPT + '">AIH Data Processing Types</a> and the <a href="' + PRT + '">Process Types</a> - with what the ontology adds to them: '
             'the hierarchy of the AIH Data Classes, the two axes of the Data Users and of the Data Usages, the kinds of DeID and Anonym Algorithms and the Data Status each leads to, '
             'the order of the Risk levels, and each AIH Data Processing Type as an operation on a domain of health data. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the Data Type of AIH-HSP V1.1 that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given. '
             'The terms AI Module, AI Framework and AI Workflow are those of MPAI-AIF and are not defined here. '
             'Where a term of the W3C <a href="https://w3id.org/dpv">Data Privacy Vocabulary</a> is close, it is referenced by its identifier.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. The values keep the identifiers of the schemas of AIH-HSP V1.1 (skos:notation), which are not changed. '
             f'Other Standards reference the elements of this ontology by their identifiers, which begin with {e(BASE)}.</p>']
    parts.append(table('Table 1 – The classes', ['Class', 'Is a', 'Definition', 'Source', 'Holder', 'DPV'],
                       [[e(n), e(name.get(p, '')), e(d), src(s), hold(h), match(m)] for cid, n, p, d, s, h, no, m in CLASSES]))
    parts.append(table('Table 2 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source', 'Holder'],
                       [[e(n), e(name[dm]), e(name[rg]), e(d), src(s), hold(h)] for rid, n, dm, rg, d, s, h in RELATIONS]))
    plain = [i for i in INDIVIDUALS if i[2] != 'ProcessingType']
    parts.append(table('Table 3 – The values of the taxonomies', ['Value', 'Is a', 'Definition', 'Related', 'Source', 'DPV'],
                       [[e(n), e(name[c]), e(d), e('; '.join(f'{rel[p]} {iname.get(o, name.get(o, o))}' for p, o in x)), src(s), match(m)] for iid, n, c, d, s, h, x, m in plain]))
    parts.append(table('Table 4 – The AIH Data Processing Types as operations on domains of health data', ['Value', 'Operation', 'Domain', 'Definition'],
                       [[e(n), e(dict(x)['hasOperation']), e(iname[dict(x)['hasDomain']]), e(d)] for iid, n, c, d, s, h, x, m in INDIVIDUALS if c == 'ProcessingType']))
    parts.append(table('Table 5 – What the ontology says that the taxonomies do not', ['Taxonomy', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i[0] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = set(c[0] for c in CLASSES); names = set(i[0] for i in INDIVIDUALS) | known
    for c in CLASSES: assert c[2] is None or c[2] in known, c
    for r in RELATIONS: assert r[2] in known and r[3] in known, r
    for i in INDIVIDUALS:
        assert i[2] in known, i
        for p, o in i[6]: assert p in {r[0] for r in RELATIONS} and o in names, (i[0], p, o)
    open(os.path.join(here, 'aih.owl'), 'w', encoding='utf-8', newline='\n').write(owl())
    open(os.path.join(here, 'aih.ttl'), 'w', encoding='utf-8', newline='\n').write(ttl())
    open(os.path.join(here, 'aih-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'individuals')
