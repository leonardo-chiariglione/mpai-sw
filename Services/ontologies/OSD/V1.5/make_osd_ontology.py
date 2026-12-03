r"""The ontology of MPAI-OSD V1.5 (2026-11-29; request: "maybe it should be better to find ontologies for OSD and PAF, then do CAV" - "Yes, start with OSD").

One list of elements gives the OWL file - osd.owl in RDF/XML, osd.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.
Built as the ontologies of MPAI-AIF V3.0, AIH-HSP V1.1, CUI-CPP V2.1 and MPAI-PTF V1.0.

MPAI-OSD is the base of the other ontologies (M3333): space, time, Objects and Scenes. Its 120 Data Types are mostly one pattern repeated over the media:
Basic Object, Object, Basic Scene Descriptors, Scene Descriptors, Basic Scene Geometry, Scene Geometry, Event Descriptors - of Audio, Speech, Visual, 3D Model, LiDAR,
RADAR, Ultrasound, Offline Map, Multimodal (Text and Location have Objects only). The ontology says it as two axes: each such Data Type is a kind (a Scene Descriptors)
and of a medium (Visual). The space-time core (Space-Time, Spatial Attitude, Position, Orientation, Point of View, Time, Trajectory, Path, Location ...) is related as
its pages say. Values are taken from the enumerations of the schemas that name concepts (coordinate types, occlusion, proximity, motion, ...), not from those that are
codes of an implementation (pointer events, RRULE fields, numeric precision).

The definitions are those of the pages of MPAI-OSD V1.5, read on 2026-11-29 into sources\osd-pages.json; terms of the Definitions page are taken from it. Where a
W3C or OGC ontology has a close concept - OWL-Time, SOSA (sensors and observations), GeoSPARQL - it is referenced by its identifier; nothing is copied. Avatar,
Portable Avatar, Face and Body Descriptors are in the Definitions of MPAI-OSD but are specified by MPAI-PAF: they are not defined here. The Qualifier is specified
by MPAI-TFA, which has no ontology yet: it is named here and points to MPAI-TFA.

    python ontologies/OSD/V1.5/make_osd_ontology.py      -> beside it: osd.owl, osd.ttl and osd-ontology.html (the chapter's content)
"""
import html, json, os, re, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'tools'))
import measurement as msr   # the measurement annotation, shared by the MPAI ontologies (N-57)

HERE = os.path.dirname(os.path.abspath(__file__))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/OSD/V1.5/osd#'
WEB = 'https://mpai.community/standards/mpai-osd/v1-5/'
DEF, DT = WEB + 'definitions/', WEB + 'data-types/'
SCH = 'https://services.mpai.community/schemas/OSD/V1.5/data/'
TFA = 'https://mpai.community/standards/mpai-tfa/'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'tfa': HOST + '/TFA/V1.5/tfa#', 'time': 'http://www.w3.org/2006/time#', 'sosa': 'http://www.w3.org/ns/sosa/', 'geo': 'http://www.opengis.net/ont/geosparql#'}
CHOICE = 'MPAI choice'

PAGES = {p['slug']: p for p in json.load(open(os.path.join(HERE, 'sources', 'osd-pages.json'), encoding='utf-8'))['pages']}
SCHEMAS = {f[:-5]: json.load(open(os.path.join(HERE, '..', '..', '..', 'schemas', 'OSD', 'V1.5', 'data', f), encoding='utf-8'))
           for f in os.listdir(os.path.join(HERE, '..', '..', '..', 'schemas', 'OSD', 'V1.5', 'data')) if f.endswith('.json')}

def clean(t): return re.sub(r'\s+', ' ', (t.split('1 Definition')[-1] if '1 Definition' in t else t)).strip().replace('‑', '-')
def pdef(slug): return clean(PAGES[slug]['definition'])
def page(slug): return DT + slug + '/'
def header(name):
    h = (SCHEMAS.get(name, {}).get('properties', {}).get('Header', {}) or {}).get('const')
    return h.rsplit('-V', 1)[0] if h else None
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ':' in x and x.split(':')[0] in EXT else BASE + x

# ---- classes: (id, name, parents, definition, source, holder, notation, matches)
CLASSES = []
def cls(cid, name, parents, d, s, holder=None, notation=None, matches=()):
    CLASSES.append((cid, name, list(parents), d, s, holder, notation, list(matches)))

# the general terms of the Definitions page
cls('Data', 'Data', [], 'Information in digital form.', DEF)
cls('DataFormat', 'Data Format', [], 'A specific digital representation of Data.', DEF)
cls('MediaData', 'Media Data', ['Data'], 'Data representing Text, Speech, Audio, Visual, 3D Model, LiDAR, RADAR, Ultrasound information.', DEF)
cls('DataObject', 'Data Object', [], 'A Data Type including Data of a given Data Type and the Qualifier of that Data Type.', DEF)
cls('Qualifier', 'Qualifier', [], 'Data providing information on the Sub-Types, Formats and Attributes of the Data of an Object; specified by MPAI-TFA.', CHOICE + ': named by the Objects of MPAI-OSD, specified by MPAI-TFA (the ontology of MPAI-TFA V1.5, 2026-11-30)', TFA, None, [('exactMatch', 'tfa:Qualifier')])
cls('DigitalRepresentation', 'Digital Representation', ['Data'], 'Data corresponding to and representing a physical entity.', DEF)
cls('Descriptor', 'Descriptor', [], 'The Digital Representation of a feature of an Object.', DEF)
cls('Identifier', 'Identifier', [], 'The label uniquely associated with a human or an Object.', DEF)
cls('Instance', 'Instance', [], 'An element of a set of entities - Scenes, Digital Humans etc. - belonging to some levels in a hierarchical classification (taxonomy).', DEF)
cls('Human', 'Human', [], 'A human being in a real space.', DEF)
cls('DigitalHuman', 'Digital Human', [], 'A Digitised or a Virtual Human.', DEF)
cls('DigitisedHuman', 'Digitised Human', ['DigitalHuman'], 'An Object that has the appearance of a specific human when rendered.', DEF)
cls('VirtualHuman', 'Virtual Human', ['DigitalHuman'], 'An Object created by a computer that has a human appearance when rendered but is not a Digitised Human.', DEF)
cls('DigitalObject', 'Digital Object', [], 'A Digitised or a Virtual Object.', DEF)
cls('DigitisedObject', 'Digitised Object', ['DigitalObject'], 'Data representing a real object.', DEF)
cls('VirtualSpace', 'Virtual Space', [], 'A space generated and maintained by a computing platform that can be rendered.', DEF)
cls('Environment', 'Environment', ['VirtualSpace'], 'A Virtual Space that may be null or may include a Multimodal Scene.', DEF)
cls('Rendering', 'Rendering', [], 'The process of instantiating Data or a Virtual Space as a human-perceptible entity.', DEF)
cls('Scene', 'Scene', [], 'A composition of Objects located according to a Scene Geometry.', DEF)
cls('CentrePoint', 'Centre Point', [], 'The point of an Object selected to have coordinates (0,0,0).', DEF)
cls('CoordinateSystem', 'Coordinate System', [], 'A system where the position of a point is specified by three numbers.', DEF, SCH + 'CoordinateTypes.json', None)

