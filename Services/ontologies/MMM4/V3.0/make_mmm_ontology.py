r"""The ontology of MMM-TEC V3.0 (made on 2026-11-29; request: "build the MMM ontology"; the review of its classes of 2026-11-30 applied the same day and in N-55).

One list of elements gives the OWL file - mmm.owl in RDF/XML, mmm.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

The MPAI Metaverse Model: Processes (Apps, Devices, Services, Users) perform Actions on Items in M-Instances, as their Rights let them, under the Rules of the
M-Instance; Items are moved between the Universe and the Metaverse; Assets are posted, licensed and transacted with Values in Wallets. The terms are those of the
Definitions of MMM-TEC V3.0 (one table for MMM-ARC and MMM-TEC), the Data Types and Process Actions of its pages and schemas.

The Objects, Scenes, Locations and Space-Time Data Types are of MPAI-OSD V1.5, the Avatar and Animation Object of MPAI-PAF V1.6: this ontology imports their
ontologies, that of MPAI-MMC V2.5 for Personal Status, its Factors and the Summary, and that of CAE-ASM V1.0 for the Acoustic Profile and the Audio Source. Qualifiers (MPAI-TFA V1.5) are referenced.
Where a concept of another ontology is close, it is given by its identifier (skos:closeMatch / skos:relatedMatch); nothing is copied:
  W3C ODRL 2.2 (rights, permissions, prohibitions, duties, agreements)   http://www.w3.org/ns/odrl/2/
  W3C PROV-O (provenance, agents)                                        http://www.w3.org/ns/prov#
  W3C DPV (personal data)                                                https://w3id.org/dpv#
  W3C SOSA (sensors, actuators)                                          http://www.w3.org/ns/sosa/
  W3C ORG (organisations)                                                http://www.w3.org/ns/org#
  W3C Verifiable Credentials                                             https://www.w3.org/2018/credentials#
  OGC GeoSPARQL                                                          http://www.opengis.net/ont/geosparql#
  schema.org                                                             https://schema.org/

    python ontologies/MMM4/V3.0/make_mmm_ontology.py      -> beside it: mmm.ttl, mmm.owl, mmm-ontology.html (the chapter's content) and mmm.vocabulary.json

The Actions every domain shares (mmm_actions.py: going to a place or to a Thing) are in mmm.ttl, mmm.owl and mmm.vocabulary.json, marked as draft; they are not in the chapter, which says what
MMM-TEC V3.0 specifies. mmm.vocabulary.json is what Domain Access and Planning of an A-User read; it has these Actions only, not the classes of MMM-TEC.
"""
import html, json, os, re, sys
import rdflib
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'tools'))
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '_shared')]
import action_knowledge as AK
import mmm_actions as MMA   # the Actions every domain shares (N-88): draft, not part of MMM-TEC V3.0
import measurement as msr   # the measurement annotation, shared by the MPAI ontologies (N-57)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/MMM4/V3.0/mmm#'
EXT = {'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'mmc': HOST + '/MMC/V2.5/mmc#', 'cae': HOST + '/CAE3/V1.0/cae#', 'odrl': 'http://www.w3.org/ns/odrl/2/', 'prov': 'http://www.w3.org/ns/prov#', 'dpv': 'https://w3id.org/dpv#',
       'sosa': 'http://www.w3.org/ns/sosa/', 'org': 'http://www.w3.org/ns/org#', 'cred': 'https://www.w3.org/2018/credentials#', 'geo': 'http://www.opengis.net/ont/geosparql#', 'schema': 'https://schema.org/'}
EXTNAME = {'odrl': 'ODRL', 'prov': 'PROV-O', 'dpv': 'DPV', 'sosa': 'SOSA', 'org': 'ORG', 'cred': 'VC', 'geo': 'GeoSPARQL', 'schema': 'schema.org'}
IMPORTED = ('osd', 'paf', 'mmc', 'cae')
WEB = 'https://mpai.community/standards/mpai-mmm/tec/v3-0/'
DEF, DT, PA = WEB + 'definitions/', WEB + 'data-types/', WEB + 'process-actions/'
SCH = 'https://services.mpai.community/schemas/MMM4/V3.0/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'mmm-pages.json'), encoding='utf-8'))
TAB = json.load(open(os.path.join(HERE, 'sources', 'mmm-tables.json'), encoding='utf-8'))
PAGES = {(p['parent'], p['slug']): p for p in SRC['pages']}
SCHEMAS = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'MMM4', 'V3.0', 'data', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'MMM4', 'V3.0', 'data'))}
PASCHEMAS = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'MMM4', 'V3.0', 'actions', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'MMM4', 'V3.0', 'actions'))}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-–])([a-z])', lambda m: m.group(1) + m.group(2).upper(), name.replace('3D', 'ThreeD')))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').replace('­', '').strip()
def pagedef(p):
    t = flat(p['text'])
    parts = re.split(r'1\.?\s*Definition\s', t)
    if len(parts) < 2: return None
    body = re.split(r'\s2\.?\s*(Functional Requirements|Syntax|Protocol)', parts[-1])[0].strip()
    return body or None

# ---- 1 the Definitions
ROWS = [(r[0].strip(), flat(r[1]) if len(r) > 1 else '') for r in TAB['definitions'][1:]]
SUFFIX = {'Interface', 'Layer', 'Token', 'Twin', 'User Identifier', 'Wallet'}
GROUPS = []                         # (group, sub or None, definition)
top = None
for term, dfn in ROWS:
    if term.startswith('–') or term.startswith('-'):
        GROUPS.append((top, term.lstrip('–- ').strip(), dfn))
    else:
        top = term; GROUPS.append((term, None, dfn))

OWNED_ITEMS = {'Basic Object': 'osd:BasicObject', 'Basic Scene Descriptors': 'osd:BasicSceneDescriptors', 'Basic Scene Geometry': 'osd:BasicSceneGeometry', 'Event Descriptors': 'osd:EventDescriptors',
               'Object': 'osd:Object', 'Orientation': 'osd:Orientation', 'Point of View': 'osd:PointOfView', 'Position': 'osd:Position', 'Scene Descriptors': 'osd:SceneDescriptors',
               'Scene Geometry': 'osd:SceneGeometry', 'Space-Time': 'osd:SpaceTime', 'Spatial Attitude': 'osd:SpatialAttitude', 'Time': 'osd:Time'}
MMC = 'https://services.mpai.community/schemas/MMC/V2.5/data/'
MMC_ITEMS = {'Personal Status': 'mmc:PersonalStatus', 'Cognitive State': 'mmc:CognitiveState', 'Emotion': 'mmc:Emotion', 'Social Attitude': 'mmc:SocialAttitude', 'Summary': 'mmc:Summary'}
ACTION_ALIAS = {'MM-Anim': 'MM-Animate', 'MM-PropertyChange': 'Property Change', 'Change': 'Rights Change'}

CLASSES = {}
FIND = []
def cls(name, parents=(), dfn='', src=DEF, group='term', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    if i in CLASSES:
        c = CLASSES[i]
        if dfn and c['dfn'] and flat(dfn) != flat(c['dfn']) and group == c['group']: c['alt'].append(dfn)
        for p in parents:
            if p not in c['parents']: c['parents'].append(p)
        c['matches'] += [m for m in matches if m not in c['matches']]
        c['notation'] = c['notation'] or notation; c['holder'] = c['holder'] or holder
        return i
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches), alt=[])
    return i

