"""Direct the pigeon without animating its key, bill socket or locomotion root."""

from moves import takeoff
from birdrig import gait
from pigeon_air import aim, cruise, dive, glide, hover, landing, pull_up
from pigeon_ground import bounce, dazed, groom, peck, shake, watch


def pigeon(p, name, frame):
    if name == "TakeOff":
        takeoff(p, frame)
    elif name in ("Walk", "Run"):
        gait(p, frame, name == "Run")
    elif name in ("Idle", "Perch", "Scan", "Mark"):
        watch(p, frame, name)
    elif name in ("Fly", "MarkAir", "BankLeft", "BankRight"):
        cruise(p, frame, name)
    elif name in ("Ruffle", "WindUp"):
        shake(p, frame, name)
    elif name in ("Hop", "Celebrate"):
        bounce(p, frame, name)
    else:
        {"Glide": glide, "Hover": hover, "Land": landing, "Aim": aim, "Dive": dive, "PullUp": pull_up,
         "Stunned": dazed, "Peck": peck, "Preen": groom}[name](p, frame)
