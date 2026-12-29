"""Instrument the detached diagnostic player only. Leave the host's two gates intact."""


def install(path):
    source = path.read_text(encoding="utf-8")
    send = "DriveRpc(session.Street.Round, ++sent, NetworkManager.ServerTime.Tick,"
    gate = """if (!Accept(round, received, sequence, tick, 15) ||
                !ValidInput(direction, climb, target))
                return;"""
    observed = """bool accepted = Accept(round, received, sequence, tick, 15) &&
                ValidInput(direction, climb, target);
            ObserveDrive(round, sequence, tick, accepted);
            if (!accepted)
                return;"""
    if source.count(send) != 2 or source.count(gate) != 1:
        raise SystemExit("Review DriveRpc instrumentation against PlazaAvatar.cs before building.")
    source = source.replace(send, "DriveRpc(session.Street.Round, ++sent, DriveStamp(sent),")
    path.write_text(source.replace(gate, observed), encoding="utf-8")
