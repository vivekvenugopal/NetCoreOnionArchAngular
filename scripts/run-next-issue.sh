#!/usr/bin/env bash
# Runs the next factory:ready issue from start to pull request with Claude Code, without a chat.
#
#   scripts/run-next-issue.sh --check   Show what would run. Starts nothing and uses no tokens.
#   scripts/run-next-issue.sh --auto    Run the next issue without asking for approval: write the plan,
#                                       do the work and open a pull request that includes the plan.
#   scripts/run-next-issue.sh           Run the next issue by the rules in CLAUDE.md alone.
#
#   scripts/run-next-issue.sh --continue  Carry on with a run that stopped, keeping its work and conversation.
#   scripts/run-next-issue.sh --restart Stop the current run and start its issue again from the beginning.
#                                       Unfinished work is kept in a local backup branch.
#
# The options can be combined, for example: --auto --restart --check
# If the internet connection drops, it waits for it to return and continues where it stopped.
# Works in its own clone, so files open in an editor are never touched.
# It never merges. Optional settings (environment variables):
#   FACTORY_HOME      Folder for the clone and logs   (default: ~/claude-factory)
#   FACTORY_TIMEOUT   Longest a run may take          (default: 3h)
#   FACTORY_MAX_USD   Stop after this much usage      (default: 30)
#   FACTORY_OFFLINE   Longest wait for the internet   (default: 12h, not counted in FACTORY_TIMEOUT)

set -Eeuo pipefail

FACTORY_HOME="${FACTORY_HOME:-$HOME/claude-factory}"
FACTORY_TIMEOUT="${FACTORY_TIMEOUT:-3h}"
FACTORY_MAX_USD="${FACTORY_MAX_USD:-30}"
FACTORY_OFFLINE="${FACTORY_OFFLINE:-12h}"
RETRY_SECONDS="${FACTORY_RETRY_SECONDS:-30}"   # Pause between connection checks. Shortened in tests.
BASE_BRANCH="develop"
CLONE="$FACTORY_HOME"

say()  { printf '%s  %s\n' "$(date '+%H:%M:%S')" "$*"; }
stop() { say "$*"; exit 0; }

# fail "what happened" "what to do" ["another thing to do" ...]
fail() {
  trap - ERR
  {
    echo
    say "ERROR: $1"
    shift
    if [ $# -gt 0 ]; then
      echo
      echo "  What to do:"
      local step
      for step in "$@"; do echo "   - $step"; done
    fi
    echo
  } >&2
  exit 1
}

# Explains errors that no other check caught. The command's own message is shown just above.
unexpected() {
  local status="$1" line="$2" command="$3"
  [ "$BASH_SUBSHELL" -eq 0 ] || return 0
  local hint="Read the message above this one. It comes from the command that failed."
  case "$command" in
    *"gh "*|*"net git"*|*"repo clone"*)
      hint="Check your internet connection and sign-in with: gh auth status" ;;
    *"git merge"*|*"git switch"*)
      hint="The copy in $CLONE could not be moved to the latest $BASE_BRANCH. See what is in the way with: git -C \"$CLONE\" status" ;;
    *mkdir*|*rmdir*)
      hint="Check that you can write to $FACTORY_HOME" ;;
  esac
  fail "The script stopped at line $line (exit code $status)." \
    "$hint" \
    "Try again. It is safe: no second run can start while an issue is active." \
    "If it happens again, copy everything from the command you typed down to here into the Claude chat."
}
trap 'unexpected "$?" "$LINENO" "$BASH_COMMAND"' ERR

# --- Internet connection -------------------------------------------------
exec 3>&2   # Waiting messages stay visible even where a command's own output is hidden.
CONNECTION_ERRORS='ENOTFOUND|ETIMEDOUT|EAI_AGAIN|ECONNRE|ECONNABORTED|EHOSTUNREACH|ENETUNREACH|fetch failed|unable to connect|connection error|connection (was |has been )?(lost|closed|reset|refused|timed out)|error connecting|socket hang up|network error|no such host|could not resolve|failed to connect|couldn.t connect|dial tcp|i/o timeout|TLS handshake timeout|request timed out|overloaded|(API Error:|HTTP) 5[0-9][0-9]'

