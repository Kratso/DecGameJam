"""Short-necked wooden pigeon. Model-space turns use the approved takeoff convention."""

from math import sin, tau

from mathutils import Vector as V

from moves import sample, turn, x, y, z
from physical import beat, ease, pt, rise

WINGS = ((1, "Left"), (-1, "Right"))
CENTRE = V((0, -.01, .16))


def breast(p, tilt=(0, 0, 0), travel=(0, 0, 0), head=(0, 0, 0), tail=(0, 0, 0)):
    # The chest is a rigid pear. Move the pivot of the body around its mass.
    body = turn(*tilt)
    p.set("Body", body, CENTRE - body @ CENTRE + pt(*travel))
    p.set("Head", turn(*head))
    p.set("Tail", body @ turn(*tail))


def wing(p, s, q, stroke=0, twist=0, feather=0, fold=0):
    joint = "Wing" + q
    paddle = y(-s * stroke) @ z(-s * feather) @ x(twist)
    pivot = p.rest[joint] + V((-.033 * s, .017, -.002)) * fold
    p.set(joint, p.rot["Body"] @ paddle, p.pos["Body"] + p.rot["Body"] @ pivot)


def toe(p, s, q, advance=0, lift=0, roll=0, apart=0, yaw=0):
    joint = "Leg" + q
    home = p.rest[joint]
    pivot = V((home.x, -.057 if roll > 0 else .024, 0))
    rot = z(s * yaw) @ x(roll)
    point = pivot + rot @ (home - pivot) + pt(s * apart, advance, lift)
    p.set(joint, rot, point)


def tuck(p, s, q, angle=63.5, amount=.9, release=1):
    joint = "Leg" + q
    home = p.rest[joint]
    offset = home + V((.002 * s, .0105, .008)) * amount
    anchor = home.lerp(p.pos["Body"] + p.rot["Body"] @ offset, release)
    p.set(joint, turn(angle, -s * 4 * amount, s * 8 * amount), anchor)


def perched(p, spread=0, tilt=0, angle=0, asymmetric=0):
    for s, q in WINGS:
        openness = spread + asymmetric * s
        wing(p, s, q, openness, tilt, angle, max(0, openness / 195))
        toe(p, s, q)


def gait(p, frame, sprint):
    duration = 24 if sprint else 40
    ground = 12 if sprint else 22
    speed = (.58 if sprint else .21) / 60
    t = frame % duration
    a = tau * t / duration
    beat_f = t % (duration // 2)
    u = beat_f / (duration / 2)
    # Retract against travel, then dart the eye forward while the pigeon changes support.
    nod = sample(u, [(0, .28, -2.45), (.54, -1), (.69, -.91), (.89, .57), (1, .28, -2.45)])
    bump = sin(2 * a - 2.85)
    shift = sin(a - .08)
    pitch = (24 if sprint else 8) + (4 if sprint else 7.6) * nod + 2.4 * bump
    breast(p, (pitch, -5 * shift, -5 * sin(a + 1.28)),
           ((.012 if sprint else .018) * shift, .006 * nod, .003 + (.007 if sprint else .0045) * bump),
           (4 + 2.5 * nod, 2 * sin(a - .5), 2 * sin(a + .8)),
           (-5 - 8 * sin(2 * a - .78), 3 * shift, 9 * sin(a - .49)))
    for s, q in WINGS:
        f = (t + (duration / 2 if s < 0 else 0)) % duration
        if sprint:
            wing(p, s, q, 21 + 7 * sin(2 * a - 1.64) + 4 * s * shift, -11, 5, .087)
        else:
            wing(p, s, q, 3 + 2.6 * s * shift, -1.6 * s * shift, 2, .015)
        start = .5 * ground * speed
        remaining = duration - ground
        if f <= ground:
            advance = start - f * speed
        else:
            advance = sample(f, [(ground, -start, -speed), (ground + remaining * .11, -1.09 * start),
                                 (duration - remaining * .11, 1.09 * start), (duration, start, -speed)])
        swing = beat(f, ground, ground + .44 * remaining, duration)
        roll = sample(f, [(0, -6, 1.9), (ground * .21, 0), (ground * .73, 0), (ground, 8),
                          (ground + .16 * remaining, 14), (ground + .55 * remaining, 2),
                          (duration - remaining * .17, -11), (duration, -6, 1.9)])
        toe(p, s, q, advance, swing * (.036 if sprint else .025), roll, .009 * swing, 8 * swing)
