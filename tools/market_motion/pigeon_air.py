"""A carved, rigid pair of wings. The motor owns vertical travel, heading and bank."""

from math import cos, sin, tau

from birdrig import WINGS, breast, toe, tuck, wing
from moves import sample
from physical import beat, cue, ease, rise

REST_RUDDER = 3.8 * sin(.22 * 48)


def flap(t):
    # Fast pressure stroke with a reversed paddle on the longer return.
    f = t % 24
    return cue(f, (0, 158, -61, 0, 1), (2, 142, -69, 6, 1), (5, 87, -75, 17, .987),
               (8, 41, -69, 10, .943), (10, 36, -56, 1, .912), (13, 61, -32, -12, .77),
               (16, 97, -27, -17, .81), (21, 148, -40, 4, .967), (24, 158, -61, 0, 1))


def wing_mix(first, other, weight):
    return [a + weight * (b - a) for a, b in zip(first, other)]


def cruise(p, frame, name):
    marking = name == "MarkAir"
    turning = name.startswith("Bank")
    side = 1 if name == "BankLeft" else -1
    t = frame * 24 / 21 if marking else frame
    a = tau * t / 24
    gain = (1 - cos(a)) * .5
    later = sin(a)
    h = .142 + .027 * gain - .008 * later
    pitch = 25.8 - 7 * gain + 2.7 * later
    tail = 1 - 11 * gain + 6 * later
    look = roll = sign = check = yaw = 0
    if marking:
        check = ease(frame, 0, 0, 15, .55, 24, .61, 32, .19, 38, 1, 45, .94, 58, .36, 76, 0)
        look = ease(frame, 0, 0, 12, 9, 21, 8, 28, -.8, 54, -.8, 67, -4, 80, 0)
        tail += 11 * beat(frame, 31, 45, 59)
    if turning:
        roll = ease(frame, 0, 0, 9, .18, 19, .97, 28, .9, 42, .72, 53, -.16, 63, .02, 72, 0)
        sign = side * roll
        look = side * ease(t, 0, 0, 8, 21, 14, 19, 38, 11, 51, -4, 63, 0)
        yaw = 4 * sign
    body_roll = -.82 + 1.65 * later + sign * 5
    breast(p, (pitch + 5 * check, body_roll, yaw),
           (.004 * later + .008 * sign, -.0045 + .01 * gain, h - .009 * check),
           (9.3 - 5 * gain + 21 * check, body_roll * .25 - 8 * sign + check * 5, look),
           (tail, -9 * sign, REST_RUDDER + 5.2 * later - 18 * sign))
    for s, q in WINGS:
        ribbon = flap(t + .35 * s * gain)
        if turning:
            # At full lean the motor is already at 30 degrees. Counter with the vanes.
            foreshorten = s == side
            target = (64 if foreshorten else 117, -56 if foreshorten else -79,
                      -9 if foreshorten else 16, .78 if foreshorten else 1)
            ribbon = wing_mix(ribbon, target, beat(t, 6, 21, 38, 58) * .81)
        wing(p, s, q, *ribbon)
        tuck(p, s, q, 63.5 + 6 * gain + 3 * s * later + s * 7 * sign, .9 - .07 * gain)


def glide(p, t):
    a = tau * t / 144
    trim = ease(t, 0, 0, 21, -.29, 59, -.21, 81, .59, 97, .44, 115, .65, 138, 0)
    brake = beat(t, 105, 117, 129)
    breast(p, (28 + 1.97 * sin(a) - 5 * brake, 7 * trim, 2 * trim),
           (.006 * sin(a), .004 * cos(a), .139 + .006 * sin(a)),
           (9 + 1.9 * sin(a) + 6 * brake, -3 * trim, 8 * trim),
           (1 + 3 * sin(a) - 9 * brake, 4 * trim, -11 * trim))
    for s, q in WINGS:
        wing(p, s, q, 103 + s * 7 * trim + 2 * sin(a) + (13 + s * 6) * brake,
             -79 + s * trim * 3 + 15 * brake, 10 - 9 * brake, .98)
        tuck(p, s, q, 66 + 3 * sin(a) + 5 * brake)