# Turns 3h, 90m, 45s or a plain number into seconds.
seconds() {
  awk -v t="$1" 'BEGIN {
    if (t !~ /^[0-9]+([.][0-9]+)?[smhd]?$/) exit 1
    u = substr(t, length(t)); m = (u == "m") ? 60 : (u == "h") ? 3600 : (u == "d") ? 86400 : 1
    printf "%d", t * m }'
}

# Any reply counts, even an error page.
online() {
  local host
  for host in "$@"; do curl -s -o /dev/null --max-time 15 "https://$host" || return 1; done
}

# Waits until the given hosts answer. Fails after FACTORY_OFFLINE.
wait_online() {
  if online "$@"; then return 0; fi
  local start=$SECONDS told=$SECONDS
  say "No internet connection to $*. Waiting for it to return. Leave this window open, or press Ctrl+C to stop." >&3
  while true; do
    sleep "$RETRY_SECONDS"
    if online "$@"; then say "The connection is back after $(( (SECONDS - start) / 60 )) min. Continuing." >&3; return 0; fi
    if [ $((SECONDS - start)) -ge "$OFFLINE_LIMIT" ]; then
      say "The connection did not return within $FACTORY_OFFLINE." >&3
      return 1
    fi
    if [ $((SECONDS - told)) -ge 600 ]; then told=$SECONDS; say "... still waiting for the internet" >&3; fi
  done
}

# Runs a GitHub command. If the connection fails, waits for it and tries again.
net() {
  local out errors status tries=0 file
  file="$(mktemp)"
  while true; do
    status=0
    out="$(command "$@" 2>"$file")" || status=$?
    errors="$(cat "$file")"
    if [ "$status" -eq 0 ]; then
      rm -f "$file"
      if [ -n "$out" ]; then printf '%s\n' "$out"; fi
      return 0
    fi
    tries=$((tries + 1))
    if [ "$tries" -gt 10 ] || { ! grep -qiE "$CONNECTION_ERRORS" <<<"$errors" && online api.github.com; }; then break; fi
    wait_online api.github.com || break
    sleep "$RETRY_SECONDS"
  done
  rm -f "$file"
  printf '%s\n' "$errors" >&2
  return "$status"
}
gh() { net gh "$@"; }

# --- Why Claude stopped --------------------------------------------------
LOG=""
ATTEMPT_LINE=1   # Where the current attempt starts in the log.

run_end() {
  { tail -n "+$ATTEMPT_LINE" "$LOG" | grep -v '^{' | tail -n 20
    tail -n "+$ATTEMPT_LINE" "$LOG" | grep '"type":"result"' | tail -n 1; } 2>/dev/null || true
}

# True if the current attempt ended because of the connection, and not for another reason.
lost_connection() {
  local status="$1" end
  end="$(run_end)"
  if grep '"type":"result"' <<<"$end" | grep -q "$OFFLINE_MARK"; then return 0; fi
  case "$status" in 0|124|130|137|143) return 1 ;; esac
  if grep -qiE 'error_max_budget|hit your .*limit' <<<"$end"; then return 1; fi
  grep -qiE "$CONNECTION_ERRORS" <<<"$end" || ! online api.github.com api.anthropic.com
}

