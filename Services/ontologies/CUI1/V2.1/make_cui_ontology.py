r"""The ontology of CUI-CPP V2.1 (2026-11-29; request: "when you are done with AIH, do the same with CUI V2.1").

One list of elements gives the OWL file - cui.owl in RDF/XML, cui.ttl the same in Turtle - and the HTML of the chapter "Ontology" of the Technical Specification, so
that they say the same thing. Built as the ontologies of MPAI-AIF V3.0 and AIH-HSP V1.1.

Every element has: a preferred name (the term of CUI-CPP V2.1), a definition, its source (the page of CUI-CPP V2.1 the definition is taken from) and, where it has one,
its holder - the schema of CUI-CPP V2.1 that carries it. The Risk Taxonomy follows its schema (three levels: Area, category, Risk), with the names of the schema; a Risk
the schema lists in two categories is one Risk of both. The Risks have no definition in V2.1 beyond their name and place: their definition says that place. The scales of
the Secondary Risk Matrix and of the Secondary Risk Statements are values in their order. What the web page and the schemas of V2.1 say differently is in the chapter's
last table; the pages and schemas of V2.1 are not changed. Where a grouping or a relation is not written in V2.1, it is marked "MPAI choice" with its reason.

    python ontologies/CUI1/V2.1/make_cui_ontology.py      -> beside it: cui.owl, cui.ttl and cui-ontology.html (the chapter's content)
"""
import html, os, re

HOST = 'https://ontologies.mpai.community'                     # as for MPAI-AIF V3.0 and AIH-HSP V1.1 (the files are uploaded there)
BASE = HOST + '/CUI1/V2.1/cui#'
WEB = 'https://mpai.community/standards/mpai-cui/cpp/v2-1/'
DEF, DT = WEB + 'definitions/', WEB + 'data-types/'
RTX = DT + 'risk-taxonomy/'
SRM, SRS, CRD, LRD = DT + 'secondary-risk-matrix/', DT + 'secondary-risk-statements/', DT + 'cyber-risk-descriptors/', DT + 'climate-risk-descriptors/'
SCH = 'https://services.mpai.community/schemas/CUI1/V2.1/data/'
CHOICE = 'MPAI choice'
XSD = 'http://www.w3.org/2001/XMLSchema#'

def page(slug): return DT + slug + '/'
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', name.title().replace('&', 'And').replace('/', ' '))

