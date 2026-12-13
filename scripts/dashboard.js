// Writes dashboard.html from the run's logs, Git and GitHub. Used by dashboard.sh. Only reads the project.
// Shows descriptions and file names only, never full commands or file contents.
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');

const [home, runState] = process.argv.slice(2);
const now = Date.now();
const run = (cmd, args, cwd) => execFileSync(cmd, args, { cwd, encoding: 'utf8', timeout: 20000, stdio: ['ignore', 'pipe', 'ignore'] });
const attempt = (work, fallback) => { try { return work(); } catch { return fallback; } };
const esc = (t) => String(t ?? '').replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
const short = (t, max = 130) => { const s = String(t || '').replace(/\s+/g, ' ').trim(); return s.length > max ? s.slice(0, max - 3) + '...' : s; };
const clock = (ms) => {
  const d = new Date(ms), time = d.toTimeString().slice(0, 5);
  return d.toDateString() === new Date(now).toDateString() ? time : `${d.getDate()} ${d.toLocaleString('en', { month: 'short' })} ${time}`;
};
const span = (ms) => { const m = Math.max(0, Math.floor(ms / 60000)); return m < 60 ? `${m} min` : `${Math.floor(m / 60)} h ${m % 60} min`; };

// --- GitHub, at most once a minute. The last answer is kept while offline. ---
const cacheFile = path.join(home, 'dashboard-github.json');
let hub = attempt(() => JSON.parse(fs.readFileSync(cacheFile, 'utf8')), null);
if (!hub || now - hub.at > 60000) {
  hub = attempt(() => {
    const repo = run('gh', ['repo', 'view', '--json', 'nameWithOwner', '--jq', '.nameWithOwner'], __dirname).trim();
    const issues = JSON.parse(run('gh', ['issue', 'list', '-R', repo, '--state', 'open', '--limit', '200', '--json', 'number,title,labels,url']))
      .map((i) => ({ ...i, labels: i.labels.map((l) => l.name) })).sort((a, b) => a.number - b.number);
    const active = issues.find((i) => i.labels.some((l) => /^factory:(in-progress|review|blocked)$/.test(l)));
    const prs = JSON.parse(run('gh', ['pr', 'list', '-R', repo, '--state', 'open', '--json', 'number,title,url,headRefName']));
    if (active && active.labels.includes('factory:blocked')) {
      active.question = run('gh', ['issue', 'view', String(active.number), '-R', repo, '--json', 'comments', '--jq', '.comments[-1].body // ""']).trim();
    }
    const fresh = { at: now, repo, issues, active, prs };
    fs.writeFileSync(cacheFile, JSON.stringify(fresh));
    return fresh;
  }, hub);
}
if (!hub) { console.error('GitHub cannot be reached. Check your internet connection, and sign in with: gh auth login'); process.exit(1); }
const issue = hub.active;
const label = issue ? issue.labels.find((l) => /^factory:(in-progress|review|blocked)$/.test(l)).slice(8) : '';

// --- Logs of this issue, oldest first ------------------------------------
const logDir = path.join(home, 'logs');
const logs = !issue ? [] : attempt(() => fs.readdirSync(logDir), []).filter((f) => f.startsWith(`issue-${issue.number}-`) && f.endsWith('.log')).sort();
const agentRuns = [], activity = [], sessions = [], names = new Map();
for (const [index, file] of logs.entries()) {
  const full = path.join(logDir, file);
  const d = file.match(/(\d{4})(\d\d)(\d\d)-(\d\d)(\d\d)(\d\d)\.log$/);
  const session = { start: d ? +new Date(+d[1], d[2] - 1, +d[3], +d[4], +d[5], +d[6]) : 0, end: fs.statSync(full).mtimeMs, usd: null, live: index === logs.length - 1 && runState !== 'stopped' };
  sessions.push(session);
  let time = session.start;
  for (const line of fs.readFileSync(full, 'utf8').split('\n')) {
    const e = attempt(() => JSON.parse(line), null);
    if (!e || typeof e !== 'object') continue;
    if (e.timestamp) time = Date.parse(e.timestamp) || time;
    if (e.type === 'system' && e.subtype === 'task_started' && e.subagent_type) {
      names.set(e.tool_use_id, e.subagent_type);
      agentRuns.push({ id: e.task_id, name: e.subagent_type, what: e.description, start: time, session, status: 'running' });
    } else if (e.type === 'system' && e.subtype === 'task_updated' && e.patch && /completed|failed|killed|stopped/.test(e.patch.status)) {
      const open = agentRuns.filter((r) => r.id === e.task_id && r.status === 'running').pop();
      if (open) { open.status = e.patch.status === 'completed' ? 'finished' : 'interrupted'; open.end = e.patch.end_time || time; }
    } else if (e.type === 'result') {
      if (typeof e.total_cost_usd === 'number') session.usd = (session.usd || 0) + e.total_cost_usd;
    } else if (e.type === 'assistant' && Array.isArray(e.message?.content)) {
      const who = e.subagent_type || names.get(e.parent_tool_use_id) || (e.parent_tool_use_id ? 'agent' : 'main session');
      for (const p of e.message.content) {
        if (p.type !== 'tool_use') continue;
        const input = p.input || {};
        if (['Edit', 'Write'].includes(p.name)) activity.push({ time, who, what: `Edited ${path.basename(String(input.file_path || ''))}` });
        else if (p.name === 'Bash') activity.push({ time, who, what: short(input.description || 'Ran a command') });
        else if (p.name === 'Agent' || p.name === 'Task') { names.set(p.id, input.subagent_type); activity.push({ time, who, what: `Started ${short(input.subagent_type)}` }); }
      }
    }
  }
}
for (const r of agentRuns) {
  if (r.status === 'running' && !(r.session.live && runState === 'running')) { r.status = 'interrupted'; r.end = r.session.end; }
}
const currentAgent = agentRuns.filter((r) => r.status === 'running').pop();
const live = sessions.length && sessions[sessions.length - 1].live ? sessions[sessions.length - 1] : null;

