import argparse
import io
import re
import subprocess
import zipfile
from collections import Counter
from pathlib import Path


TARGET = Path(__file__).resolve().parents[1] / "umbrella-lua" / "references" / "extended"
SECTIONS = ("framework", "helpers", "integrations", "runtime", "types")
FIELD = re.compile(r"(\w+\??|\[integer\]) (fun\([^)]*\): [\w.|]+(?:, [\w.|]+)*|table<[^>]+>|[\w.\[\]|?]+)(?: .*)?")
PARAM = re.compile(r"(\w+\??|\.\.\.) ([\w.\[\]|?]+)(?: .*)?")
FUNCTION = re.compile(r"function ([\w.]+)\(([\w., ]*)\) end")


def signature(name, params, returns):
    if params and params[0][0] == "self":
        owner, fn = name.rsplit(".", 1)
        name = f"{owner}:{fn}"
        params = params[1:]
    args = [f"[{key[:-1]}: {kind}]" if key.endswith("?") else f"{key}: {kind}" for key, kind in params]
    result = " -> " + ", ".join(returns) if returns else ""
    return f"{name}({', '.join(args)}){result}"


def parse(path, source):
    owner = variable = replacement = None
    fields, params, returns, overloads = [], [], [], []
    for line_no, line in enumerate(source.splitlines(), 1):
        where = f"{path}:{line_no}"
        if not line or line == "---@meta" or line == "return Builder":
            continue
        if match := re.match(r"---Deprecated wrapper for ([\w.]+)\. ", line):
            replacement = match[1]
            continue
        if line.startswith("---") and not line.startswith("---@"):
            continue
        if line.startswith("---@class ") and not owner:
            owner = line.removeprefix("---@class ")
            class_line = where
        elif line.startswith("---@field ") and owner:
            match = FIELD.fullmatch(line.removeprefix("---@field "))
            if not match:
                raise ValueError(f"{where} invalid field")
            fields.append((*match.groups(), where))
        elif line.startswith("---@type ") and not variable:
            variable = line.split()[1]
        elif line.startswith("---@param "):
            match = PARAM.fullmatch(line.removeprefix("---@param "))
            if not match:
                raise ValueError(f"{where} invalid parameter")
            params.append(match.groups())
        elif line.startswith("---@return "):
            returns.append(line.split()[1])
        elif match := re.fullmatch(r"---@overload fun\((.*?)\): ([\w.|]+)", line):
            args = [tuple(arg.split(": ", 1)) for arg in match[1].split(", ") if arg]
            overloads.append((args, match[2], where))
        elif match := re.fullmatch(r"(local )?([\w.]+) = \{\}", line):
            name = match[2]
            if not owner or name != owner.partition(":")[0] or params or returns:
                raise ValueError(f"{where} unexpected class definition")
            yield "type" if match[1] else "module", owner, class_line
            for key, kind, loc in fields:
                sep = "" if key.startswith("[") else "."
                yield "field", f"{name}{sep}{key}: {kind}", loc
            for args, result, loc in overloads:
                if match[1]:
                    yield "instance-call", signature(name + ":__call", args, [result]), loc
                else:
                    yield "constructor", signature(name, args, [result]), loc
            owner = None
            fields.clear()
            overloads.clear()
        elif match := re.fullmatch(r"(\w+) = nil", line):
            if not variable:
                raise ValueError(f"{where} missing global type")
            yield "global", f"{match[1]}: {variable}", where
            variable = None
        elif match := FUNCTION.fullmatch(line):
            name = match[1]
            if [key.rstrip("?") for key, _ in params] != [p for p in match[2].split(", ") if p]:
                raise ValueError(f"{where} parameters disagree with the declaration")
            text = signature(name, params, returns)
            if replacement:
                if "." not in replacement:
                    replacement = name.rsplit(".", 1)[0] + "." + replacement
                yield "deprecated", text, where, replacement
                replacement = None
            else:
                yield "function", text, where
            for args, result, loc in overloads:
                yield "overload", signature(name, args, [result]), loc
            params.clear()
            returns.clear()
            overloads.clear()
        else:
            raise ValueError(f"{where} unsupported declaration")
    if owner or variable or replacement or fields or params or returns or overloads:
        raise ValueError(f"{path} unfinished declaration")


