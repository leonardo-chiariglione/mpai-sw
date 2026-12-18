r"""What the Secretary and the convener do in an MMM meeting, as Actions of the meeting ontology (2026-12-17). Draft: not published, not part of a standard.
Read from the meeting software as it is today: the requests a participant gives the Secretary, the answers she gives, and what the convener asks of the meeting service.
The words people say for each (raise my hand, mute me, ...) are the sayings of the Activity an Action carries out, so they are kept once, there.
"""
PLAN_KIND = 'turn-taking: the floor goes to one participant at a time; the Secretary sees to what a participant asks of the meeting, the convener to who is in it'

# fact relation: (number of words, how it is said)
FACTS = {
    'participant': (1, '{0} has a seat in the meeting'),
    'convener': (1, '{0} is the convener'),
    'meetingOpen': (0, 'the meeting is open'),
    'handUp': (1, '{0} has a hand up, asking for the floor'),
    'spokeLong': (1, '{0} has spoken for at least five seconds since raising a hand'),
    'micOn': (1, 'the microphone of {0} is on'),
    'sharing': (1, '{0} shows a screen'),
    'mayShare': (1, 'the convener has let {0} share a screen'),
    'summaryRunning': (1, 'a summary of what is said runs for {0}'),
    'summaryShown': (1, 'the summary is on the display of {0}'),
    'reading': (1, 'the summary is being read to {0}'),
    'answersSpoken': (1, 'the Secretary answers {0} by voice as well as in writing'),
    'closingAsked': (1, 'the Secretary asked {0} to be sure the meeting is to be closed'),
    'invited': (1, '{0} is invited by the convener'),
    'admitted': (1, '{0} is admitted to the meeting'),
    'convened': (0, 'the meeting has been convened'),
    'serves': (2, '{0} serves {1}'),
    'noticeSent': (1, '{0} has sent the notice of a meeting'),
}

S, C, P = 'Secretary', 'Convener', 'Participant'
AU = 'AUser'


def act(i, words, realises, performer, asked_by, action, needs, adds, removes, fails, right, basis, params=('?u',)):
    return {'_Id': i, '_Words': words, '_Realises': realises,
            'Name': i, 'Action': action, 'Performer': performer, 'AskedBy': asked_by, 'Parameters': list(params),
            'Needs': needs, 'Adds': adds, 'Removes': removes, 'Fails': fails, 'Basis': basis, 'Right': right}


NOT = lambda *f: ['not'] + [list(f)]
PART = ['participant', '?u']

