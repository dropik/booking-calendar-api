#!/usr/bin/env python3
"""
Hand-written mutation checks.

Every mutation in a spec file is applied to a copy of the repository, the tests
it targets are run, and the mutation must make at least one of them fail.
Afterwards every test method of the targeted test classes must have failed for
at least one mutation, i.e. no test is kept that was never seen failing.

Spec files are JSON lists of objects:
  {
    "file":    "BookingCalendarApi.Services/UserService.cs",  # repository relative
    "find":    "if (existingUser != null)",                   # must occur exactly once (or use "occurrence")
    "replace": "if (existingUser == null)",
    "tests":   "UserServiceTests",                            # dotnet test filter: FullyQualifiedName~<tests>
    "occurrence": 2                                           # optional, 1-based, when "find" is not unique
  }
An optional "project" key overrides the test project (defaults to the unit tests).
A mutation with a "skip" key (the reason, e.g. an equivalent mutant) is documented but not run.

With --since <commit> only what the changes since that commit can affect is run:
  - the mutations of a changed file, and the mutations that were added;
  - all the mutations of a test class when its file changed, or when one of them was changed or removed.
It does not see a change in the code that a mutated file uses, in what the tests share or in the packages.

Usage: tests/mutation-checks/run.py [--workers N] [--check] [--since COMMIT] spec.json [spec.json ...]
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_PROJECT = "tests/BookingCalendarApi.UnitTests"
FAILED_RE = re.compile(r"^\s+Failed (\S+?)(\(.*\))? \[", re.M)
# a mutation can make a loop endless: it must run out of this memory (2 GB, in hexadecimal), not of that of the machine
TEST_ENV = {**os.environ, "DOTNET_GCHeapHardLimit": "80000000"}
COPY_IGNORE = shutil.ignore_patterns(".git", "bin", "obj", "StrykerOutput", "TestResults")


def method_of(test_name):
    return test_name.split("(")[0]


def apply(text, mutation):
    find, occurrence = mutation["find"], mutation.get("occurrence")
    count = text.count(find)
    if occurrence is None:
        if count != 1:
            raise ValueError(f"'find' occurs {count} times (expected exactly once)")
        occurrence = 1
    elif occurrence > count:
        raise ValueError(f"'find' occurs {count} times, occurrence {occurrence} requested")
    index = -1
    for _ in range(occurrence):
        index = text.index(find, index + 1)
    return text[:index] + mutation["replace"] + text[index + len(find):]


def run_tests(workdir, project, test_filter):
    result = subprocess.run(
        ["dotnet", "test", project, "--nologo", "--filter", f"FullyQualifiedName~{test_filter}",
         "--logger", "console;verbosity=normal"],
        cwd=workdir, env=TEST_ENV, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return result.returncode, result.stdout + result.stderr


def list_tests(project):
    result = subprocess.run(["dotnet", "test", project, "--nologo", "--list-tests"],
                            cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace", check=True)
    return [line.strip() for line in result.stdout.splitlines() if line.startswith("    ")]


def unproved(tests, failed, filters, whole):
    """The tests that never failed. Left out are those that a mutation which was not run may prove."""
    # same "contains" semantics as the FullyQualifiedName~ filter used to run them
    return sorted({method_of(t) for t in tests
                   if any(f in t for f in whole) and not any(f in t for f in filters - whole)} - failed)


def load(text, stem):
    """The mutations of a spec file, with the defaults filled in."""
    mutations = json.loads(text)
    for i, mutation in enumerate(mutations):
        mutation.setdefault("project", DEFAULT_PROJECT)
        mutation["id"] = f"{stem}#{i + 1}"
    return mutations


def git(*args, check=True):
    result = subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", check=check)
    return result.stdout if result.returncode == 0 else ""


def classes_in(text):
    """Full names of the classes in a C# file."""
    namespace = re.search(r"^\s*namespace\s+([\w.]+)", text, re.M)
    prefix = f"{namespace.group(1)}." if namespace else ""
    return [prefix + name for name in re.findall(r"\bclass\s+(\w+)", text)]


