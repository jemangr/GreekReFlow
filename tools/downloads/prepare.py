#!/usr/bin/env python3
"""Prepares the branch "downloads", which the download buttons and the apps' own update check read.

    python3 tools/downloads/prepare.py <checkout of downloads> <Windows and Mac version> <Android version>

Put the new files in the checkout first, under the names they have there. This writes SHA256SUMS.txt, latest.json (in the
form of GitHub's description of a release, for ReleaseFeed) and README.md. Commit and push all of it together. Windows and
Mac share one version: publish both.
"""
import hashlib
import json
import pathlib
import re
import sys
import zipfile

folder, version, android = pathlib.Path(sys.argv[1]), sys.argv[2], sys.argv[3]
if not re.fullmatch(r"\d+\.\d+\.\d+", version):
    sys.exit("The Windows and Mac version must look like 1.3.4")
page = "https://github.com/jemangr/GreekReFlow"
files = [  # name, whose it is, what the update check calls it
    ("GreekReFlow.apk", f"Android 13 και νεότερο, έκδοση {android}", None),
    ("GreekReFlow-Windows.zip", f"Windows, έκδοση {version}", "win-x64"),
    ("GreekReFlow-Mac-Apple.zip", f"Mac με επεξεργαστή Apple, έκδοση {version}", "mac-arm64"),
    ("GreekReFlow-Mac-Intel.zip", f"Mac με επεξεργαστή Intel, έκδοση {version}", "mac-x64"),
]
notes = (pathlib.Path(__file__).parent / "notes.md").read_text(encoding="utf-8").strip()
if f"### Τι νέο στην {version}\n" not in notes:
    sys.exit(f"notes.md says nothing about {version}")


def sha(data):
    return hashlib.sha256(data).hexdigest()


hashes = {name: sha((folder / name).read_bytes()) for name, _, _ in files}
with zipfile.ZipFile(folder / "GreekReFlow-Windows.zip") as z:
    hashes["GreekReFlow.exe"] = sha(z.read("GreekReFlow/GreekReFlow.exe"))
for name, _, platform in files:
    if platform and platform.startswith("mac"):
        with zipfile.ZipFile(folder / name) as z:
            if f"<string>{version}</string>" not in z.read("GreekReFlow.app/Contents/Info.plist").decode():
                sys.exit(f"{name} is not {version}")

(folder / "SHA256SUMS.txt").write_text("".join(f"{h}  {n}\n" for n, h in hashes.items()), newline="\n")
asset = lambda name, file: {"name": name, "browser_download_url": f"{page}/raw/downloads/{file}"}
latest = {
    "tag_name": f"v{version}", "draft": False, "prerelease": False, "html_url": f"{page}#readme", "body": notes,
    "assets": [asset(f"GreekReFlow-{version}-{platform}.zip", name) for name, _, platform in files if platform]
    + [asset("SHA256SUMS.txt", "SHA256SUMS.txt")],
}
(folder / "latest.json").write_text(json.dumps(latest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
rows = "".join(f"| [{n}]({page}/raw/downloads/{n}) | {what} | `{hashes[n]}` |\n" for n, what, _ in files)
(folder / "README.md").write_text(
    f"# Λήψη του GreekReFlow\n\nΤα αρχεία εδώ είναι πάντα η τελευταία έκδοση. Οδηγίες και κώδικας: [αρχική σελίδα]({page}). "
    f"Κώδικας για Mac: [branch mac]({page}/tree/mac).\n\n| Αρχείο | Για | SHA-256 |\n| --- | --- | --- |\n{rows}\n{notes}\n",
    encoding="utf-8", newline="\n")
