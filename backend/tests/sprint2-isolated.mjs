// Start a unique PostgreSQL database, a real API and a browser against the built UI.
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import { createServer } from 'node:http';
import { createServer as createSocket } from 'node:net';
import { readFile, mkdtemp, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve, extname, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { setTimeout as delay } from 'node:timers/promises';
import { evidence } from './sprint2-evidence.mjs';
import { createInterface } from 'node:readline';
import { startMailbox, describeMail } from './sprint2-mailbox.mjs';
import { testCustomers, testPrices } from './sprint2-scenarios.mjs';

const repo = fileURLToPath(new URL('../../', import.meta.url));
const requireDb = createRequire(new URL('../../DB/package.json', import.meta.url));
const { Client } = requireDb('pg');
const bcrypt = requireDb('bcryptjs');
const { QTKD_CUSTOMER_TEST_PORT, QTKD_CUSTOMER_TEST_DISPOSABLE, QTKD_BROWSER_PATH, QTKD_PLAYWRIGHT_PACKAGE } = process.env;
const pgPort = Number(QTKD_CUSTOMER_TEST_PORT);
assert(QTKD_CUSTOMER_TEST_DISPOSABLE==='true' && Number.isInteger(pgPort) && pgPort>1023 && pgPort<65536);
const { chromium } = createRequire(import.meta.url)(QTKD_PLAYWRIGHT_PACKAGE || 'playwright');
const name = 'qtkds2_' + randomUUID().replaceAll('-','');
const pg = { host:'127.0.0.1',port:pgPort,user:'postgres',password:'qtkd-test-only' };
const admin = new Client({ ...pg,database:'postgres' });
const db = new Client({ ...pg,database:name });
const connect = 'Host=127.0.0.1;Port='+pgPort+';Database='+name+';Username=postgres;Password=qtkd-test-only;SSL Mode=Disable';
const password = 'Case.Sprint2.2026';
const seed = JSON.parse(await readFile(join(repo,'backend/src/QTKD.Infrastructure/Persistence/Seed/demo-seed.json'),'utf8'));
const ids = seed.ids;
const dir = await mkdtemp(join(process.env.QTKD_SPRINT2_ARTIFACT_DIR || tmpdir(),'qtkd-s2-ui-'));
const retestDelivery = process.env.QTKD_RETEST_DELIVERY === '1';
const audit = evidence(dir, retestDelivery);
const originalFetch = globalThis.fetch;
globalThis.fetch = async (url, options) => {
  const response = await originalFetch(url,options);
  if (typeof url === 'string') audit.trace(options?.method ?? 'GET',url,response.status,'API');
  return response;
};
const envFile = join(dir,'test.env');
await writeFile(envFile,'# isolated local DB only\n');
const env = { ...process.env,DIRECT_URL:'postgresql://postgres:qtkd-test-only@127.0.0.1:'+pgPort+'/'+name+'?schema=qtkd&sslmode=disable',SEED_PASSWORD:password };
const dll = project => join(repo,'backend/src',project,'bin/Debug/net10.0',project+'.dll');
const run = (file,args) => execFileSync(file,args,{cwd:repo,env,encoding:'utf8',windowsHide:true,stdio:['ignore','pipe','pipe']});
async function port() { const s=createSocket(); await new Promise(r=>s.listen(0,'127.0.0.1',r)); const n=s.address().port; await new Promise(r=>s.close(r)); return n; }
const apiPort = await port(), uiPort = await port(), api = 'http://127.0.0.1:'+apiPort, base = 'http://127.0.0.1:'+uiPort;
let server, child, browser, mailbox, dbCreated=false, logs='';
const results=[];
const check=async(label,fn)=>{ await fn(); results.push(label); console.log('PASS '+label); };
const one=async(sql,args=[]) => (await db.query(sql,args)).rows[0];
async function login(page) {
  await page.goto(base+'/dang-nhap');
  await page.locator('[name="username"]').fill('demo.sales');
  await page.locator('[name="password"]').fill(password);
  const auth=page.waitForResponse(r=>r.url().endsWith('/auth/login') && r.request().method()==='POST');
  await page.getByRole('button',{ name:'Đăng nhập',exact:true }).click();
  const response=await auth; assert.equal(response.status(),200);
  const data=await response.json(); assert.equal(data.user.id,ids.salesStaff);
  await page.waitForURL(u=>!u.pathname.includes('dang-nhap'));
  return data.accessToken;
}
try {
  await admin.connect();
  await admin.query('CREATE DATABASE '+name); dbCreated=true;
  // These test fixtures populate the complete Accounting ledger for this database.
  await admin.query("ALTER DATABASE "+name+" SET qtkd.price_billing_source='qtkd.payment_statement_line'");
  await db.connect();
  const ef=process.env.QTKD_EF_TOOL;
  if (ef) {
    run(ef,['database','update','OutputWorkflow','--connection',connect,'--no-build','-p','backend/src/QTKD.Infrastructure','-s','backend/src/QTKD.Infrastructure','-c','QtkdDbContext']);
    await db.query("INSERT INTO qtkd.department(department_id,department_name,code) VALUES($1,'Kinh doanh','KD')",[ids.sales]);
    await db.query("INSERT INTO qtkd.user_account(user_account_id,username,company_email,password_hash,full_name,department_id,role) VALUES($1,'demo.sales','s2@example.invalid',$2,'Nhân viên kiểm thử',$3,'SalesStaff')",
      [ids.salesStaff,bcrypt.hashSync(password,10),ids.sales]);
    await db.query("INSERT INTO qtkd.customer(customer_name,tax_code,address,legal_representative,phone,contact_name,account_manager_id) VALUES ('Cũ có tên','0109900001','HN','Đại diện','0901','Lan',$1),('Chỉ có số chung','0109900002','HN','Đại diện','0902',null,$1)",[ids.salesStaff]);
  }
  run('dotnet',[dll('QTKD.DbTool'),'migrate','--disposable-local','--env',envFile]);
  if (ef) await check('Nâng cấp dữ liệu cũ giữ người có tên và số chung, không tạo người từ số điện thoại',async()=>{
    const r=await db.query("SELECT c.phone,p.full_name,p.is_primary FROM qtkd.customer c LEFT JOIN qtkd.customer_contact p USING(customer_id) ORDER BY c.tax_code");
    assert.deepEqual(r.rows,[{phone:'0901',full_name:'Lan',is_primary:true},{phone:'0902',full_name:null,is_primary:null}]);
  });
  run('dotnet',[dll('QTKD.DbTool'),'seed','--disposable-local','--env',envFile]);
  await db.query("UPDATE qtkd.user_account SET must_change_password=false WHERE username LIKE 'demo.%'");
  const target=await one('SELECT customer_code AS code FROM qtkd.customer WHERE customer_id=$1',[ids.customer]);

  // Serve the production build on one origin, forwarding only the API to the isolated process.
  const dist=resolve(repo,'frontend/dist');
  server=createServer(async(req,res)=>{
    try {
      const path=new URL(req.url,base).pathname;
      if(path.startsWith('/api/')){
        const chunks=[]; for await (const c of req) chunks.push(c);
        const headers={...req.headers}; delete headers.host; delete headers.connection; delete headers['content-length'];
        const r=await originalFetch(api+req.url,{method:req.method,headers,body:chunks.length?Buffer.concat(chunks):undefined,redirect:'manual'});
        const rh=Object.fromEntries(r.headers); delete rh['content-encoding']; delete rh['content-length']; rh['set-cookie']=r.headers.getSetCookie();
        res.writeHead(r.status,rh); res.end(Buffer.from(await r.arrayBuffer())); return;
      }
      const file=resolve(dist,'.'+(extname(path)?path:'/index.html'));
      if (!file.startsWith(dist+sep)) { res.writeHead(404).end(); return; }
      res.setHeader('Content-Type',({'.html':'text/html','.js':'application/javascript','.css':'text/css','.svg':'image/svg+xml'})[extname(file)]??'application/octet-stream');
      res.end(await readFile(file));
    } catch {res.writeHead(502).end();}
  });
  await new Promise(r=>server.listen(uiPort,'127.0.0.1',r));
  mailbox=await startMailbox();
  child=spawn('dotnet',[dll('QTKD.Api'),'--urls',api],{cwd:join(repo,'backend/src/QTKD.Api'),windowsHide:true,
    env:{...env,ASPNETCORE_ENVIRONMENT:'Testing','Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics':'Information',ConnectionStrings__Identity:connect,Jwt__SigningKey:randomUUID()+randomUUID(),
      Cors__Origins__0:base,Storage__Root:dir,Notifications__Delivery__Enabled:'false',Pricing__Effectivity__Enabled:'true',Pricing__Effectivity__IntervalSeconds:'2',
      SigningMail__Enabled:'true',SigningMail__Host:'127.0.0.1',SigningMail__Port:String(mailbox.port),SigningMail__EnableSsl:'false',
      SigningMail__From:'test@example.invalid',SigningMail__Username:'',SigningMail__Password:'',Signing__DevelopmentPrintLinks:'false',PasswordRecovery__Smtp__Enabled:'false'},stdio:['ignore','pipe','pipe']});
  child.stdout.on('data',b=>logs=(logs+b).slice(-7000));child.stderr.on('data',b=>logs=(logs+b).slice(-7000));
  createInterface({input:child.stdout}).on('line',line=>audit.serverLog(line));
  createInterface({input:child.stderr}).on('line',line=>audit.serverLog(line));
  let ready=false;
  for(let i=0;i<100;i++){try{ if((await fetch(api+'/api/health')).ok){ready=true;break;} }catch{} if(child.exitCode!==null)break;await delay(150);}
  assert(ready,'API startup failed: '+logs);
  browser=await chromium.launch({headless:true,executablePath:QTKD_BROWSER_PATH});
  const context=await browser.newContext({viewport:{width:1440,height:1024}});
  await context.route(/^https:\/\/fonts\.(googleapis|gstatic)\.com\//, route => route.abort());
  const page=await context.newPage(); page.setDefaultTimeout(8000);
  const shot=(uc,label,screen=page)=>audit.shot(screen,uc,label);
  page.on('response',r=>audit.trace(r.request().method(),r.url(),r.status(),'Edge'));
  const errors=[]; page.on('pageerror',e=>errors.push(e.message));
  const token=await login(page);
  const byCode=async p=>{const m=/^\/prices\/([0-9a-f-]{36})(\/.*)?$/.exec(p);return m?'/price-lists/'+(await one('SELECT price_list_code FROM qtkd.price_list WHERE price_list_id=$1',[m[1]])).price_list_code+(m[2]??''):p;};
  async function call(method,path,data,key=randomUUID()){
    path=await byCode(path);
    const r=await fetch(api+'/api/v1'+path,{method,headers:{Authorization:'Bearer '+token,Origin:base,'Content-Type':'application/json','X-QTKD-CSRF':'1','Idempotency-Key':key},body:data===undefined?undefined:JSON.stringify(data)});
    const out=await r.text();return {status:r.status,data:out?JSON.parse(out):null};
  }
  async function independent(sql, values) {
    const connection = new Client({ ...pg, database: name });
    await connection.connect();
    try { return await connection.query(sql, values); } finally { await connection.end(); }
  }
  const apiTrace=[];
  page.on('response',r=>{ if(r.url().includes('/api/')) apiTrace.push({method:r.request().method(),path:new URL(r.url()).pathname,status:r.status()}); });
  const args={db,one,independent,ids,call,check,page,login,base,code:target.code,dir,mailbox,api,seed,password,staffToken:token,shot};

  if (retestDelivery) {
    const { retest } = await import('./sprint2-delivery-retest.mjs');
    context.on('page', other => {
      other.on('response', r => audit.trace(r.request().method(), r.url(), r.status(), 'Edge'));
      other.on('pageerror', e => errors.push(e.message));
    });
    await retest({ ...args, record: audit.record });
  } else {
    await testCustomers(args);
    await testPrices(args);
  }
  await writeFile(join(dir,"api-browser.json"), JSON.stringify(apiTrace,null,2));
  await check('Trình duyệt không phát sinh lỗi ứng dụng',async()=>assert.deepEqual(errors,[]));
  await writeFile(join(dir,'smtp.json'),JSON.stringify(mailbox.messages.map(describeMail),null,2));
  const deliveries=await db.query("SELECT p.price_list_code,m.content_version,m.purpose,m.party,m.channel,m.state,m.sent_at,m.attempts FROM qtkd.mail_outbox m JOIN qtkd.price_list p USING(price_list_id) WHERE m.purpose LIKE 'PriceList%' ORDER BY m.created_at");
  await writeFile(join(dir,'nhat-ky-bang-gia.json'),JSON.stringify(deliveries.rows,null,2));
  await audit.finish(results);
  console.log('PASS '+results.length+' kịch bản. Ảnh nghiệm thu '+dir);
} catch(e) {
  if(browser) await browser.contexts()[0]?.pages()[0]?.screenshot({path:join(dir,'failure.png')}).catch(()=>{});
  console.error('Artifacts: '+dir); console.error(e.stack); await audit.finish(results); throw e;
} finally {
  if(browser) await browser.close();
  if(child && child.exitCode===null){const ended=new Promise(r=>child.once('exit',r));child.kill();await ended;}
  if(mailbox) await mailbox.close();
  if(server) {server.closeAllConnections();await new Promise(r=>server.close(r));}
  await db.end().catch(()=>{});
  if(dbCreated) await admin.query('DROP DATABASE '+name+' WITH (FORCE)');
  await admin.end().catch(()=>{});
}
