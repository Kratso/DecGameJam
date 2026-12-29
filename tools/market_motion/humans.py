"""Shared animated actions for the wooden humans. Every chart starts at frame zero."""

from math import cos, sin, tau

from mathutils import Quaternion as Q, Vector as V

from moves import SIDES, turn, walk, x, y, z
from physical import ankle, arm, beat, cue, ease, hold, pt, relaxed, rise, stand, upper
from tumbles import hit, tumble
from airshow import airshow
from gestures import dodge, leap, point, run, wave
from errands import post, purchase, read, seat


def idle(p, t):
    a = tau * t / 312
    side = ease(t, 0, 0, 34, .15, 70, .91, 87, .84, 138, .87, 181, -.82, 193, -.78, 258, -.82, 300, 0)
    hitch = beat(t, 104, 119, 131)
    nod, gaze = cue(t, (0, 0, 0), (35, 2, 0), (53, -4, 17), (63, -3, 18), (86, -2, 17),
                    (109, 0, 11), (143, 3, 4), (169, 5, -4), (211, 2, -4), (219, -3, -23),
                    (230, -1, -22), (262, 1, -18), (289, 0, 0), (312, 0, 0))
    stand(p, .045 * side, -.0346 + .005 * sin(a * 2), .752 + .003 * sin(a * 3),
          (2 * sin(a), -2.6 * side, -4 * side))
    upper(p, (3 + 1.24 * sin(a * 3), 2 * side, 4 * side + 1.5 * sin(a)), (nod, -3 * side, gaze),
          (1.3 * sin(3 * a) + 7 * hitch, 1.2 * sin(3 * a)))
    for s, q in SIDES:
        arm(p, s, q, -7 + 2 * s + 2.8 * s * side, 13 + 1.7 * s * side, 16 + 1.5 * s + 3 * hitch)


def wait(p, t):
    lean = ease(t, 0, 0, 38, .2, 58, 1, 73, .94, 86, 1.07, 124, -.24, 140, -.14, 199, 0, 256, -.13, 288, 0)
    fold = beat(t, 114, 147, 245, 281)
    side = ease(t, 0, 0, 27, -.2, 54, -.97, 81, -1, 107, -.65, 143, .9, 187, .8, 226, .7, 263, .15, 288, 0)
    pitch, eye = cue(t, (0, 0, 0), (29, 1, 0), (43, -4, -23), (56, -10, -6), (83, -7, 5),
                     (94, -9, 5), (102, -7, -4), (115, 11, -4), (147, 8, 4),
                     (169, 3, 18), (184, 3, 16), (199, 20, 33), (225, 21, 33), (241, -3, 15), (277, 0, 0))
    stand(p, .067 * side, -.0346 + .051 * lean, .749 + .013 * lean,
          (4 * lean, -3 * side, -5 * side))
    upper(p, (3 + 8 * lean, 8 * side, 7 * side), (pitch, 9 * side, eye),
          (5 * lean + 2 * fold, 3 * lean + 4 * fold))
    relaxed(p)
    hold(p, 1, "L_", (.346, .102, .923), (1, .61, -.2), fold)
    hold(p, -1, "R_", (-.165, .283, 1.041), (-.86, .32, -.6), fold)


def window(p, t):
    left = ease(t, 0, 0, 28, .65, 47, .8, 83, .67, 117, -.88, 158, -.75, 186, .54, 199, .46, 236, 0)
    tip = beat(t, 14, 45, 80, 103)
    duck = beat(t, 99, 121, 164, 196)
    wonder = beat(t, 83, 127, 185, 218)
    pitch, gaze = cue(t, (0, 0, 0), (14, -5, 6), (30, -14, 28), (69, -11, 25), (83, -17, 26),
                      (96, 7, -13), (112, 22, -28), (148, 18, -28), (159, 24, -23),
                      (172, -9, 19), (189, -14, 27), (201, -11, 22), (225, .5, 0), (240, 0, 0))
    stand(p, .076 * left, -.035 + .084 * (tip + duck), .752 - .046 * duck,
          (3 * duck, -4 * left, -5 * left))
    upper(p, (3 + 8 * tip + 14 * duck, 7 * left, 11 * left), (pitch, 11 * left, gaze), 4 * wonder)
    relaxed(p)
    hold(p, -1, "R_", (-.128, .457, 1.157), (-.64, .02, -1), wonder)
    hold(p, 1, "L_", (.32, .289, 1.129), (.62, .4, -1), tip)


def outfit(p, t):
    # The coat belongs to the confirmed look. The motion itself never swaps a mesh.
    tug = beat(t, 16, 34, 51) + .77 * beat(t, 47, 58, 73) + .75 * beat(t, 134, 149, 161)
    cross = beat(t, 58, 79, 94, 119)
    adjust = beat(t, 88, 112, 120, 144)
    twist = ease(t, 0, 0, 33, -5, 42, 4, 57, -6, 79, 24, 94, -22, 111, 6, 126, -3, 160, 4, 180, 0)
    pitch, eye = cue(t, (0, 0, 0), (16, 18, 19), (34, 23, 9), (50, 20, -8), (62, 18, -8),
                     (83, 6, 18), (94, 5, -15), (105, -2, -5), (119, 9, -6), (126, -5, -1),
                     (141, 23, 11), (153, 27, -13), (166, -6, 8), (180, 0, 0))
    stand(p, -.0017 * twist, -.0346, .752 - .041 * cross - .012 * tug, (3 * tug, .14 * twist, -.32 * twist))
    upper(p, (3 + 9 * tug + 3 * cross, 4 * adjust, twist), (pitch, -5 * tug, eye),
          (6 * cross, 9 * adjust + 6 * cross), (9 * cross, 9 * cross))
    relaxed(p)
    for s, q in SIDES:
        level = .962 - .071 * tug + (.16 + .115 * s) * cross + .041 * s * beat(t, 56, 68, 98, 115)
        advance = .215 + .118 * cross + .030 * tug + .042 * beat(t, 54, 68, 109, 119)
        if s > 0:
            advance -= .063 * beat(t, 86, 98, 100, 106)
        dest = (s * (.145 - .233 * cross), advance, level)
        hold(p, s, q, dest, (s * .87, .54, -.46), beat(t, 5 + 6 * s, 29 + 4 * s, 150, 174 - s * 3))
    hold(p, -1, "R_", (-.32, .264, 1.642 - .077 * adjust), (-1, -.28, -.39), adjust)


def human(p, name, frame):
    t = frame
    if name == "Walk":
        walk(p, t)
    elif name in ("Fall", "Down", "GetUp"):
        tumble(p, t, name)
    elif name in ("Fly", "Land", "TakeOff"):
        airshow(p, t, name)
    elif name in ("Jump", "Celebrate"):
        leap(p, t, name == "Celebrate")
    elif name.startswith("Dodge"):
        dodge(p, t, 1 if name == "DodgeLeft" else -1)
    elif name in ("SitDown", "StandUp", "Feed", "Seated"):
        seat(p, t, name)
    else:
        {"Hit": hit, "Run": run, "Wave": wave, "Point": point, "ReadPaper": read, "PostLetter": post, "BuyPaper": purchase,
         "ChangeOutfit": outfit, "Wait": wait, "Idle": idle, "WindowShop": window}[name](p, t)
