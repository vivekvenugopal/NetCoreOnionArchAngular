#!/usr/bin/env bash
# Shows the progress of a run started by run-next-issue.sh, from any Git Bash window.
# Only reads, so it is safe to start and stop (Ctrl+C) at any time.
#
#   scripts/watch-progress.sh          Refresh every 15 seconds.
#   scripts/watch-progress.sh --once   Show it once.

set -uo pipefail
PATH="$PATH:/c/Program Files/GitHub CLI"

cd "$(dirname "${BASH_SOURCE[0]}")" || exit 1
REPO="$(gh repo view --json nameWithOwner --jq .nameWithOwner)" || exit 1
CLONE="${FACTORY_HOME:-$HOME/claude-factory}/${REPO##*/}"
cd "$CLONE" 2>/dev/null || { echo "No run has been started yet."; exit 0; }

show() {
  local running="no" last
  ps -W 2>/dev/null | grep -i 'timeout' >/dev/null && running="yes"
  last="$(git ls-files -mo --exclude-standard 2>/dev/null | while read -r f; do
            [ -f "$f" ] && date -r "$f" "+%Y-%m-%d %H:%M:%S  $f"; done | sort | tail -n 1)"

  echo "=== $(date '+%H:%M:%S') ==="
  echo "Claude running:  $running"
  echo "Branch:          $(git branch --show-current)"
  echo "Issue:           $(gh issue list -R "$REPO" --state open --limit 200 --json number,title,labels --jq '
    [.[] | ([.labels[].name | select(. == "factory:in-progress" or . == "factory:review" or . == "factory:blocked")]) as $l
         | select($l | length > 0) | "#\(.number) \(.title) [\($l | join(","))]"] | join("; ")')"
  echo "Finished steps:"
  git log --reverse --format='  %ad  %s' --date=format:%H:%M origin/develop..HEAD
  echo "Being changed:   $(git status --porcelain 2>/dev/null | wc -l) files"
  echo "Latest change:   ${last:-none}"
  gh pr list -R "$REPO" --head "$(git branch --show-current)" --json url --jq '.[] | "Pull request:    \(.url)"'
  echo
}

show
[ "${1:-}" = "--once" ] && exit 0
while sleep 15; do show; done
