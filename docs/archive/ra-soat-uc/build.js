// Dựng lại file Word từ uc/*.md:  node docs/specs/uc-review/build.js
const fs=require('fs'),path=require('path');
const d=require(require.resolve('docx',{paths:[__dirname,...(process.env.NODE_PATH||'').split(path.delimiter).filter(Boolean)]}));
const dir=path.join(__dirname,'uc');
const key=c=>[c.replace(/-\d+$/,''),+c.match(/\d+$/)[0]];
const codes=fs.readdirSync(dir).filter(f=>f.endsWith('.md')).map(f=>f.slice(0,-3))
  .sort((a,b)=>{const[x,m]=key(a),[y,n]=key(b);return x<y?-1:x>y?1:m-n});
const ucs=codes.map(code=>{
  const u={code,title:'',notes:[],rows:[]};
  for(const l of fs.readFileSync(path.join(dir,code+'.md'),'utf8').split(/\r?\n/)){
    if(l.startsWith('@title ')) u.title=l.slice(7);
    else if(l.startsWith('@note ')) u.notes.push(l.slice(6));
    else if(l.startsWith('@row ')) u.rows.push([l.slice(5),[]]);
    else if(l.trim()) u.rows.at(-1)[1].push(l);
  }
  return u;
});
const runs=(s,o={})=>s.split('**').map((t,i)=>t&&new d.TextRun({text:t,bold:o.bold||i%2===1,italics:o.italics})).filter(Boolean);
const paras=(lines,o)=>(lines.length?lines:['']).map(l=>new d.Paragraph({children:runs(l,o),spacing:{after:60}}));
const W=[2200,7438];
const cell=(lines,j,head)=>new d.TableCell({width:{size:W[j],type:d.WidthType.DXA},margins:{top:60,bottom:60,left:100,right:100},
  shading:head?{fill:'D9E2F3',type:d.ShadingType.CLEAR,color:'auto'}:undefined,children:paras(lines,{bold:head||j===0})});
const table=rows=>new d.Table({columnWidths:W,width:{size:W[0]+W[1],type:d.WidthType.DXA},
  rows:rows.map(([k,v],n)=>new d.TableRow({tableHeader:n===0,children:[cell([k],0,n===0),cell(v,1,n===0)]}))});
const id=c=>c.replace(/-/g,'_');
const body=[new d.Paragraph({heading:d.HeadingLevel.TITLE,children:[new d.TextRun('TỔNG HỢP ĐẶC TẢ USE CASE')]}),
  ...ucs.map(u=>new d.Paragraph({children:[new d.InternalHyperlink({anchor:id(u.code),children:[new d.TextRun(u.title)]})]}))];
ucs.forEach((u,n)=>{
  body.push(new d.Paragraph({heading:d.HeadingLevel.HEADING_1,pageBreakBefore:n===0,
    children:[new d.Bookmark({id:id(u.code),children:[new d.TextRun(u.title)]})]}));
  body.push(...u.notes.map(t=>new d.Paragraph({children:runs(t,{italics:true}),spacing:{after:60}})));
  body.push(table(u.rows));
});
const h=size=>({run:{font:'Times New Roman',size,bold:true},paragraph:{spacing:{before:240,after:120},keepNext:true}});
const doc=new d.Document({styles:{default:{document:{run:{font:'Times New Roman',size:24}},title:h(32),heading1:h(28)}},
  sections:[{properties:{page:{size:{width:11906,height:16838},margin:{top:1134,bottom:1134,left:1134,right:1134}}},
    footers:{default:new d.Footer({children:[new d.Paragraph({alignment:'center',children:[new d.TextRun({children:[d.PageNumber.CURRENT]})]})]})},
    children:body}]});
const out=path.join(__dirname,'..','Tong-hop-dac-ta-use-case.docx');
d.Packer.toBuffer(doc).then(b=>{fs.writeFileSync(out,b);console.log(ucs.length,'UC ->',out)});
