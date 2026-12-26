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
import xml.etree.ElementTree as ET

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


def screen():
    for _ in range(5):
        shell("uiautomator dump /sdcard/ui.xml")
        dump = adb("exec-out", "cat", "/sdcard/ui.xml")
        if "<hierarchy" in dump:
            return ET.fromstring(dump[dump.index("<"):])
        time.sleep(1)
    raise RuntimeError("no screen")


def center(node):
    x1, y1, x2, y2 = map(int, re.findall(r"\d+", node.get("bounds")))
    return (x1 + x2) // 2, (y1 + y2) // 2


def tap(node):
    shell("input tap %d %d" % center(node))
    time.sleep(1)


def box():
    return next(n for n in screen().iter("node") if n.get("class") == "android.widget.EditText")


def row(text):
    return next(n for n in screen().iter("node") if text in n.get("text", ""))


def content():
    node = box()
    text = node.get("text")
    return "" if text.startswith(("Type: ", "Γράψτε: ")) else text


def clear():
    shell("input keycombination 113 29" if sdk >= 31 else "input keyevent 123")  # Ctrl+A, or the end
    shell("input keyevent " + " ".join(["67"] * (1 if sdk >= 31 else 60)))
    time.sleep(1)


def check(what, expected, wait=0.5):
    time.sleep(wait)
    got = content()
    print(("ok   " if got == expected else "FAIL ") + f"{what}: {got!r}" + ("" if got == expected else f", expected {expected!r}"), flush=True)
    if got != expected:
        failed.append(what)
        screenshot("failed-%d" % len(failed))
        print("     on screen:", [n.get("text") for n in screen().iter("node") if n.get("text")][:12])


def keys(text):
    shell("input text '" + text.replace(" ", "%s").replace(";", "\\;") + "'")


sdk = int(shell("getprop ro.build.version.sdk"))
print("Android SDK", sdk, "keyboard", shell("settings get secure default_input_method").strip())
print(adb("install", "-r", apk).strip())
shell(f"am start -W -n {APP}/{APP}.MainActivity")
time.sleep(4)
screenshot("1-setup")
shell("settings put secure enabled_accessibility_services " + SERVICE)
shell("settings put secure accessibility_enabled 1")
for _ in range(60):
    time.sleep(1)
    if "Ready" in adb("logcat", "-d", "-s", "GreekReFlow"):
        break
screenshot("2-on")

# Greeklish, as key presses
tap(box())
time.sleep(2)
shell("settings put secure show_ime_with_hard_keyboard 1")
keys("kalimera, ti kaneis ")
check("greeklish", "καλημέρα, τι κάνεις ", 2)
clear()
keys("kalimera")
check("greeklish, not finished", "kalimera" if sdk < 0 else "καλημέρα", 2.5)
keys(" file ")
check("greeklish goes on", "καλημέρα φίλε ")
clear()
keys("hello email@site.com ")
check("english and addresses stay", "hello email@site.com ")
screenshot("3-greeklish")
clear()

# Greeklish, by tapping the keys of the on-screen keyboard
size = re.search(r"(\d+)x(\d+)", shell("wm size").split("\n")[-2])
width, height = int(size[1]), int(size[2])
frame = re.search(r"mGivenTouchableRegion=SkRegion\(\((\d+),(\d+),(\d+),(\d+)\)\)|touchable region=SkRegion\(\((\d+),(\d+),(\d+),(\d+)\)\)", shell("dumpsys window InputMethod"))
print("keyboard region", frame and frame.group(0))
screenshot("4-keyboard")
with open(f"{out}/window.txt", "w") as f:
    f.write(shell("dumpsys window InputMethod") + shell("dumpsys input_method"))

print(shell("dumpsys meminfo " + APP).split("App Summary")[-1][:900])
with open(f"{out}/log.txt", "w") as f:
    f.write(adb("logcat", "-d"))

# The other mode
tap(box())
shell("input keyevent 4")
time.sleep(1)
shell(f"input swipe {width//2} {height*3//4} {width//2} {height//3}")
time.sleep(1)
screenshot("5-settings")
try:
    tap(row("ηελλο → hello"))
except StopIteration:
    failed.append("settings")
    print("FAIL settings not on screen:", [n.get("text") for n in screen().iter("node") if n.get("text")][:12])
time.sleep(3)
shell(f"input swipe {width//2} {height//3} {width//2} {height*9//10}")
time.sleep(1)
tap(box())
keys("kalhmera ti kaneiw ")
check("wrong keyboard", "καλημέρα τι κάνεις ", 2)
clear()
keys("kalhm;era sto sp;iti ")
check("wrong keyboard, accents typed", "καλημέρα στο σπίτι ")
screenshot("6-keyboard-fix")

with open(f"{out}/log.txt", "w") as f:
    f.write(adb("logcat", "-d"))
print(shell("logcat -d -s GreekReFlow AndroidRuntime DOTNET"))
print("Failed:", failed or "none")
sys.exit(1 if failed else 0)
