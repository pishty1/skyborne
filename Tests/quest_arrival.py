"""Play the Spindle Quay ferry-book branch on an installed, USB-connected Quest."""

import argparse
import pathlib
import re
import subprocess
import sys
import tempfile
import time

from quest_startup import PACKAGE, VR


class Quest:
    def __init__(self, adb):
        self.command = [adb, "-d"]

    def run(self, *args, check=True):
        result = subprocess.run([*self.command, *args], capture_output=True, text=True, timeout=30)
        if check and result.returncode:
            raise RuntimeError(result.stderr.strip() or f"adb {' '.join(args)} exited {result.returncode}.")
        return result.stdout.strip()

    def key(self, name):
        self.run("shell", "input", "keyevent", "KEYCODE_" + name)

    def power(self):
        match = re.search(r"\bmWakefulness=(\w+)", self.run("shell", "dumpsys", "power"))
        if not match:
            raise RuntimeError("Could not read the headset wakefulness from dumpsys power.")
        return match.group(1)

    def set_power(self, state):
        if self.power() == state:
            return
        self.key("WAKEUP" if state == "Awake" else "SLEEP")
        for _ in range(24):
            if self.power() == state:
                return
            time.sleep(.25)
        raise RuntimeError(f"Quest did not enter {state}.")

    def capture(self, folder, name):
        if folder is None:
            return
        result = subprocess.run([*self.command, "exec-out", "screencap", "-p"],
                                capture_output=True, timeout=25)
        if result.returncode or not result.stdout.startswith(b"\x89PNG\r\n\x1a\n"):
            print(f"Capture unavailable for {name} on this headset.", file=sys.stderr, flush=True)
            return
        path = folder / (name + ".png")
        path.write_bytes(result.stdout)
        print(f"Captured {path}", flush=True)


class Milestones:
    def __init__(self, device, pid, stream):
        self.device, self.pid, self.stream = device, pid, stream
        self.pattern = re.compile(rf"^\S+\s+\S+\s+{pid}\s+\d+\s+[IWEF]\s+Unity\s*:\s*(.*)")
        self.seen = set()
        self.stage = self.focus = "unreported"

    def wait(self, marker, hint, timeout=12):
        until = time.monotonic() + timeout
        while time.monotonic() < until:
            for line in self.stream:
                match = self.pattern.match(line)
                if not match:
                    continue
                message = match.group(1)
                if "Skyborne arrival | " in message:
                    self.stage = message.split("Skyborne arrival | ", 1)[1].strip()
                if "XR_SESSION_STATE_" in message:
                    states = re.findall(r"XR_SESSION_STATE_[A-Z_]+", message)
                    self.focus = states[-1]
                if "Skyborne " in message or "XR_SESSION_STATE_" in message:
                    self.seen.add(message)
            if any(marker in message for message in self.seen):
                print(marker, flush=True)
                return
            time.sleep(.12)
        current = self.device.run("shell", "pidof", PACKAGE, check=False)
        if current != self.pid:
            raise RuntimeError(f"Skyborne stopped or restarted while waiting for {marker} (PID {self.pid} → {current or 'none'}).")
        raise RuntimeError(f"Timed out waiting for '{marker}'. Last story stage {self.stage}; "
                           f"last OpenXR session state {self.focus}. {hint}")

    def stage_after_enter(self, expected):
        self.seen = {line for line in self.seen if "Skyborne arrival | " + expected not in line}
        self.device.key("ENTER")
        self.wait("Skyborne arrival | " + expected,
                  "Check headset proximity, VR focus and whether Android Enter reached Unity.")


