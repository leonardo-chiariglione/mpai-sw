r"""A small ontology of holding an MMM meeting (2026-12-17). A draft: not published, not part of a standard. It is the context ontology of a meeting, the sibling of the one of a visit to an apartment
(APT V0.1): an A-User that is the Secretary of a meeting is given it as its domain knowledge, as the A-Users of My MMM Life are given the apartment.

One list gives the three files, so that they say the same thing: meeting.ttl (Turtle), meeting.owl (RDF/XML) and meeting.vocabulary.json, which the software reads to know the terms, the relations, the
statements and the words people say for each Activity. It describes a meeting in general; the particular meeting (its title, its guests, its start) comes from the world.

A statement is (term, relation, term). The terms are classes that are also used as individuals (OWL 2 punning). The words people say are skos:altLabel of the Activity.

    python Services/ontologies/MTG/V0.1/make_meeting_ontology.py
"""
import json, os, sys
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, '..', '..', '_shared'), os.path.join(HERE, '..', '..', 'MMM4', 'V3.0')]
import action_knowledge as AK
import meeting_actions as MA
import mmm_actions as MMA   # the Actions every domain shares, of the MMM ontology: read from where they are written, not copied

BASE = 'https://ontologies.mpai.community/MTG/V0.1/meeting#'

# ---- the kinds of terms and the terms: (id, parent, the words for it)
KINDS = ['Place', 'Thing', 'Role', 'Activity', 'Action']
TERMS = [
    ('MPAIBuilding', 'Place', 'in the MPAI building'), ('MeetingsWing', 'Place', 'in the Meetings wing of the MPAI building'), ('MeetingRoom', 'Place', 'in the meeting room'),
    ('Meeting', 'Thing', 'the meeting'), ('Invitation', 'Thing', 'an invitation'), ('Seat', 'Thing', 'a seat'), ('Board', 'Thing', 'the board'),
    ('Hand', 'Thing', 'the hand'), ('Floor', 'Thing', 'the floor'), ('Microphone', 'Thing', 'the microphone'), ('Screen', 'Thing', 'the screen'), ('Slides', 'Thing', 'the slides'),
    ('Summary', 'Thing', 'the summary'), ('Minutes', 'Thing', 'the minutes'), ('Language', 'Thing', 'a language'),
    ('Convener', 'Role', 'the convener, the MMM Chair of the meeting'), ('Secretary', 'Role', 'the Secretary, an A-User of the convener'), ('Participant', 'Role', 'a participant'),
    ('Guest', 'Role', 'a guest, invited by the convener'), ('AUser', 'Role', 'an A-User, an Autonomous User that serves a human'),
    ('Convening', 'Activity', 'convening the meeting'), ('Inviting', 'Activity', 'inviting the guests'), ('WaitingForTheStart', 'Activity', 'waiting for the start'),
    ('Joining', 'Activity', 'joining the meeting'), ('BeingSeated', 'Activity', 'being seated'), ('Speaking', 'Activity', 'speaking'),
    ('RaisingTheHand', 'Activity', 'raising the hand'), ('LoweringTheHand', 'Activity', 'lowering the hand'),
    ('Muting', 'Activity', 'muting the microphone'), ('Unmuting', 'Activity', 'unmuting the microphone'),
    ('SharingTheScreen', 'Activity', 'sharing the screen'), ('StoppingTheSharing', 'Activity', 'stopping the sharing'), ('EditingSlides', 'Activity', 'editing the slides'),
    ('KeepingMinutes', 'Activity', 'keeping the minutes'), ('AskingForASummary', 'Activity', 'asking for a summary'), ('MakingTheSummary', 'Activity', 'making the summary'),
    ('ReadingTheSummary', 'Activity', 'reading the summary'), ('HidingTheSummary', 'Activity', 'hiding the summary'), ('StoppingTheReading', 'Activity', 'stopping the reading'),
    ('AnsweringAloud', 'Activity', 'answering aloud'), ('AnsweringInWriting', 'Activity', 'answering in writing'), ('ReturningToTheMeeting', 'Activity', 'going back to the meeting'),
    ('ClosingTheMeeting', 'Activity', 'closing the meeting'), ('ConfirmingTheClosing', 'Activity', 'confirming the closing'), ('Leaving', 'Activity', 'leaving the meeting'),
] + AK.terms(MA.ACTIONS)