# ---- classes: (id, name, parent, definition, source, holder, notation)
CLASSES = [
    ('Company', 'Company', None, 'The company being assessed by a CUI-CPP implementation.', CHOICE + ': used throughout the Definitions ("the Company being assessed"), not defined on its own', None, None),
    ('CompanyDefault', 'Company Default', None, 'The status of a company who has failed to make full and timely payments on its obligations.', DEF, None, None),
    ('BusinessDiscontinuity', 'Business Discontinuity', None, 'An interruption of the operations of a company for a period of time less than 2% of the Prediction Horizon.', DEF, None, None),
    ('PredictionHorizon', 'Prediction Horizon', None, 'Number of months for which Company Performance Prediction is sought.', DEF, None, 'CUI-PRH'),
    ('CompanyPerformancePrediction', 'Company Performance Prediction', None, 'The set of Organisation Descriptors, Primary Default Descriptors, Primary Discontinuity Descriptors, and Secondary Discontinuity Probability.', DEF, None, None),
    ('Descriptors', 'Descriptors', None, 'Data describing a Company, produced from its Statements or by the processing of the AIMs of CUI-CPP.', CHOICE + ': the common class of the Descriptors of the Definitions', None, None),
    ('FinancialDescriptors', 'Financial Descriptors', 'Descriptors', 'Data produced based on a set of accounting principles driving maintenance and reporting of company accounts so that financial statements can be consistent, transparent, and comparable across companies.', DEF, SCH + 'FinancialDescriptors.json', 'CUI-FND'),
    ('GovernanceDescriptors', 'Governance Descriptors', 'Descriptors', 'A set of indices/parameters that are used to assess the adequacy of the organisational model.', DEF, SCH + 'GovernanceDescriptors.json', 'CUI-GVD'),
    ('OrganisationDescriptors', 'Organisation Descriptors', 'Descriptors', 'A set of indices/parameters that include a Company Assessment and a vector of numbers representing the importance of a particular Governance Descriptor on the Company Assessment.', DEF, SCH + 'OrganisationDescriptors.json', 'CUI-ORD'),
    ('PrimaryDefaultDescriptors', 'Primary Default Descriptors', 'Descriptors', 'The Primary Default Probability, and two vectors of numbers representing the importance of a particular Governance Descriptor and of a particular Financial Descriptor on the Primary Default Probability.', DEF, SCH + 'PrimaryDefaultDescriptors.json', 'CUI-DFD'),
    ('PrimaryDiscontinuityDescriptors', 'Primary Discontinuity Descriptors', 'Descriptors', 'A vector of Primary Discontinuity Probabilities for each Machine Learning Model processing a Risk, and a matrix of numbers representing the importance of Governance Descriptors and Financial Descriptors.', DEF, SCH + 'PrimaryDiscontinuityDescriptors.json', 'CUI-DSD'),
    ('CyberRiskDescriptors', 'Cyber Risk Descriptors', 'Descriptors', 'Descriptors provided by the Company being assessed about Cyber Risk, for which a compliant Machine Learning Module is available.', CRD, SCH + 'CyberRiskDescriptors.json', 'CUI-YRD'),
    ('ClimateRiskDescriptors', 'Climate Risk Descriptors', 'Descriptors', 'Descriptors provided by the Company being assessed about Climate Risk, for which a compliant Machine Learning Module is available.', LRD, SCH + 'ClimateRiskDescriptors.json', 'CUI-LRD'),
    ('SecondaryDiscontinuityProbability', 'Secondary Discontinuity Probability', None, 'The probability that a company being assessed with an MPAI-CUI implementation suffers from a discontinuity in its business operations.', DEF, None, 'CUI-SRP'),
    ('Statements', 'Statements', None, 'What the Company being assessed states about itself.', CHOICE + ': the common class of the four Statements of the Definitions', None, None),
    ('FinancialStatements', 'Financial Statements', 'Statements', 'Statements by the Company being assessed about Company financial data.', DEF, SCH + 'FinancialStatements.json', 'CUI-FNS'),
    ('GovernanceStatements', 'Governance Statements', 'Statements', 'Statements by the Company being assessed about Company governance.', DEF, SCH + 'GovernanceStatements.json', 'CUI-GVS'),
    ('PrimaryRiskStatements', 'Primary Risk Statements', 'Statements', 'Statements by the Company being assessed about the Risks for which compliant Machine Learning Modules are available in the CUI-CAP.', DEF, SCH + 'PrimaryRiskStatements.json', 'CUI-PRS'),
    ('CyberRiskStatements', 'Cyber Risk Statements', 'PrimaryRiskStatements', 'The Primary Risk Statements about Cyber Risk.', page('cyber-risk-statements'), SCH + 'CyberRiskStatements.json', 'CUI-YRS'),
    ('ClimateRiskStatements', 'Climate Risk Statements', 'PrimaryRiskStatements', 'The Primary Risk Statements about Climate Risk.', page('climate-risk-statements'), SCH + 'ClimateRiskStatements.json', 'CUI-LRS'),
    ('SecondaryRiskStatements', 'Secondary Risk Statements', 'Statements', 'Statements by the Company being assessed about the Company-perceived first level Risks of the Risk Taxonomy: self-assessed Company Risks for which an AI Module is not available or may not be used.', DEF, SCH + 'SecondaryRiskStatements.json', 'CUI-SRS'),
    ('SecondaryRiskStatement', 'Secondary Risk Statement', None, 'What the Company states about one Risk: its Impact, Probability and Severity, each on the scale none, Low, Medium, High, and its Retention.', SRS, SCH + 'SecondaryRiskStatements.json', None),
    ('SecondaryRiskMatrix', 'Secondary Risk Matrix', None, 'The matrix that defines, for each Risk for which an AIM is not available, the characteristics affecting the Company Business Continuity: Occurrence, Impact, Severity and Retention.', SRM, SCH + 'SecondaryRiskMatrix.json', 'CUI-SRM'),
    ('RiskRating', 'Risk Rating', None, 'A row of the Secondary Risk Matrix: the Occurrence, Impact, Severity and Retention of one Risk.', SRM, SCH + 'SecondaryRiskMatrix.json', None),
    ('RiskAssessment', 'Risk Assessment', None, 'Attributes indicating the internal company assessment that measure potential or existing Vertical Risks, and their impact on the Business Continuity.', DEF, None, None),
    ('RiskTaxonomy', 'Risk Taxonomy', None, 'The classification of the Risks: in Areas, the Areas in categories, the categories in Risks.', RTX, SCH + 'RiskTaxonomy.json', 'CUI-RKT'),
    # the Risks: by how their impact is estimated, by their nature, and by the Risk Taxonomy
    ('Risk', 'Risk', None, 'An entity classified by the Risk Taxonomy.', DEF, SCH + 'RiskTaxonomy.json', None),
    ('PrimaryRisk', 'Primary Risk', 'Risk', 'Risk whose impact is estimated based on an available trained AI model.', DEF, None, None),
    ('SecondaryRisk', 'Secondary Risk', 'Risk', 'Risk whose impact is estimated based on Prediction Result Perturbation processing because a trained AI model is not available.', DEF, None, None),
    ('VerticalRisk', 'Vertical Risk', 'Risk', 'A risk that must be understood in a specific context/domain of the business.', DEF, None, None),
    ('SeismicRisk', 'Seismic Risk', 'Risk', 'The measure of the possible losses associated with the behaviour of a building or structure in likely earthquakes.', DEF, None, None),
    ('BusinessRisk', 'Business Risk', 'Risk', 'A Risk of the Business Area of the Risk Taxonomy.', RTX, SCH + 'RiskTaxonomy.json#/properties/RiskTaxonomy/properties/Business Area', 'Business Area'),
    ('ClimateRisk', 'Climate Risk', 'Risk', 'Risk of financial loss, disruption, or damage, caused by the occurrence of extreme weather events; in the Risk Taxonomy, a Risk of the Climate Area.', DEF, SCH + 'RiskTaxonomy.json#/properties/RiskTaxonomy/properties/Climate Area', 'Climate Area'),
    ('CyberRisk', 'Cyber Risk', 'Risk', 'Risk of financial loss, disruption, or damage, caused by the failure of the digital technologies due to unauthorised access, use, disclosure, disruption, modification, or destruction of the systems; in the Risk Taxonomy, a Risk of the Cyber Area.', DEF, SCH + 'RiskTaxonomy.json#/properties/RiskTaxonomy/properties/Cyber Area', 'Cyber Area'),
    # the scales
    ('ScaleValue', 'Scale Value', None, 'A value of one of the ordered scales of the Secondary Risk Matrix and of the Secondary Risk Statements.', CHOICE + ': the common class of the four scales, so that their values can be ordered', None, None),
    ('OccurrenceLevel', 'Occurrence', 'ScaleValue', 'The likelihood of the Risk happening, measured with three possible outcomes.', SRM, SCH + 'SecondaryRiskMatrix.json', None),
    ('ImpactLevel', 'Impact', 'ScaleValue', 'The extent of damage or disruption that would result if the Risk occurred, on a scale of three.', SRM, SCH + 'SecondaryRiskMatrix.json', None),
    ('SeverityLevel', 'Severity', 'ScaleValue', 'The impact of a Risk on the ability of the Company to deliver compliant products to the customer, on the internal efficiency, and in damage to people, to the environment or to property, measured by the estimated time needed to restore normal business activities; five values.', SRM, SCH + 'SecondaryRiskMatrix.json', None),
    ('StatementLevel', 'Statement Level', 'ScaleValue', 'The scale on which the Company states the Impact, Probability and Severity of a Risk: none, Low, Medium, High.', SRS, SCH + 'SecondaryRiskStatements.json', None),
]

