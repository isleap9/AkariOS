"""Generates native/data/apps.json from the PowerShell app definitions in ../src/Tweaks/Apps."""
import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "..", "src", "Tweaks", "Apps")


def read(path):
    with open(path, encoding="utf-8-sig", errors="ignore") as f:
        return f.read()


def pstr(text):
    return text.replace("''", "'")


def field(text, name):
    m = re.search(r"(?m)^\s{4}" + re.escape(name) + r"\s*=\s*(.*?)\s*$", text)
    return m.group(1) if m else ""


def sfield(text, name):
    v = field(text, name)
    if len(v) >= 2 and v[0] == "'" and v[-1] == "'":
        return pstr(v[1:-1])
    return ""


def bfield(text, name):
    return field(text, name).lower() == "$true"


def listfield(text, name):
    v = field(text, name)
    return [pstr(x) for x in re.findall(r"'((?:[^']|'')*)'", v)]


def parse_rows(path):
    rows = []
    for line in read(path).splitlines():
        if "@{ Name" not in line:
            continue
        row = {"keep": False}
        for m in re.finditer(r"(\w+)\s*=\s*(?:'((?:[^']|'')*)'|(%s|%s))" % (r"\$true", r"\$false"), line):
            key = m.group(1)
            if m.group(2) is not None:
                val = pstr(m.group(2))
            else:
                val = m.group(3) == "$true"
            row[key.lower()] = val
        rows.append(row)
    return rows


def parse_keep_names(path):
    text = read(path)
    m = re.search(r"KeepNames\s*=\s*(.*?)(?:\r?\n\s{4}Entries|\r?\n\})", text, re.S)
    if not m:
        return []
    return [pstr(x) for x in re.findall(r"'((?:[^']|'')*)'", m.group(1))]


def parse_install():
    base = os.path.join(SRC, "Install")
    apps = []
    for f in sorted(os.listdir(base)):
        if not f.endswith(".ps1"):
            continue
        text = read(os.path.join(base, f))
        tid = sfield(text, "Id")
        winget = listfield(text, "Winget")
        if tid == "store":
            kind = "store_group"
        elif winget:
            kind = "winget"
        else:
            kind = "custom"
        app = {
            "id": tid,
            "name": sfield(text, "Name"),
            "description": sfield(text, "Description"),
            "appType": sfield(text, "AppType"),
            "risk": sfield(text, "Risk") or "Safe",
            "akarios": bfield(text, "AkariOS"),
            "kind": kind,
            "winget": winget,
            "wingetSource": sfield(text, "WingetSource") or "winget",
            "removeWith": sfield(text, "RemoveWith"),
            "package": sfield(text, "Package"),
            "storeId": sfield(text, "StoreId"),
            "before": bool(re.search(r"(?m)^\s{4}Before\s*=", text)),
            "after": bool(re.search(r"(?m)^\s{4}After\s*=", text)),
        }
        apps.append(app)
    return apps


def parse_remove():
    base = os.path.join(SRC, "Remove")
    actions = []
    for f in sorted(os.listdir(base)):
        if not f.endswith(".ps1"):
            continue
        text = read(os.path.join(base, f))
        if "Kind        = 'Group'" in text or "Kind = 'Group'" in text:
            continue
        actions.append(
            {
                "id": sfield(text, "Id"),
                "name": sfield(text, "Name"),
                "description": sfield(text, "Description"),
                "risk": sfield(text, "Risk") or "Safe",
                "keep": bfield(text, "Keep"),
                "confirm": sfield(text, "Confirm"),
            }
        )
    return actions


def rows_to_entries(rows, with_store=False):
    out = []
    for r in rows:
        out.append(
            {
                "name": r.get("name", ""),
                "display": r.get("display", r.get("name", "")),
                "description": r.get("description", ""),
                "risk": r.get("risk", "Safe"),
                "keep": bool(r.get("keep", False)),
                "storeId": r.get("storeid", "") if with_store else "",
            }
        )
    return out


def main():
    appx_rows = parse_rows(os.path.join(SRC, "Remove", "Appx.psd1"))
    cap_rows = parse_rows(os.path.join(SRC, "Remove", "Capabilities.psd1"))
    feat_rows = parse_rows(os.path.join(SRC, "Remove", "Features.psd1"))
    store_rows = parse_rows(os.path.join(SRC, "Install", "StoreApps.psd1"))
    data = {
        "install": parse_install(),
        "remove": parse_remove(),
        "appx": {
            "entries": rows_to_entries(appx_rows),
            "keep": [r["name"] for r in appx_rows if r.get("keep")],
        },
        "capability": {
            "entries": rows_to_entries(cap_rows),
            "keepNames": parse_keep_names(os.path.join(SRC, "Remove", "Capabilities.ps1")),
        },
        "feature": {
            "entries": rows_to_entries(feat_rows),
            "keepNames": parse_keep_names(os.path.join(SRC, "Remove", "Features.ps1")),
        },
        "store": {"entries": rows_to_entries(store_rows, True)},
    }
    out = os.path.join(ROOT, "data", "apps.json")
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    print(
        "install", len(data["install"]),
        "remove", len(data["remove"]),
        "appx", len(data["appx"]["entries"]),
        "capability", len(data["capability"]["entries"]),
        "feature", len(data["feature"]["entries"]),
        "store", len(data["store"]["entries"]),
    )


if __name__ == "__main__":
    main()