# ---- the relations: (id, kind of the subject, kind of the object, how a statement is said)
RELATIONS = [
    ('isAt', 'Thing', 'Place', '{s} is {o}'),
    ('usedFor', 'Thing', 'Activity', '{s} is used for {o}'),
    ('concerns', 'Activity', 'Thing', '{s} concerns {o}'),
    ('doneFrom', 'Activity', 'Place', '{s} is done {o}'),
    ('doneBy', 'Activity', 'Role', '{s} is done by {o}'),
    ('allowedBy', 'Activity', 'Role', '{s} is allowed by {o}'),
    ('followedBy', 'Activity', 'Activity', 'after {s} comes {o}'),
    ('mayDo', 'Role', 'Activity', '{s} may see to {o}'),
    ('mayNotDo', 'Role', 'Activity', '{s} may not see to {o}'),
    ('shouldDo', 'Role', 'Activity', '{s} should see to {o}'),
    ('shouldNotDo', 'Role', 'Activity', '{s} should refrain from {o}'),
    ('realises', 'Action', 'Activity', '{s} carries out {o}'),
    ('performedBy', 'Action', 'Role', '{s} is done by {o}'),
    ('askedBy', 'Action', 'Role', '{s} is asked for by {o}'),
]

# ---- what is known of a meeting in general (from the meeting program of the MMM: its rules, as they are today)
STATEMENTS = [
    ('MeetingsWing', 'partOf', 'MPAIBuilding'), ('MeetingRoom', 'partOf', 'MeetingsWing'),
    ('Meeting', 'isAt', 'MeetingRoom'), ('Seat', 'isAt', 'MeetingRoom'), ('Board', 'isAt', 'MeetingRoom'),
    ('Microphone', 'usedFor', 'Speaking'), ('Hand', 'usedFor', 'RaisingTheHand'), ('Screen', 'usedFor', 'SharingTheScreen'), ('Slides', 'usedFor', 'EditingSlides'),
    ('Minutes', 'usedFor', 'MakingTheSummary'), ('Summary', 'usedFor', 'ReadingTheSummary'),
    # who does what
    ('Convening', 'doneBy', 'Convener'), ('Inviting', 'doneBy', 'Convener'), ('ClosingTheMeeting', 'doneBy', 'Convener'), ('ConfirmingTheClosing', 'doneBy', 'Convener'),
    ('WaitingForTheStart', 'doneBy', 'Guest'), ('Joining', 'doneBy', 'Guest'), ('BeingSeated', 'doneBy', 'Participant'), ('Speaking', 'doneBy', 'Participant'),
    ('RaisingTheHand', 'doneBy', 'Participant'), ('LoweringTheHand', 'doneBy', 'Participant'), ('Muting', 'doneBy', 'Participant'), ('Unmuting', 'doneBy', 'Participant'),
    ('SharingTheScreen', 'doneBy', 'Participant'), ('StoppingTheSharing', 'doneBy', 'Participant'), ('EditingSlides', 'doneBy', 'Participant'),
    ('AskingForASummary', 'doneBy', 'Participant'), ('ReadingTheSummary', 'doneBy', 'Participant'), ('HidingTheSummary', 'doneBy', 'Participant'), ('StoppingTheReading', 'doneBy', 'Participant'),
    ('AnsweringAloud', 'doneBy', 'Secretary'), ('AnsweringInWriting', 'doneBy', 'Secretary'), ('KeepingMinutes', 'doneBy', 'Secretary'), ('MakingTheSummary', 'doneBy', 'Secretary'),
    ('ReturningToTheMeeting', 'doneBy', 'Participant'), ('Leaving', 'doneBy', 'Participant'),
    ('Joining', 'doneFrom', 'MeetingsWing'), ('BeingSeated', 'doneFrom', 'MeetingRoom'), ('Speaking', 'doneFrom', 'MeetingRoom'), ('EditingSlides', 'doneFrom', 'MeetingRoom'),
    # what an Activity is about
    ('Muting', 'concerns', 'Microphone'), ('Unmuting', 'concerns', 'Microphone'), ('RaisingTheHand', 'concerns', 'Hand'), ('LoweringTheHand', 'concerns', 'Hand'),
    ('SharingTheScreen', 'concerns', 'Screen'), ('StoppingTheSharing', 'concerns', 'Screen'), ('EditingSlides', 'concerns', 'Slides'),
    ('AskingForASummary', 'concerns', 'Summary'), ('MakingTheSummary', 'concerns', 'Summary'), ('ReadingTheSummary', 'concerns', 'Summary'), ('HidingTheSummary', 'concerns', 'Summary'),
    ('KeepingMinutes', 'concerns', 'Minutes'), ('Inviting', 'concerns', 'Invitation'), ('ClosingTheMeeting', 'concerns', 'Meeting'), ('Convening', 'concerns', 'Meeting'),
    ('BeingSeated', 'concerns', 'Seat'), ('Speaking', 'concerns', 'Floor'),
    # the order of things
    ('Convening', 'followedBy', 'Inviting'), ('Inviting', 'followedBy', 'WaitingForTheStart'), ('WaitingForTheStart', 'followedBy', 'Joining'), ('Joining', 'followedBy', 'BeingSeated'),
    ('BeingSeated', 'followedBy', 'Speaking'), ('RaisingTheHand', 'followedBy', 'Speaking'), ('Speaking', 'followedBy', 'LoweringTheHand'),
    ('AskingForASummary', 'followedBy', 'MakingTheSummary'), ('MakingTheSummary', 'followedBy', 'ReadingTheSummary'),
    ('ClosingTheMeeting', 'followedBy', 'ConfirmingTheClosing'), ('ConfirmingTheClosing', 'followedBy', 'Leaving'),
    # the rules
    ('SharingTheScreen', 'allowedBy', 'Convener'), ('EditingSlides', 'allowedBy', 'Convener'),
    ('Convener', 'mayDo', 'ClosingTheMeeting'), ('Participant', 'mayNotDo', 'ClosingTheMeeting'),
    ('Participant', 'mayDo', 'AskingForASummary'), ('Participant', 'mayDo', 'RaisingTheHand'),
    ('Guest', 'shouldDo', 'WaitingForTheStart'), ('Secretary', 'shouldDo', 'KeepingMinutes'), ('Secretary', 'shouldNotDo', 'ClosingTheMeeting'),
]
STATEMENTS += [(a['_Id'], 'realises', a['_Realises']) for a in MA.ACTIONS if '_Realises' in a] + [(a['_Id'], 'performedBy', a.get('_PerformedBy', a['Performer'])) for a in MA.ACTIONS] \
    + [(a['_Id'], 'askedBy', a['AskedBy']) for a in MA.ACTIONS]

