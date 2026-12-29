"""Market performances. The published object times are not shifted by anticipation."""

from math import cos, sin, tau

from moves import SIDES, x, y, z
from physical import ankle, arm, beat, cue, ease, hold, pt, relaxed, rise, stand, upper


def read(p, t):
    # The outer edge of the shallow V is 265.5 mm from the fold.
    # The eyelids are paint, so let the nose and the angle of the sheet do the reading.
    a = tau * t / 228
    peek = ease(t, 0, 0, 86, 0, 94, -.075, 111, 1, 119, .89, 140, .92, 161, -.06, 174, 0)
    sway = .022 * sin(a) + .007 * sin(2 * a)
    stand(p, sway, -.024, .758 - .005 * (1 - cos(2 * a)), (2, -2.0 * sin(a), -2 * sin(a)))
    pitch, eye = cue(t, (0, 23, -10), (10, 23, -10), (26, 24.5, 6), (30, 25, 7),
                     (36, 27, -6), (39, 27, -6), (55, 27.3, 10), (60, 27, 11),
                     (66, 26, -8), (76, 26, -5), (91, 28, 4), (97, 28, 4),
                     (105, -4, 17), (112, -.5, 20), (127, 0, 19), (136, -1, 11),
                     (151, 24, 0), (159, 27, 5), (168, 25, -9), (184, 27, 10),
                     (196, 27, 11), (202, 25, -7), (218, 23, -10), (228, 23, -10))
    rustle = ease(t, 0, 0, 50, 0, 58, 1, 64, -.6, 70, .28, 77, 0, 165, 0, 174, .74, 180, -.27, 187, 0)
    upper(p, (6 - 4.5 * peek + .7 * sin(2 * a), 1.7 * sin(a), 2 * sin(a) + 4 * peek),
          (pitch, 2.4 * cos(a) - 6 * peek, eye), (1 + rustle, 1 - rustle), 3)
    level = 1.095 - .113 * peek + .008 * sin(2 * a) + .014 * rustle
    for s, q in SIDES:
        roll = .009 * sin(a) + .006 * rustle + .008 * peek
        hold(p, s, q, (s * .339 + .015 * sin(a), .417 - .024 * peek + .004 * s * rustle,
                       level + s * roll), (s * .49, .19, -1))


def purchase(p, t):
    lean = ease(t, 0, 0, 15, -.15, 25, .02, 45, 1, 54, .99, 65, .78, 82, .05, 96, -.2, 118, 0)
    heft = ease(t, 0, 0, 55, 0, 65, .55, 74, 1, 83, .67, 94, .94, 113, 0)
    stand(p, .028 * lean - .015 * heft, -.0346 + .081 * lean, .752 - .024 * lean,
          (4 * lean, -2 * lean, -5 * lean))
    pitch, look = cue(t, (0, 0, 0), (8, -8, 3), (15, -5, 3), (24, 18, 12), (45, 24, 13),
                      (57, 25, 12), (73, 21, 17), (87, 30, 27), (100, 4, 19), (111, -4, -5), (126, 0, 0))
    upper(p, (3 + 14 * lean - 4 * heft, 5 * lean, -13 * lean + 8 * heft),
          (pitch, -5 * lean + 7 * heft, look), (6 * lean + 4 * heft, -3 * lean), (11 * lean, 0))
    relaxed(p)
    # Shoulder leads. A brief hesitation above the counter before the weight drops into the palm.
    # The existing driver gently redirects the hand to a fixed target. Align its ray
    # at full extension so the runtime correction remains small.
    wrist = cue(t, (0, .325, .102, .691), (14, .28, .152, .825), (24, .217, .235, 1.01),
                (34, .163, .40, 1.118), (44, .145, .526, 1.121), (52, .143, .555, 1.104),
                (57, .146, .558, 1.113), (65, .151, .508, 1.121), (76, .25, .328, 1.202),
                (84, .313, .273, 1.062), (102, .365, .158, .776), (119, .337, .077, .652))
    hold(p, 1, "L_", wrist, (.65, .24, -1), beat(t, 3, 21, 99, 126), wrist=True)
    arm(p, -1, "R_", -9 - 18 * lean + 6 * heft, 13 + 13 * lean, 14 + 12 * heft)


