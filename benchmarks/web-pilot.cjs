// Run from the repository root. All browser dependencies live in ignored build/qa-drivers.
const fs = require('node:fs');
const path = require('node:path');
const { randomInt } = require('node:crypto');
const { createRequire } = require('node:module');
const http = require('node:http');
const load = createRequire(path.resolve(__dirname, '../build/qa-drivers/package.json'));
const chrome = process.env.QA_CHROME || 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';
const html = fs.readFileSync(path.join(__dirname, 'lab.html'), 'utf8');
const names = ['Maple', 'Cedar', 'Birch'];
const modes = ['fixed', 'delayed', 'moving'];

// Same test, selectors and success criteria for every adapter. Nothing leaves loopback.
function fixture(mode, serial) {
  return html.replace('</script>', [
    'window.serial = ' + serial + ';',
    'window.early = false;',
    'for (const b of nav.children) b.id = b.innerText.split(" ")[1];',
    'nav.addEventListener("click", () => {',
    mode === 'delayed' ? 'confirmButton.disabled = true; setTimeout(() => confirmButton.disabled = false, 150);' : '',
    mode === 'moving' ? 'confirmButton.animate([{transform:"translateX(100px)"},{transform:"translateX(0)"}], 180);' : '',
    '});',
    'confirmButton.addEventListener("click", () => window.early = confirmButton.getAnimations().some(a => a.playState === "running"), true);',
    '</script>'
  ].join('\n'));
}

async function exercise(page, base, cases, ego = false) {
  const records = [];
  const click = selector => ego ? page.click(selector, { timeout: 2500 }) : page.locator(selector).click();
  for (const {id, product} of cases) {
    await page.goto(base + id);
    if (ego && id === '0') {
      const snapshot = await page.snapshot();
      if (!snapshot.includes('Select Maple') || !snapshot.includes('Confirm')) throw Error('Unexpected test page.');
    }
    const start = performance.now();
    let answer = '', error = '';
    try {
      await click('#' + product);
      await click('#confirm');
      answer = await page.evaluate(() => document.querySelector('#receipt').innerText);
    } catch (e) {
      if (ego && !/timeout|click|actionable/i.test(e.message)) throw e;
      error = e.name || 'Error';
    }
    const ms = +(performance.now() - start).toFixed(2);
    const check = await page.evaluate(() => ({
      events: window.events, early: window.early,
      shown: document.querySelector('#receipt').innerText
    }));
    records.push({ id, ms, answer, error, ...check });
  }
  return records;
}

async function library(driver, base, cases) {
  const waitForAnimations = driver === 'flashwright-wait';
  const pkg = waitForAnimations ? 'flashwright' : driver;
  const api = load(pkg);
  const browser = driver === 'puppeteer-core'
    ? await api.launch({ headless: true, executablePath: chrome, pipe: true })
    : await api.chromium.launch({ headless: true, executablePath: chrome, chromiumSandbox: true });
  try {
    const page = waitForAnimations ? await browser.newPage({ waitForAnimations: true }) : await browser.newPage();
    page.setDefaultTimeout(2500);
    const version = typeof browser.version === 'function' ? await browser.version() : browser.version;
    console.error(driver, load(pkg + '/package.json').version, version);
    return await exercise(page, base, cases);
  } finally {
    await browser.close();
  }
}

// The official Windows app provides its own browser and Node runtime.
// Use only a newly created test space. Do not enumerate or operate user tabs.
async function egoLite(base, cases) {
  const exec = require('node:util').promisify(require('node:child_process').execFile);
  const cli = process.env.EGO_BROWSER_CLI || 'ego-browser.exe';
  const run = async script => {
    const {stdout, stderr} = await exec(cli, ['nodejs', '-e', script], { windowsHide: true, timeout: 240000 });
    // Windows ego-browser writes console.log to stderr.
    return stdout + '\n' + stderr;
  };
  const name = 'Skydive QA ' + Date.now();
  console.error('Test space:', name);
  const result = await run([
    'const task = await createTaskSpace(' + JSON.stringify(name) + ');',
    exercise.toString(),
    'const rows = await exercise(task.page("p1"),' + JSON.stringify(base) + ',' + JSON.stringify(cases) + ',true);',
    'console.log("QA_RESULT=" + JSON.stringify(rows));'
  ].join('\n'));
  const line = result.split(/\r?\n/).find(s => s.startsWith('QA_RESULT='));
  if (!line) throw Error('No test result. Check the ego-browser setup and test space. ' + result.slice(0, 240));
  const rows = JSON.parse(line.slice('QA_RESULT='.length));
  await run('const task = await useTaskSpace(' + JSON.stringify(name) + ');await task.finish({keep:[]});');
  return rows;
}

async function main() {
  const driver = process.argv[2];
  if (!['playwright', 'flashwright', 'flashwright-wait', 'puppeteer-core', 'ego-lite'].includes(driver))
    throw Error('Choose playwright, flashwright, flashwright-wait, puppeteer-core or ego-lite.');
  const rounds = Number(process.argv[3] || 18);
  if (!Number.isSafeInteger(rounds) || rounds < 1 || rounds > 100) throw Error('Expected 1–100 rounds.');
  const cases = [], tasks = new Map();
  // One untimed run per mode, then alternate mode order, rotating products.
  for (let round = 0; round <= rounds; round++) {
    for (let j = 0; j < modes.length; j++) {
      const mode = modes[(j + round) % modes.length];
      const id = String(cases.length);
      const product = names[(round + modes.indexOf(mode)) % names.length];
      tasks.set('/' + id, { round, mode, product, serial: randomInt(100000, 1000000) });
      cases.push({ id, product });
    }
  }
  const server = http.createServer((req, res) => {
    const row = tasks.get(req.url);
    if (!row || req.method !== 'GET') return res.writeHead(404).end();
    res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store' });
    res.end(fixture(row.mode, row.serial));
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  try {
    const base = 'http://127.0.0.1:' + server.address().port + '/';
    const rows = driver === 'ego-lite' ? await egoLite(base, cases) : await library(driver, base, cases);
    if (rows.length !== cases.length || rows.some((r, i) => r.id !== cases[i].id))
      throw Error('Missing or out-of-order result.');
    console.log('driver,mode,round,product,passed,elapsed_ms,clicked_in_motion,error');
    for (const row of rows) {
      const t = tasks.get('/' + row.id);
      const pass = row.events.length === 2 && row.events[0] === 'Select ' + t.product &&
        row.events[1] === 'confirm' && row.answer === 'Receipt ' + t.serial && row.shown === row.answer;
      if (!t.round && !pass) console.error('Warmup failed', t.mode, row.error);
      if (t.round) console.log([driver, t.mode, t.round, t.product, +pass, row.ms, +row.early, row.error].join(','));
    }
  } finally {
    server.close();
  }
}

main().catch(err => { console.error(err); process.exitCode = 1; });