# ---- other words for a Place or a Thing (the names people use for it; the MMM Meeting App's room is also "the MMM room")
SYNONYMS = {
    'MeetingRoom': ['the MMM room', 'the MMM meeting room', 'the meeting room'],
}

# ---- what people say for an Activity (the phrases of the Secretary today, and the ways they are said: "mike", "mic")
SAYINGS = {
    'RaisingTheHand': ['raise my hand', 'put up my hand'],
    'LoweringTheHand': ['lower my hand', 'put my hand down', 'lower it'],
    'Muting': ['mute me', 'mute my microphone', 'mute my mike', 'mute my mic', 'turn off my microphone', 'turn off my mike', 'turn off my mic', 'switch off my microphone', 'microphone off', 'mike off', 'mic off'],
    'Unmuting': ['unmute me', 'unmute my microphone', 'unmute my mike', 'unmute my mic', 'turn on my microphone', 'turn on my mike', 'turn on my mic', 'microphone on', 'mike on', 'mic on'],
    'SharingTheScreen': ['share my screen', 'share the screen', 'share my window'],
    'StoppingTheSharing': ['stop sharing', 'stop sharing my screen', 'stop the sharing'],
    'AskingForASummary': ['summarise the meeting', 'summarize the meeting', 'make a summary', 'a summary'],
    'HidingTheSummary': ['hide the summary', 'take the summary away'],
    'StoppingTheReading': ['stop reading', 'stop reading it'],
    'AnsweringAloud': ['answer out loud', 'answer by voice', 'speak your answers'],
    'AnsweringInWriting': ['answer in writing', 'write your answers'],
    'ClosingTheMeeting': ['close the meeting'],
    'ConfirmingTheClosing': ['yes', 'go ahead', 'do it'],
    'ReturningToTheMeeting': ['thank you', 'thanks', 'that is all', 'back to the meeting', 'goodbye'],
}