ACTIONS = [
    # ---- the requests a participant gives the Secretary (spoken or written)
    act('RaiseHand', 'raise the hand of a participant', 'RaisingTheHand', S, P, 'MM-Send', [PART, NOT('handUp', '?u')], [['handUp', '?u']], [],
        ['not a participant of the meeting'], 'Hand "?u"', 'A request of the list: the Secretary tells the meeting service; everybody is told who has a hand up and it is noted in the minutes.'),
    act('LowerHand', 'lower the hand of a participant', 'LoweringTheHand', S, P, 'MM-Send', [PART, ['handUp', '?u']], [], [['handUp', '?u']],
        ['not a participant of the meeting'], 'Hand "?u"', 'A request of the list. The convener may lower the hand of another participant (LowerHandOfAnother).'),
    act('LowerHandAfterSpeaking', 'lower a hand by itself after its owner has spoken', 'LoweringTheHand', S, S, 'MM-Send', [['handUp', '?u'], ['spokeLong', '?u']], [], [['handUp', '?u'], ['spokeLong', '?u']],
        [], 'Hand "?u"', 'The hand comes down by itself once its owner has spoken for five seconds; the Secretary tells the meeting service how long the voice lasted, with no speech recognition.'),
    act('MuteMicrophone', 'switch off the microphone of a participant', 'Muting', S, P, 'MM-Send', [PART, ['micOn', '?u']], [], [['micOn', '?u']],
        [], 'Microphone "?u"', 'A request of the list: the page of the participant switches its microphone.'),
    act('UnmuteMicrophone', 'switch on the microphone of a participant', 'Unmuting', S, P, 'MM-Send', [PART, NOT('micOn', '?u')], [['micOn', '?u']], [],
        [], 'Microphone "?u"', 'A request of the list: the page of the participant switches its microphone.'),
    act('ShareScreen', 'let a participant show a screen', 'SharingTheScreen', S, P, 'MM-Send', [PART, ['mayShare', '?u'], NOT('sharing', '?u')], [['sharing', '?u']], [],
        ['the convener has not let the participant share: the meeting service refuses', 'the Secretary does not check the grant itself'], 'Screen "?u"',
        'A request of the list: the page starts the screen helper. Sharing is the convener\'s to give, one participant at a time.'),
    act('StopSharing', 'stop the screen of a participant', 'StoppingTheSharing', S, P, 'MM-Send', [PART, ['sharing', '?u']], [], [['sharing', '?u']],
        [], 'Screen "?u"', 'A request of the list.'),
    act('MakeSummary', 'make the summary of what is said, for a participant', 'MakingTheSummary', S, P, 'MM-Send', [PART, NOT('summaryRunning', '?u')],
        [['summaryRunning', '?u'], ['summaryShown', '?u']], [],
        ['there is no summary in this meeting', 'Japanese and Chinese are written, not spoken: no voice speaks them'], 'Summary "?u"',
        'A request of the list, or in a language and a form (written or spoken). It covers what is said in the next minute, because the speech recognition runs only while a summary is open; Written is the form by default.',
        params=('?u', '?language', '?form')),
    act('StopSummary', 'stop the summary', 'MakingTheSummary', S, P, 'MM-Send', [PART, ['summaryRunning', '?u']], [], [['summaryRunning', '?u']],
        ['no summary is running'], 'Summary "?u"', 'A request of the list: the summary is made at once, of what was said since, and stays on the display.'),
    act('HideSummary', 'take the summary off the display of a participant', 'HidingTheSummary', S, P, 'MM-Send', [PART, ['summaryShown', '?u']], [], [['summaryShown', '?u']],
        [], 'Display "?u"', 'A request of the list.'),
    act('StopReading', 'stop reading the summary to a participant', 'StoppingTheReading', S, P, 'MM-Send', [PART, ['reading', '?u']], [], [['reading', '?u']],
        [], 'Display "?u"', 'A request of the list.'),
    act('AnswerAloud', 'answer a participant by voice as well as in writing', 'AnsweringAloud', S, P, 'MM-Send', [PART, NOT('answersSpoken', '?u')], [['answersSpoken', '?u']], [],
        [], 'Answers "?u"', 'A request of the list: it holds for that participant until it asks otherwise.'),
    act('AnswerInWriting', 'answer a participant in writing only', 'AnsweringInWriting', S, P, 'MM-Send', [PART, ['answersSpoken', '?u']], [], [['answersSpoken', '?u']],
        [], 'Answers "?u"', 'A request of the list; the default.'),
    act('AskToCloseTheMeeting', 'ask the convener to be sure the meeting is closed', 'ClosingTheMeeting', S, C, 'MM-Send',
        [['convener', '?u'], ['meetingOpen']], [['closingAsked', '?u']], [],
        ['only the convener can close the meeting'], 'Meeting "?u"', 'A request of the list. The Secretary asks "Do you want to close the meeting for everybody? Say yes or no."'),
    act('CloseTheMeeting', 'close the meeting for everybody, once the convener has said yes', 'ConfirmingTheClosing', S, C, 'MM-Send',
        [['convener', '?u'], ['closingAsked', '?u']], [], [['meetingOpen'], ['closingAsked', '?u']],
        ['a yes with no question before it is not understood: the participant says the request again'], 'Meeting "?u"', 'The convener\'s plain yes. A no leaves the meeting open (KeepTheMeetingOpen).'),
    act('KeepTheMeetingOpen', 'leave the meeting open, the convener having said no', 'ConfirmingTheClosing', S, C, 'MM-Send',
        [['convener', '?u'], ['closingAsked', '?u']], [], [['closingAsked', '?u']], [], 'Meeting "?u"', 'The convener\'s plain no.'),
    act('ReturnToTheMeeting', 'take a participant back to the meeting from the dialogue with the Secretary', 'ReturningToTheMeeting', S, P, 'MM-Send', [PART], [], [],
        [], '', 'A request of the list: "thank you", "that is all", "back to the meeting", "goodbye".'),
    # ---- what the convener asks of the meeting service
    act('ConveneTheMeeting', 'convene the meeting', 'Convening', C, C, 'MM-Send', [NOT('convened')], [['convened'], ['meetingOpen'], ['convener', '?u']], [],
        ['already convened by another User'], 'Meeting "?u"', 'The first User that convenes it is the convener.'),
    act('InviteGuest', 'invite a guest', 'Inviting', C, C, 'MM-Send', [['convener', '?u'], ['meetingOpen']], [['invited', '?g']], [],
        ['only the convener decides who is in the meeting'], 'Invitation "?g"', 'An invitation is a Message from the meeting service; the guest is admitted at the convener\'s word.', params=('?u', '?g')),
    act('RevokeGuest', 'take back the invitation of a guest', 'Inviting', C, C, 'MM-Send', [['convener', '?u'], ['invited', '?g']], [], [['invited', '?g'], ['admitted', '?g']],
        ['only the convener decides who is in the meeting'], 'Invitation "?g"', 'The convener revokes; the guest is sent out.', params=('?u', '?g')),
    act('GrantSharing', 'let a participant share a screen', 'SharingTheScreen', C, C, 'MM-Send', [['convener', '?u'], PART[:1] + ['?p']], [['mayShare', '?p']], [],
        ['only the convener lets a participant share a screen'], 'Screen "?p"', 'Sharing is the convener\'s to give, one participant at a time, and to take back.', params=('?u', '?p')),
    act('RevokeSharing', 'take back the right to share a screen', 'StoppingTheSharing', C, C, 'MM-Send', [['convener', '?u'], ['mayShare', '?p']], [], [['mayShare', '?p'], ['sharing', '?p']],
        ['only the convener lets a participant share a screen'], 'Screen "?p"', 'The convener takes it back.', params=('?u', '?p')),
    act('LowerHandOfAnother', 'lower the hand of another participant', 'LoweringTheHand', C, C, 'MM-Send', [['convener', '?u'], ['handUp', '?p']], [], [['handUp', '?p']],
        [], 'Hand "?p"', 'Only the convener lowers the hand of another.', params=('?u', '?p')),
    act('EndTheMeeting', 'end the meeting', 'ClosingTheMeeting', C, C, 'MM-Send', [['convener', '?u'], ['meetingOpen']], [], [['meetingOpen']],
        ['only the convener ends the meeting'], 'Meeting "?u"', 'The convener asks the meeting service directly, with no question from the Secretary.'),
]


