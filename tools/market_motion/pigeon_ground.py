"""Ground and lookout gestures, designed to read from a chase camera or a roof."""

from math import cos, sin, tau

from birdrig import WINGS, breast, perched, toe, wing
from moves import x
from physical import beat, cue, ease, rise


def watch(p, t, action):
    if action == "Idle":
        a = tau * t / 252
        nod, roll, look = cue(t, (0, 0, 0, 0), (18, 1, 0, 0), (25, -5, -9, 44),
                              (30, -3, -7, 40), (58, -1, -8, 41), (66, 14, 17, 47),
                              (90, 16, 16, 49), (98, 3, 5, 14), (112, 3, 5, 12),
                              (126, 4, 4, 11), (132, 0, 2, -13), (163, -1, 1, -13),
                              (170, -10, -5, -35), (202, -8, -4, -33), (213, 1, -1, 1),
                              (219, 0, 0, 0), (252, 0, 0, 0))
        dip = beat(t, 56, 73, 92, 113)
        puff = beat(t, 156, 176, 200, 220)
        chest = (8 * dip - 4.7 * puff + 2 * sin(2 * a), 1.8 * sin(a), .155 * look)
        travel = (.005 * sin(a), .012 * dip, .0031 * sin(3 * a) - .009 * dip + .0045 * puff)
        tail = (-4 * sin(2 * a) - 6 * dip + 4 * puff, 0, -3 * sin(a) - .17 * look)
        loose = 5 * puff + 6 * beat(t, 211, 218, 234)
    elif action == "Perch":
        a = tau * t / 240
        nod, roll, look = cue(t, (0, 0, 0, 0), (19, -4, 6, 12), (31, -2, 5, 11),
                              (41, 28, -9, -23), (85, 32, -11, -22), (96, 45, -19, -6),
                              (113, 44, -18, -6), (126, 16, 5, 7), (134, 13, 6, 10),
                              (139, 14, 6, 10), (147, 2, 2, 54), (174, 4, 0, 55),
                              (187, -8, 10, 48), (215, -6, 10, 48), (229, 1, 0, -2), (240, 0, 0, 0))
        dip = beat(t, 34, 69, 108, 145)
        swell = beat(t, 140, 171, 209, 240)
        chest = (22 * dip - 7 * swell, 4.2 * sin(a), -10 * dip + 11 * swell)
        travel = (.009 * sin(a), .031 * dip, -.007 * dip + .004 * sin(2 * a))
        tail = (-8 * dip + 5.2 * sin(2 * a), -4 * sin(a), 12 * dip - 9 * swell)
        loose = 9 * beat(t, 76, 97, 111, 131)
    elif action == "Scan":
        nod, roll, look = cue(t, (0, 0, 0, 0), (5, 1, 1, -7), (15, 2, -7, 67),
                              (20, 1, -6, 61), (55, -3, -8, 62), (63, 3, -7, 68),
                              (78, 2, 3, -58), (82, 3, 2, -54), (101, 5, 1, -56),
                              (109, 16, -24, -45), (122, 18, -23, -44),
                              (135, -2, 4, 4), (143, 0, 0, 0), (150, 0, 0, 0))
        c = ease(t, 0, 0, 28, 1, 62, .96, 93, -1, 123, -.92, 148, 0)
        lean = beat(t, 98, 115, 123, 141)
        chest = (6 * lean, 3 * c, 14 * c)
        travel = (.01 * c, .017 * lean, -.008 * lean)
        tail = (-8 * lean, 0, -17 * c)
        loose = 2 * lean
    else:
        nod, roll, look = cue(t, (0, 0, 0, 0), (7, 5, -7, 9), (16, 6, -7, 8),
                              (21, -6, -4, 4), (27, 24, 0, 4), (30, 21, 0, 4),
                              (37, 1, 4, 4), (48, 3, 4, 3), (60, 0, 0, 0))
        c = ease(t, 0, 0, 20, -.41, 28, 1, 32, .91, 40, -.13, 55, 0)
        chest, travel = (12 * c, 0, 0), (0, .012 * c, -.012 * c)
        tail, loose = (-8 * beat(t, 21, 32, 45), 0, 0), 0
    breast(p, chest, travel, (nod, roll, look), tail)
    perched(p, loose, -.65 * loose)


