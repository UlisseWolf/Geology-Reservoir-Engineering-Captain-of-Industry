"""Checks the machine-checkable rules of AGENTS.md section 7 for a pull request.

Reads PR_BODY, BASE_SHA and HEAD_SHA from the environment (set by
.github/workflows/pr-checks.yml) and exits with 1 when a rule is broken.
Run it locally the same way:

    PR_BODY="$(cat body.md)" BASE_SHA=origin/staging HEAD_SHA=HEAD python3 .github/scripts/pr_checks.py

The workflow runs the copy of this script from the base branch when there is
one, so a pull request cannot relax its own checks.
"""

import os
import re
import subprocess
import sys

DISCLOSURE_CHOICES = [
    "Created autonomously by AI, not reviewed by a human",
    "Created by AI, tested and reviewed by a human",
    "Created by a human, tested and validated by AI",
    "Created by a human with no AI input",
]

AI_TOOLS = r"(claude|anthropic|chatgpt|openai|codex|copilot|cursor|gemini|devin|aider|windsurf|codeium)"

# AI attribution footers and trailers (AGENTS.md section 7), matched at the
# start of a line so that prose quoting the rule does not trip them.
AI_FOOTER_PATTERNS = [
    rf"^\s*(\U0001F916\s*)?(generated|made|created|written) (with|by|using) .*{AI_TOOLS}",
    r"^\s*\U0001F916",
    rf"^\s*co-authored-by:.*{AI_TOOLS}",
    r"^\s*claude-session:",
    r"claude\.ai/code/session_",
]

# Commit author or committer addresses of AI tools.
AI_AUTHOR_EMAILS = re.compile(
    r"noreply@anthropic\.com|cursoragent@cursor\.com|noreply@aider\.chat|"
    r"\+copilot@users\.noreply\.github\.com|\[bot\]@users\.noreply\.github\.com.*(copilot|gemini|codex)",
    re.IGNORECASE)

# Binary files that may be committed (AGENTS.md section 3): Harmony, images,
# and asset bundles (which must come with their source assets).
ALLOWED_BINARY = re.compile(r"^Libs/0Harmony\.dll$|\.(png|jpe?g|svg)$|^AssetBundles/", re.IGNORECASE)
# Build output and local settings, binary or not.
FORBIDDEN_PATH = re.compile(r"(^|/)(bin|obj)/(Debug|Release)/|(^|/)Options\.user$|\.user$", re.IGNORECASE)


def strip_comments(text: str) -> str:
    return re.sub(r"<!--.*?-->", "", text, flags=re.DOTALL)


def section(body: str, title: str) -> str:
    """Text of the '## title' section (case-insensitive), without HTML comments."""
    match = re.search(rf"^##\s+{re.escape(title)}\s*$(.*?)(?=^##\s|\Z)", body,
                      re.MULTILINE | re.DOTALL | re.IGNORECASE)
    return strip_comments(match.group(1)).strip() if match else ""


def is_placeholder(text: str) -> bool:
    return not text or re.fullmatch(r"(?i)\W*(todo|tbd|n/?a|none|-+)\W*", text) is not None


def check_disclosure(body: str) -> list:
    errors = []
    disclosure = section(body, "AI disclosure")
    checked = [c for c in DISCLOSURE_CHOICES
               if re.search(rf"^\s*[-*]\s*\[[xX]\]\s*{re.escape(c)}\W*$", disclosure, re.MULTILINE | re.IGNORECASE)]
    if len(checked) != 1:
        errors.append(f"AI disclosure: check exactly one choice under '## AI disclosure' (found {len(checked)}).")

    where = re.search(r"\*\*Where AI was used and why:\*\*(.*)", disclosure, re.DOTALL)
    if not where or is_placeholder(where.group(1).strip()):
        errors.append("AI disclosure: fill in 'Where AI was used and why'.")
    return errors


def check_review(body: str) -> list:
    if is_placeholder(section(body, "Adversarial review")):
        return ["Adversarial review: describe the review and its findings."]
    return []


def without_disclosure(body: str) -> str:
    """The body without HTML comments and without the 'Where AI was used and why' paragraph
    (up to the next blank line), which is expected to name AI tools."""
    body = strip_comments(body)
    return re.sub(r"\*\*Where AI was used and why:\*\*.*?(?=\n\s*\n|\Z)", "", body, flags=re.DOTALL)


def check_footers(label: str, text: str) -> list:
    return [f"{label}: remove the AI attribution footer or trailer ({pattern})."
            for pattern in AI_FOOTER_PATTERNS if re.search(pattern, text, re.IGNORECASE | re.MULTILINE)]


def git(*args: str) -> str:
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def check_commits(base: str, head: str) -> list:
    errors = []
    for sha in git("rev-list", f"{base}..{head}").split():
        errors += check_footers(f"commit {sha[:10]}", git("log", "-1", "--format=%B", sha))
        people = git("log", "-1", "--format=%an <%ae> / %cn <%ce>", sha).strip()
        if AI_AUTHOR_EMAILS.search(people):
            errors.append(f"commit {sha[:10]}: author or committer is an AI tool ({people}); commit as the human.")
    return errors


def check_files(base: str, head: str) -> list:
    errors = []
    # --no-renames: a renamed file counts as added, so renaming a binary into place is caught.
    for line in git("diff", "--numstat", "--no-renames", "--diff-filter=d", f"{base}...{head}").splitlines():
        added, deleted, path = line.split("\t", 2)
        is_binary = added == "-" and deleted == "-"
        if FORBIDDEN_PATH.search(path):
            errors.append(f"{path}: build output and local settings must not be committed.")
        elif is_binary and not ALLOWED_BINARY.search(path):
            errors.append(f"{path}: binary files must not be committed (allowed: Libs/0Harmony.dll, images, asset bundles).")
    return errors


def main() -> int:
    body = os.environ.get("PR_BODY") or ""
    base, head = os.environ["BASE_SHA"], os.environ["HEAD_SHA"]

    errors = (check_disclosure(body) + check_review(body)
              + check_footers("PR description", without_disclosure(body))
              + check_commits(base, head) + check_files(base, head))

    for error in errors:
        print(f"::error::{error}")
    print("PR checks passed." if not errors else f"{len(errors)} problem(s) found.")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