# ---- an A-User sends the notice of a meeting (2026-12-17, "Anna, send an MMM meeting notice to ..., start time at 22 UTC for one hour, you will serve as secretary").
# The A-User of the Chair calls the CreateMeeting Process; Planning may put the Action in a plan (_Planned), and the A-User may be asked for it (_Ask: what it needs to be told).
ACTIONS.append({
    '_Id': 'SendAMeetingNotice', '_Words': 'send an MMM meeting notice, with the time it starts and how long it lasts', '_Realises': 'Inviting', '_PerformedBy': AU, '_Planned': True,
    '_Say': 'I will create the meeting and send the notice to {guests}. It starts at {start}. It lasts {hours} hour(s). {secretary} will serve as Secretary. The title is {title}. The message to the guests is {message}. Shall I?',
    '_Ask': {'guests': 'the email addresses the notice goes to, separated by commas',
             'start': 'when the meeting starts, as a UTC time such as 2026-12-17T22:00:00Z',
             'hours': 'how many hours it lasts, as a number',
             'secretary': 'who serves as Secretary: me, when the one asked is to serve, or the name of one of the Chair\'s A-Users',
             'title': 'the title of the meeting, only when the sentence says what it is called',
             'message': 'what is to be said to the guests in the invitation, only when the sentence gives it'},
    'Name': 'SendAMeetingNotice', 'Action': 'MM-Send', 'Performer': '?a', 'AskedBy': C,
    'Parameters': ['?guests', '?start', '?hours', '?secretary', '?title', '?message'],
    'Needs': [['serves', '?a', '?h']], 'Adds': [['noticeSent', '?a']], 'Removes': [],
    'Fails': ['only an Officer or the MMM Chair may create a meeting', 'no guest is named'],
    'Basis': 'The A-User calls the CreateMeeting Process of the M-Instance in the name of its H-User: the meeting is created with the time it starts and how long it lasts, the guests are invited and the notice is emailed to them in the H-User\'s name.',
    'Right': 'MM-Send "CreateMeeting"',
    'WDL': ['perform (MMM-PAT-V2.2) MM-Send Nil "create;guests=?guests;start=?start;hours=?hours;secretary=?secretary;title=?title;message=?message" To "CreateMeeting"'],
})

# ---- going to a place or to a Thing is the one Action of every domain (_shared/common_actions.py)
import importlib.util as _u, os as _o
_spec = _u.spec_from_file_location('common_actions', _o.path.join(_o.path.dirname(__file__), '..', '..', '_shared', 'common_actions.py'))
CA = _u.module_from_spec(_spec); _spec.loader.exec_module(CA)
FACTS.update(CA.FACTS)
ACTIONS.extend(CA.ACTIONS)