def fullname(group, sub):
    if sub is None: return group
    if group in ('Action', 'Item', 'Process'): return sub
    if group == 'Universe': return 'Universe-' + sub
    if group == 'Sense of': return 'Sense of ' + sub
    if group in SUFFIX: return sub + ' ' + group
    return group + ' ' + sub

OWNED = []        # (term, owner, MMM's definition)
METAVERSE_INSTANCE = []
cls('Item', [], '', DEF)                         # defined by its Data Type page below
cls('Action', [], '', DEF)
cls('Process', [], '', DEF)
for group, sub, dfn in GROUPS:
    if not dfn: continue
    if group == 'Human' and sub is None: continue      # the Human of MPAI-OSD (Table 6, with the definition of MMM-TEC)
    name = fullname(group, sub)
    if group == 'Item' and sub in OWNED_ITEMS: OWNED.append((sub, OWNED_ITEMS[sub], dfn)); continue
    if group == 'Item' and sub in MMC_ITEMS: OWNED.append((sub, MMC_ITEMS[sub], dfn)); continue
    if sub is None and group in ('Item', 'Action', 'Process'):
        CLASSES[cid(group)]['dfn'] = dfn; continue
    if group == 'Action':
        n = ACTION_ALIAS.get(sub, sub)
        cls(n, ['Action'], dfn, DEF, 'action')
        if n != sub: CLASSES[cid(n)]['alias'] = sub
        continue
    parents = {'Item': ['Item'], 'Process': ['Process'] if sub != 'Functionality' else [], 'Interface': ['Interface'], 'Layer': ['Layer'], 'Token': ['Token'], 'Twin': ['Twin'],
               'User Identifier': ['osd:Identifier'] if False else ['UserIdentifier'], 'Decentralised': [], 'Metaverse': [], 'Sense of': ['SenseOf'], 'Wallet': ['Wallet']}.get(group, []) if sub else []
    if name == 'Universe-Metaverse Map': parents = ['Item']
    if sub and group in ('Interface', 'Layer', 'Token', 'Twin', 'User Identifier', 'Sense of'):
        cls({'User Identifier': 'User Identifier', 'Sense of': 'Sense of'}.get(group, group), [], CLASSES.get(cid(group), {}).get('dfn', ''), DEF, cid_=cid(group))
    abbr = None
    m = re.match(r'^\((\S[^)]*)\)\s*(.*)$', dfn)
    if m: abbr, dfn = m.group(1), m.group(2)
    if group == 'Interface' and sub: dfn = 'A communication pathway enabling a human to interact with an M-Instance ' + dfn
    if name == 'Metaverse Instance':
        METAVERSE_INSTANCE.append(dfn); continue
    cls(name, parents, dfn[0].upper() + dfn[1:] if dfn else dfn, DEF, notation=abbr if abbr and abbr != 'M-Instance' else None)
# groups that have no definition of their own
for g, d in [('Layer', 'A set of functions of an M-Instance: Enabling Service, Experience, Infrastructure or Platform.'), ('Token', 'A representation of an Asset: Fungible or Non-Fungible.'),
             ('Twin', 'The replica of an object, scene or Item in the other world: Digital (to the Metaverse) or Analogue (to the Universe).'),
             ('UserIdentifier', 'An Identifier of a User: Decentralised or Self-Sovereign.'), ('SenseOf', 'A subjective sense of a human in an M-Instance: of Agency, Embodiment or Presence.')]:
    if not CLASSES[g]['dfn']: CLASSES[g]['dfn'] = d; CLASSES[g]['src'] = CHOICE + ': the heading of its group in the Definitions'
CLASSES['SenseOf']['name'] = 'Sense of'

# ---- 2 the Process Actions of V3.0
PACAT = {}
for r in TAB['processActions']:
    if len(r) == 8 and r[2].startswith('MMM-'):
        for cat, acr, name in ((r[0], r[1], r[2]), (r[4], r[5], r[6])):
            if acr.startswith('MMM-'): PACAT[name] = (cat or PACAT.get('_last' + str(len(cat)), ''), acr)
# carry the category down the table
last = {0: '', 1: ''}
for r in TAB['processActions']:
    if len(r) == 8 and r[1].startswith('MMM-'):
        for k, (c, a, n) in enumerate(((r[0], r[1], r[2]), (r[4], r[5], r[6]))):
            if c: last[k] = c
            if a.startswith('MMM-'): PACAT[n] = (last[k], a)
for (par, slug), p in PAGES.items():
    if par != 47888: continue
    name = {'mm-add': 'MM-Add', 'mm-animate': 'MM-Animate', 'mm-capture': 'MM-Capture', 'mm-move': 'MM-Move', 'mm-send': 'MM-Send', 'mu-actuate': 'MU-Actuate', 'mu-add': 'MU-Add',
            'mu-animate': 'MU-Animate', 'mu-move': 'MU-Move', 'mu-send': 'MU-Send', 'um-actuate': 'UM-Actuate', 'um-capture': 'UM-Capture', 'um-send': 'UM-Send',
            'property-change': 'Property Change', 'rights-change': 'Rights Change'}.get(slug, slug.title())
    js = [s for s in p['syntax'] if s.endswith('.json')]
    sch = js[0] if js else None
    hdr = None
    if sch and sch.split('/')[-1][:-5] in PASCHEMAS:
        hp = PASCHEMAS[sch.split('/')[-1][:-5]].get('properties', {}).get('Header', {}); hdr = hp.get('const') or hp.get('pattern')
    cat, acr = PACAT.get(name, ('', None))
    i = cls(name, ['Action'], pagedef(p) or '', PA + slug + '/', 'action', notation=acr, holder=sch)
    CLASSES[i]['page'] = PA + slug + '/'; CLASSES[i]['category'] = cat; CLASSES[i]['header'] = hdr
    if not CLASSES[i]['dfn']: CLASSES[i]['dfn'] = pagedef(p) or ''; CLASSES[i]['src'] = PA + slug + '/'

# ---- 3 the Data Types of MMM-TEC
DTOWN = {}
TABACR = {}
for r in TAB['dataTypes'][1:]:
    for a, n in ((r[1], r[2]), (r[4], r[5])) if len(r) >= 6 else ():
        if a.startswith('MMM-'): TABACR[cid(n)] = a
