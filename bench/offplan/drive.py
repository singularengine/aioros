"""Crawls an Aioros app as a visitor without a browser would, and posts every field and button it finds.

From the start page it follows same-site links breadth first, up to a page limit. On each page it posts the form once per
input (a changed text, a toggled box, the next option or radio, a stepped number) and once per enabled button, with the
other fields as the page wrote them. It times each request on the client and prints one JSON object: pages visited,
status counts, and each request's method, path, status and elapsed milliseconds.

usage: python3 -I drive.py <base-url> [page-limit=60]
"""

import collections
import html.parser
import http.cookiejar
import json
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

BASE = sys.argv[1].rstrip('/')
LIMIT = int(sys.argv[2]) if len(sys.argv) > 2 else 60
MAX_INPUTS = 30
MAX_BUTTONS = 20
SKIPPED = re.compile(r'\.(css|js|png|svg|ico|json|xml|txt)$')
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
requests = []


class Page(html.parser.HTMLParser):
    def __init__(self):
        super().__init__()
        self.inputs, self.buttons, self.links, self.selects = [], [], [], []
        self.select, self.action = None, None

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == 'form' and self.action is None:
            self.action = a.get('action') or ''
        elif tag == 'a' and (a.get('href') or '').startswith('/'):
            self.links.append(a['href'].split('#')[0])
        elif tag == 'input' and a.get('name'):
            self.inputs.append(a)
        elif tag == 'button' and a.get('name') == '_btn' and 'disabled' not in a:
            self.buttons.append(a.get('value') or '')
        elif tag == 'select' and a.get('name'):
            self.select = {'a': a, 'options': [], 'selected': None}
            self.selects.append(self.select)
        elif tag == 'option' and self.select is not None:
            value = a.get('value', '')
            self.select['options'].append(value)
            if 'selected' in a:
                self.select['selected'] = value
        elif tag == 'textarea' and a.get('name'):
            self.inputs.append(dict(a, type='textarea'))

    def handle_endtag(self, tag):
        if tag == 'select':
            self.select = None


def timed(method, path, send):
    started = time.perf_counter()
    status, body = send()
    requests.append({'method': method, 'path': path, 'status': status, 'ms': round((time.perf_counter() - started) * 1000, 1)})
    return body


def get(path):
    def send():
        try:
            with opener.open(BASE + path, timeout=60) as response:
                return response.status, response.read().decode('utf-8', 'replace')
        except urllib.error.HTTPError as error:
            return error.code, None
        except OSError as error:
            return str(error)[:40], None
    return timed('GET', path, send)


def post(path, fields):
    data = urllib.parse.urlencode(fields).encode()
    request = urllib.request.Request(BASE + path, data=data, headers={'Origin': BASE, 'Content-Type': 'application/x-www-form-urlencoded'})

    def send():
        try:
            with opener.open(request, timeout=120) as response:
                response.read()
                return response.status, None
        except urllib.error.HTTPError as error:
            return error.code, None
        except OSError as error:
            return str(error)[:40], None
    timed('POST', path, send)
    return requests[-1]['status']


def successful(page):
    fields = []
    for a in page.inputs:
        kind = (a.get('type') or 'text').lower()
        if 'disabled' in a or kind in ('submit', 'button', 'image', 'reset', 'file'):
            continue
        if kind in ('checkbox', 'radio'):
            if 'checked' in a:
                fields.append((a['name'], a.get('value', 'on')))
        else:
            fields.append((a['name'], a.get('value', '')))
    for select in page.selects:
        if 'disabled' in select['a']:
            continue
        value = select['selected'] if select['selected'] is not None else (select['options'][0] if select['options'] else None)
        if value is not None:
            fields.append((select['a']['name'], value))
    return fields


def changed(page, a, name, kind):
    def change(fields):
        if kind == 'checkbox':
            return [f for f in fields if f[0] != name] if 'checked' in a else fields + [(name, a.get('value', 'on'))]
        if kind == 'radio':
            others = [x.get('value') for x in page.inputs if x.get('name') == name and 'checked' not in x and 'disabled' not in x]
            return [f for f in fields if f[0] != name] + [(name, others[0])] if others else None
        if kind in ('number', 'range'):
            try:
                value = float(a.get('value') or 0) + float(a.get('step') or 1)
            except ValueError:
                value = 1
            if a.get('max') and value > float(a['max']):
                value = float(a.get('min') or 0)
            text = str(int(value)) if value == int(value) else str(value)
            return [(k, text if k == name else v) for k, v in fields]
        if kind in ('date', 'time', 'color'):
            return None
        return [(k, v + 'x' if k == name else v) for k, v in fields]
    return change


def variants(page):
    out, seen = [], set()
    for a in page.inputs:
        name, kind = a['name'], (a.get('type') or 'text').lower()
        if 'disabled' in a or name.startswith('_') or kind in ('hidden', 'submit', 'button', 'file', 'image', 'reset') or (name, kind) in seen:
            continue
        seen.add((name, kind))
        out.append((name, 'data-change' in a, changed(page, a, name, kind)))
    for select in page.selects:
        name = select['a']['name']
        if 'disabled' in select['a'] or len(select['options']) < 2:
            continue
        current = select['selected'] or select['options'][0]
        other = next(o for o in select['options'] if o != current)
        out.append((name, 'data-change' in select['a'], lambda fields, name=name, other=other: [(k, other if k == name else v) for k, v in fields]))
    return out


def main():
    routes, visited, stats = collections.deque(['/']), set(), collections.Counter()
    while routes and len(visited) < LIMIT:
        path = routes.popleft()
        if path in visited or path.startswith('/_') or SKIPPED.search(path):
            continue
        visited.add(path)
        body = get(path)
        if body is None:
            stats[f'get {requests[-1]["status"]}'] += 1
            continue
        page = Page()
        page.feed(body)
        routes.extend(link for link in page.links if link not in visited)
        action = page.action if (page.action or '').startswith('/') else path
        fields = successful(page)
        sent = 0
        for name, change_event, change in variants(page)[:MAX_INPUTS]:
            posted = change(list(fields))
            if posted is None:
                continue
            if change_event:
                posted.append(('_chg', name[1:]))
            stats[f'post {post(action, posted)}'] += 1
            sent += 1
        for button in list(dict.fromkeys(page.buttons))[:MAX_BUTTONS]:
            stats[f'post {post(action, fields + [("_btn", button)])}'] += 1
            sent += 1
        print(f'{path}: {sent} posts', file=sys.stderr)
    print(json.dumps({'pages': len(visited), 'stats': stats, 'requests': requests}))


main()