# the media: the second axis of the Data Types
MEDIA = [  # (id, name, definition, source, matches)
    ('Audio', 'Audio', 'A Data Type an instance of which represents analogue signals - or is rendered to be perceived - in the human-audible range (16 Hz - 20 kHz).', DEF, []),
    ('Speech', 'Speech', 'A Data Type an instance of which represents or is rendered to be perceived as human utterances.', DEF, []),
    ('Text', 'Text', 'A series of characters drawn from a finite alphabet of a character set.', DEF, []),
    ('Visual', 'Visual', 'Data perceptible by a visual device or visible to a human when rendered.', page('basic-visual-object'), []),
    ('ThreeDModel', '3D Model', 'Data representing the surface and relevant features of physical objects from the real world, or Synthetic Data intended for visual rendering, or a mixture of the two.', page('basic-3d-model-object'), []),
    ('LiDAR', 'LiDAR', 'Data captured by a LiDAR Device.', page('basic-lidar-object'), [('relatedMatch', 'sosa:Observation')]),
    ('RADAR', 'RADAR', 'Data captured by a RADAR Device.', page('basic-radar-object'), [('relatedMatch', 'sosa:Observation')]),
    ('Ultrasound', 'Ultrasound', 'Data captured by an Ultrasound Device.', page('basic-ultrasound-object'), [('relatedMatch', 'sosa:Observation')]),
    ('OfflineMap', 'Offline Map', 'Data from an Offline Map.', page('basic-offline-map-object'), []),
    ('Multimodal', 'Multimodal', 'Data whose rendering has both Audio and Visual perceptibility attributes.', page('multimodal-object'), []),
    ('LocationMedium', 'Location', 'A region with Space-Time attributes.', page('basic-location-object'), [('relatedMatch', 'geo:Feature')]),
]
cls('Medium', 'Medium', [], 'The kind of Media Data of a Data Type of MPAI-OSD: Audio, Speech, Text, Visual, 3D Model, LiDAR, RADAR, Ultrasound, Offline Map, Multimodal or Location.', CHOICE + ': the second axis of the Data Types of MPAI-OSD, named in each of them; the Definitions name the media in Media Data')
for mid, name, d, s, m in MEDIA:
    cls(mid, name, ['Medium'], d, s, None, None, m)

# the kinds: the first axis
cls('PerceptibleEntity', 'Perceptible Entity', [], 'One of: an Object, a Scene (its Scene Descriptors) or an Event (its Event Descriptors) of 3D Model, Audio, Multimodal, Speech, Text or Visual.', page('perceptible-entity'), SCH + 'PerceptibleEntity.json', header('PerceptibleEntity'))
cls('BasicPerceptibleEntity', 'Basic Perceptible Entity', [], 'One of: a Basic Object, Basic Scene Descriptors or Basic Event Descriptors of 3D Model, Audio, Multimodal, Speech, Text or Visual.', page('basic-perceptible-entity'), SCH + 'BasicPerceptibleEntity.json', header('BasicPerceptibleEntity'))
cls('BasicObject', 'Basic Object', ['BasicPerceptibleEntity', 'DataObject'], pdef('basic-object'), page('basic-object'), SCH + 'BasicObject.json', header('BasicObject'))
cls('Object', 'Object', ['PerceptibleEntity'], pdef('object'), page('object'), SCH + 'Object.json', header('Object'))
cls('BasicSceneDescriptors', 'Basic Scene Descriptors', ['BasicPerceptibleEntity'], pdef('basic-scene-descriptors'), page('basic-scene-descriptors'), SCH + 'BasicSceneDescriptors.json', header('BasicSceneDescriptors'))
cls('SceneDescriptors', 'Scene Descriptors', ['PerceptibleEntity'], pdef('scene-descriptors'), page('scene-descriptors'), SCH + 'SceneDescriptors.json', header('SceneDescriptors'))
cls('BasicSceneGeometry', 'Basic Scene Geometry', [], pdef('basic-scene-geometry'), page('basic-scene-geometry'), SCH + 'BasicSceneGeometry.json', header('BasicSceneGeometry'))
cls('SceneGeometry', 'Scene Geometry', [], pdef('scene-geometry'), page('scene-geometry'), SCH + 'SceneGeometry.json', header('SceneGeometry'))
cls('BasicEventDescriptors', 'Basic Event Descriptors', ['BasicPerceptibleEntity'], pdef('basic-event-descriptors'), page('basic-event-descriptors'), SCH + 'BasicEventDescriptors.json', header('BasicEventDescriptors'))
cls('EventDescriptors', 'Event Descriptors', ['PerceptibleEntity'], pdef('event-descriptors'), page('event-descriptors'), SCH + 'EventDescriptors.json', header('EventDescriptors'))
cls('EnhancedSceneDescriptors', 'Enhanced Scene Descriptors', ['SceneDescriptors'], 'Scene Descriptors enriched with additional information generated by AI Modules.', CHOICE + ': the common class of Enhanced Audio and Enhanced Visual Scene Descriptors', None)

# the Data Types of the pattern: kind x medium, named and defined as their pages and schemas
KINDS = [('Basic{m}Object', 'basic-{s}-object', 'BasicObject', 'Basic {n} Object'), ('{m}Object', '{s}-object', 'Object', '{n} Object'),
         ('Basic{m}SceneDescriptors', 'basic-{s}-scene-descriptors', 'BasicSceneDescriptors', 'Basic {n} Scene Descriptors'),
         ('{m}SceneDescriptors', '{s}-scene-descriptors', 'SceneDescriptors', '{n} Scene Descriptors'),
         ('Basic{m}SceneGeometry', 'basic-{s}-scene-geometry', 'BasicSceneGeometry', 'Basic {n} Scene Geometry'),
         ('{m}SceneGeometry', '{s}-scene-geometry', 'SceneGeometry', '{n} Scene Geometry'),
         ('{m}EventDescriptors', '{s}-event-descriptors', 'EventDescriptors', '{n} Event Descriptors'),
         ('Enhanced{m}SceneDescriptors', 'enhanced-{s}-scene-descriptors', 'EnhancedSceneDescriptors', 'Enhanced {n} Scene Descriptors')]
SCHEMA_MEDIUM = {'Audio': ('Audio', 'audio'), 'Speech': ('Speech', 'speech'), 'Text': ('Text', 'text'), 'Visual': ('Visual', 'visual'), 'ThreeDModel': ('3DModel', '3d-model'),
                 'LiDAR': ('LiDAR', 'lidar'), 'RADAR': ('RADAR', 'radar'), 'Ultrasound': ('Ultrasound', 'ultrasound'), 'OfflineMap': ('OfflineMap', 'offline-map'),
                 'Multimodal': ('Multimodal', 'multimodal'), 'LocationMedium': ('Location', 'location')}
