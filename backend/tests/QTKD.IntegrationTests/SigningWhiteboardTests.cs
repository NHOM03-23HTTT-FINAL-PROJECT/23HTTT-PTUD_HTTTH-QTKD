using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Api.Controllers.Signatures;
using QTKD.Application.Features.Signatures;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class SigningWhiteboardTests
{
    [Fact]
    public async Task Canvas_requires_explicit_confirmation_and_preserves_marks_for_retry()
    {
        var render = typeof(SigningController).Assembly.GetType("QTKD.Api.Controllers.Signatures.SigningWhiteboard")!
            .GetMethod("Render", BindingFlags.Public | BindingFlags.Static)!;
        string Html(bool canSign, bool alreadySigned) => (string)render.Invoke(null,
            [new PublicSigningView(Guid.NewGuid(), "HD-2026-001", "Hồ sơ", "customer", "Khách hàng",
                "Signing", alreadySigned, canSign, "{}", DateTime.UtcNow.AddDays(1))])!;
        var active = Html(true, false);
        Assert.Contains("Xác nhận ký", active);
        Assert.DoesNotContain("lưu tự động", active);
        string Script(string html) => Regex.Match(html, "<script>([\\s\\S]*?)</script>").Groups[1].Value;
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("NODE_BINARY") ?? "node")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true
        };
        start.ArgumentList.Add("--input-type=module");
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(Harness);
        using var process = Process.Start(start)!;
        await process.StandardInput.WriteAsync(JsonSerializer.Serialize(new
        {
            active = Script(active), blocked = Script(Html(false, false)), signed = Script(Html(false, true))
        }));
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        Assert.True(process.ExitCode == 0, await errors);
        Assert.Equal("passed", (await output).Trim());
    }

    // Execute the actual JavaScript rendered by the C# template with a small event/canvas transport.
    // This fails if any pointer/key handler starts saving again, even if the confirmation button remains.
    private const string Harness = """
import assert from 'node:assert/strict';
import vm from 'node:vm';
let input='';for await(const chunk of process.stdin)input+=chunk;
const scripts=JSON.parse(input);
const flush=()=>new Promise(resolve=>setImmediate(resolve));
function page(script){
  const handlers=new Map(),requests=[],pending=[];let strokes=0;
  const ctx={beginPath(){},moveTo(){},lineTo(){},stroke(){strokes++}};
  function element(id){return {id,disabled:id==='submit',dataset:{},style:{},textContent:'',attributes:{},
    addEventListener(type,fn){handlers.set(id+':'+type,fn)},setAttribute(name,value){this.attributes[name]=value}}}
  const canvas=Object.assign(element('canvas'),{width:1200,height:360,getContext:()=>ctx,
    getBoundingClientRect:()=>({left:0,top:0,width:600,height:180}),setPointerCapture(){},
    toDataURL:()=>`data:image/png;base64,marks-${strokes}`});
  const submit=element('submit'),message=element('message'),form=element('sign-form');
  const elements={canvas,submit,message,'sign-form':form};
  vm.runInNewContext(script,{document:{getElementById:id=>elements[id]},location:{pathname:'/api/v1/signing/public/token/'},
    fetch:(url,init)=>{requests.push({url,...init});return new Promise(resolve=>pending.push(resolve))}});
  return {canvas,submit,message,requests,get strokes(){return strokes},
    event(id,type,values={}){handlers.get(id+':'+type)?.({preventDefault(){},pointerId:1,clientX:30,clientY:40,...values})},
    respond(ok){assert.ok(pending.length);pending.shift()({ok,json:async()=>({code:ok?'OK':'SYSTEM_ERROR'})})}};
}
for(const interaction of ['click','touch','drag','cancel','Space','ArrowLeft','ArrowRight','ArrowUp','ArrowDown']){
  const p=page(scripts.active);
  p.event('sign-form','submit');await flush();assert.equal(p.requests.length,0,'blank confirmation must not save');
  assert.equal(p.submit.disabled,true);
  if(interaction.startsWith('Arrow')||interaction==='Space')p.event('canvas','keydown',{code:interaction});
  else{
    p.event('canvas','pointerdown',{pointerType:interaction==='touch'?'touch':'mouse'});
    if(interaction==='drag')p.event('canvas','pointermove',{clientX:80,clientY:60});
    p.event('canvas',interaction==='cancel'?'pointercancel':'pointerup');
  }
  await flush();assert.ok(p.strokes>0,interaction+' must mark');assert.equal(p.submit.disabled,false);
  assert.equal(p.requests.length,0,interaction+' must not save before confirmation');
  p.event('sign-form','submit');p.event('sign-form','submit');await flush();
  assert.equal(p.requests.length,1,'pending confirmation must not duplicate requests');
  assert.equal(p.requests[0].url,'/api/v1/signing/public/token/sign');
  assert.equal(p.requests[0].method,'POST');assert.equal(p.requests[0].headers['X-QTKD-Signing'],'1');
  assert.match(JSON.parse(p.requests[0].body).canvas,/^data:image\/png;base64,/);
  assert.equal(p.submit.disabled,true);
  const preserved=p.strokes;
  p.event('canvas','keydown',{code:'Space'});p.event('canvas','pointerdown');
  assert.equal(p.strokes,preserved,'pending confirmation freezes drawing');
  p.respond(false);await flush();await flush();
  assert.equal(p.submit.disabled,false);assert.equal(p.strokes,preserved,'failed save preserves canvas');
  assert.equal(p.message.dataset.error,'true');
  p.event('sign-form','submit');await flush();assert.equal(p.requests.length,2);
  assert.equal(p.requests[1].body,p.requests[0].body,'retry keeps the same drawn content');
  p.respond(true);await flush();await flush();
  assert.equal(p.submit.disabled,true);assert.equal(p.canvas.attributes['aria-disabled'],'true');
  p.event('canvas','keydown',{code:'Space'});p.event('canvas','pointerdown');p.event('canvas','pointermove');
  p.event('canvas','pointerup');p.event('sign-form','submit');await flush();
  assert.equal(p.strokes,preserved,'success freezes the canvas');assert.equal(p.requests.length,2);
}
for(const script of [scripts.blocked,scripts.signed]){
  const p=page(script);p.event('canvas','pointerdown');p.event('canvas','pointermove');p.event('canvas','pointerup');
  p.event('canvas','keydown',{code:'Space'});p.event('sign-form','submit');await flush();
  assert.equal(p.strokes,0);assert.equal(p.requests.length,0);assert.equal(p.submit.disabled,true);
}
console.log('passed');
""";
}