# the Risk Taxonomy as its schema has it: Area -> [(category key, category name, [Risks])]
TAXONOMY = {
    'BusinessRisk': [('Risk Managements', 'Risk Management Risk', ['Fundamental Markets', 'Theft Risk', 'Fire Risk', 'Legislative/Policy', 'Keyman', 'Key Customers']),
                     ('Finance', 'Finance Risk', ['Exchange rate risk', 'Interest rate risk', 'Credit from banks', 'Fluctuation in raw material prices', 'Credit from third parties']),
                     ('Strategic/Operational', 'Strategic/Operational Risk', ['Contractual constraints – deliveries', 'Product compliance', 'New successful competitors',
                                                                             'Revocation of distribution/concession contracts', 'Suppliers', 'Credit from members']),
                     ('Compliance', 'Compliance Risk', ['Governance', 'Conflict of interest', 'Corporate group risk', 'Third party protection', 'Employee/Director/Collaborator protection',
                                                        'Complicity risk', 'Respect for human rights', 'Tax accounting error risk', 'Counterfeiting & Sabotage'])],
    'ClimateRisk': [('Physical Risks', 'Physical Risk', ['Business interruption - natural events', 'Risk of natural disasters', 'Seismic events', 'Floods']),
                    ('Transitional Risks', 'Transitional Risk', ['Emission of harmful gases', 'Environment/Pollution', 'Energy management', 'Market demand']),
                    ('ESG', 'ESG Risk', ['Water Management', 'Waste Management', 'Stakeholder Involvement', 'Workplace Safety & Hygiene', 'Relationships & Working Conditions',
                                         'Discrimination Risk', 'GDPR', 'Corruption Prevention', 'Anti-Money Laundering', 'Violation of national regulations', 'Image & Ethics', 'Complicity risk'])],
    'CyberRisk': [('Digitalisation', 'Digitalisation Risk', ['Data Loss and Backup', 'Business interruption - IT events', 'Credential loss']),
                  ('Embedded Systems & IoT', 'Embedded Systems & IoT Risk', ['Data Loss and Backup', 'Risk of unauthorized access']),
                  ('Cyber', 'Cyber Security Risk', ['Risk of enabling remote tools', 'Risk of unauthorized access']),
                  ('Legal', 'Legal Risk', ['AI act', 'Accessibility act'])],
}
AREA_NAME = {'BusinessRisk': 'Business Area', 'ClimateRisk': 'Climate Area', 'CyberRisk': 'Cyber Area'}
RISKS = {}                                   # risk name -> (id, [category ids])
for area, cats in TAXONOMY.items():
    for key, name, risks in cats:
        catid = cid(name)
        CLASSES.append((catid, name, area, f'A Risk of the category "{key}" of the {AREA_NAME[area]} of the Risk Taxonomy.', RTX,
                        SCH + f'RiskTaxonomy.json#/properties/RiskTaxonomy/properties/{AREA_NAME[area]}/properties/{key}', key))
        for r in risks:
            rid = cid(r) if cid(r).endswith('Risk') or cid(r).startswith('Risk') else 'Risk' + cid(r)
            RISKS.setdefault(r, (rid, []))[1].append(catid)

