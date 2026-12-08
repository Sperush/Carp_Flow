import {spawn} from 'node:child_process';
import fs from 'node:fs';
const dir='D:/ProjectLearn3D/bento/outputs/gem_balance_20261103';
const p=spawn('C:/Users/Admin/.unity/relay/relay_win.exe',['--mcp','--project-path','D:/ProjectLearn3D/bento'],{windowsHide:true,stdio:['pipe','pipe','pipe']});
let buffer='';const timer=setTimeout(()=>{p.kill();console.log('TIMEOUT');},45000);
function send(o){p.stdin.write(JSON.stringify(o)+'\n');}
p.stdout.on('data',chunk=>{buffer+=chunk;let end;while((end=buffer.indexOf('\n'))>=0){const line=buffer.slice(0,end);buffer=buffer.slice(end+1);let r;try{r=JSON.parse(line);}catch{continue;}if(r.id===1){send({jsonrpc:'2.0',method:'notifications/initialized'});send({jsonrpc:'2.0',id:2,method:'tools/call',params:{name:'Unity_RunCommand',arguments:{Code:fs.readFileSync(`${dir}/economy-snapshot.cs`,'utf8'),Title:'Read-only full economy snapshot'}}});}if(r.id===2){const parsed=r.result?.structuredContent||JSON.parse(r.result?.content?.find(x=>x.type==='text')?.text||'{}');fs.writeFileSync(`${dir}/unity-economy-snapshot.json`,JSON.stringify(parsed,null,2));console.log(JSON.stringify({success:parsed.success,compilation:parsed.data?.compilationLogs,logLength:parsed.data?.executionLogs?.length}));clearTimeout(timer);p.kill();}}});
p.on('exit',()=>clearTimeout(timer));
send({jsonrpc:'2.0',id:1,method:'initialize',params:{protocolVersion:'2024-11-05',capabilities:{},clientInfo:{name:'CodexBentoInspect',version:'1.0'}}});