def base_functions():
    names = set()
    declarations = set()
    for path in (TARGET.parent / "api").glob("*.md"):
        fenced = False
        for line in path.read_text(encoding="utf-8-sig").splitlines():
            if line.startswith(("~~~", "```")):
                fenced = not fenced
            if fenced or not re.fullmatch(r"[\w.:]+\(.*\)(?: -> .*)?", line):
                continue
            if line in declarations:
                raise ValueError(f"{path}: duplicate signature {line}")
            declarations.add(line)
            names.add(line.partition("(")[0].replace(":", "."))
    if not names:
        raise ValueError("Missing base API")
    return names


def unique_entries(rows):
    base = base_functions()
    owners = {key.partition(".")[0] for key in base if "." in key}
    modules = {text for kind, text, *_ in rows if kind == "module"}
    constructors = {text.partition("(")[0] for kind, text, *_ in rows if kind == "constructor"}
    calls = {text for kind, text, *_ in rows if kind == "instance-call"}
    for row in rows:
        kind, text, location, *_ = row
        name = text.partition("(")[0].replace(":", ".")
        if kind == "field":
            key, _, value = text.partition(": ")
            if key == value and key in modules:
                continue
        if kind == "module" and (text in owners or text in constructors):
            continue
        if kind == "instance-call":
            continue
        if kind == "function" and text in calls:
            calls.remove(text)
            yield "instance-call", text, location
            continue
        if kind in {"function", "deprecated", "overload"} and name in base:
            continue
        yield row
    if calls:
        raise ValueError(f"Unmatched instance calls: {calls}")


def catalog(repo):
    def git(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args])

    commit = git("rev-parse", "HEAD").decode("ascii").strip()
    rows = []
    with zipfile.ZipFile(io.BytesIO(git("archive", "--format=zip", commit))) as archive:
        files = sorted(path for path in archive.namelist() if path.endswith(".lua"))
        for path in files:
            rows.extend(parse(path, archive.read(path).decode("utf-8-sig")))
    names = [text.partition("(")[0].replace(":", ".") for kind, text, *_ in rows if kind in {"function", "deprecated"}]
    if not names or len(set(names)) != len(names):
        raise ValueError("Missing or duplicate API functions")
    rows = list(unique_entries(rows))
    counts = Counter(row[0] for row in rows)
    added = counts["function"] + counts["deprecated"] + counts["instance-call"]
    print(commit, len(files), "files,", len(names), "functions,", len(names) - added, "in base,", added, "added")
    print(dict(counts))
    sections = {section: [] for section in SECTIONS}
    for row in rows:
        section = row[2].partition("/")[0]
        if section not in sections:
            raise ValueError(f"Unknown source section: {section}")
        sections[section].append("\t".join(row))
    result = {}
    for section, entries in sections.items():
        if not entries or len(entries) != len(set(entries)):
            raise ValueError(f"Missing or duplicate entries in {section}")
        header = f"kq7v/Umbrella-API\t{commit}\t{len(entries)}"
        result[TARGET / f"{section}.tsv"] = ("\n".join([header, *entries]) + "\n").encode("utf-8")
    return result


def main():
    parser = argparse.ArgumentParser(description="Index the local HEAD of kq7v/Umbrella-API")
    parser.add_argument("repo", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    data = catalog(args.repo)
    if args.check:
        for path, content in data.items():
            if not path.exists() or path.read_bytes().replace(b"\r\n", b"\n") != content:
                parser.error(f"{path} does not match the selected commit")
    else:
        TARGET.mkdir(parents=True, exist_ok=True)
        for path, content in data.items():
            path.write_bytes(content)


if __name__ == "__main__":
    main()