# ---- relations: (id, name, domain, range, definition, source, holder) - a range in xsd: is a value (datatype property)
RELATIONS = [
    ('states', 'states', 'Company', 'Statements', 'The Company being assessed makes Statements about itself.', DEF, None),
    ('describes', 'describes', 'Descriptors', 'Company', 'Descriptors describe the Company being assessed.', CHOICE + ': what the Descriptors of the Definitions are about', None),
    ('comprises', 'comprises', 'CompanyPerformancePrediction', 'Descriptors', 'A Company Performance Prediction is the set of Organisation Descriptors, Primary Default Descriptors, Primary Discontinuity Descriptors and Secondary Discontinuity Probability.', DEF, None),
    ('comprisesProbability', 'comprises', 'CompanyPerformancePrediction', 'SecondaryDiscontinuityProbability', 'A Company Performance Prediction includes the Secondary Discontinuity Probability.', DEF, None),
    ('forHorizon', 'is sought for', 'CompanyPerformancePrediction', 'PredictionHorizon', 'A Company Performance Prediction is sought for a number of months, its Prediction Horizon.', DEF, None),
    ('probabilityOfDefault', 'gives the probability of', 'PrimaryDefaultDescriptors', 'CompanyDefault', 'Primary Default Descriptors give the Primary Default Probability: the probability of Company Default.', DEF, SCH + 'PrimaryDefaultDescriptors.json'),
    ('probabilityOfDiscontinuity', 'gives the probability of', 'PrimaryDiscontinuityDescriptors', 'BusinessDiscontinuity', 'Primary Discontinuity Descriptors give, for each Machine Learning Model processing a Risk, the probability of Business Discontinuity.', DEF, SCH + 'PrimaryDiscontinuityDescriptors.json'),
    ('secondaryProbabilityOf', 'is the probability of', 'SecondaryDiscontinuityProbability', 'BusinessDiscontinuity', 'The Secondary Discontinuity Probability is the probability that the Company suffers from a discontinuity in its business operations.', DEF, None),
    ('aboutCyberRisk', 'is about', 'CyberRiskDescriptors', 'CyberRisk', 'Cyber Risk Descriptors are about Cyber Risk, for which a compliant Machine Learning Module is available.', CRD, SCH + 'CyberRiskDescriptors.json'),
    ('aboutClimateRisk', 'is about', 'ClimateRiskDescriptors', 'ClimateRisk', 'Climate Risk Descriptors are about Climate Risk, for which a compliant Machine Learning Module is available.', LRD, SCH + 'ClimateRiskDescriptors.json'),
    ('aboutRisk', 'is about', 'SecondaryRiskStatement', 'Risk', 'A Secondary Risk Statement is about one Risk of the Risk Taxonomy.', SRS, SCH + 'SecondaryRiskStatements.json'),
    ('hasStatement', 'has Statement', 'SecondaryRiskStatements', 'SecondaryRiskStatement', 'The Secondary Risk Statements are a Statement for each Risk.', SRS, SCH + 'SecondaryRiskStatements.json'),
    ('statedImpact', 'has stated Impact', 'SecondaryRiskStatement', 'StatementLevel', 'The extent of damage or disruption that would result if the Risk occurred.', SRS, SCH + 'SecondaryRiskStatements.json'),
    ('statedProbability', 'has stated Probability', 'SecondaryRiskStatement', 'StatementLevel', 'The likelihood or chance of a risk event occurring.', SRS, SCH + 'SecondaryRiskStatements.json'),
    ('statedSeverity', 'has stated Severity', 'SecondaryRiskStatement', 'StatementLevel', 'The severity of the consequences.', SRS, SCH + 'SecondaryRiskStatements.json'),
    ('statedRetention', 'has stated Retention', 'SecondaryRiskStatement', 'xsd:decimal', 'The percentage of the potential effect of the Risk which is retained in the Company, i.e., not transferred to a third party such as an insurance company.', SRS, SCH + 'SecondaryRiskStatements.json'),
    ('hasRating', 'has Rating', 'SecondaryRiskMatrix', 'RiskRating', 'The Secondary Risk Matrix has a row for each Risk for which an AIM is not available.', SRM, SCH + 'SecondaryRiskMatrix.json'),
    ('rates', 'rates', 'RiskRating', 'SecondaryRisk', 'A Risk Rating is about one Risk for which an AIM is not available.', SRM, SCH + 'SecondaryRiskMatrix.json'),
    ('hasOccurrence', 'has Occurrence', 'RiskRating', 'OccurrenceLevel', 'The likelihood of the Risk happening.', SRM, SCH + 'SecondaryRiskMatrix.json'),
    ('hasImpact', 'has Impact', 'RiskRating', 'ImpactLevel', 'The extent of damage or disruption that would result if the Risk occurred.', SRM, SCH + 'SecondaryRiskMatrix.json'),
    ('hasSeverity', 'has Severity', 'RiskRating', 'SeverityLevel', 'The impact of the Risk measured by the estimated time needed to restore normal business activities.', SRM, SCH + 'SecondaryRiskMatrix.json'),
    ('hasRetention', 'has Retention', 'RiskRating', 'xsd:decimal', 'The percentage of the potential effect of the Risk which is retained in the Company.', SRM, SCH + 'SecondaryRiskMatrix.json'),
    ('classifiedBy', 'is classified by', 'Risk', 'RiskTaxonomy', 'A Risk is an entity classified by the Risk Taxonomy.', DEF, SCH + 'RiskTaxonomy.json'),
    ('assesses', 'assesses', 'RiskAssessment', 'VerticalRisk', 'A Risk Assessment measures potential or existing Vertical Risks and their impact on Business Continuity.', DEF, None),
    ('higherThan', 'is higher than', 'ScaleValue', 'ScaleValue', 'A value of a scale is higher than the next one of the same scale, in the order the page gives.', CHOICE + ': the order in which the scales are given', None),
]