// --- Git -----------------------------------------------------------------
const clone = path.join(home, hub.repo.split('/')[1]);
const git = (...args) => run('git', ['--no-optional-locks', ...args], clone);
const branch = attempt(() => git('branch', '--show-current').trim(), '');
const onBranch = !!issue && new RegExp(`/${issue.number}-`).test(branch);
const commits = !onBranch ? [] : attempt(() => git('log', '--reverse', '--format=%ct%x09%s', 'origin/develop..HEAD'), '').split('\n').filter(Boolean)
  .map((l) => { const [t, ...s] = l.split('\t'); const m = s.join('\t').match(/^\[([^\]]+)\]\s*(.*)$/); return { time: t * 1000, who: m ? m[1] : '', what: m ? m[2] : s.join('\t') }; });
const changing = onBranch ? attempt(() => git('status', '--porcelain').split('\n').filter(Boolean).length, 0) : 0;
const planned = onBranch && attempt(() => git('ls-tree', '-r', '--name-only', 'HEAD', 'docs/plans').split('\n').some((f) => path.basename(f).startsWith(`${issue.number}-`)), false);
const pr = issue && hub.prs.find((p) => p.headRefName === branch || new RegExp(`/${issue.number}-`).test(p.headRefName));

// --- Steps, based only on what was really seen ----------------------------
const ran = (name) => agentRuns.filter((r) => r.name === name);
const reviewing = ran('code-reviewer').length + ran('security-reviewer').length > 0;
const codeDone = reviewing || !!pr;
const agentStep = (name, title, over, skipped) => {
  const runs = ran(name), last = runs[runs.length - 1];
  if (!last) return over ? { title, state: skipped.state, note: skipped.note } : { title, state: 'todo', note: 'Not started' };
  if (last.status === 'running') return { title, state: 'active', note: `Working for ${span(now - last.start)}` };
  if (over || (last.status === 'finished' && /review/.test(name))) return { title, state: 'done', note: `Last run ended ${clock(last.end)}` };
  return { title, state: 'paused', note: last.status === 'finished' ? `Ended a run at ${clock(last.end)}, being checked` : `Interrupted at ${clock(last.end)}` };
};
const notRun = { state: 'warn', note: 'No run was recorded' };
const steps = !issue ? [] : [
  planned ? { title: 'Plan', state: 'done', note: 'Saved in docs/plans' } : agentStep('planner', 'Plan', false, notRun),
  agentStep('backend-developer', 'Backend', codeDone || ran('ui-developer').length > 0, { state: 'skip', note: 'Not used for this issue' }),
  agentStep('ui-developer', 'Angular app', codeDone, { state: 'skip', note: 'Not used for this issue' }),
  agentStep('code-reviewer', 'Code review', !!pr, notRun),
  agentStep('security-reviewer', 'Security review', !!pr, notRun),
  pr ? { title: 'Pull request', state: 'done', note: `#${pr.number} is open` } : { title: 'Pull request', state: 'todo', note: 'Not opened yet' },
  { title: 'Merge', state: pr ? 'you' : 'todo', note: pr ? 'Waiting for you' : 'Done by you' },
];

// Upgrade issues only: "7 to 22" in the agent's task, and "... to v19" in the commits.
const range = agentRuns.map((r) => /\b(\d+)\s*(?:to|→|->)\s*(\d+)\b/.exec(r.what || '')).filter(Boolean).pop();
const reached = Math.max(0, ...commits.map((c) => +(/\bto v(\d+)\s*$/i.exec(c.what) || [])[1] || 0));
const meter = range && reached > +range[1] && reached <= +range[2] ? { from: +range[1], to: +range[2], at: reached } : null;

