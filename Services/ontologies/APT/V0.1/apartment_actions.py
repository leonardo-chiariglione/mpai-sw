r"""The Actions of a visit to an apartment, as Planning of the A-User reads them (moved here from the planner's own file, 2026-12-17: the ontology is the one source,
and the generator writes the planner's file from it). Draft: not published, not part of a standard.
"""
PLAN_KIND = 'search: the A-User looks for the shortest list of Actions that takes the State to its Goal (the door, the bell, the visitor)'

# fact relation: (number of words, how it is said)
FACTS = {
    'at': (2, '{0} is at {1}'), 'connects': (3, '{0} connects {1} with {2}'), 'open': (1, '{0} is open'), 'mayBeAt': (2, '{0} may be at {1}'),
    'mayChange': (2, '{0} may change {1}'), 'reaches': (2, '{0} can reach {1}'), 'bellAt': (2, 'the bell of {0} is at {1}'), 'mayAdd': (2, '{0} may add at {1}'),
    'happened': (2, '{0} happened, done by {1}'), 'hears': (2, '{0} can hear {1}'), 'asked': (2, '{0} asked {1} who it is'), 'said': (2, '{0} said who it is to {1}'),
    'greeted': (2, '{0} greeted {1}'), 'knows': (3, '{0} knows that {1} is {2}'), 'hasAnswerOf': (2, '{0} has an answer of {1}'), 'serves': (2, '{0} serves {1}'),
}

