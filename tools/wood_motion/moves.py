"""Original pose charts for the wooden figures. Metres, Z up, forward along -Y."""

from math import cos, radians, sin, sqrt, tau

from mathutils import Quaternion as Q
from mathutils import Vector as V

FPS = 60
WALK = 64
TAKEOFF = 48
PACE = 0.93
SIDES = ((1, "L_"), (-1, "R_"))


def x(a):
    return Q((1, 0, 0), radians(a))


def y(a):
    return Q((0, 1, 0), radians(a))


def z(a):
    return Q((0, 0, 1), radians(a))


def turn(pitch, lean, yaw):
    return z(yaw) @ y(lean) @ x(pitch)


def sample(t, keys):
    """Shape-preserving cubic. An optional third entry sets the slope per frame."""
    def slope(i):
        if len(keys[i]) == 3:
            return keys[i][2]
        if i == 0 or i == len(keys) - 1:
            return 0
        f, v = keys[i][:2]
        a = (v - keys[i - 1][1]) / (f - keys[i - 1][0])
        b = (keys[i + 1][1] - v) / (keys[i + 1][0] - f)
        return 2 * a * b / (a + b) if a * b > 0 else 0

    if t <= keys[0][0]:
        return keys[0][1]
    for i, key in enumerate(keys[1:]):
        if t <= key[0]:
            f, v = keys[i][:2]
            length = key[0] - f
            u = (t - f) / length
            return (
                v + (key[1] - v) * u * u * (3 - 2 * u)
                + length * u * (1 - u) * ((1 - u) * slope(i) - u * slope(i + 1))
            )
    return keys[-1][1]


def shoe(f, side, home):
    """Rotate about the heel then the toe. Keep the sole planted between rolls."""
    pace = PACE / FPS
    start = -0.258
    lift = 0
    outside = 0
    if f <= 37:
        along = start + pace * f
        angle = sample(f, [(0, -12, 1.8), (2, -6.5), (5, 0), (25, 0),
                           (29, 2), (32, 7), (35, 23), (37, 31, 2.4)])
    else:
        along = sample(f, [(37, start + pace * 37, pace), (39, 0.333),
                           (44, 0.236), (49, 0.023), (55, -0.194),
                           (60, -0.288), (64, start, pace)])
        angle = sample(f, [(37, 31, 2.4), (40, 35), (45, 22), (49, 3),
                           (53, -8), (60, -16), (64, -12, 1.8)])
        lift = sample(f, [(37, 0), (39, .012), (43, .047), (48, .062),
                          (54, .055), (60, .027), (64, 0)])
        outside = sample(f, [(37, 0), (47, .015), (54, .011), (64, 0)])
    # Unweight the rear shoe when the opposite heel arrives. The earlier costume
    # has a longer toe than the painted shoe, so it needs extra roll clearance.
    lift += sample(f, [(0, 0), (31, 0), (32, .0006), (33, .0045),
                       (35, .0138), (37, .018), (40, .015), (47, 0)])
    # Pivot along the bottom rim of the painted shoe, measured in the bind pose.
    # In air, smooth the handoff between the two rolling contact points.
    toe = 1 - sample(f, [(43, 0), (55, 1)]) if f > 37 else float(f >= 15)
    pivot = V((home.x, .131 - toe * .300, 0))
    rot = x(angle)
    return pivot + rot @ (home - pivot) + V((outside * side, along, lift)), rot


def solve_leg(pose, prefix, side, target, sole):
    """Analytic two-link leg with a mildly outward pole, fixed lengths and no stretch."""
    a, b, c = [prefix + n for n in ("Thigh", "Calf", "Foot")]
    hip = pose.head(a)
    up = pose.rest[b] - pose.rest[a]
    low = pose.rest[c] - pose.rest[b]
    forward = target - hip
    reach = forward.length
    if reach > up.length + low.length + 0.00005:
        raise ValueError(f"{prefix} leg overreach {reach - up.length - low.length:.5f} m")
    forward.normalize()
    pole = V((.105 * side, -1, 0))
    axis = forward.cross(pole).normalized()
    pole = axis.cross(forward).normalized()
    along = (up.length_squared - low.length_squared + reach * reach) / (2 * reach)
    knee = hip + forward * along + pole * sqrt(max(0, up.length_squared - along * along))
    pose.set(a, up.rotation_difference(knee - hip))
    pose.set(b, low.rotation_difference(target - knee))
    pose.set(c, sole)


