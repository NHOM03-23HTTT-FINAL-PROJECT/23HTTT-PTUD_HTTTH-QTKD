# Tách file Word thành mỗi UC một file .md (chạy một lần)
import re,sys,docx
from docx.table import Table
from docx.text.paragraph import Paragraph
def md(p):
    s=''
    for r in p.runs:
        t=r.text
        if r.bold and t.strip(): t='**'+t+'**'
        s+=t
    return s.replace('****','').strip()
d=docx.Document(sys.argv[1])
ucs=[];cur=None
for el in d.element.body.iterchildren():
    tag=el.tag.split('}')[1]
    if tag=='p':
        p=Paragraph(el,d)
        if p.style.name=='Heading 1':
            cur=[f'@title {p.text}'];ucs.append(cur)
        elif cur and p.text.strip(): cur.append(f'@note {p.text.strip()}')
    elif tag=='tbl' and cur:
        for n,row in enumerate(Table(el,d).rows):
            label,val=row.cells
            cur.append('@row '+label.text.strip())
            for p in val.paragraphs:
                t=md(p) if n else p.text.strip()
                if t: cur.append(t)
for u in ucs:
    code=u[0].split()[1]
    open(f'docs/specs/uc-review/uc/{code}.md','w',encoding='utf-8',newline='\n').write('\n'.join(u)+'\n')
print(len(ucs))
