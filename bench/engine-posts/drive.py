import sys, urllib.request, urllib.parse, http.cookiejar, html.parser, collections, json, re
base = sys.argv[1].rstrip('/'); limit_pages = int(sys.argv[2]) if len(sys.argv) > 2 else 60
jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
class P(html.parser.HTMLParser):
    def __init__(s):
        super().__init__(); s.inputs=[]; s.buttons=[]; s.links=[]; s.select=None; s.selects=[]; s.text=None; s.action=None; s.inform=False
    def handle_starttag(s, tag, a):
        a = dict(a)
        if tag == 'form' and s.action is None: s.action = a.get('action') or ''
        if tag == 'a' and (a.get('href') or '').startswith('/'): s.links.append(a['href'].split('#')[0])
        if tag == 'input' and a.get('name'): s.inputs.append(a)
        if tag == 'button' and a.get('name') == '_btn' and 'disabled' not in a: s.buttons.append(a.get('value') or '')
        if tag == 'select' and a.get('name'): s.select = {'a': a, 'options': [], 'selected': None}; s.selects.append(s.select)
        if tag == 'option' and s.select is not None:
            v = a.get('value', ''); s.select['options'].append(v)
            if 'selected' in a: s.select['selected'] = v
        if tag == 'textarea' and a.get('name'): s.text = a; a['_v'] = ''; s.inputs.append(dict(a, type='textarea'))
    def handle_endtag(s, tag):
        if tag == 'select': s.select = None
def get(path):
    with opener.open(base + path, timeout=60) as r: return r.read().decode('utf-8', 'replace')
saved = []; shown = [None]; save = sys.argv[3] if len(sys.argv) > 3 else None
def post(path, fields):
    data = urllib.parse.urlencode(fields).encode()
    req = urllib.request.Request(base + path, data=data, headers={'Origin': base, 'Content-Type': 'application/x-www-form-urlencoded'})
    try:
        with opener.open(req, timeout=120) as r:
            if save: saved.append({'path': path, 'get': shown[0], 'answer': r.read().decode('utf-8', 'replace')})
            return r.status
    except urllib.error.HTTPError as e: return e.code
    except Exception as e: return str(e)[:40]
def successful(p):
    fields = []
    for a in p.inputs:
        if 'disabled' in a: continue
        t = (a.get('type') or 'text').lower()
        if t in ('submit', 'button', 'image', 'reset', 'file'): continue
        if t in ('checkbox', 'radio'):
            if 'checked' in a: fields.append((a['name'], a.get('value', 'on')))
        else: fields.append((a['name'], a.get('value', '')))
    for s in p.selects:
        if 'disabled' in s['a']: continue
        v = s['selected'] if s['selected'] is not None else (s['options'][0] if s['options'] else None)
        if v is not None: fields.append((s['a']['name'], v))
    return fields
def variants(p):
    out = []; seen = set()
    for a in p.inputs:
        n = a['name']; t = (a.get('type') or 'text').lower()
        if 'disabled' in a or n.startswith('_') or t in ('hidden', 'submit', 'button', 'file', 'image', 'reset') or (n, t) in seen: continue
        seen.add((n, t)); chg = 'data-change' in a
        def change(fields, n=n, t=t, a=a):
            if t == 'checkbox':
                return [f for f in fields if f[0] != n] if 'checked' in a else fields + [(n, a.get('value', 'on'))]
            if t == 'radio':
                others = [x.get('value') for x in p.inputs if x.get('name') == n and 'checked' not in x and 'disabled' not in x]
                if not others: return None
                return [f for f in fields if f[0] != n] + [(n, others[0])]
            if t in ('number', 'range'):
                try: v = float(a.get('value') or 0) + float(a.get('step') or 1)
                except ValueError: v = 1
                if a.get('max') and v > float(a['max']): v = float(a.get('min') or 0)
                return [(k, (str(int(v)) if v == int(v) else str(v)) if k == n else val) for k, val in fields]
            if t in ('date', 'time', 'color'): return None
            return [(k, (val + 'x') if k == n else val) for k, val in fields]
        out.append((n, chg, change))
    for s in p.selects:
        n = s['a']['name']
        if 'disabled' in s['a'] or len(s['options']) < 2: continue
        cur = s['selected'] or s['options'][0]; other = next(o for o in s['options'] if o != cur)
        out.append((n, 'data-change' in s['a'], lambda fields, n=n, other=other: [(k, other if k == n else v) for k, v in fields]))
    return out
routes = collections.deque(['/']); visited = set(); stats = collections.Counter()
while routes and len(visited) < limit_pages:
    path = routes.popleft()
    if path in visited or path.startswith('/_') or re.search(r'\.(css|js|png|svg|ico|json|xml|txt)$', path): continue
    visited.add(path)
    try: html = get(path)
    except Exception as e: stats['get-error'] += 1; continue
    p = P(); p.feed(html); shown[0] = html
    for l in p.links:
        if l not in visited: routes.append(l)
    action = p.action or path
    if not action.startswith('/'): action = path
    base_fields = successful(p)
    sent = 0
    for n, chg, change in variants(p)[:30]:
        f = change(list(base_fields))
        if f is None: continue
        if chg: f = f + [('_chg', n[1:])]
        stats[f'post {post(action, f)}'] += 1; sent += 1
    for b in list(dict.fromkeys(p.buttons))[:20]:
        stats[f'post {post(action, base_fields + [("_btn", b)])}'] += 1; sent += 1
    print(f'{path}: {sent} posts', file=sys.stderr)
print(json.dumps({'pages': len(visited), 'stats': stats}))
if save: json.dump(saved, open(save, 'w'))
