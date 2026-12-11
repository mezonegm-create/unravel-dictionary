#!/usr/bin/env python3
"""Writes the functional, visual and performance test reports from the CI test evidence.

Usage: make_reports.py <evidence dir> <output dir> [--unit "<summary line>"] [--run-url URL]

<evidence dir> is the unpacked test-evidence.zip: online/selftest-report.json, offline/selftest-report.json,
core-benchmark.txt and the screenshots folders.
"""
import argparse
import json
import os
from collections import OrderedDict


def load(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def esc(s):
    return str(s).replace("|", "\\|").replace("\n", " ")


def table(rows, headers):
    out = ["| " + " | ".join(headers) + " |", "|" + "---|" * len(headers)]
    out += ["| " + " | ".join(esc(c) for c in r) + " |" for r in rows]
    return "\n".join(out)


def summary(rep):
    s = rep["summary"]
    return f"PASS {s['pass']} · FAIL {s['fail']} · NOT TESTED {s['not_tested']}"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("evidence")
    ap.add_argument("out")
    ap.add_argument("--unit", default="")
    ap.add_argument("--run-url", default="")
    a = ap.parse_args()
    online = load(os.path.join(a.evidence, "online", "selftest-report.json"))
    offline_path = os.path.join(a.evidence, "offline", "selftest-report.json")
    offline = load(offline_path) if os.path.exists(offline_path) else None
    os.makedirs(a.out, exist_ok=True)
    head = (f"Application {online['app_version']} · tested {online['generated_utc']} · {online['machine']} · "
            f"{online['processors']} CPUs (GitHub-hosted Windows runner)")
    src = f"\n\nSource run: {a.run_url}" if a.run_url else ""

    # ---------------- functional
    off = {(c["Area"], c["Name"]): c["Result"] for c in (offline or {}).get("checks", [])}
    areas = OrderedDict()
    for c in online["checks"]:
        areas.setdefault(c["Area"], []).append(c)
    lines = ["# Functional test report", "", head + src, "",
             "The automated self-test (`Unravel.exe --selftest`) drives the real application on Windows. "
             "It ran twice: **online**, and **offline** with outbound connections of `Unravel.exe` and the voice engine "
             "blocked by Windows Firewall.", "",
             f"- Online run: **{summary(online)}**"]
    if offline:
        lines.append(f"- Offline run (firewall-blocked): **{summary(offline)}**")
    if a.unit:
        lines.append(f"- Unit tests: **{a.unit}**")
    lines += ["", "NOT TESTED means the check could not be performed on the test machine; the reason is given.", ""]
    for area, checks in areas.items():
        if area == "Visual":
            continue
        lines += [f"## {area}", ""]
        rows = [(c["Result"], c["Name"], off.get((c["Area"], c["Name"]), "—") if offline else "—", c["Detail"]) for c in checks]
        lines += [table(rows, ["Online", "Check", "Offline", "Detail"]), ""]
    with open(os.path.join(a.out, "FUNCTIONAL_TEST_REPORT.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")

    # ---------------- visual
    vis = [c for c in online["checks"] if c["Area"] in ("Visual", "Window")]
    shots_dir = os.path.join(a.evidence, "online", "screenshots")
    shots = sorted(f for f in os.listdir(shots_dir) if f.endswith(".png")) if os.path.isdir(shots_dir) else []
    m = online["metrics"]
    lines = ["# Visual test report", "", head + src, "",
             f"Screen {m.get('work_area', '?')} work area, display scale {m.get('dpi_scale', '?')}, default window {m.get('default_window', '?')}.", "",
             "Layout checks walk every visible text element and button and fail when one is clipped by its container, "
             "overlaps a sibling or falls outside the window.", "",
             table([(c["Result"], c["Name"], c["Detail"]) for c in vis], ["Result", "Check", "Detail"]), "",
             "## Screenshots", "",
             "Taken by the self-test from the running application (window captures with `RenderTargetBitmap`; "
             "desktop captures for the floating lookup). Included in `test-evidence.zip`; a selection is in `docs/screenshots`.", ""]
    lines += [f"- `{s}`" for s in shots]
    with open(os.path.join(a.out, "VISUAL_TEST_REPORT.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")

    # ---------------- performance
    perf = [c for c in online["checks"] if c["Area"] in ("Performance", "Startup", "Stability")]
    entries = [c for c in online["checks"] if c["Name"].startswith("Entry '")]
    lines = ["# Performance report", "", head + src, "",
             "GitHub's standard Windows runners are modest virtual machines; a typical desktop PC is usually faster.", "",
             "## Application measurements", "",
             table([(k, v) for k, v in m.items()], ["Metric", "Value"]), "",
             "## Checks", "", table([(c["Result"], c["Name"], c["Detail"]) for c in perf], ["Result", "Check", "Detail"]), "",
             "## Time to display test words", "",
             "From pressing Enter until the entry is laid out (includes database read, decompression and rendering).", "",
             table([(c["Name"].split("'")[1], c["Detail"]) for c in entries], ["Word", "Detail"]), ""]
    bench = os.path.join(a.evidence, "core-benchmark.txt")
    if os.path.exists(bench):
        with open(bench, encoding="utf-8") as fh:
            lines += ["## Core library benchmark against the real database", "", "```", fh.read().strip(), "```", ""]
    with open(os.path.join(a.out, "PERFORMANCE_REPORT.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")
    print("reports written to", a.out)


if __name__ == "__main__":
    main()
