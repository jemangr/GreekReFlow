#!/usr/bin/env python3
"""Builds src/GreekFlow.Core/Data/el_spoken.txt: words people use that the dictionary (el.txt) lacks, such as spoken
forms (δώστο, νοιάζουν) and foreign names (τζέικ). Spelling correction doesn't take them for typing mistakes.

Source: hermitdave/FrequencyWords, content/2018/el/el_50k.txt (OpenSubtitles 2018),
licensed CC BY-SA 4.0: https://github.com/hermitdave/FrequencyWords

Only words with one accent are kept: those without are mostly dictionary words typed without it ("ειναι").
Misspellings are among them ("συνέβει"), so the corrector still fixes one that sounds the same as a common word.

Usage: python3 tools/make_el_spoken.py path/to/el_50k.txt
"""
import pathlib
import re
import sys

data = pathlib.Path(__file__).resolve().parent.parent / "src" / "GreekFlow.Core" / "Data"
dictionary = {line.split("/")[0].strip().lower() for line in open(data / "el.txt", encoding="utf-8")}

kept = []
for line in open(sys.argv[1], encoding="utf-8"):
    word = line.split()[0]
    if word not in dictionary and len(word) >= 4 and re.fullmatch("[α-ωϊϋάέήίόύώΐΰ]+", word) and len(re.findall("[άέήίόύώΐΰ]", word)) == 1:
        kept.append(word)
with open(data / "el_spoken.txt", "w", encoding="utf-8", newline="\n") as out:
    out.writelines(word + "\n" for word in sorted(kept))
print(f"wrote {len(kept)} words")
