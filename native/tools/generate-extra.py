"""Builds native/data/extra.json from data files in src/Tweaks (DND, priority list, features, Defender rows)."""
import base64
import importlib.util
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
spec = importlib.util.spec_from_file_location("gen", os.path.join(HERE, "generate-registry-tweaks.py"))
gen = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gen)
TWEAKS = os.path.join(ROOT, "src", "Tweaks")


def hexbytes(s):
    return [int(x, 16) for x in str(s).split(",") if x.strip()]


def parse_rows(rel):
    path = os.path.join(TWEAKS, rel)
    data = gen.parse_file(path) or {}
    rows = []
    for r in data.get("Registry") or []:
        if not isinstance(r, dict):
            continue
        row = {}
        for key in ("Path", "Name", "Type", "Value", "Default"):
            if key in r:
                v = r[key]
                if isinstance(v, dict):
                    v = None
                if key == "Value" and isinstance(v, list) and all(isinstance(x, int) for x in v):
                    v = {"bytes": v}
                if key == "Default" and isinstance(v, list) and all(isinstance(x, int) for x in v):
                    v = {"bytes": v}
                row[key.lower()] = v
        if "path" in row:
            rows.append(row)
    return rows


def main():
    extra = {}
    dnd = gen.parse_file(os.path.join(TWEAKS, "Customize/Notifications/Files/do-not-disturb.psd1")) or {}
    extra["dnd"] = {
        "cache": [
            {"key": r["Key"], "off": hexbytes(r["Off"]), "default": hexbytes(r["Default"])}
            for r in dnd.get("Cache", [])
        ],
        "rules": [
            {"key": r["Key"], "off": hexbytes(r["Off"]), "default": hexbytes(r["Default"])}
            for r in dnd.get("Rules", [])
        ],
        "focus": {"key": dnd["Focus"]["Key"], "off": hexbytes(dnd["Focus"]["Off"])},
    }
    txt = open(
        os.path.join(TWEAKS, "Customize/Notifications/Files/priority-notifications.txt"),
        encoding="utf-8-sig",
    ).read()
    txt = re.sub(r"\\\r?\n\s*", "", txt)
    m = re.search(r'"Data"=hex\([0-9a-fA-F]+\):([0-9a-fA-F,]+)', txt)
    extra["priority_notifications"] = hexbytes(m.group(1)) if m else []
    feat = gen.parse_file(os.path.join(TWEAKS, "Advanced/Features/Files/Features.psd1")) or {}
    extra["features"] = {}
    for k, v in feat.items():
        if not isinstance(v, dict):
            continue
        extra["features"][k] = {
            "payload": bool(v.get("Payload")),
            "features": [
                {"name": f["Name"], "default": f["Default"]}
                for f in (v.get("Features") or [])
                if isinstance(f, dict)
            ],
        }
    extra["defender_settings"] = {"registry": parse_rows("Advanced/Security/Files/defender-settings.psd1")}
    extra["defender_off"] = {"registry": parse_rows("Advanced/Security/Files/defender-off.psd1")}
    os.makedirs(os.path.join(ROOT, "native", "data"), exist_ok=True)
    with open(os.path.join(ROOT, "native", "data", "extra.json"), "w", encoding="utf-8") as f:
        json.dump(extra, f, indent=1)
    print(
        "extra: dnd rules",
        len(extra["dnd"]["rules"]),
        "features",
        len(extra["features"]),
        "defender settings rows",
        len(extra["defender_settings"]["registry"]),
        "defender off rows",
        len(extra["defender_off"]["registry"]),
    )


if __name__ == "__main__":
    main()
