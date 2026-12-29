"""Staging helpers. X points to the actor's left. Targets use (left, forward, height)."""

from math import exp, sqrt

from mathutils import Matrix, Vector as V

from moves import SIDES, sample, solve_leg, turn, x, y, z


def ease(t, *knots):
    return sample(t, list(zip(knots[0::2], knots[1::2])))


def cue(t, *poses):
    """Cubic chart for a vector, with no angular overshoot at held keys."""
    return tuple(sample(t, [(p[0], p[i]) for p in poses]) for i in range(1, len(poses[0])))


def rise(t, start, end):
    return ease(t, start, 0, end, 1)


def beat(t, a, b, c, d=None):
    if d is None:
        return ease(t, a, 0, b, 1, c, 0)
    return ease(t, a, 0, b, 1, c, 1, d, 0)


def pt(left, forward, height):
    return V((left, -forward, height))


def ankle(p, side, prefix, advance=0, lift=0, pitch=0, spread=0, yaw=0):
    """Roll around an actual contact edge, not the centre of the ankle."""
    home = p.rest[prefix + "Foot"]
    pivot = V((home.x, -.169 if pitch > 0 else .131, 0))
    rot = z(side * yaw) @ x(pitch)
    return (pivot + rot @ (home - pivot) + pt(side * spread, advance, lift), rot)


def stand(p, sway=0, forward=-.0346, height=.752, pelvis=(0, 0, 0), feet=None):
    """Keep both leg chains reachable, including asymmetric lean and compression."""
    root = pt(.0034 + sway, forward, height)
    rot = turn(*pelvis)
    if feet is None:
        feet = [ankle(p, s, q) for s, q in SIDES]
    ceiling = 99
    for (_, q), (target, _) in zip(SIDES, feet):
        pivot = rot @ (p.rest[q + "Thigh"] - p.rest["Hip"])
        high = (p.rest[q + "Calf"] - p.rest[q + "Thigh"]).length
        low = (p.rest[q + "Foot"] - p.rest[q + "Calf"]).length
        delta = target - root - pivot
        room = (high + low - .002) ** 2 - delta.x ** 2 - delta.y ** 2
        if room < 0:
            raise ValueError(f"{q} foot beyond full stride")
        ceiling = min(ceiling, target.z + sqrt(room) - pivot.z)
    root.z = soft_limit(height, ceiling, .018)
    p.set("Hip", rot, root)
    for (s, q), foot in zip(SIDES, feet):
        solve_leg(p, q, s, *foot)


def upper(p, chest=(3, 0, 0), head=(0, 0, 0), shrug=0, reach=0):
    hips = p.rot["Hip"]
    mid = turn(*chest)
    p.set("Waist", hips.slerp(mid, .34))
    p.set("Spine01", hips.slerp(mid, .74))
    p.set("Spine02", mid)
    p.set("Head", turn(*head))
    for j, (s, q) in enumerate(SIDES):
        lift = shrug[j] if isinstance(shrug, tuple) else shrug
        twist = reach[j] if isinstance(reach, tuple) else reach
        p.set(q + "Clavicle", mid @ z(-s * twist) @ y(-s * lift))


def arm(p, s, q, swing=-7, spread=13, curl=15, cross=0, blend=1):
    """Round wooden fists follow the forearm. No finger or wrist retargeting."""
    a = z(-s * cross) @ x(-swing) @ y(s * (90 - spread))
    b = a @ z(-s * curl)
    for joint, v in (("Upperarm", a), ("Forearm", b), ("Hand", b)):
        name = q + joint
        p.set(name, p.rot[name].slerp(v, blend) if blend < 1 and name in p.rot else v)


def axes(first, second):
    a = first.normalized()
    c = a.cross(second).normalized()
    return Matrix((a, c.cross(a), c)).transposed().to_quaternion()


def soft_limit(value, limit, softness):
    # A rigid chain snapping into full extension makes the elbow or knee pop.
    start = limit - softness
    return value if value <= start else limit - softness * exp((start - value) / softness)


def hold(p, s, q, contact, pole=None, influence=1, wrist=False):
    """Analytic reach to the centre of the painted knob, with an explicit elbow plane."""
    if influence <= 0:
        return
    a, b, c = [q + j for j in ("Upperarm", "Forearm", "Hand")]
    shoulder = p.head(a)
    up = p.rest[b] - p.rest[a]
    low = p.rest[c] - p.rest[b]
    # The painted hand centre is 38 mm beyond the wrist along the forearm.
    if not wrist:
        low += V((s * .038, -.001, -.0007))
    toward = pt(*contact) - shoulder
    d = max(abs(low.length - up.length) + .008, soft_limit(toward.length, up.length + low.length - .001, .042))
    toward.normalize()
    pole = V(pole or (s * .61, .52, -.93))
    side = toward.cross(pole)
    if side.length < .0001:
        raise ArithmeticError("Elbow pole parallel to target")
    elbow = side.normalized().cross(toward)
    projection = (d * d + up.length_squared - low.length_squared) / (2 * d)
    height = sqrt(max(0, up.length_squared - projection * projection))
    first = toward * projection + elbow * height
    second = toward * d - first
    rot = axes(first, second) @ axes(up, V((0, -1, 0))).inverted()
    lower = (rot @ low).rotation_difference(second) @ rot
    for name, value in ((a, rot), (b, lower), (c, lower)):
        p.set(name, p.rotation(name).slerp(value, influence))


def relaxed(p, energy=0):
    for s, q in SIDES:
        arm(p, s, q, -7 + 2 * s + energy * .5, 13 + energy * .3, 16 + 1.5 * s + energy)


def mix_pose(p, first, second, w):
    for name, v in first.rot.items():
        loc = first.head(name).lerp(second.head(name), w) if name in first.pos or name in second.pos else None
        p.set(name, v.slerp(second.rotation(name), w), loc)
