"""Light, readable actions for the round-handed toys. Never animate the motor transform."""

from math import cos, sin, tau

from mathutils import Vector as V

from moves import SIDES, sample, turn, x, y, z
from physical import ankle, arm, beat, cue, ease, hold, pt, relaxed, rise, stand, upper


def stride(p, side, prefix, f):
    # Three short contacts in each second, 2.85 metres per second at full speed.
    speed = 2.85 / 60
    start = .277
    if f <= 13:
        advance = start - f * speed
    else:
        advance = sample(f, [(13, start - 13 * speed, -speed), (16, -.406), (21, -.367),
                             (26, -.207), (32, .157), (37, .349), (40, start, -speed)])
    pitch = sample(f, [(0, -13, 3.2), (3, 0), (7, 0), (10, 11), (13, 32),
                       (18, 61), (21, 64), (26, 43), (31, 5), (37, -19), (40, -13, 3.2)])
    lift = ease(f, 0, 0, 11, 0, 13, .008, 16, .081, 20, .176, 24, .225,
                28, .135, 33, .104, 37, .058, 40, 0)
    outside = .035 * beat(f, 13, 23, 36)
    toe = 1 - rise(f, 26, 35) if f > 13 else float(f >= 6)
    bind = p.rest[prefix + "Foot"]
    pivot = V((bind.x, .131 - toe * .300, 0))
    rot = z(side * 7 * beat(f, 13, 22, 38)) @ x(pitch)
    return pivot + rot @ (bind - pivot) + pt(side * outside, advance, lift), rot


def run(p, frame):
    t = frame % 40
    a = tau * t / 40
    feet = [stride(p, s, q, (t + (20 if s < 0 else 0)) % 40) for s, q in SIDES]
    h = sample(t % 20, [(0, .702, -.011), (5, .640), (8, .657), (13, .745),
                       (16, .766), (20, .702, -.011)])
    stand(p, .028 * sin(a + .3), .001 + .011 * cos(2 * a), h,
          (6 + 2 * sin(2 * a), -4 * sin(a + .41), -13 * cos(a - .04)), feet)
    upper(p, (17 + 4.5 * sin(2 * a - .16), 5 * sin(a - .15), 16 * cos(a - .3)),
          (4.8 + 4.1 * sin(2 * a - 1.17), -3 * sin(a - .63), -4 * cos(a - .4)),
          (4 + 6 * cos(a + .38), 4 - 6 * cos(a + .38)))
    for s, q in SIDES:
        swing = s * cos(a - .12)
        arm(p, s, q, -42 - 51 * swing, 20.6 + 5 * swing + 2 * sin(2 * a),
            64 - s * 20 * cos(a - .65), 9 - 5 * swing)


def wave(p, t):
    load = beat(t, 0, 15, 26)
    lift = beat(t, 13, 27, 73, 100)
    glance, nod = cue(t, (0, 0, 0), (7, -21, -6), (12, -20, 7), (20, -23, -5),
                      (38, -20, -2), (56, -23, -6), (78, -14, 1),
                      (89, -18, 5), (94, -15, -3), (108, 0, 0))
    wag = ease(t, 0, 0, 22, 0, 31, 1, 42, -1, 52, .87, 63, -.8, 71, .31, 78, 0, 87, .7, 97, 0)
    stand(p, .046 * lift - .018 * load, -.031, .752 - .052 * load + .012 * lift,
          (3 * load, -2 * lift, 6 * lift))
    upper(p, (3 + 6 * load - 5 * lift, 8 * lift + 2 * wag, glance * .39),
          (nod, 8 * lift - 3 * wag, glance), (-3 * lift, 13 * lift + 3 * wag))
    relaxed(p)
    arm(p, 1, "L_", -5 - 16 * lift, 13 + 13 * lift, 18)
    # Bring the elbow around the brim. Sweep the entire knob to read at roof distance.
    lateral, height, forward = cue(t, (0, .31, .70, .056), (12, .375, .769, .0),
                                   (19, .613, 1.108, .085), (28, .436, 1.654, .181),
                                   (35, .43, 1.613, .229), (63, .462, 1.597, .238),
                                   (71, .45, 1.552, .244), (82, .567, 1.216, .166),
                                   (88, .411, 1.439, .235), (98, .463, .868, .135),
                                   (108, .316, .697, .037))
    hold(p, -1, "R_", (-lateral + .143 * wag, forward, height + .038 * wag),
         (-1, .41, -.27), beat(t, 3, 16, 95, 108))


def point(p, t):
    aim = ease(t, 0, 0, 9, -.06, 18, -.12, 31, 1, 36, .86, 46, .94, 60, .91, 67, 1, 83, -.06, 92, 0)
    check = beat(t, 40, 46, 50, 58)
    eye = ease(t, 0, 0, 9, 36, 16, 32, 38, 34, 45, -8, 49, -10, 58, 31, 73, 30, 85, 0)
    stand(p, .056 * aim, -.0346 + .084 * aim, .752 - .021 * aim, (2 * aim, 0, -9 * aim))
    upper(p, (3 + 9 * aim, 9 * aim, 17 * aim), (-6 * aim + 11 * check, -6 * aim, eye),
          (10 * aim, -4 * aim), (12 * aim, 0))
    relaxed(p)
    arm(p, -1, "R_", -9 - 28 * aim, 13 + 9 * aim, 14 + 19 * aim)
    reach = cue(t, (0, .296, .107, .709), (13, .264, .185, .91), (19, .218, .195, 1.147),
                (30, .67, .655, 1.444), (37, .65, .638, 1.399), (60, .649, .629, 1.385),
                (66, .692, .615, 1.413), (76, .384, .286, 1.12), (88, .298, .081, .757))
    hold(p, 1, "L_", reach, (.93, .41, -.72), beat(t, 4, 17, 74, 91))


