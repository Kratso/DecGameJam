"""Detached three-seat speech checks. Keep only status, counts and levels."""
from pathlib import Path
import re
import shutil
import subprocess
import tempfile


def install(checkout, runtime):
    """Supply stable accounts in the host roster of the loopback fixture only."""
    for name in ("VoiceCheck.cs", "VoiceCheck.cs.meta"):
        shutil.copyfile(checkout / "tools" / "steam_playtest" / name, checkout / runtime / name)
    # The last seat leaves, then rejoins last with a new connection number.
    # No account data comes from a guest. Normal builds never copy this fixture.
    for file, before, after in (
        ("Multiplayer/PlazaRoom.cs", "SteamId = session.SteamId(id)",
         "SteamId = PlazaCheck.SyntheticLobby ? 100UL + (ulong)Count : session.SteamId(id)"),
        ("Voice/ProximityVoice.cs", "mutedPeers.Join(session.Steam.Id);",
         "mutedPeers.Join(PlazaCheck.SyntheticLobby ? 57UL : session.Steam.Id);"),
    ):
        path = checkout / runtime / file
        source = path.read_text(encoding="utf-8")
        if source.count(before) != 1:
            raise SystemExit(f"Review the synthetic roster against {file} before building.")
        path.write_text(source.replace(before, after), encoding="utf-8")


# Applied gain in thousandths for each roster seat. Silence requires no source.
LEVELS = {
    "range": (0, 1000, 0),        # 2 and 19 m
    "height": (533, 0, 533),      # 10 m above and 10 m along the street
    "all": (0, 0, 1000),          # first guest muted all incoming speech
    "listen": (1000, 933, 0),     # 2 and 4 m
    "before": (1000, 1000, 0),
    "muted": (0, 0, 0),
    "redraw": (0, 1000, 0),
    "incoming": (0, 1000, 0),     # reconnecting listener kept their own mute
    "outgoing": (0, 0, 0),        # other listeners still mute the returning guest
    "reply": (0, 1000, 1000),
    "open": (1000, 1000, 0),
}


def compare(logs):
    if len(logs) != 3:
        raise ValueError("Expected three local players")
    seats = set()
    observations = 0
    worst = 0
    for process, log in enumerate(logs):
        rows = [line.split() for line in log.splitlines() if line.startswith("SPEECH ")]
        if (len(rows) != len(LEVELS) + 1 or rows[-1] != ["SPEECH", "stopped"] or
                log.splitlines().count("PLAZA invalid voice silent") != 1):
            raise ValueError("Missing or repeated speech checks")
        seat = None
        for row, (stage, levels) in zip(rows, LEVELS.items()):
            if len(row) != 6 or row[1] != stage:
                raise ValueError(f"Expected {stage} level report")
            slot, count, low, high = map(int, row[2:])
            if slot not in range(3) or (seat is not None and slot != seat) or (slot == 0) != (process == 0):
                raise ValueError("Unexpected speech seat")
            seat = slot
            expected = levels[slot]
            if not expected:
                if count or low or high:
                    raise ValueError(f"Unexpected playback during {stage}")
                continue
            if count < 3 or not 0 < low <= high <= 1000:
                raise ValueError(f"Insufficient playback during {stage}")
            observations += count
            worst = max(worst, abs(low - expected), abs(high - expected))
            if worst > 3:
                raise ValueError(f"Incorrect distance gain during {stage}")
        seats.add(seat)
    if seats != {0, 1, 2}:
        raise ValueError("Repeated speech seat")
    return {"draws": 3, "levels_checked": 3 * len(LEVELS),
            "audible_updates": observations, "max_gain_error_per_thousand": worst}


def without_codec(player, startup):
    """Exercise a second copy, leaving the queue's build intact."""
    if not any(player.parent.rglob("opus.dll")):
        raise ValueError("Missing codec in the original player")
    with tempfile.TemporaryDirectory(prefix="speech-no-codec-") as directory:
        base = Path(directory)
        copy = base / "player"
        shutil.copytree(player.parent, copy, ignore=shutil.ignore_patterns("opus.dll"))
        report = base / "status.log"
        cmd = [str(copy / player.name), "-batchmode", "-nographics", "-job-worker-count", "2",
               "-logFile", str(report), "-plazaCheck", str(base), "0", "1", "0", "127.0.0.1",
               "-withoutOpus"]
        result = subprocess.run(cmd, cwd=copy, startupinfo=startup, timeout=90)
        log = report.read_text(encoding="utf-8", errors="replace")
        if (result.returncode or "SPEECH codec off lobby solo" not in log.splitlines() or
                re.search(r"Exception:|\[Error\]|FAIL |Assertion failed", log)):
            raise ValueError("Voice guidance, lobby or solo failed with no codec")