# Explains why Claude stopped, from the end of its log.
explain_run() {
  local status="$1" end
  end="$(run_end)"
  if [ "$status" -eq 124 ]; then
    echo "It reached the time limit of $FACTORY_TIMEOUT. Allow more with: FACTORY_TIMEOUT=5h"
  elif grep -qi 'error_max_budget' <<<"$end" || awk -v left="$USD_LEFT" 'BEGIN { exit !(left <= 0) }'; then
    echo "It reached the usage limit of \$$FACTORY_MAX_USD for one run. Allow more with: FACTORY_MAX_USD=60"
  elif grep -qiE "$CONNECTION_ERRORS|$OFFLINE_MARK" <<<"$end"; then
    echo "The connection to Claude or GitHub kept failing. Check your internet connection, then try again."
  elif grep -qiE 'authentication|invalid api key|/login|oauth|\b401\b' <<<"$end"; then
    echo "Claude is not signed in. Type claude, then /login, and try again."
  elif grep -qiE 'usage limit|session limit|weekly limit|hit your .*limit|rate.?limit|\b429\b' <<<"$end"; then
    echo "Your Claude plan's limit was reached. Wait until it resets, then try again."
  elif [ "$status" -eq 130 ] || [ "$status" -eq 143 ] || [ "$status" -eq 137 ]; then
    echo "It was stopped from outside, for example with Ctrl+C."
  else
    echo "No known cause was found. The last lines above usually explain it."
  fi
}

OFFLINE_MARK="FACTORY_WAITING_FOR_INTERNET"
OFFLINE_LIMIT="$(seconds "$FACTORY_OFFLINE")" || fail "FACTORY_OFFLINE is '$FACTORY_OFFLINE', which is not a time." "Use a value such as 30m or 12h."
TIME_LEFT="$(seconds "$FACTORY_TIMEOUT")" || fail "FACTORY_TIMEOUT is '$FACTORY_TIMEOUT', which is not a time." "Use a value such as 90m or 3h."

CHECK_ONLY=false
AUTO=false
RESTART=false
CONTINUE=false
for option in "$@"; do
  case "$option" in
    --check) CHECK_ONLY=true ;;
    --auto)  AUTO=true ;;
    --restart) RESTART=true ;;
    --continue) CONTINUE=true ;;
    *) fail "Unknown option '$option'." "Use --check, --auto, --continue, --restart or no option." ;;
  esac
done
if $RESTART && $CONTINUE; then
  fail "--restart and --continue cannot be used together." "--continue keeps the work so far." "--restart starts the issue again from the beginning."
fi

# --- Tools and sign-in ---------------------------------------------------
PATH="$PATH:/c/Program Files/GitHub CLI"
for tool in git gh claude dotnet node timeout curl; do
  type -P "$tool" >/dev/null || fail "'$tool' was not found." \
    "If you have just installed it, close this window and open a new one." \
    "Otherwise install it, then try again."
done
gh auth status >/dev/null 2>&1 || fail "Not signed in to GitHub, or GitHub cannot be reached." \
  "Check your internet connection." "Sign in with: gh auth login"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"
REPO="$(gh repo view --json nameWithOwner --jq .nameWithOwner)"
OWNER="${REPO%%/*}"
CLONE="$FACTORY_HOME/${REPO##*/}"

# --- Used by --restart ---------------------------------------------------
# This script starts Claude through 'timeout'. Only that pair is matched, so a Claude chat in an
# editor or another window is never stopped.
RUN_PROGRAM="claude"

program_of() {
  local exe
  exe="$(cat "/proc/$1/exename" 2>/dev/null)" || return 0
  exe="${exe##*/}"
  echo "${exe%.exe}"
}

run_pids() {
  local dir pid parent
  for dir in /proc/[0-9]*; do
    pid="${dir#/proc/}"
    [ "$(program_of "$pid")" = "$RUN_PROGRAM" ] || continue
    parent="$(cat "$dir/ppid" 2>/dev/null)" || continue
    if [ "$(program_of "$parent")" = "timeout" ]; then echo "$pid $parent"; fi
  done
}

