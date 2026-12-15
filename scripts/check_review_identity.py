"""Verify attribution of Human Review changes in the commits delivered by GitHub."""

import base64
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
import tempfile
from urllib.parse import quote


SHA = re.compile(r"[0-9a-f]{40}")
LOGIN = re.compile(r"[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*", re.ASCII)
HUMAN = re.compile(r"^\s*(?://|#|--|/\*|\*|<!--|;)\s*(?:Hairs|Broiler)-Human:\s*(.*?)\s*(?:\*/|-->)?$")
HUMAN_NOTES = re.compile(r"^\s*(?://|#|--|/\*|\*|<!--|;)\s*(?:Hairs|Broiler)-Human-Notes:")
MACHINE = re.compile(r"^\s*(?://|#|--|/\*|\*|<!--|;)\s*(?:Hairs|Broiler)-AI:")
COMMENT_PREFIXES = ("//", "#", "--", "/*", "*", "<!--", ";")
FINGERPRINT = re.compile(r"\bFingerprint=([0-9a-fA-F]{6})\b")
HUNK = re.compile(r"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@")
STALE = re.compile(r"STALE;\s*Previous=(.+)@([0-9a-fA-F]{6})")
RECORD_FIELD = re.compile(
    r"^\s*(?:[-*>]\s+)?(?:\*\*)?"
    r"(reviewer github login|reviewer github|reviewer handle|reviewer contact or profile|reviewer|status)"
    r"(?:\*\*)?:\s*(?:\*\*)?(.*?)\s*\**$", re.IGNORECASE | re.MULTILINE,
)
SOURCE_SUFFIXES = {".cs", ".fs", ".vb", ".c", ".h", ".cc", ".cpp", ".hpp", ".go", ".java", ".kt",
                   ".js", ".jsx", ".ts", ".tsx", ".py", ".rs", ".sh", ".ps1", ".swift", ".sql"}


class ReviewError(Exception):
    pass


def run(command, *, cwd=None, env=None, ok=(0,)):
    result = subprocess.run(command, cwd=cwd, env=env, capture_output=True, timeout=300)
    if result.returncode not in ok:
        detail = result.stderr.decode("utf-8", "replace").strip()
        raise ReviewError(f"{command[0]} failed ({result.returncode}): {detail}")
    return result.stdout


def git(repository, *args, **kwargs):
    return run(["git", *args], cwd=repository, **kwargs)


def commit_sha(value):
    if not isinstance(value, str) or not SHA.fullmatch(value):
        raise ReviewError("Expected a complete Git commit SHA in the event or API response")
    return value


def api(endpoint):
    return json.loads(run(["gh", "api", endpoint]))


def reviewer_login(value):
    if isinstance(value, str):
        value = value.strip().strip("`")
        if value.startswith("https://github.com/"):
            value = value.removeprefix("https://github.com/").removesuffix("/")
        value = value.removeprefix("@")
        if len(value) <= 39 and LOGIN.fullmatch(value):
            return value.casefold()
    raise ReviewError("Use the reviewer's GitHub login in the Human Review annotation")


def require_committer(commit, claim_logins, get_commit):
    metadata = get_commit(commit)
    committer = metadata.get("committer") or {}
    verification = metadata.get("commit", {}).get("verification") or {}
    if (metadata.get("sha") != commit or verification.get("verified") is not True
            or committer.get("type") != "User" or not committer.get("login")
            or committer["login"].casefold() == "web-flow"):
        raise ReviewError("Human Review changes require a verified signature and a GitHub user committer")
    login = reviewer_login(committer["login"])
    expected = {reviewer_login(value) for value in claim_logins}
    if expected != {login}:
        raise ReviewError(f"GitHub committer {login} does not match reviewer(s) {', '.join(sorted(expected))}")


def review_body(line):
    match = HUMAN.match(line)
    return match[1].strip() if match else None


def decision_parts(body):
    name, *fields = (part.strip() for part in body.split(";"))
    return name, fields


def preceding_fingerprint(lines, index):
    # The AI line belongs to the same header when only comment lines separate it from the decision.
    for line in reversed(lines[max(0, index - 8):index]):
        if review_body(line) is not None or not line.lstrip().startswith(COMMENT_PREFIXES):
            break
        if MACHINE.match(line):
            match = FINGERPRINT.search(line)
            return match[1].upper() if match else None
    return None