def hover(p, frame):
    t = frame % 28
    a = tau * t / 28
    breast(p, (5 + 6 * cos(a + .3), 2 * sin(a), -2 * sin(a)),
           (.004 * sin(a), .013 * cos(a), .13 - .014 * cos(a + .4)),
           (8 + 4 * cos(a + .8), -1.5 * sin(a), 1.8 * sin(a)),
           (-19 + 8 * cos(a - .8), 0, 5 * sin(a)))
    for s, q in WINGS:
        f = (t + .36 * s) % 28
        vanes = cue(f, (0, 137, -49, -10, 1), (4, 118, -72, 14, 1),
                    (10, 54, -78, 35, .89), (12, 48, -63, 34, .82),
                    (18, 81, -23, -11, .77), (23, 121, -21, -25, .92),
                    (28, 137, -49, -10, 1))
        wing(p, s, q, *vanes)
        tuck(p, s, q, 24 + 9 * sin(a - .24 * s), .33 + .15 * cos(a))


def landing(p, t):
    tilt, h, reach, chin, tail = cue(t, (0, 25.8, .142, -.0045, 9.3, 1),
                                  (5, 10, .135, -.016, 21, -14), (11, -9, .104, -.022, 19, -20),
                                  (16, -14, .079, -.017, 8, -15), (22, -4, .007, .001, -4, -9),
                                  (27, 16, -.022, .017, 13, 5), (30, 13, -.017, .014, 17, 7),
                                  (37, -5, .003, -.003, -6, -6), (41, -4, .002, -.003, -7, -4),
                                  (47, 2, -.002, 0, 1, 3), (54, 0, 0, 0, 0, 0))
    bank = ease(t, 0, -.82, 8, 4, 20, -4, 29, 7, 37, -4, 46, 1, 54, 0)
    breast(p, (tilt, bank, 0), (.00126 * (bank + .82 * (1 - rise(t, 0, 7))), reach, h),
           (chin, bank * .25, 16 * beat(t, 32, 40, 44, 54)),
           (tail, 0, REST_RUDDER * (1 - rise(t, 0, 12)) - 11 * beat(t, 13, 27, 49)))
    for s, q in WINGS:
        w = t - (1 if s < 0 else 0) * beat(t, 0, 10, 45, 54)
        vanes = cue(w, (0, 158, -61, 0, 1), (5, 98, -76, 18, 1), (9, 68, -66, 12, .91),
                    (16, 137, -44, -15, 1), (19, 145, -52, -4, 1), (26, 76, -67, 16, .89),
                    (29, 63, -49, 12, .82), (36, 112, -46, 1, .87), (39, 101, -54, 0, .8),
                    (45, 21, -19, 0, .13), (49, 6, -5, 2, 0), (54, 0, 0, 0, 0))
        wing(p, s, q, *vanes)
        lag = t - (1 if s < 0 else 0) * beat(t, 0, 12, 21, 25)
        turn = ease(lag, 0, 63.5, 5, 50, 14, -19, 17, -15, 22, 0)
        close = .9 * (1 - rise(lag, 1, 15))
        tuck(p, s, q, turn, close)
        if lag > 11:
            step = "Leg" + q
            start = p.pos[step].copy()
            toe(p, s, q, 0, ease(lag, 11, .096, 16, .064, 22, 0), turn)
            p.pos[step] = start.lerp(p.pos[step], rise(lag, 11, 19))


def aim(p, t):
    # Air aiming only. On the ledge the original graph keeps Perch active until launch.
    a = tau * t / 84
    scan = sin(2 * a)
    gather = (1 - cos(a)) * .5
    breast(p, (35 + 4 * gather + scan, 2 * sin(a), .8 * scan),
           (.003 * sin(a), .012 + .009 * gather, .122 + .004 * scan - .01 * gather),
           (32 + 1.5 * scan, -.6 * sin(a), 0), (-4 - 9 * gather + 3 * scan, 0, 3 * sin(a)))
    for s, q in WINGS:
        wing(p, s, q, 104 - 11 * gather + 5 * scan + s * 4 * sin(a), -71 + 8 * gather,
             -12 - 6 * gather, .93)
        tuck(p, s, q, 71 + 4 * gather, .96)


