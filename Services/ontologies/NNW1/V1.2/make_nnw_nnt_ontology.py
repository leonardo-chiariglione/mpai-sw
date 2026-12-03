r"""The ontology of NNW-NNT V1.2 (2026-12-01; request: "produce the NNW-NNT Ontology. Read the text of the standard because there are use cases and other that help you build it").

Built from the whole text of NNW-NNT V1.2 as published on 2026-12-01: Introduction, Scope, Definitions, Use Cases, Robustness Evaluation, Computational Cost
Evaluation, Imperceptibility Evaluation, Reference Software, AI Modules (17) and Data Types (6). The AIMs - their Ports and, for the Composite ones, their SubAIMs - are read from the
JSON schemas of D:\AI\Services\schemas\NNW1\V1.2, so that the ontology and the schemas say the same thing.
Every element has a preferred name (the term of NNW-NNT V1.2), a definition and its source (the page). An element with no term of its own in the text is marked
"MPAI choice" with its reason. It imports the ontologies of MPAI-AIF V3.0 (AIM, Basic and Composite AIM, Data Type), MPAI-AIP V1.0 (ML Model Object) and MPAI-PTF V1.0
(Data Exchange Metadata) rather than defining them again.

    python ontologies/NNW1/V1.2/make_nnw_nnt_ontology.py   -> beside it: nnw-nnt.ttl, nnw-nnt.owl (RDF/XML) and nnw-nnt-ontology.html (the content of the chapter "Ontology")
"""
import glob, html, json, os, re
from rdflib import Graph, Namespace, Literal, URIRef, BNode
from rdflib.namespace import RDF, RDFS, OWL, SKOS, DCTERMS, XSD

HERE = os.path.dirname(os.path.abspath(__file__))
SCHEMAS = os.path.join(HERE, '..', '..', '..', 'Schemas', 'NNW1', 'V1.2')
HOST = 'https://ontologies.mpai.community'
ONT = HOST + '/NNW1/V1.2/nnw-nnt'
N = Namespace(ONT + '#')
AIF = Namespace(HOST + '/AIF/V3.0/aif#')
AIP = Namespace(HOST + '/AIP/V1.0/aip#')
PTF = Namespace(HOST + '/PTF/V1.0/ptf#')
WEB = 'https://mpai.community/standards/mpai-nnw/nnt/v1-2/'
DEF, UC, ROB, CC, IMP, AIMS, DT, SCOPE, INTRO = (WEB + p for p in ('definitions/', 'use-cases/', 'robustness-evaluation/', 'computational-cost-evaluation/',
                                                                   'imperceptibility-evaluation/', 'ai-modules/', 'data-types/', 'scope/', 'introduction/'))
SCH = 'https://services.mpai.community/schemas/NNW1/V1.2/'
CHOICE = 'MPAI choice'
TEC_UC = 'https://mpai.community/standards/mpai-nnw/tec/v1-0/use-cases-and-functional-requirements/'

g = Graph()
for p, ns in (('nnwnnt', N), ('aif', AIF), ('aip', AIP), ('ptf', PTF), ('owl', OWL), ('rdfs', RDFS), ('skos', SKOS), ('dcterms', DCTERMS), ('xsd', XSD)):
    g.bind(p, ns)
o = URIRef(ONT)
g.add((o, RDF.type, OWL.Ontology)); g.add((o, RDFS.label, Literal('Ontology of NNW-NNT V1.2', lang='en')))
g.add((o, OWL.versionIRI, o)); g.add((o, OWL.versionInfo, Literal('1.2')))
for imp in ('/AIF/V3.0/aif', '/AIP/V1.0/aip', '/PTF/V1.0/ptf'):
    g.add((o, OWL.imports, URIRef(HOST + imp)))
g.add((o, DCTERMS.source, URIRef(WEB)))
g.add((o, RDFS.comment, Literal('Specified by NNW-NNT V1.2, chapter Ontology. Every element has its source; elements marked MPAI choice say why.', lang='en')))

ROWS = []          # (kind, id, name, parent(s), definition, source) for the chapter


def src(s):
    return s if s.startswith('http') else None


