#!/usr/bin/env python3
"""Types into the app's own box on a running emulator or phone, over adb, and checks what comes out.

    python3 tools/android/e2e.py path/to/GreekReFlow.apk results/

Letters are sent as key presses, and then again as taps on the on-screen keyboard's keys, which is what composes words
the way people's phones do. Screenshots and the log are saved in the results folder.
"""
import http.server
import re
import subprocess
import sys
import threading
import time
import urllib.parse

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


def turn_on():
    shell("settings put secure enabled_accessibility_services " + SERVICE)
    shell("settings put secure accessibility_enabled 1")


def on():
    return SERVICE in shell("settings get secure enabled_accessibility_services")


def wait_until(done, seconds):
    end = time.time() + seconds
    while time.time() < end:
        if done():
            return True
        time.sleep(1)
    return False


def start(mode, spelling=False):
    """Opens the app afresh with these fixes on, with its service on, and waits for the dictionaries."""
    # Android turns a service off when its app is stopped, but an emulator that has just started may take half a minute
    # to do so. Wait for it, or it would turn off the service of the app opened next.
    turn_on()
    shell(f"am force-stop {APP}")
    if not wait_until(lambda: not on(), 90):
        print("The service stayed on after the app was stopped", flush=True)
    ready = adb("logcat", "-d", "-s", "GreekReFlow").count("Ready")
    shell(f"am start -W -n {APP}/{APP}.MainActivity --es mode {mode} --ez spelling {str(spelling).lower()}")
    turn_on()
    if not wait_until(lambda: adb("logcat", "-d", "-s", "GreekReFlow").count("Ready") > ready, 40):
        print("The service did not start", flush=True)
    time.sleep(2)


def clear():
    count = len(box()[2])
    if count:
        shell("input keyevent 123 " + " ".join(["67"] * count))
        wait_until(lambda: not box()[2], 10)
    time.sleep(2.5)  # a slow emulator's keyboard misses the first taps right after this


def check(what, expected, wait=0.5, seen=None):
    time.sleep(wait)
    got = seen[0] if seen else box()[2]
    same = got.lower() == expected.lower()  # whether the keyboard starts with a capital is its own business
    print(("ok   " if same else "FAIL ") + f"{what}: {got!r}" + ("" if same else f", expected {expected!r}"), flush=True)
    if not same:
        failed.append(what)
        screenshot("failed-%d" % len(failed))
        print("     the service is", "on" if on() else "off")


def keys(text):
    shell("input text '" + text.replace(" ", "%s")+ "'")


# Where Gboard's keys are on the emulator's 1080x2400 screen.
KEYS = {c: (60 + 107 * i, 1715) for i, c in enumerate("qwertyuiop")}
KEYS.update({c: (111 + 107 * i, 1870) for i, c in enumerate("asdfghjkl")})
KEYS.update({c: (219 + 107 * i, 2025) for i, c in enumerate("zxcvbnm")})
KEYS.update({" ": (590, 2182), ",": (219, 2182), ".": (860, 2182), "<": (993, 2025)})


def touch(text, pause="; sleep 0.1"):
    """Taps the keys of the on-screen keyboard, which composes words as people's phones do.

    Without the pause a slow emulator lets taps pile up and types them 40 ms apart, faster than fingers. A letter that
    arrives while a fix is being made may then end up next to its space instead of after it: a known limit."""
    shell("; ".join("input tap %d %d%s" % (*KEYS[c], pause) for c in text))


print("Android SDK", shell("getprop ro.build.version.sdk").strip())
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
if not box()[2]:  # after a lot of deleting, a slow emulator's keyboard may miss taps
    print("The keyboard missed the taps: tapping again", flush=True)
    touch("kali")
    time.sleep(2)
