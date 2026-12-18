"""Cold-start the installed Skyborne APK on a USB Quest. Requires Android platform tools."""

import argparse
import re
import subprocess
import tempfile
import time


PACKAGE = "com.skyborne.flock"
VR = "com.oculus.intent.category.VR"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--adb", default="adb")
    parser.add_argument("state", choices=("asleep", "awake"))
    options = parser.parse_args()

    def adb(*args):
        return subprocess.check_output([options.adb, *args], text=True, timeout=25).strip()

    def wakefulness():
        power = adb("shell", "dumpsys", "power")
        return re.search(r"mWakefulness=(\w+)", power).group(1)

    def set_screen(state):
        adb("shell", "input", "keyevent", "KEYCODE_SLEEP" if state == "Asleep" else "KEYCODE_WAKEUP")
        for _ in range(20):
            if wakefulness() == state:
                return
            time.sleep(0.25)
        raise RuntimeError(f"Headset did not enter {state}")

    main_intent = ["-a", "android.intent.action.MAIN", "-c", VR]
    activity = adb("shell", "cmd", "package", "resolve-activity", "--brief", *main_intent,
                   "-p", PACKAGE).splitlines()[-1]
    if not activity.startswith(PACKAGE + "/"):
        raise RuntimeError(f"Skyborne VR launcher unavailable: {activity}")

    initial = wakefulness()
    try:
        adb("shell", "am", "force-stop", PACKAGE)
        set_screen(options.state.capitalize())
        time.sleep(1)
        with tempfile.TemporaryFile(mode="w+") as capture:
            command = [options.adb, "logcat", "-b", "main", "-b", "events", "-T", "1",
                       "-v", "threadtime", "-s", "Unity:I", "AndroidRuntime:E", "am_anr:I", "am_crash:I"]
            recorder = subprocess.Popen(command, stdout=capture)
            try:
                print(adb("shell", "am", "start", "-W", *main_intent, "-n", activity), flush=True)
                pid = adb("shell", "pidof", PACKAGE)
                if options.state == "asleep":
                    # Match the original failure: pause before Unity is ready, then wake.
                    time.sleep(11)
                    set_screen("Awake")
                time.sleep(15)
            finally:
                recorder.terminate()
                recorder.wait(timeout=10)
            capture.seek(0)
            lines = capture.readlines()
        if adb("shell", "pidof", PACKAGE) != pid:
            raise RuntimeError("Skyborne restarted during the launch")
        failures = [line for line in lines if f",{pid},{PACKAGE}," in line]
        if failures:
            raise RuntimeError("\n".join(failures))
        unity = [line.strip() for line in lines if re.match(rf"^\S+\s+\S+\s+{pid}\s+\d+\s+\w\s+Unity\s*:", line)]
        for marker in ("Skyborne arrival | Arrival", "Skyborne flight ready",
                       "XR_SESSION_STATE_VISIBLE->XR_SESSION_STATE_FOCUSED"):
            observed = next((line for line in unity if marker in line), None)
            if not observed:
                raise RuntimeError(f"Missing startup milestone: {marker}")
            print(observed)
        print(f"PASS {options.state} cold start (PID {pid})")
    finally:
        adb("shell", "am", "force-stop", PACKAGE)
        if initial in ("Asleep", "Awake") and wakefulness() != initial:
            set_screen(initial)


if __name__ == "__main__":
    main()