stop_run() {
  local pid winpid
  for pid in $(run_pids); do
    winpid="$(cat "/proc/$pid/winpid" 2>/dev/null)" || continue
    taskkill //PID "$winpid" //T //F >/dev/null 2>&1 || true
  done
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    [ -n "$(run_pids)" ] || return 0
    sleep 1
  done
  return 1
}

# Keeps everything from the stopped run in a local branch, and frees its branch name.
save_unfinished_work() {
  local branch backup
  branch="$(git branch --show-current)"
  backup="backup/issue-$ISSUE-$(date '+%Y%m%d-%H%M%S')"
  if [ -z "$(git status --porcelain)" ] && { [ -z "$branch" ] || [ "$branch" = "$BASE_BRANCH" ]; }; then return 0; fi
  if [ -z "$branch" ] || [ "$branch" = "$BASE_BRANCH" ]; then
    git switch --quiet -c "$backup"
  else
    git branch -m "$backup"
    git branch --unset-upstream 2>/dev/null || true
  fi
  if [ -n "$(git status --porcelain)" ]; then
    git add -A 2>/dev/null
    git commit --quiet -m "[main-session] Back up unfinished work on issue $ISSUE"
  fi
  say "Unfinished work is saved in the local branch $backup"
}

still_mine() { [ "$(cat "$FACTORY_HOME/current-run" 2>/dev/null)" = "$$" ]; }

ISSUE=""
if $RESTART || $CONTINUE; then
  CURRENT="$(gh issue list -R "$REPO" --state open --author "$OWNER" --limit 200 --json number,labels --jq '
    .[] | select(any(.labels[].name; . == "factory:in-progress" or . == "factory:blocked")) | .number')"
  [ -n "$CURRENT" ] || fail "No issue is in progress or blocked, so there is nothing to continue or restart." \
    "To start the next issue: ./run-next-issue.sh --auto"
  [ "$(echo "$CURRENT" | wc -l)" -eq 1 ] || fail "More than one issue is active: $(echo $CURRENT). " \
    "On GitHub, leave the factory:in-progress label on only the issue you want to work on."
  ISSUE="$CURRENT"
fi

if $CONTINUE; then
  [ -z "$(run_pids)" ] || fail "#$ISSUE is still running." "Follow it with: ./watch-progress.sh"
  # Newest first, skipping runs that stopped before a conversation started.
  LAST_LOG="$(ls -t "$FACTORY_HOME/logs/issue-$ISSUE-"*.log 2>/dev/null | while read -r file; do
    if grep -q '"session_id":"' "$file"; then echo "$file"; break; fi; done || true)"
  OLD_SESSION=""
  if [ -n "$LAST_LOG" ]; then
    OLD_SESSION="$(grep -o '"session_id":"[0-9a-f-]*"' "$LAST_LOG" | tail -n 1 | cut -d'"' -f4 || true)"
  fi
  if [ -z "$OLD_SESSION" ] || [ ! -d "$CLONE/.git" ]; then
    fail "The earlier run of #$ISSUE cannot be found on this computer." "Start the issue again with: ./run-next-issue.sh --auto --restart"
  fi
  say "Continuing #$ISSUE on branch $(git -C "$CLONE" branch --show-current), from $(basename "$LAST_LOG")"
fi

