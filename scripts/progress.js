// Turns Claude Code's stream-json output into short progress lines. Used by run-next-issue.sh.
// Shows descriptions and file names only, never full commands or file contents.
const readline = require('readline');
const path = require('path');

const started = Date.now();
const agents = new Map(); // tool call id -> { name, since }
let lastShown = Date.now();

const minutes = (ms) => `${Math.floor(ms / 60000)}m${String(Math.floor(ms / 1000) % 60).padStart(2, '0')}s`;
const short = (text, max = 150) => {
  const line = String(text || '').replace(/\s+/g, ' ').trim();
  return line.length > max ? line.slice(0, max - 3) + '...' : line;
};
const show = (text) => {
  lastShown = Date.now();
  const time = new Date().toTimeString().slice(0, 8);
  console.log(`${time}  [${minutes(Date.now() - started)}] ${text}`);
};

function showTool(tool, indent) {
  const input = tool.input || {};
  if (tool.name === 'Agent' || tool.name === 'Task') {
    const name = input.subagent_type || 'agent';
    agents.set(tool.id, { name, since: Date.now() });
    show(`>> ${name} started: ${short(input.description)}`);
  } else if (['Edit', 'Write', 'NotebookEdit'].includes(tool.name)) {
    show(`${indent}edit ${path.basename(String(input.file_path || input.notebook_path || ''))}`);
  } else if (tool.name === 'Bash') {
    show(`${indent}run  ${short(input.description || 'a command')}`);
  }
}

function handle(event) {
  const parent = agents.get(event.parent_tool_use_id);
  const indent = event.parent_tool_use_id ? `   ${parent ? parent.name : 'agent'}: ` : '';
  const content = event.message && Array.isArray(event.message.content) ? event.message.content : [];

  if (event.type === 'assistant') {
    for (const part of content) {
      if (part.type === 'tool_use') showTool(part, indent);
      else if (part.type === 'text' && !event.parent_tool_use_id && part.text.trim()) show(short(part.text, 300));
    }
  } else if (event.type === 'user') {
    for (const part of content) {
      const agent = part.type === 'tool_result' && agents.get(part.tool_use_id);
      if (!agent) continue;
      show(`<< ${agent.name} ${part.is_error ? 'FAILED' : 'finished'} after ${minutes(Date.now() - agent.since)}`);
      agents.delete(part.tool_use_id);
    }
  } else if (event.type === 'result') {
    const cost = typeof event.total_cost_usd === 'number' ? `, usage about $${event.total_cost_usd.toFixed(2)}` : '';
    show(`Claude ${event.is_error ? `stopped early${event.subtype === "success" ? "" : ` (${event.subtype})`}` : 'finished'}${cost}`);
    if (event.result) console.log(`\n${event.result}\n`);
  }
}

// Say so when nothing has happened for two minutes, so a quiet run does not look frozen.
const heartbeat = setInterval(() => {
  if (Date.now() - lastShown < 120000) return;
  const names = [...agents.values()].map((a) => a.name).join(', ');
  show(`... still working${names ? ` (${names})` : ''}`);
}, 10000);

readline.createInterface({ input: process.stdin })
  .on('line', (line) => {
    let event;
    try { event = JSON.parse(line); } catch { if (line.trim()) show(short(line, 300)); return; }
    if (event && typeof event === 'object') handle(event);
  })
  .on('close', () => clearInterval(heartbeat));