def post(p, t):
    reach = ease(t, 0, 0, 12, 0, 25, -.2, 49, .82, 61, 1, 69, .91, 77, 1, 85, .72, 96, -.06, 108, 0)
    stretch = beat(t, 29, 59, 76, 97)
    heels = [ankle(p, s, q, pitch=(19 - s * 3) * stretch) for s, q in SIDES]
    stand(p, -.035 * reach, -.034 + .068 * reach, .752 + .055 * stretch,
          (4 * reach, 2 * reach, 4 * reach), heels)
    pitch, glance = cue(t, (0, 4, -5), (13, 26, -16), (23, 24, -16), (32, -7, 0), (40, -5, -4),
                        (62, -6, -6), (75, -9, -5), (86, -6, -3), (93, 1, 3), (108, 0, 0))
    upper(p, (3 + 2 * reach, 6 * reach, 12 * reach), (pitch, -11 * beat(t, 12, 27, 44, 66), glance),
          (-3 * reach, 18 * reach), (0, 8 * reach))
    relaxed(p)
    wrist = cue(t, (0, -.301, .173, .775), (13, -.194, .285, 1.017), (21, -.183, .29, 1.055),
                (27, -.216, .244, 1.07), (38, -.189, .283, 1.208), (47, -.153, .352, 1.317),
                (59, -.127, .415, 1.392), (64, -.126, .426, 1.399), (69, -.119, .434, 1.415),
                (76, -.096, .445, 1.444), (81, -.092, .436, 1.445), (87, -.178, .346, 1.294),
                (97, -.294, .171, .829), (106, -.342, .107, .707))
    hold(p, -1, "R_", wrist, (-.55, .28, -.9), beat(t, -6, 12, 88, 108), wrist=True)
    arm(p, 1, "L_", -5 - 24 * reach, 13 + 14 * reach, 18 + 5 * reach)


