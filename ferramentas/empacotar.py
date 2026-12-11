import os, sys, gzip, struct
raiz, saida = sys.argv[1], sys.argv[2]
def s7(s):
    b=s.encode('utf-8'); n=len(b); out=bytearray()
    while n>=0x80: out.append((n&0x7f)|0x80); n>>=7
    out.append(n); return bytes(out)+b
arqs=[]
for d,_,fs in os.walk(raiz):
    for f in fs:
        full=os.path.join(d,f); arqs.append((os.path.relpath(full,raiz).replace(os.sep,'/'),full))
arqs.sort()
with gzip.open(saida,'wb',9) as g:
    g.write(struct.pack('<i',len(arqs)))
    for rel,full in arqs:
        data=open(full,'rb').read(); g.write(s7(rel)); g.write(struct.pack('<i',len(data))); g.write(data)
print(len(arqs),'arquivos')