// --- Overall state -------------------------------------------------------
const lastSeen = live ? sessions[sessions.length - 1].end : 0;
const quiet = runState === 'running' && now - lastSeen > 15 * 60000;
const [tone, icon, headline, detail] =
  !issue ? ['idle', '○', 'Nothing in progress', 'Start the next issue with: ./run-next-issue.sh --auto']
  : label === 'review' ? ['you', '➜', 'Ready for your review', 'Review and merge the pull request, then close the issue.']
  : label === 'blocked' ? ['bad', '!', 'Blocked', 'Answer on the issue, then carry on with: ./run-next-issue.sh --auto --continue']
  : runState === 'running' && quiet ? ['warn', '!', 'Running, but quiet', `Nothing has been logged for ${span(now - lastSeen)}. It may be a long step.`]
  : runState === 'running' ? ['good', '●', 'Running', currentAgent ? `${currentAgent.name} is working` : 'The main session is working']
  : runState === 'waiting' ? ['warn', '…', 'Waiting', 'Claude is not running, but the script is. It is starting, finishing or waiting for the internet.']
  : ['bad', '!', 'Stopped before it finished', 'Carry on with: ./run-next-issue.sh --auto --continue'];

const ICON = { done: '✓', active: '●', paused: '◐', todo: '○', skip: '–', warn: '!', you: '➜' };
const WORD = { done: 'Done', active: 'Working now', paused: 'In progress', todo: 'To do', skip: 'Skipped', warn: 'Check this', you: 'Your turn' };
const tile = (name, value, note) => `<div class="tile"><div class="k">${esc(name)}</div><div class="v">${esc(value)}</div><div class="n">${esc(note)}</div></div>`;
const rows = (list, empty) => list.length ? `<ol class="rows">${list.join('')}</ol>` : `<p class="empty">${empty}</p>`;
const row = (time, who, what) => `<li><time>${clock(time)}</time><span class="who">${esc(who)}</span><span>${esc(what)}</span></li>`;
const link = (url, text) => /^https:\/\/github\.com\//.test(url) ? `<a href="${esc(url)}">${esc(text)}</a>` : esc(text);
const queue = hub.issues.filter((i) => i !== issue && i.number !== issue?.number && i.labels.includes('factory:ready'));
const usd = sessions.reduce((sum, s) => sum + (s.usd || 0), 0);