def select_changed(mutations, specs, commit):
    """Returns the mutations that the changes since the commit can affect, and the groups (project, tests) of them that are whole."""
    changed = set(git("diff", "--name-only", "--no-renames", commit, "--").splitlines())
    changed.update(git("ls-files", "--others", "--exclude-standard").splitlines())

    # the former text too: a test that was removed may have been the only one to notice a mutation
    changed_classes = {}
    for file in changed:
        if file.endswith(".cs") and file.startswith("tests/"):
            path = ROOT / file
            now = path.read_text(encoding="utf-8-sig") if path.exists() else ""
            classes = classes_in(now) + classes_in(git("show", f"{commit}:{file}", check=False))
            changed_classes.setdefault("/".join(file.split("/")[:2]), set()).update(classes)

    def content(mutation):
        return json.dumps({key: value for key, value in mutation.items() if key != "id"}, sort_keys=True)

    def group(mutation):
        return mutation["project"], mutation["tests"]

    before = {}
    for spec in specs:
        path = Path(spec).resolve().relative_to(ROOT).as_posix()
        for mutation in load(git("show", f"{commit}:{path}", check=False) or "[]", Path(spec).stem):
            if "skip" not in mutation:
                before[content(mutation)] = group(mutation)
    now = {content(mutation) for mutation in mutations}

    whole = {group for text, group in before.items() if text not in now}
    for project, tests in {group(mutation) for mutation in mutations}:
        if any(tests in name for name in changed_classes.get(project, ())):
            whole.add((project, tests))

    selected = [m for m in mutations if group(m) in whole or m["file"] in changed or content(m) not in before]
    return selected, whole


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("specs", nargs="+")
    parser.add_argument("--workers", type=int, default=1)
    parser.add_argument("--check", action="store_true", help="only validate that every mutation applies")
    parser.add_argument("--since", metavar="COMMIT", help="run only what the changes since this commit can affect")
    args = parser.parse_args()

    mutations = []
    for spec in args.specs:
        for mutation in load(Path(spec).read_text(encoding="utf-8"), Path(spec).stem):
            if "skip" in mutation:
                print(f"[SKIPPED] {mutation['id']} {mutation['file']}: {mutation['find'].strip()!r} ({mutation['skip']})")
                continue
            mutations.append(mutation)

    # sanity check every mutation before spending time on builds
    problems = []
    for m in mutations:
        try:
            apply((ROOT / m["file"]).read_text(encoding="utf-8-sig"), m)
        except (ValueError, FileNotFoundError) as error:
            problems.append(f"{m['id']} {m['file']}: {error}")
    if problems:
        print("Invalid mutations:\n  " + "\n  ".join(problems))
        return 2
    if args.check:
        print(f"{len(mutations)} mutations apply cleanly")
        return 0

    groups = whole = {(m["project"], m["tests"]) for m in mutations}
    if args.since:
        total = len(mutations)
        mutations, whole = select_changed(mutations, args.specs, args.since)
        print(f"{len(mutations)} of {total} mutations can be affected by the changes since {args.since}")
        if not mutations:
            return 0

    workdirs = []
    for n in range(args.workers):
        workdir = Path(tempfile.mkdtemp(prefix=f"mutation-worker-{n}-"))
        shutil.rmtree(workdir)
        shutil.copytree(ROOT, workdir, ignore=COPY_IGNORE)
        workdirs.append(workdir)
    free = list(workdirs)
    lock = threading.Lock()

    def check(mutation):
        with lock:
            workdir = free.pop()
        try:
            target = workdir / mutation["file"]
            original = target.read_bytes()
            bom = original.startswith(b"\xef\xbb\xbf")
            target.write_bytes((b"\xef\xbb\xbf" if bom else b"") + apply(original.decode("utf-8-sig").replace("\r\n", "\n"), mutation).encode())
            try:
                code, output = run_tests(workdir, mutation["project"], mutation["tests"])
            finally:
                target.write_bytes(original)
        finally:
            with lock:
                free.append(workdir)
        failed = sorted({method_of(name) for name, _ in FAILED_RE.findall(output)})
        if re.search(r"error CS\d+", output):
            status = "COMPILE_ERROR"
        elif failed:
            status = "KILLED"
        elif code != 0:
            status = "ERROR"
        else:
            status = "SURVIVED"
        return mutation, status, failed, output

    results = []
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        for mutation, status, failed, output in pool.map(check, mutations):
            short = [f.split(".")[-1] for f in failed]
            print(f"[{status}] {mutation['id']} {mutation['file']}: {mutation['find'].strip()!r} -> {mutation['replace'].strip()!r}")
            if short:
                print(f"           failing: {', '.join(short)}")
            if status in ("ERROR", "COMPILE_ERROR"):
                print("\n".join(line for line in output.splitlines() if "error" in line.lower())[:2000])
            results.append((mutation, status, failed))
            sys.stdout.flush()

    for workdir in workdirs:
        shutil.rmtree(workdir, ignore_errors=True)

    exit_code = 0
    survived = [m for m, status, _ in results if status != "KILLED"]
    if survived:
        exit_code = 1
        print(f"\n{len(survived)} mutation(s) not killed: {', '.join(m['id'] for m in survived)}")

    for project in sorted({project for project, _ in whole}):
        failed = {name for mutation, _, names in results if mutation["project"] == project for name in names}
        never_failed = unproved(list_tests(project), failed, {f for p, f in groups if p == project}, {f for p, f in whole if p == project})
        if never_failed:
            exit_code = 1
            print(f"\nTests in {project} never failed under any mutation:\n  " + "\n  ".join(never_failed))

    print(f"\n{sum(1 for _, s, _ in results if s == 'KILLED')}/{len(results)} mutations killed")
    return exit_code


if __name__ == "__main__":
    sys.exit(main())
