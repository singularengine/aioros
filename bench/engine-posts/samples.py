import json, sys, collections
d=json.load(open(sys.argv[1]))
frames=[f['name'] for f in d['shared']['frames']]
anchor=sys.argv[2] if len(sys.argv)>2 else 'FormBinder.Fw'
for prof in d['profiles']:
    if prof['type']!='evented': continue
    evs=prof['events']; stack=[]; last=None
    cats=collections.Counter(); top=collections.Counter(); total=0.0
    def classify(st):
        names=[frames[i] for i in st]
        idx=next((k for k,n in enumerate(names) if anchor in n), None)
        if idx is None: return None
        sub=names[idx+1:]
        joined=' '.join(sub)
        ours=[n for n in sub if n.startswith('Aioros')]
        # category
        if any(('LayoutManager' in n or '.MeasureCore' in n or '.ArrangeCore' in n or 'Layoutable.Measure' in n or 'Layoutable.Arrange' in n or 'UpdateLayout' in n) for n in sub): c='avalonia-layout'
        elif any(('ApplyTemplate' in n or 'TemplatedControl' in n or 'FuncControlTemplate' in n or 'ControlTemplate' in n) for n in sub): c='avalonia-template'
        elif any(('ApplyStyling' in n or 'Styling' in n or 'Selector' in n or 'StyleInstance' in n or 'Styles' in n) for n in sub): c='avalonia-style'
        elif any(n.startswith('Avalonia') for n in sub): c='avalonia-other'
        else: c='aioros/emission'
        # first aioros frame below anchor that is 2 levels deep
        key=' > '.join(s.split('(')[0] for s in [n for n in sub if n.startswith('Aioros')][:3])
        return c, key
    for e in evs:
        t=e['at']
        if last is not None and stack:
            r=classify(stack)
            if r: cats[r[0]]+=t-last; top[r[1]]+=t-last; total+=t-last
        last=t
        if e['type']=='O': stack.append(e['frame'])
        else: stack.pop()
    if total>0:
        print(prof['name'], 'anchor total ms', round(total,1))
        for k,v in cats.most_common(): print(f'  {k}: {v:.1f} ms {100*v/total:.1f}%')
        for k,v in top.most_common(25): print(f'    {v:8.1f} {k}')