const html = `<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>${esc(issue ? `#${issue.number} ${headline}` : headline)}</title>
<style>
:root{color-scheme:light dark;--page:#f5f5f4;--card:#fff;--ink:#191919;--soft:#666;--line:#e2e2e0;--good:#0aac23;--warn:#fbb315;--bad:#dc3c3d;--you:#2a78d6;--track:#dbe8f8}
@media(prefers-color-scheme:dark){:root{--page:#101010;--card:#191919;--ink:#efefef;--soft:#9c9c9c;--line:#303030;--you:#5598e7;--track:#24364d}}
*{box-sizing:border-box}body{margin:0;background:var(--page);color:var(--ink);font:15px/1.5 system-ui,"Segoe UI",sans-serif}
main{max-width:1080px;margin:auto;padding:28px 20px 48px;display:grid;gap:16px}
h1{font-size:24px;line-height:1.3;margin:0;text-wrap:balance}h2{font-size:15px;margin:0 0 12px}a{color:var(--you)}
.card,.tile{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:18px 20px;min-width:0}
.sub,.n,.k,.empty,.foot,time,.who{color:var(--soft)}.sub{margin:4px 0 0}.empty{margin:0}.foot,.n,.k{font-size:13px}
.state{display:flex;gap:14px;align-items:center}.state strong{display:block;font-size:18px}
.dot{flex:none;width:34px;height:34px;border-radius:50%;display:grid;place-items:center;font-weight:700;border:2px solid var(--c,var(--soft))}
.good,.done,.active{--c:var(--good)}.warn,.paused{--c:var(--warn)}.bad{--c:var(--bad)}.you{--c:var(--you)}
.steps{list-style:none;margin:0;padding:0;display:grid;grid-template-columns:repeat(auto-fit,minmax(128px,1fr));gap:16px 12px}
.steps .dot{width:28px;height:28px;font-size:14px;margin-bottom:8px}.steps b{display:block}.steps .todo,.steps .skip{color:var(--soft)}
.active .dot{background:var(--good);color:#fff}
.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:16px}.v{font-size:22px;font-weight:600;line-height:1.35;overflow-wrap:anywhere}
.two{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(420px,100%),1fr));gap:16px;align-items:start}
.bar{height:10px;border-radius:5px;background:var(--track);overflow:hidden}.bar i{display:block;height:100%;background:var(--you);border-radius:0 4px 4px 0}
.ends{display:flex;justify-content:space-between;margin-top:6px;font-size:13px;color:var(--soft)}
.rows{list-style:none;margin:0;padding:0}.rows li{display:grid;grid-template-columns:auto 128px minmax(0,1fr);gap:12px;padding:7px 0;border-top:1px solid var(--line);overflow-wrap:anywhere}.rows li:first-child{border-top:0}
time{font-variant-numeric:tabular-nums;white-space:nowrap}pre{white-space:pre-wrap;overflow-wrap:anywhere;font:inherit;margin:0}
#stale{border-color:var(--bad)}[hidden]{display:none!important}
@media(max-width:520px){.rows li{grid-template-columns:auto 1fr}.rows li span:last-child{grid-column:1/-1}}
</style></head><body><main>
<header><h1>${issue ? link(issue.url, `#${issue.number}`) + ' ' + esc(issue.title) : 'Claude factory'}</h1><p class="sub">${esc(hub.repo)}${onBranch ? ` · ${esc(branch)}` : ''}</p></header>
<div class="card" id="stale" role="status" hidden><strong>This page is no longer being updated.</strong> Start it again with: ./dashboard.sh</div>
<section class="card state ${tone}"><span class="dot" aria-hidden="true">${icon}</span><div><strong>${esc(headline)}</strong>${esc(detail)}${pr ? ` ${link(pr.url, `Open pull request #${pr.number}`)}` : ''}</div></section>
${issue?.question && label === 'blocked' ? `<section class="card"><h2>Latest comment on the issue</h2><pre>${esc(issue.question.slice(0, 3000))}</pre></section>` : ''}
${issue ? `<section class="card"><h2>Steps</h2><ol class="steps">${steps.map((s) => `<li class="${s.state}"><span class="dot" aria-hidden="true">${ICON[s.state]}</span><b>${esc(s.title)}</b>${WORD[s.state]}<div class="n">${esc(s.note)}</div></li>`).join('')}</ol></section>` : ''}
${meter ? `<section class="card"><h2>Version ${meter.at} of ${meter.to} is committed</h2><div class="bar" role="meter" aria-label="Upgrade progress" aria-valuemin="${meter.from}" aria-valuemax="${meter.to}" aria-valuenow="${meter.at}"><i style="width:${Math.round(100 * (meter.at - meter.from) / (meter.to - meter.from))}%"></i></div><div class="ends"><span>Started at ${meter.from}</span><span>${meter.at - meter.from} of ${meter.to - meter.from} versions</span><span>Goal ${meter.to}</span></div></section>` : ''}
${issue ? `<section class="tiles">${[
  tile('Current run', live ? span(now - live.start) : 'Not running', live ? `Started ${clock(live.start)}` : sessions.length ? `Last one ended ${clock(sessions[sessions.length - 1].end)}` : 'No run on this computer'),
  tile('Commits', String(commits.length), commits.length ? `Latest at ${clock(commits[commits.length - 1].time)}` : 'None yet'),
  tile('Files being changed', String(changing), 'Not committed yet'),
  tile('Usage of ended runs', `$${usd.toFixed(2)}`, live ? 'The current run is added when it ends' : `${sessions.length} run${sessions.length === 1 ? '' : 's'}`),
].join('')}</section>` : ''}
${issue ? `<div class="two"><section class="card"><h2>Latest activity</h2>${rows(activity.slice(-12).reverse().map((a) => row(a.time, a.who, a.what)), 'Nothing yet.')}</section>
<section class="card"><h2>Finished work</h2>${rows(commits.slice().reverse().map((c) => row(c.time, c.who, c.what)), 'No commits yet.')}</section></div>` : ''}
<section class="card"><h2>Next in the queue</h2>${queue.length ? queue.map((i) => `<div>${link(i.url, `#${i.number}`)} ${esc(i.title)}</div>`).join('') : '<p class="empty">No other issue is labelled factory:ready.</p>'}</section>
<p class="foot">Updated ${new Date(now).toTimeString().slice(0, 8)}. GitHub information from ${clock(hub.at)}${now - hub.at > 180000 ? ', because GitHub cannot be reached' : ''}.</p>
</main><script>
var made=${now};
function check(){document.getElementById('stale').hidden=Date.now()-made<90000}
check();setInterval(function(){check();if(!String(getSelection()))location.reload()},10000);
</script></body></html>`;

// Replace the page in one step, so the browser never loads half of it.
const page = path.join(home, 'dashboard.html');
fs.writeFileSync(`${page}.new`, html);
try { fs.renameSync(`${page}.new`, page); } catch { fs.copyFileSync(`${page}.new`, page); }