def cls(cid, name, parents, definition, source, group):
    c = N[cid]
    g.add((c, RDF.type, OWL.Class)); g.add((c, RDFS.label, Literal(name, lang='en'))); g.add((c, SKOS.definition, Literal(definition, lang='en')))
    for p in ([parents] if isinstance(parents, (str, URIRef)) else parents or []):
        g.add((c, RDFS.subClassOf, p if isinstance(p, URIRef) else N[p]))
    if src(source): g.add((c, DCTERMS.source, URIRef(source)))
    else: g.add((c, SKOS.editorialNote, Literal(source, lang='en')))
    ROWS.append(('Class', group, cid, name, parents, definition, source))
    return c


def ind(iid, name, cl, definition, source, group):
    i = N[iid]
    g.add((i, RDF.type, OWL.NamedIndividual)); g.add((i, RDF.type, N[cl])); g.add((i, RDFS.label, Literal(name, lang='en'))); g.add((i, SKOS.definition, Literal(definition, lang='en')))
    if src(source): g.add((i, DCTERMS.source, URIRef(source)))
    else: g.add((i, SKOS.editorialNote, Literal(source, lang='en')))
    ROWS.append(('Individual', group, iid, name, cl, definition, source))
    return i


def prop(pid, name, domain, rng, definition, source, kind=OWL.ObjectProperty):
    p = N[pid]
    g.add((p, RDF.type, kind)); g.add((p, RDFS.label, Literal(name, lang='en'))); g.add((p, SKOS.definition, Literal(definition, lang='en')))
    g.add((p, RDFS.domain, domain if isinstance(domain, URIRef) else N[domain])); g.add((p, RDFS.range, rng if isinstance(rng, URIRef) else N[rng]))
    if src(source): g.add((p, DCTERMS.source, URIRef(source)))
    else: g.add((p, SKOS.editorialNote, Literal(source, lang='en')))
    ROWS.append(('Relation', 'relations', pid, name, (domain, rng), definition, source))
    return p


_said = set()


def some(c, p, v):
    if (str(c), str(p), str(v)) in _said: return
    _said.add((str(c), str(p), str(v)))
    r = BNode(); g.add((r, RDF.type, OWL.Restriction)); g.add((r, OWL.onProperty, p)); g.add((r, OWL.someValuesFrom, v)); g.add((c if isinstance(c, URIRef) else N[c], RDFS.subClassOf, r))


# ---- 1 Traceability and its methods (Definitions)
cls('Traceability', 'Traceability', None, 'The possibility to trace the origin of data.', DEF, 'traceability')
cls('NNTraceability', 'NN Traceability', 'Traceability', 'The possibility to identify the source and/or a potential Modification of a NN.', DEF, 'traceability')
cls('TraceabilityMethod', 'Traceability Method', None, 'A method that gives NN Traceability: Active or Passive.',
    CHOICE + ': the Definitions define Active and Passive Traceability Method as "A Traceability Method that..." without defining it', 'traceability')
cls('ActiveTraceabilityMethod', 'Active Traceability Method', 'TraceabilityMethod', 'A Traceability Method that alters the Neural Network (NN) Weights.', DEF, 'traceability')
cls('PassiveTraceabilityMethod', 'Passive Traceability Method', 'TraceabilityMethod', 'A Traceability Method that does not alter the NN Weights.', DEF, 'traceability')
cls('NNWatermarkingMethod', 'NN Watermarking Method', 'ActiveTraceabilityMethod',
    'A NN Active Traceability method that injects Traceability Data into the Weights or the activation function of a NN to subsequently enable a Decoder/Detector to decode/detect the injected Traceability Data.', DEF, 'traceability')
cls('NNFingerprintingMethod', 'NN Fingerprinting Method', 'PassiveTraceabilityMethod',
    'A NN Passive Traceability method that extracts NN identification data from the NN Weights and matches it to a known repository.', DEF, 'traceability')
cls('TraceabilityData', 'Traceability Data', None,
    'The data to be inserted by the Active Traceability method or the result of the application of a Detection algorithm to an NN for a Passive Traceability Method.', DEF, 'traceability')