touch("mera ")
check("on-screen keyboard, a pause inside a word", "Καλημέρα ", 1)
clear()
# A space right when the last word gets fixed for the pause. The word must come out once and whole. The space itself is
# lost now and then on a slow emulator, when it is tapped in the few milliseconds the fix takes: a known limit, printed.
for pause in (0.6, 0.65, 0.7, 0.75, 0.8, 0.85, 0.9, 0.95, 1.0):
    touch("kanei")
    shell("input tap %d %d; sleep %s; input tap %d %d" % (*KEYS["s"], pause, *KEYS[" "]))
    time.sleep(1.5)
    space = " " if box()[2].endswith(" ") else ""
    if not space:
        print(f"note: the space after {pause} s was lost")
    check(f"on-screen keyboard, a space after {pause} s", "κάνεις" + space, 0)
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

# Both at once, as the app comes.
start("Greeklish+KeyboardFix")
screenshot("10-both")
tap_box()
keys("kalimera, ti kaneis hello ")
check("both, greeklish", "καλημέρα, τι κάνεις hello ", 1)
clear()
keys("kalhm;era ti kaneiw ")
check("both, wrong keyboard", "καλημέρα τι κάνεις ", 1)
clear()
keys("ti kaneis;")
check("both, a question mark after a pause", "τι κάνεις;", 2)
clear()
# Not "euxaristw": the keyboard would learn it, and correct the mistake in it below by itself.
touch("uelv spiti kaneiw")
check("both, on-screen keyboard", "Θέλω σπίτι κάνεις", 2)
clear()

# Spelling. No Greek keyboard on the emulator, so in Greeklish: a mistake in the word, then one Backspace.
start("Greeklish+KeyboardFix", spelling=True)
tap_box()
keys("kalhemra ")
check("spelling", "καλημέρα ", 1)
shell("input keyevent 67")
check("spelling, one Backspace", "kalhemra", 1)
keys(" ti ")
check("spelling, put back and kept", "kalhemra τι ", 1)
clear()
touch("euxarsitw ")  # another word: the first one is kept now
check("spelling, on-screen keyboard", "Ευχαριστώ ", 1)
touch("<")
check("spelling, one Backspace on the on-screen keyboard", "Euxarsitw", 1)
screenshot("9-spelling")
clear()

# A web page in Chrome
start("Greeklish")
page = ("<meta name=viewport content='width=device-width'><textarea style='width:95%;height:30vh;font-size:24px' "
        "oninput='fetch(`/typed?`+encodeURIComponent(value))'></textarea>")
in_page = [""]


class Page(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path.startswith("/typed?"):
            in_page[0] = urllib.parse.unquote(self.path[7:])
        self.send_response(200)
        self.send_header("Content-Type", "text/html")
        self.end_headers()
        self.wfile.write(page.encode())

    def log_message(self, *_):
        pass


server = http.server.HTTPServer(("127.0.0.1", 8123), Page)
threading.Thread(target=server.serve_forever, daemon=True).start()
adb("reverse", "tcp:8123", "tcp:8123")
shell("am set-debug-app --persistent com.android.chrome")
shell("echo 'chrome --disable-fre --no-first-run --no-default-browser-check' > /data/local/tmp/chrome-command-line")
shell("pm grant com.android.chrome android.permission.POST_NOTIFICATIONS")
for _ in range(3):
    shell("am start -W -a android.intent.action.VIEW -d http://localhost:8123/ com.android.chrome")
    time.sleep(20)  # its first start is slow
    window = shell("dumpsys window | grep mCurrentFocus")
    if "com.android.chrome" in window:
        break
    print("Chrome is not in front, opening it again:", window.strip(), flush=True)
screenshot("7-chrome")
shell("input tap 500 600")
time.sleep(3)
touch("kalimera, ti kaneis file", "; sleep 0.3")  # Chrome takes 100 to 400 ms per letter on the emulator
check("in Chrome", "καλημέρα, τι κάνεις φίλε", 2.5, in_page)
screenshot("8-chrome-typed")

with open(f"{out}/log.txt", "w") as f:
    f.write(adb("logcat", "-d"))
print(shell("logcat -d -s GreekReFlow DOTNET GreekReFlowTrace"))
print("Failed:", failed or "none")
sys.exit(1 if failed else 0)