ACTIONS = [
 {
  "_Id": "WalkTo",
  "_Words": "walk to a place",
  "_Realises": "GoingToTheDoor",
  "Name": "walk",
  "Action": "MM-Animate",
  "Performer": "?a",
  "Parameters": [
   "?from",
   "?to"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?from"
   ],
   [
    "connects",
    "?d",
    "?from",
    "?to"
   ],
   [
    "open",
    "?d"
   ],
   [
    "mayBeAt",
    "?a",
    "?to"
   ]
  ],
  "Adds": [
   [
    "at",
    "?a",
    "?to"
   ]
  ],
  "Removes": [
   [
    "at",
    "?a",
    "?from"
   ]
  ],
  "Fails": [
   "InsRights: no Right to be at the destination",
   "a closed door is on the way"
  ],
  "Basis": "MMM V3.0 definition; Rights and doors as the reference software enforces them",
  "Right": "MM-Animate \"?to\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) MM-Animate At \"?to\""
  ]
 },
 {
  "_Id": "OpenADoor",
  "_Words": "open a door",
  "_Realises": "OpeningTheDoor",
  "Name": "open",
  "Action": "Property Change",
  "Performer": "?a",
  "Parameters": [
   "?d",
   "?l"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?l"
   ],
   [
    "reaches",
    "?l",
    "?d"
   ],
   [
    "mayChange",
    "?a",
    "?d"
   ],
   [
    "not",
    [
     "open",
     "?d"
    ]
   ]
  ],
  "Adds": [
   [
    "open",
    "?d"
   ]
  ],
  "Removes": [],
  "Fails": [
   "LocOOR: farther than 2.5 m from the door",
   "InsRights"
  ],
  "Basis": "Item Property OpenState; reference software",
  "Right": "Property Change \"?d\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) Property Change Nil \"?d\" With \"OpenState=Open\""
  ]
 },
 {
  "_Id": "CloseADoor",
  "_Words": "close a door",
  "_Realises": "ClosingTheDoor",
  "Name": "close",
  "Action": "Property Change",
  "Performer": "?a",
  "Parameters": [
   "?d",
   "?l"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?l"
   ],
   [
    "reaches",
    "?l",
    "?d"
   ],
   [
    "mayChange",
    "?a",
    "?d"
   ],
   [
    "open",
    "?d"
   ]
  ],
  "Adds": [],
  "Removes": [
   [
    "open",
    "?d"
   ]
  ],
  "Fails": [
   "LocOOR",
   "InsRights"
  ],
  "Basis": "as open",
  "Right": "Property Change \"?d\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) Property Change Nil \"?d\" With \"OpenState=Closed\""
  ]
 },
 {
  "_Id": "RingTheBell",
  "_Words": "ring the bell of a home",
  "_Realises": "Ringing",
  "Name": "ring",
  "Action": "MM-Add",
  "Performer": "?a",
  "Parameters": [
   "?l",
   "?home"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?l"
   ],
   [
    "bellAt",
    "?l",
    "?home"
   ],
   [
    "mayAdd",
    "?a",
    "?home"
   ]
  ],
  "Adds": [
   [
    "happened",
    "bell",
    "?a"
   ]
  ],
  "Removes": [],
  "Fails": [
   "InsRights"
  ],
  "Basis": "reference software: MM-Add of an Audio Object; perceptible, as no Perceptibility State is set",
  "Right": "MM-Add \"?home\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) MM-Add Nil \"Bell\" At \"?home\""
  ]
 },
 {
  "_Id": "AskWhoItIs",
  "_Words": "ask who is at the door",
  "Name": "ask-identity",
  "Action": "MM-Add",
  "Performer": "?a",
  "Parameters": [
   "?l",
   "?o"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?l"
   ],
   [
    "mayAdd",
    "?a",
    "?l"
   ],
   [
    "hears",
    "?o",
    "?a"
   ]
  ],
  "Adds": [
   [
    "asked",
    "?o",
    "?a"
   ]
  ],
  "Removes": [],
  "Fails": [
   "InsRights",
   "nobody hears"
  ],
  "Basis": "speech as the reference software does it: MM-Add of an Audio Object; perceptible, as no Perceptibility State is set",
  "Right": "MM-Send \"?l\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) MM-Send Nil \"Who are you?\" To \"?l\""
  ]
 },
 {
  "_Id": "GreetAVisitor",
  "_Words": "greet a visitor",
  "_Realises": "Greeting",
  "Name": "greet",
  "Action": "MM-Add",
  "Performer": "?a",
  "Parameters": [
   "?l",
   "?o"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?l"
   ],
   [
    "mayAdd",
    "?a",
    "?l"
   ],
   [
    "hears",
    "?o",
    "?a"
   ]
  ],
  "Adds": [
   [
    "greeted",
    "?a",
    "?o"
   ]
  ],
  "Removes": [],
  "Fails": [
   "InsRights",
   "nobody hears"
  ],
  "Basis": "a greeting said to somebody who hears it (speech as for ask-identity); the words are those the order gave (?words)",
  "Right": "MM-Send \"?l\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) MM-Send Nil \"?words\" To \"?l\""
  ]
 },
 {
  "_Id": "SayWhoIAm",
  "_Words": "say who one is",
  "Name": "say-identity",
  "Action": "MM-Add",
  "Performer": "?a",
  "Parameters": [
   "?l",
   "?o"
  ],
  "Needs": [
   [
    "at",
    "?a",
    "?l"
   ],
   [
    "mayAdd",
    "?a",
    "?l"
   ],
   [
    "hears",
    "?o",
    "?a"
   ]
  ],
  "Adds": [
   [
    "said",
    "?a",
    "?o"
   ],
   [
    "knows",
    "?o",
    "identity",
    "?a"
   ]
  ],
  "Removes": [],
  "Fails": [
   "InsRights",
   "nobody hears"
  ],
  "Basis": "as ask-identity",
  "Right": "MM-Send \"?l\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) MM-Send Nil \"I am ?name.\" To \"?l\""
  ]
 },
 {
  "_Id": "InterpretTheAnswer",
  "_Words": "understand what was answered",
  "Name": "interpret",
  "Action": "Interpret",
  "Performer": "?a",
  "Parameters": [
   "?o"
  ],
  "Needs": [
   [
    "hasAnswerOf",
    "?a",
    "?o"
   ]
  ],
  "Adds": [
   [
    "knows",
    "?a",
    "identity",
    "?o"
   ]
  ],
  "Removes": [],
  "Fails": [
   "the element asked for is not found"
  ],
  "Basis": "InterpretPA V3.0; the reference software does not carry it out",
  "WDL": []
 },
 {
  "_Id": "TellTheResident",
  "_Words": "tell the resident who is at the door",
  "Name": "tell",
  "Action": "MM-Send",
  "Performer": "?a",
  "Parameters": [
   "?h",
   "?o"
  ],
  "Needs": [
   [
    "knows",
    "?a",
    "identity",
    "?o"
   ],
   [
    "serves",
    "?a",
    "?h"
   ]
  ],
  "Adds": [
   [
    "knows",
    "?h",
    "identity",
    "?o"
   ]
  ],
  "Removes": [],
  "Fails": [
   "the receiving Process does not exist"
  ],
  "Basis": "MMM V3.0 definition",
  "Right": "MM-Send \"?h\"",
  "WDL": [
   "perform (MMM-PAT-V2.2) MM-Send Nil \"The visitor says: {Answer}\" To \"?h\""
  ]
 }
]

# ---- going to a place or to a Thing is the one Action of every domain (_shared/common_actions.py)
import importlib.util as _u, os as _o
_spec = _u.spec_from_file_location('common_actions', _o.path.join(_o.path.dirname(__file__), '..', '..', '_shared', 'common_actions.py'))
CA = _u.module_from_spec(_spec); _spec.loader.exec_module(CA)
FACTS.update(CA.FACTS)
ACTIONS.extend(CA.ACTIONS)