cls('Payload', 'Payload', 'TraceabilityData', 'The Symbols carried by a watermark. They are injected (original payload) and may be altered during delivery.', DEF, 'traceability')
cls('Symbol', 'Symbol', None, 'A binary, numerical, or string element in a Payload.', DEF, 'traceability')
cls('SecretKey', 'Secret Key', None, 'The data that the Traceability method requires to be kept secret.', DEF, 'traceability')
cls('NeuralNetwork', 'Neural Network', None, 'Or Artificial Neural Network, a set of interconnected data processing nodes whose connections are affected by Weights.', DEF, 'traceability')
cls('Weight', 'Weight', None, 'The value used to multiply the connection between two nodes of a NN.', DEF, 'traceability')
cls('AlgorithmicIntegrity', 'Algorithmic Integrity', None, 'The equivalence of the Traceability Data extracted from a modified NN and those extracted from an unmodified NN.', DEF, 'traceability')
# the operations of a method
cls('TraceabilityOperation', 'Traceability Operation', None, 'What a Traceability Method does with a NN: inject, Detect, Decode, Extract or Match Traceability Data.',
    CHOICE + ': the Definitions name the operations (Computational Cost "of injecting, Detecting, Decoding or Matching") without a common term', 'operations')
cls('Injection', 'Injection', 'TraceabilityOperation', 'The process of inserting Traceability Data in a NN (Payload in its Weights or activation function).',
    CHOICE + ': "injecting" is used by the Definitions of Computational Cost and NN Watermarking Method; the Computational Cost Evaluation measures it', 'operations')
cls('Detection', 'Detection', 'TraceabilityOperation', 'The process of finding the presence of a known watermark in a NN.', DEF, 'operations')
cls('Decoding', 'Decoding', 'TraceabilityOperation', 'The process of extracting the Payload from a watermarked NN.', DEF, 'operations')
cls('Extraction', 'Extraction', 'TraceabilityOperation', 'The process of computing the fingerprint from an NN.', DEF, 'operations')
cls('Matching', 'Matching', 'TraceabilityOperation', 'The process of finding a fingerprint in a database that correspond to the fingerprint computed from an NN.', DEF, 'operations')
cls('Fingerprint', 'Fingerprint', 'TraceabilityData', 'The NN identification data that a NN Fingerprinting Method extracts from the NN Weights.',
    CHOICE + ': used by the Definitions of Extraction, Matching and NN Fingerprinting Method, not defined', 'operations')

# ---- 2 What is evaluated, by whom, with what (Scope, Definitions)
cls('EvaluatedProperty', 'Evaluated Property', None, 'An aspect of a NN Traceability Method that NNW-NNT V1.2 specifies the Means to evaluate: Robustness, Computational Cost, Imperceptibility.',
    CHOICE + ': the Scope lists the three aspects without a common term', 'evaluation')