if $RESTART; then
  if [ -d "$CLONE/.git" ]; then
    OLD_BRANCH="$(git -C "$CLONE" branch --show-current)"
    if [ -n "$OLD_BRANCH" ] && [ "$OLD_BRANCH" != "$BASE_BRANCH" ]; then
      OPEN_PR="$(gh pr list -R "$REPO" --head "$OLD_BRANCH" --state open --json url --jq '.[].url')"
      [ -z "$OPEN_PR" ] || fail "#$ISSUE already has an open pull request: $OPEN_PR" \
        "If the work is good, merge it and close the issue." \
        "To start again from the beginning, close the pull request without merging, then use --restart."
    fi
  fi
  RUNNING="$(run_pids)"
  say "Restarting #$ISSUE. Claude is $([ -n "$RUNNING" ] && echo running || echo 'not running')."
  if $CHECK_ONLY; then
    stop "Check only: nothing was stopped. Without --check, the run is stopped, its work is backed up, and #$ISSUE starts again."
  fi
  # Take over first, so the other window ends by itself, also if it is waiting for the internet.
  mkdir -p "$FACTORY_HOME"
  PREVIOUS="$(cat "$FACTORY_HOME/current-run" 2>/dev/null || true)"
  echo "$$" >"$FACTORY_HOME/current-run"
  if [ -n "$RUNNING" ]; then
    if ! stop_run; then
      echo "$PREVIOUS" >"$FACTORY_HOME/current-run"
      fail "Windows refused to stop the current run. Nothing was changed." \
        "It was probably started as administrator. Right-click Git Bash, choose Run as administrator, and try again there." \
        "Or let it finish, and follow it with: ./watch-progress.sh"
    fi
    say "The current run was stopped."
    sleep 3
  fi
  if [ -d "$FACTORY_HOME/lock" ]; then rmdir "$FACTORY_HOME/lock"; fi
fi

# --- One run at a time ---------------------------------------------------
mkdir -p "$FACTORY_HOME/logs"
LOCK="$FACTORY_HOME/lock"
if ! $CHECK_ONLY; then
  if ! mkdir "$LOCK" 2>/dev/null; then
    [ -d "$LOCK" ] || fail "Cannot write to $FACTORY_HOME" "Check that the folder exists and that you can write to it."
    OTHER="$(cat "$FACTORY_HOME/current-run" 2>/dev/null || true)"
    if [ -n "$(run_pids)" ] || { [ -n "$OTHER" ] && [ "$(program_of "$OTHER")" = "bash" ]; }; then
      fail "Another run is in progress, or is waiting for the internet." "Follow it with: ./watch-progress.sh" \
        "To stop it and start again: ./run-next-issue.sh --auto --restart"
    fi
    fail "An earlier run did not close properly, or another one is just starting." \
      "If no other window is running this script, type: rmdir \"$LOCK\"" "Then try again."
  fi
  # --restart in another window takes over, also while this one is waiting for the internet.
  echo "$$" >"$FACTORY_HOME/current-run"
  trap 'if still_mine; then rmdir "$LOCK"; fi' EXIT
fi

# --- Choose the issue (no tokens used) -----------------------------------
if ! $RESTART && ! $CONTINUE; then
ACTIVE="$(gh issue list -R "$REPO" --state open --limit 200 --json number,title,labels --jq '
  .[] | select(any(.labels[].name; . == "factory:in-progress" or . == "factory:review" or . == "factory:blocked"))
      | "#\(.number) \(.title)"')"
if [ -n "$ACTIVE" ]; then
  say "Nothing new is started, because this issue is still active: $ACTIVE"
  echo "   - If it has a pull request, merge it and close the issue."
  echo "   - If it stopped before it finished, carry on with: ./run-next-issue.sh --auto --continue"
  echo "   - If it is blocked, answer the question on the issue, then use --continue."
  echo "   - If it is being worked on, follow it with: ./watch-progress.sh"
  exit 0
fi

# Only the owner's issues: other people can edit their own text after it is labelled.
READY="$(gh issue list -R "$REPO" --state open --label "factory:ready" --author "$OWNER" --limit 200 \
  --json number --jq 'sort_by(.number) | .[].number')"
[ -n "$READY" ] || stop "No factory:ready issues. Add that label to an issue you wrote, and it will be picked up."

for n in $READY; do
  BLOCKERS="$(gh api "repos/$REPO/issues/$n/dependencies/blocked_by" \
    --jq '[.[] | select(.state == "open") | "#\(.number)"] | join(", ")')"
  if [ -z "$BLOCKERS" ]; then ISSUE="$n"; break; fi
  say "#$n is waiting for $BLOCKERS"
