r"""The ontology of MPAI-GME V2.1 (2026-11-30, the author: "the standards without an ontology").

MPAI-GME V2.1 (Governance of the MPAI Ecosystem) specifies the Documents MPAI produces, the Ecosystem they generate, the Players of the Ecosystem - MPAI,
Implementers, the MPAI Store, Performance Assessors, Users - and its Operation. The terms are those of its Definitions, the Players and their roles those of the
chapter Ecosystem, the data of the Ecosystem those of its Table 3. The MPAI Store and the implementations of AIMs are concepts of MPAI-AIF V3.0: this ontology
imports the AIF ontology. Built with ontologies\tools\simple_ontology.py from the pages read into sources\gme-pages.json on 2026-11-30.

    python ontologies/GME/V2.1/make_gme_ontology.py      -> beside it: gme.ttl, gme.owl and gme-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('so', os.path.join(HERE, '..', '..', 'tools', 'simple_ontology.py')); so = importlib.util.module_from_spec(spec); spec.loader.exec_module(so)
WEB = 'https://mpai.community/standards/mpai-gme/v2-1/'
ECO, DOC, OP = WEB + 'ecosystem/', WEB + 'documents/', WEB + 'operation/'
C = dict(
    here=HERE, name='gme', prefix='gme', folder='GME', version='V2.1', web=WEB, label='MPAI-GME V2.1', short='MPAI-GME V2.1', schemas=None, schema_web='', imports=['aif'],
    scope='the Terms of its Definitions, the Players of the MPAI Ecosystem, the Documents MPAI produces, the data of the Ecosystem, the Levels of an Implementation and the relations of the Players.',
    intro='The MPAI Ecosystem is made of the Players that cooperate in it - MPAI, Implementers, the MPAI Store, Performance Assessors, Users and Service Providers - of the Documents MPAI produces '
          '(the four components of an MPAI Standard) and of the data the Players exchange. The MPAI Store and the Implementations of AIMs are those of MPAI-AIF V3.0.',
    classes=[
        ('Ecosystem Player', [], 'An entity that cooperates in the MPAI Ecosystem: MPAI, an Implementer, the MPAI Store, a Performance Assessor, a User or a Service Provider.', so.CHOICE + ': the heading "Ecosystem Players" of the chapter Ecosystem', {'group': 'own'}),
        ('MPAI', ['EcosystemPlayer'], 'The root of trust of the MPAI Ecosystem: it defines the rules of Governance, develops the four components of an MPAI Standard, establishes the MPAI Store and appoints Performance Assessors.', ECO, {'group': 'own'}),
        ('MPAI Store', ['EcosystemPlayer'], 'An independent commercial not-for-profit entity mandated by MPAI that assigns ImplementerIDs as IIDRA, tests Implementations for security and Conformance, labels them with a Level, distributes them and manages a reputation system.', ECO, {'group': 'own', 'matches': [('exactMatch', 'aif:MPAIStore')]}),
        ('Document', [], 'What MPAI produces: a Standard and its four components - Technical Specification, Reference Software Specification, Conformance Testing Specification, Performance Assessment Specification.', so.CHOICE + ': the chapter Documents, under one name', {'group': 'own'}),
        ('Ecosystem Data', [], 'The data proper of the MPAI Ecosystem (Table 3 of the chapter Ecosystem): Conformance data, Performance data, Implementations, Licences.', so.CHOICE + ': the heading of Table 3', {'group': 'own'}),
        ('Conformance Data', ['EcosystemData'], 'Data developed by MPAI to test the Conformance of an Implementation, version-controlled by MPAI and freely accessible from the MPAI Store.', ECO, {'group': 'own'}),
        ('Performance Data', ['EcosystemData'], 'Data developed or specified by MPAI to assess the Performance of an Implementation, version-controlled by MPAI and possibly accessible from a qualified third party.', ECO, {'group': 'own'}),
        ('Licence', ['EcosystemData'], 'A token describing the rights of a User to an Implementation.', ECO, {'group': 'own', 'matches': [('relatedMatch', 'aif:AIMLicence')]}),
    ],
    term_parents={'Implementer': ['EcosystemPlayer'], 'Performance Assessor': ['EcosystemPlayer'], 'User': ['EcosystemPlayer'], 'Service Provider': ['EcosystemPlayer'],
                  'Conformance Tester': ['EcosystemPlayer'], 'ImplementerID Registration Authority (IIDRA)': ['EcosystemPlayer'],
                  'Standard': ['Document'], 'Technical Specification': ['Document'], 'Accessory Technical Specification': ['TechnicalSpecification'],
                  'Application-oriented Technical Specification': ['TechnicalSpecification'], 'Reference Software Specification': ['Document'],
                  'Conformance Testing Specification': ['Document'], 'Performance Assessment Specification': ['Document'], 'Implementation': ['EcosystemData']},
    term_ids={'ImplementerID (IID)': 'ImplementerID', 'ImplementerID Registration Authority (IIDRA)': 'IIDRA'},
    term_matches={'Implementation': [('relatedMatch', 'aif:AIMImplementation')]},
    skip_terms=('Interoperability Level',),
    values=[('InteroperabilityLevel', 'Interoperability Level', 'The label the MPAI Store gives an Implementation by the tests it has passed and the Grade a Performance Assessor has notified.', ECO, None,
             [('Level 1', 'The Implementation has passed the Security Validation and the Conformance with MPAI-AIF tests.'),
              ('Level 2', 'The Implementation has also passed the Conformance with an Application-oriented Technical Specification tests.'),
              ('Level 3', 'A Performance Assessor has notified that the Implementation has a Grade above the minimum level.')])],
    relations=[
        ('establishes', 'establishes', 'MPAI', 'MPAIStore', 'MPAI establishes the MPAI Store, to which it assigns the Ecosystem activities.', ECO),
        ('appoints', 'appoints', 'MPAI', 'PerformanceAssessor', 'MPAI appoints Performance Assessors for a domain and a Performance category; it may revoke the appointment.', ECO),
        ('develops', 'develops', 'MPAI', 'Document', 'MPAI develops the four components of an MPAI Standard.', DOC),
        ('obtains', 'obtains', 'Implementer', 'ImplementerID', 'An Implementer obtains an ImplementerID from the IIDRA.', ECO),
        ('assigns', 'assigns', 'IIDRA', 'ImplementerID', 'The MPAI Store, as ImplementerID Registration Authority, assigns ImplementerIDs to Implementers.', ECO),
        ('submits', 'submits', 'Implementer', 'Implementation', 'An Implementer submits Implementations to the MPAI Store and may submit them to Performance Assessors.', ECO),
        ('tests', 'tests', 'MPAIStore', 'Implementation', 'The MPAI Store tests the Implementations submitted for Security Validation and Conformance.', ECO),
        ('labels', 'labels with', 'MPAIStore', 'InteroperabilityLevel', 'The MPAI Store labels each Implementation with a Level.', ECO),
        ('assesses', 'assesses', 'PerformanceAssessor', 'Implementation', 'A Performance Assessor assesses the Performance (the Grade) of an Implementation; not of its own.', ECO),
        ('distributes', 'distributes', 'MPAIStore', 'Implementation', 'The MPAI Store posts Implementations for download by Users and Service Providers.', ECO),
        ('licensedBy', 'is used under', 'User', 'Licence', 'A User uses an Implementation under a Licence.', ECO),
    ],
    owned=[('MPAI Store', 'aif:MPAIStore', 'The same concept (exactMatch): the Player of the Ecosystem.'), ('AIM Implementation', 'aif:AIMImplementation', 'An Implementation of an AIM is one of the Implementations of the Ecosystem.')],
    findings=[('Pages of the Ecosystem', 'The ToC links the chapters Documents, Ecosystem and Operation; three other published pages - Ecosystem Players, Ecosystem Operation, Ecosystem Data Types - say the same in another wording '
               '(for instance the Levels "if d.i and d.ii tests have been passed" against "if 3.1 and 3.2 tests have been passed") and are linked from no ToC.'),
              ('MPAI Store', 'Defined as a Player by MPAI-GME and as a concept by MPAI-AIF V3.0: this ontology states they are the same (exactMatch).')],
)
if __name__ == '__main__': so.build(C)