for (par, slug), p in PAGES.items():
    if par != 47889: continue
    js = [s for s in p['syntax'] if s.endswith('.json')]
    sch = js[0] if js else None
    sname = sch.split('/')[-1][:-5] if sch else None
    hp = (SCHEMAS.get(sname, {}).get('properties', {}).get('Header') or {})
    hdr = hp.get('const') or hp.get('pattern')
    title = ' '.join({'ids': 'IDs', 'ipp': 'IPP'}.get(w, w.capitalize()) for w in slug.split('-')).replace('Pre Execution', 'Pre-Execution').replace('Actions', 'Action')
    name = {'r-item': 'R-Item', 'm-instance': 'M-Instance', 'm-environment': 'M-Environment', 'u-environment': 'U-Environment', 'ipp-message': 'IPP Message', 'universe-metaverse-map': 'Universe-Metaverse Map',
            'penalties': 'Penalty', 'value-metadata-ids': 'Value Metadata IDs', 'price-model-ids': 'Price Model IDs', 'marketplace-policy-ids': 'Marketplace Policy IDs'}.get(slug, title)
    d = pagedef(p)
    i = cid(name)
    if i in CLASSES:
        c = CLASSES[i]
        c.update(group='dt' if c['group'] == 'term' else c['group'])
        c['notation'] = c['notation'] or TABACR.get(i) or (hdr.rsplit('-V', 1)[0] if hdr and not hdr.startswith('^') else None); c['holder'] = c['holder'] or sch; c['page'] = DT + slug + '/'
        if not c['dfn'] and d: c['dfn'] = d; c['src'] = DT + slug + '/'
    else:
        cls(name, ['Item'] if name not in ('Rights', 'Rules', 'Identifier', 'Capabilities', 'Provenance', 'Transaction', 'Actions', 'Any Action', 'Service Pricing Model') and 'IDs' not in name and name != 'Market Classes' else [],
            d or '', DT + slug + '/', 'dt', notation=TABACR.get(i) or (hdr.rsplit('-V', 1)[0] if hdr and not hdr.startswith('^') else None), holder=sch)
        CLASSES[i]['page'] = DT + slug + '/'
    DTOWN[i] = (slug, sname, hdr)
for k in ('Item', 'Action', 'Process'):
    if not CLASSES[k]['dfn']:
        d = [g[2] for g in GROUPS if g[0] == k and g[1] is None]
        CLASSES[k]['dfn'] = d[0] if d and d[0] else CLASSES[k]['dfn']
CLASSES['Item']['dfn'] = CLASSES['Item']['dfn'] or 'A Data Type representing a perceptible or abstract object in an M-Instance referenced by a unique Identifier.'
CLASSES['Process']['dfn'] = CLASSES['Process']['dfn'] or [d for g, s, d in GROUPS if g == 'Item' and s == 'Process'][0]
CLASSES['Process']['parents'] = [p for p in CLASSES['Process']['parents'] if p != 'Item']

# ---- parents and matches the definitions say
def P(i, *ps):
    for p in ps:
        if p not in CLASSES[i]['parents']: CLASSES[i]['parents'].append(p)
def M(i, *ms): CLASSES[i]['matches'] += [m for m in ms if m not in CLASSES[i]['matches']]
P('MInstance', 'osd:VirtualSpace'); CLASSES['MInstance']['alt'] += METAVERSE_INSTANCE; CLASSES['MInstance']['altname'] = 'Metaverse Instance'; P('MLocation', 'osd:Location'); P('BasicMLocation', 'MLocation'); P('ULocation', 'osd:Location'); P('BasicULocation', 'ULocation')
P('Persona', 'Item')   # in MMM there are only Processes and Items (ARCH below): a Persona is a 3D Model (Definitions), an Item
# Human, User ("A Process representing a Human") and Persona ("A 3D Model used to render a User") as the Definitions page says since 2026-11-30 (sources\mmm-tables.json refreshed in N-55)
CLASSES['User']['dfn'] = 'A Process representing a Human.'; CLASSES['User']['src'] = DEF
CLASSES['Persona']['dfn'] = 'A 3D Model used to render a User.'; CLASSES['Persona']['src'] = DEF
P('Asset', 'Item'); P('Certificate', 'Item'); P('BasicCertificate', 'Certificate'); P('SimpleCertificate', 'Certificate'); P('SimpleContract', 'ContractObject')
P('Device', 'Process'); P('MetaverseSensor', 'Device'); P('DecentralisedApplication', 'Process'); P('SmartContract', 'ProgramObject')
P('SelfSovereignUserIdentifier', 'DecentralisedUserIdentifier'); P('CryptoWallet', 'Wallet')
M('Action', ('relatedMatch', 'odrl:Action'), ('relatedMatch', 'schema:Action'))
M('Process', ('relatedMatch', 'prov:SoftwareAgent')); M('User', ('relatedMatch', 'prov:SoftwareAgent'))
M('Rights', ('relatedMatch', 'odrl:Policy')); M('Rules', ('closeMatch', 'odrl:Rule')); M('Duty', ('closeMatch', 'odrl:Duty'))
M('Licence', ('relatedMatch', 'odrl:Agreement')); M('ContractObject', ('relatedMatch', 'odrl:Agreement')); M('Asset', ('closeMatch', 'odrl:Asset'), ('relatedMatch', 'schema:Product'))
M('Value', ('closeMatch', 'schema:MonetaryAmount')); M('ServicePricingModel', ('relatedMatch', 'schema:PriceSpecification'), ('relatedMatch', 'schema:Offer'))
M('Provenance', ('relatedMatch', 'prov:Bundle')); M('Event', ('relatedMatch', 'prov:Activity'), ('relatedMatch', 'schema:Event'))
M('PersonalData', ('closeMatch', 'dpv:PersonalData')); M('PersonalProfile', ('relatedMatch', 'dpv:PersonalData'))
M('Actuator', ('closeMatch', 'sosa:Actuator')); M('MetaverseSensor', ('closeMatch', 'sosa:Sensor')); M('Device', ('relatedMatch', 'sosa:Platform'))
M('DecentralisedAutonomousOrganisation', ('relatedMatch', 'org:Organization'))
M('Certificate', ('relatedMatch', 'cred:VerifiableCredential'), ('relatedMatch', 'schema:Certification')); M('SimpleCertificate', ('relatedMatch', 'cred:VerifiableCredential'))
M('ServiceAccessToken', ('relatedMatch', 'cred:VerifiableCredential'), ('relatedMatch', 'schema:Permit'))
M('ULocation', ('relatedMatch', 'geo:Feature')); M('Message', ('relatedMatch', 'schema:Message')); M('Persona', ('relatedMatch', 'paf:Avatar'))
M('Post', ('relatedMatch', 'schema:Offer')); M('Transact', ('relatedMatch', 'schema:TradeAction')); M('Transaction', ('relatedMatch', 'schema:TradeAction'))
M('License', ('relatedMatch', 'odrl:Agreement')); M('RightsChange', ('relatedMatch', 'odrl:Policy'))
M('Register', ('relatedMatch', 'dpv:PersonalDataHandling'))

