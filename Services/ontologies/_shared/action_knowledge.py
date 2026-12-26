r"""WHAT AN ACTION NEEDS AND CHANGES, AS KNOWLEDGE OF AN ONTOLOGY (2026-12-17). Shared by the generators of the ontologies (APT, MTG, AUTO). Draft: not published, not part of a standard.

An Action is a term of an ontology of the kind Action. Besides its words (and the words people say for it) it has, as the Planning of the A-User needs it (M3360):
  Name, Action (the Process Action or the command it is carried out with), Performer, Parameters, Needs, Adds, Removes, Fails, Basis, Right, WDL (and, where it applies, AskedBy and Answer).
Needs, Adds and Removes are lists of facts: a fact is a list of words, ["at", "?a", "?from"]; a word that starts with ? is a variable; ["not", fact] is a fact that must not hold.
Every fact is of a relation the ontology declares (FACTS: its name and how many words it takes), so that one that is not known is refused when the ontology is made, not found by Planning.
An ontology also says what kind of plan its domain needs (PlanKind): a search over states (the door of an apartment), a protocol that the world keeps (a taxi ride), turn-taking (a meeting).

The keys of an Action that start with an underscore (_Id, _Words, _Sayings, _Realises) are the ontology's; the others are what Planning reads, and are written as they are into the file the planner reads.
"""
import json

REQUIRED = ('Name', 'Action', 'Performer', 'Parameters', 'Needs', 'Adds', 'Removes', 'Fails', 'Basis', '_Id', '_Words')


def _fact(f, facts, where):
    if f and f[0] == 'not':
        assert len(f) == 2, (where, 'not takes one fact', f)
        return _fact(f[1], facts, where)
    assert isinstance(f, list) and f and isinstance(f[0], str), (where, 'a fact is a list of words', f)
    assert f[0] in facts, (where, 'a fact of a relation the ontology does not declare', f[0])
    assert len(f) - 1 == facts[f[0]][0], (where, 'a fact of %s takes %d words' % (f[0], facts[f[0]][0]), f)


def check(actions, facts, activities=()):
    """facts: {name: (number of words, how it is said)}. activities: the Activities the Actions may realise."""
    names, ids = set(), set()
    for a in actions:
        for k in REQUIRED:
            assert k in a, (a.get('Name', '?'), 'has no', k)
        assert a['Name'] not in names, ('the Action is listed twice', a['Name'])
        assert a['_Id'] not in ids, ('the term is listed twice', a['_Id'])
        names.add(a['Name']); ids.add(a['_Id'])
        for key in ('Needs', 'Adds', 'Removes'):
            for f in a[key]:
                _fact(f, facts, a['Name'])
        if '_Realises' in a:
            assert a['_Realises'] in activities, (a['Name'], 'realises an Activity the ontology does not have', a['_Realises'])


def terms(actions):
    return [(a['_Id'], 'Action', a['_Words']) for a in actions]


def sayings(actions, activity_sayings):
    """What people say for an Action: its own words and those of the Activity it realises."""
    out = {}
    for a in actions:
        s = list(a.get('_Sayings', [])) + list(activity_sayings.get(a.get('_Realises', ''), []))
        if s:
            out[a['_Id']] = list(dict.fromkeys(s))
    return out


def plain(a):
    """The Action as Planning reads it: without the keys of the ontology."""
    return {k: v for k, v in a.items() if not k.startswith('_')}


def planner_file(actions):
    """Planning reads these: the Actions of the domain it plans in, and those of any ontology that are _Planned (an Action Planning may put in a plan with the others)."""
    return json.dumps({'Draft': True, 'Actions': [plain(a) for a in actions]}, indent=2, ensure_ascii=False) + '\n'


def turtle(prefix, base, actions, facts, plan_kind, q, form=None, shared=()):
    """The annotation properties, the facts and what each Action needs and changes, as Turtle. q quotes a string as a language-tagged literal.
    form: the prefix of the ontology that declares the form of an Action (the core); without it the ontology declares the form itself."""
    f_ = form or prefix
    props = ['processAction', 'performer', 'askedBy', 'parameters', 'needs', 'adds', 'removes', 'fails', 'basis', 'right', 'wdl', 'answer', 'also']
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    out = ['']
    if not form:
        out += ['%s:Fact a owl:Class ; rdfs:label "Fact"@en ; rdfs:comment "A relation of the facts Planning reasons over: an Action needs, adds and removes facts of these relations."@en .' % prefix]
        out += ['%s:%s a owl:AnnotationProperty ; rdfs:label "%s"@en .' % (prefix, p, p) for p in props]
        out += ['%s:planKind a owl:AnnotationProperty ; rdfs:label "plan kind"@en .' % prefix]
        out += ['%s:arity a owl:AnnotationProperty ; rdfs:label "number of words"@en .' % prefix]
    out += ['<%s> %s:planKind %s .' % (base[:-1], f_, q(plan_kind))]
    for name, (arity, said) in facts.items():
        if name in shared:
            assert shared[name] == (arity, said), (prefix, name, 'differs from the fact of the core')
            out.append('%s:fact_%s owl:sameAs %s:fact_%s .' % (prefix, name, f_, name))
            continue
        out.append('%s:fact_%s a owl:NamedIndividual, %s:Fact ; rdfs:label %s ; %s:arity %d .' % (prefix, name, f_, q(said), f_, arity))
    for a in actions:
        i = '%s:%s' % (prefix, a['_Id'])
        say = lambda p, v: out.append('%s %s:%s %s .' % (i, f_, p, v))
        say('processAction', lit(a['Action'])); say('performer', lit(a['Performer']))
        if 'AskedBy' in a: say('askedBy', lit(a['AskedBy']))
        say('parameters', lit(json.dumps(a['Parameters'], ensure_ascii=False)))
        for key in ('Needs', 'Adds', 'Removes'):
            for fact in a[key]:
                say(key.lower(), lit(json.dumps(fact, ensure_ascii=False)))
        for why in a['Fails']: say('fails', lit(why))
        if a.get('Right'): say('right', lit(a['Right']))
        say('basis', lit(a['Basis']))
        for line in a.get('WDL', []): say('wdl', lit(line))
        if a.get('Answer'): say('answer', lit(a['Answer']))
        if a.get('Also'): say('also', lit(a['Also']))
    return out


def vocabulary(actions, facts, plan_kind):
    """What goes into the vocabulary file besides the terms: the facts, the Actions as Planning reads them, and the kind of plan."""
    return {
        'PlanKind': plan_kind,
        'Facts': [{'Id': n, 'Words': arity, 'Said': said} for n, (arity, said) in facts.items()],
        'Actions': [dict(plain(a), Id=a['_Id'], Words=a['_Words'], **({'Realises': a['_Realises']} if '_Realises' in a else {}), **({'Ask': a['_Ask']} if '_Ask' in a else {}), **({'Say': a['_Say']} if '_Say' in a else {})) for a in actions],
    }