cls('Robustness', 'Robustness', 'EvaluatedProperty', 'The ability of a NN Traceability method to withstand a Modification in terms of Detection, Decoding or Matching capability.', DEF, 'evaluation')
cls('ComputationalCost', 'Computational Cost', 'EvaluatedProperty', 'The cost of injecting, Detecting, Decoding or Matching Traceability Data.', DEF, 'evaluation')
cls('Imperceptibility', 'Imperceptibility', 'EvaluatedProperty', 'A difference in the performance of an NN before and after the watermark embedding process.', DEF, 'evaluation')
cls('Means', 'Means', None, 'Procedure, tools, dataset or dataset characteristics used to evaluate one or more of Computational Cost, Imperceptibility, or Robustness of a NN Traceability method.', DEF, 'evaluation')
cls('Tester', 'Tester', None, 'The user who evaluates a NN Traceability Method according to this Technical Specification.', DEF, 'evaluation')
cls('Modification', 'Modification', None, 'The result of an attack performed during NN Traceability testing.', DEF, 'evaluation')
cls('Parameter', 'Parameter', None, 'A set of values characterizing Type and Intensity of a Modification, as used in Table 1.', DEF, 'evaluation')
# the Modifications of the Robustness Evaluation (its Table 1), with their Parameter Type and Intensity
MODS = [
    ('GaussianNoiseAddition', 'Gaussian noise addition', 'Adding a zero-mean, S standard deviation Gaussian noise to a layer in the NN model; it can be applied to a sub-set of layers at once. Parameter Type: the layers modified and the ratio of S to the standard deviation of the Weights of the layer. Intensity: 1 to the total number of layers; 0.1 to 0.3.'),
    ('L1Pruning', 'L1 Pruning', 'Deleting the P% of the smallest Weights in a layer, for each layer. Parameter Type: the percentage P of deleted Weights. Intensity: 1% to 90%; 1% to 99.99% when aiming at one layer.'),
    ('RandomPruning', 'Random pruning', 'Deleting R% of randomly selected Weights, irrespective of their layers. Parameter Type: the percentage R of deleted Weights. Intensity: 1% to 10%.'),
    ('Quantizing', 'Quantizing', 'Reducing to B the number of bits that represent the Weights: affine mapping of their interval, rounding to the closest integer, backward affine mapping. Parameter Type: the layers modified and B. Intensity: 1 to the total number of layers; 32 to 2.'),
    ('FineTuning', 'Fine tuning / transfer learning', 'Resuming the training of the watermarked NNs under test for E additional epochs. Parameter Type: the ratio of E to the number of epochs of the initial training. Intensity: up to 0.5 times the total number of epochs.'),
    ('KnowledgeDistillation', 'Knowledge distillation', 'Training a surrogate network with the inferences of the NN under test as training dataset. Parameter Type: the structure of the architecture, the size of the dataset D, the number of epochs E, the structures N. Intensity: D 10,000 to 1,000,000; E 1 to 100.'),
    ('WatermarkOverwriting', 'Watermark overwriting', 'Inserting successively W additional watermarks, with random Payloads of the size of the initial one. Parameter Type: the number W of watermarks inserted. Intensity: 2 to 4.'),
]
for mid, name, d in MODS:
    cls(mid, name, 'Modification', d, ROB, 'modifications')
# the measures the evaluations give
cls('SymbolErrorRate', 'Symbol Error Rate', None, 'The ratio of the number of Symbols of a decoded Payload that differ from the original Payload to the number of Symbols of the Payload; averaged over the NNs tested.', ROB, 'measures')
cls('FalsePositiveRatio', 'False positive ratio', None, 'The ratio of the number of false positives (false alarms) of a Watermark Detector or Matcher to the number of NNs tested.', ROB, 'measures')
cls('FalseNegativeRatio', 'False negative ratio', None, 'The ratio of the number of false negatives (missed detections) of a Watermark Detector or Matcher to the number of NNs tested.', ROB, 'measures')
cls('MemoryFootprint', 'Memory footprint', None, 'The memory that an injection, Detection, Decoding, Extraction or Matching uses: one of the measures of Computational Cost.', CC, 'measures')
cls('ProcessingTime', 'Processing time', None, 'The time that an operation takes: of one epoch of an injection (normalised by the batches of the epoch), of a Detection, Decoding, Extraction or Matching, or of an inference of the watermarked NN.', CC, 'measures')
cls('EpochsToInsert', 'Number of epochs to insert', None, 'The number of epochs required to insert the watermark, when the injection is done while the NN is trained.', CC, 'measures')
cls('TaskDependentQuality', 'Task-dependent quality', None, 'The quality of the inference of a NN on its task, measured on the test dataset before and after the watermark is embedded: what Imperceptibility compares.', IMP, 'measures')
cls('TestingEnvironment', 'Testing Environment', None, 'The hardware on which a Computational Cost is measured (informative).', CC, 'measures')
ind('MediumTestingEnvironment', 'Medium', 'TestingEnvironment', 'Single GPU (16GB / 6144 CUDA cores), 8 cores CPU (2.6 GHz).', CC, 'measures')
ind('LargeTestingEnvironment', 'Large', 'TestingEnvironment', 'Double GPU (32GB / 12288 CUDA cores), 16 cores CPU (3.4 GHz).', CC, 'measures')
cls('WatermarkEmbeddingCase', 'Watermark embedding case', None, 'When the watermark is added to a NN, which decides how Imperceptibility is evaluated.', CHOICE + ': the Imperceptibility Evaluation distinguishes two cases', 'measures')
ind('PostTrainingEmbedding', 'Post-training watermark embedding', 'WatermarkEmbeddingCase', 'The watermark is added after the NN model was created: the inference of the unwatermarked and watermarked NNs are compared on the test dataset.', IMP, 'measures')
ind('InTrainingEmbedding', 'In-training watermark embedding', 'WatermarkEmbeddingCase', 'The watermark is added during the training of the NN model: the watermarked NN is evaluated as an NN.', IMP, 'measures')

