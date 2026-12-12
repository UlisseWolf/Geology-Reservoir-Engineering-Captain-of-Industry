"""Checks Translations/*.json against AGENTS.md section 5.1. Exits with 1 on a problem.

- Only the 20 file names the game loads (LocalizationManager, game 0.8.8).
  English is the text in the code, so there is no en.json or en_GB.json.
- Each file is a JSON array of ["id", "text"] pairs without duplicate IDs.
- Every file has the same IDs.
- Every translation keeps the placeholders ({0}, {1}...) of the others.
- Every Loc.Str ID in Source/ ("GeologyReservoirEngineering.<name>") is
  translated, and no file keeps such an ID that the code no longer uses.

Run from the repository root: python3 .github/scripts/check_translations.py
"""

import json
import pathlib
import re
import sys

GAME_LANGUAGES = {
    "ca", "cs", "de", "es", "et", "fr", "hu", "it", "ja", "ko", "nb_NO", "nl",
    "pl", "pt_BR", "ru", "sv", "tr", "uk", "zh_Hans", "zh_Hant",
}
MOD_PREFIX = "GeologyReservoirEngineering."
PLACEHOLDER = re.compile(r"\{\d+\}")


def load(path: pathlib.Path, errors: list) -> dict:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (ValueError, UnicodeDecodeError) as e:
        errors.append(f"{path}: not valid UTF-8 JSON ({e}).")
        return {}
    entries = {}
    for i, entry in enumerate(data if isinstance(data, list) else []):
        if not (isinstance(entry, list) and len(entry) == 2 and all(isinstance(x, str) for x in entry)):
            errors.append(f"{path}: entry {i} is not an [\"id\", \"text\"] pair.")
            continue
        if entry[0] in entries:
            errors.append(f"{path}: duplicate ID {entry[0]}.")
        entries[entry[0]] = entry[1]
    if not isinstance(data, list):
        errors.append(f"{path}: must be a JSON array.")
    return entries


def code_string_ids(root: pathlib.Path) -> set:
    ids = set()
    for source in root.glob("Source/**/*.cs"):
        ids.update(re.findall(r'Loc\.Str\d?\(\s*"(' + re.escape(MOD_PREFIX) + r'[^"]+)"', source.read_text(encoding="utf-8")))
    return ids


def main() -> int:
    root = pathlib.Path.cwd()
    errors = []
    files = {p.stem: p for p in sorted((root / "Translations").glob("*.json"))}

    for lang in sorted(set(files) - GAME_LANGUAGES):
        errors.append(f"Translations/{lang}.json: the game never loads this file name.")
    for lang in sorted(GAME_LANGUAGES - set(files)):
        errors.append(f"Translations/{lang}.json: missing.")

    tables = {lang: load(path, errors) for lang, path in files.items() if lang in GAME_LANGUAGES}
    all_ids = set().union(*tables.values()) if tables else set()

    for lang, table in sorted(tables.items()):
        for missing in sorted(all_ids - set(table)):
            errors.append(f"Translations/{lang}.json: missing {missing}.")

    for string_id in sorted(all_ids):
        found = {lang: sorted(PLACEHOLDER.findall(t[string_id])) for lang, t in tables.items() if string_id in t}
        if len({tuple(v) for v in found.values()}) > 1:
            errors.append(f"{string_id}: placeholders differ between languages: {found}.")

    used = code_string_ids(root)
    for string_id in sorted(used - all_ids):
        errors.append(f"{string_id}: used in Source/ but not translated.")
    for string_id in sorted(i for i in all_ids if i.startswith(MOD_PREFIX) and i not in used):
        errors.append(f"{string_id}: translated but no longer used in Source/.")

    for error in errors:
        print(f"::error::{error}")
    print(f"{len(tables)} languages, {len(all_ids)} IDs: " + ("OK." if not errors else f"{len(errors)} problem(s)."))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