# ---- individuals: (id, name, class or classes, definition, source, holder, extra relations)
INDIVIDUALS = []
for r, (rid, cats) in RISKS.items():
    names = {c[0]: c[1] for c in CLASSES}
    where = ' and '.join(f'"{names[c]}"' for c in cats)
    INDIVIDUALS.append((rid, r, cats, f'The Risk "{r}" of the Risk Taxonomy, in the categor{"ies" if len(cats) > 1 else "y"} {where}.', RTX, SCH + 'RiskTaxonomy.json', []))
SCALES = [
    ('OccurrenceLevel', SRM, SCH + 'SecondaryRiskMatrix.json', [
        ('OccurrenceHigh', 'High', 'The risk is expected to occur.'), ('OccurrenceMedium', 'Medium', 'The risk may occur at some time.'),
        ('OccurrenceLow', 'Low', 'The risk may occur only in exceptional circumstances or is unlikely to occur.')]),
    ('ImpactLevel', SRM, SCH + 'SecondaryRiskMatrix.json', [
        ('ImpactMajor', 'Major', 'Company processes and/or products and services are altered significantly.'),
        ('ImpactModerate', 'Moderate', 'Some minor changes in the company processes and/or products and services.'),
        ('ImpactMinor', 'Minor', 'Relatively minor changes in the Company processes, and/or products and services.')]),
    ('SeverityLevel', SRM, SCH + 'SecondaryRiskMatrix.json', [
        ('SeveritySerious', 'Serious', 'Very important consequences on the conformity of products or the impossibility of delivery; damage to people, the environment or important damage to property. Estimated recovery time greater than 15 days.'),
        ('SeverityVeryRelevant', 'Very relevant', 'Very important consequences on the conformity of the products or the impossibility of their delivery; no damage to persons, marginal damage to the environment or major property damage. Estimated recovery time from 4 to 14 days.'),
        ('SeverityRelevant', 'Relevant', 'Significant consequences on product conformity or on-time delivery; substantial loss of internal efficiency; no damage to people and the environment but possible major damage to property. Estimated recovery time from 3 to 10 days.'),
        ('SeverityNotVeryRelevant', 'Not very relevant', 'Minor impacts on the ability to deliver compliant products; marginal loss of internal efficiency; no damage to people, environment, or property. Estimated recovery time from 2 to 5 days.'),
        ('SeverityIrrelevant', 'Irrelevant', 'No impact on the ability to deliver compliant products; no loss of internal efficiency; no damage to people, environment, or property. Estimated recovery time from 1 to 8 hours.')]),
    ('StatementLevel', SRS, SCH + 'SecondaryRiskStatements.json', [
        ('StatedHigh', 'High', 'The highest value of the scale.'), ('StatedMedium', 'Medium', 'The middle value of the scale.'),
        ('StatedLow', 'Low', 'The lowest value of the scale that is not none.'), ('StatedNone', 'none', 'The Risk has no Impact, Probability or Severity.')]),
]
for cls, src, hold, values in SCALES:
    for i, (vid, name, d) in enumerate(values):
        INDIVIDUALS.append((vid, name, [cls], d, src, hold, [('higherThan', values[i + 1][0])] if i + 1 < len(values) else []))