# ---- 3 Use Cases and Actors
cls('UseCase', 'NN Traceability use case', None, 'A use of NN Traceability, with the types of actors playing roles in it (informative: not intended to cover all possible uses of the standard).', UC, 'usecases')
ind('IdentifyAnNN', 'Identify an NN', 'UseCase', 'The Traceability Data gives information about the source of the NN. Relates to both watermarking and fingerprinting.', UC, 'usecases')
ind('VerifyAlgorithmicIntegrity', 'Verify the Algorithmic Integrity of an NN', 'UseCase', 'The Traceability Data gives information about whether the NN Algorithmic Integrity is preserved or not. Relates to both watermarking and fingerprinting.', UC, 'usecases')
ind('IdentifyTheActors', 'Identify the actors of an NN', 'UseCase', 'The Payload conveys information about some or all actors (NN customer, NN end-user, NN owner, NN watermarking provider). Relates only to watermarking.', UC, 'usecases')
ind('MultipleWatermarking', 'Multiple watermarking', 'UseCase', 'The Payload conveys information about how multiple users may change the NN. Relates only to watermarking.', UC, 'usecases')
cls('Actor', 'Actor', None, 'A party playing a traceability-related role in a use case.', UC, 'usecases')
for aid, name, d in [('NNOwner', 'NN owner', 'The developer of the NN, who needs to ensure that ownership of the NN can be claimed.'),
                     ('NNWatermarkingProvider', 'NN watermarking provider', 'The developer of the watermarking technology able to carry a payload in a neural network or in an inference.'),
                     ('NNCustomer', 'NN customer', 'The user who needs the NN owner\'s NN to make a product or offer a service.'),
                     ('NNEndUser', 'NN end-user', 'The user who buys an NN-based product or subscribes to an NN-based service.')]:
    cls(aid, name, 'Actor', d, UC, 'usecases')
for c in ('NNOwner', 'NNWatermarkingProvider', 'NNCustomer', 'NNEndUser'):
    g.add((N[c], DCTERMS.source, URIRef(TEC_UC)))