# ---- 4 values
INDIVIDUALS = []
VOCAB = [('Level', 'Levels', None, 'The Levels of a Right.', ['Internal', 'Acquired', 'Granted']),
         ('DeonticVerb', 'DeontEx', None, 'The deontic verb of a Right, a Rule or a Penalty.', ['Must', 'May', 'May Not']),
         ('LogicOperator', 'LogicOperators', None, 'A logic operator combining Process Actions in an Event.', None),
         ('MarketClass', 'MarketClasses', None, 'A class of what a market offers.', None),
         ('MarketplacePolicy', 'MarketplacePolicyIDs', None, 'A policy applied to listing, transaction or operation of an Asset.', None),
         ('PriceModelID', 'PriceModelIDs', None, 'An identifier of a Service Pricing Model.', None),
         ('PriceModel', 'PriceModels', None, 'A kind of Price Model.', None),
         ('PricingModelType', 'ServicePricingModel', 'ModelType', 'The type of a Service Pricing Model.', None),
         ('BillingPeriod', 'BillingPeriods', None, 'A billing period of a Service Pricing Model.', None),
         ('Profile', 'Profiles', None, 'A Profile of an M-Instance (Capabilities).', None),
         ('ProcessKind', 'ProcessKinds', None, 'A kind of Process, or the human.', None),
         ('ItemStatus', 'Item', 'ItemStatus', 'Whether an Item, a Licence, a Contract, a Pricing Model or the Process Action in a Right is a Model or Final.', None),
         ('TransactionStatus', 'Transaction', 'TransactionStatus', 'The status of a Transaction.', None),
         ('ProcessActionError', 'ProcessAction', 'Error', 'An error a Process Action response reports.', None),
         ('ProvenanceEventType', 'Provenance', 'EventType', 'The operation an Event of a Provenance records.', None),
         ('RItemType', 'RItem', 'RItemType', 'The type of an R-Item.', None),
         ('ItemPropertyName', 'ItemProperty', 'PropertyName', 'A Property of an Item a Process may change with Property Change.', None),
         ('SuspectedCategory', 'FaultBehaviourReport', 'SuspectedCategory', 'The category of a suspected behaviour.', None),
         ('Confidentiality', 'FaultBehaviourReport', 'Confidentiality', 'The confidentiality of a report.', None),
         ('FaultEventType', 'FaultDetectionReport', 'EventType', 'The type of a detected fault.', None),
         ('Severity', 'FaultDetectionReport', 'Severity', 'The severity of a detected fault.', None),
         ('TokenFormat', 'ServiceAccessToken', 'Format', 'The format of a Service Access Token.', None),
         ('TokenSignatureAlgorithm', 'ServiceAccessToken', 'SignatureAlgorithm', 'The signature algorithm of a Service Access Token.', None),
         ('ValueMetadataID', 'ValueMetadataIDs', None, 'An identifier of metadata tagging a Value.', None)]
def find_enum(o, key):
    if isinstance(o, dict):
        if key is None and 'enum' in o: return o['enum']
        for k, v in o.items():
            if k == key and isinstance(v, dict) and 'enum' in v: return v['enum']
            r = find_enum(v, key)
            if r: return r
    elif isinstance(o, list):
        for x in o:
            r = find_enum(x, key)
            if r: return r
