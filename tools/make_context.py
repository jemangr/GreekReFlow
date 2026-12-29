#!/usr/bin/env python3
"""Builds src/GreekFlow.Core/Data/context.txt: how each neighbouring word, and each word ending,
speaks for one of two words that are typed the same in Greeklish (see WordContext.cs).

Learned with logistic regression from Greek sentences. Sources of the present file:
- OpenSubtitles, the Greek side of
  https://huggingface.co/datasets/sentence-transformers/parallel-sentences-opensubtitles (en-el)
- Greek Wikipedia, CC BY-SA, 20231101.el (part 2 of 3) of https://huggingface.co/datasets/wikimedia/wikipedia
Only the weights are kept, no sentences.

A line is "feature weight"; "= tis 4.13" starts the pair of a typed word, with its starting score.
<word: the word before, <-end: its ending, >word and >-end: the word after, ?: not typed yet.
Above 0 means the second word of the pair.

Usage: pip install pyarrow scikit-learn; python3 tools/make_context.py subtitles.parquet wikipedia.parquet
"""
import collections
import multiprocessing
import pathlib
import random
import re
import sys
import unicodedata

import numpy as np
import pyarrow.parquet as parquet
from scipy.sparse import csr_matrix
from sklearn.linear_model import LogisticRegression

PAIRS = [("tis", "τις", "της"), ("ton", "τον", "των"), ("ti", "τι", "τη"), ("i", "οι", "η")]
WHICH = {word: (pair, second) for pair, names in enumerate(PAIRS) for second, word in enumerate(names[1:])}
LETTERS = "α-ωΑ-Ωά-ώΆ-Ώϊϋΐΰ"
TOKEN = re.compile(rf"[{LETTERS}]+|[^\s{LETTERS}]")
MAX_EXAMPLES, MIN_COUNT, MIN_WEIGHT = 500_000, 15, 0.15


def plain(word):
    marks_apart = unicodedata.normalize("NFD", word.lower())
    return "".join(c for c in marks_apart if not unicodedata.combining(c)).replace("ς", "σ")


def features(before, after):
    found = ["<" + before] + ["<-" + before[-k:] for k in (2, 3) if len(before) > k]
    if after is None:
        return found + ["?"]
    return found + [">" + after] + [">-" + after[-k:] for k in (1, 2, 3, 4) if len(after) > k]


def examples(sentence):
    tokens = TOKEN.findall(sentence)
    neighbour = lambda i: plain(tokens[i]) if 0 <= i < len(tokens) and tokens[i][0].isalpha() else ""
    for i, word in enumerate(tokens):
        known = WHICH.get(word.lower())
        if known and not (len(word) > 1 and word.isupper()):
            yield known[0], known[1], neighbour(i - 1), neighbour(i + 1)


def learn(data):
    random.Random(1).shuffle(data)
    data = data[:MAX_EXAMPLES]
    rows = [features(before, after) for _, before, after in data]
    answers = [second for second, _, _ in data]
    # A third of them again as they look before the next word is typed.
    for second, before, _ in random.Random(2).sample(data, len(data) // 3):
        rows.append(features(before, None))
        answers.append(second)
    counts = collections.Counter(f for row in rows for f in row)
    index = {f: i for i, f in enumerate(f for f, n in counts.items() if n >= MIN_COUNT)}
    columns, ends = [], [0]
    for row in rows:
        columns += [index[f] for f in row if f in index]
        ends.append(len(columns))
    matrix = csr_matrix((np.ones(len(columns), np.float32), columns, ends), shape=(len(rows), len(index)))
    model = LogisticRegression(C=0.3, l1_ratio=1, solver="saga", max_iter=25, tol=1e-3).fit(matrix, answers)
    weights = {f: model.coef_[0][i] for f, i in index.items() if abs(model.coef_[0][i]) >= MIN_WEIGHT}
    return model.intercept_[0], weights


subtitles = parquet.read_table(sys.argv[1], columns=["non_english"]).column(0).to_pylist()
articles = parquet.read_table(sys.argv[2], columns=["text"]).column(0).to_pylist()
random.Random(1).shuffle(articles)
wikipedia = [line for article in articles[:40_000] for line in article.split("\n") if len(line) > 40]

data = [[] for _ in PAIRS]
for sentence in subtitles + wikipedia:
    for pair, second, before, after in examples(sentence):
        data[pair].append((second, before, after))

target = pathlib.Path(__file__).resolve().parent.parent / "src" / "GreekFlow.Core" / "Data" / "context.txt"
with multiprocessing.Pool(len(PAIRS)) as pool:
    learned = pool.map(learn, data)
with open(target, "w", encoding="utf-8", newline="\n") as out:
    for (typed, _, _), rows, (start, weights) in zip(PAIRS, data, learned):
        out.write(f"= {typed} {start:.2f}\n")
        for feature in sorted(weights, key=lambda f: (-abs(weights[f]), f)):
            out.write(f"{feature} {weights[feature]:.1f}\n")
        print(typed, len(rows), "examples,", len(weights), "weights")