# ---- 4 Relations
prop('usesMethod', 'uses method', 'TraceabilityOperation', 'TraceabilityMethod', 'The Traceability Method whose operation it is.', CHOICE + ': links each operation to its method')
prop('evaluates', 'evaluates', 'Tester', 'EvaluatedProperty', 'The aspect of a NN Traceability Method that a Tester evaluates.', SCOPE)
prop('evaluatesMethod', 'evaluates method', 'Tester', 'TraceabilityMethod', 'The NN Traceability Method that a Tester evaluates; it is known to the Tester.', SCOPE)
prop('withMeans', 'with Means', 'EvaluatedProperty', 'Means', 'The Means specified to evaluate the aspect.', DEF)
prop('hasParameter', 'has Parameter', 'Modification', 'Parameter', 'The Parameter (Type and Intensity) of a Modification.', DEF)
prop('modifies', 'modifies', 'Modification', 'NeuralNetwork', 'The NN that a Modification modifies.', ROB)
prop('carries', 'carries', 'Payload', 'Symbol', 'The Symbols of a Payload.', DEF)
prop('alters', 'alters', 'ActiveTraceabilityMethod', 'Weight', 'The Weights that an Active Traceability Method alters.', DEF)
prop('requiresKey', 'requires key', 'TraceabilityMethod', 'SecretKey', 'The Secret Key a Traceability method requires; the evaluation assumes its performance does not depend on a specific Secret Key.', DEF)
prop('measuredBy', 'measured by', 'EvaluatedProperty', OWL.Thing, 'What the evaluation of the aspect measures: Symbol Error Rate and false positive and negative ratios for Robustness; memory footprint, processing time and epochs for Computational Cost; task-dependent quality for Imperceptibility.', CHOICE + ': gathers the measures that the three Evaluations specify')
prop('involves', 'involves', 'UseCase', 'Actor', 'The Actors playing a role in a use case.', UC)
prop('takesInput', 'takes input', AIF.AIM, AIF.DataType, 'A Data Type that an AIM of NNW-NNT V1.2 receives at one of its input Ports (its JSON schema).', AIMS)
prop('givesOutput', 'gives output', AIF.AIM, AIF.DataType, 'A Data Type that an AIM of NNW-NNT V1.2 provides at one of its output Ports (its JSON schema).', AIMS)
for c, p, v in [('Detection', N.usesMethod, N.NNWatermarkingMethod), ('Decoding', N.usesMethod, N.NNWatermarkingMethod), ('Injection', N.usesMethod, N.NNWatermarkingMethod),
                ('Extraction', N.usesMethod, N.NNFingerprintingMethod), ('Matching', N.usesMethod, N.NNFingerprintingMethod),
                ('Robustness', N.measuredBy, N.SymbolErrorRate), ('Robustness', N.measuredBy, N.FalsePositiveRatio), ('Robustness', N.measuredBy, N.FalseNegativeRatio),
                ('ComputationalCost', N.measuredBy, N.MemoryFootprint), ('ComputationalCost', N.measuredBy, N.ProcessingTime), ('ComputationalCost', N.measuredBy, N.EpochsToInsert),
                ('Imperceptibility', N.measuredBy, N.TaskDependentQuality), ('Modification', N.hasParameter, N.Parameter), ('Payload', N.carries, N.Symbol)]:
    some(c, p, v)
some('UseCase', N.involves, N.Actor)

# ---- 5 Data Types (from the schemas of NNW1 V1.2)
DTYPES = {}
for p in sorted(glob.glob(os.path.join(SCHEMAS, 'data', '*.json'))):
    j = json.load(open(p, encoding='utf-8'))
    name = re.sub(r'\s+V\d+\.\d+$', '', j['title']); cid = name.replace(' ', '')
    header = j['properties']['Header']['const']; acr = header.rsplit('-V', 1)[0]
    c = cls(cid, name, AIF.DataType, j['description'], DT + name.lower().replace(' ', '-') + '/', 'datatypes')
    g.add((c, SKOS.notation, Literal(acr))); g.add((c, RDFS.seeAlso, URIRef(SCH + 'data/' + os.path.basename(p))))
    DTYPES[header] = c
g.add((N.Payload, RDFS.subClassOf, AIF.DataType))     # Payload is both the Term of the Definitions and the Data Type NNW-PLD: one class
DTYPES['AIP-MLO-V1.0'] = AIP.MLModelObject

# ---- 6 AI Modules (from the schemas): Basic or Composite, Ports, SubAIMs
SLUG = {'NoInferenceRobustness': 'no-inference-robustness', 'NoTrainingImperceptibility': 'no-training-imperceptibility', 'WithInferenceRobustness': 'with-inference-robustness',
        'WithTrainingImperceptibility': 'with-training-imperceptibility'}
AIMCLS = {}
schemas = {os.path.basename(p)[:-5]: json.load(open(p, encoding='utf-8')) for p in sorted(glob.glob(os.path.join(SCHEMAS, 'AIMs', '*.json')))}
for f, j in schemas.items():
    name = re.sub(r'\s+V\d+\.\d+$', '', j['title']); acr = j['AIMType'].rsplit('-V', 1)[0]
    composite = bool(j.get('SubAIMs'))
    slug = SLUG.get(f) or re.sub(r'([a-z])([A-Z])', r'\1-\2', f).replace('NIRW', 'NIR-W').replace('NTIW', 'NTI-W').replace('WIRW', 'WIR-W').replace('WTIW', 'WTI-W').lower()
    c = cls(f, name, AIF.CompositeAIM if composite else AIF.BasicAIM, j.get('Description') or name, AIMS + slug + '/', 'aims')
    g.add((c, SKOS.notation, Literal(acr))); g.add((c, RDFS.seeAlso, URIRef(SCH + 'AIMs/' + f + '.json')))
    AIMCLS[j['AIMType']] = c