def write():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    out = ['@prefix mtg: <%s> .' % BASE, '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '',
           '<%s> a owl:Ontology ; rdfs:label "Holding an MMM meeting"@en ; owl:versionInfo "0.1" ;' % BASE[:-1],
           '    rdfs:comment "A draft: not published, not part of a standard. The context ontology of a meeting, given to the A-User that is its Secretary."@en .', '']
    out += ['mtg:%s a owl:Class ; rdfs:label "%s"@en .' % (k, k) for k in KINDS]
    for i, p, w in TERMS:
        say = ''.join(' ; skos:altLabel %s' % q(s) for s in SAYINGS.get(i, []) + SYNONYMS.get(i, []))
        out.append('mtg:%s a owl:Class, owl:NamedIndividual ; rdfs:subClassOf mtg:%s ; rdfs:label %s%s .' % (i, p, q(w), say))
    out += ['', 'mtg:partOf a owl:ObjectProperty ; rdfs:label "part of"@en .']
    out += ['mtg:%s a owl:ObjectProperty ; rdfs:domain mtg:%s ; rdfs:range mtg:%s ; rdfs:label %s .' % (r, d, g, q(t.format(s='X', o='Y'))) for r, d, g, t in RELATIONS]
    out += [''] + ['mtg:%s mtg:%s mtg:%s .' % s for s in STATEMENTS]
    out += AK.turtle('mtg', BASE, MA.ACTIONS, MA.FACTS, MA.PLAN_KIND, q)
    text = '\n'.join(out) + '\n'

    parents = {i: p for i, p, _ in TERMS}
    assert len(parents) == len(TERMS), 'a term is listed twice'
    def kind(i):
        while i not in KINDS: i = parents[i]
        return i
    known = {r: (d, g) for r, d, g, _ in RELATIONS}
    for s, r, o in STATEMENTS:
        assert s in parents and o in parents, (s, r, o)
        if r == 'partOf': assert kind(s) == kind(o) == 'Place', (s, r, o)
        else: assert (kind(s), kind(o)) == known[r], (s, r, o)
    for i in SAYINGS: assert kind(i) == 'Activity', i
    assert not {a['Name'] for a in MA.ACTIONS} & {a['Name'] for a in MMA.ACTIONS}, 'an Action of every domain is in the MMM ontology, not here'
    AK.check(MA.ACTIONS, MA.FACTS, [i for i in parents if kind(i) == 'Activity'])
    assert all(a.get('_PerformedBy', a['Performer']) in parents and a['AskedBy'] in parents for a in MA.ACTIONS)
    for i in SYNONYMS: assert kind(i) in ('Place', 'Thing'), i

    graph = rdflib.Graph().parse(data=text, format='turtle')
    put = lambda name, what: open(os.path.join(HERE, name), 'w', encoding='utf-8', newline='\n').write(what)
    put('meeting.ttl', text)
    put('meeting.owl', graph.serialize(format='pretty-xml'))
    put('meeting.vocabulary.json', json.dumps({
        'Ontology': BASE,
        'Terms': [{'Id': i, 'Kind': kind(i), 'Words': w, 'Sayings': SAYINGS.get(i, []) + SYNONYMS.get(i, [])} for i, _, w in TERMS],
        'Relations': [{'Id': r, 'Subject': d, 'Object': g, 'Said': t} for r, d, g, t in RELATIONS],
        'Statements': [list(s) for s in STATEMENTS],
        **AK.vocabulary(MA.ACTIONS, MA.FACTS, MA.PLAN_KIND)}, indent=1) + '\n')
    print(len(TERMS), 'terms,', len(MA.ACTIONS), 'Actions,', len(RELATIONS), 'relations,', len(STATEMENTS), 'statements,', sum(len(v) for v in SAYINGS.values()), 'sayings,', len(graph), 'triples')


write()
