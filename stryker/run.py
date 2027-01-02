#!/usr/bin/env python3
"""
Runs Stryker.NET, repeating only what the changes since the stored results can affect:
  - the files that changed;
  - the files covered by the tests of a test file that changed.
The results of the other files are taken from the stored ones, so the score is always that of the whole project. Everything is
repeated without stored results, with --full, and when something changed that all the tests share: their infrastructure, a new test
file, a project file or a package. A change in the code that a mutated file uses is not seen.

What Stryker.NET offers for this is not used. "since" does not notice when a test is removed, and "with-baseline", which is
experimental, skips all the mutants and succeeds when there are no stored results.

Usage: stryker/run.py [--full] <config> [options of Stryker]     e.g. stryker/run.py unit-services --concurrency 4
"""
import fnmatch
import json
import os
import shutil
import subprocess
import sys
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
NOTICED = ("Killed", "Timeout")
MISSED = ("Survived", "NoCoverage")


def git(*args):
    result = subprocess.run(["git", "-c", "core.quotepath=off", *args], cwd=ROOT, capture_output=True, text=True, encoding="utf-8")
    return result.stdout.strip() if result.returncode == 0 else None


def relative(name):
    path = name.replace("\\", "/")
    return os.path.relpath(path, ROOT).replace("\\", "/") if os.path.isabs(path) else path


class Config:
    def __init__(self, name):
        self.name = name
        config = json.loads((HERE / f"{name}.json").read_text(encoding="utf-8"))["stryker-config"]
        self.threshold = config["thresholds"]["break"]
        self.mutate = config["mutate"]
        self.project = Path(config["project"]).stem + "/"
        self.tests = [relative(str((HERE / test).resolve().parent)) + "/" for test in config["test-projects"]]

    def mutates(self, file):
        def matches(pattern):
            return fnmatch.fnmatchcase("/" + file[len(self.project):], pattern.replace("**/", "*/"))

        return file.startswith(self.project) and file.endswith(".cs") \
            and any(matches(p) for p in self.mutate if not p.startswith("!")) \
            and not any(matches(p[1:]) for p in self.mutate if p.startswith("!"))


def run_stryker(config, options, skip=()):
    """Returns the mutants of each file, and the files covered by each test file."""
    output = HERE / "StrykerOutput" / config.name
    shutil.rmtree(output, ignore_errors=True)
    command = ["dotnet", "stryker", "--config-file", f"{config.name}.json", "--output", str(output), *options]
    if skip:
        # the score is checked here, because that of Stryker has only what it tested
        command += ["--break-at", "0"]
        for pattern in config.mutate + ["!**/" + file[len(config.project):] for file in skip]:
            command += ["--mutate", pattern]
    # a score that is too low is an error for Stryker, but there is a report
    subprocess.run(command, cwd=HERE)
    return read_report(config, output)


def read_report(config, output):
    report = json.loads((output / "reports" / "mutation-report.json").read_text(encoding="utf-8-sig"))

    test_file = {test["id"]: relative(name) for name, file in report["testFiles"].items() for test in file["tests"]}
    files, covers = {}, {name: set() for name in test_file.values()}
    for name, file in report["files"].items():
        name = relative(name)
        if not config.mutates(name):
            continue
        files[name] = []
        for mutant in file["mutants"]:
            start = mutant["location"]["start"]
            files[name].append({
                "status": mutant["status"], "line": start["line"], "column": start["column"],
                "mutator": mutant["mutatorName"], "replacement": " ".join((mutant.get("replacement") or "").split())[:120]})
            for test in {*(mutant.get("coveredBy") or []), *(mutant.get("killedBy") or [])}:
                covers[test_file[test]].add(name)
    return files, covers