# ---- what the web pages and the schemas of CUI-CPP V2.1 say differently (said in the chapter; V2.1 is not changed)
FINDINGS = [
    ('Risk Taxonomy - levels', 'The page says the Taxonomy has two levels and lists seven first-level groups (Business Risks, Financial Risks, Strategic-Operational Risks, Compliance Risk, Climate Risks, ESG, Cyber); the schema has three: three Areas (Business, Climate, Cyber) and eleven categories. This ontology follows the schema.'),
    ('Risk Taxonomy - names', 'Only on the page: Supply management, Area Climate, Reputation, the group Remote Access, "Violation of 231/2001" (schema: Violation of national regulations), "Natural disasters" (schema: Risk of natural disasters); Market demand and Energy management are Business Risks on the page and Transitional Risks in the schema. Only in the schema: Business interruption - natural events.'),
    ('Risk Taxonomy - Risks in two categories', 'Data Loss and Backup (Digitalisation; Embedded Systems & IoT), Risk of unauthorized access (Embedded Systems & IoT; Cyber) and Complicity risk (Compliance; ESG) are listed twice: here each is one Risk of two categories.'),
    ('Risk Taxonomy - a garbled value', 'The schema value "Contractual constraints Ã¢â‚¬â€œ deliveries" is the en dash of the page ("Contractual constraints – deliveries") encoded twice; the ontology has the page\'s value.'),
    ('Risk Taxonomy - ESG', 'ESG (GDPR, Anti-Money Laundering, Corruption Prevention, ...) is in the Climate Area of the schema, while the Definitions define Climate Risk as caused by extreme weather events.'),
    ('Headers and acronyms', 'The Headers of five schemas are not the acronyms of the Data Types page: Risk Taxonomy CUI-RTX (page CUI-RKT), Cyber Risk Descriptors CUI-CRD (CUI-YRD), Governance Descriptors CUI-GVS (CUI-GVD; CUI-GVS is also the Header of Governance Statements), Primary Default Descriptors CUI-PDD (CUI-DFD), Primary Discontinuity Descriptors CUI-PSD (CUI-DSD). The ontology gives the page\'s acronyms.'),
    ('Schema titles', 'The schemas of Climate, Cyber and Financial Risk Statements have the titles of the Descriptors; Governance Statements is titled "GovernanceDescriptors".'),
    ('Missing schemas', 'Prediction Horizon (CUI-PRH) and Secondary Discontinuity Probability (CUI-SRP) are on the Data Types page but have no schema; the Secondary Discontinuity Probability page has the headings of an AIM page and no content.'),
    ('Risk Matrix', 'The Definitions describe the Risk Matrix as two rows (cyber and seismic) and four columns (occurrence, business impact, gravity, risk retention); the Secondary Risk Matrix page and schema have a row for each Risk for which an AIM is not available and Occurrence, Impact, Severity, Retention.'),
    ('Secondary Risk Statements', 'The Functional Requirements say "three parameters" and list four (Impact, Probability, Severity, Retention); the scale of the Statements (none, Low, Medium, High) is not the scales of the Matrix.'),
]


