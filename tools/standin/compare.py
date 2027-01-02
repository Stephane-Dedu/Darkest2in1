#!/usr/bin/env python3
"""compare.py <folder> <folder>: what differs between two runs that same.sh made. Exit code 1 if anything does."""
import difflib, json, os, re, sys
import numpy as np
from PIL import Image

a, b = sys.argv[1:3]
bad = 0


def files(root):
    return sorted(os.path.relpath(os.path.join(d, f), root) for d, _, names in os.walk(root) for f in names)


pa, pb = files(a + "/pictures"), files(b + "/pictures")
for f in sorted(set(pa) ^ set(pb)):
    print("  only in one:", f); bad += 1
same = 0
for f in sorted(set(pa) & set(pb)):
    if not f.endswith(".png"):
        continue
    x, y = (np.asarray(Image.open(os.path.join(r, "pictures", f)).convert("RGB")).astype(int) for r in (a, b))
    if x.shape != y.shape:
        print("  another size:", f, x.shape, y.shape); bad += 1; continue
    d = np.abs(x - y).max(axis=2)
    if d.max() == 0:
        same += 1; continue
    ys, xs = np.nonzero(d)
    print(f"  {f}: {100 * (d > 0).mean():.3f} % of the dots differ, by {d.max()} at most, by more than 8 in {100 * (d > 8).mean():.3f} %; "
          f"within {xs.min()},{ys.min()} to {xs.max()},{ys.max()} of {x.shape[1]}x{x.shape[0]}"); bad += 1
print(f"pictures: {same} of {len(set(pa) | set(pb))} the same, dot for dot")

sa, sb = files(a + "/saves") if os.path.isdir(a + "/saves") else [], files(b + "/saves") if os.path.isdir(b + "/saves") else []
sa, sb = ([f for f in s if "scenery-check" not in f and not f.endswith(".log")] for s in (sa, sb))
for f in sorted(set(sa) ^ set(sb)):
    print("  saved in one only:", f); bad += 1
kept = 0
for f in sorted(set(sa) & set(sb)):
    x, y = (open(os.path.join(r, "saves", f), "rb").read() for r in (a, b))
    if x == y:
        kept += 1; continue
    bad += 1
    try:
        x, y = json.loads(x), json.loads(y)
    except ValueError:
        print("  saved otherwise:", f); continue
    found = []

    def walk(p, q, way):
        if len(found) > 5: return
        if type(p) is not type(q): found.append((way, p, q))
        elif isinstance(p, dict):
            for k in sorted(set(p) | set(q)): walk(p.get(k), q.get(k), way + "." + k)
        elif isinstance(p, list):
            if len(p) != len(q): found.append((way, f"{len(p)} of them", f"{len(q)} of them"))
            for i, (r, s) in enumerate(zip(p, q)): walk(r, s, f"{way}[{i}]")
        elif p != q: found.append((way, p, q))

    walk(x, y, "")
    print("  saved otherwise:", f, "; ".join(f"{w}: {str(p)[:60]} | {str(q)[:60]}" for w, p, q in found[:5]))
print(f"saved files: {kept} of {len(set(sa) | set(sb))} the same, byte for byte")


def lines(path, clean):
    if not os.path.exists(path): return []
    return [l for l in (clean(l.rstrip("\n")) for l in open(path, errors="replace")) if l]


known = re.compile(os.environ["KNOWN"]) if os.environ.get("KNOWN") else None     # lines of the log that were changed on purpose


def told(l):
    l = re.sub(r"^\s*\d+\.\d+s? ", "", l)                         # the real time
    l = re.sub(r"\(.*?\d+ms.*?\)", "", l)
    l = re.sub(r"\b\d+([.,]\d+)? ?(ms|MB|KB|s)\b", "#", l)
    l = re.sub(r"/tmp/simsave\.\w+", "", l)
    return None if re.match(r"(\[sim\]|no match|speed|meter|\d+ kinds)", l) or known and known.search(l) else l


takes = {}      # by channel: whether one of several takes plays there


def heard(l):
    # which take of a step or a blow is played is chance, and no take is as long or as loud as the other
    part = l.split("\t")
    if len(part) > 3 and part[1] == "play": takes[part[2]] = bool(re.search(r"_\d+$", part[3]))
    if len(part) > 3 and part[1] == "vol" and takes.get(part[2]): return "\t".join(part[:3])
    return re.sub(r"^(\S+\tplay\t\d+\t.*?)(_\d+)?\t(\w+)\t\S+$", r"\1\t\3", l)


for name, clean in (("sounds.txt", heard), ("log.txt", told)):
    x, y = lines(os.path.join(a, name), clean), lines(os.path.join(b, name), clean)
    if x == y:
        print(f"{name}: the same, {len(x)} lines"); continue
    print(f"{name}: {len(x)} and {len(y)} lines, other are:"); bad += 1
    found = [l for l in difflib.unified_diff(x, y, lineterm="", n=0) if l[:3] not in ("---", "+++") and l[:2] != "@@"]
    for l in found[:24]: print("    " + l[:200])
    if len(found) > 24: print(f"    … and {len(found) - 24} more")
sys.exit(1 if bad else 0)