PATTERN = []                                  # (class id, kind, medium)
for mid, (sm, slugm) in SCHEMA_MEDIUM.items():
    mname = dict((x[0], x[1]) for x in MEDIA)[mid]
    for sname, slug, kind, label in KINDS:
        schema, sl = sname.format(m=sm), slug.format(s=slugm)
        if schema not in SCHEMAS and sl not in PAGES: continue
        cid = schema if not schema[0].isdigit() else schema.replace('3DModel', 'ThreeDModel')
        cid = cid.replace('3DModel', 'ThreeDModel')
        d = pdef(sl) if sl in PAGES else f'The {label.format(n=mname)}.'
        cls(cid, label.format(n=mname), [kind, mid], d, page(sl) if sl in PAGES else CHOICE + ': a schema with no page', SCH + schema + '.json' if schema in SCHEMAS else None, header(schema))
        PATTERN.append((cid, kind, mid))
cls('Location', 'Location', ['LocationMedium'], pdef('location'), page('location'), None, None, [('relatedMatch', 'geo:Feature')])

# space and time
SPACE = [
    ('SpaceTime', 'Space-Time', [], 'space-time', 'SpaceTime', []), ('SpatialAttitude', 'Spatial Attitude', [], 'spatial-attitude', 'SpatialAttitude', []),
    ('Position', 'Position', [], 'position', 'Position', []), ('Orientation', 'Orientation', [], 'orientation', 'Orientation', []),
    ('PointOfView', 'Point of View', [], 'point-of-view', 'PointOfView', []), ('Coordinates', 'Coordinates', [], 'coordinates', 'Coordinates', []),
    ('Point', 'Point', [], 'point', 'Point', [('relatedMatch', 'geo:Geometry')]), ('PoseMatrix', 'Pose Matrix', [], 'pose-matrix', 'PoseMatrix', []),
    ('Trajectory', 'Trajectory', [], 'trajectory', 'Trajectory', []), ('Path', 'Path', [], 'path', 'Path', []), ('Plot', 'Plot', [], 'plot', 'Plot', []),
    ('Time', 'Time', [], 'time', 'Time', [('relatedMatch', 'time:TemporalPosition')]), ('SimpleTime', 'Simple Time', [], 'simple-time', 'SimpleTime', [('relatedMatch', 'time:TemporalEntity')]),
    ('TimeExpression', 'Time Expression', [], 'time-expression', 'TimeExpression', [('relatedMatch', 'time:TemporalEntity')]), ('RRULE', 'RRULE', [], 'rrule', 'RRULE', []),
    ('TemporalCue', 'Temporal Cue', [], 'temporal-cue', 'TemporalCue', []), ('SpatialCue', 'Spatial Cue', [], 'spatial-cue', 'SpatialCue', []),
    ('SpatialAnchor', 'Spatial Anchor', [], 'spatial-anchor', 'SpatialAnchor', []), ('RangeConstraints', 'Range Constraints', [], 'range-constraint', 'RangeConstraints', []),
    ('SimpleLocation', 'Simple Location', [], 'simple-location', 'SimpleLocation', [('relatedMatch', 'geo:Feature')]),
    ('ClosedSpace', 'Closed Space', [], 'closed-space', 'ClosedSpace', []), ('GeometricSolid', 'Geometric Solid', [], 'geometric-solid', 'GeometricSolid', [('relatedMatch', 'geo:Geometry')]),
    ('RightParallelepiped', 'Right Parallelepiped', ['GeometricSolid'], 'right-parallelepiped', 'RightParallelepiped', [('relatedMatch', 'geo:Geometry')]),
    ('BoundingBox', 'Bounding Box', [], 'bounding-box', 'BoundingBox', [('relatedMatch', 'geo:Geometry')]),
    ('VisualGeometry', 'Visual Geometry', [], 'visual-geometry', 'VisualGeometry', [('relatedMatch', 'geo:Geometry')]),
    ('DeviceSceneGeometry', 'Device Scene Geometry', [], 'device-scene-geometry', 'DeviceSceneGeometry', []),
]
for cid, name, parents, slug, schema, m in SPACE:
    cls(cid, name, parents, pdef(slug), page(slug), SCH + schema + '.json' if schema in SCHEMAS else None, header(schema), m)

# what is said about Objects and Scenes
OTHER = [('Annotation', 'Annotation', 'annotation'), ('InstanceIdentifier', 'Instance Identifier', 'instance-identifier'), ('Material', 'Material', 'material'),
         ('Depth', 'Depth', 'depth'), ('OcclusionFlag', 'Occlusion Flag', 'occlusion-flag'), ('SalienceScore', 'Salience Score', 'salience-score'),
         ('InteractionPotential', 'Interaction Potential', 'interaction-potential'), ('AffordanceTags', 'Affordance Tags', 'affordance-tags'),
         ('ObjectAffordance', 'Object Affordance', 'object-affordance'), ('AudioMotionFlags', 'Audio Motion Flags', 'audio-motion-flags'),
         ('AudioProximityClass', 'Audio Proximity Class', 'audio-proximity-class'), ('VisualProfile', 'Visual Profile', 'visual-profile'),
         ('ObjectOrID', 'Object or ID', 'object-or-id'), ('Selector', 'Selector', 'selector'), ('BasicPointerObject', 'Basic Pointer Object', 'basic-pointer-object')]
for cid, name, slug in OTHER:
    cls(cid, name, ['BasicObject'] if cid == 'BasicPointerObject' else [], pdef(slug), page(slug), SCH + cid + '.json' if cid in SCHEMAS else None, header(cid))

