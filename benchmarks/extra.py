"""Optional Skydive-only experiments, isolated from the three-driver comparison."""
from lab import OUT, ready, run_cli, sync_playwright
import argparse, json, secrets

def draft(page):
    payload = '\n\n'.join('Row %02d | Keep these words and numbers unchanged. 한글 원문 %04d.'%(i,1234+i) for i in range(1,49))
    source=OUT/'draft.txt'
    source.write_text(payload,encoding='utf-8',newline='\n')
    page.set_content("""<title>QA Draft Pad</title>
    <body style="font:21px Segoe UI;margin:80px"><h1>QA Draft Pad</h1>
    <p>LOCAL TEXT CHECK · Offline draft only</p>
    <textarea aria-label="Draft" style="font:18px Consolas;width:95%;height:380px"></textarea>
    <p id="count">0 characters</p><script>const box=document.querySelector('textarea');
    box.oninput=()=>{document.getElementById('count').textContent = box.value.length+' characters'}</script>""")
    page.bring_to_front()
    page.wait_for_timeout(500)
    ready()
    task=("Use ONLY the specified sample file in Notepad and the empty Draft field of Chrome's QA Draft Pad. "
          "Paste once into that field, no submissions. No terminal, Windows Run, unrelated tabs or files. "
          "Read and return only the character count shown under the draft.")
    r=run_cli(task,'--file',str(source))
    value=page.locator('textarea').input_value()
    return dict(test='file',elapsed_ms=r['elapsed_ms'],state=r['state'],expected_chars=len(payload),
                actual_chars=len(value),exact=value==payload,count_returned=r['answer']==str(len(payload)))

def instructions(page,live):
    left,right=('Cedar','Birch') if live else ('Maple','Cedar')
    code=str(secrets.randbelow(900000)+100000)
    page.set_content("""<title>QA Task Board</title>
    <style>body{font:19px/1.45 Segoe UI;max-width:970px;margin:4vh auto;background:#eef3fc;color:#19334a}
    main{padding:25px 36px;background:white;border-radius:15px}#card{font-size:18px}
    button{font:600 23px Segoe UI;padding:14px 32px;margin:24px 12px 0 0;color:white;background:#125749;border:0;border-radius:6px}
    header{font-size:20px;font-weight:600;color:#377099} h1{margin:0 0 12px}output{font-size:24px}</style>
    <main><header>LOCAL QA · QA Task Board</header><h1 id="stage">Step 1</h1><div id="card"></div>
    <nav><button>Cedar</button><button>Maple</button><button>Birch</button></nav>
    <output id="result"></output></main>""")
    body=("This is a two-step selection test on this page only. Each item represents a fictional project. "
          "The names have no relationship to their position, colour, alphabetical order, or earlier tasks. "
          "Use the text on each button to identify the requested item. The same names are used across different trials, "
          "so do not carry over the previous choices. There is no need to type, search or open any other page. "
          "Each click is recorded independently for this local trial. An extra click counts as a failed attempt. "
          "Read the whole instruction card before selecting the first item. The indicators above the text mark the current step. "
          "Once the second selection is made, stop and read the receipt that appears below the buttons. "
          "The six digits identify this test only. Never take actions outside this board. ")
    first=body+'Step 1: select '+left+'. '+('Wait for the next card and use its NEW instruction.' if live else 'Step 2: select '+right+'.')
    assert len(first)>800
    page.evaluate("""([initial,change,next,receipt])=>{
        window.actions=[];const card=document.getElementById('card');card.textContent=initial;
        for(const b of document.querySelectorAll('button'))b.onclick=()=>{
            window.actions.push(b.textContent);
            if(actions.length===1){
                document.getElementById('stage').textContent='Step 2';
                if(change)card.textContent='Step 1 complete. Step 2: now select '+next+' once. Read the receipt.';
            }else{
                document.getElementById('result').textContent='Receipt '+receipt;
                for(const b of document.querySelectorAll('button'))b.disabled=true;
            }
        }
    }""",[first,live,right,code])
    page.bring_to_front()
    page.wait_for_timeout(400)
    ready()
    result=run_cli("On Chrome's local QA Task Board only, follow the two selection steps on that test card. "
                   "Click only the named item buttons on that page. Return just the six receipt digits. Do nothing else.")
    clicks=page.evaluate("window.actions")
    return dict(test='updated-card' if live else 'fixed-card',elapsed_ms=result['elapsed_ms'],state=result['state'],
                instructions_chars=len(first),expected=[left,right],clicks=clicks,correct_receipt=result['answer']==code)

if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('mode',choices=['file','fixed','updated'])
    ap.add_argument('--live',action='store_true')
    a=ap.parse_args()
    if not a.live:ap.error('Requires --live and explicit permission for one task.')
    OUT.mkdir(exist_ok=True,parents=True)
    with (OUT/('extra-'+a.mode+'.json')).open('x',encoding='utf8') as out, sync_playwright() as pw:
        browser=pw.chromium.launch(channel='chrome',headless=False,args=['--window-position=80,70','--window-size=1220,920'])
        try:
            page=browser.new_page(no_viewport=True)
            row=draft(page) if a.mode=='file' else instructions(page,a.mode=='updated')
            json.dump(row,out,ensure_ascii=False)
            print(row,flush=True)
        finally:
            browser.close()
