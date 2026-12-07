#!/usr/bin/env python3
"""Static sanity checks for the WinUI 3 XAML.

The XAML compiler only runs on Windows, so this script catches the class of mistakes
that would otherwise surface only after a Windows build:

  * malformed XML
  * x:Class without a matching partial class (namespace + class)
  * event handlers referenced in XAML but missing in code-behind
  * StaticResource keys that are neither declared in project XAML nor known WinUI styles
  * duplicate x:Name values inside one file

Usage:  python3 scripts/validate-xaml.py [--verbose]
Exit code 0 = clean, 1 = problems found.
"""
from __future__ import annotations

import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
APP_DIR = ROOT / "src" / "NvVibranceGamma.App"
XAML_NAMESPACE = "{http://schemas.microsoft.com/winfx/2006/xaml}"

EVENT_ATTRIBUTES = {
    "Click",
    "DoubleTapped",
    "Checked",
    "Unchecked",
    "Tapped",
    "Toggled",
    "Loaded",
    "Unloaded",
    "SelectionChanged",
    "TextChanged",
    "ValueChanged",
    "ItemClick",
    "PointerPressed",
    "PointerReleased",
    "SizeChanged",
    "Closing",
    "Navigated",
    "NavigationFailed",
}

# Text styles provided by XamlControlsResources (plus a few framework keys).
BUILTIN_RESOURCES = {
    "TitleTextBlockStyle",
    "SubtitleTextBlockStyle",
    "BodyTextBlockStyle",
    "BodyStrongTextBlockStyle",
    "CaptionTextBlockStyle",
    "DisplayTextBlockStyle",
    "DefaultTextBlockStyle",
    "XamlControlsResources",
    "ControlCornerRadius",
    "OverlayCornerRadius",
    "AccentButtonStyle",
}

ERRORS: list[str] = []
WARNINGS: list[str] = []


def fail(message: str) -> None:
    ERRORS.append(message)


def warn(message: str) -> None:
    WARNINGS.append(message)


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def main() -> int:
    verbose = "--verbose" in sys.argv
    xaml_files = sorted(APP_DIR.rglob("*.xaml"))
    if not xaml_files:
        fail(f"No XAML files found under {APP_DIR}")
        return report()

    code_behind = {path: read(path) for path in APP_DIR.rglob("*.cs")}
    code_behind_text = "\n".join(code_behind.values())

    declared_keys: set[str] = set()
    parsed: dict[Path, ET.Element] = {}

    for path in xaml_files:
        try:
            tree = ET.parse(path)
        except ET.ParseError as error:
            fail(f"{rel(path)}: XML parse error: {error}")
            continue

        parsed[path] = tree.getroot()

    # 1) Collect resource keys from all dictionaries/pages.
    for path, root in parsed.items():
        for element in root.iter():
            key = element.get(f"{XAML_NAMESPACE}Key")
            if key:
                declared_keys.add(key)

    # 2) Per-file structural checks.
    for path, root in parsed.items():
        text = read(path)
        root_tag = root.tag.rsplit("}", 1)[-1]

        # Resource dictionaries are not pages and have no code-behind.
        if root_tag == "ResourceDictionary":
            for match in re.finditer(r"\{StaticResource\s+([A-Za-z0-9_.]+)\s*\}", text):
                key = match.group(1)
                if key in declared_keys or key in BUILTIN_RESOURCES:
                    continue
                fail(f"{rel(path)}: StaticResource '{key}' is not declared in project XAML")
            if verbose:
                print(f"ok  {rel(path)}")
            continue

        class_attr = root.get(f"{XAML_NAMESPACE}Class")
        if not class_attr:
            fail(f"{rel(path)}: missing x:Class")
            continue

        namespace, _, class_name = class_attr.rpartition(".")
        class_pattern = re.compile(rf"partial\s+class\s+{re.escape(class_name)}\b")
        namespace_pattern = re.compile(rf"namespace\s+{re.escape(namespace)}\b")

        matching = [
            cs_path
            for cs_path, content in code_behind.items()
            if class_pattern.search(content) and namespace_pattern.search(content)
        ]
        if not matching:
            fail(f"{rel(path)}: no code-behind partial class '{class_attr}' found")

        # Event handlers must exist in the matching code-behind (or anywhere in the app,
        # because handlers may be inherited from a base page).
        for element in root.iter():
            for attribute, value in element.attrib.items():
                if attribute.startswith("{"):
                    continue
                if attribute not in EVENT_ATTRIBUTES or not value:
                    continue
                handler = value.strip()
                if not re.search(rf"\b{re.escape(handler)}\s*\(", code_behind_text):
                    fail(f"{rel(path)}: event handler '{handler}' ({attribute}) not found in code-behind")

        # Duplicate x:Name in a single file would generate duplicate fields.
        names: dict[str, int] = {}
        for element in root.iter():
            name = element.get(f"{XAML_NAMESPACE}Name")
            if name:
                names[name] = names.get(name, 0) + 1
        for name, count in names.items():
            if count > 1:
                fail(f"{rel(path)}: duplicate x:Name '{name}' ({count} occurrences)")

        # StaticResource references gathered from raw text (covers attributes and setters).
        for match in re.finditer(r"\{StaticResource\s+([A-Za-z0-9_.]+)\s*\}", text):
            key = match.group(1)
            if key in declared_keys or key in BUILTIN_RESOURCES:
                continue
            fail(f"{rel(path)}: StaticResource '{key}' is not declared in project XAML")

        if verbose:
            print(f"ok  {rel(path)}")

    if not any("Styles.xaml" in rel(path) for path in parsed):
        warn("Themes/Styles.xaml was not found; custom styles may be missing.")

    return report()


def rel(path: Path) -> str:
    try:
        return str(path.relative_to(ROOT))
    except ValueError:
        return str(path)


def report() -> int:
    for message in ERRORS:
        print(f"ERROR {message}")
    for message in WARNINGS:
        print(f"WARN  {message}")

    if ERRORS:
        print(f"\n{len(ERRORS)} error(s), {len(WARNINGS)} warning(s).")
        return 1

    print(f"XAML validation passed ({len(WARNINGS)} warning(s)).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