done
[ -n "$ISSUE" ] || stop "Every ready issue is waiting for another one. Finish and close the issues listed above first."
say "Next issue: #$ISSUE $(gh issue view "$ISSUE" -R "$REPO" --json title --jq .title)"
fi

# --- Without --auto, the published rules must allow working without approval
$AUTO || gh api "repos/$REPO/contents/CLAUDE.md?ref=$BASE_BRANCH" -H "Accept: application/vnd.github.raw" \
  | grep '^## When to ask' >/dev/null \
  || fail "The rules on GitHub still say to wait for your approval, and nobody is there to give it." \
    "Approve this run in advance by adding --auto: ./run-next-issue.sh --auto" \
    "Or merge the new CLAUDE.md rules into $BASE_BRANCH."

if $CHECK_ONLY; then stop "Check passed. Run the same command without --check to start."; fi

# Commit with GitHub's noreply address, so no private email is published.
export GIT_AUTHOR_NAME="$OWNER" GIT_COMMITTER_NAME="$OWNER"
GIT_AUTHOR_EMAIL="$(gh api user --jq '"\(.id)+\(.login)@users.noreply.github.com"')"
export GIT_AUTHOR_EMAIL GIT_COMMITTER_EMAIL="$GIT_AUTHOR_EMAIL"

# --- Separate clone, up to date ------------------------------------------
[ -d "$CLONE/.git" ] || gh repo clone "$REPO" "$CLONE" -- --quiet
cd "$CLONE"
if $RESTART; then save_unfinished_work; fi
$CONTINUE || [ -z "$(git status --porcelain)" ] || fail "An earlier run left unfinished changes in $CLONE" \
  "See them with: git -C \"$CLONE\" status" \
  "If that issue is still active, carry on with --continue, or start it again with --restart." \
  "Otherwise back them up with: git -C \"$CLONE\" stash -u"
git config --replace-all credential.helper ""
git config --add credential.helper '!gh auth git-credential'
net git fetch --quiet --prune origin
if $CONTINUE; then
  gh issue edit "$ISSUE" -R "$REPO" --remove-label "factory:blocked" --add-label "factory:in-progress" >/dev/null
else
  git switch --quiet "$BASE_BRANCH"
  git merge --quiet --ff-only "origin/$BASE_BRANCH"
fi

RESTART_NOTE=""
if $RESTART; then
  gh issue edit "$ISSUE" -R "$REPO" --remove-label "factory:blocked" --add-label "factory:in-progress" >/dev/null
  RESTART_NOTE="The owner restarted this issue, so it is already labelled factory:in-progress and is yours to work on.
Read its latest comments. Start again from $BASE_BRANCH with a new plan and a new branch. If the branch name is
already on GitHub, use a different one. Never force-push, and leave the local backup/ branches alone."
fi

# --- Run Claude Code -----------------------------------------------------
LOG="$FACTORY_HOME/logs/issue-$ISSUE-$(date '+%Y%m%d-%H%M%S').log"
say "Working on #$ISSUE. Progress is shown below. Full log: $LOG"

# Wait for each agent to finish instead of ending while one is still running.
export CLAUDE_CODE_DISABLE_BACKGROUND_TASKS=1

# Extra safety net. GitHub branch protection is what really enforces this.
DENY=(
  "PowerShell"
  "Bash(gh pr merge *)" "Bash(gh repo delete *)" "Bash(gh repo edit *)" "Bash(gh auth *)"
  "Bash(git push --force*)" "Bash(git push -f*)" "Bash(git push * --force*)"
  "Bash(git push origin main*)" "Bash(git push origin develop*)" "Bash(git push origin release*)"
  "Bash(dotnet ef database *)"
)

APPROVAL=""
if $AUTO; then
  APPROVAL="The owner started this run with --auto. That approves, for this issue only, the plan, the branch,