def dodge(p, t, side):
    # Both soles keep their original share of the hit area. The shoulders do the dodging.
    sweep, turn_back, catch = cue(t, (0, 0, 0, 0), (4, -.095, -.04, 0), (12, .94, .89, .22),
                                 (16, 1, 1, .47), (21, .94, .76, .64), (29, .64, .21, 1),
                                 (37, -.24, -.36, .72), (45, -.13, -.15, .41),
                                 (52, .03, .04, .06), (58, 0, 0, 0))
    brace = beat(t, 2, 14, 21, 39)
    stick = beat(t, 20, 33, 48)
    sway = side * (.14 * sweep + .024 * brace)
    stand(p, sway, -.0346 - .039 * brace, .752 - .161 * brace - .046 * stick,
          (8 * brace, side * 4 * sweep, side * 13 * sweep))
    upper(p, (3 + 15 * brace + 4 * stick, side * (19 * sweep - 6 * stick), -side * 27 * turn_back),
          (2 * sweep + 6 * brace, side * (12 * sweep - 8 * turn_back), -side * 18 * turn_back),
          tuple((9 if s != side else -5) * brace for s, _ in SIDES))
    for s, q in SIDES:
        outer = s == side
        arm(p, s, q, -7 + 2 * s + (-26 if outer else 10) * brace,
            13 + (61 if outer else 49) * catch + 12 * brace, 16 + 1.5 * s + 9 * catch)
        if not outer:
            protect = beat(t, 2, 13, 20, 35)
            target = (-side * .011, .372, 1.25 - .038 * brace)
            hold(p, s, q, target, (s * .58, .20, -.86), protect)


def leap(p, t, victory=False):
    # Motor stays on the pavement. The arc between toe-off and first contact is ballistic.
    load = beat(t, 0, 9, 15)
    wind = beat(t, 0, 8, 23)
    hit = beat(t, 43, 49, 56)
    proud = (beat(t, 53, 61, 70, 86) if victory else 0)
    tuck = beat(t, 14, 29, 43)
    wings = ease(t, 0, 0, 9, -.09, 17, .46, 26, 1, 35, .91, 47, .54 if victory else .35,
                 56, .37 if victory else .06, 62, .31 if victory else 0, 71, .35, 86, 0)
    if not victory:
        wings *= 1 - rise(t, 56, 62)
    height = sample(t, [(0, .752), (9, .561), (15, .823, .038), (45, .806, -.041),
                        (49, .584), (56, .767), (62, .752)])
    if 15 <= t <= 45:
        u = (t - 15) / 30
        height += 4 * u * (1 - u) * (.030 if victory else .0)
    feet = []
    for s, q in SIDES:
        lag = t + s * (1.3 if victory else .9) * tuck
        push = ease(lag, 0, 0, 11, 0, 15, 24, 21, 34, 30, 12 + s * 9,
                    38, 21, 45, 17, 48, 0)
        air = (max(0, height - .816) + (.116 + .026 * s) * tuck)
        out = (.108 if victory else .021) * tuck
        advance = (.128 * s - (.126 if victory else .008)) * tuck
        feet.append(ankle(p, s, q, advance, air, push, out, tuck * (12 if victory else 5)))
    wobble = ease(t, 0, 0, 18, 0, 30, 1, 41, .5, 49, -.77, 54, .32, 62, 0)
    stand(p, .017 * wobble, -.0346 - .045 * (load + hit), height - .008 * proud,
          (7 * (load + hit), 3 * wobble, (14 if victory else 4) * wobble), feet)
    lag = ease(t, 0, 0, 11, 15, 20, -14, 30, -10, 43, 9, 51, 15, 57, -6, 62, 0)
    upper(p, (3 + 22 * load + 15 * hit - 12 * tuck - 11 * proud, 6 * wobble + 3 * proud,
              -wobble * (14 if victory else 4) + 10 * proud),
          (lag - 5 * proud, -5 * wobble + 7 * proud, 4 * wobble - 10 * proud),
          14 * wings - 7 * load + 7 * hit)
    for s, q in SIDES:
        arc = beat(t, 6 + s, 24 + s, 35 + s, 54 + s)
        if victory:
            arm(p, s, q, -7 + 2 * s - 31 * wind + (.2 * s + .7) * 23 * arc,
                13 + 115 * wings + 5 * s * tuck + 14 * hit + 5 * wind, 16 + 1.5 * s - 10 * arc + 28 * proud)
            hold(p, s, q, (s * .239, .122, .963), (s * .9, .31, -.33), proud)
        else:
            arm(p, s, q, -7 + 2 * s - 36 * wind + 84 * arc + 8 * s * tuck - 21 * hit,
                13 + 29 * wings + 32 * hit, 16 + 1.5 * s + 28 * arc - 6 * hit, 4 * arc)