def play(device, stream, args):
    intent = ["-a", "android.intent.action.MAIN", "-c", VR]
    resolved = device.run("shell", "cmd", "package", "resolve-activity", "--brief", *intent, "-p", PACKAGE)
    activity = resolved.splitlines()[-1] if resolved else ""
    if not activity.startswith(PACKAGE + "/"):
        raise RuntimeError(f"Installed Skyborne VR launcher could not be resolved ({activity}).")
    device.run("shell", "am", "start", "-W", *intent, "-n", activity)
    pid = device.run("shell", "pidof", PACKAGE)
    log = Milestones(device, pid, stream)
    log.wait("Skyborne arrival | Arrival", "Check that the installed APK includes the Spindle Quay opening.", 45)
    log.wait("Skyborne flight ready", "The scene did not finish initialising.", 25)
    log.wait("XR_SESSION_STATE_VISIBLE->XR_SESSION_STATE_FOCUSED", "Put on the headset and dismiss any system overlay.", 35)
    time.sleep(.6)
    device.capture(args.capture_dir, "drive")
    if args.listen:
        hint = "Wear the headset, maintain tracking and keep Skyborne in the foreground to hear the drive."
        for line in range(1, 6):
            log.wait(f"Skyborne drive narration | {line}/9", hint, 25)
            if args.capture_dir and line == 1:
                time.sleep(1.8)
                device.capture(args.capture_dir, "road-approach")
            elif line == 3:
                device.capture(args.capture_dir, "driver-seat")
    log.stage_after_enter("RoadStop")
    time.sleep(.5)
    device.capture(args.capture_dir, "mile-end-hotel")
    for line in range(6, 10):
        log.wait(f"Skyborne drive narration | {line}/9", "Keep the headset focused at reception.", 25)
    time.sleep(3)
    if args.hotel_only:
        return pid
    device.key("SPACE")
    time.sleep(.25)
    log.stage_after_enter("Greeting")
    time.sleep(.8)  # Let the transition to the quay finish.
    device.capture(args.capture_dir, "ground")
    log.stage_after_enter("Question")
    device.key("SPACE")  # Interview option 2: last sighting.
    time.sleep(.25)
    log.stage_after_enter("Answer")
    print("At the perched view, face the rear cabin window and watch the cloth move.", flush=True)
    log.stage_after_enter("BirdWatch")
    time.sleep(.4)  # The logged perch change occurs at full black.
    device.capture(args.capture_dir, "bird")
    log.wait("Skyborne arrival | Witness",
             "The game requires tracked head pose and an uninterrupted view of the moving cloth. "
             "Wear the headset and look at the glass below the perch.", args.gaze_timeout)
    log.stage_after_enter("Decision")
    time.sleep(.35)
    device.key("SPACE")  # Decision option 2: ask to see the ferry book.
    time.sleep(.25)
    log.stage_after_enter("Reply")
    log.stage_after_enter("FreePlay")
    log.wait("Skyborne visiting Spindle Quay", "The ferry-book choice should return to the quay.")
    time.sleep(.4)
    # Toggle the real guide shut and open again after the hand-off to town.
    device.key("H")
    time.sleep(.3)
    device.key("H")
    time.sleep(.3)
    device.capture(args.capture_dir, "notes")
    if device.run("shell", "pidof", PACKAGE, check=False) != pid:
        raise RuntimeError("Skyborne restarted before the town journal could be opened.")
    return pid


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--adb", default="adb", help="path to Android platform-tools adb")
    parser.add_argument("--gaze-timeout", type=float, default=45, help="seconds to allow for observing the window")
    parser.add_argument("--capture-dir", type=pathlib.Path, help="capture the drive, hotel, quay, bird view and notes from the device")
    parser.add_argument("--listen", action="store_true", help="check playback starts for all five interview and narration lines on a worn headset")
    parser.add_argument("--hotel-only", action="store_true", help="verify the opening through the hotel welcome")
    args = parser.parse_args()
    if args.gaze_timeout <= 0:
        parser.error("--gaze-timeout must be positive")
    if args.capture_dir:
        args.capture_dir.mkdir(parents=True, exist_ok=True)
    device = Quest(args.adb)
    initial = device.power()
    if initial not in ("Asleep", "Awake"):
        raise RuntimeError(f"Quest is in transient power state {initial}. Wait until it is awake or asleep before starting.")
    try:
        device.run("shell", "am", "force-stop", PACKAGE)
        device.set_power("Awake")
        with tempfile.TemporaryDirectory() as work:
            path = pathlib.Path(work) / "logcat"
            with path.open("w") as writer, path.open(errors="replace") as reader:
                command = [*device.command, "logcat", "-b", "main", "-v", "threadtime", "-T", "1", "-s", "Unity:I"]
                with subprocess.Popen(command, stdout=writer) as recorder:
                    try:
                        pid = play(device, reader, args)
                    finally:
                        recorder.terminate()
    finally:
        try:
            device.run("shell", "am", "force-stop", PACKAGE)
        finally:
            device.set_power(initial)
    outcome = "hotel check-in" if args.hotel_only else "ferry-book branch reached free play at Spindle Quay"
    print(f"PASS {outcome} (PID {pid}).", flush=True)


if __name__ == "__main__":
    try:
        main()
    except (OSError, RuntimeError, subprocess.SubprocessError) as error:
        sys.exit(f"FAIL: {error}")
