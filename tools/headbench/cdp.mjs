// A small Chrome DevTools client for the head model's evidence shots (node's own WebSocket). Chrome must be running with
// --remote-debugging-port (9353 here) and the repository served (python3 -m http.server 8997 in it).
// (HEADBENCH_PAGE and HEADBENCH_PORT in the environment name another page and port.)
export const PAGE = process.env.HEADBENCH_PAGE ?? 'http://127.0.0.1:8997/dist/anatomical-warfare.html';
export const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

export async function openPage(url = PAGE, port = Number(process.env.HEADBENCH_PORT ?? 9353)) {
  const target = await (await fetch(`http://localhost:${port}/json/new?about:blank`, { method: 'PUT' })).json();
  const socket = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  let next = 1;
  const waiting = new Map();
  const errors = [];
  socket.onmessage = (event) => {
    const message = JSON.parse(event.data);
    if (message.id && waiting.has(message.id)) { waiting.get(message.id)(message); waiting.delete(message.id); }
    if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.exception?.description ?? message.params.exceptionDetails.text);
    if (message.method === 'Runtime.consoleAPICalled' && message.params.type === 'error') errors.push(message.params.args.map((a) => a.value ?? a.description).join(' '));
    if (message.method === 'Log.entryAdded' && message.params.entry.level === 'error') errors.push(`${message.params.entry.text} ${message.params.entry.url ?? ''}`);
  };
  const send = (method, params = {}) => new Promise((resolve) => { const id = next++; waiting.set(id, resolve); socket.send(JSON.stringify({ id, method, params })); });
  for (const domain of ['Runtime', 'Log', 'Page', 'Network']) await send(`${domain}.enable`);
  await send('Network.setCacheDisabled', { cacheDisabled: true });
  await send('Page.navigate', { url });
  const evaluate = async (expression) => {
    const answer = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
    if (answer.result?.exceptionDetails) throw new Error(answer.result.exceptionDetails.exception?.description ?? JSON.stringify(answer.result.exceptionDetails));
    return answer.result?.result?.value;
  };
  /** Wait until the game is up (its harness on window.boxer); false if it never comes. */
  const game = async (seconds = 120) => {
    for (let tries = 0; tries < seconds * 2; tries += 1) {
      if (await evaluate('Boolean(window.boxer && window.boxer.state && window.boxer.fight)').catch(() => false)) { await sleep(3000); return true; }
      await sleep(500);
    }
    return false;
  };
  const close = async () => { await fetch(`http://localhost:${port}/json/close/${target.id}`); socket.close(); };
  return { send, evaluate, game, close, errors };
}
