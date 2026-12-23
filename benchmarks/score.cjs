// Count only explicit task and returned tool text. No account billing estimates.
const fs = require('node:fs');
const path = require('node:path');
const codec = require('tiktoken').get_encoding('o200k_base');
const count = text => codec.encode_ordinary(text).length;
const drivers = ['playwright','computer-use','skydive'];
const dataDir = path.join(__dirname,'..','build','bench');
const records = [];
const targets = ['Maple','Cedar','Birch'];
const goals = [];
try {
  for (const driver of drivers) {
    const runs = fs.readFileSync(path.join(dataDir,driver+'.jsonl'),'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
    if (runs.length!==targets.length) throw new Error('Incomplete series: '+driver);
    const samples = runs.map((row,i)=>{
      if (row.driver!==driver || row.number!==i+1 || (goals[i] && goals[i]!==row.goal)) throw new Error('Test cases differ');
      goals[i]=row.goal;
      const expected = ['Select '+targets[i], 'confirm'];
      const ok = row.passed && row.answer===row.receipt && /^\d{6}$/.test(row.receipt) &&
        JSON.stringify(expected)===JSON.stringify(row.clicks);
      const prompt = count(row.goal);
      const observed = row.observations.map(count);
      const total = prompt+observed.reduce((a,b)=>a+b,0);
      records.push([driver,i+1,targets[i],Number(ok),row.elapsed_ms,prompt,observed.join('+'),total,row.browser]);
      return {ok,ms:row.elapsed_ms,total};
    });
    const sum = samples.reduce((a,x)=>a+x.total,0);
    console.log(driver, samples.filter(x=>x.ok).length, 'passed; median ms',
        samples.map(x=>x.ms).sort((a,b)=>a-b)[1], 'text tokens',sum,'mean',sum/3);
  }
  console.log(['driver,case,target,passed,elapsed_ms,prompt_tokens,observation_tokens,total_text_tokens,chrome',
        ...records.map(row=>row.join(','))].join('\n'));
} finally {
  codec.free();
}