# the values of the schemas' enumerations that name concepts
VALUES = [  # (class id, class name, schema, field path, definition of the class, [values])
    ('CoordinateType', 'Coordinate Type', 'CoordinateTypes', '', 'The kind of Coordinate System in which Coordinates are given.', ['Cartesian', 'Spherical', 'Cylindrical', 'Geodetic', 'Toroidal']),
    ('OcclusionStatus', 'Occlusion Status', 'OcclusionFlag', 'OcclusionStatus', 'The visibility of a Visual Object from the point of view of the user.', ['Visible', 'PartiallyOccluded', 'FullyOccluded']),
    ('ProximityLevel', 'Proximity Level', 'AudioProximityClass', 'ProximityLevel', 'The perceived distance class of an Audio Object relative to the user.', ['Near', 'Mid', 'Far']),
    ('MotionType', 'Motion Type', 'AudioMotionFlags', 'MotionType', 'The detected motion pattern of an Audio Object.', ['Stationary', 'Approaching', 'Receding', 'Orbiting', 'Intermittent', 'Erratic']),
    ('InteractionType', 'Interaction Type', 'InteractionPotential', 'InteractionType', 'The dominant kind of interaction an Object invites.', ['Physical', 'Visual', 'Semantic', 'None']),
    ('SolidType', 'Solid Type', 'GeometricSolid', 'Type', 'The standard geometric solid a Geometric Solid is.', ['RightParallelepiped', 'Sphere', 'Cylinder']),
    ('SurfaceType', 'Surface Type', 'VisualGeometry', 'GeometryType', 'The kind of surface representation of a Visual Geometry.', ['TriangleMesh', 'PolygonSurface', 'NURBSSurface']),
    ('SalienceLevel', 'Salience Level', 'SalienceScore', 'SalienceLevel', 'How salient an Object is.', ['none', 'very_low', 'low', 'medium', 'high', 'very_high', 'unknown']),
    ('AnchorType', 'Anchor Type', 'SpatialAnchor', 'AnchorType', 'The kind of reference a Spatial Anchor is.', ['absolute', 'relative', 'semantic', 'volume']),
    ('ReferenceFrame', 'Reference Frame', 'SpatialCue', 'ReferenceFrame', 'The frame in which a Spatial Cue is given.', ['World', 'Entity', 'Device', 'Object']),
    ('AudioRenderingMode', 'Audio Rendering Mode', 'AudioSceneDescriptors', 'RenderingMode', 'How an Audio Scene is rendered.', ['Mono', 'Stereo', 'Multichannel', 'Binaural']),
]
INDIVIDUALS = []
CS_DEF = {'Cartesian': 'A coordinate system where the three numbers are the signed distances from the point to three mutually perpendicular planes.',
          'Spherical': 'A coordinate system where the three numbers are the radial distance of the point from a fixed origin, the polar angle measured from a fixed zenith direction, and the azimuthal angle of its orthogonal projection on a reference plane.'}
for vcls, vname, schema, field, d, vals in VALUES:
    slug = [s for s, p in PAGES.items() if any(u.endswith('/' + schema + '.json') for u in p['syntax'])]
    cls(vcls, vname, ['CoordinateSystem'] if vcls == 'CoordinateType' else [], d, page(slug[0]) if slug else CHOICE + ': named by the schema, which has no page', SCH + schema + '.json', None)
    for v in vals:
        vid = vcls + re.sub(r'[^A-Za-z0-9]', '', v.title() if v.islower() or '_' in v else v)
        INDIVIDUALS.append((vid, v, [vcls], CS_DEF.get(v) if vcls == 'CoordinateType' and v in CS_DEF else f'The value "{v}" of {vname}.', DEF if vcls == 'CoordinateType' and v in CS_DEF else (page(slug[0]) if slug else CHOICE + ': a schema value with no page'), SCH + schema + '.json', [], []))
# the ordered levels
ORDER = {'ProximityLevel': ['Near', 'Mid', 'Far'], 'SalienceLevel': ['very_high', 'high', 'medium', 'low', 'very_low', 'none']}

