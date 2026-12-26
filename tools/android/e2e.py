#!/usr/bin/env python3
"""Types into the app's own box on a running emulator or phone, over adb, and checks what comes out.

    python3 tools/android/e2e.py path/to/GreekReFlow.apk results/

Letters are sent as key presses, and then again as taps on the on-screen keyboard's keys, which is what composes words
the way people's phones do. Screenshots and the log are saved in the results folder.
"""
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
    shell("input text '" + text.replace(" ", "%s").replace(";", "\\;") + "'")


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
print(shell("dumpsys meminfo " + APP).split("App Summary")[-1][:700])

start("KeyboardFix")
tap_box()
keys("kalhmera ti kaneiw ")
check("wrong keyboard", "καλημέρα τι κάνεις ", 1)
clear()
keys("kalhm;era sto sp;iti ")
check("wrong keyboard, accents typed", "καλημέρα στο σπίτι ")
screenshot("4-keyboard-fix")

with open(f"{out}/log.txt", "w") as f:
    f.write(adb("logcat", "-d"))
print(shell("logcat -d -s GreekReFlow AndroidRuntime DOTNET"))
print("Failed:", failed or "none")
sys.exit(1 if failed else 0)