def seat(p, t, action):
    # The middle of the bench is 0.610 m high. Rivets at 0.612 m sit outside the central seat.
    getting_up = action == "StandUp"
    lowering = action == "SitDown"
    feeding = action == "Feed"
    f = t if lowering else 66 - t * 66 / 64 if getting_up else 66
    load = rise(f, 12, 45)
    brace = beat(f, 7, 21, 30, 50)
    weight = rise(f, 28, 45)
    back, height = cue(f, (0, .0346, .752), (12, .016, .735), (21, -.055, .620), (25, -.012, .712),
                       (28, .054, .826), (31, .13, .907), (35, .248, .946), (39, .309, .904),
                       (45, .342, .812), (49, .344, .824), (55, .342, .812), (66, .342, .812))
    a = tau * t / 228 if action == "Seated" else 0
    shift = sin(a)
    flick = wind = scoop = linger = 0
    if feeding:
        for i, strike in enumerate([57, 144, 235.2]):
            amount = (.72, 1, .84)[i]
            flick += beat(t, strike - 13, strike + 3, strike + 29) * amount
            wind += beat(t, strike - 30, strike - 12, strike - 2) * amount
            scoop += beat(t, strike - 46, strike - 30, strike - 17, strike + 9)
            linger += beat(t, strike - 33, strike - 23, strike + 16, strike + 41)
    feet = []
    for s, q in SIDES:
        lag = f - (1 if s < 0 else 0) * beat(f, 22, 32, 54)
        advance, lift, angle = cue(lag, (0, 0, 0, 0), (20, 0, 0, 0), (24, 0, 0, 8),
                                   (27, .01, .068, 14), (31, .055, .218, -3), (36, .12, .334, -12),
                                   (43, .108, .326, -7), (49, .054, .303, 11),
                                   (56, .044, .303, 13), (66, .064, .304, 8))
        swing = sin(a * (2 if s == 1 else 3)) * (.043 if s == 1 else .018)
        swing += .022 * s * flick
        # The ankle travels on a short arc below the knee.
        ankle_f = advance + weight * (.016 * s + swing)
        angle += weight * (s * 2 - swing * 85)
        loc = p.rest[q + "Foot"] + pt(s * .015 * load, ankle_f, lift + weight * (.016 + s * .004 + .14 * swing))
        rolled, rot = ankle(p, s, q, advance, lift, angle, .015 * load)
        feet.append((rolled.lerp(loc, rise(lag, 24, 33)), rot))
    stand(p, -.01 * brace, -back, height, (8 * brace, 0, 0), feet)
    if feeding:
        nod = 8 * flick + 14 * wind + 14 * linger
        look = ease(t, 0, 0, 18, -21, 41, -16, 63, -13, 94, 13, 124, -13,
                    151, 8, 186, -8, 211, -17, 246, 17, 280, 0)
        chest = (3 + 8 * wind + 14 * flick, -3 * scoop, -9 * wind + 16 * flick)
        head = (2 + nod, 4 * wind - 6 * flick, look)
    elif lowering or getting_up:
        glance = beat(f, 0, 12, 26) * (0 if getting_up else 1)
        bend = ease(f, 0, 0, 16, 14, 22, 24, 34, 3, 41, 5, 48, 16, 54, -3, 66, 0)
        if getting_up:
            bend += 19 * beat(f, 30, 48, 64)
        chest = (3 + bend, 3 * brace, -18 * glance)
        head = (bend * .45 + 17 * glance + 2 * weight, 5 * glance, -52 * glance)
    else:
        look = ease(t, 0, 0, 15, 0, 27, 22, 62, 24, 75, 4, 93, 5, 110, -33, 150, -30, 162, -41, 183, -12, 214, 0)
        chest = (3 + 2 * sin(2 * a), 3 * shift, .30 * look)
        head = (2 + 5 * sin(2 * a), 6 * shift, look)
    upper(p, chest, head, -2 * weight + 7 * brace)
    relaxed(p)
    for s, q in SIDES:
        rest = (s * .217, -.09, .937 + .008 * s * shift)
        pose = (s * .345, .224, 1.027)
        hands = [u + (v - u) * brace for u, v in zip(rest, pose)]
        hold(p, s, q, hands, (s * .79, .41, -.43), rise(f, 8, 26))
    if feeding:
        hold(p, 1, "L_", (.107, .056, .993 + .013 * wind), (.94, .36, -.78), linger)
        # Three different arcs, including a final empty-palm shake.
        hand = cue(t, (0, -.217, -.09, .937), (20, -.104, .053, 1.03), (31, -.048, .057, 1.053),
                   (43, -.317, -.026, .940), (52, -.334, .169, 1.104), (57, -.276, .244, 1.249),
                   (61, -.212, .231, 1.322), (82, -.30, .047, .948), (97, -.27, -.01, .94),
                   (115, -.048, .065, 1.031), (132, -.398, -.085, .909), (139, -.248, .197, 1.09),
                   (144, -.108, .248, 1.304), (150, -.024, .248, 1.40), (177, -.246, .086, 1.033),
                   (198, -.053, .061, 1.064), (209, -.042, .07, 1.047), (221, -.294, -.05, .972),
                   (230, -.27, .146, 1.097), (235.2, -.059, .271, 1.246), (241, -.04, .257, 1.371),
                   (250, -.144, .231, 1.212), (256, -.163, .245, 1.257), (276, -.335, .007, .939),
                   (300, -.217, -.09, .937))
        hold(p, -1, "R_", hand, (-.79, .33, -.55))
    # Plant the shorts on the bevel and slat after the hop. The earlier ankle
    # targets already include the kick, so translate the complete pose as a unit.
    p.pos["Hip"].z -= .0069 * rise(f, 37, 46)