def peck(p, t):
    # The bill advances by turning the whole pear over two planted feet.
    # The first peck tests the edge. The second peck takes the crumb, then a short gulp.
    pitch, advance, height, face, look = cue(
        t, (0, 0, 0, 0, 0, 0), (7, 16, .008, -.002, 41, 14), (11, 12, .005, 0, 33, 5),
        (16, 55, .017, -.009, 82, 1), (19, 77, .019, -.014, 103, 1),
        (21, 75, .019, -.014, 103, 1), (28, 22, .012, -.001, 46, -4),
        (34, 19, .013, 0, 43, -5), (37, 21, .013, 0, 40, -4),
        (43, 76, .019, -.016, 98, 0), (45, 80, .018, -.016, 102, 0),
        (47, 76, .018, -.015, 98, 0), (55, -7, -.003, .005, -16, 0),
        (59, -9, -.004, .004, -22, 1), (63, 3, 0, -.006, 7, 2),
        (68, 0, .002, .002, -2, 15), (76, 0, 0, 0, 0, 0))
    tilt = beat(t, 1, 7, 11, 16) - beat(t, 26, 34, 42)
    breast(p, (pitch, 2 * tilt, 0), (0, advance, height), (face, 12 * tilt, look),
           (-.25 * pitch, 0, -7 * tilt))
    perched(p, .13 * max(pitch, 0), -.12 * pitch)
    if "BeakLower" in p.rest:
        jaw = ease(t, 12, 0, 17, 5, 20, 0, 36, 0, 42, 16, 44, 10, 46, 0, 51, 0, 55, 6, 59, 0)
        p.set("BeakLower", p.rotation("Head") @ x(jaw))


def groom(p, t):
    display = beat(t, 9, 29, 82, 111)
    turn = beat(t, 5, 27, 81, 103)
    stroke = beat(t, 23, 35, 40, 50) + beat(t, 52, 65, 72, 81)
    assess = beat(t, 79, 91, 99, 110)
    shake = ease(t, 0, 0, 100, 0, 106, 1, 111, -.6, 116, .35, 125, 0)
    breast(p, (13 * turn - 4 * assess, 13 * turn, -11 * display),
           (.011 * turn, -.009 * display, .001 * turn),
           (7 * turn + 47 * stroke - 4 * assess,
            -12 * display + 5 * stroke, 100 * turn + 11 * stroke + 22 * shake),
           (6 * display, -7 * turn, -16 * display + 7 * shake))
    wing(p, 1, "Left", 19 * display + 3 * stroke + 8 * assess,
         -7 * display - 2 * stroke, -9 * display, .12 * display)
    wing(p, -1, "Right", 8 * display, -4 * display, 2 * display, .03 * display)
    for s, q in WINGS:
        toe(p, s, q)


def shake(p, t, action):
    if action == "Ruffle":
        def wobble(f):
            return ease(f, 0, 0, 11, -.41, 18, 1, 25, -.9, 32, .79, 38, -.56, 44, .44, 49, -.21, 57, 0)
        k = beat(t, 5, 18, 39, 61)
        a = wobble(t)
        breast(p, (8 * k, 7 * a, 11 * a), (.007 * a, .004 * k, -.016 * k + .009 * a * a),
               (-6 * k + 5 * a, 8 * wobble(t - 3), -13 * wobble(t - 2)),
               (-17 * beat(t, 38, 51, 65), 2 * a, 19 * wobble(t - 6)))
        for s, q in WINGS:
            pulse = k * (24 + 14 * s * wobble(t - 4 - s))
            wing(p, s, q, pulse, -pulse * .54, -3 * a, pulse * .003)
            toe(p, s, q)
    else:
        wind = beat(t, 7, 25, 30, 37) + .75 * beat(t, 41, 58, 64, 71)
        click = beat(t, 28, 37, 45) + beat(t, 64, 72, 81)
        chin, eye = cue(t, (0, 0, 0), (21, -9, -21), (36, 5, -17), (56, -6, 14),
                        (73, 12, 14), (79, 3, 10), (89, -12, 24), (112, -10, 24), (126, 0, 0))
        breast(p, (-9 * wind + 15 * click, -5 * wind, 8 * wind), (.004 * wind, .008 * click, -.014 * click),
               (chin, 8 * wind, eye), (7 * wind - 14 * click, -3 * click, -16 * wind))
        perched(p, 28 * wind + 9 * click, -16 * wind, 5 * wind, 6 * wind)