def generated_transition(previous, current, old_header, new_header):
    if previous is None or previous == "PENDING" or not old_header:
        return False
    prior_name, prior_fields = decision_parts(previous)
    if prior_name == "STALE":
        return False
    recorded_fields = [item for item in prior_fields if item.startswith("Fingerprint=")]
    if len(recorded_fields) > 1 or any(
        re.fullmatch(r"Fingerprint=(?:[0-9a-fA-F]{6}|TBF)", field) is None for field in recorded_fields
    ):
        return False
    prior_fingerprint = FINGERPRINT.search(previous)
    if match := STALE.fullmatch(current):
        recorded = prior_fingerprint[1].upper() if prior_fingerprint else old_header
        return match[1] == prior_name and match[2].upper() == recorded
    current_name, fields = decision_parts(current)
    prior_human_fields = [item for item in prior_fields if item != "Fingerprint=TBF"]
    return (prior_fingerprint is None and old_header == new_header
            and current_name == prior_name and fields == prior_human_fields + [f"Fingerprint={old_header}"])


def source_claims(before, after):
    if not any(marker in after for marker in ("Hairs-Human:", "Broiler-Human:", "Hairs-Human-Notes:", "Broiler-Human-Notes:")):
        return {}
    old_lines, new_lines = before.splitlines(), after.splitlines()
    with tempfile.TemporaryDirectory() as directory:
        old_path, new_path = Path(directory) / "before", Path(directory) / "after"
        old_path.write_text("".join(line + "\n" for line in old_lines), encoding="utf-8", newline="\n")
        new_path.write_text("".join(line + "\n" for line in new_lines), encoding="utf-8", newline="\n")
        patch = git(directory, "-c", "diff.algorithm=myers", "diff", "--no-index",
                    "--no-ext-diff", "--no-textconv", "--no-color", "--unified=0",
                    "--", str(old_path), str(new_path), ok=(0, 1)).decode("utf-8")
    claims = {}
    for line in patch.splitlines():
        if not (match := HUNK.match(line)):
            continue
        old_start, old_count, new_start, new_count = (int(value or 1) for value in match.groups())
        old_indices = list(range(old_start - 1, old_start - 1 + old_count))
        new_indices = list(range(new_start - 1, new_start - 1 + new_count))
        old_human_lines = [index for index in old_indices if review_body(old_lines[index]) is not None]
        new_human_lines = [index for index in new_indices if review_body(new_lines[index]) is not None]
        for index in new_human_lines:
            current = review_body(new_lines[index])
            if current == "PENDING":
                continue
            if len(old_human_lines) == len(new_human_lines) == 1:
                previous = old_human_lines[0]
                previous_body = review_body(old_lines[previous])
                if previous_body == current or generated_transition(
                    previous_body, current, preceding_fingerprint(old_lines, previous), preceding_fingerprint(new_lines, index)
                ):
                    continue
            stale = STALE.fullmatch(current)
            claims[f"line {index + 1}"] = stale[1] if stale else decision_parts(current)[0]
        for index in new_indices:
            if not HUMAN_NOTES.match(new_lines[index]):
                continue
            reviewer = None
            for previous_line in reversed(new_lines[:index]):
                if MACHINE.match(previous_line) or not previous_line.lstrip().startswith(COMMENT_PREFIXES):
                    break
                if (body := review_body(previous_line)) is not None:
                    if body != "PENDING":
                        stale = STALE.fullmatch(body)
                        reviewer = stale[1] if stale else decision_parts(body)[0]
                    break
            claims[f"note on line {index + 1}"] = reviewer
    return claims


def read_record(text):
    def unique_fields(pairs):
        fields = {}
        for key, value in pairs:
            if key in fields:
                raise ReviewError(f"Duplicate field in review record: {key!r}")
            fields[key] = value
        return fields

    document = json.loads(text, object_pairs_hook=unique_fields) if text else {}
    if not isinstance(document, dict):
        raise ReviewError("A file review must be a JSON object")
    return document


def review_notes(document):
    notes = {}
    for index, note in enumerate(document.get("notes", [])):
        note_id = str(note.get("id", index))
        if note_id in notes:
            raise ReviewError(f"Duplicate review note ID: {note_id!r}")
        notes[note_id] = note
    return notes


