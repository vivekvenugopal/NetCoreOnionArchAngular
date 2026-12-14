#!/usr/bin/env bash
# Downloads the images in a GitHub issue so an agent can open them with the Read tool.
#
#   scripts/issue-images.sh <issue number> [owner/repo]
#
# Takes images from the issue text, and from comments by the owner, members and collaborators.
# Prints one path per image, in the order they appear. Saves them in .issue-images/<number>,
# which git ignores. Exits with 1 if an image could not be downloaded or cannot be viewed.

set -euo pipefail

ISSUE="${1:-}"
[[ "$ISSUE" =~ ^[0-9]+$ ]] || { echo "Usage: scripts/issue-images.sh <issue number> [owner/repo]" >&2; exit 2; }
REPO="${2:-$(gh repo view --json nameWithOwner --jq .nameWithOwner)}"

cd "$(dirname "${BASH_SOURCE[0]}")/.."
ROOT="$(pwd -W 2>/dev/null || pwd)"   # Windows form in Git Bash, because Read cannot open /c/... paths.
OUT=".issue-images/$ISSUE"
rm -rf "$OUT"
mkdir -p "$OUT"

# The rendered HTML holds short-lived signed links, so no token is sent when downloading.
HTML="Accept: application/vnd.github.full+json"
BODY="$(gh api "repos/$REPO/issues/$ISSUE" -H "$HTML" --jq '.body_html // ""')"
COMMENTS="$(gh api --paginate "repos/$REPO/issues/$ISSUE/comments" -H "$HTML" \
  --jq '.[] | select(.author_association | IN("OWNER", "MEMBER", "COLLABORATOR")) | .body_html')"
LINKS="$(printf '%s\n%s\n' "$BODY" "$COMMENTS" | grep -oE '<img[^>]*>' \
  | sed -nE 's/.*[[:space:]]src="([^"]*)".*/\1/p' | sed 's/&amp;/\&/g' | awk '!seen[$0]++' || true)"

[ -n "$LINKS" ] || { echo "Issue #$ISSUE has no images in its text or in comments by collaborators."; exit 0; }

COUNT=0
FAILED=0
while IFS= read -r LINK; do
  COUNT=$((COUNT + 1))
  FILE="$OUT/$COUNT"
  if [[ ! "$LINK" =~ ^https://(github\.com|[a-z0-9-]+\.githubusercontent\.com)/ ]]; then
    echo "Image $COUNT skipped: it is not hosted on GitHub." >&2; FAILED=1; continue
  fi
  if ! curl -fsSL --proto '=https' --proto-redir '=https' --max-time 60 --max-filesize 20000000 -o "$FILE" "$LINK"; then
    echo "Image $COUNT could not be downloaded." >&2; rm -f "$FILE"; FAILED=1; continue
  fi
  case "$(file -b --mime-type "$FILE")" in
    image/png)  EXT=png ;;
    image/jpeg) EXT=jpg ;;
    image/gif)  EXT=gif ;;
    image/webp) EXT=webp ;;
    *) echo "Image $COUNT skipped: only PNG, JPEG, GIF and WebP can be viewed." >&2; rm -f "$FILE"; FAILED=1; continue ;;
  esac
  mv "$FILE" "$FILE.$EXT"
  echo "$ROOT/$FILE.$EXT"
done <<<"$LINKS"
exit "$FAILED"