# ---- relations: (id, name, domain, range, definition, source, holder)  domain/range None: any
RELATIONS = [
    ('ofMedium', 'is of medium', None, 'Medium', 'A Data Type of MPAI-OSD is of a medium (Visual, Audio, ...); the classes of the pattern are subclasses of their medium.', CHOICE + ': the second axis of the Data Types', None),
    ('hasQualifier', 'has Qualifier', 'BasicObject', 'Qualifier', 'A Basic Object includes, optionally, a Qualifier describing the Sub-Types, Formats and Attributes of its Data.', page('basic-object'), SCH + 'BasicObject.json'),
    ('hasBasicObject', 'has Basic Object', 'Object', 'BasicObject', 'An Object is a collection of Basic Objects.', page('object'), SCH + 'Object.json'),
    ('hasSubObject', 'has Object', 'Object', 'Object', 'An Object can have a hierarchical structure where Objects contain Basic Objects and Objects.', page('object'), SCH + 'Object.json'),
    ('hasObject', 'has Object', 'SceneDescriptors', 'Object', 'Scene Descriptors include the Objects of a scene.', page('scene-descriptors'), SCH + 'SceneDescriptors.json'),
    ('hasSubScene', 'has Sub-Scene', 'SceneDescriptors', 'SceneDescriptors', 'Scene Descriptors may be hierarchical: they may contain Scene Descriptors.', page('scene-descriptors'), SCH + 'SceneDescriptors.json'),
    ('hasGeometry', 'has Scene Geometry', 'SceneDescriptors', 'SceneGeometry', 'Scene Descriptors include the arrangement of their Objects in the Scene: a Scene Geometry.', page('scene-descriptors'), SCH + 'SceneDescriptors.json'),
    ('arranges', 'arranges', 'SceneGeometry', 'Object', 'A Scene Geometry is the arrangement of the Objects of a Scene.', page('scene-geometry'), SCH + 'SceneGeometry.json'),
    ('describesScene', 'describes', 'SceneDescriptors', 'Scene', 'Scene Descriptors represent a Scene.', DEF, None),
    ('seriesOf', 'is a series of', 'EventDescriptors', 'SceneDescriptors', 'Event Descriptors are a series of Scene Descriptors for a duration, from a start Time to an end Time.', page('event-descriptors'), SCH + 'EventDescriptors.json'),
    ('enriches', 'enriches', 'EnhancedSceneDescriptors', 'SceneDescriptors', 'Enhanced Scene Descriptors provide an enriched representation of a scene described by Scene Descriptors.', page('enhanced-visual-scene-descriptors'), None),
    ('hasSpaceTime', 'has Space-Time', None, 'SpaceTime', 'An Object, a Scene or an Item has its Spatial Attitude and Time.', page('space-time'), SCH + 'SpaceTime.json'),
    ('hasSpatialAttitude', 'has Spatial Attitude', 'SpaceTime', 'SpatialAttitude', 'Space-Time represents Spatial Attitude and Time information.', page('space-time'), SCH + 'SpaceTime.json'),
    ('hasTime', 'has Time', None, 'Time', 'Space-Time, Event Descriptors and Trajectories have Times.', page('space-time'), SCH + 'SpaceTime.json'),
    ('hasPosition', 'has Position', None, 'Position', 'A Spatial Attitude or a Point of View has a Position.', page('spatial-attitude'), SCH + 'SpatialAttitude.json'),
    ('hasOrientation', 'has Orientation', None, 'Orientation', 'A Spatial Attitude or a Point of View has an Orientation.', page('spatial-attitude'), SCH + 'SpatialAttitude.json'),
    ('hasCoordinates', 'has Coordinates', 'Position', 'Coordinates', 'A Position is given by the Coordinates of a representative point.', DEF, SCH + 'Position.json'),
    ('inCoordinateSystem', 'is in', 'Coordinates', 'CoordinateType', 'Coordinates are given in a Coordinate System.', DEF, SCH + 'CoordinateTypes.json'),
    ('hasPointOfView', 'has Point of View', None, 'PointOfView', 'A Path is a sequence of Points of View; a Device Scene Geometry gives the Points of View of the Devices.', page('path'), SCH + 'Path.json'),
    ('hasSegmentAttitude', 'has Spatial Attitude', 'Trajectory', 'SpatialAttitude', 'A Trajectory is the sequence of start and end Spatial Attitudes and Times, expected and actual, of a series of segments.', page('trajectory'), SCH + 'Trajectory.json'),
    ('subdividedInto', 'is subdivided into', 'LocationObject', 'BasicLocationObject', 'A Location Object is further subdivided into Locations down to Basic Locations.', page('location-object'), SCH + 'LocationObject.json'),
    ('hasShape', 'has shape', 'ClosedSpace', 'SimpleLocation', 'A Closed Space is a space enclosed by walls; its shape a Simple Location - a combination of Right Parallelepipeds.', page('closed-space'), SCH + 'ClosedSpace.json'),
    ('composedOf', 'is composed of', 'SimpleLocation', 'RightParallelepiped', 'A Simple Location is a combination of Right Parallelepipeds.', page('closed-space'), SCH + 'SimpleLocation.json'),
    ('hasSolidType', 'is of type', 'GeometricSolid', 'SolidType', 'A Geometric Solid is one of the standard solids of MPAI-OSD V1.5.', page('geometric-solid'), SCH + 'GeometricSolid.json'),
    ('contains', 'contains', 'BoundingBox', 'VisualObject', 'A Bounding Box is a rectangle or right parallelepiped containing a 2D or 3D Visual Object.', page('bounding-box'), SCH + 'BoundingBox.json'),
    ('attachedTo', 'is attached to', 'Annotation', None, 'An Annotation is Data attached to an Object or a Scene, spatially and temporally local and changeable.', page('annotation'), SCH + 'Annotation.json'),
    ('identifies', 'identifies', 'InstanceIdentifier', 'Instance', 'An Instance Identifier associates candidate identifiers with an instance of a set of entities defined in a hierarchical classification.', page('instance-identifier'), SCH + 'InstanceIdentifier.json'),
    ('about', 'is about', None, 'Object', 'Depth, Occlusion Flag, Salience Score, Interaction Potential, Affordance Tags, Object Affordance, Audio Motion Flags and Audio Proximity Class say something about an Object.', CHOICE + ': what these Data Types have in common, each said on its page', None),
    ('hasOcclusionStatus', 'has status', 'OcclusionFlag', 'OcclusionStatus', 'The visibility status of a Visual Object.', page('occlusion-flag'), SCH + 'OcclusionFlag.json'),
    ('hasProximity', 'has level', 'AudioProximityClass', 'ProximityLevel', 'The perceived distance class of an Audio Object.', page('audio-proximity-class'), SCH + 'AudioProximityClass.json'),
    ('hasMotion', 'has motion', 'AudioMotionFlags', 'MotionType', 'The detected motion pattern of an Audio Object.', page('audio-motion-flags'), SCH + 'AudioMotionFlags.json'),
    ('hasInteractionType', 'has type', 'InteractionPotential', 'InteractionType', 'The dominant interaction an Object invites.', page('interaction-potential'), SCH + 'InteractionPotential.json'),
    ('hasSalienceLevel', 'has level', 'SalienceScore', 'SalienceLevel', 'The salience of an Object.', page('salience-score'), SCH + 'SalienceScore.json'),
    ('hasAnchorType', 'has type', 'SpatialAnchor', 'AnchorType', 'The kind of reference a Spatial Anchor is.', page('spatial-anchor'), SCH + 'SpatialAnchor.json'),
    ('inReferenceFrame', 'is in', 'SpatialCue', 'ReferenceFrame', 'The frame in which a Spatial Cue is given.', page('spatial-cue'), SCH + 'SpatialCue.json'),
    ('hasSurfaceType', 'has surface', 'VisualGeometry', 'SurfaceType', 'The surface representation of a Visual Geometry.', page('visual-geometry'), SCH + 'VisualGeometry.json'),
    ('renderedAs', 'is rendered as', 'AudioSceneDescriptors', 'AudioRenderingMode', 'The rendering mode of an Audio Scene.', page('audio-scene-descriptors'), SCH + 'AudioSceneDescriptors.json'),
    ('closerThan', 'is closer than', 'ProximityLevel', 'ProximityLevel', 'A Proximity Level is closer than the next.', CHOICE + ': the order in which the schema lists them', None),
    ('higherThan', 'is higher than', 'SalienceLevel', 'SalienceLevel', 'A Salience Level is higher than the next.', CHOICE + ': the order of the levels', None),
]
INDIVIDUALS = [(i, n, c, d, s, h, ([('closerThan', 'ProximityLevel' + ORDER['ProximityLevel'][ORDER['ProximityLevel'].index(n) + 1])] if c == ['ProximityLevel'] and n != 'Far' else
                                   [('higherThan', 'SalienceLevel' + re.sub(r'[^A-Za-z0-9]', '', ORDER['SalienceLevel'][ORDER['SalienceLevel'].index(n) + 1].title()))] if c == ['SalienceLevel'] and n in ORDER['SalienceLevel'][:-1] else x), m)
               for i, n, c, d, s, h, x, m in INDIVIDUALS]

# ---- the AIMs (2026-11-30; request: "build the OSD ontology"): from the 45 AIM schemas and the AIM pages read into sources\osd-aim-pages.json
AIMWEB = WEB + 'ai-modules/'
AIMSCH = 'https://services.mpai.community/schemas/OSD/V1.5/AIMs/'
AIMPAGES = json.load(open(os.path.join(HERE, 'sources', 'osd-aim-pages.json'), encoding='utf-8'))['pages']
APAGE = {p['slug']: p for p in AIMPAGES[1:] if p['status'] == 'publish'}
SLUG = {'3DModelEventDescription': '3d-model-event-description', '3DModelSceneDescription': '3d-model-scene-description', 'Basic3DModelSceneDescription': 'basic-3d-model-scene-description',
        'BasicLiDARSceneDescription': 'basic-lidar-scene-description', 'IDReconciliation': 'identity-reconciliation', 'LiDAREventDescription': 'lidar-event-description',
        'LiDARSceneDescription': 'lidar-scene-description', 'BasicRADARSceneDescription': 'basic-radar-scene-description', 'RADAREventDescription': 'radar-event-description',
        'RADARSceneDescription': 'radar-scene-description', 'MultimodalAlignment': 'audio-visual-alignment', 'MultimodalSceneDemultiplexing': 'multimodal-scene-demultiplexing-2'}
def aimtext(p): return re.sub(r'\s+', ' ', p['text'].replace('‑', '-')).strip()
def aimdef(p):
    t = aimtext(p)
    if '1 Functions' not in t: return None
    d = t.split('1 Functions', 1)[1].split(' Receives ')[0].split(' 2 Reference')[0].strip()
    d = d[:700].rsplit('. ', 1)[0] + '.' if len(d) > 700 else d
    return d[:-1].rstrip() + '.' if d.endswith(':') else d
