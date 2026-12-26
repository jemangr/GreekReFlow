#!/usr/bin/env python3
"""Types into the app's own box on a running emulator or phone, over adb, and checks what comes out.

    python3 tools/android/e2e.py path/to/GreekReFlow.apk results/

Letters are sent as key presses, and then again as taps on the on-screen keyboard's keys, which is what composes words
the way people's phones do. Screenshots and the log are saved in the results folder.
"""
import os
import re
import subprocess
import sys
import time

APP = "io.github.jemangr.greekreflow"
SERVICE = f"{APP}/{APP}.FixerService"
apk, out = sys.argv[1], sys.argv[2]
failed = []


def adb(*args, text=True):
    return subprocess.run(["adb", *args], capture_output=True, text=text, timeout=120).stdout


def shell(command):
    return adb("shell", command)


def screenshot(name):
    with open(f"{out}/{name}.png", "wb") as f:
        f.write(adb("exec-out", "screencap", "-p", text=False))


def box():
    """The try-it box: where it is, and its text. From the log: uiautomator would turn the service off to look."""
    lines = re.findall(r"BOX (\d+) (\d+) \[(.*)\]", adb("logcat", "-d", "-s", "GreekReFlowE2E"))
    x, y, text = lines[-1]
    return int(x), int(y), text.replace("\\n", "\n")


def tap_box():
    shell("input tap %d %d" % box()[:2])
    time.sleep(2)


def start(mode):
    """Opens the app afresh in this mode, with its service on, and waits for the dictionaries."""
    ready = adb("logcat", "-d", "-s", "GreekReFlow").count("Ready")
    shell(f"am start -W -S -n {APP}/{APP}.MainActivity --es mode {mode}")
    shell("settings put secure enabled_accessibility_services " + SERVICE)  # -S turned it off
    shell("settings put secure accessibility_enabled 1")
    for _ in range(40):
        time.sleep(1)
        if adb("logcat", "-d", "-s", "GreekReFlow").count("Ready") > ready:
            break
    else:
        print("The service did not start")
    time.sleep(1)


def clear():
    count = len(box()[2])
    if count:
        shell("input keyevent 123 " + " ".join(["67"] * count))
    time.sleep(1)


def check(what, expected, wait=0.5):
    time.sleep(wait)
    got = box()[2]
    print(("ok   " if got == expected else "FAIL ") + f"{what}: {got!r}" + ("" if got == expected else f", expected {expected!r}"), flush=True)
    if got != expected:
        failed.append(what)
        screenshot("failed-%d" % len(failed))


def keys(text):
    shell("input text '" + text.replace(" ", "%s")+ "'")


# Where Gboard's keys are on the emulator's 1080x2400 screen.
KEYS = {c: (60 + 107 * i, 1715) for i, c in enumerate("qwertyuiop")}
KEYS.update({c: (111 + 107 * i, 1870) for i, c in enumerate("asdfghjkl")})
KEYS.update({c: (219 + 107 * i, 2025) for i, c in enumerate("zxcvbnm")})
KEYS.update({" ": (590, 2182), ",": (219, 2182), ".": (860, 2182), "<": (993, 2025)})


def touch(text):
    """Taps the keys of the on-screen keyboard, which composes words as people's phones do."""
    shell("; ".join("input tap %d %d" % KEYS[c] for c in text))


sdk = int(shell("getprop ro.build.version.sdk"))
print("Android SDK", sdk)
print(adb("install", "-r", apk).strip())
shell("settings put secure show_ime_with_hard_keyboard 1")
shell(f"am start -W -n {APP}/{APP}.MainActivity")
time.sleep(3)
screenshot("1-setup")

start("Greeklish")
screenshot("2-on")
tap_box()
keys("kalimera, ti kaneis ")
check("greeklish", "καλημέρα, τι κάνεις ", 1)
screenshot("3-greeklish")
clear()
keys("kalimera")
check("greeklish, last word after a pause", "καλημέρα", 2)
keys(" file ")
check("greeklish goes on", "καλημέρα φίλε ")
clear()
keys("hello email@site.com ")
check("english and addresses stay", "hello email@site.com ")
clear()
# On the on-screen keyboard. It starts with a capital.
touch("kalimera, ti kaneis ")
check("greeklish, on-screen keyboard", "Καλημέρα, τι κάνεις ", 1)
screenshot("5-touch")
clear()
touch("kalimera")
check("on-screen keyboard, last word after a pause", "Καλημέρα", 2)
screenshot("6-touch-pause")
touch(" mou")
check("on-screen keyboard, goes on after a pause", "Καλημέρα μου", 2)
touch("na<< ")
check("on-screen keyboard, corrected", "Καλημέρα μου ", 1)
clear()
touch("kali")
time.sleep(2)
touch("mera ")
check("on-screen keyboard, a pause inside a word", "Καλημέρα ", 1)
clear()
print(shell("dumpsys meminfo " + APP).split("App Summary")[-1][:700])

start("KeyboardFix")
tap_box()
keys("kalhmera ti kaneiw ")
check("wrong keyboard", "καλημέρα τι κάνεις ", 1)
clear()
keys("kalhm;era sto sp;iti ")
check("wrong keyboard, accents typed", "καλημέρα στο σπίτι ")
screenshot("4-keyboard-fix")

clear()
touch("kalhmera sto spiti ")
check("wrong keyboard, on-screen keyboard", "Καλημέρα στο σπίτι ", 1)

# A web page in Chrome
start("Greeklish")
os.makedirs("/tmp/page", exist_ok=True)
with open("/tmp/page/index.html", "w") as f:
    f.write("<meta name=viewport content='width=device-width'><textarea autofocus style='width:95%;height:30vh;font-size:24px'></textarea>")
server = subprocess.Popen([sys.executable, "-m", "http.server", "8123", "-d", "/tmp/page"], stderr=subprocess.DEVNULL)
adb("reverse", "tcp:8123", "tcp:8123")
shell("am set-debug-app --persistent com.android.chrome")
shell("echo 'chrome --disable-fre --no-first-run --no-default-browser-check' > /data/local/tmp/chrome-command-line")
shell("am start -W -a android.intent.action.VIEW -d http://localhost:8123/ com.android.chrome")
time.sleep(8)
screenshot("7-chrome")
shell("input tap 500 600")
time.sleep(3)
touch("kalimera, ti kaneis file")
time.sleep(2)
screenshot("8-chrome-typed")
server.kill()

with open(f"{out}/log.txt", "w") as f:
    f.write(adb("logcat", "-d"))
print(shell("logcat -d -s GreekReFlow AndroidRuntime DOTNET"))
print("Failed:", failed or "none")
sys.exit(1 if failed else 0)