def file_review_claims(before, after):
    try:
        old = read_record(before)
        previous_notes = review_notes(old)
    except (ValueError, TypeError, AttributeError, ReviewError):
        old = {}
        previous_notes = {}
    new = read_record(after)
    fields = ("file", "status", "reviewer", "reviewedAt", "reviewedRevision", "reviewedContentHash")
    claims = {}
    if (new.get("status", "unreviewed") != "unreviewed" or new.get("reviewer")) and any(
        old.get(key) != new.get(key) for key in fields
    ):
        claims["file review"] = new.get("reviewer")
    for note_id, current in review_notes(new).items():
        previous = previous_notes.get(note_id, {})
        if {key: value for key, value in current.items() if key != "resolution"} != {
            key: value for key, value in previous.items() if key != "resolution"
        }:
            claims[f"note {note_id}"] = current.get("author")
        if (resolution := current.get("resolution")) and resolution != previous.get("resolution"):
            claims[f"resolution of note {note_id}"] = resolution.get("resolvedBy")
    return claims


def manual_review_claims(before, after):
    def fields(text):
        return {key.casefold(): value.strip() for key, value in RECORD_FIELD.findall(text)}

    previous, current = fields(before), fields(after)
    marker = "GENERATED - DO NOT EDIT MANUALLY."
    generated = marker in before[:400] and marker in after[:400]
    identities = ("reviewer github login", "reviewer github", "reviewer handle", "reviewer contact or profile", "reviewer")
    names = {key: current[key] for key in identities if key in current}
    if generated and all(previous.get(key) == current.get(key) for key in identities):
        return {}
    if name := next((names[key] for key in identities if names.get(key) and not names[key].startswith("_")), None):
        return {"manual review record": name}
    if re.match(r"(?:approved|accepted|verified)\b", current.get("status", ""), re.IGNORECASE):
        return {"manual review record": None}
    return {}


def blob_text(repository, mode, object_id, *, mandatory):
    if mode == "000000":
        return ""
    if mode not in ("100644", "100755"):
        if mandatory:
            raise ReviewError("Review records must be regular files")
        return ""
    content = git(repository, "cat-file", "blob", object_id)
    if content.startswith((b"\xff\xfe", b"\xfe\xff")):
        return content.decode("utf-16")
    if not mandatory and (b"\0" in content[:8000] or not any(
        marker in content for marker in (b"Hairs-Human", b"Broiler-Human")
    )):
        return ""
    return content.decode("utf-8-sig")


def changes_from(repository, commit, parent=None):
    args = ["diff-tree", "--no-commit-id", "--no-abbrev", "--raw", "-r", "-z",
            "--find-renames=100%", "--diff-filter=AMRT"]
    raw = git(repository, *args, *(["--root", commit] if parent is None else [parent, commit]))
    entries = iter(raw.rstrip(b"\0").split(b"\0")) if raw else iter(())
    claims = {}
    for record in entries:
        old_mode, new_mode, old_id, new_id, status = record[1:].decode("ascii").split()
        old_path = next(entries).decode("utf-8", "surrogateescape")
        path = next(entries).decode("utf-8", "surrogateescape") if status.startswith("R") else old_path
        if new_mode == "160000":
            continue
        file_path = PurePosixPath(path)
        parts = file_path.parts
        json_review = path.endswith(".review.json") and any(folder in parts for folder in (".hairs-review", ".broiler-review"))
        manual_review = parts[-1].casefold() == "human_review.md"
        required = json_review or manual_review
        old_file_path = PurePosixPath(old_path)
        old_source = old_file_path.suffix.casefold() in SOURCE_SUFFIXES
        if not required and (file_path.suffix.casefold() not in SOURCE_SUFFIXES or (status == "R100" and old_source)):
            continue
        before = blob_text(repository, old_mode, old_id, mandatory=False if old_mode == "120000" else required)
        after = blob_text(repository, new_mode, new_id, mandatory=required)
        if before == after and (old_path == path or (not required and old_source)):
            continue
        try:
            if json_review:
                found = file_review_claims("" if old_path != path else before, after)
            elif manual_review:
                found = manual_review_claims(before if old_file_path.name.casefold() == "human_review.md" else "", after)
            else:
                found = source_claims(before if old_source else "", after)
        except (ValueError, TypeError, AttributeError, ReviewError) as error:
            raise ReviewError(f"{path!r}: {error}") from error
        claims.update({(path, key): value for key, value in found.items()})
    return claims