AIMS, AIMFIND = [], []
NOTE = {c[6]: c[1] for c in CLASSES if c[6]}
for f in sorted(os.listdir(os.path.join(HERE, '..', '..', '..', 'schemas', 'OSD', 'V1.5', 'AIMs'))):
    k = f[:-5]
    s = json.load(open(os.path.join(HERE, '..', '..', '..', 'schemas', 'OSD', 'V1.5', 'AIMs', f), encoding='utf-8'))
    acr = s['AIMType'].rsplit('-V', 1)[0]
    subs = [x['AIMType'].rsplit('-V', 1)[0] for x in (s.get('SubAIMs') or [])]
    slug = SLUG.get(k, re.sub(r'(?<=[a-z])(?=[A-Z])', '-', k).lower())
    p = APAGE.get(slug)
    d = aimdef(p) if p else None
    desc = s.get('Description', '')
    if not d: d = desc if ' see http' not in desc else desc.split(':', 1)[0] + '.'
    name = desc.split(':', 1)[0] if ':' in desc[:60] else re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', k)
    onpage = re.findall(r'\((OSD-[A-Z0-9]{3})\)', aimtext(p)[:900]) if p else []
    if p and onpage and onpage[0] != acr: AIMFIND.append(f'{name}: {onpage[0]} on its page, {acr} in its schema')
    io = {dr: [x.rsplit('-V', 1)[0] for q in s.get('ExternalPorts', []) if q.get('Direction') == dr for x in (q.get('DataType') if isinstance(q.get('DataType'), list) else [q.get('DataType')]) if x] for dr in ('Input', 'Output')}
    AIMS.append(dict(id=re.sub(r'[^A-Za-z0-9]', '', k) + 'AIM', name=name, acr=acr, subs=subs, d=d, src=AIMWEB + slug + '/' if p else AIMSCH + f, holder=AIMSCH + f, io=io, page=bool(p)))
    cls(AIMS[-1]['id'], name, ['aif:CompositeAIM' if subs else 'aif:BasicAIM'], d, AIMS[-1]['src'], AIMSCH + f, acr)
AIMIDS = {a['id'] for a in AIMS}
TABLE = re.findall(r'\n(OSD-[A-Z0-9]{3})\n([^\n]+?) ?\nX', AIMPAGES[0]['text'])
NOSCHEMA = [f'{n.strip()} ({a})' for a, n in TABLE if a not in {x['acr'] for x in AIMS}]
BOLD = re.findall(r'<strong>(OSD-[A-Z0-9]{3})</strong>', AIMPAGES[0]['html'])
NOTBOLD = [f'{x["name"]} ({x["acr"]})' for x in AIMS if x['subs'] and x['acr'] in {a for a, n in TABLE} and x['acr'] not in BOLD]
SEEONLY = sum(1 for f in os.listdir(os.path.join(HERE, '..', '..', '..', 'schemas', 'OSD', 'V1.5', 'AIMs')) if ' see http' in json.load(open(os.path.join(HERE, '..', '..', '..', 'schemas', 'OSD', 'V1.5', 'AIMs', f), encoding='utf-8')).get('Description', ''))
NOTINTABLE = [f'{x["name"]} ({x["acr"]})' for x in AIMS if x['acr'] not in {a for a, n in TABLE}]

# ---- what the ontology found in the pages and schemas of MPAI-OSD V1.5 (in the chapter; nothing is changed)
# ---- the measurable Attributes of the Basic Audio Object (N-57 item 8 and 9 b)
cls('BasicAudioObjectLevel', 'Level of a Basic Audio Object', [], 'The digital signal amplitude of a Basic Audio Object, in dBFS: a level relative to the digital full scale, not a loudness.', page('basic-audio-object'), SCH + 'BasicAudioObject.json', 'Level')
cls('SourceLevel', 'Source Level', [], 'The sound pressure level that an Audio Object produces in the air at a reference distance of 1 m from it, in dB SPL: what turns the loudness of its digital signal into a pressure in the air. '
    'It is carried by the generic field Attributes of the Basic Audio Object.', CHOICE + ': M3336 7, the source level of an Audio Object; no field of the Basic Audio Object carries it', SCH + 'BasicAudioObject.json')
MEASURES = [
    msr.annotate('osd:BasicAudioObjectLevel', 'Level (Basic Audio Object)', 'digital signal amplitude', 'dBFS', msr.ORDERED, 'OSD-BAO Basic Audio Object, BasicAudioObjectProperties/Level',
                 'whatever produces the Basic Audio Object (an Audio Scene Description, an editing AIM)'),
    msr.annotate('osd:SourceLevel', 'Source Level (Audio Object)', 'sound pressure level at 1 m from the source', 'dB SPL', msr.ORDERED,
                 'OSD-BAO Basic Audio Object, BasicAudioObjectProperties/Attributes (Attribute https://ontologies.mpai.community/OSD/V1.5/osd#SourceLevel)',
                 'whoever makes the Audio Object, or an AIM that estimates it; no MPAI AIM produces it yet'),
]

FINDINGS = [
    ('Measurable Attributes', 'The Level of the Basic Audio Object is the amplitude of the digital signal in dBFS: the web page says so and the schema says the same in a description; it has no unit field. The perceived loudness, in LUFS, is the Loudness of the Acoustic Profile of CAE-ASM. A sound pressure level at a position is a derived Attribute (CAE-ASM ontology).'),
    ('Pages', 'Two empty pages "Template" and "Template 2" are published among the Data Types; Space-Time and Temporal Cue are published twice (space-time-2, temporal-cue-2 - the latter defined as a spatial cue); Bounding Box is published both among the Data Types and at the root of V1.5.'),
    ('Syntax links', 'Location and Visual Profile link schemas that do not exist; Audio Proximity Class links none. (The wrong links of Basic Multimodal Scene Geometry, Basic Offline Map Scene Geometry, Basic RADAR Object, Scene Descriptors and Range Constraint were corrected on 2026-11-30.)'),
    ('Schemas without a page', 'CoordinateTypes has no page and no Header.'),
    ('Definitions of the pages', 'Right Parallelepiped has the definition of Bounding Box; Time Expression and RRULE have the same definition; Point, Salience Score and Basic Pointer Object are defined by their name only.'),
    ('Definitions page', 'Audio Scene Geometry is defined as the arrangement of "the Visual Objects"; Multimodal Scene Descriptors as including "an Audio Scene\'s" Objects; Object as "Media Data and an optional Qualifier" (a Basic Object) while the Object page defines it as a collection of Basic Objects; Spatial Attitude is "of a Human and Visual Object" while its page says "of an Object".'),
    ('Coordinate systems', 'The Definitions define two (Cartesian, Spherical); the schema CoordinateTypes has five (Cartesian, Spherical, Cylindrical, Geodetic, Toroidal); Spatial Cue writes "Geodesic" for Geodetic.'),
    ('Terms of other Standards', 'Avatar, Avatar Model, Portable Avatar, Face and Body Descriptors are in the Definitions of MPAI-OSD but are specified by MPAI-PAF; the Qualifier is specified by MPAI-TFA. This ontology does not define them; the ontology of MPAI-PAF will.'),
    ('AI Workflows', 'MPAI-OSD V1.5 has a chapter AI Workflows and the Selector selects "operating values of an AIW or AIM"; MPAI-AIF V3.0 has no AI Workflows.'),
    ('AIM acronyms', 'The page and the schema of an AIM give different acronyms: ' + '; '.join(AIMFIND) + '. The ontology follows the schemas.'),
    ('AIMs without a page', ', '.join(f'{a["name"]} ({a["acr"]})' for a in AIMS if not a['page']) + ' have a schema and no page; their definition is the Description of the schema.'),
    ('AI Modules table', 'Table 1 of the AI Modules page lists ' + ', '.join(NOSCHEMA) + ', which have no schema, and does not list ' + ', '.join(NOTINTABLE) + '; it says the Composite AIMs are in bold, but only ' + ' and '.join(BOLD) + ' are: ' + ', '.join(NOTBOLD) + ' are Composite and not bold.'),
    ('AIM pages', 'Audio Scene Description has two draft copies (42895, 42896) beside its page; Multimodal Scene Multiplexing has two published pages (multimodal-scene-multiplexing, multimodal-scene-multiplexing-2); Multimodal Scene Demultiplexing is published as multimodal-scene-demultiplexing-2; Multimodal Alignment (OSD-MAL) has the page Audio-Visual Alignment (OSD-AVA), which aligns Speech, Audio, 3D Model and Visual Objects while the schema aligns Speech, Audio, Visual and LiDAR Objects.'),
    ('AIM schemas', f'{SEEONLY} of the {len(AIMS)} AIM schemas describe the AIM only by a link to the AI Modules page ("see https://...").'),
]