for f, j in schemas.items():
    c = N[f]
    for port in j.get('ExternalPorts', []):
        dt = DTYPES.get(port['DataType'])
        if dt is not None:
            some(c, N.takesInput if port['Direction'] == 'Input' else N.givesOutput, dt)
    for s in j.get('SubAIMs', []):
        t = s if isinstance(s, str) else (s.get('AIMType') or s.get('Name'))
        sub = AIMCLS.get(t) or next((v for k, v in AIMCLS.items() if t and k.startswith(t)), None)
        if sub is not None:
            some(c, AIF.hasSubAIM, sub)
# the AIMs and the evaluations: the four Composite AIMs evaluate Robustness or Imperceptibility (their names say which)
for f, prop_ in (('NoInferenceRobustness', 'Robustness'), ('WithInferenceRobustness', 'Robustness'), ('NoTrainingImperceptibility', 'Imperceptibility'), ('WithTrainingImperceptibility', 'Imperceptibility')):
    some(f, N.evaluatesProperty, N[prop_])
prop('evaluatesProperty', 'evaluates property', AIF.CompositeAIM, 'EvaluatedProperty', 'The aspect of a NN Traceability Method that a Composite AIM of NNW-NNT V1.2 evaluates.', AIMS)
# the three V1.2 AIMs do the operations of a NN Watermarking Method
some('PostTrainingWatermarkInsertion', N.performs, N.Injection); some('DuringTrainingWatermarkInsertion', N.performs, N.Injection); some('WatermarkExtraction', N.performs, N.Decoding)
prop('performs', 'performs', AIF.AIM, 'TraceabilityOperation', 'The Traceability Operation that an AIM performs.', AIMS)

# ---- 7 Reference Software (the chapter, and section 7 of the pages of the three AIMs): the method NCT and the three AIM Implementations that use it
RS = WEB + 'reference-software/'
GIT = 'https://github.com/leonardo-chiariglione/mpai-sw/'
ind('NCT', 'NCT - No-Constraint Traceability', 'NNWatermarkingMethod',
    'The NN Watermarking Method of the Reference Software, by Institut Mines-Telecom: the Payload is carried by the weights at positions chosen by a key; its presence is detected by a Pearson correlation. Made available for demonstration purposes; any other use is subject to a written agreement with Institut Mines-Telecom.', RS, 'refsoft')
prop('usesWatermarkingMethod', 'uses watermarking method', AIF.AIMImplementation, 'NNWatermarkingMethod', 'The NN Watermarking Method that an AIM Implementation of NNW-NNT V1.2 uses.', RS)
for acr, aim, does in (('PWI', 'PostTrainingWatermarkInsertion', 'inserts the Payload in a trained model, at positions chosen by the key, without training it'),
                       ('DWI', 'DuringTrainingWatermarkInsertion', 'sets the weights at positions chosen by the key to values that carry the Payload, and keeps them while the model is trained'),
                       ('WEX', 'WatermarkExtraction', 'reads the weights at the positions the key gives and retrieves the Payload, saying whether the mark is present')):
    iid = f'Implementation1NNW{acr}V12I01'
    i = N[iid]
    g.add((i, RDF.type, OWL.NamedIndividual)); g.add((i, RDF.type, AIF.AIMImplementation))
    g.add((i, RDFS.label, Literal(f'1NNW-{acr}-V1.2-I01', lang='en')))
    d = f'The Reference Software of {g.value(N[aim], RDFS.label)}: it {does}. The key is read from Storage, at the KeyReference of the Locator.'
    g.add((i, SKOS.definition, Literal(d, lang='en'))); g.add((i, DCTERMS.source, URIRef(AIMS + {'PWI': 'post-training-watermark-insertion', 'DWI': 'during-training-watermark-insertion', 'WEX': 'watermark-extraction'}[acr] + '/')))
    g.add((i, AIF.implements, N[aim])); g.add((i, N.usesWatermarkingMethod, N.NCT))
    g.add((i, RDFS.seeAlso, URIRef(GIT + f'blob/main/AIMs/AMDs/1NNW-{acr}-V1.2-I01.json'))); g.add((i, RDFS.seeAlso, URIRef(GIT + 'tree/main/AIMs/NNW/V1.2/Watermarking')))
    ROWS.append(('Individual', 'refsoft', iid, f'1NNW-{acr}-V1.2-I01', AIF.AIMImplementation, d, AIMS))

