"""Local synthetic task. The fixture checks the clicks independently of the reply."""
import argparse, json, re, secrets, subprocess, time
from pathlib import Path
from playwright.sync_api import sync_playwright

HERE = Path(__file__).resolve().parent
OUT = HERE.parent / 'build' / 'bench'
CLI = HERE.parent / 'build' / 'skydive.exe'
TARGETS = ['Maple', 'Cedar', 'Birch']

def ask(name):
    return ("In Chrome's Skydive QA Lab only, click Select " + name +
            " once, then Confirm once. Return only the six digits of the receipt.")

def call_cli(*args, timeout=100):
    result = subprocess.run([str(CLI), *args], capture_output=True, timeout=timeout,
                            encoding='utf-8', errors='strict')
    raw = result.stdout.strip()
    parsed = json.loads(raw)
    return parsed, raw, result.stderr.strip()

def ready():
    end = time.monotonic() + 20
    while True:
        status, _, _ = call_cli('status')
        if status['ready']:
            return
        if status['kind'] != 'busy' or time.monotonic() > end:
            raise RuntimeError('Skydive is not ready: ' + status['kind'])
        time.sleep(.5)

def run_cli(goal,*extra):
    start = time.perf_counter()
    reply, raw, marks = call_cli('run','--compact','--timing','--timeout','65',*extra,goal)
    elapsed = (time.perf_counter()-start)*1000
    if reply.get('state')!='result':
        print('STOP: do not replay. Check the original ticket.',reply.get('id'),reply.get('state'),flush=True)
    return dict(answer=reply.get('text','') if reply.get('state')=='result' else '',
                elapsed_ms=round(elapsed,1),observations=[raw],
                stages={k:int(v) for k,v in re.findall(r'(\w+_ms)=(\d+)',marks)},state=reply.get('state'))

def read_cu(path):
    # A separate agent using only Computer Use writes its measured time and observed result.
    print('Waiting for Computer Use in',path.name,flush=True)
    timeout = time.monotonic()+420
    while time.monotonic()<timeout:
        if path.is_file():
            obj=json.loads(path.read_text(encoding='utf-8-sig'))
            if not isinstance(obj['observations'], list) or not 0<obj['elapsed_ms']<=420000:
                raise ValueError('Bad Computer Use record')
            return obj
        time.sleep(.15)
    raise TimeoutError('No external result, do not repeat the task')

def trial(page,driver,i,target):
    goal=ask(target)
    code=str(secrets.randbelow(900000)+100000)
    page.goto((HERE/'lab.html').as_uri()+'?round='+str(i))
    page.evaluate('(x)=>{window.serial=x}',code)
    page.bring_to_front()
    page.wait_for_timeout(350)
    if driver=='skydive':
        ready()
        data=run_cli(goal)
    elif driver=='playwright':
        start=time.perf_counter()
        page.get_by_role('button',name='Select '+target,exact=True).click()
        page.get_by_role('button',name='Confirm',exact=True).click()
        actual=page.locator('#receipt').inner_text().replace('Receipt ','')
        elapsed=(time.perf_counter()-start)*1000
        data=dict(answer=actual,elapsed_ms=round(elapsed,1),observations=[actual])
    else:
        print(goal,flush=True)
        data=read_cu(OUT/f'cu-{i}.json')
    clicks=page.evaluate('window.events')
    visible=page.locator('#receipt').inner_text()
    passed=(clicks==['Select '+target,'confirm'] and data['answer']==code and visible=='Receipt '+code)
    data.update(driver=driver,number=i,goal=goal,passed=passed,clicks=clicks,receipt=code,
                browser=page.context.browser.version)
    return data

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('driver',choices=['playwright','computer-use','skydive'])
    parser.add_argument('--live',action='store_true',help='Permit exactly three real Skydive tasks, without retries')
    opt=parser.parse_args()
    if opt.driver=='skydive' and not opt.live:
        parser.error('Skydive uses quota. Supply --live only after approval.')
    OUT.mkdir(parents=True,exist_ok=True)
    path=OUT/(opt.driver+'.jsonl')
    if path.exists() or (opt.driver=='computer-use' and list(OUT.glob('cu-*.json'))):
        raise RuntimeError('Prior records exist. Archive them outside build/bench first.')
    with sync_playwright() as pw:
        browser=pw.chromium.launch(channel='chrome',headless=False,args=['--window-size=1220,860','--window-position=80,70','--force-renderer-accessibility'])
        try:
            page=browser.new_page(no_viewport=True)
            page.set_default_timeout(15000)
            with path.open('x',encoding='utf-8') as out:
                for i,target in enumerate(TARGETS,1):
                    result=trial(page,opt.driver,i,target)
                    print(json.dumps(result,ensure_ascii=False),file=out,flush=True)
                    print(opt.driver,i,result['passed'],result['elapsed_ms'],result['clicks'],flush=True)
                    if opt.driver=='skydive' and result.get('state')!='result':
                        break
        finally:
            browser.close()

if __name__=='__main__':
    main()