def t(x, prefix='osd'):
    return x if ':' in x and x.split(':')[0] in EXT else f'{prefix}:{x}'

def ttl():
    out = [f'@prefix osd: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', msr.PREFIX, '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-OSD V1.5"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.5" ;',
           f'    owl:imports <{EXT["aif"][:-1]}> ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-OSD V1.5, chapter Ontology. It imports the ontology of MPAI-AIF V3.0 (the AIMs). Every element has its source; elements marked MPAI choice say why. W3C OWL-Time, SOSA and OGC GeoSPARQL terms are referenced by their identifiers."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    for c, name, parents, d, s, h, n, m in CLASSES:
        lines = [f'osd:{c} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}'] + [f'rdfs:subClassOf {t(p)}' for p in parents]
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'skos:{p} {t(o)}' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, d, s, h in RELATIONS:
        lines = [f'osd:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if dom: lines.append(f'rdfs:domain {t(dom)}')
        if rng: lines.append(f'rdfs:range {t(rng)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, classes, d, s, h, extra, m in INDIVIDUALS:
        lines = [f'osd:{iid} a owl:NamedIndividual, {", ".join(t(c) for c in classes)} ; rdfs:label {q(name)} ; skos:notation {lit(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'osd:{p} osd:{o}' for p, o in extra] + [f'skos:{p} {t(o)}' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    out += ['', msr.declarations(), *MEASURES]
    return '\n'.join(out) + '\n'


def owl():
    from xml.sax.saxutils import escape as x, quoteattr as qa
    ns = {'rdf': 'http://www.w3.org/1999/02/22-rdf-syntax-ns#', 'rdfs': 'http://www.w3.org/2000/01/rdf-schema#', 'owl': 'http://www.w3.org/2002/07/owl#',
          'skos': 'http://www.w3.org/2004/02/skos/core#', 'dcterms': 'http://purl.org/dc/terms/', 'osd': BASE, 'msr': msr.NS}
    out = ['<?xml version="1.0" encoding="UTF-8"?>', '<rdf:RDF ' + ' '.join(f'xmlns:{k}="{v}"' for k, v in ns.items()) + '>',
           f'  <owl:Ontology rdf:about="{BASE[:-1]}">', '    <rdfs:label xml:lang="en">Ontology of MPAI-OSD V1.5</rdfs:label>',
           f'    <owl:versionIRI rdf:resource="{BASE[:-1]}"/>', '    <owl:versionInfo>1.5</owl:versionInfo>', f'    <owl:imports rdf:resource="{EXT["aif"][:-1]}"/>', f'    <dcterms:source rdf:resource="{WEB}"/>',
           '    <rdfs:comment xml:lang="en">Specified by MPAI-OSD V1.5, chapter Ontology. It imports the ontology of MPAI-AIF V3.0 (the AIMs). Every element has its source; elements marked MPAI choice say why. W3C OWL-Time, SOSA and OGC GeoSPARQL terms are referenced by their identifiers.</rdfs:comment>',
           '  </owl:Ontology>']
    def common(name, d, s, h, m):
        lines = [f'    <rdfs:label xml:lang="en">{x(name)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                 f'    <dcterms:source rdf:resource={qa(s)}/>' if s.startswith('http') else f'    <dcterms:source xml:lang="en">{x(s)}</dcterms:source>']
        if h: lines.append(f'    <rdfs:seeAlso rdf:resource={qa(h)}/>')
        lines += [f'    <skos:{p} rdf:resource={qa(ref(o))}/>' for p, o in m]
        return lines
    for c, name, parents, d, s, h, n, m in CLASSES:
        out += [f'  <owl:Class rdf:about={qa(BASE + c)}>'] + common(name, d, s, h, m) + [f'    <rdfs:subClassOf rdf:resource={qa(ref(p))}/>' for p in parents]
        out += [f'    <skos:notation>{x(n)}</skos:notation>'] if n else []
        out += ['  </owl:Class>']
    for rid, name, dom, rng, d, s, h in RELATIONS:
        out += [f'  <owl:ObjectProperty rdf:about={qa(BASE + rid)}>'] + common(name, d, s, h, [])
        out += [f'    <rdfs:domain rdf:resource={qa(ref(dom))}/>'] if dom else []
        out += [f'    <rdfs:range rdf:resource={qa(ref(rng))}/>'] if rng else []
        out += ['  </owl:ObjectProperty>']
    for iid, name, classes, d, s, h, extra, m in INDIVIDUALS:
        out += [f'  <owl:NamedIndividual rdf:about={qa(BASE + iid)}>'] + [f'    <rdf:type rdf:resource={qa(ref(c))}/>' for c in classes] + [f'    <skos:notation>{x(name)}</skos:notation>']
        out += common(name, d, s, h, m) + [f'    <osd:{p} rdf:resource={qa(BASE + o)}/>' for p, o in extra] + ['  </owl:NamedIndividual>']
    out += msr.owl_xml(lambda c: BASE + c.split(':', 1)[1] if c.startswith('osd:') else ref(c))
    return '\n'.join(out + ['</rdf:RDF>']) + '\n'


def chapter():
    e = html.escape
    name = {c[0]: c[1] for c in CLASSES}
    EXTNAME = {'sosa:Observation': 'SOSA Observation', 'geo:Feature': 'GeoSPARQL Feature', 'geo:Geometry': 'GeoSPARQL Geometry',
               'time:TemporalPosition': 'OWL-Time Temporal Position', 'time:TemporalEntity': 'OWL-Time Temporal Entity',
               'aif:CompositeAIM': 'MPAI-AIF Composite AIM', 'aif:BasicAIM': 'MPAI-AIF Basic AIM', 'tfa:Qualifier': 'MPAI-TFA Qualifier'}
    def nm(x):
        if x is None: return 'any'
        return f'<a href="{e(ref(x))}">{e(EXTNAME.get(x, x))}</a>' if ':' in x and x.split(':')[0] in EXT else e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions', TFA: 'MPAI-TFA'}.get(s) or (s.rsplit('/', 1)[-1] if s.startswith(AIMSCH) else s.replace(DT, '').replace(AIMWEB, '').strip('/').replace('-', ' ').title())
        return f'<a href="{e(s)}">{e(label)}</a>'
    def match(m): return '; '.join(nm(o) for _, o in m)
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
    pattern = {p[0] for p in PATTERN}
    medium = {'Medium'} | {m[0] for m in MEDIA}
    values = {v[0] for v in VALUES}
    kinds = {'PerceptibleEntity', 'BasicPerceptibleEntity', 'BasicObject', 'Object', 'BasicSceneDescriptors', 'SceneDescriptors', 'BasicSceneGeometry', 'SceneGeometry', 'BasicEventDescriptors', 'EventDescriptors', 'EnhancedSceneDescriptors'}
    parts = ['<p>MPAI-OSD V1.5 specifies the ontology of Table 1 to Table 9: the terms of its Definitions, the kinds and the media of its Data Types, the concepts of space and time, '
             'what is said about Objects and Scenes, their relations, the values of the schemas that name concepts, and its AIMs. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the Data Type of MPAI-OSD V1.5 that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             '<p>Most Data Types of MPAI-OSD are one pattern repeated over the media: Basic Object, Object, Basic Scene Descriptors, Scene Descriptors, Basic Scene Geometry, '
             'Scene Geometry and Event Descriptors of Audio, Speech, Visual, 3D Model, LiDAR, RADAR, Ultrasound, Offline Map and Multimodal. The ontology says it as two axes: '
             'Table 3 gives each such Data Type as a kind (Table 2) and a medium. Avatar, Portable Avatar, Face and Body Descriptors, which the Definitions list, are specified by '
             'MPAI-PAF and are not defined here; the Qualifier is specified by MPAI-TFA. Where a W3C or OGC ontology has a close concept - OWL-Time, SOSA, GeoSPARQL - it is referenced '
             'by its identifier. The AIMs are Composite or Basic AIMs of MPAI-AIF V3.0: this ontology imports the <a href="https://mpai.community/standards/mpai-aif/v3-0/ontology/">ontology of MPAI-AIF</a>. '
             'The Sub-AIMs that other Standards specify (MPAI-MMC, MPAI-PAF, CAE-USC, CAE-ASM, MPAI-CVE) are given by their acronyms, because the ontologies of those Standards import this one.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The terms of the Definitions and the media', ['Class', 'Is a', 'Definition', 'Source', 'Close to'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(d), src(s), match(m)] for c, n, ps, d, s, h, no, m in CLASSES if c not in pattern | values | kinds | AIMIDS and (s == DEF or c in medium or c == 'Qualifier' or c == 'Location')]))
    parts.append(table('Table 2 – The kinds of Data Types', ['Class', 'Is a', 'Definition', 'Source'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(d), src(s)] for c, n, ps, d, s, h, no, m in CLASSES if c in kinds]))
    media_order = [m[0] for m in MEDIA]
    kind_order = ['BasicObject', 'Object', 'BasicSceneDescriptors', 'SceneDescriptors', 'BasicSceneGeometry', 'SceneGeometry', 'EventDescriptors', 'EnhancedSceneDescriptors']
    grid = []
    for mid in media_order:
        row = [e(name[mid])]
        for k in kind_order:
            hit = [p for p in PATTERN if p[1] == k and p[2] == mid]
            row.append(e([c for c in CLASSES if c[0] == hit[0][0]][0][6] or '✓') if hit else '')
        grid.append(row)
    parts.append(table('Table 3 – The Data Types of the pattern: medium x kind (their acronyms)', ['Medium'] + [name[k] for k in kind_order], grid))
    parts.append(table('Table 4 – Space, time and what is said about Objects and Scenes', ['Class', 'Is a', 'Definition', 'Source', 'Close to'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(d), src(s), match(m)] for c, n, ps, d, s, h, no, m in CLASSES
                        if c not in pattern | values | kinds | medium | AIMIDS and not (s == DEF and c != 'CoordinateSystem') and c not in ('Qualifier', 'Location')]))
    parts.append(table('Table 5 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'],
                       [[e(n), nm(dm), nm(rg), e(d), src(s)] for rid, n, dm, rg, d, s, h in RELATIONS]))
    parts.append(table('Table 6 – The values', ['Value', 'Is a', 'Definition'], [[e(n), nm(c[0]), e(d)] for iid, n, c, d, s, h, x, m in INDIVIDUALS]))
    io = lambda a: '<br/>'.join(f'<em>{dr}</em>: ' + ', '.join(e(NOTE.get(x, x) + (f' ({x})' if x in NOTE else '')) for x in dict.fromkeys(a['io'][dr])) for dr in ('Input', 'Output'))
    parts.append(table('Table 7 – The AIMs', ['AIM', 'Is a', 'Function', 'Source', 'Sub-AIMs', 'Data Types at its Ports'],
                       [[e(a['name']) + f' ({e(a["acr"])})', nm('aif:CompositeAIM' if a['subs'] else 'aif:BasicAIM'), e(a['d']), src(a['src']), e(', '.join(a['subs'])), io(a)] for a in sorted(AIMS, key=lambda a: a['name'])]))
    parts.append(table('Table 8 – What the ontology found in the pages and schemas of MPAI-OSD V1.5', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    parts.append(msr.table_html('Table 9 – The measurable Attributes'))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i[0] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c[0] for c in CLASSES}; indiv = {i[0] for i in INDIVIDUALS}; rels = {r[0] for r in RELATIONS}
    ok = lambda x: x is None or x in known or (':' in x and x.split(':')[0] in EXT)
    for c in CLASSES: assert all(ok(p) for p in c[2]) and all(ok(o) for _, o in c[7]), c[0]
    for r in RELATIONS: assert ok(r[2]) and ok(r[3]), r[0]
    for i in INDIVIDUALS:
        assert all(ok(c) for c in i[2]), i[0]
        for p, o in i[6]: assert p in rels and o in indiv, (i[0], p, o)
    open(os.path.join(HERE, 'osd.owl'), 'w', encoding='utf-8', newline='\n').write(owl())
    open(os.path.join(HERE, 'osd.ttl'), 'w', encoding='utf-8', newline='\n').write(ttl())
    open(os.path.join(HERE, 'osd-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes (', len(PATTERN), 'of the pattern ),', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values')