def dive(p, t):
    # No extra delay before launching. The motor retimes the drive to its sweep.
    pitch, h, reach, nod, rudder = cue(t, (0, 35, .122, .012, 32, -4),
                                     (4, 43, .127, .029, 47, -13),
                                     (10, 58, .116, .042, 52, -18),
                                     (18, 68, .096, .043, 54, -6),
                                     (29, 65, .092, .039, 51, -3),
                                     (39, 67, .091, .043, 51, -2),
                                     (51, 67, .09, .044, 52, -2), (56, 67, .09, .044, 52, -2))
    side = ease(t, 0, 0, 10, -5, 23, 3.2, 35, -1.5, 51, 0)
    breast(p, (pitch, side, side * .6), (0, reach, h), (nod, side * .28, 0), (rudder, -side, side * -1.21))
    for s, q in WINGS:
        f = t - (1 if s < 0 else 0) * beat(t, 0, 7, 18, 28)
        vanes = cue(f, (0, 104, -71, -12, .93), (4, 137, -67, 3, 1),
                    (11, 64, -54, 6, .75), (17, 18, -19, 3, .15), (22, 6, -6, -2, .03),
                    (32, 11, -9, 0, .05), (48, 7, -6, -1, .04), (56, 7, -6, -1, .04))
        wing(p, s, q, *vanes)
        tuck(p, s, q, ease(f, 0, 71, 16, 94, 29, 89, 46, 92), .96)


def pull_up(p, t):
    pitch, h, reach, nod, rudder = cue(t, (0, 67, .09, .044, 52, -2),
                                      (5, 48, .083, .05, 29, -19), (11, 15, .091, .037, -8, -31),
                                      (17, -4, .159, .011, -19, -17), (25, -9, .189, -.021, -14, 14),
                                      (32, 14, .166, -.011, -4, 17), (43, 9, .178, -.015, -11, -11),
                                      (55, 24, .141, -.006, 9, 7), (69, 23, .153, -.004, 6, 3),
                                      (78, 25.8, .142, -.0045, 9.3, 1))
    roll = ease(t, 0, 0, 8, 8, 24, -12, 39, 7, 51, -4, 66, 0)
    frequency = tau * t / 24
    lift = (1 - cos(frequency)) * .5
    later = sin(frequency)
    fly = rise(t, 49, 77)
    bank = roll + (-.82 + 1.65 * later) * fly
    breast(p, (pitch + (-7 * lift + 2.7 * later) * fly, bank, -.45 * roll),
           (.00082 * roll + .004 * later * fly, reach + .01 * lift * fly,
            h + (.027 * lift - .008 * later) * fly),
           (nod - 5 * lift * fly, bank * .25, -1.25 * roll),
           (rudder + (-11 * lift + 6 * later) * fly, -roll, roll + (REST_RUDDER + 5.2 * later) * fly))
    for s, q in WINGS:
        f = t + s * beat(t, 0, 5, 24, 53) * .63
        stop = cue(f, (0, 7, -6, -1, .04), (4, 89, -47, -12, .91), (8, 146, -64, 13, 1),
                   (14, 65, -77, 16, .95), (18, 44, -58, 2, .86), (25, 137, -39, -11, 1),
                   (29, 148, -54, -4, .99), (36, 49, -77, 8, .955), (40, 54, -41, 0, .81),
                   (48, 137, -50, 0, 1), (56, 55, -66, 6, .91), (64, 97, -27, -17, .81))
        wing(p, s, q, *wing_mix(stop, flap(t + .35 * s * lift), rise(t, 45, 64)))
        leg = ease(t, 0, 92, 12, 67, 22, 24, 33, 56, 47, 42, 67, 63.5)
        tuck(p, s, q, leg + (6 * lift + 3 * s * later) * fly,
             .96 - .06 * fly - .07 * lift * fly - .49 * beat(t, 8, 22, 45))
