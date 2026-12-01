r"""The measurement annotation of the MPAI ontologies (N-57 item 8, 2026-12-01; M3336 section 7): for each measurable Attribute, its quantity, its unit, the comparisons that
make sense, the Data Type field that carries it and the AIM that produces it; for a derived Attribute, what it is computed from and how. Defined once, here, and used by every
generator that annotates an Attribute: each writes the same declarations of the annotation properties into its ontology (declarations(), prefix PREFIX), the annotations of
its Attributes (annotate()) and, in its chapter, the table of its measurable Attributes (table_html()).

The namespace https://ontologies.mpai.community/measure# is an MPAI choice: the annotation properties belong to no one Standard (an MPAI namespace is an open question).
"""
import html

NS = 'https://ontologies.mpai.community/measure#'
PREFIX = f'@prefix msr: <{NS}> .'
SOURCE = 'MPAI choice: the measurement annotation of M3336 section 7 - a comparison is meaningful only if it is known what the Attribute measures, in which unit, and where its value comes from'
ORDERED = '>, >=, <, <=, =, !='     # ordered values
NAMED = '=, !='                     # named values

PROPERTIES = [
    ('quantity', 'quantity', 'The quantity that a measurable Attribute measures (for instance loudness).'),
    ('unit', 'unit', 'The unit of the values of the Attribute (for instance LUFS); a named value has none.'),
    ('comparisons', 'comparisons', 'The comparisons that make sense on the Attribute: ordered values ">, >=, <, <=, =, !="; named values "=, !=".'),
    ('carriedBy', 'carried by', 'The Data Type and its field that carry the value of the Attribute.'),
    ('producedBy', 'produced by', 'The AIM, or the Process, that produces the value of the Attribute, and how it is asked for it.'),
    ('derivedFrom', 'derived from', 'For a derived Attribute: an Attribute or a Data from which it is computed.'),
    ('computation', 'computation', 'For a derived Attribute: how it is computed.'),
]

def _q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'

def declarations():
    """The Turtle declaring the annotation properties (the same in every ontology that uses them)."""
    return '\n'.join(f'msr:{p} a owl:AnnotationProperty ; rdfs:label {_q(label)} ; skos:definition {_q(d)} ; dcterms:source {_q(SOURCE)} .' for p, label, d in PROPERTIES) + '\n'

ATTRIBUTES = []    # what the generator annotated, for its chapter

def annotate(subject, name, quantity, unit, comparisons, carried, produced=None, derived=(), computation=None):
    """The Turtle of the annotations of one Attribute (subject: its prefixed name in the generator's Turtle). derived: prefixed names of what it is computed from."""
    ATTRIBUTES.append(dict(subject=subject, name=name, quantity=quantity, unit=unit, comparisons=comparisons, carried=carried, produced=produced, derived=list(derived), computation=computation))
    L = [f'{subject} msr:quantity {_q(quantity)}', f'msr:comparisons {_q(comparisons)}', f'msr:carriedBy {_q(carried)}']
    if unit: L.insert(1, f'msr:unit {_q(unit)}')
    if produced: L.append(f'msr:producedBy {_q(produced)}')
    L += [f'msr:derivedFrom {d}' for d in derived]
    if computation: L.append(f'msr:computation {_q(computation)}')
    return ' ;\n    '.join(L) + ' .'

def table_html(caption, label=lambda x: x):
    """The chapter's table of the measurable Attributes annotated; label turns a prefixed name into its text."""
    e = html.escape
    rows = ''.join('<tr>' + ''.join(f'<td>{c}</td>' for c in (e(a['name']), e(a['quantity']), e(a['unit'] or '-'), e(a['comparisons']), e(a['carried']),
                   e(a['produced'] or '') + ('; computed from ' + ', '.join(label(d) for d in a['derived']) + (': ' + e(a['computation']) if a['computation'] else '') if a['derived'] else '')))
                   + '</tr>' for a in ATTRIBUTES)
    return (f'<p><strong>{e(caption)}</strong></p><p>Each measurable Attribute is annotated, with the annotation properties of {e(NS)} (the same in every MPAI ontology), '
            'with its quantity, its unit, the comparisons that make sense (ordered values: greater, less, equal; named values: equal only), the field that carries it and the AIM '
            'that produces it; a derived Attribute with what it is computed from and how. A condition compares an Attribute with a value only as its annotation allows.</p>'
            '<table style="width: 100%;"><thead><tr><th>Attribute</th><th>Quantity</th><th>Unit</th><th>Comparisons</th><th>Carried by</th><th>Produced by / computed from</th></tr></thead>'
            f'<tbody>{rows}</tbody></table>')

def owl_xml(resolve):
    """The same as declarations() and the annotations, in RDF/XML, for a generator that writes its OWL by hand (the prefix msr must be declared in its rdf:RDF as NS).
    resolve turns a prefixed name into its IRI."""
    from xml.sax.saxutils import escape as x, quoteattr as qa
    out = []
    for p, label, d in PROPERTIES:
        out += [f'  <owl:AnnotationProperty rdf:about={qa(NS + p)}>', f'    <rdfs:label xml:lang="en">{x(label)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                f'    <dcterms:source xml:lang="en">{x(SOURCE)}</dcterms:source>', '  </owl:AnnotationProperty>']
    for a in ATTRIBUTES:
        out += [f'  <rdf:Description rdf:about={qa(resolve(a["subject"]))}>', f'    <msr:quantity xml:lang="en">{x(a["quantity"])}</msr:quantity>']
        if a['unit']: out.append(f'    <msr:unit xml:lang="en">{x(a["unit"])}</msr:unit>')
        out += [f'    <msr:comparisons xml:lang="en">{x(a["comparisons"])}</msr:comparisons>', f'    <msr:carriedBy xml:lang="en">{x(a["carried"])}</msr:carriedBy>']
        if a['produced']: out.append(f'    <msr:producedBy xml:lang="en">{x(a["produced"])}</msr:producedBy>')
        out += [f'    <msr:derivedFrom rdf:resource={qa(resolve(d))}/>' for d in a['derived']]
        if a['computation']: out.append(f'    <msr:computation xml:lang="en">{x(a["computation"])}</msr:computation>')
        out.append('  </rdf:Description>')
    return out
