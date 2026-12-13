#!/usr/bin/env bash
# Opens a live page that shows how far the current issue is. Updates every 10 seconds.
# Only reads, so it is safe to start and stop (Ctrl+C) while a run is going on.
#
#   scripts/dashboard.sh          Open the page and keep it up to date.
#   scripts/dashboard.sh --once   Write the page once, without opening it.

set -uo pipefail
PATH="$PATH:/c/Program Files/GitHub CLI"
HOME_DIR="${FACTORY_HOME:-$HOME/claude-factory}"
cd "$(dirname "${BASH_SOURCE[0]}")" || exit 1
mkdir -p "$HOME_DIR" || exit 1
PAGE="$HOME_DIR/dashboard.html"

program_of() {
  local exe
  exe="$(cat "/proc/$1/exename" 2>/dev/null)" || return 0
  exe="${exe##*/}"
  echo "${exe%.exe}"
}

# running: Claude is working. waiting: the script is open but Claude is not running. stopped: neither.
run_state() {
  local dir owner
  for dir in /proc/[0-9]*; do
    case "$(cat "$dir/exename" 2>/dev/null)" in
      */claude|*/claude.exe) if [ "$(program_of "$(cat "$dir/ppid" 2>/dev/null)")" = "timeout" ]; then echo running; return; fi ;;
    esac
  done
  owner="$(cat "$HOME_DIR/current-run" 2>/dev/null)"
  if [ -d "$HOME_DIR/lock" ] && [ -n "$owner" ] && [ "$(program_of "$owner")" = "bash" ]; then echo waiting; else echo stopped; fi
}

update() { node dashboard.js "$(cygpath -m "$HOME_DIR")" "$(run_state)"; }

update || exit 1
echo "Dashboard: $PAGE"
[ "${1:-}" = "--once" ] && exit 0
explorer "$(cygpath -w "$PAGE")"
echo "Keep this window open to keep the page up to date. Press Ctrl+C to stop. The run itself is not affected."
while sleep 10; do update; done