def validate_range(repository, head, base, get_commit):
    commits = git(repository, "rev-list", "--reverse", "--topo-order", head,
                  *([f"^{base}"] if base else [])).decode("ascii").splitlines()
    failures = []
    checked = 0
    for commit in commits:
        parents = git(repository, "show", "-s", "--format=%P", commit).decode("ascii").split()
        try:
            claims = changes_from(repository, commit, parents[0] if parents else None)
            # A merge may carry a decision that was already present in either parent.
            for parent in parents[1:]:
                other = changes_from(repository, commit, parent)
                claims = {key: login for key, login in claims.items() if key in other}
            if claims:
                checked += 1
                try:
                    require_committer(commit, claims.values(), get_commit)
                except ReviewError as error:
                    locations = ", ".join(f"{path!r} ({where})" for path, where in claims)
                    raise ReviewError(f"{error}. Review changes: {locations}") from error
        except ReviewError as error:
            failures.append(f"{commit}: {error}")
    return len(commits), checked, failures


def event_range(event_name, event, repository):
    if event_name in ("pull_request_target", "workflow_dispatch"):
        if event_name == "pull_request_target":
            pull = event["pull_request"]
        else:
            number = str(event["inputs"]["pull_request"])
            if not re.fullmatch(r"[1-9][0-9]*", number):
                raise ReviewError("The pull request number must be a positive integer")
            pull = api(f"repos/{repository}/pulls/{number}")
        if output := os.environ.get("GITHUB_OUTPUT"):
            # Only numeric identifiers and SHAs cross the job boundary.
            with open(output, "a", encoding="utf-8") as stream:
                print(f"pr_number={int(pull['number'])}", file=stream)
                print(f"head_sha={commit_sha(pull['head']['sha'])}", file=stream)
                print(f"base_sha={commit_sha(pull['base']['sha'])}", file=stream)
        return commit_sha(pull["head"]["sha"]), commit_sha(pull["base"]["sha"])
    if event_name != "push":
        raise ReviewError(f"Unsupported GitHub event {event_name!r}")
    head = commit_sha(event["after"])
    old = commit_sha(event["before"])
    if head == "0" * 40:
        return None, None
    if old != "0" * 40:
        return head, old
    branch = event["repository"]["default_branch"]
    if event["ref"] == f"refs/heads/{branch}":
        return head, None
    base = api(f"repos/{repository}/git/ref/heads/{quote(branch, safe='')}")["object"]["sha"]
    return head, commit_sha(base)


def main():
    repository = os.environ["GITHUB_REPOSITORY"]
    if not re.fullmatch(r"Broiler-Platform/[a-zA-Z0-9._-]+", repository):
        raise ReviewError("Unexpected GitHub repository")
    event = json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8"))
    head, base = event_range(os.environ["GITHUB_EVENT_NAME"], event, repository)
    if not head:
        print("Deleted ref has no commits to review.")
        return 0
    token = base64.b64encode(f"x-access-token:{os.environ['GH_TOKEN']}".encode()).decode()
    git_env = dict(os.environ, GIT_NO_REPLACE_OBJECTS="1", GIT_TERMINAL_PROMPT="0", GIT_CONFIG_COUNT="1",
                   GIT_CONFIG_KEY_0="http.https://github.com/.extraHeader",
                   GIT_CONFIG_VALUE_0=f"Authorization: Basic {token}")
    with tempfile.TemporaryDirectory() as directory:
        git(directory, "init", "--bare", "--quiet")
        git(directory, "fetch", "--quiet", "--no-tags", "--no-recurse-submodules",
            f"https://github.com/{repository}.git", head, *([base] if base else []), env=git_env)
        total, checked, failures = validate_range(
            directory, head, base, lambda sha: api(f"repos/{repository}/commits/{sha}"))
    for failure in failures:
        print(f"Review identity error: {failure}")
    print(f"Scanned {total} commit(s). {checked} changed Human Review decisions.")
    return int(bool(failures))


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (ReviewError, KeyError, ValueError, subprocess.TimeoutExpired) as error:
        sys.exit(f"Review identity check could not complete: {error}")
