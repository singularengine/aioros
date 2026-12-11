import sys, statistics, collections
cols=['mount','settle','realize','fields','fields.tree','fields.css','fields.build','fieldwrites','bind','answer','answer.tree','post-settle','total','gcMiB','wsMiB','heapMiB','lookup','lookup-hits','templates','pooled']
rows=[l.rstrip('\n').split('\t') for l in open(sys.argv[1])]
def med(rs, i): return statistics.median(float(r[i+2]) if i+2 < len(r) else 0.0 for r in rs)
def show(name, rs):
    print(f"{name} n={len(rs)} " + ' '.join(f"{c}={med(rs,i):.1f}" for i,c in enumerate(cols)))
show('all', rows)
print('lookup hits', sum(1 for r in rows if len(r) > 19 and float(r[19]) > 0), 'of', len(rows))
eng=[r for r in rows if r[1]=='engine']; show('engine-answer', eng) if eng else None
pl=[r for r in rows if r[1]=='plan']; show('plan-answer', pl) if pl else None
by=collections.Counter((r[0],r[1]) for r in rows); print(dict(by))
po=[r for r in rows if len(r) > 21 and r[21]=='1']; show('pooled', po) if po else None
fr=[r for r in rows if len(r) > 21 and r[21]=='0']; show('fresh', fr) if fr else None