def is_value(r): return r.startswith('xsd:')

def ttl():
    out = [f'@prefix cui: <{BASE}> .', '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', f'@prefix xsd: <{XSD}> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of CUI-CPP V2.1"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "2.1" ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by CUI-CPP V2.1, chapter Ontology. Every element has its source; elements marked MPAI choice say why."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    def iri(h): return '<' + h.replace(' ', '%20') + '>'
    for c, name, parent, d, s, h, n in CLASSES:
        lines = [f'cui:{c} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if parent: lines.append(f'rdfs:subClassOf cui:{parent}')
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso {iri(h)}')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, d, s, h in RELATIONS:
        kind, r = ('owl:DatatypeProperty', rng) if is_value(rng) else ('owl:ObjectProperty', f'cui:{rng}')
        lines = [f'cui:{rid} a {kind} ; rdfs:label {q(name)} ; rdfs:domain cui:{dom} ; rdfs:range {r} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso {iri(h)}')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, classes, d, s, h, extra in INDIVIDUALS:
        types = ', '.join(f'cui:{c}' for c in classes)
        lines = [f'cui:{iid} a owl:NamedIndividual, {types} ; rdfs:label {q(name)} ; skos:notation {lit(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso {iri(h)}')
        lines += [f'cui:{p} cui:{o}' for p, o in extra]
        out.append(' ;\n    '.join(lines) + ' .')
    return '\n'.join(out) + '\n'


def owl():
    from xml.sax.saxutils import escape as x, quoteattr as qa
    ns = {'rdf': 'http://www.w3.org/1999/02/22-rdf-syntax-ns#', 'rdfs': 'http://www.w3.org/2000/01/rdf-schema#', 'owl': 'http://www.w3.org/2002/07/owl#',
          'skos': 'http://www.w3.org/2004/02/skos/core#', 'dcterms': 'http://purl.org/dc/terms/', 'cui': BASE}
    out = ['<?xml version="1.0" encoding="UTF-8"?>', '<rdf:RDF ' + ' '.join(f'xmlns:{k}="{v}"' for k, v in ns.items()) + '>',
           f'  <owl:Ontology rdf:about="{BASE[:-1]}">', '    <rdfs:label xml:lang="en">Ontology of CUI-CPP V2.1</rdfs:label>',
           f'    <owl:versionIRI rdf:resource="{BASE[:-1]}"/>', '    <owl:versionInfo>2.1</owl:versionInfo>', f'    <dcterms:source rdf:resource="{WEB}"/>',
           '    <rdfs:comment xml:lang="en">Specified by CUI-CPP V2.1, chapter Ontology. Every element has its source; elements marked MPAI choice say why.</rdfs:comment>',
           '  </owl:Ontology>']
    def common(name, d, s, h):
        lines = [f'    <rdfs:label xml:lang="en">{x(name)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                 f'    <dcterms:source rdf:resource={qa(s)}/>' if s.startswith('http') else f'    <dcterms:source xml:lang="en">{x(s)}</dcterms:source>']
        if h: lines.append(f'    <rdfs:seeAlso rdf:resource={qa(h.replace(" ", "%20"))}/>')
        return lines
    for c, name, parent, d, s, h, n in CLASSES:
        out += [f'  <owl:Class rdf:about={qa(BASE + c)}>'] + common(name, d, s, h)
        out += [f'    <rdfs:subClassOf rdf:resource={qa(BASE + parent)}/>'] if parent else []
        out += [f'    <skos:notation>{x(n)}</skos:notation>'] if n else []
        out += ['  </owl:Class>']
    for rid, name, dom, rng, d, s, h in RELATIONS:
        tag = 'owl:DatatypeProperty' if is_value(rng) else 'owl:ObjectProperty'
        out += [f'  <{tag} rdf:about={qa(BASE + rid)}>'] + common(name, d, s, h)
        out += [f'    <rdfs:domain rdf:resource={qa(BASE + dom)}/>', f'    <rdfs:range rdf:resource={qa(XSD + rng[4:] if is_value(rng) else BASE + rng)}/>', f'  </{tag}>']
    for iid, name, classes, d, s, h, extra in INDIVIDUALS:
        out += [f'  <owl:NamedIndividual rdf:about={qa(BASE + iid)}>'] + [f'    <rdf:type rdf:resource={qa(BASE + c)}/>' for c in classes] + [f'    <skos:notation>{x(name)}</skos:notation>']
        out += common(name, d, s, h) + [f'    <cui:{p} rdf:resource={qa(BASE + o)}/>' for p, o in extra] + ['  </owl:NamedIndividual>']
    return '\n'.join(out + ['</rdf:RDF>']) + '\n'


def chapter():
    e = html.escape
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions', RTX: 'Risk Taxonomy', SRM: 'Secondary Risk Matrix', SRS: 'Secondary Risk Statements', CRD: 'Cyber Risk Descriptors', LRD: 'Climate Risk Descriptors'}.get(s) or s.replace(DT, '').strip('/').replace('-', ' ').title()
        return f'<a href="{e(s)}">{e(label)}</a>'
    def hold(h):
        if not h: return ''
        return f'<a href="{e(h.replace(" ", "%20"))}">{e(h.replace(SCH, "").split("#")[0])}</a>'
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
    risk_cats = {c[0] for c in CLASSES if c[4] == RTX and c[0] not in ('RiskTaxonomy', 'BusinessRisk')} | {'BusinessRisk'}
    parts = ['<p>CUI-CPP V2.1 specifies the ontology of Table 1 to Table 5: the concepts of Company Performance Prediction, their relations, the Risks of the '
             f'<a href="{RTX}">Risk Taxonomy</a> and the scales of the <a href="{SRM}">Secondary Risk Matrix</a> and of the <a href="{SRS}">Secondary Risk Statements</a>. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the Data Type of CUI-CPP V2.1 that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given. '
             'The Risk Taxonomy is given as its schema has it - Areas, their categories and the Risks of each category; a Risk listed in two categories is one Risk of both. '
             'The Risks have no definition in this Technical Specification beyond their name and their place in the Taxonomy, which is what their definitions say.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. The Areas, categories and Risks keep the names of the schema (skos:notation). '
             f'Other Standards reference the elements of this ontology by their identifiers, which begin with {e(BASE)}. '
             'Table 6 lists what the pages and the schemas of CUI-CPP V2.1 say differently.</p>']
    parts.append(table('Table 1 – The classes of Company Performance Prediction', ['Class', 'Is a', 'Definition', 'Source', 'Holder'],
                       [[e(n), e(name.get(p, '')), e(d), src(s), hold(h)] for c, n, p, d, s, h, no in CLASSES if not (s == RTX and c != 'RiskTaxonomy')]))
    parts.append(table('Table 2 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'],
                       [[e(n), e(name[dm]), e(rg[4:] + ' (a number)' if is_value(rg) else name[rg]), e(d), src(s)] for rid, n, dm, rg, d, s, h in RELATIONS]))
    parts.append(table('Table 3 – The Areas and categories of the Risk Taxonomy', ['Class', 'Is a', 'Name in the schema'],
                       [[e(n), e(name.get(p, '')), e(no or '')] for c, n, p, d, s, h, no in CLASSES if s == RTX and c != 'RiskTaxonomy']))
    risks = [i for i in INDIVIDUALS if i[4] == RTX]
    parts.append(table('Table 4 – The Risks of the Risk Taxonomy', ['Risk', 'Category', 'Area'],
                       [[e(n), e(', '.join(name[c] for c in cls)), e(', '.join(sorted({AREA_NAME[[cc for cc in CLASSES if cc[0] == c][0][2]] for c in cls})))] for iid, n, cls, d, s, h, x in risks]))
    scales = [i for i in INDIVIDUALS if i[4] != RTX]
    parts.append(table('Table 5 – The values of the scales, highest first', ['Value', 'Scale', 'Definition', 'Source'],
                       [[e(n), e(name[cls[0]]), e(d), src(s)] for iid, n, cls, d, s, h, x in scales]))
    parts.append(table('Table 6 – What the pages and the schemas of CUI-CPP V2.1 say differently', ['Element', 'Difference'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i[0] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c[0] for c in CLASSES}; indiv = {i[0] for i in INDIVIDUALS}
    for c in CLASSES: assert c[2] is None or c[2] in known, c
    for r in RELATIONS: assert r[2] in known and (is_value(r[3]) or r[3] in known), r
    for i in INDIVIDUALS:
        assert all(c in known for c in i[2]), i
        for p, o in i[6]: assert p in {r[0] for r in RELATIONS} and o in indiv, (i[0], p, o)
    open(os.path.join(here, 'cui.owl'), 'w', encoding='utf-8', newline='\n').write(owl())
    open(os.path.join(here, 'cui.ttl'), 'w', encoding='utf-8', newline='\n').write(ttl())
    open(os.path.join(here, 'cui-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'individuals,', len(RISKS), 'Risks')
