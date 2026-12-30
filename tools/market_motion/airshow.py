"""An overly formal human aeroplane. Three library extras with identical flight joins."""

from math import cos, sin, tau

from copy import copy
from moves import SIDES, turn, x, y, z
from physical import ankle, arm, beat, cue, ease, mix_pose, pt, rise, stand, upper


def sail(p, t):
    a = tau * t / 96
    rock = sin(a)
    h = 1.145 + .051 * sin(2 * a) + .019 * sin(a)
    p.set("Hip", turn(32 + 3 * sin(2 * a), 8 * rock, 5 * rock), pt(.0034 + .046 * rock, -.11, h))
    upper(p, (46 + 5.3 * sin(2 * a - .4), 13 * rock, -7 * rock),
          (7 + 4 * sin(2 * a - 1.4), -4 * rock, 15 * sin(a + .28)), 6)
    for s, q in SIDES:
        f = (t + (45 if s == 1 else 0)) % 96
        pedal = ease(f, 0, -.3, 10, .24, 21, .9, 28, .38, 40, .46, 53, -.13, 61, -.69,
                     73, .19, 85, -.44, 96, -.3)
        p.set(q + "Thigh", z(s * 6) @ x(32 - 15 * pedal) @ y(-s * 6))
        p.set(q + "Calf", x(68 + 18 * pedal) @ y(-s * 5))
        p.set(q + "Foot", z(s * 9) @ x(55 + 21 * pedal + 6 * s * cos(2 * a)))
        arm(p, s, q, -13 + s * 4 * rock, 95 - 13 * s * rock + 3 * sin(2 * a), 4, -7)


def airshow(p, t, action):
    if action == "Fly":
        sail(p, t)
        return
    start = action == "TakeOff"
    roll, glide = copy(p), copy(p)
    roll.rot, roll.pos, glide.rot, glide.pos = {}, {}, {}, {}
    if start:
        gather = beat(t, 3, 16, 24)
        stretch = rise(t, 16, 27)
        boost = rise(t, 22, 38)
        air = rise(t, 22, 44)
        look = ease(t, 0, 0, 7, -13, 17, -8, 24, -23, 35, 39, 39, 30, 48, 7)
        wing = ease(t, 0, 0, 12, .43, 16, .37, 24, 1.18, 30, .98, 48, 1)
        height = .752 - .151 * gather + .061 * stretch + .425 * boost
        reach = -.0346 - .079 * gather + .074 * stretch
        lean = 22 * gather - 14 * stretch + 19 * boost
        f = 96 + t - 48
    else:
        gather = beat(t, 26, 34, 45)
        stretch = beat(t, 10, 22, 29)
        boost = 1 - rise(t, 9, 29)
        air = 1 - rise(t, 5, 23)
        look = ease(t, 0, 7, 11, 33, 24, 14, 33, 3, 39, 27, 49, -10, 60, 0)
        wing = ease(t, 0, 1, 18, .69, 29, .41, 36, .86, 47, -.026, 52, .035, 60, 0)
        height = .752 - .181 * gather + .016 * stretch + .39 * boost
        reach = -.0346 - .107 * stretch - .08 * gather
        lean = 26 * gather - 17 * stretch - 7 * beat(t, 39, 48, 60)
        f = t
    feet = [ankle(roll, s, q, 0 if start else .084 * stretch, .438 * boost,
                  21 * stretch + 8 * boost if start else -20 * stretch, .014 * boost) for s, q in SIDES]
    stand(roll, .017 * gather, reach, height, (5 * gather, 0, 0), feet)
    upper(roll, (3 + lean, 3 * gather, -3 * gather), (look, -4 * gather, 3 * gather), 7 * wing)
    for s, q in SIDES:
        arm(roll, s, q, -7 + 2 * s - (27 if start else -16) * gather, 13 + 81 * wing,
            16 + 1.5 * s - 12 * wing, -7 * wing)
    sail(glide, f)
    mix_pose(p, roll, glide, air)