def walk(pose, frame):
    t = frame % WALK
    a = tau * t / WALK
    step = t % 32
    # The body reaches its low point after the heel. Hold the high pose, then drop.
    height = sample(step, [(0, -.057, -.006), (5, -.083), (9, -.065),
                           (17, -.021), (21, -.016), (26, -.025), (32, -.057, -.006)])
    shift = .032 * sin(a - .17) + .0025 * sin(3 * a)
    hip = turn(1.7 + 1.1 * sin(2 * a - .7), -3.2 * sin(a + .1), -8.7 * cos(a - .10))
    pose.set("Hip", hip, pose.rest["Hip"] + V((shift, .005 * sin(2 * a), height)))
    for side, prefix in SIDES:
        f = (t if side == 1 else t + 32) % WALK
        solve_leg(pose, prefix, side, *shoe(f, side, pose.rest[prefix + "Foot"]))

    # Wind shoulders against the pelvis. Let the gaze arrive before the chin.
    lean = 4.5 + 2.6 * sin(2 * a - .35)
    chest = turn(lean, 3.4 * sin(a - .50), 8.5 * cos(a - .24))
    pose.set("Waist", hip.slerp(chest, .35))
    pose.set("Spine01", hip.slerp(chest, .75))
    pose.set("Spine02", chest)
    look = sample(t, [(0, -1.5), (6, -1.5), (16, 5), (24, 5.4),
                      (31, 2.2), (44, -.6), (54, -2.7), (64, -1.5)])
    pose.set("Head", turn(1.7 + 2.15 * sin(2 * a - 1.02), -2.7 * sin(a - .8), look))

    for side, prefix in SIDES:
        phase = a if side > 0 else a + tau / 2
        swing = cos(phase - .19)
        clavicle = chest @ y(-side * (2.1 + 1.8 * cos(phase - .4)))
        pose.set(prefix + "Clavicle", clavicle)
        # Keep the elbow hinge aligned with the plane of the arm swing.
        spread = 12.5 + 2.6 * cos(2 * phase - .4) + 1.2 * swing
        arm = z(3 * side * swing) @ x(6.7 + 26 * swing) @ y(side * (90 - spread))
        hinge = 14.5 - 8.7 * cos(phase - .57) + 3.3 * sin(phase - .31)
        forearm = arm @ z(-side * hinge)
        pose.set(prefix + "Upperarm", arm)
        pose.set(prefix + "Forearm", forearm)
        # A round knob has no wrist articulation. Keep the bind offset to avoid
        # a discontinuous wrist solve in the shared humanoid avatar.
        pose.set(prefix + "Hand", forearm)


def takeoff(pose, frame):
    t = frame
    pitch = sample(t, [(0, 0), (4, 10), (6, 8), (11, -7.5), (15, -3),
                       (20, 7), (26, 19), (33, 14), (39, 20), (45, 26), (48, 25.8)])
    bank = sample(t, [(0, 0), (5, 1.8), (14, -3), (22, 3.7),
                      (31, -2.4), (41, .5), (48, -.82)])
    aim = sample(t, [(0, 0), (4, -3), (10, .4), (19, 2.8), (29, -1.6), (46, 0)])
    body = turn(pitch, bank, aim)
    # Pose around the breast, not around the root on the pavement.
    height = sample(t, [(0, 0), (4, -.018), (6, -.013), (10, .02), (14, .090),
                        (18, .132), (25, .099), (28, .095), (35, .154),
                        (39, .157), (45, .139), (48, .142)])
    depth = sample(t, [(0, 0), (5, -.008), (12, .005), (18, -.009),
                       (28, -.016), (38, -.007), (48, .0045)])
    centre = V((0, -.01, .16))
    offset = centre - body @ centre + V((-.004 * sin(t / 48 * tau), depth, height))
    pose.set("Body", body, offset)

    # Brief independent glance, then the head leads into flight. A short neck stays short.
    nod = sample(t, [(0, 0), (2, -8), (5, -12), (9, -18), (14, -11),
                     (18, 1), (23, -2), (29, 8), (36, 2), (42, 4), (48, 9.3)])
    glance = sample(t, [(0, 0), (3, -6.5), (8, -.3), (14, 0), (23, 3),
                        (29, 2), (39, -1), (46, 0)])
    pose.set("Head", turn(nod, .25 * bank, glance))
    tail = sample(t, [(0, 0), (5, 13), (11, -12), (16, -24), (23, 13),
                      (29, 8), (35, -13), (43, 6), (48, 1)])
    pose.set("Tail", body @ turn(tail, 0, -aim + 3.8 * sin(.22 * t)))
    for side, name in ((1, "Left"), (-1, "Right")):
        w = t - (0 if side == 1 else .58) * sample(t, [(0, 0), (4, 1), (37, 1), (46, 0)])
        # Sweep the flat paddle clear of the belly before each downstroke.
        wing = "Wing" + name
        fold = sample(w, [(0, 0), (2, .08), (5, .76), (8, 1), (14, .96),
                          (20, .79), (26, 1), (33, .95), (39, .86), (46, 1)])
        stroke = sample(w, [(0, 0), (2, 12), (5, 106), (8, 155), (9, 154),
                            (12, 88), (15, 42), (17, 47), (21, 100),
                            (26, 148), (28, 146), (33, 50), (36, 43),
                            (40, 88), (45, 151), (47, 159), (48, 158)])
        twist = sample(w, [(0, 0), (2, -6), (5, -46), (8, -56), (13, -71),
                           (16, -69), (21, -32), (26, -45), (29, -60),
                           (34, -72), (39, -38), (44, -49), (48, -61)])
        feather = sample(w, [(0, 0), (3, 5), (7, 29), (10, 25), (14, 14),
                             (17, 5), (21, -16), (26, 22), (31, 16), (36, 8),
                             (40, -8), (45, 5), (48, 0)])
        bearing = y(-side * stroke) @ z(-side * feather) @ x(twist)
        pivot = pose.rest[wing] + V((-.033 * side * fold, .017 * fold, -.002 * fold))
        pose.set(wing, body @ bearing, offset + body @ pivot)

        # The second leg notices the launch late. Feet stay locked during the gather.
        leg = "Leg" + name
        u = t - (0 if side == 1 else 4) * sample(t, [(0, 0), (8, 0), (17, 1), (34, 1), (44, 0)])
        angle = sample(u, [(0, 0), (8, 0), (13, 11), (17, 7), (20, 12),
                           (25, 82), (28, 85), (33, 60), (38, 67), (48, 63.5)])
        tuck = sample(u, [(0, 0), (17, 0), (26, 1), (34, .78), (44, .9)])
        release = sample(u, [(0, 0), (8, 0), (10, 1)])
        joint = pose.rest[leg] + V((.002 * side, .0105, .008)) * tuck
        anchor = pose.rest[leg].lerp(offset + body @ joint, release)
        pose.set(leg, turn(angle, -side * 4 * tuck, side * 8 * tuck), anchor)