for vid, schema, key, dfn, vals in VOCAB:
    vals = vals or find_enum(SCHEMAS[schema], key)
    sch = SCH + 'data/' + schema + '.json'
    i = vid if vid not in CLASSES else vid + 'Value'
    if vid == 'Level': i = 'Level'
    if vid == 'Profile': i = 'MInstanceProfile'
    if i == 'Level':
        CLASSES['Level']['holder'] = sch; CLASSES['Level']['name'] = 'Level (of a Right)'; CLASSES['Level']['group'] = 'value'
    else: cls({'RightsLevel': 'Rights Level', 'MInstanceProfile': 'M-Instance Profile'}.get(i, re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', vid).replace('R Item', 'R-Item')), [], dfn, sch, 'value', cid_=i, holder=sch)
    for v in vals:
        INDIVIDUALS.append(dict(id=i + re.sub(r'[^A-Za-z0-9]', '', v.title() if (' ' in v or '_' in v or '-' in v) and not v[:3].isupper() else v), name=v, cls=i, holder=sch))
for v, m in [('Must', 'odrl:Duty'), ('May', 'odrl:Permission'), ('MayNot', 'odrl:Prohibition')]:
    for x in INDIVIDUALS:
        if x['id'] == 'DeonticVerb' + v: x['match'] = m
cls('Action Category', [], 'The group of a Process Action in the table of Process Actions.', PA, 'value', cid_='ActionCategory')
for c in sorted({v[0] for v in PACAT.values() if v[0]}):
    INDIVIDUALS.append(dict(id='ActionCategory' + cid(c), name=c, cls='ActionCategory', holder=None))
cls('Complement', [], 'A preposition of a Process Action request or response - Nil, At, From, To or With - each followed by what it complements.', PA, 'value', cid_='PAComplement')
for v in ('Nil', 'At', 'From', 'To', 'With'): INDIVIDUALS.append(dict(id='PAComplement' + v, name=v, cls='PAComplement', holder=None))

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src=DEF): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('performs', 'performs', 'Process', 'Action', 'An Action is a function performed by a Process.')
rel('specifiesAction', 'specifies', 'ProcessAction', 'Action', 'A Process Action specifies the Action that a Process may perform based on its Rights and the M-Instance Rules.')
rel('holdsRights', 'holds', 'Process', 'Rights', 'A Process performs Actions subject to its Rights.')
rel('governs', 'governs', 'Rights', 'Action', 'Rights express the Actions a Process Must, May or May Not perform on Items or Processes within an M-Instance.')
rel('hasDeonticVerb', 'has deontic verb', None, 'DeonticVerb', 'A Right, a Rule or a Penalty has a deontic verb: Must, May or May Not.', DT + 'rights/')
rel('hasLevel', 'has Level', 'Rights', 'Level', 'A Right is Internal (granted at Registration), Acquired (by Process activity) or Granted (by another Process).')
rel('appliesTo', 'applies to', 'Rules', 'ProcessKind', 'A Rule includes a Process type, a deontic verb and a Process Action.')
rel('prohibits', 'prohibits', 'Penalty', 'Action', 'A Penalty is the set of Actions and Process Actions a Process is prohibited from performing as a result of its non-compliance.')
rel('representsHuman', 'represents', 'User', 'osd:Human', 'A User is a Process representing a Human.')
rel('hasPersona', 'has Persona', 'User', 'Persona', 'A Persona is "A 3D Model used to render a User" and a User is "A Process representing a Human" (Definitions): Human - User - Persona.')
rel('displays', 'displays', 'Persona', 'mmc:PersonalStatus', 'MM-PropertyChange modifies the characteristics of an Item, displaying a specific Personal Status if the Item is a Persona.')
rel('referencesHuman', 'references', 'Account', 'osd:Human', 'An Account uniquely references a human registered with an M-Instance.')
rel('includesProfile', 'includes', 'Account', 'PersonalProfile', 'An Account includes the IDs of the human\'s Personal Profile, Processes and their Internal Rights.')
rel('includesProcess', 'includes', 'Account', 'Process', 'An Account includes the IDs of the human\'s Processes.')
rel('containsProfile', 'contains', 'PersonalData', 'PersonalProfile', 'Personal Data contain a human\'s Personal Profile and the Activity Data of their Users.')
rel('containsActivity', 'contains', 'PersonalData', 'ActivityData', 'Personal Data contain the Activity Data of the human\'s Users.')
rel('records', 'records', 'ActivityData', 'ProcessAction', 'Activity Data record the IPP Protocols executed by a Process.')
rel('subsetOf', 'is a subset of', 'MEnvironment', 'MInstance', 'An M-Environment is an identified administrative subset of an M-Instance.')
rel('regionOf', 'is a region of', 'MLocation', 'MInstance', 'An M-Location represents a region of an M-Instance with Space-Time attributes.')
rel('uRegionOf', 'is a region of', 'ULocation', 'Universe', 'A U-Location represents a region of the Universe with Space-Time attributes.')
rel('uSubsetOf', 'is a subset of', 'UEnvironment', 'Universe', 'A U-Environment is an identified subset of the Universe.')
rel('mapsU', 'maps', 'UniverseMetaverseMap', 'ULocation', 'A Universe-Metaverse Map lists U-Locations and the corresponding M-Locations and/or Items with their Spatial Attitudes.')
rel('mapsM', 'maps to', 'UniverseMetaverseMap', 'MLocation', 'A Universe-Metaverse Map lists the M-Locations corresponding to U-Locations.')
rel('replicatesAsItem', 'replicates as', 'DigitalTwin', 'Item', 'A Digital Twin is the replica of an object or scene to the Metaverse as an Item.')
rel('replicatesAsRItem', 'replicates as', 'AnalogueTwin', 'RItem', 'An Analogue Twin is the replica of an Item to the Universe as an R-Item.')
rel('creates', 'creates', 'Render', 'RItem', 'Render is the action of creating an R-Item.')
rel('managedBy', 'is overseen by', 'MInstance', 'MetaverseManager', 'The Metaverse Manager oversees the operation of an M-Instance.')
rel('operatedBy', 'is overseen by', 'MEnvironment', 'MetaverseOperator', 'The Metaverse Operator oversees the operation of an M-Environment.')
rel('containsValue', 'contains', 'Wallet', 'Value', 'A Wallet is a container of Values (and of Assets, Licences, Rights, Transactions and Cryptographic Keys).')
rel('hasCurrency', 'has currency', 'Value', 'CurrencyObject', 'A Value combines an Amount and a Currency.')
rel('transfers', 'transfers', 'Transaction', 'Asset', 'A Transaction represents the transfer of digital assets, rights or values among participants.', DT + 'transaction/')
rel('describesRights', 'describes', 'Licence', 'Rights', 'A Licence describes the Rights to an Item or a Process that Licensor and Licensee hold during a Time.')
rel('provenanceOf', 'is the provenance of', 'Provenance', 'Asset', 'Provenance is an ordered list of Events representing lifecycle-relevant information about an Asset.')
rel('hasEvent', 'has Event', 'Provenance', 'Event', 'Each Event in the Provenance corresponds to an operation on the Asset.')
rel('combinesActions', 'combines', 'Event', 'ProcessAction', 'An Event is a Process Action or a logical combination of Process Actions performed at an expression of Time.')
rel('sentTo', 'is sent to', 'IPPMessage', 'Process', 'A Source Process sends an IPP Message to a Destination Process requesting the performance of a Process Action.')
rel('lists', 'lists', 'Capabilities', 'Action', 'Capabilities contain the list of Actions that can be performed on an Item, and that an M-Instance, M-Environment or Process can perform.')
rel('animates', 'animates', None, 'Item', 'A Command effects instantaneous, a Stream continuous changes to an Item or an R-Item via MM-Animate or MU-Animate.')
rel('componentOf', 'is a component of', 'Actuator', 'Device', 'An Actuator is a component of a Device.')
rel('enables', 'enables interaction with', 'Interface', 'MInstance', 'An Interface is a communication pathway enabling a human to interact with an M-Instance.')
rel('providesFunctionality', 'provides', 'Service', 'Functionality', 'A Service is a Process that can be called to provide specific Functionalities.')
rel('runsOn', 'runs on', 'App', 'Device', 'An App is an application-specific Program executed on a Device.')
rel('informs', 'provides information to', 'Oracle', 'UEnvironment', 'An Oracle is a Service providing U-Environment information to a Blockchain.')
rel('registers', 'opens', 'Register', 'Account', 'Register: a human requests a Registration Service to open an Account based on its Personal Data.')
rel('hasCategory', 'has category', 'Action', 'ActionCategory', 'Each Process Action belongs to a group of the table of Process Actions.', PA)
rel('hasComplement', 'has complement', 'ProcessAction', 'PAComplement', 'A Process Action request and response have complements: Nil, At, From, To or With.', PA)
rel('hasStatus', 'has status', None, 'ItemStatus', 'An Item, a Licence, a Contract, a Pricing Model is a Model or Final.', DT + 'item/')

# ---- terms MMM-TEC uses that other Standards own (with the Data Types of the Perception, Internal State and Space&Time groups)
PERCEPTION = {'3D Model Object': 'osd:ThreeDModelObject', '3D Model Event Descriptors': 'osd:ThreeDModelEventDescriptors', '3D Model Scene Descriptors': 'osd:ThreeDModelSceneDescriptors',
              '3D Model Scene Geometry': 'osd:ThreeDModelSceneGeometry', 'Animation Object': 'paf:AnimationObject', 'Avatar': 'paf:Avatar', 'Audio Object': 'osd:AudioObject',
              'Audio Event Descriptors': 'osd:AudioEventDescriptors', 'Audio Scene Descriptors': 'osd:AudioSceneDescriptors', 'Audio Scene Geometry': 'osd:AudioSceneGeometry',
              'Audio-Visual Object': 'osd:MultimodalObject', 'Audio-Visual Event Descriptors': 'osd:MultimodalEventDescriptors', 'Audio-Visual Scene Descriptors': 'osd:MultimodalSceneDescriptors',
              'Audio-Visual Scene Geometry': 'osd:MultimodalSceneGeometry', 'Basic Location Object': 'osd:BasicLocationObject', 'Location Object': 'osd:LocationObject', 'Speech Object': 'osd:SpeechObject',
              'Speech Event Descriptors': 'osd:SpeechEventDescriptors', 'Speech Scene Descriptors': 'osd:SpeechSceneDescriptors', 'Speech Scene Geometry': 'osd:SpeechSceneGeometry',
              'Visual Object': 'osd:VisualObject', 'Visual Event Descriptors': 'osd:VisualEventDescriptors', 'Visual Scene Descriptors': 'osd:VisualSceneDescriptors',
              'Visual Scene Geometry': 'osd:VisualSceneGeometry', 'Audio Source': 'cae:AudioSource',
              'Light Source': 'https://services.mpai.community/schemas/CVE/V1.0/data/LightSource.json', 'Acoustic Profile': 'cae:AcousticProfile',
              'Perceptible Entity': 'osd:PerceptibleEntity', 'Text Object': 'osd:TextObject', 'Simple Time': 'osd:SimpleTime'}
for k, v in PERCEPTION.items():
    if k not in {o[0] for o in OWNED}: OWNED.append((k, v, ''))
OWNED.append(('Human', 'osd:Human', 'A human being in the Universe. The Account references it; a User is a Process representing a Human; a Persona is a 3D Model used to render a User.'))

# ---- only Processes and Items (review of 2026-11-30, N-55): every element is a Process, an Item, an Action a Process performs or asks another Process to perform,
# or an Item Attribute; the sources are the passages of MMM-TEC V3.0 that say so (Architecture and Operation, Process Actions, Rules, Definitions).
ARCH = WEB + 'architecture-and-operation/'
RULES = DT + 'rules/'
ONLY_PI = ('In MMM there are only Processes and Items: "An M-Instance is populated by Processes", which perform Actions "Applied on: Processes, and/or Items" '
           '(Architecture and Operation); a Process that lacks the Capabilities or Rights to perform an Action "can request Process2" to perform it (Process Actions).')
ATTR = CHOICE + ': what can be said of an Item is open-ended'
cls('Item Attribute', [], 'Any status, state or attribute that can be said of an Item - of a table, that it is square or circular, brown or white, occupied or free, has 4 legs or 6. '
    'It is open-ended; the value lists of the schemas are some of them.', ATTR, 'term', cid_='ItemAttribute')
for c in list(CLASSES.values()):
    if c['group'] == 'value' and c['id'] != 'ItemAttribute': P(c['id'], 'ItemAttribute')
# Items and Processes the Definitions themselves state (each class keeps the Definitions as its source)
P('Stream', 'Item'); P('Command', 'Item')        # "A Item used to effect ... changes"; MM-Anim: "with a Stream or Command Item"
P('UserKeys', 'Item')                            # "The pair of public and private keys": the keys a User holds, as data
P('MInstanceProfile', 'Item', 'MetaverseProfile')  # the Profile of an M-Instance: "the Profile implemented by the M-Instance" (Rules)
P('DigitalTwin', 'Item')                         # "The replica of an object or scene to the Metaverse as an Item"
P('AnalogueTwin', 'RItem'); P('Twin', 'Item')   # Twin: its two kinds are Items; "The replica of an Item to the Universe as an R-Item"
P('Oracle', 'Service')                           # "A Service providing U-Environment information to a Blockchain"
P('MetaversePartner', 'User')                    # "A User participating in activities of a Metaverse Operator"
P('Render', 'Action')                            # "The action of creating an R-Item"
CLASSES['MInstanceProfile']['src'] = DEF; CLASSES['MInstanceProfile']['dfn'] = 'The Profile of an M-Instance: the Profile (Definitions: "A recognised subset of the Functionalities ... or Technologies ... specified by the Common Metaverse Specifications") that the M-Instance implements; its values are those of the Profiles schema.'
CLASSES['UserKeys']['dfn'] = CLASSES['UserKeys']['dfn'] + ' An Item: the keys a User holds, as data.'
# Token, Fungible Token, Non-Fungible Token and Entitlement: the Definitions define them for the reader, in human language; they are not elements of the ontology
HUMAN_LANGUAGE = [CLASSES[k]['name'] for k in ('Token', 'FungibleToken', 'NonFungibleToken', 'Entitlement') if k in CLASSES]
for k in ('Token', 'FungibleToken', 'NonFungibleToken', 'Entitlement'): CLASSES.pop(k, None)
rel('asksToPerform', 'asks', 'Process', 'ProcessAction', 'A Process performs Actions itself or, if it "does not have the necessary Capabilities and/or Rights to perform an Action", "can request Process2, that has the necessary Capabilities and Rights, to perform the Action" (Process Actions), with a Process Action.', PA)
rel('askedOf', 'is asked of', 'ProcessAction', 'Process', 'The Process that a Process Action asks to perform the Action: "The Action that Process1 requests Process2 to perform" (Process Actions, Table 1).', PA)
rel('attributeOf', 'is an attribute of', 'ItemAttribute', 'Item', 'A status, a state or an attribute is of an Item; what can be said of an Item is open-ended.', ATTR)
rel('holdsKeys', 'holds', 'User', 'UserKeys', 'User Keys are "The pair of public and private keys" of a User; the Self-Sovereign User Identifier is "derived from the User\'s Public Key" (Definitions).')
rel('profileOf', 'is the Profile of', 'MInstanceProfile', 'MInstance', 'An M-Instance Profile is "the Profile implemented by the M-Instance" (Rules), a Profile as the Definitions define it.', RULES)
rel('requiresRight', 'requires the Right of the requester', 'ProcessAction', 'Rights', 'Processes act "Based on: The M-Instance or M-Environment Rules and their own Rights" (Architecture and Operation); a Process Action is not performed (PA Status "InsRights") when "the requesting Process may not obtain the requested Rights" (Process Actions).', PA)
rel('acquiredThrough', 'is acquired through', 'Rights', 'Transaction', 'A Right may be "Acquired, e.g., obtained on the initiative of the Process"; a request "may follow a Transaction of a Value (i.e., an Amount in a Currency) to the Wallet of the requested Process" (Architecture and Operation); the Process Action is not performed (PA Status "InsValue") when "a Wallet referenced in the Transaction has insufficient funds" (Process Actions).', ARCH)
rel('mustBeAllowedBy', 'must be allowed by', 'ProcessAction', 'Rules', '"A Process Action shall be evaluated against the Rules in force at the Time at which it was requested" (Rules): the Rules of the M-Instance may not allow it, whatever the Rights of the requesting Process.', RULES)
rel('rulesOf', 'are the Rules of', 'Rules', 'MInstance', '"The Rules of an M-Instance include the economic rules of the M-Instance"; the Rules of an M-Environment are "the same as, or included in" them (Rules).', RULES)
def _up(i, seen=None):
    seen = set() if seen is None else seen
    for p in CLASSES.get(i, {}).get('parents', []):
        if p not in seen: seen.add(p); _up(p, seen)
    return seen
NEITHER = sorted(c['name'] for c in CLASSES.values() if c['id'] not in ('Item', 'Process', 'Action', 'ItemAttribute') and not ({'Item', 'Process', 'Action', 'ItemAttribute'} & _up(c['id'])))

# ---- the Event extended for the conditions of an A-User (N-57, 2026-12-01: pages Event and Basic Event of MMM-TEC V3.0, schemas Event.json and BasicEvent.json)
BEVPAGE, EVTPAGE = DT + 'basic-event/', DT + 'event/'
CLASSES['Event']['dfn'] = ('A Basic Event or a (possibly nested) combination of Events and Basic Events, with a Condition: the characters If followed by Time - a single Time, '
                           'or a Time Expression with its recurrence rule - and a Persistence.')
CLASSES['Event']['src'] = EVTPAGE
cls('Basic Event', ['Item'], 'One or two Action-Process Actions (APA) combined by a Logic Operator, possibly within a time window, or a Comparison of an Attribute of an Item or a State with a Value.',
    BEVPAGE, 'dt', cid_='BasicEvent', notation='MMM-BEV', holder=SCH + 'data/BasicEvent.json')
cls('Action-Process Action', ['Action'], 'An Action, done by a Process on its own, or a Process Action, done because another Process requested it: the same happening.', BEVPAGE, 'term', cid_='APA', notation='APA')
cls('Comparison', [], 'Attribute Operator Value Unit on an Item or a State: holds while the value of the Attribute compares so with the Value.', BEVPAGE, 'term', holder=SCH + 'data/BasicEvent.json')
cls('Label', [], 'A name for the value that fills an open field of a Basic Event; the value is given with the Event when the Event is met.', BEVPAGE, 'term', cid_='EventLabel', holder=SCH + 'data/BasicEvent.json')
cls('Persistence', [], 'How long an Event holds: Once, the first time it is met; Every time, at every occurrence; Until, at every occurrence until an Expiry.', EVTPAGE, 'value', holder=SCH + 'data/Event.json')
cls('Comparison Operator', [], 'The operator of a Comparison.', BEVPAGE, 'value', cid_='ComparisonOperator', holder=SCH + 'data/BasicEvent.json')
for v in ('Once', 'Every time', 'Until'): INDIVIDUALS.append(dict(id='Persistence' + cid(v), name=v, cls='Persistence', holder=SCH + 'data/Event.json'))
for v, n in (('>', 'Greater'), ('>=', 'GreaterOrEqual'), ('<', 'Less'), ('<=', 'LessOrEqual'), ('=', 'Equal'), ('!=', 'NotEqual')):
    INDIVIDUALS.append(dict(id='ComparisonOperator' + n, name=v, cls='ComparisonOperator', holder=SCH + 'data/BasicEvent.json'))
rel('hasBasicEvent', 'has Basic Event', 'Event', 'BasicEvent', 'An Event contains a Basic Event, or a structure of Events and Basic Events.', EVTPAGE)
rel('namesAPA', 'names', 'BasicEvent', 'APA', 'A Basic Event names one or two APAs, combined by a Logic Operator; a field of an APA left open matches any value.', BEVPAGE)
rel('hasComparison', 'has Comparison', 'BasicEvent', 'Comparison', 'A Basic Event can be a Comparison of an Attribute with a Value.', BEVPAGE)
rel('comparesAttribute', 'compares', 'Comparison', 'ItemAttribute', 'A Comparison compares an Attribute of an Item or a State with a Value, as the measurement annotation of the Attribute allows.', BEVPAGE)
rel('labels', 'labels', 'EventLabel', 'BasicEvent', 'A Label names the value that fills an open field of a Basic Event; the Event met gives the value.', BEVPAGE)

# ---- the measurable Attributes (N-57 item 8): the Item Attributes of the door Domain Knowledge (Apps\PGM\AUA\Access\DoorDomainKnowledge.json)
MEASURES = [
    msr.annotate('mmm:ItemPropertyNameOpenState', 'OpenState (Item Property)', 'whether an Item is open', None, msr.NAMED, 'MMM-IPR Item Property: Name OpenState, Value Open or Closed',
                 'the M-Instance, which performs the Property Change a Process requests; perceived by an MM-Capture of the M-Location'),
    msr.annotate('mmm:ItemPropertyNameLockState', 'LockState (Item Property)', 'whether an Item is locked', None, msr.NAMED, 'MMM-IPR Item Property: Name LockState, Value Locked or Unlocked',
                 'the M-Instance, which performs the Property Change a Process requests; perceived by an MM-Capture of the M-Location'),
]

FINDINGS = [
    ('Event', 'The Event and the Basic Event are extended for the conditions of an A-User (M3336 4): APAs (the acronym APA is not used elsewhere by MPAI), open fields with Labels, negation in a time window, Comparisons, recurrence and Persistence. How a Comparison on a State is assessed is not said (the State is not yet an Item of MMM-TEC), nor who matches the APAs of an Event. OpenState and LockState are annotated as named values (= and != only).'),
    ('Classes of MMM', ONLY_PI + ' The Actions are what a Process performs or asks another Process to perform; an Item Attribute is what can be said of an Item. '
     'As their definitions say, Persona, Stream, Command, User Keys, M-Instance Profile and Digital Twin are Items, Analogue Twin an R-Item, Oracle a Service, Metaverse Partner a User and Render an Action. '
     + ', '.join(HUMAN_LANGUAGE) + ' are defined by the Definitions for the reader, in human language; they are not elements of the ontology. '
     f'{len(NEITHER)} terms of the Definitions are neither a Process nor an Item in their definitions: ' + ', '.join(NEITHER) + '.'),
    ('Definitions', 'Account, Capabilities, M-Instance and Wallet are defined twice, in different words (Account and M-Instance also as Items); Universe-Metaverse Map is defined both as "Universe - Metaverse Map" and as an Item; Device both as a Term and as a Process; Level is both a type of Right and a subdivision of a Profile (here Rights Level and Metaverse Level).'),
    ('Actions', 'Actuator speaks of MU-Render, Command and Stream of MU-Anim.'),
    ('Services', 'The Definitions name the Service an Action requests (Location, Identification, Rights, ExIm, Registration, Communication ...); the Process Action pages name it differently (Locate, Identity Manage, Rights Manage, Import, Export, Register, Communicate ...).'),
    ('Rules', 'The Definitions give a Rule "a deontic verb - Permission, Prohibition, or Obligation"; the schemas of Rights, Rules and Penalties use Must, May and May Not (DeontEx). They are the Duty, Permission and Prohibition of ODRL.'),
    ('Headers', 'Process.json has the Header of Account (MMM-ACC); IPP.json and IPPMessage.json share MMM-IPP; ProcessAction.json and AnyProcessAction.json share MMM-PAC; the Data Types table gives MMM-DVO to Discovery Object (schema MMM-DSO) and MMM-PRO to Program Object (schema MMM-PRG); AnyItem, AnyAction and the vocabularies have no Header.'),
    ('Data Types table', 'The Perception group gives OSD-VSG to both Visual Event Descriptors and Visual Scene Geometry; it gives OSD acronyms to Audio Source and Acoustic Profile (Data Types of CAE-ASM, CAE-AUS and CAE-ACP) and to Light Source; it calls Audio-Visual the Multimodal Objects and Scenes of MPAI-OSD. Basic Certificate speaks of "MMM-TEC V2.0".'),
    ('Pages and schemas', 'Pre-Execution Disclosure and Fault Behaviour Report have a page without a schema link; Certificate Formats is a format list of MPAI-TFA (TFA/V1.5/formats/CertificateFormats.json); Basic Event, Simple Interpretation, Process Types and Process Actions have a schema and no page; License has no WDL.'),
    ('Any Item, Validation', 'The Definitions define Any Item with the words of Any Action ("the complete set of Actions").'),
    ('Price models', 'Three vocabularies of price models: PriceModels (PM-one_time ...), the ModelType of the Service Pricing Model (OneTime ...) and PriceModelIDs (PM-BasicOneTime ...).'),
    ('Other ontologies', 'Rights, Rules, Licences and Duties are close to W3C ODRL; Provenance and Events to PROV-O; Personal Data to DPV; Sensors and Actuators to SOSA; Value to schema.org MonetaryAmount; Certificates and Service Access Tokens to Verifiable Credentials. No published ontology covers the Metaverse as MMM does (M-Instance, Universe-Metaverse Map, the Process Actions between Universe and Metaverse); Wallet, Smart Contract, Token and Decentralised Identifier have no W3C ontology.'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'mmm:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix mmm: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', msr.PREFIX, '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MMM-TEC V3.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "3.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MMM-TEC V3.0, chapter Ontology. It imports the ontologies of MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-MMC V2.5 and CAE-ASM V1.0; terms of W3C ODRL, PROV-O, DPV, SOSA, ORG, Verifiable Credentials, OGC GeoSPARQL and schema.org are referenced by their identifiers. Every element has its source; elements marked MPAI choice say why. ' + ONLY_PI.replace('"', '\\"') + '"@en .', '']
    for c in CLASSES.values():
        L = [f'mmm:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c.get('alias'): L.append(f'skos:altLabel {q(c["alias"])}')
        if c.get('altname'): L.append(f'skos:altLabel {q(c["altname"])}')
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        if c.get('page') and c['page'] != c['src']: L.append(f'rdfs:seeAlso <{c["page"]}>')
        if c.get('category'): L.append(f'mmm:hasCategory mmm:ActionCategory{cid(c["category"])}')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'mmm:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        L = [f'mmm:{i["id"]} a owl:NamedIndividual, mmm:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])}']
        if i['holder']: L.append(f'rdfs:seeAlso <{i["holder"]}>')
        if i.get('match'): L.append(f'skos:closeMatch {t(i["match"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out += ['', msr.declarations(), *MEASURES]
    out += shared_actions(q)
    return '\n'.join(out) + '\n'


# ---- the Actions every domain shares (N-88)
DRAFT = 'A draft: not part of Technical Specification MMM-TEC V3.0.'
PERFORMED = ('performedBy', 'Action', 'Process', '{s} is done by {o}')
STATEMENTS = [(a['_Id'], 'performedBy', a['_PerformedBy']) for a in MMA.ACTIONS]
VOCABULARY = AK.terms(MMA.ACTIONS) + [('User', 'Process', 'a User')]

def shared_actions(q):
    r, d, g, said = PERFORMED
    out = ['', '# The Actions every domain shares. ' + DRAFT]
    out += [f'mmm:{i} a owl:Class, owl:NamedIndividual ; rdfs:subClassOf mmm:Action ; rdfs:label {q(w)} ; rdfs:comment {q(DRAFT)} .' for i, _, w in AK.terms(MMA.ACTIONS)]
    out += [f'mmm:{r} a owl:ObjectProperty ; rdfs:domain mmm:{d} ; rdfs:range mmm:{g} ; rdfs:label {q(said.format(s="X", o="Y"))} ; rdfs:comment {q(DRAFT)} .']
    out += [f'mmm:{s} mmm:{p} mmm:{o} .' for s, p, o in STATEMENTS]
    return out + AK.turtle('mmm', BASE, MMA.ACTIONS, MMA.FACTS, MMA.PLAN_KIND, q)

def vocabulary():
    r, d, g, said = PERFORMED
    return json.dumps({'Ontology': BASE, 'Terms': [{'Id': i, 'Kind': k, 'Words': w} for i, k, w in VOCABULARY],
                       'Relations': [{'Id': r, 'Subject': d, 'Object': g, 'Said': said}], 'Statements': [list(s) for s in STATEMENTS],
                       **AK.vocabulary(MMA.ACTIONS, MMA.FACTS, MMA.PLAN_KIND)}, indent=1) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES.values()}
    EXTWEB = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'), 'mmc': ('MPAI-MMC', 'https://mpai.community/standards/mpai-mmc/v2-5/ontology/'), 'cae': ('CAE-ASM', 'https://mpai.community/standards/mpai-cae/asm/v1-0/ontology/')}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n).replace('Three D', '3D')
    def nm(x):
        if x is None: return 'any'
        if x.startswith('http'): return f'<a href="{e(x)}">{e(x.split("community/")[1].split("/")[0] + ": " + x.split("/")[-1][:-5])}</a>'
        if ext(x):
            p, n = x.split(':', 1)
            if p in EXTWEB: return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
            return f'<a href="{e(ref(x))}">{EXTNAME[p]}: {e(n)}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        if s == DEF: return f'<a href="{DEF}">Definitions</a>'
        return f'<a href="{e(s)}">{e(s.replace(WEB, "").strip("/").split("/")[-1].replace("-", " ").title())}</a>'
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
    def row(c): return [e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), '; '.join(nm(o) for _, o in c['matches'])]
    H = ['Class', 'Is a', 'Definition', 'Source', 'Close to']
    order = lambda grp: sorted((c for c in CLASSES.values() if c['group'] == grp), key=lambda c: c['name'].lower())
    parts = ['<p>MMM-TEC V3.0 specifies the ontology of Table 1 to Table 8: the Terms of its Definitions, its Process Actions, its Data Types, their relations and the values of its schemas. '
             'Every element has a definition and the source of that definition in this Technical Specification. An element marked <em>MPAI choice</em> has no definition of its own in this '
             'Technical Specification; the reason is given.</p>',
             '<p>' + e(ONLY_PI) + ' Every class of the ontology is therefore a Process, an Item, an Action or an Item Attribute, except the terms that Table 7 lists.</p>',
             '<p>Processes - Apps, Devices, Services and Users - perform Actions on Items in M-Instances, as their Rights let them and under the Rules of the M-Instance; Items go from the Universe '
             'to the Metaverse and back; Assets are posted, licensed and transacted with Values in Wallets. The Objects, Scenes, Locations and the Space-Time Data Types are of MPAI-OSD V1.5, the '
             'Avatar and the Animation Object of MPAI-PAF V1.6, Personal Status, its Factors and the Summary of MPAI-MMC V2.5, the Acoustic Profile and the Audio Source of CAE-ASM V1.0: '
             'this ontology imports their ontologies (Table 6). The Qualifiers (MPAI-TFA) are referenced by their schemas.</p>',
             '<p>Where a concept of another ontology is close, it is given by its identifier: rights, permissions, prohibitions, duties and agreements of W3C '
             '<a href="https://www.w3.org/TR/odrl-vocab/">ODRL</a>, provenance and agents of <a href="https://www.w3.org/TR/prov-o/">PROV-O</a>, personal data of '
             '<a href="https://w3id.org/dpv">DPV</a>, sensors and actuators of <a href="https://www.w3.org/TR/vocab-ssn/">SOSA</a>, organisations of <a href="https://www.w3.org/TR/vocab-org/">ORG</a>, '
             '<a href="https://www.w3.org/TR/vc-data-model/">Verifiable Credentials</a>, OGC GeoSPARQL and <a href="https://schema.org/">schema.org</a>. Nothing of them is copied.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The Terms', H, [row(c) for c in order('term')]))
    parts.append(table('Table 2 – The Actions', ['Action', 'Group', 'Definition', 'Source', 'Close to'],
                       [[e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else '') + (f'<br/><em>Definitions: {e(c["alias"])}</em>' if c.get('alias') else ''), e(c.get('category') or '-'), e(c['dfn']), src(c['src']),
                         '; '.join(nm(o) for _, o in c['matches'])] for c in order('action')]))
    parts.append(table('Table 3 – The Data Types', H, [row(c) for c in order('dt')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    vals = {}
    for i in INDIVIDUALS: vals.setdefault(i['cls'], []).append(i['name'] + (f' ({nm(i["match"])})' if i.get('match') else ''))
    parts.append(table('Table 5 – The values', ['Class', 'Definition', 'Values', 'Source'], [[e(c['name']), e(c['dfn']), ', '.join(vals.get(c['id'], [])), src(c['src'])] for c in order('value')]))
    parts.append(table('Table 6 – The terms MMM-TEC uses that other Standards own', ['Term', 'Owner', 'Definition in MMM-TEC'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
    parts.append(table('Table 7 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    parts.append(msr.table_html('Table 8 – The measurable Attributes'))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    ok = lambda x: x is None or x in CLASSES or ext(x) or x.startswith('http')
    bad = [(c['id'], p) for c in CLASSES.values() for p in c['parents'] + [o for _, o in c['matches']] if not ok(p)] + [(r['id'], r['dom'], r['rng']) for r in RELATIONS if not (ok(r['dom']) and ok(r['rng']))]
    assert not bad, bad
    empty = [c['id'] for c in CLASSES.values() if not c['dfn']]
    assert not empty, empty
    AK.check(MMA.ACTIONS, MMA.FACTS)
    assert all(a['_PerformedBy'] in CLASSES and a['AskedBy'] in CLASSES for a in MMA.ACTIONS)
    # what the shared Actions bring must not be a name MMM-TEC already has
    new = {re.match(r'mmm:(\w+) a ', l).group(1) for l in shared_actions(lambda s: '""') if re.match(r'mmm:(\w+) a ', l)}
    assert not new & set(ids), sorted(new & set(ids))
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'mmm.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'mmm.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'mmm-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    open(os.path.join(HERE, 'mmm.vocabulary.json'), 'w', encoding='utf-8', newline='\n').write(vocabulary())
    from collections import Counter
    print(len(CLASSES), 'classes', dict(Counter(c['group'] for c in CLASSES.values())), len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
