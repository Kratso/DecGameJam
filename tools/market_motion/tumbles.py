"""Impacts, one-way elimination and a separate, unbound recovery demonstration."""

from math import sqrt

from mathutils import Vector as V

from moves import SIDES, turn, x, y, z
from physical import ankle, arm, beat, cue, ease, hold, pt, rise, soft_limit, stand, upper


def hit(p, t):
    # Reaction starts on the confirmed frame. A delayed double take, no anticipation.
    shock, flick, release = cue(t, (0, 0, 0, 0), (4, .94, .08, 0), (7, 1, .61, 0),
                              (11, .65, 1, 0), (16, .69, .88, .22), (25, -.36, .51, .84),
                              (31, -.18, .19, 1), (39, .13, -.09, .43),
                              (47, -.026, .035, .12), (60, 0, 0, 0))
    head = ease(t, 0, 0, 4, 7, 10, -26, 13, -22, 18, -23, 28, 22, 35, 18, 44, -7, 53, 2, 60, 0)
    stand(p, -.048 * shock, -.0346 - .087 * shock, .752 - .083 * shock - .102 * release,
          (6 * release - 9 * shock, -4 * shock, 10 * shock))
    upper(p, (3 - 25 * shock + 16 * release, -9 * shock + 5 * release, 18 * shock - 9 * release),
          (head, -10 * flick + 6 * release, 13 * flick), 12 * flick - 4 * release)
    for s, q in SIDES:
        catch = beat(t, 3.5 + s, 14 + s, 20, 38 + s)
        arm(p, s, q, -7 + 2 * s + 33 * catch + 13 * release,
            13 + (44 + s * 12) * catch + 7 * beat(t, 0, 4, 9), 16 + 1.5 * s + 23 * catch + 21 * release)


def folding_leg(p, s, q, point, shoe, roll):
    # Turn the knee pole from forward to up as the thigh swings across the horizon.
    a, b, c = [q + joint for joint in ("Thigh", "Calf", "Foot")]
    start = p.head(a)
    up = p.rest[b] - p.rest[a]
    low = p.rest[c] - p.rest[b]
    axis = point - start
    # Fold the airborne shoe back along its arc until the knee has free play.
    limit = sqrt(max(.01, (up.length + low.length - .003) ** 2 - axis.x ** 2 - axis.z ** 2))
    axis.y = -soft_limit(-axis.y, limit, .027)
    d = axis.length
    if not abs(up.length - low.length) < d < up.length + low.length:
        raise ValueError(f"{q} knee reach {d:.4f}")
    axis.normalize()
    pole = x(-roll) @ V((s * .143, -1, 0))
    normal = axis.cross(pole).normalized()
    along = (up.length_squared - low.length_squared + d * d) / (2 * d)
    first = axis * along + normal.cross(axis) * sqrt(up.length_squared - along * along)
    p.set(a, up.rotation_difference(first))
    p.set(b, low.rotation_difference(axis * d - first))
    p.set(c, shoe)


def tumble(p, t, action):
    recovering = action == "GetUp"
    f = 72 if action == "Down" else t
    if recovering:
        f = ease(t, 0, 72, 8, 63, 23, 42, 38, 29, 49, 23, 68, 11, 80, 2, 86, 0)
    roll = beat(t, 5, 23, 41, 64) if recovering else 0
    push = beat(t, 16, 29, 51, 72) if recovering else 0
    adjust = beat(t, 79, 91, 97, 110) if recovering else 0
    down = rise(f, 11, 34)
    seat = rise(f, 11, 26)
    flop = beat(f, 22, 30, 39)
    kick = beat(f, 26, 39, 57) if not recovering else 0
    rear, height, pitch = cue(f, (0, .0346, .752, 0), (5, .069, .717, -5),
                               (13, .134, .554, -14), (21, .202, .275, -28),
                               (25, .234, .137, -42), (29, .247, .191, -57),
                               (35, .262, .167, -73), (43, .264, .171, -80),
                               (55, .261, .167, -80), (72, .261, .167, -80))
    if recovering:
        height += .027 * roll + .034 * push
    p.set("Hip", turn(pitch, -11 * roll, -5 * roll),
          pt(.0034 - .072 * roll + .021 * flop, -rear, height))
    for s, q in SIDES:
        drag = -2 * s * beat(f, 8, 22, 49)
        g = f + drag
        advance, lift, angle = cue(g, (0, 0, 0, 0), (11, 0, 0, 0), (16, .028, .009, -11),
                                  (23, .266, .009, -32), (28, .409, .093, -43),
                                  (34, .514, .05, -58), (44, .54, .02, -62),
                                  (57, .608, .008, -75), (64, .617, .003, -79), (72, .614, 0, -79))
        lift += kick * (.18 - .14 * s)
        angle += kick * (14 - 14 * s)
        advance -= kick * (.032 - .025 * s)
        if recovering:
            advance -= (.085 - .062 * s) * push
            lift = .052 * roll if s > 0 else 0
            angle += 24 * push
        along, rot = ankle(p, s, q, advance, lift, angle, .117 * down, 13 * down)
        folding_leg(p, s, q, along, rot, 86 * rise(f, 7, 25))
    if recovering:
        chest = ease(t, 0, -89, 9, -81, 24, -45, 37, -8, 49, 16, 63, 27, 74, 15, 85, 0, 97, 8, 110, 3)
        face = ease(t, 0, -80, 6, -68, 17, -33, 37, -7, 48, 8, 58, 18, 70, 5,
                    80, -7, 89, 27, 96, 23, 102, -7, 110, 0)
    else:
        chest = ease(f, 0, 3, 5, -17, 12, -9, 20, 2, 24, -3, 28, -22, 35, -89,
                     41, -73, 48, -89, 54, -80, 65, -89)
        face = ease(f, 0, 0, 3, 6, 9, -24, 21, -1, 25, 4, 32, -26, 37, -80, 44, -59,
                    51, -80, 57, -73, 67, -80)
    upper(p, (chest, -11 * roll + 6 * flop, -25 * roll),
          (face, 6 * flop, -11 * down - 23 * roll), 4 * flop)
    spread = ease(f, 0, 0, 11, .65, 21, .53, 36, 1, 42, .94, 55, 1)
    for s, q in SIDES:
        flail = beat(f, 2 + s, 15 + s, 25, 42) * (1 - push)
        arm(p, s, q, -7 + 2 * s + (54 + 14 * s) * flail, 13 + (64 + 4 * s) * spread,
            16 + 1.5 * s + 22 * flail - down * 13, -6 * spread)
        hand = (s * .715, -.552 - .121 * s, .079 + (.114 + .048 * s) * kick)
        hold(p, s, q, hand, (s * .35, .86, .5), rise(f, 23, 39))
        if recovering:
            if s < 0:
                hold(p, s, q, (-.421, -.296, .079 + .07 * (1 - push)),
                     (-.94, .61, -.24), beat(t, 5, 27, 46, 70))
            else:
                hold(p, s, q, (.29, .292, .623 + .26 * rise(t, 41, 70)),
                     (.9, .42, -.5), beat(t, 18, 41, 67, 83))
            hold(p, s, q, (s * .171, .207, .966 - .071 * beat(t, 89, 96, 106)),
                 (s, .46, -.5), adjust)
