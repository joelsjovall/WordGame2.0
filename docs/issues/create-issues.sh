#!/usr/bin/env bash
# Creates issues F059–F079, links F067–F078 as sub-issues of F058 (#114),
# and posts the roadmap and design comments on #114.
# Run from the repo root:  bash docs/issues/create-issues.sh
# Needs the GitHub CLI, logged in (gh auth login). Safe to re-run: existing titles and comments are skipped.
set -euo pipefail

REPO="${REPO:-joelsjovall/WordGame2.0}"
DIR="$(cd "$(dirname "$0")" && pwd)"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT

# Only creates labels that are missing; existing labels are not changed.
gh label create "priority: low"      --repo "$REPO" --color C2E0C6 --description "Nice to have" 2>/dev/null || true
gh label create "priority: critical" --repo "$REPO" --color B60205 --description "Must be done first" 2>/dev/null || true

existing="$(gh issue list --repo "$REPO" --state all --limit 1000 --json number,title --jq '.[] | "\(.number)\t\(.title)"')"
declare -A NUM PARENT

while IFS='|' read -r key title labels milestone parent; do
  [ -z "$key" ] && continue
  PARENT[$key]="$parent"
  n="$(awk -F'\t' -v t="$title" '$2==t {print $1; exit}' <<<"$existing")"
  if [ -n "$n" ]; then
    echo "skip  #$n $title"
  else
    args=(--repo "$REPO" --title "$title" --label "$labels" --body-file "$DIR/$key.md")
    if [ -n "$milestone" ]; then
      url="$(gh issue create "${args[@]}" --milestone "$milestone" 2>/dev/null)" \
        || { echo "  (milestone \"$milestone\" not found, creating without it)"; url="$(gh issue create "${args[@]}")"; }
    else
      url="$(gh issue create "${args[@]}")"
    fi
    n="${url##*/}"
    echo "made  #$n $title"
  fi
  NUM[$key]="$n"
done < "$DIR/issues.txt"

# Turn plain "F067" references into "F067 (#N)" links.
link() {
  local text="$1" key
  for key in "${!NUM[@]}"; do
    text="$(KEY="$key" N="${NUM[$key]}" perl -pe 's/\b$ENV{KEY}\b(?! \(#)/$ENV{KEY} (#$ENV{N})/g' <<<"$text")"
  done
  printf '%s\n' "$text"
}

for key in "${!NUM[@]}"; do
  link "$(cat "$DIR/$key.md")" > "$TMP/$key.md"
  gh issue edit "${NUM[$key]}" --repo "$REPO" --body-file "$TMP/$key.md" >/dev/null
done
echo "links updated"

# Native GitHub sub-issues (ignored if the repo or plan doesn't support them, or if already linked).
for key in "${!NUM[@]}"; do
  p="${PARENT[$key]}"; [ -z "$p" ] && continue
  id="$(gh api "repos/$REPO/issues/${NUM[$key]}" --jq .id)"
  if gh api -X POST "repos/$REPO/issues/$p/sub_issues" -F sub_issue_id="$id" >/dev/null 2>&1; then
    echo "sub   #${NUM[$key]} -> #$p"
  fi
done

# Comments: comments/<issue>-<name>.md, skipped if a comment with the same first line already exists.
for f in "$DIR"/comments/*.md; do
  issue="$(basename "$f")"; issue="${issue%%-*}"
  marker="$(head -n1 "$f")"
  if gh issue view "$issue" --repo "$REPO" --comments --json comments --jq '.comments[].body' | grep -qxF "$marker"; then
    echo "skip  comment \"$marker\" on #$issue"
  else
    link "$(cat "$f")" > "$TMP/comment.md"
    gh issue comment "$issue" --repo "$REPO" --body-file "$TMP/comment.md" >/dev/null
    echo "comment \"$marker\" posted on #$issue"
  fi
done
echo "Done."
