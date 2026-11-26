"""Render docs/timeline.png and docs/demo-table.png from docs/demo-output.txt (a real demo run)."""
import re, sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Patch

text = open("docs/demo-output.txt").read()
blocks, current = {}, None
for line in text.splitlines():
    if re.match(r"^[A-D]: ", line) and "ms" not in line.split(":", 1)[1][:3] and not re.search(r"\d+ ms$", line):
        current = line.strip(); blocks[current] = []
    m = re.match(r"\s+attempt (\d+): started t=(\d+)ms, (cancelled|200 OK) t=(\d+)ms", line)
    if m and current:
        blocks[current].append((int(m[1]), int(m[2]), m[3], int(m[4])))

fig, ax = plt.subplots(figsize=(11, 4.2), dpi=150)
names = list(blocks)
for i, name in enumerate(names):
    rows = blocks[name]; t0 = rows[0][1]; y = len(names) - 1 - i
    for n, s, outcome, e in rows:
        s, e = s - t0, e - t0
        color = "#d9534f" if outcome == "cancelled" else "#5cb85c"
        ax.barh(y, max(e - s, 12), left=s, color=color, height=0.5, edgecolor="black", linewidth=0.5)
    label = ",  ".join(f"#{n} {'cancelled' if o=='cancelled' else '200 OK'} @ {e - t0} ms" for n, s, o, e in rows)
    ax.text(rows[-1][3] - t0 + 25, y, label, va="center", fontsize=8)
ax.axvline(2000, color="#555", linestyle="--", linewidth=1)
ax.text(2010, -0.45, "2 s budget", fontsize=8, color="#555")
ax.set_yticks(range(len(names)))
ax.set_yticklabels(list(reversed(names)), fontsize=9)
ax.set_xlim(0, 3000)
ax.set_xlabel("ms since first attempt started (real run, .NET 8, attempt 1 hangs, attempt 2 answers instantly)")
ax.set_title("Same retry policy, four timeout placements: who actually gets a second attempt?", fontsize=11)
ax.legend(handles=[Patch(color="#d9534f", label="attempt cancelled"), Patch(color="#5cb85c", label="attempt returned 200")], loc="lower right", fontsize=8)
plt.tight_layout()
plt.savefig("docs/timeline.png")

# Terminal-style render of the results table
lines = text.split("\n\n")[0].splitlines() + [""] + text.split("\n\n")[1].splitlines()
fig = plt.figure(figsize=(11, 0.32 * len(lines) + 0.5), dpi=150)
fig.patch.set_facecolor("#1e1e1e")
fig.text(0.015, 0.93, "$ dotnet run -c Release --project src/TimeoutRetryLab.Demo", color="#9cdcfe", family="monospace", fontsize=9, va="top")
for i, l in enumerate(lines):
    color = "#ce9178" if ("Exception" in l) else ("#b5cea8" if "200 OK" in l else "#d4d4d4")
    fig.text(0.015, 0.93 - (i + 1) * (0.86 / len(lines)), l, color=color, family="monospace", fontsize=9, va="top")
plt.savefig("docs/demo-table.png", facecolor=fig.get_facecolor())
print("ok", {k: len(v) for k, v in blocks.items()})