the commits, pushing that branch and opening the pull request. Where CLAUDE.md or an agent says to wait for
the user's approval of these, carry on. For open questions in the plan, use the recommended answer if it is
safe and easy to reverse, and record it in the plan.

- Save the plan as docs/plans/$ISSUE-<short-name>.md and commit it. Put the plan in the pull request
  description too, after a short summary of the result.
- Build only what the issue asks for, and put nothing else in the pull request.
- Start each commit message with the agent that made the changes, such as [backend-developer].

Still stop if the requirement is unclear with no safe default, a guardrail would be broken, a committed
migration would be edited, data could be lost, a secret is needed, or the build, tests or reviews still fail
after two attempts."
fi

PROMPT="Work on issue #$ISSUE in $REPO. Follow \"Working on an issue\" in CLAUDE.md from start to finish,
up to an open pull request into $BASE_BRANCH. Work on this issue only, and never merge.

$RESTART_NOTE

$APPROVAL

Nobody is here to answer questions. If you have to stop for the owner, comment on the issue with the
question, replace its factory: label with factory:blocked, and stop. Never put secrets or details
of security weaknesses in a comment.

If a command fails because the internet connection or a server is down, try it again a few times. This is
not one of the two failed attempts in CLAUDE.md, and not a reason to block the issue. Never work around it
by skipping a step, a test or a review. If it keeps failing, leave the label as it is and end your last message
with $OFFLINE_MARK. You will be continued when the connection is back.

End with a short summary: the result, the pull request link, and anything not verified."

CONTINUE_PROMPT="This run was interrupted, for example by a lost internet connection. Continue issue #$ISSUE where you stopped.
The issue is labelled factory:in-progress and is yours to work on. Read its latest comments: the owner may have
answered a question. First check what is already done: git status, git log, the issue's labels and comments, and whether the branch
was pushed or a pull request exists. Do not repeat finished work or post the same comment twice. If an agent was
interrupted, check what it changed and run it again for the rest. Keep the uncommitted changes of
the interrupted work. All earlier instructions still apply, and if a command keeps failing because the internet
connection or a server is down, leave the label as it is and end your last message with $OFFLINE_MARK."

new_session() { SESSION="$(node -p 'crypto.randomUUID()')"; START=(--session-id "$SESSION"); INPUT="$PROMPT"; }

# Progress lines go to the screen, and everything goes to the log.
# After a lost connection the same conversation continues, within the same time and usage limits.
new_session
if $CONTINUE; then
  SESSION="$OLD_SESSION"
  START=(--resume "$SESSION")
  INPUT="$CONTINUE_PROMPT