def bounce(p, t, action):
    joy = action == "Celebrate"
    start, end = (22, 50) if joy else (11, 31)
    u = max(0, min(1, (t - start) / (end - start)))
    jump = 4 * u * (1 - u)
    flight = jump * (.269 if joy else .137)
    load = beat(t, 3, start - 4, start + 1)
    land = beat(t, end - 1, end + 4, end + 13)
    puff = beat(t, 53, 65, 81, 96) if joy else 0
    clear = beat(t, start - 5, start + 6, end - 4, end + 11)
    wobble = sin(u * tau)
    breast(p, (11 * load - 11 * jump + 10 * land - 6 * puff, -7 * jump + 5 * land, 5 * wobble),
           (.011 * wobble, .009 * load, flight - .021 * load - .018 * land + .005 * puff),
           (8 * load - 16 * jump + 17 * land - 11 * puff, -7 * wobble + 12 * puff, -12 * puff),
           (-14 * wobble + 11 * land, 0, 6 * wobble))
    for s, q in WINGS:
        if joy:
            tr = t - (3 if s < 0 else 0) * rise(t, 43, 61)
            stroke = ease(tr, 0, 0, 6, 12, 14, 8, 24, 132, 29, 151, 41, 98, 50, 124,
                          58, 60, 67, 9, 73, 21 if s < 0 else 10, 78, 4, 87, 0)
            wing(p, s, q, stroke, -.46 * stroke, 8 * clear, min(1, stroke / 126))
        else:
            wing(p, s, q, 29 * clear + 6 * s * wobble, -17 * clear, 7 * clear, .09 * clear)
        toe(p, s, q, -.02 * jump, flight + .013 * jump, 19 * jump + 5 * s * wobble, .006 * jump, 7 * jump)


def dazed(p, t):
    # A two-beat winding down. Stay on the feet and recover before the three-second window closes.
    tilt, roll, yaw, sink = cue(t, (0, 0, 0, 0, 0), (6, -10, -12, 6, .008), (14, 19, 17, -8, -.021),
                               (21, 7, 9, -5, -.014), (28, 12, 14, -6, -.02),
                               (60, 11, 15, -6, -.023), (89, 15, 17, -9, -.026),
                               (110, 13, 16, -8, -.025), (119, 18, 19, -10, -.022),
                               (126, -11, -9, 6, .005), (132, 8, 5, -4, -.009),
                               (138, -3, -3, 0, .002), (149, 0, 0, 0, 0), (180, 0, 0, 0, 0))
    nod, eye, cant = cue(t, (0, 0, 0, 0), (8, -24, 19, -19), (17, 26, -8, 31),
                         (28, 12, -16, 25), (49, 18, -12, 23), (66, 23, 18, 32),
                         (83, 11, 22, 19), (112, 22, 5, 35), (120, 27, -4, 39),
                         (127, -16, 23, -22), (133, 6, -19, 11), (140, 0, 3, -4),
                         (147, 0, -2, 0), (159, 0, -2, 0), (167, -6, -21, 2), (180, 0, 0, 0))
    breast(p, (tilt, roll, yaw), (roll * .001, tilt * .00044, sink), (nod, cant, eye),
           (-tilt * .48, -roll, -yaw * 1.65))
    for s, q in WINGS:
        fan = ease(t, 0, 0, 8, 96, 17, 41, 24, 69, 33, 54, 91, 46, 118, 49,
                   126, 91, 134, 13, 140, 25, 148, 0)
        if s == 1:
            fan += 36 * beat(t, 10, 14, 122, 129)
        else:
            fan *= 1 - .89 * beat(t, 9, 26, 119, 132)
        wing(p, s, q, fan, -.39 * fan, 6 * sin(t / 5) * rise(t, 0, 12) * (1 - rise(t, 122, 147)), fan / 135)
        toe(p, s, q)