# ---- write
g.serialize(os.path.join(HERE, 'nnw-nnt.ttl'), format='turtle')
g.serialize(os.path.join(HERE, 'nnw-nnt.owl'), format='xml')

# the chapter: one table per group
GROUPS = [('traceability', 'Traceability and its methods'), ('operations', 'Traceability Operations'), ('evaluation', 'Evaluation'), ('modifications', 'Modifications (Robustness Evaluation, Table 1)'),
          ('measures', 'Measures and cases of the Evaluations'), ('usecases', 'Use Cases and Actors'), ('aims', 'AI Modules'), ('datatypes', 'Data Types'), ('refsoft', 'Reference Software'), ('relations', 'Relations')]
e = html.escape


def name_of(x):
    if isinstance(x, URIRef):
        s = str(x); return s.split('#')[-1] if '#' in s else s
    return str(x)


def source_cell(s):
    if s.startswith('http'):
        u = s.split(' ')[0]; return f'<a href="{e(u)}">{e(u.replace(WEB, "").strip("/") or "NNW-NNT V1.2")}</a>'
    return e(s)


out = [f'<p style="text-align: center;"><a href="{WEB}">Go to ToC</a></p>',
       '<p>This chapter specifies the ontology of NNW-NNT V1.2: the concepts of its Definitions, Use Cases, Evaluations, AI Modules and Data Types, and the relations among them. '
       f'It is available as <a href="{HOST}/NNW1/V1.2/nnw-nnt.ttl">Turtle</a> and <a href="{HOST}/NNW1/V1.2/nnw-nnt.owl">OWL (RDF/XML)</a>; its identifiers begin with <code>{ONT}#</code>. '
       'It imports the ontologies of MPAI-AIF V3.0 (AIM, Basic and Composite AIM, Data Type), MPAI-AIP V1.0 (ML Model Object) and MPAI-PTF V1.0 (Data Exchange Metadata). '
       'Every element has its source; an element marked "MPAI choice" has no term of its own in the text, and says why it is there.</p>']
n = 0
for gid, title in GROUPS:
    rows = [r for r in ROWS if r[1] == gid]
    if not rows: continue
    n += 1
    out.append(f'<h2>{n} {e(title)}</h2>')
    out.append(f'<p style="text-align: center;">Table {n} – {e(title)}</p>')
    out.append('<table style="width: 100%;"><tbody><tr><td style="width: 20%;"><strong>Element</strong></td><td style="width: 18%;"><strong>Is a</strong></td><td style="width: 47%;"><strong>Definition</strong></td><td style="width: 15%;"><strong>Source</strong></td></tr>')
    for kind, _, iid, name, parent, d, s in rows:
        if kind == 'Relation':
            isa = f'{e(name_of(parent[0]))} → {e(name_of(parent[1]))}'
        elif kind == 'Individual':
            isa = e(name_of(parent))
        else:
            ps = parent if isinstance(parent, list) else ([parent] if parent else [])
            isa = ', '.join(e(name_of(p)) for p in ps) or 'Class'
        out.append(f'<tr><td><strong>{e(name)}</strong><br><code>nnwnnt:{e(iid)}</code></td><td>{isa}</td><td>{e(d)}</td><td>{source_cell(s)}</td></tr>')
    out.append('</tbody></table>')
out.append(f'<p style="text-align: center;"><a href="{WEB}">Go to ToC</a></p>')
open(os.path.join(HERE, 'nnw-nnt-ontology.html'), 'w', encoding='utf-8').write('\n'.join(out))
print('classes', len(set(g.subjects(RDF.type, OWL.Class))), 'relations', len(set(g.subjects(RDF.type, OWL.ObjectProperty))), 'individuals', len(set(g.subjects(RDF.type, OWL.NamedIndividual))), 'triples', len(g))