$APPROVAL"
fi
MAX_CONTINUES=10
CONTINUES=0
USD_LEFT="$FACTORY_MAX_USD"
: >"$LOG"
while true; do
  ATTEMPT_LINE=$(( $(wc -l <"$LOG") + 1 ))
  STARTED=$SECONDS
  trap - ERR
  set +e
  timeout "$TIME_LEFT" claude -p \
    --output-format stream-json --verbose \
    --permission-mode auto \
    --max-budget-usd "$USD_LEFT" \
    --disallowedTools "${DENY[@]}" \
    "${START[@]}" \
    2>&1 <<<"$INPUT" | tee -a "$LOG" | node "$SCRIPT_DIR/progress.js"
  STATUS=${PIPESTATUS[0]}
  set -e
  trap 'unexpected "$?" "$LINENO" "$BASH_COMMAND"' ERR

  still_mine || stop "This run was restarted from another window, so this one ends here."

  if $CONTINUE && [ "$CONTINUES" -eq 0 ] && run_end | grep 'No conversation found' >/dev/null; then
    fail "Claude no longer has the conversation of the earlier run." \
      "Start the issue again with: ./run-next-issue.sh --auto --restart (unfinished work is backed up first)"
  fi
  if [ "$CONTINUES" -gt 0 ] && run_end | grep 'No conversation found' >/dev/null; then
    # It was cut off before the conversation was saved, so nothing had been done yet.
    new_session
    CONTINUES=$((CONTINUES + 1))
    [ "$CONTINUES" -le "$MAX_CONTINUES" ] || break
    continue
  fi

  lost_connection "$STATUS" || break
  [ "$CONTINUES" -lt "$MAX_CONTINUES" ] || break
  CONTINUES=$((CONTINUES + 1))

  TIME_LEFT=$((TIME_LEFT - (SECONDS - STARTED)))
  USED="$(run_end | grep -o '"total_cost_usd":[0-9.eE-]*' | tail -n 1 | cut -d: -f2 || true)"
  USD_LEFT="$(awk -v left="$USD_LEFT" -v used="${USED:-0}" 'BEGIN { printf "%.2f", left - used }')"
  if [ "$TIME_LEFT" -le 0 ]; then STATUS=124; break; fi
  if awk -v left="$USD_LEFT" 'BEGIN { exit !(left <= 0) }'; then break; fi

  say "The connection was lost. The work so far is kept, and Claude continues when it is back."
  sleep $((RETRY_SECONDS * CONTINUES))   # A server that is only overloaded needs a pause too.
  wait_online api.github.com api.anthropic.com || fail "There was no internet connection for $FACTORY_OFFLINE, so the run ended." \
    "Nothing was lost: the work so far is in $CLONE" \
    "When the connection is back, carry on with: ./run-next-issue.sh --auto --continue" \
    "To wait longer next time: FACTORY_OFFLINE=24h ./run-next-issue.sh --auto"
  still_mine || stop "This run was restarted from another window, so this one ends here."

  # It may have finished just before the connection was lost.
  case ",$(gh issue view "$ISSUE" -R "$REPO" --json labels --jq '[.labels[].name] | join(",")')," in
    *,factory:review,*|*,factory:blocked,*) break ;;
  esac
  START=(--resume "$SESSION")
  INPUT="$CONTINUE_PROMPT"
  say "Continuing #$ISSUE where it stopped (continued $CONTINUES of at most $MAX_CONTINUES times)."
done

# --- Report --------------------------------------------------------------
LABELS="$(gh issue view "$ISSUE" -R "$REPO" --json labels --jq '[.labels[].name] | join(",")')"
case ",$LABELS," in
  *,factory:review,*)  say "#$ISSUE is ready for you to review and merge." ;;
  *,factory:blocked,*)
    QUESTION="$(gh issue view "$ISSUE" -R "$REPO" --json comments --jq '.comments[-1].body // "No comment was left. See the log."')"
    say "#$ISSUE needs your answer:"
    echo
    sed 's/^/    /' <<<"$QUESTION"
    echo
    echo "  What to do:"
    echo "   - Answer on the issue: https://github.com/$REPO/issues/$ISSUE"
    echo "   - Then carry on with: ./run-next-issue.sh --auto --continue" ;;
  *,factory:in-progress,*)
    gh issue edit "$ISSUE" -R "$REPO" --remove-label "factory:in-progress" --add-label "factory:blocked" >/dev/null
    gh issue comment "$ISSUE" -R "$REPO" --body "The automated run stopped before it finished. The owner needs to check the local log before this is tried again." >/dev/null
    fail "Claude stopped before finishing #$ISSUE (exit code $STATUS). The issue is now factory:blocked." \
      "$(explain_run "$STATUS")" \
      "Carry on where it stopped with: ./run-next-issue.sh --auto --continue" \
      "Or start it again from the beginning with: ./run-next-issue.sh --auto --restart (unfinished work is backed up first)" \
      "Full log: $LOG" ;;
  *)
    fail "Claude stopped before starting #$ISSUE (exit code $STATUS). The issue was not changed." \
      "$(explain_run "$STATUS")" \
      "Then run the same command again." \
      "Full log: $LOG" ;;
esac