def select(config, stored):
    """Returns the files to test again, or None when that is everything."""
    if git("cat-file", "-e", stored["commit"] + "^{commit}") is None:
        print(f"The commit of the stored results, {stored['commit']}, is not here")
        return None
    changed = git("diff", "--name-only", "--no-renames", stored["commit"], "--").splitlines()
    changed += git("ls-files", "--others", "--exclude-standard").splitlines()
    selected = set()
    for file in changed:
        in_tests = file.startswith(tuple(config.tests))
        if file in stored["tests"]:
            selected.update(stored["tests"][file])
        elif in_tests or file in ("Directory.Build.props", "global.json", "stryker/run.py", f"stryker/{config.name}.json") \
                or (file.startswith(config.project) and not file.endswith(".cs")):
            print(f"All the tests depend on {file}")
            return None
        elif config.mutates(file):
            selected.add(file)
    return selected


def run(config, options, stored):
    selected = select(config, stored) if stored else None
    if selected is None:
        print("Testing everything", flush=True)
        return run_stryker(config, options)

    files = {name: file for name, file in stored["files"].items() if (ROOT / name).exists()}
    covers = {name: set(covered) for name, covered in stored["tests"].items()}
    selected = {name for name in selected if (ROOT / name).exists()}
    if not selected:
        print(f"Nothing that matters here changed since {stored['commit']}")
        return files, covers

    # a pattern can also match a file with the same name in another folder
    def is_also_selected(name):
        return any(("/" + other).endswith("/" + name[len(config.project):]) for other in selected)

    skip = [name for name in files if not is_also_selected(name)]
    print(f"Testing what changed since {stored['commit']}:\n  " + "\n  ".join(sorted(selected)), flush=True)
    new_files, new_covers = run_stryker(config, options, skip)
    missing = (selected & files.keys()) - new_files.keys()
    if missing:
        print(f"Stryker left out {', '.join(sorted(missing))}: testing everything", flush=True)
        return run_stryker(config, options)

    tested = new_files.keys() - set(skip)
    files.update({name: new_files[name] for name in tested})
    return files, {name: (covers.get(name, set()) - tested) | (new_covers.get(name, set()) & tested)
                   for name in new_covers.keys() | covers.keys() if (ROOT / name).exists()}


def main():
    args = [arg for arg in sys.argv[1:] if arg != "--full"]
    if not args:
        print(__doc__)
        return 2
    config, options = Config(args[0]), args[1:]
    store = HERE / "results" / f"{config.name}.json"
    stored = json.loads(store.read_text(encoding="utf-8")) if store.exists() and "--full" not in sys.argv else None
    files, covers = run(config, options, stored)

    count = Counter(mutant["status"] for file in files.values() for mutant in file)
    noticed, missed = sum(count[s] for s in NOTICED), sum(count[s] for s in MISSED)
    if noticed + missed == 0:
        print("No mutant was tested: something is wrong")
        return 1

    # only of committed code: the next changes are searched from the commit
    if git("status", "--porcelain") == "":
        store.parent.mkdir(exist_ok=True)
        content = {"commit": git("rev-parse", "HEAD"), "files": files, "tests": {k: sorted(v) for k, v in sorted(covers.items())}}
        store.write_text(json.dumps(content, indent=1), encoding="utf-8")
    else:
        print("The results are not stored, because there are changes that are not committed")

    if missed:
        print("\nNot noticed by any test:")
    for name, file in files.items():
        for m in file:
            if m["status"] in MISSED:
                print(f"  [{m['status']}] {name}:{m['line']}:{m['column']} {m['mutator']} -> {m['replacement']}")
    score = 100 * noticed / (noticed + missed)
    summary = f"{config.name}: {score:.2f}% of {noticed + missed} changes noticed (at least {config.threshold}%)"
    print(f"\n{summary}, {dict(count)}")
    if "GITHUB_STEP_SUMMARY" in os.environ:
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as file:
            file.write(f"{summary}\n\n")
    return 0 if score >= config.threshold else 1


if __name__ == "__main__":
    sys.exit(main())
