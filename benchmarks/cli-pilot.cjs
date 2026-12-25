// Windows, Node 22+. Install pinned CLIs and tiktoken under build/qa-drivers.
// node benchmarks/cli-pilot.cjs > build/qa-drivers/cli-results.csv
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { randomInt, randomUUID } = require('node:crypto');
const exec = require('node:util').promisify(require('node:child_process').execFile);

const root = path.resolve(__dirname, '../build/qa-drivers');
const modules = path.join(root, 'node_modules');
const encoder = require(path.join(modules, 'tiktoken')).get_encoding('o200k_base');
const work = fs.mkdtempSync(path.join(root, 'cli-'));
const session = 'qa-' + randomUUID();
const config = path.join(work, 'settings.json');
fs.writeFileSync(config, '{}');
const env = { ...process.env, NO_UPDATE_NOTIFIER: '1', CI: 'true' };
for (const key of Object.keys(env)) {
  if (/^(AGENT_BROWSER_|PLAYWRIGHT_)/i.test(key)) delete env[key];
}
env.AGENT_BROWSER_CONFIG = config;
env.AGENT_BROWSER_EXECUTABLE_PATH = path.join(process.env.ProgramFiles, 'Google/Chrome/Application/chrome.exe');
env.AGENT_BROWSER_IDLE_TIMEOUT_MS = '120000';
const ab = 'agent-browser', pw = 'playwright-cli';
const ego = 'ego-lite';
const egoOnly = process.argv[2] === '--ego';
const builtin = process.argv[2] === '--builtin';
const pair = builtin ? ['flashwright', 'playwright'] : [ab, pw];
const drivers = {
  [ego]: [process.env.EGO_BROWSER_CLI || 'ego-browser.exe', 'nodejs', '-e'],
  [ab]: [path.join(modules, '@agent-browser/cli-win32-x64-msvc/bin/agent-browser.exe'), '--session', session],
  [pw]: [process.execPath, path.join(modules, '@playwright/cli/playwright-cli.js'), '-s=' + session, '--raw'],
};

if (builtin) {
  env.FLASHWRIGHT_SESSION = '0';
  for (const name of pair) {
    const entry = path.join(modules, name, 'cli.js');
    drivers[name] = [process.execPath, entry, 'cli', '-s=' + name + '-' + session, '--raw'];
  }
}

async function command(driver, ...args) {
  const [exe, ...prefix] = drivers[driver];
  const { stdout, stderr } = await exec(exe, [...prefix, ...args], {
    cwd: work, env, windowsHide: true, timeout: 20000,
  });
  return stdout + stderr;
}

// The test page supplies the receipt. The timed commands only read visible text.
const lab = fs.readFileSync(path.join(__dirname, 'lab.html'), 'utf8');
let serial;
const server = http.createServer((req, res) => {
  if (req.url !== '/order') return res.writeHead(404).end();
  const setup = `<script>
    window.serial = ${serial};
    for (const b of nav.children) b.id = b.textContent.split(' ')[1];
    window.clicks = [];
    addEventListener('click', e => clicks.push(e.isTrusted && e.target.id), true);
  </script>`;
  res.writeHead(200, { 'Content-Type': 'text/html', 'Cache-Control': 'no-store' });
  res.end(lab.replace('</html>', setup + '</html>'));
});

function actions(driver, mode, target) {
  const clicks = [['click', '#' + target], ['click', '#confirm']];
  if (driver === ego) {
    const parts = [`await page.click('#${target}');`, "await page.click('#confirm');",
      "console.log(await page.evaluate(() => document.querySelector('#receipt').innerText))"];
    return (mode === 'split' ? parts : [parts.join(' ')]).map(code => [egoPage + code]);
  }
  if (driver === ab) {
    const steps = [...clicks, ['get', 'text', '#receipt']];
    return mode === 'split' ? steps : [['batch', '--bail', ...steps.map(s => s.join(' '))]];
  }
  if (mode === 'split') return [...clicks, ['eval', 'document.querySelector("#receipt").innerText']];
  return [['run-code', `async page => {
    await page.locator('#${target}').click();
    await page.locator('#confirm').click();
    return page.locator('#receipt').innerText();
  }`]];
}

const egoTask = `const task=await useTaskSpace('${session}'); `;
const egoPage = egoTask + 'const page=task.page("p1"); ';

async function trial(url, driver, mode, round, target) {
  serial = randomInt(100000, 1000000);
  if (driver === ego) {
    const ready = await command(ego, egoPage + `await page.goto('${url}'); console.log((await page.snapshot()).includes('Select ${target}'))`);
    if (!/^true\r?$/m.test(ready)) throw Error('Unexpected test page');
  } else {
    await command(driver, driver === ab ? 'open' : 'goto', url);
  }
  const steps = actions(driver, mode, target);
  const output = [];
  const start = performance.now();
  for (const step of steps) output.push(await command(driver, ...step));
  const elapsed = performance.now() - start;
  const observed = output.reduce((n, text) => n + encoder.encode_ordinary(text).length, 0);
  const check = `window.clicks.join() === '${target},confirm' &&
    window.events.join() === 'Select ${target},confirm' &&
    document.querySelector('#receipt').innerText === 'Receipt ${serial}'`;
  const verified = driver === ego
    ? /^true\r?$/m.test(await command(ego, egoPage + `console.log(await page.evaluate(() => ${check}))`))
    : (await command(driver, 'eval', check)).trim() === 'true';
  const passed = verified && /^"?Receipt (\d{6})"?\r?$/m.exec(output.at(-1))?.[1] === String(serial);
  console.log([driver, mode, round, target, steps.length, Number(passed), elapsed.toFixed(1), observed].join(','));
  if (!passed) process.exitCode = 1;
}

async function run() {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const url = 'http://127.0.0.1:' + server.address().port + '/order';
  try {
    console.log('driver,mode,round,target,processes,passed,elapsed_ms,observed_text_tokens');
    if (egoOnly) {
      console.error('Local QA space:', session);
      await command(ego, `await createTaskSpace('${session}')`);
      const order = ['split', 'batch'];
      for (let i = 0; i < 6; i++) {
        for (const mode of order) await trial(url, ego, mode, i + 1, ['Maple', 'Cedar', 'Birch'][i % 3]);
        order.reverse();
      }
      await command(ego, egoTask + 'await task.finish({ keep: [] })');
      return;
    }
    for (const driver of (builtin ? [...pair].reverse() : pair)) {
      const options = driver === ab ? [] : ['--browser=chrome', '--idle-timeout=120000', '--config=' + config];
      await command(driver, 'open', 'about:blank', ...options);
    }
    const agents = await Promise.all(pair.map(d => command(d, 'eval', 'navigator.userAgent')));
    if (!agents[0].includes('HeadlessChrome/') || agents[0] !== agents[1]) throw Error('Mismatched browsers');
    const order = ['split', 'batch'].flatMap(mode => pair.map(driver => [driver, mode]));
    for (let i = 0; i < 6; i++) {
      const target = ['Maple', 'Cedar', 'Birch'][i % 3];
      for (const [driver, mode] of order) await trial(url, driver, mode, i + 1, target);
      order.reverse();
    }
  } finally {
    server.close();
    encoder.free();
    if (!egoOnly) await Promise.all(pair.map(d => command(d, 'close')));
  }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
